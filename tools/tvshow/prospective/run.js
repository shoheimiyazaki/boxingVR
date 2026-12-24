#!/usr/bin/env node
// 2 エージェントのプロスペクティブ制（docs/commentary/styles/prospective.md）。
// 実況と解説の 2 つの LLM（既定 Haiku、別々の会話）が、試合の進行に合わせてマイク 1 本を取り合いながら話す。
// 試合の時計は LLM が考えている間は止まる（記録した試合の上で時計を進めるので、考える時間は動画に入らない）。
//
//   node tools/tvshow/prospective/run.js --card tools/tvshow/cards/wvc-rematch-prospective.json --bout b1 [--driver cli|relay|mock] [--model haiku] [--fresh] [--vision full|state]
//
// 見せる物（--vision）:
//   full   今の中継（画像・生の記録の全部）。台本は <out>/bN.extras.json、記録は <out>/prospective/bN/
//   state  画像なし（出来事と生の記録だけ。ゲームの中で作れる物 = 実行時の実況の状態 CommentaryState と同じ範囲）。動画は要らない。
//          オフラインの実況の学習のデータを集める（docs/plans/OFFLINE_COMMENTARY_PLAN.md §3.2）。記録も台本も <out>/prospective-state/bN/ に置き、本番の台本は触らない
//
// 書き手（--driver）:
//   cli    claude -p（席ごとに 1 つの会話を --resume で続ける）。CLI のログインが要る
//   relay  呼び出しを <work>/request-N.md に書いて終了コード 3。答えを <work>/reply-N.json に置いて、もう一度動かすと続きから進む
//   mock   決まった答え（仕組みの確かめ用。LLM は呼ばない）
// 呼び出しと答えは <work>/calls.jsonl に残り、同じ問いには同じ答えを使う（--fresh で捨てる）。だから台本は記録から再現できる。
'use strict';
const fs = require('fs');
const path = require('path');
const os = require('os');
const crypto = require('crypto');
const { spawnSync, spawn } = require('child_process');

const repo = path.resolve(__dirname, '..', '..', '..');
const orgs = require('./orgs');
const config = JSON.parse(fs.readFileSync(path.join(__dirname, 'config.json'), 'utf8'));
const pacing = require('./pacing');
const { stakesOf } = require('./stakes');
const memory = require('./memory');

function parseArgs(argv) {
  const args = { driver: 'cli', model: 'haiku', fresh: false, vision: 'full' };
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (a === '--fresh') { args.fresh = true; continue; }
    if (!a.startsWith('--') || i + 1 >= argv.length) throw new Error(`引数が読めません: ${a}`);
    args[a.slice(2)] = argv[++i];
  }
  if (!args.card || !args.bout) throw new Error('--card <札> と --bout bN を渡してください');
  if (!['cli', 'codex', 'relay', 'mock'].includes(args.driver)) throw new Error(`--driver は cli / codex / relay / mock: ${args.driver}`);
  if (!['full', 'state'].includes(args.vision)) throw new Error(`--vision は full / state: ${args.vision}`);
  return args;
}

// 試合の前以外の画面の出来事の種類（試合の前の場面は prefight の印で見分ける）。
const SCREEN = ['round_start', 'verdict', 'replay', 'cut', 'wound_cam', 'result', 'end'];

// 記録の置き場所（見せる物ごとに分ける: 画像なしの記録で本番の記録を上書きしない）。
// 先生（書き手）が Claude 以外なら、記録を別のフォルダに置く（混ぜるのは比べた後。docs/plans/OFFLINE_COMMENTARY_PLAN.md §3.2）。
// 推論の深さを既定（config.codex.reasoningEffort）から変えたら、それも名前に入れる（別の先生として比べる）。
const codexEffort = (args) => args.effort || config.codex.reasoningEffort;
const teacherSuffix = (args) => (args.driver === 'codex'
  ? `-${args.model}${args.effort && args.effort !== config.codex.reasoningEffort ? '-' + args.effort : ''}${args.turns && Number(args.turns) !== config.codex.turnsPerSession ? '-t' + args.turns : ''}`
  : args.model !== 'haiku' ? `-${args.model}` : ''); // cli の haiku（最初の先生）だけ名前なしのフォルダ
const workDir = (out, args) => path.join(out, (args.vision === 'state' ? 'prospective-state' : 'prospective') + teacherSuffix(args), args.bout);

const readJson = (p) => JSON.parse(fs.readFileSync(p, 'utf8').replace(/^﻿/, ''));
// 団体のファイル（games/MiniRing.Arena/Orgs/<id>.json）。// の行コメントがあるので、行ごと外してから読む。
const readOrg = (id) => orgs.parse(fs.readFileSync(path.join(repo, 'games', 'MiniRing.Arena', 'Orgs', `${id}.json`), 'utf8'));
// 言語の上書き（団体のファイルの "locales": { "en": {...} }）を元の値に重ねる: 物は中まで重ね、配列・値は置き換える（ゲームの読み込みと同じ決まり）。
function overlay(base, top) {
  if (!top || typeof top !== 'object' || Array.isArray(top) || !base || typeof base !== 'object' || Array.isArray(base)) return top === undefined ? base : top;
  const out = { ...base };
  for (const [k, v] of Object.entries(top)) out[k] = overlay(base[k], v);
  return out;
}
const localized = (org, lang) => overlay(org, (org.locales || {})[lang]);
// 人物の説明のファイルから、人物と場の節だけ（経歴・役割・場。docs/LLM_CONTENT.md §1: 口ぐせ・言い回しの例の節は渡さない）。
function personaText(file) {
  const text = fs.readFileSync(path.join(repo, file), 'utf8').replace(/\r/g, '');
  const sections = text.split(/^## /m).slice(1).map((s) => ({ title: s.split('\n')[0].trim(), body: s.split('\n').slice(1).join('\n').trim() }));
  return sections.filter((s) => ['人物', '場'].includes(s.title)).map((s) => s.body).filter(Boolean).join('\n\n');
}
const round1 = (x) => Math.round(x * 10) / 10;
// text の j 字目が区切り（re の字）か。語を空白で区切る言語では、後ろが空白か終わりのときだけ（「K.O.」「3.5」の . で切らない）。
const breakAt = (text, j, re) => re.test(text[j]) && (!LANG.wordCut || j + 1 >= text.length || /\s/.test(text[j + 1]));

// 番組の言語（札の "lang"、既定 ja）。台詞の言語・区切り・短い切れ端の字数・1 字の長さの見積もりは config.languages の値。
// 記録（events.json）・資料・問いの説明は日本語のままで、英語版は LLM が英語で話す（2026-11-25）。
let LANG = null;
function useLanguage(lang) {
  const l = config.languages[lang];
  if (!l) throw new Error(`札の lang が config.languages にありません: ${lang}`);
  LANG = { ...l, id: lang, pause: new RegExp(l.pause), pauseAll: new RegExp(l.pause, 'g'), sentence: new RegExp(l.sentence), sentenceAll: new RegExp(l.sentence, 'g') };
}
const fmt = (t) => t.toFixed(1);

// ---- 話す長さ ----
// 実際に読み上げて測る（声入れと同じ Synthesize.ps1・同じ声と速さ）。字数の見積もりは実際より中央値で 1.1〜1.2 倍、長い台詞で
// 1.4 倍短く、声入れで台詞が 1〜3 秒ずつ遅れた（v1）。同じ台詞は <work>/tts.json の記録を使う。mock は見積もり × speech.margin。
// --voice <http://127.0.0.1:port>（tools/feature/say_server.py）を渡すと、番組と同じ Kitten TTS の声（config.kitten）で測り、できた声の
// 場所を台本に書く（声入れでもう一度作らないので、台詞の時刻がずれない）。
const kittenWavs = {};
function kittenVoice(url, seat, text, excited) {
  const v = config.kitten[seat];
  const body = JSON.stringify({ text, voice: v.voice, speed: excited ? v.excited : v.normal, pitch: excited ? v.excitedPitch : 1 });
  const key = `${seat}|${excited ? 1 : 0}|${text}`;
  if (!kittenWavs[key]) {
    const r = spawnSync('curl', ['-s', '-S', '--max-time', '120', '--data-binary', '@-', url], { input: body, encoding: 'utf8' });
    let j;
    try { j = JSON.parse(r.stdout); } catch { j = { error: r.stderr || r.stdout }; }
    if (!j.wav) throw new Error(`声を作れません（${url}）: ${j.error}`);
    if (j.silent) console.warn(`声にならない言葉: 「${text}」`);
    kittenWavs[key] = j;
  }
  return kittenWavs[key];
}

function makeMeasure(work, driver, speakers, voiceUrl) {
  if (voiceUrl) return (text, seat, excited) => kittenVoice(voiceUrl, seat, text, excited).seconds;
  const cachePath = path.join(work, 'tts.json');
  const cache = fs.existsSync(cachePath) ? readJson(cachePath) : {};
  const tmp = path.join(work, 'tts');
  return (text, seat, excited) => {
    if (driver === 'mock') return speechSeconds(text, seat, excited) * config.speech.margin;
    const key = `${JSON.stringify(speakers[seat])}|${seat}|${excited ? 1 : 0}|${text}`;
    if (cache[key] === undefined) {
      fs.mkdirSync(tmp, { recursive: true });
      const script = path.join(tmp, 'line.json');
      fs.writeFileSync(script, JSON.stringify({ speakers, lines: [{ at: 0, speaker: seat, text, excited }] }));
      const r = spawnSync('powershell', ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', path.join(repo, 'tools', 'commentary', 'Synthesize.ps1'), '-Script', script, '-OutDir', tmp], { encoding: 'utf8', timeout: 120000 });
      const manifest = path.join(tmp, 'manifest.json');
      if (r.status !== 0 || !fs.existsSync(manifest)) {
        // 読み上げに失敗した（Edge の声のサービスの一時的な不調など）: 中継を止めずに字数の見積もりで進め、記録には残さない（次に回すときに測り直す）。
        // 声入れ（dub）は同じ台詞をもう一度読むので、そこで実際の長さになる。2026-11-25。
        console.warn(`読み上げで長さを測れません（見積もりで進めます）: ${(r.stderr || r.stdout || '').slice(0, 200)}`);
        return speechSeconds(text, seat, excited) * config.speech.margin;
      }
      cache[key] = readJson(manifest).lines[0].duration;
      fs.rmSync(manifest);
      fs.writeFileSync(cachePath, JSON.stringify(cache));
    }
    return cache[key];
  };
}

// 字数からの見積もり（TvDraft.Duration と同じ式）。LLM への速さの目安と mock に使う。
function speechSeconds(text, seat, excited) {
  const s = config.speech;
  const pauses = (text.replace(/…+/g, '').match(LANG.pauseAll) || []).length + (text.match(/…+/g) || []).length; // 続く … は 1 つの間
  const chars = text.replace(LANG.pauseAll, '').replace(/…/g, '').length;
  const rate = s.rates[seat][excited ? 'excited' : 'normal'];
  return (chars * LANG.charSeconds + pauses * LANG.pauseSeconds) / (1 + rate);
}

// 話し始めから seconds 秒で言えた所まで（字の割合で切る。語を空白で区切る言語は、言いかけの語を落とす）。
function spokenPart(text, fraction) {
  if (fraction >= 1) return text;
  const said = text.slice(0, Math.max(0, Math.floor(text.length * fraction)));
  if (!LANG.wordCut || said.length === text.length || /\s/.test(text[said.length])) return said;
  const space = said.lastIndexOf(' ');
  return space > 0 ? said.slice(0, space) : '';
}

// ---- 答えの JSON を取り出す ----
function extractJson(text) {
  for (let start = text.lastIndexOf('{'); start >= 0; start = text.lastIndexOf('{', start - 1)) {
    for (let end = text.indexOf('}', start); end >= 0; end = text.indexOf('}', end + 1)) {
      try { return JSON.parse(text.slice(start, end + 1)); } catch { /* 次の閉じかっこ */ }
    }
  }
  return null;
}

const round2 = (x) => Math.round(x * 100) / 100;
const VOICED = /[\p{L}\p{N}]/u; // 声になる字があるか（「……」だけの言葉は読み上げられない）

function validate(kind, reply) {
  if (kind === 'prepare') return reply && typeof reply === 'object' ? { ...reply, action: 'prepare' } : { action: 'prepare', invalid: true };
  const actions = { mic: ['speak', 'pass'], 'mic-speaking': ['continue', 'speak', 'pass'], 'mic-planned': ['continue', 'speak', 'pass'], react: ['interrupt', 'reply', 'none'] }[kind];
  const fallback = kind === 'react' ? 'none' : kind === 'mic-speaking' || kind === 'mic-planned' ? 'continue' : 'pass';
  // 2 段の発話（now = 今起きていることの一言、then = 続き）は、つなげて 1 つの台詞にする（先に一言が声になる）。
  if (reply && typeof reply === 'object' && !reply.text && (reply.now || reply.then)) {
    reply.text = [reply.now, reply.then].filter((x) => typeof x === 'string' && x.trim()).map((x) => x.trim()).join(' ');
  }
  // 同じ意味の別の呼び名（話す = speak・reply）で答えたときは、その場の名前に直す（捨てると、答えが丸ごと消えて無音になった）。
  if (reply && kind === 'react' && reply.action === 'speak') reply.action = 'reply';
  else if (reply && kind !== 'react' && (reply.action === 'reply' || reply.action === 'interrupt')) reply.action = 'speak';
  if (!reply || !actions.includes(reply.action)) return { action: fallback, invalid: true };
  if (['speak', 'interrupt', 'reply'].includes(reply.action) && (typeof reply.text !== 'string' || !VOICED.test(reply.text))) {
    return { action: fallback, invalid: true };
  }
  return reply;
}

class CacheMismatch extends Error {
  constructor(n) { super(`記録の ${n} 回目から問いが変わった`); this.n = n; }
}

// ---- 書き手 ----
const openDrivers = []; // 頭から聞き直すとき・終わるときに、起動したままの claude を閉じる

class Drivers {
  constructor(args, work) {
    this.args = args;
    this.work = work;
    this.cachePath = path.join(work, 'calls.jsonl');
    if (args.fresh && fs.existsSync(this.cachePath)) fs.renameSync(this.cachePath, this.cachePath + '.' + Date.now() + '.old');
    this.cache = fs.existsSync(this.cachePath)
      ? fs.readFileSync(this.cachePath, 'utf8').split('\n').filter(Boolean).map((l) => JSON.parse(l)) : [];
    this.n = 0;
    this.live = false; // 記録から外れたら、以後は書き手に聞く
    this.turns = {}; // 席ごとの、いまの会話（プロセス）での問いの数
    this.procs = {}; // 席ごとに起動したままの claude
    this.system = {}; // 席ごとの指示（最初の説明）
    openDrivers.push(this);
  }

  /// 次の問いで、その席の会話を新しく始めるか（会話が turnsPerSession 回に達したら、読む量が膨らまないよう作り直す）。
  /// 記録をたどるときも同じ数え方なので、作り直す所は決まっている。
  freshNext(seat) { return (this.turns[seat] || 0) % this.turnsPerSession() === 0; }

  /// 席の会話を閉じて、次の問いから新しく始める（席の説明を変えたとき）。
  restart() {
    for (const p of Object.values(this.procs)) p.proc.stdin.end();
    this.procs = {};
    this.turns = {};
    this.threads = {};
  }

  turnsPerSession() { return this.args.driver === 'codex' ? Number(this.args.turns || config.codex.turnsPerSession) : config.turnsPerSession; }

  async ask(seat, kind, prompt, mockReply) {
    const n = this.n++;
    const fresh = this.freshNext(seat);
    this.turns[seat] = (this.turns[seat] || 0) + 1;
    // 同じ指示・同じ問い・同じ席・同じ書き手とモデルなら、記録の答えを使う。
    const hash = crypto.createHash('sha256').update([this.args.driver, this.args.model, seat, this.system[seat] || '', prompt].join('\n')).digest('hex').slice(0, 16);
    const cached = this.cache[n];
    if (!this.live && cached && cached.hash === hash) {
      // 記録をたどるときも、試合の時刻は今の正確な値に直しておく（前の版は 0.1 秒に丸めていた。学習のデータで状態と組にする時刻）。
      const t = this.clock ? this.clock() : undefined;
      if (t !== undefined && cached.t !== t) { cached.t = t; this.retimed = true; }
      return cached.reply;
    }
    if (!this.live && cached) {
      // 問いが変わった（資料・決まりを直した）。席の会話は前の続きを含んでいて途中から分けられないので、
      // 記録を脇へ寄せて、試合の頭から聞き直す（main が受ける）。
      throw new CacheMismatch(n);
    }
    this.live = true;
    let raw;
    let session;
    let cost;
    let usage;
    if (this.args.driver === 'mock') raw = JSON.stringify(mockReply());
    else if (this.args.driver === 'relay') raw = this.relay(n, seat, prompt);
    else if (this.args.driver === 'codex') ({ raw, session, usage } = await this.codex(seat, prompt, fresh));
    else ({ raw, session, cost, usage } = await this.stream(seat, prompt, fresh));
    const reply = validate(kind, extractJson(raw || ''));
    if (reply.invalid) console.warn(`${n}: ${seat} の答えが読めません（パスとして扱う）: ${String(raw).slice(0, 200)}`);
    const record = { n, seat, kind, hash, driver: this.args.driver, model: this.args.model, session, t: this.clock ? this.clock() : undefined, cost, usage, prompt, raw, reply };
    fs.appendFileSync(this.cachePath, JSON.stringify(record) + '\n');
    this.cache[n] = record;
    return reply;
  }

  relay(n, seat, prompt) {
    const tag = `${n}-${crypto.createHash('sha256').update(prompt).digest('hex').slice(0, 8)}`; // 問いが変わったら古い答えを使わない
    const answer = path.join(this.work, `reply-${tag}.json`);
    if (fs.existsSync(answer)) return fs.readFileSync(answer, 'utf8');
    fs.writeFileSync(path.join(this.work, `request-${tag}.md`), `<!-- seat: ${seat} -->\n${prompt}`);
    console.log(`REQUEST: ${path.relative(repo, path.join(this.work, `request-${tag}.md`)).replace(/\\/g, '/')} (${seat})`);
    console.log(`REPLY:   ${path.relative(repo, answer).replace(/\\/g, '/')}`);
    process.exit(3);
  }

  // 席ごとに claude を 1 つ起動したままにして、問いを流し込む（stream-json）。呼び出しのたびに起動すると、起動 1 回が 1 セッションに
  // 数えられ（1 日 2,000 回）、毎回 Claude Code の既定の指示と CLAUDE.md と会話の全部を読み直して 1 回 8 万トークンを読んでいた。
  // ここでは指示を席の説明だけに差し替え（--system-prompt-file）、設定・MCP を読まず、turnsPerSession 回ごとに会話を作り直す。
  async stream(seat, prompt, fresh) {
    if (this.procs[seat] && (fresh || this.procs[seat].exited)) { this.procs[seat].proc.stdin.end(); delete this.procs[seat]; }
    // 会話の途中で新しく起動する（記録をたどったあと本番に入った・プロセスが終わっていた）ときは、それまでの流れを先に付ける
    // （新しい会話は何も知らない）。記録の鍵（hash）は付ける前の問いで取るので、たどり方は変わらない。
    if (!this.procs[seat] && !fresh && this.recapFor) prompt = this.recapFor(seat) + prompt;
    if (!this.procs[seat]) {
      const systemFile = path.join(this.work, `system-${seat}.md`);
      fs.writeFileSync(systemFile, this.system[seat] || '');
      const args = ['-p', '--model', this.args.model, '--input-format', 'stream-json', '--output-format', 'stream-json', '--verbose',
        '--system-prompt-file', `"${systemFile}"`, '--tools', 'Read', '--setting-sources', '""', '--strict-mcp-config'];
      const proc = spawn('claude', args, { cwd: repo, shell: true, env: { ...process.env, CLAUDECODE: '' } });
      const state = { proc, buffer: '', waiter: null, error: '' };
      proc.stdout.setEncoding('utf8');
      proc.stdout.on('data', (chunk) => {
        state.buffer += chunk;
        let i;
        while ((i = state.buffer.indexOf('\n')) >= 0) {
          const line = state.buffer.slice(0, i);
          state.buffer = state.buffer.slice(i + 1);
          let j;
          try { j = JSON.parse(line); } catch { continue; }
          if (j.type === 'result' && state.waiter) { const w = state.waiter; state.waiter = null; w(j); }
        }
      });
      proc.stderr.setEncoding('utf8');
      proc.stderr.on('data', (chunk) => { state.error += chunk; });
      const fail = (why) => { state.exited = true; if (state.waiter) { const w = state.waiter; state.waiter = null; w({ is_error: true, result: `${why}: ${state.error.slice(0, 300)}` }); } };
      proc.on('exit', () => fail('claude が終わりました'));
      proc.stdin.on('error', (e) => fail(`claude へ書けません（${e.message}）`));
      this.procs[seat] = state;
    }
    const state = this.procs[seat];
    const out = await new Promise((resolve) => {
      const timer = setTimeout(() => { if (state.waiter) { state.waiter = null; state.exited = true; resolve({ is_error: true, result: '5 分たっても答えが来ません' }); } }, 300000);
      state.waiter = (j) => { clearTimeout(timer); resolve(j); };
      state.proc.stdin.write(JSON.stringify({ type: 'user', message: { role: 'user', content: prompt } }) + '\n');
    });
    if (out.is_error) throw new Error(`claude が失敗しました: ${out.result}（ログインが切れていたら、端末で claude を開いて /login）`);
    return { raw: out.result || '', session: out.session_id, cost: out.total_cost_usd, usage: out.usage };
  }

  // Codex（codex exec）を先生にする。席ごとに 1 つの会話（thread）を codex exec resume で続ける（claude の席の会話と同じ働き）。
  // codex exec には席の説明（system）の口が無いので、会話を新しく始める問いの頭に付ける。道具は使わせない（読むだけの箱・空のフォルダ）。
  // 入力は必ず stdin から渡して閉じる（開いたままだと入力待ちで止まる。docs/DELEGATION.md）。
  async codex(seat, prompt, fresh) {
    this.threads = this.threads || {};
    if (fresh) delete this.threads[seat];
    const thread = this.threads[seat];
    let text = prompt;
    if (!thread) text = (this.system[seat] || '') + '\n\n' + (!fresh && this.recapFor ? this.recapFor(seat) : '') + prompt;
    const scratch = path.join(os.tmpdir(), 'vgv-codex-teacher');
    fs.mkdirSync(scratch, { recursive: true });
    const common = ['-c', `model_reasoning_effort="${codexEffort(this.args)}"`, '-c', 'project_doc_max_bytes=0', '--skip-git-repo-check', '--json'];
    const cmdArgs = thread
      ? ['exec', 'resume', ...common, thread, '-']
      : ['exec', '-m', this.args.model, '-s', 'read-only', '-C', scratch, ...common, '-'];
    const out = await new Promise((resolve) => {
      const proc = spawn('codex', cmdArgs, { cwd: scratch, shell: process.platform === 'win32' });
      let stdout = '';
      let stderr = '';
      const timer = setTimeout(() => { proc.kill(); resolve({ error: '5 分たっても答えが来ません' }); }, 300000);
      proc.stdout.setEncoding('utf8');
      proc.stdout.on('data', (c) => { stdout += c; });
      proc.stderr.setEncoding('utf8');
      proc.stderr.on('data', (c) => { stderr += c; });
      proc.on('exit', (code) => {
        clearTimeout(timer);
        // codex はエラー（使用量の上限など）を stdout の JSON の error に書き、stderr は空のことがある。
        const said = (stdout.match(/"type":"(?:error|turn\.failed)".*$/m) || [''])[0];
        resolve(code === 0 ? { stdout } : { error: `終わりの番号 ${code}: ${said.slice(0, 400)} ${stderr.slice(-300)}` });
      });
      proc.stdin.end(text, 'utf8');
    });
    if (out.error) throw new Error(`codex が失敗しました: ${out.error}`);
    let raw = '';
    let usage;
    let session = thread;
    for (const line of out.stdout.split('\n')) {
      let j;
      try { j = JSON.parse(line); } catch { continue; }
      if (j.type === 'thread.started') session = j.thread_id;
      if (j.type === 'item.completed' && j.item && j.item.type === 'agent_message') raw = j.item.text;
      if (j.type === 'turn.completed') usage = j.usage;
      if (j.type === 'error' || j.type === 'turn.failed') throw new Error(`codex が失敗しました: ${JSON.stringify(j).slice(0, 300)}`);
    }
    if (!session) throw new Error(`codex の会話の id がありません: ${out.stdout.slice(0, 300)}`);
    this.threads[seat] = session;
    return { raw, session, usage };
  }

  close() {
    for (const s of Object.values(this.procs)) s.proc.stdin.end();
    this.procs = {};
    // たどった記録の時刻を直したら書き直す（答え・問い・鍵は変えない）。
    if (this.retimed) { fs.writeFileSync(this.cachePath, this.cache.map((r) => JSON.stringify(r)).join('\n') + '\n'); this.retimed = false; }
  }
}

// ---- 中継 ----
async function main() {
  const args = parseArgs(process.argv.slice(2));
  const card = readJson(path.resolve(repo, args.card));
  const out = path.resolve(repo, card.out);
  const key = args.bout;
  const events = readJson(path.join(out, `${key}.events.json`));
  const work = workDir(out, args);
  const pictures = args.vision === 'full';
  fs.mkdirSync(work, { recursive: true });
  const rel = (p) => path.relative(repo, p).replace(/\\/g, '/');

  // 傷のアップ（wound_cam）は寄り切るまで数秒かかるので、寄り切った時刻にも画面の出来事を置く（そこで寄った画像とマイクを渡す）。
  const zoomed = events.events.filter((e) => e.type === 'wound_cam').map((e) => ({
    ...e, t: e.t + ((config.frameOffsets || {}).wound_cam ?? config.frameOffset), type: 'wound_zoom', text: e.text.replace('にズームで寄る', 'に寄り切った'),
  }));
  // 撮影のときの生の記録（姿勢・当たりの中身・削れた場所。CommentaryTelemetry）。無い動画（前の撮影）では使わない。
  const telemetryPath = path.join(out, `${key}.telemetry.json`);
  const tele = fs.existsSync(telemetryPath) ? readJson(telemetryPath) : null;
  // 出来事の文は、もとは決まり文句で読み上げる中継（Broadcast）のために書かれた台詞の形（「X のいい左が、Y のこめかみに入った」）。
  // そのまま渡すと 2 人がその言い回しを写して同じ形の台詞が並ぶので、事実だけにして、言葉にするのは 2 人に任せる。
  // 当たりは誰の何がどこへ（強さの形容は、生の情報の速さ・エネルギー・削れで分かる）。体の中の様子を一文で言い切った解釈
  // （効いている・膝が落ちやすい）は、生の情報（意識・スタミナ・臓器の打撲）があれば渡さない。
  // この 2 つの決まり（強さの形容を外す・生の記録があれば体の中の解釈の文を渡さない）は、実行時の実況の状態（games/MiniRing/Commentary/CommentaryState.cs の
  // StrengthWords・Interpreted）と同じにしておく（学習のデータが、先生に見せた物と同じ範囲になるように）。
  const STRENGTH = /(強烈な|重い|いい)(?=左|右|蹴り|肘|ひじ|膝|一撃|拳)/g;
  const interpreted = new Set(['condition', 'body_hurt', 'effect']);
  const factual = (e) => {
    if (tele && (e.type === 'hit' || e.type === 'weapon_hit')) {
      const h = tele.hits.filter((x) => x.attacker === e.who && Math.abs(x.t - e.t) < 0.06).sort((a, b) => Math.abs(a.t - e.t) - Math.abs(b.t - e.t))[0];
      if (h) return { ...e, text: `当たり: ${h.attacker}の${h.limb} → ${h.victim}の${h.region || h.zone}（${h.zone}）` };
    }
    return { ...e, text: e.text.replace(STRENGTH, '') };
  };
  const all = events.events.concat(zoomed)
    .filter((e) => !(tele && e.for === '解説' && (interpreted.has(e.type) || e.type === 'knockdown')))
    .map(factual).sort((a, b) => a.t - b.t);
  const endEvent = all.find((e) => e.type === 'end');
  const length = endEvent ? endEvent.t : all[all.length - 1].t;
  // 放送席（実況・解説）は団体のファイルの cast から。団体名の決め打ちを置かない。
  useLanguage(card.lang || 'ja');
  const org = localized(readOrg(events.org || card.org || 'wvc'), LANG.id);
  for (const s of Object.keys(config.seats)) Object.assign(config.seats[s], org.cast[s]);
  const speakers = Object.fromEntries(Object.keys(config.seats).map((s) => [s, org.cast[s].voice]));
  const seats = Object.keys(config.seats);
  const other = (s) => seats.find((x) => x !== s);
  // 試合の前の場面（団体の番組の型が決める名前。記録に prefight の印が付く）は、種類の名前で決め打たずに印で見分ける。
  const isScreen = (e) => e.for === '実況' && (e.prefight || SCREEN.includes(e.type));
  // 場面の役目（config.cues）が続いている間か: cue の出来事が t までにあり、その後 until の出来事がまだ無い。
  const cueActive = (type, cue, t) => {
    const start = all.filter((e) => e.type === type && e.t <= t + 1e-6).pop();
    return !!start && !all.some((e) => e.type === cue.until && e.t > start.t && e.t <= t + 1e-6);
  };
  // 役目の場面の間は、holdMic の出来事でマイクを動かさない（記録には入る）。入場の動作ごとに「マイクが戻りました: 〇〇が…している」と
  // 聞かれて、実況が盛り上げの役目より動作の説明を続けた（2026-11-25、IVF の撮り直し 4 回）。
  const heldByCue = (e) => Object.entries(config.cues || {}).some(([type, cue]) => (cue.holdMic || []).includes(e.type) && cueActive(type, cue, e.t));
  const isTrigger = (e) => (e.prefight || config.triggers.includes(e.type)) && !heldByCue(e);
  const calls = new Set(config.calls || []); // 実況が必ずコールする出来事（解説の途中なら切って実況へ）
  const sees = (s, e) => config.seats[s].sees.includes(e.for);

  // 選手の資料（未来の出来事を含む digest は渡さない）。
  const dossier = path.join(work, 'fighters.md');
  fs.writeFileSync(dossier, [
    `# ${events.event || org.logoText} ${events.bout || key}`, '',
    ...stakesOf(events, card, key),
    `## 赤コーナー: ${events.red}`, '', String(events.redDossier || events.redProfile || '').replace(/\r/g, ''), '',
    `## 青コーナー: ${events.blue}`, '', String(events.blueDossier || events.blueProfile || '').replace(/\r/g, ''), '',
  ].join('\n'));

  // キーとなるフレーム。
  const frameDir = path.join(work, 'frames');
  fs.mkdirSync(frameDir, { recursive: true });
  const video = path.join(out, `${key}.mp4`);
  const frames = [];
  for (const e of pictures ? all.filter((x) => (x.prefight || config.frames.includes(x.type)) && x.for === '実況') : []) {
    const t = Math.min(length - 0.1, e.t + ((config.frameOffsets || {})[e.type] ?? config.frameOffset));
    const file = path.join(frameDir, `t${t.toFixed(1).padStart(6, '0')}.jpg`);
    if (frames.some((f) => f.file === file)) continue;
    if (!fs.existsSync(file) && args.driver !== 'mock') {
      const r = spawnSync('ffmpeg', ['-v', 'error', '-ss', t.toFixed(2), '-i', video, '-frames:v', '1', '-vf', 'scale=640:-2', '-q:v', '4', '-y', file], { encoding: 'utf8' });
      if (r.status !== 0) throw new Error(`フレームを切り出せません（${t}s）: ${r.stderr}`);
    }
    frames.push({ t, file, what: e.text });
  }

  const drivers = new Drivers(args, work);
  drivers.clock = () => T; // 呼び出しの記録に試合の時刻を残す（学習のデータで状態と組にする）
  for (const s of seats) drivers.system[s] = intro(s);
  drivers.recapFor = (s) => recap(s);
  const measure = makeMeasure(work, args.driver, speakers, args.voice);
  const lines = []; // { seat, start, end, text, said, cutBy }
  // 2 人の覚え（memory.js）: 集計・大きく変わったときだけ渡す量・何度も声になった言葉・残した問いと見立て。
  const notebook = new memory.Notebook();
  const gauges = Object.fromEntries(seats.map((s) => [s, new memory.Gauge(config.gaugeStep)]));
  const names = [events.red, events.blue, ...seats.map((s) => config.seats[s].name)];
  const spokenNames = [...new Set(names.flatMap((n) => [n, ...n.split(/[・\s]/)]))].filter((n) => n.length > 1).sort((x, y) => y.length - x.length);
  const saidTexts = () => lines.filter((l) => l.start <= T + 1e-6).map((l) => l.said || l.text);
  const log = [];
  // 席ごとに、何をもう伝えたか。heard: 台詞ごとに、伝えた時点の「言った所」（あとで切れたら、切れたことを伝え直す）。
  const told = Object.fromEntries(seats.map((s) => [s, { time: -1, heard: new Map(), frame: 0, first: true }]));
  let T = 0;

  // 放送前の準備（2026-12-25）: 本物の放送席と同じく、2 人が資料を読んで取材ノートを作り、それを見せ合って打ち合わせをする。ノートと打ち合わせは
  // 席の説明に入れ、放送の間ずっと手元にある。資料を「読むかどうかは自由」にしていた時は、ほとんど読まれず、人となりも因縁も出なかった。
  // 何を書き留めるかは話し手が決める（話題の例・順位は渡さない）。この時点で試合の中身は渡さない。
  async function prepare() {
    const paper = fs.readFileSync(dossier, 'utf8');
    const notes = {};
    const ask = async (seat, situation) => {
      const r = await drivers.ask(seat, 'prepare', situation, () => ({ notes: '（準備のノート）' }));
      return typeof r.notes === 'string' ? r.notes.trim() : '';
    };
    for (const s of seats) {
      notes[s] = await ask(s, `まだ放送の前です。試合は始まっておらず、結果は誰も知りません。両選手の資料です。\n\n${paper}\n\n放送席に持っていく取材ノートを、自分のために作ってください。放送の時間は ${fmt(length)} 秒しかなく、視聴者は 2 人を初めて見ます。資料の写しではなく、あなたがこの試合で話したいこと・確かめたいことを、自分の言葉で短く書きます。\n答え: {"notes":"…"} の JSON だけ。`);
    }
    const plan = {};
    for (const s of seats) {
      plan[s] = await ask(s, `まだ放送の前です。相方の${config.seats[other(s)].label}（${config.seats[other(s)].name}）のノートです。\n\n${notes[other(s)]}\n${plan[other(s)] ? `\n相方は打ち合わせでこう言いました: ${plan[other(s)]}\n` : ''}\n2 人で 1 つの放送を作ります。相方に、放送で何を聞きたいか・何を任せたいか・何を一緒に見ていきたいかを、打ち合わせとして話してください。\n答え: {"notes":"…"} の JSON だけ。`);
    }
    for (const s of seats) {
      drivers.system[s] += `\n\n## 放送前にあなたが作った取材ノート\n${notes[s]}\n\n## 放送前の打ち合わせ\n- あなた: ${plan[s]}\n- ${config.seats[other(s)].label}の${config.seats[other(s)].name}: ${plan[other(s)]}`;
    }
    fs.writeFileSync(path.join(work, 'prepare.md'), seats.map((s) => `# ${config.seats[s].label}\n\n## ノート\n${notes[s]}\n\n## 打ち合わせ\n${plan[s]}\n`).join('\n'));
    drivers.restart(); // 準備の会話は閉じて、放送は新しい会話で始める（ノートは席の説明に入った）
  }

  function update(seat) {
    // 前に聞いてから今までの、この席に見えた出来事・2 人の台詞・新しい画像。
    const k = told[seat];
    const parts = [];
    const seen = all.filter((e) => e.t > k.time && e.t <= T + 1e-6 && sees(seat, e));
    if (seen.length) parts.push('出来事:', ...seen.map((e) => `- ${fmt(e.t)}s ${e.for}${e.for === '解説' ? '（あなたにだけ見える体の中・狙い）' : ''}: ${e.text}`));
    const said = [];
    lines.forEach((l, i) => {
      if (l.start > T + 1e-6) return;
      const who = l.seat === seat ? 'あなた' : `${config.seats[l.seat].label}（${config.seats[l.seat].name}）`;
      const cut = l.ended && l.said.length < l.text.length;
      const known = k.heard.get(i);
      if (known === undefined) {
        // 初めて伝える: 話している最中なら全文（言い始めた時点で相方には内容が届く）、切れていれば切れた所まで。
        said.push(cut
          ? `- ${fmt(l.start)}s ${who}: 「${l.said}」（ここまで言ったところで${l.cutBy}。言うつもりだった全文: 「${l.text}」）`
          : `- ${fmt(l.start)}s ${who}: 「${l.text}」${l.ended ? '' : '（話している最中）'}`);
      }
      else if (cut && known === 'full') {
        said.push(`- ${fmt(l.start)}s ${who}の「${l.text}」は、「${l.said}」まで言ったところで${l.cutBy}（その先は声に出ていない）`);
      }
      else return;
      k.heard.set(i, cut ? 'cut' : l.ended ? 'done' : 'full');
    });
    if (said.length) parts.push('台詞:', ...said);
    const pics = frames.filter((f) => f.t <= T + 1e-6).slice(k.frame);
    if (pics.length) parts.push('新しい画面（見たければ Read で開ける）:', ...pics.map((f) => `- ${fmt(f.t)}s ${rel(f.file)}（${f.what}）`));
    k.time = T; k.frame = frames.filter((f) => f.t <= T + 1e-6).length;
    return parts.join('\n');
  }

  function intro(seat) {
    const me = config.seats[seat];
    const you = config.seats[other(seat)];
    const persona = personaText(me.persona);
    const rules = (events.rules || []).filter((l) => !/^この記録は|"for"|^実況は|^解説は/.test(l));
    return [
      `あなたは ${org.logoText}（${org.name}）のテレビ中継の${me.label}、${me.name}です。相方は${you.label}の${you.name}。競技は ${org.sport}。${LANG.speak}${me.role}${me.duty}`,
      '',
      '## あなたの人物と場',
      persona,
      '',
      '## 大会',
      org.commentary.intro,
      ...rules.map((l) => `- ${l}`),
      '',
      '## 中継のしくみ',
      `- 試合の進行に合わせて、その場で話します。中継の時間は動画の ${fmt(length)} 秒で決まっていて、それが 2 人で使える時間のすべてです。`,
      '- マイクは 1 本で、ふつうの言葉を話せるのは 1 人ずつ。あなたにマイクが来たら、話すか、パスするかを決めます。考えている間、試合は止まっています。',
      '- 思わず出る短い感嘆（exclaim）だけは、マイクの順番の外です。どの答えにも付けられ、相方が話していても重ねて声になります。',
      '- 話すなら、何秒くらい話すつもりか（seconds）と、話す言葉を決めます。打ち合いの最中の言葉は 2 段: 今この瞬間に起きたことの一言（now）と、その続き（then、無くてもよい）。now が先に声になります。それ以外の時（選手の紹介・倒れて数えている間・休み・見直しの映像・試合の後）は、ひと続きの言葉（text）で話します。長さの決まりはありません。言葉が長ければ、そのぶん時間を使います。',
      `- マイクが来るたびに、いまの様子（試合の段階・倒れている選手・映っているカメラ）と、${pictures ? 'いまの画面の画像と、' : ''}番組の予定（いまの場面があと何秒続くか、その先に決まっている場面: タイトル・選手の比較・リプレイ・傷のアップ・次のラウンドの開始・勝敗の画面）が届きます。`,
      `- 「生の情報」も届きます: 前に聞いてから今までの当たり（誰が何の技で、どの手足で、相手の体のどこ（おでこ・目・頬・こめかみ・みぞおち…）に、どれだけの速さ・重さで当てたか、そこが何セル削れたか）と、直近 1 秒の 2 人の動き（頭と両拳の位置と動き、腰の高さ、体の傾き、相手との距離）。長さは選手の身長に合わせた人の大きさの cm。${seat === 'commentator' ? 'あなたには体の中（意識・スタミナ・臓器の内側の傷み・これまでに失った場所。数字は 100 が満タン）も届きます。' : '体の外から見える損傷（これまでに削れた場所）と、疲れの見え方も届きます。'}数字はそのまま言わなくてよい。情景を思い描くのに使ってください。`,
      `- 話している途中で出来事が起きると、その瞬間にマイクがあなたに戻ってきます。どこまで言えたか、何が起きたか、今の言葉を終えられる所（いま止める・次の区切り・文の終わり・最後まで。それぞれあと何秒か）が届きます。終える所（stop）と、そこへ足す短い締めの言葉（close、無くてもよい）、その後に新しく言うことがあるかを決めます。今話していることの大事さ、新しく伝えることの大事さと急ぎ具合、言葉の途中で切れる聞き苦しさを比べて、あなたが決めてください。`,
      '- 相方が話し始めると、その言葉と、言葉の中の区切りが何秒目にあるかがあなたに届きます。途中で割り込む（何秒後か）、話し終わってから返す、何もしない、から選べます。割り込まれた相方の言葉は、その瞬間で切れます。あなたが話しているときも、相方は同じように割り込めます。返すと決めてから声に出すまでに試合が進んでいたら、言う前にもう一度聞きます（そのまま言う・言い直す・やめる）。',
      `- 誰も話さないまま ${config.silenceSeconds} 秒たつと、マイクが渡ります。${config.maxSilenceSeconds} 秒を超える無音は作りません（パスしても、無音が続けば「ここで N 秒の無音があります」と警告が来ます。そのときは必ず話してください）。`,
      '- 問いや見立てを立てたら、open に短く残せます（残すかどうかは自由）。答えが出るまで、毎回 2 人に「まだ答えの出ていない問いと見立て」として届きます。答えが出たと思ったら settle にその番号を書くと消えます。',
      '- この番組でもう何度も声になった言葉と、手が止まっている間は、ここまでの集計（誰が何発当て、どこへ、何発を止められ、何度倒れたか）も届きます。',
      '',
      '## 何を言うか',
      '- 中継の時間は限られています。何が大事か、何が面白いか、何を言って何を言わないかは、あなたが判断してください。',
      `- 声の速さの目安: あなたは 1 秒に約 ${LANG.speedPerSecond ? Math.round(LANG.speedPerSecond * (1 + config.speech.rates[seat].normal)) : Math.round(1 / speechSeconds(LANG.speedSample, seat, false))} ${LANG.speedUnit}。`,
      '',
      '## 守ること',
      '- 起きたことを記録と違えて言わない（まだ起きていないことは知りません）。倒れた理由・効いた理由は、届いた記録にあるものだけを言う。記録に無ければ、分からないまま問いにしてよい。',
      '- 作中の世界の言葉で話す。VGV・ボット・物理・セル・ダメージの数値・打撲・% は言わない。意識やスタミナを「四割」「半分」のような割合でも言わない（様子の言葉で: 足が止まった・息が荒い・目の焦点が合わない）。',
      '',
      '## 資料（読むかどうかは自由。Read で開けます）',
      ...(config.prepare ? [] : [`- 資料の索引: ${me.index}`]),
      `- この試合の両選手の資料: ${rel(dossier)}`,
      '',
      '## 答え方（JSON だけを返す）',
      'マイクが来たとき: {"action":"speak","seconds":4,"now":"…","then":"…","excited":false,"handTo":null,"exclaim":null,"open":null,"settle":null} か {"action":"pass","wait":null,"exclaim":null}',
      '- open: 残す問いか見立て（無ければ null）。settle: 答えの出た問い・見立ての番号（無ければ null）。どの答えにも付けられます。',
      '- 打ち合いの最中でない時は、now と then の代わりに "text":"…"。',
      '- excited: true で声が高く速くなる。handTo: "partner" にすると、話し終わったらマイクを相方へ渡す。wait: パスのあと、無言でマイクが戻ってくるのを何秒待つか（null なら次の出来事まで）。exclaim: 重ねて言う短い感嘆（無ければ null）。',
      '話している途中でマイクが戻ったとき: {"stop":"now|comma|sentence|end","close":null,"action":"speak","now":"…","then":"…","excited":false,"exclaim":null} （新しく言うことが無ければ "action":"pass"）',
      '- stop: どこで今の言葉を終えるか。close: 終える所に足す短い言葉（無ければ null）。新しい言葉は、今の言葉を終えた後から声になる。',
      '相方が話し始めたとき: {"action":"interrupt","after":1.5,"text":"…","excited":false,"exclaim":null} か {"action":"reply","text":"…","excited":false,"exclaim":null} か {"action":"none","exclaim":null}',
      '- after: 相方が話し始めてから何秒後に割り込むか。',
    ].join('\n');
  }

  // いまの画面（マイクを渡す瞬間のコマ）。要所のコマだけでは、出来事と出来事の間の今の画面が分からず、直前の出来事を
  // 言い直してワンテンポ遅れた（2026-11-17、ユーザーの指摘）。同じ時刻のコマは使い回す。
  function frameNow() {
    const t = Math.min(length - 0.1, T);
    const file = path.join(frameDir, `now_t${t.toFixed(1).padStart(6, '0')}.jpg`);
    if (!fs.existsSync(file) && args.driver !== 'mock') {
      const r = spawnSync('ffmpeg', ['-v', 'error', '-ss', t.toFixed(2), '-i', video, '-frames:v', '1', '-vf', 'scale=640:-2', '-q:v', '5', '-y', file], { encoding: 'utf8' });
      if (r.status !== 0) throw new Error(`いまの画面を切り出せません（${t}s）: ${r.stderr}`);
    }
    return file;
  }

  // いまの様子（その席に見えている記録から、今この瞬間の状態だけ。未来は入れない）: 試合の段階・倒れている選手・映っているカメラ・
  // 直近の打ち合いの密度。
  // 生の情報（撮影の記録 CommentaryTelemetry から）: 前に聞いてから今までの当たりと骨折・切断、直近 1 秒の 2 人の動き、今の損傷と疲れ。
  // 言葉と数字を組み合わせて、言葉だけで情景をほぼ思い描けるように（2026-11-17、ユーザーの指定）。解説だけに体の中（意識・臓器）。
  const corner = (name) => (tele && name === tele.red ? 'red' : 'blue');
  // 立った時の腰の高さ: 始めの 2 秒でいちばん高い所（始めの 1 コマが中腰のこともある）。
  const standing = tele && tele.samples.length && tele.samples[0].red.pelvisHeight ? Object.fromEntries(['red', 'blue'].map((c) => [c, Math.max(...tele.samples.slice(0, 20).map((s) => s[c].pelvisHeight))])) : null;
  function rawNow(seat) {
    if (!tele) return '';
    const k = told[seat];
    const from = k.rawTime ?? -1;
    k.rawTime = T;
    const analyst = seat === 'commentator';
    // 実況には外から見えない臓器の削れは渡さない（実況が知るのは外から見える損傷）。
    const visible = ([w]) => analyst || !/の(脳|心臓|肺|肝臓|腸)$/.test(w);
    const out = [];
    const hits = tele.hits.filter((h) => h.t > from && h.t <= T + 1e-6);
    const breaks = tele.breaks.filter((b) => b.t > from && b.t <= T + 1e-6);
    if (hits.length || breaks.length) {
      out.push('生の情報（当たり）:');
      for (const h of hits) {
        const carvedSeen = h.carved ? Object.entries(h.carved).filter(visible) : [];
        const carved = carvedSeen.length
          ? `削れた: ${carvedSeen.map(([w, n]) => `${w} ${n} セル`).join('・')}` : '削れなし（皮膚の下に響いた）';
        let line = `- ${fmt(h.t)}s ${h.attacker}${h.technique ? `（技: ${h.technique}）` : ''}の${h.limb} → ${h.victim}の${h.region || h.zone}（${h.zone}）: 速さ ${h.speed} m/s`;
        if (analyst) line += `・運動量 ${h.momentum}${h.energy != null ? `・エネルギー ${h.energy} J` : ''}`;
        line += `。${carved}`;
        if (analyst && h.victimAfter) {
          const bruise = h.victimAfter.bruise && Object.keys(h.victimAfter.bruise).length ? `・臓器の内側の傷み（100 が満タン。言葉にするときは数字を使わず「奥に響いている」など） ${Object.entries(h.victimAfter.bruise).map(([o, v]) => `${o} ${v}`).join('・')}` : '';
          const mind = gauges[seat].say(`${h.victim}|意識`, h.victimAfter.consciousness);
          const stamina = gauges[seat].say(`${h.victim}|スタミナ`, h.victimAfter.stamina);
          line += `${mind ? `。${h.victim}の意識 ${mind}/100` : ''}${stamina ? `。${h.victim}のスタミナ ${stamina}/100` : ''}${bruise}`;
        }
        out.push(line);
      }
      for (const b of breaks) out.push(`- ${fmt(b.t)}s ${b.who}の${b.part}が${b.kind}`);
    }
    const window = tele.samples.filter((s) => s.t >= T - 1 - 1e-6 && s.t <= T + 1e-6);
    if (window.length) {
      const a = window[0], b = window[window.length - 1];
      out.push(`生の情報（直近 1 秒の動き、${fmt(a.t)}〜${fmt(b.t)}s。前 = 相手の方、左右は本人の左右、高さはマットから）:`);
      out.push(`- 2 人の距離 ${b.red.distance} cm（1 秒前 ${a.red.distance} cm）`);
      for (const [name, c] of [[tele.red, 'red'], [tele.blue, 'blue']]) {
        const p0 = a[c], p1 = b[c];
        const inner = [
          p1.technique ? `いまの技: ${p1.technique}` : '', p1.defense ? `守り: ${p1.defense}` : '',
          ((g) => (g ? `スタミナ ${g}/100` : ''))(gauges[seat].say(`${name}|スタミナ`, p1.stamina)),
          analyst ? ((g) => (g ? `意識 ${g}/100` : ''))(gauges[seat].say(`${name}|意識`, p1.consciousness)) : '',
        ].filter(Boolean);
        if (!p1.head) { // 姿勢の記録が無い（番組の記録 tools/feature/bout は距離と体の中だけ。姿勢は画面の画像で見る）
          if (inner.length) out.push(`- ${name}: ${inner.join('、')}`);
          continue;
        }
        const head = p1.head;
        const move = [p1.head[0] - p0.head[0], p1.head[1] - p0.head[1], p1.head[2] - p0.head[2]];
        const words = [];
        if (Math.abs(move[0]) >= 4) words.push(`${move[0] > 0 ? '前へ' : '後ろへ'} ${Math.abs(move[0])}`);
        if (Math.abs(move[1]) >= 4) words.push(`${move[1] > 0 ? '左へ' : '右へ'} ${Math.abs(move[1])}`);
        if (Math.abs(move[2]) >= 4) words.push(`${move[2] > 0 ? '上へ' : '下へ'} ${Math.abs(move[2])}`);
        const fist = (key, label) => {
          const f = p1[key];
          const drop = head[2] - f[2];
          const height = drop < 12 ? '顔の高さ' : drop < 35 ? '胸の高さ' : '下がっている';
          const reach = Math.max(...window.map((s) => s[c][key][0])) - p0[key][0];
          return `${label}は${height}・顔の前 ${f[0] - head[0]} cm${reach >= 15 ? `（この 1 秒でいちばん前へ ${Math.round(reach)} cm 伸びた）` : ''}`;
        };
        const crouch = standing ? standing[c] - p1.pelvisHeight : 0;
        const parts = [
          `頭は腰から前 ${head[0]} cm・高さ ${head[2]} cm${words.length ? `（1 秒で ${words.join('・')} cm 動いた）` : '（ほぼ動かず）'}`,
          fist('leftFist', '左拳'), fist('rightFist', '右拳'),
          `腰の高さ ${p1.pelvisHeight} cm${crouch >= 6 ? `（立った時より ${Math.round(crouch)} cm 沈んでいる）` : ''}`,
          `前傾 ${p1.leanForward}°${Math.abs(p1.leanLeft) >= 8 ? `・${p1.leanLeft > 0 ? '左' : '右'}へ ${Math.abs(p1.leanLeft)}° 傾く` : ''}${Math.abs(p1.facing) >= 25 ? `・相手から ${Math.abs(p1.facing)}° 体が${p1.facing > 0 ? '左' : '右'}を向いている` : ''}`,
          p1.down ? '倒れている' : '',
          ...inner,
        ].filter(Boolean);
        out.push(`- ${name}: ${parts.join('、')}`);
        const lastHit = [...tele.hits].reverse().find((h) => h.t <= T + 1e-6 && corner(h.victim) === c && h.victimAfter && h.victimAfter.lostTotal);
        if (lastHit && Object.keys(lastHit.victimAfter.lostTotal).length) {
          out.push(`  ${name}のこれまでに削れた所: ${Object.entries(lastHit.victimAfter.lostTotal).filter(visible).slice(0, analyst ? 8 : 5).map(([w, n]) => `${w} ${n} セル`).join('・')}`);
        }
      }
    }
    return out.join('\n');
  }

  // 番組の予定（2026-11-17、ユーザーの指定: 秒数の決まった場面は前もって知らせ、どのくらい話すかを決められるように）。
  // その時点で決まっている場面だけ: 試合の前の場面（プログラム・タイトル・選手の比較・第1ラウンド）は始めから、休みの場面
  // （リプレイ・中継の切り替え・傷のアップ・次のラウンド）はラウンドの終わりから、勝敗の画面は決着から決まっている。
  const screens = all.filter(isScreen);
  const breakers = all.filter((e) => ['round_end', 'ko', 'decision'].includes(e.type) && e.for === '実況');
  function knownFrom(e) {
    if (e.prefight) return 0;
    if (e.type === 'round_start' && !all.some((x) => x.type === 'round_end' && x.t < e.t)) return 0;
    const before = breakers.filter((b) => b.t <= e.t + 1e-6);
    return before.length ? before[before.length - 1].t : 0;
  }
  const screenName = (e) => e.type === 'wound_cam' ? `傷のアップ（${e.text.replace(/（アップ）$/, '')}）` : e.text.split(': ')[0]; // 表の中身までは書かない（場面の名前と秒数）
  function scheduleNow() {
    const nowIdx = screens.findLastIndex((e) => e.t <= T + 1e-6);
    const parts = [];
    if (nowIdx >= 0) {
      const cur = screens[nowIdx];
      const next = screens[nowIdx + 1];
      if (next && knownFrom(next) <= T + 1e-6 && cur.type !== 'round_start') parts.push(`いまの場面: ${screenName(cur)}（あと ${fmt(next.t - T)} 秒）`);
    }
    const ahead = screens.filter((e) => e.t > T + 1e-6 && e.t <= T + 40 && knownFrom(e) <= T + 1e-6);
    if (ahead.length) parts.push(`この先: ${ahead.map((e) => `${fmt(e.t)}s ${screenName(e)}`).join(' → ')}`);
    return parts.length ? `番組の予定: ${parts.join('。')}` : '';
  }

  function stateNow(seat) {
    const past = all.filter((e) => e.t <= T + 1e-6 && sees(seat, e) && e.for === '実況');
    const last = (types) => [...past].reverse().find((e) => types.includes(e.type));
    const watching = last(['replay', 'cut', 'round_start', 'ko', 'result']);
    const phaseEvent = last(['round_start', 'round_end', 'ko', 'decision', 'result']);
    const phase = !phaseEvent ? '試合の前' : phaseEvent.type === 'round_start' ? phaseEvent.text.replace('開始', 'の最中') : phaseEvent.type === 'round_end' ? 'ラウンドの間の休み' : '試合の後';
    // 倒れている選手: その選手の最後の「ダウン」「立ち上がり」がダウン（倒れたまま休みや次のラウンドへ入ることもある）。
    const down = [events.red, events.blue].filter((name) => {
      const mine = [...past].reverse().find((e) => (e.type === 'knockdown' || e.type === 'get_up') && e.who === name);
      return mine?.type === 'knockdown';
    });
    const camera = last(['cut', 'camera', 'replay', 'wound_cam', 'wound_zoom', 'round_start']);
    const screen = !camera || camera.type === 'round_start' ? '中継カメラ' : camera.text;
    const hits = past.filter((e) => (e.type === 'hit' || e.type === 'weapon_hit' || e.type === 'touch') && e.t > T - 3).length;
    const plan = scheduleNow();
    // 強い当たりの間隔（ここまでの分だけ）: どれくらいの長さの言葉が、次の当たりまでに入るかの手がかり。
    const strong = past.filter((e) => e.type === 'hit' || e.type === 'weapon_hit');
    const pace = fighting() && strong.length > 2 ? `・強い当たりは、ここまで平均 ${fmt((strong[strong.length - 1].t - strong[0].t) / (strong.length - 1))} 秒に 1 回` : '';
    // ここまでの集計は、手の止まっている時（倒れている・休み・試合の後・映像の見直し）だけ渡す。打ち合いの最中に渡すと、数の読み上げになる。
    const calm = down.length > 0 || phase === 'ラウンドの間の休み' || phase === '試合の後' || (watching && watching.type === 'replay');
    const counted = tele && calm ? memory.tally([events.red, events.blue], tele.hits, fallen, tele.breaks, T) : [];
    const heard = memory.echoes(saidTexts(), names, config.echoCount);
    const open = notebook.open();
    // 同じ問いに何度も戻ると、答えの無い同じやりとりが並ぶ（2026-12-25）。戻った回数を事実として見せ、続けるか片づけるかは話し手が決める。
    const back = (n) => { const k = memory.returned(n, lines.filter((l) => l.start > n.t + 1e-6 && l.start <= T + 1e-6).map((l) => l.said || l.text), names); return k ? `（その後 ${k} 回、この話に戻った）` : ''; };
    const spoke = seats.map((s) => `${s === seat ? 'あなた' : config.seats[s].label} ${Math.round(lines.filter((l) => l.seat === s && l.start <= T + 1e-6).reduce((x, l) => x + (Math.min(l.end, T) - l.start), 0))} 秒`);
    // 倒れた理由は、この席に見えるなら試合の終わりまで見せる。届いた 1 回だけでは、会話を作り直した後の問いに残らず、解説が別の理由を話した（2026-12-25）。
    const talked = (from) => Math.round(lines.filter((l) => l.seat === seat && l.end > from).reduce((x, l) => x + Math.max(0, Math.min(l.end, T) - Math.max(l.start, from)), 0));
    const causes = all.filter((e) => e.type === 'cause' && e.t <= T + 1e-6 && sees(seat, e))
      .filter((e, i, list) => list.findIndex((x) => x.text === e.text) === i) // 見直しの映像で、同じ理由がもう一度届く
      .map((e) => `- ${fmt(e.t)}s ${e.text}（届いてから、あなたが話したのは ${talked(e.t)} 秒）`);
    const kept = [
      causes.length ? `ここまでに倒れた理由（あなたにだけ見える体の記録）:\n${causes.join('\n')}` : '',
      lines.length ? `ここまでに話した時間: ${spoke.join('・')}` : '',
      counted.length ? `ここまでの集計:\n${counted.join('\n')}` : '',
      open.length ? `まだ答えの出ていない、2 人が残した問いと見立て:\n${open.map((n) => `- ${n.n}: ${fmt(n.t)}s ${n.seat === seat ? 'あなた' : config.seats[n.seat].label}「${n.text}」${back(n)}`).join('\n')}` : '',
      heard.length ? `この番組でもう何度も声になった言葉: ${heard.map((w) => `${w.word}（${w.count} 回）`).join('・')}` : '',
    ].filter(Boolean).join('\n');
    return `${kept ? kept + '\n' : ''}いまの様子: ${phase}・倒れている選手: ${down.length ? down.join('、') : 'なし'}・画面: ${screen}・直近 3 秒の打撃 ${hits} 発${pace}\n${plan ? plan + '\n' : ''}${pictures ? `いまの画面（見たければ Read で開ける）: ${rel(frameNow())}` : ''}`.replace(/\n$/, '');
  }

  // 会話を作り直したときの、それまでの流れ（その席に見えた大きな出来事と、ここまでの 2 人の台詞の全部）。
  function recap(seat) {
    const big = all.filter((e) => e.t <= T + 1e-6 && sees(seat, e) && e.for === '実況'
      && ['round_start', 'round_end', 'knockdown', 'get_up', 'fracture', 'severed', 'ko', 'decision'].includes(e.type));
    // 台詞はここまでの全部（自分がもう使った言い回し・もう伝えたことが見えるように。1 試合で数千字）。
    const recent = lines.filter((l) => l.start <= T + 1e-6)
      .map((l) => `- ${fmt(l.start)}s ${l.seat === seat ? 'あなた' : config.seats[l.seat].label}: 「${l.said || l.text}」`);
    return ['（会話が長くなったので、ここで区切り直しました。ここまでの流れ）',
      '大きな出来事:', ...big.map((e) => `- ${fmt(e.t)}s ${e.text}`),
      'ここまでの台詞（全部）:', ...recent].join('\n') + '\n\n';
  }

  // 場面の役目（config.cues: 出来事の種類 → { 席: 一文, until: 終わりの出来事の種類 }）。何を言うかは渡さず、その場面で席が担う役目だけを、
  // 場面が続く間（cue の出来事から until の出来事まで）毎回の問いの、答えの形式の直前に添える。届いた 1 回だけでは、話の途中でパスした後の問いに残らず、
  // 出来事の並びの中に置いても、直後の「マイクが戻りました: 〇〇が…している」に引かれて入場の動作の説明だけになった（2026-11-25、IVF の撮り直し 2 回）。
  function activeCues(seat) {
    const out = [];
    for (const [type, cue] of Object.entries(config.cues || {})) {
      if (cue[seat] && cueActive(type, cue, T) && !out.includes(cue[seat])) out.push(cue[seat]);
    }
    return out;
  }

  function prompt(seat, situation, format) {
    // 席の説明（中継のしくみ・守ること・答え方）は会話の指示（system）として渡す。会話を作り直した最初の問いには、それまでの流れを付ける。
    const first = told[seat].first;
    told[seat].first = false;
    const head = !first && drivers.freshNext(seat) ? recap(seat) : '';
    const news = update(seat);
    const detail = rawNow(seat);
    // 番組の終わりが近いときは、言い切れる長さを添える（何を言うかは渡さない。終わりの台詞が途中で切れた、2026-11-24）。
    const closing = length - T < config.closingSeconds ? `番組はあと ${fmt(length - T)} 秒で終わり、その先は声に出ません。` : '';
    const role = activeCues(seat);
    return `${head}いま ${fmt(T)} 秒（残り ${fmt(length - T)} 秒）。${closing}\n${news ? news + '\n' : ''}${detail ? detail + '\n' : ''}${stateNow(seat)}\n\n${situation}\n\n${role.map((c) => `この場面でのあなたの役目: ${c}\n\n`).join('')}${format}`;
  }

  const FIGHT_FORMAT = '答え: {"action":"speak","now":"…","then":"…",...} か {"action":"pass",...} の JSON だけ。';
  const CALM_FORMAT = 'いまは打ち合いの最中ではありません（画面の様子や表は、視聴者にも見えています）。答え: {"action":"speak","text":"…",...} か {"action":"pass",...} の JSON だけ。';
  // 打ち合いの最中か: ラウンドが始まっていて、誰も倒れておらず、見直しの映像でもない。
  const fighting = () => {
    const seen = all.filter((e) => e.t <= T + 1e-6 && e.for === '実況');
    const stage = [...seen].reverse().find((e) => ['round_start', 'round_end', 'ko', 'decision', 'result', 'replay'].includes(e.type));
    const lying = [events.red, events.blue].some((n) => [...seen].reverse().find((e) => (e.type === 'knockdown' || e.type === 'get_up') && e.who === n)?.type === 'knockdown');
    return stage?.type === 'round_start' && !lying;
  };
  const MIC_SPEAKING_FORMAT = '答え: {"stop":"now|comma|sentence|end","close":null,"action":"speak|pass",...} の JSON だけ（新しく言う言葉は、今の言葉を終えた後から声になる）。';
  const MIC_PLANNED_FORMAT = '答え: 決めたとおりに言うなら {"action":"continue"}、言い直すなら {"action":"speak",...}、やめるなら {"action":"pass",...}。JSON だけ。';
  const REACT_FORMAT = '答え: {"action":"interrupt",...} か {"action":"reply",...} か {"action":"none"} の JSON だけ。';

  // ---- 状態 ----
  const fallen = all.filter((e) => e.type === 'knockdown' && e.for === '実況').map((e) => ({ t: e.t, who: e.who })); // 集計は T までの分だけを数える
  let cur = null; // 話している最中の台詞
  let pending = null; // 相方の割り込み・返事の予定
  let silenceAt = config.silenceSeconds; // 無言でマイクが渡る時刻（Infinity なら渡らない）
  let silenceSeat = 'announcer'; // 無音の警告を次に渡す席（交互）
  const silenceWarnings = []; // 出した無音の警告（transcript に残す）
  const warnedFor = new Map(); // 無音の始まりの時刻 → 警告した回数（同じ無音に聞き続けない）
  // 最後に声が止んだ時刻（誰も話していないとき）。
  const quietSince = () => lines.reduce((m, l) => Math.max(m, l.end), 0);
  // パスのあと、次にマイクが渡る時刻: 待つ秒数（無ければ silenceSeconds）か、無音が maxSilenceSeconds に達する時刻の早い方。
  // 前は実況のパスで「次の出来事まで」待ち、入場や休みの間に 5〜10 秒の無音ができた（2026-11-18）。
  const nextSilence = (wait) => Math.max(T + 0.3, Math.min(T + (wait ?? config.silenceSeconds), quietSince() + config.maxSilenceSeconds));
  const groups = [];
  for (const e of all.filter(isTrigger)) {
    const g = groups[groups.length - 1];
    if (g && e.t - g.t <= config.together) g.events.push(e); else groups.push({ t: e.t, events: [e] });
  }
  let gi = 0;

  // ---- 言葉の終え方（2026-11-17、ユーザーの指定: 言葉の途中で切れると聞き苦しい。どこで終えるかは話し手が大事さを比べて決める） ----
  const PAUSE = LANG.pause;
  const SENTENCE = LANG.sentence;
  // 今の言葉を終えられる所: いま止める（言葉の途中のことがある）・次の区切り・文の終わり・最後まで。時刻は字の割合で見積もる。
  // 声があるなら、文の終わりは次の文の声が始まる所（cuts）から分かる。字の割合の見積もりは 0.5 秒ほどずれ、次の文の頭まで聞こえた。
  function voicedEnd(line, idx) {
    if (!args.voice || !/[。！？!?]$/.test(line.text.slice(0, idx))) return null;
    const next = kittenVoice(args.voice, line.seat, line.text, !!line.excited).cuts[line.text.slice(0, idx).split(/(?<=[。？！?!])/).filter((x) => VOICED.test(x)).length];
    return next ? line.start + next - 0.08 : null;
  }

  function stopOptions(line) {
    const len = Math.max(1, line.text.length);
    const i = Math.min(len, Math.floor(len * Math.min(1, Math.max(0, (T - line.start) / line.full))));
    const at = (idx) => Math.max(T, voicedEnd(line, idx) ?? line.start + (line.full * idx / len));
    const upTo = (re) => { for (let j = i; j < len; j++) if (breakAt(line.text, j, re)) return j + 1; return len; };
    const comma = upTo(PAUSE);
    const sentence = upTo(SENTENCE);
    return {
      now: { idx: i, at: T, words: line.text.slice(0, i) },
      comma: { idx: comma, at: at(comma), words: line.text.slice(0, comma) },
      sentence: { idx: sentence, at: at(sentence), words: line.text.slice(0, sentence) },
      end: { idx: len, at: line.end, words: line.text },
    };
  }

  function stopText(line) {
    const o = stopOptions(line);
    const rows = [`- now: いま止める（「${o.now.words}」で切れる）`];
    if (o.comma.idx < o.end.idx) rows.push(`- comma: 次の区切りまで言う（「${o.comma.words}」、あと ${fmt(o.comma.at - T)} 秒）`);
    if (o.sentence.idx < o.end.idx && o.sentence.idx > o.comma.idx) rows.push(`- sentence: 文の終わりまで言う（「${o.sentence.words}」、あと ${fmt(o.sentence.at - T)} 秒）`);
    rows.push(`- end: 最後まで言う（あと ${fmt(o.end.at - T)} 秒）`);
    return `今の言葉の終え方:\n${rows.join('\n')}`;
  }

  // 相方の言葉の中の区切りが、話し始めから何秒目にあるか（割り込む側が、どこで入るかを決める材料）。
  function pausesOf(line) {
    const len = Math.max(1, line.text.length);
    const at = [];
    for (let j = 0; j < len - 1; j++) if (breakAt(line.text, j, PAUSE)) at.push(`${fmt(line.full * (j + 1) / len)} 秒（「${line.text.slice(Math.max(0, j - 7), j + 1)}」まで）`);
    return at.length ? `言葉の中の区切り: ${at.join('・')}` : '言葉の中に区切りはありません';
  }

  // 重ねて言う短い感嘆（マイクの順番の外。相方の声に重ねて鳴らす）。
  const overlaps = [];
  function addExclaim(seat, r) {
    const text = r && typeof r.exclaim === 'string' ? r.exclaim.trim() : '';
    if (!VOICED.test(text)) return;
    overlaps.push({ seat, start: T, text, excited: true, full: measure(text, seat, true) });
    log.push(`${fmt(T)}s ${seat} の感嘆（重ねて）: 「${text}」`);
  }

  function finish(line, at, cutBy) {
    line.end = at;
    const whole = cutBy && args.voice ? [...line.text].map((_, i) => i + 1).find((i) => Math.abs((voicedEnd(line, i) ?? -9) - at) < 0.15) : 0; // 文の終わりで切った
    line.said = whole ? line.text.slice(0, whole) : cutBy ? spokenPart(line.text, (at - line.start) / (line.full || 1e-6)) : line.text; // 言い終えた台詞は全文（割り算の丸めで 1 字欠けた）
    line.cutBy = cutBy || '';
    line.ended = true;
    log.push(`${fmt(at)}s ${line.seat} の台詞が${cutBy ? cutBy + 'で切れた' : '終わった'}`);
  }

  // 答えを受け取る: 残した問い・見立てを覚え、もう声になった台詞とほとんど同じことを言おうとしていたら、その事実だけを伝えて 1 回聞き直す。
  async function ask(seat, kind, situation, format, mock) {
    let r = await drivers.ask(seat, kind, prompt(seat, situation, format), mock);
    const text = typeof r.text === 'string' ? r.text : '';
    const before = saidTexts().filter((x) => x !== cur?.text);
    const whole = text ? memory.nearest(text, before, spokenNames) : null;
    const part = text ? memory.nearestSentence(text, before, spokenNames) : null;
    const close = whole && whole.score >= config.echoLikeness ? { ...whole, mine: text } : part && part.score >= config.echoSentence ? part : null;
    if (close && text.length >= config.echoLength) {
      log.push(`${fmt(T)}s ${seat} へ聞き直し（近さ ${close.score.toFixed(2)}）: 「${close.mine}」 ≒ 「${close.text}」`);
      const again = `${situation}\n\nあなたが今言おうとした「${close.mine}」は、もう声になった「${close.text}」とほとんど同じです。同じ答えの形で、もう一度決めてください。`;
      r = await drivers.ask(seat, kind, prompt(seat, again, format), mock);
    }
    notebook.take(r, seat, T);
    return r;
  }

  // speaking: 話している最中にマイクが戻ったときの、その台詞。話し手は言い続ける（continue）こともできる。
  async function mic(seat, situation, speaking) {
    if (T >= length - config.gap) return false; // 番組の残りが無い
    const mock = () => mockMic(seat, situation);
    const r = speaking
      ? await ask(seat, 'mic-speaking', situation, MIC_SPEAKING_FORMAT, mock)
      : await ask(seat, 'mic', situation, fighting() ? FIGHT_FORMAT : CALM_FORMAT, mock);
    log.push(`${fmt(T)}s マイク → ${seat}（${situation.split('\n')[0]}）: ${r.action}${r.stop ? ' stop ' + r.stop : ''}${r.close ? ' close 「' + r.close + '」' : ''}${r.text ? ' 「' + r.text + '」' : ''}`);
    if (!(r.action === 'speak' && !speaking)) addExclaim(seat, r);
    if (speaking) {
      // 話し手が選んだ所で今の言葉を終える。区切り・文の終わりまでは言い切り、締めの言葉があれば足す。新しい言葉はその後から。
      const opts = stopOptions(speaking);
      const choice = r.action === 'continue' ? 'end' : opts[r.stop] ? r.stop : r.action === 'speak' ? 'comma' : 'end';
      const o = opts[choice];
      const close = typeof r.close === 'string' && VOICED.test(r.close) ? r.close.trim() : '';
      if (choice === 'now' && !close) {
        finish(speaking, T, '出来事');
        cur = null;
      }
      else {
        const text = o.words + close;
        const endAt = (choice === 'now' ? T : o.at) + (close ? measure(close, seat, speaking.excited) : 0);
        speaking.text = text;
        speaking.said = text;
        speaking.full = Math.max(1e-3, endAt - speaking.start);
        speaking.end = endAt;
        speaking.wrapping = choice !== 'end' || !!close; // 言い切るまでの間に来た出来事は、次に話すときの記録として渡す
      }
      if (r.action === 'speak') {
        if (cur === speaking && speaking.end > T + EPS) {
          pending = { seat, at: speaking.end + config.gap, kind: 'self', reply: r, decidedAt: T };
          return true;
        }
        await start(seat, r);
        return true;
      }
      if (cur === speaking) return true;
    }
    else if (r.action === 'speak') { await start(seat, r); return true; }
    // パスのあとの無言: 待つ秒数を言えばその後に、言わなければ、実況のパスは次の出来事まで・解説のパスは決まりどおり 1 秒で実況へ。
    const wait = typeof r.wait === 'number' && r.wait > 0 ? Math.max(config.silenceSeconds, r.wait) : null;
    if (!cur) silenceAt = nextSilence(wait);
    return false;
  }

  async function start(seat, r) {
    // 予約した秒数（seconds）は話し手の目安で、時間を使うのは言葉の長さ（長さの決まりは無い）。予約で文を途中で切ると、
    // 言い切れない文が並んだ（第1試合の最初の試し）。
    const text = r.text.trim();
    const excited = !!r.excited;
    if (!text) { silenceAt = nextSilence(null); return; }
    const full = measure(text, seat, excited);
    const line = { seat, start: T, full, end: T + full, text, said: text, excited, handTo: r.handTo === 'partner', cutBy: '' };
    lines.push(line);
    cur = line;
    pending = null;
    silenceAt = Infinity;
    // 相方へ、その言葉を伝える（割り込み・返事・何もしない）。
    const partner = other(seat);
    const situation = `${config.seats[seat].label}（${config.seats[seat].name}）が ${fmt(T)} 秒から話し始めました（約 ${fmt(full)} 秒）: 「${text}」\n${pausesOf(line)}`;
    const mock = () => mockReact(partner, line);
    const a = await ask(partner, 'react', situation, REACT_FORMAT, mock);
    log.push(`${fmt(T)}s ${partner} の反応: ${a.action}${a.text ? ' 「' + a.text + '」' : ''}${a.after != null ? ' after ' + a.after : ''}`);
    addExclaim(partner, a);
    if (a.action === 'interrupt') {
      const after = Math.min(Math.max(Number(a.after) || 0, 0.3), Math.max(0.3, full - 0.1));
      pending = { seat: partner, at: T + after, kind: 'interrupt', reply: a, decidedAt: T };
    }
    else if (a.action === 'reply') pending = { seat: partner, at: line.end + config.gap, kind: 'reply', reply: a, decidedAt: T };
  }

  if (config.prepare) await prepare();
  const EPS = 1e-6;
  let guard = 0;
  for (; guard < 2000; guard++) {
    const tg = gi < groups.length ? groups[gi].t : Infinity;
    const te = cur ? cur.end : Infinity;
    const tp = pending ? pending.at : Infinity;
    const ts = !cur && !pending ? silenceAt : Infinity;
    const next = Math.min(tg, te, tp, ts);
    if (next >= length) break;
    if (te <= next + EPS && te <= tg + EPS) { // 言い終えた
      T = te;
      const done = cur;
      finish(done, te, '');
      cur = null;
      if (!pending) {
        // 渡す前に出来事が来るなら、出来事の方でマイクが動く（時計を戻さない）。
        if (done.handTo && tg > te + config.gap) { T = te + config.gap; await mic(other(done.seat), `${config.seats[done.seat].label}がマイクをあなたに渡しました。`); }
        else silenceAt = te + config.silenceSeconds;
      }
      continue;
    }
    if (tg <= next + EPS) { // 出来事
      const g = groups[gi++];
      T = Math.max(T, g.t);
      const text = (s) => g.events.filter((e) => sees(s, e)).map((e) => e.text).join(' / ');
      const call = g.events.some((e) => calls.has(e.type) && sees('announcer', e));
      if (pending && pending.kind === 'reply' && pending.seat === 'commentator' && (!cur || cur.seat === 'announcer') && g.events.every((e) => (config.screenEvents || []).includes(e.type))) {
        // 画面が変わっただけなら、解説がもう決めた返事を取り消さない（変わったことは、話す前に渡して聞き直す）。決着の後は画面が次々に変わり、
        // 解説が用意した「なぜ倒れたか」が 3 回続けて取り消されて、試合の終わりまで声にならなかった（2026-12-25）。
        log.push(`${fmt(T)}s 画面が変わった（${g.events.map((e) => e.type).join('・')}）。解説の返事を待つ`);
        continue;
      }
      if (cur && cur.seat !== 'announcer' && call) {
        // ダウン・決着は実況がコールする: 解説の言葉はそこで切り、実況にマイクを渡す（config.calls）。
        finish(cur, T, '実況のコール');
        cur = null;
        pending = null;
        log.push(`${fmt(T)}s 実況のコールのため解説を切る`);
        await mic('announcer', `出来事が起きました: ${text('announcer')}`);
      }
      else if (cur && cur.wrapping && g.events.some((e) => sees(cur.seat, e))) {
        // 言い切ると決めた言葉の途中: 新しい出来事は、次に話すときの記録として渡す（マイクは動かさない）。
        log.push(`${fmt(T)}s ${cur.seat} は言い切る途中（${g.events.map((e) => e.type).join('・')} は次に渡す）`);
      }
      else if (cur && cur.seat === 'announcer' && g.events.every((e) => (config.announcerFirst || []).includes(e.type))) {
        // 実況が話している最中の当たり: いまの言葉を言い終える（次に話すときの記録として渡す）。相方の返事の予定も残す。当たりのたびに聞き直すと、
        // 言葉が切れ端になり、隣に聞いた所と解説の返事が、声になる前に全部消えた（2026-12-25、解説は第1ラウンドで 1 度も話せなかった）。
        log.push(`${fmt(T)}s 実況は言い終える（${g.events.map((e) => e.type).join('・')} は次に渡す）`);
      }
      else if (cur && cur.seat === 'commentator' && pending && pending.seat === 'announcer' && g.events.every((e) => (config.announcerFirst || []).includes(e.type))) {
        log.push(`${fmt(T)}s 実況はもう次に話すと決めている（${g.events.map((e) => e.type).join('・')} は、話す前に渡す）`);
      }
      else if (cur && cur.seat === 'commentator' && g.events.some((e) => sees('announcer', e)) && g.events.every((e) => (config.announcerFirst || []).includes(e.type))) {
        // 解説が話している最中の当たり: 解説にマイクを戻すと、解説が当たりの報告を始めて、2 人とも同じ仕事になった（2026-12-25）。
        // 本物の放送席と同じく、報告する役の実況に、割り込むか、解説に言い終えさせるかを聞く。
        const speaking = cur;
        const said = spokenPart(speaking.text, (T - speaking.start) / speaking.full);
        const r = await ask('announcer', 'mic', `相方が「${speaking.text}」と話しています（いま「${said}」まで）。その最中に出来事がありました: ${text('announcer')}\n話すなら speak（相方がいまの文を言い終えた所で、あなたの声になります）、最後まで話してもらうなら pass。`, FIGHT_FORMAT, () => ({ action: 'pass' }));
        log.push(`${fmt(T)}s 解説の話の最中の当たり: 実況は ${r.action}`);
        addExclaim('announcer', r);
        // 入るのは、いまの文の終わり。聞かれた解説が、答えの 1 語目で何度も切られていた（2026-12-25）。ダウンと決着は今までどおりその場で入る。
        if (r.action === 'speak') {
          const o = stopOptions(speaking).sentence;
          pending = { seat: 'announcer', at: o.idx >= speaking.text.length ? speaking.end + config.gap : o.at, kind: 'reply', reply: r, decidedAt: T };
        }
      }
      else if (cur && g.events.some((e) => sees(cur.seat, e))) {
        const holder = cur.seat;
        const speaking = cur;
        pending = null; // 出来事が起きたので、相方の割り込み・返事の予定は取り消す
        const said = spokenPart(speaking.text, (T - speaking.start) / speaking.full);
        await mic(holder, `話している途中で出来事が起きたので、マイクがあなたに戻りました: ${text(holder)}\nあなたは「${speaking.text}」のうち「${said}」まで言ったところです。\n${stopText(speaking)}`, speaking);
      }
      else if (cur) {
        // 話している人には見えない出来事（解説だけに見える体の中など）: 見えた側に割り込む機会。
        const seat = other(cur.seat);
        const speaking = cur;
        if (pending && pending.kind !== 'self') pending = null; // 出来事が起きたので、前に決めた割り込み・返事は取り消す（話し手が言い切った後の言葉は残す）
        const r = await ask(seat, 'mic', `相方が話している最中に、あなたにだけ見える出来事がありました: ${text(seat)}\n割り込むなら speak（相方の言葉はそこで切れます）、待つなら pass。`, fighting() ? FIGHT_FORMAT : CALM_FORMAT, () => ({ action: 'pass' }));
        log.push(`${fmt(T)}s ${seat} だけに見える出来事: ${r.action}`);
        addExclaim(seat, r);
        if (r.action === 'speak') { finish(speaking, T, `${config.seats[seat].label}の割り込み`); cur = null; await start(seat, r); }
      }
      else {
        pending = null;
        const seat = g.events.some((e) => sees('announcer', e)) ? 'announcer' : 'commentator';
        await mic(seat, `出来事が起きました: ${text(seat)}`);
      }
      continue;
    }
    if (tp <= next + EPS) { // 相方の割り込み・返事
      const p = pending;
      pending = null;
      T = Math.max(T, p.at);
      if (cur) { finish(cur, T, `${config.seats[p.seat].label}の割り込み`); cur = null; }
      // 話し終わってから返す返事は、決めてから声に出すまでに試合が進んでいたら（その席に見える出来事があった・
      // replyFreshSeconds より古い）、言う前にもう一度聞く。古い返事が数秒遅れて流れ、映像とずれた（2026-11-17、ユーザーの指摘）。
      const since = all.filter((e) => e.t > p.decidedAt && e.t <= T + 1e-6 && sees(p.seat, e) && isTrigger(e));
      if (p.kind === 'reply' && (since.length > 0 || T - p.decidedAt > config.replyFreshSeconds)) {
        const situation = `${fmt(p.decidedAt)} 秒に、あなたは相方が話し終わったら「${p.reply.text}」と返すと決めました。いま声に出せます（決めてから ${fmt(T - p.decidedAt)} 秒たちました）。`;
        const r = await ask(p.seat, 'mic-planned', situation, MIC_PLANNED_FORMAT, () => ({ action: 'continue' }));
        log.push(`${fmt(T)}s ${p.seat} の返事を聞き直した: ${r.action}${r.text ? ' 「' + r.text + '」' : ''}`);
        addExclaim(p.seat, r);
        if (r.action === 'continue') await start(p.seat, p.reply);
        else if (r.action === 'speak') await start(p.seat, r);
        else silenceAt = nextSilence(null);
        continue;
      }
      await start(p.seat, p.reply);
      continue;
    }
    T = Math.max(T, ts); // 無言
    silenceAt = Infinity;
    const since = quietSince();
    const quiet = T - since;
    const warned = warnedFor.get(since) || 0;
    if (quiet >= config.maxSilenceSeconds - 1e-3 && warned >= 2) {
      log.push(`${fmt(T)}s 無音の警告に 2 席ともパス（台本の後に埋める）`);
    }
    else if (quiet >= config.maxSilenceSeconds - 1e-3) {
      warnedFor.set(since, warned + 1);
      // 無音が長い: 台本を組む側から警告して、埋める台詞を書かせる（席は交互。パスされたら、もう片方へ）。
      const seat = silenceSeat;
      silenceSeat = other(seat);
      silenceWarnings.push({ from: since, to: T, seconds: quiet, seat, when: '進行中' });
      log.push(`${fmt(T)}s 無音の警告（${fmt(quiet)} 秒）→ ${seat}`);
      await mic(seat, pacing.silenceWarning({ from: since, to: T, seconds: quiet }));
    }
    else await mic('announcer', `${fmt(quiet)} 秒、誰も話していません。`);
  }
  if (guard >= 2000) console.warn('ループの上限に達しました（中継が途中で止まった）');
  if (cur) finish(cur, length, '番組の終わり');

  // ---- 台本 ----
  // 途中で切れた台詞は、切れるまでの枠（次の台詞まで）にしか置けない。切れ端を単独で読み上げると読み出しの間のぶん枠より長く、
  // 声入れで次の台詞が 1〜3 秒ずつ押し出された（v2）。切れた台詞は読み上げて測り、枠に収まる所まで字を縮める。
  // 言い出してすぐ切れた切れ端（minSaid 字未満: 「意」「ディエ」）と、縮めても収まらない台詞は声に出さない（記録 transcript.md には残る）。
  function fitted(l) {
    if (l.end >= length - 1e-3 && (l.cutBy || l.start + measure(l.text, l.seat, l.excited) > length)) return wholeSentences(l);
    if (!l.cutBy) return l.said;
    if (l.cutBy === '次の台詞') { // 無音を埋めた台詞は、言い切れる文までにする。1 文も入らなければ区切りまで
      const parts = [...l.text].map((_, i) => i + 1).filter((i) => i < l.text.length && i >= LANG.minSaid && breakAt(l.text, i - 1, LANG.pause)).reverse().map((i) => l.text.slice(0, i));
      return wholeSentences(l, l.end) || parts.find((t) => measure(t, l.seat, l.excited) <= l.end - l.start) || '';
    }
    const slot = l.end - l.start - config.gap;
    let text = l.said;
    while (text.length >= LANG.minSaid && measure(text, l.seat, l.excited) > slot) text = text.slice(0, Math.floor(text.length * 0.8));
    return text;
  }
  // 番組の終わりで切れる台詞は、割り込んだ相手がいないので、切れ端は言いさしでなく途切れた音に聞こえた（「ご覧いただき、ありがとうござ」、
  // 2026-11-24 物理 90 の番組）。番組の終わりまでに言い切れる文（。！？ で終わる所）までにし、1 文も入らなければ声に出さない。
  function wholeSentences(l, until = length) {
    const slot = until - l.start - config.gap;
    const ends = [...l.text.matchAll(LANG.sentenceAll)].filter((m) => breakAt(l.text, m.index, LANG.sentence)).map((m) => m.index + 1).reverse();
    return ends.map((i) => l.text.slice(0, i)).find((t) => measure(t, l.seat, l.excited) <= slot) || '';
  }
  // ---- 残った無音を埋める（2026-11-18、ユーザーの指定: 2 秒以上の無音を作らない） ----
  // 進行中に警告しても、切れた台詞を枠に縮めた・短すぎて捨てた台詞のぶん、声に出る台本には無音が残ることがある。
  // 声に出る長さで無音を探し（pacing.findSilences）、maxSilenceSeconds 以上なら、その頭の時刻で「ここで N 秒の無音があります」と
  // 警告して埋める台詞を書かせる（席は交互。埋まらなかった無音は transcript と標準エラーに残す）。
  const stoppedVoice = (l) => !!args.voice && !!l.cutBy && l.cutBy !== '次の台詞' && l.end < length - 1e-3; // 全文の声を途中で絞って使う台詞
  const voiced = () => lines.map((l) => ({ l, text: fitted(l) })).filter((x) => x.text.trim().length >= LANG.minSaid)
    .map(({ l, text }) => ({ start: l.start, end: stoppedVoice(l) ? l.end : l.start + (text === l.text ? l.full : measure(text, l.seat, l.excited)) }));
  for (const gap of pacing.findSilences(voiced(), length, config.maxSilenceSeconds)) {
    if (gap.to - gap.from - (2 * config.gap) < 0.6) continue; // 台詞を置く隙間が無い
    const seat = silenceSeat;
    silenceSeat = other(seat);
    T = gap.from + config.gap;
    const warning = pacing.silenceWarning(gap);
    silenceWarnings.push({ ...gap, seat, when: '台本の後' });
    const r = await drivers.ask(seat, 'mic', prompt(seat, warning, fighting() ? FIGHT_FORMAT : CALM_FORMAT), () => mockMic(seat, warning));
    log.push(`${fmt(T)}s 台本に残った無音の警告（${fmt(gap.seconds)} 秒）→ ${seat}: ${r.action}${r.text ? ' 「' + r.text + '」' : ''}`);
    if (r.action !== 'speak' || !r.text || !r.text.trim()) continue;
    const text = r.text.trim();
    const excited = !!r.excited;
    const full = measure(text, seat, excited);
    const slotEnd = gap.to - config.gap;
    lines.push({ seat, start: T, full, end: Math.min(T + full, slotEnd), text, said: text, excited, handTo: false, cutBy: T + full > slotEnd ? '次の台詞' : '', ended: true });
  }
  const leftover = pacing.findSilences(voiced(), length, 2.0);
  for (const g of leftover) console.warn(`${key}: ${fmt(g.from)}〜${fmt(g.to)} 秒に ${fmt(g.seconds)} 秒の無音が残りました`);

  const out_lines = lines.map((l) => ({ l, text: fitted(l) })).filter((x) => x.text.trim().length >= LANG.minSaid)
    // 途中で遮られた台詞は、切れた所までを読み直すと別の読みになる（「離れて待」）。全文の声と、遮られた秒を渡し、使う側がそこで絞る。
    .map(({ l, text }) => ({ at: round1(l.start), speaker: l.seat, text, excited: l.excited,
      ...(stoppedVoice(l) ? { text: l.said, stopped: round2(l.end - l.start), whole: kittenVoice(args.voice, l.seat, l.text, !!l.excited) } : {}) }))
    .concat(overlaps.map((o) => ({ at: round1(o.start), speaker: o.seat, text: o.text, excited: true, overlap: true })))
    .map((x) => (args.voice ? { ...x, voice: kittenVoice(args.voice, x.speaker, x.text, !!x.excited) } : x))
    .sort((a, b) => a.at - b.at);
  const extras = { style: 'prospective', useDraft: false, placed: true, speakers, lines: out_lines };
  const extrasPath = pictures ? path.join(out, `${key}.extras.json`) : path.join(work, 'extras.json');
  fs.writeFileSync(extrasPath, JSON.stringify(extras, null, 2) + '\n');
  // 声に出た台詞（切れた所まで）。学習のデータで、呼び出しの答えのうち実際に声になった所を見る。
  fs.writeFileSync(path.join(work, 'lines.json'), JSON.stringify(lines.map((l) => ({ seat: l.seat, start: round1(l.start), end: round1(l.end), text: l.text, said: l.said, cutBy: l.cutBy || '', excited: !!l.excited }))
    .concat(overlaps.map((o) => ({ seat: o.seat, start: round1(o.start), end: round1(o.start), text: o.text, said: o.text, cutBy: '', excited: true, overlap: true }))), null, 1) + '\n');
  const transcript = [
    `# ${events.bout || key} 2 エージェントのプロスペクティブ制（${args.driver}・${args.model}）`, '',
    `呼び出し ${drivers.n} 回、台詞 ${out_lines.length}（実況 ${out_lines.filter((l) => l.speaker === 'announcer').length}・解説 ${out_lines.filter((l) => l.speaker === 'commentator').length}）、話した時間 ${fmt(lines.reduce((s, l) => s + (l.end - l.start), 0))} / ${fmt(length)} 秒`, '',
    '## 台詞', '', ...lines.map((l) => ({ t: l.start, s: `- ${fmt(l.start)}–${fmt(l.end)}s ${config.seats[l.seat].label}: 「${l.said}」${l.cutBy ? `（${l.cutBy}で切れた）` : ''}` }))
      .concat(overlaps.map((o) => ({ t: o.start, s: `- ${fmt(o.start)}s ${config.seats[o.seat].label}（重ねて）: 「${o.text}」` })))
      .sort((a, b) => a.t - b.t).map((x) => x.s), '',
    '## 残した問いと見立て', '', ...(notebook.notes.length ? notebook.notes.map((n) => `- ${n.n}: ${fmt(n.t)}s ${config.seats[n.seat].label}「${n.text}」${n.done === undefined ? '（答えが出ないまま）' : `（${fmt(n.done)}s に片づいた）`}`) : ['- なし']), '',
    '## 無音の警告', '', ...(silenceWarnings.length ? silenceWarnings.map((w) => `- ${fmt(w.from)}〜${fmt(w.to)}s（${fmt(w.seconds)} 秒、${w.when}）→ ${config.seats[w.seat].label}`) : ['- なし']),
    ...(leftover.length ? ['', '残った 2 秒以上の無音:', ...leftover.map((g) => `- ${fmt(g.from)}〜${fmt(g.to)}s（${fmt(g.seconds)} 秒）`)] : []), '',
    '## マイクの動き', '', ...log.map((x) => `- ${x}`), '',
  ].join('\n');
  fs.writeFileSync(path.join(work, 'transcript.md'), transcript);
  drivers.close();
  console.log(`${key}: 呼び出し ${drivers.n} 回・台詞 ${out_lines.length} → ${rel(extrasPath)}・${rel(path.join(work, 'transcript.md'))}`);
}

// ---- 決まった答え（仕組みの確かめ用） ----
function mockMic(seat, raw) {
  const situation = raw;
  if (situation.includes('秒の無音があります')) return { action: 'speak', text: seat === 'announcer' ? 'ここで両選手の経歴を振り返っておきましょう。' : 'この間に、作戦を整理しておきたいですね。' };
  if (seat === 'announcer' && situation.startsWith('出来事')) {
    const what = situation.split(': ').slice(1).join(': ').split(' / ')[0];
    return { action: 'speak', seconds: 3, text: what.slice(0, 30) + '。', excited: /ダウン|ノックアウト/.test(what), handTo: /ラウンド終了/.test(what) ? 'partner' : null };
  }
  if (seat === 'commentator' && situation.includes('マイクをあなたに渡しました')) return { action: 'speak', text: 'そうですね、ここまでは互角の流れです。' };
  if (situation.includes('戻りました') && !/ダウン|ノックアウト|ラウンド/.test(situation.split('\n')[0])) return { stop: 'comma', action: 'pass' };
  if (situation.includes('戻りました') && /ダウン/.test(situation.split('\n')[0])) return { stop: 'now', close: 'あっと！', action: 'speak', text: 'ダウンです！', excited: true };
  if (situation.includes('戻りました')) return { action: 'speak', text: situation.split(': ').slice(1).join(': ').slice(0, 20) + '！', excited: true };
  return { action: 'pass', wait: 4 };
}

function mockReact(seat, line) {
  if (seat === 'commentator' && /ダウン/.test(line.text)) return { action: 'interrupt', after: 0.8, text: '効いていますね。', exclaim: 'おお！' };
  if (seat === 'commentator' && /入った/.test(line.text)) return { action: 'reply', text: 'いい当たりでした。' };
  return { action: 'none' };
}

async function run() {
  try { await main(); }
  catch (e) {
    openDrivers.forEach((d) => d.close());
    if (!(e instanceof CacheMismatch)) throw e;
    // 問いが変わった: 記録を脇へ寄せて、頭から聞き直す。
    const args = parseArgs(process.argv.slice(2));
    const card = readJson(path.resolve(repo, args.card));
    const cache = path.join(workDir(path.resolve(repo, card.out), args), 'calls.jsonl');
    fs.renameSync(cache, cache + '.' + Date.now() + '.old');
    console.warn(`${e.message}: 前の記録を脇へ寄せて、頭から聞き直します`);
    await main();
  }
}

run().then(() => process.exit(0), (e) => { console.error(e.message); process.exit(1); });
