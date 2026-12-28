using System.Numerics;
using Aigis.Render;
using MiniRing.Voxels;

namespace MiniRing.Attire;

/// <summary>
/// たすき（描画だけ）: 両肩の前から脇の下を通り、背中で交わる 1 本の輪の帯と、左の脇の前の結び目から垂れる 2 本の端。粒を距離の拘束でつなぐ（PBD、<see cref="ClothPanel"/> と同じ考え）。
/// 輪は胸の表（着せたときの形）に当たり、締めてあるので <see cref="Slack"/> より動かない。垂れた端は自由に揺れる。
/// 刃が帯を断つと締まりが無くなり、体を滑って落ちる。体の状態を読むだけで、体を押さない。
/// </summary>
internal sealed class TasukiCloth
{
    /// <summary>帯の幅と、縦の粒の間隔 [m]。</summary>
    private const float Width = 0.05f;
    private const float Spacing = 0.03f;
    private const int Columns = 3;
    private const int TailRows = 9;
    private const float Thickness = 0.005f;

    /// <summary>締めた帯が、掛けた場所から動ける長さ [m] と、断たれた後にその長さが伸びる速さ [m/s]。</summary>
    private const float Slack = 0.012f;
    private const float Loosen = 0.5f;

    /// <summary>体の表から浮かせる高さ [m]。背中で上になる側は、もう帯 1 枚ぶん浮かせる。</summary>
    private const float Skin = 0.011f;

    private const float AirDrag = 1.6f;
    private const int Iterations = 6;

    /// <summary>
    /// 帯の道（胸の箱の −1〜1、前が +Z）: 背中の真ん中 → 肩 → 前 → 脇の下 → 背中の真ん中 → 反対の肩 → 前 → 脇の下 → 初めへ（8 の字の輪）。
    /// </summary>
    private static readonly Vector3[] Path =
    [
        new(0f, 0.2f, -1f), new(0.36f, 0.72f, -1f), new(0.52f, 1f, 0f), new(0.55f, 0.62f, 1f), new(0.7f, 0.1f, 1f), new(1f, -0.3f, 0.2f), new(0.72f, -0.24f, -1f),
        new(0f, 0.2f, -1f), new(-0.36f, 0.72f, -1f), new(-0.52f, 1f, 0f), new(-0.55f, 0.62f, 1f), new(-0.7f, 0.1f, 1f), new(-1f, -0.3f, 0.2f), new(-0.72f, -0.24f, -1f),
    ];

    /// <summary>結び目の場所（<see cref="Path"/> の番号: 脇の前）。</summary>
    private const int KnotAt = 4;

    private static readonly Vector3 FreshBlood = new(0.42f, 0.02f, 0.03f);

    private readonly VoxelPart _chest;
    private readonly ClothField _field;
    private readonly Vector3 _color;
    private readonly int _loop; // 輪の粒の数（この後ろは垂れた端）
    private readonly int _knot;
    private readonly Vector3[] _seat;
    private readonly float[] _skin;
    private readonly int[] _under; // 板の下の体のセル
    private readonly Vector3[] _position;
    private readonly Vector3[] _previous;
    private readonly (int A, int B, int C, int D)[] _quads;
    private readonly bool[] _whole;
    private readonly float[] _stain;
    private readonly (int A, int B, float Length, float Stiffness, int Quad)[] _links;
    private Matrix4x4 _before;
    private float _loose;
    private float _age;
    private bool _cut;

    private TasukiCloth(VoxelPart chest, ClothField field, Vector3 color, List<Vector3> rest, List<float> skin, int loop, int knot, List<(int A, int B, int C, int D)> quads)
    {
        (_chest, _field, _color, _loop, _knot) = (chest, field, color, loop, knot);
        _seat = [.. rest];
        _skin = [.. skin];
        _before = chest.Body.GridToWorld();
        _position = [.. rest.Select(p => Vector3.Transform(p, _before))];
        _previous = [.. _position];
        _quads = [.. quads];
        _whole = [.. quads.Select(_ => true)];
        _stain = new float[quads.Count];
        _under = [.. quads.Select(q => NearestSurface(chest, 0.25f * (rest[q.A] + rest[q.B] + rest[q.C] + rest[q.D])))];
        var links = new List<(int, int, float, float, int)>();
        void Link(int a, int b, float stiffness, int quad) => links.Add((a, b, Vector3.Distance(rest[a], rest[b]), stiffness, quad));
        for (var i = 0; i < quads.Count; i++)
        {
            var (a, b, c, d) = quads[i];
            Link(a, b, 1f, i);
            Link(c, d, 1f, i);
            Link(a, c, 1f, i);
            Link(b, d, 1f, i);
            Link(a, d, 0.5f, i);
            Link(b, c, 0.5f, i);
        }

        _links = [.. links];
    }

    /// <summary>まだ残っている板の数。</summary>
    public int Whole => _whole.Count(w => w);

    /// <summary>輪の粒と垂れた端の粒の場所（テスト用）。</summary>
    internal ReadOnlySpan<Vector3> Loop => _position.AsSpan(0, _loop);

    internal ReadOnlySpan<Vector3> Tails => _position.AsSpan(_loop);

    /// <summary>胸 <paramref name="chest"/> に掛ける。上着の殻の上にも掛かるよう、<paramref name="lift"/> [m] だけ表から離す。</summary>
    public static TasukiCloth Tie(VoxelPart chest, string color, float lift)
    {
        var field = new ClothField(chest.Body.Grid);
        var half = chest.Body.Grid.HalfExtents;

        // 道をなめらかにつなぎ、体の表へ寄せてから、同じ間隔に取り直す。
        const int fine = 24;
        var dense = new List<Vector3>();
        for (var s = 0; s < Path.Length; s++)
        {
            for (var k = 0; k < fine; k++)
            {
                Vector3 P(int i) => Path[(s + i + Path.Length) % Path.Length] * half;
                var smooth = Spline(P(-1), P(0), P(1), P(2), (float)k / fine);
                dense.Add(Onto(field, smooth, lift + Skin, out _));
            }
        }

        var reach = new float[dense.Count + 1];
        for (var i = 0; i < dense.Count; i++)
        {
            reach[i + 1] = reach[i] + Vector3.Distance(dense[i], dense[(i + 1) % dense.Count]);
        }

        var rows = Math.Max(24, (int)MathF.Round(reach[^1] / Spacing));
        Vector3 At(int row)
        {
            var want = reach[^1] * (((row % rows) + rows) % rows) / rows;
            var found = Array.BinarySearch(reach, want);
            var i = Math.Clamp(found >= 0 ? found : ~found - 1, 0, dense.Count - 1);
            return Vector3.Lerp(dense[i], dense[(i + 1) % dense.Count], (want - reach[i]) / MathF.Max(1e-6f, reach[i + 1] - reach[i]));
        }

        var (rest, skin, quads) = (new List<Vector3>(), new List<float>(), new List<(int, int, int, int)>());
        for (var row = 0; row < rows; row++)
        {
            var center = Onto(field, At(row), lift + Skin, out var outward);
            var along = Vector3.Normalize(At(row + 1) - At(row - 1));
            var across = Vector3.Normalize(Vector3.Cross(outward, along));
            // 背中の交わる所: 輪の後ろ半分の始まり（反対の肩へ上がる側）が上に重なる。
            var over = MathF.Abs(row - (0.5f * rows)) < 0.08f * rows ? 1.5f * Thickness : 0f;
            for (var c = 0; c < Columns; c++)
            {
                var off = lift + Skin + over;
                rest.Add(Onto(field, center + (across * Width * (((float)c / (Columns - 1)) - 0.5f)), off, out _));
                skin.Add(off);
            }

            for (var c = 0; c + 1 < Columns; c++)
            {
                var next = (row + 1) % rows;
                quads.Add(((row * Columns) + c, (row * Columns) + c + 1, (next * Columns) + c, (next * Columns) + c + 1));
            }
        }

        var loop = rest.Count;
        var knotReach = reach[KnotAt * fine];
        var knotRow = (int)MathF.Round(rows * knotReach / reach[^1]) % rows;
        for (var tail = 0; tail < 2; tail++)
        {
            // 結び目の行の両端を付け根にして、真下へ少し開いて垂らす。
            var (a, b) = ((((knotRow + tail) % rows) * Columns) + 0, (((knotRow + tail) % rows) * Columns) + Columns - 1);
            var middle = 0.5f * (rest[a] + rest[b]);
            _ = field.Sample(middle, out _, out var outward);
            var side = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, outward)) * (0.4f * Width);
            var (left, right) = Vector3.Dot(rest[b] - rest[a], side) >= 0f ? (a, b) : (b, a);
            for (var r = 1; r < TailRows; r++)
            {
                var down = middle + (outward * (0.006f + (0.004f * tail))) - (Vector3.UnitY * Spacing * r) + (side * ((tail == 0 ? -0.12f : 0.12f) * r));
                rest.Add(down - side);
                rest.Add(down + side);
                skin.Add(lift + Skin);
                skin.Add(lift + Skin);
                quads.Add((left, right, rest.Count - 2, rest.Count - 1));
                (left, right) = (rest.Count - 2, rest.Count - 1);
            }
        }

        return new TasukiCloth(chest, field, Clothes.Rgb(color), rest, skin, loop, (knotRow * Columns) + 1, quads);
    }

    /// <summary>1 歩進める。<paramref name="body"/> は胸のほかの部位（垂れた端・落ちた帯が当たる）。</summary>
    public void Step(object wearer, float h, IReadOnlyList<ClothCollider> body, IReadOnlyList<ClothSweep> sweeps, Func<Vector3, float> ground, Vector3 wind, Action<Vector3, Vector3, Vector2, Vector4> scrap)
    {
        var toWorld = _chest.Body.GridToWorld();
        if (!Matrix4x4.Invert(toWorld, out var toLocal))
        {
            return;
        }

        for (var i = 0; i < _position.Length; i++)
        {
            var velocity = (_position[i] - _previous[i]) / h;
            var gust = wind * (0.6f + (0.8f * ClothCover.Noise(i, (int)(_age * 6f), 7)));
            velocity += h * ((AirDrag * (gust - velocity)) - new Vector3(0f, 9.81f, 0f));
            _previous[i] = _position[i];
            _position[i] += velocity * h;
        }

        _age += h;
        _loose += _cut ? Loosen * h : 0f;
        foreach (var sweep in sweeps)
        {
            Swept(sweep, h, ReferenceEquals(sweep.Holder, wearer), scrap);
        }

        for (var iteration = 0; iteration < Iterations; iteration++)
        {
            foreach (var (a, b, rest, stiffness, quad) in _links)
            {
                var d = _position[b] - _position[a];
                var length = d.Length();
                if (_whole[quad] && length > 1e-6f)
                {
                    var pull = d * (0.5f * stiffness * (length - rest) / length);
                    _position[a] += pull;
                    _position[b] -= pull;
                }
            }

            for (var i = 0; i < _position.Length; i++)
            {
                _position[i] = Outside(i, toWorld, toLocal, body, ground);
                if (i < _loop && _loose < 0.5f)
                {
                    var seat = Vector3.Transform(_seat[i], toWorld);
                    var off = _position[i] - seat;
                    var far = off.Length();
                    if (far > Slack + _loose)
                    {
                        _position[i] = seat + (off * ((Slack + _loose) / far));
                        _previous[i] = Vector3.Lerp(_previous[i], _position[i] - (seat - Vector3.Transform(_seat[i], _before)), 0.5f); // 体に連れられて動く
                    }
                }
            }
        }

        _before = toWorld;
        var grid = _chest.Body.Grid;
        for (var q = 0; q < _quads.Length; q++)
        {
            if (_quads[q].D < _loop && !_cut && _under[q] is >= 0 and var cell)
            {
                var (x, y, z) = grid.Coordinates(cell);
                var blood = grid.AtIndex(cell) == 0 ? 1f : grid.Stain(x, y, z);
                _stain[q] += MathF.Max(0f, blood - _stain[q]) * MathF.Min(1f, 2f * h);
            }
        }
    }

    public void Draw(List<PrimitiveInstance> instances)
    {
        for (var q = 0; q < _quads.Length; q++)
        {
            if (!_whole[q])
            {
                continue;
            }

            var (p, right, below, far) = Corners(q);
            var across = 0.5f * (right + far - p - below);
            var along = 0.5f * (below + far - p - right);
            var normal = Vector3.Cross(along, across);
            var (length, area) = (along.Length(), normal.Length());
            if (length < 1e-6f || area < 1e-9f)
            {
                continue;
            }

            along /= length;
            normal /= area;
            Box(instances, 0.25f * (p + right + below + far), Vector3.Cross(normal, along) * (1.06f * across.Length()), normal * Thickness, along * (1.15f * length), ColorOf(q));
        }

        var knotQuad = _knot / Columns * (Columns - 1);
        if (_whole[knotQuad])
        {
            // 結び目: 帯の向きにそろえた小さな塊。
            var (p, right, below, far) = Corners(knotQuad);
            var along = Vector3.Normalize(below + far - p - right);
            var across = Vector3.Normalize(right + far - p - below - (along * Vector3.Dot(right + far - p - below, along)));
            Box(instances, _position[_knot], across * 0.045f, Vector3.Cross(along, across) * 0.026f, along * 0.036f, ColorOf(knotQuad) * new Vector4(0.9f, 0.9f, 0.9f, 1f));
        }
    }

    private static void Box(List<PrimitiveInstance> instances, Vector3 center, Vector3 x, Vector3 y, Vector3 z, Vector4 color)
        => instances.Add(new PrimitiveInstance(PrimitiveKind.Cube, new Matrix4x4(x.X, x.Y, x.Z, 0f, y.X, y.Y, y.Z, 0f, z.X, z.Y, z.Z, 0f, center.X, center.Y, center.Z, 1f), Vector3.Zero, color));

    private Vector4 ColorOf(int quad)
    {
        var color = _color * (1f + (0.1f * (ClothCover.Noise(quad, 3, 11) - 0.5f)));
        return new Vector4(Vector3.Clamp(Vector3.Lerp(color, FreshBlood, Math.Clamp(_stain[quad], 0f, 0.85f)), Vector3.Zero, Vector3.One), 1f);
    }

    private (Vector3, Vector3, Vector3, Vector3) Corners(int quad)
    {
        var (a, b, c, d) = _quads[quad];
        return (_position[a], _position[b], _position[c], _position[d]);
    }

    private void Swept(ClothSweep sweep, float h, bool own, Action<Vector3, Vector3, Vector2, Vector4> scrap)
    {
        var travel = MathF.Max(Vector3.Distance(sweep.From0, sweep.To0), Vector3.Distance(sweep.From1, sweep.To1));
        if (!sweep.Keen || own || travel / h <= 2.5f)
        {
            for (var i = 0; i < _position.Length; i++)
            {
                var off = FromSegment(_position[i], sweep.To0, sweep.To1);
                var d = off.Length();
                if (d < sweep.Radius && d > 1e-5f)
                {
                    _position[i] += off * ((sweep.Radius - d) / d);
                }
            }

            return;
        }

        var steps = Math.Clamp((int)(travel / 0.02f), 1, 12);
        for (var q = 0; q < _quads.Length; q++)
        {
            var (p, right, below, far) = Corners(q);
            var at = 0.25f * (p + right + below + far);
            for (var s = 0; s <= steps && _whole[q]; s++)
            {
                var t = (float)s / steps;
                if (FromSegment(at, Vector3.Lerp(sweep.From0, sweep.To0, t), Vector3.Lerp(sweep.From1, sweep.To1, t)).Length() < 0.02f)
                {
                    _whole[q] = false;
                    _cut |= _quads[q].D < _loop;
                    scrap(at, Vector3.Clamp((_position[_quads[q].A] - _previous[_quads[q].A]) / h, new Vector3(-4f), new Vector3(4f)), new Vector2(0.5f * Width, Spacing), ColorOf(q));
                }
            }
        }
    }

    private static Vector3 FromSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        return p - (a + (ab * Math.Clamp(Vector3.Dot(p - a, ab) / MathF.Max(1e-9f, ab.LengthSquared()), 0f, 1f)));
    }

    /// <summary>胸の表・ほかの部位・床の外へ出す。触れた所は滑りを止める（摩擦）。</summary>
    private Vector3 Outside(int i, Matrix4x4 toWorld, Matrix4x4 toLocal, IReadOnlyList<ClothCollider> body, Func<Vector3, float> ground)
    {
        var p = _position[i];
        var local = Vector3.Transform(p, toLocal);
        if (_field.Sample(local, out var distance, out var outward) && distance < _skin[i])
        {
            p = Vector3.Transform(local + (outward * (_skin[i] - distance)), toWorld);
            _previous[i] = Vector3.Lerp(_previous[i], p, 0.12f);
        }

        foreach (var part in i < _loop && !_cut ? [] : body)
        {
            var at = Vector3.Transform(p, part.ToLocal);
            var (hx, hz) = (part.Half.X + Skin, part.Half.Z + Skin);
            var inside = MathF.Sqrt((at.X * at.X / (hx * hx)) + (at.Z * at.Z / (hz * hz)));
            if (MathF.Abs(at.Y) <= part.Half.Y && inside is < 1f and > 1e-3f)
            {
                p = Vector3.Transform(new Vector3(at.X / inside, at.Y, at.Z / inside), part.ToWorld);
                _previous[i] = Vector3.Lerp(_previous[i], p, 0.12f);
            }
        }

        var floor = ground(p) + 0.006f;
        if (p.Y < floor)
        {
            p.Y = floor;
            _previous[i] = Vector3.Lerp(_previous[i], p, 0.4f);
        }

        return p;
    }

    /// <summary>胸の箱の近くの点を、体の表から <paramref name="off"/> の所へ寄せる。</summary>
    private static Vector3 Onto(ClothField field, Vector3 p, float off, out Vector3 outward)
    {
        outward = Vector3.UnitZ;
        for (var i = 0; i < 12 && field.Sample(p, out var distance, out var normal); i++)
        {
            outward = normal;
            p += normal * (off - distance);
        }

        return p;
    }

    private static Vector3 Spline(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        => 0.5f * ((2f * b) + ((c - a) * t) + (((2f * a) - (5f * b) + (4f * c) - d) * t * t) + (((3f * b) - a - (3f * c) + d) * t * t * t));

    private static int NearestSurface(VoxelPart part, Vector3 local)
    {
        var grid = part.Body.Grid;
        var (best, nearest) = (-1, float.MaxValue);
        for (var i = 0; i < grid.CellCount; i++)
        {
            var (x, y, z) = grid.Coordinates(i);
            if (grid.AtIndex(i) != 0 && grid.IsOriginalSurface(x, y, z) && Vector3.DistanceSquared(grid.CellCenter(x, y, z), local) is var d && d < nearest)
            {
                (best, nearest) = (i, d);
            }
        }

        return best;
    }
}
