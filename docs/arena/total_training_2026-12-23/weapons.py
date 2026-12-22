"""武器のファイター（jin 以外の 5 人）へ、ジンで育てた守りと「先に届く技」を 1 人ずつ比べる。duel.py・fists.py の道具を使う。

py -3 weapons.py screen  [--who ...] [--n 12]    種 12001〜、武器の相手 5 人
py -3 weapons.py confirm [--n 40]                1 位だけを、使っていない種 32001〜 で比べ直す（武器の相手は 6 人しかいないので相手は同じ）

決まり（結果を見る前に書いた。後から変えない）: 選抜の順位と採用の基準は fists.py と同じ（与ダメ − 被ダメ の差の 95 % 区間が 0 より上、かつ 勝ち − 負け の点推定が 0 以上）。
守りの受けの回数は表に出ないので、採る案は strikes.py の前後の表で受け・パリーが減っていないことも見る。
"""
import concurrent.futures as cf, json, os, statistics as st, sys
import duel
from fists import HARM, WIN, paired
WHO = ['konrad', 'edgar', 'sean', 'daichi', 'hikaru']; FOES = ['jin'] + WHO; OUT = 'E:/repos/ClaudeProjects/vgv-media/total-training/weapons'
SPECS = ['read', 'beat05', 'beat20', 'read+meet', 'read+legs', 'read+meet+legs', 'read+meet+legs+beat05', 'app6', 'rest07', 'ctr']


def main():
    mode, a = sys.argv[1], sys.argv[2:]; o = {a[i][2:]: a[i + 1] for i in range(0, len(a), 2)}; os.makedirs(OUT, exist_ok=True); os.makedirs(duel.MEDIA, exist_ok=True)
    home = duel.ssh('echo %USERPROFILE%').stdout.strip(); bin_, sha = duel.deploy(home, o.get('rev', 'HEAD')); f = f'{OUT}/screen.json'
    old = json.load(open(f, encoding='utf-8')) if os.path.exists(f) else {}; who = o['who'].split(',') if 'who' in o else WHO
    n, seed = (int(o.get('n', 12)), 12001) if mode == 'screen' else (int(o.get('n', 40)), 32001)
    jobs = [(w, s) for w in who for s in (['-'] + SPECS if mode == 'screen' else ['-', old[w]['spec']] if old.get(w, {}).get('z', 0) >= 1 else [])]

    def one(j):
        w, s = j; r = duel.run({'who': w, 'opp': ','.join(x for x in FOES if x != w), 'n': str(n), 'seed': str(seed), 'seconds': '60', 'parallel': o.get('parallel', '8')}, home, bin_, sha, s, s)
        if r[2]: print(w, s, r[2], flush=True)
        return {k: duel.me(v, w) for k, v in r[1].items()} if r[1] else None
    R = {}
    with cf.ThreadPoolExecutor(int(o.get('slots', 3))) as ex:
        for (w, s), r in zip(jobs, ex.map(one, jobs)): R.setdefault(w, {})[s] = r
    for w, V in R.items():
        ref = V['-']; row = []
        if not ref: continue
        for s, r in V.items():
            if s != '-' and r: (m, e), (wm, we) = paired(ref, r, HARM), paired(ref, r, WIN); row.append((m / e if e else 0, s, m, e, wm, we))
        row.sort(key=lambda x: -x[0])
        if mode == 'screen' and row: old[w] = {'z': row[0][0], 'spec': row[0][1]}
        for z, s, m, e, wm, we in row:
            print(f'{w:7} {s:22} 差し引き {st.mean(map(HARM, ref.values())):+6.1f} {m:+6.1f} ({m - 1.96 * e:+.1f}〜{m + 1.96 * e:+.1f}) 勝ち−負け {st.mean(map(WIN, ref.values())):+.2f} {wm:+.2f} ({wm - 1.96 * we:+.2f}〜{wm + 1.96 * we:+.2f}) n={len(ref)} z={z:+.1f}' + (' 採用' if mode == 'confirm' and m - 1.96 * e > 0 and wm >= 0 else ''), flush=True)
    if mode == 'screen': json.dump(old, open(f, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)


if __name__ == '__main__': main()
