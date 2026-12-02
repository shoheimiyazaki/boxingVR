"""足の置き方の式の比べ（1 軸の線形倒立振子 LIPM、押された後の踏み直し）。

使い方: py -3 tools/gait-spike/placement_compare.py

支え足 p の上で重心 x は ẍ = ω² (x − p)。1 歩（T 秒）の後に、遊脚を着地点 p' へ置いて支えを替える。
式 A（本体の Footwork）: p' = x + g · v / ω（骨盤の捕捉点。g = 1 が捕捉点そのもの。不感帯・見越しは省く）。
式 B（SIMBICON）: p' = x + L · (θ0 + cd · d + cv · v)（d = 重心 − 支え足）。
着地点は重心から届く距離 R までに切る。比べるのは、押された速さごとに止まれるか・何歩で止まるか・足を R まで伸ばし切るか。
"""
import math

G = 9.81
H = 0.45          # 重心の高さ [m]
L = 0.50          # 脚の長さ [m]
T = 0.25          # 1 歩の時間 [s]（Footwork の踏み出し 0.17〜0.34 秒の中ほど）
R = 0.55 * L      # 重心から着地点までの届く距離（Footwork の MaxSpread 級）
W = math.sqrt(G / H)


def advance(r, v):
    c, s = math.cosh(W * T), math.sinh(W * T)
    return r * c + (v / W) * s, r * W * s + v * c


def run(rule, v0):
    """支え足の上（r = 0）で速さ v0 を受けた状態から、毎歩着地点を決める。止まるまでの歩数・最大の足の伸び・切られた歩数を返す。"""
    r, v = 0.0, v0
    far = 0.0
    clipped = 0
    for step in range(1, 41):
        r, v = advance(r, v)           # 着地の瞬間: 重心は支え足から r、速さ v
        want = rule(r, v)              # 重心から見た着地点（前が正）
        if abs(want) > R:
            clipped += 1
            want = math.copysign(R, want)
        far = max(far, abs(want))
        r = -want                      # 新しい支え足から見た重心の位置
        if abs(r) < 0.03 and abs(v) < 0.05:
            return step, far, clipped
        if abs(r) > 3.0 or abs(v) > 10.0:
            return None, far, clipped  # 発散
    return None, far, clipped


rules = {
    "A footwork  g=1.0": lambda r, v: 1.0 * v / W,
    "A footwork  g=0.5": lambda r, v: 0.5 * v / W,
    "B simbicon spike (cd .178 cv .073 θ0 .077)": lambda r, v: L * (0.077 + 0.178 * r + 0.073 * v),
    "B simbicon paper (cd .5 cv .2 θ0 0)": lambda r, v: L * (0.5 * r + 0.2 * v),
    "B simbicon paper scaled to L=0.9 (cd .5 cv .2)": lambda r, v: 0.9 * (0.5 * r + 0.2 * v),
}

print(f"ω = {W:.2f} 1/s, 1/ω = {1 / W:.3f} s, step {T} s, reach {R:.3f} m")
print("v0 [m/s]  " + "".join(f"| {name[:34]:34s}" for name in rules))
for v0 in (0.3, 0.6, 1.0, 1.5, 2.0):
    cells = []
    for rule in rules.values():
        steps, far, clipped = run(rule, v0)
        cells.append(f"{'diverge' if steps is None else str(steps) + ' steps'}, max {far:.2f} m, clip {clipped}")
    print(f"{v0:8.1f}  " + "".join(f"| {c:34s}" for c in cells))

print()
print("線形の利得（重心から着地点 = a · d + b · v）:")
print(f"  A: a = 0, b = g / ω = {1 / W:.3f} s")
print(f"  B spike: a = {L * 0.178:.3f}, b = {L * 0.073:.3f} s, 定数 {L * 0.077:.3f} m")
print(f"  B paper (L = {L}): a = {L * 0.5:.3f}, b = {L * 0.2:.3f} s")
