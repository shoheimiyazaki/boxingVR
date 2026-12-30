"""大会の枠: 冒頭（見せ場・題・今夜のカード）と結び（結果・今夜のデータ）、部品をつないだ 1 本。

冒頭の言葉は show.json の "open": [{"on": "teaser"|"title"|"list", "who", "say"}]。結びの言葉は、今夜のデータの表から書かせる（"close" に書けばそれを使う）。
"""
import json
import os
import subprocess
import wave
from functools import cache
from types import SimpleNamespace

import numpy as np
import cup
import cup_vkf

import facts as F
import look as L
import shots as SH
import tv as TV
import views as V
from bout import voices
from edit import FPS
from fight import SIDES, Fight
from night import CROWD, URL, Part, finish_words, lasts, read, root_of, save

NAMES = {"vfc": "武器データ", "wvc": "一撃データ", "ivf": "パンチデータ", "vkf": "一本データ"}


def rows_of(show, spec, results=False):
    out = []
    for one in spec["fights"]:
        f = Fight(root_of(show, one))
        gear = [f.people[s]["gear"] for s in SIDES]
        note = one.get("sub") or ("　対　".join(gear) if all(gear) and spec["org"] != "vkf" else "　対　".join(f.people[s]["country"] for s in SIDES))
        how, detail = finish_words(f, spec["org"])
        out.append((one["label"], f.names["red"], f.names["blue"], note, (f"{f.names[f.winner]}　{how}" if f.winner else how) if results else None))
    return out


def middle(v):
    return float(np.median(v)) if len(v) else 0.0


def data(show, spec):
    """今夜の全部の試合からの表: (見出し, 行)。行の値は記録の数。"""
    org, rows, dots = spec["org"], [], []
    for one in spec["fights"]:
        f = Fight(root_of(show, one))
        for s in SIDES:
            p, mine = f.people[s], [x for x in f.blows if x["by"] == s]
            if org == "vfc":
                mine = [x for x in mine if x["kind"] == "weapon"] or mine
                if not mine:
                    continue
                w = p["weapon"]
                real = [x for x in mine if x["weight"] >= F.SMALL]
                rows.append([p["gear"] or "拳と蹴り", f.names[s], w["massKg"] if w else "はめる", F.kmh(max(x["speed"] for x in mine)), middle([x["mass"] for x in real]), middle([x["ml"] for x in real]), sum(x["bleed"] for x in mine), "刃なし" if w and w["blunt"] else "刃"])
                dots += [(p["gear"] or "拳と蹴り", F.kmh(x["speed"]), x["mass"], x["ml"]) for x in real]  # 表と同じ、主な当たりだけ
            elif org == "vkf":
                for t, who, call, good in f.points():
                    if who == s and good:
                        x = min((x for x in mine if -.6 < t - x["t"] < 2.5), key=lambda x: abs(t - x["last"]), default=None)
                        if x:
                            q = next((q for q in x["touch"] if q["target"] == call), None) or max(x["touch"], key=lambda q: q["speed"])
                            rows.append([F.GAUGE.get(call, call), f.names[s], F.kmh(q["speed"]), max(0, q["from_tip"] or 0) * 100, q["edge"] or 0, f.clock(t)[1]])
            elif mine:
                x = max(mine, key=lambda x: x["energy"])
                rows.append([f.names[s], x["tool"], F.spot(x), F.power(org, x)[0], x["mass"], sum(F.spot(y) in ("頭", "こめかみ", "あご", "鼻", "目", "首") for y in mine), len(mine)])
    return rows, dots


HEADS = {
    "vfc": [("武器", 170, "lm", None, 0), ("選手", 520, "lm", None, 0), ("重さ", 860, "rm", "kg", 1), ("最速", 1060, "rm", "km/h", 0), ("乗った重さ", 1270, "rm", "kg", 1), ("1 打の傷", 1490, "rm", "mL", 0), ("開いた出血", 1750, "rm", "mL/秒", 0)],
    "wvc": [("選手", 170, "lm", None, 0), ("最も強い一撃", 520, "lm", None, 0), ("当たった所", 860, "lm", None, 0), ("強さ", 1200, "rm", "J", 0), ("乗った重さ", 1430, "rm", "kg", 1), ("頭へ", 1590, "rm", "発", 0), ("当てた数", 1750, "rm", "発", 0)],
    "vkf": [("技", 170, "lm", None, 0), ("選手", 420, "lm", None, 0), ("速さ", 960, "rm", "km/h", 0), ("切っ先から", 1230, "rm", "cm", 0), ("刃筋のずれ", 1480, "rm", "度", 0), ("時間", 1750, "rm", "秒", 0)],
}
HEADS["ivf"] = HEADS["wvc"]


def seated(lines):
    """show.json の台詞 [{"on", "who": 実況|解説, "say"}] の話し手を、放送席の席の名にする。"""
    import words as WD
    return [x | {"who": WD.SEATS.get(x["who"], x["who"])} for x in lines]


def words(show, spec):
    """冒頭と結びの声。"""
    import words as WD
    voices(f"{show}/x")
    org, path = spec["org"], f"{show}/frame.json"
    rows, dots = data(show, spec)
    everyone = {f"{i}{s}": Fight(root_of(show, one)).names[s] for i, one in enumerate(spec["fights"]) for s in SIDES}
    os.makedirs(f"{show}/close", exist_ok=True)
    desk = WD.Desk(SimpleNamespace(names=everyone, card=spec["fights"][0]["card"]), org, spec["about"], f"{show}/close", URL)
    opening = []
    for x in seated(spec["open"]):
        opening.append(x | {"voice": desk.voice(x)})
    results = rows_of(show, spec, True)
    heads = HEADS[org]
    table = "\n".join(" / ".join(f"{h[0]} {v if isinstance(v, str) else format(v, '.1f' if h[4] else '.0f')}{'' if isinstance(v, str) else h[3] or ''}" for h, v in zip(heads, r)) + (f" / {r[7]}" if len(r) > 7 else "") for r in rows)
    ground = table + "\n結果: " + "。".join(f"{r[0]} {r[1]} 対 {r[2]}: {r[4]}" for r in results)
    extra = {"vfc": "画面は 2 つ。\"plot\": 当たりの 1 つ 1 つを点にした図（横が速さ、縦が乗っていた重さ、点の大きさが失わせた組織の量）、\"table\": 武器ごとの表。「1 打の傷」は 1 回の当たりで失わせた組織の量（真ん中の値）、「開いた出血」はその武器が開けた傷の出血の合計。武器の重さ・刃の有る無しと、乗った重さ・傷・出血が、今夜どう結び付いていたかを話します。",
             "wvc": "画面は 1 つ、\"table\": 選手ごとの、いちばん重い一撃の表。拳に乗った重さのうち、体の分がどれだけあったかが、今夜の決着とどう結び付いていたかを話します。",
             "ivf": "画面は 1 つ、\"table\": 選手ごとの、いちばん重い一撃の表。階級の違う選手の数字を比べて、今夜何が決着を分けたかを話します。",
             "vkf": "画面は 1 つ、\"table\": 一本データの表。一本になった打ちに共通していたことと、技による違いを話します。"}[org]
    closing = [x | {"voice": desk.voice(x)} for x in seated(spec["close"])] if "close" in spec else desk.ask(f"""今夜の全部の試合が終わりました。番組の最後に、今夜のデータをまとめます。
{extra}
その後、"results" の画面で今夜の結果の一覧を出して、放送を締めます（ここは 9 秒くらい）。

記録:
{ground}

頼むこと: 画面ごとの台詞。{'plot は 20 秒、table は 24 秒' if org == 'vfc' else 'table は 26 秒'}まで（1 秒に約 6 字）。各台詞に、画面を "on" で付けます。""", ground, ("on",))
    fixed = {} if spec.get("close") else desk.judge()
    desk.mind.close()
    closing = [x | {k: v for k, v in fixed[x["id"]].items() if k in ("say", "voice")} if fixed.get(x.get("id")) else x for x in closing if x.get("id") not in fixed or fixed[x["id"]]]
    save(path, {"open": opening, "close": closing, "rows": rows, "dots": dots, "results": results, "dropped": desk.dropped, "fixed": {str(k): v for k, v in fixed.items()}})
    for x in opening + closing:
        print(" ", x["on"], x["who"][:3], x["say"])


def teasers(show, spec):
    """冒頭の見せ場: 試合ごとに、結果の出ない大きな当たりのスロー。"""
    out = []
    for one in cup.waves(spec["fights"])[0]:  # 勝ち抜きの大会は 1 回戦だけ（後の試合の顔ぶれで、勝ち上がりが分かる）
        w = read(f"{root_of(show, one)}/words.json")
        first = next((t for k in sorted(w["tops"]) if k != "end" for t in w["tops"][k] if t["kind"] in ("blow", "guard", "ippon")), None) or next((t for t in w["tops"]["end"] if t["kind"] in ("blow", "ippon", "guard")), None)
        if first:
            out.append((one, first))
    return out


def eyes(show, spec):
    """視点で見せる団体の結び: 試合ごとに、最後に解説した 1 発の、打たれた側の目線 [(撮りの場所, 選手, 色)]。"""
    out = []
    for one in spec["fights"]:
        f = Fight(root_of(show, one))
        w = read(f"{f.root}/words.json")
        last = [t for k in sorted(w["tops"], key=lambda k: (k == "end", k)) for t in w["tops"][k] if t.get("view")][-1:]
        out += [(f"../../{one['id']}/clips/{t['name']}e{t['to'][0]}", f.names[t["to"]], t["to"]) for t in last]
    return out


def compose(show, spec, part):
    """冒頭（見せ場をつなぐ → ロゴ → 対戦カード）と、結び（武器のデータ → 結果）。"""
    org = spec["org"]
    th, fr = L.THEMES[org], read(f"{show}/frame.json")
    s = Part(f"{show}/{part}", th)
    amb, cheer = CROWD[org]
    rows = [tuple(r) for r in fr["results"]]
    if part == "open":
        by = {k: [x for x in fr["open"] if x["on"] == k] for k in ("teaser", "title", "list")}
        s.chapter("open")
        shots = teasers(show, spec)
        d = lasts(by["teaser"], 1.7 * len(shots), .4)
        each = d / len(shots)
        for one, t in shots:
            take = f"../../{one['id']}/clips/{t['name']}h1"
            hit = L.Camera(f"{s.root}/clips/{take}.cam.csv").frame(t["t"]) / FPS
            a = max(0, min(s.length(take) - each - .05, hit - each * .62))
            s.clip(take, a, a + each, look=th["look"], gain=1)
            s.cheer(s.items[-1].start + each * .6, "roar", cheer - 3)
        s.talk(by["teaser"], .4)
        s.wipe()
        began = s.t
        s.card(lasts(by["title"], 5, .8), TV.screen(org, TV.title(org, spec["lead"], spec["title"], spec["note"])))
        s.talk(by["title"], began + .8)
        s.effect("wail", began + .1, cheer + 14)
        s.wipe()
        began = s.t
        s.card(lasts(by["list"], 7, .8), TV.screen(org, tree(show, spec, "組み合わせ", spec["fights"][0]["id"]) if "bracket" in spec else TV.bill(org, "本日の対戦カード", [r[:4] + (None,) for r in rows])))
        s.talk(by["list"], began + .6)
        s.wipe()
        s.crowd.append((0, s.t, amb))
        s.finish(org)
        return s
    by = {k: [x for x in fr["close"] if x["on"] == k] for k in ("plot", "views", "table", "results")}
    if by["plot"] or by["table"] or by["views"]:
        s.chapter("close")
    if by["plot"]:
        picks = list(dict.fromkeys(r[0] for r in fr["rows"]))
        s.card(lasts(by["plot"], 14, .8), backdrop(th, L.weapon_plot(th, fr["dots"], picks)))
        s.talk(by["plot"], .6)
    if by["views"]:
        began, shots, skin = s.t, eyes(show, spec), L.of(org)
        each = lasts(by["views"], 2.4 * len(shots), .6) / len(shots)
        for take, name, side in shots:
            n = s.length(take) - .02
            hit = .68 * n  # 撮りの中で当たる所（views.films と同じ割合）
            a = max(0, min(n - each, hit - each * .6))
            s.clip(take, a, min(n, a + each), look=th["look"], over=[V.eyelid, TV.frame(org), TV.slow(V.SEEN, org), skin.eyes(name, side, "打たれた側")], gain=-2)
        s.talk(by["views"], began + .4)
        s.wipe()
        s.crowd.append((0, s.t, amb - 3))
    if by["table"]:
        began = s.t
        s.card(lasts(by["table"], 12, 1.0), backdrop(th, L.sheet(th, NAMES[org], HEADS[org], fr["rows"])))
        s.talk(by["table"], began + .8)
        s.wipe()
        s.crowd.append((0, s.t, amb - 3))
    s.chapter("results")
    began = s.t
    s.card(lasts(by["results"], 9, 2.5), TV.screen(org, tree(show, spec, "大会の結果") if "bracket" in spec else TV.bill(org, "本日の結果", rows)))
    s.talk(by["results"], began + .9)
    s.effect("applause1", began + .3, cheer + 17)
    s.cheer(began + .3, "cheer", cheer)
    s.crowd.append((began, s.t - .3, amb))
    s.finish(org)
    return s


def tree(show, spec, title, until=None):
    """勝ち抜きの大会の、試合 until の前までの勝ち上がり表。"""
    return cup_vkf.bracket(spec["org"], title, *cup.state(show, spec, cache(lambda i: Fight(f"{show}/{i}")), until))


def backdrop(th, draw):
    """数の表の画面: 団体の色の地に、濃い板。"""
    org = th["org"].lower()

    def make(f, t, dur):
        f[:] = TV.ground(org)
        L.box(f, 100, 40, L.W - 60, 936, th["panel"], .9)
        draw(f, t, dur)
    return make


def do_open(show, spec):
    words(show, spec)
    for part in ("open", "close"):
        os.makedirs(f"{show}/{part}", exist_ok=True)
        s = compose(show, spec, part)
        print(part, f"{s.t:.1f} 秒", s.warnings, s.missing)
        s.mix(f"{show}/{part}/part.wav")
        s.render_all(f"{show}/{part}/part.mp4")


def do_join(show, spec):
    parts = [f"{show}/open"] + [root_of(show, one) for one in spec["fights"]] + [f"{show}/close"]
    open(f"{show}/list.txt", "w").writelines(f"file '{p}/part.mp4'\n" for p in parts)
    with wave.open(f"{show}/all.wav", "wb") as out:
        out.setnchannels(2), out.setsampwidth(2), out.setframerate(48000)
        for p in parts:
            with wave.open(f"{p}/part.wav") as w:
                out.writeframes(w.readframes(w.getnframes()))
    name = f"{os.path.dirname(os.path.dirname(show))}/{spec['file']}.mp4"
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-f", "concat", "-safe", "0", "-i", f"{show}/list.txt", "-i", f"{show}/all.wav", "-map", "0:v", "-map", "1:a", "-c:v", "copy", "-af", "volume=-0.8dB", "-c:a", "aac", "-b:a", "224k", "-movflags", "+faststart", name], check=True)
    os.remove(f"{show}/all.wav")
    at, marks = 0.0, []
    for p in parts:
        with wave.open(f"{p}/part.wav") as w:
            marks.append({"part": os.path.basename(p), "at": round(at, 2), "seconds": round(w.getnframes() / 48000, 2)})
            at += w.getnframes() / 48000
    save(f"{show}/marks.json", marks)
    print(name, f"{at:.1f} 秒", json.dumps(marks, ensure_ascii=False))


SEND_MIB, SEND_AUDIO = 28.5, 96  # 1 本の上限 [MiB]（送れるのは 30 まで）と、音 [kbit/s]


def pieces(marks, total):
    """つないだ番組を、送る 1 本ずつに分ける [(名前, 始まり, 終わり)]。冒頭は始めの試合に、結びは最後の試合に付ける。"""
    fights = [m for m in marks if m["part"] not in ("open", "close")]
    starts = [0.0] + [m["at"] for m in fights[1:]] + [total]
    return [(m["part"], a, z) for m, a, z in zip(fights, starts, starts[1:])]


def do_send(show, spec):
    """送る用: 試合ごとに切り、960x540・30 fps へ縮める（音は残す）。1 本が SEND_MIB に収まる速さで書く。"""
    marks = read(f"{show}/marks.json")
    out = f"{os.path.dirname(os.path.dirname(show))}/send"
    os.makedirs(out, exist_ok=True)
    for n, (name, a, z) in enumerate(pieces(marks, marks[-1]["at"] + marks[-1]["seconds"]), 1):
        rate = min(1500, int(SEND_MIB * 8 * 1024 * 1.024 / (z - a) - SEND_AUDIO - 12))
        path = f"{out}/{spec['file']}-{n}-{name}.mp4"
        subprocess.run(["ffmpeg", "-y", "-v", "error", "-ss", f"{a:.3f}", "-t", f"{z - a:.3f}", "-i", f"{os.path.dirname(out)}/{spec['file']}.mp4", "-vf", "fps=30,scale=960:540:flags=lanczos",
                        "-c:v", "h264_nvenc", "-preset", "p7", "-multipass", "fullres", "-rc", "vbr", "-b:v", f"{rate}k", "-maxrate", f"{rate * 2}k", "-bufsize", f"{rate * 4}k", "-pix_fmt", "yuv420p",
                        "-c:a", "aac", "-b:a", f"{SEND_AUDIO}k", "-movflags", "+faststart", path], check=True)
        print(path, f"{os.path.getsize(path) / 2 ** 20:.1f} MiB", f"{z - a:.0f} 秒", f"{rate} kbit/s")
