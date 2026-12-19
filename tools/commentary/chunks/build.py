#!/usr/bin/env python3
"""先生の台詞を、名前・部位の空欄を持つ息の句にまとめる。"""

import argparse
import json
import re
import sys
import unicodedata
from collections import Counter, defaultdict
from pathlib import Path

# 台詞の息継ぎに使う終端記号。記号自体は句に残す。
BREAK_MARKS = frozenset("、。，！？!?…")
# BodyWords.Region と BodyWords.Material が中継で使う部位・材質の言い方。
BODY_WORDS = "頭のてっぺん 後頭部 こめかみ 耳 あご おでこ 目 眉間 頬 頬の下 鼻 口 背中 わき 鎖骨の下 胸の上 胸の真ん中 胸 みぞおち 脇腹 脇腹の下 へその上 下腹 腰 前腕 上腕 手首 手 肘 肩 太もも すね ふくらはぎ 足首 足 皮膚 筋肉 骨 脳 心臓 肺 肝臓 腸 髪 トランクス シューズ グローブ 鉄 木 装備".split()
# 名前の一部として扱わない冠詞・前置詞。
NAME_PARTICLES = frozenset("ザ エル デ ドス・デ・ラ・ヴァン フォン".split())
# ヒット情報の探索幅（秒）。
HIT_LOOKBACK_SECONDS = 5.0
def fail(path, detail):
    raise ValueError(f"入力エラー: {path}: {detail}")


def read_jsonl(path):
    if not path.is_file():
        fail(path, "ファイルがありません")
    rows = []
    try:
        with path.open(encoding="utf-8") as stream:
            for number, line in enumerate(stream, 1):
                try:
                    rows.append(json.loads(line))
                except json.JSONDecodeError as error:
                    fail(path, f"{number}行目を読めません: {error}")
    except OSError as error:
        fail(path, str(error))
    return rows


def write_jsonl(path, rows):
    with path.open("w", encoding="utf-8", newline="\n") as stream:
        for row in rows:
            stream.write(json.dumps(row, ensure_ascii=False, separators=(",", ":")) + "\n")


def split_phrases(text):
    phrases, start = [], 0
    for index, char in enumerate(text):
        if char in BREAK_MARKS or unicodedata.normalize("NFKC", char) in BREAK_MARKS:
            phrase = text[start:index + 1].strip()
            if phrase:
                phrases.append(phrase)
            start = index + 1
    tail = text[start:].strip()
    if tail:
        phrases.append(tail)
    return phrases


def names_from_events(path):
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError) as error:
        fail(path, f"events JSON を読めません: {error}")
    names = {}
    for side in ("red", "blue"):
        nickname = data.get(side)
        dossier = data.get(side + "Dossier", "")
        if not nickname or not dossier:
            fail(path, f"{side} または {side}Dossier がありません")
        # 本名は資料の 1 行目「本名（呼び名）— 肩書」の「（」の前。Profile の括弧の中は「本名・武器・肩書・国」で、
        # 武器や国を名前として空欄にしてしまうので使わない。
        real_name = dossier.splitlines()[0].split("（", 1)[0].strip()
        # 呼び名・本名の各部分を候補にし、冠詞等と一字の断片は除く。
        candidates = [nickname, real_name]
        candidates.extend(re.split(r"[・\s]+", nickname + "・" + real_name))
        values = {value.strip("\"'「」『』\u201c\u201d") for value in candidates if value.strip("\"'「」『』\u201c\u201d")}
        values = {value for value in values if value not in NAME_PARTICLES and (len(value) > 1 or value in (nickname, real_name))}
        names[side] = sorted(values, key=lambda value: (-len(value), value))
    return names


def replace_slots(text, names, hit_words=()):
    values = {}
    # 名前を先に置換し、重なりがあっても長い名前を優先する。
    for side in ("red", "blue"):
        for name in names[side]:
            # 引用符も名前と一緒に取り除く。
            quoted = re.escape(name)
            pattern = r"[\"'「『\u201c]?" + quoted + r"[\"'」』\u201d]?"
            if re.search(pattern, text):
                text = re.sub(pattern, "{" + side + "}", text)
                values.setdefault(side, name)
    part_words = sorted(set(hit_words), key=lambda word: (-len(word), word))
    for word in part_words:
        # BodyWords の {side} が後置される表現（例: 背中の右）。
        expanded = next((word + "の" + side for side in ("左", "右") if word + "の" + side in text), None)
        if expanded:
            values.setdefault("part", expanded)
            text = text.replace(expanded, "{part}")
            continue
        # 左右語は BodyWords の「左の目」等と、右前腕のような partName の両方を扱う。
        variants = [word]
        if word.startswith(("左", "右")):
            variants.append(word[:1] + "の" + word[1:])
        for variant in variants:
            pattern = re.escape(variant)
            # 一字部位は「の」の直後だけを対象にする。
            if len(word) == 1:
                pattern = r"(?<=の)" + pattern
            found = re.search(pattern, text)
            if found:
                values.setdefault("part", found.group(0))
                text = re.sub(pattern, "{part}", text)
                break
    return text, values


def canonical(text):
    return re.sub(r"\s+", " ", unicodedata.normalize("NFKC", text)).strip()


def load_corpus(folder):
    voiced = read_jsonl(folder / "corpus-state.voiced.jsonl")
    calls = read_jsonl(folder / "corpus-state.jsonl")
    by_bout = defaultdict(list)
    hits_by_bout = defaultdict(list)
    for call in calls:
        if not all(key in call for key in ("bout", "t", "seat", "state")) or "phase" not in call["state"]:
            fail(folder / "corpus-state.jsonl", "呼び出しに bout/t/seat/state.phase がありません")
        by_bout[(call["bout"], call["seat"])].append((float(call["t"]), call["state"]["phase"], call["state"]))
        hits_by_bout[call["bout"]].append((float(call["t"]), call["state"].get("hits", [])))
    for samples in by_bout.values():
        samples.sort(key=lambda item: item[0])
    for samples in hits_by_bout.values():
        samples.sort(key=lambda item: item[0])
    return voiced, by_bout, hits_by_bout


def process(folders, out_dir):
    all_lines, chunk_rows = [], {}
    total_lines = cut_lines = total_phrases = 0
    for folder in folders:
        voiced, phases, hits_by_bout = load_corpus(folder)
        bout_names = {}
        for line in voiced:
            total_lines += 1
            if line.get("cutBy"):
                cut_lines += 1
                continue
            required = ("bout", "seat", "start", "text", "excited")
            if any(key not in line for key in required):
                fail(folder / "corpus-state.voiced.jsonl", "発話に必要な項目がありません")
            bout = line["bout"]
            if bout not in bout_names:
                event_path = folder / f"{bout}.events.json"
                if not event_path.is_file():
                    fail(event_path, "ファイルがありません")
                bout_names[bout] = names_from_events(event_path)
            samples = phases.get((bout, line["seat"]), [])
            phase = next((p for t, p, _ in reversed(samples) if t <= float(line["start"])), None)
            if phase is None:
                fail(folder / "corpus-state.jsonl", f"{bout}/{line['seat']} の start={line['start']} 以前に phase がありません")
            chunks = []
            for phrase in split_phrases(line["text"]):
                total_phrases += 1
                line_start = float(line["start"])
                hits = []
                for t, bout_hits in hits_by_bout.get(bout, []):
                    if line_start - HIT_LOOKBACK_SECONDS <= t <= line_start:
                        for hit in bout_hits:
                            hits.extend(str(hit.get(key, "")) for key in ("region", "zone") if hit.get(key))
                # 当たりの記録の部位そのもの（「左の目」「背中の左」）と、その中に出てくる BodyWords の言い方。長い方から当てる。
                allowed = sorted(set(hits) | {word for word in BODY_WORDS if any(word in hit for hit in hits)})
                masked, values = replace_slots(phrase, bout_names[bout], allowed)
                key = canonical(masked)
                item = chunk_rows.setdefault(key, {"text": masked, "slots": sorted(set(re.findall(r"\{(red|blue|part)\}", masked))), "count": 0, "seats": Counter(), "phases": Counter(), "excited": 0, "bouts": set()})
                item["count"] += 1
                item["seats"][line["seat"]] += 1
                item["phases"][phase] += 1
                item["excited"] += bool(line["excited"])
                item["bouts"].add(bout)
                chunks.append((key, values))
            all_lines.append({"bout": bout, "seat": line["seat"], "start": line["start"], "excited": line["excited"], "text": line["text"], "chunks": chunks})

    ranked = sorted(chunk_rows.items(), key=lambda pair: (-pair[1]["count"], pair[0]))
    ids = {key: index for index, (key, _) in enumerate(ranked)}
    out_dir.mkdir(parents=True, exist_ok=True)
    write_jsonl(out_dir / "chunks.jsonl", [{"id": ids[key], "text": item["text"], "slots": item["slots"], "count": item["count"], "seats": dict(sorted(item["seats"].items())), "phases": dict(sorted(item["phases"].items())), "excited": item["excited"], "bouts": len(item["bouts"])} for key, item in ranked])
    line_output = []
    for line in all_lines:
        ids_for_line, values = [], {}
        for key, slots in line.pop("chunks"):
            ids_for_line.append(ids[key])
            values.update(slots)
        line_output.append({"bout": line["bout"], "seat": line["seat"], "start": line["start"], "excited": line["excited"], "text": line["text"], "chunks": ids_for_line, "values": values})
    write_jsonl(out_dir / "lines.jsonl", line_output)
    counts = [item["count"] for _, item in ranked]
    total = sum(counts)
    def coverage(target):
        running = 0
        for number, value in enumerate(counts, 1):
            running += value
            if total and running / total >= target:
                return number
        return 0
    one_time = sum(value == 1 for value in counts)
    slotted = sum(bool(item["slots"]) for _, item in ranked)
    report = ["# 句辞書の集計", "", f"- 台詞: {total_lines}", f"- 途中で切れて外した台詞: {cut_lines}", f"- 句の種類: {len(ranked)}", f"- 句の延べ数: {total}", f"- 空欄を含む句: {slotted}/{len(ranked)} ({slotted / len(ranked):.1%})" if ranked else "- 空欄を含む句: 0/0", f"- 1 回だけ出る句: {one_time}/{len(ranked)} ({one_time / len(ranked):.1%})" if ranked else "- 1 回だけ出る句: 0/0", "", "## 上位 20 句", ""]
    report += [f"{i}. {item['text']} — {item['count']}回" for i, (_, item) in enumerate(ranked[:20], 1)]
    report += ["", "## 延べ数の累積", "", *[f"- {percent}%: 上位 {coverage(percent / 100)} 種類" for percent in (50, 80, 90)], ""]
    (out_dir / "summary.md").write_text("\n".join(report), encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folders", nargs="+", type=Path, help="コーパスのフォルダ")
    parser.add_argument("--out", required=True, type=Path, help="出力フォルダ")
    args = parser.parse_args()
    try:
        process(args.folders, args.out)
    except (ValueError, OSError) as error:
        print(str(error), file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
