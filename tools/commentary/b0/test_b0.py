#!/usr/bin/env python3
"""B0 の小さな頻度表と bench 連携を pytest なしで確認する。"""

import random
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from b0 import B0Engine  # noqa: E402


def item(text, *, actor="red", down=(), phase="round", types=("hit",), parts=(), techs=()):
    return {"seat": "mic", "org": "wvc", "text": text, "f": {"phase": phase, "types": set(types)},
            "actor": actor, "down": down, "winner": None, "parts": set(parts), "techs": set(techs)}


class Context:
    def __init__(self, seed=7, *, state=None, used=None):
        self.row = {"seat": "mic", "state": state or {"phase": "round", "hits": [{"attacker": "blue", "t": 1}], "events": []}}
        self.rng = random.Random(seed)
        self.used = used if used is not None else set()
        self.history = []
        self.parts = ""
        self.techs = ""
        self.org = "wvc"
        self.pair = ("Red", "Blue")
        self.winner = None


class FirstChoice:
    def choices(self, population, weights, k):
        return [population[0]]


class CaptureChoice:
    def __init__(self):
        self.calls = []

    def choices(self, population, weights, k):
        self.calls.append((list(population), list(weights)))
        return [population[0]]


def run():
    engine = B0Engine([item("{red}が攻める、{blue}が守る。", actor="red")])
    # 倒れている側を A にし、現場の倒れている側（青）へ戻す。
    ctx = Context(state={"phase": "round", "down": ["blue"], "events": [], "hits": []})
    assert engine.say(ctx)["text"] == "{blue}が攻める、{red}が守る。"

    # 2-gram は同じ句の後ろに観測した句だけをつなぐ。
    assert engine.say(Context(seed=2))["text"] == "{blue}が攻める、{red}が守る。"

    # used の文を避け、別の開始句へ引き直す。
    retry_engine = B0Engine([item("同じ台詞。"), item("別の台詞。")])
    retries = Context(seed=1, used={"同じ台詞。"})
    retries.rng = FirstChoice()
    assert retry_engine.say(retries)["text"] == "別の台詞。"

    # 該当部位・技が与えられていない句は学習対象から除く。
    filtered = B0Engine([item("頭のてっぺんに当たる。", parts=set()), item("フックを出す。", techs=set())])
    assert not filtered.starts[("mic", "wvc", "round", "hit")]

    # 同じ頻度表と種なら出力が一致する。
    corpus = [item("{red}が攻める、{blue}が守る。"), item("{red}が攻める、{blue}が下がる。")]
    one, two = B0Engine(corpus).say(Context(19)), B0Engine(corpus).say(Context(19))
    assert one == two

    # Sentence endings are required; a six phrase cap rolls back to the last complete sentence.
    capped = B0Engine([item("完了。続き、二つ、三つ、四つ、五つ、六つ、")])
    capped_ctx = Context()
    capped_ctx.rng = FirstChoice()
    assert capped.say(capped_ctx)["text"] == "完了。"

    # A broad phase fallback cannot introduce a phrase never observed in the current phase.
    fallback = B0Engine([item("開始、限定。", phase="round"), item("開始、終了。", phase="after"),
                         item("開始、別の終わり。", phase="after")])
    fallback_ctx = Context()
    fallback_ctx.rng = FirstChoice()
    assert fallback.say(fallback_ctx)["text"] == "開始、限定。"

    # Phrases used in the last five utterances receive one quarter weight.
    varied = B0Engine([item("導入、短句。"), item("導入、別句。"), item("導入、別句。"),
                       item("導入、別句。"), item("導入、別句。")])
    weighted_ctx = Context()
    weighted_ctx.history = ["短句。"]
    capture = CaptureChoice()
    weighted_ctx.rng = capture
    varied.say(weighted_ctx)
    weighted = dict(zip(capture.calls[1][0], capture.calls[1][1]))
    assert weighted == {"短句。": 0.25, "別句。": 4}
    print("B0 tests passed")


if __name__ == "__main__":
    run()
