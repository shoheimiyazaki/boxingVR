using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Training;

namespace MiniRing.Studio;

/// <summary>技づくりの画面の下の帯: 時間の帯（鍵と打つ瞬間）と、選んだ鍵の体の 5 つのつまみ。描画と当たりの判定だけ。</summary>
internal static class SwingPanel
{
    private const float Margin = 40f;
    private const float SliderWidth = 170f;
    private const float RowHeight = 26f;
    private const float Grab = 11f;

    private static readonly Vector4 Panel = new(0.045f, 0.055f, 0.09f, 0.88f);
    private static readonly Vector4 Track = new(0.30f, 0.38f, 0.50f, 1f);
    private static readonly Vector4 Gold = new(0.98f, 0.76f, 0.25f, 1f);
    private static readonly Vector4 Red = new(1f, 0.36f, 0.30f, 1f);
    private static readonly Vector4 White = new(0.94f, 0.96f, 1f, 1f);

    /// <summary>つまみの名前と範囲（組み込みの型の値が全部入る。単位は <see cref="SwingBody"/>）。</summary>
    public static readonly (string Name, float Min, float Max, Func<SwingBody, float> Get, Func<SwingBody, float, SwingBody> Set)[] Sliders =
    [
        ("前傾", -0.4f, 1f, b => b.Lean, (b, v) => b with { Lean = v }),
        ("ひねり", -1.4f, 1.4f, b => b.Twist, (b, v) => b with { Twist = v }),
        ("腰の回り", -1.4f, 1.4f, b => b.Hip, (b, v) => b with { Hip = v }),
        ("沈み", -0.1f, 0.35f, b => b.Drop, (b, v) => b with { Drop = v }),
        ("踏み込み", -1.5f, 1.5f, b => b.Shift, (b, v) => b with { Shift = v }),
    ];

    private static float TimelineY(Vector2 screen) => screen.Y - 195f; // 下に説明 3 行と結果 2 行が入る

    private static Vector2 SliderStart(Vector2 screen, int i) => new(Margin + 80f, TimelineY(screen) - 50f - ((Sliders.Length - 1 - i) * RowHeight));

    private static float TimeX(Vector2 screen, float time, float end) => Margin + ((screen.X - (2f * Margin)) * time / end);

    /// <summary>時間の帯の、画面の位置の時刻 [s]。</summary>
    public static float TimeAt(Vector2 screen, float x, float end) => Math.Clamp((x - Margin) / (screen.X - (2f * Margin)), 0f, 1f) * end;

    /// <summary>帯の右端の時刻 [s]（最後の鍵の少し後まで。引きずりの間に尺が変わらないよう、始まりの値を使い続ける）。</summary>
    public static float Span(SwingDraft draft) => draft.End + 0.15f;

    /// <summary>画面の点のつまみの番号。無ければ −1。</summary>
    public static int SliderAt(Vector2 point, Vector2 screen)
    {
        for (var i = 0; i < Sliders.Length; i++)
        {
            var at = SliderStart(screen, i);
            if (point.X >= at.X - Grab && point.X <= at.X + SliderWidth + Grab && MathF.Abs(point.Y - at.Y) <= Grab) { return i; }
        }

        return -1;
    }

    /// <summary>画面の点の鍵の番号（時間の帯の上）。無ければ −1。</summary>
    public static int KeyAt(Vector2 point, Vector2 screen, SwingDraft draft, float span)
    {
        if (MathF.Abs(point.Y - TimelineY(screen)) > 16f) { return -1; }
        var (distance, key) = draft.Keys.Select((k, i) => (MathF.Abs(TimeX(screen, k.Time, span) - point.X), i)).Min();
        return distance <= Grab ? key : -1;
    }

    public static float SliderValue(int slider, float x, Vector2 screen)
    {
        var s = Sliders[slider];
        return s.Min + (Math.Clamp((x - SliderStart(screen, slider).X) / SliderWidth, 0f, 1f) * (s.Max - s.Min));
    }

    public static (List<UiShapeDraw> Shapes, List<ScreenTextDraw> Texts) Build(SwingDraft draft, int key, float span, Vector2 screen)
    {
        var shapes = new List<UiShapeDraw>();
        var texts = new List<ScreenTextDraw>();
        static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        var y = TimelineY(screen);
        shapes.Add(UiShapeDraw.Rounded(new Vector2(screen.X * 0.5f, y + 2f), new Vector2(screen.X - 20f, 58f), 10f, Panel));
        shapes.Add(new UiShapeDraw(new Vector2(screen.X * 0.5f, y), new Vector2(screen.X - (2f * Margin), 4f), Track));
        foreach (var strike in draft.Strikes)
        {
            shapes.Add(new UiShapeDraw(new Vector2(TimeX(screen, strike, span), y), new Vector2(3f, 34f), Red));
        }

        var keys = draft.Keys;
        for (var i = 0; i < keys.Count; i++)
        {
            var x = TimeX(screen, keys[i].Time, span);
            var selected = i == key;
            shapes.Add(UiShapeDraw.Rounded(new Vector2(x, y), selected ? new Vector2(14f, 24f) : new Vector2(10f, 16f), 4f, selected ? Gold : keys[i].Cut % 2 == 0 ? White : new Vector4(0.6f, 0.85f, 1f, 1f)));
            if (selected) { texts.Add(new ScreenTextDraw(F(keys[i].Time) + " 秒", new Vector2(x, y + 15f), 15f, Gold, TextAnchor.Center)); }
        }

        var body = draft.BodyOf(key);
        var top = SliderStart(screen, 0).Y;
        var bottom = SliderStart(screen, Sliders.Length - 1).Y;
        shapes.Add(UiShapeDraw.Rounded(new Vector2(10f + 175f, (top + bottom) * 0.5f), new Vector2(350f, bottom - top + 36f), 10f, Panel));
        for (var i = 0; i < Sliders.Length; i++)
        {
            var s = Sliders[i];
            var at = SliderStart(screen, i);
            var fraction = Math.Clamp((s.Get(body) - s.Min) / (s.Max - s.Min), 0f, 1f);
            shapes.Add(new UiShapeDraw(at + new Vector2(SliderWidth * 0.5f, 0f), new Vector2(SliderWidth, 4f), Track));
            shapes.Add(UiShapeDraw.Rounded(at + new Vector2(SliderWidth * fraction, 0f), new Vector2(10f, 18f), 4f, Gold));
            texts.Add(new ScreenTextDraw(s.Name, new Vector2(22f, at.Y - 9f), 16f, White));
            texts.Add(new ScreenTextDraw(F(s.Get(body)), at + new Vector2(SliderWidth + 14f, -9f), 16f, White));
        }

        return (shapes, texts);
    }
}
