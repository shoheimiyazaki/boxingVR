#!/usr/bin/env node
// オフラインの実況の学習のデータを集める（docs/plans/OFFLINE_COMMENTARY_PLAN.md §3.2）。
//
//   node tools/commentary/corpus/collect.js --card tools/commentary/corpus/cards/pilot-20.json [--parallel 3] [--driver cli|mock] [--model haiku]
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

  // 1. 出来事と生の記録（CPU を使うので 1 本ずつ）。
  const ready = [];
  for (const [i, b] of card.bouts.entries()) {
    const key = `b${i + 1}`;
    const events = path.join(out, `${key}.events.json`);
    if (!fs.existsSync(events) || !fs.existsSync(path.join(out, `${key}.telemetry.json`))) {
      const code = await run(arena, ['video', '--tv', 'on', '--facecam', 'on', '--render', 'off',
        '--rounds', String(b.rounds ?? card.rounds ?? 3), '--break', String(b.break ?? card.break ?? 20), '--org', b.org ?? card.org ?? 'wvc',
        '--event', b.event ?? card.event ?? 'ファイトナイト', '--bout', b.bout ?? `第${i + 1}試合`,
        '--red-char', b.red, '--blue-char', b.blue, '--seed', String(b.seed), '--out', path.join(out, `${key}.mp4`)], path.join(out, `${key}.arena.log`));
      if (code !== 0 || !fs.existsSync(events)) { console.error(`${since()} ${key}: 試合を回せません（${key}.arena.log）`); continue; }
    }
    console.log(`${since()} ${key}: 出来事 ${b.red} 対 ${b.blue}（${b.org ?? card.org ?? 'wvc'}、種 ${b.seed}）`);
    ready.push(key);
  }

  // 2. LLM の中継（画像なし）。parallel 本ずつ。止まった試合は 1 回だけやり直す（記録の答えを使うので止まった所から）。
  const queue = [...ready];
  const failed = [];
  async function worker() {
    while (queue.length) {
      const key = queue.shift();
      const log = path.join(out, `${key}.prospective.log`);
      let code = 1;
      for (let attempt = 0; attempt < 2 && code !== 0; attempt++) {
        code = await run('node', [path.join(repo, 'tools', 'tvshow', 'prospective', 'run.js'), '--card', cardPath, '--bout', key,
          '--driver', args.driver, '--model', args.model, '--vision', 'state'], log);
      }
      console.log(`${since()} ${key}: 中継 ${code === 0 ? '済み' : `止まった（${key}.prospective.log）`}`);
      if (code !== 0) failed.push(key);
    }
  }
  await Promise.all(Array.from({ length: Math.max(1, Number(args.parallel)) }, worker));

  // 3. 呼び出しと状態の組。
  const code = await run(arena, ['commentarycorpus', '--dir', out, '--vision', 'state'], path.join(out, 'corpus.log'));
  console.log(`${since()} 学習のデータ: ${code === 0 ? path.join(card.out, 'corpus-state.jsonl') : '作れません（corpus.log）'}${failed.length ? `。止まった試合: ${failed.join(' ')}` : ''}`);
  process.exit(code === 0 && !failed.length ? 0 : 1);
}

main().catch((e) => { console.error(e.message); process.exit(1); });
