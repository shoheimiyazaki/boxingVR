using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Diagnostics;

namespace MiniRing.Studio;

/// <summary>ファイターカードに出す値（体から出した値だけ。手で書いた能力値は無い: CLAUDE.md §1.7）。</summary>
public sealed record CardModel(string Name, string Category, float MassKg, int HeightCm, BaseStats Stats, string Condition);

/// <summary>
/// スタジオの窓の右上のカード（ゲームの雰囲気: 暗い紺の地・金の縁・階級ごとの色）。一目で分かる順に:
/// ① 体重と階級（いちばん大きく。階級の目盛りで「次の階級まで あと何 kg」）② 基礎性能 4 本のバー（標準 = 100 の目印つき）。
/// 身長・体質などは小さく、酸素の鎖・部位の質量のような細かい値は M キーの詳細へ回す（普段は出さない）。描画だけ（試合の計算に入れない）。
/// </summary>
public static class FighterCard
{
    public const float Width = 340f;
    public const float Margin = 16f;
    public const float Height = 446f;

    /// <summary>バーの右端の値（標準 = 100 のとき真ん中）。</summary>
    public const float BarMax = 200f;

    private static readonly Vector4 Panel = new(0.045f, 0.055f, 0.09f, 0.90f);
    private static readonly Vector4 Gold = new(0.93f, 0.74f, 0.25f, 1f);
    private static readonly Vector4 White = new(0.96f, 0.97f, 1f, 1f);
    private static readonly Vector4 Muted = new(0.62f, 0.68f, 0.78f, 1f);
    private static readonly Vector4 Faint = new(0.42f, 0.47f, 0.56f, 1f);
    private static readonly Vector4 Track = new(0.14f, 0.17f, 0.25f, 1f);

    private static readonly Vector4[] ClassColors =
    [
        new(0.45f, 0.82f, 0.96f, 1f), new(0.50f, 0.90f, 0.62f, 1f), new(0.96f, 0.86f, 0.32f, 1f), new(0.96f, 0.62f, 0.26f, 1f), new(0.96f, 0.36f, 0.30f, 1f),
    ];

    /// <summary>標準より弱い・標準・強いで、バーの色を変える（見分けやすさ。値そのものは物理から）。</summary>
    public static Vector4 BarColor(float value) => value < 90f ? new Vector4(0.45f, 0.62f, 0.88f, 1f) : value > 125f ? new Vector4(1f, 0.47f, 0.22f, 1f) : Gold;

    /// <summary>バーの長さの割合（0..1）。</summary>
    public static float BarFraction(float value) => Math.Clamp(value / BarMax, 0f, 1f);

    /// <summary>階級の目盛りの中の位置（0..1）: その階級の下の境から上の境まで。最も重い階級は 110 kg までで頭打ち。</summary>
    public static float ClassFraction(float massKg)
    {
        var index = WeightClasses.IndexOf(massKg);
        var lower = index == 0 ? 45f : WeightClasses.All[index - 1].LimitKg!.Value;
        var upper = WeightClasses.All[index].LimitKg ?? 110f;
        return Math.Clamp((massKg - lower) / MathF.Max(1e-3f, upper - lower), 0f, 1f);
    }

    /// <summary>名前の文字の大きさ: 長い名前は、分類の札と重ならない幅（約 230 px）に収まるまで小さくする（下限 15）。</summary>
    public static float NameSize(string name) => Math.Clamp(230f / MathF.Max(1f, name.Length * 0.98f), 15f, 26f);

    public static (IReadOnlyList<UiShapeDraw> Shapes, IReadOnlyList<ScreenTextDraw> Texts) Build(CardModel m, Vector2 screen)
    {
        var shapes = new List<UiShapeDraw>();
        var texts = new List<ScreenTextDraw>();
        var x = screen.X - Margin - Width;
        var y = Margin;
        var inner = Width - 40f;
        var classIndex = WeightClasses.IndexOf(m.MassKg);
        var classColor = ClassColors[classIndex];
        var ink = new Vector4(0.05f, 0.06f, 0.10f, 1f);

        void Text(string s, float px, float py, float size, Vector4 c, TextAnchor a = TextAnchor.Left) => texts.Add(new ScreenTextDraw(s, new Vector2(px, py), size, c, a));
        void Rect(float cx, float cy, float w, float h, float r, Vector4 c) => shapes.Add(UiShapeDraw.Rounded(new Vector2(cx, cy), new Vector2(w, h), r, c));

        // 地と金の縁
        shapes.Add(new UiShapeDraw(new Vector2(x + (Width / 2f), y + (Height / 2f)), new Vector2(Width, Height), Panel, new Vector4(14f), new Vector4(0.93f, 0.74f, 0.25f, 0.55f), 1.5f, 6f));
        Rect(x + (Width / 2f), y + 3f, Width - 28f, 3f, 1.5f, Gold);

        // 名前と分類
        Text(m.Name, x + 20f, y + 16f, NameSize(m.Name), White);
        Text(m.Category, x + Width - 20f, y + 22f, 14f, Muted, TextAnchor.Right);

        // 主役: 体重と階級
        var kg = m.MassKg.ToString("0.0", CultureInfo.InvariantCulture);
        Text(kg, x + 20f, y + 58f, 54f, White);
        Text("kg", x + 20f + kg.Sum(ch => ch == '.' ? 16f : 34f) + 10f, y + 86f, 20f, Muted);
        var className = WeightClasses.All[classIndex].Name;
        var badgeW = 24f + (className.Length * 19f);
        Rect(x + Width - 20f - (badgeW / 2f), y + 80f, badgeW, 36f, 18f, classColor);
        Text(className, x + Width - 20f - (badgeW / 2f), y + 68f, 21f, ink, TextAnchor.Center);

        // 階級の目盛り（5 つの区間。今の階級が点灯、軽い階級は薄く点灯、重い階級は消灯）
        var count = WeightClasses.All.Count;
        var gap = 5f;
        var segW = (inner - (gap * (count - 1))) / count;
        for (var i = 0; i < count; i++)
        {
            var sx = x + 20f + (i * (segW + gap));
            var c = i == classIndex ? ClassColors[i] : i < classIndex ? ClassColors[i] with { W = 0.38f } : Track;
            Rect(sx + (segW / 2f), y + 142f, segW, 9f, 4.5f, c);
        }
        var markerX = x + 20f + (classIndex * (segW + gap)) + (ClassFraction(m.MassKg) * segW);
        Rect(markerX, y + 142f, 3f, 19f, 1.5f, White);
        var next = WeightClasses.KgToNextClass(m.MassKg);
        var hint = next is { } kgToNext
            ? string.Create(CultureInfo.InvariantCulture, $"{className}の上限まで あと {kgToNext:0.0} kg")
            : "最重量級（上限なし）";
        Text(hint, x + 20f, y + 158f, 14f, Muted);

        // 基礎性能
        Rect(x + (Width / 2f), y + 192f, inner, 1f, 0.5f, Faint with { W = 0.5f });
        Text("基礎性能", x + 20f, y + 202f, 14f, Gold);
        Text("標準 = 100", x + Width - 20f, y + 203f, 12f, Faint, TextAnchor.Right);
        var rows = new (string Label, float Value)[]
        {
            ("パワー", m.Stats.Power), ("脚力", m.Stats.Legs), ("リーチ", m.Stats.Reach), ("体力", m.Stats.Stamina),
        };
        var rowY = y + 232f;
        foreach (var (label, value) in rows)
        {
            Text(label, x + 20f, rowY, 17f, White);
            Text(value.ToString("0", CultureInfo.InvariantCulture), x + Width - 20f, rowY - 2f, 21f, BarColor(value), TextAnchor.Right);
            var barY = rowY + 29f;
            Rect(x + (Width / 2f), barY, inner, 8f, 4f, Track);
            var fillW = MathF.Max(8f, BarFraction(value) * inner);
            Rect(x + 20f + (fillW / 2f), barY, fillW, 8f, 4f, BarColor(value));
            Rect(x + 20f + (BarFraction(100f) * inner), barY, 2f, 14f, 1f, White with { W = 0.75f }); // 標準 = 100 の目印
            rowY += 40f;
        }

        // 小さな脚注（身長・体質・詳細のキー）
        Text($"身長 {m.HeightCm.ToString(CultureInfo.InvariantCulture)} cm", x + 20f, y + Height - 26f, 13f, Muted);
        if (m.Condition != "追加なし") { Text("体質: " + m.Condition, x + (Width / 2f), y + Height - 26f, 13f, new Vector4(1f, 0.55f, 0.4f, 1f), TextAnchor.Center); }
        Text("M: 詳細", x + Width - 20f, y + Height - 26f, 13f, Faint, TextAnchor.Right);
        return (shapes, texts);
    }
}
