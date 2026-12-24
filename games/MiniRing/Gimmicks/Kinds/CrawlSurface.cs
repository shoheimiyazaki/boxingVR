using System.Numerics;
using MiniRing.Voxels;

namespace MiniRing.Gimmicks.Kinds;

/// <summary>爪を掛けた 1 点: 体の部位（<see cref="Part"/>、null は床）に貼り付いた座標。部位が動けば一緒に動く。</summary>
internal readonly record struct Foothold(VoxelPart? Part, Vector3 Local, Vector3 LocalNormal);

/// <summary>
/// 這う生き物が触れる面: 体の部位のボクセル（いま残っている肉の面。食い破った穴の中も面）と床。この歩の部位の位置を 1 度だけ読み、
/// 全部の生き物が使う。読むだけで、試合の状態は変えない。
/// </summary>
internal sealed class CrawlSurface(IGimmickHost host)
{
    private readonly List<Patch> _patches = [];
    private readonly Dictionary<Aigis.Physics.Voxels.VoxelBody, int> _byBody = []; // 頭は 2 つの格子（頭蓋骨と顔の層）が 1 つの剛体に乗る

    internal readonly record struct Patch(Fighter Owner, VoxelPart Part, Vector3 Center, Quaternion Turn, Quaternion Inverse, float Reach, Vector3 Velocity, Vector3 Spin, Vector3 Position);

    internal readonly record struct Contact(Vector3 Point, Vector3 Normal, Patch? Patch);

    public IReadOnlyList<Patch> Patches => _patches;

    /// <summary>この歩の部位の位置を読む。</summary>
    public void Refresh()
    {
        _patches.Clear();
        _byBody.Clear();
        foreach (var fighter in host.Fighters)
        {
            var body = fighter.Voxels;
            foreach (var part in body is null ? [] : body.Face is { } face ? body.Parts.Append(face) : body.Parts)
            {
                var state = host.World.GetState(part.Body.BodyId);
                var center = state.Position + Vector3.Transform(part.Body.GridCenterLocal, state.Orientation);
                _byBody[part.Body] = _patches.Count;
                _patches.Add(new Patch(fighter, part, center, state.Orientation, Quaternion.Conjugate(state.Orientation), part.Body.Grid.HalfExtents.Length(),
                    state.LinearVelocity, state.AngularVelocity, state.Position));
            }
        }
    }

    public Patch? PatchOf(VoxelPart? part) => part is not null && _byBody.TryGetValue(part.Body, out var i) ? _patches[i] : null;

    /// <summary>爪の点の今の位置と面の向き。部位が無くなっていれば（ちぎれた・消えた）null。</summary>
    public (Vector3 Point, Vector3 Normal)? World(in Foothold hold)
    {
        if (hold.Part is null)
        {
            return (hold.Local, hold.LocalNormal);
        }

        return PatchOf(hold.Part) is { } p ? (p.Center + Vector3.Transform(hold.Local, p.Turn), Vector3.Transform(hold.LocalNormal, p.Turn)) : null;
    }

    public static Foothold Hold(in Contact contact) => contact.Patch is { } p
        ? new Foothold(p.Part, Vector3.Transform(contact.Point - p.Center, p.Inverse), Vector3.Transform(contact.Normal, p.Inverse))
        : new Foothold(null, contact.Point, contact.Normal);

    public static Vector3 VelocityAt(in Patch patch, Vector3 point) => patch.Velocity + Vector3.Cross(patch.Spin, point - patch.Position);

    public float FloorBelow(Vector3 point) => host.Terrain.Below(point, 0.12f).Y;

    /// <summary>点が肉の中か。</summary>
    public Patch? Inside(Vector3 point)
    {
        foreach (var patch in _patches)
        {
            if (Vector3.DistanceSquared(point, patch.Center) < patch.Reach * patch.Reach && patch.Part.Body.Grid.FilledCellAt(Vector3.Transform(point - patch.Center, patch.Inverse)) >= 0)
            {
                return patch;
            }
        }

        return null;
    }

    /// <summary><paramref name="from"/> から <paramref name="way"/>（単位）へ <paramref name="length"/> [m] の間で、最初に触れる面。始めから肉の中なら、その点。</summary>
    public Contact? Along(Vector3 from, Vector3 way, float length)
    {
        Contact? nearest = null;
        var reach = length;
        foreach (var patch in _patches)
        {
            var toCenter = patch.Center - from;
            var along = Math.Clamp(Vector3.Dot(toCenter, way), 0f, reach);
            if (Vector3.DistanceSquared(from + (way * along), patch.Center) > patch.Reach * patch.Reach)
            {
                continue;
            }

            var grid = patch.Part.Body.Grid;
            var start = Vector3.Transform(from - patch.Center, patch.Inverse);
            var step = Vector3.Transform(way, patch.Inverse);
            var pace = 0.4f * MathF.Min(grid.CellSize.X, MathF.Min(grid.CellSize.Y, grid.CellSize.Z));
            for (var t = 0f; t <= reach; t += pace)
            {
                var at = start + (step * t);
                if (grid.FilledCellAt(at) >= 0)
                {
                    reach = t;
                    var normal = NormalAt(grid, at);
                    nearest = new Contact(from + (way * t), Vector3.Transform(normal == Vector3.Zero ? -step : normal, patch.Turn), patch);
                    break;
                }
            }
        }

        var floor = FloorBelow(from);
        if (way.Y < -1e-4f && !float.IsNegativeInfinity(floor) && (from.Y - floor) / -way.Y is var down && down <= reach && down >= 0f)
        {
            return new Contact(from + (way * down), Vector3.UnitY, null);
        }

        // 段の側面（リングの台・箱）: 進む先の点が、その真下の面より低ければ、そこは段の中。
        if (nearest is null && !Buried(from))
        {
            for (var t = SideStep; t <= reach; t += SideStep)
            {
                var at = from + (way * t);
                if (Buried(at))
                {
                    var x = Buried(at with { Y = from.Y } + new Vector3(0.03f, 0f, 0f)) ? 0f : 1f;
                    x -= Buried(at with { Y = from.Y } - new Vector3(0.03f, 0f, 0f)) ? 0f : 1f;
                    var z = Buried(at with { Y = from.Y } + new Vector3(0f, 0f, 0.03f)) ? 0f : 1f;
                    z -= Buried(at with { Y = from.Y } - new Vector3(0f, 0f, 0.03f)) ? 0f : 1f;
                    var out_ = new Vector3(x, 0f, z);
                    return new Contact(from + (way * (t - SideStep)), out_ == Vector3.Zero ? Vector3.UnitY : Vector3.Normalize(out_), null);
                }
            }
        }

        return nearest;
    }

    private const float SideStep = 0.005f;

    private bool Buried(Vector3 point) => FloorBelow(point) > point.Y + 0.002f;

    /// <summary>面の向き: まわり 2 セルの、空いている側（ボクセルの段差をならす）。</summary>
    private static Vector3 NormalAt(Aigis.Foundation.Voxels.VoxelGrid grid, Vector3 local)
    {
        var sum = Vector3.Zero;
        for (var x = -2; x <= 2; x++)
        {
            for (var y = -2; y <= 2; y++)
            {
                for (var z = -2; z <= 2; z++)
                {
                    var offset = new Vector3(x, y, z);
                    if (offset != Vector3.Zero && grid.FilledCellAt(local + (offset * grid.CellSize)) < 0)
                    {
                        sum += offset / offset.LengthSquared();
                    }
                }
            }
        }

        return sum.LengthSquared() > 1e-4f ? Vector3.Normalize(sum) : Vector3.Zero;
    }
}
