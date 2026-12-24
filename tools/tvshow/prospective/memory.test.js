// node --test tools/tvshow/prospective/memory.test.js
'use strict';
const test = require('node:test');
const assert = require('node:assert/strict');
const { tally, Gauge, echoes, nearest, nearestSentence, returned, Notebook } = require('./memory');

test('集計はその時刻までの分だけで、見直しの映像の当たりは数えない', () => {
  const hits = [
    { t: 1, attacker: 'A', victim: 'B', region: 'みぞおち' },
    { t: 2, attacker: 'A', victim: 'B', region: 'あご' },
    { t: 3, attacker: 'A', victim: 'B', region: '構えた腕', blocked: true },
    { t: 4, attacker: 'A', victim: 'B', region: 'あご', replay: true },
    { t: 9, attacker: 'A', victim: 'B', region: 'あご' }, // まだ起きていない
  ];
  const [a, b] = tally(['A', 'B'], hits, [{ t: 2.5, who: 'B' }, { t: 8, who: 'B' }], [], 5);
  assert.match(a, /当てた 2 発（頭 1）/);
  assert.match(a, /止められた 1 発/);
  assert.match(b, /当てた 0 発.*倒れた 1 回/);
});

test('スタミナ・意識は、大きく変わったときだけ渡す', () => {
  const g = new Gauge(20);
  assert.equal(g.say('A', 95), null); // 満タンに近い始まり
  assert.equal(g.say('A', 80), null);
  assert.equal(g.say('A', 70), '70（前に伝えたときは 95）');
  assert.equal(g.say('A', 60), null);
  assert.equal(g.say('B', 40), '40');
});

test('何度も声になった言葉を数える（名前は除く）', () => {
  const said = ['ドミトリーのスタミナが落ちた', 'スタミナがほぼ空だ', 'またスタミナです', 'ドミトリーが前へ', 'ドミトリーだ'];
  assert.deepEqual(echoes(said, ['ドミトリー'], 3), [{ word: 'スタミナ', count: 3 }]);
});

test('ほとんど同じ台詞は近く、違う台詞は遠い', () => {
  const said = ['スタミナがほぼ空ですね。', '右がみぞおちに入った！'];
  assert.ok(nearest('スタミナ、ほぼ空ですね。', said).score > 0.6);
  assert.ok(nearest('もう一度左から入り直します。', said).score < 0.4);
  assert.equal(nearest('はじめの一言', []), null);
});

test('別の報告に付け足した同じ問いも、文どうしで比べて見つける', () => {
  const said = ['右が腹に入りました。佐伯さん、この打ち終わりは、再戦のときと同じ隙に見えますか。'];
  const next = '今度は左ジャブが返りました。佐伯さん、あの打ち終わりも、再戦のときと同じ隙に見えますか。';
  const found = nearestSentence(next, said);
  assert.ok(found.score > 0.7, String(found.score));
  assert.match(found.mine, /再戦/);
  assert.ok(nearestSentence('ヨアンドリが下がって、ロープを背負いました。', said).score < 0.4);
});

test('残した問いの話に何回戻ったかを数える', () => {
  const note = { text: 'ドミトリーの打ち終わりに隙は出るか（再戦と同じ形か）' };
  const said = ['この打ち終わりは、再戦のときと同じ隙に見えますか。', '打ち終わりの隙は、まだ出ていません。', '右のアッパーが、あごに入りました。', 'ドミトリーが前へ出ます。'];
  assert.equal(returned(note, said, ['ドミトリー']), 2);
});

test('問いと見立ては、話し手が片づけるまで残る', () => {
  const n = new Notebook();
  n.take({ open: '立てるのか' }, 'announcer', 3);
  n.take({ open: '左の戻りが遅い' }, 'commentator', 4);
  n.take({ settle: 1 }, 'announcer', 9);
  assert.deepEqual(n.open().map((x) => x.text), ['左の戻りが遅い']);
  n.take({}, 'announcer', 10);
  n.take({ settle: [2] }, 'announcer', 10);
  assert.equal(n.open().length, 0);
});

test('同じ 2 人の名前が出るだけの、別の当たりの報告は、近いとしない', () => {
  const said = ['エドガーの剣がコンラートの頭に入りました'];
  const names = ['エドガー', 'コンラート'];
  assert.ok(nearestSentence('コンラートの剣はエドガーの肩へ。', said, names).score < 0.6);
  assert.ok(nearestSentence('コンラートの剣がエドガーの腹に入った！', said, names).score < 0.6);
  assert.ok(nearestSentence('エドガーの剣が、コンラートの頭に入りました。', said, names).score > 0.6);
});
