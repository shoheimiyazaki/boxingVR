using System.Numerics;
using Aigis.Render;

namespace MiniRing;

/// <summary>
/// ラウンドの作り直しを隠す暗転（HUD。描画だけで試合には響かない）: 画面全体を覆う黒の図形を、<see cref="BoxingGame.RoundFade"/> の濃さで重ねる。
/// 作り直し（<c>StartRound</c>）の間は物理が 80 ms ほど止まるので、その前に画面を暗くしておき、止まっている間に最後の写し（ほぼ真っ暗）が描かれるようにする。
/// 重ねる図形は一番最後（ほかの HUD の上）。
/// </summary>
public static class FadeHud
{
    private static readonly Vector4 Black = new(0f, 0f, 0f, 1f);

    public static IReadOnlyList<UiShapeDraw> Shapes(BoxingGame game, Vector2 screenSizePixels)
    {
        ArgumentNullException.ThrowIfNull(game);
        var fade = game.RoundFade;
        return fade < 0.01f ? [] : [new UiShapeDraw(screenSizePixels * 0.5f, screenSizePixels, Black with { W = fade })];
    }
}
