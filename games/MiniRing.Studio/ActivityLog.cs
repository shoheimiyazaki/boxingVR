using System.Numerics;
using Aigis.Render;

namespace MiniRing.Studio;

/// <summary>窓の左の帯の「活動の流れ」: 新しい行が上、最大 8 行、古い行は薄くなる。どのスレッドからも書ける。</summary>
public sealed class ActivityLog
{
    public const int MaxLines = 8;
    private readonly object _gate = new();
    private readonly List<(string Text, double At)> _lines = [];

    public void Add(string text, double now)
    {
        if (string.IsNullOrWhiteSpace(text)) { return; }
        lock (_gate)
        {
            _lines.Insert(0, (text.Trim(), now));
            if (_lines.Count > MaxLines) { _lines.RemoveRange(MaxLines, _lines.Count - MaxLines); }
        }
    }

    public IReadOnlyList<string> Lines
    {
        get { lock (_gate) { return [.. _lines.Select(l => l.Text)]; } }
    }

    public IReadOnlyList<ScreenTextDraw> Text(Vector2 screen)
    {
        var list = new List<ScreenTextDraw>();
        lock (_gate)
        {
            for (var i = 0; i < _lines.Count; i++)
            {
                var alpha = i == 0 ? 1f : MathF.Max(0.25f, 0.85f - (0.1f * i));
                list.Add(new ScreenTextDraw(_lines[i].Text, new Vector2(16f, 56f + (i * 22f)), 17f, new Vector4(0.95f, 0.95f, 0.95f, alpha)));
            }
        }
        list.Add(new ScreenTextDraw("活動の流れ", new Vector2(16f, 30f), 16f, new Vector4(0.6f, 0.8f, 1f, 0.9f)));
        return list;
    }
}
