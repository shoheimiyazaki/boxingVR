using System.Globalization;
using System.Numerics;
using Aigis.Render;
using Aigis.Foundation;
using Aigis.Player;
using MiniRing.Characters;
using MiniRing.Studio;
using MiniRing.Training;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 撲刀の技を 1 本ずつ見る（調査用）: 宮城の体で技を出し、姿勢・足・刃筋・一本を数にし、振りの連続写真を PNG にする。
/// 環境変数 <c>WAZA_ROOT</c>（宮城のパッケージのある所）・<c>WAZA_MOVES</c>（<c>名前</c> か <c>名前@回す角</c> のカンマ区切り）・<c>WAZA_OUT</c>。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class WazaProbe
{
    private static readonly string Root = Environment.GetEnvironmentVariable("WAZA_ROOT") ?? "";
    private static readonly string Out = Environment.GetEnvironmentVariable("WAZA_OUT") ?? Path.GetTempPath();
    private static readonly WeaponKind Bokken = Environment.GetEnvironmentVariable("WAZA_WEAPON") == "katana" ? WeaponKind.Katana : WeaponLibrary.Get("bokken").Kind;

    private static IEnumerable<(string Name, float Yaw)> Moves() => (Environment.GetEnvironmentVariable("WAZA_MOVES") ?? "flow-men").Split(',')
        .Select(s => s.Split('@')).Select(p => (p[0], p.Length > 1 ? float.Parse(p[1], CultureInfo.InvariantCulture) : 0f));

    private static BoxingCorners Body()
    {
        var (fighter, error) = FighterLoader.Load(Root, "haruki-miyagi");
        Assert.IsNotNull(fighter, error);
        return CharacterBout.For(fighter, CharacterRoster.Get("jin"), 1, referee: false);
    }

    /// <summary>組み込みの型を <c>WAZA_OUT</c> へ JSON で書く（直す元）。</summary>
    [TestMethod]
    public void Export()
    {
        Directory.CreateDirectory(Out);
        foreach (var move in Motion.MoveExport.KatanaFlows()) { move.Save(Path.Combine(Out, move.Id + ".move.json")); }
    }

    [TestMethod]
    public void Numbers()
    {
        const float dt = 1f / 240f;
        var body = Body();
        Console.WriteLine("move\topp\tstandoff\tpoint\thit\tspeed\tedge\ttip\tlean\thead\tstance\tstep\thitAt\tpeakLean\tzanshin\tself");
        foreach (var (name, yaw) in Moves())
        {
            var move = SwingStore.Load(Root, "haruki-miyagi", name);
            move = yaw == 0f ? move : SwingDraft.From(move).Turned(yaw).Move;
            foreach (var opponent in new[] { SwingOpponent.Bare, SwingOpponent.Guard })
            {
                foreach (var standoff in (Environment.GetEnvironmentVariable("WAZA_STAND") ?? "-0.15,0,0.15").Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)))
                {
                    var trial = new SwingTrial(Bokken, move, SwingTrial.ArmReachOf(body.PlayerBody), opponent, standoff);
                    using var game = new BoxingGame(seed: 1, corners: SwingTrial.Corners(body, Bokken, trial.Gap, opponent, trial));
                    trial.Bind(game);
                    var log = new List<(float T, float Lean, float Head, float Stance, Vector3 Pelvis, float Tip)>();
                    var stand = game.Player.HeadPosition.Y - BoxingGame.RingSurfaceHeight;
                    var self = 0;
                    while (!trial.Done || trial.SinceDone < 0.3f)
                    {
                        game.Step(default, dt);
                        trial.Observe(dt);
                        self += game.WeaponHits.Count(h => h.Attacker == game.Player && h.Victim == game.Player);
                        if (!trial.Striking && log.Count == 0) { continue; }
                        var p = game.Player;
                        var spine = p.ChestPosition - p.PelvisPosition;
                        var facing = game.Cpu.ChestPosition - p.ChestPosition;
                        facing = Vector3.Normalize(facing with { Y = 0f });
                        var feet = game.World.GetState(p.Parts.LeftFoot).Position - game.World.GetState(p.Parts.RightFoot).Position;
                        log.Add((log.Count * dt, float.RadiansToDegrees(MathF.Atan2(Vector3.Dot(spine, facing), spine.Y)), (p.HeadPosition.Y - BoxingGame.RingSurfaceHeight) / stand,
                            Vector3.Dot(feet, facing), p.PelvisPosition, trial.Trail.Count > 0 ? trial.Trail[^1].Speed : 0f));
                    }

                    if (log.Count == 0 || trial.Meter!.Last is not { } r) { Console.WriteLine($"{name}@{yaw}\t{opponent}\t{standoff}\t出ない"); continue; }
                    var at = r.Hit is not null ? r.HitAt : move.Cuts![0].Strikes[0];
                    var hit = log[Math.Clamp((int)(at / dt), 0, log.Count - 1)];
                    Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                        $"{name}@{yaw}\t{opponent}\t{standoff}\t{r.Point?.Name ?? "-"}\t{r.Hit?.Part.ToString() ?? "-"}\t{r.Hit?.Speed ?? 0f:F1}\t{r.Hit?.EdgeDegrees ?? 0f:F0}\t{r.PeakTip:F1}\t{hit.Lean:F0}\t{hit.Head:F2}\t{hit.Stance:F2}\t{Vector3.Distance(hit.Pelvis, log[0].Pelvis):F2}\t{at:F2}\t{log.Max(x => x.Lean):F0}\t{log[^1].Lean:F0}/{log[^1].Head:F2}\t{self}"));
                }
            }
        }
    }

    /// <summary>
    /// 威力の比べ: <c>WAZA_DIR</c> の型（*.move.json）を全部、同じ相手 × 間合い（<c>WAZA_STAND</c>）で 1 本ずつ振り、
    /// いちばん重い当たりの運動量 [N·s]・頭のねじれ [rad/s]・残った脳しんとうを平均する（当たらない本は 0 として入れる）。
    /// </summary>
    [TestMethod]
    public void Power()
    {
        const float dt = 1f / 240f;
        var body = Body();
        var stands = (Environment.GetEnvironmentVariable("WAZA_STAND") ?? "-0.3,-0.15,0,0.15").Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();
        var target = Environment.GetEnvironmentVariable("WAZA_TARGET") ?? "MEN";
        var opponents = (Environment.GetEnvironmentVariable("WAZA_OPPS") ?? "Bare,Guard").Split(',').Select(Enum.Parse<SwingOpponent>).ToArray();
        var files = Directory.GetFiles(Environment.GetEnvironmentVariable("WAZA_DIR")!, "*.move.json").Order(StringComparer.Ordinal).ToArray();
        var jobs = files.SelectMany(f => opponents.SelectMany(o => stands.Select(st => (File: f, Opponent: o, Stand: st)))).ToArray();
        var results = new (bool Point, bool Touch, float Momentum, float Twist, float Concussion, float Speed, float Peak, float Low, float At, float Taken, string First, bool Severed, bool Broken)[jobs.Length];
        Parallel.For(0, jobs.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
        {
            var (file, opponent, stand) = jobs[i];
            var trial = new SwingTrial(Bokken, Motion.MoveFile.Load(file), SwingTrial.ArmReachOf(body.PlayerBody), opponent, stand);
            using var game = new BoxingGame(seed: 1, corners: SwingTrial.Corners(body, Bokken, trial.Gap, opponent, trial));
            trial.Bind(game);
            var first = "-";
            var (momentum, twist, speed, peak, low, started, taken) = (0f, 0f, 0f, 0f, 9f, false, 0f);
            while (!trial.Done || trial.SinceDone < 0.3f)
            {
                game.Step(default, dt);
                trial.Observe(dt);
                started |= trial.Striking;
                foreach (var h in game.WeaponHits.Where(h => h.Attacker == game.Cpu && h.Victim == game.Player)) { taken = MathF.Max(taken, h.Momentum); }
                if (!started) { continue; }
                foreach (var h in game.WeaponHits.Where(h => h.Attacker == game.Player && h.Victim == game.Cpu))
                {
                    if (first == "-" && game.WeaponOf(game.Player) is { } held)
                    {
                        var read = BoxingGame.ReadStrike(h, held);
                        first = string.Create(CultureInfo.InvariantCulture, $"{h.Zone} v{h.Speed:F0} {read.AxisDegrees:F0}° e{read.EdgeDegrees:F0} t{read.FromTip:F2}");
                    }

                    if (h.Momentum > momentum) { (momentum, speed) = (h.Momentum, h.Speed); }
                    twist = MathF.Max(twist, h.HeadTwist);
                }

                var p = game.Player;
                var spine = p.ChestPosition - p.PelvisPosition;
                var facing = Vector3.Normalize((game.Cpu.ChestPosition - p.ChestPosition) with { Y = 0f });
                peak = MathF.Max(peak, float.RadiansToDegrees(MathF.Atan2(Vector3.Dot(spine, facing), spine.Y)));
                low = MathF.Min(low, p.PelvisPosition.Y - BoxingGame.RingSurfaceHeight);
            }

            var last = trial.Meter!.Last;
            results[i] = (last?.Point?.Name == target, last?.Hit is not null, momentum, twist, game.Cpu.Concussion, speed, peak, low, last?.HitAt ?? 0f, taken, first, game.Cpu.ArmSevered(Hand.Left) || game.Cpu.ArmSevered(Hand.Right), game.Cpu.Fractures > 0);
        });
        var each = stands.Length * opponents.Length;
        Console.WriteLine("P\tmove\tpoints\ttouch\tmomentum\ttwist\tconcussion\tspeed\thitAt\tpeakLean\tlowPelvis\ttaken\tfirst\tsevered\tbroken");
        for (var f = 0; f < files.Length; f++)
        {
            var r = results.AsSpan(f * each, each).ToArray();
            var hit = r.Where(x => x.Touch).DefaultIfEmpty().ToArray();
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"P\t{Path.GetFileName(files[f]).Replace(".move.json", "", StringComparison.Ordinal)}\t{r.Count(x => x.Point)}/{each}\t{r.Count(x => x.Touch)}\t{r.Average(x => x.Momentum):F1}\t{r.Average(x => x.Twist):F1}\t{r.Average(x => x.Concussion):F3}\t{hit.Average(x => x.Speed):F1}\t{hit.Average(x => x.At):F2}\t{r.Max(x => x.Peak):F0}\t{r.Min(x => x.Low):F2}\t{r.Average(x => x.Taken):F1}\t{string.Join(" | ", r.Select(x => x.First))}\t{r.Count(x => x.Severed)}\t{r.Count(x => x.Broken)}"));
        }
    }

    /// <summary>1 本の試し切りを時刻ごとに書く: 距離、切っ先から相手の喉までの前後・左右・上下 [m]、切っ先の速さ、相手の切っ先の高さと技の最中か。</summary>
    [TestMethod]
    public void Trace()
    {
        const float dt = 1f / 240f;
        var body = Body();
        var opponent = Enum.Parse<SwingOpponent>(Environment.GetEnvironmentVariable("WAZA_OPPS") ?? "Raise");
        var stand = float.Parse(Environment.GetEnvironmentVariable("WAZA_STAND") ?? "0", CultureInfo.InvariantCulture);
        var trial = new SwingTrial(Bokken, Motion.MoveFile.Load(Environment.GetEnvironmentVariable("WAZA_DIR")!), SwingTrial.ArmReachOf(body.PlayerBody), opponent, stand);
        using var game = new BoxingGame(seed: 1, corners: SwingTrial.Corners(body, Bokken, trial.Gap, opponent, trial));
        trial.Bind(game);
        Console.WriteLine($"T\tgap {trial.Gap:F2}");
        for (var i = 0; (!trial.Done || trial.SinceDone < 0.2f) && i < 240 * 9; i++)
        {
            game.Step(default, dt);
            trial.Observe(dt);
            Vector3 Tip(Fighter f)
            {
                if (game.WeaponOf(f) is not { } w) { return f.ChestPosition; }
                var st = game.World.GetState(w.Body.BodyId);
                return st.Position + Vector3.Transform(Weapon.TipOf(Bokken), st.Orientation);
            }

            foreach (var h in game.WeaponHits)
            {
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"T\t{i * dt:F2}\tHIT {(h.Attacker == game.Player ? "me" : "opp")} {h.Part}/{h.Zone} v{h.Speed:F1} p{h.Momentum:F1} axis{(game.WeaponOf(h.Attacker) is { } w ? BoxingGame.ReadStrike(h, w).AxisDegrees : 0f):F0}"));
            }

            if (i % 10 != 0 || i * dt < 1.2f) { continue; }
            var forward = Vector3.Normalize((game.Cpu.ChestPosition - game.Player.ChestPosition) with { Y = 0f });
            var side = Vector3.Cross(Vector3.UnitY, forward);
            var throat = Vector3.Lerp(game.Cpu.ChestPosition, game.Cpu.HeadPosition, 0.65f);
            var miss = Tip(game.Player) - throat;
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"T\t{i * dt:F2}\tdist {Vector3.Distance(game.Player.ChestPosition with { Y = 0f }, game.Cpu.ChestPosition with { Y = 0f }):F2}\ttip {Vector3.Dot(miss, forward):F2} {Vector3.Dot(miss, side):F2} {miss.Y:F2}\tv {(trial.Trail.Count > 0 ? trial.Trail[^1].Speed : 0f):F1}\topp {Tip(game.Cpu).Y - game.Cpu.HeadPosition.Y:F2} {(trial.Striking ? "突き" : "-")}\thands {game.Cpu.GloveCenter(Hand.Right).Y - throat.Y:F2}"));
        }
    }

    [TestMethod]
    public void Strips()
    {
        const int size = 400, columns = 9;
        Directory.CreateDirectory(Out);
        using var renderer = new HeadlessRenderer(size, size);
        foreach (var (name, yaw) in Moves())
        {
            using var studio = new StudioGame(Root, new ActivityLog(), "haruki-miyagi", "swing");
            StudioSwingSceneTests.Until(studio, () => studio.PoseSceneNow is not null);
            studio.OpenSwing(name);
            void Press(SwingKeys keys) => studio.SwingInput(new Vector2(-1f), new Vector2(size), false, false, false, default, keys);
            for (var i = 0; i < (int)MathF.Round(MathF.Abs(yaw) / 0.05f); i++) { Press(new SwingKeys(Turn: MathF.Sign(yaw))); }
            if (Enum.TryParse<SwingOpponent>(Environment.GetEnvironmentVariable("WAZA_OPP"), true, out var wanted)) { while (studio.Bench.Opponent != wanted) { Press(new SwingKeys(Opponent: true)); } }
            if (Environment.GetEnvironmentVariable("WAZA_WEAPON") == "katana") { while (studio.Bench.Weapon != WeaponKind.Katana) { Press(new SwingKeys(Weapon: true)); } }
            var strike = studio.Bench.Draft.Strikes[0];
            Press(new SwingKeys(Cut: true));
            StudioSwingSceneTests.Until(studio, () => studio.TrialNow?.Striking == true);
            var sheet = new byte[size * columns * size * 2 * 4];
            var started = studio.TrialNow!.Trail.Count;
            // 振り上げ 3 枚・打つ前後 3 枚・振り抜きと戻り 3 枚
            var times = (Environment.GetEnvironmentVariable("WAZA_TIMES") ?? "0.10,0.25,0.40,0.50,0.60,0.70,0.80,0.95,1.20").Split(',').Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray();
            for (var column = 0; column < columns; column++)
            {
                StudioSwingSceneTests.Until(studio, () => studio.TrialNow is not { } t || t.Trail.Count / 240f >= times[column] || t.Done);
                for (var row = 0; row < 2; row++)
                {
                    var (origin, _) = studio.Pose!.Value;
                    var display = DisplaySpace.Standard;
                    var target = display.Point(new Vector3(origin.X, BoxingGame.RingSurfaceHeight + 0.62f, origin.Z)); // 腰の高さを真ん中に
                    var camera = new OrbitCamera(3f);
                    camera.SetView(target + (Vector3.Normalize(row == 0 ? new Vector3(1f, 0.25f, 0.1f) : new Vector3(0.55f, 0.2f, 1f)) * display.Length(3.4f)), target);
                    var view = camera.ViewProjection(1f);
                    var (instances, lines) = studio.BuildRenderables();
                    var pixels = renderer.RenderPrimitiveScene(new Vector4(0.1f, 0.12f, 0.16f, 1f), view, instances, lines, null, lighting: studio.BuildLighting(), shadow: studio.BuildShadow(),
                        cameraPosition: camera.Eye, voxels: studio.BuildVoxelVolumes());
                    for (var y = 0; y < size; y++) { Array.Copy(pixels, y * size * 4, sheet, ((((row * size) + y) * size * columns) + (column * size)) * 4, size * 4); }
                }
            }

            PngWriter.WriteRgba(Path.Combine(Out, $"{name}.png"), size * columns, size * 2, sheet);
            Console.WriteLine($"{name}: {started} {string.Join(' ', times.Select(t => t.ToString("F2", CultureInfo.InvariantCulture)))}");
        }
    }
}
