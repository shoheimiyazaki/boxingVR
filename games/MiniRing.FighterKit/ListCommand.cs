using System.Text;
using System.Text.Json.Nodes;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.FighterKit;

/// <summary><c>list</c>（雛形・教科書・自分のパッケージ）・<c>schema</c>（目録のスキーマ）・<c>version</c>（版）。どれも読むだけ。</summary>
internal static class ListCommand
{
    public static int Run(KitArgs args, KitReport report)
    {
        args.Allow(0);
        var root = Kit.Root(args);
        report.Result["root"] = root;
        var builtIns = new JsonArray();
        report.Line("組み込みの名簿（読むだけの雛形。new --from に使える）:");
        foreach (var c in CharacterRoster.All)
        {
            builtIns.Add(new KitFighter(c, "builtin", null).Describe());
            report.Line($"  {c.Id,-20} {c.StyleName,-10} {(c.Weapon is { } w ? CharacterFile.WeaponName(w) : "-"),-10} {CharacterFile.WearName(c.Wear),-11} {c.Name}");
        }

        report.Result["builtIn"] = builtIns;
        report.Result["textbooks"] = new JsonArray([.. BotCatalog.Styles.Select(s => (JsonNode)s.Name)]);
        report.Line($"教科書（--textbook）: {string.Join(", ", BotCatalog.Styles.Select(s => s.Name))}");

        string[] samples = Directory.Exists(NewCommand.SamplesRoot) ? [.. FighterPackage.Ids(NewCommand.SamplesRoot)] : [];
        report.Result["samples"] = new JsonArray([.. samples.Select(s => (JsonNode)s)]);
        report.Line($"見本（オリジナルの武器・新しい技。new --from に使える）: {string.Join(", ", samples)}");

        var users = new JsonArray();
        report.Line($"自分のパッケージ（{root}）:");
        foreach (var id in Kit.UserIds(root))
        {
            try
            {
                var fighter = Kit.Find(root, id);
                users.Add(fighter.Describe());
                report.Line($"  {id,-20} {fighter.Character.StyleName,-10} {fighter.Character.PackageHash}");
            }
            catch (KitException e)
            {
                users.Add(new JsonObject { ["id"] = id, ["source"] = "user", ["error"] = e.Message });
                report.Line($"  {id,-20} 読めない: {e.Message}");
            }
        }

        if (users.Count == 0)
        {
            report.Line("  （まだ無い。vgv-fighter new <id> --from <組み込みの id>）");
        }

        report.Result["user"] = users;
        return ExitCodes.Ok;
    }

    public static int Schema(KitArgs args, KitReport report)
    {
        args.Allow(0, "out");
        var text = SchemaValidator.FighterSchemaText;
        if (args.Get("out") is { } requested)
        {
            var path = Kit.OutputPath(requested, "--out");
            File.WriteAllText(path, text, new UTF8Encoding(false));
            report.Result["written"] = path;
            report.Line($"書いた: {path}");
        }
        else
        {
            report.Result["schema"] = JsonNode.Parse(text);
            report.Line(text);
        }

        return ExitCodes.Ok;
    }

    public static int Version(KitArgs args, KitReport report)
    {
        args.Allow(0);
        var versions = Kit.Versions();
        report.Result["versions"] = versions;
        report.Line(string.Join("  ", versions.Select(p => $"{p.Key} {p.Value}")));
        return ExitCodes.Ok;
    }
}
