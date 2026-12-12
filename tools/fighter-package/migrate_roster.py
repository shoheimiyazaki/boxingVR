"""名簿の 1 人 1 ファイル（roster/<id>.json）を、1 人 1 フォルダのパッケージ（roster/<id>/fighter.json）へ移す（段 P0、2026-12-11）。

やること（機械的。中身の値は変えない）:
  - 目録の先頭（"id" の前）に "format": 1 を足す（パッケージの形式の版。FighterPackage.Format）。
  - roster/<id>.json を roster/<id>/fighter.json へ git mv する（履歴を残す）。
  - 足した後の JSON が、元の JSON に format を足しただけと同じ木であることを確かめる（往復の検査）。
ほかの欄・並び・改行・書き方（手書きの 1 行の配列など）はそのまま。もう移したファイルは飛ばす（何度動かしても同じ）。

使い方（リポジトリの根で）: py -3 tools/fighter-package/migrate_roster.py [roster のディレクトリ]
"""

import json
import pathlib
import subprocess
import sys

FORMAT = 1


def migrate(path: pathlib.Path) -> pathlib.Path:
    raw = path.read_bytes()
    text = raw.decode("utf-8-sig")
    newline = "\r\n" if "\r\n" in text else "\n"
    head = "{" + newline + '  "id": '
    if not text.startswith(head):
        raise SystemExit(f"{path}: 先頭が '{{' と \"id\" ではありません。手で直してから動かしてください。")
    migrated = "{" + newline + f'  "format": {FORMAT},' + newline + text[len("{" + newline):]

    before = json.loads(text)
    after = json.loads(migrated)
    if "format" in before:
        raise SystemExit(f"{path}: もう format があります。")
    expected = {"format": FORMAT, **before}
    if after != expected or list(after.keys()) != list(expected.keys()):
        raise SystemExit(f"{path}: 往復の検査に落ちました。")

    target = path.parent / path.stem / "fighter.json"
    target.parent.mkdir(exist_ok=False)
    subprocess.run(["git", "mv", str(path), str(target)], check=True)
    target.write_bytes(migrated.encode("utf-8"))
    return target


def main() -> None:
    roster = pathlib.Path(sys.argv[1] if len(sys.argv) > 1 else "games/MiniRing/Characters/roster")
    files = sorted(roster.glob("*.json"))
    for path in files:
        print(f"{path} -> {migrate(path)}")
    print(f"{len(files)} 人を移しました。")


if __name__ == "__main__":
    main()
