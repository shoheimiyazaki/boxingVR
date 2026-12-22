using System.Text.Json.Nodes;
using MiniRing.Venues;

namespace MiniRing.Gimmicks.Kinds;

/// <summary>押し下げる: 決まった周期と力の上限で、箱を下へ押し、戻す。置き場所は上がりきった箱の中心。</summary>
internal sealed class PressKind : IGimmickKind
{
    public string Name => "press";

    public bool TakesCue => false;

    public object Place(JsonObject values, GimmickLook look, GimmickPlacement at)
    {
        var (body, press, timing) = GimmickValues.Read<Values>(values, at.Where);
        body.NoVoxels(at.Where);
        if (at.Yaw != 0f || body.Material != "steel")
        {
            throw new ArgumentException($"{at.Where}: 押し下げる板は、回さない（Yaw 0）鋼（steel）の箱だけです。");
        }

        return new VenuePress(at.Name, [.. at.At], body.Box(at.Where), press.Stroke, timing.Period, timing.Phase, timing.Warn, press.DownSpeed, press.UpSpeed, press.Dwell,
            press.Pressure, press.PistonArea, look.Color is { } color ? [.. color] : null);
    }

    private sealed record Values(GimmickBody Body, Drive Press, Cycle Timing);

    /// <param name="Stroke">下りる距離 [m]。</param>
    /// <param name="DownSpeed">下りる速さ [m/s]。</param>
    /// <param name="UpSpeed">上がる速さ [m/s]。</param>
    /// <param name="Dwell">下で止まる時間 [s]。</param>
    /// <param name="Pressure">油圧 [Pa]。</param>
    /// <param name="PistonArea">ピストンの断面積 [m²]（力の上限 = 油圧 × これ）。</param>
    private sealed record Drive(float Stroke, float DownSpeed, float UpSpeed, float Dwell, float Pressure, float PistonArea);

    /// <param name="Period">1 周期 [s]。</param>
    /// <param name="Phase">最初の周期の遅れ [s]。</param>
    /// <param name="Warn">前触れの長さ [s]。</param>
    private sealed record Cycle(float Period, float Warn, float Phase = 0f);
}
