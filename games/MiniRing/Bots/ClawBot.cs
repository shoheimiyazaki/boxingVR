using System.Numerics;
using MiniRing.Weapons;

namespace MiniRing.Bots;

/// <summary>刃が届く位置に近づき、見えている部位を通る切断面を順に選ぶ。</summary>
internal sealed class ClawBot(BotStats stats)
{
    private readonly ClawMotion[] _arms = [new(), new()];
    private int _strokeCount;

    /// <summary>どちらかの鎌を振っている最中か（観戦・集計用）。</summary>
    internal bool Swinging => _arms[0].Active || _arms[1].Active;

    /// <summary>狙いごとに溜まった重み（首・腕・胴。<see cref="BotStyle.ClawAimNeck"/>）。</summary>
    private readonly float[] _aimCredit = new float[4];

    /// <summary>次の斬り払いの狙い（0 首・1 腕・2 胴）。斬り始めた後に次を決める。</summary>
    private int _nextAim = -1;

    /// <summary>両腕の鎌が構えに戻ってからの時間 [s]（<see cref="BotStyle.ClawRest"/>）。</summary>
    private float _idle = float.PositiveInfinity;

    /// <summary>引き斬りの割合の溜まり（<see cref="BotStyle.ClawDraw"/>）。</summary>
    private float _drawCredit;

    /// <summary>次の振りを引き斬りにするか（斬り始めた後に次を決める）。null はまだ決めていない。</summary>
    private bool? _nextDraw;

    /// <summary>円柱を断つ経路の割合の溜まり（<see cref="BotStyle.ClawCut"/>）。</summary>
    private float _cutCredit;

    private bool? _nextCut;

    public FighterCommand Read(FighterCommand basis, in FighterSense sense, float dt, BotStyle style)
    {
        // 倒れた相手（攻めてよい試合）も、立っている相手と同じ振りで斬る。違うのは狙う点・間合い・沈みの値だけ。
        var ground = style.ClawGround >= 0.5f && GroundStrike.Applies(sense);
        var prey = sense.OpponentAlive || ground;
        if (_nextAim < 0)
        {
            _nextAim = NextAim(style);
        }

        var aim = Aim(sense, _nextAim) + new Vector3(0f, style.ClawAimLift * sense.ArmReach, 0f) + (sense.OpponentVelocity * style.ClawLead);
        var to = (ground ? aim : sense.OpponentChest) - sense.Self.Origin;
        to.Y = 0f;
        var distance = to.Length();
        var forward = distance > 0.001f ? to / distance : sense.Self.Forward;
        var range = sense.ArmReach + ClawSegment.Length * (ground ? style.ClawGroundReach : style.ClawReach);
        var occupied = _arms[0].Active || _arms[1].Active;
        _idle = occupied ? 0f : _idle + dt;
        var kick = basis.LeftLeg is not null || basis.RightLeg is not null;
        // 左右を交互に振る。片方の鎌を失っていれば（腕ごと落ちた）、残った方だけで振る。
        var (hasLeft, hasRight) = (sense.BladeGrip(Hand.Left) is not null, sense.BladeGrip(Hand.Right) is not null);
        var side = hasLeft != hasRight ? (hasLeft ? Hand.Left : Hand.Right) : (_strokeCount & 1) == 0 ? Hand.Right : Hand.Left;
        // 重ねる振り: 次に振る腕が空いていて、もう片方の振りの残りが ClawOverlap を切ったら始める（0 なら両腕が構えへ戻ってから）。
        var free = !occupied || (!_arms[(int)side].Active && _arms[1 - (int)side].Remaining < style.ClawOverlap);
        var ready = style.Attacks && free && !kick && prey && distance < range + 0.10f + (style.ClawEarly * sense.ArmReach) && (occupied || _idle >= style.ClawRest);
        _nextDraw ??= NextDraw(style);
        _nextCut ??= NextCut(style);
        // 円柱の軸は相手の体の軸（胸 → 頭）。首・腕・胴のどれを狙っても同じ軸の取り方。
        var bodyAxis = sense.OpponentHead - sense.OpponentChest;
        ClawCylinder? cylinder = bodyAxis.LengthSquared() > 1e-6f ? new ClawCylinder(Vector3.Normalize(bodyAxis), style.ClawCutPoint, style.ClawCutAfter) : null;
        var track = style.ClawTrack >= 0.5f;
        var left = Swing(Hand.Left, sense);
        var right = Swing(Hand.Right, sense);
        if (ready)
        {
            _aims[(int)side] = _nextAim;
            _draws[(int)side] = _nextDraw.Value;
            _cuts[(int)side] = _nextCut.Value;
            _strokeCount++;
            _nextAim = NextAim(style);
            _nextDraw = NextDraw(style);
            _nextCut = NextCut(style);
            stats.ComboStarted("claw-sweep");
        }

        // 引き手: 振っていない側の手を、振っている腕の拍子と逆に前後させる。体を振りに使う教育の値（左右を重ねる ClawOverlap と合わせると、重なりの始めと終わりで引き手の目標が飛ぶ。今の教育では合わせていない）。
        if (style.ClawPull > 0f)
        {
            var pull = style.ClawPull * sense.ArmReach;
            left = !_arms[0].Active ? left with { TargetLocal = left.TargetLocal - (Vector3.UnitZ * (pull * _arms[1].Swing)) } : left;
            right = !_arms[1].Active ? right with { TargetLocal = right.TargetLocal - (Vector3.UnitZ * (pull * _arms[0].Swing)) } : right;
        }

        HandCommand Swing(Hand hand, in FighterSense s)
        {
            var arm = _arms[(int)hand];
            // 溜めの間に合わせ直す狙いは、その腕が振り始めた時に選んだ狙い（次の狙いに変わらない）。
            var again = track && arm.Loading;
            var target = again ? aim + Aim(s, _aims[(int)hand]) - Aim(s, _nextAim) : aim;
            // 技の形（引き斬り・円柱を断つ経路）も振り始めに決めた物のまま。
            var draw = again ? _draws[(int)hand] : _nextDraw.Value;
            var cut = again ? _cuts[(int)hand] : _nextCut.Value;
            return arm.Read(hand, ready && side == hand, true, s, target, dt, style.ClawDriveSeconds, style.ClawWindup, draw, cut ? cylinder : null, style.ClawLoad, style.ClawRecover, track, style.ClawFloorGap);
        }

        var driving = _arms[0].Driving || _arms[1].Driving;
        left = _arms[0].Driving ? left with { Spring = style.ClawSpring } : left;
        right = _arms[1].Driving ? right with { Spring = style.ClawSpring } : right;
        return basis with
        {
            Left = left,
            Right = right,
            FaceDirection = forward,
            TwistBias = kick ? basis.TwistBias : 0f,
            MoveWorld = style.Attacks && prey && !kick
                ? Walk(occupied || ready ? style.ClawChase : 1f)
                : style.Attacks ? Vector3.Zero : basis.MoveWorld,
            Step = kick ? Vector3.Zero : driving ? forward * style.ClawStep : style.Attacks && prey && distance > range ? forward * style.ClawDash : Vector3.Zero,
            HeadOffset = ground ? new Vector3(0f, -sense.ArmReach * style.ClawGroundSink, 0f) : Stance(sense.ArmReach),
        };

        // 間合いへ詰める（近すぎれば下がる）歩みと、届く間合いで横へ回る歩み。
        Vector3 Walk(float share)
        {
            var walk = forward * (share * Math.Clamp((distance - range * 0.85f) / (range * 0.28f), -style.ClawBack, 1f));
            if (style.ClawCircle > 0f && distance < range * 1.2f)
            {
                walk += Vector3.Cross(Vector3.UnitY, forward) * (style.ClawCircle * side.LocalSide());
            }

            return walk;
        }
    }

    /// <summary>腕ごとの、いまの振りの狙い（<see cref="Aim"/> の番号）。</summary>
    private readonly int[] _aims = new int[2];

    /// <summary>腕ごとの、いまの振りの形（引き斬りか・円柱を断つ経路か）。</summary>
    private readonly bool[] _draws = new bool[2];

    private readonly bool[] _cuts = new bool[2];

    /// <summary>
    /// 次の狙いを重みの比で選ぶ（重み付きの順番回し: 各狙いに重みを足し、いちばん溜まった狙いを選んで合計を引く。乱数を使わない）。
    /// 重みが全部 1 なら 0 → 1 → 2 の繰り返し（等しいときは前の狙い）。
    /// </summary>
    internal int NextAim(BotStyle style)
    {
        Span<float> w = [style.ClawAimNeck, style.ClawAimArm, style.ClawAimTorso, style.ClawAimLeg];
        var total = w[0] + w[1] + w[2] + w[3];
        if (!(total > 0f))
        {
            w[0] = w[1] = w[2] = 1f;
            w[3] = 0f;
            total = 3f;
        }

        var best = -1;
        for (var i = 0; i < w.Length; i++)
        {
            _aimCredit[i] += w[i];
            best = w[i] > 0f && (best < 0 || _aimCredit[i] > _aimCredit[best]) ? i : best;
        }

        _aimCredit[best] -= total;
        return best;
    }

    /// <summary>次の振りを引き斬りにするか: 割合を足して 1 に届いたら引き斬り（割合 0 なら決してしない、1 なら毎回）。</summary>
    internal bool NextDraw(BotStyle style)
    {
        _drawCredit += Math.Clamp(style.ClawDraw, 0f, 1f);
        if (_drawCredit < 1f - 1e-6f)
        {
            return false;
        }

        _drawCredit -= 1f;
        return true;
    }

    /// <summary>次の振りを円柱を断つ経路にするか（<see cref="NextDraw"/> と同じ、割合を足して 1 に届いたら）。</summary>
    internal bool NextCut(BotStyle style)
    {
        _cutCredit += Math.Clamp(style.ClawCut, 0f, 1f);
        if (_cutCredit < 1f - 1e-6f)
        {
            return false;
        }

        _cutCredit -= 1f;
        return true;
    }

    internal static Vector3 Stance(float reach) => new(0f, -reach * 0.05f, 0f);

    internal static Vector3 Aim(in FighterSense sense, int stroke) => stroke switch
    {
        3 => sense.OpponentTargets?.Point(AimGoal.Shin, sense.Self.Origin) ?? (sense.OpponentBody == default ? sense.OpponentChest : sense.OpponentBody.Pelvis),
        0 => sense.OpponentTargets?.Point(AimGoal.NeckSeam, sense.Self.Origin) ?? Vector3.Lerp(sense.OpponentChest, sense.OpponentHead, 0.57f),
        1 => sense.OpponentTargets?.Point(AimGoal.GuardArm, sense.Self.Origin) ?? sense.OpponentChest,
        _ => sense.OpponentTargets?.Point(AimGoal.TorsoSeam, sense.Self.Origin)
            ?? (sense.OpponentBody == default ? sense.OpponentChest : Vector3.Lerp(sense.OpponentBody.Pelvis, sense.OpponentChest, 0.60f)),
    };
}
