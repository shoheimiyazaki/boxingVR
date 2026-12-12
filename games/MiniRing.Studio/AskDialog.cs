using System.Globalization;
using System.Numerics;
using Aigis.Render;

namespace MiniRing.Studio;

/// <summary>
/// エージェントからの質問（MCP の <c>ask_user</c>）を窓に出す 1 枚のカード: 質問と、選択肢のボタン（最大 <see cref="MaxOptions"/> 個、番号キー 1〜4 かクリックで答える）。
/// 答え（または時間切れ）は <see cref="Wait"/> を待つ側（つなぎの仕事）へ返る。描画と当たりの判定は同じ配置（<see cref="Layout"/>）から出す。描画だけ（試合の計算には入らない）。
/// </summary>
public sealed class AskDialog
{
    public const int MaxOptions = 4;
    public const float Width = 520f;
    private const float ButtonHeight = 44f;
    private const float ButtonGap = 10f;

    private readonly TaskCompletionSource<int> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public AskDialog(string question, IReadOnlyList<string> options)
    {
        Question = question;
        Options = [.. options.Take(MaxOptions)];
    }

    public string Question { get; }

    public IReadOnlyList<string> Options { get; }

    public bool IsAnswered => _answer.Task.IsCompleted;

    /// <summary>番号（0 始まり）で答える。すでに答えが出ていれば無視。範囲外は無視して false。</summary>
    public bool Answer(int index)
    {
        if (index < 0 || index >= Options.Count) { return false; }
        return _answer.TrySetResult(index);
    }

    /// <summary>答えを <paramref name="timeout"/> まで待つ。時間切れなら null。</summary>
    public int? Wait(TimeSpan timeout)
        => _answer.Task.Wait(timeout) ? _answer.Task.Result : null;

    /// <summary>カードとボタンの矩形（画面の真ん中）。</summary>
    public (Vector2 Center, Vector2 Size, IReadOnlyList<(Vector2 Center, Vector2 Size)> Buttons) Layout(Vector2 screen)
    {
        var height = 96f + (Options.Count * (ButtonHeight + ButtonGap)) + 30f;
        var center = new Vector2(screen.X / 2f, screen.Y / 2f);
        var top = center.Y - (height / 2f);
        var buttons = new List<(Vector2, Vector2)>();
        for (var i = 0; i < Options.Count; i++)
        {
            buttons.Add((new Vector2(center.X, top + 96f + (i * (ButtonHeight + ButtonGap)) + (ButtonHeight / 2f)), new Vector2(Width - 56f, ButtonHeight)));
        }
        return (center, new Vector2(Width, height), buttons);
    }

    /// <summary>クリックの位置のボタンの番号。無ければ -1。</summary>
    public int HitTest(Vector2 point, Vector2 screen)
    {
        var (_, _, buttons) = Layout(screen);
        for (var i = 0; i < buttons.Count; i++)
        {
            var (c, s) = buttons[i];
            if (MathF.Abs(point.X - c.X) <= s.X / 2f && MathF.Abs(point.Y - c.Y) <= s.Y / 2f) { return i; }
        }
        return -1;
    }

    public (IReadOnlyList<UiShapeDraw> Shapes, IReadOnlyList<ScreenTextDraw> Texts) Build(Vector2 screen, Vector2 mouse)
    {
        var (center, size, buttons) = Layout(screen);
        var shapes = new List<UiShapeDraw>
        {
            // 画面全体を少し暗くして、カードを浮かせる
            new(new Vector2(screen.X / 2f, screen.Y / 2f), screen, new Vector4(0f, 0f, 0.02f, 0.45f)),
            new(center, size, new Vector4(0.045f, 0.055f, 0.09f, 0.96f), new Vector4(16f), new Vector4(0.93f, 0.74f, 0.25f, 0.7f), 1.5f, 8f),
            UiShapeDraw.Rounded(new Vector2(center.X, center.Y - (size.Y / 2f) + 3f), new Vector2(size.X - 32f, 3f), 1.5f, new Vector4(0.93f, 0.74f, 0.25f, 1f)),
        };
        var texts = new List<ScreenTextDraw>
        {
            new("エージェントからの質問", new Vector2(center.X - (size.X / 2f) + 28f, center.Y - (size.Y / 2f) + 18f), 14f, new Vector4(0.93f, 0.74f, 0.25f, 1f)),
            new(Question, new Vector2(center.X - (size.X / 2f) + 28f, center.Y - (size.Y / 2f) + 44f), 22f, new Vector4(0.96f, 0.97f, 1f, 1f)),
        };
        var hover = HitTest(mouse, screen);
        for (var i = 0; i < buttons.Count; i++)
        {
            var (c, s) = buttons[i];
            var hot = i == hover;
            shapes.Add(new UiShapeDraw(c, s, hot ? new Vector4(0.93f, 0.74f, 0.25f, 1f) : new Vector4(0.14f, 0.17f, 0.25f, 1f), new Vector4(10f),
                hot ? new Vector4(1f, 0.9f, 0.5f, 1f) : new Vector4(0.42f, 0.47f, 0.56f, 0.8f), 1.2f));
            var ink = hot ? new Vector4(0.05f, 0.06f, 0.10f, 1f) : new Vector4(0.96f, 0.97f, 1f, 1f);
            texts.Add(new ScreenTextDraw((i + 1).ToString(CultureInfo.InvariantCulture), new Vector2(c.X - (s.X / 2f) + 18f, c.Y - 12f), 20f, hot ? ink : new Vector4(0.93f, 0.74f, 0.25f, 1f)));
            texts.Add(new ScreenTextDraw(Options[i], new Vector2(c.X - (s.X / 2f) + 48f, c.Y - 11f), 19f, ink));
        }
        texts.Add(new ScreenTextDraw("クリックか番号キー（1〜" + Math.Max(1, Options.Count).ToString(CultureInfo.InvariantCulture) + "）で答える", new Vector2(center.X, center.Y + (size.Y / 2f) - 26f), 13f, new Vector4(0.62f, 0.68f, 0.78f, 1f), TextAnchor.Center));
        return (shapes, texts);
    }
}
