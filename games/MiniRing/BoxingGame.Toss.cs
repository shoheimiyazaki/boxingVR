using System.Numerics;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>
/// 「やめ」の間の武器の投げ渡し（2026-12-29、ユーザーの指定）: 開始線に戻って立った選手の、まだ武器を保持できる手（右、だめなら左）へ、同じ種類の新しい武器を場外から投げる。
/// 武器は重力だけで飛び（初速は届くまでの時間 <see cref="FighterTuning.SupplyTossSeconds"/> から）、選手の手の目標が、いまの位置と速度から見込んだ握りの所へ迎えに行く。
/// 拳が握りに届けば（<see cref="FighterTuning.WeaponGraspReach"/>: 空いた手が武器を握る距離と同じ）握る。取り損ねた物は床に残り、もう一度投げる。
/// 左手で受けた選手は左利きとして戦う（<see cref="Bots.LeftHanded"/>）。
/// </summary>
public sealed partial class BoxingGame
{
    /// <summary>投げられて飛んでいる武器。</summary>
    private sealed record WeaponToss(Weapon Weapon, Hand Hand, bool Second, float At);

    private readonly Dictionary<Fighter, WeaponToss> _tosses = [];

    /// <summary>主の武器を左手で受けた（右手が使えない）選手。</summary>
    private readonly HashSet<Fighter> _leftHanded = [];

    /// <summary>投げた武器の数（取り損ねて投げ直した分も数える。読むだけ）。</summary>
    public int WeaponTosses { get; private set; }

    /// <summary><paramref name="fighter"/> が主の武器を左手で持って戦っているか（右手が使えない）。</summary>
    public bool FightsLeftHanded(Fighter fighter) => _leftHanded.Contains(fighter) && HoldsMain(fighter);

    /// <summary><paramref name="fighter"/> へ向けて飛んでいる武器（無ければ null）。</summary>
    public Weapon? TossedTo(Fighter fighter) => _tosses.GetValueOrDefault(fighter)?.Weapon;

    /// <summary>主の武器を今握っているか（左手で受けた選手は左手で）。</summary>
    private bool HoldsMain(Fighter fighter) =>
        WeaponOf(fighter) is { } weapon && HolderOf(weapon) == fighter && (_leftHanded.Contains(fighter) || fighter.Wields(WeaponHand));

    private bool CanCatch(Fighter fighter, Hand hand, WeaponKind kind)
    {
        if (!_weaponMass.TryGetValue(kind, out var mass))
        {
            mass = Weapon.MassOf(kind);
            _weaponMass[kind] = mass;
        }

        return !fighter.IsDead && !fighter.ArmSevered(hand) && fighter.CanHoldWeapon(hand, mass) && BareHandFree(fighter, hand);
    }

    private (WeaponKind? Kind, bool TwoHanded) HomeWeaponOf(Fighter fighter) =>
        fighter == Player ? (_corners.PlayerWeapon, _corners.PlayerTwoHanded) : (_corners.CpuWeapon, _corners.CpuTwoHanded);

    /// <summary>まだ受け取る物があるか、両手持ちの武器に、使える左手を添え終えていない。</summary>
    private bool AwaitsWeapon(Fighter fighter)
    {
        if (_tosses.ContainsKey(fighter) || NeedOf(fighter) is not null)
        {
            return true;
        }

        return HomeWeaponOf(fighter).TwoHanded && !_leftHanded.Contains(fighter) && WeaponOf(fighter) is { } weapon
            && !fighter.Wields(SupportHand) && CanCatch(fighter, SupportHand, weapon.Kind);
    }

    /// <summary>次に渡す物（種類・受ける手・左手の 2 本目か）。足りている・受けられる手が無いなら null。</summary>
    private (WeaponKind Kind, Hand Hand, bool Second)? NeedOf(Fighter fighter)
    {
        if (HomeWeaponOf(fighter).Kind is not { } kind)
        {
            return null;
        }

        if (!HoldsMain(fighter))
        {
            // 添える手にだけ残った古い武器は、その手で受けるときに放す（BeginToss）。
            var supporting = fighter.Wields(SupportHand) && !fighter.WearsGlove(SupportHand);
            return CanCatch(fighter, WeaponHand, kind) ? (kind, WeaponHand, false)
                : supporting && fighter.CanHoldWeapon(SupportHand, Weapon.MassOf(kind)) || CanCatch(fighter, SupportHand, kind) ? (kind, SupportHand, false) : null;
        }

        return OffKindOf(fighter) is { } second && !_leftHanded.Contains(fighter) && !HoldsOffWeapon(fighter) && CanCatch(fighter, SupportHand, second)
            ? (second, SupportHand, true) : null;
    }

    /// <summary>投げ渡しを 1 歩進める: 投げる・手が届いたら握る・落ちたら投げ直す・両手持ちなら左手を添える。</summary>
    private void UpdateTosses(PointRules points, float dt)
    {
        foreach (var fighter in _fighters)
        {
            if (fighter.State != FighterState.Standing)
            {
                _tosses.Remove(fighter); // 倒れた: 立ってからもう一度
                continue;
            }

            // 上限の時間まで取れなかった: 手はあるのに負けにはしない。飛んでいる物は待たず、今までどおり手に持たせる（DEBT「武器の投げ渡し」）。
            var late = _resetElapsed >= points.ResetSeconds;
            if (late)
            {
                _tosses.Remove(fighter);
            }

            if (_tosses.TryGetValue(fighter, out var toss))
            {
                var fist = fighter.GloveCenter(toss.Hand);
                var (grip, distance) = GraspPoint(toss.Weapon, fist);
                if (distance <= _tuning.WeaponGraspReach && CanCatch(fighter, toss.Hand, toss.Weapon.Kind))
                {
                    _tosses.Remove(fighter);
                    GraspLoose(fighter, toss.Hand, toss.Weapon, grip);
                    Received(fighter, toss.Weapon, toss.Hand, toss.Second);
                }
                else if (_resetElapsed - toss.At > _tuning.SupplyTossSeconds * 1.5f)
                {
                    _tosses.Remove(fighter); // 取り損ねた
                }
            }
            else if (NeedOf(fighter) is { } need)
            {
                var off = _startLines[fighter] - fighter.PelvisPosition;
                off.Y = 0f;
                var drift = _world.GetState(fighter.Parts.Pelvis).LinearVelocity with { Y = 0f };
                if (!need.Second && need.Hand == SupportHand && HoldsOffWeapon(fighter))
                {
                    PromoteOffWeapon(fighter);
                }
                else if (late)
                {
                    HandOver(fighter, need.Kind, need.Hand, need.Second);
                }
                else if (off.Length() <= Rules!.CornerArrive * 2f && Vector3.Dot(drift, drift) < StillSpeed * StillSpeed)
                {
                    BeginToss(fighter, need.Kind, need.Hand, need.Second);
                }
            }
            else if (AwaitsWeapon(fighter) && WeaponOf(fighter) is { } weapon)
            {
                TryAddSupport(fighter, SupportHand, weapon, fighter.GloveCenter(SupportHand), late ? float.PositiveInfinity : _tuning.FloorGraspReach); // 近ければ添えに向かい始める（つながるのは SupportGripReach まで寄ってから）
                SyncGripHands(fighter);
            }
        }
    }

    /// <summary>手から離れた古い武器を、この選手の物でなくする（床には残る）。添える手だけに残った物は放す。</summary>
    private void DropOldWeapon(Fighter fighter, Hand hand, bool second)
    {
        if (second)
        {
            if (OffWeaponOf(fighter) is { } old)
            {
                _wielders.Remove(old);
                _wieldHand.Remove(old);
                _offWeapons.Remove(fighter);
            }

            return;
        }

        if (fighter.WieldedBody(SupportHand) is not null && !fighter.WearsGlove(SupportHand) && !HoldsOffWeapon(fighter))
        {
            LetGo(fighter, SupportHand, otherLetsGoToo: true);
            SyncGripHands(fighter);
        }

        foreach (var old in _wielders.Where(w => w.Value == fighter && !Weapon.IsWorn(w.Key.Kind) && w.Key != OffWeaponOf(fighter)).Select(w => w.Key).ToList())
        {
            _wielders.Remove(old);
            _wieldHand.Remove(old);
        }
    }

    /// <summary>投げずに手へ持たせる（上限の時間）: 両手持ちの武器は、使える左手も添えて（休みの支給と同じ <see cref="Arm"/>）。</summary>
    private void HandOver(Fighter fighter, WeaponKind kind, Hand hand, bool second)
    {
        DropOldWeapon(fighter, hand, second);
        TakeOffBareFist(fighter, hand);
        if (second || hand == SupportHand)
        {
            Received(fighter, ArmHand(fighter, kind, hand), hand, second);
            return;
        }

        var both = HomeWeaponOf(fighter).TwoHanded && !fighter.ArmSevered(SupportHand) && !fighter.Wields(SupportHand) && BareHandFree(fighter, SupportHand);
        if (both)
        {
            TakeOffBareFist(fighter, SupportHand);
        }

        Arm(fighter, kind, both);
        if (WeaponOf(fighter) is { } weapon)
        {
            Received(fighter, weapon, hand, second);
        }
    }

    /// <summary>二刀流で右手が使えない: 生きている左手はもう小太刀を握っている。それを主の武器にして戦う（新しい物は渡さない）。</summary>
    private void PromoteOffWeapon(Fighter fighter)
    {
        var left = OffWeaponOf(fighter)!;
        foreach (var old in _wielders.Where(w => w.Value == fighter && !Weapon.IsWorn(w.Key.Kind) && w.Key != left).Select(w => w.Key).ToList())
        {
            _wielders.Remove(old);
            _wieldHand.Remove(old);
        }

        _offWeapons.Remove(fighter);
        _leftHanded.Add(fighter);
        _supplies[fighter] = _supplies.GetValueOrDefault(fighter) + 1; // 拳へ替わった操作元が、武器の側へ戻る合図（DisarmedFallback）
        SyncGripHands(fighter);
    }

    /// <summary>主の武器を持つ手（左手で受けた選手は左）。</summary>
    public Hand MainHandOf(Fighter fighter) => _leftHanded.Contains(fighter) ? SupportHand : WeaponHand;

    /// <summary>立ち止まったと見なす腰の水平の速さ [m/s]（構えて立つ間の揺れは 0.4 ほどまで。歩いて戻る途中に投げると、受ける所が動いて落とす）。</summary>
    private const float StillSpeed = 0.4f;

    /// <summary>投げる武器の切っ先の上がり [rad]（35°: 中段の構えに近く、飛ぶ間も低い）。</summary>
    private const float TossTiltRadians = 0.61f;

    private void BeginToss(Fighter fighter, WeaponKind kind, Hand hand, bool second)
    {
        DropOldWeapon(fighter, hand, second);
        var target = CatchPoint(fighter, hand);
        var side = _official is { } official ? MathF.Sign(official.PelvisPosition.X - Layout.Center.X) : 1;
        var from = new Vector3(Layout.Center.X + ((side == 0 ? 1 : side) * Layout.Half), target.Y, (target.Z + Layout.Center.Z) * 0.5f); // 選手の斜め前から（真横からだと、反対の腕の前を通って当たる）
        // 切っ先を相手の側の斜め上、刃を下へ向けて、回さずに投げる（受けた手の中で、そのまま構えへ移れる向き）。
        var (rise, along) = MathF.SinCos(TossTiltRadians);
        var forward = fighter.Frame.Forward;
        var tip = (forward * along) + (Vector3.UnitY * rise);
        var back = (Vector3.UnitY * along) - (forward * rise); // 棟の向き（武器の +Y。刃は −Y）
        var flat = Vector3.Cross(tip, back);
        var turn = Quaternion.CreateFromRotationMatrix(new Matrix4x4(
            tip.X, tip.Y, tip.Z, 0f,
            back.X, back.Y, back.Z, 0f,
            flat.X, flat.Y, flat.Z, 0f,
            0f, 0f, 0f, 1f));
        var weapon = AddWeapon(kind, from - Vector3.Transform(Weapon.GripOf(kind), turn), turn);
        var seconds = _tuning.SupplyTossSeconds;
        _world.SetLinearVelocity(weapon.Body.BodyId, ((target - from) / seconds) - (_world.Gravity * (seconds * 0.5f)));
        _tosses[fighter] = new WeaponToss(weapon, hand, second, _resetElapsed);
        WeaponTosses++;
    }

    /// <summary>受ける所: 受ける手の肩の前、腕を軽く曲げて届く所。</summary>
    private static Vector3 CatchPoint(Fighter fighter, Hand hand) =>
        fighter.ShoulderPosition(hand) + (fighter.Frame.Forward * (0.5f * fighter.ArmReach)) - (Vector3.UnitY * (0.15f * fighter.ArmReach));

    private void Received(Fighter fighter, Weapon weapon, Hand hand, bool second)
    {
        if (second)
        {
            _offWeapons[fighter] = weapon;
        }
        else
        {
            _ = hand == WeaponHand ? _leftHanded.Remove(fighter) : _leftHanded.Add(fighter);
            _supplies[fighter] = _supplies.GetValueOrDefault(fighter) + 1;
            RecentSupplies.Add(new WeaponSupplyEvent(fighter, weapon.Kind));
        }

        SyncGripHands(fighter);
    }

    /// <summary>飛んでくる武器へ手を迎えに出す: 手に届く時刻（過ぎていれば今）の握りの所を、いまの位置と速度から見込む。ほかの指令は <paramref name="command"/> のまま。</summary>
    private FighterCommand ReachForToss(Fighter fighter, FighterCommand command)
    {
        if (!_tosses.TryGetValue(fighter, out var toss))
        {
            return command;
        }

        var left = MathF.Max(0f, _tuning.SupplyTossSeconds - (_resetElapsed - toss.At));
        var state = _world.GetState(toss.Weapon.Body.BodyId);
        var grip = state.Position + Vector3.Transform(Weapon.GripOf(toss.Weapon.Kind), state.Orientation)
            + (state.LinearVelocity * left) + (_world.Gravity * (0.5f * left * left));
        var shoulder = fighter.ShoulderPosition(toss.Hand);
        var reach = grip - shoulder;
        var length = reach.Length();
        var most = 0.95f * fighter.ArmReach;
        var goal = new HandCommand(fighter.Frame.WorldToLocal(length > most ? shoulder + (reach * (most / length)) : grip), false);
        // 反対の手は、飛んでくる道を空けて脇へ引く（二刀の右手は太刀を握ったまま引く）。
        var other = toss.Hand == Hand.Left ? Hand.Right : Hand.Left;
        var aside = command.For(other) with { TargetLocal = new Vector3(other.LocalSide() * 0.45f, -0.6f, 0.05f) * fighter.ArmReach };
        return toss.Hand == Hand.Left ? command with { Left = goal, Right = aside } : command with { Left = aside, Right = goal };
    }
}
