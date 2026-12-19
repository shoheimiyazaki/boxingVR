#!/usr/bin/env python3
"""句の数え上げで実況文を組み立てる B0 エンジン（学習モデルなし）。"""

from collections import Counter, defaultdict
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "chunks"))
import build as chunks  # noqa: E402

END = "\u241fEND"
TECH_WORDS = (
    "ジャブ", "ストレート", "フック", "アッパー", "蹴り", "キック", "肘", "ひじ", "膝", "ひざ", "剣", "刀", "棒", "柄",
    "トンファー", "こん棒", "カウンター", "連打", "ボディ", "タックル", "投げ", "関節",
)
DOSSIER = re.compile(r"[0-9０-９一二三四五六七八九十百]+勝|センチ|キロ|歳|[ァ-ヶー]+級|王者|王座|ベルト|出身|戦績|防衛")
SENTENCE_END = re.compile(r"[。！？…]$")


def _mentioned_parts(phrase):
    return {word for word in chunks.BODY_WORDS if (word in phrase if len(word) >= 2 else "の" + word in phrase)}


def _slot_roles(text, main):
    return text.replace("{red}", "{A}" if main == "red" else "{B}").replace(
        "{blue}", "{A}" if main == "blue" else "{B}"
    )


def _main_side(item):
    phase = item.get("f", {}).get("phase")
    if phase == "after" and item.get("winner") in ("red", "blue"):
        return item["winner"]
    down = item.get("down") or ()
    if len(down) == 1 and down[0] in ("red", "blue"):
        return down[0]
    return item.get("actor") if item.get("actor") in ("red", "blue") else "red"


def _types(item):
    values = sorted(item.get("f", {}).get("types") or ())
    return "hit" if "hit" in values else (values[0] if values else "none")


def _safe_phrases(text, item):
    phrases = chunks.split_phrases(text)
    parts, techs = set(item.get("parts") or ()), set(item.get("techs") or ())
    kept = []
    for phrase in phrases:
        if DOSSIER.search(phrase):
            continue
        mentioned_parts = _mentioned_parts(phrase)
        mentioned_techs = {word for word in TECH_WORDS if word in phrase}
        if not mentioned_parts.issubset(parts):
            continue
        if not mentioned_techs.issubset(techs):
            continue
        kept.append(phrase)
    return kept


def _draw(rng, counter):
    options = sorted((value, count) for value, count in counter.items() if count > 0)
    if not options:
        return None
    return rng.choices([value for value, _ in options], weights=[count for _, count in options], k=1)[0]


class B0Engine:
    """bench.Library.items から句・開始句・2-gram の頻度を集計する。"""

    def __init__(self, library_items):
        self.starts = defaultdict(Counter)
        self.starts_any_type = defaultdict(Counter)
        self.starts_any_phase = defaultdict(Counter)
        self.transitions = defaultdict(Counter)
        self.transitions_any_phase = defaultdict(Counter)
        self.phrase_phases = defaultdict(set)
        for item in library_items:
            phase = item.get("f", {}).get("phase", "unknown")
            seat, org = item.get("seat", ""), item.get("org", "")
            kind = _types(item)
            main = _main_side(item)
            phrases = _safe_phrases(_slot_roles(item.get("text", ""), main), item)
            if not phrases:
                continue
            scope = (seat, org, phase)
            self.starts[scope + (kind,)][phrases[0]] += 1
            self.starts_any_type[scope][phrases[0]] += 1
            self.starts_any_phase[(seat, org)][phrases[0]] += 1
            for left, right in zip(phrases, phrases[1:] + [END]):
                self.phrase_phases[left].add(phase)
                self.transitions[scope + (left,)][right] += 1
                self.transitions_any_phase[(seat, org, left)][right] += 1

    @staticmethod
    def _scene_main(state):
        events = state.get("events") or []
        hits = state.get("hits") or []
        latest = None
        for event in events:
            who = event.get("who")
            if who in ("red", "blue"):
                latest = (event.get("t", 0), who)
        for hit in hits:
            who = hit.get("attacker")
            if who in ("red", "blue") and (latest is None or hit.get("t", 0) >= latest[0]):
                latest = (hit.get("t", 0), who)
        if state.get("phase") == "after" and state.get("winner") in ("red", "blue"):
            return state["winner"]
        down = state.get("down") or []
        if len(down) == 1:
            return down[0]
        return latest[1] if latest else "red"

    @staticmethod
    def _scene_type(state):
        values = sorted({e.get("type") for e in state.get("events") or [] if e.get("type")})
        if state.get("hits"):
            values.append("hit")
        return "hit" if "hit" in values else (values[0] if values else "none")

    def say(self, cx):
        state = cx.row.get("state") or {}
        phase = state.get("phase", "unknown")
        scope = (cx.row.get("seat", ""), cx.org, phase)
        start = self.starts.get(scope + (self._scene_type(state),))
        if not start:
            start = self.starts_any_type.get(scope)
        if not start:
            start = self.starts_any_phase.get((scope[0], scope[1]))
        if not start:
            return {"text": "", "current": True}

        def context_allows(phrase):
            mentioned_parts = _mentioned_parts(phrase)
            mentioned_techs = {word for word in TECH_WORDS if word in phrase}
            available_parts = {word for word in chunks.BODY_WORDS if word in cx.parts}
            available_techs = {word for word in TECH_WORDS if word in cx.techs}
            return mentioned_parts.issubset(available_parts) and mentioned_techs.issubset(available_techs)

        start = Counter({phrase: count for phrase, count in start.items() if context_allows(phrase)})
        if not start:
            return {"text": "", "current": True}

        phrases = []
        used_texts = set(cx.used)
        recent_phrases = set()
        for old in list(cx.history)[-5:]:
            recent_phrases.update(p for p in chunks.split_phrases(old) if len(p) >= 3)
        for _ in range(10):
            phrases = []
            completed = []
            phrase = _draw(cx.rng, start)
            while phrase is not None and phrase != END and len(phrases) < 6:
                phrases.append(phrase)
                if SENTENCE_END.search(phrase):
                    completed = list(phrases)
                next_counts = self.transitions.get(scope + (phrase,))
                eligible = Counter({value: count for value, count in (next_counts or {}).items()
                                    if value == END or context_allows(value)})
                if sum(eligible.values()) < 2:
                    fallback = self.transitions_any_phase.get((scope[0], scope[1], phrase), {})
                    broad = Counter({value: count for value, count in fallback.items()
                                     if value == END or (context_allows(value) and phase in self.phrase_phases[value])})
                    if broad:
                        eligible = broad
                eligible = Counter({value: count * (0.25 if value in recent_phrases else 1)
                                    for value, count in eligible.items()})
                phrase = _draw(cx.rng, eligible)
            # A sentence ending is required. If the six phrase cap is reached, keep the last complete sentence.
            if completed:
                phrases = completed
            else:
                if _ < 9:
                    continue
                phrases = []
            candidate = "".join(phrases)
            if candidate not in used_texts or _ == 9:
                if phase == "after" and cx.winner in ("red", "blue"):
                    main = cx.winner
                else:
                    main = self._scene_main(state)
                other = "blue" if main == "red" else "red"
                candidate = candidate.replace("{A}", "{red}" if main == "red" else "{blue}")
                candidate = candidate.replace("{B}", "{red}" if other == "red" else "{blue}")
                return {"text": candidate, "current": True}
        return {"text": "", "current": True}
