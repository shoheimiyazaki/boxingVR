"""撮りの計画: 生の区間（どこを残すか・どこでカメラを変えるか）と、選手の紹介・休み・解析の撮り。使う秒だけを撮る。

生の区間は、語りの前に決まる（spans）。解析の撮りの長さは台詞の声の長さで決まるので、語りの後に決める（films）。
撮りの指定は feature の Take（games/MiniRing.Arena/FeatureCommand.cs）。物理の座標 [m]・カメラの向き az は 2 人の軸に直角の側から [度]。
"""
import math

import numpy as np

from fight import SIDES

FOE = {"red": "blue", "blue": "red"}
FROZEN = .012   # 時間を止めて回る撮りの速さ（完全な 0 は撮れない）
SHOW_SLOW, OPEN_SLOW = .1, .16
QUIET = 3.4     # 何も起きない間がこれより長ければ、その間を抜く [s]
LEAD, TAIL = 2.0, 1.7
PRE, POST = 1.8, 2.8   # ラウンドの始まりの前と、終わりの後に見せる秒（ゴングとテロップの間）


# ---- 生の区間 ----
def spans(f, events, most=125.0, stops=()):
    """見せる区間 [{"round", "a", "z"}]。出来事の無い長い間を抜き、まだ長ければ出来事の軽い所から落とす。
    stops は、時計を止めて解析を挟む時刻 [(時刻, 題材の名前)]。その時刻で区間を切り、前の区間に "stop": [名前, …] を付ける。"""
    out = []
    for n, (a, z) in enumerate(f.rounds):
        last = n + 1 == len(f.rounds)
        stop = f.end + 4.2 if last else z + POST
        keep = [(a - PRE, a + 3.2, 6), (stop - (7.5 if last else 2.4 + POST), stop, 9)]
        for t, w, _, _ in events:
            if a <= t <= stop:
                keep.append((max(a, t - LEAD), min(stop, t + TAIL + (2.2 if w >= 3 else .5 if w == 2 else 0)), [.3, 1, 4, 9][w]))
        keep += [(max(a, t - LEAD), min(stop, t + LEAD), 9) for t, _ in stops if a <= t <= stop]
        for d in f.b.downs:  # 数えている間は、立つ（数え終わる）所まで見せる
            if f.counted and a <= d["t"] <= z:
                keep.append((d["t"], min(stop, (d["up"] or f.end) + 1.2), 9))
        keep.sort()
        merged = []
        for x, y, w in keep:
            if merged and x - merged[-1][1] < QUIET:
                merged[-1] = [merged[-1][0], max(y, merged[-1][1]), merged[-1][2] + w]
            else:
                merged.append([x, y, w])
        out += [{"round": n + 1, "a": x, "z": y, "w": w / max(4, y - x), "head": i == 0, "foot": i == len(merged) - 1} for i, (x, y, w) in enumerate(merged)]
    while sum(s["z"] - s["a"] for s in out) > most:
        loose = [s for s in out if not s["head"] and not s["foot"]]
        if loose:
            out.remove(min(loose, key=lambda s: s["w"]))
            continue
        long = [s for s in out if s["z"] - s["a"] > 18]
        if not long:
            break
        split(f, events, out, max(long, key=lambda s: s["z"] - s["a"]))
    done = []
    for s in out:  # 語りの 1 回の問いが長くなりすぎないように、当たりの無い所で分ける
        while s["z"] - s["a"] > 21:
            cut = calm(events, s["a"] + 10, min(s["a"] + 19, s["z"] - 5))
            done.append(s | {"z": cut})
            s = s | {"a": cut, "joined": True}
        done.append(s)
    for t, name in sorted(stops):
        i = next((i for i, s in enumerate(done) if s["a"] < t <= s["z"]), None)
        if i is None:
            continue
        s = done[i]
        if s["z"] - t < 1.2 and i + 1 < len(done) or s["z"] - t < .3:  # 残りが短ければ、区間の終わりで止める
            s["stop"] = s.get("stop", []) + [name]
        else:
            done[i:i + 1] = [s | {"z": t, "stop": s.get("stop", []) + [name]}, {k: v for k, v in s.items() if k != "stop"} | {"a": t, "joined": True}]
    return [{k: v for k, v in s.items() if k not in ("w", "head", "foot")} | {"id": f"s{i}"} for i, s in enumerate(done)]


def split(f, events, out, s):
    """長い区間の中の、いちばん軽い 6 秒を抜く。"""
    def part(x, y, **k):
        return s | {"a": x, "z": y, "w": sum([.3, 1, 4, 9][w] for t, w, _, _ in events if x <= t <= y) / (y - x)} | k
    best = min(np.arange(s["a"] + 5, s["z"] - 10.9, .5), key=lambda x: sum([.3, 1, 4, 12][w] for t, w, _, _ in events if x - .5 < t < x + 6))
    i = out.index(s)
    out[i:i + 1] = [part(s["a"], float(best), foot=False), part(float(best) + 6, s["z"], head=False)]


def calm(events, a, z):
    """a〜z のうち、前後の出来事からいちばん遠い時刻。"""
    ts = [t for t, w, _, _ in events if w >= 1]
    return float(max(np.arange(a, z, .1), key=lambda x: min([abs(x - t) if t > x else (x - t) * .8 for t in ts] + [9])))


def cams(f, events, s):
    """区間の中のカメラの並び [(始まり, 終わり, 種類)]。打ち合いの間では切らない。倒れた選手がいれば寄る。"""
    a, z, out = s["a"], s["z"], []
    order = "ALCAR"
    k = int(a * 7) % 5 if s.get("joined") else 0
    holds = []
    for d in f.b.downs:
        up = min(d["up"] or 1e9, z)
        x = max(a, d["t"] + 1.4)
        if x < up - 1.2:
            holds.append((x, up, d["who"]))
    t = a
    if any(abs(a - (x - PRE)) < .15 for x, _ in f.rounds):  # ラウンドの頭は、上から 2 人と会場を見せる
        t = a + PRE + 1.2
        out.append((a, t, "W"))
    while t < z - .05:
        held = next((h for h in holds if h[0] - .01 <= t < h[1] - .01), None)
        if held:
            end = min(held[1], z)
            if end - t > 9:
                mid = calm(events, t + 4, min(t + 6.5, end - 3))
                out += [(t, mid, "F" + held[2]), (mid, min(mid + 3, end), "O" + held[2])]
                t = min(mid + 3, end)
                continue
            out.append((t, end, "F" + held[2]))
            t = end
            continue
        stop = min([h[0] for h in holds if h[0] > t] + [z])
        if stop - t > 10.5:
            stop = calm(events, t + 4.5, min(t + 9, stop - 3))
        out.append((t, stop, order[k % len(order)]))
        k += 1
        t = stop
    return out


def tall(f):
    return max(p["heightCm"] for p in f.people.values())


def pair(f, **k):
    """2 人を写す撮りを、背丈の分だけ引いて見る点を上げる（大きい選手の頭が得点板の裏へ入らないように）。"""
    over = max(0, tall(f) - 180) / 100
    return k | {"on": "pair", "rise": round(.1 + over * .5, 3), "zoom": round(k["zoom"] * (1.04 + over * .5), 3)}


def crane(f, t):
    """檻やロープの外の高い所から、2 人と会場を見下ろす置き方（赤が左）。2 人が檻の対角にいても入る。"""
    r, b = (np.array(f.place(s, "chest", t), float) for s in ("red", "blue"))
    along = (b - r) * [1, 0, 1]
    along = along / max(.3, float(np.linalg.norm(along)))
    eye = (r + b) / 2 + np.cross(along, [0, 1, 0]) * 5.2 + [0, 3.6, 0]
    return {"eye": [round(float(v), 3) for v in eye], "on": "pair", "fov": 42}


def room(f, a, z):
    """a〜z の間、離れた 2 人が画面の両端で切れない寄り。撮影の距離は（床の縦・横の間の大きい方 ＋ 1.5 m）÷ 1.3 × 寄りなので、斜めに離れた分を足す。画面の下の隅は顔の窓がふさぐ。"""
    need = [0]
    for t in np.arange(a, z + .1, .25):
        d = np.abs((np.array(f.place("blue", "chest", t), float) - f.place("red", "chest", t))[[0, 2]])
        gap = float(np.hypot(*d))
        need.append((gap + 1.7) / (float(d.max()) + 1.5) if gap > 2 else 0)
    return round(max(need), 3)


def open_side(f, az, el, a, z):
    """a〜z の当たりが、体に隠れない向き [度]。元の向きから左右 24 度まで、正面から 38 度まで。"""
    import orbit
    hits = [x for x in f.blows if a <= x["t"] <= z]
    if not hits:
        return az
    seen = [(x, np.array(x["main"]["at"], float), orbit.flesh(f, x["t"])) for x in hits]
    total = sum(x["weight"] for x in hits) or 1

    def bad(k):
        return sum(orbit.cost(f, x["t"], p, x, k, el, 3.4, body) * x["weight"] for x, p, body in seen) / total + .008 * abs(k - az)
    return min((k for k in range(-38, 39, 4) if abs(k - az) <= 24), key=bad)


def live(f, events, rows, fallen=66):
    """生の区間の撮り。rows（spans の返り値）の各区間に "cuts": [{"take", "a", "z"}] を足して返す。fallen は、倒れた選手を見下ろすカメラの向き [度]。"""
    takes = []
    for s in rows:
        s["cuts"] = []
        for i, (a, z, c) in enumerate(cams(f, events, s)):
            name = f"{s['id']}{'abcdefghij'[i]}"
            if c[0] in "FO" and len(c) > 1:
                who = c[1:] if c[0] == "F" else FOE[c[1:]]
                k = {"on": who, "az": fallen if c[0] == "F" else -14, "el": 44 if c[0] == "F" else 6, "dist": 3.3 if c[0] == "F" else 2.7, "distTo": 2.7 if c[0] == "F" else 2.4, "fov": 38}
            elif c == "W":
                k = crane(f, max(0, a) + .5)
            else:
                k = pair(f, **{"A": {"el": 9, "zoom": .84}, "L": {"el": 4, "az": -16, "zoom": .7}, "C": {"el": 20, "az": 20, "zoom": .82}, "R": {"el": 7, "az": 24, "zoom": .74}}[c])
                k["zoom"] = max(k["zoom"], room(f, max(0, a), z))
                k["az"] = open_side(f, k.get("az", 0), k["el"], a, z)
            takes.append({"name": name, "from": round(max(0, a), 3), "to": round(z + .05, 3), "faces": True} | k)
            s["cuts"].append({"take": name, "a": max(0, a), "z": z})
    return takes


# ---- カメラの計算 ----
def axis(f, t):
    a = np.array(f.place("blue", "chest", t) - f.place("red", "chest", t), float)
    a[1] = 0
    return a / max(1e-6, np.linalg.norm(a))


def heading(f, t, az):
    """2 人を写すカメラの、見る点からカメラへの向き（水平）。"""
    a = axis(f, t)
    yaw = math.atan2(-a[2], a[0]) + math.radians(az)
    return np.array([math.sin(yaw), 0, math.cos(yaw)])


def shifted(f, t, az, point, off):
    """カメラの見る点を右へ off [m] ずらす（写る体は左へ寄る）。"""
    d = heading(f, t, az)
    return np.array(point, float) + np.array([d[2], 0, -d[0]]) * off


def near_side(f, t, point, victim):
    """当たった所が手前に見える側（0 か 180）。主審はいつも中継のカメラの反対側（180）に立つので、主審のいる試合は 0 から撮る。"""
    if f.card.get("referee"):
        return 0
    d = np.array(point, float) - f.place(victim, "chest", t)
    return 0 if d @ heading(f, t, 0) >= 0 else 180


def spot(p):
    return [round(float(v), 3) for v in p]


def body_point(f, side, part, lr, t):
    """部位のおおよその場所（傷の札の線の先）。"""
    P = lambda k: np.array(f.place(side, k, t), float)
    hand, foot = ("left", "left_foot") if lr == "L" else ("right", "right_foot")
    chest, pelvis = P("chest"), P("pelvis")
    return {"Head": P("head"), "Face": P("head"), "Neck": (P("head") + chest) / 2, "Chest": chest, "Abdomen": (chest + pelvis) / 2, "Pelvis": pelvis, "UpperArm": chest * .55 + P(hand) * .45, "Forearm": chest * .2 + P(hand) * .8, "Hand": P(hand),
            "Thigh": pelvis * .65 + P(foot) * .35, "Shin": pelvis * .25 + P(foot) * .75, "Foot": P(foot)}.get(part, chest)


def joint(f, side, part, lr, t):
    """腕・脚の付け根（肩・腰）の場所: 胸・骨盤から、体の左右（足の並びから見る）へ肩幅・腰幅の半分だけ出た所。"""
    P = lambda k: np.array(f.place(side, k, t), float)
    other = "blue" if side == "red" else "red"
    face = (f.place(other, "chest", t) - P("chest")) * [1, 0, 1]
    face /= max(1e-6, np.linalg.norm(face))
    left = np.cross([0, 1, 0], face)
    feet = (P("left_foot") - P("right_foot")) * [1, 0, 1]
    left *= math.copysign(1, float(left @ feet) or 1)
    out = left * (1 if lr == "L" else -1)
    return P("chest") + out * .2 + [0, .1, 0] if part == "UpperArm" else P("pelvis") + out * .1 - [0, .05, 0]


# ---- 紹介・休み・解析の撮り ----
def intruding(f, side, eye, look, a, z):
    """a〜z の間に、相手の体と武器が、撮る選手より手前でどれだけ大きく画面に入るか（1 / カメラからの距離 [m]、入らなければ 0）。"""
    most, foe = 0.0, FOE[side]
    for t in np.arange(a, z + .01, .1):
        P = lambda k: np.array(f.place(foe, k, t), float)
        chest, hands, tip = P("chest"), (P("left"), P("right")), P("tip")
        body = [P("head"), P("pelvis")] + [chest + (h - chest) * u for h in hands for u in (0, .35, .7, 1)] + [hands[1] + (tip - hands[1]) * u for u in (.25, .5, .75, 1)]
        front = look - eye
        far = float(np.linalg.norm(front))
        front = front / far
        right = np.cross(front, [0, 1, 0])
        right /= np.linalg.norm(right)
        up = np.cross(right, front)
        for q in body:
            d = q - eye
            deep = float(d @ front)
            if .05 < deep < far and abs(d @ right) < deep * .72 + .1 and abs(d @ up) < deep * .42 + .1:  # 画角 38 度の外へ、腕の太さの分だけ広く見る
                most = max(most, 1 / deep)
    return most


def tale(f, side, dur, name):
    """名乗りの間の選手: 体を画面の片側に置き、空いた側に札を出す。"""
    a, z = (.6, 3.8) if side == "red" else (4.2, 7.4)
    top = f.rounds[0][0]
    a, z = a * top / 8, z * top / 8
    t = (a + z) / 2
    h = f.place(side, "head", t)
    p = f.place(side, "chest", t) * .6 + f.place(side, "pelvis", t) * .4
    reach = max(float(f.place(side, k, x)[1]) for x in np.arange(a, z, .1) for k in ("left", "right"))
    size = max(1.0, (h[1] - 2.2) / 1.75, (reach - 2.2) / 1.9)  # 背の高い選手と、腕を頭の上へ上げる選手は引く
    off = .62 * size * (1 if side == "red" else -1)

    turn = lambda az: .8 if abs(az) > 45 else 1.25  # 横から撮る時は、顔の見える正面の側へ回る

    def seen(az):  # 始めと終わりの向きの両方で見る
        look = shifted(f, t, az, p, off)
        return max(intruding(f, side, look + (heading(f, a, az * k) * math.cos(math.radians(el)) + np.array([0, math.sin(math.radians(el)), 0])) * far * size, look, a, z) for k, el, far in ((1, 4, 2.65), (turn(az), 7, 2.4)))
    # 顔が見える正面寄り（62 度）から始めて、相手の体が手前に入らなくなる所まで横へ回る
    az = min((x * (1 if side == "red" else -1) for x in range(62, 26, -5)), key=lambda x: (round(seen(x), 1), -abs(x)))
    return {"name": name, "from": round(a, 3), "to": round(z, 3), "speed": round((z - a) / dur, 4), "on": "pair", "az": az, "azTo": round(az * turn(az), 1), "el": 4, "elTo": 7, "dist": round(2.65 * size, 3), "distTo": round(2.4 * size, 3), "fov": 38, "spot": spot(shifted(f, t, az, p, off)), "fixed": True, "shake": 0}


def floor(f, a, name, seconds=9.0):
    """休みの始め: コーナーへ戻る 2 人を広く。"""
    return {"name": name, "from": round(a, 3), "to": round(a + seconds, 3)} | crane(f, a + 1)


def rest(f, x, name):
    """休みの処置: 巻いている所へ寄る。倒れているなら上から見下ろし、すぐ横に相手の体があれば、反対の側から写す（向き 0 度は相手の側）。"""
    a, z, who = x["t"] - 1.2, x["t"] + 4.6, x["who"]
    other = "blue" if who == "red" else "red"
    head, waist = f.place(who, "head", x["t"]), f.place(who, "pelvis", x["t"])
    low = head[1] - f.place(who, "left_foot", x["t"])[1] < .9
    near = min(float(np.linalg.norm((p - q)[[0, 2]])) for p in (head, waist) for q in (f.place(other, "head", x["t"]), f.place(other, "pelvis", x["t"]))) < 1.5
    face = x["part"] in ("Head", "Neck")
    return {"name": name, "from": round(a, 3), "to": round(z, 3), "on": who + ("Head" if face else ""), "az": 152 if near else 24, "azTo": 172 if near else 8, "el": 40 if low else 12, "elTo": 32 if low else 6,
         "dist": 1.7 if face else 2.5, "distTo": 1.35 if face else 1.9, "fov": 38, "shake": 0}


def hit_takes(f, topic, name, way="orbit"):
    """当たる瞬間: 時間を止めて立体的に見せる 1 回目（way は orbit.WAYS の見せ方）と、寄って重ね描きをする 2 回目。"""
    import orbit
    t, to = topic["t"], topic["to"]
    p = contact(f, topic)
    az = orbit.best(f, t, p, topic, el=13)  # 当たった所が体に隠れず、武器が横に長く見える向き
    two = {"name": name + "2", "from": round(t - .4, 4), "to": round(t + .03, 4), "speed": SHOW_SLOW, "on": "pair", "az": az - 3, "azTo": az + 3, "el": 13, "elTo": 11, "dist": 2.2, "distTo": 1.85, "fov": 38, "spot": spot(shifted(f, t, az, p * .75 + f.place(to, "chest", t) * .25, .24)), "shake": 0} | ({"hide": "referee"} if f.card.get("referee") else {})
    return [orbit.take(f, topic, name + "1", way), two]


def contact(f, topic):
    """当たった点 [m]。受けなら、2 本の武器の先が近づいた所の近く。"""
    if topic["kind"] == "loss":
        part, side = topic["part"]
        root = {"UpperArm": ("Chest", ""), "Thigh": ("Pelvis", ""), "Forearm": ("UpperArm", side), "Shin": ("Thigh", side), "Hand": ("Forearm", side), "Foot": ("Shin", side), "Head": ("Chest", "")}[part]
        return body_point(f, topic["to"], part, side, topic["t"] - .02) * .5 + body_point(f, topic["to"], *root, topic["t"] - .02) * .5  # つなぎ目
    if topic["kind"] == "guard":
        t = topic["t"]
        a, b = (f.place(s, "tip", t) if f.people[s]["weapon"] else f.place(s, "right", t) for s in SIDES)
        return (np.array(a) + np.array(b)) / 2
    x = min((x for x in f.blows if x["by"] == topic["by"]), key=lambda x: min(abs(s["t"] - topic["t"]) for s in x["touch"]))
    return np.array(min(x["touch"], key=lambda s: abs(s["t"] - topic["t"]) - .001 * s["momentum"])["at"], float)


def glass(f, topic, name, dur, t, point, hide, el=(7, 14), dist=(1.8, 1.32), base=None, swing=24):
    """時間を止めて体のまわりを回る 3 枚: 服のまま・皮膚を外した・筋肉も外した。相手の体は消し、武器だけ残す。"""
    base = near_side(f, t, point, topic["to"]) if base is None else base
    k = {"from": round(t, 4), "to": round(t + dur * FROZEN, 4), "speed": FROZEN, "on": "pair", "az": base - swing, "azTo": base + swing, "el": el[0], "elTo": el[1], "dist": dist[0], "distTo": dist[1], "fov": 38, "spot": spot(point), "fixed": True, "shake": 0, "dim": .22, "hide": hide}
    return [{"name": f"{name}{'xyz'[i]}"} | k | ({"peel": i} if i else {}) for i in range(3)]


def after(f, topic, name, dur, speed):
    a = topic["last"] + .12
    return {"name": name, "from": round(a, 3), "to": round(a + dur * speed, 3), "speed": speed, "on": topic["to"], "az": 34, "azTo": 18, "el": 10, "dist": 3.0, "distTo": 2.6, "fov": 38}


def opening(f, x, name):
    t = x["t"]
    p = np.array(x["main"]["at"], float)
    base = near_side(f, t, p, x["to"])
    return {"name": name, "from": round(t - .38, 4), "to": round(t + .24, 4), "speed": OPEN_SLOW, "on": "pair", "az": base - 12, "azTo": base + 8, "el": 8, "dist": 2.5, "distTo": 2.1, "fov": 38, "spot": spot(p * .7 + f.place(x["to"], "chest", t) * .3), "shake": 0}


def films(f, topic, durs, way="orbit"):
    """題材の撮り。way は当たる瞬間の見せ方。durs は区間（beats）ごとの長さ [s]。返り値は {区間: [撮り…]}。"""
    out, n = {}, topic["name"]
    for beat in topic["beats"]:
        b, d = beat["name"], durs[beat["name"]]
        if b == "hit":
            out[b] = hit_takes(f, topic, n + "h", way)
        elif b == "inside" and topic["kind"] == "blood":  # 倒れた体（倒れていなければ、その時の体）を、上から回る
            t = topic["down"] + 1.3 if topic["down"] else topic["t"] - .3
            t = min(t, f.end + 1.0)
            p = np.array(f.place(topic["to"], "chest", t), float) * .5 + np.array(f.place(topic["to"], "pelvis", t), float) * .5
            lying = topic["down"] is not None
            out[b] = glass(f, topic, n + "i", d + .4, t, p, FOE[topic["to"]], el=(38, 52) if lying else (8, 14), dist=(2.7, 2.2) if lying else (2.6, 2.1), swing=30)
        elif b == "inside":
            t = topic["last"] + .05
            p = contact(f, topic) * .55 + f.place(topic["to"], "chest", t) * .45
            out[b] = glass(f, topic, n + "i", d + .4, t, p, topic["by"])
        elif b == "body":
            speed = .5 if topic["until"] - topic["last"] < d or d > 9 else .7
            out[b] = [after(f, topic, n + "b", d + .3, speed)]
        elif b == "open":
            out[b] = [opening(f, min(f.blows, key=lambda x: abs(x["t"] - t)), f"{n}o{i}") for i, (t, _) in enumerate(topic["opened"])]
        else:
            out[b] = []
    return out
