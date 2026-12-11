using System.Numerics;

namespace MiniRing.Training;

/// <summary>
/// ミットを持つトレーナーの動き（docs/plans/BOXER_TRAINING_PLAN.md T2）。値は腕の長さに対する割合と秒。
/// </summary>
/// <param name="CallSeconds">1 回の呼び（ミットを構えて打たせる）と返しを合わせた周期 [s]。</param>
/// <param name="ReturnSeconds">周期の終わりの、返しの拳の時間 [s]（出して戻す）。実戦の拳（0.3〜0.5 s）より遅い「見せる」返し。</param>
/// <param name="ReturnShare">返しの時間のうち、出す側の割合（残りで構えへ戻す）。</param>
/// <param name="Forward">ミットを構える前への出し [腕の長さ]（構えの拳から）。</param>
/// <param name="Inward">ミットを顔の前へ寄せる量 [腕の長さ]（構えの拳から内へ）。</param>
/// <param name="Through">返しの拳が相手の頭の先へ抜ける量 [m]（当てて止めるのでなく、かわさなければ頭に届く）。</param>
/// <param name="StepIn">返しを出す間の踏み込みの強さ（移動の指令の長さ 0..1、出す半分で出て戻す半分で下がる）: 練習生はミットへの間合いに立つので、トレーナーは半歩出ないと頭に届かない。</param>
public sealed record MittSpec(float CallSeconds = 2.6f, float ReturnSeconds = 1.2f, float ReturnShare = 0.5f, float Forward = 0.3f, float Inward = 0.08f, float Through = 0.08f, float StepIn = 1f)
{
    public static MittSpec Default { get; } = new();

    public MittSpec Validated()
    {
        if (!(CallSeconds > 0f) || !(ReturnSeconds > 0f) || ReturnSeconds >= CallSeconds || !(ReturnShare is > 0f and < 1f))
        {
            throw new ArgumentException("ミットの周期は正、返しの時間は周期より短く、出す割合は 0〜1 の間にしてください。");
        }

        return this;
    }
}

/// <summary>
/// ミットを持つトレーナー（赤の席）。指令は <see cref="FighterCommand"/> の目標だけ（両手の目標・顔の向き）で、体はバネで追う（CLAUDE.md §1.1）:
/// 周期の大半は両手（ミットの代わりのグローブ: DEBT）を顔の前へ構えて打たせ、周期の終わりに片手で練習生の頭へゆっくり返しを出す（左右交互）。
/// 返しの経路は構え → 相手の頭の先 → 構えの最小躍度（拳の経路と同じ形）。呼ぶ型は練習生の予定（<see cref="BagRound"/>）が決め、トレーナーはそれを見せるだけ。
/// 時計は指令の回数 × dt だけ（決定的）。
/// </summary>
public sealed class MittTrainerControl(MittSpec? spec = null) : IFighterControl
{
    private readonly MittSpec _spec = (spec ?? MittSpec.Default).Validated();
    private float _clock;
    private float _stepDrive;

    public MittSpec Spec => _spec;

    /// <summary>始めからの時間 [s]。</summary>
    public float Clock => _clock;

    /// <summary>今の周期の番号（0 から）。</summary>
    public int Cycle => (int)MathF.Floor(_clock / _spec.CallSeconds);

    /// <summary>今の周期の中の時刻 [s]。</summary>
    private float Phase => _clock - (Cycle * _spec.CallSeconds);

    /// <summary>返しを出しているか。</summary>
    public bool Returning => Phase >= _spec.CallSeconds - _spec.ReturnSeconds;

    /// <summary>返しを出す手（周期ごとに左右交互）。</summary>
    public Hand ReturnHand => Cycle % 2 == 0 ? Hand.Left : Hand.Right;

    /// <summary>出し始めた返しの数（今出している分を含む）。</summary>
    public int ReturnsThrown => Cycle + (Returning ? 1 : 0);

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        _clock += dt;
        var reach = sense.ArmReach;
        _stepDrive = 0f;
        var left = Mitt(Hand.Left, reach);
        var right = Mitt(Hand.Right, reach);
        if (Returning && sense.OpponentHead != default)
        {
            var hand = ReturnHand;
            var start = hand == Hand.Left ? left : right;
            var head = sense.Self.WorldToLocal(sense.OpponentHead);
            var line = head - start;
            var through = head + (line.LengthSquared() > 1e-8f ? Vector3.Normalize(line) * _spec.Through : Vector3.Zero);
            var t = (Phase - (_spec.CallSeconds - _spec.ReturnSeconds)) / _spec.ReturnSeconds;
            var reachOut = t < _spec.ReturnShare
                ? PunchPath.MinimumJerk(t / _spec.ReturnShare)
                : 1f - PunchPath.MinimumJerk((t - _spec.ReturnShare) / (1f - _spec.ReturnShare));
            // 出す半分で半歩出て、戻す半分で同じだけ下がる（出たままだと返しのたびに詰め、練習生をロープへ押し込んだ）。
            _stepDrive = t < _spec.ReturnShare ? MathF.Sin(MathF.PI * t / _spec.ReturnShare) : -MathF.Sin(MathF.PI * (t - _spec.ReturnShare) / (1f - _spec.ReturnShare));
            var target = Vector3.Lerp(start, through, reachOut);
            if (hand == Hand.Left)
            {
                left = target;
            }
            else
            {
                right = target;
            }
        }

        var face = sense.OpponentHead != default ? sense.OpponentHead - sense.Self.Origin : sense.OpponentChest - sense.Self.Origin;
        var toward = (sense.OpponentChest - sense.Self.Origin) with { Y = 0f };
        var move = Returning && toward.LengthSquared() > 1e-6f ? Vector3.Normalize(toward) * (_spec.StepIn * _stepDrive) : Vector3.Zero;
        return new FighterCommand(move, face, new HandCommand(left, false), new HandCommand(right, false));
    }

    /// <summary>ミットを構える点（体フレームのローカル）: 構えの拳から前へ・顔の前へ寄せる。</summary>
    public Vector3 Mitt(Hand hand, float reach) =>
        AiControl.Guard(hand, reach) + (new Vector3(-hand.LocalSide() * _spec.Inward, 0.05f, _spec.Forward) * reach);
}
