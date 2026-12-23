"""拳のファイターの教育（守る割合・返し・間合い・手数・離れ際）を 1 人ずつ鍛える。duel.py の道具で、教科書と自分の教育を足した今の値から 1 項目ずつ動かした案を作る。

py -3 fists.py screen  [--who a,b,...] [--n 8]   選抜: 1 人 9 案、相手 4 人、種 21001〜 → vgv-media/total-training/fists/screen.json
py -3 fists.py confirm [--n 40]                  確かめ: 選抜の 1 位だけを、使っていない種 31001〜 と、選抜にいなかった相手 4 人とで基準と比べ直す

         [--who a] [--seed 51001] [--foes a,b,...]   もう一度の確かめ: 採用の印が付いた人だけ、さらに別の種と相手 8 人（15 人を同時に調べると、偶然で 1 人くらい通る確率が約 3 割あるので足した。基準は同じ）

決まり（結果を見る前に書いた。後から変えない）:
  選抜の順位 = 1 試合あたりの（与ダメ − 被ダメ）の、基準との対の差 ÷ その標準誤差。1 位が 1 未満なら、その選手は案なし。
  採用 = 確かめで、（与ダメ − 被ダメ）の差の 95 % 区間が 0 より上、かつ（勝ち − 負け）の差の点推定が 0 以上。どちらかでも欠ければ今の教育のまま。
"""
import concurrent.futures as cf, json, math, os, statistics as st, sys
import duel
FISTS = 'abel-navarrete akira albert anan-inthasorn andre-bishop daniyar-seitkali dmitri gaston ivan-escobedo joao marcus mauricio-villegas narong prasert-rattanakul ramon ren sipho-van-wyk taeyun takumi-ishiguro ulugbek-nazarov vikram yoandry'.split()
SCREEN = ['marcus', 'dmitri', 'joao', 'albert', 'vikram']; FRESH = ['ivan-escobedo', 'taeyun', 'narong', 'yoandry', 'gaston']   # 自分がいれば飛ばして先頭から 4 人
DEFAULT = {'Aggression': 0.5, 'HeadMovement': 0.4, 'DefenseRate': 0.55, 'CounterRate': 0.5, 'ExitAfterCombo': 0.4, 'AttackRange': 0.909}
OUT = 'E:/repos/ClaudeProjects/vgv-media/total-training/fists'; BOTS = f'{duel.ROOT}/games/MiniRing'
load = lambda p: json.load(open(p, encoding='utf-8-sig'))


def style(who):
    f = load(f'{BOTS}/Characters/roster/{who}/fighter.json'); t = load(f'{BOTS}/Bots/{f["textbook"]}.json')
    return {**DEFAULT, **{k: v for k, v in (t.get('Style') or t.get('style') or t).items() if k in DEFAULT}, **{k: v for k, v in (f['education'].get('style') or {}).items() if k in DEFAULT}}


def options(who):
    s = style(who); up = lambda k, d, hi: {k: round(min(hi, s[k] + d), 3)}; r = lambda f: {'AttackRange': round(min(1.249, max(0.666, s['AttackRange'] * f)), 4)}
    c = {'守り+': up('DefenseRate', .15, .85), '守り-': {'DefenseRate': round(max(.1, s['DefenseRate'] - .15), 3)}, '返し+': up('CounterRate', .3, 1), '頭+': up('HeadMovement', .2, 1),
         '手数+': up('Aggression', .25, 1), '離れ+': up('ExitAfterCombo', .3, 1), '近く': r(.9), '遠く': r(1.1), '守り返し+': up('DefenseRate', .15, .85) | up('CounterRate', .3, 1)}
    return {k: v for k, v in c.items() if any(abs(v[x] - s[x]) > 0.02 for x in v)}


def bouts(who, foes, n, seed, patch, home, bin_, sha, par):
    o = {'who': who, 'opp': ','.join([f for f in foes if f != who][:4 if len(foes) == 5 else len(foes)]), 'n': str(n), 'seed': str(seed), 'seconds': '60', 'parallel': str(par)}
    _, r, err = duel.run(o, home, bin_, sha, 'x', {who: {'style': patch}} if patch else {})
    if err: print(who, patch, err, flush=True)
    return {k: duel.me(v, who) for k, v in r.items()} if r else None


def paired(a, b, f):
    d = [f(b[k]) - f(a[k]) for k in sorted(a) if k in b]; m = st.mean(d); e = st.stdev(d) / math.sqrt(len(d)) if len(d) > 1 else 0; return m, e
HARM = lambda x: x['与ダメ'] - x['被ダメ']; WIN = lambda x: x['勝ち'] - x['負け']


def main():
    mode, a = sys.argv[1], sys.argv[2:]; o = {a[i][2:]: a[i + 1] for i in range(0, len(a), 2)}; os.makedirs(OUT, exist_ok=True); os.makedirs(duel.MEDIA, exist_ok=True)
    home = duel.ssh('echo %USERPROFILE%').stdout.strip(); bin_, sha = duel.deploy(home, o.get('rev', 'HEAD')); par, slots = int(o.get('parallel', 8)), int(o.get('slots', 3))
    if mode == 'screen':
        who = o['who'].split(',') if 'who' in o else FISTS; n, seed, foes = int(o.get('n', 8)), 21001, SCREEN; jobs = [(w, k, p) for w in who for k, p in ({'今': {}} | options(w)).items()]
    else:
        pick = load(f'{OUT}/screen.json'); n, seed, foes = int(o.get('n', 40)), int(o.get('seed', 31001)), o['foes'].split(',') if 'foes' in o else FRESH; who = o['who'].split(',') if 'who' in o else pick; jobs = [(w, k, p) for w, v in pick.items() if v['z'] >= 1 and w in who for k, p in (('今', {}), (v['name'], v['patch']))]
    R = {}
    with cf.ThreadPoolExecutor(slots) as ex:
        for (w, k, p), r in zip(jobs, ex.map(lambda j: bouts(j[0], foes, n, seed, j[2], home, bin_, sha, par), jobs)): R.setdefault(w, {})[k] = (p, r)
    best = {}
    for w, V in R.items():
        ref = V['今'][1]
        if not ref: continue
        row = []
        for k, (p, r) in V.items():
            if k == '今' or not r: continue
            (m, e), (wm, we) = paired(ref, r, HARM), paired(ref, r, WIN); row.append((m / e if e else 0, k, p, m, e, wm, we))
        row.sort(key=lambda x: -x[0])
        if mode == 'screen' and row: best[w] = {'z': row[0][0], 'name': row[0][1], 'patch': row[0][2]}
        for z, k, p, m, e, wm, we in row:
            ok = ' 採用' if mode == 'confirm' and m - 1.96 * e > 0 and wm >= 0 else ''
            print(f'{w:20} {k:6} 差し引き {st.mean(map(HARM, ref.values())):+6.1f} {m:+6.1f} ({m - 1.96 * e:+.1f}〜{m + 1.96 * e:+.1f}) 勝ち−負け {st.mean(map(WIN, ref.values())):+.2f} {wm:+.2f} ({wm - 1.96 * we:+.2f}〜{wm + 1.96 * we:+.2f}) n={len(ref)} z={z:+.1f}{ok}', flush=True)
    if mode == 'screen': old = load(f'{OUT}/screen.json') if os.path.exists(f'{OUT}/screen.json') else {}; json.dump(old | best, open(f'{OUT}/screen.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)


if __name__ == '__main__': main()
