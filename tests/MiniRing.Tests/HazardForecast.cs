using System.Numerics;
using MiniRing.Gimmicks.Kinds;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>試験用: 手で作った様子から先読みを作る（試合では、置いたギミックが自分の様子を同じ受け皿へ出す）。</summary>
internal static class HazardForecast
{
    public static HazardField Of(IReadOnlyList<SwingView> swings, Vector3 gravity, IReadOnlyList<PressView>? presses = null, IReadOnlyList<TrainView>? trains = null, IReadOnlyList<LoadView>? loads = null)
    {
        var sink = new HazardSink(gravity);
        foreach (var view in swings)
        {
            SwingGimmick.Forecast(view, sink);
        }

        foreach (var view in presses ?? [])
        {
            PressGimmick.Forecast(view, sink);
        }

        foreach (var view in trains ?? [])
        {
            RunGimmick.Forecast(view, sink);
        }

        foreach (var view in loads ?? [])
        {
            ReleaseGimmick.Forecast(view, sink);
        }

        return new HazardField(sink);
    }
}
