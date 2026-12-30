"""当たった瞬間を立体的に見せる撮り: 助走はスロー、当たった所で時間を止め、止めたままカメラだけが動き、また動き出す。

1 コマごとの行 [試合の秒, カメラ xyz, 見る点 xyz, 画角] を作り、feature の Take の path に渡す（物理の座標 [m]）。同じ秒が続く間が、止まっている間。
見せ方は WAYS の 6 種。番組の中で続けて同じ物にならないように、呼ぶ側が順に回す。
向き az は 2 人の軸に直角の側から [度]（赤が左に写るのが 0）。
"""
import math

import numpy as np

import shots as SH
from fight import SIDES

FPS = 60
RUN, OUT = .13, .34     # 助走と、動き出した後の終わりの速さ。1 歩 1/240 秒の間を補わないので、これより遅いとカクつく
BEFORE, AFTER = .36, .5  # 見せる試合の秒: 当たる前と後
HOLD = 3.8              # 止めておく秒
FLOOR = .16             # 床からカメラまでの一番低い高さ [m]
ROOM = .45              # カメラと体の間に、少なくともこれだけ空ける [m]


def ease(u):
    u = min(1.0, max(0.0, u))
    return u * u * (3 - 2 * u)


def mix(a, b, u):
    return a + (b - a) * ease(u)


# ---- 見やすい向き ----
def flesh(f, t):
    """2 人の体のおおよその形 [(点 n×3, 半径 n)]。武器は細いので入れない。"""
    at, r = [], []
    for s in SIDES:
        P = lambda k: np.array(f.place(s, k, t), float)
        chest, hips = P("chest"), P("pelvis")
        for a, b, w, n in ((P("head"), P("head"), .13, 1), (chest, hips, .19, 4), *((chest + [0, .12, 0], P(k), .08, 6) for k in ("left", "right")), *((hips, P(k), .1, 6) for k in ("left_foot", "right_foot"))):
            for u in np.linspace(0, 1, n):
                at.append(a + (b - a) * u)
                r.append(w)
    return np.array(at), np.array(r)


def blocked(body, eye, p):
    """eye から p を見る線を、体がどれだけふさぐか（0 = 空いている、1 = 真ん中をふさぐ）。p のすぐ近くの体（当たった所そのもの）は数えない。"""
    at, r = body
    way = p - eye
    far = float(np.linalg.norm(way))
    way = way / far
    along = (at - eye) @ way
    off = np.linalg.norm(at - eye - along[:, None] * way, axis=1)
    front = (along > -.1) & (along < far - .2)
    return float(np.where(front, np.clip(1.25 - off / (r + .05), 0, 1), 0).max())


def aim(f, t, az, el):
    """見る点からカメラへの向き。"""
    k = math.radians(el)
    return SH.heading(f, t, az) * math.cos(k) + np.array([0, math.sin(k), 0])


def cost(f, t, p, topic, az, el=12, dist=2.4, body=None):
    """その向きの見にくさ: 体が当たった所をふさぐ・当たった所が裏へ回る・武器が奥行きの向きに重なって短く見える。"""
    body = body or flesh(f, t)
    d = aim(f, t, az, el)
    face = p - np.array(f.place(topic["to"], "chest", t), float)
    face[1] = 0
    n = float(np.linalg.norm(face))
    turned = 1 - float(face @ d) / n if n > .05 else 1.0
    sword = np.array(f.place(topic["by"], "tip", t), float) - f.place(topic["by"], "butt", t)
    long = float(np.linalg.norm(sword))
    thin = abs(float(sword @ d)) / long if long > .2 else 0.0
    return 2 * blocked(body, p + d * dist, p) + .35 * turned + .8 * thin ** 2


def best(f, t, p, topic, within=180, el=12, middle=0, step=10):
    """いちばん見やすい向き [度]。赤が左に写る側（|az| < 90）を、少しだけ優先する。"""
    body = flesh(f, t)
    around = [middle + d for d in range(-within, within + 1, step)]
    turn = lambda a: abs((a + 180) % 360 - 180)
    return min(around, key=lambda a: cost(f, t, p, topic, a, el, body=body) + (.2 if turn(a) > 90 else 0) + .001 * abs(a - middle))


# ---- 時間 ----
def times(t):
    """コマごとの (試合の秒, 段, 段の中の進み 0..1)。段は 0 = 助走、1 = 停止、2 = 抜け。"""
    n = round(BEFORE / RUN * FPS)
    out = [(t - BEFORE * (1 - i / n), 0, i / n) for i in range(n)]
    m = round(HOLD * FPS)
    out += [(t, 1, i / m) for i in range(m)]
    now, rest = t, []
    while now < t + AFTER:
        now += (RUN + (OUT - RUN) * ease((now - t - .1) / .2)) / FPS
        rest.append(now)
    return out + [(x, 2, i / len(rest)) for i, x in enumerate(rest)]


# ---- 見せ方 ----
class Scene:
    def __init__(self, f, topic):
        self.f, self.topic = f, topic
        self.t = round(topic["t"] * 240) / 240
        self.p = np.array(SH.contact(f, topic), float)
        self.by, self.to = topic["by"], topic["to"]
        if self.by == self.to:
            self.by = SH.FOE[self.to]
        self.mid = self.p * .6 + self.at(self.to, "chest") * .22 + self.at(self.by, "chest") * .18
        self.az = best(f, self.t, self.p, topic)
        self.body = flesh(f, self.t)
        self.way = min((1, -1), key=lambda s: sum(cost(f, self.t, self.p, topic, self.az + s * a, 18, body=self.body) for a in range(20, 161, 20)))  # 回る向きは、体に隠れにくい方

    def at(self, side, spot, t=None):
        return np.array(self.f.place(side, spot, self.t if t is None else t), float)

    def round(self, eye, look):
        """カメラの場所 → 見る点のまわりの (az, el, dist)。"""
        d = eye - look
        n = float(np.linalg.norm(d))
        zero = SH.heading(self.f, self.t, 0)
        az = math.degrees(math.atan2(d[0], d[2]) - math.atan2(zero[0], zero[2]))
        return (az + 180) % 360 - 180, math.degrees(math.asin(max(-1, min(1, d[1] / n)))), n

    def near(self, az):
        """az に、始めの向きからいちばん近い回り方で届く角。"""
        return self.az + (az - self.az + 180) % 360 - 180


def orbit(s):
    """止めて、横から反対側まで回り込む。"""
    a, w = s.az, s.way

    def pose(t, k, u):
        if k == 0:
            return a - 16 * w * (1 - ease(u)), 9, mix(2.9, 2.15, u), s.mid
        if k == 1:
            return a + 200 * w * ease(u), 9 + 13 * math.sin(math.pi * u), 2.15, s.mid
        return a + (200 + 14 * u) * w, 9, mix(2.15, 2.7, u), s.mid
    return pose


def shoulder(s):
    """打った側の肩越しに見て、止めたまま、横の高い所へ上がる。"""
    def behind(t):
        head, go = s.at(s.by, "head", t), s.at(s.to, "chest", t) - s.at(s.by, "chest", t)
        go[1] = 0
        go /= max(1e-6, float(np.linalg.norm(go)))
        side = np.array([go[2], 0, -go[0]])
        side *= math.copysign(1, float(side @ SH.heading(s.f, s.t, s.az)))
        return head - go * .95 + side * .5 + [0, .22, 0]
    fix = behind(s.t)

    def pose(t, k, u):
        az, el, far = s.round(fix, s.mid)
        end = s.near(az)
        if k == 0:
            return end, el, far, s.mid
        if k == 1:
            return mix(end, s.az, u), el + (30 - el) * ease(u), mix(far, 2.2, u), s.mid
        return s.az + 10 * s.way * ease(u), 30, mix(2.2, 2.7, u), s.mid
    return pose


def rise(s):
    """腰の高さから見て、止めたまま真上まで上がる（間合いと剣の線が、上から見える）。会場に天井は無いので、見上げはしない。"""
    def pose(t, k, u):
        if k == 0:
            return s.az - 10 * s.way * (1 - u), 4, mix(2.5, 2.1, u), s.mid
        if k == 1:
            return s.az + 50 * s.way * ease(u), mix(4, 78, u), mix(2.1, 2.7, u), s.mid
        return s.az + (50 + 12 * u) * s.way, mix(78, 40, u), 2.7, s.mid
    return pose


def chase(s):
    """切っ先を追いかけて当たった所へ寄り、止めたまま、引きながら回る。"""
    tool = "tip" if s.f.people[s.by]["weapon"] else "right"

    def pose(t, k, u):
        if k == 0:
            q = np.mean([s.at(s.by, tool, t + d) for d in (-.04, -.02, 0, .02)], axis=0)
            return s.az - 24 * s.way * (1 - u), 14, mix(1.9, 1.2, u), q * (1 - ease(u)) + s.p * ease(u)
        look = s.p + (s.mid - s.p) * ease(u * 1.4 if k == 1 else 1)
        if k == 1:
            return s.az + 150 * s.way * ease(u), mix(14, 20, u), mix(1.2, 2.4, u), look
        return s.az + (150 + 12 * u) * s.way, 20, mix(2.4, 2.8, u), look
    return pose


def victim(s):
    """打たれた側の目の高さ（近すぎれば頭のすぐ上）から、打ってくる相手を見て、止めたまま外へ抜けて全体を見る。"""
    def eye(t, way=None):
        head, go = s.at(s.to, "head", t), s.at(s.by, "chest", t) - s.at(s.to, "head", t)
        go[1] = 0
        go /= max(1e-6, float(np.linalg.norm(go)))
        ahead, aside, up = way or spot
        return head + go * ahead + np.array([go[2], 0, -go[0]]) * aside + [0, up, 0]

    def face(t):
        return s.at(s.by, "head", t) * .5 + s.at(s.by, "chest", t) * .5

    def crowd(way):  # 自分の武器・腕がレンズのすぐ前に来ない所、相手の顔まで離れた所。顔の真ん前にいちばん近い所を選ぶ
        bad = .5 * sum(abs(v) for v in way)
        for t in np.linspace(s.t - BEFORE, s.t, 7):
            e = eye(t, way)
            own = [s.at(s.to, "butt", t) + (s.at(s.to, "tip", t) - s.at(s.to, "butt", t)) * u for u in np.linspace(0, 1, 9)] + [s.at(s.to, k, t) for k in ("left", "right")]
            bad += max(0, .4 - min(float(np.linalg.norm(q - e)) for q in own)) * 3 + max(0, 1.1 - float(np.linalg.norm(face(t) - e))) * 1.5
        return bad
    spot = min(((a, x, u) for a, u in ((.24, .05), (.1, .3), (-.1, .34), (-.35, .36), (-.6, .4)) for x in (-.3, 0, .3)), key=crowd)
    far = face(s.t)

    def pose(t, k, u):
        if k == 0:
            q = face(t)
            return (*s.round(eye(t), q), q)
        az, el, d = s.round(eye(s.t), far)
        end = s.near(az)
        if k == 1:
            return mix(end, s.az, u), mix(el, 16, u), mix(d, 2.3, u * 1.5), far + (s.mid - far) * ease(u)
        return s.az + 12 * s.way * ease(u), 16, mix(2.3, 2.7, u), s.mid
    return pose


def three(s):
    """止めたまま、いちばん見やすい向き・その反対寄り・真上の 3 か所から続けて見る。"""
    body = s.body
    other = min((s.az + d for d in range(70, 291, 10)), key=lambda a: cost(s.f, s.t, s.p, s.topic, a, 14, 2.0, body))

    def pose(t, k, u):
        if k == 0:
            return s.az - 8 * (1 - u), 8, mix(2.8, 2.3, u), s.mid
        if k == 1:
            i, v = min(2, int(u * 3)), u * 3 % 1
            return [(s.az + 8 * v, 8, 2.3 - .25 * v, s.mid), (other + 12 * v, 14, 1.9 - .2 * v, s.mid), (s.az + 14 * v, 76, 2.7 - .2 * v, s.mid)][i]
        return s.az + 8 + 8 * u, 8, mix(2.05, 2.6, u), s.mid
    return pose


WAYS = {"orbit": orbit, "shoulder": shoulder, "chase": chase, "rise": rise, "victim": victim, "three": three}


def smooth(need, cuts):
    """コマごとの要る量を、前後へなめらかに広げる（cuts = カメラが飛ぶ所。そこはまたがない）。"""
    bell = np.hanning(43)[1:-1]
    out = np.zeros(len(need))
    for a, z in zip(cuts, cuts[1:]):
        x = np.pad(np.array(need[a:z], float), 40, mode="edge")
        x = np.array([x[max(0, i - 20):i + 21].max() for i in range(len(x))])
        out[a:z] = np.convolve(x, bell / bell.sum(), mode="same")[40:40 + z - a]
    return out


def crowding(body, eye):
    """カメラが体に近すぎる分 [m]。"""
    return max(0.0, ROOM - float((np.linalg.norm(body[0] - eye, axis=1) - body[1]).min()))


def path(f, topic, way):
    """1 撮りの全コマ。"""
    s = Scene(f, topic)
    pose, plan = WAYS[way](s), times(s.t)
    low = min(float(f.place(x, k, s.t + d)[1]) for x in SIDES for k in ("left_foot", "right_foot") for d in (-.2, 0, .2)) - .08 + FLOOR

    def put(az, el, far, look):
        eye = look + aim(f, s.t, az, el) * far
        eye[1] = max(eye[1], low)
        return eye
    poses = [pose(*x) for x in plan]
    rows = [(x[0], put(*q), q[3]) for x, q in zip(plan, poses)]
    jump = [i for i in range(1, len(rows)) if np.linalg.norm(rows[i][1] - rows[i - 1][1]) > .35]
    own = [(way in ("shoulder", "victim") and (x[1] == 0 or x[1] == 1 and x[2] < .12)) or (way == "chase" and x[1] == 0) for x in plan]
    cuts = [0, *jump, len(rows)]
    lift = smooth([0 if k else blocked(s.body, r[1], s.p) for k, r in zip(own, rows)], cuts)  # 体がふさぐ所は上から越える（始めの低い目線は、そのまま）
    eyes = [put(az, el + max(0, 52 - el) * b * .8, far, look) for (az, el, far, look), b in zip(poses, lift)]
    away = smooth([0 if k else crowding(s.body, e) for k, e in zip(own, eyes)], cuts)
    out = [[round(float(v), 4) for v in (x[0], *(e + [0, up * 1.2, 0]), *q[3], 46 if way == "victim" and x[1] == 0 else 40)] for x, q, e, up in zip(plan, poses, eyes, away)]
    if way == "victim":  # 目線の広い画角から、引くにつれて戻す
        n = sum(x[1] == 0 for x in plan)
        for i in range(60):
            out[n + i][7] = round(mix(46, 40, i / 60), 3)
    return out


def take(f, topic, name, way):
    rows = path(f, topic, way)
    a, z = rows[0][0], rows[-1][0]
    return {"name": name, "from": a, "to": z, "speed": round((z - a) / (len(rows) / FPS), 5), "on": "pair", "shake": 0, "path": rows, "way": way, **({"hide": "referee"} if f.card.get("referee") else {})}
