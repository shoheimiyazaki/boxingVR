"""視点で見せるリプレイ（IVF）: 体の中の図・線の図・計器は使わず、リングの中の 2 人の目と、寄りのスローと、外から見える傷で見せる。

題材（facts.py が選んだ物）は同じで、見せ方と、語りに渡す事実だけを差し替える。
  close  パンチの寄り（打つ前からの横と、当たる所への寄り）
  eyes   打たれた側の目線 → 打った側の目線
  fall   倒れる瞬間（本人の目線 → 外から）
  mark   外から見える傷（打たれる前と後を、左右に並べる）
"""
import numpy as np

import shots as SH
import skins
import tv as TV
from edit import H, W, decode
from facts import FOE, Facts, spot
from fight import on_head, where

SLOW, CLOSE, SEEN, FELL = .12, .05, .14, .4  # 横から・寄り・一人称・倒れる所の速さ
LEAST = {"close": 9.0, "eyes": 9.0, "fall": 7.0, "mark": 7.0}  # 画面 1 つの短い方の長さ [s]
ROOM = {"close": 11, "eyes": 14, "fall": 11, "mark": 9}  # 語りの目安の長さ [s]
HANDS = {"left": "左", "right": "右"}


# ---- 測る ----
def striking(f, x):
    """当てた手（left・right）。当たった点に近い方。"""
    p = np.array(x["main"]["at"], float)
    return min(("left", "right"), key=lambda k: float(np.linalg.norm(f.place(x["by"], k, x["t"]) - p)))


def launch(f, x, hand):
    """打ち始めの時刻: 当たる前へさかのぼって、手が自分の胸に対して前へほとんど動いていなかった所（長くて .6 秒前）。"""
    t, p = f.path(x["by"], hand, x["t"] - .6, x["t"])
    _, c = f.path(x["by"], "chest", x["t"] - .6, x["t"])
    n = min(len(p), len(c))
    if n < 10:
        return x["t"] - .3
    way = np.array(x["main"]["at"], float) - p[0]
    way /= max(1e-6, float(np.linalg.norm(way)))
    speed = ((p[:n] - c[:n])[6:] - (p[:n] - c[:n])[:-6]) @ way * 40  # 1/40 s の間の、当たる点へ向かう速さ [m/s]
    i = len(speed) - 1 - int(np.argmax(speed[::-1] > 1.0))  # 当たる直前に止まって見える所は飛ばす
    while i > 0 and speed[i] > .6:
        i -= 1
    return float(t[i])


def seen_from(f, who, point, t):
    """who の目から見た点の向き (右が正の角度, 上が正の角度) [度]。正面は相手の胸の方。"""
    eye = np.array(f.place(who, "head", t), float)
    ahead = np.array(f.place(FOE[who], "chest", t), float) - eye
    ahead[1] = 0
    ahead /= max(1e-6, float(np.linalg.norm(ahead)))
    right = np.array([-ahead[2], 0, ahead[0]])
    d = np.array(point, float) - eye
    return float(np.degrees(np.arctan2(d @ right, d @ ahead))), float(np.degrees(np.arctan2(d[1], np.hypot(d @ right, d @ ahead))))


def side_word(az, el):
    """パンチの来た向き。"""
    if el < -35:
        return "視界の下の方"
    return "ほぼ正面" if abs(az) < 15 else f"{'右' if az > 0 else '左'}の{'斜め前' if abs(az) < 45 else '視界の端'}"


def busy(f, who, t):
    """その時 who が自分のパンチを出している途中だったか（手が胸から前へ毎秒 2 m より速く動いている）。"""
    for hand in HANDS:
        _, p = f.path(who, hand, t - .12, t)
        _, c = f.path(who, "chest", t - .12, t)
        n = min(len(p), len(c))
        if n > 4:
            d = (p[:n] - c[:n])
            ahead = np.array(f.place(FOE[who], "chest", t), float) - f.place(who, "chest", t)
            if float((d[-1] - d[0]) @ (ahead / max(1e-6, float(np.linalg.norm(ahead))))) > .2:
                return hand
    return None


def standing(f, who, t):
    return not any(d["who"] == who and d["t"] - .2 <= t < (d["up"] or 1e9) + .5 for d in f.b.downs)


def in_the_way(p, eye, chest, hands):
    """腕が、カメラ（eye）から見たい所（p）への視線にいちばん近づく距離（m）。腕は胸から手までの線の、先の側で見る。"""
    line = eye - p
    gaps = []
    for h in hands:
        for u in (.5, .65, .8, 1):
            q = chest + (h - chest) * u - p
            gaps.append(float(np.linalg.norm(q - line * np.clip(q @ line / (line @ line), 0, 1))))
    return min(gaps)


def clear(f, who, head, a, z):
    """a〜z のうち、見たい所（頭か胴）への視線を自分の腕がいちばんふさいでいない、立っている時刻。無ければ None。"""
    best = None
    for t in np.arange(a, z, .1):
        if standing(f, who, t):
            p = np.array(f.place(who, "head", t), float) if head else (np.array(f.place(who, "chest", t), float) + f.place(who, "pelvis", t)) / 2
            ahead = np.array(f.place("blue" if who == "red" else "red", "chest", t), float) - p  # カメラは相手の側、正面から寄る
            ahead[1] = 0
            eye = p + ahead / max(.01, float(np.linalg.norm(ahead))) * (.62 if head else 1.35)
            gap = in_the_way(p, eye, np.array(f.place(who, "chest", t), float), [np.array(f.place(who, h, t), float) for h in HANDS])
            if best is None or gap > best[0]:
                best = (gap, float(t))
    return best and best[1]


def skin_lost(f, who, a, z):
    """a から z の間に、外から見て皮膚の削れた部位 [(名, 失った割合)]。"""
    out = []
    for (side, part, lr), w in f.wounds.items():
        if side == who:
            old, new = w.at(a), w.at(z)
            gone = (old["skin"] - new["skin"]) / max(1, new["skin0"])
            if gone > .004:
                out.append((where(part, lr), float(gone)))
    return sorted(out, key=lambda r: -r[1])


# ---- 題材 ----
def main_blow(f, t):
    """題材の中心の 1 発: 当たりの題材はその当たり、重なって効いた題材は、倒れる前の 6 秒でいちばん効いた胴への当たり。"""
    if t["kind"] == "blow":
        return min((x for x in f.blows if x["by"] == t["by"]), key=lambda x: abs(x["t"] - t["t"]))
    body = [x for x in f.blows if x["to"] == t["to"] and not on_head(x) and x["t"] <= t["t"]]
    return max([x for x in body if x["t"] > t["t"] - 6] or body[-1:], key=lambda x: x["winded"] + x["core"][0] - x["core"][1])


def retell(f, t):
    """題材を、視点で見せる題材に替える。使えない種類（失血など）はそのまま返す。"""
    if t["kind"] not in ("blow", "breath", "fold"):
        return t
    x = main_blow(f, t)
    to, by, n = x["to"], x["by"], f.names
    if t["name"].startswith("r"):  # 休みのリプレイは、そのラウンドの終わりまでを知っている
        t = t | {"until": f.rounds[f.round_of(t["t"])][0]}
    elif t["name"].startswith("end"):
        t = t | {"until": f.end}
    G, hand = Facts(), striking(f, x)
    a = launch(f, x, hand)
    head = on_head(x)
    # 寄り
    close = [G.add(f"{f.when(x['t'], '、開始から')}。{n[by]}の{x['tool']}が、{n[to]}の{spot(x)}に当たった")]
    if .05 < x["t"] - a < .55:
        close.append(G.add(f"打ち始めてから当たるまで、およそ {x['t'] - a:.1f} 秒"))
    before = [y for y in f.blows if y["by"] == by and y["to"] == to and 0 < x["t"] - y["t"] < 1.2 and y is not x]
    if before:
        close.append(G.add("その直前に、" + "、".join(f"{y['tool']}を{spot(y)}へ" for y in before[-2:]) + "当てている"))
    elif t["kind"] != "blow":
        t = t | {"since": max(t["since"], f.rounds[0][0])}  # 入場の 8 秒を数えない
        body = [y for y in f.blows if y["to"] == to and t["since"] <= y["t"] <= t["t"] and not on_head(y)]
        close.append(G.add(("ここまで、試合を通して" if t["t"] - t["since"] > 60 else f"倒れるまでの {t['t'] - t['since']:.0f} 秒に") + f"、{n[by]}は{n[to]}の胴へ {len(body)} 発当てている。これは、倒れる前のいちばん大きな 1 発"))
    # 目線
    az, el = seen_from(f, to, f.place(by, hand, x["t"] - .08), x["t"] - .08)
    eyes = [G.add(f"{n[to]}から見ると、{HANDS[hand]}のグローブは{side_word(az, el)}から来た")]
    own = busy(f, to, x["t"])
    if own:
        eyes.append(G.add(f"その時、{n[to]}も自分の{HANDS[own]}を打ちに出ている途中だった"))
    guard = min(HANDS, key=lambda h: float(np.linalg.norm(f.place(to, h, x["t"]) - np.array(x["main"]["at"], float))))
    far = float(np.linalg.norm(f.place(to, guard, x["t"]) - np.array(x["main"]["at"], float))) * 100
    eyes.append(G.add(f"当たった所から、{n[to]}のいちばん近い手（{HANDS[guard]}）まで {far:.0f} センチ" + ("。すぐそばにあったが、間に合っていない" if far < 25 else "。守る手は、そこに無かった")))
    other = "left" if hand == "right" else "right"
    keep = float(np.linalg.norm(f.place(by, other, x["t"]) - f.place(by, "head", x["t"]))) * 100
    eyes.append(G.add(f"{n[by]}から見ると、打たなかった方の{HANDS[other]}手は、自分の顔から {keep:.0f} センチの所" + ("。顔の前に残している" if keep < 35 else "。顔から離れている")))
    beats = [{"name": "close", "facts": close, "shows": "パンチを、横からのスローで 1 回、続けて、グローブが当たる所への寄りの超スローで 1 回"},
             {"name": "eyes", "facts": eyes, "shows": f"一人称。初めに、打たれた{n[to]}の目から見た同じパンチ。次に、打った{n[by]}の目から見た同じパンチ"}]
    # 倒れたか、残った傷か
    down = next((d for d in f.b.downs if d["who"] == to and (abs(d["t"] - t["t"]) < .1 if t["kind"] != "blow" else x["t"] - .05 <= d["t"] <= x["t"] + 6) and d["t"] <= t["until"] + .1), None)
    out = {"view": True, "chain": [], "hand": hand, "x": x["t"], "head": head}
    if down:
        gap = down["t"] - x["t"]
        rows = [G.add(f"この 1 発の {gap:.1f} 秒後に、{n[to]}は倒れた" if gap > .3 else f"当たってすぐ、{n[to]}は倒れた")]
        up = down["up"] if down["up"] and down["up"] <= t["until"] else None
        lost = down["up"] is None and "COUNT" in f.finish
        rows.append(G.add(f"{up - down['t']:.0f} 秒後に立ち上がった" if up else "10 カウントの間に立ち上がれなかった" if lost and t["until"] >= f.end - .1 else "カウントが始まった"))
        mind = f.mind(to, down["t"] + .3)["consciousness"]
        rows.append(G.add("倒れた時、意識ははっきりしている。頭でなく、体が動かない" if mind > .7 else "倒れた時、意識はもうほとんど無い" if mind < .2 else "倒れた時、意識はぼんやりしている"))
        beats.append({"name": "fall", "facts": rows, "shows": f"倒れる瞬間。初めは{n[to]}の目線のままで床が近づき、次に外からのスロー"})
        out["fell"] = down["t"]
    else:
        first = f.rounds[0][0]
        z = min(t["until"], f.rounds[f.round_of(x["t"]) - 1][1])
        a0, a1 = clear(f, to, head, first - .2, first + 6), clear(f, to, head, x["last"] + .4, max(x["last"] + .6, z))
        if a0 is not None and a1 is not None:
            hits = sum(1 for y in f.blows if y["to"] == to and y["t"] <= a1 and on_head(y) == head)
            rows = [G.add(f"右の画は {f.when(a1)}。ここまでに、{n[to]}の{'頭' if head else '胴'}には {hits} 発当たっている")]
            torn = [(k, v) for k, v in skin_lost(f, to, a0, a1) if (k in ("頭", "顔")) == head][:2]
            rows.append(G.add("外から見える傷: " + "、".join(f"{k}の皮膚が{'少し' if v < .03 else 'はっきり'}削れて、下の赤い色が出ている" for k, v in torn) if torn else unbroken(f.mind(to, a1)["blood_lost_ml"])))
            air = f.mind(to, a1)["blood_oxygen"]
            if air < .6:
                rows.append(G.add("右の画では、顔が青紫色になっている。息が続かず、血の中の酸素が減った時の顔色"))
            rows.append(G.add(f"{n[to]}は倒れずに、試合を続けた"))
            beats.append({"name": "mark", "facts": rows, "shows": f"{n[to]}の{'顔' if head else '胴'}の寄りを、左に試合開始の時、右にこのパンチの後で並べる"})
            out["marks"] = [a0, a1]
    return t | out | {"facts": G.rows, "beats": beats}


def unbroken(lost_ml):
    """皮膚の削れが見つからない時の言い方。血が出ているのに「切れていない」と言わせない。"""
    return f"皮膚の大きな削れは無いが、ここまでに {lost_ml:.0f} mL の血が出ている。「切れていない」とは言えない" if lost_ml >= .5 else "皮膚は切れていない。打たれた所が赤くなっているだけ"


# ---- 撮り ----
def films(f, t, durs):
    """{画面: [撮り…]}。"""
    n, to, by, out = t["name"], t["to"], t["by"], {}
    x = min((x for x in f.blows if x["by"] == by), key=lambda x: abs(x["t"] - t["x"]))
    hit, p = x["t"], np.array(x["main"]["at"], float)
    base = SH.near_side(f, hit, p, to)
    for beat in t["beats"]:
        b, d = beat["name"], durs[beat["name"]]
        if b == "close":
            wide = p * .5 + f.place(to, "chest", hit) * .25 + f.place(by, "chest", hit) * .25
            k = {"on": "pair", "fov": 38, "shake": 0}
            out[b] = [{"name": n + "h1", "from": round(hit - .5, 4), "to": round(hit + .16, 4), "speed": SLOW, "az": base + 16, "azTo": base - 4, "el": 7, "elTo": 4, "dist": 2.5, "distTo": 2.1, "spot": SH.spot(wide)} | k,
                      {"name": n + "h2", "from": round(hit - .1, 4), "to": round(hit + max(.14, (d - 5.4) * CLOSE - .1), 4), "speed": CLOSE, "az": base - 28, "azTo": base - 16, "el": 5, "dist": 1.15, "distTo": .95, "spot": SH.spot(p * .8 + f.place(to, "head" if t["head"] else "chest", hit) * .2), "fixed": True} | k]
        elif b == "eyes":
            tilt = 4 if t["head"] else 8  # 胴への当たりは少し目を下げる。下げすぎると、かがんだ自分の胸で画がふさがる
            half = (d + .4) / 2 * SEEN
            out[b] = [{"name": n + "e" + side[0], "from": round(hit - half * .68, 4), "to": round(hit + half * .32, 4), "speed": SEEN, "on": side + "Cam", "fov": 82, "gaze": .85, "steady": 12, "tilt": tilt} for side in (to, by)]
        elif b == "fall":
            half = (d + .4) / 2 * FELL
            out[b] = [{"name": n + "f1", "from": round(t["fell"] - half * .55, 4), "to": round(t["fell"] + half * .45, 4), "speed": FELL, "on": to + "Cam", "fov": 82, "gaze": .45, "steady": 10},
                      {"name": n + "f2", "from": round(t["fell"] - half * .5, 4), "to": round(t["fell"] + half * .5, 4), "speed": FELL, "on": to, "az": 62, "azTo": 48, "el": 30, "elTo": 26, "dist": 3.1, "distTo": 2.6, "fov": 38, "rise": -.25, "shake": 0}]
        else:
            speed = .012
            out[b] = [{"name": n + "m" + str(i), "from": round(a, 4), "to": round(a + (d + .3) * speed, 4), "speed": speed, "on": to + ("Head" if t["head"] else ""), "az": 16, "azTo": -16, "el": 4, "dist": .62 if t["head"] else 1.35, "distTo": .56 if t["head"] else 1.2, "fov": 38, "fixed": True, "shake": 0, "hide": by} for i, a in enumerate(t["marks"])]
    return out


# ---- 絵 ----
_mask = {}


def eyelid(f, t, dur):
    """目線の画の縁: 四隅を暗く落とす。"""
    if "m" not in _mask:
        y, x = np.mgrid[0:H, 0:W].astype(np.float32)
        r = np.hypot((x - W / 2) / (W * .6), (y - H / 2) / (H * .66))
        _mask["m"] = (256 * np.clip(1.25 - r ** 4 * .75, .12, 1)).astype(np.uint16)[..., None]
    f[:] = (f * _mask["m"] >> 8).astype(np.uint8)


def beside(root, takes, look, labels):
    """2 つの撮りの真ん中を、左右に並べる。labels(f) は札を描く。"""
    def make(show, it):
        half = W // 2 - 4
        for a, b in zip(*(decode(f"{root}/clips/{k}.mp4", 0, it.dur + .2, look) for k in takes)):
            g = np.zeros((H, W, 3), np.uint8)
            x0 = (W - half) // 2
            g[:, :half], g[:, W - half:] = a[:, x0:x0 + half], b[:, x0:x0 + half]
            labels(g)
            yield g
    return make


def replay(s, f, w, p, t, org, clocks, look, cheer):
    """視点のリプレイ 1 題を番組へ置く。clocks(始まりの秒) は休みの時計の札。"""
    name, names, skin = t["name"], f.names, skins.of(org)
    x = min((x for x in f.blows if x["by"] == t["by"]), key=lambda x: abs(x["t"] - t["x"]))
    title = (f.when(x["t"]).replace(" ", ""), f"{names[t['by']]}の{x['tool']}", f"{names[t['to']]}の{spot(x)}")
    for beat in (b["name"] for b in t["beats"]):
        lines, plan, item = w["topics"][name].get(beat, []), p["beats"][name][beat], s.t
        d, takes = plan["dur"], plan["takes"]
        base = lambda at: [TV.frame(org), *clocks(at)]
        if beat == "close":
            n1 = s.length(takes[0]) - .02
            s.clip(takes[0], 0, n1, look=look, over=[*base(s.t), TV.slow(SLOW, org), TV.third(org, *title, start=.5)], gain=-2)
            s.cheer(item + .5 / SLOW, "ooh", cheer - 9)
            s.clip(takes[1], 0, min(max(4.0, d - n1), s.length(takes[1]) - .02), look=look, over=[*base(s.t), TV.slow(CLOSE, org)], gain=-2)
        elif beat == "eyes":
            for take, side in zip(takes, (t["to"], t["by"])):
                s.clip(take, 0, min(d / 2, s.length(take) - .02), look=look, over=[eyelid, *base(s.t), TV.slow(SEEN, org), skin.eyes(names[side], side, "打たれた側" if side == t["to"] else "打った側")], gain=-2)
        elif beat == "fall":
            s.clip(takes[0], 0, min(d / 2, s.length(takes[0]) - .02), look=look, over=[eyelid, *base(s.t), TV.slow(FELL, org), skin.eyes(names[t["to"]], t["to"], "倒れる瞬間")], gain=-2)
            s.clip(takes[1], 0, min(d / 2, s.length(takes[1]) - .02), look=look, over=[*base(s.t), TV.slow(FELL, org)], gain=-2)
        else:
            when = f.when(t["marks"][1]).replace(" ", "")
            s.put(d, beside(s.root, takes, look, skin.beside("試合開始", when)), over=base(s.t), name=takes[0], audio=None)
        s.talk(lines, item + .35)
