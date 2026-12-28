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
    private static readonly WeaponKind Bokken = WeaponLibrary.Get("bokken").Kind;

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
            if (Environment.GetEnvironmentVariable("WAZA_OPP") == "guard") { while (studio.Bench.Opponent != SwingOpponent.Guard) { Press(new SwingKeys(Opponent: true)); } }
            var strike = studio.Bench.Draft.Strikes[0];
            Press(new SwingKeys(Cut: true));
            StudioSwingSceneTests.Until(studio, () => studio.TrialNow?.Striking == true);
            var sheet = new byte[size * columns * size * 2 * 4];
            var started = studio.TrialNow!.Trail.Count;
            // 振り上げ 3 枚・打つ前後 3 枚・振り抜きと戻り 3 枚
            float[] times = [0.10f, 0.25f, 0.40f, 0.50f, 0.60f, 0.70f, 0.80f, 0.95f, 1.20f];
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
