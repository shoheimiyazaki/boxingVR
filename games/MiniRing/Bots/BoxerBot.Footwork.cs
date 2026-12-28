using System.Numerics;

namespace MiniRing.Bots;

/// <summary>足と頭: 回り込み・間合いの取り直し・守りの間の頭の位置。</summary>
public sealed partial class BoxerBot
{
    // ── 足と頭 ──

    private Vector3 Footwork(BodyFrame self, Vector3 dir, float distance, float reach, RingLayout ring, Venues.Terrain? terrain, float dt, Venues.HazardField? hazards = null)
    {
        _circleTimer -= dt;
        if (_circleTimer <= 0f)
        {
            _circleTimer = Range(1.343f, 4.196f);
            // 基本は前の手の側へ回る（相手の強い後ろの手から離れる）。
            _circleDirection = (_random.NextSingle() < 0.7f ? 1f : -1f) * Style.Lead.LocalSide();
        }

        // 相手の届く間合いのすぐ外に立つ（覚えた相手の打ち始めの間合い＋余裕へ、普段の間合いを寄せる）。
        var neutral = Style.EdgeRange > 0f && _read.AttackDistance is { } edge
            ? Style.NeutralRange + ((MathF.Max(Style.AttackRange, edge + EdgeMargin) - Style.NeutralRange) * Style.EdgeRange)
            : Style.NeutralRange;
        // 体格を読む層: 立ち位置は、自分の腕だけでなく相手の腕の長さでも測る（BuildStandOff）。長い腕は相手の届かない所の端へ、短い腕は相手だけが届く帯の外へ。
        var standOff = _build.StandOff(Style);
        neutral = MathF.Max(neutral * standOff, AttackRangeNow);
        // 間合いの層: 普段は相手の拳の届かない所（危険度 0）に立つ。届く長さは相手の肩から自分の頭までで測るので、胸と胸では
        // 頭が前へ出る分（RangeHeadLead）を足す。打つときだけ入る（下の desired）。
        var keepOut = (Style.RangeThreat + RangeSense.Width + RangeHeadLead) * standOff;
        _keepOutShift = MathF.Max(0f, keepOut - neutral) * Style.RangeKeepOut;
        neutral += _keepOutShift;
        // 戦略の層: 普段の立ち位置を、得と脅威の見込みで決めた距離（d* / 腕の長さ）へ重みの割合で寄せる（打ちに入る間合い AttackRangeNow は変えない）。
        // ほかの層（詰める・休む・危ない所から出る）はこの上に重なる。
        if (_plan is { } plan)
        {
            // 戦略の表は胸と胸の距離で測った値（GamePlan、MaaiLab）。今の体どうしの「届く間合い ÷ 胸と胸」で届く間合いへ直す。
            neutral += ((plan.Distance * _reachPerChest / reach) - neutral) * Style.GamePlan!.Weight;
        }

        // 弱った相手を詰める層: 相手が開いているほど、普段の立ち位置を打つ間合いへ寄せる（離れて待たず、詰めて打ち続ける。FinishPress）。
        var press = Press;
        neutral += (AttackRangeNow - neutral) * press;
        var desired = _wantAttack && _plannedKick is { } plannedKick ? StartRangeOf(plannedKick) : _wantAttack || _combo is not null ? AttackRangeNow
            : _exitTimer > 0f ? neutral + (0.3f * (1f - press))
            : neutral;
        // 疲れたときは相手の拳・武器の届く範囲の外へ。遠くへ逃げ続けず、届かない所で止まって息を整える。
        // 武器の届く距離を読んで待つ（ReachWait）: 相手の武器の先が速い間は、相手の腕 + 武器の外（keepOut + 武器の長さ）へ寄せる。遅い（隙）ほど寄せない。
        desired += (MathF.Max(desired, keepOut + (_range.WeaponLength / reach)) - desired) * _waitShare;
        var restRange = MathF.Max(desired, keepOut + (_range.WeaponLength / reach));
        desired += (restRange - desired) * RestNeed;
        _lastDesired = desired;
        var approach = Math.Clamp((distance - (desired * reach)) / reach * 3f, -1f, 1f);
        // 間合いの層: 自分から打っていない間は、危ない所から外へ出る（危ない所に居続けるのが一番危ない）。居続けた時間が長いほど強く。
        if (!_wantAttack && _combo is null)
        {
            approach -= Style.RangeExit * _range.Danger * (1f + (_range.Exposure / RangeSense.ExposureScale)) * (1f - press);
        }

        foreach (var action in _hands)
        {
            if (action.Active)
            {
                approach += action.Spec.StepIn * Envelope(action);
            }
        }

        var lateral = Vector3.Cross(Vector3.UnitY, dir); // 自分の左（ローカル +X）
        var side = 0f;
        if (_defense != Defense.None)
        {
            // 守りの足: 下がる技は少なくともその分下がり、横へ出る技は来る拳から離れる側へ出る。
            var m = _defenseMove;
            approach = m.Move < 0f ? MathF.Min(approach, m.Move) : m.Move > 0f ? MathF.Max(approach, m.Move) : approach;
            side = _defenseSide * m.Step;
        }

        // ピボットは最後のパンチを打ち終えてから（打っている間に回ると、その踏み込みを打ち消す。レビュー指摘）。
        _pivotTimer = MathF.Max(0f, _pivotTimer - dt);
        if (_pivotTimer > 0f && _defense == Defense.None && !AnyPunchActive)
        {
            side += _pivotSide;
            approach = MathF.Min(approach, -0.2f * (1f - press));
        }

        // ロープを背負わない: 背中側のロープが近いほど、下がる動きを空いている横への動きに替える（回避の後退でも、間合いを
        // 取り直す後退でも）。下がり続けてロープに詰まると回避が効かず打たれ続けた（回避編 E1: ロープ際にいた時間が
        // 守らない受け手の 0% に対し、バックステップで回避する受け手は 63%、被ダメージは 3.6 倍）。
        // 逃げる側は、ロープを感じた時に決めて、離れるまで変えない（毎回「広い側」を選び直すと、ロープの真ん中で左右が
        // 入れ替わり続けて離れられない）。守りの最中は、来る拳から離れる側へ逃げる（拳の方へ寄らない）。レビュー指摘。
        // ロープの無い足場の会場（terrain がある）では、背中側の「縁」は足場の端の危なさ（地形の読み、docs/plans/STAGES_PLAN.md §1.2）。
        var (behind, roomySide) = terrain is null ? RopeBehind(self.Origin, dir, lateral, reach, ring) : TerrainRead.Behind(terrain, self.Origin, dir, lateral, reach, hazards);
        if (behind <= 0f)
        {
            _ropeEscapeSide = 0f;
        }
        else if (_ropeEscapeSide == 0f)
        {
            _ropeEscapeSide = roomySide;
        }

        if (approach < 0f && Style.RopeEscape > 0f && behind > 0f)
        {
            var escapeSide = _defense != Defense.None ? _defenseSide : _ropeEscapeSide;
            var converted = -approach * behind * Style.RopeEscape;
            approach += converted;
            side += escapeSide * converted;
        }

        // 弱った相手を詰める間は、回り込む足を詰める足に替える（横へ流れる分だけ前へ出る力が薄まった: 調べもの FinishProbe で、詰めたい間の 4〜5 割が横・弱い足）。
        var circling = _combo is null && !_wantAttack && _pivotTimer <= 0f ? Style.Circling * _circleDirection * (1f - press) : 0f;
        var move = (dir * Math.Clamp(approach, -1f, 1f)) + (lateral * Math.Clamp(circling + side, -1f, 1f));
        // ステップ: 詰めたい・離れたい量が足運びの指令を振り切っているほど、その向きへ脚のバネを放つ（どれだけ進むかは体が決める）。
        var push = Math.Clamp((MathF.Abs(approach) - StepFrom) / (1f - StepFrom), 0f, 1f) * Style.StepUse;
        _step = dir * (MathF.Sign(approach) * push);
        _lungeWait -= dt;
        if (_lungeWait <= 0f && _lungeTime > 0f)
        {
            if (_kick is not null || _clinchTime >= 0f || _throwTime >= 0f)
            {
                _lungeTime = 0f; // 蹴り・組み・投げの間は脚のバネを放たない（指令が出ないので、飛び込みは取りやめ）
            }
            else
            {
                // 飛び込み（Lunge）: 決めた向きへ、脚のバネを放つ指令を全部で出す（コントローラのステップと同じ長さ）。数えるのは指令を出し始めた歩。
                if (_lungeTime >= TechniqueExecution.LungePulseSeconds)
                {
                    Stats.Lunged(_lungeSign > 0f, _lungeEvading);
                    // 乱数を引かない出来事（引いた値は NaN）。候補は向きの 2 つ、重みは出た向きだけ 1。
                    Trace?.Choice(new BotTraceChoice("lunge", _traceTime, _lungeEvading ? "with-evasion" : "", float.NaN, float.NaN, ["in", "out"], _lungeSign > 0f ? [1f, 0f] : [0f, 1f], _lungeSign > 0f ? "in" : "out"));
                }

                _step = dir * _lungeSign;
                _lungeTime -= dt;
            }
        }

        // リングは縁から中央へ戻る向きを足す。足場の会場は、危なさの勾配で歩く向きとステップを曲げる（場合分けしない連続のコスト）。
        return terrain is null ? move + StayInside(self.Origin, reach, ring) : move; // 足場の会場では、技の踏み込みも足した最後の指令に地形の読みを掛ける（Read）
    }

    /// <summary>飛び込みで放つ脚のバネの割合: 拳の届く間合いから外へ出ている分を、<see cref="BotStyle.LungeRange"/> の幅で割る（幅いっぱいで全部。少し外なら少しだけ放ち、詰めすぎない）。</summary>
    private float LungeShare(float distance, float reach)
        => TechniqueExecution.LungeShare(distance, AttackRangeNow * 1.15f * reach, LungeSpan * reach);

    /// <summary>飛び込みを予約する: <paramref name="wait"/> 秒後から <see cref="TechniqueExecution.LungePulseSeconds"/> の間、相手の向き × <paramref name="sign"/>（正 = 前、負 = 後ろ。大きさは放つ脚のバネの割合）へ脚のバネを放つ。</summary>
    private void Lunge(float sign, float wait, bool evading = false)
    {
        if (sign == 0f)
        {
            return; // 放つバネが無い（拳の届く所の真上）
        }

        _lungeEvading = evading;
        _lungeSign = sign;
        _lungeWait = wait;
        _lungeTime = TechniqueExecution.LungePulseSeconds;
    }

    /// <summary>守りの頭の経路が拳の通り道から外れたと見る大きさ（腕の長さ、横のずれ・終わりの横のずれ・沈みの和）。ブロック・パリーは 0（頭が動かない）。</summary>
    private const float LungeHeadClear = 0.01f;

    /// <summary>飛び込みの向き（+1 前、−1 後ろ）・始まるまでの残り [s]・放つ指令の残り [s]。</summary>
    private float _lungeSign;
    private float _lungeWait;
    private float _lungeTime;
    private bool _lungeEvading;

    /// <summary>今の連打を飛び込みで始めた（打ち終えたら出る: <see cref="BotStyle.LungeExit"/>）。</summary>
    private bool _comboLunged;

    /// <summary>この歩の届く間合い [m] と腕の長さ [m]（守りを始めるときの飛び込みの判断に使う）。</summary>
    private float _lungeDistance;
    private float _lungeReach;

    /// <summary>ステップを使い始める、足運びの前後の指令の大きさ（行きたい間合いから腕の長さの 1/3 × これ以上ずれている）。</summary>
    internal const float StepFrom = 0.8f;

    /// <summary>この歩のステップの指令（<see cref="FighterCommand.Step"/>）。</summary>
    private Vector3 _step;

    /// <summary>足場の会場の足運びの曲げ（体の流れの見積もりを持つ）。</summary>
    private readonly TerrainFooting _footing = new();

    /// <summary>
    /// 背中側のロープの近さ（0 = 遠い … 1 = すぐ後ろ。腕の長さの 2 倍より近づくと効き始める）と、横のどちらが空いているか
    /// （<paramref name="lateral"/> の向きを +1）。
    /// </summary>
    internal static (float Behind, float EscapeSide) RopeBehind(Vector3 position, Vector3 dir, Vector3 lateral, float reach, RingLayout? ring = null)
    {
        ring ??= RingLayout.DrillBoxing;
        var half = ring.PlayHalf;
        var p = position - ring.Center;
        static float Room(Vector3 p, Vector3 toward, float half)
        {
            var room = float.MaxValue;
            if (MathF.Abs(toward.X) > 1e-4f)
            {
                room = MathF.Min(room, ((MathF.Sign(toward.X) * half) - p.X) / toward.X);
            }

            if (MathF.Abs(toward.Z) > 1e-4f)
            {
                room = MathF.Min(room, ((MathF.Sign(toward.Z) * half) - p.Z) / toward.Z);
            }

            return MathF.Max(0f, room);
        }

        var behind = Math.Clamp(1f - (Room(p, -dir, half) / (2f * reach)), 0f, 1f);
        var escape = Room(p, lateral, half) >= Room(p, -lateral, half) ? 1f : -1f;
        return (behind, escape);
    }

    /// <summary>ロープ際に近づいたら中央へ戻る向きを足す（追い詰められると打たれ続け、落ちれば負け）。</summary>
    internal static Vector3 StayInside(Vector3 position, float reach, RingLayout ring)
    {
        var half = ring.PlayHalf;
        var margin = MathF.Max(0.338f, 0.8f * reach);
        var offset = position - ring.Center;
        static float Push(float o, float half, float margin)
        {
            var over = MathF.Abs(o) - (half - margin);
            return over > 0f ? -MathF.Sign(o) * MathF.Min(1.5f, over / margin * 1.5f) : 0f;
        }

        return new Vector3(Push(offset.X, half, margin), 0f, Push(offset.Z, half, margin));
    }

    private Vector3 HeadTarget(float reach, float dt)
    {
        var lead = Style.Lead.LocalSide();
        // 危ない所にいる間は、頭を大きく・細かく動かす（的を絞らせない。間合いの層）: 動かす度合いを足し、動かす間隔を縮める。リズムも同じ割合で大きく・速く。
        var restless = Style.RangeHeadMove * _range.Danger;
        _rhythmPhase = TechniqueExecution.RhythmAdvance(_rhythmPhase, Style.RhythmHz, 1f + restless, dt);
        if (_defense != Defense.None)
        {
            return DefenseHead(_defenseMove, _defenseSide, _defenseProgress) * reach;
        }

        var shift = Vector3.Zero;
        foreach (var action in _hands)
        {
            if (action.Active)
            {
                shift += TechniqueExecution.AttackShift(action, lead, reach);
                shift += TechniqueExecution.LoadShift(action, lead, reach);
            }
        }

        _headIdleTimer -= dt * (1f + (2f * restless));
        if (_headIdleTimer <= 0f)
        {
            _headIdleTimer = Range(0.5874f, 1.846f);
            var a = MathF.Min(1f, Style.HeadMovement + restless);
            _headIdle = _random.NextSingle() < 1f - (0.7f * a)
                ? Vector3.Zero
                : new Vector3(Range(-0.32f, 0.32f), Range(-0.15f, 0.02f), Range(-0.08f, 0.2f)) * (reach * a); // 上下は浅く（構えたまま沈み込まない）
        }

        var rhythm = TechniqueExecution.RhythmHead(_rhythmPhase, Style.RhythmSide, Style.RhythmFrontBack, Style.RhythmBob, Style.RhythmLag, reach, 1f + restless);
        return _headIdle + rhythm + shift + KickLean(lead, reach);
    }

    /// <summary>
    /// 蹴りの間の頭の寄せ（体重を軸足 = 前足へ乗せる指令、<see cref="BotStyle.KickLeanForward"/>・<see cref="BotStyle.KickLeanSide"/>）。
    /// 体重を移す間（<see cref="BotStyle.KickShift"/>）に 0 から満ちて、蹴り終わるまで保つ。
    /// </summary>
    private Vector3 KickLean(float lead, float reach)
    {
        if (_kick is null)
        {
            return Vector3.Zero;
        }

        var shift = Style.KickShift;
        var share = shift > 0f ? Math.Clamp((_kickTime + shift) / shift, 0f, 1f) : 1f;
        return new Vector3(lead * Style.KickLeanSide, 0f, Style.KickLeanForward) * (reach * share);
    }

    /// <summary>
    /// 守りの間の頭の位置（腕の長さ単位）。横は始め（<see cref="DefenseMove.HeadX"/>）から終わり（<see cref="DefenseMove.EndX"/>）へ動き、
    /// 横へ抜ける技（ウィービング）では沈みが途中で最も深い U 字になる。
    /// </summary>
    internal static Vector3 DefenseHead(DefenseMove m, float side, float progress) => TechniqueExecution.DefenseHead(m, side, progress);
}
