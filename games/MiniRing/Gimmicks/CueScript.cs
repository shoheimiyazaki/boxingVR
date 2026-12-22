namespace MiniRing.Gimmicks;

/// <summary>1 ラウンドの筋書きの進行: 時計を進め、時刻が来た物へ合図を送る。いつ・どれに合図を送るかだけを持つ（力・姿勢は受ける側が決める）。</summary>
public sealed class CueScript(CueSheet sheet, IReadOnlyList<IGimmick> targets, int seed)
{
    private int _next;
    private float _clock;

    /// <summary>このラウンドの筋書き（受ける物は会場の並びの番号）。</summary>
    public IReadOnlyList<CueEntry> Plan { get; } = sheet.Plan(targets.Count, seed);

    public void Advance(float dt)
    {
        _clock += dt;
        while (_next < Plan.Count && Plan[_next].At <= _clock)
        {
            var entry = Plan[_next++];
            targets[entry.Target].Trigger(entry.Warn);
        }
    }
}
