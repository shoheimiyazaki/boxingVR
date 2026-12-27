using MiniRing.Venues;

namespace MiniRing;

/// <summary>
/// 試合場に立つ主審（<see cref="MatchRules.Official"/>。撲刀、docs/BOKUTO.md）: 選手と同じ物理の体を持ち、両手の赤白の旗と声で試合を進める。
/// ゴングは鳴らない。主審が倒れるか死ぬと、その試合はそこから規則なし（<see cref="BoxingGame.Lawless"/>）。ゲームの決まりの値で、物理ではない。
/// </summary>
/// <param name="Look">体格・顔・服。</param>
/// <param name="Distance">両者の中点から取る距離 [m]。</param>
/// <param name="LawlessSeconds">規則が無くなってから、決着が付かなければ引き分けになるまでの時間 [s]。</param>
public sealed record OfficialSpec(CrowdLook? Look = null, float Distance = 2f, float LawlessSeconds = 120f)
{
    public OfficialSpec Validate()
    {
        Look?.Validate("主審");
        return Distance is >= 1.5f and <= 5f && LawlessSeconds is > 0f and <= 600f
            ? this : throw new ArgumentException("主審の distance は 1.5〜5 m、lawlessSeconds は 0 より大きく 600 秒までです。");
    }
}

/// <summary>主審の合図 1 つ（<see cref="BoxingGame.RecentOfficialCalls"/>）。<paramref name="Word"/> は言葉の id（<see cref="Audio.OfficialWhistle"/>）、<paramref name="For"/> は旗を示した側（両旗なら null）。</summary>
public sealed record OfficialCall(string Word, Fighter? For, float Time);
