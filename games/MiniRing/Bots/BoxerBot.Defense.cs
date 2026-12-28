using System.Numerics;

namespace MiniRing.Bots;

/// <summary>守り: 来る拳の読み・守りの選び方と経路・守りの間の手。</summary>
public sealed partial class BoxerBot
{
    // ── 守り ──

    /// <summary>相手の拳それぞれについて、自分の頭か胴へ向かってくるかを見る。反応時間だけ続いたら守りを選ぶ。</summary>
    private void UpdateThreats(in FighterSense sense, float dt)
    {
        var reach = sense.ArmReach;
        var head = sense.SelfHead == default ? sense.Self.Origin + new Vector3(0f, 0.3f * reach, 0f) : sense.SelfHead;
        var body = sense.Self.Origin - new Vector3(0f, 0.3f * reach, 0f);
        var a = Style.Anticipation;
        var minSpeed = (MinThreatSpeed + ((CueThreatSpeed - MinThreatSpeed) * a)) * reach;
        var horizon = ThreatHorizon + ((CueHorizon - ThreatHorizon) * a);
        foreach (var hand in Hands)
        {
            // 拳の速度から相手の体の動き（歩き・踏み込み）を引いた「腕の動き」で見る。
            var seen = sense.Opponent(hand);
            var glove = seen with { Velocity = seen.Velocity - sense.OpponentVelocity };
            var track = _threats[(int)hand];
            var toBody = false;
            var seenComing = seen.Position != default
                && (Approaching(glove, head, body, reach, minSpeed, horizon, out toBody) || WindingUp(glove, head, body, sense.OpponentChest, reach, a, out toBody));
            if (seenComing && _defense != Defense.None && Memory is not null)
            {
                // 守りの間に実際に向かってきた拳の種類（予測した種類で覚えると、外れた予測の結果を別の組に付けてしまう。レビュー指摘）。
                _defenseSeenKind = Classify(sense.Self.InverseRotate(glove.Velocity), toBody);
            }

            if (!seenComing)
            {
                var gap = track.Gap + dt;
                _threats[(int)hand] = track.Time > 0f && gap <= ThreatGap ? track with { Gap = gap } : new ThreatTrack();
                continue;
            }

            track = track with { Time = track.Time + dt, Gap = 0f };
            // 守りの最中・組み付き中は決めずにおく（終わってからまだ来ていれば、そのとき決める）。
            // 届かない拳は避けない（避ける動きで間合いを崩して、かえって打たれる）。ただし決めずにおき、毎回見直す:
            // 振りかぶりの時点では届かなくても、相手が踏み込めば届く（レビュー指摘: 見送った拳を二度と見ていなかった）。
            if (!track.Decided && track.Time >= Style.ReactionTime && _defense == Defense.None && !Grappling && !OutOfReach(sense, head))
            {
                track = track with { Decided = true };
                if (Draw("defense-rate", Style.DefenseRate) < Style.DefenseRate)
                {
                    var kind = Classify(sense.Self.InverseRotate(glove.Velocity), toBody);
                    var gloveLocal = sense.Self.WorldToLocal(glove.Position);
                    var defense = _forcedDefense ?? Choose(kind);
                    StartDefense(defense, kind, SideFor(defense, kind, hand, gloveLocal.X >= 0f ? -1f : 1f));
                }
            }

            _threats[(int)hand] = track;
        }
    }

    /// <summary>
    /// 振りかぶり（読み）: 頭の届く範囲にある拳が、相手の体に対して速く動いた（どの向きでも）。
    /// 読む度合い <paramref name="anticipation"/> が低いほど速い動きでないと合図にしない（0 では実質見ない）。
    /// </summary>
    private static bool WindingUp(GloveSense glove, Vector3 head, Vector3 body, Vector3 ownerChest, float reach, float anticipation, out bool toBody)
    {
        toBody = glove.Position.Y < (head.Y + body.Y) * 0.5f;
        if (anticipation <= 0f)
        {
            return false;
        }

        var cueSpeed = (WindupCueSpeed + (3.575f * (1f - anticipation))) * reach;
        var r = head - glove.Position;
        var speed = glove.Velocity.Length();
        // 引き戻す拳（相手自身の胸へまっすぐ戻る）は合図にしない。振りかぶりは横・下へ開くので残る。頭から離れるかどうかでは
        // 見分けられない: フックの振りかぶりも頭から斜めに離れる（余弦 −0.6 前後。防御ドリル D1 の計測）。
        // レビュー指摘: 引き戻しを合図にすると追跡が切れず、同じ手の 2 発目に守りの判断が入らなかった。
        var home = ownerChest - glove.Position;
        var retracting = Vector3.Dot(glove.Velocity, home) > 0.7f * speed * home.Length();
        return r.Length() < (1f + (0.3f * anticipation)) * reach && speed > cueSpeed && !retracting;
    }

    /// <summary>
    /// 届かない拳か: 相手の肩（胸の少し上）から自分の頭までが、腕の長さ × <see cref="BotStyle.EvadeReach"/> より遠い。
    /// 0 なら見ない（来る拳は全部避ける）。回避編 E2: 拳の届かない間合いで避けると、避けない受け手の 2〜3 倍打たれた。
    /// </summary>
    private bool OutOfReach(in FighterSense sense, Vector3 head)
    {
        if (Style.EvadeReach <= 0f)
        {
            return false;
        }

        // 相手の両肩から自分のあごまで（ReachGap）。頭の位置は見え方を通した値を渡されても、あごは体の目印から取る。
        var reach = sense.OpponentArmReach > 0f ? sense.OpponentArmReach : sense.ArmReach;
        return ReachGap.FromOpponent(sense with { SelfHead = head }) > Style.EvadeReach * reach;
    }

    /// <summary>拳が速く近づいてきていて、まもなく頭か胴の近くを通るか。</summary>
    private static bool Approaching(GloveSense glove, Vector3 head, Vector3 body, float reach, float minSpeed, float horizon, out bool toBody)
    {
        toBody = false;
        var speed = glove.Velocity.Length();
        if (speed < minSpeed)
        {
            return false;
        }

        var heading = glove.Velocity / speed;
        var best = float.MaxValue;
        foreach (var (target, isBody) in new[] { (head, false), (body, true) })
        {
            var r = target - glove.Position;
            var distance = r.Length();
            var closing = Vector3.Dot(glove.Velocity, r) / MathF.Max(distance, 1e-4f);
            if (closing < minSpeed || distance / closing > horizon)
            {
                continue;
            }

            var miss = (r - (heading * Vector3.Dot(r, heading))).Length();
            var score = MathF.Min(miss, distance);
            if (score < 0.45f * reach && score < best)
            {
                best = score;
                toBody = isBody;
            }
        }

        if (best < float.MaxValue)
        {
            return true;
        }

        // 横から回り込む拳（フック）: まっすぐ外挿すると頭を外れるので上の判定では見えない。頭（胴）の届く範囲で、
        // その高さのまま水平に頭の方へ振られていれば「来る」と見る（防御ドリル D1: フックを 1 度も見つけられなかった）。
        foreach (var (target, isBody) in new[] { (head, false), (body, true) })
        {
            var r = target - glove.Position;
            var flatR = r with { Y = 0f };
            var flatV = glove.Velocity with { Y = 0f };
            var lateralSpeed = flatV.Length();
            if (r.Length() > reach || MathF.Abs(r.Y) > 0.45f * reach || lateralSpeed < minSpeed
                || Vector3.Dot(flatV, flatR) < 0.2f * lateralSpeed * flatR.Length())
            {
                continue;
            }

            toBody = isBody;
            return true;
        }

        return false;
    }

    /// <summary>技の拳の種類（打つ側が知っている種類。経路の形から: 胴打ち・横から（フック）・下から（アッパー）・まっすぐ）。</summary>
    internal static PunchKind KindOf(Technique technique)
    {
        // 技の種類は技の番号で決まるもので、スタイルが磨いた値（Style.Punches）で変わってはいけない（守りの選び方・合図・ドリルが使う）ので、
        // 既定の技表（PunchBook.Default）の値で決める。
        var spec = PunchBook.Default.Of(technique);
        return spec.ToBody ? PunchKind.Body : spec.Lateral >= 0.5f ? PunchKind.Hook : spec.Low >= 0.5f ? PunchKind.Uppercut : PunchKind.Straight;
    }

    /// <summary>拳の速度（自分のフレーム）から種類を見分ける: 上向きが強ければアッパー、横向きが強ければフック、ほかはストレート。</summary>
    internal static PunchKind Classify(Vector3 localVelocity, bool toBody)
    {
        if (toBody)
        {
            return PunchKind.Body;
        }

        var v = localVelocity;
        // 振りかぶり（下へ引く・横へ開く）でも見分けられるよう、向きの符号は見ない。
        return MathF.Abs(v.Y) > 0.8f * MathF.Max(MathF.Abs(v.X), MathF.Abs(v.Z)) ? PunchKind.Uppercut
            : MathF.Abs(v.X) > 0.8f * MathF.Abs(v.Z) ? PunchKind.Hook
            : PunchKind.Straight;
    }

    /// <summary>
    /// 守りを選ぶ: 重み = スタイルの好み × その拳への効き目（<see cref="DefenseMove.Against"/>、防御ドリルで測った値）。
    /// 効き目 0 の技（アッパーにダッキング＝自分から当たりに行く、など）は選ばない。
    /// </summary>
    private Defense Choose(PunchKind kind)
    {
        // 重みは 1 回だけ求める（学ぶボットは重みに抜いた値を使うので、2 回求めると合計と選ぶときで食い違う）。
        var techniques = DefenseBook.Techniques;
        Span<float> weights = stackalloc float[techniques.Count];
        var total = 0f;
        for (var i = 0; i < techniques.Count; i++)
        {
            weights[i] = ChoiceWeight(techniques[i], kind);
            total += weights[i];
        }

        if (total <= 0f)
        {
            return TraceDefense(techniques, weights, kind, float.NaN, Defense.None);
        }

        var draw = _random.NextSingle();
        var pick = draw * total;
        var last = Defense.None;
        for (var i = 0; i < techniques.Count; i++)
        {
            if (weights[i] <= 0f)
            {
                continue;
            }

            last = techniques[i];
            pick -= weights[i];
            if (pick <= 0f)
            {
                return TraceDefense(techniques, weights, kind, draw, techniques[i]);
            }
        }

        return TraceDefense(techniques, weights, kind, draw, last);
    }

    /// <summary>守りの選択を記録して、選んだ守りをそのまま返す（記録が無ければ何もしない）。</summary>
    private Defense TraceDefense(IReadOnlyList<Defense> techniques, ReadOnlySpan<float> weights, PunchKind kind, float draw, Defense chosen)
    {
        if (Trace is not null)
        {
            var candidates = new (string, float)[techniques.Count];
            for (var i = 0; i < candidates.Length; i++)
            {
                candidates[i] = (techniques[i].ToString(), weights[i]);
            }

            TraceWeighted("defense", kind.ToString(), candidates, draw, chosen);
        }

        return chosen;
    }

    /// <summary>
    /// 守りを選ぶ重み = スタイルの好み × 効き目。効き目は、学ぶボット（<see cref="Memory"/>）なら経験の分布から抜いた値（トンプソン抽出）、
    /// 学ばないボットなら防御ドリルで測った値。効き目 0 の組（ドリルで使わないと決めた守り）はどちらも選ばない。
    /// しゃがみ疲れが溜まっていたら、頭を沈める守りは選びにくい。
    /// </summary>
    private float ChoiceWeight(Defense defense, PunchKind kind)
    {
        var move = Style.Defenses.Of(defense);
        var against = move.Against(kind);
        if (against <= 0f)
        {
            return 0f;
        }

        var effect = Memory is { } memory ? memory.Sample(kind, defense, _random) : against;
        var w = Style.Weight(defense) * _build.DefenseScale(Style, defense) * effect;
        return _crouchTired && move.HeadY < -CrouchDepth ? w * TiredCrouchWeight : w;
    }

    /// <summary>
    /// 守りの効き目の記憶（<see cref="BotStyle.LearnDefense"/> のときだけ。観戦・調査用にも見せる）。ボットはラウンドごとに作り直されるが、
    /// 試合（<see cref="BoxingGame"/>）が前のラウンドのボットから引き継がせる（<see cref="CarryOver"/>）。
    /// </summary>
    public DefenseMemory? Memory { get; private set; }

    /// <summary>
    /// 前のラウンドの自分（同じコーナーの操作元）から、覚えたことを引き継ぐ。学ぶボット同士のときだけ。
    /// 試合を最初から再生すれば同じ順に引き継がれるので、記録の再生は一致する。
    /// </summary>
    public void CarryOver(IFighterControl previous)
    {
        if (Memory is not null && previous is BoxerBot { Memory: { } learned })
        {
            Memory = learned;
        }
    }

    /// <summary>拳が守りを始めた時の頭（胴）の所まで「届いた」とみなす、拳の中心からの距離 [腕の長さ]（頭の半径 + 拳の半径 ≈ 19 cm、腕の長さ 0.53 m）。</summary>
    private const float PunchArrivedDistance = 0.35f;

    /// <summary>いまの守りの間に受けたダメージ（守りの報酬に使う）。</summary>
    private float _defenseDamage;

    /// <summary>守りを始めた時の頭（胴打ちなら胴）の位置（ワールド）。拳がここまで届いたら、守らなければ当たっていた。</summary>
    private Vector3 _defenseAnchor;

    /// <summary>守りの間に相手の拳が <see cref="_defenseAnchor"/> へ最も近づいた距離 [m]。</summary>
    private float _defenseClosest = float.PositiveInfinity;

    /// <summary>守りの間に実際に向かってきた拳の種類（予測した種類と違うことがある）。</summary>
    private PunchKind? _defenseSeenKind;

    /// <summary>このステップで見た自分の頭と胴（ワールド）。</summary>
    private Vector3 _seenHead;
    private Vector3 _seenBody;

    /// <summary>
    /// 守りの側（頭・足を動かす向き、体フレームの X の符号）。ふつうは拳から離れる向き（<paramref name="awaySide"/>）。
    /// 外側へ外す技（<see cref="DefenseMove.Outside"/>）は、ストレートには打ってくる腕の肩の側へ（相手の右手なら自分の左）。
    /// </summary>
    private float SideFor(Defense defense, PunchKind kind, Hand opponentHand, float awaySide)
        => defense != Defense.None && kind == PunchKind.Straight && Style.Defenses.Of(defense).Outside ? -opponentHand.LocalSide() : awaySide;

    /// <summary>
    /// 練習の合図: 相手が <paramref name="opponentHand"/> で <paramref name="kind"/> を打ち始めたと知らせ、すぐ守りを始める
    /// （決まった拳を打ってもらう練習で、来る拳とその時を知っている形。反応時間を除いて、回避の動きそのものを磨くため）。
    /// </summary>
    /// <returns>守りを始めたか（守りの最中・組み付き中は始めない）。</returns>
    internal bool Cue(Hand opponentHand, PunchKind kind)
    {
        if (_defense != Defense.None || Grappling)
        {
            return false;
        }

        var defense = _forcedDefense ?? Choose(kind);
        StartDefense(defense, kind, SideFor(defense, kind, opponentHand, opponentHand.LocalSide()));
        return true;
    }

    private void StartDefense(Defense defense, PunchKind kind, float side)
    {
        if (defense == Defense.None)
        {
            return;
        }

        _defense = defense;
        _predicted = false;
        _predictedPunchCame = false;
        _defenseKind = kind;
        _defenseSide = side;
        _defenseTime = 0f;
        _defenseProgress = 0f;
        _defenseHit = false;
        _defenseDamage = 0f;
        _defenseAnchor = kind == PunchKind.Body ? _seenBody : _seenHead;
        _defenseClosest = float.PositiveInfinity;
        _defenseSeenKind = null;
        _defenseMove = Style.Defenses.Of(defense);
        _defenseDuration = _defenseMove.Duration;
        // 前へ外す守り（守りの前後の足が下がらず、頭が拳の通り道から外れる）で、相手が拳の届く外にいれば、守りと一緒に前へ飛び込む（LungeCounter）。打ち返しが届く所まで入る。
        // 両手で覆うだけの守り（頭が動かない）では飛び込まない。予約していた飛び込み（打った後に出る足など）は、守りを始めたら取り消す。
        _lungeTime = 0f;
        var headLeaves = MathF.Abs(_defenseMove.HeadX) + MathF.Abs(_defenseMove.EndX) + MathF.Max(0f, -_defenseMove.HeadY) > LungeHeadClear;
        if (Style.LungeCounter > 0f && Style.LungeRange > 0f && _defenseMove.Move >= 0f && headLeaves && _lungeDistance > AttackRangeNow * 1.15f * _lungeReach
            && Draw("lunge-counter", Style.LungeCounter, defense.ToString()) < Style.LungeCounter)
        {
            Lunge(LungeShare(_lungeDistance, _lungeReach), 0f, evading: true);
        }
        // 打ち返すかは守りを始めたときに決める（回避しながら打つ技は、守り終えるのを待たない）。
        _counterLaunched = false;
        _plannedCounter = null;
        if (Draw("counter-rate", Style.CounterRate, defense.ToString()) < Style.CounterRate)
        {
            var plan = _defenseMove.CounterFor(kind);
            _plannedCounter = plan is { } p ? Style.ComboNamed(p.Combo) : CounterFor(defense);
            // ブロックは両手で覆う守りなので、打ち返すのは守り終えてから（途中で打つと片手の覆いが外れる）。
            _plannedCounterAt = defense == Defense.Block ? 1f : plan?.At ?? 1f;
        }

        _combo = null; // 守るときは連打を打ち切る（出ている拳はそのまま戻す）
        _comboLunged = false;
        _wantAttack = false; _plannedKick = null;
        foreach (var hand in Hands)
        {
            // 溜めの途中の拳（まだ構えにある）は取りやめる。ブロックは両手で覆うので、出ている拳も引く（レビュー指摘: 回避の最中に溜めの拳が出ていた）。
            var action = _hands[(int)hand];
            if (action.Time < 0f || defense is Defense.Block or Defense.Parry)
            {
                _hands[(int)hand] = action with { Time = MathF.Max(action.Time, action.Duration) };
            }
        }
    }

    private void UpdateDefense(float distance, float reach, float dt)
    {
        if (_defense == Defense.None)
        {
            return;
        }

        _defenseTime += dt;
        // 拳がまだ向かってきていれば、守りの最も深い形（U 字の底・守りの途中）で留まって守り続ける（上限あり）。
        // 早く解くと、守りの直後に打たれて「守れた」と数え、カウンターまで出してしまう。
        // 進み具合を時間で割るだけだと、延ばした間に U 字の頭が起き上がってしまっていた（レビュー指摘）。
        var stillComing = _threats[0].Time > 0f || _threats[1].Time > 0f;
        _predictedPunchCame |= stillComing;
        var deep = _defenseMove.HeadY < -CrouchDepth;
        var holding = stillComing && _defenseProgress >= 0.5f && _defenseTime < (deep ? MaxCrouchedDefense : MaxDefenseDuration)
            && !(_crouchTired && _defenseMove.HeadY < -CrouchDepth); // 疲れたら沈んだまま守り続けない
        if (!holding)
        {
            _defenseProgress += dt / MathF.Max(1e-3f, _defenseDuration);
        }

        // 回避しながら打つカウンター: 決めた進み具合まで打たれていなければ、守りの姿勢のまま打ち始める。
        if (_plannedCounter is { } during && !_counterLaunched && _plannedCounterAt < 1f && _defenseProgress >= _plannedCounterAt
            && !_defenseHit && !Grappling && distance < EngageRange * reach)
        {
            _counterLaunched = true;
            StartCombo(during, counter: true);
        }

        if (_defenseProgress < 1f && _defenseTime < MaxDefenseDuration + _defenseDuration)
        {
            return;
        }

        var defended = _defense;
        EndDefenseStats();
        _defense = Defense.None;
        if (_plannedCounter is { } after && !_counterLaunched && !_defenseHit && !Grappling && distance < EngageRange * reach)
        {
            StartCombo(after, counter: true);
        }
    }

    /// <summary>守り方に合った打ち返し。</summary>
    private Combo CounterFor(Defense defense) => CounterResponse.CounterFor(defense, _defenseSide, Style.Lead, defense == Defense.Duck ? _random.NextSingle() : 0f);

    /// <summary>
    /// 守りの間の拳: 顔を覆う位置（頭の中心から）へ <see cref="DefenseMove.HandsUp"/> だけ寄せる。
    /// 胴への拳には肘を締めて脇腹を覆い、フックには来る側の拳でこめかみを覆う。
    /// </summary>
    private void DefenseGloves(in FighterSense sense, float reach, Vector3 headLocal, float originY, ref Vector3 left, ref Vector3 right)
    {
        var m = _defenseMove;
        if (_defense == Defense.Parry)
        {
            var hand = _defenseSide > 0f ? Hand.Left : Hand.Right;
            if (!_hands[(int)hand].Active)
            {
                Set(hand, ref left, ref right, TechniqueExecution.ParryGlove(m, sense, _defenseSide, _defenseProgress));
            }
            return;
        }

        if (m.HandsUp <= 0f)
        {
            return;
        }

        // 拳の基準: 頭と一緒に下げるか、構えの高さに残す（残せば、沈んだ頭は自分のブロックの下に入る）。
        // 残すのは高さだけで、横と前後は頭（肩）と一緒に動かす。構えの位置ごと残すと、拳が「頭のあった所」＝相手の狙った所に
        // 残って、外したはずのストレートを毎回グローブで受けていた（回避の基本動作 B3: きれいに外した 0 %）。
        var stanceY = _stanceHeadY is { } y ? y - originY : headLocal.Y;
        foreach (var hand in Hands)
        {
            if (_hands[(int)hand].Active)
            {
                continue; // 回避しながら打っている手は覆いに使わない
            }

            var current = hand == Hand.Left ? left : right;
            Set(hand, ref left, ref right, TechniqueExecution.DefenseGlove(m, _defenseKind, _defenseSide, hand, headLocal, stanceY, reach, current));
        }
    }
}
