using System.Numerics;

namespace MiniRing.Bots;

/// <summary>攻め: 蹴り・連打・打つ所と間合いの選び方・組み付きの投げ。</summary>
public sealed partial class BoxerBot
{
    // ── 攻め ──

    private void UpdateKick(in FighterSense sense, float distance, float dt)
    {
        if (_kick is not { } kind)
        {
            return;
        }

        var fourLegged = sense.SelfBuild?.FourLegged == true;
        var before = _kickTime;
        if (!_kickSet || (before < 0f && before + dt >= 0f))
        {
            // 蹴りを選んだ歩と、体重を移し終えて脚を上げる歩で、狙いを決める（移している間に相手が動く）。
            _kickAimWorld = fourLegged ? FrontLegStrike.Aim(sense) : KickSpec.Of(kind).AimWorld(sense);
            var rear = Style.Lead == Hand.Left ? Hand.Right : Hand.Left;
            var side = fourLegged ? FrontLegStrike.Choose(sense, _kickAimWorld)
                : _kickLead ? Style.Lead : rear;
            if (side is not { } available)
            {
                _kick = null;
                _kickSet = false;
                return;
            }
            _kickSide = available;
            _kickAim = sense.Self.WorldToLocal(_kickAimWorld);
            _kickSet = true;
        }
        _kickTime += dt;
        if (_kickTime >= KickLength(fourLegged))
        {
            _kick = null;
            _kickTime = 0f;
            _kickSet = false;
            _cooldown = KickLength(fourLegged);
        }
    }

    /// <summary>肘打ちの進行: 出し始めに腕（左右は半々）と狙いを決め、当てるまで狙いを相手の動きへ合わせ直し、終わったら次の攻めまでの間を置く。</summary>
    private void UpdateElbow(in FighterSense sense, float dt)
    {
        if (_elbow is not { } kind)
        {
            return;
        }

        var spec = ElbowSpec.Of(kind);
        if (_elbowTime == 0f)
        {
            _elbowSide = _random.NextSingle() < 0.5f ? Hand.Left : Hand.Right;
        }

        if (_elbowTime < spec.Duration * ElbowSpec.ContactShare)
        {
            _elbowAimWorld = spec.AimWorld(sense); // 当たるまでは相手の動きを追う
        }

        _elbowTime += dt;
        if (_elbowTime >= spec.Duration)
        {
            _elbow = null;
            _elbowTime = 0f;
            _cooldown = spec.Duration;
        }
    }

    /// <summary>
    /// 肘を選ぶか決める。選ぶ確率 = <see cref="BotStyle.ElbowRate"/> × 肘の重みの、今の間合いに合う分の割合（<see cref="BotStyle.ElbowRangeFit"/>。
    /// 蹴りの選び方と同じ式で、見える距離だけを使う）。種類は合う重みで選ぶ。選ばなければ null。
    /// </summary>
    private ElbowTechnique? PickElbow(float distance, float reach)
    {
        var ordered = Style.ElbowWeights.OrderBy(p => p.Key).ToList();
        var baseTotal = ordered.Sum(p => p.Value);
        if (Style.ElbowRate <= 0f || baseTotal <= 0f)
        {
            return null;
        }

        float Weight(KeyValuePair<ElbowTechnique, float> pair)
        {
            var gap = ((distance / reach) - ElbowSpec.Of(pair.Key).Standoff) / 0.15f;
            return pair.Value * (Style.ElbowRangeFit <= 0f ? 1f : MathF.Exp(-Style.ElbowRangeFit * gap * gap));
        }

        var total = ordered.Sum(Weight);
        var elbowP = Style.ElbowRate * total / baseTotal;
        if (Draw("elbow-rate", elbowP) >= elbowP)
        {
            return null;
        }

        var draw = _random.NextSingle();
        var value = draw * total;
        foreach (var pair in ordered)
        {
            value -= Weight(pair);
            if (value < 0f)
            {
                return Trace is null ? pair.Key : TraceWeighted("elbow", "", ordered.Select(p => (p.Key.ToString(), Weight(p))), draw, pair.Key);
            }
        }

        return Trace is null ? ordered[^1].Key : TraceWeighted("elbow", "", ordered.Select(p => (p.Key.ToString(), Weight(p))), draw, ordered[^1].Key);
    }

    /// <summary>
    /// 蹴りを重みで選ぶ。<see cref="BotStyle.KickRangeFit"/> が正なら、今の間合い（腕の長さの倍数）がその蹴りの届く間合い（<see cref="KickSpec.Standoff"/>）に
    /// 近いほど重みを連続に大きくする（足は腕より短く、高い所・回る蹴りほど近づく）。0 なら重みだけ（乱数の消費も今までと同じ）。
    /// </summary>
    private (KickTechnique Kick, bool Lead) PickKick(float distance, float reach)
    {
        // 後ろの足の蹴り（KickWeights）と前の足の蹴り（LeadKickWeights、ラボの見本 2026-12-08）を 1 つの重みの表で選ぶ。届く間合いはその脚の値。
        var rear = Style.Lead == Hand.Left ? Hand.Right : Hand.Left;
        float Weight((KickTechnique Kick, bool Lead, float Value) entry)
        {
            if (Style.KickRangeFit <= 0f)
            {
                return entry.Value;
            }

            var gap = ((distance / reach) - KickSpec.Of(entry.Kick).StandoffFor(entry.Lead ? Style.Lead : rear, Style.Lead)) / 0.15f;
            return entry.Value * MathF.Exp(-Style.KickRangeFit * gap * gap);
        }

        // 前の足の蹴りが無ければ、並び・足し順・乱数の消費は今までと同じ（後ろの足の蹴りだけ）。
        var ordered = Style.KickWeights.OrderBy(p => p.Key).Select(p => (Kick: p.Key, Lead: false, p.Value))
            .Concat(Style.LeadKickWeights.OrderBy(p => p.Key).Select(p => (Kick: p.Key, Lead: true, p.Value))).ToList();
        var total = Style.KickRangeFit <= 0f ? Style.KickWeights.Values.Sum() + Style.LeadKickWeights.Values.Sum() : ordered.Sum(Weight); // 0 のときは従来と同じ足し順（乱数の判定を変えない）
        var draw = _random.NextSingle();
        var value = draw * total;
        foreach (var entry in ordered)
        {
            value -= Weight(entry);
            if (value < 0f)
            {
                if (Trace is not null)
                {
                    TraceWeighted("kick", "", ordered.Select(p => ((p.Lead ? "lead " : "") + p.Kick.ToString(), Weight(p))), draw, (entry.Lead ? "lead " : "") + entry.Kick.ToString());
                }

                return (entry.Kick, entry.Lead);
            }
        }
        throw new InvalidOperationException("Kick selection requires positive weights.");
    }

    /// <param name="distance">届く間合い [m]（<see cref="ReachGap.ToOpponent"/>）。</param>
    /// <param name="chest">胸と胸の水平な距離 [m]: 蹴り・肘の届く間合い（<see cref="KickSpec.Standoff"/>・<see cref="ElbowSpec.Standoff"/>）はドリルで胸と胸で測った値なので、それと比べる（docs/DEBT.md「ボットの読み」）。</param>
    /// <param name="reach">腕の長さ [m]。</param>
    /// <param name="dt">歩の時間 [s]。</param>
    private void UpdateAttack(float distance, float chest, float reach, float dt)
    {
        // 間合いの層: 危ない所に何もせず居続けるのが一番危ない。下がるのでなく打って解消する（消極的にならない）:
        // 危険度 × (1 + さらされ) に比例して、次の拳までの間を早く縮める（RangePress）。
        // 弱った相手を詰める層: 相手が開いているほど次の拳までの間を早く縮める（FinishTempo）。
        // 戦略の層: 得と脅威の釣り合い・急ぐ度合いで次の拳までの間を縮める・空ける（PlanTempo。層が無ければ 1 を掛けるだけ）。
        _cooldown -= dt * (1f - ((1f - Style.RestTempo) * RestNeed)) * (1f + (Style.RangePress * _range.Danger * (1f + (_range.Exposure / RangeSense.ExposureScale)))) * _build.Tempo(Style) * (1f + (Style.FinishTempo * _hurt.Opening)) * PlanTempo;
        _exitTimer = MathF.Max(0f, _exitTimer - dt);
        if (_kick is not null || _elbow is not null || _defense != Defense.None || _clinchTime >= 0f || _throwTime >= 0f || _combo is not null)
        {
            return;
        }

        if (_wantAttack)
        {
            _approachTime += dt;
            var planned = _plannedKick;
            if (planned is { } plan && distance <= StartRangeOf(plan) * 1.05f * reach)
            {
                _wantAttack = false;
                _plannedKick = null;
                _kick = plan.Kick;
                _kickLead = plan.Lead;
                _kickTime = -Style.KickShift;
            }
            else if (planned is null && distance <= AttackRangeNow * reach * 1.15f)
            {
                _wantAttack = false; _plannedKick = null;
                if (distance < 0.909f * reach && Draw("throw-rate", Style.ThrowRate) < Style.ThrowRate)
                {
                    StartThrow();
                }
                else if (PickElbow(chest, reach) is { } elbowKind)
                {
                    _elbow = elbowKind;
                }
                else
                {
                    if (Style.KickPlan || Style.KickRate <= 0f || Draw("kick-rate", Style.KickRate) >= Style.KickRate || Style.KickWeights.Values.Sum() + Style.LeadKickWeights.Values.Sum() <= 0f)
                    {
                        StartCombo(PickCombo(), counter: false);
                    }
                    else
                    {
                        (var kick, _kickLead) = PickKick(chest, reach);
                        _kick = kick;
                        _kickTime = -Style.KickShift;
                    }
                }
            }
            else if (LungeSpan > 0f && distance <= (AttackRangeNow * 1.15f + LungeSpan) * reach)
            {
                // 飛び込み: 拳の届く間合いの少し外から、脚のバネを前へ放って詰めながら打ち始める（LungeRange。どれだけ詰まるかは体が決める）。
                _wantAttack = false; _plannedKick = null;
                Lunge(LungeShare(distance, reach), 0f);
                StartCombo(PickCombo(), counter: false);
                _comboLunged = true;
            }
            else if (_approachTime > ApproachTimeout || distance > (EngageRange + _entryExtra) * reach * 1.3f)
            {
                _wantAttack = false; _plannedKick = null;
                _cooldown = 0.5035f;
                ApproachGiveUps++;
            }

            return;
        }

        var holding = _hold;
        _hold = false;
        if (holding || !Style.Attacks || _cooldown > 0f || distance > (EngageRange + _entryExtra) * reach || AnyPunchActive)
        {
            return;
        }

        if (_recentDamage > ClinchDamage && distance < 1.054f * reach)
        {
            _recentDamage = 0f;
            if (Draw("clinch-rate", Style.ClinchRate) < Style.ClinchRate)
            {
                _clinchTime = 0f;
                Stats.Clinched();
                return;
            }
        }

        _wantAttack = true;
        _approachTime = 0f;
        _plannedKick = Style.KickPlan && Style.KickRate > 0f && Style.KickWeights.Values.Sum() + Style.LeadKickWeights.Values.Sum() > 0f && Draw("kick-rate", Style.KickRate) < Style.KickRate
            ? PickKick(distance, reach) : null;
    }

    /// <summary>
    /// ストップジャブ: 攻めていないときに相手が普段の間合いの内側へ踏み込んできたら、前の手のジャブで止める。
    /// 相手の踏み込みは胸と胸の距離の縮む速さで見る（1 回の踏み込みに 1 回まで）。
    /// </summary>
    private void UpdateStopJab(in FighterSense sense, Vector3 dir, float distance, float reach, float dt)
    {
        // 相手の胴がこちらへ向かう速さ（自分の動きと物理の揺れを含めないよう、相手の速度から。0.08 秒でならす）。
        var closing = -Vector3.Dot(sense.OpponentVelocity with { Y = 0f }, dir);
        _opponentClosing += (closing - _opponentClosing) * (1f - MathF.Exp(-dt / 0.08392f));
        _stopJabCooldown = MathF.Max(0f, _stopJabCooldown - dt);
        if (!Style.Attacks || Style.StopJab <= 0f || _stopJabCooldown > 0f || _defense != Defense.None || Grappling
            || _combo is not null || _wantAttack || _hands[(int)Style.Lead].Active)
        {
            return;
        }

        if (_opponentClosing > 0.8937f * reach && distance < Style.NeutralRange * _build.StandOff(Style) * reach && distance > 0.763f * reach)
        {
            _stopJabCooldown = 1.007f;
            if (Draw("stop-jab", Style.StopJab) < Style.StopJab)
            {
                StartCombo(StopJabCombo, counter: false);
            }
        }
    }

    private static readonly Combo StopJabCombo = new("stop-jab", [Technique.Jab]);

    /// <summary>使える技の名前 = 連打の表の名前（脳の <c>techniques</c>、docs/plans/LUAU_BRAIN_PLAN.md）。</summary>
    public IReadOnlyList<string> TechniqueNames => _techniqueNames ??= [.. _comboTable.Concat(_finishTable).Select(c => c.Combo.Name).Distinct()];

    private IReadOnlyList<string>? _techniqueNames;
    private Combo? _requested;
    private bool _hold;

    /// <summary>脳の strike(name): 次に打つ連打をこれにする（間合いへの詰め・打つ拍子・守りはこのボットのまま）。</summary>
    public bool Request(string technique)
    {
        var chosen = _comboTable.Concat(_finishTable).Select(c => c.Combo).FirstOrDefault(c => c.Name == technique);
        _requested = chosen ?? _requested;
        return chosen is not null;
    }

    /// <summary>脳の hold(): このフレームは新しく攻めに出ない（打っている連打と守りは続く）。</summary>
    public void HoldThisFrame() => _hold = true;

    /// <summary>脳の busy: 拳・蹴り・肘・連打・投げ・組みの途中。</summary>
    public bool Busy => AnyPunchActive || _combo is not null || _kick is not null || _elbow is not null || _throwTime >= 0f || _clinchTime >= 0f;

    /// <summary>連打の間合いは表に無い（拳の間合いは体の腕の長さから）: 空。</summary>
    public IReadOnlyDictionary<string, float> TechniqueRanges { get; } = new Dictionary<string, float>();

    private Combo PickCombo()
    {
        if (_requested is { } requested)
        {
            // 脳が選んだ連打（乱数を引かない）。
            _requested = null;
            return requested;
        }

        // フィニッシュの表: 開きに比例した割合でこの表から選ぶ（表が空なら乱数を引かない: 教育の無いキャラの判断は従来のまま）。
        var table = _finishTable.Length > 0 && Draw("finish-table", FinishShare) < FinishShare ? _finishTable : _comboTable;
        if (table.Length == 0)
        {
            return Combo.Named("1");
        }

        var draw = _random.NextSingle();
        var pick = draw * table[^1].Cumulative;
        foreach (var (combo, cumulative) in table)
        {
            if (pick < cumulative)
            {
                return TraceCombo(table, draw, combo);
            }
        }

        return TraceCombo(table, draw, table[^1].Combo);
    }

    /// <summary>連打の選択を記録して、選んだ連打をそのまま返す（累積の表を重みに戻す。記録が無ければ何もしない）。</summary>
    private Combo TraceCombo((Combo Combo, float Cumulative)[] table, float draw, Combo chosen)
    {
        if (Trace is not null)
        {
            var candidates = new (string, float)[table.Length];
            var before = 0f;
            for (var i = 0; i < table.Length; i++)
            {
                candidates[i] = (table[i].Combo.Name, table[i].Cumulative - before);
                before = table[i].Cumulative;
            }

            TraceWeighted("combo", ReferenceEquals(table, _finishTable) ? "finish-table" : "table", candidates, draw, chosen.Name);
        }

        return chosen;
    }

    private void StartCombo(Combo combo, bool counter)
    {
        _pivotTimer = 0f;
        _combo = combo;
        _comboIndex = 0;
        _comboClock = 0f;
        _comboIsCounter = counter;
        _comboLunged = false;
        if (_claws is null)
        {
            Stats.ComboStarted(combo.Name);
        }
    }

    /// <summary>連打を進め（次のパンチの開始時刻が来て手が空いていれば打つ）、出ている拳の時計を進める。</summary>
    private void UpdatePunches(AttackObservation observation, Vector3 selfHead, float dt)
    {
        foreach (var hand in Hands)
        {
            var action = _hands[(int)hand];
            if (action.Time < action.Duration + LandWindow)
            {
                _hands[(int)hand] = action with { Time = action.Time + dt };
            }
        }

        if (_combo is not { } combo || Grappling)
        {
            return;
        }

        _comboClock -= dt;
        if (_comboClock > 0f)
        {
            return;
        }

        var technique = combo.Steps[_comboIndex];
        var spec = Style.Punches.Of(technique);
        var puncher = spec.Lead ? Style.Lead : Opposite(Style.Lead);
        if (_hands[(int)puncher].Active)
        {
            return; // 同じ手が続くときは戻るのを待つ
        }

        (technique, spec, var aimOffset) = AimAtGap(technique, spec);
        // 戦略の狙いどころ: 頭・胴を問わず重みで選び、拳の高さが合わなければ同じ手・同じ形の拳で打ち分ける。
        var goal = _build.WithBody(Style, Style.Aim) is { } aimWeights && technique != Technique.Feint
            ? Targeting.PickAny(aimWeights, observation.Sense.OpponentTargets, _random.NextSingle())
            : AimGoal.Center;
        if (_forcedAim is { } drillAim && technique != Technique.Feint)
        {
            goal = drillAim;
        }
        if ((Targeting.IsBodyGoal(goal) && !spec.ToBody) || (Targeting.IsHeadGoal(goal) && spec.ToBody))
        {
            var retargeted = Targeting.Retarget(technique, Targeting.IsBodyGoal(goal));
            if (Style.Punches.Of(retargeted).ToBody == Targeting.IsBodyGoal(goal))
            {
                technique = retargeted;
                spec = Style.Punches.Of(retargeted);
            }
            else
            {
                goal = AimGoal.Center; // 打ち分けられない拳（アッパー等）は真ん中へ
            }
        }

        if (goal != AimGoal.Center)
        {
            aimOffset = Vector3.Zero; // 狙いどころを打つときは、構えの隙へのずらしは使わない
            Stats.Aimed(goal);
        }

        var duration = spec.Duration / Style.PunchSpeed;
        // 連打の最初の拳だけ、体の溜め（Time が負の間）から始める。2 発目以降は前の拳の流れで出る。
        // 溜めの威力は物理に任せる（溜めの間に回した胴と踏み込みの勢いが拳に乗る）。打ち抜きを深くすると、外したはずの頭まで届いた。
        // カウンターとストップジャブは溜めない（回避の流れ・相手の踏み込みに合わせて、すぐ出す）。
        var load = _comboIndex == 0 && !_comboIsCounter && combo != StopJabCombo ? Style.Telegraph : 0f;
        _shapes[(int)puncher] = KarateHandChoice.Pick(Style.HandShapeWeights, goal, Style.HandShapeWeights.Count > 0 ? _random.NextSingle() : 0f);
        // 拳が届くまでの時間は振り出しの全部（OutboundShare）で数える。目標が打ち抜く先へ着く時間（ArrivalShare）で数える案は、種 4〜7 では
        // エネルギーが 2 割増えたが、使っていない種 8〜15 で比べ直すと増えず、ダウンと打たれずに倒れる数が増えたので採らなかった（2026-11-20、docs/BOT_PDCA.md）。
        var lead = (AttackPerception.DelaySeconds + load + duration * PunchSpec.OutboundShare) * Style.AimLead;
        var aim = observation.Aim(spec, goal, selfHead, _reach, lead);
        _hands[(int)puncher] = new PunchAction(technique, spec, -load, duration, _comboIsCounter, aimOffset, AimWorld: aim, Load: load, Goal: goal);
        Stats.Thrown(technique, _comboIsCounter);
        LastComboStep = _comboIndex;
        _comboIndex++;
        _comboClock = load + (duration * combo.Gap * (1f - (Style.FinishGap * _hurt.Opening))); // 開きに応じて詰める（FinishGap）。 次の拳は、この拳が出てから数える（溜めを含めないと 1-2 がほぼ同時に出た。レビュー指摘）
        if (_comboIndex >= combo.Steps.Count)
        {
            _combo = null;
            _cooldown = ((2.182f + ((0.5035f - 2.182f) * PacedAggression)) * Range(0.7f, 1.3f)) + duration + load;
            if (_random.NextSingle() < Style.ExitAfterCombo * _build.Leave(Style) * (1f - FinishShare))
            {
                _exitTimer = load + duration + 0.8392f;
            }

            // 飛び込んで打った後は、最後の拳を打ち終えてから脚のバネを後ろへ放って出る（LungeExit）。
            if (_comboLunged && Style.LungeExit > 0f && Draw("lunge-exit", Style.LungeExit) < Style.LungeExit)
            {
                Lunge(-1f, load + duration);
                _exitTimer = MathF.Max(_exitTimer, load + duration + 0.8392f);
            }

            _comboLunged = false;

            if (_random.NextSingle() < Style.PivotAfterCombo * (1f - FinishShare))
            {
                // 前の手の側へ回り込む（相手の後ろの手から離れ、相手の正面から外れる）。
                _pivotTimer = load + duration + 0.7553f;
                _pivotSide = Style.Lead.LocalSide();
                Stats.Pivoted();
            }
        }
    }

    private bool AnyPunchActive => _hands[0].Active || _hands[1].Active;

    /// <summary>相手の体の狙いどころ（最後に読んだ知覚）。</summary>
    private readonly AttackPerception _attackPerception = new();

    private bool Grappling => _clinchTime >= 0f || _throwTime >= 0f;

    /// <summary>相手の構え: 両拳が顔の近くにあるか（ハイガード）と、顔の左右どちらが空いているか（自分のフレームの X の符号）。</summary>
    private void ReadOpponentGuard(in FighterSense sense)
    {
        var reach = sense.ArmReach;
        var head = sense.OpponentHead;
        var left = sense.OpponentLeft.Position;
        var right = sense.OpponentRight.Position;
        if (left == default || right == default)
        {
            _opponentHighGuard = false; // 拳が見えないホスト（古い FighterSense）では読まない
            _gapSide = 0f;
            return;
        }

        _opponentHighGuard = Vector3.Distance(left, head) < 0.55f * reach && Vector3.Distance(right, head) < 0.55f * reach;
        var gap = sense.Self.WorldToLocal(head).X - sense.Self.WorldToLocal((left + right) * 0.5f).X;
        _gapSide = MathF.Abs(gap) < 0.05f * reach ? 0f : MathF.Sign(gap);
    }

    /// <summary>
    /// 構えを読んで狙いを変える（<see cref="BotStyle.ReadGuard"/> の確率で）: ハイガードにはストレートを胴へ、
    /// 頭を打つときは拳の無い側へ腕の長さの 0.25 倍ずらす。
    /// </summary>
    private (Technique Technique, PunchSpec Spec, Vector3 AimOffset) AimAtGap(Technique technique, PunchSpec spec)
    {
        if (Style.ReadGuard <= 0f || technique == Technique.Feint || _random.NextSingle() >= Style.ReadGuard)
        {
            return (technique, spec, Vector3.Zero);
        }

        if (_opponentHighGuard && technique is Technique.Jab or Technique.Cross)
        {
            var body = technique == Technique.Jab ? Technique.BodyJab : Technique.BodyCross;
            return (body, Style.Punches.Of(body), Vector3.Zero);
        }

        return spec.ToBody ? (technique, spec, Vector3.Zero) : (technique, spec, new Vector3(_gapSide * 0.25f * _reach, 0f, 0f));
    }

    // ── 組み付き ──

    private void StartThrow()
    {
        _throwTime = 0f;
        _throwHand = _random.NextSingle() < 0.5f ? Hand.Left : Hand.Right;
        Stats.TriedThrow();
    }

    private void GrappleTargets(in FighterSense sense, float reach, float dt, ref Vector3 left, ref Vector3 right,
        ref (bool Left, bool Right) grip, ref Vector3 move, Vector3 dir)
    {
        var chest = sense.Self.WorldToLocal(sense.OpponentChest);
        if (_clinchTime >= 0f)
        {
            // クリンチ: 両手で相手の胴を抱えて動きを止め、ゆっくり離す（投げにならない速さで）。
            var holding = _clinchTime > 0.2014f && _clinchTime < ClinchDuration;
            left = chest + (new Vector3(0.12f, 0.05f, 0f) * reach);
            right = chest + (new Vector3(-0.12f, 0.05f, 0f) * reach);
            grip = (holding, holding);
            move = dir * 0.4f;
            _clinchTime += dt;
            if (_clinchTime > ClinchDuration + 0.1678f)
            {
                _clinchTime = -1f;
                _exitTimer = 1.007f;
            }

            return;
        }

        // 投げ: 片手で胴を掴み、体の反対側へ引き倒して、速く動いているうちに離す。
        var pull = new Vector3(-_throwHand.LocalSide() * 0.6f, 0.4f, -0.6f) * reach;
        var target = _throwTime < 1.511f ? chest : chest + pull;
        Set(_throwHand, ref left, ref right, target);
        var held = _throwTime > 0.4196f && _throwTime < ThrowDuration;
        grip = _throwHand == Hand.Left ? (held, false) : (false, held);
        if (_throwTime > 1.511f)
        {
            move = -dir;
        }

        _throwTime += dt;
        if (_throwTime > ThrowDuration + 0.08392f)
        {
            _throwTime = -1f;
            _cooldown = 1.343f;
        }
    }
}
