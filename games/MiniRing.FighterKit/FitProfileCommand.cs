using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using MiniRing.Characters;

namespace MiniRing.FighterKit;

/// <summary>
/// <c>fit-profile &lt;id&gt;</c>: 紹介（profile）の身長・体重を、見えている体（<c>body.build</c>）から決まる値に書き直す（CLAUDE.md §1.7: 見た目と強さを体から出す。
/// 紹介の数字が体と違うと読み込みが断る）。体格を直した後に使う。ほかの欄は変えない。
/// </summary>
internal static class FitProfileCommand
{
    public static int Run(KitArgs args, KitReport report)
    {
        args.Allow(1);
        var id = args.Need(0, "自分のパッケージの id", "the id of your package");
        var root = Kit.Root(args);
        if (!Kit.UserIds(root).Contains(id))
        {
            throw KitException.Usage($"自分のパッケージ '{id}' が {root} にありません（組み込みは直せません）。", $"Your package '{id}' is not in {root} (built-ins are read-only).");
        }

        var path = FighterPackage.ManifestPath(root, id);
        // 読み込みと同じく注釈・末尾のカンマを許す（書き戻すと注釈は消える）
        JsonObject manifest;
        try
        {
            manifest = JsonNode.Parse(FighterPackage.DecodeText(File.ReadAllBytes(path)), documentOptions: new System.Text.Json.JsonDocumentOptions
            {
                CommentHandling = System.Text.Json.JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
            }) as JsonObject ?? throw new KitException(ExitCodes.CheckFailed, "schema", "目録がオブジェクトではありません。", "The manifest is not a JSON object.", path);
        }
        catch (System.Text.Json.JsonException e)
        {
            throw new KitException(ExitCodes.CheckFailed, "schema", $"目録の JSON が読めません: {e.Message}", $"The manifest is not valid JSON: {e.Message}", path);
        }

        var build = Build(manifest, path);
        if (manifest["profile"] is not JsonObject profile)
        {
            report.Line("profile が無いので直す物はありません。");
            return ExitCodes.Ok;
        }

        var (height, weight) = (CharacterProfile.HeightOf(build), CharacterProfile.WeightOf(build));
        var before = (profile["heightCm"]?.ToJsonString() ?? "-", profile["weightKg"]?.ToJsonString() ?? "-");
        profile["heightCm"] = height;
        profile["weightKg"] = weight;
        File.WriteAllText(path, KitReport.ToJson(manifest) + "\n", new UTF8Encoding(false));
        report.Result["heightCm"] = height;
        report.Result["weightKg"] = weight;
        report.Line(string.Create(CultureInfo.InvariantCulture, $"profile の身長・体重: {before.Item1} cm・{before.Item2} kg → {height} cm・{weight} kg（{path}）"));
        return ExitCodes.Ok;
    }

    /// <summary>
    /// 体格（<c>body.build</c>）の編集の後、同じ編集で紹介の身長・体重が指定されていなければ、体から決まる値へ合わせる（エージェントの編集 1 回で通るように）。
    /// 合わせたら true。紹介が無ければ何もしない。
    /// </summary>
    internal static bool FitInPlace(JsonObject manifest, string path)
    {
        if (manifest["profile"] is not JsonObject profile) { return false; }
        var build = Build(manifest, path);
        profile["heightCm"] = CharacterProfile.HeightOf(build);
        profile["weightKg"] = CharacterProfile.WeightOf(build);
        return true;
    }

    private static BodyBuild Build(JsonObject manifest, string path)
    {
        var b = (manifest["body"] as JsonObject)?["build"] as JsonObject
            ?? throw new KitException(ExitCodes.CheckFailed, "schema", "body.build がありません。", "body.build is missing.", path, "body.build");
        float Ratio(string name) => b[name] is { } v ? v.GetValue<float>() : 1f;
        try
        {
            return new BodyBuild(Ratio("height"), Ratio("arms"), Ratio("legs"), Ratio("muscle"), b["fourLegged"]?.GetValue<bool>() ?? false, b["extraLegPairs"]?.GetValue<int>() ?? 0)
            {
                Form = MiniRing.Body.Morphology.Read(b["form"] as JsonObject),
            }.Validate();
        }
        catch (Exception e) when (e is ArgumentOutOfRangeException or InvalidOperationException or FormatException or System.Text.Json.JsonException)
        {
            throw new KitException(ExitCodes.CheckFailed, "schema", $"body.build が読めません: {e.Message}", $"body.build is invalid: {e.Message}", path, "body.build");
        }
    }
}
