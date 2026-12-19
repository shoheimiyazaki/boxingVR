#!/usr/bin/env node
// オフラインの実況の学習のデータを集める（docs/plans/OFFLINE_COMMENTARY_PLAN.md §3.2）。
//
//   node tools/commentary/corpus/collect.js --card tools/commentary/corpus/cards/pilot-20.json [--parallel 3] [--sim 1] [--driver cli|codex|mock] [--model haiku]
//
// 札の試合ごとに: 描かずに試合を回して出来事と生の記録を作る（video --render off）→ LLM の中継を画像なしで回す
// （tools/tvshow/prospective/run.js --vision state、席 2 つ）→ 全部そろったら、呼び出しと状態の組を書く（commentarycorpus）。
// 試合は種で決まる（同じ版・同じ種なら同じ試合）。もう出来事があれば作り直さず、呼び出しの記録（calls.jsonl）があれば続きから聞く。
//
// 札: { "out": "...", "rounds": 3, "break": 20, "bouts": [ { "red": "jin", "blue": "konrad", "org": "wvc", "seed": 101 }, ... ] }
// 試合の id は bN（1 から）。種は scout で選ばない（盛り上がった試合だけを集めると、状態の偏りが出る）。
'use strict';
const fs = require('fs');
const path = require('path');
const { spawn } = require('child_process');

const repo = path.resolve(__dirname, '..', '..', '..');
const arena = path.join(repo, 'games', 'MiniRing.Arena', 'bin', 'Release', 'net10.0', process.platform === 'win32' ? 'miniring-arena.exe' : 'miniring-arena');

function parseArgs(argv) {
  const args = { parallel: '3', driver: 'cli', model: 'haiku' };
  for (let i = 0; i < argv.length; i += 2) {
    if (!argv[i].startsWith('--') || i + 1 >= argv.length) throw new Error(`引数が読めません: ${argv[i]}`);
    args[argv[i].slice(2)] = argv[i + 1];
  }
  if (!args.card) throw new Error('--card <札> を渡してください');
  return args;
}

// Codex の 5 時間枠がこの割合を超えたら、次の試合を始める前に枠が戻るまで待つ（ほかの作業に枠を残す）。
const CODEX_WINDOW_LIMIT = 85;

/** Codex の 5 時間枠の使用率（tools/codex-usage.sh。最後に Codex を動かした時点の値）。読めなければ null。 */
function codexWindowUsed() {
  const r = require('child_process').spawnSync('bash', [path.join(repo, 'tools', 'codex-usage.sh')], { encoding: 'utf8' });
  const m = /primary: 使用 ([\d.]+)% .*リセット (\d+)\/(\d+) (\d+):(\d+)/.exec(r.stdout || '');
  if (!m) return null;
  // 値は最後に Codex を動かした時点の物なので、リセットの時刻を過ぎていれば枠は戻っている。
  const now = new Date();
  const reset = new Date(now.getFullYear(), Number(m[2]) - 1, Number(m[3]), Number(m[4]), Number(m[5]));
  return now > reset ? 0 : Number(m[1]);
}

async function waitForCodexWindow() {
  for (;;) {
    const used = codexWindowUsed();
    if (used === null || used < CODEX_WINDOW_LIMIT) return;
    console.log(`Codex の 5 時間枠 ${used}% — 戻るまで 10 分ずつ待ちます`);
    await new Promise((r) => setTimeout(r, 600000));
  }
}

/** 同時に n 本までしか走らせない口。 */
function slots(n) {
  let free = n;
  const waiting = [];
  return async (job) => {
    if (free > 0) free--; else await new Promise((r) => waiting.push(r));
    try { return await job(); } finally { const next = waiting.shift(); if (next) next(); else free++; }
  };
}

function run(cmd, cmdArgs, log) {
  return new Promise((resolve) => {
    const p = spawn(cmd, cmdArgs, { cwd: repo, env: { ...process.env, CLAUDECODE: '' } });
    const out = fs.createWriteStream(log, { flags: 'a' });
    p.stdout.pipe(out);
    p.stderr.pipe(out);
    p.on('close', (code) => { out.end(); resolve(code); });
  });
}

async function main() {
  const args = parseArgs(process.argv.slice(2));
  const cardPath = path.resolve(repo, args.card);
  const card = JSON.parse(fs.readFileSync(cardPath, 'utf8'));
  const out = path.resolve(repo, card.out);
  fs.mkdirSync(out, { recursive: true });
  // 古いビルドの arena で学習のデータを作ると、いまの状態の型と違う物が混ざる（2026-12-18 に一度起きた）。毎回ビルドしてから使う。
  if (args.driver !== 'mock' || !fs.existsSync(arena)) {
    const code = await run('dotnet', ['build', 'games/MiniRing.Arena', '-c', 'Release', '-v', 'q', '-nologo'], path.join(out, 'build.log'));
    if (code !== 0) throw new Error(`arena をビルドできません（${path.join(out, 'build.log')}）`);
  }
  const started = Date.now();
  const since = () => `${Math.round((Date.now() - started) / 1000)}s`;

  // 1 と 2 を流れ作業で: 試合ができた順に LLM の中継へ渡す（200 試合で、全部の試合を待ってから中継を始めると数時間むだになる）。
  // 試合は CPU を使うので sim 本ずつ（既定 1。RAM の少ない PC で増やさない）、中継は parallel 本ずつ。
  const simSlots = slots(Math.max(1, Number(args.sim ?? 1)));
  const llmSlots = slots(Math.max(1, Number(args.parallel)));
  const failed = [];
  async function bout(b, i) {
    const key = `b${i + 1}`;
    const events = path.join(out, `${key}.events.json`);
    if (!fs.existsSync(events) || !fs.existsSync(path.join(out, `${key}.telemetry.json`))) {
      const code = await simSlots(() => run(arena, ['video', '--tv', 'on', '--facecam', 'on', '--render', 'off',
        '--rounds', String(b.rounds ?? card.rounds ?? 3), '--break', String(b.break ?? card.break ?? 20), '--org', b.org ?? card.org ?? 'wvc',
        '--event', b.event ?? card.event ?? 'ファイトナイト', '--bout', b.bout ?? `第${i + 1}試合`,
        '--red-char', b.red, '--blue-char', b.blue, '--seed', String(b.seed), '--out', path.join(out, `${key}.mp4`)], path.join(out, `${key}.arena.log`)));
      if (code !== 0 || !fs.existsSync(events)) { console.error(`${since()} ${key}: 試合を回せません（${key}.arena.log）`); failed.push(key); return; }
    }
    console.log(`${since()} ${key}: 出来事 ${b.red} 対 ${b.blue}（${b.org ?? card.org ?? 'wvc'}、種 ${b.seed}）`);
    // 止まった試合は 1 回だけやり直す（記録の答えを使うので止まった所から）。
    const code = await llmSlots(async () => {
      const log = path.join(out, `${key}.prospective.log`);
      let c = 1;
      for (let attempt = 0; attempt < 2 && c !== 0; attempt++) {
        if (args.driver === 'codex') await waitForCodexWindow();
        c = await run('node', [path.join(repo, 'tools', 'tvshow', 'prospective', 'run.js'), '--card', cardPath, '--bout', key,
          '--driver', args.driver, '--model', args.model, '--vision', 'state'], log);
      }
      return c;
    });
    console.log(`${since()} ${key}: 中継 ${code === 0 ? '済み' : `止まった（${key}.prospective.log）`}`);
    if (code !== 0) failed.push(key);
  }
  await Promise.all(card.bouts.map(bout));

  // 3. 呼び出しと状態の組。
  // 先生が Codex なら、記録は prospective-state-<モデル> にあり、学習のデータも別のファイルに出す（混ぜるのは比べた後）。
  const teacher = args.driver === 'codex' ? ['--teacher', args.model] : [];
  const code = await run(arena, ['commentarycorpus', '--dir', out, '--vision', 'state', ...teacher], path.join(out, `corpus${teacher.length ? '-' + args.model : ''}.log`));
  console.log(`${since()} 学習のデータ: ${code === 0 ? path.join(card.out, 'corpus-state.jsonl') : '作れません（corpus.log）'}${failed.length ? `。止まった試合: ${failed.join(' ')}` : ''}`);
  process.exit(code === 0 && !failed.length ? 0 : 1);
}

main().catch((e) => { console.error(e.message); process.exit(1); });
