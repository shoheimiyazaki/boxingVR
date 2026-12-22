namespace MiniRing;

/// <summary>一本勝負の決着。</summary>
public enum IpponCall
{
    /// <summary>まだ決まっていない。</summary>
    None,

    /// <summary>赤の一本。</summary>
    RedIppon,

    /// <summary>青の一本。</summary>
    BlueIppon,

    /// <summary>相打ち（引き分け）。</summary>
    Aiuchi,
}

/// <summary>
/// 一本勝負の審判（<see cref="MatchRules.IpponDamage"/>、剣の練習用の決まり。2026-12-19、ユーザーの指定）:
/// 先に有効打を取った側は、相打ちの間（<see cref="MatchRules.AiuchiSeconds"/>）を待ってから一本。待つ間に取られた側の有効打が返れば相打ち。
/// 同じ歩に両方なら相打ち。歩ごとに「この歩に赤・青が有効打を取ったか」を渡す。
/// </summary>
public sealed class IpponJudge(float aiuchiSeconds)
{
    /// <summary>先に有効打を取った側（true = 赤）。null ならまだ誰も取っていない。</summary>
    private bool? _firstRed;

    private float _left;

    /// <summary>決着（決まったら変わらない）。</summary>
    public IpponCall Call { get; private set; }

    /// <summary>1 歩進める。<paramref name="red"/>・<paramref name="blue"/> はこの歩にその側が有効打を取ったか。</summary>
    public IpponCall Step(bool red, bool blue, float dt)
    {
        if (Call != IpponCall.None)
        {
            return Call;
        }

        if (_firstRed is not { } firstRed)
        {
            if (red && blue)
            {
                return Call = IpponCall.Aiuchi;
            }

            if (!red && !blue)
            {
                return Call;
            }

            _firstRed = firstRed = red;
            _left = aiuchiSeconds;
        }
        else if (firstRed ? blue : red)
        {
            return Call = IpponCall.Aiuchi;
        }

        _left -= dt;
        if (_left <= 0f)
        {
            Call = firstRed ? IpponCall.RedIppon : IpponCall.BlueIppon;
        }

        return Call;
    }
}

/// <summary>一本勝負（<see cref="MatchRules.IpponDamage"/>）の試合への組み込み。当たりの物理・体は何も変えない（審判の判定だけ）。</summary>
public sealed partial class BoxingGame
{
    private IpponJudge? _ippon;

    /// <summary>一本勝負の決着（"IPPON"・"AIUCHI"・"NO IPPON"）。決着が無い・一本勝負でないなら null。</summary>
    public string? IpponResult { get; private set; }

    /// <summary>
    /// この歩の当たりに、<paramref name="attacker"/> の有効打（得点が <paramref name="damage"/> 以上の 1 回）があるか。
    /// 得点は拳・蹴り・武器で同じ物差し（<see cref="HitEvent.Damage"/>・<see cref="WeaponHitEvent.Damage"/>）。
    /// </summary>
    private bool LandedValidStrike(Fighter attacker, float damage)
    {
        foreach (var hit in _recentHits)
        {
            if (hit.Attacker == attacker && hit.Victim != attacker && BetweenFighters(attacker, hit.Victim) && hit.Damage >= damage)
            {
                return true;
            }
        }

        foreach (var hit in WeaponHits)
        {
            if (hit.Attacker == attacker && hit.Victim != attacker && BetweenFighters(attacker, hit.Victim) && hit.Damage >= damage)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>一本勝負の判定を 1 歩進める（ラウンド中、<see cref="CheckFinish"/> の前）。決まれば試合を終える。</summary>
    private void CheckIppon(MatchRules rules, float dt)
    {
        if (rules.IpponDamage <= 0f || IsRoyale || RoundOver)
        {
            return;
        }

        _ippon ??= new IpponJudge(rules.AiuchiSeconds);
        switch (_ippon.Step(LandedValidStrike(Player, rules.IpponDamage), LandedValidStrike(Cpu, rules.IpponDamage), dt))
        {
            case IpponCall.RedIppon:
            case IpponCall.BlueIppon:
                var red = _ippon.Call == IpponCall.RedIppon;
                IpponResult = "IPPON";
                Decision = $"IPPON — {(red ? $"{RedLabel} WINS" : $"{BlueLabel} WINS")}";
                EndRound(cpuWon: !red, "IPPON");
                break;
            case IpponCall.Aiuchi:
                // 相打ち: 勝ち数は増やさず、試合をそこで終える。
                IpponResult = "AIUCHI";
                Decision = "AIUCHI — DRAW";
                FinishReason = "AIUCHI";
                RecentBell = RoundBell.End;
                MatchOver = true;
                ShowMessage(Decision, 1e6f);
                break;
        }
    }
}
