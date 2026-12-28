using System.Numerics;
using MiniRing.Crowd;

namespace MiniRing;

/// <summary>試合の進行: ラウンドの時計・休み・ダウンのカウント・勝敗（休みの動作は BoxingGame.Rest.cs、休みの記録は BoxingGame.Break.cs）。</summary>
public sealed partial class BoxingGame
{
    private void UpdateRound(float dt)
    {
        if (Rules is { } rules)
        {
            UpdateMatch(rules, dt);
            return;
        }

        if (RoundOver)
        {
            _roundOverTimer -= dt;
            if (_roundOverTimer <= 0f)
            {
                StartRound();
            }

            return;
        }

        CheckFinish();
    }

    /// <summary>選手ごとの、倒れて意識を失ったまま続いている時間 [s]（<see cref="MatchRules.UnconsciousCountSeconds"/>）。立てば・意識が線へ戻れば 0 に戻す。</summary>
    private readonly Dictionary<Fighter, float> _blackout = [];

    /// <summary>倒れて意識を失ったまま続いている時間 [s]（数えない決まりなら 0）。</summary>
    internal float BlackoutSeconds(Fighter fighter) => _blackout.GetValueOrDefault(fighter);

    /// <summary>
    /// 意識を失った時間を進める（ラウンド中の歩ごと）。倒れていて、意識が失った線を下回っている（<see cref="Fighter.FaintTime"/> が進んでいる）間だけ数え、
    /// 立っている体・線へ戻った体は 0 に戻す。死んだ体は数えない（死はその場で決着）。
    /// 次の歩の <see cref="CheckFinish"/> が、決まりの秒数に届いたかを見る。
    /// </summary>
    private void AdvanceBlackout(MatchRules rules, float dt)
    {
        if (OutColdSeconds <= 0f || IsRoyale || !VenueCounts)
        {
            return;
        }

        foreach (var fighter in _fighters)
        {
            _blackout[fighter] = !fighter.IsDead && fighter.State != FighterState.Standing && fighter.FaintTime > 0f ? BlackoutSeconds(fighter) + dt : 0f;
        }
    }

    /// <summary>決着（死・動かない K.O.・リングアウト・10 カウント）を調べ、ついていればラウンドを終える。</summary>
    private void CheckFinish()
    {
        if (IsRoyale)
        {
            CheckRoyaleFinish();
            return;
        }

        if (Player.IsDead || Cpu.IsDead)
        {
            var dead = Player.IsDead ? Player : Cpu;
            EndRound(cpuWon: dead == Player, $"K.O. — {dead.DeathCause!.ToUpperInvariant()} DESTROYED");
        }
        else if (OutColdSeconds is > 0f and var count && _fighters.FirstOrDefault(f => BlackoutSeconds(f) >= count) is { } blackedOut)
        {
            EndRound(cpuWon: blackedOut == Player, "K.O. — OUT COLD"); // 意識を失って倒れたまま 10 カウント（VFC）。数えている間も試合は止まらない
        }
        else if (CountsDowns && _fighters.FirstOrDefault(f => f.StillTime > StillKoSeconds) is { } still)
        {
            EndRound(cpuWon: still == Player, "K.O. — OUT COLD");
        }
        else if (CountsDowns && Rules?.KnockdownLimit is > 0 and var limit && _fighters.FirstOrDefault(f => RoundKnockdowns(f) >= limit) is { } floored)
        {
            EndRound(cpuWon: floored == Player, $"TKO — {limit} KNOCKDOWNS"); // 1 ラウンドに limit 回のダウンで止める（団体の決まり）
        }
        else if (IsOut(Player))
        {
            EndRound(cpuWon: true, OutCall);
        }
        else if (IsOut(Cpu))
        {
            EndRound(cpuWon: false, OutCall);
        }
        else if (CountsDowns && Player.DownTime > CountSeconds)
        {
            EndRound(cpuWon: true, "10 COUNT K.O.");
        }
        else if (CountsDowns && Cpu.DownTime > CountSeconds)
        {
            EndRound(cpuWon: false, "10 COUNT K.O.");
        }
    }

    // ── テレビ中継の試合（Rules があるとき）: 決まった長さのラウンド・ラウンドの間の休み・判定 ──

    /// <summary>テレビ中継の試合の決まり。null なら従来どおり（時間の無いラウンド、K.O. のたびに作り直す）。</summary>
    public MatchRules? Rules { get; }

    /// <summary>今のラウンド（1 始まり）。</summary>
    public int MatchRound { get; private set; } = 1;

    /// <summary>ラウンドの残り時間 [s]（ラウンド中）。</summary>
    public float RoundLeft { get; private set; }

    /// <summary>ラウンドの間の休みの残り時間 [s]（休み中）。</summary>
    public float BreakLeft { get; private set; }

    /// <summary>ラウンドの間の休みか。</summary>
    public bool InBreak { get; private set; }

    /// <summary>試合の始め（入場してから最初のゴングまで。<see cref="MatchRules.IntroSeconds"/>）か。選手は始めのエモートをし、打撃も時計も動かない。</summary>
    public bool InIntro { get; private set; }

    /// <summary>試合の始めの待ち時間の残り [s]。</summary>
    public float IntroLeft { get; private set; }

    /// <summary>試合が終わった（K.O. か、最終ラウンドの終わりの判定）。</summary>
    public bool MatchOver { get; private set; }

    /// <summary>判定の結果（"YOU WIN BY DECISION" など）。K.O. なら null。</summary>
    public string? Decision { get; private set; }

    /// <summary>最後に倒して決まったときの決まり手（"K.O. — OUT COLD"・"TKO — 3 KNOCKDOWNS" など。<see cref="EndRound"/> の言葉。判定・引き分け・まだなら null）。画面の結果に出すだけで、試合の計算には入らない。</summary>
    public string? FinishReason { get; private set; }

    /// <summary>休んでいる（ラウンドの間・試合の後）: 入力元を読まず、コーナーへ戻って休む（K.O. の後も打ち続けない）。</summary>
    public bool Resting => InBreak || MatchOver || InIntro || InReset;

    /// <summary>傷の前線の再生の抽選の乱数（試合の種から作った専用の流れ。ほかの乱数の流れを動かさない: CLAUDE.md §1.6）。</summary>
    private Random? _regrowRandom;

    /// <summary>次の再生の抽選までにたまった時間 [s]。</summary>
    private float _regrowClock;

    /// <summary>ラウンド中に、両者が倒れたまま意識だけでは立てない状態が続いている時間 [s]（<see cref="MatchRules.StuckDoublingSeconds"/>）。</summary>
    private float _stuckTime;

    /// <summary>今、両者が倒れたまま意識だけでは立てないので体を再生させているか（中継・調べもの用）。</summary>
    public bool RegrowingWhileStuck { get; private set; }

    /// <summary>直近の <see cref="Step"/> で、芽から生え直し始めた部位（中継の記録 <c>regrown</c>）。</summary>
    public List<RegrowthEvent> RecentRegrowths { get; } = [];

    /// <summary>直近の <see cref="Step"/> で済んだ休みの応急処置（中継の記録 <c>first_aid</c>）。</summary>
    public List<FirstAidEvent> RecentFirstAid { get; } = [];

    /// <summary>今の再生の倍率（休みは 1、両者ダウンで立てない間は 2^(t / T)。再生していなければ 0）。</summary>
    public float RegrowthRate { get; private set; }

    /// <summary>
    /// 傷の前線の再生（<see cref="Fighter.Regrow"/>）を <paramref name="dt"/> ぶん進める: <see cref="MatchRules.RegrowthTickSeconds"/> ごとに 1 回の抽選で、
    /// 前線を 速さ × 間隔 × <paramref name="rate"/> だけ進める（両者とも）。
    /// </summary>
    private void RegrowBodies(MatchRules rules, float dt, float rate)
    {
        if (rules.RegrowthSpeed <= 0f || rules.RegrowthTickSeconds <= 0f)
        {
            RegrowthRate = 0f;
            return;
        }

        RegrowthRate = rate;
        _regrowRandom ??= new Random(_seed ^ 0x2e9e0);
        _regrowClock += dt;
        while (_regrowClock >= rules.RegrowthTickSeconds)
        {
            _regrowClock -= rules.RegrowthTickSeconds;
            foreach (var fighter in _fighters)
            {
                var report = fighter.Regrow(_regrowRandom, rules.RegrowthSpeed * rules.RegrowthTickSeconds * rate);
                foreach (var piece in report.NewPieces)
                {
                    UntouchedByWeaponBoxes(piece); // 古い中身を写した床の破片も、ほかの破片と同じに武器とは箱で当たらない
                }

                foreach (var part in report.Rebudded)
                {
                    RecentRegrowths.Add(new RegrowthEvent(fighter, part));
                }

                NoteRegrowthMoved(report);
            }
        }
    }

    /// <summary>
    /// 再生で部位を置き直した（<see cref="Fighter.Rebud"/> が剛体を床から切り株の関節へ跳ばす）なら、武器の当たりの区間をやり直す
    /// （区間の始めの姿勢が古い床の上のままだと、区間の最後の歩に、跳んだ分を瞬間移動の掃きとして調べてしまう。<see cref="WeaponContactEvery"/>・<see cref="SelfContactEvery"/> が 1 でないとき）。
    /// </summary>
    private void NoteRegrowthMoved(Fighter.RegrowReport report)
    {
        if (report.Rebudded.Count > 0)
        {
            RestartContactIntervals();
        }
    }

    /// <summary>
    /// ラウンド中の再生: 両者とも倒れていて（立っていない）、どちらも意識だけでは立てない（<see cref="Fighter.BodyLetsStand"/> が偽）間だけ、
    /// 両者の体を再生させる。倍率はその状態が続いた時間 t から 2^(t / <see cref="MatchRules.StuckDoublingSeconds"/>)。
    /// 片方だけ倒れているなら再生しない（相手が攻める場面を消さない）。死んだ体は再生しない（<see cref="Fighter.Regrow"/>）。
    /// </summary>
    private void RegrowWhileStuck(MatchRules rules, float dt)
    {
        if (IsRoyale)
        {
            RegrowUnattended(rules, dt); // 3 人以上: 同じ決まりを 1 人ずつ（BoxingGame.Royale.cs）
            return;
        }

        var stuck = rules.StuckDoublingSeconds > 0f && rules.RegrowthSpeed > 0f && AllStuck();
        if (!stuck)
        {
            if (RegrowingWhileStuck)
            {
                _regrowClock = 0f; // 次に止まったときは、抽選の間隔を 0 から数える
            }

            RegrowingWhileStuck = false;
            RegrowthRate = 0f;
            _stuckTime = 0f;
            return;
        }

        RegrowingWhileStuck = true;
        _stuckTime += dt;
        RegrowBodies(rules, dt, MathF.Pow(2f, _stuckTime / rules.StuckDoublingSeconds));
    }

    /// <summary>テレビ中継の試合を 1 歩進める: 決着（K.O. は時計より先に調べる）・時計・ラウンドの終わり・休み・判定。</summary>
    private void UpdateMatch(MatchRules rules, float dt)
    {
        if (MatchOver)
        {
            return;
        }

        if (InIntro)
        {
            // 試合の始め: 入場の待ち時間（選手は始めのエモートをする）。ラウンドの時計は動かさず、終わったらゴング。
            IntroLeft -= dt;
            if (IntroLeft <= 0f)
            {
                InIntro = false;
                IntroLeft = 0f;
                Call("HAJIME", FlagSignal.Lowered);
                RecentBell = RoundBell.Start;
                ShowMessage("ROUND 1", 1.5f);
            }

            return;
        }

        WatchOfficial();
        CallCount();
        if (InBreak)
        {
            if (IsRoyale)
            {
                CheckRoyaleFinish(); // 休みの間の死（傷が深い体）も脱落に数え、最後の 1 人ならそこで終わる
                if (RoundOver)
                {
                    InBreak = false;
                    MatchOver = true;
                    return;
                }
            }

            BreakLeft -= dt;
            foreach (var fighter in _fighters)
            {
                // 皮膚のあざは休みの間だけ少しずつ引く（見た目だけ）。応急処置は、次のラウンドに失う血と折れた腕・脚を見て 1 つずつ（Fighter.FirstAid.cs）。
                fighter.Voxels?.FadeSkinBruises(dt, rules.BruiseHalfLifeSeconds);
                if (fighter.FirstAid(dt, rules.RoundSeconds, rules.BandageSeconds, rules.SplintSeconds) is { } aid)
                {
                    RecentFirstAid.Add(aid);
                }
            }

            // 傷の前線の再生（休みの間は倍率 1）と、失った武器の支給。
            RegrowBodies(rules, dt, 1f);
            if (rules.ResupplyWeapons)
            {
                ResupplyWeapons();
            }

            if (BreakLeft <= 0f)
            {
                InBreak = false;
                MatchRound++;
                RoundLeft = rules.RoundSeconds;
                RestartMatchClock();
                foreach (var fighter in _fighters)
                {
                    fighter.StopFirstAid();
                    fighter.ResetCount(); // 倒れたまま休みに入っても、次のラウンドで数え直す
                }

                _roundKnockdowns.Clear(); // ダウンの数はラウンドごと

                RecentBell = RoundBell.Start;
                ShowMessage($"ROUND {MatchRound}", 1.5f);
            }

            return;
        }

        if (InReset)
        {
            UpdateReset(rules, rules.PointRules!, dt);
            return;
        }

        if (rules.PointRules is { } pointRules && !IsRoyale && !Lawless)
        {
            CheckPoints(pointRules, dt); // 有効打突・反則
            if (InReset)
            {
                return;
            }
        }

        CheckIppon(rules, dt); // 一本勝負（決まりにあれば）: 有効打・相打ちの判定
        if (MatchOver)
        {
            return; // 相打ち
        }

        if (!RoundOver)
        {
            CheckFinish(); // 時計が切れるのと同じ歩の K.O. を落とさない
        }

        if (RoundOver)
        {
            MatchOver = true; // K.O. で試合が終わる（次のラウンドへ作り直さない）
            return;
        }

        RegrowWhileStuck(rules, dt);
        AdvanceBlackout(rules, dt);
        RoundLeft -= dt;
        if (RoundLeft > 0f)
        {
            return;
        }

        RoundLeft = 0f;
        if (Lawless)
        {
            Decision = "DRAW — BOTH SURVIVE"; // 規則が無いまま時間が尽きた: 決める人がいない
            MatchOver = true;
            ShowMessage(Decision, 1e6f);
            return;
        }

        if (rules.PointRules is not null && !IsRoyale && TimeUpOnPoints(rules))
        {
            return;
        }

        RecentBell = RoundBell.End;
        if (MatchRound >= rules.Rounds && rules.IpponDamage > 0f && !IsRoyale)
        {
            // 一本勝負: 時間内にどちらも有効打を取れなければ引き分け。
            IpponResult = "NO IPPON";
            Decision = "DRAW — NO IPPON";
            MatchOver = true;
            ShowMessage(Decision, 1e6f);
            return;
        }

        if (MatchRound >= rules.Rounds && (!rules.JudgesDecision || IsRoyale))
        {
            // 判定しない団体: 5 ラウンドを終えて両者が生きていれば引き分け（勝ち数は増やさない）。バトルロイヤルは判定を持たず、生き残りの数を出す。
            Decision = IsRoyale ? $"DRAW — {_fighters.Count(InPlay)} SURVIVE" : rules.PointRules is null ? "DRAW — BOTH SURVIVE" : "DRAW";
            Call("HIKIWAKE", FlagSignal.Draw);
            MatchOver = true;
            ShowMessage(Decision, 1e6f);
            return;
        }

        if (MatchRound >= rules.Rounds)
        {
            // 判定: 与えたダメージ（得点）の多い方。差がわずかなら引き分け。
            var player = ScoredAgainst(Cpu);
            var cpu = ScoredAgainst(Player);
            var draw = MathF.Abs(player - cpu) <= MathF.Max(rules.DrawMinimum, rules.DrawShare * (player + cpu) * 0.5f);
            Decision = draw ? "DRAW" : player > cpu ? $"{RedLabel} WIN BY DECISION" : $"{BlueLabel} WINS BY DECISION";
            if (!draw)
            {
                if (player > cpu)
                {
                    PlayerWins++;
                }
                else
                {
                    CpuWins++;
                }
            }

            MatchOver = true;
            ShowMessage(Decision, 1e6f);
            return;
        }

        InBreak = true;
        BreakLeft = rules.BreakSeconds;
        _stuckTime = 0f; // 両者ダウンの倍率はラウンドごとに 1 から
        Array.Clear(_unattended);
        RegrowingWhileStuck = false;
        _regrowClock = 0f;
        ShowMessage($"END OF ROUND {MatchRound}", 2f);
    }

    /// <summary>休むときの指令: 自分のコーナー（赤は手前左、青は奥右）へ歩き、相手の方を向いて、ガードを下げる。</summary>
    private FighterCommand RestCommand(Fighter self, Fighter opponent)
    {
        var rules = Rules ?? MatchRules.Tv;
        return KeepFooting(self, WalkTo(self, opponent, SeatSpot(SeatOf(self), FootprintOf(self)), rules.RestGuardDrop, rules.RestWalk));
    }

    /// <summary>
    /// 審判の指示で歩く指令（休みのコーナー・ダウンの間のニュートラルコーナー）にも、リングの無い会場では、ボットと同じ地形の読み（<see cref="Bots.TerrainRead.Steer"/>）を掛ける
    /// （倒れた相手の脇を回る足し算が足場の縁の外へ向いていた。段 S1）。リングの試合では何もしない（ロープの中を歩く）。
    /// </summary>
    private FighterCommand KeepFooting(Fighter self, FighterCommand command)
    {
        if (HasRing)
        {
            return command;
        }

        var step = command.Step;
        var move = Bots.TerrainRead.Steer(Terrain, self.Frame.Origin, self.CenterOfMassVelocity, command.MoveWorld, ref step, HazardsNow());
        return command with { MoveWorld = move, Step = step };
    }

    /// <summary>
    /// ダウンの間の、審判の指示（ゲームの決まり。2026-11-18、ユーザーの指定）: 倒れた側はその場で立つ（入力元の移動を使わない: 起き上がりながら
    /// よろよろと相手へ詰めていた）、立っている側は倒れた相手からいちばん遠いニュートラルコーナーへ下がって待つ。体は同じ物理で目標を追う。
    /// </summary>
    private FighterCommand DownCommand(Fighter self, Fighter opponent)
    {
        var rules = Rules ?? MatchRules.Tv;
        if (self.IsKnockedDown)
        {
            return HoldCommand(self, opponent);
        }

        // 行き先のコーナーは数え始めに 1 度だけ決める（倒れた体が対角線の上で動くたびに選び直すと、行き先が入れ替わって揺れる）。
        if (!_neutralCorners.TryGetValue(self, out var corner))
        {
            corner = NeutralSpot(opponent.PelvisPosition, FootprintOf(self));
            _neutralCorners[self] = corner;
        }

        var walk = WalkTo(self, opponent, corner, Vector3.Zero, walk: 1f); // 数えている間に着くよう、普段の足で
        // 倒れた相手の体をまたがない: 近いほど相手から離れる向きを足し、体の脇を回ってコーナーへ行く（まっすぐ向かうと足が体に絡んで止まった）。
        var away = self.PelvisPosition - opponent.PelvisPosition;
        away.Y = 0f;
        var gap = away.Length();
        if (gap > 1e-4f && gap < DownClearance)
        {
            // 離れる向きと、コーナーへ向かう向きのうち相手の体の脇を回る成分（体の向こうにコーナーがあるときは決まった側へ回る）。
            var outward = away / gap;
            var around = walk.MoveWorld - (Vector3.Dot(walk.MoveWorld, outward) * outward);
            around = around.LengthSquared() > 1e-4f ? Vector3.Normalize(around) : Vector3.Cross(Vector3.UnitY, outward);
            var near = 1f - (gap / DownClearance);
            var move = walk.MoveWorld + (outward * (2f * near)) + (around * near);
            walk = walk with { MoveWorld = move.LengthSquared() > 1f ? Vector3.Normalize(move) : move };
        }

        return KeepFooting(self, walk);
    }

    /// <summary>ダウンを数えている間に立っている側が向かうニュートラルコーナー（数え始めに決め、数え終わったら捨てる）。</summary>
    private readonly Dictionary<Fighter, Vector3> _neutralCorners = [];

    /// <summary>ダウンを数えている間、立っている側が倒れた相手の体から取る距離 [m]（身長 1.7 m の 2/3: 倒れた体の長さの半分と足の幅）。</summary>
    private const float DownClearance = 1.127f;

    /// <summary>
    /// <paramref name="spot"/>（床の上）へ歩き、相手の方を向いて、拳を構えから <paramref name="guardDrop"/>（腕の長さ単位）だけ下げる指令
    /// （休むコーナーへ戻る・ダウンの間にニュートラルコーナーで待つ）。
    /// </summary>
    private FighterCommand WalkTo(Fighter self, Fighter opponent, Vector3 spot, Vector3 guardDrop, float walk)
    {
        var rules = Rules ?? MatchRules.Tv;
        var toCorner = spot - self.PelvisPosition;
        toCorner.Y = 0f;
        var distance = toCorner.Length();
        var move = distance > rules.CornerArrive ? Vector3.Normalize(toCorner) * MathF.Min(1f, distance / rules.CornerSlowDown) * walk : Vector3.Zero;
        var low = guardDrop * self.ArmReach;
        return new FighterCommand(move, opponent.ChestPosition - self.ChestPosition,
            new HandCommand(AiControl.Guard(Hand.Left, self.ArmReach) + low, false),
            new HandCommand(AiControl.Guard(Hand.Right, self.ArmReach) + low, false));
    }

    private void EndRound(bool cpuWon, string reason)
    {
        if (RoundOver)
        {
            return;
        }

        if (cpuWon)
        {
            CpuWins++;
        }
        else
        {
            PlayerWins++;
        }

        _roundOverTimer = RoundResetDelay;
        FinishReason = reason;
        Call("SHOBUARI", FlagSignal.Award, cpuWon ? Cpu : Player);
        RecentBell = RoundBell.End;
        ShowMessage($"{reason}  {(cpuWon ? $"{BlueLabel} WINS" : $"{RedLabel} WIN")}", RoundResetDelay);
    }

    private bool _settling;

    /// <summary>
    /// 世界を作った直後の助走（映像の始めで、生成直後の T 字の姿勢を映さないため）: <paramref name="seconds"/> だけ、両者をその場で構えさせて世界を回す。
    /// 姿勢は書かない（構えの目標を最初の歩から出し、体がバネでそこへ追いつくまで待つだけ）。試合の時計・打撃・ボットの乱数は進めない。
    /// コンストラクタから呼ぶ（<see cref="BoxingCorners.SettleSeconds"/>）ので、同じ種・同じ角から作り直した試合（リプレイ・影の試合）も同じ助走をして一致する。
    /// </summary>
    private void Settle(float seconds)
    {
        _settling = true;
        try
        {
            var steps = (int)MathF.Ceiling(seconds * 60f);
            for (var i = 0; i < steps; i++)
            {
                Step(default, 1f / 60f);
            }
        }
        finally
        {
            _settling = false;
        }
    }

    private void SettleStep(float dt)
    {
        RecentBell = RoundBell.None;
        var substeps = Math.Max(1, (int)MathF.Ceiling((dt * SubstepRate) - 1e-3f));
        var sub = dt / substeps;
        for (var i = 0; i < substeps; i++)
        {
            Substep(default, null, sub);
        }
    }
}
