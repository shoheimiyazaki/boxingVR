"""1 試合を、ライブの版の番組にする: 先を知らない実況と解説が、時計を止め、巻き戻し、次を読みながら見る。

  py -3 -X utf8 tools/feature/bout/live.py <場所> [段 ...]     場所には card.json（今の版 bout.py と同じ札）

段（省けば全部、上から順）: record 試合の記録 / talk 2 人の言葉（live_talk.py）/ shoot 撮り / build 書き出し。できあがりは <場所>/<場所の名前>_live.mp4。
記録と撮りは今の版（bout.py）と同じ場所に置き、同じ物は使い回す。環境変数は ARENA・TALK_MODEL（既定 sonnet）。説明は docs/commentary/BOUT_SHOW.md。
"""
import os
import subprocess
import sys
import time

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import bout  # noqa: E402
import edit  # noqa: E402
import live_plan  # noqa: E402
import live_screens as L  # noqa: E402
import live_talk  # noqa: E402
import record  # noqa: E402
import screens as S  # noqa: E402
from edit import still  # noqa: E402

STAGES = ("record", "talk", "shoot", "build")
STILL = S.LOOK + ",eq=saturation=.62:brightness=-.03"
ZOOM = .045


def material(root):
    b, card, people = record.load(root)
    return b, card, people, *live_plan.program(b, max(p["profile"]["heightCm"] for p in people.values()))


def do_record(root):
    bout.do_record(root)


def do_talk(root):
    bout.voices(root)
    b, card, people, blocks, _ = material(root)
    x = live_talk.run(root, b, card, people, blocks, bout.URL, os.environ.get("TALK_MODEL", "sonnet"), bout.REPO)
    bout.save(f"{root}/live.json", x)
    open(f"{root}/live/transcript.md", "w", encoding="utf-8").write(live_talk.transcript(x))
    print(f"{x['segs'][-1]['at'] + x['segs'][-1]['dur']:.0f} 秒、台詞 {len(x['lines'])}、読み {len(x['reads'])}、費用（API 換算）{x['cost']} ドル")


def do_shoot(root):
    _, card, _, _, takes = material(root)
    bout.shoot(root, card, takes)


def do_build(root):
    s = show(root)
    crowd(root, s)
    s.mix(f"{root}/live/mix.wav")
    s.render_all(f"{root}/live/silent.mp4")
    out = f"{root}/{os.path.basename(root)}_live.mp4"
    bout.join(f"{root}/live/silent.mp4", f"{root}/live/mix.wav", out)
    print(out)


def show(root):
    b, _, people = record.load(root)
    x = bout.read(f"{root}/live.json")
    bout.music(root)
    s = bout.BoutShow(root)
    s.script, s.voices, s.who = os.path.abspath(__file__), {}, {}
    segs, names = x["segs"], x["names"]
    clip = lambda take: f"{root}/clips/bout/{take}.mp4"
    froms = {t["name"]: t for t in bout.read(f"{root}/taken.json")}

    def inside(take, t):  # 試合の秒 → 撮りの中の秒
        return min((t - froms[take]["from"]) / froms[take].get("speed", 1.0), s.length("bout/" + take) - .05)

    halt = None
    for i, g in enumerate(segs):
        stopped = g["kind"] != "play"
        if i == 0 or stopped != (segs[i - 1]["kind"] != "play"):
            s.chapter(f"c{i:03d}")
            if stopped:
                halt = g
                s.sound("tape_stop", gain=-3 if g.get("why") != "end" else -14)  # 決着の声と歓声にかぶせない
                s.music("hush" if g.get("why") != "end" else "adios", at=.25, gain=-15, fade_in=.8)
            else:
                s.sound("whoosh", gain=-8)
                s.music("maai_drive" if i else "maai", skip=(g["a"] * 1.0) % 60, gain=-21, fade_in=.8)
        assert abs(s.t - g["at"]) < .02, (i, s.t, g["at"])
        g = g | {"dur": (segs[i + 1]["at"] if i + 1 < len(segs) else g["at"] + g["dur"]) - s.t}  # 1 コマに丸めた分を、次の区間へ積もらせない
        board = {"a": g.get("t", g.get("a", 0)), "speed": 0, "round": g["round"]}
        chips = L.reads(x["reads"], names, g["at"])
        if g["kind"] == "play":
            over = [S.board(b, g), S.calls(b, g), S.count(b, g), chips]
            if i and segs[i - 1]["kind"] != "play":
                over.append(L.resumed)
            s.clip("bout/" + g["take"], inside(g["take"], g["a"]), inside(g["take"], g["a"]) + g["dur"], look=S.LOOK, over=over, gain=2)
        elif g["kind"] == "still":
            at = inside(g["take"], g["t"])
            spots = L.heads(f"{root}/clips/bout/{g['take']}.track.csv", at)
            s.freeze("bout/" + g["take"], at, g["dur"], look=STILL, zoom=ZOOM, over=[S.board(b, board), L.halted(), L.tags(b, spots, ZOOM, g["dur"]), chips])
        elif g["kind"] == "title":
            s.card(g["dur"], L.title(b, still(clip(g["take"]), inside(g["take"], g["t"]), S.LOOK), "2 人の放送席も、結果をまだ知りません"))
        elif g["kind"] == "tape":
            take = f"tape{g['who']}"
            s.clip("bout/" + take, 0, g["dur"], fill=True, look=S.LOOK, over=[S.tape(people[g["who"]], people["red"] if g["who"] == "blue" else None, g["who"])], gain=-60)
        elif g["kind"] == "rewind":
            s.sound("whoosh", gain=-6)
            a, z = inside(g["take"], max(g["a"], froms[g["take"]]["from"])), inside(g["take"], g["b"])
            s.put(g["dur"], lambda show_, it, p=clip(g["take"]), a=a, z=z: L.rewind(p, a, z, it.dur, S.LOOK), over=[L.rewinding(b, g)], name="巻き戻し")
        elif g["kind"] == "slow":
            left = g["dur"]
            for k, c in enumerate(g["clips"]):
                d = (c["b"] - c["a"]) / c["speed"]
                d = left if k == len(g["clips"]) - 1 else round(d * 60) / 60
                left -= d
                s.clip("bout/" + c["take"], 0, d, fill=True, look=S.LOOK + ",eq=saturation=.85", over=[S.slow(b, c), chips], gain=0)
        elif g["kind"] == "map":
            s.card(g["dur"], S.body_map(b, g["until"]), over=[chips])
        elif g["kind"] == "verdict":
            s.sound("boom", gain=-12)
            s.freeze("bout/" + g["take"], inside(g["take"], g["t"]), g["dur"], look=S.LOOK, zoom=.05, over=[S.verdict(b)])
        elif g["kind"] == "board":
            s.card(g["dur"], L.board(x["reads"], names, still(clip(halt["take"]), inside(halt["take"], halt["t"]), STILL)))
    for r in x["reads"]:
        if r["hit"] is not None and r["end"] < segs[-1]["at"]:
            s.sounds.append(("ding" if r["hit"] else "buzz", r["end"], -7))
    s.stop(at=-.3, fade=1.2)
    for i, l in enumerate(x["lines"]):
        cut = l.get("stopped") is not None
        voice = bout.stopped(root, l) if cut else l["voice"]
        line = l["text"] + ("――" if cut and not l["text"].rstrip()[-1:] in "。！？!?" else "")
        s.place(f"t{i}", line, voice, l["at"], l["speaker"])
    s.says.sort(key=lambda r: r[1])
    return s


# ---- 客席 ----
CROWD = -4.0  # 客席の大きさ [dB]


def crowd(root, s):
    """客席: 流している間だけざわめき、当たり・ダウン・立ち上がり・決着に反応する。時計を止めると、客も止まる。"""
    folder = f"{os.path.dirname(root)}/crowd"
    if not os.path.exists(f"{folder}/ambience.wav"):
        subprocess.run([bout.EXE, "crowdsound", "--out", folder], check=True)
    b, _, _ = record.load(root)
    x = bout.read(f"{root}/live.json")
    n = int((s.t + 1) * edit.SR)
    bed, load = np.zeros((n, 2), np.float32), {}

    def sound(name):
        if name not in load:
            load[name] = edit.load(f"{folder}/{name}.wav")
        return load[name]
    cues = [(h["t"], f"{'roar' if b.big(h) >= 2 * record.STRONG else 'cheer'}{min(2, int(b.big(h) / 8))}", 0) for h in b.hits if b.big(h) >= record.STRONG]
    cues += [(t, "ooh1", 0) for t, _, note in b.near if (record.gap(note) or ("", 99))[1] <= 8]
    cues += [(d["t"] + .1, "roar2", 2) for d in b.downs] + [(d["up"], "cheer2", 2) for d in b.downs if d["up"]]
    cues += [(d["t"] + k * record.COUNT, "count1", -4) for d in b.downs if b.counted for k in range(1, 11) if d["t"] + k * record.COUNT < (d["up"] or b.end)]
    cues += [(b.end, "eruption2", 4), (b.end, "roar2", 4)]
    runs = []
    for g in x["segs"]:
        if g["kind"] == "play":
            if runs and abs(runs[-1][1] - g["at"]) < .02:
                runs[-1][1] = g["at"] + g["dur"]
                runs[-1][2].append(g)
            else:
                runs.append([g["at"], g["at"] + g["dur"], [g]])
    for a, z, parts in runs:
        i, j = int(a * edit.SR), int(z * edit.SR)
        x0 = sound("ambience")
        piece = np.take(x0, np.arange(i, j) % len(x0), axis=0) * edit.db(6)
        for g in parts:
            for t, name, gain in cues:
                if g["a"] <= t < g["b"]:
                    edit.add(piece, sound(name), g["at"] - a + t - g["a"] + .12, edit.db(gain))
        last = z > x["segs"][-1]["at"] - 1 or parts[-1]["b"] >= b.end
        k = int(.05 * edit.SR)
        piece[:k] *= np.linspace(0, 1, k)[:, None]
        piece[-k:] *= np.linspace(1, 0, k)[:, None]
        edit.add(bed, piece, a)
        if last:  # 決着の後だけは、客席の声が止めた絵の上へ続く
            edit.add(bed, sound("eruption2") * np.linspace(1, .2, len(sound("eruption2")))[:, None], z - .1, edit.db(4))
    path = f"{root}/live/crowd.wav"
    edit.write(path, bed)
    s.beds.append((path, 0.0, CROWD))


if __name__ == "__main__":
    where, stages = os.path.abspath(sys.argv[1]).replace("\\", "/"), sys.argv[2:]
    if stages[:1] == ["chapter"]:
        bout.chapter(show(where), *stages[1:3])
        sys.exit()
    for stage in stages or STAGES:
        t0 = time.time()
        globals()[f"do_{stage}"](where)
        print(f"{stage}: {time.time() - t0:.0f} 秒", flush=True)
