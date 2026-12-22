using System.Text.Json.Nodes;
using MiniRing.Venues;

namespace MiniRing.Gimmicks.Kinds;

/// <summary>支えを離す: 支えに付いた物が、筋書きの合図で前触れ（垂れる・傾く）を始め、終わりに支えを離れて、落ちる・倒れる。置き場所は箱の中心。</summary>
internal sealed class ReleaseKind : IGimmickKind
{
    public string Name => "release";

    public bool TakesCue => true;

    public object Place(JsonObject values, GimmickLook look, GimmickPlacement at)
    {
        var (body, release) = GimmickValues.Read<Values>(values, at.Where);
        return new VenueLoad(at.Name, [.. at.At], body.Box(at.Where), body.Material, at.Yaw, body.Voxels(at.Where), release.Sag, release.Lean, release.Hinge);
    }

    private sealed record Values(GimmickBody Body, Support Release);

    /// <param name="Sag">前触れの間に支えが下がる深さ [m]。</param>
    /// <param name="Lean">前触れの間に傾く角（物の X 軸・Z 軸まわり [度]）。</param>
    /// <param name="Hinge">支えの点（物の座標 [m]）。無ければ中心。</param>
    private sealed record Support(float Sag = 0f, float[]? Lean = null, float[]? Hinge = null);
}
