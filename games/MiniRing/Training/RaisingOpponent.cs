using System.Numerics;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Training;

/// <summary>
/// 出ばなの稽古の相手: 中段で待ち、<see cref="StartSeconds"/> 後から、試合と同じ間合いと踏み込みで面を振りかぶって打ってくる（<see cref="SwingOpponent.Raise"/>）。
/// 技は教科書の面（<c>flow-men</c>）で、守らない。打ち損じても休んでまた振りかぶる。種は固定で、同じ試し切りは同じになる。
/// </summary>
public sealed class RaisingOpponent : IFighterControl
{
    /// <summary>構えが落ち着いてから振りかぶるまでの時間 [s]。</summary>
    private const float StartSeconds = 1.6f;

    /// <summary>打った後、次に振りかぶるまでの休み [s]。</summary>
    private const float RestSeconds = 1.2f;

    private readonly SwordsmanBot _bot;
    private float _time;

    public RaisingOpponent(WeaponKind weapon)
    {
        var arm = FlowForms.BaseArmReach;
        var style = WeaponCatalog.Textbook(weapon);
        var men = FormSwordsman.Techniques(weapon, arm).First(t => t.Name == "flow-men");
        _bot = new SwordsmanBot([men], FormSwordsman.Guard(weapon), 1, SwordStance.Rate, rest: RestSeconds, tuning: FighterTuning.Default,
            defense: SwordDefense.None, bladeLength: FormSwordsman.BladeLength(weapon, arm), spacing: FormSwordsman.Spacing(weapon), aim: style.Aim)
        {
            Clearance = style.Clearance,
            Pacing = style.Pacing,
            Feet = style.Feet,
            Lunge = style.Lunge,
            RearLength = FormSwordsman.RearLength(weapon, arm),
        };
    }

    /// <summary>面を振っている最中か（振りかぶりから戻りまで）。</summary>
    public bool Striking => _bot.Striking;

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        _time += dt;
        var waiting = _time < StartSeconds;
        if (waiting) { _bot.HoldThisFrame(); }
        var command = _bot.Read(sense, dt);
        return waiting ? command with { MoveWorld = Vector3.Zero } : command;
    }
}
