using System.Numerics;
using MiniRing.Bots;

namespace MiniRing;

/// <summary>
/// 意図操作の蹴りと肘（docs/INTENT_CONTROL.md「技の選び方」）。スタイルが蹴り・肘の好み（<see cref="BotStyle.KickWeights"/>・<see cref="BotStyle.LeadKickWeights"/>・
/// <see cref="BotStyle.ElbowWeights"/>）を持つ選手だけが出す。拳と同じ物差しの点で比べ、合えば拳の代わりに出す。経路はボットと同じ <see cref="KickSpec"/>・<see cref="ElbowSpec"/>。
/// </summary>
internal sealed class LimbStrikes(BotStyle style)
{
    /// <summary>間合いのずれを許す幅 [腕の長さ]（蹴り・肘の <c>Standoff</c> からのずれ）。</summary>
    private const float RangeWidth = 0.3f;

    /// <summary>
    /// 届く間合いより遠い側で許す幅 [腕の長さ]。蹴り・肘は出し切る形なので、遠いと空を切るだけ（近い側は、当たる所が膝・腿・前腕へ寄るだけで届く）。
    /// 両側とも 0.3 では遠い蹴りの空振りが増え、0.18 では空手の蹴りがほとんど出なかった。肘は届く余りが無いので半分（0.3・0.24 では肘の当たりが 7 %・3 %）。
    /// </summary>
    private const float KickFarWidth = 0.24f, ElbowFarWidth = 0.12f;

    /// <summary>まっすぐ伸ばす蹴り（前蹴り）の遠い側の幅: 弧の蹴りと違い、遠くても線の上にいる相手へ体ごと届く（空手の前蹴りは遠い間合いから出しても 45 % が当たっていた）。</summary>
    private const float StraightFarWidth = 0.5f;

    /// <summary>弧の大きさ [0..1]（横から回す蹴りほど 1）。人の手本から作った蹴りは <see cref="KickSpec.Lateral"/> がどれも同じ値なので、前蹴りだけは手作りの経路の値で読む。</summary>
    private static float ArcOf(in KickSpec spec) => (spec.Technique == KickTechnique.Front ? KickSpec.HandmadeFront.Lateral : spec.Lateral) / 0.85f;

    /// <summary>遠い側で許す幅: 膝は脚を伸ばさないので肘と同じ。</summary>
    private static float FarWidthOf(in KickSpec spec, float arc) => spec.Technique == KickTechnique.Knee ? ElbowFarWidth : float.Lerp(StraightFarWidth, KickFarWidth, MathF.Min(1f, arc));

    /// <summary>拳が届く胸と胸の間合い [腕の長さ]: 腕を伸ばした長さ ＋ 肩の前への出。これより遠いほど拳の点を下げる（蹴りと比べるときだけ）。</summary>
    private const float FistRange = 1.1f;

    /// <summary>
    /// 蹴り・肘の好み（<see cref="BotStyle.KickRate"/> 0.4〜0.75）に足す底上げ。蹴る流派なら、間合いの合う蹴りが 1 本目の拳を少し上回る大きさ
    /// （空手の強は前蹴りから、という今までの操作を保つ）。2 本目からは新しさで拳と入れ替わる。
    /// </summary>
    private const float LikingFloor = 1f;

    private readonly float _topKick = MathF.Max(Top(style.KickWeights), Top(style.LeadKickWeights));
    private readonly float _topElbow = Top(style.ElbowWeights);
    private KickSpec? _kick;
    private ElbowSpec? _elbow;
    private Hand _side;
    private Vector3 _aim;
    private float _time, _length;

    private static float Top<T>(IReadOnlyDictionary<T, float> weights) where T : struct, Enum => weights.Count == 0 ? 0f : weights.Values.Max();

    public bool Active => _kick is not null || _elbow is not null;

    /// <summary>次の技を出せない間か: 当てて脚・肘を戻し始めるまで。戻している間は、もう次の拳を打てる。</summary>
    public bool Busy => Active && _time < _length * ReturnShare;

    /// <summary>当て終わって戻しに入る時の、技の長さに対する割合（当てる時 <see cref="KickSpec.ContactShare"/> と終わりの真ん中あたり）。</summary>
    private const float ReturnShare = 0.75f;

    public void Cancel() => (_kick, _elbow) = (null, null);

    /// <summary>
    /// 拳（点 <paramref name="fist"/>）より合う蹴り・肘があれば返す（まだ出さない: <see cref="Start"/>）。弱は前の手足、強は後ろの手足（肘は強だけ: 弱は速い拳のまま）。
    /// 横 = 弧を描く技、前 = まっすぐ・振り下ろす技、後ろ = 背を向ける技・突き上げる技。
    /// </summary>
    public Strike? Choose(in FighterSense sense, Vector2 way, bool heavy, float fist, ChoiceMemory memory)
    {
        var gap = Vector3.Distance(sense.OpponentChest, sense.Self.Origin) / MathF.Max(1e-4f, sense.ArmReach);
        var side = heavy ? (style.Lead == Hand.Left ? Hand.Right : Hand.Left) : style.Lead;
        var top = fist * Fit(MathF.Max(0f, gap - FistRange), RangeWidth);
        (KickTechnique? Kick, ElbowTechnique? Elbow) best = default;
        if (style.KickRate > 0f && _topKick > 0f)
        {
            foreach (var (kind, weight) in (heavy ? style.KickWeights : style.LeadKickWeights).OrderBy(p => p.Key))
            {
                var spec = KickSpec.Of(kind);
                var arc = ArcOf(spec);
                var toward = MathF.Abs(way.X) > MathF.Abs(way.Y) ? arc : way.Y > 0f ? 1f - arc : way.Y < 0f ? MathF.Max(0f, -spec.Spin) / 2.6f : 1f;
                var score = Score(weight / _topKick, style.KickRate, gap - spec.StandoffFor(side, style.Lead), FarWidthOf(spec, arc), toward) * memory.Fresh(NameOf(kind, heavy));
                if (score > top) { (top, best) = (score, (kind, null)); }
            }
        }

        if (heavy && style.ElbowRate > 0f && _topElbow > 0f)
        {
            foreach (var (kind, weight) in style.ElbowWeights.OrderBy(p => p.Key))
            {
                var spec = ElbowSpec.Of(kind);
                var through = Vector3.Normalize(spec.Through); // 当ててから振り抜く向き
                var toward = MathF.Abs(way.X) > MathF.Abs(way.Y) ? MathF.Abs(through.X) : way.Y > 0f ? MathF.Max(0f, -through.Y) : way.Y < 0f ? MathF.Max(0f, through.Y) : 1f;
                var score = Score(weight / _topElbow, style.ElbowRate, gap - spec.Standoff, ElbowFarWidth, toward) * memory.Fresh(NameOf(kind));
                if (score > top) { (top, best) = (score, (null, kind)); }
            }
        }

        return best is (null, null) ? null : new Strike(best.Kick, best.Elbow, side, heavy);
    }

    /// <summary>後ろ足の前蹴り（点で選ばず、蹴りのキーで直に出すとき）。</summary>
    public Strike FrontKick => new(KickTechnique.Front, null, style.Lead == Hand.Left ? Hand.Right : Hand.Left, Rear: true);

    /// <summary>選んだ蹴り・肘を始めて、その名前を返す（狙いは始める瞬間の相手で決める）。</summary>
    public string Start(in Strike strike, in FighterSense sense, ChoiceMemory memory)
    {
        Cancel(); // 戻しに入っていた前の脚・肘は、新しい技に替わる
        (_side, _time) = (strike.Side, 0f);
        string name;
        if (strike.Kick is { } kick)
        {
            var spec = KickSpec.Of(kick);
            _kick = spec;
            _aim = spec.AimWorld(sense);
            _length = spec.SecondsFor(_side, style.Lead) ?? spec.Duration;
            name = NameOf(kick, strike.Rear);
        }
        else
        {
            var elbow = ElbowSpec.Of(strike.Elbow!.Value);
            _elbow = elbow;
            _length = elbow.Duration;
            name = NameOf(elbow.Technique);
        }

        memory.Note(name);
        return name;
    }

    /// <summary>選んだ蹴り（<c>Kick</c>）か肘（<c>Elbow</c>）と、出す側。</summary>
    internal readonly record struct Strike(KickTechnique? Kick, ElbowTechnique? Elbow, Hand Side, bool Rear);

    private static string NameOf(KickTechnique kick, bool rear) => (rear ? "kick-" : "lead-kick-") + kick;

    private static string NameOf(ElbowTechnique elbow) => "elbow-" + elbow;

    private static float Fit(float off, float width) => 1f / (1f + (off / width * (off / width)));

    /// <summary>好み（一覧の最大との比の平方根）× 蹴り・肘をどれだけ使う流派か × 間合い × 方向。</summary>
    private static float Score(float share, float rate, float off, float far, float toward)
        => MathF.Sqrt(share) * (LikingFloor + rate) * Fit(off, off > 0f ? far : RangeWidth) * float.Lerp(0.2f, 1f, Math.Clamp(toward, 0f, 1f));

    /// <summary>構えの指令 <paramref name="command"/> に、出している蹴り・肘を重ねる。</summary>
    public FighterCommand Read(in FighterCommand command, in FighterSense sense, float dt)
    {
        var reach = sense.ArmReach;
        var result = command;
        if (_kick is { } kick)
        {
            var face = command.FaceDirection;
            if (kick.Rotates)
            {
                face = Vector3.Transform(face, Quaternion.CreateFromAxisAngle(Vector3.UnitY, kick.FaceYaw(_side, _time, _length)));
            }

            var rest = new Vector3(_side.LocalSide() * 0.2f, -1.4f, 0f) * reach;
            var leg = kick.Evaluate(_side, _time, _length, rest, sense.Self.WorldToLocal(_aim), reach, sense.SelfLeg(_side), style.Lead);
            // 体重を軸足へ乗せる頭の寄せ（ボットの KickLean と同じ値。脚を上げきるまでに満ちる）。
            var lean = new Vector3(style.Lead.LocalSide() * style.KickLeanSide, 0f, style.KickLeanForward) * (reach * Math.Clamp(_time / (KickSpec.ChamberShare * _length), 0f, 1f));
            result = command with
            {
                FaceDirection = face,
                TwistBias = command.TwistBias + (kick.Turns ? kick.TorsoTwist(_side, _time, _length) : 0f),
                HeadOffset = command.HeadOffset + lean,
                LeftLeg = _side == Hand.Left ? leg : null,
                RightLeg = _side == Hand.Right ? leg : null,
            };
        }
        else if (_elbow is { } elbow)
        {
            if (_time < _length * ElbowSpec.ContactShare) { _aim = elbow.AimWorld(sense); } // 当たるまでは相手の動きを追う（ボットと同じ）
            var hand = TechniqueExecution.Elbow(elbow, _side, _time, _length, command.For(_side).TargetLocal, sense.Self.WorldToLocal(_aim), reach);
            var move = command.MoveWorld + (command.FaceDirection with { Y = 0f } is var ahead && ahead.LengthSquared() > 1e-6f
                ? Vector3.Normalize(ahead) * elbow.StepEnvelope(_time, _length) : Vector3.Zero);
            result = command with
            {
                MoveWorld = move.LengthSquared() > 1f ? Vector3.Normalize(move) : move,
                TwistBias = command.TwistBias + elbow.TorsoTwist(_side, _time, _length),
                HeadOffset = command.HeadOffset + elbow.HeadShift(_side, _time, _length, reach),
                Left = _side == Hand.Left ? hand : command.Left,
                Right = _side == Hand.Right ? hand : command.Right,
            };
        }

        _time += dt;
        if (_time >= _length) { Cancel(); }
        return result;
    }
}
