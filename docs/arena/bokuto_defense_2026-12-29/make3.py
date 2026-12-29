"""選抜 3 の案: 今の選手に、頭を覆ってから打つ技（cover.py）を足す: make3.py <出力>。cN = 今の技の重みの合計に対する、新しい技の重みの割合（c50 = 半分、c80 = 8 割）、only = 自分の技はこれだけ。"""
import json, pathlib, sys, cover
O = pathlib.Path(sys.argv[1])
for f in cover.FIGHTERS:
    w = f['id']; n = f['moves'][-1][2]['id']; own = {m['id']: k for k, _, m in f['moves'][:-1]}; total = sum(own.values()); c = O / w; c.mkdir(parents=True, exist_ok=True); g = cover.cand(cover.fighter(f, 0))
    form = {n: g['weaponBot']['Forms'][n]}; (c / 'now.json').write_text('{"weaponBot": {}}', encoding='utf8')
    for name, W in {'c50': {**own, n: total}, 'c80': {**own, n: total * 4}, 'only': {**{k: .05 for k in own}, n: total}}.items():
        (c / f'{name}.json').write_text(json.dumps({'weaponBot': {'TechniqueWeights': W, 'Forms': form}, 'flows': g['flows'][-1:]}, ensure_ascii=False), encoding='utf8')
