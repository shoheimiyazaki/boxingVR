using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Arena;

/// <summary>
/// 上段の受けの構えの単体の性能評価（<c>stancelab</c>）。試合の中でボットが使うかは問わず、構えそのものの強さを測る。
/// <para>(1) 静止の防御: 受け手は構え（通常の構え / 上段・切っ先上 / 上段・切っ先下）を取って止まるだけ（<see cref="HoldControl"/>。体はバネで目標を追う）。
/// 打ち手は決まった経路で、受け手の頭へ武器を頭の上から振り下ろす（<see cref="ChopControl"/>。頭の位置に合わせて間合いと高さを取る）。
/// 武器ごと・振りの速さごとに、頭に当たったか・受けたか（頭より先に刀に触れた）・頭の欠けを数える。</para>
/// <para>(2) 間に合う遅れ: 受け手は通常の構えで待ち、打ち手が振りかぶり始めてから <c>遅れ</c> 秒後に目標を上段の構えへ切り替える。遅れを変えて、受けが間に合う限りを測る。</para>
/// <para>(3) 構えまでの時間: 通常の構えから上段の構えへ目標を切り替え、握りの位置・刀の向きが目標へ着くまでの時間を測る。</para>
/// </summary>
internal static class StanceLab
{
    private const float Dt = 1f / 240f;

    /// <summary>構え 1 つ: 名前と静止の目標（体フレーム）。</summary>
    internal sealed record Stance(string Name, MotionFrame Frame);

    public static IReadOnlyList<Stance> Stances(MotionFrame neutral) =>
    [
        new("通常の構え", neutral),
        new("上段・切っ先上（u1）", HoldControl.Parse("0.25,0.40,0.53,-1.77,0.81,2.03", SwordForms.KatanaSpacing)),
        new("上段・切っ先下（u2d）", HoldControl.Parse("0.38,0.67,0.39,-0.65,-0.30,2.85", SwordForms.KatanaSpacing)),
    ];

    /// <summary>頭を打つ打ち手の武器。</summary>
    public static IReadOnlyList<WeaponKind> Weapons { get; } = [WeaponKind.Katana, WeaponKind.Longsword, WeaponKind.IronSword, WeaponKind.Staff, WeaponKind.Jo, WeaponKind.Bat, WeaponKind.WoodenClub];

    /// <summary>1 本の結果。時刻は秒（接触の無いものは -1）。</summary>
    internal sealed record Result(WeaponKind Weapon, float Downswing, int Seed, bool HeadHit, float FirstHeadHit, float FirstClash, bool Blocked, int HeadCells, float Concussion,
        bool Killed, float WindupAt, float StrikeAt, float HeadSpeed, float Reach)
    {
        /// <summary>予告の時間: 振りかぶり始めから、頭へ当たる（または刀に触れる）まで。</summary>
        public float Warning => Contact < 0f || WindupAt < 0f ? -1f : Contact - WindupAt;

        /// <summary>最初の接触（頭への当たり・刀への触れの早い方）。</summary>
        public float Contact => new[] { FirstHeadHit, FirstClash }.Where(x => x >= 0f).DefaultIfEmpty(-1f).Min();
    }

    /// <summary>振りかぶりの始まりの時刻の共有（打ち手が立て、受け手が遅れを数える）。</summary>
    internal sealed class Cue
    {
        public float WindupAt { get; set; } = -1f;
    }

    public static Result Run(WeaponKind weapon, Stance stance, int seed, float downswing, float seconds, float? reactDelay = null, Stance? reactTo = null, FrameRecorder? recorder = null)
    {
        var cue = new Cue();
        IFighterControl defender = reactDelay is { } delay && reactTo is { } to
            ? new DelayedSwitch(stance.Frame, to.Frame, cue, delay)
            : new HoldControl(stance.Frame);
        var attacker = new ChopControl(weapon, downswing * (1f + (((2f * new Random(seed).NextSingle()) - 1f) * 0.1f)), cue, ((2f * new Random(seed + 17).NextSingle()) - 1f) * 0.04f);
        var twoHanded = FormSwordsman.Spacing(weapon) > 0f;
        var corners = new BoxingCorners("受け手", _ => defender, _ => attacker,
            CpuWeapon: WeaponKind.Katana, PlayerWeapon: weapon, CpuTwoHanded: true, PlayerTwoHanded: twoHanded, CpuWear: HandWear.Glove);
        using var game = new BoxingGame(VersusLab.Tuning, seed, corners);
        var victim = game.Cpu.Voxels!;
        var headStart = victim.Parts.Where(p => p.Kind == BodyPartKind.Head).Sum(p => p.Body.Grid.FilledCount);
        var katana = game.WeaponOf(game.Cpu)!;
        var theirWeapon = game.WeaponOf(game.Player)!;
        var theirs = new[] { theirWeapon.Body }.ToHashSet();
        float firstHead = -1f, firstClash = -1f, headSpeed = 0f;
        for (var t = 0f; t < seconds; t += Dt)
        {
            game.Step(default, Dt);
            recorder?.Frame(game, t, $"{stance.Name}{(reactDelay is { } d ? $"  遅れ {d:0.00} s" : string.Empty)}", $"{weapon} 振り下ろし {downswing:0.00} s", null, game.Cpu.HeadPosition);
            foreach (var body in theirs.ToArray())
            {
                foreach (var cut in game.RecentCuts)
                {
                    if (cut.SnappedFor(body) is { } fragment)
                    {
                        theirs.Add(fragment);
                    }
                }
            }

            // 振りかぶりの途中の接触（構えの刀を打ち手の刀が掃く）は数えない。振り下ろしの目標を動かし始めてからの接触だけを見る。
            var striking = attacker.StrikeAt >= 0f && t >= attacker.StrikeAt;
            if (striking && firstClash < 0f && game.RecentCuts.Any(c => (c.A == katana.Body && theirs.Contains(c.B)) || (c.B == katana.Body && theirs.Contains(c.A))))
            {
                firstClash = t;
            }

            foreach (var h in game.WeaponHits.Where(h => striking && h.Attacker == game.Player && h.Part == BodyPartKind.Head))
            {
                (firstHead, headSpeed) = firstHead < 0f ? (t, h.Speed) : (firstHead, headSpeed);
            }

            if (game.Cpu.IsDead)
            {
                break;
            }
        }

        var cells = headStart - victim.Parts.Where(p => p.Kind == BodyPartKind.Head).Sum(p => p.Body.Grid.FilledCount);
        var blocked = firstClash >= 0f && (firstHead < 0f || firstClash < firstHead);
        return new Result(weapon, downswing, seed, firstHead >= 0f, firstHead, firstClash, blocked, cells, game.Cpu.Concussion, game.Cpu.IsDead, cue.WindupAt, attacker.StrikeAt, headSpeed, attacker.ReachMiss);
    }

    /// <summary>構えまでの時間の結果。</summary>
    internal sealed record Transition(float T50, float T90, float TAngle, float Distance, float AngleDeg);

    /// <summary>構えまでの時間 1 本: 通常の構えから行き先の構えへ、時刻 switchAt に目標を切り替える。</summary>
    public static Transition RunTransition(Stance from, Stance to, int seed, float switchAt, float seconds)
    {
        var control = new SwitchControl(from.Frame, to.Frame, switchAt);
        var corners = new BoxingCorners("受け手", _ => control, _ => new StandGuard(), CpuWeapon: WeaponKind.Katana, CpuTwoHanded: true, CpuWear: HandWear.Glove);
        using var game = new BoxingGame(VersusLab.Tuning, seed, corners);
        var katana = game.WeaponOf(game.Cpu)!;
        var trace = new List<(float T, Vector3 Pos, Vector3 Blade)>();
        for (var t = 0f; t < seconds; t += Dt)
        {
            game.Step(default, Dt);
            var s = game.World.GetState(katana.Body.BodyId);
            var frame = game.Cpu.Frame;
            trace.Add((t, frame.WorldToLocal(s.Position), frame.InverseRotate(Vector3.Transform(Vector3.UnitX, s.Orientation))));
        }

        // 位置は受け手の体フレーム（肩の中心・向き）で見る。最後の 0.5 秒の平均を「着いた先」とする。
        var tail = trace.Where(x => x.T > seconds - 0.5f).ToList();
        var final = tail.Aggregate(Vector3.Zero, (a, x) => a + x.Pos) / tail.Count;
        var finalBlade = Vector3.Normalize(tail.Aggregate(Vector3.Zero, (a, x) => a + x.Blade));
        var before = trace.Last(x => x.T <= switchAt);
        var distance = (final - before.Pos).Length();
        float After(Func<(float T, Vector3 Pos, Vector3 Blade), bool> reached) => trace.Where(x => x.T > switchAt).Where(reached).Select(x => x.T - switchAt).DefaultIfEmpty(float.NaN).First();
        var t50 = After(x => (final - x.Pos).Length() <= 0.5f * distance);
        var t90 = After(x => (final - x.Pos).Length() <= 0.1f * distance);
        // 刀の向きが着いた先から 15° 以内に入った最初の時刻
        var tAngle = After(x => MathF.Acos(Math.Clamp(Vector3.Dot(x.Blade, finalBlade), -1f, 1f)) <= 15f * MathF.PI / 180f);
        var turned = MathF.Acos(Math.Clamp(Vector3.Dot(before.Blade, finalBlade), -1f, 1f)) * 180f / MathF.PI;
        return new Transition(t50, t90, tAngle, distance, turned);
    }

    private sealed class SwitchControl(MotionFrame from, MotionFrame to, float at) : IFighterControl
    {
        private readonly HoldControl _from = new(from);
        private readonly HoldControl _to = new(to);
        private float _t;

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            _t += dt;
            return _t < at ? _from.Read(sense, dt) : _to.Read(sense, dt);
        }
    }

    /// <summary>打ち手が振りかぶり始めてから <c>delay</c> 秒後に、目標を切り替える受け手。</summary>
    private sealed class DelayedSwitch(MotionFrame from, MotionFrame to, Cue cue, float delay) : IFighterControl
    {
        private readonly HoldControl _from = new(from);
        private readonly HoldControl _to = new(to);
        private float _t;

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            _t += dt;
            return cue.WindupAt >= 0f && _t >= cue.WindupAt + delay ? _to.Read(sense, dt) : _from.Read(sense, dt);
        }
    }

    /// <summary>
    /// 頭へ振り下ろす打ち手（決まった経路）: 間合いと握りの高さを相手の頭に合わせて取り、中段で構え → 頭の上へ振りかぶり → 頭へ振り下ろす。
    /// 目標（握りの位置・刃の向き）を渡すだけで、体はバネで追う（姿勢は書き込まない）。振り下ろしは、目標を <c>downswing</c> 秒で振りかぶりの位置から打つ位置へ動かす。
    /// </summary>
    private sealed class ChopControl(WeaponKind weapon, float downswing, Cue cue, float lateral) : IFighterControl
    {
        private const float ApproachSeconds = 3.6f;
        private const float RaiseSeconds = 0.45f;
        private const float HoldSeconds = 0.15f;
        private const float StrikeElevation = -0.3f; // 打つときの刃の向き（水平から下へ [rad]）。刃先が頭に届く
        private const float AimDown = -0.45f;      // 狙いの高さ（頭の中心から [腕の長さ]）
        private const float AimThrough = 0.45f;    // 狙いの奥行き（頭の中心から奥へ [腕の長さ]）
        private const float StrikeForward = 0.5f;     // 打つときの握りの前（腕の長さ）
        private readonly float _spacing = FormSwordsman.Spacing(weapon);
        private float _t;

        public float StrikeAt { get; private set; } = -1f;

        /// <summary>間合いの合わせ損ね [m]（振りかぶり始めの時点で、あるべき間合いとのずれ）。</summary>
        public float ReachMiss { get; private set; }

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            _t += dt;
            var reach = sense.ArmReach;
            var head = sense.Self.WorldToLocal(sense.OpponentHead) / reach;
            var tip = (Weapon.TipOf(weapon).X - Weapon.GripOf(weapon).X) / reach;
            var bladeStrike = SwordForms.Direction(0f, StrikeElevation);
            // 刃先が頭の位置に来る握り: 握り = 頭 − 刃 × 刃の長さ
            var aim = head + new Vector3(0f, AimDown, AimThrough); // 頭の中心より少し下・奥を狙い、振りの途中で頭の上から当たるようにする
            var strikeHand = new Vector3(aim.X + (lateral / reach), aim.Y - (bladeStrike.Y * tip), aim.Z - (bladeStrike.Z * tip));
            var wantZ = StrikeForward;
            var move = Vector3.Zero;
            if (_t < ApproachSeconds)
            {
                var dz = (strikeHand.Z - wantZ) * reach; // 正 = 遠すぎる（前へ詰める）
                var toward = sense.OpponentChest - sense.Self.Origin;
                toward.Y = 0f;
                move = toward.LengthSquared() > 1e-6f ? Vector3.Normalize(toward) * Math.Clamp(dz * 3f, -1f, 1f) : Vector3.Zero;
            }

            var readyBlade = SwordForms.Direction(0f, 1.2f); // 構えは刃を立てて持つ（振りかぶりへ上げる間に、相手の頭を掃かない）
            var ready = SwordForms.Block(new Vector3(0.1f, 0.25f, 0.35f), readyBlade, SwordForms.EdgeFor(readyBlade, 0f), _spacing);
            var windupHand = new Vector3(0f, strikeHand.Y + 0.55f, 0.1f);
            var windupBlade = SwordForms.Direction(MathF.PI, 0.8f);
            var windup = SwordForms.Block(windupHand, windupBlade, SwordForms.EdgeFor(windupBlade, 0f), _spacing);
            var strikeHandFixed = new Vector3(strikeHand.X, strikeHand.Y, wantZ);
            var strike = SwordForms.Block(strikeHandFixed, bladeStrike, SwordForms.EdgeFor(bladeStrike, 0f), _spacing);
            var frame = Mix(ready, ready, 0f);
            var raiseAt = ApproachSeconds;
            var strikeAt = raiseAt + RaiseSeconds + HoldSeconds;
            if (_t >= raiseAt)
            {
                if (cue.WindupAt < 0f)
                {
                    cue.WindupAt = _t;
                    ReachMiss = (strikeHand.Z - wantZ) * reach;
                }

                frame = Mix(ready, windup, Smooth((_t - raiseAt) / RaiseSeconds));
            }

            if (_t >= strikeAt)
            {
                StrikeAt = StrikeAt < 0f ? _t : StrikeAt;
                frame = Mix(windup, strike, Math.Clamp((_t - strikeAt) / downswing, 0f, 1f));
            }

            var face = sense.OpponentChest - sense.Self.Origin;
            face.Y = 0f;
            face = face.LengthSquared() > 1e-6f ? Vector3.Normalize(face) : sense.Self.Forward;
            return MotionImitation.ToCommand(frame, sense, face, 0f, 1f, 0.5f, move) with { Stance = SwordForms.KatanaFeet };
        }

        private static float Smooth(float u) => u <= 0f ? 0f : u >= 1f ? 1f : u * u * (3f - (2f * u));

        private static MotionFrame Mix(MotionFrame a, MotionFrame b, float u)
        {
            var blade = SwordForms.Slerp(a.Blade, b.Blade, u);
            var edge = SwordForms.Slerp(a.Edge, b.Edge, u);
            var right = Vector3.Lerp(a.Right, b.Right, u);
            var left = Vector3.Lerp(a.Left, b.Left, u);
            return new MotionFrame(right, left, blade, SwordMotion.Perpendicular(edge, blade), Vector3.Zero, 0f, Vector3.Zero);
        }
    }

    public static int Run(Options o, SwordLibraryLab.Library library)
    {
        var seeds = o.Int("seeds", 3, min: 1);
        var firstSeed = o.Int("seed", 1);
        var seconds = o.Float("seconds", 5.8f, min: 1f);
        var parallel = o.Int("parallel", 2, min: 1);
        var stances = Stances(library.Guards[WeaponKind.Katana]);
        var weapons = o.Get("only") is { } only ? [.. Weapons.Where(w => only.Split(',').Contains(w.ToString(), StringComparer.OrdinalIgnoreCase))] : Weapons;
        var speeds = new[] { 0.25f, 0.4f };
        var delays = new[] { 0f, 0.2f, 0.4f, 0.6f, 0.8f };

        if (o.Get("video") is { } video)
        {
            // --video a.mp4 --stance 1 --only katana [--delay 0.1] [--downswing 0.25] [--seed 1]: 1 本だけ撮る。
            using var recorder = new FrameRecorder(video, 1280, 720, 30);
            var delay = o.Get("delay") is null ? (float?)null : o.Float("delay", 0f);
            var r = Run(weapons[0], delay is null ? stances[o.Int("stance", 1, min: 0)] : stances[0], firstSeed, o.Float("downswing", 0.25f, min: 0.05f), seconds,
                delay, delay is null ? null : stances[o.Int("stance", 1, min: 0)], recorder);
            Console.WriteLine(Summary(r));
            return 0;
        }

        var text = new StringBuilder();
        text.AppendLine(string.Create(CultureInfo.InvariantCulture, $"# 上段の受けの構えの単体評価（stancelab、LogicVersion {MiniRing.Bots.BoxerBot.LogicVersion}）"));
        text.AppendLine();
        text.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"受け手は日本刀を持ち、決まった構えを取って止まる（打たない・動かない。体はバネで目標を追う）。打ち手は {weapons.Count} 種の武器（{string.Join("・", weapons)}）で、受け手の頭へ頭の上から振り下ろす（決まった経路。目標の振りかぶり → 打つ位置の移動は {string.Join(" / ", speeds.Select(s => s.ToString("0.00", CultureInfo.InvariantCulture)))} 秒）。種 {firstSeed}..{firstSeed + seeds - 1}（振りの速さ ±10 %・左右 ±4 cm）。"));
        text.AppendLine("頭に当たった = 打ち手の武器が頭の部位を打った。受けた = 頭に当たるより先に武器が受け手の刀に触れた。外れ = どちらでもない。");
        text.AppendLine();

        // (1) 静止の防御
        var staticJobs = (from s in stances from w in weapons from v in speeds from seed in Enumerable.Range(firstSeed, seeds) select (s, w, v, seed)).ToList();
        var staticResults = new Result[staticJobs.Count];
        Parallel.For(0, staticJobs.Count, new ParallelOptions { MaxDegreeOfParallelism = parallel }, i => staticResults[i] = Run(staticJobs[i].w, staticJobs[i].s, staticJobs[i].seed, staticJobs[i].v, seconds));
        text.AppendLine("## 1. 静止の防御（構え別の合計）");
        text.AppendLine();
        text.AppendLine("| 構え | 本 | 頭に当たった | 頭に当たらなかった | うち刀で受けた | 頭に当たった時の武器の速さ [m/s] | 脳しんとう/本 | 死 |");
        text.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|");
        foreach (var s in stances)
        {
            var r = staticResults.Where((_, i) => staticJobs[i].s == s).ToList();
            text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"| {s.Name} | {r.Count} | {r.Count(x => x.HeadHit)} | {r.Count(x => !x.HeadHit)} | {r.Count(x => !x.HeadHit && x.Blocked)} | {(r.Any(x => x.HeadHit) ? r.Where(x => x.HeadHit).Average(x => x.HeadSpeed).ToString("0.0", CultureInfo.InvariantCulture) : "-")} | {r.Average(x => x.Concussion):0.00} | {r.Count(x => x.Killed)} |"));
        }

        text.AppendLine();
        text.AppendLine("### 武器別・振りの速さ別（頭に当たった本 /（受けた本）/ 本数）");
        text.AppendLine();
        text.AppendLine("| 武器 | 振り [s] | " + string.Join(" | ", stances.Select(s => s.Name)) + " | 通常の構えへの予告 [s]（振りかぶりから接触） | 当たる速さ [m/s] |");
        text.AppendLine("|---|---:|" + string.Concat(stances.Select(_ => "---|")) + "---:|---:|");
        foreach (var w in weapons)
        {
            foreach (var v in speeds)
            {
                var cells = stances.Select(s =>
                {
                    var r = staticResults.Where((_, i) => staticJobs[i].s == s && staticJobs[i].w == w && staticJobs[i].v == v).ToList();
                    return string.Create(CultureInfo.InvariantCulture, $"{r.Count(x => x.HeadHit)}（受 {r.Count(x => x.Blocked)}）/ {r.Count}");
                });
                var neutral = staticResults.Where((_, i) => staticJobs[i].s == stances[0] && staticJobs[i].w == w && staticJobs[i].v == v).ToList();
                var warn = neutral.Where(x => x.Warning >= 0f).Select(x => x.Warning).ToList();
                var hitSpeed = neutral.Where(x => x.HeadHit).Select(x => x.HeadSpeed).ToList();
                text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                    $"| {w} | {v:0.00} | {string.Join(" | ", cells)} | {(warn.Count == 0 ? "-" : warn.Average().ToString("0.00", CultureInfo.InvariantCulture))} | {(hitSpeed.Count == 0 ? "-" : hitSpeed.Average().ToString("0.0", CultureInfo.InvariantCulture))} |"));
            }
        }

        // (2) 間に合う遅れ
        var reactJobs = (from s in stances.Skip(1) from d in delays from w in weapons from v in speeds from seed in Enumerable.Range(firstSeed, seeds) select (s, d, w, v, seed)).ToList();
        var reactResults = new Result[reactJobs.Count];
        Parallel.For(0, reactJobs.Count, new ParallelOptions { MaxDegreeOfParallelism = parallel }, i => reactResults[i] = Run(reactJobs[i].w, stances[0], reactJobs[i].seed, reactJobs[i].v, seconds, reactJobs[i].d, reactJobs[i].s));
        text.AppendLine();
        text.AppendLine("## 2. 間に合う遅れ（通常の構えで待ち、打ち手が振りかぶり始めてから「遅れ」秒後に上段の構えへ目標を切り替える）");
        text.AppendLine();
        text.AppendLine("各欄は 頭に当たった本 / 本数（全武器・全種）。受けた本は括弧。振り [s] は打ち手の振り下ろしの目標の動きの長さ。");
        text.AppendLine();
        foreach (var s in stances.Skip(1))
        {
            text.AppendLine(string.Create(CultureInfo.InvariantCulture, $"### {s.Name}"));
            text.AppendLine();
            text.AppendLine("| 振り [s] | " + string.Join(" | ", delays.Select(d => $"遅れ {d:0.00}"))+ " |");
            text.AppendLine("|---:|" + string.Concat(delays.Select(_ => "---|")));
            foreach (var v in speeds)
            {
                var cells = delays.Select(d =>
                {
                    var r = reactResults.Where((_, i) => reactJobs[i].s == s && reactJobs[i].d == d && reactJobs[i].v == v).ToList();
                    return $"{r.Count(x => x.HeadHit)}（受 {r.Count(x => x.Blocked)}）/ {r.Count}";
                });
                text.AppendLine(string.Create(CultureInfo.InvariantCulture, $"| {v:0.00} | {string.Join(" | ", cells)} |"));
            }

            text.AppendLine();
        }

        // (3) 構えまでの時間
        text.AppendLine("## 3. 通常の構えから上段の構えまでの時間");
        text.AppendLine();
        text.AppendLine("通常の構えで 1 秒止まったあと、目標を切り替える。着いた先は最後の 0.5 秒の平均。T50/T90 = 握りの動きの 50 % / 90 % が済むまで、T向き = 刀の向きが着いた先の 15° 以内に入るまで。");
        text.AppendLine();
        text.AppendLine("| 行き先 | 握りの動き [m] | 刀の回転 [°] | T50 [s] | T90 [s] | T向き [s] |");
        text.AppendLine("|---|---:|---:|---:|---:|---:|");
        foreach (var to in stances.Skip(1))
        {
            var ts = Enumerable.Range(firstSeed, seeds).Select(seed => RunTransition(stances[0], to, seed, 1f, 4f)).ToList();
            float Mean(Func<Transition, float> f) => ts.Select(f).Where(x => !float.IsNaN(x)).DefaultIfEmpty(float.NaN).Average();
            text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"| {to.Name} | {Mean(x => x.Distance):0.00} | {Mean(x => x.AngleDeg):0} | {Mean(x => x.T50):0.00} | {Mean(x => x.T90):0.00} | {Mean(x => x.TAngle):0.00}（{ts.Count(x => !float.IsNaN(x.TAngle))}/{ts.Count} 本が到達） |"));
        }

        var report = text.ToString();
        Console.WriteLine(report);
        if (o.Get("out") is { } path)
        {
            File.WriteAllText(path, report);
        }

        return 0;
    }

    private static string Summary(Result r) => string.Create(CultureInfo.InvariantCulture,
        $"頭に当たった {r.HeadHit}（{r.FirstHeadHit:0.00} s）、受けた {r.Blocked}（刀に触れた {r.FirstClash:0.00} s）、頭の欠け {r.HeadCells}、脳しんとう {r.Concussion:0.00}、振りかぶり {r.WindupAt:0.00} s、打ち {r.StrikeAt:0.00} s、間合いのずれ {r.Reach:0.00} m");
}
