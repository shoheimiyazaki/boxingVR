using System.Text.Json.Nodes;
using MiniRing.Venues;

namespace MiniRing.Gimmicks.Kinds;

/// <summary>壊れる板: 足元で留まった板。打撃で削れ、つながりか留めが切れた所から落ちる。上面は足の下の面でもある。置き場所は箱の中心。</summary>
internal sealed class SlabKind : IGimmickKind
{
    internal const string KindName = "slab";

    public string Name => KindName;

    public bool BeforeFighters => false;

    public bool TakesCue => false;

    public Type SpecType => typeof(VenueWall);

    public IGimmickSpec Place(JsonObject values, GimmickPlacement at)
    {
        var (body, footing) = GimmickValues.Read<Values>(values, at.Where);
        return new VenueWall(at.Name, [.. at.At], body.Box(at.Where), at.Yaw, body.Material, body.Voxels(at.Where), footing.Bond);
    }

    public IGimmick Build(IGimmickSpec spec, IGimmickHost host) => new SlabGimmick((VenueWall)spec, host);

    public void ValidateAll(string venue, IReadOnlyList<IGimmickSpec> specs)
    {
        if (specs.Count > VenueWall.MaxWalls)
        {
            throw new ArgumentException($"会場 {venue} の壁は {VenueWall.MaxWalls} 枚までです。");
        }

        var cells = specs.Cast<VenueWall>().Sum(w => w.CellCount);
        if (cells > VenueWall.MaxVenueCells)
        {
            throw new ArgumentException($"会場 {venue} の壁のセルは合わせて {cells} 個です（{VenueWall.MaxVenueCells} 個まで: 壁の当たりは毎歩の重さ）。");
        }
    }

    private sealed record Values(GimmickBody Body, Foot Footing);

    /// <param name="Bond">足元の留め: <c>rigid</c>（切れない）か <c>mortar</c>（目地の引張の強さで切れる）。</param>
    private sealed record Foot(string Bond);
}
