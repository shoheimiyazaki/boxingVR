using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>
/// 調査用（通常の実行から外す）: 四足・六足の走り（速さ・着いた足の滑り・骨盤の上下と傾き・脚の届き）を人の歩きと並べて測る。
/// <c>dotnet test --filter "FullyQualifiedName~InsectGaitProbe" --logger "console;verbosity=detailed"</c>
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class InsectGaitProbe
{
    private const float Dt = 1f / 240f;

    /// <summary>掃引用: 環境変数 INSECT_TUNE（例 <c>HipServoHz=120,LegHeightShare=0.5</c>）で <see cref="CpgGaitTuning"/> の値を差し替える。</summary>
    private static FighterTuning Tuned()
    {
        var cpg = FighterTuning.Default.Cpg with { };
        var tuning = FighterTuning.Default with { };
        foreach (var pair in (Environment.GetEnvironmentVariable("INSECT_TUNE") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=');
            var value = float.Parse(parts[1], CultureInfo.InvariantCulture);
            if (typeof(CpgGaitTuning).GetProperty(parts[0]) is { } property)
            {
                property.SetValue(cpg, value);
            }
            else
            {
                (typeof(FighterTuning).GetProperty(parts[0]) ?? throw new ArgumentException($"知らない調整値: {parts[0]}")).SetValue(tuning, value);
            }
        }

        return tuning with { Cpg = cpg };
    }

    private static int Whole(string name, int fallback) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } text ? int.Parse(text, CultureInfo.InvariantCulture) : fallback;

    /// <summary>左右の鎌の先の床からの高さ [m]（失っていれば -）。</summary>
    private static string ClawLow(BoxingGame game, Fighter me) => string.Join(",", new[] { Hand.Left, Hand.Right }.Select(hand =>
    {
        if (game.GloveOf(me, hand) is not { } claw)
        {
            return "-";
        }

        var s = game.World.GetState(claw.Body.BodyId);
        var tip = s.Position + Vector3.Transform(MiniRing.Weapons.Weapon.GripOf(claw.Kind) + MiniRing.Weapons.SickleClawShape.Edge(hand), s.Orientation);
        return (tip.Y - BoxingGame.RingSurfaceHeight).ToString("0.00", CultureInfo.InvariantCulture);
    }));

    /// <summary>実戦（人間のボット相手）: 自分で転ぶ回数と、転ぶ直前の体・速さ・削り。環境変数 INSECT_ID（既定 galva）・INSECT_TUNE・INSECT_SECONDS・INSECT_SEED（最初の種）・INSECT_COUNT（種の数）・INSECT_PARALLEL。</summary>
    [TestMethod]
    public void Bouts()
    {
        var beast = CharacterRoster.Get(Environment.GetEnvironmentVariable("INSECT_ID") ?? "galva");
        var seconds = float.Parse(Environment.GetEnvironmentVariable("INSECT_SECONDS") ?? "15", CultureInfo.InvariantCulture);
        var tuning = Tuned();
        // 教育の値（BotStyle）の差し替え: 環境変数 INSECT_STYLE（例 ClawFloorGap=0.2）
        var style = (Environment.GetEnvironmentVariable("INSECT_STYLE") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split('='))
            .ToDictionary(x => x[0], x => float.Parse(x[1], CultureInfo.InvariantCulture));
        var cases = (from v in "marcus,narong,jin".Split(',') from s in Enumerable.Range(Whole("INSECT_SEED", 501), Whole("INSECT_COUNT", 2)) select (v, s)).ToArray();
        var lines = new string[cases.Length];
        var sums = new (int Own, int Hurt, float Dealt, float Taken, float Path, float Time, float Tilt, float Over, float Up)[cases.Length];
        Parallel.For(0, cases.Length, new ParallelOptions { MaxDegreeOfParallelism = Whole("INSECT_PARALLEL", 2) }, k =>
        {
            var (v, s) = cases[k];
            using var game = new BoxingGame(tuning, seed: s, corners: MiniRing.Arena.BeastLab.Corners(beast, CharacterRoster.Get(v), s, true, style), rules: MiniRing.Arena.HuntLab.Rules(seconds));
            var (me, foe) = (game.Player, game.Cpu);
            var text = new StringBuilder();
            // 環境変数 INSECT_LEDGER=1 で、体に掛かった外の力の内訳（BalanceLedger）を試合ごとに出す。
            using var ledger = Whole("INSECT_LEDGER", 0) == 1 ? new MiniRing.Diagnostics.BalanceLedger(game, g => g.Player) : null;
            var frames = new List<MiniRing.Diagnostics.BalanceFrame>();
            var (push, pushes) = (new Dictionary<string, float>(), 0);
            var (own, hurt, dealt, taken, path, t, since, down) = (0, 0, 0f, 0f, 0f, 0f, 99f, false);
            var (tilt, over, upTime) = (0f, 0f, 0f);
            var last = me.PelvisPosition;
            var trail = new Queue<string>();
            for (; t < seconds && !me.IsDead && !foe.IsDead && !game.MatchOver; t += Dt)
            {
                game.Step(default, Dt);
                if (ledger?.Record(t, Dt) is { } frame && me.State == FighterState.Standing)
                {
                    frames.Add(frame);
                    // 今の傾きを増やす向き（鉛直 → 傾いた向き）の軸まわりに、どの力がどれだけ回しているか [W·cm]。負なら起こしている。
                    var lean = Vector3.Transform(Vector3.UnitY, game.World.GetState(me.Parts.Pelvis).Orientation) with { Y = 0f };
                    if (lean.LengthSquared() > 0.01f)
                    {
                        var axis = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, lean));
                        void Add(string name, Vector3 moment) => push[name] = push.GetValueOrDefault(name) + (100f * Vector3.Dot(moment, axis) / frame.Weight);
                        foreach (var source in frame.Sources)
                        {
                            Add($"{source.Kind} {source.Source}", source.Moment);
                        }

                        if (frame.Cop is { } cop)
                        {
                            Add("floor", Vector3.Cross(cop - frame.Com, frame.Ground));
                        }

                        pushes++;
                    }
                }

                since += Dt;
                foreach (var (attacker, damage) in game.RecentHits.Select(h => (h.Attacker, h.Damage)).Concat(game.WeaponHits.Select(h => (h.Attacker, h.Damage))))
                {
                    if (attacker == me)
                    {
                        dealt += damage;
                    }
                    else
                    {
                        taken += damage;
                        since = 0f;
                    }
                }

                var p = game.World.GetState(me.Parts.Pelvis);
                path += Vector3.Distance(p.Position, last);
                last = p.Position;
                if (me.State == FighterState.Standing)
                {
                    var lean = MathF.Acos(Math.Clamp(me.Uprightness, -1f, 1f)) * 180f / MathF.PI;
                    tilt += lean;
                    over += lean > 30f ? 1f : 0f;
                    upTime += 1f;
                }

                if ((int)(t / Dt) % 12 == 0)
                {
                    var c = me.LastCommand;
                    var up = Vector3.Transform(Vector3.UnitY, p.Orientation);
                    trail.Enqueue(string.Create(CultureInfo.InvariantCulture, $"      {t:0.0} y {p.Position.Y - BoxingGame.RingSurfaceHeight:0.00} v {new Vector2(p.LinearVelocity.X, p.LinearVelocity.Z).Length():0.0} up {up:0.00} upright {me.Uprightness:0.00} move {c.ClampedMove:0.0} head {c.HeadOffset:0.00} gap {Vector3.Distance(p.Position, foe.PelvisPosition):0.0} bal {me.Balance:0.0} tone {me.Tone:0.0} swing {string.Concat(Enumerable.Range(0, me.Cpg!.Count).Select(l => me.Cpg.IsSwinging(l) ? '^' : '_'))} toe {string.Join(",", Enumerable.Range(0, me.Cpg!.Count).Select(l => (game.World.GetState(me.LegToeBody(l)).Position.Y - BoxingGame.RingSurfaceHeight).ToString("0.00", CultureInfo.InvariantCulture)))} claw {ClawLow(game, me)} foe {foe.State}"));
                    if (trail.Count > 20)
                    {
                        trail.Dequeue();
                    }
                }

                var isDown = me.State == FighterState.Down;
                if (isDown && !down)
                {
                    own += since > 0.7f ? 1 : 0;
                    hurt += since > 0.7f ? 0 : 1;
                    text.AppendLine(CultureInfo.InvariantCulture, $"   {v} {s} DOWN {t:0.00} hurt {since:0.0} s ago");
                    if (since > 0.7f)
                    {
                        text.AppendJoin(Environment.NewLine, trail).AppendLine();
                    }
                }

                down = isDown;
            }

            if (frames.Count > 0)
            {
                text.AppendLine(MiniRing.Diagnostics.BalanceSummary.Format(frames, 0.5f));
                text.AppendJoin(Environment.NewLine, push.OrderByDescending(x => MathF.Abs(x.Value)).Select(x => string.Create(CultureInfo.InvariantCulture, $"  LEAN {x.Key} {x.Value / pushes:+0.0;-0.0} cm"))).AppendLine();
            }

            sums[k] = (own, hurt, dealt, taken, path, t, tilt, over, upTime);
            lines[k] = text + string.Create(CultureInfo.InvariantCulture, $"   {v} {s}: own {own} hurt {hurt} dealt {dealt:0} taken {taken:0} path {path:0} m in {t:0.0} s {(foe.IsDead ? "KILL" : me.IsDead ? "DEAD" : "")}");
        });
        var time = sums.Sum(x => x.Time);
        Console.WriteLine(string.Join(Environment.NewLine, lines));
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"SUM {beast.Id} own falls {sums.Sum(x => x.Own)} hurt falls {sums.Sum(x => x.Hurt)} dealt {sums.Sum(x => x.Dealt):0} taken {sums.Sum(x => x.Taken):0} speed {sums.Sum(x => x.Path) / time:0.00} m/s in {time:0} s, tilt mean {sums.Sum(x => x.Tilt) / sums.Sum(x => x.Up):0.0} deg, over 30 deg {100f * sums.Sum(x => x.Over) / sums.Sum(x => x.Up):0.0} %, fell in {sums.Count(x => x.Own > 0)} of {sums.Length}"));
    }

    /// <summary>走り回る間（<c>--red dash</c> と同じ道）に、自分の体が何に削られるか。</summary>
    [TestMethod]
    [DataRow("galva")]
    [DataRow("orgud")]
    public void DashDamage(string id)
    {
        var c = CharacterRoster.Get(id);
        using var game = new BoxingGame(Tuned(), seed: 1, corners: BotCatalog.Corners("boxer") with
        {
            PlayerBody = c.Build, PlayerWear = c.Wear, PlayerLook = c.Look, PlayerFaceSpec = c.Face, ExternalBlue = true, Referee = false,
        });
        var f = game.Player;
        Vector2[] points = [new(1.4f, -0.3f), new(-1.4f, -1.4f), new(1.4f, -1.4f), new(-1.4f, -0.3f)];
        var center = 0.5f * new Vector2(f.PelvisPosition.X + game.Cpu.PelvisPosition.X, f.PelvisPosition.Z + game.Cpu.PelvisPosition.Z);
        points = [.. points.Select(q => q + center)];
        var next = 0;
        var rest = 0f;
        var cuts = new SortedDictionary<string, (int Cells, float First)>();
        string Name(int body) => f.AllParts.Contains(body) ? $"self {f.KindOf(body)}#{body}" : game.Cpu.AllParts.Contains(body) ? $"foe {game.Cpu.KindOf(body)}" : body == game.GloveOf(f, Hand.Left)?.Body.BodyId || body == game.GloveOf(f, Hand.Right)?.Body.BodyId ? $"claw#{body}" : $"body#{body}";
        var state = f.State;
        for (var i = 0; i < 240 * 10; i++)
        {
            if (f.State != state)
            {
                state = f.State;
                Console.WriteLine($"  CUT STATE {i * Dt:0.00} {state} {f.LastFallCause} at {f.PelvisPosition} foe {game.Cpu.PelvisPosition} head {f.HeadPosition}");
            }

            var p = f.PelvisPosition;
            if (i % 120 == 0)
            {
                Console.WriteLine($"  CUT AT {i * Dt:0.0} ({p.X:0.00},{p.Z:0.00}) goal {points[next % points.Length]} rest {rest:0.0} foe ({game.Cpu.PelvisPosition.X:0.00},{game.Cpu.PelvisPosition.Z:0.00}) v {game.World.GetState(f.Parts.Pelvis).LinearVelocity.Length():0.0}");
            }

            var to = new Vector3(points[next % points.Length].X - p.X, 0f, points[next % points.Length].Y - p.Z);
            if (rest <= 0f && to.Length() < 0.35f)
            {
                next++;
                rest = 0.7f;
            }

            rest -= Dt;
            var direction = Vector3.Normalize(to);
            FighterCommand Guard(Fighter who, Vector3 move, Vector3 face) => new(move, face,
                new HandCommand(AiControl.Guard(Hand.Left, who.ArmReach), false), new HandCommand(AiControl.Guard(Hand.Right, who.ArmReach), false));
            game.Step(new BoxingInput(Guard(f, rest > 0f ? Vector3.Zero : direction, direction), Blue: Guard(game.Cpu, Vector3.Zero, -Vector3.UnitZ)), Dt);
            foreach (var sever in game.RecentSevers)
            {
                Console.WriteLine($"  CUT SEVER {i * Dt:0.00} {(sever.Victim == f ? "self" : "foe")} {(f.AllParts.Contains(sever.Body) ? f.KindOf(sever.Body) : default)}#{sever.Body} strength {sever.Strength:0.0}");
            }

            foreach (var cut in game.RecentCuts)
            {
                foreach (var side in new[] { cut.A, cut.B })
                {
                    var n = cut.RemovedFor(side).Count;
                    if (n > 0 && f.AllParts.Contains(side.BodyId))
                    {
                        var key = $"{Name(side.BodyId)} by {Name(side.BodyId == cut.A.BodyId ? cut.B.BodyId : cut.A.BodyId)}";
                        var old = cuts.GetValueOrDefault(key, (0, i * Dt));
                        cuts[key] = (old.Item1 + n, old.Item2);
                    }
                }
            }
        }

        Console.WriteLine($"{id} laps {next} state {f.State}");
        foreach (var (key, (cells, first)) in cuts)
        {
            Console.WriteLine($"  CUT {key}: {cells} cells from {first:0.00} s");
        }
    }

    /// <summary>強く回して倒した後の起き上がり（0.5 秒ごと）。</summary>
    [TestMethod]
    [DataRow("galva")]
    [DataRow("orgud")]
    public void Rising(string id)
    {
        var c = CharacterRoster.Get(id);
        foreach (var axis in new[] { Vector3.UnitZ, Vector3.UnitX, -Vector3.UnitX, new Vector3(0.7f, 0f, 0.7f), new Vector3(-0.7f, 0f, 0.7f) })
        {
            using var game = new BoxingGame(Tuned(), seed: 1, corners: BotCatalog.Corners("boxer") with
            {
                PlayerBody = c.Build, PlayerWear = c.Wear, PlayerLook = c.Look, PlayerFaceSpec = c.Face,
                Ring = new RingLayout(10f, 6f), ExternalBlue = true, Referee = false,
            });
            var f = game.Player;
            FighterCommand Guard(Fighter who, Vector3 face) => new(Vector3.Zero, face,
                new HandCommand(AiControl.Guard(Hand.Left, who.ArmReach), false), new HandCommand(AiControl.Guard(Hand.Right, who.ArmReach), false));
            var fell = false;
            var text = new StringBuilder();
            var up = -1f;
            for (var i = 0; i < 240 * 16 && up < 0f; i++)
            {
                if (i == 240)
                {
                    game.World.ApplyAngularImpulse(f.Parts.Pelvis, axis * (f.TotalMass * f.LegLength * f.LegLength * 2.5f));
                }

                game.Step(new BoxingInput(Guard(f, Vector3.UnitZ), Blue: Guard(game.Cpu, -Vector3.UnitZ)), Dt);
                fell |= f.State != FighterState.Standing;
                up = fell && f.State == FighterState.Standing ? i * Dt : up;
                if (i % 240 == 0)
                {
                    text.AppendLine().Append(CultureInfo.InvariantCulture, $"   RISE {i * Dt:0.0} {f.State} back {f.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:0.00} up {f.Uprightness:0.00} rise {f.Rise:0.00} tone {f.Tone:0.00} cap {f.RiseCap:0.00} limb {f.LimbSupport:0.00} lift {f.SupportLift / (f.TotalMass * 9.81f * Dt):0.00} toes {string.Join(" ", Enumerable.Range(0, f.LegCount).Select(l => (game.World.GetState(f.LegToeBody(l)).Position.Y - BoxingGame.RingSurfaceHeight).ToString("0.00", CultureInfo.InvariantCulture)))}");
                }
            }

            Console.WriteLine($"RISE {id} axis {axis} up at {up:0.0}{(up < 0f ? text : "")}");
        }
    }

    /// <summary>止まる指令の後・強く押された後に、足踏みがいつ止まるか（0.5 秒ごとの歩数・傾き・置き場所からのずれ）。</summary>
    [TestMethod]
    [DataRow("galva")]
    [DataRow("orgud")]
    public void Settling(string id)
    {
        var c = CharacterRoster.Get(id);
        using var game = new BoxingGame(Tuned(), seed: 1, corners: BotCatalog.Corners("boxer") with
        {
            PlayerBody = c.Build, PlayerWear = c.Wear, PlayerLook = c.Look, PlayerFaceSpec = c.Face,
            Ring = new RingLayout(10f, 4f), ExternalBlue = true, Referee = false,
        });
        var f = game.Player;
        FighterCommand Guard(Fighter who, Vector3 move, Vector3 face) => new(move, face,
            new HandCommand(AiControl.Guard(Hand.Left, who.ArmReach), false), new HandCommand(AiControl.Guard(Hand.Right, who.ArmReach), false));
        var text = new StringBuilder(id);
        for (var i = 0; i < 240 * 13; i++)
        {
            var t = i * Dt;
            if (i == 240 * 7)
            {
                game.World.ApplyLinearImpulse(f.Parts.Pelvis, new Vector3(3f * f.TotalMass, 0f, 0f));
            }

            game.Step(new BoxingInput(Guard(f, t is > 1.5f and < 2.2f ? -Vector3.UnitZ : Vector3.Zero, Vector3.UnitZ), Blue: Guard(game.Cpu, Vector3.Zero, -Vector3.UnitZ)), Dt);
            if (i % 120 == 119)
            {
                var p = game.World.GetState(f.Parts.Pelvis);
                var body = new Vector2(p.Position.X, p.Position.Z);
                var off = Enumerable.Range(0, f.Cpg!.Count).Select(l => Vector2.Distance(f.Cpg.HomeOf(l, body, 0f), new Vector2(game.World.GetState(f.LegToeBody(l)).Position.X, game.World.GetState(f.LegToeBody(l)).Position.Z)) / f.LegLength);
                text.AppendLine().Append(CultureInfo.InvariantCulture, $"  {t:0.0} steps {f.Cpg.Steps} active {f.Cpg.Active} v {p.LinearVelocity.Length():0.00} up {f.Uprightness:0.00} head {f.HeadPosition.Y + f.HalfExtents.Head.Y - BoxingGame.RingSurfaceHeight:0.00} back {p.Position.Y - BoxingGame.RingSurfaceHeight:0.00} yaw {BodyFrame.YawOf(Vector3.Transform(Vector3.UnitZ, p.Orientation), 0f):0.00} off {string.Join(" ", off.Select(x => x.ToString("0.00", CultureInfo.InvariantCulture)))}");
            }
        }

        Console.WriteLine(text);
    }

    [TestMethod]
    [DataRow("galva")]
    [DataRow("orgud")]
    [DataRow("marcus")]
    public void Run(string id)
    {
        if (Environment.GetEnvironmentVariable("INSECT_ID") is { Length: > 0 } only && only != id)
        {
            return; // 体ごとに別のプロセスで並べて測るとき
        }

        var c = CharacterRoster.Get(id);
        using var game = new BoxingGame(Tuned(), seed: 1, corners: BotCatalog.Corners("boxer") with
        {
            PlayerBody = c.Build, PlayerWear = c.Wear, PlayerLook = c.Look, PlayerFaceSpec = c.Face,
            Ring = new RingLayout(10f, 4f), ExternalBlue = true, Referee = false,
        });
        var f = game.Player;
        FighterCommand Guard(Fighter who, Vector3 move, Vector3 face) => new(move, face,
            new HandCommand(AiControl.Guard(Hand.Left, who.ArmReach), false), new HandCommand(AiControl.Guard(Hand.Right, who.ArmReach), false));
        var n = f.Cpg?.Count ?? 0;
        var chart = Enumerable.Range(0, n).Select(_ => new StringBuilder()).ToArray();
        var real = Enumerable.Range(0, n).Select(_ => new StringBuilder()).ToArray();
        var last = new Vector3[n];
        var slip = new List<float>();
        var toe = new List<float>();
        var reach = new List<float>();
        var error = new List<float>();
        var drift = new List<float>(); // 着いてから離れるまでに足先が床の上でずれた距離 [m]
        var downAt = new Vector3?[n];
        var phases = new (string Name, Vector3 Move, Vector3 Face, float Seconds)[]
        {
            ("stand", Vector3.Zero, Vector3.UnitZ, 1.5f), ("back", -Vector3.UnitZ, Vector3.UnitZ, 0.5f), ("rest", Vector3.Zero, Vector3.UnitZ, 1f),
            ("ahead", Vector3.UnitZ, Vector3.UnitZ, 0.9f), ("stop", Vector3.Zero, Vector3.UnitZ, 1f), ("left", Vector3.UnitX, Vector3.UnitZ, 0.5f),
            ("stop", Vector3.Zero, Vector3.UnitZ, 1f), ("slow", -0.25f * Vector3.UnitZ, Vector3.UnitZ, 2f), ("turn", Vector3.Zero, -Vector3.UnitZ, 1f),
        };
        Console.WriteLine($"{id}: legs {n}, L {f.LegLength:0.00}, stand {f.StandHeight:0.00}, mass {f.TotalMass:0}, top speed {f.WalkSpeed:0.00}");
        foreach (var (name, move, face, seconds) in phases)
        {
            slip.Clear(); toe.Clear(); reach.Clear(); error.Clear(); drift.Clear();
            var from = f.PelvisPosition;
            var (peak, low, high, tilt, steps) = (0f, 9f, 0f, 0f, f.Cpg?.Steps ?? 0);
            var (minUp, cut, wish) = (9, 0f, 0f);
            for (var i = 0; i < (int)(seconds / Dt); i++)
            {
                game.Step(new BoxingInput(Guard(f, move, face), Blue: Guard(game.Cpu, Vector3.Zero, -Vector3.UnitZ)), Dt);
                var p = game.World.GetState(f.Parts.Pelvis);
                peak = MathF.Max(peak, new Vector2(p.LinearVelocity.X, p.LinearVelocity.Z).Length());
                var y = p.Position.Y - BoxingGame.RingSurfaceHeight;
                (low, high) = (MathF.Min(low, y), MathF.Max(high, y));
                tilt = MathF.Max(tilt, MathF.Acos(Math.Clamp(Vector3.Transform(Vector3.UnitY, p.Orientation).Y, -1f, 1f)) * 180f / MathF.PI);
                cut = MathF.Max(cut, f.DiagTetherCut);
                wish += f.DiagLocomotionDesired / (int)(seconds / Dt);
                var planted = 0;
                for (var l = 0; l < n; l++)
                {
                    var t = game.World.GetState(f.LegToeBody(l));
                    var swinging = f.Cpg!.IsSwinging(l);
                    var d = f.LegDiagnostics(l);
                    var h = t.Position.Y - BoxingGame.RingSurfaceHeight;
                    if (!swinging)
                    {
                        planted++;
                        slip.Add(new Vector2(t.Position.X - last[l].X, t.Position.Z - last[l].Z).Length() / Dt);
                        toe.Add(h);
                        reach.Add(d.Reach);
                        error.Add(d.Error.Length());
                    }

                    var tip = t.Position with { Y = 0f };
                    if (swinging)
                    {
                        if (downAt[l] is { } d0)
                        {
                            drift.Add(Vector3.Distance(d0, last[l] with { Y = 0f }));
                        }

                        downAt[l] = null;
                    }
                    else
                    {
                        downAt[l] ??= tip;
                    }

                    last[l] = t.Position;
                    if (i % 6 == 0)
                    {
                        chart[l].Append(swinging ? '^' : '_');
                        real[l].Append(h > 0.10f ? '^' : '_');
                    }
                }

                minUp = Math.Min(minUp, planted);
            }

            Vector3 Up(int body) => Vector3.Transform(Vector3.UnitY, game.World.GetState(body).Orientation);
            if (name is "stand" or "ahead")
            {
                for (var l = 0; l < n; l++)
                {
                    var d = f.LegDiagnostics(l);
                    var toeBody = game.World.GetState(f.LegToeBody(l));
                    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"   leg {l} swing {d.Swinging} err {d.Error.X:0.000},{d.Error.Y:0.000},{d.Error.Z:0.000} ankle {d.AnkleAngle:0.00} hipY {d.HipY - BoxingGame.RingSurfaceHeight:0.00} heelY {d.HeelY - BoxingGame.RingSurfaceHeight:0.00} driveY {d.Drive:0} heelUp {Up(f.LegLowerBodies(l).Heel):0.00} shin {Up(f.LegLowerBodies(l).Shin):0.00} want {Vector3.Transform(Vector3.UnitY, f.LegLowerBodies(l).ShinTarget):0.00} thigh {Up(f.LegLowerBodies(l).Thigh):0.00} want {Vector3.Transform(Vector3.UnitY, f.LegLowerBodies(l).ThighTarget):0.00} fwd {Vector3.Transform(Vector3.UnitZ, game.World.GetState(f.LegLowerBodies(l).Thigh).Orientation):0.00} want {Vector3.Transform(Vector3.UnitZ, f.LegLowerBodies(l).ThighTarget):0.00}"));
                }

                var com = f.CenterOfMass - f.PelvisPosition;
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"   com-pelvis {com:0.00} desired {f.DiagLocomotionDesired:0.00} accel {f.DiagLocomotionAccel:0.0} lift {f.SupportLift / (Dt * f.TotalMass * 9.81f):0.00}"));
            }

            foreach (var b in chart.Concat(real))
            {
                b.Append('|');
            }

            var moved = f.PelvisPosition - from;
            string Q(List<float> v, float q) => v.Count == 0 ? "-" : v.Order().ElementAt((int)(q * (v.Count - 1))).ToString("0.000", CultureInfo.InvariantCulture);
            Console.WriteLine($"{name,-6} moved {new Vector2(moved.X, moved.Z).Length():0.00} m peak {peak:0.00} m/s  y {low:0.00}-{high:0.00} tilt {tilt:0.0}  steps {(f.Cpg?.Steps ?? 0) - steps} min planted {minUp} cut {cut:0.00} wish {wish:0.00}"
                + $"  slip med {Q(slip, 0.5f)} p90 {Q(slip, 0.9f)} drift med {Q(drift, 0.5f)} max {Q(drift, 1f)}  toe y med {Q(toe, 0.5f)} p90 {Q(toe, 0.9f)}  reach p90 {Q(reach, 0.9f)}  err med {Q(error, 0.5f)} p90 {Q(error, 0.9f)}  bal {f.Balance:0.00} {f.State}");
        }

        for (var l = 0; l < n; l++)
        {
            Console.WriteLine($"{l} plan {chart[l]}");
            Console.WriteLine($"  toe  {real[l]}");
        }
    }
}
