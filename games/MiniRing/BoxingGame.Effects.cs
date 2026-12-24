using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels;
using Aigis.Render.Voxels;
using MiniRing.Audio;
using MiniRing.Voxels;

namespace MiniRing;

/// <summary>砕け散る欠片・血・火花・閃光の見た目の効果（viewer。決定的な物理の外の乱数 _fx を使う。BoxingGame.cs から移しただけで挙動は変えない）。</summary>
public sealed partial class BoxingGame
{
    /// <summary>欠片の色を引く材質の表（人の表に、異星人の牙を足した上位の集合。持ち主の分からない欠片に使う）。</summary>
    private static VoxelPalette DebrisPalette => AlienAnatomy.DebrisPalette;

    /// <summary>欠片が出た体の材質の色と血の色（多足の体は自分の殻・肉・血の色。人・物は今までの表）。</summary>
    private (VoxelPalette Palette, float Copper) DebrisLook(VoxelBody? from) =>
        from is not null && from.Grid.Palette.Count > BoxerAnatomy.Palette.Count
            && Fighters.FirstOrDefault(f => f.Build.Form is not null && f.Voxels is { } v && (v.PartOf(from.BodyId) is not null || v.Fragments.Any(p => p.Body == from))) is { } owner
            ? (from.Grid.Palette, owner.Build.Shape.CopperBlood)
            : (DebrisPalette, 0f);

    /// <summary>
    /// 削れたボクセルを砕け散らせる。散り方で「どの向きに・どれだけ強く」当たったかが読めるように、どの破片も
    /// 欠片の飛ぶ向き（<see cref="VoxelBody.Impact"/> の噴き出し）に沿わせ、その速さに比べた小さな揺らぎだけを足す。
    /// 1 個ごとに、その材質の色の欠片と細かい破片 2 つ。骨からは白い粉と光る火花、肉と臓器からは血しぶき、臓器からはさらに
    /// 光る赤い飛沫。当たった所には打った側の色の閃光（<see cref="ImpactFlash"/>）。
    /// </summary>
    private void SpawnDebris(List<VoxelChip> chips, Vector3 point, Vector3 direction, float strength, Fighter? attacker, Vector3 recoil, VoxelBody? from = null)
    {
        ImpactFlash(point, direction, strength, attacker);
        if (chips.Count == 0)
        {
            return;
        }

        var (palette, copper) = DebrisLook(from);
        foreach (var chip in chips)
        {
            var material = palette[chip.Material];
            var color = chip.WasSurface ? material.SurfaceColor : material.Color;
            var along = chip.Velocity;
            var pace = along.Length();
            // 欠片の向きに沿って、速さを掛け、その速さに比べた揺らぎ（spread）を足す。のけぞる体の動きにも乗る。
            Vector3 Fly(float speedScale, float wobble) => (along * speedScale) + (new Vector3(Jitter(), Jitter(), Jitter()) * (wobble * pace * speedScale)) + recoil;
            Vector3 Spin(float s) => new Vector3(Jitter(), Jitter(), Jitter()) * s;
            if (material.Tissue == VoxelTissue.Organ)
            {
                // 臓器: 紫に光る火花（光の尾を引く）。血しぶきも飛ぶ。
                _debris.Spawn(chip.Position, Fly(1.5f, 0.12f), chip.Orientation, chip.Size * 0.6f, Spin(23.83f), OrganSpark, life: 1.007f, glow: true, tag: chip.Material, heat: ChipHeat, trail: 1f, ownColor: true);
                for (var k = 0; k < 3; k++)
                {
                    _debris.Spawn(chip.Position, Fly(2f, 0.3f), chip.Orientation, chip.Size * 0.3f, Spin(29.79f), OrganSpark, life: 0.7553f, glow: true, tag: VoxelBreakSound.SparkTag, heat: ChipHeat * 0.7f, trail: 1f, ownColor: true);
                }

                Blood(chip, Fly, Spin, copper);
                continue;
            }

            // 欠片はそのままの色で、その色の光の尾を引く。尾の長さは材質で: 骨は長く（火花ほど）、皮膚・肉・金属・木は短く（その半分）。
            var trail = material.Tissue == VoxelTissue.Bone ? BoneTrail : ChipTrail;
            _debris.Spawn(chip.Position, Fly(1.5f, 0.12f), chip.Orientation, chip.Size * 0.9f, Spin(23.83f), color, tag: chip.Material, heat: ChipHeat, trail: trail, ownColor: true);
            for (var k = 0; k < 2; k++)
            {
                _debris.Spawn(chip.Position, Fly(1.8f, 0.25f), chip.Orientation, chip.Size * 0.45f, Spin(41.71f), color, life: 2.685f, tag: chip.Material, heat: ChipHeat * 0.7f, trail: trail, ownColor: true);
            }

            switch (material.Tissue)
            {
                case VoxelTissue.Bone:
                    for (var k = 0; k < 3; k++)
                    {
                        _debris.Spawn(chip.Position, Fly(1.6f, 0.35f), chip.Orientation, chip.Size * 0.25f, Spin(53.62f), BoneDust, life: 2.014f, tag: VoxelBreakSound.DustTag);
                    }

                    break;
                case VoxelTissue.Solid when !BoxerAnatomy.IsMetal(chip.Material):
                    // 木が潰れると木くず。
                    _debris.Spawn(chip.Position, Fly(1.4f, 0.4f), chip.Orientation, chip.Size * 0.4f, Spin(47.67f), material.Color, life: 2.35f, tag: VoxelBreakSound.DustTag);
                    break;
                case VoxelTissue.Flesh:
                    Blood(chip, Fly, Spin, copper);
                    break;
            }
        }
    }

    /// <summary>
    /// 肉の欠片から血しぶき: 見えるのは血の滴（<see cref="BloodSpill.Splash"/>: 大きさも速さもばらつく液体）。
    /// 落ちたときの血の音（<see cref="VoxelBreakSound.BloodTag"/> の破片）のために、描かない粒を 1 つだけ残す（単一ボクセルの赤い粒は床に同じ大きさの点を散らすので描かない）。
    /// </summary>
    private void Blood(VoxelChip chip, Func<float, float, Vector3> fly, Func<float, Vector3> spin, float copper)
    {
        var velocity = fly(2.1f, 0.3f);
        _debris.Spawn(chip.Position, velocity, chip.Orientation, chip.Size * 0.15f, spin(35.75f), BloodColor, life: 3.692f, tag: VoxelBreakSound.BloodTag, trail: 0f, hidden: true);
        _blood.Splash(chip.Position, velocity, chip.Size.X * chip.Size.Y * chip.Size.Z * BloodPerFleshVolume, copper);
    }

    /// <summary>肉の体積のうち、血として飛ぶ割合（肉の血の含み。残りは肉片）。</summary>
    private const float BloodPerFleshVolume = 0.12f;

    /// <summary>
    /// 金属と金属がぶつかった所の火花: 白く光って黄・赤へ冷める小さな粒が、光の尾を引いて飛ぶ。数と速さは、ぶつかった所の
    /// 近づく速さ <paramref name="speed"/> [m/s] とともに増える（擦れ合う刃が削る熱の量の見え方）。
    /// </summary>
    internal void MetalSparks(Vector3 point, Vector3 normal, Vector3 along, float speed)
    {
        var count = Math.Clamp((int)(speed * SparksPerSpeed), 0, MaxSparks);
        for (var k = 0; k < count; k++)
        {
            var scatter = new Vector3(Jitter(), Jitter(), Jitter());
            var dir = Vector3.Normalize((normal * (0.4f + (0.6f * MathF.Abs(Jitter())))) + (along * 0.6f) + (scatter * 0.7f) + new Vector3(1e-4f));
            var v = dir * (speed * (0.6f + (0.5f * MathF.Abs(Jitter()))));
            _debris.Spawn(point, v, Quaternion.Identity, new Vector3(0.00338f), Vector3.Zero, Spark, life: 0.5035f + (0.2518f * MathF.Abs(Jitter())), glow: true,
                tag: VoxelBreakSound.SparkTag, heat: 0.5035f, trail: BoneTrail);
        }
    }

    /// <summary>
    /// 塊のまま剥がれたボクセルを飛ばす: 1 つの塊として回りながら飛び、はがれた断面だけが一瞬光る（外側だった面は光らない）。
    /// 肉の混じった塊からは、断面から血が少し飛ぶ。
    /// </summary>
    private void SpawnChunks(List<VoxelChunk> chunks, Vector3 recoil, VoxelBody? from = null, float heat = ChunkHeat)
    {
        var (palette, _) = DebrisLook(from);
        foreach (var chunk in chunks)
        {
            var cells = new DebrisCell[chunk.Cells.Count];
            var flesh = 0;
            for (var i = 0; i < cells.Length; i++)
            {
                var c = chunk.Cells[i];
                var material = palette[c.Material];
                cells[i] = new DebrisCell(c.Offset, c.WasSurface ? material.SurfaceColor : material.Color, c.TornFaces);
                flesh += material.Tissue is VoxelTissue.Flesh or VoxelTissue.Organ ? 1 : 0;
            }

            var velocity = (chunk.Velocity * ChunkFling) + recoil;
            var spin = chunk.AngularVelocity + (new Vector3(Jitter(), Jitter(), Jitter()) * ChunkSpin);
            _debris.SpawnChunk(chunk.Position, velocity, chunk.Orientation, chunk.CellSize, cells, spin, tag: chunk.Cells[0].Material, heat: heat);
            for (var k = 0; k < Math.Min(4, flesh / 2); k++)
            {
                var drop = (velocity * 1.2f) + (new Vector3(Jitter(), Jitter(), Jitter()) * (0.3f * velocity.Length()));
                _debris.Spawn(chunk.Position, drop, chunk.Orientation, chunk.CellSize * 0.35f, new Vector3(Jitter(), Jitter(), Jitter()) * 35.75f, BloodColor, life: 3.692f, tag: VoxelBreakSound.BloodTag, trail: 0f, hidden: true);
            }
        }
    }

    /// <summary>塊のはがれた断面が光っている時間 [s]（欠片と同じく白 → 黄 → 赤 → 元の色）。</summary>
    private const float ChunkHeat = 0.8392f;

    /// <summary>塊の飛ぶ速さの倍率（欠片の 1.5 倍より遅い: 重い）。</summary>
    private const float ChunkFling = 1.3f;

    /// <summary>塊の回る速さ [rad/s]（欠片より、ゆっくり大きく回る）。</summary>
    private const float ChunkSpin = 8.341f;

    /// <summary>当たった瞬間の光（<see cref="ImpactEffects"/>: 球とカプセルで、飛び散るボクセルと紛れない）。打った側のグローブの色。</summary>
    private void ImpactFlash(Vector3 point, Vector3 direction, float strength, Fighter? attacker)
    {
        var color = attacker is null ? Spark : attacker == Player ? PlayerSpark : CpuSpark;
        _impacts.Spawn(point, direction, strength, color, Jitter);
    }

    /// <summary>砕けた欠片が光っている時間 [s]: 白 → 黄 → 赤 → 元の色と、空中で冷めていく（<see cref="VoxelDebris.HeatColor"/>）。</summary>
    private const float ChipHeat = 0.8392f;

    private static readonly Vector4 BloodColor = new(0.55f, 0.02f, 0.03f, 1f);
    private static readonly Vector4 BoneDust = new(1f, 0.98f, 0.9f, 1f);
    private static readonly Vector4 Spark = new(1f, 0.85f, 0.45f, 1f);
    private static readonly Vector4 OrganSpark = new(0.75f, 0.2f, 1.6f, 1f); // 紫（1 を超える分は光ってにじむ）

    /// <summary>欠片の光の尾の長さ（<see cref="VoxelDebris.TrailSeconds"/> ぶんの何倍か）: 皮膚・肉・金属・木は短く、骨と火花は長く。</summary>
    private const float ChipTrail = 0.5f;
    private const float BoneTrail = 1f;

    /// <summary>金属同士の火花: 近づく速さ 1 m/s あたりの粒の数と、1 度に出す数の上限。</summary>
    private const float SparksPerSpeed = 3.575f;
    private const int MaxSparks = 40;
    private static readonly Vector4 PlayerSpark = new(1f, 0.08f, 0.04f, 1f);
    private static readonly Vector4 CpuSpark = new(0.1f, 0.35f, 1f, 1f);
    private static readonly Vector4 FatalFlash = new(1f, 0.15f, 0.1f, 1f);

    private float Jitter() => (2f * _fx.NextSingle()) - 1f;
}
