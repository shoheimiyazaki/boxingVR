using System.Reflection;
using System.Text.Json.Nodes;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Materials;

namespace MiniRing.FighterKit;

/// <summary>
/// ファイターキット <c>vgv-fighter</c>（docs/FIGHTER_KIT.md）: AI エージェントがファイターのパッケージを作り・確かめ・戦わせ・調べ・共有するための道具。
/// リリースのゲームの横に置いて、リポジトリも .NET SDK も無しで動く。ゲームの本体（games/MiniRing）だけを使い、試合は変えない（読むだけ）。
/// <list type="bullet">
/// <item>プレイヤーのパッケージはユーザーのフォルダ（<see cref="DefaultRoot"/>、<c>--root</c>・環境変数 <c>VGV_FIGHTER_ROOT</c> で変える）。組み込みの名簿は読むだけの雛形。インストールのフォルダには書かない。</item>
/// <item>どのコマンドも <c>--json</c> で決まった形の答え（<see cref="OutputSchema"/>）、終わりの番号（<see cref="ExitCodes"/>）、対話なし、同じ種なら同じ結果。</item>
/// </list>
/// </summary>
internal static class Kit
{
    /// <summary><c>--json</c> の答えの形の版（欄を消す・意味を変えるときに上げる。足すだけなら上げない）。</summary>
    public const string OutputSchema = "vgv-fighter-kit/1";

    /// <summary>ユーザーのフォルダを変える環境変数。</summary>
    public const string RootVariable = UserFighters.RootVariable;

    /// <summary>作ったパッケージの名簿の並び（組み込みの名簿の後ろ）。</summary>
    public const int UserOrder = 1000;

    /// <summary>既定のユーザーのフォルダ（<c>%LOCALAPPDATA%\MiniRing\fighters</c>。キャラメイク・キャンペーンと同じ <c>MiniRing</c> の下）。</summary>
    public static string DefaultRoot => UserFighters.DefaultRoot; // ゲームが読むのと同じ場所

    public static string KitVersion => typeof(Kit).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

    /// <summary>答えに付ける版（パッケージの形式・体・材料・判断・記録）。どの版で確かめたかを残すため。</summary>
    public static JsonObject Versions() => new()
    {
        ["kit"] = KitVersion,
        ["packageFormat"] = FighterPackage.Format,
        ["body"] = Fighter.BodyVersion,
        ["material"] = MaterialTable.Version,
        ["logic"] = BoxerBot.LogicVersion,
        ["replay"] = Replay.ReplayFile.Version,
    };

    public static int Run(IReadOnlyList<string> args, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        var command = args.Count > 0 ? args[0] : "help";
        var report = new KitReport(command);
        var json = args.Contains("--json");
        int code;
        try
        {
            var parsed = KitArgs.Parse([.. args.Skip(1)]);
            json = parsed.Json;
            code = command switch
            {
                "new" => NewCommand.Run(parsed, report),
                "check" => CheckCommand.Run(parsed, report),
                "bout" => BoutCommand.Run(parsed, report),
                "debug" => DebugCommand.Run(parsed, report),
                "train" => TrainCommand.Run(parsed, report),
                "fit-profile" => FitProfileCommand.Run(parsed, report),
                "replay" => ReplayCommand.Run(parsed, report),
                "pack" => PackCommand.Pack(parsed, report),
                "import" => PackCommand.Import(parsed, report),
                "moves" => MovesCommand.Run(parsed, report),
                "list" => ListCommand.Run(parsed, report),
                "schema" => ListCommand.Schema(parsed, report),
                "version" => ListCommand.Version(parsed, report),
                "help" or "--help" or "-h" => Help(report),
                _ => throw KitException.Usage($"知らないコマンド '{command}' です。", $"Unknown command '{command}'."),
            };
        }
        catch (KitException e)
        {
            report.Error(e.Code, e.Message, e.MessageEn, e.File, e.Field);
            code = e.ExitCode;
            if (code == ExitCodes.Usage && !json)
            {
                report.Line(Usage);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // 書けない・読めない（フォルダが無い・使用中・権限）: 答えの形と終わりの番号は守る
            report.Error("io", $"ファイルの読み書きに失敗しました: {e.Message}", $"File access failed: {e.Message}");
            code = ExitCodes.CheckFailed;
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or InvalidDataException or FormatException or InvalidOperationException or ArgumentException)
        {
            // 読めない中身（壊れた JSON・zip、型の違う値）: 不合格として返す
            report.Error("invalid", $"中身が読めません: {e.Message}", $"Invalid content: {e.Message}");
            code = ExitCodes.CheckFailed;
        }

        report.Write(output, json, code);
        return code;
    }

    /// <summary>ユーザーのフォルダ（<c>--root</c> ＞ <see cref="RootVariable"/> ＞ <see cref="DefaultRoot"/>）。インストールのフォルダの中は断る。</summary>
    public static string Root(KitArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var chosen = args.Get("root") ?? (Environment.GetEnvironmentVariable(RootVariable) is { Length: > 0 } fromEnv ? fromEnv : DefaultRoot);
        var root = Path.GetFullPath(chosen);
        var install = Path.GetFullPath(AppContext.BaseDirectory);
        if (IsInside(root, install))
        {
            throw KitException.Usage($"ユーザーのフォルダ {root} がインストールのフォルダ {install} の中です。別の場所を --root で指定してください（インストールのフォルダには書きません）。",
                $"The user folder {root} is inside the install folder {install}; pass another --root (the kit never writes into the install folder).");
        }

        return root;
    }

    /// <summary>
    /// 書き出すファイルのパス（<c>--out</c> など）: 絶対パスにし、インストールのフォルダの中と、<paramref name="notInside"/>（パッケージのフォルダ。中に置くと
    /// 知らないファイルで読めなくなる）の中を断り、親のフォルダを作る。
    /// </summary>
    public static string OutputPath(string path, string option, string? notInside = null)
    {
        var full = Path.GetFullPath(path);
        if (IsInside(full, AppContext.BaseDirectory))
        {
            throw KitException.Usage($"{option} {full} はインストールのフォルダの中です。別の場所にしてください。", $"{option} {full} is inside the install folder; choose another place.");
        }

        if (notInside is not null && IsInside(full, notInside))
        {
            throw KitException.Usage($"{option} {full} はパッケージのフォルダ {notInside} の中です（中に置くと読めなくなる）。別の場所にしてください。",
                $"{option} {full} is inside the package folder {notInside} (it would stop loading); choose another place.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        return full;
    }

    /// <summary>
    /// 確かめ終えた一時のフォルダ <paramref name="staged"/> を <c>root/&lt;id&gt;</c> に置く。既にあるなら、<paramref name="force"/> で、しかも
    /// それがパッケージ（fighter.json がある）のときだけ入れ替える。入れ替えは「古い物を脇へ → 新しい物を置く → 古い物を消す」で、途中で失敗したら古い物を戻す。
    /// </summary>
    public static void Place(string staged, string root, string id, bool force)
    {
        var target = Path.Combine(root, id);
        if (IsInside(AppContext.BaseDirectory, target))
        {
            throw KitException.Usage($"{target} はインストールのフォルダを含みます。別の id か --root にしてください。",
                $"{target} contains the install folder; choose another id or --root.");
        }

        if (!Directory.Exists(target) && !File.Exists(target))
        {
            Directory.Move(staged, target);
            return;
        }

        if (!force)
        {
            throw KitException.Usage($"{target} は既にあります。上書きするなら --force。", $"{target} already exists; pass --force to replace it.");
        }

        if (!File.Exists(FighterPackage.ManifestPath(root, id)))
        {
            throw KitException.Usage($"{target} はパッケージ（{FighterPackage.ManifestName} のあるフォルダ）ではないので、--force でも消しません。",
                $"{target} is not a fighter package (no {FighterPackage.ManifestName}); --force does not replace it.");
        }

        var backup = Path.Combine(root, ".old-" + id);
        if (Directory.Exists(backup))
        {
            Directory.Delete(backup, recursive: true);
        }

        Directory.Move(target, backup);
        try
        {
            Directory.Move(staged, target);
        }
        catch
        {
            Directory.Move(backup, target);
            throw;
        }

        Directory.Delete(backup, recursive: true);
    }

    /// <summary>ユーザーのフォルダにあるパッケージの id。</summary>
    public static IReadOnlyList<string> UserIds(string root) => Directory.Exists(root) ? FighterPackage.Ids(root) : [];

    /// <summary>
    /// <c>&lt;id|パス&gt;</c> を読む: パス（フォルダ・fighter.json・&lt;id&gt;.json）があればそれ、無ければユーザーのフォルダの id、無ければ組み込みの名簿の id。
    /// 読めなければ終わりの番号 1（不合格）、見つからなければ 2（使い方の誤り）。
    /// </summary>
    public static KitFighter Find(string root, string target)
    {
        ArgumentException.ThrowIfNullOrEmpty(target);
        var userIds = UserIds(root);
        if (Directory.Exists(target) || File.Exists(target))
        {
            var full = Path.GetFullPath(target);
            var directory = Directory.Exists(full) ? full : Path.GetFileName(full) == FighterPackage.ManifestName ? Path.GetDirectoryName(full) : null;
            var id = Path.GetFileNameWithoutExtension(Path.TrimEndingDirectorySeparator(directory ?? full));
            // 組み込みと同じ id のフォルダ（リポジトリの名簿をビルドし直す前に確かめる）は、試合に出さない確かめだけの読み方（ReadForCheck）。
            return Load(full, directory, CharacterRoster.Find(id) is not null ? "builtin-folder" : "path",
                () => CharacterRoster.Find(id) is not null ? CharacterRoster.ReadForCheck(full) : CharacterRoster.LoadFile(full, [.. userIds.Where(u => u != id)]));
        }

        if (!FighterPackage.IsValidId(target))
        {
            throw KitException.Usage($"'{target}' はパスでも id（小文字・数字・-・_）でもありません。", $"'{target}' is neither an existing path nor a fighter id.");
        }

        if (userIds.Contains(target))
        {
            var directory = FighterPackage.DirectoryOf(root, target);
            return Load(directory, directory, "user", () => CharacterRoster.LoadFile(directory, [.. userIds.Where(u => u != target)]));
        }

        if (CharacterRoster.Find(target) is { } builtIn)
        {
            return new KitFighter(builtIn, "builtin", null);
        }

        throw KitException.Usage($"ファイター '{target}' はユーザーのフォルダ {root} にも組み込みの名簿にもいません（vgv-fighter list）。",
            $"Fighter '{target}' is neither in the user folder {root} nor built in (see: vgv-fighter list).");
    }

    private static KitFighter Load(string path, string? directory, string source, Func<FighterCharacter> load)
    {
        try
        {
            return new KitFighter(load(), source, directory);
        }
        catch (Exception e) when (e is InvalidDataException or IOException or ArgumentException or UnauthorizedAccessException or InvalidOperationException)
        {
            throw new KitException(ExitCodes.CheckFailed, "load", e.Message, $"The package does not load (game loader, Japanese): {e.Message}", path, LoadErrorField(e.Message));
        }
    }

    /// <summary>読み込みの誤りの文から、欄の場所の見込み（<c>body.build</c> の形）。見つからなければ null（文はそのまま渡す）。</summary>
    internal static string? LoadErrorField(string message)
    {
        if (message.Contains("profile の身長・体重", StringComparison.Ordinal))
        {
            return "profile.heightCm"; // 体（body.build）から決まる値と合わない。fit-profile で直せる
        }

        var match = System.Text.RegularExpressions.Regex.Match(message,
            @"\b(?:format|id|order|name|reading|hudName|origin|country|tagline|org|profile|look|face|body|textbook|education|record|mind|extends)(?:\.[A-Za-z]+)*\b",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        return match.Success ? match.Value : null;
    }

    public static bool IsInside(string path, string folder)
    {
        var p = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)) + Path.DirectorySeparatorChar;
        var f = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;
        return p.StartsWith(f, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    private static int Help(KitReport report)
    {
        report.Line(Usage);
        report.Result["usage"] = Usage;
        return ExitCodes.Ok;
    }

    public const string Usage = """
        vgv-fighter <コマンド> [引数] [--json] [--root <ユーザーのフォルダ>]
          new <id> --from <組み込み|自分の id|見本の id> [--textbook <名前>] [--name <表示名>] [--force]   パッケージを作る
          fit-profile <id>                                                                         profile の身長・体重を体から決まる値に直す
          check <id|パス> [--vs <id>] [--seconds 8] [--seed 1] [--stand-seconds 4] [--quick]       確かめる（スキーマ・読み込み・立つ・技・自傷・決定性・試合）
          bout --red <id|パス> --blue <id|パス> [--seconds 30] [--seed 1] [--out result.json] [--replay x.mrrep]   試合を回す（描かない）
          replay <x.mrrep>                                                                        記録を再生し、ビット単位で同じかを確かめる
          debug bottrace|hitlog --red <id> --blue <id> [--who red|blue] [--seed] [--seconds] [--from] [--to] [--out <接頭辞>]
          debug tools                                                                             使える調べ道具と開発専用の道具
          train <id> --drill bag|mitts [--steps] [--evals] [--heldout] [--seconds] [--seed] [--dry-run]   袋・ミットで教育を育てる（education.style と record に書く）
          pack <id> [--out <zip>]  /  import <zip> [--force]                                      共有の zip
          moves <フォルダ>                                                                         組み込みの技を技のファイルに書き出す（新しい技の雛形）
          list  /  schema [--out <file>]  /  version
        終わりの番号: 0 成功・1 不合格・2 使い方の誤り・3 このビルドでは使えない。説明: docs/FIGHTER_KIT.md（リリースでは AGENTS.md）
        """;
}

/// <summary>読んだファイター: 中身・出どころ（builtin・user・path・builtin-folder）・パッケージのフォルダ（組み込みは null）。</summary>
internal sealed record KitFighter(FighterCharacter Character, string Source, string? Directory)
{
    public JsonObject Describe() => new()
    {
        ["id"] = Character.Id,
        ["name"] = Character.Name,
        ["source"] = Source,
        ["directory"] = Directory,
        ["hash"] = Character.PackageHash,
        ["textbook"] = Character.StyleName,
        ["controller"] = FighterPackage.ControllerName(Character.Controller),
        ["weapon"] = Character.Weapon is { } w ? CharacterFile.WeaponName(w) : null,
        ["wear"] = CharacterFile.WearName(Character.Wear),
    };
}
