using System.Text;
using System.Text.Json.Nodes;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.FighterKit;

/// <summary>
/// <c>new &lt;id&gt; --from &lt;組み込み|自分の id&gt; [--textbook &lt;名前&gt;] [--name &lt;表示名&gt;] [--force]</c>: ユーザーのフォルダにパッケージを作る。
/// 雛形の目録を写し、id・並び・名前を新しくし、育ちの記録を空にし、言語ごとの上書き（locales: 雛形の名前が残る）を外す。
/// <c>--textbook</c> なら教科書を替えて教育を空にする（前の教科書への差分は意味を失う）。体と顔は雛形のまま（直すのはエージェント）。
/// 書いた物は同じ読み込みで確かめ、読めなければ何も残さない。
/// </summary>
internal static class NewCommand
{
    public static int Run(KitArgs args, KitReport report)
    {
        args.Allow(1, "from", "textbook", "name", "force");
        var id = args.Need(0, "新しい id", "the new fighter id");
        var from = args.Get("from") ?? throw KitException.Usage("--from <組み込み|自分の id> で雛形を選んでください（vgv-fighter list）。", "Choose a template with --from <built-in or own id> (see: vgv-fighter list).");
        var root = Kit.Root(args);
        if (!FighterPackage.IsValidId(id))
        {
            throw KitException.Usage($"id '{id}' は 1〜64 文字の小文字・数字・-・_ にしてください。", $"Id '{id}' must be 1-64 chars of a-z, 0-9, '-', '_'.");
        }

        if (CharacterRoster.Find(id) is not null)
        {
            throw KitException.Usage($"id '{id}' は組み込みの名簿にいます。別の id にしてください。", $"Id '{id}' is a built-in fighter; choose another id.");
        }

        var target = FighterPackage.DirectoryOf(root, id);
        if (Directory.Exists(target) && !args.Has("force"))
        {
            throw KitException.Usage($"{target} は既にあります（上書きは --force）。", $"{target} already exists (use --force to overwrite).");
        }

        var (template, source) = Template(root, from);
        var manifest = Scaffold(template, id, args.Get("name"), args.Get("textbook"));
        var text = KitReport.ToJson(manifest) + "\n";

        // 一時のフォルダに書いて読めるかを確かめてから置く（読めない物を残さない）
        var staging = Path.Combine(root, $".new-{id}");
        if (Directory.Exists(staging))
        {
            Directory.Delete(staging, recursive: true);
        }

        var stagedPackage = Path.Combine(staging, id);
        Directory.CreateDirectory(stagedPackage);
        try
        {
            File.WriteAllText(Path.Combine(stagedPackage, FighterPackage.ManifestName), text, new UTF8Encoding(false));
            CopyParts(source, stagedPackage, manifest.ContainsKey("mind"));
            FighterCharacter loaded;
            try
            {
                loaded = CharacterRoster.LoadFile(stagedPackage, [.. Kit.UserIds(root).Where(u => u != id)]);
            }
            catch (Exception e) when (e is InvalidDataException or ArgumentException or IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                throw new KitException(ExitCodes.CheckFailed, "load", $"作った目録が読めません: {e.Message}", "The scaffolded manifest does not load (see message).");
            }

            Kit.Place(stagedPackage, root, id, args.Has("force"));
            report.Result["fighter"] = new KitFighter(loaded, "user", target).Describe();
            report.Result["template"] = from;
            report.Result["manifest"] = Path.Combine(target, FighterPackage.ManifestName);
            report.Line($"作った: {Path.Combine(target, FighterPackage.ManifestName)}（雛形 {from}、教科書 {loaded.StyleName}、ハッシュ {loaded.PackageHash}）");
            report.Line("次: 名前・profile（紹介）・look・body を直し、vgv-fighter check " + id);
            return ExitCodes.Ok;
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }
        }
    }

    /// <summary>見本のパッケージのフォルダ（実行ファイルの横の samples/。オリジナルの武器・技の見本）。</summary>
    internal static string SamplesRoot => Path.Combine(AppContext.BaseDirectory, "samples");

    /// <summary>雛形の目録の文字と、その元のフォルダ（組み込みは null）: ユーザーのフォルダの id が先、次に組み込みの名簿、次に見本。</summary>
    private static (string Json, string? Directory) Template(string root, string from)
    {
        if (Kit.UserIds(root).Contains(from))
        {
            return (File.ReadAllText(FighterPackage.ManifestPath(root, from)), FighterPackage.DirectoryOf(root, from));
        }

        if (CharacterRoster.Find(from) is not null)
        {
            return (CharacterRoster.BuiltInManifest(from), null);
        }

        if (Directory.Exists(SamplesRoot) && FighterPackage.Ids(SamplesRoot).Contains(from))
        {
            return (File.ReadAllText(FighterPackage.ManifestPath(SamplesRoot, from)), FighterPackage.DirectoryOf(SamplesRoot, from));
        }

        throw KitException.Usage($"雛形 '{from}' はユーザーのフォルダにも組み込みの名簿にも見本にもいません（vgv-fighter list）。", $"Template '{from}' not found (see: vgv-fighter list).");
    }

    /// <summary>雛形の武器・技・脳のファイルも写す（目録だけ写すと、body.weapon が custom の雛形・新しい技の重みを書いた教育が読めない）。</summary>
    private static void CopyParts(string? source, string target, bool mind)
    {
        string[] folders = mind ? [FighterPackage.WeaponFolder, "moves", "mind"] : [FighterPackage.WeaponFolder, "moves"];
        foreach (var folder in folders)
        {
            if (source is null || !Directory.Exists(Path.Combine(source, folder)))
            {
                continue;
            }

            Directory.CreateDirectory(Path.Combine(target, folder));
            foreach (var file in Directory.GetFiles(Path.Combine(source, folder)))
            {
                File.Copy(file, Path.Combine(target, folder, Path.GetFileName(file)));
            }
        }
    }

    /// <summary>雛形の目録から新しい目録を作る（元は変えない）。</summary>
    internal static JsonObject Scaffold(string templateJson, string id, string? name, string? textbook)
    {
        var source = JsonNode.Parse(templateJson, documentOptions: new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip }) as JsonObject
            ?? throw new KitException(ExitCodes.CheckFailed, "template", "雛形の目録がオブジェクトではありません。", "The template manifest is not a JSON object.");
        var display = string.IsNullOrWhiteSpace(name) ? id : name.Trim();
        var result = new JsonObject { ["format"] = FighterPackage.OldestFormat, ["id"] = id, ["order"] = Kit.UserOrder };
        foreach (var (key, value) in source)
        {
            if (key is "format" or "id" or "order" or "locales")
            {
                continue;
            }

            result[key] = key switch
            {
                "name" or "reading" or "hudName" => display,
                "record" => new JsonArray(),
                _ => value?.DeepClone(),
            };
        }

        if (textbook is not null)
        {
            if (!BotCatalog.Styles.Any(s => s.Name == textbook))
            {
                throw KitException.Usage($"教科書 '{textbook}' はありません（{string.Join(", ", BotCatalog.Styles.Select(s => s.Name))}）。", $"Unknown textbook '{textbook}'.");
            }

            result["textbook"] = textbook;
            result["education"] = new JsonObject { ["style"] = new JsonObject(), ["vs"] = new JsonObject(), ["weaponBot"] = null };
            result.Remove("mind"); // 入力元は新しい教科書から自動で決める
        }

        return result;
    }
}
