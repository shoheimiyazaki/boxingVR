using System.Text.Json.Nodes;
using MiniRing.Venues;

namespace MiniRing.Gimmicks.Kinds;

/// <summary>壊れる板: 足元で留まった板。打撃で削れ、つながりか留めが切れた所から落ちる。上面は足の下の面でもある。置き場所は箱の中心。</summary>
internal sealed class SlabKind : IGimmickKind
{
    public string Name => "slab";

    public bool TakesCue => false;

    public object Place(JsonObject values, GimmickLook look, GimmickPlacement at)
    {
        var (body, footing) = GimmickValues.Read<Values>(values, at.Where);
        return new VenueWall(at.Name, [.. at.At], body.Box(at.Where), at.Yaw, body.Material, body.Voxels(at.Where), footing.Bond);
    }

    private sealed record Values(GimmickBody Body, Foot Footing);

    /// <param name="Bond">足元の留め: <c>rigid</c>（切れない）か <c>mortar</c>（目地の引張の強さで切れる）。</param>
    private sealed record Foot(string Bond);
}
