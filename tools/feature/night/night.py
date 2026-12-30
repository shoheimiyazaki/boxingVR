"""団体の大会を、1 本の中継番組にする。

  py -3 -X utf8 tools/feature/night/night.py <番組の場所> [段 ...]       場所には show.json（shows/night/*.json の写し）
  段: record 試合の記録 / words 語り / film 撮影 / build 試合ごとの組み立て / open 冒頭と結び / join つなぐ（省けば全部）/ send 送る用に試合ごとに切って縮める
  --only <試合の id,...> で試合を絞る。

試合 1 つが、1 つの番組の部品（<場所>/<id>/: card.json・record/・plan.json・words.json・clips/・part.mp4・part.wav）。説明は docs/commentary/NIGHT_SHOW.md。
環境変数 ARENA で exe、NIGHT_FILM=tower32 なら撮影をその PC で行う（tools/feature/night/farm.py）。
"""
import glob
import json
import os
import re
import subprocess
import sys
import wave
from concurrent.futures import ThreadPoolExecutor

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE), os.path.join(os.path.dirname(HERE), "bout")]
import cup  # noqa: E402
import cup_vkf  # noqa: E402
import edit  # noqa: E402
import english as EN  # noqa: E402
import facts as F  # noqa: E402
import look as L  # noqa: E402
import orbit  # noqa: E402
import shots as SH  # noqa: E402
import sounds  # noqa: E402
import tv as TV  # noqa: E402
import views as V  # noqa: E402
from bout import BoutShow, voices  # noqa: E402
from edit import FPS, SR, db, decode, load, write  # noqa: E402
from fight import LOOSE, SIDES, Fight, broken, on_head  # noqa: E402

EXE = os.environ.get("ARENA", os.path.abspath(f"{HERE}/../../../games/MiniRing.Arena/bin/Release/net10.0/miniring-arena.exe"))
URL = "http://127.0.0.1:47811"
BREAK = 41.96
MIN = {"hit": 10.5, "inside": 8.0, "body": 7.0, "open": 4.0, "curve": 8.0}   # 画面 1 つの短い方の長さ [s]


def read(path):
    return json.load(open(path, encoding="utf-8"))


def save(path, x):
    json.dump(x, open(path, "w", encoding="utf-8"), ensure_ascii=False, indent=1, default=lambda v: v.item() if hasattr(v, "item") else str(v))


def root_of(show, one):
    return f"{show}/{one['id']}"


def home(root):
    """番組の置き場（crowd・sounds・readings.json のある所）。root は部品の場所。"""
    return os.path.dirname(os.path.dirname(os.path.dirname(root)))


# ---- 記録 ----
def do_record(show, spec, one):
    root = root_of(show, one)
    os.makedirs(f"{root}/record", exist_ok=True)
    old = cup.wounds(show, spec, one)
    card = one["card"] | ({"wounds": old} if old else {}) | ({"region": [spec["regions"][x] for x in one["card"]["fighters"]]} if "regions" in spec else {}) | {"seed": one["seed"]} | {k: spec[k] for k in ("hall", "light", "cloth", "corners", "regionWord") if k in spec} | ({"gear": one["gear"]} if "gear" in one else {})
    same = lambda c: {k: v for k, v in c.items() if k not in ("light", "corners", "region", "regionWord")}  # 照明と服の色は見た目だけなので、変えても記録し直さない
    if os.path.exists(f"{root}/card.json") and same(read(f"{root}/card.json")) == same(card) and os.path.exists(f"{root}/record/bout.jsonl") and os.path.getsize(f"{root}/record/bout.jsonl"):  # 1 行の結果は、終わりに書かれる
        save(f"{root}/card.json", card)
        return
    save(f"{root}/card.json", card)
    runs = [subprocess.Popen([EXE, "feature", "--card", f"{root}/card.json", *x], stdout=subprocess.DEVNULL) for x in (["--clinic", f"{root}/record/bout"], ["--seeds", f"{one['seed']}-{one['seed']}", "--out", f"{root}/record/bout.jsonl", *(["--treat", f"{root}/record/next"] if "bracket" in spec else [])])]
    if any(p.wait() for p in runs):
        raise SystemExit(f"{one['id']}: 試合の記録が失敗しました")
    loose = [x for x in broken(f"{root}/record/bout.gear.csv") if x["gap"] > LOOSE]
    if loose:
        raise SystemExit(f"{one['id']}: {loose[0]['t']:.1f} 秒から、握る所の柄が無くなった武器が、手から離れて浮いて見えます。別の種か別のカードにしてください")


# ---- 語り ----
def finish_words(f, org):
    """決着を大きく出す言葉と、一言。"""
    n, sec = f.clock(f.end)
    at = f"試合開始から {sec:.0f} 秒" if org == "vkf" else f"第 {n} ラウンド {int(sec // 60)}:{int(sec % 60):02d}"
    raw = f.finish.split("—")[0].strip()
    if not f.winner:
        return "引き分け", "両者とも立ったまま、最後のラウンドを終えた" if org != "vkf" else "一本の数が並んだまま、延長を終えた"
    if "DECISION" in raw or "判定" in raw or "POINTS" in raw and org != "vkf":
        return "判定", f"{len(f.rounds)} ラウンド終了"
    if org == "vkf" and "K.O" not in raw and "COUNT" not in raw and "OUT" not in raw:
        a, b = (sum(1 for _, w, _, good in f.points() if w == s and good) for s in (f.winner, f.loser))
        return "勝負あり", f"{a} 対 {b}　{int(f.end - f.rounds[0][0])} 秒"
    if "DESTROYED" in raw or "KILL" in raw or "DEAD" in raw or "DEATH" in raw:
        return "試合終了", f"{at}　致命傷"
    return "K.O.", at


def table(f, org):
    """最後の表の行 [(見出し, 赤, 青, 単位)]。"""
    t = F.totals(f)
    r, b = t["red"], t["blue"]
    rows = [("当てた数", r["landed"], b["landed"], ""), ("頭への当たり", r["head"], b["head"], ""), ("いちばん強い当たり", r["hardest"], b["hardest"], "J") if org in F.JOULES else ("いちばん速い当たり", r["fastest"], b["fastest"], "km/h")]
    if f.b.armed:
        rows.append(("武器を受け止めた数", r["parried"], b["parried"], ""))
    if org == "vkf":
        return [("一本", r["points"], b["points"], "")] + rows
    if max(r["bled"], b["bled"]) > 300:
        rows.append(("失った血", b["bled"] / 1000, r["bled"] / 1000, "L"))  # 自分の刃で開いた傷もあるので、「失わせた」とは言わない
    if max(r["downs"], b["downs"]):
        rows.append(("相手を倒した数", r["downs"], b["downs"], ""))
    return rows


def dressings(f, a, z):
    """休みに映す手当て: いちばん血の出ていた傷の包帯と、あれば添え木を 1 つ。"""
    rows = [x for x in f.aid if a < x["t"] <= z]
    flow = lambda x: f.wounds[(x["who"], x["part"], x["side"])].at(x["t"] - .1)["bleed_ml_s"] if (x["who"], x["part"], x["side"]) in f.wounds else 0
    best = max((x for x in rows if x["kind"] != "splint"), key=flow, default=None)
    splint = next((x for x in rows if x["kind"] == "splint"), None)
    return sorted([x for x in (best, splint) if x], key=lambda x: x["t"])


def do_words(show, spec, one):
    import words as WD
    root = root_of(show, one)
    WD.director.TURN.root = root
    f = Fight(root)
    org = spec["org"]
    events = F.events(f)
    voices(root)
    desk = WD.Desk(f, org, spec["about"], root, URL, "\nこの試合: " + one["note"] if one.get("note") else "")
    review = spec.get("review")
    tops = F.topics(f, one.get("topics") or (F.review(f) if review else None))
    spans = SH.spans(f, events, one.get("live", spec.get("live", 125)), [(t["at"], t["name"]) for t in tops["stop"]])
    out = {"tale": desk.tale(), "live": {}, "rest": {}, "topics": {}}
    call = {"who": "announcer", "say": f"{one['label'].replace(' ', '')}。{f.names['red']}、対、{f.names['blue']}。", "heat": 1}
    out["call"] = call | {"voice": desk.voice(call)}
    out["ring"] = {s: ring_call(desk, f, s, org) for s in SIDES}
    out["before"] = [x | {"voice": desk.voice(x)} for x in ({**x, "who": WD.SEATS.get(x["who"], x["who"])} for x in one.get("before", []))]
    told = f.rounds[0][0]
    for k, (a, z) in enumerate(f.rounds):
        for s in [s for s in spans if s["round"] == k + 1]:
            out["live"][s["id"]] = desk.live(s, events, told)
            told = s["z"]
            for t in (t for t in tops["stop"] if t["name"] in s.get("stop", ())):
                out["topics"][t["name"]] = desk.topic(t, "試合の時計が止まっている間に、たった今の場面のリプレイです。この後、止めた所から試合が続きます。")
        if k + 1 < len(f.rounds):
            here = tops[f"rest{k + 1}"]
            aids = dressings(f, a, f.rounds[k + 1][0])
            rows = F.rest(f, k)
            seen = {x["who"] for x in aids}
            shown = "と".join(f"{f.names[x['who']]}の{F.where(x['part'], x['side'])}の{'添え木' if x['kind'] == 'splint' else '包帯'}" for x in aids)
            rows = [r for r in rows if r["who"] in seen] + [r for r in rows if r["who"] not in seen and "休み" in r["text"]] if aids else rows
            did = [{"text": e[2]} for e in events if a <= e[0] <= z and e[1] >= 2]
            out["rest"][str(k + 1)] = {"aids": aids, "lines": desk.aid(rows + did, 8 + 3 * len(aids), "映るのは、コーナーへ戻る 2 人" + (f"と、{shown}。" if shown else "。"))}
            for t in here:
                out["topics"][t["name"]] = desk.topic(t, "インターバルのリプレイです。" if t is here[0] else "インターバルのリプレイの、2 つ目です。")
    how, detail = finish_words(f, org)
    out["verdict"] = desk.verdict(6, f"{how}　{'勝者 ' + f.names[f.winner] if f.winner else ''}　{detail}")
    for t in tops["end"]:
        out["topics"][t["name"]] = desk.topic(t, ("試合が終わりました。ここから講評です。試合の流れを決めた場面を、起きた順にリプレイで振り返ります。" if review else "試合が終わりました。決着までを、リプレイで振り返ります。") if t is tops["end"][0] else "講評のリプレイの、次の場面です。" if review else "リプレイの、もう 1 つです。")
    rows = table(f, org)
    out["stats"] = desk.stats(rows, 11)
    fixed = desk.judge()
    desk.mind.close()

    def mended(rows):
        keep = []
        for x in rows:
            y = fixed.get(x["id"], {}) if x["id"] in fixed else {}
            if y is not None:
                keep.append({k: v for k, v in (x | {k: y[k] for k in ("say", "voice") if k in y}).items() if k != "ground"})
        return keep
    out["tale"] = {s: mended(r) for s, r in out["tale"].items()}
    out["live"] = {s: mended(r) for s, r in out["live"].items()}
    out["topics"] = {n: {b: mended(r) for b, r in t.items()} for n, t in out["topics"].items()}
    out["rest"] = {k: r | {"lines": mended(r["lines"])} for k, r in out["rest"].items()}
    out["verdict"], out["stats"] = mended(out["verdict"]), mended(out["stats"])
    ear = WD.Readings.shared(root)
    lines = [x for rows in (*out["tale"].values(), *out["live"].values(), *(r["lines"] for r in out["rest"].values()), *(b for t in out["topics"].values() for b in t.values()), out["verdict"], out["stats"], [out["call"]]) for x in rows]
    new = ear.check([(x["say"], x["voice"].get("phonemes")) for x in lines] + [(x["say"], x.get("phonemes")) for x in out["ring"].values()])
    out["ring"] = {s: ring_call(desk, f, s, org) for s in SIDES}
    for x in lines:
        if ear.apply(x["say"]) != x["say"]:
            x["voice"] = desk.voice(x)
    out |= {"spans": spans, "tops": tops, "how": [how, detail], "table": rows, "fixed": {str(k): v for k, v in fixed.items()}, "dropped": desk.dropped}
    save(f"{root}/words.json", out)
    print(one["id"], "語り", len(desk.said), "行・直し", len(fixed), "・落とし", len(desk.dropped), "・読みの直し", new, flush=True)


def ring_call(desk, f, side, org):
    """場内放送の選手の呼び出し。"""
    import director
    import words
    p = f.people[side]
    say = f"{CORNERS.get(org, ('赤コーナー', '青コーナー'))[side == 'blue']}。{p['country']}、{p['weightKg']}キロ。{p['name'].replace('・', '')}。"
    return director.say(URL, words.Readings.shared(desk.root).apply(say), voice="Haruto" if org != "vkf" else "Aoi", speed=.88 if org != "vkf" else .95, pitch=.94 if org != "vkf" else 1.0) | {"say": say}


# ---- 撮り ----
def lasts(lines, least, pad=.7, lead=.35):
    """画面 1 つの長さ: 台詞の声の合計から。"""
    return max(least, lead + sum(x["voice"]["seconds"] + .22 for x in lines) + pad)


def faces_at(path):
    """対戦の画面の顔を取る秒 (赤, 白): 顔の撮り（赤が上、白が下の 360x720。目はいつも同じ所に写る）で、両目が 0.3 秒続けて見え、額と頬に白い物がかぶらない所。"""
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-vf", "fps=10", "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], capture_output=True, check=True).stdout
    return faces_clear(np.frombuffer(raw, np.uint8).reshape(-1, 720, 360, 3))


def faces_clear(g):
    out = []
    for top in (0, 360):
        white = g[:, top:top + 360].min(-1) > 200
        eyes = np.minimum(white[:, 172:200, 100:155].sum((1, 2)), white[:, 172:200, 205:260].sum((1, 2)))
        around = white[:, 130:165, 110:250].mean((1, 2)) + white[:, 205:240, 110:250].mean((1, 2))
        score = np.pad(eyes * (around < .05), 1, mode="edge")
        steady = np.minimum(np.minimum(score[:-2], score[1:-1]), score[2:])
        out.append(int(steady[:max(1, len(steady) - 2)].argmax()) / 10)  # 撮りの終わりぎわは、コマが無いことがある
    return tuple(out)


def ways_before(root):
    """この試合より前の試合で使った、当たる瞬間の見せ方の数（番組を通して順に回し、続けて同じ見せ方にしない）。"""
    show, n = os.path.dirname(root), 0
    for one in read(f"{show}/show.json")["fights"]:
        if one["id"] == os.path.basename(root):
            return n
        path = f"{show}/{one['id']}/words.json"
        n += sum(len(rows) for rows in read(path)["tops"].values()) if os.path.exists(path) else 2
    return n


def plan(root):
    """撮りの一覧（語りの長さから）。返り値は (plan, takes)。"""
    f, w = Fight(root), read(f"{root}/words.json")
    events = F.events(f)
    spans = w["spans"]
    one = next(x for x in read(f"{os.path.dirname(root)}/show.json")["fights"] if x["id"] == os.path.basename(root))
    takes = SH.live(f, events, spans, one.get("fallen", 66))
    p = {"spans": spans, "tale": {}, "beats": {}, "rest": {}}
    for s in SIDES:
        p["tale"][s] = lasts(w["tale"][s], 7.5, .5, w["ring"][s]["seconds"] + .9)
        takes.append(SH.tale(f, s, p["tale"][s] + .1, "t" + s))
    for k, r in w["rest"].items():
        made = [SH.floor(f, f.rounds[int(k) - 1][1] + SH.POST, f"iv{k}")] + [SH.rest(f, x, f"aid{k}{'ab'[i]}") for i, x in enumerate(r["aids"])]
        p["rest"][k] = [x["name"] for x in made]
        takes += made
    ways, turn = list(orbit.WAYS), ways_before(root)
    for name, t in ((t["name"], t) for rows in w["tops"].values() for t in rows):
        least = V.LEAST if t.get("view") else MIN
        durs = {b["name"]: lasts(w["topics"][name][b["name"]], max(least[b["name"]], 3.9 * len(t.get("opened", [])) if b["name"] == "open" else 0)) for b in t["beats"]}
        if t.get("view"):
            made = V.films(f, t, durs)
        else:
            made = SH.films(f, t, durs, ways[turn % len(ways)])
            turn += 1
        p["beats"][name] = {b: {"dur": durs[b], "takes": [x["name"] for x in made[b]]} for b in durs}
        takes += [x for rows in made.values() for x in rows]
    return p, takes


def do_film(show, spec, ones):
    import farm
    jobs = []
    for one in ones:
        root = root_of(show, one)
        p, takes = plan(root)
        save(f"{root}/plan.json", p)
        jobs.append((root, read(f"{root}/card.json"), takes))
    farm.film(jobs, EXE)


# ---- 組み立て ----
class Part(BoutShow):
    script = os.path.abspath(__file__)

    def __init__(self, root, th):
        super().__init__(root)
        self.voices, self.who, self.th = {}, {}, th
        self.crowd, self.n = [], 0  # 客席: (始まり, 終わり, 大きさ dB) と、反応 (時刻, 種類, 大きさ)
        self.cheers, self.heat, self.turns = [], [], []  # 反応・盛り上がり（時刻, 重み）・場面の変わり目
        self.crowd_duck = 13.0
        self.still = False  # 静かに見る客席（撲刀）: どよめきも叫び声も無く、一本と勝負ありに拍手だけ

    def talk(self, lines, at):
        """台詞を at（番組の秒）から順に置く。返り値は終わりの時刻。"""
        for x in lines:
            self.n += 1
            self.place(f"n{self.n}", x["say"], x["voice"], at, x["who"])
            at += x["voice"]["seconds"] + .22
        return at

    def effect(self, name, at, gain=0.0):
        """合図・拍手などの音（<番組の置き場>/sounds）を、番組の秒 at に置く。"""
        if self.still and name == "wail":
            return
        self.sounds.append((f"{home(self.root)}/sounds/{name}.wav", at, gain))

    def cheer(self, at, kind, gain):
        if self.still:
            return
        self.cheers.append((at, kind, gain))

    def hall(self, voice, at):
        """場内放送の声: 会場の響きを付けて置く。"""
        path = f"{self.root}/hall_{os.path.basename(voice['wav'])}"
        if not os.path.exists(path):
            x = edit.level_voice(load(voice["wav"])).mean(1)
            write(path, sounds.hall(x * (db(-15) / max(1e-6, edit.rms(x[:, None]))), .42, 2.0))
        self.sounds.append((path, at, 0.0))

    def wipe(self, short=False):
        """今の区間の終わりを、全画面のワイプで次へつなぐ。short は音だけ小さく（試合の間を抜いた所）。"""
        self.turns.append(self.t)
        self.sounds.append((f"{home(self.root)}/sounds/wipe.wav", self.t - .5, -11 if short else -5))

    def finish(self, org):
        """ワイプを、その前後の区間へ重ねる。"""
        for at in self.turns:
            for it in self.items:
                if it.start < at + TV.WIPE and it.start + it.dur > at - TV.WIPE:
                    it.over.append(TV.wipe(org, lambda t, o=it.start - at: o + t))

    def captions(self):
        return [(a, z, (q, w)) for a, z, q, w in super().captions()]

    def swell(self, n):
        """打ち合いが続くほど、客席のざわめきが上がる [dB]（0〜9）。"""
        t = np.arange(0, n / SR + .1, .1)
        up = np.zeros(len(t))
        for at, weight in self.heat:
            i = max(0, int(at * 10))
            up[i:] += weight * np.exp(-(t[i:] - at) / 5.0)
        return np.interp(np.arange(n) / SR, t, np.convolve(np.minimum(9, up * 1.8), np.ones(5) / 5, "same")).astype(np.float32)

    def mix(self, out):
        """客席の音を 1 本にしてから混ぜる。長さは絵のコマ数にぴったり合わせる。"""
        n = int(round(self.t * SR)) + SR
        x = np.zeros((n, 2), np.float32)
        base = f"{home(self.root)}/crowd"
        level = lambda v: v / max(1e-6, edit.rms(v))  # 録った大きさに寄らず、gain がそのまま音の大きさになる
        amb = level(load(f"{base}/ambience.wav"))
        loop = np.tile(amb, (n // len(amb) + 1, 1))[:n]
        env = np.zeros(n, np.float32)
        for a, z, gain in self.crowd:
            env[int(a * SR):int(z * SR)] = db(gain)
        k = int(.35 * SR)
        env = np.convolve(np.pad(env, (k // 2, k - k // 2 - 1), mode="edge")[::16], np.ones(k // 16) / (k // 16), mode="same")
        env = np.interp(np.arange(n), np.arange(len(env)) * 16 - k // 2, env).astype(np.float32)
        x += loop * (env * db(self.swell(n)))[:, None]
        for i, (at, kind, gain) in enumerate(self.cheers):
            for j in range(1 if kind == "count" else 2):  # 同じ声が並ばないよう、別の声を少しずらして左右に重ねる
                pan = (i * .37 + j * .5) % 1
                edit.add(x, level(load(f"{base}/{kind}{(i + j) % 3}.wav")) * np.array([1.2 - .5 * pan, .7 + .5 * pan], np.float32), at + j * .13, db(gain - 2 * j))
        mine = lambda path: os.path.basename(path)[:4] in ("appl", "wail")  # 拍手と叫び声も客席の音: 語りの間は一緒に下げる
        for path, at, gain in self.sounds:
            if mine(path):
                edit.add(x, load(path), at, db(gain))
        self.sounds = [y for y in self.sounds if not mine(y[0])]
        write(f"{self.root}/crowd.wav", x)
        self.beds = [(f"{self.root}/crowd.wav", 0.0, 0.0)]
        super().mix(out)
        with wave.open(out) as w:
            rate, frames = w.getframerate(), w.readframes(int(round(self.t * FPS)) * SR // FPS)
        with wave.open(out, "wb") as w:
            w.setnchannels(2), w.setsampwidth(2), w.setframerate(rate)
            w.writeframes(frames.ljust(int(round(self.t * FPS)) * SR // FPS * 4, b"\0"))


CROWD = {"vfc": (-31, -21), "wvc": (-30, -20), "ivf": (-31, -21), "vkf": (-40, -29)}  # 客席の地の音と、反応の大きさ [dB、RMS]。声は −15 dB
BELLS = {"start": ("bell1", -3), "end": ("bell3", -3)}
PRE, POST = SH.PRE, SH.POST     # ラウンドの前と後に見せる秒
CORNERS = {"vkf": ("赤方", "白方")}


def compose(root, spec, one):
    """1 試合の部品を組む: 対戦カード → 入場 → ラウンド → インターバル（会場 → リプレイ → 会場）→ 決着 → リプレイ → データ。"""
    f, w, p = Fight(root), read(f"{root}/words.json"), read(f"{root}/plan.json")
    org, th = spec["org"], L.THEMES[spec["org"]]
    s, look = Part(root, th), th["look"]
    amb, cheer = CROWD[org]
    s.still = org == "vkf"
    marks = None if s.still else BELLS  # 撲刀は鐘でなく、撮りの音に入っている主審の笛
    events = F.events(f)
    rows = [(x["t"], x["by"], F.spot(x), F.power(org, x)[0]) for x in f.blows if x["weight"] > F.BIG]
    rows += [(t, who, F.GAUGE.get(c, c) + "　一本" if good else "反則", None) for t, who, c, good in f.points()]
    rows.sort(key=lambda r: r[0])
    spans = p["spans"]
    face = lambda take: f"{root}/clips/{take}.face.mp4"

    # --- 対戦カードと入場 ---
    s.chapter("tale")
    a0 = s.t
    for on in ("bracket", "treat"):  # 勝ち抜きの大会: 勝ち上がりと、試合の間の治療
        said = [x for x in w.get("before", []) if x["on"] == on]
        if said:
            import frame
            began = s.t
            s.card(lasts(said, 7.0, .9), TV.screen(org, frame.tree(os.path.dirname(root), spec, one["label"], one["id"]) if on == "bracket" else cup_vkf.treated(org, f, {k: cup.scars(f, k, F.where) for k in SIDES})))
            s.talk(said, began + .7)
            s.wipe()
    begin = s.t
    first = spans[0]["cuts"][0]["take"]
    d = lasts([w["call"]], 5.0, .6)
    s.card(d, TV.screen(org, TV.versus(org, f, one["label"].replace(" ", ""), (face(first), faces_at(face(first))), look)))
    s.talk([w["call"]], begin + .7)
    s.cheer(begin + .2, "cheer", cheer - 2)
    s.wipe()
    for side in SIDES:
        d, item = p["tale"][side], s.t
        s.clip("t" + side, 0, d, look=look, over=[TV.live(org), TV.entrance(org, f, side), TV.weapon(org, f, side, L.drawing)], gain=-14)
        ring = w["ring"][side]
        s.hall(ring, item + .5)
        s.cheer(item + .5 + ring["seconds"], "cheer", cheer)
        s.effect("applause0", item + .3 + ring["seconds"], cheer + 17)
        s.talk(w["tale"][side], item + .9 + ring["seconds"])
    s.crowd.append((a0, s.t, amb))
    s.wipe()

    # --- 試合 ---
    old = None
    for k, (ra, rz) in enumerate(f.rounds):
        s.chapter(f"r{k + 1}")
        start, n, last = s.t, k + 1, k + 1 == len(f.rounds)
        final = n == one["card"].get("rounds", 0)
        for sp in [x for x in spans if x["round"] == n]:
            begin = s.t
            gap = old is not None and sp["a"] - old > .6
            if gap:
                s.wipe(short=True)
            for c in sp["cuts"]:
                now = (lambda t, o=c["a"]: o + t)
                at = (lambda t, now=now, ra=ra: max(now(t), ra + .01))  # ゴングの前は、始まりの残り時間
                left = (lambda t, at=at: L.clock(f.clock(at(t))[1] if org == "vkf" else f.info["roundSeconds"] - f.clock(at(t))[1]))
                over = [TV.corners(org, f, face(c["take"]), now, look), TV.hits(org, rows, now), TV.count(org, f, now), TV.live(org),
                        TV.bug(org, (lambda t: "試合時間") if org == "vkf" else (lambda t, n=n: f"第{n}ラウンド"), left, warn=None if org == "vkf" else (lambda t, now=now, ra=ra: f.info["roundSeconds"] - (now(t) - ra) <= 10))]
                if c["a"] < ra - .3:
                    over.append(TV.big(org, "はじめ" if org == "vkf" else "最終ラウンド" if final else f"第{n}ラウンド", at=0, hold=ra - c["a"] + .5))
                if not last and c["a"] <= rz < c["z"]:
                    over.append(TV.big(org, f"第{n}ラウンド終了", at=rz - c["a"] + .15, hold=2.2))
                s.clip(c["take"], 0, round((c["z"] - c["a"]) * FPS) / FPS, look=look, over=over, gain=1)
            for x in w["live"].get(sp["id"], []):
                s.n += 1
                s.place(f"n{s.n}", x["say"], x["voice"], begin + x["p"], x["who"])
            inside = lambda t: sp["a"] <= t < sp["z"]
            at = lambda t: begin + t - sp["a"]
            if inside(ra):
                if marks:
                    s.effect(marks["start"][0], at(ra), marks["start"][1])
                s.cheer(at(ra) + .3, "cheer", cheer - 2)
            if inside(rz) and not last:
                if marks:
                    s.effect(marks["end"][0], at(rz), marks["end"][1])
                s.effect("applause1", at(rz) + .5, cheer + 17)
                s.cheer(at(rz) + .4, "cheer", cheer - 2)
            ten = ra + f.info["roundSeconds"] - 10
            if org != "vkf" and inside(ten) and ten < rz - 2:
                s.effect("clapper", at(ten), -7)
            react(s, f, events, inside, at, cheer, org)
            old = sp["z"]
            stops = [t for t in w["tops"].get("stop", ()) if t["name"] in sp.get("stop", ())]
            if stops:  # 試合の時計を止めて、リプレイを挟む
                s.crowd.append((start, s.t, amb))
                began = s.t
                for t in stops:
                    replay(s, f, w, p, t, org, lambda q, i: -1.0)
                s.wipe()
                s.crowd.append((began, s.t, amb - 5))
                start = s.t
        s.crowd.append((start, s.t, amb))
        if last:
            break
        # --- インターバル ---
        old = None
        s.chapter(f"rest{n}")
        began = s.t
        left = (lambda t, item, b=began: BREAK - POST - (item + t - b))
        rest, takes = w["rest"][str(n)], p["rest"][str(n)]
        d = lasts(rest["lines"], 4.0 * len(takes), .5) / len(takes)
        for i, take in enumerate(takes):
            item = s.t
            over = [TV.live(org), TV.bug(org, lambda t: "インターバル", lambda t, i=item, left=left: L.clock(max(0, left(t, i)) + .99))]
            aid = next((x for j, x in enumerate(rest["aids"]) if take == f"aid{n}{'ab'[j]}"), None)
            if aid:
                over.append(TV.third(org, "添え木" if aid["kind"] == "splint" else "止血", f"{f.names[aid['who']]}　{F.where(aid['part'], aid['side'])}"))
            s.clip(take, 0, min(d, s.length(take) - .05), look=look, over=over, gain=-3)
        s.talk(rest["lines"], began + .5)
        for t in w["tops"][f"rest{n}"]:
            replay(s, f, w, p, t, org, left)
        s.wipe()
        s.crowd.append((began, s.t, amb - 4))
    # --- 決着 ---
    s.chapter("end")
    began = s.t
    how, detail = w["how"]
    take = spans[-1]["cuts"][-1]["take"]
    d = max(6.0, lasts(w["verdict"], 5.0, .8))
    if marks:
        s.effect(marks["end"][0], began, marks["end"][1])
    s.freeze(take, max(0, s.length(take) - .15), d, look=look, zoom=.05, over=[TV.live(org), TV.verdict(org, f, how, detail)])
    s.talk(w["verdict"], began + 1.1)
    s.effect("wail", began + .15, cheer + 15)
    s.effect("applause1", began + 1.5, cheer + 17)
    s.crowd.append((began, s.t, amb + 2))
    began = s.t
    for t in w["tops"]["end"]:
        replay(s, f, w, p, t, org, "講評" if spec.get("review") else None)
    s.wipe()
    s.crowd.append((began, s.t, amb - 5))
    # --- 数字 ---
    s.chapter("stats")
    began = s.t
    d = lasts(w["stats"], 9.0, 1.2)
    s.card(d, TV.screen(org, TV.stats(org, f, table(f, org))))
    s.talk(w["stats"], began + .8)
    s.crowd.append((began, s.t, amb - 2))
    s.effect("applause0", began + .2, cheer + 17)
    s.finish(org)
    return s


def react(s, f, events, inside, at, cheer, org):
    """客席の反応: 当たりの重さに合わせて、どよめき・歓声・総立ち。数えている間は、数に合わせた声。静かな間は、時々の声援。"""
    busy = []
    for t, weight, text, _ in events:
        if not inside(t) or text.endswith("開始") or weight < 1:
            continue
        s.heat.append((at(t), weight))
        if "倒れた" in text or "一本" in text or weight >= 3:
            s.effect("wail", at(t) + .1, cheer + 13)
            if s.still and "一本" in text and "ならな" not in text:
                s.effect("applause1", at(t) + .7, cheer + 14)
            s.cheer(at(t) + .1, "eruption", cheer)
            busy.append(at(t) + 3)
        elif not busy or at(t) > busy[-1]:
            missed = "外した" in text or "受け止めた" in text
            s.cheer(at(t) + .12, "ooh" if missed or weight < 2 else "roar", cheer - (6 if weight < 2 else 1))
            busy.append(at(t) + (1.0 if weight >= 2 else 1.6))
    said = set()
    for t in np.arange(f.rounds[0][0], f.end + .4, .02) if org != "vkf" else ():
        c = TV.counted(f, t) if inside(t) else None
        if c and (c[0], round(t - c[1] * 1.678, 1)) not in said:
            said.add((c[0], round(t - c[1] * 1.678, 1)))
            s.cheer(at(t), "count", cheer - 3 + c[0] * .3)


def replay(s, f, w, p, t, org, left):
    """リプレイと解析 1 題。left(区間の秒, 区間の始まり) は休みの残り（0 以下なら時計を止めている。試合の後は None か、右上に出す場面の名前）。入りは全画面のワイプ。"""
    s.wipe()
    if t.get("view"):
        def clock(at):
            return [TV.bug(org, lambda q: "インターバル" if left(q, at) > 0 else "時計ストップ", lambda q: L.clock(left(q, at) + .99) if left(q, at) > 0 else "", right=True)] if left else []
        V.replay(s, f, w, p, t, org, clock, L.THEMES[org]["look"], CROWD[org][1])
        return
    name, beats, th = t["name"], p["beats"][t["name"]], L.THEMES[org]
    look = th["look"]
    chain = t["chain"]
    x = min((x for x in f.blows if x["by"] == t["by"]), key=lambda x: abs(x["t"] - t["t"]), default=None) if t["kind"] in ("blow", "ippon") else None
    if t["kind"] == "blow":
        chain = F.chain_now(f, x, chain, org)

    def clocks(i):
        if not left:
            return []
        if isinstance(left, str):  # 場面の名前（講評）
            return [TV.bug(org, lambda q: left, lambda q: "", right=True)]
        return [TV.bug(org, lambda q: "インターバル" if left(q, i) > 0 else "時計ストップ", lambda q: L.clock(left(q, i) + .99) if left(q, i) > 0 else "", right=True)]

    def band(no, start=.3, until=1e9):
        """下の帯: つながりの 1 段。"""
        if no >= len(chain):
            return []
        head, main, note = chain[no]
        head = {"組織": "傷", "体の中": "体の変化"}.get(head, head)
        draw = TV.third(org, head, main, note, start=start)
        return [lambda g, q, d: draw(g, q, d) if q < until else None]
    for no, beat in enumerate(b["name"] for b in t["beats"]):
        lines, plan_, item = w["topics"][name].get(beat, []), beats[beat], s.t
        d, takes = plan_["dur"], plan_["takes"]
        frame = [TV.frame(org), *clocks(item)]
        if beat == "hit":
            one, two = takes
            turned = L.Camera(f"{s.root}/clips/{one}.cam.csv")
            n1 = s.length(one) - .02
            s.clip(one, 0, n1, look=look, over=[*frame, pace(org, turned), TV.third(org, *title_of(f, t), start=.7)], gain=-2)
            s.cheer(item + turned.frame(t["t"]) / FPS, "ooh", CROWD[org][1] - 9)  # 会場も大画面で同じ物を見ている
            cam = L.Camera(f"{s.root}/clips/{two}.cam.csv")
            hit = cam.frame(t["t"])
            skip = max(0, hit - int(2.2 * FPS))  # 2 回目は、当たる少し前から
            fr = (lambda q, h=hit, o=skip: min(o + int(q * FPS), h))
            over = []
            swung = t["to"] if t.get("own") else t["by"]  # 数字を付ける方の武器
            for side in ((swung,) if t["kind"] not in ("guard", "loss") or t.get("own") else SIDES):
                spot = "tip" if f.people[side]["weapon"] and (x is None or x["kind"] == "weapon") else nearest_hand(f, side, SH.contact(f, t), t["t"])
                over.append(L.trail(th, cam, f, side, spot, t["t"], fr, color=TV.STYLE[org]["hi"] if side == swung else (255, 255, 255), label=False))
            wait, start = (hit - skip) / FPS, s.t
            if t["kind"] == "ippon":
                over.append(L.gauges(th, t["gauge"], start=wait))
            elif t["kind"] == "loss" and t["speed"]:
                over.append(TV.meter(org, [("刃の速さ" if t["own"] else "ぶつかる速さ", F.kmh(t["speed"]), "km/h")], start=wait))
            elif x:
                over.append(TV.meter(org, [("当たりの強さ" if org in F.JOULES else "当たった速さ", *F.power(org, x)), ("乗っていた重さ", round(x["mass"], 1), "kg")], start=wait))
                over += [lambda g, q, d, v=v: v(g, q, d) for v in band(0, start=wait + .3)] if t["kind"] == "blow" else []
            s.put(max(wait + 3.4, d - n1), held(two, hit, look, skip=skip), audio=f"{s.root}/clips/{two}.wav", audio_from=skip / FPS, gain=-2, over=over + [TV.frame(org), TV.slow(SH.SHOW_SLOW, org), *clocks(start)], name=two)
        elif beat == "inside":
            base = [f"{s.root}/clips/{k}" for k in takes]
            cam = L.Camera(base[0] + ".cam.csv")
            q1, q2 = min(1.4, d * .15), min(4.2, d * .42)
            s.put(d, L.scan(th, base, (q1, q2)), over=[L.wound_labels(th, cam, wounds(f, t), q1 + .6), *frame, *(band(1) if t["kind"] in CAUSED else [])], name=takes[0], audio=None)
        elif beat == "body":
            a, speed = t["last"] + .12, take_speed(s.root, takes[0])
            now = (lambda q, a=a, v=speed: a + q * v)
            keys = ["consciousness", "tone"] if x and x["core"][0] - x["core"][1] > .12 else ["consciousness", "blood"] if x is None or x["winded"] < .15 else ["consciousness", "winded"]
            z = a + d * speed
            half = min(5.0, d * .5)
            s.clip(takes[0], 0, d, look=look, over=[L.graph(th, f, t["to"], keys, t["t"] - 1.0, max(z, t["t"] + 3), (1190, 250, 1660, 540), now, title=f"{f.names[t['to']]}の状態"), TV.slow(speed, org), *frame, *band(2, until=half), *band(3, start=half)], gain=-4)
        elif beat == "open":
            srcs = [next((q for q in t["sources"] if abs(q["t"] - t["opened"][i][0]) < 1), None) if t["kind"] == "blood" else None for i in range(len(takes))]
            for i, a, z in spoken_order([q["name"] if q else "" for q in srcs], lines, d):
                k, each, src = takes[i], z - a, srcs[i]
                n = s.length(k) - .02
                stretch = max(1.0, min(2.4, (each - .8) / n))  # 解説が長い所は、もっとゆっくり流して止め絵を短くする
                note = [TV.third(org, f.when(src["t"]).replace(" ", ""), src["name"], f"流れた血の {src['share'] * 100:.0f}%")] if src else []
                start = s.t
                s.put(each, held(k, int(n * FPS), look, stretch), audio=f"{s.root}/clips/{k}.wav", audio_from=0, gain=-3, over=[*note, TV.slow(SH.OPEN_SLOW / stretch, org), TV.frame(org), *clocks(start)], name=k)
        elif beat == "curve":
            until = min(t["until"], t["down"] + 1.5 if t["down"] and t["kind"] != "fold" else t["until"])
            a = t.get("since", f.rounds[0][0])
            now = (lambda q, a=a, z=until, d=d: a + (z - a) * min(1, q / (d * .72)))
            keys = ["consciousness", "brain_oxygen", "blood"] if t["kind"] == "blood" else ["consciousness", "tone", "core"] if t["kind"] == "fold" else ["consciousness", "brain_oxygen", "winded"]
            marks = [(o, L.short(f, t, i)) for i, (o, _) in enumerate(t["opened"])] + ([(t["down"], "倒れる")] if t["down"] else [])
            s.card(d, TV.screen(org, lambda g, q, dd: None), over=[L.graph(th, f, t["to"], keys, a, until, ((520, 260, 1720, 740) if org == "ivf" else (240, 260, 1580, 740)), now, marks=marks, title=f"{f.names[t['to']]}の状態"), *clocks(item)])
        s.talk(lines, item + .35)


CAUSED = ("blow", "loss")  # 1 回の瞬間から、体の中・その後へ続く題材
TITLES = {"blood": "失血", "breath": "腹への打撃", "fold": "腹への打撃", "guard": "受け", "ippon": "一本"}


def title_of(f, t):
    """リプレイの題 (見出し, 太い字, 一言)。"""
    when = f.when(t["t"]).replace(" ", "")
    if t["kind"] == "blow":
        x = min((x for x in f.blows if x["by"] == t["by"]), key=lambda x: abs(x["t"] - t["t"]))
        return when, f"{f.names[t['by']]}の{x['tool']}", f"{f.names[t['to']]}の{F.spot(x)}"
    if t["kind"] == "ippon":
        return when, f"{f.names[t['by']]}　{t['call']}", ""
    if t["kind"] == "loss":
        return when, f"{f.names[t['to']]}　{t['what']}を失う", ""
    return when, f"{f.names[t['to']]}の{TITLES[t['kind']]}", ""


def spoken_order(names, lines, total, least=1.8):
    """傷の映像を、解説がその傷の名を言う順と時刻に合わせる。[(何番目の傷, 始まり [s], 終わり [s])]。名の出ない傷は、残りの時間に元の順で出す。"""
    said = {}
    for i, name in enumerate(names):
        for key in dict.fromkeys((name, name.replace("の上", ""), name.lstrip("左右"), "腕" if name.endswith("腕") else name)):
            at = 0.0
            for x in lines:
                spot, sec = x["say"].find(key), x["voice"]["seconds"]
                if key and spot >= 0:
                    said[i] = at + sec * spot / len(x["say"])
                    break
                at += sec + .12
            if i in said:
                break
    order = sorted(said, key=said.get) + [i for i in range(len(names)) if i not in said]
    begin = [0.0]
    for no, i in enumerate(order[1:], 1):
        rest = len(order) - no
        want = said[i] if i in said else begin[-1] + (total - begin[-1]) / (rest + 1)
        begin.append(min(max(want, begin[-1] + least), total - least * rest))
    return [(i, a, z) for i, a, z in zip(order, begin, begin[1:] + [total])]


def held(take, last, look, stretch=1.0, skip=0):
    """撮りを last コマ目まで流し、そこで止める。stretch 倍の長さに伸ばして流せる。"""
    def make(show, it):
        n, frame = 0, None
        for g in decode(f"{show.root}/clips/{take}.mp4", 0, it.dur + skip / FPS, look):
            if n <= last:
                frame = g
            if n < skip:
                n += 1
                continue
            for _ in range(int((n + 1) * stretch) - int(n * stretch)):
                yield frame.copy()
            n += 1
        while True:
            yield frame.copy()
    return make


def pace(org, cam):
    """速さの札: 時間が止まっている間は「静止画」、動いている間は「スロー」。"""
    still, slow = TV.slow(.01, org), TV.slow(.1, org)

    def over(f, q, dur):
        i, n = int(q * FPS), len(cam.t) - 1
        (still if cam.t[min(n, i + 5)] == cam.t[max(0, min(n, i) - 5)] else slow)(f, q, dur)
    return over


def take_speed(root, take):
    return next(t["speed"] for t in read(f"{root}/taken.json") if t["name"] == take)


def nearest_hand(f, side, point, t):
    return min(("left", "right", "left_foot", "right_foot"), key=lambda k: float(np.linalg.norm(f.place(side, k, t) - point)))


def wounds(f, t):
    """透視の体に出す札 [(時刻 → 点, 見出し, 一言, 左右)]。透視の間も体は少しずつ動くので、点は体と一緒に動かす。"""
    out, to = [], t["to"]

    def ride(point, part, side, ref):
        """ref の時の点を、その部位の動きに乗せる。"""
        return lambda now: np.array(point, float) + SH.body_point(f, to, part, side, now) - SH.body_point(f, to, part, side, ref)

    if t["kind"] == "loss":
        part, side = t["part"]
        rooted = part in ("UpperArm", "Thigh")
        mark = (lambda now: SH.joint(f, to, part, side, now)) if rooted else ride(SH.contact(f, t), "Chest", "", t["t"] - .02)
        out.append((mark, f"{F.ROOT_NAME[part]}のつなぎ目", f"ここで{t['what']}が離れた"))
    elif t["kind"] == "blow":
        x = min((x for x in f.blows if x["by"] == t["by"]), key=lambda x: abs(x["t"] - t["t"]))
        for (part, side), g in sorted(x["cut"].items(), key=lambda kv: -sum(kv[1].values()))[:3]:
            if part == "Face" and ("Head", side) in x["cut"] or sum(g.values()) < 4:
                continue
            deep = [k for k in g if k in ("動脈", "肺", "心臓", "肝臓", "腸", "脳", "目")]
            near = next((s for s in x["touch"] if s["part"] == part and (s["side"] in ("", side) or not side)), None)
            mark = ride(near["at"], part, side, near.get("t", x["t"])) if near else (lambda now, part=part, side=side: SH.body_point(f, to, part, side, now))
            what = "・".join([k for k in ("皮膚", "筋肉", "骨", "頭蓋骨") if k in g]) + "を失う"
            grow = x["wounds"].get((part, side), 0)
            out.append((mark, F.where(part, side) + ("　" + "・".join(deep) + "に届く" if deep else ""), f"出血 毎秒 {grow:.0f} mL" if grow > 1 else what))
        if not out:
            out.append((ride(x["main"]["at"], "Head" if on_head(x) else "Chest", "", x["t"]), F.spot(x), "皮膚の下まで届いた傷はほとんど無い" if x["kind"] == "weapon" else "体の表面は切れていない"))
    else:
        for src in t["sources"]:
            out.append(((lambda now, part=src["part"]: SH.body_point(f, to, *part, now)), src["name"], f"流れた血の {F.tenths(src['share'])}"))
    return [(p, a, b, -1 if i % 2 == 0 else 1) for i, (p, a, b) in enumerate(out)]


def do_build(show, spec, one):
    root = root_of(show, one)
    s = compose(root, spec, one)
    print(one["id"], f"{s.t:.1f} 秒", "注意:", s.warnings, "無い素材:", s.missing, flush=True)
    s.mix(f"{root}/part.wav")
    s.render_all(f"{root}/part.mp4")
    left = sorted({w for p in glob.glob(f"{root}/build/*.left.json") for w in read(p)})
    if left:
        print(one["id"], "英訳の無い表示:", left, flush=True)


def themed(spec):
    org = spec["org"]
    EN.load(spec)
    edit.subtitle = TV.subtitle(org, L.THEMES[org]["say"])


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    if "--only" in sys.argv:
        args.remove(only := sys.argv[sys.argv.index("--only") + 1])
    else:
        only = None
    show = os.path.abspath(args[0]).replace("\\", "/")
    if len(args) > 1 and args[1] == "chapter":  # 章の書き出し（別のプロセス。show は部品の場所）
        parent = os.path.dirname(show)
        spec = read(f"{parent}/show.json")
        themed(spec)
        if os.path.basename(show) in ("open", "close"):
            import frame
            s = frame.compose(parent, spec, os.path.basename(show))
        else:
            s = compose(show, spec, next(x for x in spec["fights"] if x["id"] == os.path.basename(show)))
        s.render(args[2], args[3], len(args) > 4 and args[4] == "1")
        save(f"{show}/build/{args[2]}.left.json", sorted(EN.left))
        return
    spec = read(f"{show}/show.json")
    themed(spec)
    stages = args[1:] or ["record", "words", "film", "build", "open", "join"]
    ones = [x for x in spec["fights"] if not only or x["id"] in only.split(",")]
    for stage in stages:
        if stage == "film":
            do_film(show, spec, ones)
        elif stage in ("open", "join", "send"):
            import frame
            getattr(frame, "do_" + stage)(show, spec)
        elif stage == "record":
            with ThreadPoolExecutor(2) as pool:
                for wave in cup.waves(ones):
                    list(pool.map(lambda one: do_record(show, spec, one), wave))
        elif stage == "words":  # 語りは LLM と声を待つだけなので 4 試合ずつ（記録は 2 試合ずつ）
            with ThreadPoolExecutor(4) as pool:
                list(pool.map(lambda one: globals()["do_" + stage](show, spec, one), ones))
        else:
            for one in ones:
                globals()["do_" + stage](show, spec, one)


if __name__ == "__main__":
    main()
