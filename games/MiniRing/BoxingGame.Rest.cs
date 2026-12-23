using System.Numerics;
using Aigis.Physics;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>
/// 静止した物（会場の物・落ちた武器・崩れた塊）を眠らせ、眠った物どうしの接触を解かずに済ませる（docs/PERFORMANCE.md §16、docs/plans/PERF_IMPROVEMENT_PLAN.md P2）。
/// <para>
/// 静止は、速度でなく<b>動いた距離</b>で決める: 物どうしはボクセルの接触だけで支え合い、支えられた物の速度は重力と押し返しの間で毎歩揺れる（机の上の皿で 0.5 rad/s）ので、
/// 物理エンジンの速度の基準では、1 秒に 0.1 mm も動かない物が眠れない。<see cref="FighterTuning.RestTime"/> の間、いちばん遠い点が <see cref="FighterTuning.RestDrift"/> も動かなければ静止。
/// </para>
/// <para>
/// 起きるのは、押されたとき（力積・速度を受けると物理が起こす）と、<b>支えが変わったとき</b>（眠る前に触れていた物が動いた・削れた・無くなった）。支えの変化は、支えの上の物へ順に伝わる（机 → 皿 → コップ）。
/// </para>
/// </summary>
public sealed partial class BoxingGame
{
    /// <summary>眠った物が載っている・もたれている物の、眠ったときの姿勢と形の版。</summary>
    private readonly record struct RestSupport(Weapon Weapon, BodyState State, int Shape);

    /// <summary>誰にも持たれず、関節も無い物 1 つの、静止の見張り。</summary>
    private sealed class RestWatch(BodyState anchor)
    {
        /// <summary>動いた距離を測る始めの姿勢。</summary>
        public BodyState Anchor { get; private set; } = anchor;

        /// <summary><see cref="Anchor"/> から動かずにいる時間 [s]。</summary>
        public float Still { get; set; }

        /// <summary>静止して眠っている（支えは <see cref="Supports"/>）。</summary>
        public bool Asleep { get; set; }

        /// <summary>眠ったときの、自分の形の版（押さずに削る物 = 熱の刃に焼かれると、力を受けずに形だけが変わる）。</summary>
        public int Shape { get; set; }

        /// <summary><see cref="Anchor"/> から今までに触れた、ほかの物。</summary>
        public List<Weapon> Touching { get; } = [];

        public List<RestSupport> Supports { get; } = [];

        public void Restart(BodyState now)
        {
            Anchor = now;
            Still = 0f;
            Asleep = false;
            Touching.Clear();
            Supports.Clear();
        }
    }

    private readonly Dictionary<Weapon, RestWatch> _rest = [];

    /// <summary>この区間に体（部位・破片）に触れた物。触れられている間は静止と数えない（体は支えとして姿勢を覚えられる物ではない: 息をし、動く）。</summary>
    private readonly HashSet<Weapon> _disturbed = [];

    /// <summary>静止した物を眠らせるか（既定は入。切ると、置いた物は眠らず、毎回解く。試験が、眠らせても起きる時刻・落ち方が変わらないことを比べる）。</summary>
    internal bool RestingThingsSleep { get; set; } = true;

    /// <summary>試験・調べ用: 静止して眠っている物の数。</summary>
    internal int SleepingThings => _rest.Values.Count(w => w.Asleep);

    /// <summary>誰にも持たれず、関節も無く、動かせる物か（会場の物・落ちた武器・折れた破片・崩れた塊。浮かせた武器・吊った鉄球・足元を留めた壁・はめた物は違う）。</summary>
    private bool IsLoose(Weapon weapon) =>
        OwnerOf(weapon) is null && !_floating.ContainsKey(weapon) && _world.GetMass(weapon.Body.BodyId) > 0f && !_world.IsJointed(weapon.Body.BodyId);

    /// <summary>2 つとも眠っているか（区間の始めから今まで）。眠っている物は動かないので、2 つの間には何も起きない。</summary>
    private bool BothAsleep(Weapon a, BodyState aBefore, Weapon b, BodyState bBefore) =>
        !aBefore.Awake && !bBefore.Awake && !_world.GetState(a.Body.BodyId).Awake && !_world.GetState(b.Body.BodyId).Awake;

    /// <summary>
    /// 武器・物が体（部位か、関節のつなぎ）に触れた後に、必ず呼ぶ: この区間は静止と数えず、体を囲む球（<see cref="Envelope"/>）を作り直させる。
    /// つなぎにだけ載った物を静止と数えると、体が離れても起きずに宙に残る（体は支えとして覚えないため）。
    /// </summary>
    private void NoteBodyTouch(Weapon weapon)
    {
        _disturbed.Add(weapon);
        _contactStamp++;
    }

    /// <summary>物どうしが触れた: 互いの支えの候補に数える。</summary>
    private void NoteRestTouch(Weapon a, Weapon b)
    {
        NoteOne(a, b);
        NoteOne(b, a);

        void NoteOne(Weapon thing, Weapon other)
        {
            if (_rest.TryGetValue(thing, out var watch) && !watch.Touching.Contains(other))
            {
                watch.Touching.Add(other);
            }
        }
    }

    /// <summary>物理の 1 歩の後（接触を解いた後）: 物が静止したか、眠った物の支えが変わったかを見る。物どうしの接触を解く歩（<see cref="_contactSweepDue"/>）だけ。</summary>
    private void SettleThings(float dt)
    {
        if (!_contactSweepDue)
        {
            return;
        }

        var interval = dt * _weaponContactEvery;
        for (var i = 0; i < _weapons.Count; i++)
        {
            var weapon = _weapons[i];
            var id = weapon.Body.BodyId;
            if (Weapon.IsWorn(weapon.Kind) || !IsLoose(weapon))
            {
                _rest.Remove(weapon); // 拾われた・留められた
                continue;
            }

            var state = _world.GetState(id);
            if (!_rest.TryGetValue(weapon, out var watch))
            {
                _world.SetSleepThreshold(id, -1f); // 眠らせるかはここだけで決める（速度の基準と 2 つにしない）
                _rest[weapon] = new RestWatch(state);
                continue;
            }

            if (watch.Asleep)
            {
                if (state.Awake)
                {
                    watch.Restart(state); // 押されて起きた
                }
                else if (ShapeVersion(weapon) != watch.Shape || SupportsChanged(watch))
                {
                    _world.Wake(id);
                    watch.Restart(state);
                }

                continue;
            }

            if (_disturbed.Contains(weapon) || Drift(weapon, watch.Anchor, state) > _tuning.RestDrift)
            {
                watch.Restart(state);
                continue;
            }

            watch.Still += interval;
            if (watch.Still < _tuning.RestTime || !RestingThingsSleep)
            {
                continue;
            }

            foreach (var other in watch.Touching)
            {
                watch.Supports.Add(new RestSupport(other, _world.GetState(other.Body.BodyId), ShapeVersion(other)));
            }

            _world.PutToRest(id);
            watch.Asleep = true;
            watch.Shape = ShapeVersion(weapon);
        }

        _disturbed.Clear();
    }

    private bool SupportsChanged(RestWatch watch)
    {
        foreach (var support in watch.Supports)
        {
            if (!_weapons.Contains(support.Weapon) || ShapeVersion(support.Weapon) != support.Shape
                || Drift(support.Weapon, support.State, _world.GetState(support.Weapon.Body.BodyId)) > _tuning.RestDrift)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>2 つの姿勢の間に、物のいちばん遠い点が動きうる距離の上限 [m]（重心の移動 ＋ 回った角 × 剛体の中心から最も遠い点まで）。</summary>
    private static float Drift(Weapon weapon, BodyState from, BodyState to)
    {
        var turn = to.Orientation * Quaternion.Conjugate(from.Orientation);
        var angle = 2f * MathF.Asin(MathF.Min(1f, new Vector3(turn.X, turn.Y, turn.Z).Length()));
        var reach = weapon.Body.Grid.HalfExtents.Length() + weapon.Body.GridCenterLocal.Length();
        return Vector3.Distance(from.Position, to.Position) + (angle * reach);
    }

    /// <summary>物の形の版（剛体に乗った全ての格子の版の和。格子が増える・減るのも版の違いになる）。</summary>
    private static int ShapeVersion(Weapon weapon)
    {
        var version = weapon.Grids.Count;
        for (var i = 0; i < weapon.Grids.Count; i++)
        {
            version += weapon.Grids[i].Grid.GeometryVersion;
        }

        return version;
    }
}
