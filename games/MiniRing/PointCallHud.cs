using System.Numerics;
using Aigis.Render;

namespace MiniRing;

/// <summary>
/// 審判の宣告の表示（一本・反則・相打ち: <see cref="BoxingGame.PointCalls"/>。描画だけで試合には響かない）。宣告から <see cref="ShowSeconds"/> の間、画面の上の方に
/// 大きく出す。言葉は団体のファイル（<c>text.pointWords</c>）から。
/// </summary>
public static class PointCallHud
{
    /// <summary>宣告を出しておく時間 [s]（「やめ」の一番短い間 <see cref="PointRules.ReadySeconds"/> より短く、「始め」の前に消える）。</summary>
    public const float ShowSeconds = 2f;

    private const float NameSize = 28f;
    private const float WordSize = 72f;
    private const float ShadowOffset = 3f;

    private static readonly Vector4 Shadow = new(0f, 0f, 0f, 0.7f);
    private static readonly Vector4 White = new(1f, 1f, 1f, 1f);

    /// <summary>宣告の言葉: 一本は「面あり」、反則は「場外」、相打ちは「相打ち」。表 <paramref name="words"/> に無い言葉はそのまま。</summary>
    public static string Word(PointCall call, IReadOnlyDictionary<string, string>? words)
    {
        ArgumentNullException.ThrowIfNull(call);
        var key = call.Point ? call.Name + " ARI" : call.Name;
        return words?.GetValueOrDefault(key) ?? key;
    }

    /// <summary>今出す宣告の文字（無ければ空）。名前と色はコーナーごと。</summary>
    public static IEnumerable<ScreenTextDraw> Text(BoxingGame game, Vector2 screen, Func<Fighter, string> name, Func<Fighter, Vector4> color, IReadOnlyDictionary<string, string>? words = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(color);
        if (game.PointCalls.Count == 0 || game.PointCalls[^1] is not { } call || game.SincePointCall > ShowSeconds)
        {
            yield break;
        }

        var tint = call.Fighter is { } fighter ? color(fighter) : White;
        var top = new Vector2(screen.X * 0.5f, screen.Y * 0.16f);
        foreach (var (offset, ink) in new[] { (new Vector2(ShadowOffset), Shadow), (Vector2.Zero, tint) })
        {
            if (call.Fighter is { } who)
            {
                yield return new ScreenTextDraw(name(who), top + offset, NameSize, ink, TextAnchor.Center);
            }

            yield return new ScreenTextDraw(Word(call, words), top + offset + new Vector2(0f, NameSize + 6f), WordSize, ink, TextAnchor.Center);
        }
    }
}
