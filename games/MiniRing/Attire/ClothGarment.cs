using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Render;
using MiniRing.LowPoly;
using MiniRing.Voxels;

namespace MiniRing.Attire;

/// <summary>部位 1 つの、体の表までの符号付きの距離（着せたときの形。外が正 [m]）。布の当たりに使う。</summary>
internal sealed class ClothField
{
    private const int Pad = 3;

    private readonly (int X, int Y, int Z) _size;
    private readonly float[] _distance;
    private readonly Vector3 _cell;
    private readonly Vector3 _origin;

    public ClothField(VoxelGrid grid)
    {
        var (nx, ny, nz) = grid.Dimensions;
        _size = (nx + (2 * Pad), ny + (2 * Pad), nz + (2 * Pad));
        _cell = grid.CellSize;
        _origin = grid.CellCenter(0, 0, 0) - (_cell * Pad);
        var solid = new bool[_size.X * _size.Y * _size.Z];
        for (var i = 0; i < grid.CellCount; i++)
        {
            var (x, y, z) = grid.Coordinates(i);
            solid[At(x + Pad, y + Pad, z + Pad)] = grid.AtIndex(i) != 0;
        }

        var (outside, inside) = (Chamfer(solid, true), Chamfer(solid, false));
        var half = 0.5f * MathF.Min(_cell.X, MathF.Min(_cell.Y, _cell.Z));
        _distance = [.. solid.Select((s, i) => s ? half - inside[i] : outside[i] - half)];
    }

    /// <summary>点（格子のローカル）の表までの距離と外向き。調べる範囲の外なら false。</summary>
    public bool Sample(Vector3 local, out float distance, out Vector3 outward)
    {
        var p = (local - _origin) / _cell;
        (distance, outward) = (float.MaxValue, default);
        if (!(p.X >= 0f && p.Y >= 0f && p.Z >= 0f && p.X < _size.X - 1 && p.Y < _size.Y - 1 && p.Z < _size.Z - 1))
        {
            return false;
        }

        var (x, y, z) = ((int)p.X, (int)p.Y, (int)p.Z);
        var (u, v, w) = (p.X - x, p.Y - y, p.Z - z);
        var i = At(x, y, z);
        var (dy, dz) = (_size.X, _size.X * _size.Y);
        var (a, b, c, d) = (_distance[i], _distance[i + 1], _distance[i + dy], _distance[i + dy + 1]);
        var (e, f, g, h) = (_distance[i + dz], _distance[i + dz + 1], _distance[i + dz + dy], _distance[i + dz + dy + 1]);
        static float Mix(float s, float t, float k) => s + ((t - s) * k);
        distance = Mix(Mix(Mix(a, b, u), Mix(c, d, u), v), Mix(Mix(e, f, u), Mix(g, h, u), v), w);
        outward = new Vector3(
            Mix(Mix(b - a, d - c, v), Mix(f - e, h - g, v), w) / _cell.X,
            Mix(Mix(c - a, d - b, u), Mix(g - e, h - f, u), w) / _cell.Y,
            Mix(Mix(e - a, f - b, u), Mix(g - c, h - d, u), v) / _cell.Z);
        var length = outward.Length();
        if (length < 1e-4f)
        {
            return false;
        }

        outward /= length;
        return true;
    }

    private int At(int x, int y, int z) => x + (_size.X * (y + (_size.Y * z)));

    /// <summary><paramref name="to"/> のセルまでの距離（26 方向のつなぎで 2 回なめる）。</summary>
    private float[] Chamfer(bool[] solid, bool to)
    {
        var d = solid.Select(s => s == to ? 0f : 1f).ToArray();
        for (var pass = 0; pass < 2; pass++)
        {
            var sign = pass == 0 ? 1 : -1;
            for (var k = 0; k < d.Length; k++)
            {
                var i = pass == 0 ? k : d.Length - 1 - k;
                if (d[i] == 0f)
                {
                    continue;
                }

                var (x, y, z) = (i % _size.X, i / _size.X % _size.Y, i / (_size.X * _size.Y));
                for (var n = 0; n < 13; n++) // すでになめた側の 13 方向
                {
                    var (dx, dy, dz) = ((n % 3) - 1, (n / 3 % 3) - 1, (n / 9) - 1);
                    var (px, py, pz) = (x + (sign * dx), y + (sign * dy), z + (sign * dz));
                    if (px >= 0 && py >= 0 && pz >= 0 && px < _size.X && py < _size.Y && pz < _size.Z)
                    {
                        d[i] = MathF.Min(d[i], d[At(px, py, pz)] + (new Vector3(dx, dy, dz) * _cell).Length());
                    }
                }
            }
        }

        return d;
    }
}

/// <summary>服を着ている体の部位 1 つ: 格子の部位・当たりの形・T の字に立たせた型紙での場所。</summary>
internal sealed class ClothBone(VoxelPart part, Vector3 center)
{
    public VoxelPart Part { get; } = part;

    public Vector3 Center { get; } = center;

    public ClothField Field { get; } = new(part.Body.Grid);

    public Matrix4x4 ToWorld { get; private set; } = part.Body.GridToWorld();

    public Matrix4x4 ToLocal { get; private set; }

    public void Refresh()
    {
        ToWorld = Part.Body.GridToWorld();
        Matrix4x4.Invert(ToWorld, out var inverse);
        ToLocal = inverse;
    }
}

/// <summary>
/// 全部が布の服 1 着分（描画だけ。試作: docs/CLOTHING.md §6）: 腕を横へ広げた体の形から少し離れた面を型取りして、荒い四角の網にし（上着は胴と両袖、ズボンは腰と両脚がひと続き）、
/// 距離の拘束（PBD）で動かす。体に留めるのは襟ぐりか腰の輪だけ。ほかの粒は体の表に当たって掛かり、<see cref="Slack"/> より離れない。
/// 刃が通った四角は無くなり、口が開く。留めた所とつながらなくなった布は、体を滑って落ちる。
/// </summary>
internal sealed class ClothGarment
{
    /// <summary>四角の一辺 [m]。</summary>
    private const float Cell = 0.03f;

    /// <summary>布が、着せたときの体の場所から離れてよい長さ [m]（速い突きで布が腕を通り抜けない・脱げない）。</summary>
    private const float Slack = 0.055f;

    /// <summary>布のゆとり: 糸の長さを型紙より長くする割合（しわになる）。</summary>
    private const float Ease = 1.05f;

    private const float SnapStretch = 4f;

    private const int Iterations = 5;

    /// <summary>
    /// 布が体にこれだけ食い込んでいても、布を前に描く深さ [m]（描画だけ。<see cref="Aigis.Render.Voxels.VoxelVolumeDraw.Under"/>）。一辺 3 cm の荒い面は曲がった所で体に食い込み、
    /// 速い動きでは布が遅れて <see cref="Slack"/> まで食い込む。深くし過ぎると、胴の前へ出した腕の肌が、すぐ後ろの上着に負けて消える。
    /// </summary>
    public const float Sink = 0.05f;


    private static readonly Vector3 FreshBlood = new(0.42f, 0.02f, 0.03f);

    private readonly List<ClothBone> _bones;
    private readonly int[] _bone;
    private readonly Vector3[] _local;
    private readonly int[] _support;
    private readonly byte[] _material;
    private readonly bool[] _pinned;
    private readonly bool[] _held;
    private readonly Vector3[] _position;
    private readonly Vector3[] _previous;
    private readonly Vector3[] _goal;
    private readonly float[] _skin;
    private readonly (int A, int B, int C, int D)[] _quads;
    private readonly Vector3[] _color;
    private readonly float[] _stain;
    private readonly bool[] _whole;
    private readonly (int A, int B, float Length, float Stiffness, int Quad, int Other)[] _links;
    private readonly List<int> _alive = [];
    private readonly int[] _versions;
    private readonly List<Matrix4x4> _triangles = [];
    private bool _torn = true;
    private float _age;

    /// <summary>まだ布に使われている粒と、その歩で当たりを調べる部位（自分の部位の外側に近い物だけ。ビットの並び）。</summary>
    private readonly List<int> _used = [];
    private readonly uint[] _near;

    /// <summary>粒ごとの、着せたときの体の表からの高さ [m]。</summary>
    private readonly float[] _height;

    private ClothGarment(List<ClothBone> bones, Pattern p, float skin)
    {
        _bones = [.. bones];
        _bone = [.. p.Bone];
        _local = [.. p.Rest.Select((r, i) => r - bones[p.Bone[i]].Center)];
        _pinned = [.. p.Pinned];
        _held = [.. p.Bone.Select(_ => true)];
        _quads = [.. p.Quads];
        _color = [.. p.Colors];
        _stain = new float[_quads.Length];
        _whole = [.. _quads.Select(_ => true)];
        _versions = [.. bones.Select(b => b.Part.Body.Grid.Version)];
        _skin = [.. _bone.Select(b => skin + (bones[b].Part.Kind == BodyPartKind.Pelvis ? 0.5f * skin : 0f))];
        foreach (var bone in bones)
        {
            bone.Refresh();
        }

        _goal = [.. _local.Select((l, i) => Vector3.Transform(l, bones[_bone[i]].ToWorld))];
        _position = [.. _goal];
        _previous = [.. _goal];
        _support = [.. _local.Select((l, i) => NearestSurface(bones[_bone[i]].Part.Body.Grid, l))];
        _material = [.. _support.Select((s, i) => s < 0 ? (byte)0 : bones[_bone[i]].Part.Body.Grid.AtIndex(s))];
        _height = [.. _support.Select((s, i) => s < 0 ? Cell : HeightOver(bones[_bone[i]].Part.Body.Grid, s, _local[i]))];
        _links = Links(p);
        _near = new uint[_position.Length];
    }

    private static float HeightOver(VoxelGrid grid, int cell, Vector3 at)
    {
        var (x, y, z) = grid.Coordinates(cell);
        return Vector3.Distance(grid.CellCenter(x, y, z), at);
    }

    /// <summary>まだ残っている四角の数。</summary>
    public int Whole => _whole.Count(w => w);

    /// <summary>残っている布の形が変わった（破れた・切れた手足に付いて行った）。<see cref="Shelter"/> を取り直すと、使う側が偽にする。</summary>
    public bool Changed { get; set; } = true;

    /// <summary>体のセルのうち、上に布が残っている物に印を付ける。破れた口の縁の粒は、口の中へはみ出さないよう狭く付ける。</summary>
    public void Shelter(Dictionary<VoxelPart, bool[]> parts)
    {
        var (whole, all) = (new int[_position.Length], new int[_position.Length]);
        for (var q = 0; q < _quads.Length; q++)
        {
            var (a, b, c, d) = _quads[q];
            foreach (var i in (ReadOnlySpan<int>)[a, b, c, d])
            {
                all[i]++;
                whole[i] += _whole[q] ? 1 : 0;
            }
        }

        for (var i = 0; i < _position.Length; i++)
        {
            if (whole[i] == 0 || !_held[i] || !parts.TryGetValue(_bones[_bone[i]].Part, out var cells))
            {
                continue;
            }

            var grid = _bones[_bone[i]].Part.Body.Grid;
            var wide = (whole[i] == all[i] ? 1.5f : 0.7f) * Cell; // 布は着せた所からずれるので、四角より広く
            var reach = MathF.Sqrt((_height[i] * _height[i]) + (wide * wide));
            var (nx, ny, nz) = grid.Dimensions;
            var first = (_local[i] - new Vector3(reach) - grid.CellCenter(0, 0, 0)) / grid.CellSize;
            var last = (_local[i] + new Vector3(reach) - grid.CellCenter(0, 0, 0)) / grid.CellSize;
            for (var z = Math.Max(0, (int)first.Z); z <= Math.Min(nz - 1, (int)last.Z); z++)
            {
                for (var y = Math.Max(0, (int)first.Y); y <= Math.Min(ny - 1, (int)last.Y); y++)
                {
                    for (var x = Math.Max(0, (int)first.X); x <= Math.Min(nx - 1, (int)last.X); x++)
                    {
                        if (Vector3.DistanceSquared(grid.CellCenter(x, y, z), _local[i]) < reach * reach)
                        {
                            cells[grid.Index(x, y, z)] = true;
                        }
                    }
                }
            }
        }
    }

    /// <summary>粒の数（調べ用）。</summary>
    internal int Points => _position.Length;

    internal IEnumerable<Vector3> Positions => _used.Select(i => _position[i]);

    /// <summary>体に着せる。上着とズボンの 2 着まで（ぴったりした布・着ない所は作らない）。</summary>
    public static List<ClothGarment> Wear(Fighter fighter, Costume costume)
    {
        var bones = Bones(fighter);
        var garments = new List<ClothGarment>();
        void Add(float off, bool top, params BodyPartKind[] kinds)
        {
            var worn = bones.Where(b => kinds.Contains(b.Part.Kind)).ToList();
            if (Cut(worn, costume, off, top) is { Quads.Count: > 0 } pattern)
            {
                garments.Add(new ClothGarment(worn, pattern, 0.6f * off));
            }
        }

        if (costume.LegThick > 0)
        {
            BodyPartKind[] legs = [BodyPartKind.Pelvis, .. costume.Leg > 0f ? new[] { BodyPartKind.Thigh } : [], .. costume.Leg > 1f ? new[] { BodyPartKind.Shin } : []];
            Add(0.025f, false, legs);
        }

        if (costume.TopThick > 0 && costume.Sleeve >= 0f && !costume.VoxelTop)
        {
            BodyPartKind[] body = [BodyPartKind.Chest, BodyPartKind.Abdomen, BodyPartKind.Pelvis, .. costume.Sleeve > 0f ? new[] { BodyPartKind.UpperArm } : [], .. costume.Sleeve > 1f ? new[] { BodyPartKind.Forearm } : []];
            Add(0.029f, true, body);
        }

        return garments;
    }

    /// <summary>1 歩進める。</summary>
    public void Step(object wearer, float h, IReadOnlyList<VoxelPart> fragments, IReadOnlyList<ClothSweep> sweeps, Func<Vector3, float> ground, Vector3 wind, Action<Vector3, Vector3, Vector2, Vector4> scrap)
    {
        foreach (var bone in _bones)
        {
            bone.Refresh();
        }

        FollowBody(fragments, h, scrap);
        foreach (var sweep in sweeps)
        {
            Swept(sweep, ReferenceEquals(sweep.Holder, wearer), h, scrap);
        }

        if (_torn)
        {
            Reconnect(h, scrap);
        }

        _age += h;
        var follow = 1f - MathF.Exp(-9f * h); // 体と布の間の空気と擦れ: 体の動きへ引かれる
        foreach (var i in _used)
        {
            var goal = Vector3.Transform(_local[i], _bones[_bone[i]].ToWorld);
            var carried = (goal - _goal[i]) / h;
            _goal[i] = goal;
            if (_pinned[i])
            {
                _position[i] = _previous[i] = goal;
                continue;
            }

            var velocity = (_position[i] - _previous[i]) / h;
            velocity = _held[i] ? Vector3.Lerp(velocity, carried, follow) : velocity * MathF.Exp(-4.5f * h); // 落ちる布は空気で遅くなる（終わりの速さ 約 2 m/s）
            velocity += h * ((wind * (0.6f + (0.8f * ClothCover.Noise(i / 7, (int)(_age * 6f), 5)))) - new Vector3(0f, 9.81f, 0f));
            _previous[i] = _position[i];
            _position[i] += velocity * h;
            _near[i] = Near(i);
        }

        for (var iteration = 0; iteration < Iterations; iteration++)
        {
            foreach (var k in _alive)
            {
                var (a, b, rest, stiffness, _, _) = _links[k];
                var d = _position[b] - _position[a];
                var length = d.Length();
                if (length < 1e-6f || (stiffness < 0.3f && length > rest))
                {
                    continue; // 曲げの糸は縮みだけを押し返す
                }

                var (wa, wb) = (_pinned[a] ? 0f : 1f, _pinned[b] ? 0f : 1f);
                if (wa + wb > 0f)
                {
                    var pull = d * (stiffness * (length - rest) / (length * (wa + wb)));
                    _position[a] += pull * wa;
                    _position[b] -= pull * wb;
                }
            }

            if (iteration % 2 != 0)
            {
                continue; // 当たりは 1 回おきと最後（いちばん重い所）
            }

            foreach (var i in _used)
            {
                if (!_pinned[i])
                {
                    Collide(i, iteration == Iterations - 1, ground);
                }
            }
        }

        foreach (var k in _alive)
        {
            var (a, b, rest, stiffness, quad, _) = _links[k];
            if (stiffness == 1f && _whole[quad] && Vector3.DistanceSquared(_position[a], _position[b]) > rest * rest * SnapStretch * SnapStretch)
            {
                Drop(quad, h, scrap);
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

            var (a, b, c, d) = _quads[q];
            var (pa, pb, pc, pd) = (_position[a], _position[b], _position[c], _position[d]);
            _triangles.Clear();
            if (Vector3.DistanceSquared(pa, pc) <= Vector3.DistanceSquared(pb, pd))
            {
                RightTriangles.Decompose(pa, pb, pc, _triangles);
                RightTriangles.Decompose(pa, pc, pd, _triangles);
            }
            else
            {
                RightTriangles.Decompose(pb, pc, pd, _triangles);
                RightTriangles.Decompose(pb, pd, pa, _triangles);
            }

            var color = ColorOf(q);
            var covers = _held[a] ? _bones[_bone[a]].Part.Worn : 0;
            foreach (var model in _triangles)
            {
                instances.Add(new PrimitiveInstance(PrimitiveKind.Cube, model, Vector3.Zero, color, Mesh: RightTriangles.UnitMesh, Finish: new SurfaceFinish(0.92f, 0f)) { Covers = covers });
            }
        }
    }

    private Vector4 ColorOf(int quad)
    {
        var (a, b, c, _) = _quads[quad];
        var color = _color[quad] * (1f + (0.08f * (ClothCover.Noise(a, b, c) - 0.5f)));
        return new Vector4(Vector3.Clamp(Vector3.Lerp(color, FreshBlood, Math.Clamp(_stain[quad], 0f, 0.92f)), Vector3.Zero, Vector3.One), 1f);
    }

    /// <summary>粒の近く（この歩で動きうる範囲）にある部位。</summary>
    private uint Near(int i)
    {
        var near = 0u;
        for (var b = 0; b < _bones.Count && b < 32; b++)
        {
            var away = Vector3.Abs(Vector3.Transform(_position[i], _bones[b].ToLocal)) - _bones[b].Part.Body.Grid.HalfExtents;
            if (MathF.Max(away.X, MathF.Max(away.Y, away.Z)) < 0.05f)
            {
                near |= 1u << b;
            }
        }

        return near;
    }

    /// <summary>体の表と床の外へ出し、着せた場所から離れ過ぎないようにする。</summary>
    private void Collide(int i, bool last, Func<Vector3, float> ground)
    {
        var p = _position[i];
        if (_held[i])
        {
            var away = p - _goal[i];
            var far = away.Length();
            if (far > Slack)
            {
                p = _goal[i] + (away * (Slack / far));
            }
        }

        var touched = false;
        for (var k = 0; k <= _bones.Count; k++)
        {
            if (k < _bones.Count && (_near[i] & (1u << k)) == 0)
            {
                continue;
            }

            var own = k == _bones.Count; // 自分の部位は最後: 脇のように挟まれた布も、自分の部位の外にはいる
            if (own ? !_held[i] : k == _bone[i])
            {
                if (own || _held[i])
                {
                    continue;
                }
            }

            var bone = _bones[own ? _bone[i] : k];
            var local = Vector3.Transform(p, bone.ToLocal);
            if (bone.Field.Sample(local, out var distance, out var outward) && distance < _skin[i])
            {
                p += Vector3.TransformNormal(outward, bone.ToWorld) * (_skin[i] - distance);
                touched = true;
            }
        }

        if (last)
        {
            var floor = ground(p) + 0.008f;
            if (p.Y < floor)
            {
                p.Y = floor;
                _previous[i] = Vector3.Lerp(_previous[i], p, 0.5f);
            }

            if (touched && _held[i])
            {
                // 肌との擦れ: 体の表に対する滑りを弱める。
                var carried = Vector3.Transform(Vector3.Transform(p, _bones[_bone[i]].ToLocal), _bones[_bone[i]].ToWorld);
                _previous[i] = Vector3.Lerp(_previous[i], carried, 0.15f);
            }
        }

        _position[i] = p;
    }

    /// <summary>支えの体の変化を写す: 削れた所は破れ、切り落とされた側の布は破片について行き、血を吸う。</summary>
    private void FollowBody(IReadOnlyList<VoxelPart> fragments, float h, Action<Vector3, Vector3, Vector2, Vector4> scrap)
    {
        var changed = false;
        for (var b = 0; b < _versions.Length; b++)
        {
            changed |= _versions[b] != _bones[b].Part.Body.Grid.Version;
        }

        if (!changed)
        {
            return;
        }

        var holes = new List<Vector3>();
        for (var i = 0; i < _bone.Length; i++)
        {
            var b = _bone[i];
            if (_support[i] < 0 || b >= _versions.Length || _versions[b] == _bones[b].Part.Body.Grid.Version || _bones[b].Part.Body.Grid.AtIndex(_support[i]) != 0)
            {
                continue;
            }

            var grid = _bones[b].Part.Body.Grid;
            var (x, y, z) = grid.Coordinates(_support[i]);
            var at = Vector3.Transform(grid.CellCenter(x, y, z), _bones[b].ToWorld);
            if (Rebind(i, at, fragments))
            {
                continue;
            }

            _support[i] = -1;
            holes.Add(_position[i]);
        }

        for (var b = 0; b < _versions.Length; b++)
        {
            _versions[b] = _bones[b].Part.Body.Grid.Version;
        }

        for (var q = 0; q < _quads.Length; q++)
        {
            if (!_whole[q])
            {
                continue;
            }

            var (a, b, c, d) = _quads[q];
            _stain[q] = MathF.Max(_stain[q], 0.25f * (StainAt(a) + StainAt(b) + StainAt(c) + StainAt(d)));
            var center = Center(q);
            foreach (var hole in holes)
            {
                var far = Vector3.Distance(center, hole);
                if (far < 0.8f * Cell)
                {
                    Drop(q, h, scrap);
                    break;
                }

                _stain[q] = MathF.Max(_stain[q], 1.1f - (far / (0.07f + (0.06f * ClothCover.Noise(q, 3, 9)))));
            }
        }
    }

    private float StainAt(int i)
    {
        if (_support[i] < 0)
        {
            return 1f;
        }

        var grid = _bones[_bone[i]].Part.Body.Grid;
        var (x, y, z) = grid.Coordinates(_support[i]);
        return grid.Stain(x, y, z);
    }

    /// <summary>支えのセルが切り落とされた破片の側にあれば、そちらへ付け替える。</summary>
    private bool Rebind(int i, Vector3 at, IReadOnlyList<VoxelPart> fragments)
    {
        foreach (var fragment in fragments)
        {
            var grid = fragment.Body.Grid;
            var local = fragment.Body.WorldToGrid(at);
            var reach = Vector3.Abs(local) - grid.HalfExtents;
            if (fragment.Kind != _bones[_bone[i]].Part.Kind || MathF.Max(reach.X, MathF.Max(reach.Y, reach.Z)) > 0.03f)
            {
                continue;
            }

            var cell = NearestSurface(grid, local);
            if (cell < 0)
            {
                continue;
            }

            var (x, y, z) = grid.Coordinates(cell);
            if (Vector3.Distance(grid.CellCenter(x, y, z), local) > 0.03f)
            {
                continue;
            }

            var bone = _bones.FindIndex(b => ReferenceEquals(b.Part.Body, fragment.Body));
            if (bone < 0)
            {
                bone = _bones.Count;
                _bones.Add(new ClothBone(fragment, Vector3.Zero));
                _bones[bone].Refresh();
            }

            _local[i] = Vector3.Transform(Vector3.Transform(_local[i], _bones[_bone[i]].ToWorld), _bones[bone].ToLocal);
            (_bone[i], _support[i], _material[i]) = (bone, cell, grid.AtIndex(cell));
            _torn = true;
            return true;
        }

        return false;
    }

    private void Swept(ClothSweep sweep, bool own, float h, Action<Vector3, Vector3, Vector2, Vector4> scrap)
    {
        var travel = MathF.Max(Vector3.Distance(sweep.From0, sweep.To0), Vector3.Distance(sweep.From1, sweep.To1));
        if (sweep.Keen && !own && travel / h > 2.5f)
        {
            var steps = Math.Clamp((int)(travel / 0.012f), 1, 16);
            for (var q = 0; q < _quads.Length; q++)
            {
                if (!_whole[q])
                {
                    continue;
                }

                var at = Center(q);
                if (Away(at, sweep.To0, sweep.To1).Length() > travel + Cell)
                {
                    continue;
                }

                for (var s = 0; s <= steps; s++)
                {
                    var t = (float)s / steps;
                    if (Away(at, Vector3.Lerp(sweep.From0, sweep.To0, t), Vector3.Lerp(sweep.From1, sweep.To1, t)).Length() < 0.55f * Cell)
                    {
                        Drop(q, h, scrap);
                        break;
                    }
                }
            }

            return;
        }

        for (var i = 0; i < _position.Length; i++)
        {
            var off = Away(_position[i], sweep.To0, sweep.To1);
            var d = off.Length();
            if (!_pinned[i] && d < sweep.Radius && d > 1e-5f)
            {
                _position[i] += off * ((sweep.Radius - d) / d);
            }
        }
    }

    private static Vector3 Away(Vector3 p, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        var t = Math.Clamp(Vector3.Dot(p - a, ab) / MathF.Max(1e-9f, ab.LengthSquared()), 0f, 1f);
        return p - (a + (ab * t));
    }

    private Vector3 Center(int quad)
    {
        var (a, b, c, d) = _quads[quad];
        return 0.25f * (_position[a] + _position[b] + _position[c] + _position[d]);
    }

    private void Drop(int quad, float h, Action<Vector3, Vector3, Vector2, Vector4> scrap)
    {
        _whole[quad] = false;
        _torn = true;
        if (ClothCover.Noise(quad, 1, 2) < 0.4f)
        {
            var (a, _, c, _) = _quads[quad];
            var velocity = 0.5f / h * (_position[a] - _previous[a] + _position[c] - _previous[c]);
            scrap(Center(quad), Vector3.Clamp(velocity, new Vector3(-4f), new Vector3(4f)), new Vector2(Cell), ColorOf(quad));
        }
    }

    /// <summary>裂けた後のつながりを調べ直す: 残った糸だけを使い、留めた所とつながらない布は体から離れて落ちる（小さい切れ端は粒にする）。</summary>
    private void Reconnect(float h, Action<Vector3, Vector3, Vector2, Vector4> scrap)
    {
        _torn = false;
        var root = Enumerable.Range(0, _position.Length).ToArray();
        int Find(int i)
        {
            while (root[i] != i)
            {
                i = root[i] = root[root[i]];
            }

            return i;
        }

        for (var q = 0; q < _quads.Length; q++)
        {
            if (_whole[q])
            {
                var (a, b, c, d) = _quads[q];
                root[Find(b)] = Find(a);
                root[Find(c)] = Find(a);
                root[Find(d)] = Find(a);
            }
        }

        var kept = new HashSet<int>();
        var size = new Dictionary<int, int>();
        for (var i = 0; i < _position.Length; i++)
        {
            if (_pinned[i] || _bone[i] >= _versions.Length)
            {
                _ = kept.Add(Find(i)); // 留めた所か、切り落とされた手足が中に通っている
            }
        }

        for (var q = 0; q < _quads.Length; q++)
        {
            if (_whole[q])
            {
                var r = Find(_quads[q].A);
                size[r] = size.GetValueOrDefault(r) + 1;
            }
        }

        for (var i = 0; i < _position.Length; i++)
        {
            _held[i] = kept.Contains(Find(i));
        }

        for (var q = 0; q < _quads.Length; q++)
        {
            if (_whole[q] && Find(_quads[q].A) is var r && !kept.Contains(r) && size[r] < 5)
            {
                Drop(q, h, scrap);
            }
        }

        _torn = false;
        var used = new bool[_position.Length];
        Changed = true;
        for (var q = 0; q < _quads.Length; q++)
        {
            if (_whole[q])
            {
                var (a, b, c, d) = _quads[q];
                used[a] = used[b] = used[c] = used[d] = true;
            }
        }

        _used.Clear();
        _used.AddRange(Enumerable.Range(0, used.Length).Where(i => used[i]));
        _alive.Clear();
        for (var k = 0; k < _links.Length; k++)
        {
            var (_, _, _, stiffness, quad, other) = _links[k];
            if (stiffness < 0.3f ? _whole[quad] && _whole[other] : _whole[quad] || (other >= 0 && _whole[other]))
            {
                _alive.Add(k);
            }
        }
    }

    private static (int A, int B, float Length, float Stiffness, int Quad, int Other)[] Links(Pattern p)
    {
        var edges = new Dictionary<(int, int), (int Quad, int Other, int NextA, int NextB)>();
        var links = new List<(int, int, float, float, int, int)>();
        float Rest(int a, int b) => Ease * Vector3.Distance(p.Rest[a], p.Rest[b]);
        for (var q = 0; q < p.Quads.Count; q++)
        {
            var (a, b, c, d) = p.Quads[q];
            links.Add((a, c, Rest(a, c), 0.4f, q, -1));
            links.Add((b, d, Rest(b, d), 0.4f, q, -1));
            foreach (var (from, to, before, after) in new[] { (a, b, d, c), (b, c, a, d), (c, d, b, a), (d, a, c, b) })
            {
                var key = from < to ? (from, to) : (to, from);
                var (nearLow, nearHigh) = from < to ? (before, after) : (after, before);
                if (edges.TryGetValue(key, out var first))
                {
                    edges[key] = first with { Other = q };
                    links.Add((first.NextA, nearLow, Rest(first.NextA, nearLow), 0.1f, first.Quad, q)); // 曲げの固さ（となりの四角の、同じ並びの角どうし）
                    links.Add((first.NextB, nearHigh, Rest(first.NextB, nearHigh), 0.1f, first.Quad, q));
                }
                else
                {
                    edges[key] = (q, -1, nearLow, nearHigh);
                }
            }
        }

        foreach (var ((a, b), (quad, other, _, _)) in edges)
        {
            links.Add((a, b, Rest(a, b), 1f, quad, other));
        }

        return [.. links];
    }

    /// <summary>型紙: T の字の体の場所での粒と四角。</summary>
    private sealed class Pattern
    {
        public List<Vector3> Rest { get; } = [];

        public List<int> Bone { get; } = [];

        public List<bool> Pinned { get; } = [];

        public List<(int A, int B, int C, int D)> Quads { get; } = [];

        public List<Vector3> Colors { get; } = [];
    }

    /// <summary>体の部位を、向きをそろえて（腕は横・脚は下）関節でつないだ場所に置く。</summary>
    private static List<ClothBone> Bones(Fighter fighter)
    {
        var body = fighter.Voxels!;
        var parts = new Dictionary<int, VoxelPart>();
        foreach (var part in body.Layers)
        {
            if (part.CellColors is null || part.Kind != BodyPartKind.Head)
            {
                parts[part.Body.BodyId] = part;
            }
        }

        var joints = fighter.BridgeJoints();
        var centers = new Dictionary<int, Vector3> { [parts.First(p => p.Value.Kind == BodyPartKind.Chest).Key] = Vector3.Zero };
        for (var pass = 0; pass < joints.Count; pass++)
        {
            foreach (var (_, parent, child, anchor) in joints)
            {
                if (!parts.TryGetValue(parent, out var p) || !parts.TryGetValue(child, out var c) || centers.ContainsKey(parent) == centers.ContainsKey(child))
                {
                    continue;
                }

                var onParent = anchor - p.Body.GridCenterLocal;
                var onChild = c.Body.WorldToGrid(Vector3.Transform(onParent, p.Body.GridToWorld()));
                if (centers.TryGetValue(parent, out var at))
                {
                    centers[child] = at + onParent - onChild;
                }
                else
                {
                    centers[parent] = centers[child] + onChild - onParent;
                }
            }
        }

        var wearer = 4 * (1 + parts.First(p => p.Value.Kind == BodyPartKind.Chest).Key);
        foreach (var (id, center) in centers)
        {
            parts[id].Worn = wearer + (parts[id].Kind is BodyPartKind.UpperArm or BodyPartKind.Forearm ? (center.X < 0f ? 1 : 2) : 0);
        }

        return [.. centers.Select(c => new ClothBone(parts[c.Key], c.Value))];
    }

    /// <summary>部位を合わせた形から <paramref name="off"/> [m] 離れた面を、一辺 <see cref="Cell"/> の格子で型取りする（格子の 1 マスに粒 1 つ、面をまたぐ辺ごとに四角 1 つ）。</summary>
    private static Pattern? Cut(List<ClothBone> bones, Costume costume, float off, bool top)
    {
        if (bones.Count == 0)
        {
            return null;
        }

        const float reach = 3f * Cell;
        var (low, high) = (new Vector3(float.MaxValue), new Vector3(float.MinValue));
        foreach (var b in bones)
        {
            low = Vector3.Min(low, b.Center - b.Part.Body.Grid.HalfExtents - new Vector3(reach));
            high = Vector3.Max(high, b.Center + b.Part.Body.Grid.HalfExtents + new Vector3(reach));
        }

        var span = (high - low) / Cell;
        var (nx, ny, nz) = ((int)span.X + 2, (int)span.Y + 2, (int)span.Z + 2);
        int At(int x, int y, int z) => x + (nx * (y + (ny * z)));
        Vector3 Node(int x, int y, int z) => low + (Cell * new Vector3(x, y, z));
        var field = new float[nx * ny * nz];
        var nearest = new int[field.Length];
        for (var z = 0; z < nz; z++)
        {
            for (var y = 0; y < ny; y++)
            {
                for (var x = 0; x < nx; x++)
                {
                    var i = At(x, y, z);
                    (field[i], nearest[i]) = (reach, -1);
                    for (var b = 0; b < bones.Count; b++)
                    {
                        if (bones[b].Field.Sample(Node(x, y, z) - bones[b].Center, out var d, out _) && d < field[i])
                        {
                            (field[i], nearest[i]) = (d, b);
                        }
                    }

                    field[i] -= off;
                }
            }
        }

        var pattern = new Pattern();
        var point = new int[field.Length];
        var colors = new List<Vector3>();
        Array.Fill(point, -1);
        for (var z = 0; z < nz - 1; z++)
        {
            for (var y = 0; y < ny - 1; y++)
            {
                for (var x = 0; x < nx - 1; x++)
                {
                    var (sum, crossings, bone, least) = (Vector3.Zero, 0, -1, float.MaxValue);
                    for (var e = 0; e < 12; e++)
                    {
                        var (axis, u, v) = (e / 4, e & 1, (e >> 1) & 1);
                        var (ax, ay, az) = axis switch { 0 => (x, y + u, z + v), 1 => (x + u, y, z + v), _ => (x + u, y + v, z) };
                        var (bx, by, bz) = (ax + (axis == 0 ? 1 : 0), ay + (axis == 1 ? 1 : 0), az + (axis == 2 ? 1 : 0));
                        var (fa, fb) = (field[At(ax, ay, az)], field[At(bx, by, bz)]);
                        foreach (var (f, n) in new[] { (fa, nearest[At(ax, ay, az)]), (fb, nearest[At(bx, by, bz)]) })
                        {
                            if (n >= 0 && f < least)
                            {
                                (least, bone) = (f, n);
                            }
                        }

                        if (fa < 0f != fb < 0f)
                        {
                            sum += Vector3.Lerp(Node(ax, ay, az), Node(bx, by, bz), fa / (fa - fb));
                            crossings++;
                        }
                    }

                    if (crossings == 0 || bone < 0)
                    {
                        continue;
                    }

                    var at = sum / crossings;
                    var part = bones[bone].Part;
                    var n1 = (at - bones[bone].Center) / part.Body.Grid.HalfExtents;
                    if (Dye(costume, part, n1, top, bones) is not { } color)
                    {
                        continue;
                    }

                    point[At(x, y, z)] = pattern.Rest.Count;
                    pattern.Rest.Add(at);
                    pattern.Bone.Add(bone);
                    pattern.Pinned.Add(top ? part.Kind == BodyPartKind.Chest && n1.Y > 0.93f && MathF.Abs(n1.X) < 0.75f : part.Kind == BodyPartKind.Pelvis && n1.Y > 0.72f);
                    colors.Add(color);
                }
            }
        }

        for (var z = 1; z < nz - 1; z++)
        {
            for (var y = 1; y < ny - 1; y++)
            {
                for (var x = 1; x < nx - 1; x++)
                {
                    var here = field[At(x, y, z)] < 0f;
                    for (var axis = 0; axis < 3; axis++)
                    {
                        var there = field[axis switch { 0 => At(x + 1, y, z), 1 => At(x, y + 1, z), _ => At(x, y, z + 1) }] < 0f;
                        if (here == there)
                        {
                            continue;
                        }

                        var (a, b, c, d) = axis switch
                        {
                            0 => (At(x, y - 1, z - 1), At(x, y, z - 1), At(x, y, z), At(x, y - 1, z)),
                            1 => (At(x - 1, y, z - 1), At(x - 1, y, z), At(x, y, z), At(x, y, z - 1)),
                            _ => (At(x - 1, y - 1, z), At(x, y - 1, z), At(x, y, z), At(x - 1, y, z)),
                        };
                        var (pa, pb, pc, pd) = (point[a], point[b], point[c], point[d]);
                        if (pa < 0 || pb < 0 || pc < 0 || pd < 0)
                        {
                            continue;
                        }

                        pattern.Quads.Add(here ? (pa, pb, pc, pd) : (pa, pd, pc, pb));
                        pattern.Colors.Add(colors[pc]);
                    }
                }
            }
        }

        return pattern;
    }

    /// <summary>型紙の点の色（布の無い所 = 襟ぐり・袖口の先・裾の下は null）。</summary>
    private static Vector3? Dye(Costume costume, VoxelPart part, Vector3 n, bool top, List<ClothBone> bones)
    {
        var kind = part.Kind;
        var distal = kind is BodyPartKind.UpperArm or BodyPartKind.Forearm ? part.DistalHigh ? n.X : -n.X : -n.Y;
        var follows = kind switch
        {
            BodyPartKind.UpperArm => bones.Any(b => b.Part.Kind == BodyPartKind.Forearm),
            BodyPartKind.Thigh => bones.Any(b => b.Part.Kind == BodyPartKind.Shin),
            BodyPartKind.Forearm or BodyPartKind.Shin => false,
            _ => true,
        };
        if ((!follows && distal > 1f) || (!top && kind == BodyPartKind.Pelvis && n.Y > 1.02f) || (top && kind == BodyPartKind.Pelvis && n.Y < -0.15f))
        {
            return null;
        }

        var color = ClothCover.ColorAt(costume, kind, n, (int)MathF.Round(n.X * 9f) + 30, 0, part.DistalHigh);
        return color is null ? null : top && kind == BodyPartKind.Pelvis ? costume.Clothes.TopColor : color;
    }

    private static int NearestSurface(VoxelGrid grid, Vector3 local)
    {
        var (best, nearest) = (-1, float.MaxValue);
        for (var i = 0; i < grid.CellCount; i++)
        {
            var (x, y, z) = grid.Coordinates(i);
            if (grid.AtIndex(i) != 0 && Vector3.DistanceSquared(grid.CellCenter(x, y, z), local) is var d && d < nearest)
            {
                (best, nearest) = (i, d);
            }
        }

        return best;
    }
}
