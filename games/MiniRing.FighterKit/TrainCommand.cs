using System.Text.Json.Nodes;
using MiniRing.Characters;

namespace MiniRing.FighterKit;

/// <summary>
/// <c>train &lt;id&gt; --drill bag|mitts [--steps 8] [--seed 1] [--held-out-seeds 3] [--dry-run]</c>: サンドバッグ・ミットの練習で教育を育てる（予定。docs/FIGHTER_KIT.md §5.5）。
/// <para>
/// このビルドではまだ使えない（終わりの番号 3）。練習の場面と採否（教科書の値を一歩ずつ動かし、使っていない種で比べ直して採る）は
/// 別の枝（<c>claude/boxer-training</c>、games/MiniRing/Training）で作っている。入ったらここにつなぐ（docs/plans/FIGHTER_PACKAGE_DESIGN.md §9 の TODO）。
/// </para>
/// 決めておく出力（つないだ後も変えない）:
/// <list type="bullet">
/// <item>目録の <c>education.style</c>（相手を決めない練習）に、採った値の差分だけを書き足す。体（body）・材料・威力の倍率には触れない（CLAUDE.md §1.8: 教育は入力の側だけ）。</item>
/// <item>目録の <c>record</c> に 1 件足す: <c>{ "kind": "train", "drill", "seed", "steps", "accepted": [{ "key", "from", "to" }], "heldOutSeeds", "before", "after", "kit", "body", "logic" }</c>。日時は書かない（同じ引数なら同じファイル）。</item>
/// <item>書く前に元の目録を <c>card/train-backup.json</c> に写す。<c>--dry-run</c> は書かずに差分だけを出す。</item>
/// <item>組み込みのファイターは練習できない（読むだけの雛形）。<c>new</c> で自分のパッケージにしてから。</item>
/// </list>
/// </summary>
internal static class TrainCommand
{
    public static readonly string[] Drills = ["bag", "mitts"];

    public static int Run(KitArgs args, KitReport report)
    {
        args.Allow(1, "drill", "steps", "seed", "held-out-seeds", "dry-run");
        var id = args.Need(0, "練習させる自分のパッケージの id", "the id of your own package to train");
        var drill = args.Get("drill") ?? throw KitException.Usage($"--drill {string.Join("|", Drills)} を書いてください。", $"Missing --drill {string.Join("|", Drills)}.");
        if (!Drills.Contains(drill))
        {
            throw KitException.Usage($"--drill '{drill}' は知りません（{string.Join("|", Drills)}）。", $"Unknown --drill '{drill}' ({string.Join("|", Drills)}).");
        }

        _ = args.Int("steps", 8, 1, 200);
        _ = args.Int("seed", 1);
        _ = args.Int("held-out-seeds", 3, 1, 50);
        var root = Kit.Root(args);
        if (CharacterRoster.Find(id) is not null)
        {
            throw KitException.Usage($"'{id}' は組み込みのファイターです（読むだけ）。vgv-fighter new <自分の id> --from {id} で写してから練習させてください。",
                $"'{id}' is built in (read-only); copy it with 'vgv-fighter new <your-id> --from {id}' first.");
        }

        if (!Kit.UserIds(root).Contains(id))
        {
            throw KitException.Usage($"自分のパッケージ '{id}' が {root} にありません。", $"Your package '{id}' is not in {root}.");
        }

        report.Result["planned"] = new JsonObject
        {
            ["writes"] = new JsonArray("fighter.json: education.style (accepted deltas only)", "fighter.json: record[] += { kind: train, ... }", "card/train-backup.json"),
            ["drills"] = new JsonArray([.. Drills.Select(d => (JsonNode)d)]),
        };
        throw new KitException(ExitCodes.NotAvailable, "train-unavailable",
            "練習（train）はこのビルドではまだ使えません。サンドバッグ・ミットの練習の場面ができたら使えるようになります。今は education を手で直し、check と bout で確かめてください。",
            "Training is not available in this build yet. Edit 'education' by hand and verify with check and bout.");
    }
}
