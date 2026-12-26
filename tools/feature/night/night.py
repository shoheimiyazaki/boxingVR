"""団体の大会を、1 本の中継番組にする。

  py -3 -X utf8 tools/feature/night/night.py <番組の場所> [段 ...]       場所には show.json（shows/night/*.json の写し）
  段: record 試合の記録 / words 語り / film 撮影 / build 試合ごとの組み立て / open 冒頭と結び / join つなぐ（省けば全部）/ send 送る用に試合ごとに切って縮める
  --only <試合の id,...> で試合を絞る。

試合 1 つが、1 つの番組の部品（<場所>/<id>/: card.json・record/・plan.json・words.json・clips/・part.mp4・part.wav）。説明は docs/commentary/NIGHT_SHOW.md。
環境変数 ARENA で exe、NIGHT_FILM=tower32 なら撮影をその PC で行う（tools/feature/night/farm.py）。
"""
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
import edit  # noqa: E402
import facts as F  # noqa: E402
import look as L  # noqa: E402
import shots as SH  # noqa: E402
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


# ---- 記録 ----
def do_record(show, spec, one):
    root = root_of(show, one)
    os.makedirs(f"{root}/record", exist_ok=True)
    card = one["card"] | {"seed": one["seed"]} | {k: spec[k] for k in ("hall", "light", "cloth") if k in spec} | ({"gear": one["gear"]} if "gear" in one else {})
    same = lambda c: {k: v for k, v in c.items() if k != "light"}  # 照明は見た目だけなので、変えても記録し直さない
    if os.path.exists(f"{root}/card.json") and same(read(f"{root}/card.json")) == same(card) and os.path.exists(f"{root}/record/bout.jsonl") and os.path.getsize(f"{root}/record/bout.jsonl"):  # 1 行の結果は、終わりに書かれる
        save(f"{root}/card.json", card)
        return
    save(f"{root}/card.json", card)
    runs = [subprocess.Popen([EXE, "feature", "--card", f"{root}/card.json", *x], stdout=subprocess.DEVNULL) for x in (["--clinic", f"{root}/record/bout"], ["--seeds", f"{one['seed']}-{one['seed']}", "--out", f"{root}/record/bout.jsonl"])]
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
    rows = [("当てた数", r["landed"], b["landed"], ""), ("頭への当たり", r["head"], b["head"], ""), ("いちばん速い当たり", r["fastest"], b["fastest"], "km/h")]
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
    tops = F.topics(f, one.get("topics"))
    spans = SH.spans(f, events, one.get("live", spec.get("live", 125)), [(t["at"], t["name"]) for t in tops["stop"]])
    out = {"tale": desk.tale(), "live": {}, "rest": {}, "topics": {}}
    call = {"who": "announcer", "say": f"{one['label'].replace(' ', '')}。{f.names['red']}、対、{f.names['blue']}。", "heat": 1}
    out["call"] = call | {"voice": desk.voice(call)}
    told = f.rounds[0][0]
    for k, (a, z) in enumerate(f.rounds):
        for s in [s for s in spans if s["round"] == k + 1]:
            out["live"][s["id"]] = desk.live(s, events, told)
            told = s["z"]
            for t in (t for t in tops["stop"] if t["name"] in s.get("stop", ())):
                out["topics"][t["name"]] = desk.topic(t, "いま、試合の時計を止めました。たった今の場面を戻して、解析します。終わったら、止めた所から試合を続けます。")
        if k + 1 < len(f.rounds):
            here = tops[f"rest{k + 1}"]
            aids = dressings(f, a, f.rounds[k + 1][0])
            if aids:
                rows = F.rest(f, k)
                seen = {x["who"] for x in aids}
                shown = "と".join(f"{f.names[x['who']]}の{F.where(x['part'], x['side'])}の{'添え木' if x['kind'] == 'splint' else '包帯'}" for x in aids)
                out["rest"][str(k + 1)] = {"aids": aids, "lines": desk.aid([r for r in rows if r["who"] in seen] + [r for r in rows if r["who"] not in seen and "休み" in r["text"]], 9 if len(aids) == 1 else 13, f"映るのは、{shown}。")}
            for t in here:
                out["topics"][t["name"]] = desk.topic(t, "休みの間の解析です。" if t is here[0] else "休みの時間が足りないので、次のラウンドの時計を止めたまま、もう 1 つ解析します。")
    how, detail = finish_words(f, org)
    out["verdict"] = desk.verdict(6, f"{how}　{'勝者 ' + f.names[f.winner] if f.winner else ''}　{detail}")
    for t in tops["end"]:
        out["topics"][t["name"]] = desk.topic(t, "試合の後の解析です。なぜ、この結果になったのか。" if t is tops["end"][0] else "もう 1 つ、解析します。")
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
    new = ear.check([(x["say"], x["voice"].get("phonemes")) for x in lines])
    for x in lines:
        if ear.apply(x["say"]) != x["say"]:
            x["voice"] = desk.voice(x)
    out |= {"spans": spans, "tops": tops, "how": [how, detail], "table": rows, "fixed": {str(k): v for k, v in fixed.items()}, "dropped": desk.dropped}
    save(f"{root}/words.json", out)
    print(one["id"], "語り", len(desk.said), "行・直し", len(fixed), "・落とし", len(desk.dropped), "・読みの直し", new, flush=True)


# ---- 撮り ----
def lasts(lines, least, pad=.7, lead=.35):
    """画面 1 つの長さ: 台詞の声の合計から。"""
    return max(least, lead + sum(x["voice"]["seconds"] + .22 for x in lines) + pad)


def plan(root):
    """撮りの一覧（語りの長さから）。返り値は (plan, takes)。"""
    f, w = Fight(root), read(f"{root}/words.json")
    events = F.events(f)
    spans = w["spans"]
    takes = SH.live(f, events, spans)
    p = {"spans": spans, "tale": {}, "beats": {}}
    for s in SIDES:
        p["tale"][s] = lasts(w["tale"][s], 7.5, .5)
        takes.append(SH.tale(f, s, p["tale"][s] + .1, "t" + s))
    for k, r in w["rest"].items():
        takes += [SH.rest(f, x, f"aid{k}{'ab'[i]}") for i, x in enumerate(r["aids"])]
    for name, t in ((t["name"], t) for rows in w["tops"].values() for t in rows):
        durs = {b["name"]: lasts(w["topics"][name][b["name"]], max(MIN[b["name"]], 3.9 * len(t.get("opened", [])) if b["name"] == "open" else 0)) for b in t["beats"]}
        made = SH.films(f, t, durs)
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
        self.cheers = []

    def talk(self, lines, at):
        """台詞を at（番組の秒）から順に置く。返り値は終わりの時刻。"""
        for x in lines:
            self.n += 1
            self.place(f"n{self.n}", x["say"], x["voice"], at, x["who"])
            at += x["voice"]["seconds"] + .22
        return at

    def tune(self, name, **k):
        self.music(f"../../../../music/{name}", **k)  # <番組の置き場>/music

    def captions(self):
        return [(a, z, (q, w)) for a, z, q, w in super().captions()]

    def mix(self, out):
        """客席の音を 1 本にしてから混ぜる。長さは絵のコマ数にぴったり合わせる。"""
        n = int(round(self.t * SR)) + SR
        x = np.zeros((n, 2), np.float32)
        base = os.path.dirname(os.path.dirname(os.path.dirname(self.root))) + "/crowd"
        amb = load(f"{base}/ambience.wav")
        loop = np.tile(amb, (n // len(amb) + 1, 1))[:n]
        env = np.zeros(n, np.float32)
        for a, z, gain in self.crowd:
            env[int(a * SR):int(z * SR)] = db(gain)
        k = int(.35 * SR)
        env = np.convolve(np.pad(env, (k // 2, k - k // 2 - 1), mode="edge")[::16], np.ones(k // 16) / (k // 16), mode="same")
        env = np.interp(np.arange(n), np.arange(len(env)) * 16 - k // 2, env).astype(np.float32)
        x += loop * env[:, None]
        for i, (at, kind, gain) in enumerate(self.cheers):
            edit.add(x, load(f"{base}/{kind}{i % 3}.wav"), at, db(gain))
        write(f"{self.root}/crowd.wav", x)
        self.beds = [(f"{self.root}/crowd.wav", 0.0, 0.0)]
        super().mix(out)
        with wave.open(out) as w:
            rate, frames = w.getframerate(), w.readframes(int(round(self.t * FPS)) * SR // FPS)
        with wave.open(out, "wb") as w:
            w.setnchannels(2), w.setsampwidth(2), w.setframerate(rate)
            w.writeframes(frames.ljust(int(round(self.t * FPS)) * SR // FPS * 4, b"\0"))


CROWD = {"vfc": (-17, -4), "wvc": (-16, -3), "ivf": (-18, -5), "vkf": (-27, -13)}  # 客席の地の音と、反応の大きさ [dB]


def still_frame(path, at):
    g = decode(path, at, .05)
    return next(g)


def compose(root, spec, one):
    """1 試合の部品を組む。"""
    f, w, p = Fight(root), read(f"{root}/words.json"), read(f"{root}/plan.json")
    org = spec["org"]
    th = L.THEMES[org]
    s = Part(root, th)
    amb, cheer = CROWD[org]
    look = th["look"]
    events = F.events(f)
    rows = [(x["t"], x["by"], F.spot(x), f"{x['tool']} {F.kmh(x['speed'])} km/h", x["weight"] > F.BIG) for x in f.blows if x["weight"] >= F.SMALL]
    rows += [(t, who, F.GAUGE.get(c, c) + " 一本" if good else "反則", "", True) for t, who, c, good in f.points()]
    rows += [(t, who, "受け", f.people[who]["gear"] or "", False) for i, (t, who, _) in enumerate(f.b.parries) if not any(x == who and 0 < t - q < .8 for q, x, _ in f.b.parries[:i])]
    rows.sort(key=lambda r: r[0])

    # --- 紹介 ---
    s.chapter("tale")
    a0 = s.t
    s.tune(f"{org}_intro", gain=-15, fade_in=.3)
    if w.get("call"):
        import frame
        d = lasts([w["call"]], 3.4, .5)
        show = os.path.dirname(root)
        done = [x["id"] for x in spec["fights"]].index(one["id"])
        s.card(d, backdrop(th, L.fight_list(th, spec["title"], [r if i < done else r[:4] + (None,) for i, r in enumerate(frame.rows_of(show, spec, True))], upto=done)))
        s.talk([w["call"]], a0 + .5)
    for side in SIDES:
        d = p["tale"][side]
        s.sound("whoosh", gain=-9)
        s.clip("t" + side, 0, d, look=look, over=[L.tale(th, f, side, None, side == "blue")], gain=-14)
        s.talk(w["tale"][side], s.items[-1].start + .35)
    s.crowd.append((a0, s.t, amb - 2))

    # --- 試合 ---
    spans = p["spans"]
    clean = {k: v for k, v in w["live"].items()}
    old = None
    for k, (ra, rz) in enumerate(f.rounds):
        s.chapter(f"r{k + 1}")
        start = s.t
        s.stop(at=.2, fade=.8) if s.songs else None
        if k + 1 <= len(f.rounds):
            s.sound("ding", at=.25, gain=-5)
        for sp in [x for x in spans if x["round"] == k + 1]:
            begin = s.t
            gap = old is not None and sp["a"] - old > .6
            for j, c in enumerate(sp["cuts"]):
                offset = c["a"]
                now = (lambda t, o=offset: o + t)
                over = [L.board(th, f, now), L.calls(th, rows, now), L.count(th, f, now)]
                if gap and j == 0:
                    over.append(L.skipped(th, sp["a"] - old))
                    s.sound("whoosh", gain=-12)
                s.clip(c["take"], 0, round((c["z"] - c["a"]) * FPS) / FPS, look=look, over=over, gain=1)
            for x in clean.get(sp["id"], []):
                s.n += 1
                s.place(f"n{s.n}", x["say"], x["voice"], begin + x["p"], x["who"])
            for t, weight, text, _ in events:
                if sp["a"] <= t < sp["z"] and weight >= 2 and not text.endswith("開始"):
                    big = weight >= 3
                    if not s.cheers or begin + t - sp["a"] - s.cheers[-1][0] > (1.2 if big else 2.4):
                        s.cheers.append((begin + t - sp["a"] + .12, "eruption" if "倒れた" in text or "一本" in text else "cheer" if big else "ooh", cheer - (0 if big else 4)))
            old = sp["z"]
            for t in (t for t in w["tops"].get("stop", ()) if t["name"] in sp.get("stop", ())):  # 試合の時計を止めて、解析を挟む
                s.crowd.append((start, s.t, amb))
                began = s.t
                s.tune(f"{org}_lab", at=.2, gain=-19, fade_in=.6)
                analysis(s, f, w, p, t, th, lambda q, i: -1.0)
                s.stop(at=-.6, fade=.7)
                s.crowd.append((began, s.t, amb - 9))
                start = s.t
        s.crowd.append((start, s.t, amb))
        last = k + 1 == len(f.rounds)
        if not last:
            old = f.rounds[k + 1][0]
            s.chapter(f"rest{k + 1}")
            began = s.t
            left = (lambda t, item, b=began: BREAK - (item + t - b))
            s.sound("ding", gain=-5)
            s.tune(f"{org}_lab", at=.6, gain=-19, fade_in=1.2)
            r = w["rest"].get(str(k + 1))
            if r:
                first, d = s.t, lasts(r["lines"], 5.0 * len(r["aids"]), .4) / len(r["aids"])
                for i, x in enumerate(r["aids"]):
                    take, item = f"aid{k + 1}{'ab'[i]}", s.t
                    s.clip(take, 0, min(d, s.length(take) - .05), look=look, over=[L.dressing(th, f, x, lambda t, o=x["t"] - 1.2: o + t), L.resting(th, lambda t, i=item, left=left: left(t, i))], gain=-3)
                s.talk(r["lines"], first + .3)
            for t in w["tops"][f"rest{k + 1}"]:
                analysis(s, f, w, p, t, th, left)
            s.stop(at=-.6, fade=.8)
            s.crowd.append((began, s.t, amb - 9))
    # --- 決着 ---
    s.chapter("end")
    began = s.t
    how, detail = w["how"]
    c = spans[-1]["cuts"][-1]
    d = max(4.6, lasts(w["verdict"], 4.2, .5))
    s.sound("boom", gain=-3)
    s.freeze(c["take"], max(0, s.length(c["take"]) - .15), d, look=look, zoom=.05, over=[L.verdict(th, f, how, detail)])
    s.talk(w["verdict"], began + .5)
    s.cheers.append((began + .1, "roar", cheer))
    s.crowd.append((began, s.t, amb + 1))
    began = s.t
    if w["tops"]["end"]:
        s.tune(f"{org}_lab", at=.2, skip=12, gain=-18, fade_in=1.0)
        for t in w["tops"]["end"]:
            analysis(s, f, w, p, t, th, None)
        s.stop(at=-.6, fade=.8)
    s.crowd.append((began, s.t, amb - 10))
    # --- 数字 ---
    s.chapter("stats")
    began = s.t
    s.tune(f"{org}_intro", skip=10, gain=-16, fade_in=.6)
    d = lasts(w["stats"], 9.0, 1.2)
    s.card(d, backdrop(th, L.stats(th, f, w["table"])))
    s.talk(w["stats"], began + .8)
    s.stop(at=-.5, fade=.9)
    s.crowd.append((began, s.t, amb - 6))
    return s


def backdrop(th, draw):
    """図だけの画面の地: 団体の色の薄い段。"""
    base = np.zeros((L.H, L.W, 3), np.float32)
    top, low = (np.array(th["panel"], np.float32), np.array(th["panel"], np.float32) * (.93 if L.light(th) else 1.0) + (0 if L.light(th) else 13))
    base[:] = (low + (top - low) * np.linspace(1, 0, L.H)[:, None, None])
    for x in range(0, L.W, 120):  # 薄い方眼
        base[:, x:x + 1] = base[:, x:x + 1] * .92 + np.array(th["soft"], np.float32) * .08
    for y in range(0, L.H, 120):
        base[y:y + 1] = base[y:y + 1] * .92 + np.array(th["soft"], np.float32) * .08
    base = base.astype(np.uint8)

    def make(f, t, dur):
        f[:] = base
        draw(f, t, dur)
    return make


CAUSED = ("blow", "loss")  # 1 回の瞬間から、体の中・その後へ続く題材
TITLES = {"blood": "失血から意識まで", "breath": "腹への当たりと息", "fold": "腹への当たりと、体を支える力", "guard": "受けの瞬間", "ippon": "一本の条件"}


def title_of(f, t):
    if t["kind"] == "blow":
        x = min((x for x in f.blows if x["by"] == t["by"]), key=lambda x: abs(x["t"] - t["t"]))
        return f"{f.names[t['by']]}の{x['tool']} → {f.names[t['to']]}の{F.spot(x)}"
    if t["kind"] == "ippon":
        return f"{f.names[t['by']]}の{t['call']}"
    if t["kind"] == "loss":
        return f"{f.names[t['to']]}　{t['what']}が離れた瞬間"
    return f"{f.names[t['to']]}　{TITLES[t['kind']]}"


def analysis(s, f, w, p, t, th, left):
    """解析 1 題。left(区間の秒, 区間の始まり) は休みの残り（試合の後は None）。"""
    name, beats, look = t["name"], p["beats"][t["name"]], th["look"]
    title = title_of(f, t)
    chain = t["chain"]
    x = min((x for x in f.blows if x["by"] == t["by"]), key=lambda x: abs(x["t"] - t["t"]), default=None) if t["kind"] in ("blow", "ippon") else None
    if t["kind"] == "blow":
        chain = F.chain_now(f, x, chain)
    names = [b["name"] for b in t["beats"]]
    for no, beat in enumerate(names):
        lines, plan_, item = w["topics"][name].get(beat, []), beats[beat], s.t
        clock = (lambda q, i=item: left(q, i)) if left else None
        step = {"hit": 0, "open": 0, "inside": 1 if t["kind"] in CAUSED else 2, "curve": 1, "body": 2}[beat]
        frame = L.lab(th, title, step, chain, clock)
        s.sound("whoosh" if no == 0 else "tick", gain=-7 if no == 0 else -10)
        d, takes = plan_["dur"], plan_["takes"]
        if beat == "hit":
            one, two = takes
            n1 = s.length(one) - .02
            s.clip(one, 0, n1, look=look, over=[L.slow_tag(th, SH.HIT_SLOW), frame], gain=-2)
            rest_ = max(4.5, d - n1)
            cam = L.Camera(f"{s.root}/clips/{two}.cam.csv")
            hit = cam.frame(t["t"])
            fr = (lambda q, h=hit: min(int(q * FPS), h))
            over = []
            swung = t["to"] if t.get("own") else t["by"]  # 数字を付ける方の武器
            for side in ((swung,) if t["kind"] not in ("guard", "loss") or t.get("own") else SIDES):
                spot = "tip" if f.people[side]["weapon"] and (x is None or x["kind"] == "weapon") else nearest_hand(f, side, SH.contact(f, t), t["t"])
                over.append(L.trail(th, cam, f, side, spot, t["t"], fr, color=th["second"] if side == swung else th["accent"], label=side == swung))
            over.append(L.impact(th, cam, f, SH.contact(f, t), fr, hit, F.spot(x) if x else F.ROOT_NAME[t["part"][0]] if t["kind"] == "loss" else "接触"))
            wait = hit / FPS
            if t["kind"] == "ippon":
                over.append(L.gauges(th, t["gauge"], start=wait))
            elif t["kind"] == "loss" and t["speed"]:
                over.append(L.readouts(th, [("自分の刃の速さ" if t["own"] else "武器どうしがぶつかる速さ", F.kmh(t["speed"]), "km/h", "", min(1, t["speed"] / 22))], start=wait))
            elif x:
                g = f.people[t["by"]]["weapon"] if x["kind"] == "weapon" else None
                cards = [("ぶつかる速さ", F.kmh(x["speed"]), "km/h", "相手の動きも込み", min(1, x["speed"] / 22)), ("乗っていた重さ", round(x["mass"], 1), "kg", f"{x['tool']}{'の残りは' if f.gear_kg(x['by'], x['t']) < g['massKg'] else '全体は'} {f.gear_kg(x['by'], x['t']):.1f} kg" if g else (f"うち体の分 {round(100 * x.get('share', 0))}%" if x.get("share") else ""), min(1, x["mass"] / 6))]
                if g and x["main"]["edge"] is not None and not g["blunt"]:
                    cards.append(("当たり方", F.manner(f, x), "", "刃の無い所が当たった" if F.manner(f, x) == F.SHAFT else "武器の軸に沿って進んだ" if F.manner(f, x) == "突き" else f"刃の向きのずれ {x['main']['edge']:.0f} 度" if x["main"]["edge"] <= 90 else "刃と逆の側", None))
                elif g:
                    cards.append(("当たり方", F.manner(f, x), "", "金属の頭でなく、柄" if F.manner(f, x) == F.SHAFT else "刃が無い: 面で押し潰す", None))
                over.append(L.readouts(th, cards, start=wait))
            start = s.t
            s.put(rest_, held(two, hit, look), audio=f"{s.root}/clips/{two}.wav", audio_from=0, gain=-2, over=over + [L.slow_tag(th, SH.SHOW_SLOW), L.lab(th, title, step, chain, (lambda q, i=start: left(q, i)) if left else None)], name=two)
            s.sound("tick", at=wait, gain=-6, last=True)
        elif beat == "inside":
            base = [f"{s.root}/clips/{k}" for k in takes]
            cam = L.Camera(base[0] + ".cam.csv")
            q1, q2 = min(1.4, d * .15), min(4.2, d * .42)
            s.put(d, L.scan(th, base, (q1, q2)), over=[L.layer_tag(th, (q1, q2)), L.wound_labels(th, cam, wounds(f, t), q1 + .6), frame], name=takes[0], audio=None)
            s.sound("static", at=q1, gain=-20, last=True)
            s.sound("static", at=q2, gain=-20, last=True)
        elif beat == "body":
            a, speed = t["last"] + .12, None
            take = takes[0]
            speed = take_speed(s.root, take)
            now = (lambda q, a=a, v=speed: a + q * v)
            keys = ["consciousness", "tone", "core"] if x and x["core"][0] - x["core"][1] > .12 else ["consciousness", "brain_oxygen", "blood"] if x is None or x["winded"] < .15 else ["consciousness", "winded", "blood_oxygen"]
            z = a + d * speed
            s.clip(take, 0, d, look=look, over=[L.graph(th, f, t["to"], keys, t["t"] - 1.0, max(z, t["t"] + 3), (1190, 330, 1660, 640), now, marks=[(t["t"], "当たり")], title=f"{f.names[t['to']]}の体"), L.slow_tag(th, speed), frame], gain=-4)
        elif beat == "open":
            srcs = [next((q for q in t["sources"] if abs(q["t"] - t["opened"][i][0]) < 1), None) if t["kind"] == "blood" else None for i in range(len(takes))]
            for no, (i, a, z) in enumerate(spoken_order([q["name"] if q else "" for q in srcs], lines, d)):
                k, each, src = takes[i], z - a, srcs[i]
                n = s.length(k) - .02
                stretch = max(1.0, min(2.4, (each - .8) / n))  # 解説が長い所は、もっとゆっくり流して止め絵を短くする
                note = L.source_tag(th, src, f) if src else None
                start = s.t
                s.put(each, held(k, int(n * FPS), look, stretch), audio=f"{s.root}/clips/{k}.wav", audio_from=0, gain=-3, over=[v for v in (note, L.slow_tag(th, SH.OPEN_SLOW / stretch), L.lab(th, title, step, chain, (lambda q, i=start: left(q, i)) if left else None)) if v], name=k)
                if no:
                    s.sound("tick", gain=-9, last=True)
        elif beat == "curve":
            until = min(t["until"], t["down"] + 1.5 if t["down"] and t["kind"] != "fold" else t["until"])
            a = t.get("since", f.rounds[0][0])
            now = (lambda q, a=a, z=until, d=d: a + (z - a) * min(1, q / (d * .72)))
            keys = ["blood", "pressure", "brain_oxygen", "consciousness"] if t["kind"] == "blood" else ["pressure", "core", "tone", "consciousness"] if t["kind"] == "fold" else ["winded", "blood_oxygen", "brain_oxygen", "consciousness"]
            marks = [(o, L.short(f, t, i)) for i, (o, _) in enumerate(t["opened"])] + ([(t["down"], "倒れる")] if t["down"] else [])
            order = [3, 2, 1, 0]
            s.card(d, backdrop(th, lambda g, q, dd: None), over=[L.graph(th, f, t["to"], [keys[i] for i in order], a, until, (240, 260, 1580, 720), now, marks=marks, title=f"{f.names[t['to']]}の体", back=False), frame])
        s.talk(lines, item + .35)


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


def held(take, last, look, stretch=1.0):
    """撮りを last コマ目まで流し、そこで止める。stretch 倍の長さに伸ばして流せる。"""
    def make(show, it):
        n, frame = 0, None
        for g in decode(f"{show.root}/clips/{take}.mp4", 0, it.dur, look):
            if n <= last:
                frame = g
            for _ in range(int((n + 1) * stretch) - int(n * stretch)):
                yield frame.copy()
            n += 1
        while True:
            yield frame.copy()
    return make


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


def themed(th):
    edit.subtitle = lambda f, row, alpha: L.sub(f, th, row, alpha)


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
        themed(L.THEMES[spec["org"]])
        if os.path.basename(show) in ("open", "close"):
            import frame
            s = frame.compose(parent, spec, os.path.basename(show))
        else:
            s = compose(show, spec, next(x for x in spec["fights"] if x["id"] == os.path.basename(show)))
        s.render(args[2], args[3], len(args) > 4 and args[4] == "1")
        return
    spec = read(f"{show}/show.json")
    themed(L.THEMES[spec["org"]])
    stages = args[1:] or ["record", "words", "film", "build", "open", "join"]
    ones = [x for x in spec["fights"] if not only or x["id"] in only.split(",")]
    for stage in stages:
        if stage == "film":
            do_film(show, spec, ones)
        elif stage in ("open", "join", "send"):
            import frame
            getattr(frame, "do_" + stage)(show, spec)
        elif stage in ("record", "words"):  # 記録は 2 試合ずつ、語りは（LLM と声を待つだけなので）4 試合ずつ
            with ThreadPoolExecutor(2 if stage == "record" else 4) as pool:
                list(pool.map(lambda one: globals()["do_" + stage](show, spec, one), ones))
        else:
            for one in ones:
                globals()["do_" + stage](show, spec, one)


if __name__ == "__main__":
    main()
