using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Bots;
using MiniRing.Diagnostics;

namespace MiniRing.Arena;

/// <summary>
/// 足を使う試合の統計（<c>boutstat</c>、docs/plans/SUPPORT_PAIR_PLAN.md B7 の準備）: ボット同士を、体の設定（対の道・旧い一枚岩・標準）ごとに、種 × 時間で回し、
/// 倒れ方（打たれていないのに倒れた数・倒れた数）・当たった拳（頭・胴）・出した拳・動いた距離を数える。試合を変えない（読むだけ）。
/// 打たれていないのに倒れた = 倒れた時刻の前 <see cref="ProvokedWindow"/> 秒に、その選手への当たりが 1 つも無い（自分の動きだけで体勢を失った）。
/// </summary>
internal static partial class BoutStat
{
    /// <summary>直前にこの秒数のうちに当たりがあれば「打たれて倒れた」。意識の落ちる遅れと、倒れ込む時間を見込む長さ。</summary>
    private const float ProvokedWindow = 3f;

    private const float Dt = 1f / 240f;

    /// <summary>環境変数 BOUT_TRACE=誰(0 赤・1 青):始め:終わり [s] で、その選手の経過を 0.1 秒ごとに標準エラーへ出す（調査用）。</summary>
    private static readonly (int Who, float From, float To)? Trace = Environment.GetEnvironmentVariable("BOUT_TRACE") is { } text && text.Split(':') is [var w, var a, var b]
        ? (int.Parse(w, CultureInfo.InvariantCulture), float.Parse(a, CultureInfo.InvariantCulture), float.Parse(b, CultureInfo.InvariantCulture))
        : null;

    internal static readonly string[] OptionNames = ["bodies", "pairs", "seeds", "seconds", "jobs", "out", "set", "diag", "cmdlog", "behav", "speedlog", "stance", "stancelen", "legacyfriction", "wear", "redconditions"];

    private static MiniRing.Weapons.HandWear _wear = MiniRing.Weapons.HandWear.Glove;

    /// <summary>撮る体。<paramref name="RedBody"/> は赤（人の側）だけの体格（組織の状態を付けた体: <c>--redconditions</c>）。null なら体の tuning のまま。</summary>
    private sealed record Body(string Name, FighterTuning Tuning, BodyBuild? RedBody = null);

    /// <summary>仮想の足裏の広げ（<c>AssistSoleMargin</c>）で掛けた水平の力の、体重に対する割合の集計（全試合・全歩）。</summary>
    private sealed class AssistTally
    {
        private readonly object _lock = new();
        private long _steps;
        private long _active;
        private double _sum;
        private float _max;
        private readonly long[] _buckets = new long[6]; // 0 超〜1・2・3・5・10 %、10 % 超

        internal void Add(float share)
        {
            lock (_lock)
            {
                _steps++;
                if (share > 0f)
                {
                    _active++;
                    _sum += share;
                    _max = MathF.Max(_max, share);
                    var b = share <= 0.01f ? 0 : share <= 0.02f ? 1 : share <= 0.03f ? 2 : share <= 0.05f ? 3 : share <= 0.10f ? 4 : 5;
                    _buckets[b]++;
                }
            }
        }

        internal string? Summary()
        {
            lock (_lock)
            {
                if (_steps == 0)
                {
                    return null;
                }

                var active = Math.Max(1, _active);
                return string.Create(CultureInfo.InvariantCulture,
                    $"仮想の足裏の広げの水平の力（体重比）: 歩の {100.0 * _active / _steps:0.0}% で掛かる、掛かった歩の平均 {100.0 * _sum / active:0.00}% 最大 {100f * _max:0.0}%、全歩の平均 {100.0 * _sum / _steps:0.000}%、掛かった歩の分布 〜1% {100.0 * _buckets[0] / active:0}%・〜2% {100.0 * _buckets[1] / active:0}%・〜3% {100.0 * _buckets[2] / active:0}%・〜5% {100.0 * _buckets[3] / active:0}%・〜10% {100.0 * _buckets[4] / active:0}%・10% 超 {100.0 * _buckets[5] / active:0}%");
            }
        }
    }

    private static readonly AssistTally AssistStats = new();

    private sealed record Row(string Body, string Pair, int Seed, Side Red, Side Blue, IReadOnlyList<string> FallNotes, IReadOnlyList<FallDiag> Diags, IReadOnlyList<object> StepsRaw, BehavRec? Behav = null, IReadOnlyList<HitLogEvent>? Bones = null)
    {
        public IEnumerable<StepRec> Steps => StepsRaw.Cast<StepRec>();
    }

    /// <summary>1 人の数え。Name は動かしたボット。</summary>
    private sealed record Side(string Name, int Unprovoked, int Falls, int HitsTaken, int HeadTaken, int TorsoTaken, int Thrown, double Distance, float MinPelvis, float MeanStamina = 1f, float MinStamina = 1f);

    private static Body BodyOf(string name, IReadOnlyList<string> set) => name switch
    {
        "pair" => new Body(set.Count == 0 && _stanceWidth is null && _stanceLength is null ? "pair" : $"pair[{string.Join(',', set)}{(_stanceWidth is { } sw ? $" 構えの幅 {sw}" : "")}{(_stanceLength is { } sl ? $" 構えの前後 {sl}" : "")}]",
            FighterTuning.SupportPairFight with
            {
                Locomotion = StandBench.Override(FighterTuning.SupportPairFight.Locomotion!, set),
                Footwork = FighterTuning.SupportPairFight.Footwork with
                {
                    StanceWidth = _stanceWidth ?? FighterTuning.SupportPairFight.Footwork.StanceWidth,
                    StanceLength = _stanceLength ?? FighterTuning.SupportPairFight.Footwork.StanceLength,
                },
            }),
        "pairstay" => new Body("pairstay", FighterTuning.SupportPairFight with { Locomotion = FighterTuning.SupportPairFight.Locomotion! with { CommandVelocityMax = 0f } }),
        "monolith" => new Body("monolith", FighterTuning.LocomotionStand),
        "standard" => new Body("standard", FighterTuning.HybridPunch),
        // 試合の既定の体（BoxingGame が tuning 無しで使う FighterTuning.Default: ホバーで立つ）。対の道を既定にできるかの比べの基準。
        "default" => set.Count == 0 ? new Body("default", FighterTuning.Default) : new Body($"default[{string.Join(',', set)}]", TuningOverride.Parse(string.Join(',', set))!), // --set は FighterTuning の値（HipJointHz=0 など）
        _ => throw new ArgumentException($"--bodies は pair・pairstay・monolith・standard・default のどれか（{name}）。"),
    };

    internal static int Command(Options o)
    {
        _stanceWidth = o.Get("stance") is { } stw ? float.Parse(stw, CultureInfo.InvariantCulture) : null;
        _stanceLength = o.Get("stancelen") is { } stl ? float.Parse(stl, CultureInfo.InvariantCulture) : null;
        // --legacyfriction yes: 115 までの世界の摩擦（接点の数で割る Bepu の既定）で撮る（TotalFriction の比べ用）。
        var legacyFriction = o.Get("legacyfriction") is "yes";
        // --wear none: 両者を素手で撮る（手の質量の比べ用。既定はグローブ）。
        _wear = o.Get("wear") is { } wearName ? MiniRing.Weapons.HandWears.Parse(wearName) : MiniRing.Weapons.HandWear.Glove;
        var bodies = o.List("bodies", ["pair", "monolith"]).Select(b => BodyOf(b, o.List("set", []))).Select(b => legacyFriction ? new Body(b.Name + "[旧摩擦]", b.Tuning with { TotalFriction = false }) : b).ToList();
        // --redconditions "none;heart-failure;osteoporosis+heart-failure": 赤の体に組織の状態の束（Characters/conditions）を付けた体を、組ごとに並べて比べる（docs/plans/BODY_CONDITION_PLAN.md）。
        if (o.Get("redconditions") is { } conditionSets)
        {
            bodies = [.. bodies.SelectMany(b => conditionSets.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(set =>
            {
                var ids = set == "none" ? [] : set.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var condition = MiniRing.Characters.BodyConditions.Combine(ids, MiniRing.Materials.TissueCondition.None);
                return new Body($"{b.Name} 赤={set}", b.Tuning, b.Tuning.Build with { Condition = condition });
            }))];
        }
        var pairs = o.List("pairs", ["champion:swarmer", "champion:champion"]).Select(p => p.Split(':') is [var a, var b] ? (a, b) : throw new ArgumentException($"--pairs は 赤:青 の形（{p}）。")).ToList();
        var seeds = o.List("seeds", ["1", "2", "3", "4", "5", "6"]).Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToList();
        var seconds = o.Float("seconds", 60f, min: 1f);
        var jobs = o.Int("jobs", 4, min: 1);
        _diagDir = o.Get("diag");
        _cmdLogDir = o.Get("cmdlog");
        _speedLog = o.Get("speedlog") is { } sl ? float.Parse(sl, CultureInfo.InvariantCulture) : 0f;
        _behav = o.Get("behav") is not null;
        _behavLag = o.Get("behav") is { } bv ? (int)MathF.Round(float.Parse(bv, CultureInfo.InvariantCulture) * 240f) : 0;
        var work = bodies.SelectMany(b => pairs.SelectMany(p => seeds.Select(s => (Body: b, Pair: p, Seed: s)))).ToList();
        var rows = new Row?[work.Count];
        Parallel.For(0, work.Count, new ParallelOptions { MaxDegreeOfParallelism = jobs }, i =>
        {
            var (body, pair, seed) = work[i];
            rows[i] = Run(body, pair.a, pair.b, seed, seconds);
            Console.Error.WriteLine($"done {body.Name} {pair.a}:{pair.b} seed {seed}");
        });
        var text = Format([.. rows.Select(r => r!)], seconds);
        if (_speedLog > 0f)
        {
            text += Environment.NewLine + "### 速さの跳ね（部位の速さ > " + _speedLog.ToString("0", CultureInfo.InvariantCulture) + " m/s の歩）" + Environment.NewLine + string.Join(Environment.NewLine, _speedLines.OrderBy(l => l, StringComparer.Ordinal)) + Environment.NewLine;
        }

        if (AssistStats.Summary() is { } assistLine)
        {
            text += Environment.NewLine + assistLine + Environment.NewLine;
        }

        Console.WriteLine(text);
        if (o.Get("out") is { } path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, text);
        }

        return 0;
    }

    private static float _speedLog;
    private static readonly System.Collections.Concurrent.ConcurrentBag<string> _speedLines = [];

    /// <summary>調べもの: 部位の速さが閾値を超えた歩を書き出す（その歩の直前の速さ・その歩の打撃と骨の出来事つき）。</summary>
    private static void LogSpeeds(BoxingGame game, HitLog hitLog, Body body, string red, string blue, int seed, float t, Dictionary<(int, int), float> prev)
    {
        var fighters = new[] { game.Player, game.Cpu };
        for (var k = 0; k < 2; k++)
        {
            if (fighters[k].Voxels is not { } vox)
            {
                continue;
            }

            foreach (var part in vox.Parts)
            {
                var id = part.Body.BodyId;
                var st = game.World.GetState(id);
                var v = st.LinearVelocity.Length();
                var w = st.AngularVelocity.Length();
                var before = prev.GetValueOrDefault((k, id));
                prev[(k, id)] = v;
                if (v <= _speedLog && w <= _speedLog * 10f)
                {
                    continue;
                }

                var events = string.Join("; ", hitLog.Events.Where(e => Math.Abs(e.Time - t) < 1e-4f && e.Kind is HitLogKind.Hit or HitLogKind.Bone or HitLogKind.Sever)
                    .Select(e => $"{e.Kind}:{e.Attacker}>{e.Victim}:{e.Tool}{e.Part}:{e.Speed:0}m/s"));
                _speedLines.Add(string.Create(CultureInfo.InvariantCulture, $"- {red}:{blue} 種 {seed} t {t:00.0000} {(k == 0 ? "赤" : "青")} {part.Kind} 速さ {v:0.0} m/s（前の歩 {before:0.0}）角速度 {w:0} rad/s {events}"));
            }
        }
    }

    private static Row Run(Body body, string red, string blue, int seed, float seconds)
    {
        BoxerBot? redBot = null;
        BoxerBot? blueBot = null;
        var corners = new BoxingCorners("bout", s => Track(blue, s, b => blueBot = b), s => Track(red, s, b => redBot = b), VoxelGloves: true, PlayerWear: _wear, CpuWear: _wear, PlayerBody: body.RedBody); // 赤 = 人の側（Player）、青 = CPU の側（先の工場が CPU）
        using var game = new BoxingGame(body.Tuning, seed, corners);
        var acc = new[] { new Acc(), new Acc() };
        var notes = new List<string>();
        var diags = new List<FallDiag>();
        var rings = new[] { new Sample[RingSize], new Sample[RingSize] };
        var counts = new int[2];
        var trackers = new[] { new StepTracker(0), new StepTracker(1) };
        var fallTimes = new List<float>[] { [], [] };
        using var ledgerRed = _diagDir is null ? null : new BalanceLedger(game, g => g.Player);
        using var ledgerBlue = _diagDir is null ? null : new BalanceLedger(game, g => g.Cpu);
        var ledgers = ledgerRed is null ? null : new[] { ledgerRed, ledgerBlue! };
        var hitLog = new HitLog(game); // 読むだけ: 骨折・断裂・前腕への接触を部位ごとに数える（方向の確認用）
        var steps = (int)MathF.Round(seconds / Dt);
        var cmdLines = new[] { new List<string>(), new List<string>() };
        var behavRec = _behav ? new BehavRec() : null;
        BehavTracker[]? behav = behavRec is null ? null : [new BehavTracker("赤", body.Tuning.Locomotion?.CommandVelocityMax ?? 0f), new BehavTracker("青", body.Tuning.Locomotion?.CommandVelocityMax ?? 0f)];
        var prevSpeed = new Dictionary<(int, int), float>();
        Vector3? lastRed = null;
        Vector3? lastBlue = null;
        for (var i = 0; i < steps; i++)
        {
            var t = (i + 1) * Dt;
            game.Step(default, Dt);
            hitLog.Record(t);
            if (_speedLog > 0f)
            {
                LogSpeeds(game, hitLog, body, red, blue, seed, t, prevSpeed);
            }

            acc[0].AddStamina(game.Player.Stamina);
            acc[1].AddStamina(game.Cpu.Stamina);
            var fighters = new[] { game.Player, game.Cpu };
            if (body.Tuning.Locomotion is { AssistSoleMargin: > 0f })
            {
                // 仮想の足裏の広げ（外から足す水平の力）の大きさ: 体重の何割か（立っている間の平均・最大を最後に 1 行で出す）。
                foreach (var fighter in fighters)
                {
                    if (fighter.LocomotionLayer?.Components is { } components)
                    {
                        var share = components.AssistForce.Length() / (fighter.TotalMass * MathF.Abs(fighter.World.Gravity.Y));
                        AssistStats.Add(share);
                    }
                }
            }

            if (_cmdLogDir is not null)
            {
                for (var k = 0; k < 2; k++)
                {
                    // 層へ渡る速さの目標（Fighter.RunLocomotionLayer と同じ: 指令が 0 のあいだは目標なし）。
                    var move = fighters[k].LastCommand.ClampedMove * (body.Tuning.Locomotion?.CommandVelocityMax ?? 0f);
                    cmdLines[k].Add(string.Create(CultureInfo.InvariantCulture, $"{t:0.0000}\t{move.X:0.0000}\t{move.Z:0.0000}"));
                }
            }

            if (behav is not null)
            {
                for (var k = 0; k < 2; k++)
                {
                    var standing = fighters[k].State == FighterState.Standing && fighters[k].PelvisPosition.Y - BoxingGame.RingSurfaceHeight >= 0.5f;
                    behav[k].Update(Dt, fighters[k], k == 0 ? redBot : blueBot, fighters[1 - k], standing, behavRec!);
                    if (i % BehavWindow == 0 && standing && t - acc[k].LastHitAt > ProvokedWindow && behav[k].Window(t, Dt, t - acc[1 - k].LastHitAt <= 1f) is { } rest)
                    {
                        behavRec!.Rest.Add(rest);
                    }
                }
            }

            if (ledgers is not null)
            {
                for (var k = 0; k < 2; k++)
                {
                    var fr = ledgers[k].Record(t, Dt);
                    var sample = TakeSample(t, fighters[k], fr);
                    rings[k][counts[k] % RingSize] = sample;
                    counts[k]++;
                    trackers[k].Update(sample, acc[k].LastHitAt);
                }
            }

            foreach (var h in game.RecentHits)
            {
                var v = ReferenceEquals(h.Victim, game.Player) ? 0 : 1;
                acc[v].Hits++;
                acc[v].LastHitAt = t;
                acc[v].LastHitKick = h.Kick;
                acc[v].LastHitZone = h.Zone.ToString();
                switch (h.Zone)
                {
                    case HitZone.Chin or HitZone.Temple or HitZone.Head or HitZone.Neck:
                        acc[v].Head++;
                        break;
                    case HitZone.Heart or HitZone.Liver or HitZone.SolarPlexus or HitZone.Body:
                        acc[v].Torso++;
                        break;
                }
            }

            for (var k = 0; k < 2; k++)
            {
                var f = fighters[k];
                var down = f.State != FighterState.Standing || f.PelvisPosition.Y - BoxingGame.RingSurfaceHeight < 0.5f;
                if (down && !acc[k].WasDown)
                {
                    acc[k].Falls++;
                    fallTimes[k].Add(t);
                    var unprovoked = t - acc[k].LastHitAt > ProvokedWindow;
                    if (unprovoked)
                    {
                        acc[k].Unprovoked++;
                        if (behav is not null && behav[k].Window(t, Dt, t - acc[1 - k].LastHitAt <= 1f) is { } fallWindow)
                        {
                            behavRec!.Falls.Add(fallWindow);
                        }

                        if (ledgers is not null)
                        {
                            diags.Add(Classify(k == 0 ? "赤" : "青", t, rings[k], counts[k], body.Name, $"{red}:{blue}", seed));
                        }
                    }

                    var mv = f.LastCommand.ClampedMove;
                    var cv = f.CenterOfMassVelocity;
                    notes.Add(string.Create(CultureInfo.InvariantCulture,
                        $"{(k == 0 ? "赤" : "青")} @{t:0.0}s {(unprovoked ? "打たれず" : "打たれた後")} 最後の当たり {(acc[k].LastHitAt < 0f ? "なし" : $"{t - acc[k].LastHitAt:0.0}s 前")} 意識 {f.Consciousness:0.00} 張り {f.Tone:0.00} 指令 {mv.Length():0.00} 重心の速さ {new Vector2(cv.X, cv.Z).Length():0.00} 受けた当たり {(acc[k].LastHitAt < 0f ? "-" : acc[k].LastHitKick ? "蹴り" : "拳等")}/{acc[k].LastHitZone} 自分の蹴り {(f.LastCommand.LeftLeg is not null || f.LastCommand.RightLeg is not null ? "中" : "無")}"));
                }

                acc[k].WasDown = down;
                acc[k].MinPelvis = MathF.Min(acc[k].MinPelvis, f.PelvisPosition.Y - BoxingGame.RingSurfaceHeight);
            }

            var pr = game.Player.PelvisPosition;
            var pb = game.Cpu.PelvisPosition;
            if (Trace is { } tr && t >= tr.From && t <= tr.To && i % 24 == 0)
            {
                var f = fighters[tr.Who];
                var o2 = fighters[1 - tr.Who];
                var cv = f.CenterOfMassVelocity;
                var mv = f.LastCommand.ClampedMove;
                Console.Error.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"  t {t:0.00} {(tr.Who == 0 ? "赤" : "青")} {f.State} 骨盤 {f.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:0.00} 縁まで {game.Layout.EdgeDistance(f.PelvisPosition):0.00} 相手まで {Vector2.Distance(new Vector2(f.PelvisPosition.X, f.PelvisPosition.Z), new Vector2(o2.PelvisPosition.X, o2.PelvisPosition.Z)):0.00} 重心の速さ ({cv.X:0.00},{cv.Z:0.00}) 指令 ({mv.X:0.00},{mv.Z:0.00}) 張り {f.Tone:0.00} 遊脚 {f.LocomotionLayer?.Components?.SwingFoot} {Stack(f)}"));
            }

            if (lastRed is { } lr)
            {
                acc[0].Distance += new Vector2(pr.X - lr.X, pr.Z - lr.Z).Length();
            }

            if (lastBlue is { } lb)
            {
                acc[1].Distance += new Vector2(pb.X - lb.X, pb.Z - lb.Z).Length();
            }

            (lastRed, lastBlue) = (pr, pb);
        }

        if (_cmdLogDir is not null)
        {
            Directory.CreateDirectory(_cmdLogDir);
            for (var k = 0; k < 2; k++)
            {
                File.WriteAllLines(Path.Combine(_cmdLogDir, $"{red}-{blue}_s{seed}_{(k == 0 ? "R" : "B")}.cmd.tsv"), cmdLines[k]);
                File.WriteAllLines(Path.Combine(_cmdLogDir, $"{red}-{blue}_s{seed}_{(k == 0 ? "R" : "B")}.falls.txt"), fallTimes[k].Select(ft => ft.ToString("0.00", CultureInfo.InvariantCulture)));
            }
        }

        Side Make(string name, Acc a, BoxerBot? bot) => new(name, a.Unprovoked, a.Falls, a.Hits, a.Head, a.Torso,
            bot is null ? 0 : bot.Stats.Techniques.Values.Sum(c => c.Thrown), a.Distance, a.MinPelvis, a.StaminaSteps > 0 ? (float)(a.StaminaSum / a.StaminaSteps) : 1f, a.MinStamina);
        return new Row(body.Name, $"{red}:{blue}", seed, Make(red, acc[0], redBot), Make(blue, acc[1], blueBot), notes, diags, [.. trackers.SelectMany(tr => tr.Done).Select(x => { x.Fell = fallTimes[x.Who].Any(ft => ft >= x.TSwing && ft <= x.TSwing + 1.2f); return (object)x; })], behavRec,
            [.. hitLog.Events.Where(e => e.Kind is HitLogKind.Bone or HitLogKind.Sever || e.Kind == HitLogKind.Cut && e.Part == "Forearm" && !float.IsNaN(e.BentRatio) || e.Kind is HitLogKind.Hit or HitLogKind.WeaponHit)]);
    }

    private static string Stack(Fighter f)
    {
        if (f.LocomotionLayer?.Components is not { } c)
        {
            return "";
        }

        string Foot(int k)
        {
            var chain = f.GetLegChain(k);
            var heel = f.World.GetState(chain.Heel).Position;
            var com = f.CenterOfMass;
            return string.Create(CultureInfo.InvariantCulture, $"足{k}({heel.X - com.X:0.00},{heel.Z - com.Z:0.00} 高{heel.Y - BoxingGame.RingSurfaceHeight:0.00} 荷重{c.Share[k]:0.00}{(c.FootSaturated[k] ? "飽和" : "")})");
        }

        return string.Create(CultureInfo.InvariantCulture, $"接地 {c.Grounded} 捕捉誤差 ({c.CaptureError.X:0.00},{c.CaptureError.Y:0.00}) 位相 {c.StepPhase} {Foot(0)} {Foot(1)}");
    }

    private static IFighterControl Track(string name, int seed, Action<BoxerBot> remember)
    {
        var control = BotCatalog.Create(name, seed);
        if (control is BoxerBot bot)
        {
            remember(bot);
        }

        return control;
    }

    private sealed class Acc
    {
        public int Unprovoked;
        public bool LastHitKick;
        public string LastHitZone = "";
        public int Falls;
        public int Hits;
        public int Head;
        public int Torso;
        public double Distance;
        public float MinPelvis = float.MaxValue;
        public float LastHitAt = -99f;
        public bool WasDown;
        public double StaminaSum;
        public long StaminaSteps;
        public float MinStamina = 1f;

        public void AddStamina(float stamina)
        {
            StaminaSum += stamina;
            StaminaSteps++;
            MinStamina = MathF.Min(MinStamina, stamina);
        }
    }

    /// <summary>スタミナ（いちばん減った部位の酸素の蓄えの残り）の試合を通した平均・最小を、体と組ごとに赤・青別に（組織の状態の比べ: <c>--redconditions</c>）。</summary>
    private static void AppendStamina(StringBuilder sb, IReadOnlyList<Row> rows)
    {
        var inv = CultureInfo.InvariantCulture;
        sb.AppendLine();
        sb.AppendLine("### スタミナ（試合を通した平均 / 最小、種の平均）");
        sb.AppendLine();
        sb.AppendLine("| 体 | 組 | 試合数 | 赤 平均 | 赤 最小 | 青 平均 | 青 最小 |");
        sb.AppendLine("|---|---|---|---|---|---|---|");
        foreach (var g in rows.GroupBy(r => (r.Body, r.Pair)))
        {
            sb.AppendLine(inv, $"| {g.Key.Body} | {g.Key.Pair} | {g.Count()} | {g.Average(r => r.Red.MeanStamina):0.000} | {g.Average(r => r.Red.MinStamina):0.000} | {g.Average(r => r.Blue.MeanStamina):0.000} | {g.Average(r => r.Blue.MinStamina):0.000} |");
        }
    }

    /// <summary>骨折（曲がった・折れた）・断裂を、被害者の部位ごとに数え、前腕への接触の曲がり（受けた曲げ ÷ 持ちこたえる曲げ）と、ガードに当たった打撃の数・エネルギーを出す。</summary>
    private static void AppendBones(StringBuilder sb, IReadOnlyList<Row> rows)
    {
        var inv = CultureInfo.InvariantCulture;
        sb.AppendLine();
        sb.AppendLine("### 骨・部位（被害者の部位ごと）");
        sb.AppendLine();
        sb.AppendLine("| 体 | 組 | 骨が曲がった・折れた（部位×数） | 部位が離れた（部位×数） | 前腕の接触 数 | うち曲がり>0 | 曲がり 平均 | 曲がり p90 | 曲がり 最大 | ガードに当たった打撃 数 | 同 エネルギー平均 [J] |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var g in rows.GroupBy(r => (r.Body, r.Pair)))
        {
            var ev = g.SelectMany(r => r.Bones ?? []).ToList();
            string Count(HitLogKind k) => string.Join(" ", ev.Where(e => e.Kind == k).GroupBy(e => e.Part.Length > 0 ? e.Part : "?").OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key}×{x.Count()}"));
            var forearm = ev.Where(e => e.Kind == HitLogKind.Cut).ToList();
            var bends = forearm.Where(e => e.BentRatio > 0f).Select(e => e.BentRatio).OrderBy(x => x).ToList();
            var guard = ev.Where(e => e.Kind == HitLogKind.Hit && e.Zone == nameof(HitZone.Guard)).ToList();
            sb.AppendLine(inv, $"| {g.Key.Body} | {g.Key.Pair} | {Count(HitLogKind.Bone)} | {Count(HitLogKind.Sever)} | {forearm.Count} | {bends.Count} | {(bends.Count == 0 ? 0 : bends.Average()):0.00} | {(bends.Count == 0 ? 0 : bends[(int)(0.9 * (bends.Count - 1))]):0.00} | {(bends.Count == 0 ? 0 : bends[^1]):0.00} | {guard.Count} | {(guard.Count == 0 ? 0 : guard.Average(e => e.Energy)):0.0} |");
        }
    }

    /// <summary>エネルギーが 1500 J を超えた打撃（外れ値）の一覧: 試合・時刻・道具・速さ・乗った質量。</summary>
    private static void AppendHitOutliers(StringBuilder sb, IReadOnlyList<Row> rows)
    {
        var inv = CultureInfo.InvariantCulture;
        sb.AppendLine();
        sb.AppendLine("### 外れ値の打撃（エネルギー > 1500 J）");
        sb.AppendLine();
        foreach (var row in rows)
        {
            foreach (var e in (row.Bones ?? []).Where(e => e.Kind == HitLogKind.Hit && e.Energy > 1500f))
            {
                sb.AppendLine(inv, $"- {row.Body} {row.Pair} 種 {row.Seed} t {e.Time:0.000} {e.Attacker}→{e.Victim} {e.Tool} 速さ {e.Speed:0.0} m/s エネルギー {e.Energy:0} J {e.Note}");
            }
        }
    }

    /// <summary>
    /// 骨が折れた・断たれた出どころ: 折れた部位 × 折れ方（victim = 打たれた側 / kicker・striker = 打った側自身の骨 / carve = 運動エネルギーで掘った）
    /// × 同じ歩に同じ人が当たった接触の道具の部位（Cut の toolPart）。数は 1 試合 1 件の重みで数えた合計。
    /// </summary>
    private static void AppendBoneSources(StringBuilder sb, IReadOnlyList<Row> rows)
    {
        sb.AppendLine();
        sb.AppendLine("### 骨の出どころ（折れた部位 × 折れ方 × そのときの接触の道具の部位）");
        sb.AppendLine();
        foreach (var g in rows.GroupBy(r => (r.Body, r.Pair)))
        {
            var tally = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var row in g)
            {
                var ev = row.Bones ?? [];
                foreach (var b in ev.Where(e => e.Kind == HitLogKind.Bone))
                {
                    var src = b.Note.Contains("src=", StringComparison.Ordinal) ? b.Note[(b.Note.IndexOf("src=", StringComparison.Ordinal) + 4)..].Split(' ')[0] : "?";
                    var tools = ev.Where(e => e.Kind == HitLogKind.Cut && Math.Abs(e.Time - b.Time) < 1e-4f && (e.Victim == b.Victim || e.Attacker == b.Victim)).Select(e => e.Tool).Distinct().Order().ToList();
                    var key = $"{b.Part} {src} [{string.Join(",", tools)}] {(b.Note.StartsWith("bent", StringComparison.Ordinal) ? "bent" : "snapped")}";
                    tally[key] = tally.GetValueOrDefault(key) + 1;
                }
            }

            sb.AppendLine($"- {g.Key.Body} {g.Key.Pair}: " + string.Join(" / ", tally.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key}×{kv.Value}")));
            foreach (var row in g)
            {
                foreach (var b in (row.Bones ?? []).Where(e => e.Kind == HitLogKind.Bone && e.Note.Contains("kicker-bent other=", StringComparison.Ordinal)))
                {
                    sb.AppendLine(CultureInfo.InvariantCulture, $"  - 蹴った脚の曲げ 種 {row.Seed} t {b.Time:0.000} {b.Victim} {b.Part} {b.Note}");
                }
            }
        }
    }

    /// <summary>打撃（拳・蹴り・肘）の中身: 数・平均の速さ・平均の乗った質量・エネルギー・脳しんとうの増えの合計（受けた側）。重い拳・脳しんとうの効きを見る。</summary>
    private static void AppendHits(StringBuilder sb, IReadOnlyList<Row> rows)
    {
        var inv = CultureInfo.InvariantCulture;
        sb.AppendLine();
        sb.AppendLine("### 打撃の中身（打つ側・受けた側の全部）");
        sb.AppendLine();
        sb.AppendLine("| 体 | 組 | 打撃 数 | 速さ 平均 [m/s] | 乗った質量 平均 [kg] | エネルギー 平均 [J] | 同 p90 [J] | 脳しんとうの増え 合計 | 脳しんとうが増えた打撃 数 |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
        foreach (var g in rows.GroupBy(r => (r.Body, r.Pair)))
        {
            var hits = g.SelectMany(r => r.Bones ?? []).Where(e => e.Kind == HitLogKind.Hit).ToList();
            double Mass(HitLogEvent e) => double.TryParse(e.Note.Split("mass=")[1].Split("kg")[0], NumberStyles.Float, inv, out var m) ? m : 0.0;
            var energy = hits.Select(e => (double)e.Energy).OrderBy(x => x).ToList();
            sb.AppendLine(inv, $"| {g.Key.Body} | {g.Key.Pair} | {hits.Count} | {(hits.Count == 0 ? 0 : hits.Average(e => e.Speed)):0.00} | {(hits.Count == 0 ? 0 : hits.Average(Mass)):0.00} | {(hits.Count == 0 ? 0 : energy.Average()):0.0} | {(hits.Count == 0 ? 0 : energy[(int)(0.9 * (energy.Count - 1))]):0.0} | {hits.Sum(e => float.IsNaN(e.DConcussion) ? 0f : MathF.Max(0f, e.DConcussion)):0.00} | {hits.Count(e => !float.IsNaN(e.DConcussion) && e.DConcussion > 1e-6f)} |");
        }
    }

    /// <summary>打撃を道具（拳・肘・蹴り）ごとに分けた表: 当たった数・速さ・乗った質量・運動量・エネルギー（統合した道の前後を比べる）。</summary>
    private static void AppendHitsByTool(StringBuilder sb, IReadOnlyList<Row> rows)
    {
        var inv = CultureInfo.InvariantCulture;
        sb.AppendLine();
        sb.AppendLine("### 打撃の中身（道具ごと）");
        sb.AppendLine();
        sb.AppendLine("| 体 | 組 | 道具 | 打撃 数 | 速さ 平均 [m/s] | 乗った質量 平均 [kg] | 運動量 平均 [kg m/s] | エネルギー 平均 [J] | 同 p90 [J] | 脳しんとうが増えた打撃 数 | 質量 最大 [kg] | エネルギー 最大 [J] |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var g in rows.GroupBy(r => (r.Body, r.Pair)))
        {
            var hits = g.SelectMany(r => r.Bones ?? []).Where(e => e.Kind == HitLogKind.Hit).ToList();
            double Mass(HitLogEvent e) => double.TryParse(e.Note.Split("mass=")[1].Split("kg")[0], NumberStyles.Float, inv, out var m) ? m : 0.0;
            foreach (var t in hits.GroupBy(e => e.Tool.Split(':')[0]).OrderBy(t => t.Key, StringComparer.Ordinal))
            {
                var energy = t.Select(e => (double)e.Energy).OrderBy(x => x).ToList();
                sb.AppendLine(inv, $"| {g.Key.Body} | {g.Key.Pair} | {t.Key} | {t.Count()} | {t.Average(e => e.Speed):0.00} | {t.Average(Mass):0.00} | {t.Average(e => Mass(e) * e.Speed):0.00} | {energy.Average():0.0} | {energy[(int)(0.9 * (energy.Count - 1))]:0.0} | {t.Count(e => !float.IsNaN(e.DConcussion) && e.DConcussion > 1e-6f)} | {t.Max(Mass):0.0} | {energy[^1]:0.0} |");
            }
        }
    }

    /// <summary>握った武器の打撃（<see cref="HitLogKind.WeaponHit"/>）の表: 当たった数・速さ・運んだ運動量・ダメージ・壊したセル。</summary>
    private static void AppendWeaponHits(StringBuilder sb, IReadOnlyList<Row> rows)
    {
        var inv = CultureInfo.InvariantCulture;
        var any = rows.Any(r => (r.Bones ?? []).Any(e => e.Kind == HitLogKind.WeaponHit));
        if (!any)
        {
            return;
        }

        sb.AppendLine();
        sb.AppendLine("### 武器の打撃（握った武器が相手を壊した打撃）");
        sb.AppendLine();
        sb.AppendLine("| 体 | 組 | 打撃 数 | 速さ 平均 [m/s] | 運んだ運動量 平均 [kg m/s] | 同 p90 | ダメージ 平均 | 壊したセル 平均 | 頭のねじり 合計 |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
        foreach (var g in rows.GroupBy(r => (r.Body, r.Pair)))
        {
            var hits = g.SelectMany(r => r.Bones ?? []).Where(e => e.Kind == HitLogKind.WeaponHit).ToList();
            if (hits.Count == 0)
            {
                continue;
            }

            double Field(HitLogEvent e, string key) => double.TryParse(e.Note.Split(key + "=")[1].Split(' ')[0], NumberStyles.Float, inv, out var v) ? v : 0.0;
            var momentum = hits.Select(e => Field(e, "momentum")).OrderBy(x => x).ToList();
            sb.AppendLine(inv, $"| {g.Key.Body} | {g.Key.Pair} | {hits.Count} | {hits.Average(e => e.Speed):0.00} | {momentum.Average():0.0} | {momentum[(int)(0.9 * (momentum.Count - 1))]:0.0} | {hits.Average(e => Field(e, "damage")):0.00} | {hits.Average(e => Field(e, "cells")):0.0} | {hits.Sum(e => Field(e, "headTwist")):0.0} |");
        }
    }

    private static string Format(IReadOnlyList<Row> rows, float seconds)
    {
        var sb = new StringBuilder();
        var inv = CultureInfo.InvariantCulture;
        sb.AppendLine(inv, $"## boutstat（{seconds:0} 秒）");
        sb.AppendLine();
        sb.AppendLine("| 体 | 組（赤:青） | 種 | 赤 打たれず倒れた/倒れた | 青 打たれず倒れた/倒れた | 当たり 赤が受けた 頭/胴/計 | 当たり 青が受けた 頭/胴/計 | 出した拳 赤/青 | 動いた距離 赤/青 [m] | 最も低い骨盤 赤/青 [m] |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
        foreach (var r in rows)
        {
            sb.AppendLine(inv, $"| {r.Body} | {r.Pair} | {r.Seed} | {r.Red.Unprovoked}/{r.Red.Falls} | {r.Blue.Unprovoked}/{r.Blue.Falls} | {r.Red.HeadTaken}/{r.Red.TorsoTaken}/{r.Red.HitsTaken} | {r.Blue.HeadTaken}/{r.Blue.TorsoTaken}/{r.Blue.HitsTaken} | {r.Red.Thrown}/{r.Blue.Thrown} | {r.Red.Distance:0.0}/{r.Blue.Distance:0.0} | {r.Red.MinPelvis:0.00}/{r.Blue.MinPelvis:0.00} |");
        }

        sb.AppendLine();
        sb.AppendLine("### 合計（組ごと、赤と青を足す）");
        sb.AppendLine();
        sb.AppendLine("| 体 | 組 | 試合数 | 打たれず倒れた | 倒れた | 当たり 頭 | 当たり 胴 | 当たり 計 | 出した拳 | 動いた距離 [m]（1 人 1 試合の平均） | 最も低い骨盤 [m] |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var g in rows.GroupBy(r => (r.Body, r.Pair)))
        {
            var sides = g.SelectMany(r => new[] { r.Red, r.Blue }).ToList();
            sb.AppendLine(inv, $"| {g.Key.Body} | {g.Key.Pair} | {g.Count()} | {sides.Sum(s => s.Unprovoked)} | {sides.Sum(s => s.Falls)} | {sides.Sum(s => s.HeadTaken)} | {sides.Sum(s => s.TorsoTaken)} | {sides.Sum(s => s.HitsTaken)} | {sides.Sum(s => s.Thrown)} | {sides.Average(s => s.Distance):0.00} | {sides.Min(s => s.MinPelvis):0.00} |");
        }

        AppendStamina(sb, rows);
        AppendBones(sb, rows);
        AppendBoneSources(sb, rows);
        AppendHitOutliers(sb, rows);
        AppendHits(sb, rows);
        AppendHitsByTool(sb, rows);
        AppendWeaponHits(sb, rows);
        AppendDiags(sb, rows);
        AppendBehav(sb, rows);
        sb.AppendLine();
        sb.AppendLine("### 倒れた時の様子");
        foreach (var r in rows.Where(r => r.FallNotes.Count > 0))
        {
            sb.AppendLine();
            sb.AppendLine(inv, $"- {r.Body} {r.Pair} 種 {r.Seed}");
            foreach (var n in r.FallNotes)
            {
                sb.AppendLine(inv, $"  - {n}");
            }
        }

        return sb.ToString();
    }
}
