const test = require('node:test');
const assert = require('node:assert');
const fs = require('fs');
const path = require('path');
const { parse } = require('./orgs');

test('行の途中の注釈を落とし、文字列の中の // は残す', () => {
  assert.deepStrictEqual(parse('{\n  // 全部が注釈の行\n  "a": 1, // 途中の注釈\n  "url": "https://x/y"\n}'), { a: 1, url: 'https://x/y' });
});

test('いまの団体のファイルが全部読める', () => {
  const dir = path.join(__dirname, '..', '..', '..', 'games', 'MiniRing.Arena', 'Orgs');
  for (const f of fs.readdirSync(dir).filter((x) => x.endsWith('.json'))) assert.ok(parse(fs.readFileSync(path.join(dir, f), 'utf8')), f);
});
