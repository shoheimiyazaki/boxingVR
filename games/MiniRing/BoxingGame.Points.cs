using System.Numerics;
using MiniRing.Bots;
using MiniRing.Crowd;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>
/// 有効打突で一本を取り合う試合（<see cref="MatchRules.PointRules"/>、剣道の三本勝負: docs/KENDO.md）の進み方。審判の判定だけで、当たりの物理・体は変えない。
/// 一本・反則のたびに「やめ」: 時計を止めて両者が開始線へ歩いて戻り、武器を構え直したら「始め」。
/// 本戦（1 ラウンド目）が同数なら、休みを挟まず延長（2 ラウンド目から、先に 1 本）。それでも決まらなければ判定。
/// </summary>
public sealed partial class BoxingGame
{
    /// <summary>折れた武器とみなす、残ったセルの割合（始めの本数に対して）。これを切れば「やめ」の間に取り替える。</summary>
    private const float SpentWeaponShare = 0.9f;

    private readonly List<PointCall> _pointCalls = [];
    private readonly Dictionary<Fighter, int> _points = [];
    private readonly Dictionary<Fighter, int> _fouls = [];
    private readonly HashSet<Fighter> _lostWhileDown = [];
    private readonly Dictionary<Fighter, Vector3> _startLines = [];
    private readonly Dictionary<Fighter, int> _freshWeapon = [];

    /// <summary>二刀流の左手の武器の、支給した時のセルの数（<see cref="_freshWeapon"/> と同じ使い道）。</summary>
    private readonly Dictionary<Fighter, int> _freshOffWeapon = [];

    /// <summary>「始め」の後、左手の 2 本目を握っていた選手。握っていたのに放したら反則（武器を落とす）。腕を失って持てない選手は入らないので、反則を繰り返さない。</summary>
    private readonly HashSet<Fighter> _offReady = [];

    /// <summary>先に一本に当たる打ちを出した側と的（相打ちの間を待っている）。</summary>
    private (Fighter Fighter, PointTarget Target)? _pendingPoint;

    private float _pendingLeft;
    private float _resetElapsed;
    private string _resumeCall = "";

    /// <summary>「やめ」から「始め」までの間か（両者が開始線へ戻る。時計は止まり、打撃は数えない）。</summary>
    public bool InReset { get; private set; }

    /// <summary>審判の宣告（起きた順）。</summary>
    public IReadOnlyList<PointCall> PointCalls => _pointCalls;

    /// <summary>最後の宣告からの時間 [s]（宣告が無ければ無限大）。</summary>
    public float SincePointCall => _pointCalls.Count > 0 ? _time - _pointCalls[^1].Time : float.PositiveInfinity;

    /// <summary>取った本数（<see cref="MatchRules.PointRules"/> の無い試合は 0）。</summary>
    public int PointsOf(Fighter fighter) => _points.GetValueOrDefault(fighter);

    /// <summary>
    /// 時計の上の見出し（画面のどれも同じ言葉）: ふつうの試合はラウンド（ROUND 1/3）、一本を取り合う試合は取った本数（赤 - 青）で、延長に入れば EXTRA と何回目か。
    /// </summary>
    public string PeriodLabel => Rules?.PointRules is null ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"ROUND {MatchRound}/{Rules?.Rounds ?? 0}")
        : Lawless ? "NO RULES" : MatchRound > 1 ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{PointsScore}  EXTRA {MatchRound - 1}") : PointsScore;

    /// <summary>試合の後の見出しの下に出す物: ふつうの試合は決まったラウンド（R2）、一本を取り合う試合は本数。</summary>
    public string FinalLabel => Rules?.PointRules is null ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"R{MatchRound}") : PointsScore;

    private string PointsScore => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{PointsOf(Player)} - {PointsOf(Cpu)}");

    /// <summary>まだ一本になっていない反則の数。</summary>
    public int FoulsOf(Fighter fighter) => _fouls.GetValueOrDefault(fighter);

    private void ResetPoints()
    {
        _pointCalls.Clear();
        _points.Clear();
        _fouls.Clear();
        _lostWhileDown.Clear();
        _startLines.Clear();
        _freshWeapon.Clear();
        _freshOffWeapon.Clear();
        _offReady.Clear();
        _pendingPoint = null;
        InReset = false;
        _tosses.Clear();
        _leftHanded.Clear();
    }

    /// <summary>この歩の <paramref name="attacker"/> の当たりのうち、一本になる的（無ければ null）。倒れている相手・自分が倒れているときは取らない。</summary>
    private PointTarget? ScoredTarget(Fighter attacker, PointRules rules)
    {
        if (attacker.State != FighterState.Standing || WeaponOf(attacker) is not { } weapon)
        {
            return null;
        }

        foreach (var hit in WeaponHits)
        {
            if (hit.Attacker == attacker && hit.Victim != attacker && BetweenFighters(attacker, hit.Victim) && hit.Victim.State == FighterState.Standing
                && rules.Judge(ReadStrike(hit, hit.Weapon ?? weapon)) is { } target)
            {
                return target;
            }
        }

        return null;
    }

    /// <summary>当たりを、武器の向き（局所: +X が切っ先、刃は −Y）と、打たれた側の胸の向き（+Z が前）から見た量にする。</summary>
    internal static StrikeReading ReadStrike(in WeaponHitEvent hit, Weapon weapon)
    {
        var inverse = Quaternion.Conjugate(hit.WeaponOrientation); // 当たった瞬間の向き（歩の終わりには振りが先へ進んでいる）
        var point = Vector3.Transform(hit.Point - hit.WeaponPosition, inverse);
        var length = hit.Swing.Length();
        var swing = length > 1e-6f ? Vector3.Transform(hit.Swing / length, inverse) : Vector3.UnitZ;
        var across = MathF.Sqrt((swing.Y * swing.Y) + (swing.Z * swing.Z));
        var edge = across > 1e-6f ? MathF.Acos(Math.Clamp(-swing.Y / across, -1f, 1f)) : MathF.PI * 0.5f;
        var axis = MathF.Acos(Math.Clamp(swing.X, -1f, 1f));
        var around = Vector3.Transform(hit.Point - hit.Victim.ChestPosition, Quaternion.Conjugate(hit.Victim.TorsoOrientation));
        var flank = MathF.Atan2(MathF.Abs(around.X), around.Z);
        return new StrikeReading(hit.Zone, hit.Part, hit.Speed, Weapon.TipOf(weapon.Kind).X - point.X, float.RadiansToDegrees(edge), float.RadiansToDegrees(axis), float.RadiansToDegrees(flank),
            float.RadiansToDegrees(MathF.Asin(Math.Clamp(length > 1e-6f ? -hit.Swing.Y / length : 0f, -1f, 1f))));
    }

    /// <summary>1 歩ぶんの判定（ラウンド中、<see cref="CheckFinish"/> の前）。</summary>
    internal void CheckPoints(PointRules rules, float dt)
    {
        foreach (var fighter in _fighters)
        {
            if (WeaponOf(fighter) is { } held)
            {
                _freshWeapon.TryAdd(fighter, held.Body.Grid.FilledCount);
            }

            if (OffWeaponOf(fighter) is { } second)
            {
                _freshOffWeapon.TryAdd(fighter, second.Body.Grid.FilledCount);
            }
        }

        if (_pendingPoint is { } first)
        {
            var other = first.Fighter == Player ? Cpu : Player;
            if (ScoredTarget(other, rules) is not null)
            {
                _pendingPoint = null;
                _pointCalls.Add(new PointCall(null, "AIUCHI", false, _time, MatchRound));
                CallAiuchi();
                ShowMessage("AIUCHI", 1f);
                return;
            }

            _pendingLeft -= dt;
            if (_pendingLeft <= 0f)
            {
                _pendingPoint = null;
                GivePoint(first.Fighter, first.Target.Name, rules);
            }

            return;
        }

        var red = ScoredTarget(Player, rules);
        var blue = ScoredTarget(Cpu, rules);
        if (red is not null && blue is not null)
        {
            _pointCalls.Add(new PointCall(null, "AIUCHI", false, _time, MatchRound));
            CallAiuchi();
            ShowMessage("AIUCHI", 1f);
            return;
        }

        if ((red ?? blue) is { } target)
        {
            _pendingPoint = (red is not null ? Player : Cpu, target);
            _pendingLeft = rules.AiuchiSeconds;
            return;
        }

        (Fighter Fighter, string Why)[] fouls = [.. new[] { Player, Cpu }.Select(f => (f, FoulOf(f))).Where(f => f.Item2 is not null).Select(f => (f.f, f.Item2!))];
        if (Counting)
        {
            return; // 数えている間に立っている側が居る所は、審判が下がらせたコーナー（白線の外）: 反則ではない
        }

        if (_resumeHold > 0f)
        {
            if (RoundLeft <= 0f)
            {
                return; // 数えている間に時計が切れていた: 戻って始めずに、同じ歩の TimeUpOnPoints が決める
            }

            Call("YAME", FlagSignal.BothUp);
            BeginReset("YAME", "HAJIME"); // ダウンから立ち直った: 一本の後と同じく、両者を開始線へ戻してから始める
            return;
        }

        if (fouls.Length > 0)
        {
            GiveFouls(fouls, rules);
        }
    }

    /// <summary>反則（武器を落とす・場外）。倒れている間に放した武器は、立ったときに反則なしで持ち直させる。</summary>
    private string? FoulOf(Fighter fighter)
    {
        var armed = _leftHanded.Contains(fighter) ? HoldsMain(fighter) : fighter.Wields(WeaponHand) && WeaponOf(fighter) is not null;
        var offMissing = OffKindOf(fighter) is not null && !_leftHanded.Contains(fighter) && !HoldsOffWeapon(fighter) && !fighter.ArmSevered(SupportHand);
        if (HoldsOffWeapon(fighter))
        {
            _offReady.Add(fighter);
        }
        else if (_offReady.Remove(fighter) && offMissing)
        {
            armed = false; // 二刀流の片方を落とした（倒れている間なら、主の武器と同じく反則なしで持ち直させる）
        }

        if (fighter.IsDead || fighter.State != FighterState.Standing)
        {
            if (!armed)
            {
                _lostWhileDown.Add(fighter);
            }

            return null;
        }

        if (!armed || offMissing && _lostWhileDown.Contains(fighter))
        {
            return _lostWhileDown.Contains(fighter) ? "" : "DROP";
        }

        _lostWhileDown.Remove(fighter);
        return Layout.Court is not null && Layout.EdgeDistance(fighter.PelvisPosition) < Layout.Half - Layout.PlayHalf ? "OUT" : null;
    }

    /// <summary>同じ歩に起きた反則をまとめて付ける。両者が同時に一本ぶんの反則に達したら相殺（どちらの一本にもならない）。理由の無い物（倒れて放した武器）は「やめ」だけ。</summary>
    private void GiveFouls(IReadOnlyList<(Fighter Fighter, string Why)> fouls, PointRules rules)
    {
        var called = fouls.Where(f => f.Why.Length > 0).ToList();
        Call("YAME", FlagSignal.BothUp);
        foreach (var (fighter, why) in called)
        {
            _pointCalls.Add(new PointCall(fighter, why, false, _time, MatchRound));
            _fouls[fighter] = FoulsOf(fighter) + 1;
            Call("HANSOKU", FlagSignal.Foul, fighter);
        }

        var reached = called.Where(f => FoulsOf(f.Fighter) >= rules.FoulLimit).Select(f => f.Fighter).ToList();
        foreach (var fighter in reached)
        {
            _fouls[fighter] = 0;
        }

        if (reached.Count == 1)
        {
            GivePoint(reached[0] == Player ? Cpu : Player, "HANSOKU", rules);
            return;
        }

        if (RoundLeft <= 0f)
        {
            return; // 一本と同じ: 時計が切れていれば、同じ歩の TimeUpOnPoints が決める
        }

        BeginReset(called.Count == 0 ? "YAME" : $"HANSOKU — {string.Join(" / ", called.Select(f => f.Fighter == Player ? RedLabel : BlueLabel))}", "HAJIME");
    }

    private void GivePoint(Fighter fighter, string name, PointRules rules)
    {
        _points[fighter] = PointsOf(fighter) + 1;
        Call(name == "HANSOKU" ? "IPPON" : name, FlagSignal.Award, fighter);
        _pointCalls.Add(new PointCall(fighter, name, true, _time, MatchRound));
        // 本戦は先に決まった本数、延長は先に 1 本。
        if (PointsOf(fighter) >= rules.Points || MatchRound > 1)
        {
            WinOnPoints(fighter, $"{name} ARI");
            return;
        }

        if (RoundLeft <= 0f)
        {
            return; // 時間が切れてから決まった一本: 開始線へは戻らず、同じ歩の TimeUpOnPoints が本数で決める（同数なら延長）
        }

        BeginReset($"{name} ARI — {(fighter == Player ? RedLabel : BlueLabel)}", "HAJIME");
    }

    private void WinOnPoints(Fighter winner, string call)
    {
        var red = winner == Player;
        // 判定の言葉を持つので、K.O. とは数えない（一本勝負と同じ）。
        Decision = $"{(red ? RedLabel : BlueLabel)} {(red ? "WIN" : "WINS")} {PointsOf(winner)}-{PointsOf(red ? Cpu : Player)}";
        EndRound(cpuWon: !red, call);
    }

    /// <summary>時間切れ: 本数の多い方の勝ち。同数で延長が残っていれば延長へ。決まらなければ false（判定へ）。相打ちの間を待っている打ちは先に決める。</summary>
    private bool TimeUpOnPoints(MatchRules rules)
    {
        if (_pendingPoint is not null || Counting) // 倒れている側を、時計が救わない: 数え終えてから（10 カウントなら負け、立てば本数で）決める
        {
            RoundLeft = 0f;
            return true;
        }

        Call("YAME", FlagSignal.BothUp);
        var lead = PointsOf(Player) - PointsOf(Cpu);
        if (lead != 0)
        {
            WinOnPoints(lead > 0 ? Player : Cpu, "TIME");
            MatchOver = true;
            return true;
        }

        if (MatchRound >= rules.Rounds)
        {
            return false;
        }

        MatchRound++;
        RoundLeft = rules.RoundSeconds;
        RestartMatchClock();
        BeginReset("TIME", "ENCHO");
        return true;
    }

    /// <summary>「やめ」: 両者を開始線へ戻す。始めと入れ替わった側に居れば、すれ違わずに済む線を選ぶ。</summary>
    private void BeginReset(string call, string resume)
    {
        InReset = true;
        _resetElapsed = 0f;
        _tosses.Clear();
        _resumeCall = resume;
        _pendingPoint = null;
        var center = Layout.Center;
        var half = Layout.StartGap * 0.5f;
        var redSide = Player.PelvisPosition.Z <= Cpu.PelvisPosition.Z ? -half : half;
        _startLines[Player] = center + new Vector3(0f, 0f, redSide);
        _startLines[Cpu] = center + new Vector3(0f, 0f, -redSide);
        ShowMessage(call, 1.8f);
    }

    /// <summary>「やめ」の間を 1 歩進める。両者が武器を持って開始線に立てば「始め」。上限の時間で持てない側は続けられず負け。</summary>
    private void UpdateReset(MatchRules rules, PointRules points, float dt)
    {
        _resetElapsed += dt;
        CheckFinish(); // 「やめ」の直前の打ちで死んでいることがある
        if (RoundOver)
        {
            InReset = false;
            MatchOver = true;
            return;
        }

        foreach (var fighter in _fighters)
        {
            if (WeaponOf(fighter) is { } held && _freshWeapon.TryGetValue(fighter, out var fresh) && held.Body.Grid.FilledCount < fresh * SpentWeaponShare)
            {
                LetGo(fighter, HandOf(held), otherLetsGoToo: true); // 折れた武器は取り替える
            }

            if (OffWeaponOf(fighter) is { } second && _freshOffWeapon.TryGetValue(fighter, out var whole) && second.Body.Grid.FilledCount < whole * SpentWeaponShare)
            {
                LetGo(fighter, SupportHand, otherLetsGoToo: false);
            }

            if (OffKindOf(fighter) is not null && !HoldsOffWeapon(fighter))
            {
                _offSuppliedAfterRound.Remove(fighter);
                _freshOffWeapon.Remove(fighter);
            }

            if (!HoldsMain(fighter))
            {
                _suppliedAfterRound.Remove(fighter); // 休みに 1 本の決まりは、休みの支給のもの
                _freshWeapon.Remove(fighter);
            }
        }

        UpdateTosses(points, dt);
        bool Ready(Fighter f)
        {
            var off = _startLines[f] - f.PelvisPosition;
            off.Y = 0f;
            return f.State == FighterState.Standing && HoldsMain(f) && !AwaitsWeapon(f) && off.Length() <= rules.CornerArrive * 2f;
        }

        if (_resetElapsed < points.ReadySeconds || (_resetElapsed < points.ResetSeconds && !(Ready(Player) && Ready(Cpu))))
        {
            return;
        }

        InReset = false;
        _tosses.Clear();
        var cannot = _fighters.Where(f => f.State == FighterState.Standing && !HoldsMain(f)).ToList();
        if (cannot.Count > 1)
        {
            Decision = "DRAW"; // どちらも武器を持てない
            MatchOver = true;
            ShowMessage(Decision, 1e6f);
            return;
        }

        if (cannot.Count == 1)
        {
            var unable = cannot[0];
            EndRound(cpuWon: unable == Player, "UNABLE TO CONTINUE"); // 武器を持てない（腕が使えない）
            MatchOver = true;
            return;
        }

        _lostWhileDown.Clear();
        _offReady.Clear(); // 「やめ」の間に外した・支給できなかった 2 本目は、始めてから落とした物ではない（握っていれば次の歩で入る）
        ShowMessage(_resumeCall, 1f);
        Call(ResumeWord(points), FlagSignal.Lowered);
    }

    /// <summary>始め直す声: 1 本取った後は「二本目」、並んで次で決まるなら「勝負」、延長は「延長、始め」。取る前の始め直し（場外・ダウン）は「始め」。</summary>
    private string ResumeWord(PointRules points)
    {
        if (_resumeCall == "ENCHO")
        {
            return "ENCHO";
        }

        var fresh = _pointCalls.FindLastIndex(c => c.Point) is var last and >= 0 && last == _pointCalls.Count - 1; // 直前の宣告が一本
        return !fresh || MatchRound > 1 ? "HAJIME" : PointsOf(Player) == PointsOf(Cpu) && PointsOf(Player) == points.Points - 1 ? "SHOBU" : "NIHONME";
    }

    /// <summary>相打ち: 両旗を前で交わし、試合は止めない（少しして旗を下ろす）。</summary>
    private void CallAiuchi()
    {
        Call("AIUCHI", FlagSignal.Crossed);
        Call("", FlagSignal.Lowered);
    }

    /// <summary>「やめ」の間の指令: 開始線へ歩き、武器の構え（<see cref="FormSwordsman.GuardCommand"/>）で相手を向く。</summary>
    private FighterCommand ResetCommand(Fighter self, Fighter opponent)
    {
        var walk = KeepFooting(self, WalkTo(self, opponent, _startLines[self], Vector3.Zero, walk: 1f));
        var ready = walk;
        if (HoldsMain(self) && WeaponOf(self) is { } weapon && FormSwordsman.HasForms(weapon.Kind))
        {
            var sense = ArmedSense(self, opponent);
            ready = (_leftHanded.Contains(self)
                ? LeftHanded.Command(ReadyCommand(self, weapon.Kind, LeftHanded.Sense(sense), LeftHanded.Flip(walk.FaceDirection)))
                : ReadyCommand(self, weapon.Kind, sense, walk.FaceDirection)) with { MoveWorld = walk.MoveWorld };
        }

        return ReachForToss(self, ready);
    }

    /// <summary>構えて立つ指令: 自分の構えから技を出す選手・二刀流の選手は自分の構え（<see cref="SwordsmanBot.ReadyGuard"/>）、ほかは武器の教科書の構え。</summary>
    private FighterCommand ReadyCommand(Fighter self, WeaponKind weapon, in FighterSense sense, Vector3 face) =>
        FormSwordsman.ReadyGuardOf(ControlOf(self)) is { } own
            ? MiniRing.Motion.MotionImitation.ToCommand(own, sense, face, 0f, _tuning.WalkSpeed, _tuning.MaxTorsoTwistRadians)
            : FormSwordsman.GuardCommand(weapon, sense, face, _tuning.WalkSpeed, _tuning.MaxTorsoTwistRadians);
}
