using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MiniRing.FighterKit;

/// <summary>終わりの番号（AI エージェントが分岐に使う。docs/FIGHTER_KIT.md §4）。</summary>
internal static class ExitCodes
{
    /// <summary>成功。</summary>
    public const int Ok = 0;

    /// <summary>確かめた結果が不合格（スキーマ・読み込み・ドリル・決定性・取り込みの検証）。</summary>
    public const int CheckFailed = 1;

    /// <summary>使い方の誤り（引数・知らない id・組み込みと重なる id・既にある）。</summary>
    public const int Usage = 2;

    /// <summary>このビルドではまだ使えない（train・動画・絵）。</summary>
    public const int NotAvailable = 3;
}

/// <summary>コマンドを止める誤り。<see cref="ExitCode"/> で終わり、JSON の <c>errors</c> に 1 行入る。</summary>
internal sealed class KitException(int exitCode, string code, string message, string messageEn, string? file = null, string? field = null)
    : Exception(message)
{
    public int ExitCode { get; } = exitCode;

    public string Code { get; } = code;

    public string MessageEn { get; } = messageEn;

    public string? File { get; } = file;

    public string? Field { get; } = field;

    public static KitException Usage(string message, string messageEn) => new(ExitCodes.Usage, "usage", message, messageEn);
}

/// <summary>
/// 1 回のコマンドの答え。<c>--json</c> なら封筒（<see cref="Kit.OutputSchema"/>・command・ok・exitCode・versions・result・warnings・errors）を 1 つ書く。
/// そうでなければ人が読む行を書く。どちらも同じ中身から作る。
/// </summary>
internal sealed class KitReport(string command)
{
    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly List<string> _lines = [];
    private readonly JsonArray _errors = [];
    private readonly JsonArray _warnings = [];

    public string Command { get; } = command;

    public JsonObject Result { get; } = [];

    /// <summary>人が読む 1 行（<c>--json</c> では出さない）。</summary>
    public void Line(string text) => _lines.Add(text);

    public void Warning(string code, string message, string messageEn)
    {
        _warnings.Add(new JsonObject { ["code"] = code, ["message"] = message, ["messageEn"] = messageEn });
        _lines.Add($"  注意 [{code}] {message}");
    }

    public void Error(string code, string message, string messageEn, string? file = null, string? field = null)
    {
        var error = new JsonObject { ["code"] = code, ["message"] = message, ["messageEn"] = messageEn };
        if (file is not null)
        {
            error["file"] = file;
        }

        if (field is not null)
        {
            error["field"] = field;
        }

        _errors.Add(error);
        _lines.Add($"  NG [{code}] {(field is null ? "" : field + ": ")}{message}{(file is null ? "" : $"（{file}）")}");
    }

    public int ErrorCount => _errors.Count;

    public void Write(TextWriter output, bool json, int exitCode)
    {
        if (json)
        {
            var envelope = new JsonObject
            {
                ["schema"] = Kit.OutputSchema,
                ["command"] = Command,
                ["ok"] = exitCode == ExitCodes.Ok,
                ["exitCode"] = exitCode,
                ["versions"] = Kit.Versions(),
                ["result"] = Result.DeepClone(),
                ["warnings"] = _warnings.DeepClone(),
                ["errors"] = _errors.DeepClone(),
            };
            output.WriteLine(envelope.ToJsonString(Pretty));
            return;
        }

        foreach (var line in _lines)
        {
            output.WriteLine(line);
        }

        output.WriteLine(exitCode switch
        {
            ExitCodes.Ok => "OK",
            ExitCodes.CheckFailed => "NG（終わりの番号 1: 確かめた結果が不合格）",
            ExitCodes.Usage => "使い方の誤り（終わりの番号 2）。vgv-fighter help",
            _ => "このビルドではまだ使えません（終わりの番号 3）",
        });
    }

    public static string ToJson(JsonNode node) => node.ToJsonString(Pretty);
}

/// <summary>引数: 位置の引数と <c>--名前 値</c>・<c>--旗</c>。コマンドごとに、知っている名前だけを受け付ける。</summary>
internal sealed class KitArgs
{
    /// <summary>値を取らない旗。</summary>
    private static readonly HashSet<string> Flags = ["json", "force", "quick", "help", "dry-run"];

    private readonly Dictionary<string, string> _options = new(StringComparer.Ordinal);

    public List<string> Positional { get; } = [];

    public bool Json => Has("json");

    public static KitArgs Parse(IReadOnlyList<string> args)
    {
        var parsed = new KitArgs();
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (!arg.StartsWith("--", StringComparison.Ordinal))
            {
                parsed.Positional.Add(arg);
                continue;
            }

            var name = arg[2..];
            if (name.Length == 0)
            {
                throw KitException.Usage("空の引数名（--）があります。", "Empty option name (--).");
            }

            if (parsed._options.ContainsKey(name))
            {
                throw KitException.Usage($"--{name} が 2 回あります。", $"--{name} is given twice.");
            }

            if (Flags.Contains(name))
            {
                parsed._options[name] = "true";
                continue;
            }

            if (i + 1 >= args.Count)
            {
                throw KitException.Usage($"--{name} に値がありません。", $"--{name} needs a value.");
            }

            parsed._options[name] = args[++i];
        }

        return parsed;
    }

    /// <summary>このコマンドが知らない引数があれば使い方の誤り。</summary>
    public void Allow(int positional, params string[] names)
    {
        var known = names.Concat(["json", "root", "help"]).ToHashSet(StringComparer.Ordinal);
        foreach (var name in _options.Keys.Where(n => !known.Contains(n)))
        {
            throw KitException.Usage($"--{name} はこのコマンドでは使えません（使える: {string.Join(" ", known.Order(StringComparer.Ordinal).Select(n => "--" + n))}）。",
                $"--{name} is not an option of this command.");
        }

        if (Positional.Count > positional)
        {
            throw KitException.Usage($"余分な引数 '{Positional[positional]}' があります。", $"Unexpected argument '{Positional[positional]}'.");
        }
    }

    public bool Has(string name) => _options.ContainsKey(name);

    public string? Get(string name) => _options.GetValueOrDefault(name);

    public string Need(int index, string what, string whatEn)
        => index < Positional.Count ? Positional[index] : throw KitException.Usage($"{what} を書いてください。", $"Missing {whatEn}.");

    public float Float(string name, float fallback, float min, float max)
    {
        if (Get(name) is not { } text)
        {
            return fallback;
        }

        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && float.IsFinite(v) && v >= min && v <= max
            ? v
            : throw KitException.Usage(string.Create(CultureInfo.InvariantCulture, $"--{name} は {min}〜{max} の数にしてください（{text}）。"),
                string.Create(CultureInfo.InvariantCulture, $"--{name} must be a number in {min}..{max} ({text})."));
    }

    public int Int(string name, int fallback, int min = int.MinValue, int max = int.MaxValue)
    {
        if (Get(name) is not { } text)
        {
            return fallback;
        }

        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && v >= min && v <= max
            ? v
            : throw KitException.Usage($"--{name} は整数にしてください（{text}）。", $"--{name} must be an integer ({text}).");
    }
}
