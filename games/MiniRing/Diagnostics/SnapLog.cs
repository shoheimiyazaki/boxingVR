using System.Globalization;
using System.Text;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Diagnostics;

/// <summary>武器を曲げた 1 回の打撃: 折れたか（<see cref="Ratio"/> &gt; 1）、いちばん応力の高い断面がどこか（<see cref="Region"/>）、力とその断面の残り。</summary>
/// <param name="Time">試合の時刻 [s]。</param>
/// <param name="Holder">握っている側（red・blue・other）。</param>
/// <param name="Kind">武器。</param>
/// <param name="ContactForce">接触の力 [N]。</param>
/// <param name="BeamForce">梁が受けた力 [N]（しなりの上限 √(2E / (両側のたわみやすさの和)) の後）。</param>
/// <param name="Energy">打撃のエネルギー [J]。</param>
/// <param name="Ratio">いちばん厳しい断面の、応力 / 引張の強さ（1 を超えると折れる）。</param>
/// <param name="Region">断面の所: blade（刃）・guard（鍔と、握りの木が始まる所）・grip（木のある断面）・pommel（柄頭）。</param>
/// <param name="SectionX">断面の位置（武器の座標、切っ先へ正）[m]。</param>
/// <param name="PointX">打たれた点の位置 [m]。</param>
/// <param name="Flatwise">押す向きのうち、刃の平たい面の向き（Z）の割合 0..1（0 = 刃の縁の向き）。</param>
/// <param name="CellsLeft">断面に残るセルの割合（作ったときに対して。1 未満 = 刃こぼれ）。</param>
/// <param name="PieceMass">折れて落ちる側の質量 [kg]（折れなければ 0）。</param>
public sealed record SnapLogEvent(float Time, string Holder, WeaponKind Kind, float ContactForce, float BeamForce, float Energy, float Ratio, string Region,
    float SectionX, float PointX, float Flatwise, float CellsLeft, float PieceMass)
{
    /// <summary>折れたか。</summary>
    public bool Snapped => Ratio > 1f;
}

/// <summary>
/// 武器の折れの年表（2026-12-24、「剣が折れやすい」の調べ）: 握られている武器が打撃で曲がるたびに、折れなかった分も含めて残す（<see cref="VoxelContact.SnapObserved"/>）。
/// 読むだけで、試合は変えない。観測口はプロセスに 1 つなので、1 度に 1 試合だけ見る（<see cref="Dispose"/> で外す）。
/// </summary>
public sealed class SnapLog : IDisposable
{
    /// <summary>この比より小さい打撃は残さない（握って触れているだけの接触で行が埋まる）。</summary>
    private const float KeepRatio = 0.1f;

    private readonly BoxingGame _game;
    private readonly Lock _gate = new();
    private readonly List<SnapLogEvent> _events = [];
    private readonly Dictionary<WeaponKind, int[]> _built = [];
    private float _time;

    public SnapLog(BoxingGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        _game = game;
        VoxelContact.SnapObserved = Observe;
    }

    /// <summary>残した打撃（起きた順）。</summary>
    public IReadOnlyList<SnapLogEvent> Events => _events;

    /// <summary>次の歩の打撃に付ける時刻 [s]。</summary>
    public void Advance(float time) => _time = time;

    public void Dispose() => VoxelContact.SnapObserved = null;

    private void Observe(VoxelContact.SnapSample sample)
    {
        if (sample.Worst is not { } worst || worst.Axis != 0 || worst.Ratio < KeepRatio || !ReferenceEquals(sample.Body.World, _game.World))
        {
            return;
        }

        lock (_gate)
        {
            var weapon = _game.Weapons.FirstOrDefault(w => ReferenceEquals(w.Body, sample.Body));
            if (weapon is null || Weapon.IsWorn(weapon.Kind) || _game.HolderOf(weapon) is not { } holder)
            {
                return; // 落ちた武器・折れた先・はめる物は数えない
            }

            var grid = sample.Body.Grid;
            var across = sample.LocalDirection;
            var lateral = MathF.Sqrt((across.Y * across.Y) + (across.Z * across.Z));
            _events.Add(new SnapLogEvent(_time, holder == _game.Player ? "red" : holder == _game.Cpu ? "blue" : "other", weapon.Kind,
                sample.ContactForce, sample.BeamForce, sample.Energy, worst.Ratio, RegionOf(grid, worst.Slice),
                -grid.HalfExtents.X + ((worst.Slice + 0.5f) * grid.CellSize.X), sample.LocalPoint.X, lateral > 1e-6f ? MathF.Abs(across.Z) / lateral : 0f,
                CellsLeft(weapon.Kind, grid, worst.Slice), worst.Ratio > 1f ? MassOf(grid, sample.Body.LeavingSide(worst.Axis, worst.Slice, worst.TakeHigh)) : 0f));
        }
    }

    private static string RegionOf(VoxelGrid grid, int slice)
    {
        var (first, last) = (int.MaxValue, -1);
        for (var x = 0; x < grid.Dimensions.X; x++)
        {
            if (Slice(grid, x).Any(m => m == BoxerAnatomy.Wood))
            {
                (first, last) = (Math.Min(first, x), x);
            }
        }

        const int GuardSlices = 4; // 鍔は 2〜4 断面の厚み
        return last < 0 ? "blade" : slice < first ? "pommel" : slice <= last - 1 ? "grip" : slice <= last + GuardSlices ? "guard" : "blade";
    }

    private float CellsLeft(WeaponKind kind, VoxelGrid grid, int slice)
    {
        if (!_built.TryGetValue(kind, out var counts))
        {
            var fresh = Weapon.Build(kind);
            _built[kind] = counts = [.. Enumerable.Range(0, fresh.Dimensions.X).Select(x => Slice(fresh, x).Count(m => m != 0))];
        }

        return slice < counts.Length && counts[slice] > 0 ? Slice(grid, slice).Count(m => m != 0) / (float)counts[slice] : float.NaN;
    }

    /// <summary>折れて飛ぶ側（<see cref="VoxelBody.LeavingSide"/>）の質量 [kg]。</summary>
    private static float MassOf(VoxelGrid grid, (int Slice, bool TakeHigh) at)
    {
        var (from, to) = at.TakeHigh ? (at.Slice + 1, grid.Dimensions.X) : (0, at.Slice);
        return Enumerable.Range(from, Math.Max(0, to - from)).Sum(x => Slice(grid, x).Sum(m => m == 0 ? 0f : grid.Palette[m].MechanicsOrDefault.Density * grid.CellVolume));
    }

    private static IEnumerable<byte> Slice(VoxelGrid grid, int x)
    {
        for (var z = 0; z < grid.Dimensions.Z; z++)
        {
            for (var y = 0; y < grid.Dimensions.Y; y++)
            {
                yield return grid.MaterialAt(grid.Index(x, y, z));
            }
        }
    }

    /// <summary>表（タブ区切り、見出し付き）。</summary>
    public string Tsv()
    {
        var text = new StringBuilder("time\tholder\tkind\tcontact_n\tbeam_n\tenergy_j\tratio\tregion\tsection_x\tpoint_x\tflatwise\tcells_left\tpiece_kg\tsnapped\n");
        foreach (var e in _events)
        {
            text.Append(string.Create(CultureInfo.InvariantCulture,
                $"{e.Time:0.000}\t{e.Holder}\t{e.Kind}\t{e.ContactForce:0}\t{e.BeamForce:0}\t{e.Energy:0.00}\t{e.Ratio:0.000}\t{e.Region}\t{e.SectionX:0.000}\t{e.PointX:0.000}\t{e.Flatwise:0.00}\t{e.CellsLeft:0.00}\t{e.PieceMass:0.000}\t{(e.Snapped ? 1 : 0)}\n"));
        }

        return text.ToString();
    }
}
