using System.Numerics;
using Aigis.Physics;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>
/// 武器・物と体の当たりの、いちばん外の振り分け（docs/PERFORMANCE.md §16）: 人 1 人の全部の部位（と破片）を囲む球から外れた物は、部位ごとの振り分け
/// （<see cref="MayTouch"/>）を 1 つも調べない。会場の物 30 個 × 6 人 × 20 部位を毎回 1 組ずつ調べていた。
/// 球は <see cref="MayTouch"/> が「触れうる」と言う範囲を必ず含む（下の式）ので、結果は変わらない。
/// </summary>
public sealed partial class BoxingGame
{
    /// <summary>人 1 人を囲む球。<paramref name="Stamp"/>・<paramref name="Poses"/> は、作ったときの当たりの回数と、歩の前の姿勢の表（どちらかが変われば作り直す）。</summary>
    private readonly record struct Envelope(Vector3 Center, float Radius, int Stamp, Dictionary<int, BodyState> Poses);

    private readonly Dictionary<Fighter, Envelope> _envelopes = [];

    /// <summary>当たりを解き始めた・何かが触れた（姿勢・部位の一覧が変わりうる）たびに進む番号。</summary>
    private int _contactStamp;

    /// <summary>丸めの余裕 [m]（球の大きさ・位置の float の丸めよりずっと大きく、セルよりずっと小さい）。</summary>
    private const float EnvelopeSlack = 1e-3f;

    /// <summary>この振り分けと、拳の後ろの質量の使い回し（<see cref="MassBehind"/>）を使うか（既定は入。結果はどちらでも同じ: 試験が、入と切で試合がビット単位で同じことを比べる）。</summary>
    internal bool SkipsPeopleOutOfReach { get; set; } = true;

    /// <summary>
    /// <paramref name="weapon"/> のどれかの格子が、<paramref name="fighter"/> のどれかの部位と <see cref="MayTouch"/> になりうるか。
    /// <para>
    /// MayTouch は「歩の前と後の近い方の距離 − 2 つの動いた距離 − 余裕 ≤ 2 つの格子の半径の和」。前の距離は、後の距離から 2 つの動いた距離を引いた値より小さくならないので、
    /// 真なら必ず「後の距離 ≤ 半径の和 ＋ 2 ×（2 つの動いた距離）＋ 余裕」。部位の側の項（中心からの距離 ＋ 半径 ＋ 2 × 動いた距離）の最大を球の半径にする。
    /// </para>
    /// </summary>
    private bool MayReach(Weapon weapon, BodyState weaponBefore, Fighter fighter, Dictionary<int, BodyState> partsBefore)
    {
        if (!SkipsPeopleOutOfReach)
        {
            return true;
        }

        if (!_envelopes.TryGetValue(fighter, out var envelope) || envelope.Stamp != _contactStamp || !ReferenceEquals(envelope.Poses, partsBefore))
        {
            envelope = EnvelopeOf(fighter, partsBefore);
            _envelopes[fighter] = envelope;
        }

        var now = _world.GetState(weapon.Body.BodyId).Position;
        return Vector3.Distance(now, envelope.Center) <= envelope.Radius + ReachOf(weapon) + (2f * Vector3.Distance(weaponBefore.Position, now)) + MayTouchSlack + EnvelopeSlack;
    }

    /// <summary>
    /// 物 <paramref name="a"/> のどれかの格子が、物 <paramref name="b"/> のどれかの格子と <see cref="MayTouch"/> になりうるか（体の側と同じ式。結果は変わらない）。
    /// 会場の物 40 個の組は 1 フレームに約 2,000 組で、近いのは 20 組ほど: 持ち主・押す力を調べる前にここで落とす。
    /// </summary>
    private bool MayReach(Weapon a, BodyState aBefore, Weapon b, BodyState bBefore)
    {
        var (aNow, bNow) = (_world.GetState(a.Body.BodyId).Position, _world.GetState(b.Body.BodyId).Position);
        var moved = Vector3.Distance(aBefore.Position, aNow) + Vector3.Distance(bBefore.Position, bNow);
        return !SkipsPeopleOutOfReach || Vector3.Distance(aNow, bNow) <= ReachOf(a) + ReachOf(b) + (2f * moved) + MayTouchSlack + EnvelopeSlack;
    }

    /// <summary>物の位置から見た、剛体に乗った全ての格子を囲む球の半径。</summary>
    private static float ReachOf(Weapon weapon)
    {
        var reach = 0f;
        for (var i = 0; i < weapon.Grids.Count; i++)
        {
            reach = MathF.Max(reach, SphereOf(weapon.Grids[i]));
        }

        return reach;
    }

    private Envelope EnvelopeOf(Fighter fighter, Dictionary<int, BodyState> partsBefore)
    {
        var center = _world.GetState(fighter.Parts.Pelvis).Position;
        var radius = float.NegativeInfinity;
        if (fighter.Voxels is { } body)
        {
            Widen(body.Layers);
            Widen(body.Fragments);
        }

        return new Envelope(center, radius, _contactStamp, partsBefore);

        void Widen(IReadOnlyList<VoxelPart> parts)
        {
            for (var i = 0; i < parts.Count; i++)
            {
                var part = parts[i];
                if (partsBefore.TryGetValue(part.Body.BodyId, out var before))
                {
                    var now = _world.GetState(part.Body.BodyId).Position;
                    radius = MathF.Max(radius, Vector3.Distance(center, now) + SphereOf(part.Body) + (2f * Vector3.Distance(before.Position, now)));
                }
            }
        }
    }

    /// <summary>剛体の位置から見た、格子を囲む球の半径（<see cref="Aigis.Physics.Voxels.VoxelContact.MayTouch"/> と同じ量）。</summary>
    private static float SphereOf(Aigis.Physics.Voxels.VoxelBody body) => body.Grid.HalfExtents.Length() + body.GridCenterLocal.Length();
}
