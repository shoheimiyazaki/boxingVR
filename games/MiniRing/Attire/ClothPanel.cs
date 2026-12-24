using System.Numerics;
using Aigis.Render;
using MiniRing.Voxels;

namespace MiniRing.Attire;

/// <summary>布が当たる体の部位: 長い軸（部位のローカル 0 = X・1 = Y）のまわりの楕円の柱。</summary>
internal readonly record struct ClothCollider(Matrix4x4 ToWorld, Matrix4x4 ToLocal, Vector3 Half, int Axis);

/// <summary>この歩に布を払う物（刃・棒）: 前の歩と今の歩の線分。</summary>
/// <param name="From0">前の歩の根元。</param>
/// <param name="From1">前の歩の先。</param>
/// <param name="To0">今の歩の根元。</param>
/// <param name="To1">今の歩の先。</param>
/// <param name="Radius">太さの半分 [m]。</param>
/// <param name="Keen">細い刃か（布を断つ。太い物は押すだけ）。</param>
/// <param name="Holder">持っている人（自分の刃は自分の布を断たず、押すだけ: 鞘から抜く手さばきは体の力学に無い）。</param>
internal readonly record struct ClothSweep(Vector3 From0, Vector3 From1, Vector3 To0, Vector3 To1, float Radius, bool Keen, object? Holder = null);

/// <summary>
/// 揺れる布 1 枚（描画だけ）: 粒の格子を距離の拘束でつなぎ（PBD）、上の端を体の部位に留める。四角 1 つを 1 枚の薄い板で描く（ボクセルの体に合う荒さ）。
/// 体（楕円の柱）と床に当たり、刃が通ると板が落ち、伸びきると裂け、血は上から下へ染みる。留めた所の体が壊れるとそこの留めが外れる。
/// 体の状態を読むだけで、体を押さない。
/// </summary>
internal sealed class ClothPanel
{
    /// <summary>これより伸びた糸は切れる（元の長さの倍率）。</summary>
    private const float SnapStretch = 2.2f;

    /// <summary>布の板の厚み [m]。</summary>
    private const float Thickness = 0.007f;

    private const float AirDrag = 1.6f;

    /// <summary>布が体から離れて止まる距離 [m]。</summary>
    private const float Skin = 0.016f;

    private static readonly Vector3 FreshBlood = new(0.42f, 0.02f, 0.03f);

    private readonly VoxelPart _part;
    private readonly int _columns;
    private readonly int _rows;
    private readonly Vector3[] _pins;
    private readonly int[] _pinCells;
    private readonly byte[] _pinMaterial;
    private readonly bool[] _pinned;
    private readonly Vector3[] _position;
    private readonly Vector3[] _previous;
    private readonly bool[] _whole;
    private readonly float[] _stain;
    private readonly (int A, int B, float Length, float Stiffness, int Quad)[] _links;
    private readonly Vector3 _color;
    private readonly Vector3 _hem;
    private readonly bool _ring;

    private ClothPanel(VoxelPart part, Vector3[] rest, int columns, int rows, bool ring, Vector3 color, Vector3 hem)
    {
        (_part, _columns, _rows, _ring, _color, _hem) = (part, columns, rows, ring, color, hem);
        var toWorld = part.Body.GridToWorld();
        _pins = rest[..columns];
        _pinCells = [.. _pins.Select(p => NearestSolid(part, p))];
        _pinMaterial = [.. _pinCells.Select(c => c < 0 ? (byte)0 : part.Body.Grid.AtIndex(c))];
        _pinned = [.. _pinCells.Select(_ => true)];
        _position = [.. rest.Select(p => Vector3.Transform(p, toWorld))];
        _previous = [.. _position];
        var across = ring ? columns : columns - 1;
        _whole = [.. Enumerable.Repeat(true, across * (rows - 1))];
        _stain = new float[_whole.Length];
        var links = new List<(int, int, float, float, int)>();
        void Link(int a, int b, float stiffness, int quad) => links.Add((a, b, Vector3.Distance(rest[a], rest[b]), stiffness, quad));
        for (var r = 0; r < rows; r++)
        {
            for (var c = 0; c < columns; c++)
            {
                var right = ring ? (c + 1) % columns : c + 1;
                var quad = Math.Min(r, rows - 2) * across + Math.Min(c, across - 1);
                if (right < columns)
                {
                    Link(At(c, r), At(right, r), 1f, quad);
                    if (r + 1 < rows)
                    {
                        Link(At(c, r), At(right, r + 1), 0.5f, quad);
                        Link(At(right, r), At(c, r + 1), 0.5f, quad);
                    }
                }

                if (r + 1 < rows)
                {
                    Link(At(c, r), At(c, r + 1), 1f, quad);
                }

                if (r + 2 < rows)
                {
                    Link(At(c, r), At(c, r + 2), 0.12f, quad); // 曲げの固さ（1 つ飛ばし）
                }

                var further = ring ? (c + 2) % columns : c + 2;
                if (further < columns)
                {
                    Link(At(c, r), At(further, r), 0.12f, quad);
                }
            }
        }

        _links = [.. links];
    }

    private int Across => _ring ? _columns : _columns - 1;

    private int At(int column, int row) => (row * _columns) + column;

    /// <summary>まだ残っている板の数。</summary>
    public int Whole => _whole.Count(w => w);

    /// <summary>粒の場所（テスト用）。</summary>
    internal IReadOnlyList<Vector3> Positions => _position;

    public static ClothPanel? Hang(VoxelPart part, PanelSpec spec)
    {
        var half = part.Body.Grid.HalfExtents;
        var arm = part.Kind is BodyPartKind.UpperArm or BodyPartKind.Forearm;
        var ring = !arm && spec.To - spec.From >= 359f;
        var span = arm ? 2f * half.X
            : MathF.PI * (half.X + half.Z + (2f * spec.Off)) * (spec.To - spec.From) / 360f;
        var columns = Math.Clamp((int)MathF.Round(span / spec.Cell), ring ? 6 : 1, 64) + (ring ? 0 : 1);
        var rows = Math.Clamp((int)MathF.Round(spec.Length / spec.Cell), 1, 40) + 1;
        var rest = new Vector3[columns * rows];
        var widest = new float[columns];
        for (var r = 0; r < rows; r++)
        {
            var down = spec.Length * r / (rows - 1);
            for (var c = 0; c < columns; c++)
            {
                if (arm)
                {
                    rest[(r * columns) + c] = new Vector3(((2f * c / (columns - 1)) - 1f) * half.X, (-0.7f * half.Y) - down, 0f);
                    continue;
                }

                var angle = MathF.PI / 180f * (spec.From + ((spec.To - spec.From) * c / (ring ? columns : columns - 1)));
                var (sin, cos) = (MathF.Sin(angle), MathF.Cos(angle));
                // 体の表から離れ Off の所を、上の段より細くならないように下ろす（腰の張った所は張った形のまま垂れる）。
                widest[c] = MathF.Max(widest[c], SurfaceReach(part.Body.Grid, (spec.Y * half.Y) - down, sin, cos) + spec.Off);
                var reach = widest[c] + (spec.Flare * down);
                rest[(r * columns) + c] = new Vector3(sin * reach, (spec.Y * half.Y) - down, cos * reach);
            }
        }

        var color = Clothes.Rgb(spec.Color);
        return new ClothPanel(part, rest, columns, rows, ring, color, spec.Hem is { } hem ? Clothes.Rgb(hem) : color);
    }

    /// <summary><paramref name="wearer"/> の着ている布を 1 歩進める。落ちた板は <paramref name="scrap"/>（場所・速度・向き・大きさ・色）へ渡す。</summary>
    public void Step(object wearer, float h, IReadOnlyList<ClothCollider> body, IReadOnlyList<ClothSweep> sweeps, Func<Vector3, float> ground, Vector3 wind, Action<Vector3, Vector3, Vector2, Vector4> scrap)
    {
        var toWorld = _part.Body.GridToWorld();
        var grid = _part.Body.Grid;
        for (var i = 0; i < _position.Length; i++)
        {
            var velocity = (_position[i] - _previous[i]) / h;
            var gust = wind * (0.6f + (0.8f * ClothCover.Noise(i, (int)(_age * 6f), 5)));
            velocity += h * ((AirDrag * (gust - velocity)) - new Vector3(0f, 9.81f, 0f));
            _previous[i] = _position[i];
            _position[i] += velocity * h;
        }

        _age += h;
        for (var c = 0; c < _columns; c++)
        {
            if (_pinned[c] && _pinCells[c] >= 0 && grid.AtIndex(_pinCells[c]) != _pinMaterial[c])
            {
                _pinned[c] = false; // 留めた所の体が壊れた
            }

            if (_pinned[c])
            {
                _position[c] = Vector3.Transform(_pins[c], toWorld);
            }
        }

        foreach (var sweep in sweeps)
        {
            Swept(ReferenceEquals(sweep.Holder, wearer) ? sweep with { Keen = false } : sweep, h, scrap);
        }

        for (var iteration = 0; iteration < 3; iteration++)
        {
            foreach (var (a, b, rest, stiffness, quad) in _links)
            {
                if (!Alive(quad))
                {
                    continue;
                }

                var d = _position[b] - _position[a];
                var length = d.Length();
                if (length < 1e-6f || (stiffness < 0.2f && length > rest))
                {
                    continue; // 曲げの糸は縮みだけを押し返す
                }

                var (wa, wb) = (Fixed(a) ? 0f : 1f, Fixed(b) ? 0f : 1f);
                if (wa + wb == 0f)
                {
                    continue;
                }

                var pull = d * (stiffness * (length - rest) / (length * (wa + wb)));
                _position[a] += pull * wa;
                _position[b] -= pull * wb;
            }

            for (var i = 0; i < _position.Length; i++)
            {
                if (!Fixed(i))
                {
                    _position[i] = Outside(_position[i], i, body, ground);
                }
            }
        }

        foreach (var (a, b, rest, stiffness, quad) in _links)
        {
            if (stiffness == 1f && _whole[quad] && Vector3.DistanceSquared(_position[a], _position[b]) > rest * rest * SnapStretch * SnapStretch)
            {
                Drop(quad, h, scrap);
            }
        }

        Seep(h, grid);
    }

    private float _age;

    /// <summary>点 <paramref name="at"/> のまわり <paramref name="radius"/> [m] の布を破り、その外側に血を付ける。</summary>
    public void Burst(Vector3 at, float radius, float h, bool blood, Action<Vector3, Vector3, Vector2, Vector4> scrap)
    {
        for (var q = 0; q < _whole.Length; q++)
        {
            if (!_whole[q])
            {
                continue;
            }

            var d = Vector3.Distance(Center(q), at);
            if (d < radius)
            {
                Drop(q, h, scrap);
            }
            else if (blood && d < 4f * radius)
            {
                _stain[q] = MathF.Max(_stain[q], 1f - (d / (4f * radius)));
            }
        }
    }

    public void Draw(List<PrimitiveInstance> instances)
    {
        for (var q = 0; q < _whole.Length; q++)
        {
            if (!_whole[q])
            {
                continue;
            }

            var (a, b, c, d) = Corners(q);
            var (p, right, below, far) = (_position[a], _position[b], _position[c], _position[d]);
            var across = 0.5f * (right + far - p - below);
            var along = 0.5f * (below + far - p - right);
            var normal = Vector3.Cross(along, across);
            var (length, area) = (along.Length(), normal.Length());
            if (length < 1e-6f || area < 1e-9f)
            {
                continue;
            }

            // 描く箱は直角（せん断した形は光の計算に合わない）: 縦の向きはそのまま、横は縦に直角な向きへそろえ、少し重ねて隙間を隠す。
            along /= length;
            normal /= area;
            var side = Vector3.Cross(normal, along);
            var (wide, tall) = (1.12f * across.Length(), 1.1f * length);
            var center = 0.25f * (p + right + below + far);
            var model = new Matrix4x4(side.X * wide, side.Y * wide, side.Z * wide, 0f, normal.X * Thickness, normal.Y * Thickness, normal.Z * Thickness, 0f,
                along.X * tall, along.Y * tall, along.Z * tall, 0f, center.X, center.Y, center.Z, 1f);
            instances.Add(new PrimitiveInstance(PrimitiveKind.Cube, model, Vector3.Zero, ColorOf(q)));
        }
    }

    private Vector4 ColorOf(int quad)
    {
        var row = quad / Across;
        var color = row == _rows - 2 ? _hem : _color;
        color *= 1f + (0.12f * (ClothCover.Noise(quad % Across, row, 3) - 0.5f));
        return new Vector4(Vector3.Clamp(Vector3.Lerp(color, FreshBlood, Math.Clamp(_stain[quad], 0f, 0.92f)), Vector3.Zero, Vector3.One), 1f);
    }

    private (int A, int B, int C, int D) Corners(int quad)
    {
        var (c, r) = (quad % Across, quad / Across);
        var right = (c + 1) % _columns;
        return (At(c, r), At(right, r), At(c, r + 1), At(right, r + 1));
    }

    private Vector3 Center(int quad)
    {
        var (a, b, c, d) = Corners(quad);
        return 0.25f * (_position[a] + _position[b] + _position[c] + _position[d]);
    }

    private bool Fixed(int i) => i < _columns && _pinned[i];

    /// <summary>糸は、となりの板が残っている間だけつながる（<paramref name="quad"/> と、その左・上の板）。</summary>
    private bool Alive(int quad)
    {
        var (c, r) = (quad % Across, quad / Across);
        return _whole[quad] || (r > 0 && _whole[quad - Across]) || (c > 0 && _whole[quad - 1]) || (c == 0 && _ring && _whole[quad + Across - 1]);
    }

    private void Drop(int quad, float h, Action<Vector3, Vector3, Vector2, Vector4> scrap)
    {
        var (a, b, c, d) = Corners(quad);
        var velocity = 0.25f / h * (_position[a] - _previous[a] + _position[b] - _previous[b] + _position[c] - _previous[c] + _position[d] - _previous[d]);
        scrap(Center(quad), Vector3.Clamp(velocity, new Vector3(-4f), new Vector3(4f)), new Vector2(Vector3.Distance(_position[a], _position[b]), Vector3.Distance(_position[a], _position[c])), ColorOf(quad));
        _whole[quad] = false;
    }

    private void Swept(ClothSweep sweep, float h, Action<Vector3, Vector3, Vector2, Vector4> scrap)
    {
        var travel = MathF.Max(Vector3.Distance(sweep.From0, sweep.To0), Vector3.Distance(sweep.From1, sweep.To1));
        if (sweep.Keen && travel / h > 2.5f)
        {
            // 刃が通った面を板の半分ごとに刻み、近くの板を落とす。
            var steps = Math.Clamp((int)(travel / 0.02f), 1, 12);
            for (var q = 0; q < _whole.Length; q++)
            {
                if (!_whole[q])
                {
                    continue;
                }

                var at = Center(q);
                for (var s = 0; s <= steps && _whole[q]; s++)
                {
                    var t = (float)s / steps;
                    if (DistanceToSegment(at, Vector3.Lerp(sweep.From0, sweep.To0, t), Vector3.Lerp(sweep.From1, sweep.To1, t)).Length() < 0.022f)
                    {
                        Drop(q, h, scrap);
                    }
                }
            }

            return;
        }

        for (var i = 0; i < _position.Length; i++)
        {
            var off = DistanceToSegment(_position[i], sweep.To0, sweep.To1);
            var d = off.Length();
            if (!Fixed(i) && d < sweep.Radius && d > 1e-5f)
            {
                _position[i] += off * ((sweep.Radius - d) / d);
            }
        }
    }

    private static Vector3 DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        var t = Math.Clamp(Vector3.Dot(p - a, ab) / MathF.Max(1e-9f, ab.LengthSquared()), 0f, 1f);
        return p - (a + (ab * t));
    }

    /// <summary>体と床の外へ出す。触れた所は滑りを止める（摩擦）。</summary>
    private Vector3 Outside(Vector3 p, int i, IReadOnlyList<ClothCollider> body, Func<Vector3, float> ground)
    {
        foreach (var part in body)
        {
            var local = Vector3.Transform(p, part.ToLocal);
            var (along, half) = part.Axis == 0 ? (local.X, part.Half.X) : (local.Y, part.Half.Y);
            if (MathF.Abs(along) > half)
            {
                continue;
            }

            var (u, hu) = part.Axis == 0 ? (local.Y, part.Half.Y) : (local.X, part.Half.X);
            var (v, hv) = (local.Z, part.Half.Z);
            var inside = MathF.Sqrt((u * u / ((hu + Skin) * (hu + Skin))) + (v * v / ((hv + Skin) * (hv + Skin))));
            if (inside is >= 1f or < 1e-3f)
            {
                continue;
            }

            local = part.Axis == 0 ? new Vector3(local.X, u / inside, v / inside) : new Vector3(u / inside, local.Y, v / inside);
            p = Vector3.Transform(local, part.ToWorld);
            _previous[i] = Vector3.Lerp(_previous[i], p, 0.12f);
        }

        var floor = ground(p) + 0.006f;
        if (p.Y < floor)
        {
            p.Y = floor;
            _previous[i] = Vector3.Lerp(_previous[i], p, 0.4f);
        }

        return p;
    }

    /// <summary>血: 留めた所の体の染みを吸い、上から下へゆっくり染みる。</summary>
    private void Seep(float h, Aigis.Foundation.Voxels.VoxelGrid grid)
    {
        for (var q = _whole.Length - 1; q >= 0; q--)
        {
            var above = q >= Across ? _whole[q - Across] ? _stain[q - Across] : 0f : BodyStain(grid, q);
            if (above > _stain[q])
            {
                _stain[q] += (above - _stain[q]) * h * (q >= Across ? 0.9f : 2f);
            }
        }
    }

    private float BodyStain(Aigis.Foundation.Voxels.VoxelGrid grid, int column)
    {
        var cell = _pinCells[column];
        if (cell < 0 || grid.AtIndex(cell) == 0)
        {
            return 0f;
        }

        var (x, y, z) = grid.Coordinates(cell);
        return grid.Stain(x, y, z);
    }

    /// <summary>部位の高さ <paramref name="y"/> の、向き（<paramref name="sin"/>, <paramref name="cos"/>）の体の表までの距離 [m]（その高さに体が無ければ 0）。</summary>
    private static float SurfaceReach(Aigis.Foundation.Voxels.VoxelGrid grid, float y, float sin, float cos)
    {
        var half = grid.HalfExtents;
        for (var reach = MathF.Sqrt((half.X * half.X) + (half.Z * half.Z)); reach > 0f; reach -= 0.5f * MathF.Min(grid.CellSize.X, grid.CellSize.Z))
        {
            if (grid.CellAt(new Vector3(sin * reach, y, cos * reach)) is var i and >= 0 && grid.AtIndex(i) != 0)
            {
                return reach;
            }
        }

        return 0f;
    }

    private static int NearestSolid(VoxelPart part, Vector3 local)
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
