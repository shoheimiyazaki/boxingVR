using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.Arena.MotionTools;

/// <summary>
/// footlag（足が体に付いていくか、2026-12-19）: 試合・踏み込み・押しの場面を回して、両者の「体（全身の重心）が足の支えからどれだけ先へ出たか」を読む（読むだけ、試合は変えない）。
/// 離れを 2 つに分ける: 計画の遅れ（捕捉点 = 重心 + 速さ / ω から、足の運びが計画した支え（着く足は着地点）まで）と、追う遅れ（計画した足の位置から実際の足まで）。
/// 重心の速さの帯ごとに平均・p95 を出す。場面: bout（名簿のキャラ <c>--red</c>・<c>--blue</c>）・lunge（<c>--style</c> のボクサーが <c>--push-at</c> 秒に踏み込む）。
/// </summary>
internal static class FootLagCommand
{
    public static readonly string[] OptionNames = ["scene", "red", "blue", "style", "seed", "seeds", "seconds", "push", "push-at", "out", "video", "slow", "from", "to", BalanceStage.OptionName];

    private const float Dt = 1f / 240f;
    private static readonly float[] SpeedBins = [0f, 0.5f, 1f, 1.5f, 2.5f, float.PositiveInfinity];

    private sealed class Tally
    {
        public readonly List<float>[] ComOut = NewBins();
        public readonly List<float>[] CaptureOut = NewBins();
        public readonly List<float>[] PlanGap = NewBins();
        public readonly List<float>[] TrackLag = NewBins();
        public readonly List<float>[] TetherCut = NewBins();
        public readonly List<float> LandingLag = [];
        public readonly List<float> HeelSpeed = [];
        public int Steps;
        public float Seconds;
        public float FastSeconds;

        private static List<float>[] NewBins() => Enumerable.Range(0, SpeedBins.Length - 1).Select(_ => new List<float>()).ToArray();
    }

    public static int Run(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        var scene = o.Get("scene") ?? "bout";
        var seconds = o.Float("seconds", scene == "bout" ? 40f : 4f, min: 0.5f);
        var seeds = o.List("seeds", [o.Get("seed") ?? "1"]).Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToList();
        var tally = new Tally();
        var csv = new StringBuilder("seed,time,who,speed,comOut,captureOut,planGap,trackLag,swing,swingForce,swingHeelY,toLanding,swingFrac,heelSpeed\n");
        string label;
        if (scene == "bout")
        {
            var red = CharacterRoster.Get(o.Get("red") ?? "jin");
            var blue = CharacterRoster.Get(o.Get("blue") ?? "edgar");
            label = $"bout {red.Id} vs {blue.Id}";
            void Bouts(Action<BoxingGame, float>? frame)
            {
                foreach (var seed in seeds)
                {
                    var prev = new Dictionary<Fighter, (int Swing, float ToLanding)>();
                    RosterLeague.RunBout(red, blue, seed, seconds, referee: true, observe: (game, i) =>
                    {
                        Sample(game.Player, "red", seed, (i + 1) / 60f, tally, csv, prev, 1f / 60f);
                        Sample(game.Cpu, "blue", seed, (i + 1) / 60f, tally, csv, prev, 1f / 60f);
                        frame?.Invoke(game, (i + 1) / 60f);
                    });
                }
            }

            if (o.Get("video") is not { } boutVideo)
            {
                Bouts(null);
            }
            else
            {
                // 同じ試合の --from〜--to 秒だけを、二人の足元を真横から低く（slow 倍のスロー、既定 2）。試合は撮っても変わらない（読むだけ）。
                var from = o.Float("from", 0f);
                var to = o.Float("to", seconds);
                var slow = o.Float("slow", 2f, min: 1f);
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(boutVideo))!);
                new SparVideo(1280, 720, 30).MakeCustom($"{red.Id} 対 {blue.Id}（種 {seeds[0]}、{from:0.0}〜{to:0.0} 秒、{slow:0} 倍スロー）", step =>
                {
                    Bouts((game, t) =>
                    {
                        if (t >= from && t <= to)
                        {
                            step(game, (t - from) * slow, $"{t:0.00} s", null);
                        }
                    });
                    return "";
                }, game =>
                {
                    var mid = (game.Player.PelvisPosition + game.Cpu.PelvisPosition) * 0.5f;
                    var axis = (game.Cpu.PelvisPosition - game.Player.PelvisPosition) with { Y = 0f };
                    var side = axis.LengthSquared() > 1e-6f ? Vector3.Normalize(Vector3.Cross(axis, Vector3.UnitY)) : Vector3.UnitX;
                    // リングの中心の側から撮る（ロープ際でカメラがコーナーの柱・壁に入らない）。
                    var toCenter = (game.Layout.Center - mid) with { Y = 0f };
                    side = Vector3.Dot(side, toCenter) < 0f ? -side : side;
                    var floor = BoxingGame.RingSurfaceHeight;
                    var distance = MathF.Max(3.2f, 1.4f * axis.Length());
                    return (new Vector3(mid.X, floor + 0.75f, mid.Z) + (side * distance), new Vector3(mid.X, floor + 0.6f, mid.Z), Vector3.UnitY);
                }, Path.GetFullPath(boutVideo), Console.Out);
            }
        }
        else if (scene == "lunge")
        {
            var style = BotCatalog.Style(o.Get("style") ?? "champion");
            var at = o.Float("push-at", 1.5f);
            var share = o.Float("push", 1f, min: 0f);
            label = $"lunge {style.Name}";
            var video = o.Get("video");
            var slow = o.Float("slow", 4f, min: 1f);
            Vector3? origin = null;
            void Lunges(Action<BoxingGame, float>? frame)
            {
                foreach (var seed in seeds)
                {
                    var corners = BalanceStage.Apply(new BoxingCorners("stand", _ => new StandGuard(), _ => new Lunge(at, share), PlayerBody: style.Build, PlayerFace: style.Face), o);
                    using var game = new BoxingGame(seed: seed, corners: corners);
                    origin = game.Player.PelvisPosition;
                    var prev = new Dictionary<Fighter, (int Swing, float ToLanding)>();
                    for (var i = 0; i < (int)MathF.Round(seconds / Dt); i++)
                    {
                        game.Step(default, Dt);
                        Sample(game.Player, "red", seed, (i + 1) * Dt, tally, csv, prev, Dt);
                        frame?.Invoke(game, (i + 1) * Dt);
                    }
                }
            }

            if (video is null)
            {
                Lunges(null);
            }
            else
            {
                // 足元を真横から（始めの位置に据えて、踏み込む向きの中ほどを見る。動いた量が見える）、slow 倍のスロー。
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(video))!);
                new SparVideo(1280, 720, 30).MakeCustom($"踏み込み（{style.Name}、{slow:0} 倍スロー）", step =>
                {
                    Lunges((game, t) => step(game, t * slow, $"{t:0.00} s", null));
                    return "";
                }, game =>
                {
                    var start = origin ?? game.Player.PelvisPosition;
                    var forward = game.Player.Frame.Forward with { Y = 0f };
                    forward = forward.LengthSquared() > 1e-6f ? Vector3.Normalize(forward) : Vector3.UnitZ;
                    var side = Vector3.Cross(Vector3.UnitY, forward);
                    var look = start + (forward * 0.6f);
                    var floor = BoxingGame.RingSurfaceHeight;
                    return (new Vector3(look.X, floor + 0.7f, look.Z) + (side * 3.4f), new Vector3(look.X, floor + 0.55f, look.Z), Vector3.UnitY);
                }, Path.GetFullPath(video), Console.Out);
            }
        }
        else
        {
            throw new ArgumentException($"--scene は bout / lunge です（{scene}）。");
        }

        var output = o.Get("out") ?? Path.Combine("media_tmp", "footlag", scene);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        var report = Report(label, seeds, tally);
        File.WriteAllText(output + ".footlag.txt", report);
        File.WriteAllText(output + ".footlag.csv", csv.ToString());
        Console.WriteLine(report);
        Console.WriteLine($"書いた: {output}.footlag.txt / .csv");
        return 0;
    }

    private static void Sample(Fighter me, string who, int seed, float time, Tally tally, StringBuilder csv, Dictionary<Fighter, (int Swing, float ToLanding)> prev, float dt)
    {
        if (me.State != FighterState.Standing || me.Footwork is null)
        {
            prev.Remove(me);
            return;
        }

        var leg = MathF.Max(0.1f, me.LegLength);
        var com3 = me.CenterOfMass;
        var vel3 = me.CenterOfMassVelocity;
        var com = new Vector2(com3.X, com3.Z);
        var vel = new Vector2(vel3.X, vel3.Z);
        var lead = me.DiagBall(Footwork.Lead);
        var rear = me.DiagBall(Footwork.Rear);
        var ground = MathF.Min(me.DiagHeelHeight(0), me.DiagHeelHeight(1)) - 0.03f;
        var omega = MathF.Sqrt(9.81f / MathF.Max(0.3f, com3.Y - ground));
        var capture = com + (vel / omega);
        var swing = me.DiagSwingingFoot;
        // 計画した支え: 着いている足は計画の位置、踏み出している足は着地点。
        var planLead = swing == Footwork.Lead && me.Footwork.Landing is { } l1 ? l1.Ball : me.DiagPlannedBall(Footwork.Lead);
        var planRear = swing == Footwork.Rear && me.Footwork.Landing is { } l2 ? l2.Ball : me.DiagPlannedBall(Footwork.Rear);
        // 実際の支えは床に着いている足だけ（宙の足は数えない）。
        var comOut = swing switch
        {
            Footwork.Lead => Vector2.Distance(com, rear),
            Footwork.Rear => Vector2.Distance(com, lead),
            _ => DistanceToSegment(com, lead, rear),
        } / leg;
        var captureOut = DistanceToSegment(capture, lead, rear) / leg;
        var planGap = DistanceToSegment(capture, planLead, planRear) / leg;
        var trackLag = MathF.Max(me.DiagFootLag(0), me.DiagFootLag(1)) / leg;
        var speed = vel.Length();
        var bin = 0;
        while (bin < SpeedBins.Length - 2 && speed >= SpeedBins[bin + 1])
        {
            bin++;
        }

        tally.ComOut[bin].Add(comOut);
        tally.CaptureOut[bin].Add(captureOut);
        tally.PlanGap[bin].Add(planGap);
        tally.TrackLag[bin].Add(trackLag);
        tally.TetherCut[bin].Add(me.DiagTetherCut);
        tally.HeelSpeed.Add(MathF.Max(me.DiagHeelSpeed(0), me.DiagHeelSpeed(1)));
        tally.Seconds += dt;
        tally.FastSeconds += speed >= 1f ? dt : 0f;
        // 宙の足: 着地点までの残り（実際の母指球から）、引く力、かかとの高さ、運びの経過。
        var toLanding = swing >= 0 && me.Footwork.Landing is { } land ? Vector2.Distance(me.DiagBall(swing), land.Ball) / leg : 0f;
        var swingForce = swing >= 0 ? me.DiagFootDriveForce(swing) : 0f;
        var swingHeel = swing >= 0 ? me.DiagHeelHeight(swing) - ground : 0f;
        // 1 歩の終わり（宙の足が着いた歩）: 着く直前の標本で、足が計画の着地点からどれだけ離れていたか。
        if (prev.TryGetValue(me, out var was) && was.Swing >= 0 && swing != was.Swing)
        {
            tally.LandingLag.Add(was.ToLanding);
            tally.Steps++;
        }

        prev[me] = (swing, toLanding);
        csv.Append(CultureInfo.InvariantCulture, $"{seed},{time:F4},{who},{speed:F3},{comOut:F3},{captureOut:F3},{planGap:F3},{trackLag:F3},{swing},{swingForce:F1},{swingHeel:F3},{toLanding:F3},{me.Footwork.SwingFraction:F2},{MathF.Max(me.DiagHeelSpeed(0), me.DiagHeelSpeed(1)):F2}\n");
    }

    private static string Report(string label, IReadOnlyList<int> seeds, Tally t)
    {
        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"footlag {label}  種 {string.Join(',', seeds)}  立っている時間 {t.Seconds:F1} s（重心 1 m/s 以上 {t.FastSeconds:F1} s）  歩 {t.Steps}");
        sb.AppendLine("長さは脚の長さ単位。重心の外 = 重心から床に着いた足（両足なら結ぶ線）まで。捕捉の外 = 捕捉点から両足を結ぶ線まで。計画の遅れ = 捕捉点から計画の支え（宙の足は着地点）まで。追う遅れ = 計画の足と実際の足の差の大きい方。");
        sb.AppendLine("重心の速さ m/s | 割合 | 重心の外 平均/p95 | 捕捉の外 平均/p95 | 計画の遅れ 平均/p95 | 追う遅れ 平均/p95 | つなぎ止めで切った割合 平均");
        var total = t.ComOut.Sum(b => b.Count);
        for (var b = 0; b < SpeedBins.Length - 1; b++)
        {
            var n = t.ComOut[b].Count;
            if (n == 0)
            {
                continue;
            }

            var hi = float.IsInfinity(SpeedBins[b + 1]) ? "  " : SpeedBins[b + 1].ToString("F1", CultureInfo.InvariantCulture);
            sb.AppendLine(CultureInfo.InvariantCulture,
                $"{SpeedBins[b]:F1}-{hi} | {100f * n / total:F1}% | {Mean(t.ComOut[b]):F3}/{P(t.ComOut[b], 0.95f):F3} | {Mean(t.CaptureOut[b]):F3}/{P(t.CaptureOut[b], 0.95f):F3} | {Mean(t.PlanGap[b]):F3}/{P(t.PlanGap[b], 0.95f):F3} | {Mean(t.TrackLag[b]):F3}/{P(t.TrackLag[b], 0.95f):F3} | {Mean(t.TetherCut[b]):F3}");
        }

        sb.AppendLine(CultureInfo.InvariantCulture, $"着地の遅れ（宙の足が着く直前の、計画の着地点までの残り）平均 {Mean(t.LandingLag):F3} p95 {P(t.LandingLag, 0.95f):F3} 最大 {(t.LandingLag.Count > 0 ? t.LandingLag.Max() : 0f):F3}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"かかとの速さ（速い方）p95 {P(t.HeelSpeed, 0.95f):F2} m/s 最大 {(t.HeelSpeed.Count > 0 ? t.HeelSpeed.Max() : 0f):F2} m/s");
        return sb.ToString();
    }

    private static float Mean(List<float> v) => v.Count == 0 ? 0f : v.Average();

    private static float P(List<float> v, float q)
    {
        if (v.Count == 0)
        {
            return 0f;
        }

        var sorted = v.OrderBy(x => x).ToList();
        return sorted[Math.Clamp((int)(q * (sorted.Count - 1)), 0, sorted.Count - 1)];
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        var s = ab.LengthSquared() < 1e-12f ? 0f : Math.Clamp(Vector2.Dot(p - a, ab) / ab.LengthSquared(), 0f, 1f);
        return Vector2.Distance(p, a + (ab * s));
    }

    /// <summary>構えたまま <c>at</c> 秒に相手へ向けて脚のバネを割合 <c>share</c> で放つ（balance の lunge と同じ）。</summary>
    private sealed class Lunge(float at, float share) : IFighterControl
    {
        private readonly StandGuard _guard = new();
        private float _time;

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            _time += dt;
            var command = _guard.Read(sense, dt);
            return _time >= at && _time < at + TechniqueExecution.LungePulseSeconds ? command with { Step = command.FaceDirection * share } : command;
        }
    }
}
