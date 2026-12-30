"""大会の番組の道具の確かめ（試合も LLM も声も要らない分）。  py -3 -X utf8 tools/feature/night/test_night.py"""
import json
import math
import os
import sys
import tempfile
from types import SimpleNamespace

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE), os.path.join(os.path.dirname(HERE), "bout")]
import cup  # noqa: E402
import english as EN  # noqa: E402
import facts as F  # noqa: E402
import farm  # noqa: E402
import night as N  # noqa: E402
from fight import LOOSE, Fight, Table, awake, broken, share_head, share_severed, share_wounds  # noqa: E402
import look as L  # noqa: E402
import shots as SH  # noqa: E402
import words as WD  # noqa: E402

NAMES = {"red": "アカ", "blue": "アオ"}


def test_line_must_match_the_record():
    ground = "アカの刀が、アオの左上腕に当たった。時速 34 キロ。血を 2.7 リットル（3 割）失った"
    assert WD.faults("時速34キロで左上腕に入りました。", ground, NAMES) == []
    assert WD.faults("左腕に入りました。", ground, NAMES) == [], "上腕は腕と言ってよい"
    assert WD.faults("血は残り7割です。", ground, NAMES) == [], "3 割を失えば、残りは 7 割"
    assert any("数" in x for x in WD.faults("時速50キロです。", ground, NAMES))
    assert any("左右" in x for x in WD.faults("右腕に入りました。", ground, NAMES))
    assert any("使わない" in x for x in WD.faults("運命の一撃でした。", ground, NAMES))
    assert any("使わない" in x for x in WD.faults("彼は倒れました。", ground, NAMES))


def bout(rounds, end, downs=(), counted=False):
    return SimpleNamespace(rounds=rounds, end=end, counted=counted, b=SimpleNamespace(downs=list(downs)))


def test_quiet_stretches_are_cut_and_long_ones_split():
    f = bout([(8, 58)], 58)
    events = [(12.0, 1, "", "red"), (40.0, 2, "", "red"), (41.0, 1, "", "blue")]
    rows = SH.spans(f, events)
    assert abs(rows[0]["a"] - (8 - SH.PRE)) < 1e-9 and rows[-1]["z"] > 58, "ゴングの前からと、決着は必ず見せる"
    assert not any(s["a"] < 25 < s["z"] for s in rows), "何も起きない間は抜く"
    assert all(any(s["a"] <= t <= s["z"] for s in rows) for t, _, _, _ in events), "出来事は必ず入る"
    busy = SH.spans(f, [(8 + i * 1.5, 1, "", "red") for i in range(33)])
    assert all(s["z"] - s["a"] <= 21 for s in busy)
    assert all(abs(x["z"] - y["a"]) < 1e-6 for x, y in zip(busy, busy[1:])), "分けた所で映像は飛ばない"


def test_long_bouts_are_kept_within_the_limit():
    rounds = [(i * 92, i * 92 + 50) for i in range(5)]
    events = [(a + i * 2.0, 1 + (i % 7 == 0), "", "red") for a, _ in rounds for i in range(25)]
    rows = SH.spans(bout(rounds, rounds[-1][1]), events, 120)
    assert sum(s["z"] - s["a"] for s in rows) < 135
    assert {s["round"] for s in rows} == {1, 2, 3, 4, 5}


def test_counted_down_is_shown_until_it_ends():
    f = bout([(0, 50)], 50, [{"t": 20.0, "up": 31.0, "who": "red"}], counted=True)
    rows = SH.spans(f, [(20.0, 3, "", "red")])
    assert all(any(s["a"] <= t <= s["z"] for s in rows) for t in np.arange(20, 32, .5))


def test_bundles_keep_every_take_in_time_order():
    takes = [{"name": str(i), "from": 50 - i, "to": 60 - i, "speed": .5} for i in range(20)]
    out = farm.bundles(takes)
    assert sorted(t["name"] for b in out for t in b) == sorted(t["name"] for t in takes)
    assert [t["from"] for b in out for t in b] == sorted(t["from"] for t in takes)
    assert all(sum(map(farm.frames, b)) <= farm.BUNDLE for b in out)


def test_camera_puts_points_on_the_picture():
    with tempfile.TemporaryDirectory() as d:
        path = f"{d}/x.cam.csv"
        rows = ["frame,t," + ",".join(f"m{i}{j}" for i in range(1, 5) for j in range(1, 5))]
        eye = np.eye(4)
        for i in range(3):
            rows.append(f"{i},{i / 60}," + ",".join(str(v) for v in eye.ravel()))
        open(path, "w").write("\n".join(rows))
        cam = L.Camera(path)
        x, y = cam.see(0, [(0, 0, 0)])[0]
        assert (x, y) == (L.W / 2, L.H / 2)
        assert cam.frame(1 / 60) == 1 and cam.frame(99) == 2


def test_digits_sit_in_the_middle():
    f = np.zeros((L.H, L.W, 3), np.uint8)
    L.figure(f, L.THEMES["vfc"], "88", 60, 500, 500, "mm", (255, 255, 255))
    ys = np.nonzero(f.max(axis=(1, 2)) > 60)[0]
    assert abs((ys[0] + ys[-1]) / 2 - 500) <= 2


def test_shares_are_said_in_plain_words():
    assert F.tenths(0) == "ほぼゼロ" and F.tenths(.05) == "1 割未満" and F.tenths(.34) == "3 割"
    assert F.litres(1375) == "1.4 リットル" and F.litres(430) == "430 ミリリットル"


def test_every_basic_weapon_has_a_drawing():
    for name in L.BASIC:
        assert L.drawing(name, 700, 190) is not None, name


def test_stopping_the_clock_splits_the_picture_there():
    f = bout([(0, 50)], 50)
    rows = SH.spans(f, [(20.0, 2, "", "red"), (24.0, 1, "", "blue")], stops=[(21.5, "p1")])
    s = next(s for s in rows if s.get("stop"))
    assert s["stop"] == ["p1"] and abs(s["z"] - 21.5) < 1e-6
    after = rows[rows.index(s) + 1]
    assert after["a"] == s["z"] and "stop" not in after, "解析の後は、止めた所から続ける"


def test_the_review_after_the_bout_shows_every_point_and_one_turning_scene():
    blows = [{"t": 9.9, "weight": 9}, {"t": 15.0, "weight": 5}, {"t": 18.0, "weight": 2}, {"t": 29.9, "weight": 7}]
    f = SimpleNamespace(points=lambda: [(10.0, "red", "MEN", True), (12.0, "blue", "", False), (30.0, "red", "DO", True)], blows=blows, losses=[], finish="2-0", end=30.0)
    r = F.review(f)
    assert r["stop"] == [], "試合の時計は止めない"
    assert r["end"] == [{"kind": "ippon", "t": 10.0}, {"kind": "blow", "t": 15.0}, {"kind": "ippon", "t": 30.0}], "一本の当たりは二度見せない"
    f.losses = [{"t": 22.0}]
    assert {"kind": "loss", "t": 22.0} in F.review(f)["end"]
    f.finish = "K.O."
    assert F.review(f)["end"][-1] == {"kind": "auto"}, "一本でない決着は、そのわけで終わる"


def test_a_wounded_winner_waits_for_the_bout_before():
    ones = [{"id": "q1"}, {"id": "q2"}, {"id": "s", "carry": ["q1", "q2"]}]
    assert [[x["id"] for x in w] for w in cup.waves(ones)] == [["q1", "q2"], ["s"]]
    assert cup.waves(ones[2:]) == [ones[2:]], "1 試合だけ撮るときは、前の試合はもうある"


def test_the_bracket_never_tells_a_result_before_its_bout():
    bout_of = lambda a, b, w: SimpleNamespace(people={"red": {"id": a}, "blue": {"id": b}}, names={"red": a, "blue": b}, winner=w)
    all_ = {"q1": bout_of("a", "b", "blue"), "q2": bout_of("c", "d", "red"), "f": bout_of("c", "b", "red")}
    spec = {"bracket": [["q1", "q2"], ["f"]], "regions": {"a": "東北"}, "fights": [{"id": "q1"}, {"id": "q2"}, {"id": "f"}]}
    slots, won = cup.state("", spec, all_.get, "q2")
    assert slots[0] == ("東北", "a") and won == [[1, None], [None]]
    assert cup.state("", spec, all_.get)[1] == [[1, 2], [2]], "赤白が入れ替わっても、同じ人を追う"


def test_old_wounds_are_named_from_the_first_moment():
    whole = {"attached": 1, "muscle": 10, "muscle0": 10, "bone": 5, "bone0": 5}
    rows = {("red", "Forearm", "L"): whole | {"muscle": 4}, ("red", "Hand", "R"): whole | {"attached": 0}, ("red", "Chest", ""): whole, ("blue", "Head", ""): whole | {"bone": 1}}
    f = SimpleNamespace(wounds={k: SimpleNamespace(at=lambda t, v=v: v) for k, v in rows.items()})
    assert [(k, s) for _, k, s in cup.scars(f, "red", F.where)] == [("失った", 0.0), ("筋肉", .4)]


def test_rest_shows_the_worst_bandage_and_a_splint():
    aid = [{"t": t, "who": "red", "part": part, "side": "L", "kind": kind} for t, part, kind in ((52, "Thigh", "bandage"), (58, "Forearm", "bandage"), (64, "Forearm", "splint"), (75, "Shin", "splint"))]
    flow = lambda v: Table([{"t": "0", "bleed_ml_s": str(v)}], ["bleed_ml_s"])
    f = SimpleNamespace(aid=aid, wounds={("red", "Thigh", "L"): flow(3), ("red", "Forearm", "L"): flow(20)})
    assert [(x["part"], x["kind"]) for x in N.dressings(f, 50, 90)] == [("Forearm", "bandage"), ("Forearm", "splint")]


def fallen(**after):
    """青が 40 秒に倒れて 10 カウントを聞いた試合。after は、倒れるまでの 8 秒でその値まで落ちていく体の値。"""
    ts = np.arange(0, 56, .1)
    base = dict(consciousness=1, brain_tissue=1, brain_work=1, brain_oxygen=1, concussion=0, blood_lost=0, blood_lost_ml=0, pressure=1, winded=0, blood_oxygen=1, lung=1, liver=1, gut=1, core=1, tone=1, bleed_ml_s=0)
    cols = {k: v + (after.get(k, v) - v) * np.clip((ts - 32) / 8, 0, 1) for k, v in base.items()}
    rows = [{"t": str(t), "limiter": "oxygen" if after.get("brain_oxygen", 1) < .5 and t > 39 else "none", "state": "Down" if t >= 40 else "Standing"} | {k: str(v[i]) for k, v in cols.items()} for i, t in enumerate(ts)]
    f = bout([(0, 50)], 55, [{"t": 40.0, "up": None, "who": "blue"}], counted=True)
    main = {"zone": "Body", "part": "Abdomen", "side": "", "damage": 1}
    hit = {"by": "red", "to": "blue", "t": 38.0, "last": 38.0, "tool": "左のボディブロー", "kind": "fist", "speed": 5.0, "mass": 4.0, "main": main, "core": (1.0, after.get("core", 1)), "winded": after.get("winded", 0), "shake": 0, "weight": 9}
    f.vitals, f.names, f.blows, f.finish, f.loser = {"blue": Table(rows, list(base), ("limiter", "state"))}, NAMES, [hit], "10 COUNT K.O.", "blue"
    f.mind = lambda side, t: {k: (v if isinstance(v, str) else float(v)) if k not in ("limiter", "state") else str(v) for k, v in f.vitals[side].at(t).items()}
    f.round_of, f.clock, f.when = lambda t: 1, lambda t: (1, t), lambda t, link="": f"第 1 ラウンド{link} {t:.0f} 秒"
    return f


def test_a_body_shot_ending_is_about_legs_not_the_head():
    t = F.why(fallen(core=.1, gut=.1, tone=.3))
    said = " ".join(r["text"] for r in t["facts"])
    assert t["kind"] == "fold" and "意識は、いちばん低い時で 10 割" in said and "立ち上がれなかった" in said
    assert t["chain"][-1][1] == "立てない"


def test_an_ending_without_breath_blames_the_oxygen_in_the_blood():
    t = F.why(fallen(winded=1, blood_oxygen=0, brain_oxygen=.34, brain_work=.1, consciousness=.1, lung=0))
    said = " ".join(r["text"] for r in t["facts"])
    assert t["kind"] == "breath" and "血圧は落ちていない" in said and "血の中の酸素" in said and "脳の酸素不足" in said


def test_the_cause_names_everything_that_lowers_the_mind():
    m = {"brain_work": .4, "concussion": .3, "brain_tissue": 1.0}
    assert F.culprits(m) == "脳の酸素不足と脳しんとう"
    assert F.culprits(m | {"brain_work": 1.0}) == "脳しんとう"


def test_the_shaft_is_not_called_the_blade():
    assert .4 < F.head_span("ハルバード", 1.961) < .55 and .6 < F.head_span("刀", .896) < .7
    assert F.head_span("六尺棒", 1.75) is None and F.head_span("つるはし", .9) is None, "端から端まで同じ武器と、頭が横へ長い武器は分けない"
    f = SimpleNamespace(people={"red": {"weapon": {"lengthM": 1.961, "blunt": False}}}, weapon_name=lambda side: "ハルバード")
    hit = lambda at: {"by": "red", "kind": "weapon", "main": {"from_tip": at, "axis": 80, "edge": 2}}
    assert F.manner(f, hit(.1)) == "刃の立った斬り" and F.manner(f, hit(1.0)) == F.SHAFT


def test_a_wound_belongs_to_the_blow_that_took_the_flesh():
    waist = ("Pelvis", "")
    push = {"to": "blue", "t": 10.0, "last": 10.0, "wounds": {waist: 48.0}, "bleed": 48.0, "cut": {}}
    pin = {"to": "blue", "t": 10.2, "last": 10.5, "wounds": {waist: 47.0}, "bleed": 47.0, "cut": {waist: {"腸": 90.0}}}
    share_wounds([push, pin])
    assert push["wounds"] == {} and push["bleed"] == 0 and pin["wounds"] == {waist: 47.0}


def test_a_limb_comes_off_only_once():
    arm = ("UpperArm", "right")
    first, second = ({"to": "blue", "t": t, "severed": [arm]} for t in (22.98, 23.81))
    gone = lambda at: {("blue", *arm): Table([{"t": t, "attached": on} for t, on in ((0, 1), (at, 0), (30, 0))], ["attached"])}
    share_severed([first, second], gone(23.85))
    assert first["severed"] == [] and second["severed"] == [arm], "離れた時刻のすぐ前に当たった方だけ"


def test_two_punches_at_once_do_not_swap_their_effects():
    one = lambda zone: {"to": "blue", "t": 5.0, "last": 5.0, "kind": "fist", "main": {"part": "", "zone": zone}, "mind": (1.0, .5), "shake": .4, "spin": 3.0, "winded": .3, "core": (1.0, .6)}
    shoulder, temple = one("Shoulder"), one("Temple")
    share_head([shoulder, temple])
    assert shoulder["mind"] == (1.0, 1.0) and shoulder["shake"] == 0 and shoulder["winded"] == .3
    assert temple["mind"] == (1.0, .5) and temple["winded"] == 0 and temple["core"] == (1.0, 1.0)


def test_an_answer_with_two_jsons_uses_the_first():
    from director import first_json
    assert first_json('{"wrong": []}\n{"wrong": [1]}') == {"wrong": []}


def test_the_joint_mark_sits_beside_the_chest_on_the_side_of_the_lost_arm():
    at = {"chest": (0, 3.5, 0), "pelvis": (0, 3, 0), "left_foot": (.2, 2.1, .1), "right_foot": (-.2, 2.1, -.1)}
    f = SimpleNamespace(place=lambda side, spot, t: np.array(at[spot] if side == "blue" else (0, 3.5, 1.2), float))
    left, right = SH.joint(f, "blue", "UpperArm", "L", 1.0), SH.joint(f, "blue", "UpperArm", "R", 1.0)
    assert left[0] > .15 and right[0] < -.15 and left[1] > 3.5
    assert SH.joint(f, "blue", "Thigh", "L", 1.0)[1] < 3


def test_wound_clips_follow_the_order_the_analyst_names_them():
    say = lambda text, sec: {"say": text, "voice": {"seconds": sec}}
    lines = [say("どこから血を失ったんでしょう。", 2.0), say("まず左太ももです。", 3.0), say("そして第2ラウンドの胸。", 4.0)]
    rows = N.spoken_order(["胸の上", "左太もも"], lines, 11.0)
    assert [i for i, _, _ in rows] == [1, 0]
    assert rows[0][1] == 0 and 5 < rows[1][1] < 9 and rows[1][2] == 11.0
    assert N.spoken_order(["腹"], lines, 8.0) == [(0, 0.0, 8.0)], "名の出ない傷も出す"
    assert N.spoken_order(["", ""], lines, 10.0) == [(0, 0.0, 5.0), (1, 5.0, 10.0)], "名の無い当たりは、同じ長さずつ元の順で"


def test_wound_marks_move_with_the_body():
    where = lambda side, spot, t: np.array((t, 3.5 if spot == "chest" else 3.0, 0.0), float)
    f = SimpleNamespace(place=where, blows=[{"by": "red", "t": 1.0, "kind": "weapon", "cut": {("Chest", ""): {"皮膚": 20.0}}, "wounds": {}, "touch": [{"part": "Chest", "side": "", "at": (1.1, 3.6, .1), "t": 1.0}]}])
    (mark, head, _, _), = N.wounds(f, {"kind": "blow", "by": "red", "to": "blue", "t": 1.0})
    assert head == "胸" and np.allclose(mark(1.0), (1.1, 3.6, .1)) and np.allclose(mark(1.5), (1.6, 3.6, .1))


def test_a_chest_hit_is_a_do_only_from_the_side_and_across():
    chest = {"zone": "胸", "touch": [], "part": "Chest", "side": ""}
    F.spot, keep = (lambda x: x["zone"]), F.spot
    try:
        assert F.not_do(chest, {"flank": 84, "down": 10}) == [] and F.not_do({"zone": "頭"}, {"flank": 0, "down": 80}) == []
        assert len(F.not_do(chest, {"flank": 10, "down": 10})) == 1 and len(F.not_do(chest, {"flank": 84, "down": 75})) == 1
    finally:
        F.spot = keep


def test_the_tissue_box_names_the_part_that_holds_the_tissue():
    x = {"ml": 90, "cut": {("Chest", ""): {"皮膚": 60.0}, ("UpperArm", "L"): {"動脈": 2.0, "皮膚": 9.0}}}
    assert F.tissue(x, {}) == ("動脈", "左上腕") and F.tissue(x, {"肺": (1, .5)}) == ("動脈・肺", "左上腕・胸")
    assert F.tissue({"ml": 90, "cut": {("Chest", ""): {"皮膚": 60.0}}}, {}) == ("皮膚と筋肉", "胸")
    assert F.tissue({"ml": 240, "cut": {("Pelvis", ""): {"腸": 171.0, "筋肉": 50.0}, ("Chest", ""): {"心臓": 4.0}}}, {}) == ("腸", "腰")


def test_the_tissue_box_is_read_from_the_record_and_not_from_the_saved_words():
    x = {"cut": {("Pelvis", ""): {"腸": 171.0}}}
    keep, F.organs_hit = F.organs_hit, lambda f, x: {}
    try:
        assert F.chain_now(None, x, [["当たり", "時速 47 km", "斬り"], ["組織", "皮膚と筋肉", "腹"], ["結果", "立ち続ける", ""]]) == [("当たり", "時速 47 km", "斬り"), ("組織", "腸", "腰"), ("結果", "立ち続ける", "")]
    finally:
        F.organs_hit = keep


def test_the_table_draws_a_word_in_a_number_column():
    f = np.zeros((L.H, L.W, 3), np.uint8)
    L.sheet(L.THEMES["vfc"], "表", [("武器", 170, "lm", None, 0), ("重さ", 860, "rm", "kg", 1)], [["刀", 1.0], ["カタール", "はめる"]])(f, 3.0, 5.0)
    assert f[250:300, 700:870].any() and f[330:380, 700:870].any()


def test_two_fighters_far_apart_stay_in_the_picture():
    class Two:
        def __init__(self, x, z): self.at = [x, 1.0, z]
        def place(self, side, spot, t): return self.at if side == "blue" else [0.0, 1.0, 0.0]
    for x, z in ((2.5, 0), (4.0, 0), (3.6, 5.9), (4.5, 4.5)):  # 斜めに離れても
        wide = 2 * math.tan(math.radians(20)) * 16 / 9 * (max(x, z) + 1.5) / 1.3 * SH.room(Two(x, z), 0, 1)
        assert wide > math.hypot(x, z) + 1.0, (x, z, wide)
    assert SH.room(Two(1.2, 0), 0, 1) == 0  # 近い間は、今までの寄りのまま


def test_every_catalog_weapon_has_a_drawing():
    folder = f"{L.REPO}/games/MiniRing/Weapons/Catalog"
    for p in os.listdir(folder):
        name = json.load(open(f"{folder}/{p}", encoding="utf-8-sig"))["name"].split("（")[0]
        assert L.shape_of(name)[0], name


def test_the_wipe_hides_the_cut_and_nothing_else():
    import tv
    for org in tv.STYLE:
        for q, whole in ((-tv.WIPE - .01, 0.0), (0.0, 1.0), (tv.WIPE + .01, 0.0)):
            f = np.empty((L.H, L.W, 3), np.uint8)
            f[:] = (3, 251, 7)
            tv.wipe(org, lambda t: q)(f, 0, 1)
            assert (f != (3, 251, 7)).any(axis=2).mean() == whole, (org, q)


def test_a_skin_only_redraws_parts_that_exist():
    """団体の画面の部品は、tv・look の同じ名の部品を置き換える物だけ（名を間違えると、黙って元の形のまま出る）。"""
    import inspect
    import skins
    import tv
    own = {"ink", "nudge", "sheet_of", "crest", "side_color", "medal", "heading", "slow", "word", "stage", "mark", "note_", "digits_", "value", "eyes", "beside"}
    for org in tv.STYLE:
        skin = skins.of(org)
        for name, part in inspect.getmembers(skin, inspect.isfunction) if skin else ():
            if part.__module__ != skin.__name__ or name in own or name.startswith("_"):
                continue
            base = getattr(tv, name, None) or getattr(L, name, None)
            assert hasattr(base, "plain"), (org, name)
            assert list(inspect.signature(base.plain).parameters) == list(inspect.signature(part).parameters), (org, name)


def test_the_round_is_seen_past_the_bell():
    rounds = [(8.0, 58.0), (100.0, 150.0)]
    rows = SH.spans(bout(rounds, 150.0), [(20.0, 1, "", "red"), (110.0, 1, "", "red")])
    ends = [max(r["z"] for r in rows if r["round"] == n) for n in (1, 2)]
    assert abs(ends[0] - (58 + SH.POST)) < 1e-9, "終わりのゴングの後も会場を映す"
    assert abs(min(r["a"] for r in rows if r["round"] == 2) - (100 - SH.PRE)) < 1e-9, "始まりのゴングの前から映す"


def test_replay_talk_is_not_a_quiz():
    import words
    ask = {"beat": "hit", "say": "これは効きましたか？"}
    say = {"beat": "hit", "say": "ああ、これは痛い。"}
    assert words.chatter([ask, say]) is None
    assert "質問" in words.chatter([ask, say, ask])
    assert "数字" in words.chatter([{"beat": "hit", "say": "時速45キロで3.4キロ。"}])


def test_written_lines_are_given_a_seat():
    import frame as R
    assert [x["who"] for x in R.seated([{"who": "実況"}, {"who": "解説"}, {"who": "announcer"}])] == ["announcer", "commentator", "announcer"]


def test_the_sent_pieces_cover_the_whole_show():
    import frame as R
    marks = [{"part": p, "at": a} for p, a in (("open", 0), ("a", 27), ("b", 300), ("c", 600), ("close", 900))]
    assert R.pieces(marks, 950) == [("a", 0.0, 300), ("b", 300, 600), ("c", 600, 950)]


def test_a_weapon_that_leaves_the_hand_is_found():
    with tempfile.TemporaryDirectory() as d:
        path = f"{d}/bout.gear.csv"
        with open(path, "w", encoding="utf-8") as g:
            g.write("t,seat,kind,mass_kg,cells,reach_m,grip_gap_m\n0,0,Axe,1.550,9000,0.577,0.0001\n0,1,Pick,2.684,9000,0.560,0.0002\n9,0,Axe,1.545,8990,0.577,0.0001\n16.1,0,Axe,0.820,5000,0.577,0.1829\n26.9,1,Pick,1.570,6000,0.461,0.0002\n40,1,,0,0,0,\n50,1,Pick,2.684,9000,0.560,0.0002\n")
        found = broken(path)
    assert [(x["t"], x["who"]) for x in found] == [(16.1, "red"), (26.9, "blue")], "削れ・手放し・渡し直しは数えない"
    assert [x["gap"] > LOOSE for x in found] == [True, False], "頭が取れただけの棒は、手に残っている"
    assert broken("無い.csv") == []


def test_a_broken_weapon_weighs_what_is_left():
    f = SimpleNamespace(broke=[{"t": 9, "who": "red", "left": 2.5}, {"t": 20, "who": "red", "left": 2.3}], people={"red": {"weapon": {"massKg": 4.0}}})
    assert [Fight.gear_kg(f, "red", t) for t in (5, 12, 25)] == [4.0, 2.5, 2.3]


def test_a_sleeping_fighter_does_not_block():
    assert awake([(1, "red", 9), (2, "red", 9), (2, "blue", 9)], lambda who, t: 0 if who == "red" and t > 1.5 else 1) == [(1, "red", 9), (2, "blue", 9)]


def test_questions_can_be_answered_through_files():
    with tempfile.TemporaryDirectory() as d:
        WD.director.TURN.root = d
        os.makedirs(f"{d}/desk")
        open(f"{d}/desk/001.a.md", "w", encoding="utf-8").write("答え")
        assert WD.director.by_hand("問い", "決まり") == "答え"
        assert open(f"{d}/desk/001.q.md", encoding="utf-8").read() == "問い" and open(f"{d}/desk/system.md", encoding="utf-8").read() == "決まり"


def test_wrong_readings_are_replaced_only_for_the_voice():
    with tempfile.TemporaryDirectory() as d:
        r = WD.Readings(f"{d}/readings.json")
        r.words = {"深い": "ふかい", "深い傷": "ふかいきず"}
        assert r.apply("深い傷です。深い。") == "ふかいきずです。ふかい。"
        r.words = {"2発": "にはつ", "柄": "え"}
        assert r.apply("12発、2発。大柄が柄で打つ。") == "12発、にはつ。大柄がえで打つ。"



def test_punches_are_in_joules_only_for_ivf_and_wvc():
    x = {"energy": 77.4, "speed": 10.0, "cut": {}, "ml": 0}
    assert F.power("ivf", x) == F.power("wvc", x) == (77, "J") and F.power("vfc", x) == (36, "km/h")
    row = [["当たり", "時速 36 km", "打撃"]]
    assert F.chain_now(None, x, row, "wvc") == [("当たり", "77 J", "打撃")] and F.chain_now(None, x, row, "vfc") == [("当たり", "時速 36 km", "打撃")]


def test_weapon_blows_without_an_energy_are_still_counted():
    blow = {"by": "red", "t": 1.0, "speed": 10.0, "ml": 0, "order": [("Chest", ""), ("Head", "")]}
    table = {"swings": 1, "parried": 3}
    f = SimpleNamespace(blows=[blow], end=2.0, points=lambda: [], rounds=[(.5, 2.0)], b=SimpleNamespace(downs=[], parries=[(.2, "red", 1.0), (.9, "red", 1.0)], ledger=lambda t: {"red": table, "blue": table}), vitals=dict.fromkeys(("red", "blue"), SimpleNamespace(at=lambda t: {"blood_lost_ml": 0})))
    was, F.spot = F.spot, lambda x: "胸"
    try:
        assert (F.totals(f)["red"]["fastest"], F.totals(f)["red"]["hardest"]) == (36, 0)
        assert (F.totals(f)["red"]["head"], F.totals(f)["red"]["parried"]) == (1, 2), "振り抜いて頭にも届いた打ちは数え、始まる前の受けは数えない"
    finally:
        F.spot = was


def test_a_name_with_a_dot_is_translated_whole():
    EN.load({"screen": "en", "english": {"エル・トロ": "EL TORO"}})
    try:
        assert EN.screen("エル・トロのあご") == "EL TORO  CHIN" and not EN.left
    finally:
        EN.load({})


def test_the_screen_is_english_only_when_the_show_asks():
    EN.load({"org": "ivf"})
    assert EN.screen("第2ラウンド") == "第2ラウンド"
    EN.load({"screen": "en", "english": {"アカ": "AKA", "日本": "JAPAN"}})
    try:
        assert EN.screen("第 2 ラウンド") == "ROUND 2"
        assert EN.screen("第2ラウンド 0:05") == "ROUND 2  0:05"
        assert EN.screen("アカの状態") == "AKA'S VITALS"
        assert EN.screen("左上腕") == "LEFT UPPER ARM"
        assert EN.screen("K.O.") == "K.O."
        assert not EN.left
        with EN.japanese():
            assert EN.screen("リプレイ") == "リプレイ", "字幕は日本語のまま"
        assert EN.screen("リプレイ") == "REPLAY"
        EN.screen("名の無い言葉")
        assert EN.left, "訳の無い言葉は残して知らせる"
    finally:
        EN.load({})


def test_the_count_never_covers_the_fallen_fighter():
    """倒れた選手は画面の真ん中に写る。IVF と WVC のカウントは、右上の端だけを使う。"""
    f = SimpleNamespace(b=SimpleNamespace(downs=[]))
    was = N.TV.counted
    N.TV.counted = lambda *a: (7, .5)
    try:
        for org in ("ivf", "wvc"):
            pic = np.zeros((1080, 1920, 3), np.uint8)
            N.TV.count(org, f, lambda t: 0)(pic, 1, 2)
            ys, xs = np.nonzero(pic.any(axis=2))
            assert len(ys) and xs.min() > 1500 and ys.max() < 460, (org, xs.min(), ys.max())
    finally:
        N.TV.counted = was


def test_a_southpaw_jabs_with_the_right():
    import record as R
    lefty = [k for k, v in R.MOVES.items() if "左" in v]
    assert lefty
    for k in lefty:
        assert "左" in R.punch(k, 0) and "右" in R.punch(k, 1), k


def test_a_bleeding_body_is_never_called_unbroken():
    import views as V
    assert V.unbroken(0).startswith("皮膚は切れていない")
    assert "6 mL" in V.unbroken(6) and not V.unbroken(6).startswith("皮膚は切れていない")


def test_replays_are_seen_from_the_side_without_the_referee():
    at = {"red": (0, 3.5, 0), "blue": (1, 3.5, 0)}
    f = SimpleNamespace(card={}, place=lambda side, spot, t: np.array(at[side], float))
    behind = np.array((1, 3.5, 0)) - SH.heading(f, 0, 0) * .1
    assert SH.near_side(f, 0, behind, "blue") == 180, "主審がいなければ、当たった所の見える側"
    f.card = {"referee": True}
    assert SH.near_side(f, 0, behind, "blue") == 0, "主審の立つ側からは撮らない"


def standing():
    """向き合って立つ 2 人。赤が振り下ろした剣が、白の頭に当たっている。"""
    at = {"red": {"head": (0, 1.7, 0), "chest": (0, 1.35, 0), "pelvis": (0, 1, 0), "left": (.5, 1.35, 0), "right": (.55, 1.4, 0), "left_foot": (-.1, .08, -.15), "right_foot": (.2, .08, .15), "butt": (.45, 1.35, 0), "tip": (1.35, 1.8, .05)},
          "blue": {"head": (1.3, 1.65, 0), "chest": (1.35, 1.3, 0), "pelvis": (1.35, 1, 0), "left": (.95, 1.1, .1), "right": (1, 1.1, -.1), "left_foot": (1.3, .08, .15), "right_foot": (1.5, .08, -.15), "butt": (1, 1.1, 0), "tip": (.6, 1.3, .3)}}
    topic = {"name": "x", "kind": "blow", "t": 3.0, "last": 3.1, "by": "red", "to": "blue"}
    blow = {"by": "red", "to": "blue", "t": 3.0, "weight": 1.0, "main": {"at": (1.28, 1.8, .03)}, "touch": [{"t": 3.0, "momentum": 1, "at": (1.28, 1.8, .03)}]}
    return SimpleNamespace(card={"referee": True}, people={s: {"weapon": "Bokuto"} for s in at}, blows=[blow], place=lambda side, k, t: np.array(at[side][k], float)), topic


def test_every_way_stops_at_the_blow_and_moves_the_camera_around_it():
    import orbit
    f, topic = standing()
    for way in orbit.WAYS:
        rows = np.array(orbit.path(f, topic, way))
        assert (np.diff(rows[:, 0]) >= 0).all() and rows.shape[1] == 8 and np.isfinite(rows).all(), way
        still = rows[np.abs(rows[:, 0] - 3) < 1e-6]
        assert len(still) >= 3 * 60, f"{way}: 当たった瞬間で、3 秒より長く止まる"
        a, z = still[0, 1:4] - still[0, 4:7], still[len(still) * 5 // 6, 1:4] - still[0, 4:7]
        assert a @ z / np.linalg.norm(a) / np.linalg.norm(z) < .8, f"{way}: 止まっている間に、違う向きから見る"
        assert rows[:, 2].min() > .1, f"{way}: 床の下へ入らない"
        steps = np.linalg.norm(np.diff(rows[:, 1:4], axis=0), axis=1)
        assert (steps > .3).sum() <= (4 if way == "three" else 0), f"{way}: カメラが飛ばない {steps.max():.2f}"


def test_the_best_side_is_not_behind_a_body():
    import orbit
    f, topic = standing()
    p, body = np.array((1.28, 1.8, .03)), orbit.flesh(f, 3)
    az = orbit.best(f, 3, p, topic)
    assert orbit.blocked(body, p + orbit.aim(f, 3, az, 12) * 2.4, p) < .1
    assert orbit.blocked(body, np.array((-1.5, 1.72, 0)), p) > .5, "打った人の真後ろからは、頭が隠す"
    assert abs(SH.open_side(f, 20, 7, 0, 9)) <= 38


def test_the_first_frame_is_replaced_by_the_next_one():
    import edit
    frames = lambda n: iter([np.array([i]) for i in range(n)])
    assert [int(x[0]) for x in edit.settled(frames(4))] == [1, 1, 2, 3], "長さは変えず、先頭だけを次のコマにする"
    assert [int(x[0]) for x in edit.settled(frames(1))] == [0] and list(edit.settled(frames(0))) == []


def test_an_arm_stretched_at_the_camera_is_in_the_way():
    import numpy as np
    import views as V
    head, eye, chest = np.array([0, 1.7, 0.]), np.array([0, 1.7, .62]), np.array([0, 1.3, 0.])
    jab, low = np.array([0, 1.7, .6]), np.array([.3, 1.0, .1])
    assert V.in_the_way(head, eye, chest, [low, jab]) < .05 < .3 < V.in_the_way(head, eye, chest, [low, low * [-1, 1, 1]])


def test_the_foe_in_front_of_the_lens_is_counted():
    at = {"head": (0, 1.7, 0), "chest": (0, 1.3, 0), "pelvis": (0, 1, 0), "left": (.2, 1.2, .3), "right": (-.2, 1.2, .3), "tip": (0, 1.5, 1.2)}
    f = SimpleNamespace(place=lambda side, k, t: np.array(at[k], float))
    look = np.array([0, 1.3, 3.])
    behind = SH.intruding(f, "red", np.array([0, 1.4, -.6]), look, 0, .1)
    aside = SH.intruding(f, "red", np.array([2.5, 1.4, 4.]), np.array([0, 1.3, 4.]), 0, .1)
    assert behind > 1 and aside == 0, "相手の背中越しなら手前に大きく入り、横からなら入らない"


def test_the_portrait_is_taken_while_both_eyes_are_seen():
    g = np.full((12, 720, 360, 3), 90, np.uint8)
    for k in (2, 7, 8, 9):  # 赤: 2 コマ目は一瞬だけ
        g[k, 180:190, 110:150] = g[k, 180:190, 210:250] = 255
    g[:, 540:550, 110:150] = 255  # 白: 片目はいつも見え、もう片目は 4〜6 コマ目だけ
    g[4:7, 540:550, 210:250] = 255
    assert N.faces_clear(g) == (.8, .5)


if __name__ == "__main__":
    for name, test in list(globals().items()):
        if name.startswith("test_"):
            test()
            print("ok", name)
