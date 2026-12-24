using System.Numerics;
using MiniRing.Gimmicks;

namespace MiniRing;

/// <summary>
/// 体に取り付いた物を払う反射: 取り付かれた人（ボット）は、空いた手（武器を握っていない手）でそこを叩く。出すのは手の目標だけで（<see cref="FighterCommand"/>、CLAUDE.md §1.1）、
/// 腕はいつものバネで追い、払えるかどうかは手が当たる速さで決まる。取り付く物の無い会場では、指令をそのまま返す。
/// </summary>
public sealed partial class BoxingGame
{
    private readonly Dictionary<Fighter, float> _itch = [];

    /// <summary>気づくまで [s]・1 回叩く長さ [s]・次に叩くまで [s]。</summary>
    private const float ItchNotice = 0.35f, SwatSeconds = 0.5f, SwatEvery = 0.95f;

    /// <summary>自分の体を叩ける手: 武器を握らず、はめた物に刃が無い。</summary>
    private bool CanSwat(Fighter self, Hand hand) => GloveOf(self, hand) is { } worn && MiniRing.Weapons.Weapon.IsBlunt(worn.Kind);

    private FighterCommand Swat(Fighter self, in FighterCommand command, float dt)
    {
        Vector3? pest = null;
        foreach (var gimmick in _gimmicks)
        {
            pest ??= (gimmick as IGimmickPest)?.OnBody(self);
        }

        if (pest is not { } at || self.State != FighterState.Standing || self.IsDead)
        {
            _itch.Remove(self);
            return command;
        }

        var felt = _itch[self] = _itch.GetValueOrDefault(self) + dt;
        var beat = (felt - ItchNotice) % SwatEvery;
        if (felt < ItchNotice || beat > SwatSeconds)
        {
            return command;
        }

        // 近い側の手は自分の腕に取り付いた物へ届かないので、体の反対の側の手で叩く。
        var frame = self.Frame;
        var local = frame.WorldToLocal(at);
        var right = Vector3.Dot(frame.Rotate(local), frame.Right) < 0f;
        var hand = right ? Hand.Right : Hand.Left;
        if (!CanSwat(self, hand))
        {
            hand = hand == Hand.Left ? Hand.Right : Hand.Left;
            if (!CanSwat(self, hand))
            {
                return command; // 両手とも武器を握っている
            }
        }

        // 引いてから叩く（目標の経路だけ）。
        var out_ = local with { Y = 0f };
        out_ = out_.LengthSquared() > 1e-4f ? Vector3.Normalize(out_) : Vector3.UnitZ;
        var u = beat / SwatSeconds;
        var target = local + (out_ * (u < 0.35f ? 0.28f : -0.06f)) + (Vector3.UnitY * (u < 0.35f ? 0.10f : 0f));
        var swat = command.For(hand) with { TargetLocal = target, Grip = false, Orientation = null, Tuck = 0f, ElbowTarget = null };
        return hand == Hand.Left ? command with { Left = swat } : command with { Right = swat };
    }
}
