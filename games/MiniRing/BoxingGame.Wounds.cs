using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>
/// 勝ち抜きの大会（docs/KENDO.md「全日本」）: 試合の間に止血・輸血・血のふき取り・新しい武器があり、残った組織は治るが、失ったセルと折れた骨は戻らない。
/// 前の試合の欠損（<see cref="BodyWounds"/>）を負った体で始め、終わった体から次の欠損を読む。
/// </summary>
public sealed partial class BoxingGame
{
    /// <summary>今の体から、次の試合へ持ち越す欠損を読む。死んだ体は次の試合に出ないので例外。</summary>
    public BodyWounds WoundsOf(Fighter fighter)
    {
        ArgumentNullException.ThrowIfNull(fighter);
        if (fighter.IsDead || fighter.Voxels is not { } body)
        {
            throw new InvalidOperationException("生きているボクセルの体だけが、次の試合へ欠損を持ち越せます。");
        }

        var (layers, cuts) = body.Losses(fighter.Bears);
        return new BodyWounds(layers, cuts, [.. Hands.Select(hand => HandLedgerNow(fighter, hand).Lost())]);
    }

    /// <summary>
    /// 治療の後、試合に出られるか: 立てる体で（<see cref="Fighter.BodyLetsStand"/>）、武器を持つ手が、その武器を保持できる（<see cref="Fighter.CanHoldWeapon"/>）。
    /// 武器を持つ手は <see cref="WeaponHand"/> だけ（反対の手だけで構えるボットは無い: docs/DEBT.md「持ち越す欠損」）。
    /// </summary>
    public (bool Stands, bool Holds) Fitness(Fighter fighter)
    {
        ArgumentNullException.ThrowIfNull(fighter);
        var weapon = fighter == Player ? _corners.PlayerWeapon : _corners.CpuWeapon;
        return (fighter.BodyLetsStand, weapon is not { } kind || fighter.CanHoldWeapon(WeaponHand, Weapon.MassOf(kind)));
    }

    /// <summary>手の組織の今の台帳: 武器を握っている拳、はめている素手の拳、どちらでもなければ最後に読んだ台帳。</summary>
    private BareHandState HandLedgerNow(Fighter fighter, Hand hand)
    {
        foreach (var weapon in _weapons)
        {
            if (!Weapon.IsWorn(weapon.Kind) && weapon.GripHandFor(fighter, hand, create: false) is { Occupied: true } grip)
            {
                return grip.State.Capture(grip.Body.Grid);
            }
        }

        return WornNow(fighter, hand) is { Kind: WeaponKind.Fist, HandState: { } state } worn
            ? state.Capture(worn.Body.Grid)
            : _handLedgers.GetValueOrDefault((fighter, hand)) ?? new BareHandState();
    }

    private void BearWounds()
    {
        foreach (var (fighter, wounds) in new[] { (Player, _corners.PlayerWounds), (Cpu, _corners.CpuWounds) })
        {
            if (wounds is null)
            {
                continue;
            }

            fighter.Bear(wounds, RetiredAt);
            foreach (var hand in Hands)
            {
                if (!fighter.HandLost(hand) && wounds.Hands[(int)hand].Indices().Any())
                {
                    _handLedgers[(fighter, hand)] = BareHandState.Without(wounds.Hands[(int)hand]);
                }
            }
        }
    }

    /// <summary>始めの武器を持たせる。持ち越した欠損のある体には、使える手だけで持たせる（持てない手なら持たせない）。</summary>
    private void ArmWounded(Fighter fighter, WeaponKind kind, bool twoHanded, BodyWounds? wounds)
    {
        if (wounds is not null && fighter.ArmSevered(WeaponHand))
        {
            return;
        }

        Arm(fighter, kind, twoHanded && !(wounds is not null && fighter.ArmSevered(SupportHand)));
    }
}
