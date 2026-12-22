"""収集の札を作る（docs/plans/OFFLINE_COMMENTARY_PLAN.md §3.2）。

    py -3 tools/commentary/corpus/make_card.py --name corpus-200 --wvc 100 --vfc 60 --ivf 40 --seed0 201

名簿（games/MiniRing/Characters/roster/<id>/fighter.json）から組を種付きの乱数で選ぶ（同じ引数なら同じ札）。
IVF は同じ階級どうし（games/MiniRing.Arena/Orgs/ivf.json の limitKg）。盛り上がった試合を選ばない（状態の偏りを避ける）。
"""
import argparse
import json
import random
from pathlib import Path

REPO = Path(__file__).resolve().parents[3]


def roster():
    out = {}
    for f in sorted((REPO / "games/MiniRing/Characters/roster").glob("*/fighter.json")):
        d = json.loads(f.read_text(encoding="utf-8"))
        out[f.parent.name] = {"kg": d.get("profile", {}).get("weightKg"), "weapon": d.get("body", {}).get("weapon"), "wear": d.get("body", {}).get("wear"), "textbook": d.get("textbook")}
    return out


def ivf_class(kg, limits):
    for i, lim in enumerate(limits):
        if lim is None or kg <= lim:
            return i
    return len(limits)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--name", required=True)
    ap.add_argument("--wvc", type=int, default=100)
    ap.add_argument("--vfc", type=int, default=60)
    ap.add_argument("--ivf", type=int, default=40)
    ap.add_argument("--seed0", type=int, default=201)
    a = ap.parse_args()

    fighters = roster()
    missing = [k for k, v in fighters.items() if v["kg"] is None or v["textbook"] is None]
    if missing:
        raise SystemExit(f"体重の無いファイター: {missing}")
    # 団体のファイルは // の注釈つきの JSON。行の注釈だけ外して読む（文字列の中に // は無い）。
    text = (REPO / "games/MiniRing.Arena/Orgs/ivf.json").read_text(encoding="utf-8")
    org = json.loads("\n".join(line.split("//")[0] if line.lstrip().startswith("//") else line for line in text.splitlines()))
    limits = [d["limitKg"] for d in org["divisions"]]
    rng = random.Random(a.seed0)
    ids = list(fighters)
    # 出場の条件は団体のファイルから（武器を持てるか・出られる教科書）。決め打ちしない。
    entry = org["entry"]
    # 団体が装備を着けさせるなら、手が鎌の選手（体の一部で外せない）は出られない。arena の OrgStandings.Ineligible と同じ決まり。
    eligible = [k for k in ids if (entry.get("weapons", True) or fighters[k]["weapon"] is None)
                and not (entry.get("gear") and fighters[k]["wear"] == "sickle-claw" and entry["gear"] != "sickle-claw")
                and fighters[k]["textbook"] in entry.get("textbooks", [fighters[k]["textbook"]])]
    by_class = {}
    for k in eligible:
        by_class.setdefault(ivf_class(fighters[k]["kg"], limits), []).append(k)
    ivf_classes = [c for c, v in by_class.items() if len(v) >= 2]
    ivf_pairs = [(x, y) for v in by_class.values() for i, x in enumerate(v) for y in v[i + 1:]]

    bouts = []
    plan = ["wvc"] * a.wvc + ["vfc"] * a.vfc + ["ivf"] * a.ivf
    rng.shuffle(plan)
    for i, o in enumerate(plan):
        # IVF は同じ階級の組の全部から等しく選ぶ（階級を先に選ぶと、人の少ない階級の同じ組ばかりになる）。
        red, blue = rng.choice(ivf_pairs) if o == "ivf" else rng.sample(ids, 2)
        if rng.random() < 0.5:
            red, blue = blue, red
        b = {"red": red, "blue": blue, "org": o, "seed": a.seed0 + i}
        if o == "vfc":
            b["break"] = 25
        bouts.append(b)

    card = {
        "out": f"media_tmp/commentary-corpus/{a.name}", "rounds": 3, "break": 20,
        "note": f"オフラインの実況の学習のデータ（make_card.py --wvc {a.wvc} --vfc {a.vfc} --ivf {a.ivf} --seed0 {a.seed0}）。",
        "bouts": bouts,
    }
    path = REPO / f"tools/commentary/corpus/cards/{a.name}.json"
    path.write_text(json.dumps(card, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
    print(f"{path.relative_to(REPO)}: {len(bouts)} 試合、ファイター {len(ids)} 人（IVF に出られる {len(eligible)} 人、組 {len(ivf_pairs)}）")


if __name__ == "__main__":
    main()
