using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Grab;

namespace MiniRing.Arena;

/// <summary>
/// 掴みの段 G（docs/GRAB.md）の測定と動画: 倒れた相手を引きずる・持ち上げる（<c>grablab --scene ground</c>）、
/// 床の物を拾って振る・投げる（<c>grablab --scene props</c>）。場面は本体の <see cref="GroundGrabDrill"/> など（テストと同じ）。
/// </summary>
internal static class GrabLab
{
    internal static int Command(Options o)
    {
        var scene = o.Get("scene") ?? "ground";
        var seed = o.Int("seed", 1);
        var video = o.Get("video");
        var width = o.Int("width", 1280, min: 320);
        var height = o.Int("height", 720, min: 240);
        var fps = o.Int("fps", 30, min: 10);
        using var recorder = video is null ? null : new FrameRecorder(video, width, height, fps);
        switch (scene)
        {
            case "ground":
                foreach (var ratio in (o.Get("ratios") ?? "0.6,1,1.5").Split(',').Select(s => float.Parse(s, CultureInfo.InvariantCulture)))
                {
                    var title = string.Create(CultureInfo.InvariantCulture, $"倒れた相手を掴む  体重の比 {ratio:0.0}");
                    var r = GroundGrabDrill.Run(ratio, seed, afterStep: recorder is null ? null : (game, phase, t) => recorder.Frame(game, t, title, PhaseLabel(phase)),
                        log: Console.WriteLine);
                    Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                        $"ratio {ratio:0.00} seed {seed}: held {r.Held} lift {r.LiftRise:0.000} m drag {r.Dragged:0.000} m stood {r.GrabberStood} reach {r.SecondsToHold:0.00} s"));
                }

                return 0;
            case "props":
                foreach (var name in (o.Get("props") ?? "pipe,chair,bottle,plank").Split(','))
                {
                    var kind = new MiniRing.Venues.VenueProp(name, [0f, 0f, 0f]).WeaponKind;
                    var title = $"床の物を拾う・振る・投げる  {name}";
                    var r = PropDrill.Run(kind, seed,
                        afterStep: recorder is null ? null : (game, phase, t, label) => recorder.Frame(game, t, title, PropPhaseLabel(phase), label),
                        log: Console.WriteLine);
                    Console.WriteLine(FormattableString.Invariant(
                        $"{name} seed {seed}: held {r.Held} after {r.SecondsToHold:0.00} s  {r.Heavy.Name}  tip {r.SwingTipSpeed:0.00} m/s  throw {r.Rethrown} release {r.ReleaseSpeed:0.00} m/s (hand {r.ReleaseHandSpeed:0.00}) flew {r.ThrowDistance:0.00} m  mass {r.Mass:0.00} kg"));
                }

                return 0;
            case "throw":
                return ThrowScene(o, seed, recorder);
            case "shapes":
                // 物と武器の見える形の量と、物ごとにいちばん近い武器（NearestWeapon）。
                foreach (var kind in Enum.GetValues<MiniRing.Weapons.WeaponKind>().Where(k => MiniRing.Weapons.Weapon.IsProp(k) || NearestWeapon.Candidates.Contains(k)))
                {
                    var f = NearestWeapon.FeaturesOf(kind);
                    var near = MiniRing.Weapons.Weapon.IsProp(kind) ? NearestWeapon.Of(kind) : default;
                    var line = FormattableString.Invariant(
                        $"{kind,-11} length {f.Length:0.000} m  mass {f.Mass:0.000} kg  balance {f.Balance:0.000} m  width {f.Width * 1000:0.0} mm  edge {f.Edge * 1000:0.0} mm");
                    var pick = MiniRing.Weapons.Weapon.IsProp(kind)
                        ? FormattableString.Invariant($"  → {near.Weapon} (distance {near.Distance:0.00}, scale {NearestWeapon.ScaleOf(kind, near.Weapon):0.00})")
                        : "";
                    var pieces = MiniRing.Weapons.Weapon.Build(kind).ConnectedComponents().Count;
                    Console.WriteLine(line + FormattableString.Invariant($"  pieces {pieces}") + pick);
                }

                return 0;
            default:
                Console.Error.WriteLine($"--scene は ground・props・throw・shapes です（'{scene}'）。");
                return 2;
        }
    }

    /// <summary>
    /// 離れた所から投げて当てる（<see cref="ThrowDrill"/>）。<c>--distances</c> の距離 × <c>--props</c> の物 × <c>--seeds</c> 個の種（<c>--seed</c> から）を投げて当たりを数える。
    /// <c>--practice yes</c> なら練習: 投げの調整値（仰角・距離ぶんの仰角・狙う高さ）を、練習の種で 1 つずつ動かして当たりの多い値へ寄せ、
    /// 最後に使っていない種（<c>--confirm</c> から）で始めの値と比べ直す（その種に合わせ込んだだけの値を採らない、CLAUDE.md §1.8）。
    /// </summary>
    private static int ThrowScene(Options o, int seed, FrameRecorder? recorder)
    {
        var props = (o.Get("props") ?? "pipe,chair,bottle,plank").Split(',').Select(n => (Name: n, Kind: new MiniRing.Venues.VenueProp(n, [0f, 0f, 0f]).WeaponKind)).ToArray();
        var distances = (o.Get("distances") ?? "2,3,4").Split(',').Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        var seeds = Enumerable.Range(seed, o.Int("seeds", 1, min: 1)).ToArray();
        var start = GrabTuning.Default with
        {
            ThrowLaunchDegrees = o.Float("launch", GrabTuning.Default.ThrowLaunchDegrees),
            ThrowLaunchPerMetre = o.Float("permetre", GrabTuning.Default.ThrowLaunchPerMetre),
            ThrowAimLift = o.Float("aimlift", GrabTuning.Default.ThrowAimLift),
            ThrowAimYaw = o.Float("aimyaw", GrabTuning.Default.ThrowAimYaw),
            ThrowTipTurn = o.Float("tipturn", GrabTuning.Default.ThrowTipTurn),
            ThrowOverheadHeight = o.Float("overhead", GrabTuning.Default.ThrowOverheadHeight),
            ThrowLiftForward = o.Float("liftforward", GrabTuning.Default.ThrowLiftForward),
            ThrowLiftAbove = o.Float("liftabove", GrabTuning.Default.ThrowLiftAbove),
        };

        (int Hits, int Count, float Miss, double[] PerSeed) Score(GrabTuning tuning, int[] useSeeds, bool print)
        {
            var perSeed = new double[useSeeds.Length];
            var hits = 0;
            var count = 0;
            var miss = 0f;
            foreach (var (name, kind) in props)
            {
                foreach (var distance in distances)
                {
                    for (var i = 0; i < useSeeds.Length; i++)
                    {
                        var s = useSeeds[i];
                        var title = FormattableString.Invariant($"離れて投げる  {name}  {distance:0.0} m");
                        var r = ThrowDrill.Run(kind, distance, s, tuning,
                            afterStep: recorder is null ? null : (game, phase, t, label) => recorder.Frame(game, t, title, ThrowPhaseLabel(phase), label));
                        count++;
                        hits += r.Hit ? 1 : 0;
                        perSeed[i] += r.Hit ? 1 : 0;
                        // 外れの大きさ: 胸の所を過ぎたときの高さ・横のずれ（届かなければ胸にいちばん近づいた距離）。
                        miss += r.Hit ? 0f : float.IsNaN(r.HeightError) ? r.Closest : MathF.Sqrt((r.HeightError * r.HeightError) + (r.SideError * r.SideError));
                        if (print)
                        {
                            Console.WriteLine(FormattableString.Invariant(
                                $"{name,-6} {distance:0.0} m seed {s}: held {r.Held} thrown {r.Thrown} hit {r.Hit} at {r.Distance:0.00} m release {r.ReleaseSpeed:0.00} m/s impact {r.ImpactSpeed:0.00} m/s height {r.HeightError:+0.00;-0.00} m side {r.SideError:+0.00;-0.00} m closest {r.Closest:0.00} m"));
                        }
                    }
                }
            }

            return (hits, count, miss / Math.Max(1, count), perSeed);
        }

        string Describe(GrabTuning t) => FormattableString.Invariant($"launch {t.ThrowLaunchDegrees:0.#}° + {t.ThrowLaunchPerMetre:0.#}°/m aimlift {t.ThrowAimLift:+0.00;-0.00} m aimyaw {t.ThrowAimYaw:0.#}° tipturn {t.ThrowTipTurn:0.00} overhead {t.ThrowOverheadHeight:0.00} lift {t.ThrowLiftForward:0.00}/{t.ThrowLiftAbove:0.00}");
        if (o.Get("practice") is not { } practice || practice is "no")
        {
            var (hits, count, miss, _) = Score(start, seeds, print: true);
            Console.WriteLine(FormattableString.Invariant($"{Describe(start)}: hits {hits}/{count} mean miss {miss:0.00} m"));
            return 0;
        }

        // 比べ直しは種ごとの当たりの数を組にした t の区間（PairedEvaluation.Compute）なので 2 種以上が要り、練習の種と重ならない種で行う（CLAUDE.md §1.8）。
        // 長い練習を回し終えてから落ちないよう、始める前に引数を確かめる。
        if (seeds.Length < 2)
        {
            Console.Error.WriteLine($"--practice yes は --seeds 2 以上が要ります（比べ直しを種ごとの組で比べるため。今は {seeds.Length}）。");
            return 2;
        }

        var confirmFrom = o.Int("confirm", Math.Max(101, seeds[^1] + 1));
        if (confirmFrom <= seeds[^1] && confirmFrom + seeds.Length - 1 >= seeds[0])
        {
            Console.Error.WriteLine($"--confirm {confirmFrom} からの {seeds.Length} 種が練習の種 {seeds[0]}..{seeds[^1]} と重なります。重ならない --confirm を渡してください。");
            return 2;
        }

        // 練習: 1 つずつ値を動かし、当たりが増えた（同じなら外れが小さい）方へ寄せる。歩幅は 2 巡目で半分。
        var best = start;
        var bestScore = Score(best, seeds, print: false);
        Console.WriteLine(FormattableString.Invariant($"start {Describe(best)}: hits {bestScore.Hits}/{bestScore.Count} miss {bestScore.Miss:0.00} m"));
        bool Better((int Hits, int Count, float Miss, double[] PerSeed) a, (int Hits, int Count, float Miss, double[] PerSeed) b) => a.Hits > b.Hits || (a.Hits == b.Hits && a.Miss < b.Miss - 0.005f);
        var steps = new (string Name, float Step, Func<GrabTuning, float, GrabTuning> Move)[]
        {
            ("launch", 6f, (t, d) => t with { ThrowLaunchDegrees = t.ThrowLaunchDegrees + d }),
            ("permetre", 2f, (t, d) => t with { ThrowLaunchPerMetre = t.ThrowLaunchPerMetre + d }),
            ("aimlift", 0.12f, (t, d) => t with { ThrowAimLift = t.ThrowAimLift + d }),
            ("aimyaw", 6f, (t, d) => t with { ThrowAimYaw = t.ThrowAimYaw + d }),
            ("tipturn", 0.2f, (t, d) => t with { ThrowTipTurn = Math.Clamp(t.ThrowTipTurn + d, 0f, 1f) }),
            ("overhead", 0.15f, (t, d) => t with { ThrowOverheadHeight = t.ThrowOverheadHeight + d }),
            ("liftforward", 0.15f, (t, d) => t with { ThrowLiftForward = t.ThrowLiftForward + d }),
            ("liftabove", 0.15f, (t, d) => t with { ThrowLiftAbove = t.ThrowLiftAbove + d }),
        };
        for (var round = 0; round < o.Int("rounds", 2, min: 1); round++)
        {
            var scale = MathF.Pow(0.5f, round);
            foreach (var (name, step, move) in steps)
            {
                foreach (var sign in new[] { 1f, -1f })
                {
                    var trial = move(best, sign * step * scale);
                    var score = Score(trial, seeds, print: false);
                    Console.WriteLine(FormattableString.Invariant($"  try {Describe(trial)}: hits {score.Hits}/{score.Count} miss {score.Miss:0.00} m"));
                    if (Better(score, bestScore))
                    {
                        best = trial;
                        bestScore = score;
                        break;
                    }
                }
            }

            Console.WriteLine(FormattableString.Invariant($"round {round + 1}: {Describe(best)} hits {bestScore.Hits}/{bestScore.Count} miss {bestScore.Miss:0.00} m"));
        }

        var confirm = Enumerable.Range(confirmFrom, seeds.Length).ToArray();
        var before = Score(start, confirm, print: false);
        var after = Score(best, confirm, print: false);
        Console.WriteLine(FormattableString.Invariant(
            $"confirm seeds {confirm[0]}..{confirm[^1]}: start {Describe(start)} hits {before.Hits}/{before.Count} miss {before.Miss:0.00} m → practiced {Describe(best)} hits {after.Hits}/{after.Count} miss {after.Miss:0.00} m"));
        // 種ごとの当たりの数（物 × 距離ぶん）を組にして比べ、台帳に残す（CLAUDE.md §4.8）。
        var paired = MiniRing.Statistics.PairedEvaluation.Compute(before.PerSeed, after.PerSeed);
        Console.WriteLine(FormattableString.Invariant($"paired: mean {paired.MeanA:0.00} → {paired.MeanB:0.00} hits per seed, diff {paired.MeanDiff:+0.00;-0.00} [{paired.CiLow:0.00}, {paired.CiHigh:0.00}]"));
        ConfirmLog.Append("grablab-throw", "練習で選んだ投げの調整値は、使っていない種でも当たりを増やすか（種ごとの当たりの数）", Describe(start), Describe(best), confirm, paired,
            new Dictionary<string, string> { ["props"] = string.Join(",", props.Select(p => p.Name)), ["distances"] = string.Join(",", distances) });
        return 0;
    }

    private static string ThrowPhaseLabel(ThrowDrill.Phase phase) => phase switch
    {
        ThrowDrill.Phase.Settle => "構え",
        ThrowDrill.Phase.PickUp => "拾う",
        ThrowDrill.Phase.Position => "間合いを取る",
        _ => "投げる",
    };

    private static string PropPhaseLabel(PropDrill.Phase phase) => phase switch
    {
        PropDrill.Phase.Settle => "構え",
        PropDrill.Phase.PickUp => "拾う",
        PropDrill.Phase.Swing => "振る",
        _ => "投げる",
    };

    private static string PhaseLabel(GroundGrabDrill.Phase phase) => phase switch
    {
        GroundGrabDrill.Phase.Settle => "構え",
        GroundGrabDrill.Phase.Reach => "近づいて掴む",
        GroundGrabDrill.Phase.Lift => "持ち上げる",
        GroundGrabDrill.Phase.Drag => "引きずる",
        _ => "",
    };
}

/// <summary>試合の世界を横から撮って mp4 にする（描画だけ。試合には響かない）。題と区切りの見出しを左上に出す。</summary>
internal sealed class FrameRecorder : IDisposable
{
    private static readonly Vector4 White = new(1f, 1f, 1f, 1f);
    private static readonly Vector4 Grey = new(0.78f, 0.8f, 0.86f, 1f);
    private static readonly Vector4 Panel = new(0f, 0f, 0f, 0.55f);
    private readonly HeadlessRenderer _renderer;
    private readonly Process _ffmpeg;
    private readonly int _width;
    private readonly int _height;
    private readonly int _fps;
    private readonly List<PrimitiveInstance> _instances = [];
    private readonly List<DebugLine> _lines = [];
    private float _next;
    private float _offset;
    private float _last;

    public FrameRecorder(string outPath, int width, int height, int fps)
    {
        _width = width;
        _height = height;
        _fps = fps;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
        _renderer = new HeadlessRenderer((uint)width, (uint)height);
        _ffmpeg = Process.Start(new ProcessStartInfo("ffmpeg",
            $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {width}x{height} -r {fps} -i - -c:v libx264 -pix_fmt yuv420p -crf 22 -preset medium \"{outPath}\"")
        {
            RedirectStandardInput = true,
            UseShellExecute = false,
        }) ?? throw new IOException("ffmpeg を起動できません（PATH にありますか）。");
    }

    /// <summary>左下に毎コマ出す字（撮ったコマンド・種・版。数字を出した試合そのものかを動画から確かめるため）。</summary>
    public string? Footer { get; init; }

    /// <summary>コマンドの引数のうちパスをファイル名だけにした短い形（動画の左下用。全文は台帳・記録に残す）。</summary>
    public static string ShortCommand(string command) => string.Join(' ', command.Split(' ').Select(a => a.Contains('/') || a.Contains('\\') ? Path.GetFileName(a.TrimEnd('/', '\\')) : a));

    /// <summary>
    /// 時刻 <paramref name="t"/>（その場面の中の秒。場面が変わって戻ったら続きの時刻として数える）のコマを撮る。<paramref name="corner"/> は右下の隅の字（選んだ技の名前など）。
    /// </summary>
    public void Frame(BoxingGame game, float t, string title, string phase, string? corner = null, Vector3? focus = null)
    {
        if (t + _offset < _last - 1e-4f)
        {
            _offset = _last;
            _next = _last;
        }

        var now = t + _offset;
        _last = now;
        if (now < _next - 1e-4f)
        {
            return;
        }

        // 次のコマは前のコマの予定から数える（now から数えると、歩の時刻の丸めでコマが 1 歩ずつ遅れ、動画の再生時刻がゲームの時刻からずれていった。
        // 2026-12-21: 60 Hz の歩・30 fps で 5 秒に 0.15 秒）。大きく飛んだ時（場面の切り替え）は今から数え直す。
        _next = _next + (1f / _fps) < now ? now + (1f / _fps) : _next + (1f / _fps);
        var text = new List<ScreenTextDraw>
        {
            new(title, new Vector2(32f, 40f), 32f, White, TextAnchor.Left),
            new(phase, new Vector2(32f, 80f), 26f, Grey, TextAnchor.Left),
        };
        var shapes = new List<UiShapeDraw> { new(new Vector2(330f, 62f), new Vector2(640f, 100f), Panel, new Vector4(10f)) };
        if (corner is { Length: > 0 })
        {
            var cornerWidth = Footer is null ? 500f : _width - 64f;
            shapes.Add(new UiShapeDraw(new Vector2(_width - 12f - (cornerWidth / 2f), _height - (Footer is null ? 50f : 74f)), new Vector2(cornerWidth, 44f), Panel, new Vector4(10f)));
            text.Add(new(corner, new Vector2(_width - 32f, _height - (Footer is null ? 40f : 66f)), Footer is null ? 30f : 24f, White, TextAnchor.Right));
        }

        if (Footer is { Length: > 0 } footer)
        {
            shapes.Add(new UiShapeDraw(new Vector2(_width / 2f, _height - 22f), new Vector2(_width - 24f, 32f), Panel, new Vector4(6f)));
            text.Add(new(footer, new Vector2(24f, _height - 30f), 16f, Grey, TextAnchor.Left));
        }

        BoxingRenderer.Fill(game, showTargetGhosts: false, _instances, _lines);
        var a = game.Cpu.ChestPosition;
        var b = game.Player.ChestPosition;
        var mid = focus ?? Vector3.Lerp(a, b, 0.5f);
        var axis = (b - a) with { Y = 0f };
        var side = axis.LengthSquared() > 1e-6f ? Vector3.Normalize(Vector3.Cross(axis, Vector3.UnitY)) : Vector3.UnitX;
        var eye = mid + (side * 3.4f) + new Vector3(0f, 0.9f, 0f); // 二人を結ぶ線の真横の少し上から
        var (vp, displayEye) = DisplaySpace.Standard.Camera(eye, mid, Vector3.UnitY, 45f * MathF.PI / 180f, (float)_width / _height, 0.02f, 40f);
        var rgba = _renderer.RenderPrimitiveScene(ArenaLook.Background, vp, _instances, _lines, text, particles: game.BuildParticles(), lighting: game.BuildLighting(),
            shadow: game.BuildShadow(), cameraPosition: displayEye, shapes: [.. shapes], postProcess: game.BuildPostProcess(), voxels: game.BuildVoxelVolumes());
        _ffmpeg.StandardInput.BaseStream.Write(rgba);
    }

    public void Dispose()
    {
        _ffmpeg.StandardInput.Close();
        _ffmpeg.WaitForExit();
        _ffmpeg.Dispose();
        _renderer.Dispose();
    }
}
