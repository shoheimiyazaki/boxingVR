using System.Diagnostics;
using System.Globalization;
using System.Runtime;
using System.Text;
using Aigis.Foundation.Voxels;
using MiniRing.Bots;
using MiniRing.Presentation;
using MiniRing.Characters;
using MiniRing.Weapons;

namespace MiniRing.Arena;

/// <summary>
/// 物理の 1 フレーム（<c>game.Step(1/60)</c> = 240 Hz の 4 歩）の時間を処理ごとに測る（docs/PERFORMANCE.md）。
/// 場面: <c>fist</c>（素手 2 人の基準）・<c>katana</c>（刀どうし、SwordBot）・<c>vfc2</c>（VFC の武器戦 2 人、jin 対 konrad）・<c>royale</c>（6 人のバトルロイヤル）。
/// 測る走りの前に、計測を切った同じ試合を回して最終チェックサムを比べる（計測が結果に響かないこと、§1.6）。<c>--render</c> で描画の CPU の詰め（<c>BoxingRenderer.Fill</c>・<c>FillVoxels</c>）も測る。
/// </summary>
internal static class PerfCommand
{
    private const float Dt = 1f / 60f;

    /// <summary>入れ子の外側の枠（1 歩の合計を分ける。内側の枠は外側に含まれる）。</summary>
    private static readonly StepProfile.Slot[] TopLevel =
    [
        StepProfile.Slot.Control, StepProfile.Slot.PreBepu, StepProfile.Slot.Bepu, StepProfile.Slot.CanvasImpacts, StepProfile.Slot.FistHits,
        StepProfile.Slot.Weapons, StepProfile.Slot.Disconnect, StepProfile.Slot.Kicks, StepProfile.Slot.LimbContacts, StepProfile.Slot.FighterSplit,
        StepProfile.Slot.After, StepProfile.Slot.PostStep,
    ];

    private sealed record Frame(int Seed, int Index, double Total, double[] Slots, double Render, double RenderVoxels, int Gc0, int Gc2, int Fragments, long[] Counts, long[] Allocs, int Debris, int ResolveCalls = 0, int Touches = 0, string Events = "", double GcPauseMs = 0)
    {
        /// <summary>同じ種・同じフレームの、枠の計測を切った回の時間 [ms]（<c>--check 0</c> なら無し）。遊ぶときに近いのはこちら。</summary>
        public double? PlainMs => Plain?.Ms;

        /// <summary>同じフレームの、枠の計測を切った回（暖機のすぐ後の 1 周目）の時間と、その中の JIT。</summary>
        public PlainFrame? Plain { get; init; }

        /// <summary>予算と比べる時間: 計測を切った回。無ければ計測ありの回。</summary>
        public double JudgedMs => PlainMs ?? Total;
    }

    public static int Run(Options o)
    {
        var scene = o.Get("scene") ?? "katana";
        var seconds = o.Float("seconds", 60f, min: 1f);
        var seeds = o.List("seeds", ["1"]).Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToList();
        var render = o.Get("render") is "1" or "true";
        var check = o.Get("check") is not ("0" or "false");
        var budget = o.Get("budget") is { } budgetPath ? PerfBudget.Load(budgetPath) : null; // 走る前に読む（壊れたファイルを、長い測りの後で知らせない）
        var frames = (int)MathF.Round(seconds / Dt);
        // 参照の道（近道なし。答えはビット単位で同じ。掃きの内訳の枠 RunScan・RunFront・RunOverlaps・RunHold・RunPatch・RunCrush が出る）。
        Aigis.Physics.Voxels.VoxelContact.ReferencePath = o.Get("reference") is "1" or "true";
        // 2026-12-01: 握った刃が自分の体に当たる判定を切る（`--self 0`。天井の測り用。試合の結果は変わる: docs/PERFORMANCE.md §7）。
        _hitHolder = o.Get("self") is not ("0" or "false");
        // 2026-12-19: 会場（`--venue restaurant` か会場のファイルの道）。fist・fistpair・katana の場面だけが読む（段 S4: NPC・店の物の費用を同じ組で比べる）。
        _venue = o.Get("venue") is { Length: > 0 } venueName ? MiniRing.Venues.VenueCatalog.Load(venueName) : null;
        // `--crowd N`: 会場の NPC を並びの先頭 N 人に絞る（人数ごとの 1 体あたりの費用を測る。段 S4）。
        if (_venue is { Crowd: { } crowd } && o.Get("crowd") is { } crowdText)
        {
            _venue = _venue with { Crowd = [.. crowd.Take(Math.Clamp(int.Parse(crowdText, CultureInfo.InvariantCulture), 0, crowd.Count))] };
        }
        // 2026-12-04: 立つ層の調整値を上書きする（`--set SplitHullVerticesOnly=false`。fistpair・standpair だけが読む。同じビルドで前後を比べる）。
        _locomotionSet = o.Get("set") is { Length: > 0 } setText ? [.. setText.Split(',', StringSplitOptions.RemoveEmptyEntries)] : [];

        // `--trace 種:始め-終わり`（フレーム番号）: その間の毎フレーム、握った武器と持ち主の体の位置関係・自傷・腕の押す力を標準出力へ書く（重いフレームの原因を見る。結果には響かない）。
        (int Seed, int From, int To)? trace = null;
        if (o.Get("trace") is { } traceText && traceText.Split(':') is [var traceSeed, var traceRange] && traceRange.Split('-') is [var traceFrom, var traceTo])
        {
            trace = (int.Parse(traceSeed, CultureInfo.InvariantCulture), int.Parse(traceFrom, CultureInfo.InvariantCulture), int.Parse(traceTo, CultureInfo.InvariantCulture));
        }

        // 暖機（JIT）。`--warm game` は、ホスト（Desktop・VR）が起動のときに回す暖機（GameWarmup）と同じもの（本番の前に初回の山が消えるかを測る）。
        if (o.Get("warm") == "game")
        {
            var warmed = System.Diagnostics.Stopwatch.StartNew();
            GameWarmup.Run();
            Console.WriteLine($"暖機（GameWarmup.Run）: {warmed.Elapsed.TotalSeconds:F1} s");
        }
        else if (o.Get("warm") == "prepare")
        {
            // 全メソッドを先に JIT する（GameWarmup.PrepareMethods）だけ。試合の暖機は 120 フレームのまま。
            var prepared = System.Diagnostics.Stopwatch.StartNew();
            var count = GameWarmup.PrepareMethods();
            Console.WriteLine($"先に JIT: {count} メソッド、{prepared.Elapsed.TotalSeconds:F1} s");
            using var warm = Create(scene, 100);
            for (var i = 0; i < 120; i++)
            {
                warm.Step(default, Dt);
            }
        }
        else
        {
            using var warm = Create(scene, 100);
            for (var i = 0; i < 120; i++)
            {
                warm.Step(default, Dt);
            }
        }

        // `--jit 1`: 1 周目の重いフレームで、そのスレッドが初めて組み立てたメソッドの名前を出す（暖機に足りない道を探す）。
        using var jitNames = o.Get("jit") is "1" or "true" ? new JitNames() : null;
        var plain = new List<string>();
        var plainMs = new Dictionary<(int Seed, int Index), PlainFrame>();
        if (check)
        {
            foreach (var seed in seeds)
            {
                using var game = Create(scene, seed);
                MatchMemory.BeforeMatch(); // 遊ぶホストと同じ条件
                var round = game.Round;
                for (var i = 0; i < frames && !game.MatchOver; i++)
                {
                    var jit = JitInfo.GetCompilationTime(currentThread: true);
                    var methods = JitInfo.GetCompiledMethodCount(currentThread: true);
                    var startUtc = DateTime.UtcNow;
                    var start = Stopwatch.GetTimestamp();
                    game.Step(default, Dt);
                    CollectAfterRebuild(game, ref round);
                    var ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    plainMs[(seed, i)] = new PlainFrame(ms, (JitInfo.GetCompilationTime(currentThread: true) - jit).TotalMilliseconds, JitInfo.GetCompiledMethodCount(currentThread: true) - methods, startUtc);
                }

                plain.Add($"{game.StateChecksum():x}");
            }
        }

        if (jitNames is not null)
        {
            Thread.Sleep(JitEventDelayMs); // 事象は別のスレッドから少し遅れて届く
            foreach (var (key, frame) in plainMs.Where(x => x.Value.JitMethods > 0).OrderByDescending(x => x.Value.JitMs).Take(10))
            {
                var names = jitNames.Between(frame.StartUtc, frame.StartUtc.AddMilliseconds(frame.Ms + 1));
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"JIT 種 {key.Seed} の {key.Index * Dt:F2} s: {frame.JitMs:F1} / {frame.Ms:F1} ms、{frame.JitMethods} メソッド: {string.Join("、", names)}"));
            }
        }

        var slots = Enum.GetValues<StepProfile.Slot>();
        var samples = new List<Frame>();
        var sums = new List<string>();
        var instances = new List<Aigis.Render.PrimitiveInstance>();
        var lines = new List<Aigis.Render.DebugLine>();
        var voxels = new List<Aigis.Render.Voxels.VoxelVolumeDraw>();
        var wall = Stopwatch.StartNew();
        StepProfile.Enabled = true;
        StepProfile.TrackAllocations = o.Get("alloc") is "1" or "true";
        try
        {
            foreach (var seed in seeds)
            {
                using var game = Create(scene, seed);
                MatchMemory.BeforeMatch();
                var round = game.Round;
                long selfTouches = 0, selfCells = 0, selfHits = 0;
                var lastRound = game.Round;
                var lastDown = game.AllFighters.Count(f => f.State != FighterState.Standing);
                for (var i = 0; i < frames && !game.MatchOver; i++)
                {
                    StepProfile.Reset();
                    var gc0 = GC.CollectionCount(0);
                    var gc2 = GC.CollectionCount(2);
                    var pause = GC.GetTotalPauseDuration();
                    var start = Stopwatch.GetTimestamp();
                    game.Step(default, Dt);
                    CollectAfterRebuild(game, ref round);
                    var total = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    var pauseMs = (GC.GetTotalPauseDuration() - pause).TotalMilliseconds;
                    if (trace is { } window && window.Seed == seed && i >= window.From && i <= window.To)
                    {
                        TraceSelf(game, seed, i, total);
                    }

                    var slotMs = slots.Select(StepProfile.Milliseconds).ToArray();
                    var counts = Enum.GetValues<StepProfile.Counter>().Select(StepProfile.CountOf).ToArray();
                    var allocs = slots.Select(StepProfile.Allocated).ToArray();
                    var (resolveCalls, touches) = (StepProfile.ResolveCalls, StepProfile.Touches);
                    var (renderMs, voxelMs) = (0.0, 0.0);
                    if (render)
                    {
                        StepProfile.Reset(); // 描画の枠だけを数える（物理の枠は上で写した）
                        var r = Stopwatch.GetTimestamp();
                        BoxingRenderer.Fill(game, false, instances, lines);
                        var v = Stopwatch.GetTimestamp();
                        BoxingRenderer.FillVoxels(game, voxels);
                        voxelMs = Stopwatch.GetElapsedTime(v).TotalMilliseconds;
                        game.BuildDecals(); // 床の血の布（読むときに描く）
                        renderMs = Stopwatch.GetElapsedTime(r).TotalMilliseconds;
                        foreach (var slot in new[] { StepProfile.Slot.RenderParts, StepProfile.Slot.RenderFragments, StepProfile.Slot.RenderBridges, StepProfile.Slot.BloodPaint })
                        {
                            slotMs[(int)slot] = StepProfile.Milliseconds(slot);
                        }
                    }

                    var fragments = game.AllFighters.Sum(f => f.Voxels?.Fragments.Count ?? 0);
                    var events = EventsOf(game, lastRound, lastDown);
                    lastRound = game.Round;
                    lastDown = game.AllFighters.Count(f => f.State != FighterState.Standing);
                    samples.Add(new Frame(seed, i, total, slotMs, renderMs, voxelMs, GC.CollectionCount(0) - gc0, GC.CollectionCount(2) - gc2, fragments, counts, allocs, game.Debris.Count, resolveCalls, touches, events, pauseMs) { Plain = plainMs.TryGetValue((seed, i), out var unprofiled) ? unprofiled : null });
                    selfTouches += game.SelfTouches.Count;
                    selfCells += game.SelfTouches.Sum(x => x.Removed);
                    selfHits += game.SelfWeaponHits.Count;
                }

                // 自傷の集計（標本の間隔の倍率など、結果が変わる設定で、自傷の量が変わっていないかを見る）。
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"自傷の集計 種 {seed}: {game.Round} ラウンド目、触れた {selfTouches} 回、削れたセル {selfCells}、打撃 {selfHits}"));
                sums.Add($"{game.StateChecksum():x}");
            }
        }
        finally
        {
            StepProfile.Enabled = false;
            StepProfile.TrackAllocations = false;
        }

        if (o.Get("frames-csv") is { } csvPath)
        {
            // 2026-11-30: フレームごとの生の値（CPU と GPU を同じフレームで比べる。決定的なので同じ番号は同じ場面）。Weapons は武器の当たり全部の枠。
            var inv = CultureInfo.InvariantCulture;
            // 全枠と全数量も出す（重いフレームの中身の調べ用）。枠は ms、数量はその歩の和。
            var slotNames = slots.Select(x => x.ToString().ToLowerInvariant() + "_ms");
            var countNames = Enum.GetValues<StepProfile.Counter>().Select(x => "n_" + x.ToString().ToLowerInvariant());
            var csv = new StringBuilder("seed,frame,time_s,plain_ms,plain_jit_ms,total_ms,weapons_ms,bepu_ms,resolve_calls,touches,fragments,debris," + string.Join(",", slotNames) + "," + string.Join(",", countNames) + ",events\n");
            foreach (var s in samples)
            {
                csv.AppendLine(inv, $"{s.Seed},{s.Index},{s.Index * Dt:F3},{s.Plain?.Ms:F4},{s.Plain?.JitMs:F4},{s.Total:F4},{s.Slots[(int)StepProfile.Slot.Weapons]:F4},{s.Slots[(int)StepProfile.Slot.Bepu]:F4},{s.ResolveCalls},{s.Touches},{s.Fragments},{s.Debris},{string.Join(",", s.Slots.Select(v => v.ToString("F4", inv)))},{string.Join(",", s.Counts)},\"{s.Events}\"");
            }

            File.WriteAllText(csvPath, csv.ToString());
        }

        var text = Report(scene, seconds, seeds, samples, slots, sums, plain, render, wall.Elapsed.TotalSeconds);
        var overBudget = false;
        if (budget is not null)
        {
            (var budgetText, overBudget) = CheckBudget(budget, scene, samples);
            text += budgetText;
        }

        Console.Write(text);
        if (o.Get("out") is { } outPath)
        {
            File.AppendAllText(outPath, text);
        }

        if (check && !plain.SequenceEqual(sums))
        {
            return 1;
        }

        return overBudget ? OverBudgetExit : 0;
    }

    /// <summary>種ごとに予算（<c>--budget</c>）と比べた行と、超えたか。予算は決めた PC の値なので、別の PC では比べた結果を言うだけで落とさない。</summary>
    private static (string Text, bool Over) CheckBudget(PerfBudget budget, string scene, List<Frame> samples)
    {
        var sb = new StringBuilder();
        var over = false;
        var sameMachine = string.Equals(budget.Machine, Environment.MachineName, StringComparison.OrdinalIgnoreCase);
        foreach (var group in samples.GroupBy(s => s.Seed))
        {
            var name = string.Create(CultureInfo.InvariantCulture, $"{scene}{(_venue is { } venue ? " @" + venue.Id : string.Empty)} 種 {group.Key}");
            if (budget.For(scene, _venue?.Id, group.Key) is not { } limit)
            {
                sb.AppendLine("予算なし: " + name);
                continue;
            }

            var violations = PerfBudget.Violations(limit, PerfMeasure.Of(group.Where(s => s.Slots[(int)StepProfile.Slot.RoundBodies] <= 0).Select(s => s.JudgedMs)));
            over |= sameMachine && violations.Count > 0;
            var note = sameMachine ? string.Empty : $"（予算は {budget.Machine} の値。この PC では参考）";
            sb.AppendLine((violations.Count == 0 ? "予算の内: " + name : $"**予算超え**: {name}: {string.Join("、", violations)}") + note);
        }

        sb.AppendLine();
        return (sb.ToString(), over);
    }

    /// <summary>予算超えの終了コード（1 = チェックサム不一致、2 = 引数の間違いと分ける。tools/remote-perf.sh が読む）。</summary>
    private const int OverBudgetExit = 3;

    private static bool _hitHolder = true;
    private static IReadOnlyList<string> _locomotionSet = [];

    /// <summary>対の道の試合の調整値（<see cref="FighterTuning.SupportPairFight"/> の立つ層を <c>--set</c> で上書きしたもの）。</summary>
    private static FighterTuning PairTuning() => FighterTuning.SupportPairFight with { Locomotion = StandBench.Override(FighterTuning.SupportPairFight.Locomotion!, _locomotionSet) };

    /// <summary>
    /// そのフレーム（<see cref="BoxingGame.Step"/> 1 回）に試合で起きたこと: 拳の当たり・武器の当たり・削った接触とセル数・自傷・骨折・切断・
    /// 落ちた破片・ラウンドの切り替え・倒れた / 起きた（読むだけ。重いフレームを試合の出来事に結び付ける）。
    /// </summary>
    private static string EventsOf(BoxingGame game, int lastRound, int lastDown)
    {
        var parts = new List<string>();
        void Count(string name, int n)
        {
            if (n > 0)
            {
                parts.Add($"{name} {n}");
            }
        }

        Count("拳", game.RecentHits.Count);
        Count("武器", game.WeaponHits.Count);
        var cut = game.RecentCuts.Where(c => !c.BrokeNothing).ToList();
        Count("削り", cut.Count);
        Count("セル", cut.Sum(c => c.RemovedA.Count + c.RemovedB.Count));
        Count("自傷", game.SelfTouches.Count + game.SelfWeaponHits.Count);
        Count("骨折", game.BrokenBones.Count);
        Count("切断", game.RecentSevers.Count);
        Count("落ちた破片", game.RecentLandings.Count);
        var down = game.AllFighters.Count(f => f.State != FighterState.Standing);
        if (game.Round == lastRound)
        {
            Count("倒れた", Math.Max(0, down - lastDown));
            Count("起きた", Math.Max(0, lastDown - down));
        }
        else
        {
            parts.Add($"ラウンド {lastRound}→{game.Round}");
        }

        return string.Join(" ・ ", parts);
    }

    /// <summary>重いフレームの上位と、その時の試合の出来事（時刻はフレームの終わり。動画で見るなら video の --from で同じ時刻）。</summary>
    private static string HeavyFrameEvents(List<Frame> heavy24)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:");
        sb.AppendLine();
        sb.AppendLine("| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |");
        sb.AppendLine("|---:|---:|---:|---:|---|---|---|");
        foreach (var f in heavy24)
        {
            var top = TopLevel.MaxBy(s => f.Slots[(int)s]);
            sb.AppendLine(inv, $"| {f.Seed} | {f.Index} | {f.Index * Dt:F2} | {f.Total:F1} | {top} {f.Slots[(int)top]:F1} | {(f.Gc2 > 0 ? "gen2" : f.Gc0 > 0 ? "gen0" : "")} | {f.Events} |");
        }

        return sb.ToString();
    }

    /// <summary>重いフレームの原因を見る記録（<c>--trace</c>）: 各選手の握った武器の刃先と、持ち主の胸・腰との距離、その歩の自傷、握った手の押す力。</summary>
    private static void TraceSelf(BoxingGame game, int seed, int frame, double totalMs)
    {
        var inv = CultureInfo.InvariantCulture;
        foreach (var fighter in game.AllFighters)
        {
            if (game.WeaponOf(fighter) is not { } weapon || weapon.Kind == WeaponKind.Glove)
            {
                continue;
            }

            var state = game.World.GetState(weapon.Body.BodyId);
            var tip = state.Position + System.Numerics.Vector3.Transform(Weapon.TipOf(weapon.Kind), state.Orientation);
            var self = game.SelfWeaponHits.Where(h => h.Victim == fighter).ToList();
            var push = new[] { Hand.Left, Hand.Right }.Select(h => fighter.HandPush(h).Length()).Max();
            Console.WriteLine(string.Create(inv,
                $"seed {seed} frame {frame} ({frame / 60.0:F2}s) {totalMs:F1} ms {fighter.Name}: tip→chest {System.Numerics.Vector3.Distance(tip, fighter.ChestPosition) * 1000f:F0} mm, tip→pelvis {System.Numerics.Vector3.Distance(tip, fighter.PelvisPosition) * 1000f:F0} mm, tip speed {(state.LinearVelocity + System.Numerics.Vector3.Cross(state.AngularVelocity, tip - state.Position)).Length():F1} m/s, self hits {self.Count} cells {self.Sum(h => h.Cells)} parts [{string.Join(",", self.Select(h => h.Part))}], self touches [{string.Join(",", game.SelfTouches.Where(t => t.Fighter == fighter).Select(t => $"{t.Part}:{t.Removed}cells@{System.Numerics.Vector3.Distance(t.Point, tip) * 1000f:F0}mm-from-tip"))}], hand push {push:F0} N, grip {Local(fighter, state.Position + System.Numerics.Vector3.Transform(Weapon.GripOf(weapon.Kind), state.Orientation))}, tip {Local(fighter, tip)}, touches at [{string.Join(" ", game.SelfTouches.Where(t => t.Fighter == fighter).Select(t => Local(fighter, t.Point)))}]"));
        }
    }

    /// <summary>世界の点を、選手の体の座標（右 X・上 Y・前 Z、胸の中心から）の mm で。</summary>
    private static string Local(Fighter fighter, System.Numerics.Vector3 world)
    {
        var p = fighter.Frame.InverseRotate(world - fighter.ChestPosition) * 1000f;
        return string.Create(CultureInfo.InvariantCulture, $"({p.X:F0},{p.Y:F0},{p.Z:F0})");
    }

    internal static BoxingGame Create(string scene, int seed)
    {
        var game = CreateScene(scene, seed, _venue);
        game.WeaponsHitHolder = _hitHolder;
        return game;
    }

    /// <summary>場面の名前から試合を作る。デスクトップの計測（<c>miniring-desktop --profile</c>）も同じ場面を使う。</summary>
    internal static BoxingGame CreateScene(string scene, int seed, MiniRing.Venues.Venue? venue) => scene switch
    {
        "fist" => Fist(seed, FighterTuning.Default, venue),
        // 対の道の標準の比べ（2026-12-04）: fist と同じ組・同じ種で、体の物理だけ SupportPairFight（足の裏から床を押す力を体から出す）。
        "fistpair" => Fist(seed, PairTuning(), venue),
        // 立っているだけの 2 人（StandGuard、均衡の舞台、間 1.1 m）。立つ層の費用だけを同じ場面で比べる（倒れる・打ち合う違いが混ざらない）。
        "standpair" => new BoxingGame(PairTuning(), seed, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()) with { Ring = RingLayout.BalanceStage with { StartGap = 1.1f } }),
        "katana" => new BoxingGame(seed: seed, corners: BoxingCorners.Default with
        {
            Player = SwordBot.Basic, Cpu = SwordBot.Basic,
            PlayerWeapon = WeaponKind.Katana, CpuWeapon = WeaponKind.Katana,
            PlayerTwoHanded = true, CpuTwoHanded = true, Venue = venue,
        }),
        "vfc2" => Vfc(seed, ["jin", "konrad"]),
        "royale" => Vfc(seed, RoyaleCommand.DefaultFighters),
        _ => throw new ArgumentException($"--scene は fist・fistpair・standpair・katana・vfc2・royale のどれか（{scene}）"),
    };

    private static BoxingGame Fist(int seed, FighterTuning tuning, MiniRing.Venues.Venue? venue) => new(tuning, seed, BoxingCorners.Default with
    {
        CpuName = "swarmer", Cpu = s => BotCatalog.Create("swarmer", s), Player = s => BotCatalog.Create("champion", s), Venue = venue,
    });

    /// <summary>ラウンドを作り直したフレームの終わりに、ホストと同じく前のラウンドを集めさせる（かかる時間はそのフレームに入る）。</summary>
    private static void CollectAfterRebuild(BoxingGame game, ref int round)
    {
        if (game.Round != round)
        {
            round = game.Round;
            MatchMemory.AfterRebuild();
        }
    }

    /// <summary>`--venue` の会場（無ければ null = 今までの部屋とリング）。</summary>
    private static MiniRing.Venues.Venue? _venue;

    private static BoxingGame Vfc(int seed, IReadOnlyList<string> ids)
    {
        var org = Organizations.Get("vfc");
        var rules = TvShowRules.Rules(5, 15f, org) with { IntroSeconds = 1.5f, EndSeconds = 0f };
        var corners = RoyaleCorners.From([.. ids.Select(CharacterRoster.Get)]) with { SettleSeconds = 0.5f, BreakActions = false };
        return new BoxingGame(FighterTuning.Default, seed, corners, rules, org.ArenaMood);
    }

    private static string Report(string scene, float seconds, IReadOnlyList<int> seeds, List<Frame> samples, StepProfile.Slot[] slots,
        List<string> sums, List<string> plain, bool render, double wallSeconds)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine(inv, $"## perf {scene}（{DateTime.Now:yyyy-MM-dd HH:mm}、{Environment.MachineName}）");
        sb.AppendLine();
        sb.AppendLine(inv, $"種 {string.Join(",", seeds)} × 最大 {seconds:0} 秒、{samples.Count} フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 {wallSeconds:0.0} s。物理 {Fighter.PhysicsVersion}・判断 {BoxerBot.LogicVersion}。");
        var plainText = plain.Count > 0 ? $" / 計測なし: {string.Join(" ", plain)}（{(plain.SequenceEqual(sums) ? "一致" : "**不一致**")}）" : string.Empty;
        sb.AppendLine(inv, $"チェックサム（計測あり）: {string.Join(" ", sums)}{plainText}");
        sb.AppendLine(inv, $"当たりの道: {(Aigis.Physics.Voxels.VoxelContact.Device is { } device ? $"GPU（{device.Name}、--gpu-contact）" : "CPU")}。");
        sb.AppendLine();
        var totals = samples.Select(s => s.Total).Order().ToList();
        double Pct(List<double> v, double p) => v.Count == 0 ? 0 : v[Math.Min(v.Count - 1, (int)(v.Count * p))];
        sb.AppendLine("| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |");
        sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|---|");
        sb.AppendLine(inv, $"| 物理 | {totals.Average():F2} | {Pct(totals, 0.5):F2} | {Pct(totals, 0.95):F2} | {Pct(totals, 0.99):F2} | {totals[^1]:F2} | {totals.Count(t => t > 1000.0 / 60.0) * 100.0 / totals.Count:F1}% | {samples.Sum(s => s.Gc0)} / {samples.Sum(s => s.Gc2)} |");
        // ラウンドの作り直し（StartRound。BoxingGame.RoundFade の暗転で隠す）のフレームは別に数える: 目標（最大・p99）からは外し、行を残す。
        var switchSlot = (int)StepProfile.Slot.RoundBodies;
        var rebuilt = samples.Where(s => s.Slots[switchSlot] > 0).Select(s => s.Total).Order().ToList();
        if (rebuilt.Count > 0)
        {
            var kept = samples.Where(s => s.Slots[switchSlot] <= 0).Select(s => s.Total).Order().ToList();
            sb.AppendLine(inv, $"| 物理（隠した切り替えを除く） | {kept.Average():F2} | {Pct(kept, 0.5):F2} | {Pct(kept, 0.95):F2} | {Pct(kept, 0.99):F2} | {kept[^1]:F2} | {kept.Count(t => t > 1000.0 / 60.0) * 100.0 / kept.Count:F1}% | |");
            sb.AppendLine(inv, $"| 隠した切り替え（{rebuilt.Count} 回、暗転の間） | {rebuilt.Average():F2} | | | | {rebuilt[^1]:F2} | | |");
        }
        if (samples.All(s => s.PlainMs is not null))
        {
            var bare = samples.Where(s => s.Slots[switchSlot] <= 0).Select(s => s.PlainMs!.Value).Order().ToList();
            sb.AppendLine(inv, $"| **物理（枠の計測なし、切り替えを除く。予算はこれで見る）** | {bare.Average():F2} | {Pct(bare, 0.5):F2} | {Pct(bare, 0.95):F2} | {Pct(bare, 0.99):F2} | {bare[^1]:F2} | {bare.Count(t => t > 1000.0 / 60.0) * 100.0 / bare.Count:F1}% | |");
        }

        if (render)
        {
            var r = samples.Select(s => s.Render).Order().ToList();
            sb.AppendLine(inv, $"| 描画の詰め（CPU） | {r.Average():F2} | {Pct(r, 0.5):F2} | {Pct(r, 0.95):F2} | {Pct(r, 0.99):F2} | {r[^1]:F2} | | |");
            var rv = samples.Select(s => s.RenderVoxels).Order().ToList();
            sb.AppendLine(inv, $"| 　うちボクセル（FillVoxels） | {rv.Average():F2} | {Pct(rv, 0.5):F2} | {Pct(rv, 0.95):F2} | {Pct(rv, 0.99):F2} | {rv[^1]:F2} | | |");
        }

        var stopped = samples.Where(s => s.GcPauseMs > 0).Select(s => s.GcPauseMs).ToList();
        sb.AppendLine(inv, $"| 試合中の GC の止まり（{stopped.Count} フレーム） | {(stopped.Count > 0 ? stopped.Average() : 0):F2} | | | | {(stopped.Count > 0 ? stopped.Max() : 0):F2} | | |");

        var debris = samples.Select(s => s.Debris).Order().ToList();
        sb.AppendLine(inv, $"| 飛んでいる破片の数（描画の粒） | {debris.Average():F0} | {Pct(debris.Select(d => (double)d).ToList(), 0.5):F0} | {Pct(debris.Select(d => (double)d).ToList(), 0.95):F0} | {Pct(debris.Select(d => (double)d).ToList(), 0.99):F0} | {debris[^1]} | | |");
        sb.AppendLine();
        var heavy = samples.OrderByDescending(s => s.Total).Take(Math.Max(1, samples.Count / 100)).ToList();
        var heavy24 = samples.OrderByDescending(s => s.Total).Take(Math.Min(HeavyTop, samples.Count)).ToList();
        sb.AppendLine("処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:");
        sb.AppendLine();
        var alloc = samples.Any(s => s.Allocs.Any(a => a > 0));
        sb.AppendLine("| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |" + (alloc ? " 割り当て [KB/フレーム] |" : string.Empty));
        sb.AppendLine("|---|---:|---:|---:|---:|---:|" + (alloc ? "---:|" : string.Empty));
        var mean = totals.Average();
        foreach (var slot in Order(slots))
        {
            var k = (int)slot;
            var avg = samples.Average(s => s.Slots[k]);
            var max = samples.Max(s => s.Slots[k]);
            if (max < 0.005)
            {
                continue;
            }

            var indent = TopLevel.Contains(slot) ? string.Empty : "　";
            var allocText = alloc ? string.Create(inv, $" {samples.Average(s => s.Allocs[k]) / 1024.0:F1} |") : string.Empty;
            sb.AppendLine(inv, $"| {indent}{slot} | {avg:F3} | {avg * 100 / mean:F1}% | {heavy.Average(s => s.Slots[k]):F2} | {heavy24.Average(s => s.Slots[k]):F2} | {max:F2} |{allocText}");
        }

        var accounted = samples.Average(s => TopLevel.Sum(t => s.Slots[(int)t]));
        sb.AppendLine(inv, $"| （枠の外） | {mean - accounted:F3} | {(mean - accounted) * 100 / mean:F1}% | | | |");
        sb.AppendLine();
        sb.AppendLine(ContactKindTable(samples, heavy24));
        sb.AppendLine(HeavyFrameEvents(heavy24));
        if (samples.All(s => s.Plain is not null))
        {
            sb.AppendLine(PlainHeavyFrames(samples));
        }

        sb.AppendLine("数（フレームあたりの平均 / 重い 1% の平均）: " + string.Join("、", Enum.GetValues<StepProfile.Counter>().Select(c =>
            string.Create(inv, $"{c} {samples.Average(s => s.Counts[(int)c]):F0} / {heavy.Average(s => s.Counts[(int)c]):F0}"))));
        sb.AppendLine();
        sb.AppendLine("重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:");
        sb.AppendLine();
        foreach (var f in samples.OrderByDescending(s => s.Total).Take(10))
        {
            var parts = slots.Where(s => f.Slots[(int)s] >= 0.3).OrderByDescending(s => f.Slots[(int)s]).Select(s => $"{s} {f.Slots[(int)s]:F1}");
            sb.AppendLine(inv, $"- 種 {f.Seed} の {f.Index * Dt:F2} s: **{f.Total:F1}**（破片 {f.Fragments}、GC0 {f.Gc0}）: {string.Join("・", parts)}");
        }

        if (render)
        {
            sb.AppendLine();
            sb.AppendLine("描画の詰めの重いフレームの上位 5（ms）:");
            sb.AppendLine();
            foreach (var f in samples.OrderByDescending(s => s.Render).Take(5))
            {
                sb.AppendLine(inv, $"- 種 {f.Seed} の {f.Index * Dt:F2} s（{f.Index} フレーム目）: **{f.Render:F1}**（ボクセル {f.RenderVoxels:F1}）");
            }

            var steady = samples.Where(s => s.Index > 0).Select(s => s.Render).Order().ToList();
            if (steady.Count > 0)
            {
                sb.AppendLine(inv, $"- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **{steady[^1]:F1}**、p99 {Pct(steady, 0.99):F1}");
            }
        }

        sb.AppendLine();
        return sb.ToString();
    }

    /// <summary>
    /// 計測なしの 1 フレーム: 時間、そのスレッドが JIT に使った時間と組み立てたメソッドの数。計測なしの回は暖機のすぐ後に回るので、遊ぶときの 1 試合目と同じ
    /// 「まだ温まっていないコード」を通る。計測ありの回は同じ試合の 2 周目で、差が大きいフレームは試合の計算でなく温まり方の重さ。
    /// </summary>
    private sealed record PlainFrame(double Ms, double JitMs, long JitMethods, DateTime StartUtc);

    /// <summary>計測なしの回の重いフレームと、2 周目（計測あり）の同じフレーム。</summary>
    private static string PlainHeavyFrames(List<Frame> samples)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("計測なし（暖機の後の 1 周目）の重い上位 10 と、同じフレームの 2 周目（計測あり。1 周目より速いぶんは、まだ温まっていないコードの重さ）:");
        sb.AppendLine();
        sb.AppendLine("| 種 | 時刻 [s] | 1 周目 [ms] | うち JIT [ms]（メソッド） | 2 周目 [ms] | 出来事 |");
        sb.AppendLine("|---:|---:|---:|---:|---:|---|");
        foreach (var f in samples.Where(s => s.Slots[(int)StepProfile.Slot.RoundBodies] <= 0).OrderByDescending(s => s.Plain!.Ms).Take(10))
        {
            sb.AppendLine(inv, $"| {f.Seed} | {f.Index * Dt:F2} | {f.Plain!.Ms:F1} | {f.Plain.JitMs:F1}（{f.Plain.JitMethods}） | {f.Total:F1} | {f.Events} |");
        }

        return sb.ToString();
    }

    /// <summary>JIT の事象が届ききるのを待つ時間 [ms]（<c>--jit 1</c> だけ）。</summary>
    private const int JitEventDelayMs = 1000;

    /// <summary>重いフレームとして取る数（上位 N。種や秒数が違っても同じ数で比べる）。</summary>
    private const int HeavyTop = 24;

    /// <summary>
    /// 組の種類（握った本人の体・相手の体の最初の掃き・掃き直し・武器どうし）ごとの、解いた回数・近い掃きの数・時間
    /// （全体 = 1 フレームの平均、上位 24 = 重い上位 24 フレームの平均。docs/plans/WEAPON_FRAME_BUDGET_PLAN.md 案 0）。
    /// </summary>
    private static string ContactKindTable(List<Frame> samples, List<Frame> heavy24)
    {
        var inv = CultureInfo.InvariantCulture;
        var kinds = new (string Name, StepProfile.Slot Slot, StepProfile.Counter Near, StepProfile.Counter Calls)[]
        {
            ("握った本人の体（自傷）", StepProfile.Slot.ContactSelf, StepProfile.Counter.NearSweepsSelf, StepProfile.Counter.CallsSelf),
            ("相手の体（最初の掃き）", StepProfile.Slot.ContactOther, StepProfile.Counter.NearSweepsOther, StepProfile.Counter.CallsOther),
            ("掃き直し（2 回目以降）", StepProfile.Slot.ContactRepass, StepProfile.Counter.NearSweepsRepass, StepProfile.Counter.CallsRepass),
            ("武器どうし", StepProfile.Slot.ContactClash, StepProfile.Counter.NearSweepsClash, StepProfile.Counter.CallsClash),
        };
        double Avg(List<Frame> f, Func<Frame, double> v) => f.Count == 0 ? 0 : f.Average(v);
        var sb = new StringBuilder();
        sb.AppendLine("組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:");
        sb.AppendLine();
        sb.AppendLine("| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |");
        sb.AppendLine("|---|---:|---:|---:|---:|---:|");
        var nearTotal = kinds.Sum(k => Avg(heavy24, f => f.Counts[(int)k.Near]));
        var msTotal = kinds.Sum(k => Avg(heavy24, f => f.Slots[(int)k.Slot]));
        foreach (var k in kinds)
        {
            var (callsAll, callsHeavy) = (Avg(samples, f => f.Counts[(int)k.Calls]), Avg(heavy24, f => f.Counts[(int)k.Calls]));
            var (nearAll, nearHeavy) = (Avg(samples, f => f.Counts[(int)k.Near]), Avg(heavy24, f => f.Counts[(int)k.Near]));
            var (msAll, msHeavy) = (Avg(samples, f => f.Slots[(int)k.Slot]), Avg(heavy24, f => f.Slots[(int)k.Slot]));
            sb.AppendLine(inv, $"| {k.Name} | {callsAll:F1} / {callsHeavy:F1} | {nearAll:F1} / {nearHeavy:F1} | {(nearTotal > 0 ? nearHeavy * 100 / nearTotal : 0):F0}% | {msAll:F3} / {msHeavy:F2} | {(msTotal > 0 ? msHeavy * 100 / msTotal : 0):F0}% |");
        }

        return sb.ToString();
    }

    /// <summary>外側の枠の後に、その内訳を並べる（枠の名前の順は StepProfile の宣言順）。</summary>
    private static IEnumerable<StepProfile.Slot> Order(StepProfile.Slot[] slots)
    {
        var children = new Dictionary<StepProfile.Slot, StepProfile.Slot[]>
        {
            [StepProfile.Slot.Control] = [StepProfile.Slot.Perception, StepProfile.Slot.BotRead, StepProfile.Slot.BotPerceive, StepProfile.Slot.BotRead2, StepProfile.Slot.BotChoose, StepProfile.Slot.BotExecute, StepProfile.Slot.DriveFighter, StepProfile.Slot.ApplyControl, StepProfile.Slot.FighterStamina, StepProfile.Slot.FighterStanding, StepProfile.Slot.Locomotion, StepProfile.Slot.PairLimbRows, StepProfile.Slot.PairSolve, StepProfile.Slot.StanceSplit, StepProfile.Slot.DownBearing, StepProfile.Slot.FighterDown, StepProfile.Slot.ControlTail],
            [StepProfile.Slot.PreBepu] = [StepProfile.Slot.Remember],
            [StepProfile.Slot.Weapons] = [StepProfile.Slot.MayTouch, StepProfile.Slot.SweepSetup, StepProfile.Slot.SetupRelative, StepProfile.Slot.SetupFar, StepProfile.Slot.SetupCandidates, StepProfile.Slot.SweepRun, StepProfile.Slot.RunScan, StepProfile.Slot.RunFront, StepProfile.Slot.RunOverlaps, StepProfile.Slot.RunPatch, StepProfile.Slot.RunHold, StepProfile.Slot.RunCrush, StepProfile.Slot.RunCut, StepProfile.Slot.RunSeparate, StepProfile.Slot.RunMass, StepProfile.Slot.Snap, StepProfile.Slot.SnapFind, StepProfile.Slot.SnapSplit, StepProfile.Slot.Bend, StepProfile.Slot.Cut, StepProfile.Slot.Debris, StepProfile.Slot.WeaponClash, StepProfile.Slot.ClashAfter, StepProfile.Slot.ClashPush, StepProfile.Slot.ContactSelf, StepProfile.Slot.ContactOther, StepProfile.Slot.ContactRepass, StepProfile.Slot.ContactClash, StepProfile.Slot.Bridges, StepProfile.Slot.BridgeRefresh],
            [StepProfile.Slot.PostStep] = [StepProfile.Slot.PostDebris, StepProfile.Slot.PostWounds, StepProfile.Slot.BloodGlow, StepProfile.Slot.BloodRead, StepProfile.Slot.BloodAir, StepProfile.Slot.BloodBody, StepProfile.Slot.BloodFlow, StepProfile.Slot.PostSwings, StepProfile.Slot.PostRound, StepProfile.Slot.RoundWorld, StepProfile.Slot.RoundSpawn, StepProfile.Slot.RoundBodies, StepProfile.Slot.BodyGrid, StepProfile.Slot.BodyRigid, StepProfile.Slot.BodyParts, StepProfile.Slot.BodyBridges, StepProfile.Slot.RoundArm, StepProfile.Slot.RoundControl],
        };
        var listed = new HashSet<StepProfile.Slot>();
        foreach (var top in TopLevel)
        {
            listed.Add(top);
            yield return top;
            foreach (var child in children.GetValueOrDefault(top, []))
            {
                listed.Add(child);
                yield return child;
            }
        }

        foreach (var slot in slots.Where(s => !listed.Contains(s)))
        {
            yield return slot;
        }
    }
}
