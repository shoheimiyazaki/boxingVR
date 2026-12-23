using System.Text.Json.Nodes;
using MiniRing.Venues;

namespace MiniRing.Gimmicks.Kinds;

/// <summary>支えを離す: 支えに付いた物が、筋書きの合図で前触れ（垂れる・傾く）を始め、終わりに支えを離れて、落ちる・倒れる。置き場所は箱の中心。</summary>
internal sealed class ReleaseKind : IGimmickKind
{
    internal const string KindName = "release";

    public string Name => KindName;

    public bool BeforeFighters => false;

    public bool TakesCue => true;

    public Type SpecType => typeof(VenueLoad);

    public IGimmickSpec Place(JsonObject values, GimmickPlacement at)
    {
        var (body, release) = GimmickValues.Read<Values>(values, at.Where);
        return new VenueLoad(at.Name, [.. at.At], body.Box(at.Where), body.Material, at.Yaw, body.Voxels(at.Where), release.Sag, release.Lean, release.Hinge);
    }

    public IGimmick Build(IGimmickSpec spec, IGimmickHost host) => new ReleaseGimmick((VenueLoad)spec, host);

    public void ValidateAll(string venue, IReadOnlyList<IGimmickSpec> specs)
    {
        if (specs.Count > VenueCollapse.MaxLoads)
        {
            throw new ArgumentException($"会場 {venue} の崩れる物は {VenueCollapse.MaxLoads} 個までです。");
        }
    }

    private sealed record Values(GimmickBody Body, Support Release);

    /// <param name="Sag">前触れの間に支えが下がる深さ [m]。</param>
    /// <param name="Lean">前触れの間に傾く角（物の X 軸・Z 軸まわり [度]）。</param>
    /// <param name="Hinge">支えの点（物の座標 [m]）。無ければ中心。</param>
    private sealed record Support(float Sag = 0f, float[]? Lean = null, float[]? Hinge = null);
}
