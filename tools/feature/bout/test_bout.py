"""番組の部品の試験（描画・LLM・声は使わない）。 py -3 -X utf8 -m unittest discover tools/feature/bout"""
import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import director  # noqa: E402
import feed  # noqa: E402
import plan  # noqa: E402
from record import Bout  # noqa: E402

NAMES = {"red": "アカ", "blue": "アオ"}


def body(end, faint):
    """60 分の 1 秒ごとの体の記録。faint は {席: (量の名前, 落ち始め, 落ち終わり, 戻る時刻)}。"""
    rows = []
    for i in range(1, int(end * 60) + 1):
        t = i / 60
        for seat, side in enumerate(("red", "blue")):
            r = dict(t=t, seat=seat, consciousness=1, concussion=0, brain_perfusion=1, blood_lost=0, stamina=1, head_x=seat, head_y=1.8, head_z=0, state="Standing")
            if side in faint:
                kind, a, z, back = faint[side]
                k = 0 if t < a or t > back else min(1, (t - a) / (z - a))
                r["consciousness"] = 1 - k
                r["concussion" if kind == "head" else "brain_perfusion"] = k if kind == "head" else 1 - k
                r["state"] = "Down" if z <= t < back else "Standing"
            rows.append({x: str(y) for x, y in r.items()})
    return rows


def hit(t, by, to, zone, conc=0.0, damage=2.0, tool="fist:Right"):
    return dict(time=str(t), kind="Hit", attacker=by, victim=to, tool=tool, zone=zone, speed="5", energy="20", d_concussion=str(conc), d_damage=str(damage), removed_victim="", part="")


def bout():
    """アカは腹を打たれ続けて 20 秒に倒れ（35 秒に立つ）、直前には軽いジャブだけ。アオは 40 秒に頭への一発で倒れて立てない。"""
    hits = [hit(t, "blue", "red", "SolarPlexus", damage=6) for t in (6, 10, 14, 17)] + [hit(19.8, "blue", "red", "Guard", damage=.5, tool="fist:Left"), hit(39.6, "red", "blue", "Chin", .9)]
    events = [[0, "round", "", 0, ""], [39.4, "move", "アカ", 1, "RearHook"], [20, "down", "アカ", 0, ""], [35, "up", "アカ", 0, ""], [40, "down", "アオ", 0, ""]]
    line = {"time": 57.0, "finish": "K.O.", "winner": "アカ", "seat": 0, "events": events}
    return Bout(line, hits, body(57, {"red": ("breath", 18, 20, 33), "blue": ("head", 39.6, 40, 99)}), NAMES)


PERSON = {"name": "x", "hudName": "x", "tagline": "", "profile": dict(age=1, heightCm=1, weightKg=1, stance="", birthplace="", hometown="", trainer="", nicknameStory="", fightingStyle="", personality="", family="", quote="", fightRecord=dict(wins=1, losses=1, kos=1))}


def duel():
    """数えの無い剣の試合。アカの刃が前腕に当たり、同じ振りの .1 秒後にも触れ直す。アオの刃が 20 秒に頭へ入り、アカが倒れたまま終わる。"""
    def cut(t, by, to, zone, conc=0.0):
        return hit(t, by, to, zone, conc, tool="longsword") | {"kind": "WeaponHit"}
    hits = [cut(8, "red", "blue", "Guard"), cut(8.1, "red", "blue", "Guard"), cut(19.8, "blue", "red", "Chin", .9)]
    line = {"time": 26.0, "finish": "K.O.", "winner": "アオ", "seat": 1, "events": [[0, "round", "", 0, ""], [20, "down", "アカ", 0, ""]]}
    return Bout(line, hits, body(26, {"red": ("head", 19.8, 20, 99)}), NAMES, counted=False)


class WeaponTest(unittest.TestCase):
    def test_a_blade_on_the_arm_is_a_hit_and_one_swing_counts_once(self):
        arm = [h for h in duel().hits if h["where"] == "前腕"]
        self.assertEqual(len(arm), 1)
        self.assertTrue(arm[0]["clean"])

    def test_no_count_and_no_round_when_the_rules_have_none(self):
        b = duel()
        e, _ = feed.program(b, plan.program(b)[0], {}, {"red": PERSON, "blue": PERSON})
        self.assertFalse([x for x in e["events"] if x["type"] in ("count", "round_end") or "ラウンド" in x["text"]])


class BoutTest(unittest.TestCase):
    def setUp(self):
        self.b = bout()

    def test_cause_comes_from_the_body_not_from_the_last_hit(self):
        first, second = self.b.downs
        self.assertEqual(first["cause"]["kind"], "breath")  # 直前のガードの上のジャブを、倒れた理由にしない
        self.assertEqual({h["where"] for h in first["cause"]["hits"]}, {"みぞおち"})
        self.assertEqual(second["cause"]["kind"], "head")
        self.assertEqual(second["cause"]["hit"]["move"], "右フック")

    def test_ledger_never_counts_the_future(self):
        self.assertEqual(self.b.ledger(12)["blue"]["body"], 2)
        self.assertEqual(self.b.ledger(12)["red"]["downs"], 0)

    def test_opening_stops_before_the_deciding_hit(self):
        segs, _ = plan.program(self.b)
        self.assertLess(segs[0]["b"], self.b.downs[-1]["cause"]["hit"]["t"])

    def test_live_shots_go_forward_and_miss_no_hit(self):
        live = [s for s in plan.program(self.b)[0] if s.get("role") == "live"]
        for a, z in zip(live, live[1:]):
            self.assertLessEqual(a["b"], z["a"] + 1e-6)
        for h in self.b.hits:  # 飛ばすのは、何も起きない間だけ
            self.assertEqual(sum(x["a"] <= h["t"] < x["b"] for x in live), 1)
        self.assertLess(live[0]["a"], .1)
        self.assertGreater(live[-1]["b"], self.b.end)

    def test_every_down_is_shown_again(self):
        again = {s.get("down") for s in plan.program(self.b)[0] if s.get("role") == "again"}
        self.assertTrue({20, 40} <= again)

    def test_the_moment_of_getting_up_is_on_the_fallen_fighter(self):
        shot = next(s for s in plan.program(self.b)[0] if s.get("role") == "live" and s["a"] < 34.9 <= s["b"])
        self.assertIn("Fred", shot["take"])

    def test_only_the_analyst_hears_the_cause_and_replays_are_not_counted(self):
        segs, _ = plan.program(self.b)
        e, t = feed.program(self.b, segs, {}, {"red": PERSON, "blue": PERSON})
        self.assertEqual({x["for"] for x in e["events"] if x["type"] == "cause"}, {"解説"})
        self.assertEqual(sum(not h.get("replay") for h in t["hits"]), len(self.b.hits))
        ko = next(x["t"] for x in e["events"] if x["type"] == "ko")
        self.assertFalse(any("勝ち" in x["text"] for x in e["events"] if x["t"] < ko))  # 結末は、決着まで渡さない

    def test_the_result_is_on_the_screen_before_the_replays(self):
        for b in (self.b, duel()):
            kinds = [(s["kind"], s.get("role"), s.get("a")) for s in plan.program(b)[0]]
            at = next(i for i, k in enumerate(kinds) if k[0] == "verdict")
            self.assertFalse([k for k in kinds[at:] if k[1] == "live"])
            self.assertTrue([k for k in kinds[at:] if k[1] == "again"])

    def test_numbers_in_the_words(self):
        self.assertEqual(director.numbers("九つで立ち、一発。15.2秒"), {"9", "1", "15.2"})


if __name__ == "__main__":
    unittest.main()
