using System.Numerics;
using System.Runtime.InteropServices;
using Aigis.Foundation.Voxels;
using Aigis.Render;
using MiniRing.Voxels;

namespace MiniRing;

/// <summary>
/// 体の表面の血（描画だけ。試合に効かない）: 体のボクセルの、外に露出したセルごとに血の量 [m³] を持つ。
/// <list type="bullet">
/// <item>入る所: 傷の口（滴りの出血は飛ばずに傷の周りの面を濡らす）と、飛んできて当たった滴（<see cref="Catch"/>）。</item>
/// <item>流れ: 薄い膜が重力で斜面を下る速さ u = ρ g h² sinθ / (3 μ)（粘性の薄膜）で、体の姿勢が変われば、局所の重力の向きが変わって流れる向きも変わる。
/// セルの膜が保てる厚さ（<see cref="Retain"/>）を超えた分だけ流れる。</item>
/// <item>重ねた格子: 頭には、皮膚を持つ顔の層が重なっている。外から見えないセル（重なった層の下・体の中）には置かず、いちばん近い見えるセルへ移す。</item>
/// <item>滴り: 流れの行き止まりで下が空いているセルの血は、近くのいちばん低い先（<see cref="Tip"/>）へ集まってぶら下がり、重さで離れるときに糸を引いて落ちる
/// （<see cref="Pour"/>。流れ込む量が多ければ切れ目のない糸、少なければ間の空いた滴）。</item>
/// <item>壊れたボクセル: セルが空になればそのセルの血は消える。露出しなくなったセル（周りが埋まった）も消す。</item>
/// <item>見た目: 濡れたセルを、体の組織の色とは別に決めた血の膜の色（厚さで薄い赤 → 暗い赤、血が止まって時間が経つと赤褐色・つや消し）で覆う。
/// 膜の不透明度は厚さで決まり（<see cref="BloodLook.BloodFilmOpacity"/>）、薄い膜は下の皮膚の色が透け、厚くなるほど血の色になる。</item>
/// </list>
/// </summary>
internal sealed class BodyBlood
{
    /// <summary>セルの表面に残る血の膜の厚さ [m]（濡れた面が保つ厚さ。これを超えた分だけ流れる）。</summary>
    public const float Retain = 1.5e-4f;

    /// <summary>1 つの破片の断面で、血がにじみ出るセルの上限（多ければ間引く）。</summary>
    public const int MaxSeepCells = 120;

    /// <summary>描く濡れたセルの上限（超えたら古いものから捨てる）。</summary>
    public const int Capacity = 1800;

    /// <summary>流れの向きに使う斜面の下がり（sinθ）の下限（これより緩い面は流れない: 平らな所に血が溜まる）。</summary>
    public const float MinSlope = 0.2f;

    /// <summary>血が止まってから乾き始めるまでの時間 [s]。</summary>
    public const float DryDelay = 6f;

    /// <summary>膜の不透明度が 1 − 1/e になる厚さ [m]（これより薄い膜は皮膚が透ける）。</summary>
    public const float OpaqueDepth = 9e-5f;

    /// <summary>行き止まりのセルの血が、近くの先へ移る時定数 [s]。</summary>
    private const float GatherSeconds = 0.05f;

    /// <summary>ぶら下がった血の根もとの半径 [m]（離れる速さ = 流量 / この断面）。</summary>
    private const float NeckRadius = 5e-3f;

    /// <summary>垂れる糸の塊の間隔 [s]（120 Hz。落ちる糸はなめらかな曲線なので、噴流より粗くてよい）。</summary>
    private const float PourStep = 1f / 120f;

    /// <summary>流れを数える間隔 [s]（30 Hz）。</summary>
    public const float FlowStep = 1f / 30f;

    private static readonly (int X, int Y, int Z)[] Neighbours = BuildNeighbours();

    private readonly Dictionary<VoxelPart, Dictionary<int, WetCell>> _wet = [];
    private readonly Dictionary<(VoxelPart, int), (int Version, int Cell)> _woundCells = [];
    private readonly List<Bound> _bounds = [];
    private Vector3 _boxMin, _boxMax; // 全部の外接球を囲む箱（少し広め）。外の血はどの部位にも当たらない
    private readonly Dictionary<VoxelPart, Reservoir> _reservoirs = [];
    private readonly Dictionary<VoxelPart, Overlap> _overlaps = []; // 同じ剛体に重なった、もう一方の格子（頭 ↔ 顔の層）
    private readonly List<Tip> _tips = [];
    private readonly List<Move> _moves = [];
    private readonly List<int> _gone = [];
    private float _flowClock;
    private int _total;

    /// <summary>濡れているセルの数。</summary>
    public int WetCells => _total;

    /// <summary>1 つの部位の、濡れているセルの数（調べもの・テスト用）。</summary>
    public int WetCellsOn(VoxelPart part) => _wet.TryGetValue(part, out var cells) ? cells.Count : 0;

    /// <summary>1 つの部位の表面にある血の体積 [m³]（見た目の倍率を掛けた後。調べもの・テスト用）。</summary>
    public float VolumeOn(VoxelPart part) => _wet.TryGetValue(part, out var cells) ? cells.Values.Sum(c => c.Volume) + _tips.Where(t => t.Part == part).Sum(t => t.Pending) : 0f;

    /// <summary>血がぶら下がっている先の数（調べもの・テスト用）。</summary>
    public int Tips => _tips.Count;

    /// <summary>この歩で体の位置を読む（滴が当たるか調べるための、部位ごとの外接球と世界 → 格子の変換）。</summary>
    public void Prepare(IEnumerable<Fighter> fighters)
    {
        _bounds.Clear();
        (_boxMin, _boxMax) = (new Vector3(float.MaxValue), new Vector3(float.MinValue));
        _overlaps.Clear();
        foreach (var fighter in fighters)
        {
            if (fighter.Voxels is not { } body)
            {
                continue;
            }

            if (body.Face is { } face)
            {
                foreach (var part in body.Parts)
                {
                    if (part.Body.BodyId == face.Body.BodyId && Matrix4x4.Invert(face.Body.GridToWorld(), out var toFace)
                        && Matrix4x4.Invert(part.Body.GridToWorld(), out var toPart))
                    {
                        _overlaps[part] = new Overlap(face, part.Body.GridToWorld() * toFace);
                        _overlaps[face] = new Overlap(part, face.Body.GridToWorld() * toPart);
                    }
                }
            }

            foreach (var part in body.Layers)
            {
                var grid = part.Body.Grid;
                var toWorld = part.Body.GridToWorld();
                if (!Matrix4x4.Invert(toWorld, out var inverse))
                {
                    continue;
                }

                AddBound(part, toWorld, inverse);
            }
        }
    }

    private void AddBound(VoxelPart part, Matrix4x4 toWorld, Matrix4x4 toGrid)
    {
        var grid = part.Body.Grid;
        var center = Vector3.Transform(Vector3.Zero, toWorld);
        var radius = grid.HalfExtents.Length() + (grid.CellSize.X * 0.5f);
        _bounds.Add(new Bound(part, center, radius, toGrid));
        var reach = new Vector3(radius + 1e-3f); // 1 mm は丸めの余裕（箱が球より先に当たりを捨てないように）
        _boxMin = Vector3.Min(_boxMin, center - reach);
        _boxMax = Vector3.Max(_boxMax, center + reach);
    }

    /// <summary>
    /// 切り離された物（つながりで分かれた破片・関節から外れた部位）に、本体と同じ膜を持たせる: 初めて見たとき、破片が抱えている血
    /// （肉の体積 × <see cref="BloodLook.FragmentBloodFraction"/> × 見た目の倍率）を溜めておき、断面（元の表面でない露出したセル）から
    /// 時定数 <see cref="BloodLook.FragmentDrainSeconds"/> で膜へにじみ出させる。そこから先は体と同じ流れ・滴り・不透明度・光沢。
    /// 飛んできた血の塊も当たる（<see cref="Catch"/>）。
    /// </summary>
    public void TrackDetached(IEnumerable<VoxelPart> detached, BloodLook look)
    {
        foreach (var part in detached)
        {
            var grid = part.Body.Grid;
            var toWorld = part.Body.GridToWorld();
            if (!Matrix4x4.Invert(toWorld, out var inverse))
            {
                continue;
            }

            if (!_reservoirs.ContainsKey(part))
            {
                var (w, h, d) = grid.Dimensions;
                var occupied = 0;
                for (var i = 0; i < w * h * d; i++)
                {
                    occupied += grid.AtIndex(i) != 0 ? 1 : 0;
                }

                var cell = grid.CellSize;
                _reservoirs[part] = new Reservoir(occupied * cell.X * cell.Y * cell.Z * look.FragmentBloodFraction * VolumeScale, -1, []);
            }

            if (!_bounds.Exists(b => b.Part == part))
            {
                AddBound(part, toWorld, inverse);
            }
        }
    }

    /// <summary>破片の血を断面のセルへにじませる（流れの計算の前、<see cref="FlowStep"/> ごと）。</summary>
    private void Seep(float dt, BloodLook look)
    {
        foreach (var (part, reservoir) in _reservoirs)
        {
            if (reservoir.Volume <= 1e-12f)
            {
                continue;
            }

            var grid = part.Body.Grid;
            var cutCells = reservoir.CutCells;
            if (reservoir.Version != grid.Version)
            {
                cutCells = CutCells(grid);
            }

            if (cutCells.Length == 0)
            {
                _reservoirs[part] = reservoir with { Version = grid.Version, CutCells = cutCells };
                continue;
            }

            var released = reservoir.Volume * (1f - MathF.Exp(-dt / MathF.Max(0.1f, look.FragmentDrainSeconds)));
            foreach (var cell in cutCells)
            {
                Deposit(part, cell, released / cutCells.Length, part.BloodCopper);
            }

            _reservoirs[part] = new Reservoir(reservoir.Volume - released, grid.Version, cutCells);
        }
    }

    /// <summary>断面のセル（元の表面でなく、露出しているセル）。多すぎれば等間隔に間引く（<see cref="MaxSeepCells"/>）。</summary>
    private static int[] CutCells(VoxelGrid grid)
    {
        var (w, h, d) = grid.Dimensions;
        var all = new List<int>();
        for (var z = 0; z < d; z++)
        {
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    // 熱で塞いだ切り口（ライトセーバー、VoxelGrid.IsSealed）からはにじまない。
                    if (grid.At(x, y, z) != 0 && !grid.IsOriginalSurface(x, y, z) && !grid.IsSealed(grid.Index(x, y, z)) && Exposed(grid, x, y, z))
                    {
                        all.Add(grid.Index(x, y, z));
                    }
                }
            }
        }

        if (all.Count <= MaxSeepCells)
        {
            return [.. all];
        }

        var stride = (float)all.Count / MaxSeepCells;
        return [.. Enumerable.Range(0, MaxSeepCells).Select(i => all[(int)(i * stride)])];
    }

    /// <summary>
    /// 空中の血の塊（位置 <paramref name="position"/>、体積 <paramref name="volume"/>）が体のボクセルに当たっていれば、
    /// 当たったセルの膜に足して true を返す（塊は消える）。
    /// </summary>
    public bool Catch(Vector3 position, float volume, float copper = 0f)
    {
        if (Vector3.Min(position, _boxMin) != _boxMin || Vector3.Max(position, _boxMax) != _boxMax)
        {
            return false;
        }

        // 血の塊の数 × 部位の数だけ回るので、外接球の表は写さずに読む。
        foreach (ref readonly var b in CollectionsMarshal.AsSpan(_bounds))
        {
            if (Vector3.DistanceSquared(position, b.Center) > b.Radius * b.Radius)
            {
                continue;
            }

            var grid = b.Part.Body.Grid;
            var local = Vector3.Transform(position, b.ToGrid);
            var size = grid.CellSize;
            var x = (int)MathF.Floor((local.X + grid.HalfExtents.X) / size.X);
            var y = (int)MathF.Floor((local.Y + grid.HalfExtents.Y) / size.Y);
            var z = (int)MathF.Floor((local.Z + grid.HalfExtents.Z) / size.Z);
            var (w, h, d) = grid.Dimensions;
            if (x < 0 || y < 0 || z < 0 || x >= w || y >= h || z >= d || grid.At(x, y, z) == 0)
            {
                continue;
            }

            // 体の中・重なった層の下に当たった血は、いちばん近い見える面へ出る（中のセルに置くと、描かれないまま消える）。
            var cell = Open(b.Part, x, y, z) ? grid.Index(x, y, z) : NearestSurfaceCell(b.Part, local);
            Deposit(b.Part, cell >= 0 ? cell : grid.Index(x, y, z), volume * VolumeScale, copper);
            return true;
        }

        return false;
    }

    /// <summary>傷の口（<paramref name="part"/> の局所の <paramref name="wound"/>）の周りの面に、体積 <paramref name="volume"/> の血を足す。</summary>
    public void DepositAtWound(VoxelPart part, Vector3 wound, float volume)
    {
        // 皮膚が重なった細かい層にある部位（頭）では、まずその層の傷の縁へ。
        var fine = _overlaps.TryGetValue(part, out var over) && over.Other.Body.Grid.CellSize.X < part.Body.Grid.CellSize.X;
        if (fine && WoundCell(over.Other, Vector3.Transform(wound, over.ToOther)) is var skin and >= 0)
        {
            Deposit(over.Other, skin, volume * VolumeScale, part.BloodCopper);
        }
        else if (WoundCell(part, wound) is var cell and >= 0)
        {
            Deposit(part, cell, volume * VolumeScale, part.BloodCopper);
        }
    }

    /// <summary>傷の口にいちばん近い見えるセル（格子が変わるまで覚えておく）。無ければ -1。</summary>
    private int WoundCell(VoxelPart part, Vector3 wound)
    {
        var version = part.Body.Grid.Version;
        var key = (part, (int)MathF.Round(wound.X * 1e4f) ^ ((int)MathF.Round(wound.Y * 1e4f) << 10) ^ ((int)MathF.Round(wound.Z * 1e4f) << 20));
        if (!_woundCells.TryGetValue(key, out var found) || found.Version != version)
        {
            found = (version, NearestSurfaceCell(part, wound));
            _woundCells[key] = found;
        }

        return found.Cell;
    }

    private void Deposit(VoxelPart part, int cell, float volume, float copper)
    {
        if (!_wet.TryGetValue(part, out var cells))
        {
            cells = [];
            _wet[part] = cells;
        }

        if (cells.TryGetValue(cell, out var c))
        {
            cells[cell] = c with { Volume = c.Volume + volume, Fed = _flowClockNow, Copper = Mix(c.Copper, c.Volume, copper, volume) };
        }
        else if (_total < Capacity)
        {
            cells[cell] = new WetCell(volume, _flowClockNow, copper);
            _total++;
        }
    }

    private float _flowClockNow;
    private BloodLook _look = BloodLook.Default;

    /// <summary>体に溜まる量の見た目の倍率（<see cref="BloodLook.VisualBloodVolumeMultiplier"/>。描画だけ）。</summary>
    public float VolumeScale { get; set; } = 1f;

    /// <summary>
    /// 血を流す: 重力の向きの斜面を下り、行き止まりの血は近くの低い先に集まってぶら下がる（落とすのは <see cref="Pour"/>）。
    /// 壊れたセル・露出しなくなったセルは捨てる。
    /// </summary>
    public void Step(float dt, float now, BloodLook look)
    {
        _look = look;
        _flowClockNow = now;
        _flowClock += dt;
        if (_flowClock < FlowStep)
        {
            return;
        }

        var step = _flowClock;
        _flowClock = 0f;
        Seep(step, look);
        foreach (var (part, cells) in _wet)
        {
            if (cells.Count == 0)
            {
                continue;
            }

            Flow(part, cells, step);
        }
    }

    /// <summary>血が集まって落ちる先を、この歩の体の位置へ動かす（<paramref name="dt"/> の間の動きから速さも出す）。使われなくなった先は忘れる。</summary>
    public void MoveTips(float dt)
    {
        for (var i = _tips.Count - 1; i >= 0; i--)
        {
            var tip = _tips[i];
            var at = Vector3.Transform(tip.Local, tip.Part.Body.GridToWorld());
            // 先が別のセルへ移った歩・作られた歩は、動いた分を速さと見ない。
            tip.Velocity = tip.Moved ? Vector3.Zero : (at - tip.At) / MathF.Max(dt, 1e-4f);
            tip.Moved = false;
            tip.At = at;
            tip.Unfed += dt;
            if (tip.Unfed > 2f && !tip.Pouring && tip.Pending < 0.05f * BloodFluid.DripVolume)
            {
                _tips.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// ぶら下がった血を小さな歩 <paramref name="h"/> のぶん落とす。支えきれる量（タテの法則）を超えると離れ始め、溜まった量に比例した勢いで流れ出て、
    /// 尽きれば切れる。<paramref name="back"/> は歩の終わりまでの残り [s]（先の位置を戻す）。
    /// </summary>
    public void Pour(float h, float back, BloodStreams streams, BloodNoise noise, BloodLook look)
    {
        foreach (var tip in _tips)
        {
            PourFrom(tip, h, back, streams, noise, look);
        }
    }

    /// <summary>1 つの先のぶん（<see cref="Pour"/>）。</summary>
    internal static void PourFrom(Tip tip, float h, float back, BloodStreams streams, BloodNoise noise, BloodLook look)
    {
        if (!tip.Pouring)
        {
            if (tip.Pending < tip.Hold)
            {
                return;
            }

            (tip.Pouring, tip.Fresh) = (true, true);
        }

        var flow = tip.Pending / look.PourSeconds;
        var part = flow * h;
        tip.Pending -= part;
        tip.Owed += part;
        tip.Clock += h;
        var done = tip.Pending < 0.1f * tip.Contact;
        if (tip.Clock >= PourStep - 1e-5f || done)
        {
            // 離れる速さ = 流量 / ぶら下がった根もとの断面。細い流れでも、止まったままにはならない。
            var speed = MathF.Max(0.08f, flow / (MathF.PI * NeckRadius * NeckRadius));
            streams.Pour(tip, tip.At - (tip.Velocity * back), tip.Velocity, tip.Owed, flow, speed, tip.Clock, tip.Fresh, tip.Copper, look);
            (tip.Owed, tip.Clock, tip.Fresh) = (0f, 0f, false);
        }

        if (done)
        {
            tip.Pouring = false;
            tip.Hold = tip.Contact * MathF.Exp(0.9f * noise.Signed()); // 次に離れる量（接触の面の形で 0.4〜2.5 倍）
        }
    }

    /// <summary>行き止まりのセルの血を、近くのいちばん低い先へ集める。</summary>
    private void Hang(VoxelPart part, Vector3 local, Vector3 world, float volume, float contact, float copper)
    {
        Tip? near = null;
        var best = _look.DripGather * _look.DripGather;
        foreach (var tip in _tips)
        {
            var distance = Vector3.DistanceSquared(tip.At, world);
            if (distance < best && (tip.Part == part || tip.At.Y <= world.Y))
            {
                (near, best) = (tip, distance);
            }
        }

        if (near is null)
        {
            near = new Tip(part, contact) { Local = local, At = world, Moved = true };
            _tips.Add(near);
        }
        else if (near.Part == part && !near.Pouring && world.Y < near.At.Y - 0.005f)
        {
            (near.Local, near.At, near.Moved) = (local, world, true); // もっと低い所が見つかれば、そこへ集まる
        }

        near.Copper = Mix(near.Copper, near.Pending, copper, volume);
        near.Pending += volume;
        near.Unfed = 0f;
    }

    private void Flow(VoxelPart part, Dictionary<int, WetCell> cells, float dt)
    {
        var grid = part.Body.Grid;
        var toWorld = part.Body.GridToWorld();
        if (!Matrix4x4.Invert(toWorld, out var inverse))
        {
            return;
        }

        var down = Vector3.Normalize(Vector3.TransformNormal(-Vector3.UnitY, inverse)); // 局所の重力の向き
        var size = grid.CellSize;
        var area = size.X * size.Y;
        var retain = Retain * _look.SurfaceAdhesion * area; // 付着しやすいほど厚い膜が流れずに残る
        // ぶら下がって支えきれる量: 体から滴る血は、濡れたセルの面（幅 size.X。濡れた筋は隣のセルへも広がるので、接触の半径はセル 1 つ分）で支えられてぶら下がり、1 つの大きな滴に育ってから離れる（傷の口より広いので、細かい点にならない）。
        var dripVolume = MathF.Max(BloodFluid.DripVolume, BloodFluid.DripVolumeAt(size.X));
        Span<(float Fall, float Reach)> falls = stackalloc (float, float)[Neighbours.Length]; // 隣の向きごとの、重力の向きの下がりと距離
        for (var n = 0; n < falls.Length; n++)
        {
            var step = new Vector3(Neighbours[n].X, Neighbours[n].Y, Neighbours[n].Z) * size;
            falls[n] = (Vector3.Dot(step, down) / step.Length(), step.Length());
        }

        var gathered = 1f - MathF.Exp(-dt / GatherSeconds);
        _moves.Clear();
        _gone.Clear();
        foreach (var (index, cell) in cells)
        {
            var (x, y, z) = grid.Coordinates(index);
            if (grid.AtIndex(index) == 0 || !Open(part, x, y, z))
            {
                _gone.Add(index); // 削れた・埋まった: そのセルの血は消える
                continue;
            }

            var held = retain * (1f + (_look.SkinUnevenness * Uneven(index)));
            var excess = cell.Volume - held;
            if (excess <= 0f)
            {
                continue;
            }

            var best = -1;
            var bestSlope = MinSlope;
            var downhill = false; // 重力だけで下れる先があるか（無ければ、そこにぶら下がって滴る）
            for (var n = 0; n < Neighbours.Length; n++)
            {
                var (fall, reach) = falls[n];
                if (fall < -MinSlope)
                {
                    continue; // 上へは流れない
                }

                var (nx, ny, nz) = Neighbours[n];
                if (!Inside(grid, x + nx, y + ny, z + nz))
                {
                    continue;
                }

                // 隣が乾いていても（いちばん急な見積もり）今の先より緩ければ、選ばれない。辞書を引く前に捨てる。
                var to = grid.Index(x + nx, y + ny, z + nz);
                var leaning = fall + (0.5f * _look.SkinUnevenness * Uneven(to));
                var mayDrain = !downhill && fall > MinSlope;
                if ((!mayDrain && leaning + (cell.Volume / area / reach) <= bestSlope) || grid.AtIndex(to) == 0)
                {
                    continue;
                }

                // 膜を動かすのは面の下がりと、厚い所から薄い所へ押す膜の厚さの差（薄膜の潤滑近似）。平らな肩にも溜まり続けず、広がって縁から流れ落ちる。
                var there = cells.TryGetValue(to, out var next) ? next.Volume : 0f;
                var slope = leaning + ((cell.Volume - there) / area / reach);
                // 見えるかどうかは重いので、選ばれうる先だけ最後に調べる。
                if ((slope > bestSlope || mayDrain) && Open(part, x + nx, y + ny, z + nz))
                {
                    downhill |= fall > MinSlope;
                    if (slope > bestSlope)
                    {
                        (bestSlope, best) = (slope, to);
                    }
                }
            }

            if (!downhill && AirBelow(grid, x, y, z, down))
            {
                var at = grid.CellCenter(x, y, z) + (down * size.X * 0.5f);
                var leaving = excess * gathered;
                Hang(part, at, Vector3.Transform(at, toWorld), leaving, dripVolume, cell.Copper);
                _moves.Add(new Move(index, -1, leaving));
            }
            else if (best >= 0)
            {
                var h = excess / area;
                var speed = _look.SurfaceFlowSpeed * BloodFluid.Density * BloodFluid.Gravity * h * h * bestSlope / (3f * BloodFluid.Viscosity);
                _moves.Add(new Move(index, best, excess * MathF.Min(1f, speed * dt / size.X)));
            }
        }

        foreach (var move in _moves)
        {
            var source = cells[move.From];
            cells[move.From] = source with { Volume = source.Volume - move.Volume };
            if (move.To >= 0)
            {
                cells[move.To] = cells.TryGetValue(move.To, out var to)
                    ? to with { Volume = to.Volume + move.Volume, Fed = _flowClockNow, Copper = Mix(to.Copper, to.Volume, source.Copper, move.Volume) }
                    : AddCell(move.Volume, source.Copper);
            }
        }

        foreach (var index in _gone)
        {
            if (cells.Remove(index))
            {
                _total--;
            }
        }
    }

    /// <summary>セルの場所で決まる皮膚のむら（-1〜1。同じ場所はいつも同じ）。</summary>
    private static float Uneven(int index)
    {
        var h = (uint)index * 2654435761u;
        h ^= h >> 15;
        h *= 2246822519u;
        h ^= h >> 13;
        return ((h & 0xFFFF) / 32767.5f) - 1f;
    }

    /// <summary>混ざった血の銅の割合（体積の重み）。</summary>
    private static float Mix(float a, float volumeA, float b, float volumeB) => a == b ? a : ((a * volumeA) + (b * volumeB)) / MathF.Max(1e-18f, volumeA + volumeB);

    private WetCell AddCell(float volume, float copper)
    {
        _total++;
        return new WetCell(volume, _flowClockNow, copper);
    }

    /// <summary>濡れたセルを、少し大きな光沢のある立方体で描く（物理の空間）。</summary>
    public void WriteInstances(ICollection<PrimitiveInstance> into, BloodLook look, float now)
    {
        foreach (var (part, cells) in _wet)
        {
            if (cells.Count == 0)
            {
                continue;
            }

            var grid = part.Body.Grid;
            var toWorld = part.Body.GridToWorld();
            var size = grid.CellSize;
            var area = size.X * size.Y;
            foreach (var (index, cell) in cells)
            {
                var (x, y, z) = grid.Coordinates(index);
                var thickness = cell.Volume / area;
                var dry = Math.Clamp((now - cell.Fed - DryDelay) / MathF.Max(1f, look.DryingSeconds), 0f, 1f);
                // 組織の色と血の膜は別に決めて、膜の不透明度で重ねる（薄い膜は皮膚が透ける）。
                var tissue = grid.Palette[grid.AtIndex(index)].Color;
                var tissueColor = new Vector3(tissue.X, tissue.Y, tissue.Z);
                var opacity = look.BloodFilmOpacity * (1f - MathF.Exp(-thickness / OpaqueDepth));
                var blood = BloodLook.Metal(look.Aged(look.WetColor(thickness * 8f), dry), cell.Copper);
                var color = new Vector4(Vector3.Lerp(tissueColor, blood, opacity), 1f);
                var grow = 1.04f + (0.3f * Math.Clamp(thickness / 6e-4f, 0f, 1f)); // 厚い膜ほど盛り上がる
                var model = Matrix4x4.CreateScale(size * grow) * Matrix4x4.CreateTranslation(grid.CellCenter(x, y, z)) * toWorld;
                var roughness = float.Lerp(0.7f, look.Roughness(dry), opacity);
                into.Add(new PrimitiveInstance(PrimitiveKind.Cube, model, Vector3.Zero, color, Finish: new SurfaceFinish(roughness, look.Metallic)));
            }
        }
    }

    /// <summary>落ちる前の、先にぶら下がった血（溜まるほど下へ膨らむ）。</summary>
    public void WriteHanging(ICollection<PrimitiveInstance> into, BloodLook look)
    {
        var finish = new SurfaceFinish(look.WetRoughness, look.Metallic);
        foreach (var tip in _tips)
        {
            if (tip.Pending < 0.25f * tip.Contact)
            {
                continue; // 濡れているだけ
            }

            var real = BloodFluid.SphereRadius(MathF.Min(tip.Pending, tip.Contact));
            var radius = real * look.DropGainAt(real) * 0.8f;
            BloodStreams.WriteTapered(tip.At - (Vector3.UnitY * radius * 0.4f), -Vector3.UnitY, radius * 1.4f, radius * 0.8f, into, BloodStreams.AirColor(real, tip.Copper, look), finish);
        }
    }

    /// <summary>全部忘れる（試合の作り直し。体が新しくなるので）。</summary>
    public void Clear()
    {
        _wet.Clear();
        _woundCells.Clear();
        _reservoirs.Clear();
        _tips.Clear();
        _total = 0;
    }

    /// <summary><paramref name="part"/> の局所の <paramref name="local"/> にいちばん近い、外から見えるセル（無ければ -1）。</summary>
    private int NearestSurfaceCell(VoxelPart part, Vector3 local)
    {
        var grid = part.Body.Grid;
        var size = grid.CellSize;
        var cx = (int)MathF.Round(((local.X + grid.HalfExtents.X) / size.X) - 0.5f);
        var cy = (int)MathF.Round(((local.Y + grid.HalfExtents.Y) / size.Y) - 0.5f);
        var cz = (int)MathF.Round(((local.Z + grid.HalfExtents.Z) / size.Z) - 0.5f);
        var best = -1;
        var bestDistance = int.MaxValue;
        const int reach = 5;
        for (var dz = -reach; dz <= reach; dz++)
        {
            for (var dy = -reach; dy <= reach; dy++)
            {
                for (var dx = -reach; dx <= reach; dx++)
                {
                    var x = cx + dx;
                    var y = cy + dy;
                    var z = cz + dz;
                    var distance = (dx * dx) + (dy * dy) + (dz * dz);
                    if (distance < bestDistance && Inside(grid, x, y, z) && grid.At(x, y, z) != 0 && Open(part, x, y, z))
                    {
                        (bestDistance, best) = (distance, grid.Index(x, y, z));
                    }
                }
            }
        }

        return best;
    }

    private static bool Inside(VoxelGrid grid, int x, int y, int z)
    {
        var (w, h, d) = grid.Dimensions;
        return x >= 0 && y >= 0 && z >= 0 && x < w && y < h && z < d;
    }

    /// <summary>外から見えるセル: 6 面のどれかの先が、この格子でも重なった格子でも空いている。</summary>
    private bool Open(VoxelPart part, int x, int y, int z)
    {
        var grid = part.Body.Grid;
        if (!_overlaps.TryGetValue(part, out var over))
        {
            return Exposed(grid, x, y, z);
        }

        var center = grid.CellCenter(x, y, z);
        var size = grid.CellSize;
        return Free(1, 0, 0) || Free(-1, 0, 0) || Free(0, 1, 0) || Free(0, -1, 0) || Free(0, 0, 1) || Free(0, 0, -1);

        bool Free(int dx, int dy, int dz)
        {
            if (Inside(grid, x + dx, y + dy, z + dz) && grid.At(x + dx, y + dy, z + dz) != 0)
            {
                return false;
            }

            var other = over.Other.Body.Grid;
            var p = (Vector3.Transform(center + (new Vector3(dx, dy, dz) * size), over.ToOther) + other.HalfExtents) / other.CellSize;
            var (ox, oy, oz) = ((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y), (int)MathF.Floor(p.Z));
            return !Inside(other, ox, oy, oz) || other.At(ox, oy, oz) == 0;
        }
    }

    /// <summary>6 面のどれかが空いている（格子の外を含む）セル。</summary>
    private static bool Exposed(VoxelGrid grid, int x, int y, int z) =>
        !Inside(grid, x - 1, y, z) || grid.At(x - 1, y, z) == 0
        || !Inside(grid, x + 1, y, z) || grid.At(x + 1, y, z) == 0
        || !Inside(grid, x, y - 1, z) || grid.At(x, y - 1, z) == 0
        || !Inside(grid, x, y + 1, z) || grid.At(x, y + 1, z) == 0
        || !Inside(grid, x, y, z - 1) || grid.At(x, y, z - 1) == 0
        || !Inside(grid, x, y, z + 1) || grid.At(x, y, z + 1) == 0;

    /// <summary>重力の向きの隣が空いている（滴が離れて落ちられる）。</summary>
    private static bool AirBelow(VoxelGrid grid, int x, int y, int z, Vector3 down)
    {
        var ax = Math.Abs(down.X);
        var ay = Math.Abs(down.Y);
        var az = Math.Abs(down.Z);
        var nx = x + (ax >= ay && ax >= az ? Math.Sign(down.X) : 0);
        var ny = y + (ay > ax && ay >= az ? Math.Sign(down.Y) : 0);
        var nz = z + (az > ax && az > ay ? Math.Sign(down.Z) : 0);
        return !Inside(grid, nx, ny, nz) || grid.At(nx, ny, nz) == 0;
    }

    private static (int, int, int)[] BuildNeighbours()
    {
        var list = new List<(int, int, int)>();
        for (var z = -1; z <= 1; z++)
        {
            for (var y = -1; y <= 1; y++)
            {
                for (var x = -1; x <= 1; x++)
                {
                    if ((x, y, z) != (0, 0, 0) && Math.Abs(x) + Math.Abs(y) + Math.Abs(z) <= 2)
                    {
                        list.Add((x, y, z)); // 面と辺の隣（角は含めない）
                    }
                }
            }
        }

        return [.. list];
    }

    private readonly record struct Reservoir(float Volume, int Version, int[] CutCells);

    /// <summary>同じ剛体に重なった格子と、こちらの局所の座標をその局所へ移す変換。</summary>
    private readonly record struct Overlap(VoxelPart Other, Matrix4x4 ToOther);

    /// <summary>血が集まって落ちる先（裾・指先・ひじの低い所）。</summary>
    internal sealed class Tip(VoxelPart part, float contact)
    {
        public readonly VoxelPart Part = part;
        public readonly float Contact = contact; // ぶら下がって支えきれる量 [m³]
        public Vector3 Local, At, Velocity;
        public float Pending, Hold = contact, Owed, Clock, Unfed, Copper;
        public bool Pouring, Fresh, Moved;
    }

    private readonly record struct WetCell(float Volume, float Fed, float Copper);

    private readonly record struct Move(int From, int To, float Volume);

    private readonly record struct Bound(VoxelPart Part, Vector3 Center, float Radius, Matrix4x4 ToGrid);
}
