import json
from pathlib import Path

import build


def test_phrase_splitting_and_normalization():
    assert build.split_phrases("あ、二十四勝。 半角 ！次…") == ["あ、", "二十四勝。", "半角 ！", "次…"]
    assert build.canonical("Ａ  24センチ") == "A 24センチ"


def test_names_parts_and_numeric_text():
    names = {"red": ["鬼塚 迅", "鬼塚", "迅", "ジン"], "blue": ["コンラート・アイゼンハルト", "アイゼンハルト", "コンラート"]}
    masked, values = build.replace_slots("ジンの左の目に24センチの傷、鬼塚 迅。", names, ["左の目"])  # 当たりの記録の部位は左右つき
    assert masked == "{red}の{part}に24センチの傷、{red}。"
    assert values == {"red": "鬼塚 迅", "part": "左の目"}


def test_name_parts_quotes_and_hit_limited_parts():
    names = {"red": ["ザ・ハンマー", "ハンマー"], "blue": []}
    masked, values = build.replace_slots('「ザ・ハンマー」の決め手は2度目、の目', names)
    assert masked == '{red}の決め手は2度目、の目'
    assert values == {"red": "ザ・ハンマー"}
    # 1 字の部位は「の」の直後だけ空欄にする（「2度目」の「目」は部位ではない）。
    masked, values = build.replace_slots("2度目、左の目", {"red": [], "blue": []}, ["目"])
    assert masked == "2度目、左の{part}"
    assert values == {"part": "目"}


def test_real_name_comes_from_dossier_not_profile(tmp_path=None):
    # Profile の括弧の中は「本名・武器・肩書・国」で、武器（ロングソード）を名前にしてはいけない。本名は Dossier の 1 行目の「（」の前。
    import tempfile
    events = {"red": "ジン", "blue": "コンラート",
              "redProfile": "ジン（鬼塚 迅・日本刀・居合の剣士・日本）", "blueProfile": "コンラート（コンラート・アイゼンハルト・ロングソード・リヒテナウアー流の剣士・ドイツ）",
              "redDossier": "鬼塚 迅（ジン）— 居合の剣士\n- 29歳", "blueDossier": "コンラート・アイゼンハルト（コンラート）— 剣士\n- 31歳"}
    with tempfile.TemporaryDirectory() as d:
        path = Path(d) / "b1.events.json"
        path.write_text(json.dumps(events, ensure_ascii=False), encoding="utf-8")
        names = build.names_from_events(path)
    assert "ロングソード" not in names["blue"] and "日本刀" not in names["red"]
    assert {"鬼塚 迅", "鬼塚", "ジン"} <= set(names["red"])  # 1 字の部分（迅）は他の語に紛れるので名前にしない
    assert {"コンラート・アイゼンハルト", "アイゼンハルト", "コンラート"} <= set(names["blue"])


def test_rear_side_part_expansion():
    masked, values = build.replace_slots("背中の右", {"red": [], "blue": []}, ["背中"])
    assert masked == "{part}"
    assert values == {"part": "背中の右"}


def test_small_corpus_phase_cut_and_grouping(tmp_path):
    corpus = tmp_path / "corpus"
    corpus.mkdir()
    (corpus / "b1.events.json").write_text(json.dumps({"red": "ジン", "blue": "コンラート", "redProfile": "ジン（鬼塚 迅・剣士）", "blueProfile": "コンラート（コンラート・アイゼンハルト・剣士）", "redDossier": "鬼塚 迅（ジン）— 剣士", "blueDossier": "コンラート・アイゼンハルト（コンラート）— 剣士"}), encoding="utf-8")
    voiced = [
        {"seat": "announcer", "start": 1, "end": 2, "text": "ジンの左の目！24センチ。", "said": "", "cutBy": "", "excited": False, "bout": "b1"},
        {"seat": "announcer", "start": 2, "end": 3, "text": "ジンの左の目!24センチ。", "said": "", "cutBy": "", "excited": True, "bout": "b1"},
        {"seat": "announcer", "start": 3, "end": 4, "text": "断片", "said": "断", "cutBy": "timeout", "excited": False, "bout": "b1"},
    ]
    calls = [{"bout": "b1", "t": 0, "seat": "announcer", "state": {"phase": "round", "hits": [{"region": "左目", "zone": "目"}]}}, {"bout": "b1", "t": 1.5, "seat": "announcer", "state": {"phase": "break", "hits": []}}]
    (corpus / "corpus-state.voiced.jsonl").write_text("".join(json.dumps(x, ensure_ascii=False) + "\n" for x in voiced), encoding="utf-8")
    (corpus / "corpus-state.jsonl").write_text("".join(json.dumps(x) + "\n" for x in calls), encoding="utf-8")
    output = tmp_path / "out"
    build.process([corpus], output)
    chunks = [json.loads(line) for line in (output / "chunks.jsonl").read_text(encoding="utf-8").splitlines()]
    lines = [json.loads(line) for line in (output / "lines.jsonl").read_text(encoding="utf-8").splitlines()]
    assert len(chunks) == 2  # 比較時は ! と ！ を同じ句にまとめる
    assert chunks[0]["count"] == 2
    assert chunks[0]["phases"] == {"break": 1, "round": 1}
    assert lines[0]["values"] == {"red": "ジン", "part": "左の目"}
    assert "途中で切れて外した台詞: 1" in (output / "summary.md").read_text(encoding="utf-8")


if __name__ == "__main__":
    import inspect
    import tempfile
    tests = [value for name, value in sorted(globals().items()) if name.startswith("test_") and inspect.isfunction(value)]
    for test in tests:
        if "tmp_path" in inspect.signature(test).parameters:
            with tempfile.TemporaryDirectory() as temporary:
                test(Path(temporary))
        else:
            test()
    print(f"テスト成功: {len(tests)} 件")
