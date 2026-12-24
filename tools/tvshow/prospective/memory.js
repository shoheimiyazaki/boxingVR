// 2 人の話し手の「覚え」（run.js から使う。node --test tools/tvshow/prospective/memory.test.js で確かめる）。
//
// 話の中身（何が大事か・何を話すか）は話し手が決める（docs/LLM_CONTENT.md §1「誘導しない」）。ここが渡すのは事実だけ:
//   tally     ここまでに起きたことの数（当てた・受けられた・倒れた・壊れた。その時刻までの分だけ）
//   Gauge     スタミナ・意識は、前に伝えてから大きく変わったときだけ渡す（毎回渡すと、毎回それを読み上げた。2026-12-25）
//   echoes    ここまでに何度も声になった言葉と、その回数
//   nearest   言おうとしている言葉と、もう声になった台詞の近さ（ほとんど同じなら 1 回だけ聞き直す）
//   Notebook  話し手が自分で残した問い・見立て。答えが出るまで、毎回の問いに付いてくる（問いを立てて答え合わせをする話の筋は、ここから生まれる）
'use strict';

const BLOCKED = /ガード|腕|肘|ひじ|肩|手/;
const HEAD = /頭|あご|顎|顔|目|鼻|こめかみ|おでこ|額|頬|首|耳/;

/** T 秒までの集計の行。hits は {t, attacker, victim, region|zone}、downs は {t, who, up}、breaks は {t, who, part, kind}。映像で見直している当たり（replay）は数えない。 */
function tally(names, hits, downs, breaks, T, since = 0) {
  const inside = (x) => !x.replay && x.t > since - 1e-6 && x.t <= T + 1e-6;
  const out = [];
  for (const name of names) {
    const mine = hits.filter((h) => inside(h) && h.attacker === name);
    const where = (h) => h.region || h.zone || '';
    const clean = mine.filter((h) => !(h.blocked ?? BLOCKED.test(where(h))));
    const parts = new Map();
    for (const h of clean) parts.set(where(h), (parts.get(where(h)) || 0) + 1);
    const top = [...parts].sort((a, b) => b[1] - a[1]).slice(0, 5).map(([w, n]) => `${w} ${n}`).join('・');
    const fell = downs.filter((d) => inside(d) && d.who === name).length;
    const broken = breaks.filter((b) => inside(b) && b.who === name).map((b) => `${b.part}（${b.kind}）`);
    out.push(`- ${name}: 当てた ${clean.length} 発（頭 ${clean.filter((h) => HEAD.test(where(h))).length}）${top ? `、場所は ${top}` : ''}。相手の腕や肩で止められた ${mine.length - clean.length} 発。倒れた ${fell} 回${broken.length ? `。壊れた所: ${broken.join('・')}` : ''}`);
  }
  return out;
}

/** 量（0〜100）を、前に伝えた値から step 以上変わったときだけ渡す。席と選手と量ごとに覚える。 */
class Gauge {
  constructor(step) { this.step = step; this.last = new Map(); }

  /** 渡すなら「70（前に伝えたときは 95）」、渡さないなら null。 */
  say(key, value) {
    if (typeof value !== 'number') return null;
    const before = this.last.get(key);
    if (before !== undefined && Math.abs(before - value) < this.step) return null;
    if (before === undefined && value >= 100 - this.step) { this.last.set(key, value); return null; } // 満タンは初めの状態なので言わない
    this.last.set(key, value);
    return before === undefined ? `${value}` : `${value}（前に伝えたときは ${before}）`;
  }
}

/** 中身のある語（漢字・カタカナの 2 字以上の続きと、「打ち終わり」のような 2 つの動詞をつないだ語）。選手と放送席の名前は除く。 */
function words(text, names) {
  let s = text;
  for (const n of names) for (const p of [n, ...n.split(/[・\s]/)]) if (p.length > 1) s = s.split(p).join(' ');
  return new Set(s.match(/[一-龯々][ちりいみきしえけせてれめ][一-龯々]+[ぁ-ん]?|[一-龯々]{2,}|[ァ-ヶー]{2,}/g) || []);
}

/** 声になった台詞のうち min 個以上に出た語 [{word, count}]（多い順、上から most 個）。 */
function echoes(texts, names, min, most = 6) {
  const count = new Map();
  for (const t of texts) for (const w of words(t, names)) count.set(w, (count.get(w) || 0) + 1);
  return [...count].filter(([, n]) => n >= min).sort((a, b) => b[1] - a[1]).slice(0, most).map(([word, n]) => ({ word, count: n }));
}

const pairs = (s) => { const t = s.replace(/[\s、。！？!?…「」・]/g, ''); const out = new Map(); for (let i = 0; i + 1 < t.length; i++) { const p = t.slice(i, i + 2); out.set(p, (out.get(p) || 0) + 1); } return out; };

/** いちばん近い、もう声になった台詞 {text, score}（score は 2 字の組の重なり、0〜1）。無ければ null。 */
function nearest(text, said, names = []) {
  // 選手の名前は比べない: 同じ 2 人の名前が出るだけで、別の当たりの報告が「同じ台詞」になった（2026-12-25）。
  const bare = (s) => names.reduce((x, n) => x.split(n).join(''), s);
  const a = pairs(bare(text));
  const size = (m) => [...m.values()].reduce((x, y) => x + y, 0);
  let best = null;
  for (const s of said) {
    const b = pairs(bare(s));
    let both = 0;
    for (const [p, n] of a) both += Math.min(n, b.get(p) || 0);
    const score = (2 * both) / Math.max(1, size(a) + size(b));
    if (!best || score > best.score) best = { text: s, score };
  }
  return best;
}

/** 台詞を文に分ける（10 字より短い合いの手は比べても意味が無いので除く）。 */
const sentences = (s) => (s.match(/[^。！？!?]+[。！？!?]?/g) || []).map((x) => x.trim()).filter((x) => x.length > 10);

/** 台詞の中の 1 文ずつを、もう声になった文と比べて、いちばん近い組 {text, mine, score}。当たりの報告に同じ問いを付け足した台詞は、全文どうしでは似て見えない。 */
function nearestSentence(text, said, names = []) {
  const old = said.flatMap(sentences);
  let best = null;
  for (const mine of sentences(text)) {
    const n = nearest(mine, old, names);
    if (n && (!best || n.score > best.score)) best = { ...n, mine };
  }
  return best;
}

/** 残した問い・見立ての話に、その後何回戻ったか（書き残した言葉の 2 字の組のうち share 以上が出てくる台詞の数）。 */
function returned(note, said, names, share = 0.2) {
  let s = note.text;
  for (const n of names) for (const p of [n, ...n.split(/[・\s]/)]) if (p.length > 1) s = s.split(p).join('');
  const own = [...pairs(s).keys()];
  return said.filter((t) => { const p = pairs(t); return own.filter((x) => p.has(x)).length >= Math.max(3, own.length * share); }).length;
}

/** 話し手が残した問い・見立て。残すのも、答えが出たと決めるのも話し手。 */
class Notebook {
  constructor() { this.notes = []; }

  take(reply, seat, t) {
    if (!reply) return;
    const settled = Array.isArray(reply.settle) ? reply.settle : [reply.settle];
    for (const n of settled) { const note = this.notes.find((x) => x.n === Number(n)); if (note) note.done = t; }
    if (typeof reply.open === 'string' && reply.open.trim()) this.notes.push({ n: this.notes.length + 1, t, seat, text: reply.open.trim() });
  }

  open() { return this.notes.filter((x) => x.done === undefined); }
}

module.exports = { tally, Gauge, echoes, nearest, nearestSentence, returned, words, Notebook };
