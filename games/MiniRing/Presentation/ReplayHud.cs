using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Highlights;
using MiniRing.Replay;

namespace MiniRing.Presentation;

/// <summary>シークのバーを描くのに要る、今の再生の様子。</summary>
/// <param name="Time">再生ヘッドの時刻 [s]。</param>
/// <param name="Duration">記録の長さ [s]。</param>
/// <param name="Scanned">走査が済んだ時刻 [s]（ここまでシークできる）。</param>
/// <param name="Rate">試合の秒 / 実時間の秒（止まっていれば 0）。</param>
/// <param name="Speed">速さの大きさ（倍）。</param>
/// <param name="LoopStart">A（無ければ null）。</param>
/// <param name="LoopEnd">B（無ければ null）。</param>
/// <param name="Camera">カメラの方式の短い説明（画面の右上に出す）。</param>
/// <param name="Verdict">記録との照合（一致 / ずれ）。</param>
/// <param name="Hover">マウスの位置（バーの上なら時刻と近くの印を出す）。</param>
/// <param name="RedLabel">赤の名前。</param>
/// <param name="BlueLabel">青の名前。</param>
/// <param name="Graphs">細いグラフ（意識・スタミナ…）も出すか。</param>
/// <param name="Expand">盛り上がりの山の広がり（0 = 小さく控えめ、1 = シーク中・バーにマウスを載せた）。</param>
public readonly record struct ReplayHudState(
    float Time, float Duration, float Scanned, float Rate, float Speed, float? LoopStart, float? LoopEnd,
    string Camera, string Verdict, Vector2? Hover, string RedLabel, string BlueLabel, bool Graphs = false, float Expand = 0f);

/// <summary>
/// リプレイの画面の下のバー（2026-12-28 に小さくした）: 位置のバーの上に盛り上がりの山（<see cref="ReplayTimeline.Heat"/>）が立ち、シーク中とマウスを載せた間は
/// 高く広がって、どこが面白いかが見える。バーには大きな見どころ（ダウン・骨折・切断・KO）の点とラウンドの切れ目。下の行に再生の様子と、押せるボタン。
/// 両者の状態の細いグラフは「表示」で足したときだけ出す。描画だけ（試合には触れない）。
/// </summary>
public static class ReplayHud
{
    /// <summary>バーの高さ [px]（グラフを足さないとき）と、グラフを足した分。</summary>
    public const float BaseHeight = 82f, GraphsHeight = (4f * (LaneHeight + LaneGap)) + 6f;

    /// <summary>山の高さ [px]: ふだんと、シーク中。</summary>
    public const float HeatIdle = 16f, HeatExpanded = 74f;

    /// <summary>バーに点を置く見どころの目立ちの下限（ダウン・骨折・切断・KO・一撃）。</summary>
    public const float BigHighlight = 6f;

    private const float Margin = 24f;
    private const float LaneHeight = 13f;
    private const float LaneGap = 3f;
    private const float TrackHeight = 6f;
    private const float ColumnPixels = 4f;
    private const float PickPixels = 7f;
    private const float ButtonHeight = 28f;

    public static readonly Vector4 Red = new(1f, 0.45f, 0.4f, 1f);
    public static readonly Vector4 Blue = new(0.5f, 0.65f, 1f, 1f);
    private static readonly Vector4 White = new(1f, 1f, 1f, 1f);
    private static readonly Vector4 Dim = new(0.72f, 0.74f, 0.78f, 1f);
    private static readonly Vector4 Gold = new(1f, 0.82f, 0.3f, 1f);
    private static readonly Vector4 PanelFill = new(0.04f, 0.05f, 0.07f, 0.92f);
    private static readonly Vector4 LaneFill = new(1f, 1f, 1f, 0.05f);

    /// <summary>バー全体の高さ [px]。</summary>
    public static float Height(bool graphs) => BaseHeight + (graphs ? GraphsHeight : 0f);

    /// <summary>バーの中の段の位置。</summary>
    public readonly record struct Layout(float Left, float Right, float Top, float TrackY, float GraphTop, float RowY)
    {
        public float Width => MathF.Max(1f, Right - Left);

        public float X(float time, float duration) => Left + (Width * Math.Clamp(duration > 0f ? time / duration : 0f, 0f, 1f));

        public float Time(float x, float duration) => Math.Clamp((x - Left) / Width, 0f, 1f) * duration;

        /// <summary>グラフの何段目（0 = 勝ちそう、1 = 意識、2 = スタミナ、3 = 体）の上端。</summary>
        public float Lane(int lane) => GraphTop + (lane * (LaneHeight + LaneGap));
    }

    public static Layout Measure(Vector2 screen, bool graphs = false)
    {
        var top = screen.Y - Height(graphs);
        var track = top + HeatIdle + 10f;
        return new Layout(Margin, screen.X - Margin, top, track, track + 12f, screen.Y - 25f);
    }

    /// <summary>マウスがシークの範囲（山・位置のバー・グラフ）の上なら、その時刻。<paramref name="expand"/> は今の山の広がり（広がった山の上でもシークできる）。</summary>
    public static float? TimeAt(Vector2 mouse, Vector2 screen, float duration, bool graphs = false, float expand = 0f)
    {
        var l = Measure(screen, graphs);
        var top = l.TrackY - float.Lerp(HeatIdle, HeatExpanded, expand) - 6f;
        var bottom = graphs ? l.Lane(4) : l.TrackY + 12f;
        return mouse.Y >= top && mouse.Y <= bottom && mouse.X >= l.Left - 8f && mouse.X <= l.Right + 8f ? l.Time(mouse.X, duration) : null;
    }

    /// <summary>マウスの近くの、バーに点のある大きな見どころ（横に数 px 以内のいちばん近い物）。</summary>
    public static ReplayMark? MarkAt(Vector2 mouse, Vector2 screen, float duration, IReadOnlyList<ReplayMark> marks, bool graphs = false)
    {
        ArgumentNullException.ThrowIfNull(marks);
        var l = Measure(screen, graphs);
        if (MathF.Abs(mouse.Y - l.TrackY) > 10f) { return null; }
        ReplayMark? best = null;
        foreach (var m in marks)
        {
            if (ReplayTimeline.Weighted(m) < BigHighlight) { continue; }
            var d = MathF.Abs(l.X(m.Time, duration) - mouse.X);
            if (d > PickPixels) { continue; }
            if (best is not { } b || d < MathF.Abs(l.X(b.Time, duration) - mouse.X)) { best = m; }
        }

        return best;
    }

    /// <summary>バーの図形と文字。</summary>
    public static (List<UiShapeDraw> Shapes, List<ScreenTextDraw> Text) Draw(Vector2 screen, ReplayHudState s,
        IReadOnlyList<ReplaySample> samples, IReadOnlyList<ReplayMark> marks, IReadOnlyList<float> heat)
    {
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentNullException.ThrowIfNull(marks);
        ArgumentNullException.ThrowIfNull(heat);
        var shapes = new List<UiShapeDraw>(900);
        var text = new List<ScreenTextDraw>(48);
        var l = Measure(screen, s.Graphs);
        var duration = MathF.Max(1e-3f, s.Duration);
        var height = Height(s.Graphs);
        if (s.Expand > 0.01f)
        {
            // 広がった山の後ろを、上へ向かって消える暗がりにする（試合の絵の上でも山が読める）。
            var rise = (HeatExpanded + 50f) * s.Expand;
            shapes.Add(UiShapeDraw.VerticalGradient(new Vector2(screen.X * 0.5f, l.Top - (rise * 0.5f)), new Vector2(screen.X, rise), 0f, PanelFill with { W = 0f }, PanelFill with { W = 0.85f * s.Expand }));
        }

        shapes.Add(new UiShapeDraw(new Vector2(screen.X * 0.5f, l.Top + (height * 0.5f)), new Vector2(screen.X, height), PanelFill));
        Heat(shapes, l, s, heat, duration);
        Track(shapes, text, l, s, marks, duration);
        if (s.Graphs) { Graphs(shapes, text, l, samples, marks, duration, s); }
        Row(text, l, s, marks);
        Hover(shapes, text, screen, l, s, marks, duration);
        return (shapes, text);
    }

    /// <summary>盛り上がりの山。再生した所までは金、先は白っぽく。</summary>
    private static void Heat(List<UiShapeDraw> shapes, Layout l, ReplayHudState s, IReadOnlyList<float> heat, float duration)
    {
        if (heat.Count == 0) { return; }
        var tall = float.Lerp(HeatIdle, HeatExpanded, s.Expand);
        var bottom = l.TrackY - (TrackHeight * 0.5f) - 1f;
        var columns = Math.Max(1, (int)(l.Width / ColumnPixels));
        var w = l.Width / columns;
        for (var c = 0; c < columns; c++)
        {
            var along = (c + 0.5f) / columns;
            if (along * duration > s.Scanned) { break; }
            // 升の間はなめらかにつなぐ（階段に見せない）。
            var at = Math.Clamp((along * heat.Count) - 0.5f, 0f, heat.Count - 1f);
            var i = (int)at;
            var value = float.Lerp(heat[i], heat[Math.Min(i + 1, heat.Count - 1)], at - i);
            var h = value * tall;
            if (h < 0.5f) { continue; }
            var played = along * duration <= s.Time;
            var color = (played ? Gold : new Vector4(0.82f, 0.86f, 0.95f, 1f)) with { W = float.Lerp(0.35f, played ? 0.8f : 0.5f, s.Expand) };
            shapes.Add(new UiShapeDraw(new Vector2(l.Left + ((c + 0.5f) * w), bottom - (h * 0.5f)), new Vector2(w + 0.3f, h), color));
        }
    }

    private static void Track(List<UiShapeDraw> shapes, List<ScreenTextDraw> text, Layout l, ReplayHudState s, IReadOnlyList<ReplayMark> marks, float duration)
    {
        var y = l.TrackY;
        var thick = TrackHeight + (3f * s.Expand);
        void Bar(float from, float to, Vector4 color)
        {
            if (to - from >= 0.5f) { shapes.Add(UiShapeDraw.Rounded(new Vector2((from + to) * 0.5f, y), new Vector2(to - from, thick), 3f, color)); }
        }

        var played = l.X(s.Time, duration);
        Bar(l.Left, l.Right, new Vector4(1f, 1f, 1f, 0.14f));
        Bar(l.Left, l.X(s.Scanned, duration), new Vector4(1f, 1f, 1f, 0.24f));
        Bar(l.Left, played, new Vector4(0.95f, 0.72f, 0.2f, 0.95f));
        if (s.LoopStart is { } a)
        {
            var green = new Vector4(0.45f, 1f, 0.6f, 1f);
            var from = l.X(a, duration);
            var to = s.LoopEnd is { } b ? l.X(b, duration) : from + 2f;
            shapes.Add(new UiShapeDraw(new Vector2((from + to) * 0.5f, y), new Vector2(MathF.Max(2f, to - from), thick + 6f), green with { W = 0.3f }));
            text.Add(new ScreenTextDraw("A", new Vector2(from, y + 6f), 13f, green, TextAnchor.Center));
            if (s.LoopEnd is not null) { text.Add(new ScreenTextDraw("B", new Vector2(to, y + 6f), 13f, green, TextAnchor.Center)); }
        }

        // ラウンドの切れ目: 動画の章のように、バーに隙間を開ける。
        foreach (var m in marks)
        {
            if (m.Kind == ReplayMarkKind.RoundStart && m.Time > 0.5f)
            {
                shapes.Add(new UiShapeDraw(new Vector2(l.X(m.Time, duration), y), new Vector2(4f, thick + 4f), PanelFill with { W = 1f }));
            }
        }

        // 大きな見どころの点。広がっている間は、山の上に名前も出す（目立つ物から、重ならない分だけ）。
        var bottom = l.TrackY - (TrackHeight * 0.5f) - 1f;
        var named = new List<(float From, float To)>();
        foreach (var m in marks.Where(m => ReplayTimeline.Weighted(m) >= BigHighlight).OrderByDescending(ReplayTimeline.Weighted))
        {
            var x = l.X(m.Time, duration);
            var color = KindColor(m.Highlight);
            shapes.Add(UiShapeDraw.Rounded(new Vector2(x, y), new Vector2(thick + 2f), (thick + 2f) * 0.5f, color));
            if (s.Expand < 0.6f) { continue; }
            var label = KindLabel(m.Highlight);
            var half = (TextWidth(label, 13f) * 0.5f) + 5f;
            var at = Math.Clamp(x, l.Left + half, l.Right - half);
            if (named.Any(n => at + half > n.From && at - half < n.To)) { continue; }
            named.Add((at - half, at + half));
            text.Add(new ScreenTextDraw(label, new Vector2(at, bottom - HeatExpanded - 17f), 13f, color, TextAnchor.Center));
        }

        var knob = 13f + (4f * s.Expand);
        shapes.Add(UiShapeDraw.Rounded(new Vector2(played, y), new Vector2(knob), knob * 0.5f, White));
    }

    /// <summary>細いグラフ（「表示」で足したとき）: 勝ちそうな側・意識・スタミナ・体の残り。休みとダウンは帯で重ねる。</summary>
    private static void Graphs(List<UiShapeDraw> shapes, List<ScreenTextDraw> text, Layout l, IReadOnlyList<ReplaySample> samples,
        IReadOnlyList<ReplayMark> marks, float duration, ReplayHudState s)
    {
        string[] names = ["勝ちそうな側", "意識", "スタミナ", "体の残り"];
        for (var lane = 0; lane < names.Length; lane++)
        {
            var y = l.Lane(lane) + (LaneHeight * 0.5f);
            shapes.Add(new UiShapeDraw(new Vector2((l.Left + l.Right) * 0.5f, y), new Vector2(l.Width, LaneHeight), LaneFill));
            text.Add(new ScreenTextDraw(names[lane], new Vector2(l.Left + 4f, y - 6f), 11f, Dim with { W = 0.8f }));
        }

        var columns = Math.Max(1, (int)(l.Width / ColumnPixels));
        var w = l.Width / columns;
        var index = 0;
        for (var c = 0; c < columns; c++)
        {
            var end = duration * (c + 1) / columns;
            var first = index;
            var (win, resting, redDown, blueDown) = (0f, false, false, false);
            var (red, blue) = (Vector3.Zero, Vector3.Zero);
            for (; index < samples.Count && samples[index].Time < end; index++)
            {
                var v = samples[index];
                win += v.RedWinChance;
                red += new Vector3(v.Red.Consciousness, v.Red.Stamina, v.Red.Body);
                blue += new Vector3(v.Blue.Consciousness, v.Blue.Stamina, v.Blue.Body);
                resting |= v.Break;
                redDown |= v.Red.Down;
                blueDown |= v.Blue.Down;
            }

            var count = index - first;
            if (count == 0) { continue; }
            var x = l.Left + ((c + 0.5f) * w);
            if (resting || redDown || blueDown)
            {
                var band = (redDown ? Red : blueDown ? Blue : new Vector4(0.6f, 0.6f, 0.6f, 1f)) with { W = 0.2f };
                shapes.Add(new UiShapeDraw(new Vector2(x, (l.Lane(0) + l.Lane(3) + LaneHeight) * 0.5f), new Vector2(w, l.Lane(3) + LaneHeight - l.Lane(0)), band));
            }

            var lead = (win / count) - 0.5f;
            var h = MathF.Max(1f, MathF.Abs(lead) * LaneHeight);
            var middle = l.Lane(0) + (LaneHeight * 0.5f);
            shapes.Add(new UiShapeDraw(new Vector2(x, middle - (MathF.Sign(lead) * h * 0.5f)), new Vector2(w + 0.3f, h), (lead >= 0f ? Red : Blue) with { W = 0.8f }));
            for (var lane = 0; lane < 3; lane++)
            {
                var top = l.Lane(lane + 1) + 1.5f;
                void Line(float value, Vector4 color) => shapes.Add(new UiShapeDraw(new Vector2(x, top + ((LaneHeight - 3f) * (1f - Math.Clamp(value, 0f, 1f)))), new Vector2(w + 0.3f, 2f), color));
                Line(blue[lane] / count, Blue);
                Line(red[lane] / count, Red);
            }
        }

        shapes.Add(new UiShapeDraw(new Vector2(l.X(s.Time, duration), (l.Lane(0) + l.Lane(3) + LaneHeight) * 0.5f), new Vector2(1.5f, l.Lane(3) + LaneHeight - l.Lane(0)), White));
    }

    /// <summary>下の行の左: 再生の様子・時刻・速さ・ラウンド。右のボタンは <see cref="Buttons"/>。</summary>
    private static void Row(List<ScreenTextDraw> text, Layout l, ReplayHudState s, IReadOnlyList<ReplayMark> marks)
    {
        var speed = s.Speed.ToString(s.Speed < 0.1f ? "0.00" : s.Speed < 1f ? "0.##" : "0", CultureInfo.InvariantCulture);
        var head = $"{Clock(s.Time)} / {Clock(s.Duration)}   R{RoundAt(marks, s.Time)}   {speed}x";
        var x = l.Left + 104f; // 再生のボタンの右
        text.Add(new ScreenTextDraw(head, new Vector2(x, l.RowY - 10f), 18f, White));
        var info = new List<string>();
        if (s.Rate < 0f) { info.Add("巻き戻し中"); }
        if (s.Scanned < s.Duration - 0.05f) { info.Add($"読み込み {100f * s.Scanned / MathF.Max(1e-3f, s.Duration):0}%"); }
        if (s.LoopStart is not null && s.LoopEnd is not null) { info.Add("A-B 繰り返し"); }
        info.Add(s.Camera);
        info.Add(s.Verdict);
        text.Add(new ScreenTextDraw(string.Join("   ", info), new Vector2(x + TextWidth(head, 18f) + 24f, l.RowY - 8f), 14f, Dim));
    }

    private static int RoundAt(IReadOnlyList<ReplayMark> marks, float time)
    {
        var round = 1;
        foreach (var m in marks)
        {
            if (m.Kind == ReplayMarkKind.RoundStart && m.Time <= time + 1e-3f) { round = Math.Max(1, (int)m.Strength); }
        }

        return round;
    }

    private static void Hover(List<UiShapeDraw> shapes, List<ScreenTextDraw> text, Vector2 screen, Layout l, ReplayHudState s,
        IReadOnlyList<ReplayMark> marks, float duration)
    {
        if (s.Hover is not { } mouse || TimeAt(mouse, screen, duration, s.Graphs, s.Expand) is not { } time) { return; }
        var x = l.X(time, duration);
        var tall = float.Lerp(HeatIdle, HeatExpanded, s.Expand);
        shapes.Add(new UiShapeDraw(new Vector2(x, l.TrackY - (tall * 0.5f)), new Vector2(1.5f, tall), White with { W = 0.7f }));
        var label = $"{Clock(time)}  R{RoundAt(marks, time)}";
        if (MarkAt(mouse, screen, duration, marks, s.Graphs) is { } mark)
        {
            label = $"{Clock(mark.Time)}  {KindLabel(mark.Highlight)}（{(mark.Red ? s.RedLabel : s.BlueLabel)}）  クリックで飛ぶ";
        }

        var width = 20f + TextWidth(label, 16f);
        var place = new Vector2(Math.Clamp(x, (width * 0.5f) + 4f, screen.X - (width * 0.5f) - 4f), l.TrackY - HeatExpanded - 44f);
        shapes.Add(UiShapeDraw.Rounded(place, new Vector2(width, 28f), 6f, new Vector4(0.02f, 0.02f, 0.03f, 0.96f)));
        text.Add(new ScreenTextDraw(label, place - new Vector2(0f, 10f), 16f, White, TextAnchor.Center));
    }

    /// <summary>押せる四角（中心と大きさ [px]）。</summary>
    public readonly record struct Box(Vector2 Center, Vector2 Size)
    {
        public bool Contains(Vector2 p) => MathF.Abs(p.X - Center.X) <= Size.X * 0.5f && MathF.Abs(p.Y - Center.Y) <= Size.Y * 0.5f;
    }

    /// <summary>下の行のボタンの場所: 0 = 再生 / 停止（左端）、1.. = 右から左へ並ぶ残り。</summary>
    public static IReadOnlyList<Box> Buttons(Vector2 screen, IReadOnlyList<ReplayMenuItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var l = Measure(screen);
        var boxes = new Box[items.Count];
        var right = l.Right;
        for (var i = 0; i < items.Count; i++)
        {
            if (i == 0) { boxes[0] = new Box(new Vector2(l.Left + 44f, l.RowY), new Vector2(88f, ButtonHeight)); continue; }
            var width = TextWidth(items[i].Label, 15f) + 28f;
            boxes[i] = new Box(new Vector2(right - (width * 0.5f), l.RowY), new Vector2(width, ButtonHeight));
            right -= width + 8f;
        }

        return boxes;
    }

    public static void DrawButtons(List<UiShapeDraw> shapes, List<ScreenTextDraw> text, Vector2 screen, IReadOnlyList<ReplayMenuItem> items, Vector2? mouse)
    {
        ArgumentNullException.ThrowIfNull(shapes);
        ArgumentNullException.ThrowIfNull(text);
        var boxes = Buttons(screen, items);
        for (var i = 0; i < boxes.Count; i++)
        {
            var on = items[i].On?.Invoke() ?? false;
            var over = mouse is { } m && boxes[i].Contains(m);
            shapes.Add(UiShapeDraw.Rounded(boxes[i].Center, boxes[i].Size, 6f, on ? Gold with { W = 0.9f } : new Vector4(1f, 1f, 1f, over ? 0.26f : 0.13f)));
            text.Add(new ScreenTextDraw(items[i].Label, boxes[i].Center - new Vector2(0f, 9f), 15f, on ? new Vector4(0.08f, 0.07f, 0.03f, 1f) : White, TextAnchor.Center));
        }
    }

    private const float MenuWidth = 292f, MenuRow = 25f;

    /// <summary>一覧（カメラ・表示）の行の場所。画面の右端、バーの上に出す。</summary>
    public static IReadOnlyList<Box> MenuRows(Vector2 screen, bool graphs, IReadOnlyList<ReplayMenuItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var top = MathF.Max(12f, screen.Y - Height(graphs) - 16f - (items.Count * MenuRow));
        return [.. items.Select((_, i) => new Box(new Vector2(screen.X - 16f - (MenuWidth * 0.5f), top + ((i + 0.5f) * MenuRow)), new Vector2(MenuWidth, MenuRow)))];
    }

    public static void DrawMenu(List<UiShapeDraw> shapes, List<ScreenTextDraw> text, Vector2 screen, bool graphs, IReadOnlyList<ReplayMenuItem> items, Vector2? mouse)
    {
        ArgumentNullException.ThrowIfNull(shapes);
        ArgumentNullException.ThrowIfNull(text);
        var rows = MenuRows(screen, graphs, items);
        if (rows.Count == 0) { return; }
        var middle = (rows[0].Center + rows[^1].Center) * 0.5f;
        shapes.Add(UiShapeDraw.Rounded(middle, new Vector2(MenuWidth + 12f, (rows.Count * MenuRow) + 14f), 10f, new Vector4(0.03f, 0.04f, 0.06f, 0.94f)));
        for (var i = 0; i < rows.Count; i++)
        {
            var (item, row) = (items[i], rows[i]);
            var left = row.Center.X - (MenuWidth * 0.5f);
            var y = row.Center.Y;
            if (item.Heading)
            {
                text.Add(new ScreenTextDraw(item.Label, new Vector2(left + 6f, y - 7f), 13f, Gold));
                continue;
            }

            if (mouse is { } m && row.Contains(m)) { shapes.Add(UiShapeDraw.Rounded(row.Center, row.Size, 5f, new Vector4(1f, 1f, 1f, 0.12f))); }
            var on = item.On?.Invoke();
            if (on is { } state)
            {
                var box = new Vector2(left + 16f, y);
                shapes.Add(new UiShapeDraw(box, new Vector2(14f), state ? Gold : default, new Vector4(4f), state ? Gold : Dim with { W = 0.7f }, 1.5f));
            }

            text.Add(new ScreenTextDraw(item.Label, new Vector2(left + 32f, y - 9f), 15f, on == false ? Dim : White));
            text.Add(new ScreenTextDraw(item.Key, new Vector2(left + MenuWidth - 8f, y - 7f), 12f, Dim with { W = 0.75f }, TextAnchor.Right));
        }
    }

    /// <summary>文字列の幅の目安 [px]（半角と全角で分ける。字の幅の表は描画の側にしか無い）。</summary>
    public static float TextWidth(string text, float size)
    {
        ArgumentNullException.ThrowIfNull(text);
        return size * text.Sum(c => c < 0x2E80 ? 0.56f : 1.02f);
    }

    /// <summary>操作の一覧（[H] で出す）。</summary>
    public static (List<UiShapeDraw> Shapes, List<ScreenTextDraw> Text) Help(Vector2 screen, IReadOnlyList<(string Keys, string Action)> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var shapes = new List<UiShapeDraw>();
        var text = new List<ScreenTextDraw>();
        var half = (rows.Count + 1) / 2;
        const float rowHeight = 24f;
        const float columnWidth = 470f;
        var width = MathF.Min(screen.X - 40f, (2f * columnWidth) + 40f);
        var height = 70f + (half * rowHeight);
        var top = MathF.Max(16f, ((screen.Y - BaseHeight) * 0.5f) - (height * 0.5f));
        var left = (screen.X - width) * 0.5f;
        shapes.Add(UiShapeDraw.Rounded(new Vector2(screen.X * 0.5f, top + (height * 0.5f)), new Vector2(width, height), 12f, new Vector4(0.02f, 0.03f, 0.05f, 0.9f)));
        text.Add(new ScreenTextDraw("リプレイの操作  （H / F1 で閉じる）", new Vector2(screen.X * 0.5f, top + 14f), 22f, Gold, TextAnchor.Center));
        for (var i = 0; i < rows.Count; i++)
        {
            var column = i / half;
            var row = i % half;
            var x = left + 24f + (column * (width * 0.5f));
            var y = top + 54f + (row * rowHeight);
            text.Add(new ScreenTextDraw(rows[i].Keys, new Vector2(x, y), 16f, White));
            text.Add(new ScreenTextDraw(rows[i].Action, new Vector2(x + 170f, y), 16f, Dim));
        }

        return (shapes, text);
    }

    public static string Clock(float seconds)
    {
        seconds = MathF.Round(MathF.Max(0f, seconds) * 10f) / 10f; // 0.1 秒に丸めてから分を取る（59.96 → 1:00.0）
        var minutes = (int)(seconds / 60f);
        return string.Create(CultureInfo.InvariantCulture, $"{minutes}:{seconds - (minutes * 60f):00.0}");
    }

    public static string KindLabel(HighlightKind kind) => kind switch
    {
        HighlightKind.Exchange => "打ち合い",
        HighlightKind.NearMiss => "紙一重",
        HighlightKind.Graze => "皮一枚",
        HighlightKind.Counter => "カウンター",
        HighlightKind.Flurry => "連打",
        HighlightKind.Knockdown => "ダウン",
        HighlightKind.Rise => "立ち上がり",
        HighlightKind.KO => "KO",
        HighlightKind.OnePunch => "一撃",
        HighlightKind.BoneBreak => "骨折",
        HighlightKind.LimbLoss => "切断",
        HighlightKind.VoxelLoss => "大きな欠け",
        HighlightKind.Shatter => "砕け",
        HighlightKind.HeadSnap => "首が持っていかれる",
        _ => kind.ToString(),
    };

    /// <summary>見どころの色（種類のまとまりごと: 決着は金、壊れは橙、技は水色、手数は白、削れは紫）。</summary>
    public static Vector4 KindColor(HighlightKind kind) => kind switch
    {
        HighlightKind.Knockdown or HighlightKind.KO or HighlightKind.OnePunch or HighlightKind.Rise => Gold,
        HighlightKind.BoneBreak or HighlightKind.LimbLoss => new Vector4(1f, 0.45f, 0.15f, 1f),
        HighlightKind.Counter or HighlightKind.NearMiss or HighlightKind.Graze => new Vector4(0.35f, 0.95f, 1f, 1f),
        HighlightKind.Exchange or HighlightKind.Flurry => new Vector4(0.92f, 0.92f, 0.92f, 1f),
        _ => new Vector4(0.8f, 0.5f, 1f, 1f),
    };
}
