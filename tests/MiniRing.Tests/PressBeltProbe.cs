using System.Globalization;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>
/// プレス工場のベルトが体を運ぶ速さと、意識の深さとの関係を測る（調査用）。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class PressBeltProbe
{
    private const float Dt = 1f / 240f;

    public TestContext TestContext { get; set; } = null!;

    /// <summary>長いベルト（プレス無し）の上に 1 人を立たせ、意識を決まった値に保って、流される速さと立っていた時間を出す。</summary>
    [TestMethod]
    public void DriftByConsciousness()
    {
        foreach (var speed in new[] { 0f, 0.2f, 0.3f, 0.5f })
        {
            foreach (var consciousness in new[] { 1f, 0.7f, 0.5f, 0.35f, 0.25f, 0.15f, 0f })
            {
                foreach (var walks in new[] { false, true })
                {
                    var (drift, standing, end) = Drift(speed, consciousness, walks);
                    TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
                        $"belt {speed:0.0} m/s  consciousness {consciousness:0.00}  {(walks ? "bot  " : "still")}  drift {drift:+0.00;-0.00} m/s  standing {standing * 100f:0}%  end {end}"));
                }
            }
        }
    }

    /// <summary>会場のファイルのまま、意識をすぐ失わせて（ベルトのいろいろな所・向きで）、プレスに潰されるまでの時間と、最後の様子を出す。</summary>
    [TestMethod]
    public void KnockedOutRide()
    {
        var factory = VenueCatalog.Get("press-factory");
        foreach (var x in new[] { -6f, -4.4f, -3f, -1.8f })
        {
            foreach (var z in new[] { -0.9f, 0f, 0.9f })
            {
                var venue = factory with { Starts = [[x, 0f, z], [-7.2f, 0f, -z]] };
                using var game = new BoxingGame(seed: (int)((x + z) * 10f), corners: Corners(venue, still: true));
                float? down = null, crushed = null, dead = null, fell = null;
                var cells = 0;
                var t = 0f;
                for (; t < 45f && dead is null && fell is null && !game.RoundOver; t += Dt)
                {
                    game.Player.Concussion = MathF.Max(game.Player.Concussion, 1f);
                    game.Step(default, Dt);
                    down ??= game.Player.State != FighterState.Standing ? t : null;
                    foreach (var c in game.PressCrushes.Where(c => c.Victim == game.Player))
                    {
                        crushed ??= t;
                        cells += c.Cells;
                    }

                    dead ??= game.Player.IsDead ? t : null;
                    fell ??= game.Player.PelvisPosition.Y < game.Ring.SurfaceHeight - 0.5f ? t : null;
                }

                TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"ride start ({x:0.0},{z:0.0})  down {down:0.0}  crushed {crushed:0.0}  cells {cells}  dead {dead:0.0} {game.Player.DeathCause}  fell {fell:0.0}  end {t:0.0}s x {game.Player.PelvisPosition.X:0.00} z {game.Player.PelvisPosition.Z:0.00} {game.Message}"));
            }
        }
    }

    /// <summary>力の弱い板（10 kN）が何を潰すか: 骨に届いた潰れの部位・面積・板の高さ。</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void FeeblePress(bool belt)
    {
        var factory = VenueCatalog.Get("press-factory");
        var venue = factory with
        {
            Starts = [[0f, 0f, 0f], [-3.5f, 0f, 0f]],
            Presses = [factory.Presses![0] with { PistonArea = 0.0004f }],
            Pieces = [.. factory.Pieces.Select(p => belt ? p : p with { Belt = null })],
        };
        using var game = new BoxingGame(seed: 1, corners: Corners(venue, still: true));
        for (var t = 0f; t < 4.5f; t += Dt)
        {
            game.Step(default, Dt);
            foreach (var c in game.PressCrushes)
            {
                var view = game.Presses[0];
                TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"feeble belt {belt} {t:0.000}s {(c.Victim == game.Player ? "R" : "B")} {c.Part} cells {c.Cells} stress {c.Stress / 1e6f:0.0} MPa strongest {c.MaxStrength / 1e6f:0.0} MPa area {view.Area * 1e4f:0.0} cm2 plate {view.Center.Y - view.Half.Y - game.Ring.SurfaceHeight:0.00} x {game.Player.PelvisPosition.X:0.00} {game.Player.State}"));
            }
        }
    }

    /// <summary>会場のファイルのままの試合: 誰がどこで戦っていたか（ベルトの上の割合・意識の深さごとの流れ）と、決着。</summary>
    [TestMethod]
    [DataRow("champion", "swarmer")]
    [DataRow("boxer", "karate")]
    [DataRow("muaythai", "champion")]
    public void Bouts(string red, string blue)
    {
        var venue = VenueCatalog.Get("press-factory");
        var bins = new (double Travel, double Time, double X)[4];
        for (var seed = 1; seed <= 8; seed++)
        {
            var cpu = Bots.BotCatalog.Corners(blue);
            using var game = new BoxingGame(null, seed, cpu with { Player = s => Bots.BotCatalog.Create(red, s), PlayerName = red, Venue = venue });
            var t = 0f;
            var (minX, maxX) = (float.PositiveInfinity, float.NegativeInfinity);
            var notes = new List<string>();
            var was = new Dictionary<Fighter, FighterState>();
            for (; t < 120f && !game.RoundOver; t += Dt)
            {
                var before = new[] { game.Player, game.Cpu }.Select(f => f.CenterOfMass.X).ToArray();
                game.Step(default, Dt);
                var k = 0;
                foreach (var f in new[] { game.Player, game.Cpu })
                {
                    var x = f.CenterOfMass.X;
                    var bin = f.State != FighterState.Standing ? 3 : f.Faintness > 0.5f ? 2 : f.Faintness > 0.1f ? 1 : 0;
                    bins[bin] = (bins[bin].Travel + x - before[k++], bins[bin].Time + Dt, bins[bin].X + (x * Dt));
                    (minX, maxX) = (MathF.Min(minX, x), MathF.Max(maxX, x));
                    if (was.GetValueOrDefault(f, FighterState.Standing) != f.State && f.State != FighterState.GettingUp)
                    {
                        notes.Add(string.Create(CultureInfo.InvariantCulture, $"{t:0.0}{(f == game.Player ? "R" : "B")}:{f.State}@{x:0.0}"));
                    }

                    was[f] = f.State;
                }

                foreach (var c in game.PressCrushes.Take(1))
                {
                    notes.Add(string.Create(CultureInfo.InvariantCulture, $"{t:0.0}{(c.Victim == game.Player ? "R" : "B")}:faint{c.Victim.Faintness:0.0}:CRUSH"));
                }
            }

            var squeezed = notes.Where((n, i) => i == 0 || n[^5..] != "CRUSH" || !notes[i - 1].EndsWith("CRUSH", StringComparison.Ordinal));
            TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture, $"bout {red}-{blue} {seed}: {t:0.0}s x {minX:0.0}..{maxX:0.0}  {game.Message}  | {string.Join(" ", squeezed)}"));
        }

        var names = new[] { "clear", "dazed", "faint", "down " };
        for (var i = 0; i < 4; i++)
        {
            TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture, $"bout {red}-{blue} {names[i]} {bins[i].Time:0.0}s  mean velocity {bins[i].Travel / Math.Max(1e-6, bins[i].Time):+0.00;-0.00} m/s  mean x {bins[i].X / Math.Max(1e-6, bins[i].Time):0.0}"));
        }
    }

    private static BoxingCorners Corners(Venue venue, bool still)
    {
        IFighterControl Hold(IFighterControl c) => still ? new StationaryControl(c) : c;
        return new BoxingCorners("bout", s => Hold(Bots.BotCatalog.Create("swarmer", s)), s => Hold(Bots.BotCatalog.Create("champion", s)), VoxelGloves: true) with { Venue = venue };
    }

    private static (float Drift, float Standing, FighterState End) Drift(float speed, float consciousness, bool walks)
    {
        var factory = VenueCatalog.Get("press-factory");
        var belt = factory.Pieces.First(p => p.Belt is not null);
        var venue = factory with
        {
            Presses = null,
            Starts = [[-8f, 0f, 0f], [-8f, 0f, 1.7f]],
            Pieces = [belt with { Center = [0f, -0.15f, 0f], Half = [12f, 0.15f, 2.5f], Belt = [speed, 0f] }],
        };
        using var game = new BoxingGame(seed: 1, corners: Corners(venue, still: !walks));
        for (var i = 0; i < 240; i++)
        {
            game.Step(default, Dt);
        }

        const float seconds = 5f;
        var start = game.Player.CenterOfMass.X;
        var standing = 0;
        var steps = (int)(seconds / Dt);
        for (var i = 0; i < steps; i++)
        {
            foreach (var f in new[] { game.Player, game.Cpu })
            {
                f.Concussion = MathF.Max(0f, 1f - consciousness);
            }

            game.Step(default, Dt);
            standing += game.Player.State == FighterState.Standing ? 1 : 0;
        }

        return ((game.Player.CenterOfMass.X - start) / seconds, standing / (float)steps, game.Player.State);
    }
}
