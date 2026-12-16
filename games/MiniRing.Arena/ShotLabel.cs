using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Bots;

namespace MiniRing.Arena;

/// <summary>
/// 動画に焼き込む「何を撮ったか」の 1 行（docs/plans/MOTION_TOOLS_PLAN.md §A3）: 道具のコマンド（技・スタイル・キャラの引数）・種・物理と判断の版。
/// 動画だけが手元に残っても、同じ物を撮り直せるようにする。テレビ中継の体裁の動画（団体の決まり・顔の窓）には出さない（見せ物の画面に内部の数を出さない）。
/// </summary>
internal static class ShotLabel
{
    /// <summary>文字の大きさ [px]（720p で読める最小に近い。画面の下の端に置く）。</summary>
    public const float Size = 15f;

    private static readonly Vector4 Grey = new(0.88f, 0.9f, 0.94f, 0.95f);

    /// <summary>1 行の文: "video --red champion --blue swarmer … | seed 3 | physics 102 logic 73"。</summary>
    public static string Text(int? seed, IEnumerable<string>? args = null)
    {
        var words = (args ?? Environment.GetCommandLineArgs().Skip(1)).Where(a => !a.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).ToArray();
        var command = string.Join(' ', words.Select(w => w.Contains(' ', StringComparison.Ordinal) ? $"\"{w}\"" : w));
        if (command.Length > 150)
        {
            command = command[..147] + "...";
        }

        return string.Create(CultureInfo.InvariantCulture,
            $"{command}{(seed is { } s ? $" | seed {s}" : "")} | physics {Fighter.PhysicsVersion} logic {BoxerBot.LogicVersion}");
    }

    /// <summary>画面の左下に置く文字。</summary>
    public static ScreenTextDraw Draw(string text, float height) => new(text, new Vector2(12f, height - (Size + 8f)), Size, Grey);

    /// <summary>文字の下に敷く暗い下地（明るいリングの床の上でも読めるように。<see cref="Draw"/> と同じ位置）。</summary>
    public static UiShapeDraw Backing(string text, float height)
    {
        var width = ScreenText.MeasurePixelWidth(text, Size) + 16f;
        return UiShapeDraw.Rounded(new Vector2(4f + (width / 2f), height - 8f - (Size / 2f) + 1f), new Vector2(width, Size + 8f), 5f, BackingColor);
    }

    private static readonly Vector4 BackingColor = new(0.03f, 0.04f, 0.07f, 0.72f);
}
