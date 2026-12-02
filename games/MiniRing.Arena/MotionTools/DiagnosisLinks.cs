using System.Globalization;

namespace MiniRing.Arena.MotionTools;

/// <summary>
/// 体の動きを調べる道具どうしをつなぐ（docs/BALANCE_LEDGER.md §7、.claude/skills/diagnose-body）: 1 つの道具が見つけた時刻を、
/// 同じ試合を別の道具で見るコマンドにして出す。試合は決定的なので、同じ場面・種・引数なら <c>balance</c> と <c>motionaudit</c> は同じ試合を回す
/// （bout は両方とも <c>BotCatalog.Corners(blue) with RedBotStyle</c> をコーナーから、replay は同じ記録）。
/// </summary>
internal static class DiagnosisLinks
{
    private const string Arena = "dotnet run --project games/MiniRing.Arena -c Release --";

    /// <summary>両方の道具に通じる場面（bout・replay）だけ。ほかの場面は null。</summary>
    private static readonly string[] Shared = ["red", "blue", "who", "seed", "seconds", "replay"];

    /// <summary>
    /// 同じ試合の区間 [from, to] を、もう一方の道具（"balance" か "motionaudit"）で見るコマンド。場面が通じなければ null
    /// （bout・replay 以外の場面と、名簿のキャラ（--red-char など）の試合: balance はキャラを持たないので、記録して replay で）。
    /// </summary>
    public static string? SameMatch(Options o, string scene, string tool, float from, float to, string output, string? who = null)
    {
        if (scene is not ("bout" or "replay") || o.Get("red-char") is not null || o.Get("blue-char") is not null || o.Get("char") is not null || o.Get("tuning") is not null)
        {
            return null;
        }

        var c = CultureInfo.InvariantCulture;
        var args = new List<string> { tool, "--scene", scene };
        foreach (var name in Shared)
        {
            // who: 呼び出し側が見たい選手を指定できる。hitlog の "both"（両方）は、一人を見る道具には渡さない。
            if ((name == "who" ? who ?? o.Get(name) : o.Get(name)) is { } value && !(name == "who" && value == "both"))
            {
                args.Add("--" + name);
                args.Add(value.Contains(' ', StringComparison.Ordinal) ? $"\"{value}\"" : value);
            }
        }

        // 区間を少し広げる（前後の流れも見る）。道具ごとに試合の既定の長さが違う（motionaudit 20 s、balance 12 s）ので、
        // 長さを渡していなければ区間の終わりまで回す長さを足す。
        if (scene == "bout" && o.Get("seconds") is null)
        {
            args.AddRange(["--seconds", MathF.Ceiling(to + 0.5f).ToString("0", c)]);
        }

        args.AddRange(["--from", MathF.Max(0f, from - 0.5f).ToString("0.00", c), "--to", (to + 0.5f).ToString("0.00", c), "--out", output]);
        return Arena + " " + string.Join(' ', args);
    }
}
