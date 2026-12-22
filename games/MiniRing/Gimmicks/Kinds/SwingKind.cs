using System.Text.Json.Nodes;
using MiniRing.Venues;

namespace MiniRing.Gimmicks.Kinds;

/// <summary>吊って振る: 点から吊った物が、重力で振れる。運転する力と、吊り点の旋回は任意。置き場所は吊り点。</summary>
internal sealed class SwingKind : IGimmickKind
{
    internal const string KindName = "swing";

    public string Name => KindName;

    public bool BeforeFighters => false;

    public bool TakesCue => false;

    public Type SpecType => typeof(VenueSwing);

    public IGimmickSpec Place(JsonObject values, GimmickPlacement at)
    {
        var (body, swing) = GimmickValues.Read<Values>(values, at.Where);
        if (body.Material != "steel")
        {
            throw new ArgumentException($"{at.Where}: 吊る球の Material は steel だけです（{body.Material}）。");
        }

        VenueSlew? slew = null;
        if (swing.Slew is { } s)
        {
            var axis = GimmickValues.Turn(s.Axis, at.Yaw, at.Where);
            slew = new VenueSlew([at.At[0] + axis[0], at.At[2] + axis[1]], [.. s.Range], s.Speed, [.. s.Dwell]);
        }

        return new VenueSwing(at.Name, [.. at.At], swing.Length, body.Ball(at.Where), swing.Amplitude, GimmickValues.Turn(swing.Direction, at.Yaw, at.Where), swing.Start, swing.Power,
            body.Voxels(at.Where), slew);
    }

    public IGimmick Build(IGimmickSpec spec, IGimmickHost host) => new SwingGimmick((VenueSwing)spec, host);

    public void ValidateAll(string venue, IReadOnlyList<IGimmickSpec> specs)
    {
        if (specs.Count > VenueSwing.MaxSwings)
        {
            throw new ArgumentException($"会場 {venue} の鉄球は {VenueSwing.MaxSwings} 個までです。");
        }
    }

    private sealed record Values(GimmickBody Body, Drive Swing);

    /// <param name="Length">吊り点から物の中心までの長さ [m]。</param>
    /// <param name="Amplitude">保つ振れ幅 [度]。</param>
    /// <param name="Direction">振る向き（X, Z。置いた回転の前）。</param>
    /// <param name="Start">始めの角 [度]。</param>
    /// <param name="Power">振りへ足せる仕事率の上限 [W]（0 なら運転しない）。</param>
    /// <param name="Slew">吊り点の旋回。</param>
    private sealed record Drive(float Length, float Amplitude, float[] Direction, float Start, float Power = 0f, Turning? Slew = null);

    /// <param name="Axis">旋回の軸（吊り点からの水平のずれ X, Z [m]）。</param>
    /// <param name="Range">旋回する角の範囲 [度]（最小・最大）。</param>
    /// <param name="Speed">旋回の速さ [度/s]。</param>
    /// <param name="Dwell">1 つの向きに留まる時間の範囲 [s]（最小・最大。種から引く）。</param>
    private sealed record Turning(float[] Axis, float[] Range, float Speed, float[] Dwell);
}
