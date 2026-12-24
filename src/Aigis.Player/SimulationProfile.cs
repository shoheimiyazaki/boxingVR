using System.Globalization;
using System.Text;

namespace Aigis.Player;

/// <summary>
/// Opt-in record of what the simulation worker of <see cref="FixedSimulation{TInput,TSnapshot}"/> does with real time: how long
/// every step took, how much of it was the copy for the presentation, and how much wall time was dropped because the worker was late.
/// <see cref="FrameProfiler"/> cannot see any of this: presentation keeps its rate while the match itself runs in slow motion.
/// Written by the worker only; read <see cref="Report"/> after the simulation is disposed.
/// </summary>
public sealed class SimulationProfile
{
    private readonly List<double> _steps = [];
    private readonly List<double> _captures = [];
    private double _pendingCapture;
    private double _lost;
    private double _worstLost;

    /// <summary>Physics steps grouped into one display-sized frame in the report (240 Hz steps: 4 = 1/60 s, the unit of the Arena's <c>perf</c>).</summary>
    public int StepsPerFrame { get; init; } = 4;

    /// <summary>The part of the step now running that was spent copying the scene for the presentation.</summary>
    public void AddCapture(double milliseconds) => _pendingCapture += milliseconds;

    /// <summary>One finished step (its time includes the copy) and the wall time dropped after it.</summary>
    public void AddStep(double milliseconds, double lostMilliseconds)
    {
        _steps.Add(milliseconds);
        _captures.Add(_pendingCapture);
        _pendingCapture = 0d;
        _lost += lostMilliseconds;
        _worstLost = Math.Max(_worstLost, lostMilliseconds);
    }

    /// <summary>Wall time the match fell behind, in total [ms].</summary>
    public double LostMilliseconds => _lost;

    public string Report(float stepSeconds = 1f / 240f)
    {
        var frames = new List<double>();
        for (var i = 0; i + StepsPerFrame <= _steps.Count; i += StepsPerFrame)
        {
            frames.Add(_steps.Skip(i).Take(StepsPerFrame).Sum());
        }

        if (frames.Count == 0)
        {
            return "--- simulation: no full frame was stepped ---";
        }

        var copies = _captures.Where(c => c > 0d).Order().ToList();
        frames.Sort();
        var simulated = _steps.Count * (double)stepSeconds * 1000d;
        var text = new StringBuilder();
        text.AppendLine("--- simulation worker ---");
        text.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"  {StepsPerFrame} steps, copies included: mean={frames.Average():0.00} p50={Percentile(frames, 0.5):0.00} p99={Percentile(frames, 0.99):0.00} max={frames[^1]:0.00} ms over {frames.Count}"));
        text.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"  one scene copy: mean={(copies.Count > 0 ? copies.Average() : 0):0.00} p99={(copies.Count > 0 ? Percentile(copies, 0.99) : 0):0.00} max={(copies.Count > 0 ? copies[^1] : 0):0.00} ms, {copies.Count} copies"));
        text.Append(string.Create(CultureInfo.InvariantCulture,
            $"  dropped behind real time: {_lost:0} ms of {simulated:0} ms simulated ({100d * _lost / simulated:0.0} %), longest {_worstLost:0.0} ms"));
        return text.ToString();
    }

    private static double Percentile(List<double> sorted, double fraction)
        => sorted[Math.Clamp((int)Math.Ceiling(fraction * sorted.Count) - 1, 0, sorted.Count - 1)];
}
