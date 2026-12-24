using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Render.Voxels;
using MiniRing.Voxels;

namespace MiniRing.Weapons;

/// <summary>空いた手が持っている、込める物。</summary>
public enum CarriedAmmo : byte
{
    None,
    Magazine,
    Round,
}

/// <summary>
/// 銃 1 丁の仕掛けの状態（docs/FIREARMS.md）: 弾倉・筒の残り・薬室・動く部品の位置。物理の体と材料は <see cref="Weapon"/> のまま（殴る・斬られる・折れる）で、
/// ここは「撃てるか」と「次の弾がどこにあるか」だけを持つ。薬室から銃口までの銃身が、どこかの輪切りで半分より多く欠けたら撃てない。
/// </summary>
public sealed class Firearm
{
    private readonly FirearmPart[] _parts;
    private readonly int[][] _barrel;
    private readonly VoxelVolume?[] _volumes = new VoxelVolume?[3];
    private readonly VoxelVolume?[] _loaded;
    private readonly int[] _chamberOf;
    private VoxelGrid? _shells;
    private int _barrelVersion = -1;
    private bool _barrelIntact = true;

    internal Firearm(WeaponKind kind, VoxelGrid grid)
    {
        Spec = FirearmSpec.For(kind);
        Kind = kind;
        _parts = FirearmShapes.Of(kind).Parts(grid);
        _barrel = BarrelSlices(grid, Spec, _parts);
        (_chamberOf, RoundCenter) = Chambers(grid, Spec, _parts);
        _loaded = new VoxelVolume?[Spec.Capacity + 2];
        Rounds = Spec.Capacity - (Spec.Feed == FeedKind.Tube ? 0 : 1);
        Chambered = true;
        MagazineIn = true;
    }

    /// <summary>種類。</summary>
    public WeaponKind Kind { get; }

    /// <summary>種類の値。</summary>
    public FirearmSpec Spec { get; }

    /// <summary>弾倉・筒の残り（薬室の 1 発は別）。</summary>
    public int Rounds { get; internal set; }

    /// <summary>薬室に、まだ撃っていない弾がある。</summary>
    public bool Chambered { get; internal set; }

    /// <summary>薬室に、撃った後の薬莢が残っている（先台を引くと出る）。</summary>
    public bool Spent { get; internal set; }

    /// <summary>弾倉が差さっている（筒の銃はいつも true）。</summary>
    public bool MagazineIn { get; internal set; }

    /// <summary>動く部品の位置: 0 = 前（閉じている）、1 = 後ろいっぱい。</summary>
    public float Action { get; internal set; }

    /// <summary>後ろいっぱいまで引かれた（戻るときに次の弾を薬室へ入れる）。</summary>
    internal bool Opened { get; set; }

    /// <summary>撃ち尽くして、動く部品が後ろで止まっている。</summary>
    public bool LockedOpen { get; internal set; }

    /// <summary>撃った反動で動いている残りの時間 [s]。</summary>
    internal float Cycling { get; set; }

    /// <summary>前の歩に引き金が引かれていた（1 回引いて 1 発の銃は、戻すまで次を撃たない）。</summary>
    internal bool TriggerHeld { get; set; }

    /// <summary>撃った数（散らばりの乱数の番号）。</summary>
    public int Shots { get; internal set; }

    /// <summary>空いた手が持っている物。</summary>
    public CarriedAmmo Carried { get; internal set; }

    /// <summary>空いた手の中の数（ばらの弾は何発かまとめて握る）。</summary>
    public int InHand { get; internal set; }

    /// <summary>1 発入れた手が、まだ口の所にある（いったん離すまで、次は入らない）。</summary>
    internal bool AtPort { get; set; }

    /// <summary>手の中の物が無くなる。</summary>
    internal void Drop() => (Carried, InHand) = (CarriedAmmo.None, 0);

    /// <summary>前の歩に、開閉の指が押されていた（薬室へ直に込める銃は、押し直すたびに開く・閉じる）。</summary>
    internal bool ReleaseHeld { get; set; }

    /// <summary>撃った薬莢が、開きかけの薬室にまだ残っている（開き切ると落ちる）。</summary>
    internal bool CasesIn { get; set; }

    /// <summary>薬室へ直に込める銃の、1 発目の弾の中心（ローカル。手に持った弾を描く）。</summary>
    internal Vector3 RoundCenter { get; }

    /// <summary>空いた手が動く部品をつかんでいる。</summary>
    internal bool Pulling { get; set; }

    /// <summary>つかんだときの手の、銃に沿った位置 [m]。</summary>
    internal float PullFrom { get; set; }

    /// <summary>前の歩に空いた手の指が閉じていた。</summary>
    internal bool HandleHeld { get; set; }

    /// <summary>いま引き金を引けば弾が出る。</summary>
    public bool Ready => Chambered && !Spent && Action <= 0.02f && Cycling <= 0f;

    /// <summary>セルの部品。</summary>
    public FirearmPart PartOf(int cell) => _parts[cell];

    /// <summary>薬室から銃口までの銃身が、弾を通せるだけ残っているか。</summary>
    public bool BarrelIntact(VoxelGrid grid)
    {
        ArgumentNullException.ThrowIfNull(grid);
        if (grid.Version == _barrelVersion)
        {
            return _barrelIntact;
        }

        _barrelVersion = grid.Version;
        _barrelIntact = grid.CellCount == _parts.Length && _barrel.Length > 0;
        for (var s = 0; s < _barrel.Length && _barrelIntact; s++)
        {
            var left = 0;
            foreach (var cell in _barrel[s])
            {
                left += grid.MaterialAt(cell) != 0 ? 1 : 0;
            }

            _barrelIntact = 2 * left > _barrel[s].Length;
        }

        return _barrelIntact;
    }

    /// <summary>
    /// 反動で動く部品を進める。前半で後ろへ下がって薬莢を出し、後半で戻りながら次の弾を薬室へ入れる。弾が無ければ、弾倉の銃は後ろで止まる。
    /// 薬莢が出た歩に true。
    /// </summary>
    internal bool Cycle(float dt)
    {
        if (Cycling <= 0f)
        {
            return false;
        }

        var half = 0.5f * Spec.CycleSeconds;
        var before = Cycling;
        Cycling = MathF.Max(0f, Cycling - dt);
        if (Spec.Feed == FeedKind.Chambers)
        {
            // 薬莢は薬室に残り、次の弾へ替わるだけ（開くまで落ちない）。
            if (Cycling <= 0f)
            {
                Spent = false;
                Feed();
            }

            return false;
        }

        Action = Cycling > half ? (Spec.CycleSeconds - Cycling) / half : Cycling / half;
        var ejected = before > half && Cycling <= half;
        if (ejected)
        {
            Spent = false;
            LockedOpen = Rounds <= 0 && Spec.HoldsOpen;
        }

        if (LockedOpen)
        {
            Cycling = 0f;
            Action = 1f;
            Opened = true;
        }
        else if (Cycling <= 0f)
        {
            Action = 0f;
            Feed();
        }

        return ejected;
    }

    /// <summary>
    /// 薬室へ直に込める銃: 込め物が入っていれば閉じ、抜いてあれば開くまで、開く部品を動かす。開き切った歩に true（撃った薬莢が落ちる）。
    /// </summary>
    internal bool Swing(float step)
    {
        var before = Action;
        Action = MagazineIn ? MathF.Max(0f, Action - step) : MathF.Min(1f, Action + step);
        if (MagazineIn && Action <= 0f && !Spent && Cycling <= 0f)
        {
            Feed();
        }

        var opened = before < 1f && Action >= 1f;
        CasesIn &= !opened;
        return opened;
    }

    /// <summary>次の弾を薬室へ。</summary>
    internal bool Feed()
    {
        Opened = false;
        if (Chambered || Spent || Rounds <= 0 || !MagazineIn)
        {
            return false;
        }

        Rounds--;
        Chambered = true;
        return true;
    }

    /// <summary>薬室から銃口までの銃身のセルを、前後の輪切りごとに集める（銃口の芯のまわり、動かない部品の鋼）。</summary>
    private static int[][] BarrelSlices(VoxelGrid grid, FirearmSpec spec, FirearmPart[] parts)
    {
        const float around = 0.0125f;
        var muzzle = spec.Muzzle;
        var (nx, ny, nz) = grid.Dimensions;
        var slices = new List<int[]>();
        for (var y = 0; y < ny; y++)
        {
            var cells = new List<int>();
            for (var z = 0; z < nz; z++)
            {
                for (var x = 0; x < nx; x++)
                {
                    var c = grid.CellCenter(x, y, z);
                    var index = grid.Index(x, y, z);
                    if (c.Y >= muzzle.Y && c.Y <= muzzle.Y + spec.BarrelLength && Vector2.Distance(new(c.X, c.Z), new(muzzle.X, muzzle.Z)) <= around
                        && (parts[index] == FirearmPart.Frame || (spec.Feed == FeedKind.Chambers && parts[index] == FirearmPart.Action)) && grid.MaterialAt(index) == BoxerAnatomy.GunSteel)
                    {
                        cells.Add(index);
                    }
                }
            }

            if (cells.Count >= 4)
            {
                slices.Add([.. cells]);
            }
        }

        return [.. slices];
    }

    /// <summary>
    /// 銃を描く指示を足す: 動かない部分・動く部品・弾倉を、同じ格子の写し 3 枚（それぞれ他の部品を隠す）で描く。動く部品は後ろへずらし、弾倉は抜けていれば描かないか、
    /// 持っている手の所（<paramref name="magazineAt"/>）に描く。傷は同じ格子から写るので、どれも同じに残る。
    /// </summary>
    internal void AddDraws(List<VoxelVolumeDraw> draws, VoxelGrid grid, Matrix4x4 gridToWorld, Matrix4x4? magazineAt)
    {
        draws.Add(new VoxelVolumeDraw(Volume(grid, FirearmPart.Frame), VoxelVolume.CellToWorld(grid, gridToWorld)));
        var back = MovedPart();
        draws.Add(new VoxelVolumeDraw(Volume(grid, FirearmPart.Action), VoxelVolume.CellToWorld(grid, back * gridToWorld)));
        if (Spec.Feed == FeedKind.Tube)
        {
            if (magazineAt is { } shells && InHand > 0)
            {
                draws.Add(LooseShells(InHand, shells));
            }

            return;
        }

        if (Spec.Feed == FeedKind.Chambers)
        {
            // 薬室の弾は、開く部品と一緒に動く。込めた数だけ見える。
            var shown = MagazineIn || CasesIn ? Spec.Capacity : Rounds;
            if (shown > 0)
            {
                draws.Add(new VoxelVolumeDraw(Loaded(grid, shown), VoxelVolume.CellToWorld(grid, back * gridToWorld)));
            }

            if (magazineAt is { } round)
            {
                draws.Add(new VoxelVolumeDraw(Loaded(grid, Math.Max(1, InHand)), VoxelVolume.CellToWorld(grid, round)));
            }
        }
        else if (MagazineIn)
        {
            draws.Add(new VoxelVolumeDraw(Volume(grid, FirearmPart.Magazine), VoxelVolume.CellToWorld(grid, gridToWorld)));
        }
        else if (magazineAt is { } held)
        {
            draws.Add(new VoxelVolumeDraw(Volume(grid, FirearmPart.Magazine), VoxelVolume.CellToWorld(grid, held)));
        }
    }

    /// <summary>手に握った散弾 <paramref name="count"/> 発（筒へ込める銃。銃の格子には弾の形が無いので、別の小さな格子で描く）。</summary>
    private VoxelVolumeDraw LooseShells(int count, Matrix4x4 at)
    {
        _shells ??= FirearmShapes.LooseShells.Build();
        var (w, h, d) = (_shells.Dimensions.X, _shells.Dimensions.Y, _shells.Dimensions.Z);
        var volume = _loaded[count] ??= new VoxelVolume(w, h, d);
        volume.Sync(_shells, 1, (_, color, x, y, z) => z * FirearmSpec.Handful / d < count ? color : VoxelVolume.Hidden);
        return new VoxelVolumeDraw(volume, VoxelVolume.CellToWorld(_shells, Matrix4x4.CreateTranslation(RoundCenter) * at));
    }

    /// <summary>動く部品の、作ったときの位置からの動き（ローカル）: 後ろへ滑るか、軸のまわりに開く。回転弾倉は、撃った後に 1 発分回る。</summary>
    private Matrix4x4 MovedPart()
    {
        if (Spec.Hinge is not { } hinge)
        {
            return Matrix4x4.CreateTranslation(0f, Action * Spec.Travel, 0f);
        }

        var open = FirearmSpec.Swung(hinge, Action);
        if (Spec.Cylinder is not { } core || Cycling <= 0f)
        {
            return open;
        }

        var turn = 2f * MathF.PI / Spec.Capacity * (1f - (Cycling / Spec.CycleSeconds));
        return Matrix4x4.CreateTranslation(-core) * Matrix4x4.CreateRotationY(turn) * Matrix4x4.CreateTranslation(core) * open;
    }

    /// <summary>初めの <paramref name="count"/> 個の薬室の弾だけの写し。</summary>
    private VoxelVolume Loaded(VoxelGrid grid, int count)
    {
        var (w, h) = (grid.Dimensions.X, grid.Dimensions.Y);
        var volume = _loaded[count] ??= new VoxelVolume(grid.Dimensions.X, grid.Dimensions.Y, grid.Dimensions.Z);
        volume.Sync(grid, 1, (_, color, x, y, z) => _chamberOf[x + (w * (y + (h * z)))] is var k and >= 0 && k < count ? color : VoxelVolume.Hidden);
        return volume;
    }

    /// <summary>弾のセルが何番目の薬室か（弾でなければ −1）と、初めの弾の中心。回転弾倉は芯のまわりの角度で、重なった銃身は下から数える。</summary>
    private static (int[] Of, Vector3 First) Chambers(VoxelGrid grid, FirearmSpec spec, FirearmPart[] parts)
    {
        var of = new int[parts.Length];
        Array.Fill(of, -1);
        if (spec.Feed != FeedKind.Chambers)
        {
            return (of, spec.LoadPort);
        }

        var (sum, count) = (Vector3.Zero, 0);
        for (var i = 0; i < parts.Length; i++)
        {
            if (parts[i] != FirearmPart.Magazine || grid.MaterialAt(i) == 0)
            {
                continue;
            }

            var (x, y, z) = grid.Coordinates(i);
            var c = grid.CellCenter(x, y, z);
            of[i] = spec.Cylinder is { } core
                ? (int)MathF.Round((MathF.Atan2(c.Z - core.Z, c.X - core.X) / (2f * MathF.PI) * spec.Capacity) + spec.Capacity) % spec.Capacity
                : c.X < spec.Muzzle.X + (0.5f * spec.BarrelStep.X) ? 0 : 1;
            if (of[i] == 0)
            {
                (sum, count) = (sum + c, count + 1);
            }
        }

        return (of, count > 0 ? sum / count : spec.LoadPort);
    }

    private VoxelVolume Volume(VoxelGrid grid, FirearmPart part)
    {
        var (w, h) = (grid.Dimensions.X, grid.Dimensions.Y);
        var volume = _volumes[(int)part] ??= new VoxelVolume(grid.Dimensions.X, grid.Dimensions.Y, grid.Dimensions.Z);
        volume.Sync(grid, 1, (_, color, x, y, z) => _parts[x + (w * (y + (h * z)))] == part ? color : VoxelVolume.Hidden);
        return volume;
    }

    /// <summary>弾倉のセルの一覧（落とした弾倉の塊を作る: 弾倉の中心からのずれと材質）。</summary>
    internal (Vector3 Center, List<(Vector3 Offset, byte Material)> Cells) MagazineCells(VoxelGrid grid)
    {
        var cells = new List<(Vector3 Offset, byte Material)>();
        var sum = Vector3.Zero;
        for (var i = 0; i < _parts.Length && i < grid.CellCount; i++)
        {
            if (_parts[i] == FirearmPart.Magazine && grid.MaterialAt(i) != 0)
            {
                var (x, y, z) = grid.Coordinates(i);
                var c = grid.CellCenter(x, y, z);
                cells.Add((c, grid.MaterialAt(i)));
                sum += c;
            }
        }

        var center = cells.Count > 0 ? sum / cells.Count : Vector3.Zero;
        for (var i = 0; i < cells.Count; i++)
        {
            cells[i] = (cells[i].Offset - center, cells[i].Material);
        }

        return (center, cells);
    }
}
