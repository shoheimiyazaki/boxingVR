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
    print("B0 tests passed")


if __name__ == "__main__":
    run()
