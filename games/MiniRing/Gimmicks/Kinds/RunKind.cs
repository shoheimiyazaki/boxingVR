using System.Text.Json.Nodes;
using MiniRing.Venues;

namespace MiniRing.Gimmicks.Kinds;

/// <summary>走り抜ける: 決まったまっすぐな道を、種付きの時刻表で走る箱。置き場所は、箱の中心が道の真ん中（関所）を通る点。</summary>
internal sealed class RunKind : IGimmickKind
{
    public string Name => "run";

    public bool TakesCue => false;

    public object Place(JsonObject values, GimmickLook look, GimmickPlacement at)
    {
        var (body, run, timing) = GimmickValues.Read<Values>(values, at.Where);
        body.NoVoxels(at.Where);
        return new VenueTrain(at.Name, [.. at.At], body.Box(at.Where), GimmickValues.Turn(run.Axis, at.Yaw, at.Where), run.Speed, run.Mass, run.Travel, timing.FirstAt, timing.Interval,
            timing.Jitter, timing.Warn, look.Color is { } color ? [.. color] : null, body.Material, look.Gap ?? 0.15f, look.Model);
    }

    private sealed record Values(GimmickBody Body, Drive Run, Timetable Timing);

    /// <param name="Axis">走る向き（X, Z。置いた回転の前）。</param>
    /// <param name="Speed">走る速さ [m/s]。</param>
    /// <param name="Mass">質量 [kg]（先読みの見積もり用。物理の箱は止められない）。</param>
    /// <param name="Travel">関所から出発点・終点までの距離 [m]。</param>
    private sealed record Drive(float[] Axis, float Speed, float Mass, float Travel);

    private sealed record Timetable(float FirstAt, float Interval, float Jitter, float Warn);
}
