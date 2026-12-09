using System.Globalization;
using System.Numerics;
using MiniRing.Arena;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>空中の右ストレート（Puncher）を BoxingGame の世界の中で打たせ、拳の最高速を空中の測り（SoloPunchSpeedProbe）と比べる。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class BoutPunchSpeedProbe
{
    private sealed class PuncherControl(float load) : IFighterControl
    {
        private readonly PunchLab.Puncher _puncher = new(PunchLabPath.Standard, load, AimGoal.Chin);
        private float _time;
        public float Peak;
        public float Extension;
        public Fighter? Self;
        public bool Throw = true;
        public readonly float[] SpeedAt = new float[6];
        public readonly float[] TimeAt = new float[6];

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            _time += dt;
            if (Throw && !_puncher.Started && _time > 2.5f)
            {
                _puncher.Start(sense, sense.Self.LocalToWorld(Vector3.Zero));
            }

            var command = _puncher.Command(sense, sense.Self.Forward * _puncher.StepIn, dt);
            if (Self is not null && _puncher.Started && _puncher.Elapsed >= 0f && _puncher.Elapsed < 0.3f)
            {
                var speed = Self.GloveVelocity(Hand.Right).Length();
                var ext = Vector3.Distance(Self.GloveCenter(Hand.Right), Self.ShoulderPosition(Hand.Right)) / Self.ArmReach;
                for (var k = 0; k < 6; k++)
                {
                    if (ext >= 0.6f + (0.08f * k) && SpeedAt[k] == 0f)
                    {
                        SpeedAt[k] = speed;
                        TimeAt[k] = _puncher.Elapsed;
                    }
                }

                if (speed > Peak)
                {
                    Peak = speed;
                    Extension = Vector3.Distance(Self.GloveCenter(Hand.Right), Self.ShoulderPosition(Hand.Right)) / Self.ArmReach;
                }
            }

            return command;
        }
    }

    private sealed class Recorder(IFighterControl inner) : IFighterControl
    {
        public readonly List<FighterCommand> Commands = [];
        public Fighter? Self;
        public float Peak;
        public int PeakIndex;
        public readonly List<float> PunchPeaks = [];
        public readonly List<(float Speed, float Ext)> Series = [];
        private float _running;

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            var command = inner.Read(sense, dt);
            if (Self is not null)
            {
                var speed = Self.GloveVelocity(Hand.Right).Length();
                if (speed > Peak)
                {
                    Peak = speed;
                    PeakIndex = Commands.Count;
                }

                Series.Add((speed, Vector3.Distance(Self.GloveCenter(Hand.Right), Self.ShoulderPosition(Hand.Right)) / Self.ArmReach));
                if (speed < 1f)
                {
                    if (_running > 3f)
                    {
                        PunchPeaks.Add(_running);
                    }

                    _running = 0f;
                }
                else
                {
                    _running = MathF.Max(_running, speed);
                }
            }

            Commands.Add(command);
            return command;
        }
    }

    private static string Show(FighterCommand c) => string.Create(CultureInfo.InvariantCulture,
        $"hand=({c.Right.TargetLocal.X:F2},{c.Right.TargetLocal.Y:F2},{c.Right.TargetLocal.Z:F2}) spring={c.Right.Spring:F2} tuck={c.Right.Tuck:F2} twist={c.TwistBias:F2} step=({c.Step.X:F2},{c.Step.Z:F2}) move=({c.MoveWorld.X:F2},{c.MoveWorld.Z:F2}) head=({c.HeadOffset.X:F2},{c.HeadOffset.Y:F2},{c.HeadOffset.Z:F2}) left=({c.Left.TargetLocal.X:F2},{c.Left.TargetLocal.Y:F2},{c.Left.TargetLocal.Z:F2})");

    [TestMethod]
    public void BotVersusPuncher()
    {
        var attacker = (DefenseDrill.Attacker(PunchKind.Straight, 1.05f) with
        {
            Name = "attack-2", Telegraph = 0.1343f, ComboWeights = new Dictionary<string, float> { ["2"] = 1f },
        }).Validated();
        var target = BotCatalog.Boxer with { Name = "target", Attacks = false, DefenseRate = 0f };
        var botRec = new Recorder(null!);
        BoxerBot? bot = null;
        using var botGame = new BoxingGame(FighterTuning.Default, seed: 1, corners: new BoxingCorners("a", s =>
        {
            bot = new BoxerBot(attacker, s);
            botRec = new Recorder(bot);
            return botRec;
        }, s => new BoxerBot(target, s)));
        botRec.Self = botGame.Cpu;
        for (var i = 0; i < 20 * 240; i++)
        {
            botGame.Step(default, 1f / 240f);
        }

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"BOT peak={botRec.Peak:F2} at step {botRec.PeakIndex}"));
        Console.WriteLine("BOTPEAKS " + string.Join(" ", botRec.PunchPeaks.Select(p => p.ToString("F1", CultureInfo.InvariantCulture))));
        for (var k = -50; k <= 10; k += 10)
        {
            var i = botRec.PeakIndex + k;
            if (i >= 0 && i < botRec.Commands.Count)
            {
                Console.WriteLine($"BOT  {k,4}: {Show(botRec.Commands[i])}");
            }
        }

        // 速さと伸びの対（外向きに伸びていく間だけ）: 伸びの帯ごとの速さの平均と数
        var bands = new List<float>[8];
        for (var b = 0; b < 8; b++) { bands[b] = []; }
        for (var i = 1; i < botRec.Series.Count; i++)
        {
            var (v, e) = botRec.Series[i];
            if (e > botRec.Series[i - 1].Ext && v > 1f && e >= 0.5f)
            {
                bands[Math.Min(7, (int)((e - 0.5f) / 0.07f))].Add(v);
            }
        }

        Console.WriteLine("BOTBANDS " + string.Join(" | ", bands.Select((l, b) => $"ext {0.5f + (0.07f * b):F2}: mean {(l.Count > 0 ? l.Average() : 0):F1} max {(l.Count > 0 ? l.Max() : 0):F1} n={l.Count}")));
        var puncher = new Recorder(new PuncherControl(0.1343f));
        using var game = new BoxingGame(FighterTuning.Default, seed: 1, corners: new BoxingCorners("p", _ => puncher, _ => new StandGuard()));
        puncher.Self = game.Cpu;
        for (var i = 0; i < 4 * 240; i++)
        {
            game.Step(default, 1f / 240f);
        }

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"PUN peak={puncher.Peak:F2} at step {puncher.PeakIndex}"));
        for (var k = -50; k <= 10; k += 10)
        {
            var i = puncher.PeakIndex + k;
            if (i >= 0 && i < puncher.Commands.Count)
            {
                Console.WriteLine($"PUN  {k,4}: {Show(puncher.Commands[i])}");
            }
        }
    }

    [TestMethod]
    public void PuncherInsideBout()
    {
        foreach (var load in new[] { 0.1343f, 0.3357f })
        {
            var control = new PuncherControl(load);
            using var game = new BoxingGame(FighterTuning.Default, seed: 1, corners: new BoxingCorners("probe", _ => control, _ => new StandGuard()));
            control.Self = game.Cpu;
            for (var i = 0; i < (int)(4f * 240); i++)
            {
                game.Step(default, 1f / 240f);
            }

            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"BOUT speed at ext 0.6..1.0: {string.Join(" ", control.SpeedAt.Select((v, i) => $"{v:F1}@{control.TimeAt[i]:F3}s"))} load={load:F4} peak={control.Peak:F2} m/s extension={control.Extension:F2} gap={Vector3.Distance(game.Cpu.ChestPosition, game.Player.ChestPosition) / game.Cpu.ArmReach:F2}"));
        }
    }
}
