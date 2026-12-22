using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels;
using MiniRing.Materials;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>会場の備え付け（鉄球・壁・床の板・崩れる物・その破片）に起きた、音の出る出来事の種類。</summary>
public enum StructureSoundKind
{
    /// <summary>ぶつかって運動エネルギーを失った（床に落ちた・壁を打った・倒れた）。</summary>
    Impact,

    /// <summary>セルが砕けた・目地が切れた（<see cref="StructureSound.Mass"/> は砕けた材料の質量）。</summary>
    Crumble,

    /// <summary>前触れが始まった: これから <see cref="StructureSound.Seconds"/> 秒かけて支えが壊れていく（<see cref="StructureSound.Energy"/> はその間に支えがされる仕事）。</summary>
    Strain,

    /// <summary>支えが切れて離れた（<see cref="StructureSound.Energy"/> は切れるまでに支えがされた仕事）。</summary>
    Release,
}

/// <summary>
/// 備え付けの音のもとになる量（音だけ: 試合は読まない。docs/STAGE_LOOK.md「壊れる・落ちる音」）。質量 <paramref name="Mass"/> [kg]、いちばん長い辺 <paramref name="Length"/> と
/// 薄い辺 <paramref name="Thickness"/> [m]（曲げの鳴りの高さ）、エネルギー <paramref name="Energy"/> [J]、材質 <paramref name="Material"/>（<see cref="BoxerAnatomy"/> の番号）、
/// 続く長さ <paramref name="Seconds"/> [s]（前触れだけ）。<paramref name="Body"/> は剛体の番号（同じ物の続きの出来事をまとめる鍵。砕けた出来事は −1）。
/// </summary>
public readonly record struct StructureSound(StructureSoundKind Kind, int Body, Vector3 Point, byte Material, float Mass, float Length, float Thickness, float Energy, float Seconds = 0f);

public sealed partial class BoxingGame
{
    /// <summary>備え付けの材質（<see cref="SiteShapes"/> が作る物）。砕けた粒を体の音から分けるのにも使う（<see cref="Audio.SiteSound.IsStructure"/>）。</summary>
    private static readonly byte[] SiteMaterials = [BoxerAnatomy.Concrete, BoxerAnatomy.Brick, BoxerAnatomy.Mortar, BoxerAnatomy.Iron, BoxerAnatomy.Wood];

    /// <summary>1 歩に失ったエネルギーがこれ [J] より小さい衝突は渡さない（載っている瓦礫の震え。音にすると大きい側の 1/20 以下で、ほかの音に隠れる）。</summary>
    private const float SiteSoundMinimum = 3f;

    /// <summary>
    /// 衝突と見る力の下限（重さの何倍か。越えた分の割合だけ数える）: 支えと滑りの摩擦だけなら √(1 + 0.6²) ≈ 1.2 倍、55° に振れる鉄球の吊り具で 3 − 2 cos 55° ≈ 1.9 倍。
    /// 載ったまま滑る・揺れが収まる間のゆっくりした損失を、ドスンの連なりにしない。
    /// </summary>
    private const float KnockWeights = 2f;

    private readonly List<StructureSound> _structureSounds = [];

    /// <summary>備え付けの剛体ごとの、前の細かい歩の終わりの速さと、この <see cref="Step"/> で失ったエネルギー。</summary>
    private readonly Dictionary<int, (Vector3 Velocity, float Lost)> _siteHeard = [];

    /// <summary>足元の留めが切れたのを、もう音にした壁・床の板（<see cref="_walls"/> の番号）。</summary>
    private readonly HashSet<int> _siteLoose = [];

    /// <summary>直近の <see cref="Step"/> で会場の備え付けに起きた、音の出る出来事（<see cref="Audio.SiteAudio"/> が選んで鳴らす。試合には響かない）。</summary>
    public IReadOnlyList<StructureSound> StructureSounds => _structureSounds;

    private void ResetStructureSounds()
    {
        _structureSounds.Clear();
        _siteHeard.Clear();
        _siteLoose.Clear();
    }

    /// <summary>
    /// 細かい歩の終わり: 備え付けの剛体が重力の外で失った運動エネルギー（重心の並進。力積 m Δv × 前後の速さの平均）を足す。床・壁・体・ほかの瓦礫のどれに当たっても同じ式。
    /// 吊り具は速さと直角に引くので、振れているだけの鉄球は失わない。回りのエネルギーは数えない（倒れる壁で全体の 1/4 ほど小さく出る）。
    /// </summary>
    private void ListenToSite(float dt)
    {
        if (_walls.Count + _loads.Count + _swings.Count == 0)
        {
            return;
        }

        foreach (var weapon in _weapons)
        {
            if (!Weapon.IsFixture(weapon.Kind) || weapon.Body.Grid.FilledCount == 0)
            {
                continue;
            }

            var id = weapon.Body.BodyId;
            var velocity = _world.GetState(id).LinearVelocity;
            if (!_siteHeard.TryGetValue(id, out var before))
            {
                _siteHeard[id] = (velocity, 0f); // 今現れた（置いた・割れて分かれた）物は、次の歩から
                continue;
            }

            // 前後の速さの平均は実際の速さで取る（重力を足した速さで取ると、支えられて止まっている 1.5 t の壁が毎歩落ちて止められたことになり、鳴り続ける）。
            var push = velocity - before.Velocity - (_world.Gravity * dt);
            var knock = MathF.Max(0f, 1f - (KnockWeights * _world.Gravity.Length() * dt / MathF.Max(push.Length(), 1e-6f)));
            var lost = -0.5f * knock * _world.GetMass(id) * Vector3.Dot(push, velocity + before.Velocity);
            _siteHeard[id] = (velocity, before.Lost + MathF.Max(0f, lost));
        }
    }

    /// <summary><see cref="Step"/> の終わり: 貯めた衝突と、支えの滑り・支えの切れを出来事にする。</summary>
    private void ReportStructureSounds(float dt)
    {
        if (_siteHeard.Count == 0)
        {
            return;
        }

        foreach (var weapon in _weapons)
        {
            var id = weapon.Body.BodyId;
            if (!_siteHeard.TryGetValue(id, out var heard) || heard.Lost == 0f)
            {
                continue;
            }

            _siteHeard[id] = (heard.Velocity, 0f);
            if (heard.Lost >= SiteSoundMinimum && weapon.Body.Grid.FilledCount > 0)
            {
                _structureSounds.Add(SoundOf(StructureSoundKind.Impact, weapon, heard.Lost));
            }
        }

        for (var i = 0; i < _walls.Count; i++)
        {
            if (_world.HasConstraint(_wallWelds[i]) || !_siteLoose.Add(i))
            {
                continue;
            }

            // 目地が切れた: 支えに載っている面の、厚さ 1 セルぶんのモルタルが砕けた。
            var (cell, half) = (_walls[i].Body.Grid.CellSize, _walls[i].Body.Grid.HalfExtents);
            var mass = 4f * half.X * half.Z * cell.Y * MaterialTable.Mortar.Density;
            _structureSounds.Add(new StructureSound(StructureSoundKind.Crumble, -1, _world.GetState(_walls[i].Body.BodyId).Position, BoxerAnatomy.Mortar, mass, 0f, 0f, 0f));
        }

        foreach (var load in _loads)
        {
            if (load.Phase == LoadPhase.Released && load.Strain > 0f)
            {
                _structureSounds.Add(SoundOf(StructureSoundKind.Release, load.Body, load.Strain));
                load.Strain = 0f;
            }
            else if (load.Phase == LoadPhase.Warned && MachinesRunning)
            {
                // 支えの上で滑った長さ（いちばん遠い角の動き）× 重さ = 支えがされた仕事。
                var state = _world.GetState(load.Body.Body.BodyId);
                var slip = (state.LinearVelocity.Length() + (state.AngularVelocity.Length() * load.Load.HalfVector.Length())) * dt;
                var work = _world.GetMass(load.Body.Body.BodyId) * _world.Gravity.Length() * slip;
                if (load.Strain == 0f)
                {
                    // 始まりに 1 回: 終わりまでに支えの上を動く長さ（垂れる深さ＋傾いた分のいちばん遠い角の動き）と、続く長さ。
                    var (from, to) = (load.Load.PoseAt(0f), load.Load.PoseAt(1f));
                    var corner = load.Load.HalfVector - load.Load.HingeVector;
                    var travel = Vector3.Distance(from.Hinge + Vector3.Transform(corner, from.Orientation), to.Hinge + Vector3.Transform(corner, to.Orientation));
                    _structureSounds.Add(SoundOf(StructureSoundKind.Strain, load.Body, _world.GetMass(load.Body.Body.BodyId) * _world.Gravity.Length() * travel) with { Seconds = load.Warn });
                }

                load.Strain += MathF.Max(work, 1e-3f);
            }
        }
    }

    /// <summary>接触が備え付けの材質のセルを砕いた（<see cref="ShatterCore"/> から）: 砕けた質量 = セルの数 × セルの体積 × 密度。</summary>
    private void NoteCrumble(Vector3 point, VoxelBody body, IReadOnlyList<RemovedVoxel> removed)
    {
        var cell = body.Grid.CellSize;
        var volume = cell.X * cell.Y * cell.Z;
        foreach (var material in SiteMaterials.AsSpan(0, 3)) // コンクリート・れんが・モルタル（鉄・木の欠けは武器の音が鳴らす）
        {
            var count = 0;
            foreach (var voxel in removed)
            {
                count += voxel.Material == material ? 1 : 0;
            }

            if (count > 0)
            {
                _structureSounds.Add(new StructureSound(StructureSoundKind.Crumble, -1, point, material, count * volume * BoxerAnatomy.Palette[material].Mechanics!.Density, 0f, 0f, 0f));
            }
        }
    }

    private StructureSound SoundOf(StructureSoundKind kind, Weapon weapon, float energy)
    {
        var grid = weapon.Body.Grid;
        var half = grid.OccupiedBounds()?.HalfExtents ?? grid.HalfExtents;
        var material = SiteMaterials.MaxBy(grid.Remaining);
        return new StructureSound(kind, weapon.Body.BodyId, _world.GetState(weapon.Body.BodyId).Position, material, _world.GetMass(weapon.Body.BodyId),
            2f * MathF.Max(half.X, MathF.Max(half.Y, half.Z)), 2f * MathF.Min(half.X, MathF.Min(half.Y, half.Z)), energy);
    }
}
