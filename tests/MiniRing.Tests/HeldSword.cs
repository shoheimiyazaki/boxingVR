using System.Numerics;

namespace MiniRing.Tests;

/// <summary>
/// 試しの感覚の相手に、右の拳（拳の位置が無ければ胸）で、剣先を相手の背の側（こちらから離れる向き）へ向けて静かに握った剣（握りから先まで
/// <see cref="Length"/>）を持たせる。体の前を覆わず（狙いの空きを変えない）、こちらへ出ない（間合いの際の読みを変えない）。剣士のボットは、相手の届く距離が
/// 自分より短い（素手を含む）と遠間に立って自分の間合いを保つ（判断の版 111）ので、剣どうしの立ち合いの道を試すテストは相手に剣を持たせる。
/// </summary>
internal static class HeldSword
{
    /// <summary>刀の握りから先までの長さ [m]。</summary>
    public const float Length = 0.9f;

    /// <param name="sense">試しの感覚。</param>
    /// <param name="length">握りから先までの長さ [m]（既定は刀の <see cref="Length"/>）。</param>
    public static FighterSense With(FighterSense sense, float length = Length)
    {
        var hilt = sense.OpponentRight.Position == default ? sense.OpponentChest : sense.OpponentRight.Position;
        var away = sense.OpponentChest - sense.Self.Origin;
        away = Vector3.Normalize(away with { Y = 0f });
        return sense with { OpponentBlade = new BladeSense(true, hilt, hilt + (away * length), Vector3.Zero) };
    }
}
