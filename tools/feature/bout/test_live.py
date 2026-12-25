"""ライブの版の試験（描画・LLM・声は使わない）。 py -3 -X utf8 tools/feature/bout/test_live.py"""
import json
import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import live_plan  # noqa: E402
import live_talk  # noqa: E402
from test_bout import bout, duel  # noqa: E402


class FakeMind:
    """問いを残し、決めた答えを返す書き手。"""
    system_file = os.path.abspath(__file__)

    def __init__(self, answer):
        self.answer, self.prompts, self.done = answer, [], []

    def ask(self, prompt):
        self.prompts.append(prompt)
        self.done.append({"prompt": prompt, "reply": ""})
        return json.dumps(self.answer(prompt), ensure_ascii=False)


class Quiet(live_talk.Broadcast):
    """声を作らず、1 字 0.15 秒で測る。"""

    def voice(self, x):
        parts = [p for p in x["say"].replace("。", "。|").split("|") if p]
        cuts = [sum(map(len, parts[:i])) * .15 for i in range(len(parts))]
        return {"wav": "", "seconds": len(x["say"]) * .15, "cuts": cuts}


def talk(prompt):
    if prompt.startswith("試合は動いて") or prompt.startswith("（"):
        return {"lines": [{"who": "実況", "say": "いま動いています。まだ続きを話しています。", "heat": 1}], "reads": [{"who": "実況", "text": "だめな読み"}], "settled": []}
    n = prompt.count("（少なくとも")
    return {"lines": [{"who": "解説", "scene": n, "say": "ここを見てください。" * 6, "heat": 0}], "reads": [{"who": "実況", "text": "アカが打つ"}, {"who": "解説", "text": "アオが下がる"}], "settled": []}


def broadcast(b):
    blocks, takes = live_plan.program(b, 180)
    mind = FakeMind(talk)
    x = Quiet(b, mind, "")
    for k in blocks:
        x.play(k["clips"]) if k["kind"] == "play" else x.stop(k)
    return blocks, takes, mind, x


class LivePlanTest(unittest.TestCase):
    def test_every_second_is_played_once_and_in_order(self):
        for b in (bout(), duel()):
            at = 0
            for k in live_plan.program(b, 180)[0]:
                for _, a, z, _ in k.get("clips", []):
                    self.assertGreaterEqual(a, at - 1e-6)
                    self.assertGreater(z, a)
                    at = z
            self.assertGreaterEqual(at, b.end)

    def test_the_clock_stops_at_every_knockdown_before_its_answer(self):
        b = bout()
        downs = [x for x in live_plan.pauses(b) if x["why"] == "down"]
        self.assertEqual([x["down"]["t"] for x in downs], [20, 40])
        for x in downs:
            self.assertLess(x["t"], x["down"]["up"] or b.end)


class LiveTalkTest(unittest.TestCase):
    def test_the_writer_never_sees_the_future(self):
        b = bout()
        _, _, mind, x = broadcast(b)
        early = [p for p in mind.prompts[:mind.prompts.index(next(p for p in mind.prompts if "アカが倒れた" in p))]]
        self.assertTrue(early)
        self.assertFalse([p for p in early if "倒れ" in p.replace("倒れた所", "") or "K.O." in p or "勝ち" in p])

    def test_a_knockdown_cuts_the_sentence_and_is_called_at_once(self):
        b = bout()
        _, _, _, x = broadcast(b)
        for t in (20, 40):
            seg = next(s for s in x.segs if s["kind"] == "play" and s["a"] <= t < s["b"])
            at = seg["at"] + t - seg["a"]
            self.assertTrue([l for l in x.lines if at < l["at"] < at + .6], t)

    def test_one_voice_at_a_time(self):
        _, _, _, x = broadcast(bout())
        ends = [(l["at"], l["at"] + l.get("stopped", l["voice"]["seconds"])) for l in x.lines]
        for (_, z), (a, _) in zip(ends, ends[1:]):
            self.assertGreaterEqual(a, z - .02)

    def test_a_stopped_picture_waits_for_the_words(self):
        _, _, _, x = broadcast(duel())
        for s, after in zip(x.segs, x.segs[1:]):
            self.assertAlmostEqual(s["at"] + s["dur"], after["at"], places=2)
        for l in x.lines:
            seg = next(s for s in x.segs if s["at"] - .01 <= l["at"] < s["at"] + s["dur"] + .01)
            if seg["kind"] == "still":
                self.assertLessEqual(l["at"] + l["voice"]["seconds"], seg["at"] + seg["dur"] + .02)

    def test_reads_are_bet_only_while_stopped_and_all_get_an_answer(self):
        _, _, _, x = broadcast(bout())
        self.assertNotIn("だめな読み", [r["text"] for r in x.reads])
        self.assertTrue(x.reads)
        self.assertFalse([r for r in x.reads if r["end"] is None])


if __name__ == "__main__":
    unittest.main()
