#!/usr/bin/env python3
"""オフラインの実況の試験台（docs/plans/OFFLINE_COMMENTARY_PLAN.md §3.4 の、Python での先回り）。

    py -3 tools/commentary/bench/bench.py --library media_tmp/commentary-corpus/pilot-20 [--library ...]
        --heldout media_tmp/commentary-corpus/corpus-200 --heldout-bouts b10,b20 --engines teacher,random,a1
        --judge haiku --out media_tmp/commentary-bench/<名前>

先生（LLM）が話した時点ごとに、各案が「その状態で言う台詞」を出す。比べる物:
- teacher: 先生がそのとき言った台詞（上限）
- random:  同じ席の台詞を状態を見ずに引く（下限）
- a1:      状態の特徴が近い台詞を引く（A1）
自動の物差し（同じ 8 字の繰り返し・試合に出ていない名前・当たっていない部位）と、Haiku の採点（場面に合うか 1〜5・事実の誤り）を出す。
採点の Haiku には、どの案の台詞かを見せない（並びも種付きで混ぜる）。
"""
import argparse
import concurrent.futures
import dataclasses
import hashlib
import importlib.util
import json
import random
import re
import subprocess
import sys
from collections import Counter, defaultdict
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "chunks"))
import build as chunks  # noqa: E402  K2 の名前の取り出し（names_from_events）を同じ物で使う

SPEAK_KINDS = ("mic", "mic-speaking", "mic-planned")


@dataclasses.dataclass
class Context:
    """外の案に渡すもの。row = その時点の呼び出し（row["seat"]・row["state"] が場面）。
    返す物: {"text": 空欄つきの台詞, ...}。
    - 空欄 {red}・{blue} がいまの試合のコーナーのとおりなら "current": True（入れ替えない）。
    - 引いた台詞のコーナーのままなら、ライブラリの項目（actor・down・winner・dossier・pair を持つ）をそのまま返す。
    used（この試合で言った台詞の空欄つきの文字）に返した text が足される。history は埋めた後の言った台詞。"""
    row: dict
    rng: random.Random
    used: set
    history: list
    parts: str     # 前 6 秒に当たった部位の文字
    techs: str     # 前 6 秒の出来事の文・当たりの技と手足、選手の資料の 1 行目
    org: str
    pair: tuple    # (赤の呼び名, 青の呼び名)
    winner: str | None
    recent: set = dataclasses.field(default_factory=set)        # 前の 5 台詞の 8 字の組（A1 の繰り返しの下げに使う）
    render: object = None  # render(項目) → いまの試合の名前・番号を入れた台詞（ライブラリの項目を言う前の形で見る）
# 部位の言い方（K2 と同じ一覧）。当たっていない部位を言った台詞を数える。
BODY_WORDS = sorted(chunks.BODY_WORDS, key=len, reverse=True)
NGRAM = 8              # 繰り返しを見る字の長さ（stats.py と同じ）
RECENT_SECONDS = 6.0   # 「いま当たった部位」とみなす時間
TOP_K = 5              # A1 が近い順の上位から種で選ぶ数


def read_jsonl(path):
    with open(path, encoding="utf-8") as f:
        return [json.loads(line) for line in f if line.strip()]


def load(spec):
    """フォルダの呼び出し（話した物だけ）と、試合ごとの呼び名。
    spec は「フォルダ」か「フォルダ#ファイル」（2 人目の先生: corpus-200#corpus-state-gpt-6-luna.jsonl）。"""
    folder, _, file = str(spec).partition("#")
    folder = Path(folder)
    rows = [r for r in read_jsonl(folder / (file or "corpus-state.jsonl"))
            if r["kind"] in SPEAK_KINDS and isinstance(r.get("reply"), dict) and r["reply"].get("action") == "speak"
            and (r["reply"].get("text") or "").strip() and not INTERNAL_NUMBER.search(r["reply"]["text"])]
    names = {}
    for b in sorted({r["bout"] for r in rows}):
        ev = json.loads((folder / f"{b}.events.json").read_text(encoding="utf-8"))
        n = dict(chunks.names_from_events(folder / f"{b}.events.json"))
        # 空欄にする名前: K2 の名前（本名・姓・名）に、呼び名と冠詞を外した呼び名を足す。長い順。
        for side in ("red", "blue"):
            n[side] = sorted(set(n[side]) | {ev[side], call_name(ev[side])}, key=lambda v: (-len(v), v))
        n["call"] = {side: call_name(ev[side]) for side in ("red", "blue")}
        n["org"] = ev.get("org", "wvc")
        n["winner"] = (ev.get("outcome") or {}).get("winner")
        n["bout_no"] = BOUT_NO.search(ev.get("bout", "")).group(0) if BOUT_NO.search(ev.get("bout", "")) else ""
        # その試合で言ってよい武器・技の言葉の元（選手の資料の 1 行目: 武器・流派）
        n["kit"] = ev.get("redProfile", "") + ev.get("blueProfile", "")
        names[b] = n
    return [dict(r, src=str(folder)) for r in rows], names


def slot(text, names):
    """名前を {red}・{blue} に（長い名前から）。"""
    pairs = sorted(((n, side) for side in ("red", "blue") for n in names[side]), key=lambda p: -len(p[0]))
    for n, side in pairs:
        text = text.replace(n, "{" + side + "}")
    return text


# 体の中の量を割合で言った台詞（「スタミナは4割」）。先生への指示に反するので引く元に入れない（Haiku の 2.2 %、2026-12-19）。
INTERNAL_NUMBER = re.compile(r"[一二三四五六七八九十0-9０-９]+割|[0-9０-９]+\s*[%％]|パーセント")
ROUND = re.compile(r"第([0-9０-９一二三四五]+)ラウンド")
BOUT_NO = re.compile(r"第[0-9０-９]+試合")
# 選手の資料の事実（戦績・体格・階級・王座・出身）。その選手のことでなければ誤りになる。
DOSSIER = re.compile(r"[0-9０-９一二三四五六七八九十百]+勝|センチ|キロ|歳|[ァ-ヶー]+級|王者|王座|ベルト|出身|戦績|防衛|ランキング|[0-9０-９一二三四五六七八九十]+位|挑戦者|身長|体重")
# 起きたことを名指す技・武器の言葉。直前の出来事・当たり（と武器は選手の資料）に無ければ、その台詞は場面と食い違う。
TECH_WORDS = ("ジャブ", "ストレート", "フック", "アッパー", "蹴り", "キック", "肘", "ひじ", "膝", "ひざ", "剣", "刀", "棒", "柄",
              "トンファー", "こん棒", "カウンター", "連打", "ボディ", "タックル", "投げ", "関節")


def fill(text, names, swap, state):
    """空欄に、いまの試合の呼び名を入れる（場面の主が引いた台詞と逆のコーナーなら入れ替える）。
    ラウンドの番号は、いまのラウンド（試合の前後・休みは次のラウンドの話もあるので、試合中だけ合わせる）。"""
    red, blue = names["call"]["red"], names["call"]["blue"]
    if swap:
        red, blue = blue, red
    text = text.replace("{red}", red).replace("{blue}", blue)
    if names["bout_no"]:
        text = BOUT_NO.sub(names["bout_no"], text)
    if state["phase"] == "round" and state.get("round"):
        text = ROUND.sub(f"第{state['round']}ラウンド", text)
    return text


# 呼び名の頭の冠詞（中継では「ハンマー」と呼ぶ）。
ARTICLES = ("ザ・",)


def call_name(nickname):
    for a in ARTICLES:
        if nickname.startswith(a):
            return nickname[len(a):]
    return nickname


def actor(state):
    """いまの場面の主（最後の出来事か当たりの主のコーナー）。"""
    last = None
    for e in state.get("events") or []:
        if e.get("who") in ("red", "blue"):
            last = (e["t"], e["who"])
    for h in state.get("hits") or []:
        if h.get("attacker") in ("red", "blue") and (last is None or h["t"] >= last[0]):
            last = (h["t"], h["attacker"])
    return last[1] if last else None


def features(state):
    types = {e["type"] for e in state.get("events") or []}
    if state.get("hits"):
        types.add("hit")
    a = actor(state)
    down = state.get("down") or []
    rel_down = "none" if not down else ("actor" if a in down else "other") if a else "some"
    return {"phase": state["phase"], "types": types, "down": rel_down,
            "busy": min(3, (state.get("hitsLast3s") or 0)), "round": state.get("round", 0)}


def similarity(f, g):
    s = 3.0 * (f["phase"] == g["phase"])
    union = f["types"] | g["types"]
    s += 4.0 * (len(f["types"] & g["types"]) / len(union) if union else 1.0)
    s += 2.0 * (f["down"] == g["down"])
    s += 1.0 * (f["busy"] == g["busy"])
    s += 0.5 * (min(f["round"], 3) == min(g["round"], 3))
    return s


CONTENT = re.compile(r"[一-龥ァ-ヶー]{2,}")
# 場面に結びついた言葉の目安から外す、どの場面でも言う言葉の 2 字（段階や中継の決まり文句）。
COMMON_GRAMS = {"ラウ", "ウン", "ンド", "リプ", "プレ", "レイ", "カウ", "ント", "両者", "選手", "試合", "場面", "意識", "勝者"}


def grams2(text):
    """漢字・カタカナの続きから 2 字の組（日本語を語に切らずに、物事の名前を近似する）。"""
    out = set()
    for run in CONTENT.findall(text):
        out |= {run[i:i + 2] for i in range(len(run) - 1)}
    return out - COMMON_GRAMS


def source_context(state):
    """先生がその台詞を言う前に受け取った出来事の文と当たりの中身。"""
    parts = [e.get("text") or "" for e in state.get("events") or []]
    parts += [f'{h.get("technique") or ""} {h.get("limb") or ""} {h.get("region") or ""} {h.get("zone") or ""}' for h in state.get("hits") or []]
    return " ".join(parts)


def ngrams(text):
    return {text[i:i + NGRAM] for i in range(len(text) - NGRAM + 1)}


class Library:
    def __init__(self, rows, names):
        self.items = []
        for r in rows:
            n = names[(r["src"], r["bout"])]
            self.items.append({"seat": r["seat"], "org": n["org"], "winner": n["winner"], "techs": techs_in(r["reply"]["text"]),
                               # 場面に結びついた言葉: 台詞の中で、そのとき届いた出来事の文にも出ていた 2 字の組
                               "grounded": grams2(r["reply"]["text"]) & grams2(source_context(r["state"])), "dossier": bool(DOSSIER.search(r["reply"]["text"])),
                               "pair": (n["call"]["red"], n["call"]["blue"]), "text": slot(r["reply"]["text"], n), "f": features(r["state"]),
                               "actor": actor(r["state"]), "down": tuple(r["state"].get("down") or []), "parts": parts_in(r["reply"]["text"]), "key": (r["src"], r["bout"], r["n"])})
        self.by_seat = defaultdict(list)
        for it in self.items:
            self.by_seat[it["seat"]].append(it)


def techs_in(text):
    return {w for w in TECH_WORDS if w in text}


def engine_random(lib, row, rng, used, org):
    pool = [it for it in lib.by_seat[row["seat"]] if it["text"] not in used and it["org"] == org]
    return rng.choice(pool)


def parts_in(text):
    """台詞が言っている部位の言い方（長い言い方を先に取る。1 字の部位は「の」の後だけ）。"""
    found, rest = set(), text
    for w in BODY_WORDS:
        if (w in rest) if len(w) >= 2 else ("の" + w in rest):
            found.add(w)
            rest = rest.replace(w, "")
    return found


GROUND_WEIGHT = 4.0  # 場面に結びついた言葉が全部いまの場面に無いときの下げ幅（特徴の近さの満点 10.5 に対して）。8.0 でも 200 試合・20 試合の比べで誤りは同じ 22 %（2026-12-19）


def engine_a1(lib, row, rng, used, recent, ctx, org, tech_ctx, pair):
    scored = a1_scored(lib.by_seat, row, used, recent, ctx, org, tech_ctx, pair)
    return rng.choice(scored[:TOP_K])[2]


def a1_scored(by_seat, row, used, recent, ctx, org, tech_ctx, pair):
    """A1 の点で並べた候補 [(点, 鍵, 項目)]（高い順）。B3 などが上位を選び直すのにも使う。"""
    f = features(row["state"])
    ctx_grams = grams2(tech_ctx + " " + ctx + " " + source_context(row["state"]))
    scored = []
    for it in by_seat[row["seat"]]:
        if it["text"] in used or it["org"] != org:  # 団体で場の決まり（檻・レフェリー・ダウンの数え方）が違う
            continue
        if it["dossier"] and set(it["pair"]) != set(pair):  # 資料の事実は、同じ 2 人の台詞からだけ
            continue
        if (f["down"] == "none") != (it["f"]["down"] == "none"):  # 倒れている選手がいるかは場面と一致させる
            continue
        s = similarity(f, it["f"])
        overlap = len(ngrams(it["text"]) & recent)
        s -= 0.5 * min(overlap, 6)
        s -= 3.0 * sum(1 for w in it["parts"] if w not in ctx)  # いま当たっていない部位を言う台詞は下げる
        s -= 3.0 * sum(1 for w in it["techs"] if w not in tech_ctx)  # 起きていない技・持っていない武器
        if it["grounded"]:  # 引いた台詞が出来事から取った言葉が、いまの場面に無い分だけ下げる（小道具・武器・手足）
            s -= GROUND_WEIGHT * len(it["grounded"] - ctx_grams) / len(it["grounded"])
        scored.append((s, it["key"], it))
    scored.sort(key=lambda x: (-x[0], x[1]))
    return scored


def swap_corners(item, state, winner, pair=None):
    """引いた台詞のコーナーを、いまの場面に合わせて入れ替えるか。
    片方だけが倒れている場面どうしなら倒れている側で合わせ（台詞の主語は倒れた選手のことが多い）、それ以外は場面の主で合わせる。"""
    if item.get("dossier") and pair and set(item["pair"]) == set(pair):  # 同じ 2 人なら呼び名で合わせる
        return item["pair"] != pair
    if state["phase"] == "after" and winner and item["winner"] in ("red", "blue"):
        return winner != item["winner"]
    down = tuple(state.get("down") or [])
    if len(down) == 1 and len(item["down"]) == 1:
        return down[0] != item["down"][0]
    now = actor(state)
    return bool(now and item["actor"] and now != item["actor"])


def recent_parts(state_rows, i):
    """i 番目の呼び出しの前 RECENT_SECONDS 秒に当たった部位の文字。"""
    t = state_rows[i]["t"]
    words = set()
    for r in state_rows[: i + 1]:
        for h in r["state"].get("hits") or []:
            if h["t"] >= t - RECENT_SECONDS:
                words.add(h.get("region") or "")
                words.add(h.get("zone") or "")
    return " ".join(words)


def recent_techs(state_rows, i):
    """i 番目の呼び出しの前 RECENT_SECONDS 秒の出来事の文と当たりの技・手足（技の言葉を言ってよいか）。"""
    t = state_rows[i]["t"]
    out = []
    for r in state_rows[: i + 1]:
        st = r["state"]
        out += [e.get("text") or "" for e in st.get("events") or [] if e["t"] >= t - RECENT_SECONDS]
        out += [f'{h.get("technique") or ""} {h.get("limb") or ""}' for h in st.get("hits") or [] if h["t"] >= t - RECENT_SECONDS]
    return " ".join(out)


def auto_metrics(lines, names, all_names, parts_ctx):
    grams = Counter()
    rep = tot = 0
    foreign = wrong_part = 0
    mine = set(names["red"]) | set(names["blue"]) | set(names["call"].values())
    for text, ctx in zip(lines, parts_ctx):
        g = ngrams(text)
        rep += sum(1 for x in g if grams[x])
        tot += len(g)
        grams.update(g)
        if any(n in text for n in all_names - mine if len(n) >= 2 and not any(n in m for m in mine)):
            foreign += 1
        rest = text
        for w in BODY_WORDS:
            if w in rest:
                if len(w) >= 2 and w not in ctx:
                    wrong_part += 1
                    break
                rest = rest.replace(w, "")
    return {"repeat8": rep / tot if tot else 0.0, "foreign_name": foreign, "wrong_part": wrong_part, "lines": len(lines)}


def describe(state, names):
    """採点の Haiku に見せる場面（事実だけ）。"""
    nm = names["call"]
    ev = [f'{e["t"]:.1f}s {e["type"]} {nm.get(e.get("who"), "")} {e.get("text") or ""}'.strip() for e in (state.get("events") or [])[-5:]]
    hits = [f'{h["t"]:.1f}s {nm.get(h["attacker"], "?")}の{h.get("limb") or ""} → {nm.get(h["victim"], "?")}の{h.get("region") or h.get("zone") or ""}' for h in (state.get("hits") or [])[-4:]]
    down = [nm[c] for c in state.get("down") or [] if c in nm]
    return (f'段階 {state["phase"]}・第{state.get("round", 0)}ラウンド・倒れている選手 {"、".join(down) or "なし"}\n'
            f'直前の出来事: {" / ".join(ev) or "なし"}\n直前の当たり: {" / ".join(hits) or "なし"}')


JUDGE_PROMPT = """あなたは格闘技中継の台詞の採点者です。各項目の「場面」は、そのとき画面と記録から分かる事実です（ここに無いことが起きていた可能性もあります）。
選手の経歴や戦績を言う台詞は、場面に無くても誤りとしません。
各項目の台詞を、次の 2 つで採点してください。
- fit: その場面で言う台詞としての合い方（5 = その瞬間にぴったり、3 = 言っても不自然ではない、1 = 場面と関係ない・時機が違う）
- error: 場面と矛盾する事実（倒れていない選手を倒れたと言う・当たっていない部位・違う選手の名前・終わった試合を始まると言う など）があれば 1、無ければ 0
答えは JSON の配列だけ: [{"id": "...", "fit": n, "error": 0|1}, ...]（説明は書かない）

"""


def judge(items, model):
    prompt = JUDGE_PROMPT + "\n\n".join(f'id: {it["id"]}\n場面:\n{it["scene"]}\n台詞: {it["line"]}' for it in items)
    for _ in range(2):
        p = subprocess.run(["claude", "-p", "--model", model], input=prompt, capture_output=True, text=True, encoding="utf-8", timeout=600)
        m = re.search(r"\[.*\]", p.stdout, re.S)
        if p.returncode == 0 and m:
            try:
                return {str(x["id"]): x for x in json.loads(m.group(0))}
            except (json.JSONDecodeError, KeyError, TypeError):
                pass
    raise RuntimeError(f"採点が読めません: {p.stderr[-300:]} {p.stdout[-300:]}")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--library", action="append", required=True, help="フォルダか フォルダ#学習のデータのファイル（別の先生）")
    ap.add_argument("--heldout", required=True)
    ap.add_argument("--heldout-bouts", required=True, help="b1,b2,...（この試合は引く元から外す）")
    ap.add_argument("--engines", default="teacher,random,a1")
    ap.add_argument("--judge", default="")
    ap.add_argument("--library-limit", type=int, default=0, help="引く元を、各フォルダの bN の N がこれ以下の試合に絞る（コーパスの大きさの効き方を見る）")
    ap.add_argument("--engine", action="append", default=[], help="外の案: 名前=パス/to/mod.py:クラス")
    ap.add_argument("--parallel", type=int, default=6)
    ap.add_argument("--out", required=True)
    a = ap.parse_args()

    held = set(a.heldout_bouts.split(","))
    lib_rows, lib_names = [], {}
    for folder in a.library:
        rows, names = load(folder)
        src = str(Path(folder.partition("#")[0]))
        keep = [r for r in rows if not (Path(r["src"]) == Path(a.heldout) and r["bout"] in held)
                and (not a.library_limit or int(r["bout"][1:]) <= a.library_limit)]
        lib_rows += keep
        lib_names.update({(src, b): n for b, n in names.items()})
    lib = Library(lib_rows, lib_names)
    h_rows, h_names = load(a.heldout)
    all_names = {n for v in list(lib_names.values()) + list(h_names.values()) for side in ("red", "blue") for n in v[side]}
    engines = a.engines.split(",")
    # 外の案（--engine 名=モジュールのパス:クラス）。クラスは Engine(library_items) で作り、say(Context) で 1 台詞を返す（下の Context）。
    plugins = {}
    for spec in a.engine:
        name, target = spec.split("=", 1)
        path, cls = target.rsplit(":", 1)
        spec_ = importlib.util.spec_from_file_location(name, path)
        mod = importlib.util.module_from_spec(spec_)
        spec_.loader.exec_module(mod)
        plugins[name] = getattr(mod, cls)(lib.items)
        engines.append(name)

    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)
    results = defaultdict(lambda: defaultdict(list))  # engine -> bout -> [line]
    scenes = defaultdict(list)
    ctxs = defaultdict(list)
    for bout in sorted(held, key=lambda b: int(b[1:])):
        rows = sorted([r for r in h_rows if r["bout"] == bout], key=lambda r: (r["t"], r["n"]))
        if not rows:
            raise SystemExit(f"{a.heldout} に {bout} の呼び出しがありません")
        names = h_names[bout]
        seed = int(hashlib.sha256(bout.encode()).hexdigest()[:8], 16)
        state = {e: {"rng": random.Random(seed), "used": set(), "recent": []} for e in engines}
        for i, r in enumerate(rows):
            scenes[bout].append(describe(r["state"], names))
            ctxs[bout].append(recent_parts(rows, i))
            tech_ctx = recent_techs(rows, i) + names["kit"]
            for e in engines:
                st = state[e]
                if e == "teacher":
                    line = r["reply"]["text"]
                else:
                    recent = set().union(*[ngrams(x) for x in st["recent"][-5:]]) if st["recent"] else set()
                    pair = (names["call"]["red"], names["call"]["blue"])
                    if e == "random":
                        it = engine_random(lib, r, st["rng"], st["used"], names["org"])
                    elif e == "a1":
                        it = engine_a1(lib, r, st["rng"], st["used"], recent, ctxs[bout][-1], names["org"], tech_ctx, pair)
                    else:
                        cx = Context(row=r, rng=st["rng"], used=st["used"], history=st["recent"], parts=ctxs[bout][-1], techs=tech_ctx,
                                     org=names["org"], pair=pair, winner=names["winner"], recent=recent,
                                     render=lambda it, r=r, names=names, pair=pair: fill(it["text"], names, swap_corners(it, r["state"], names["winner"], pair), r["state"]))
                        it = plugins[e].say(cx)
                    st["used"].add(it["text"])
                    swap = False if it.get("current") else swap_corners(it, r["state"], names["winner"], pair)
                    line = fill(it["text"], names, swap=swap, state=r["state"])
                st["recent"].append(line)
                results[e][bout].append(line)

    summary = {}
    for e in engines:
        ms = [auto_metrics(results[e][b], h_names[b], all_names, ctxs[b]) for b in results[e]]
        n = sum(m["lines"] for m in ms)
        summary[e] = {"lines": n, "repeat8": sum(m["repeat8"] * m["lines"] for m in ms) / n,
                      "foreign_name": sum(m["foreign_name"] for m in ms) / n, "wrong_part": sum(m["wrong_part"] for m in ms) / n}

    if a.judge:
        jobs = []
        for b in results[engines[0]]:
            items = [{"id": f"{b}-{i}-{e}", "scene": scenes[b][i], "line": results[e][b][i]} for e in engines for i in range(len(scenes[b]))]
            random.Random(b).shuffle(items)
            for k in range(0, len(items), 30):
                jobs.append(items[k:k + 30])
        scores = {}
        with concurrent.futures.ThreadPoolExecutor(a.parallel) as ex:
            for got in ex.map(lambda j: judge([{"id": x["id"], "scene": x["scene"], "line": x["line"]} for x in j], a.judge), jobs):
                scores.update(got)
        for e in engines:
            got = [v for k, v in scores.items() if k.endswith("-" + e)]
            summary[e]["judged"] = len(got)
            summary[e]["fit"] = sum(float(x["fit"]) for x in got) / len(got) if got else None
            summary[e]["error"] = sum(int(x["error"]) for x in got) / len(got) if got else None
        (out / "judge.json").write_text(json.dumps(scores, ensure_ascii=False, indent=1), encoding="utf-8")

    (out / "lines.json").write_text(json.dumps({e: results[e] for e in engines}, ensure_ascii=False, indent=1), encoding="utf-8")
    (out / "summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"| 案 | 台詞 | 繰り返し 8 字 | 出ていない名前 | 当たっていない部位 | 合い（1〜5） | 事実の誤り |")
    print("|---|---|---|---|---|---|---|")
    for e, s in summary.items():
        fit = f'{s["fit"]:.2f}' if s.get("fit") is not None else "-"
        err = f'{100 * s["error"]:.0f} %' if s.get("error") is not None else "-"
        print(f'| {e} | {s["lines"]} | {100 * s["repeat8"]:.1f} % | {100 * s["foreign_name"]:.1f} % | {100 * s["wrong_part"]:.1f} % | {fit} | {err} |')


if __name__ == "__main__":
    main()
