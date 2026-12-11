using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Bots;
using MiniRing.Training;

namespace MiniRing.Arena;

/// <summary>
/// 練習（サンドバッグ）の動画（<c>trainlab --video</c>）: 袋を横から撮り、画面に 1 発の威力のメーター [J]・その技の最高・セットと区切り・育ちの表（技の値の前 → 後）を出す。
/// 描画だけで、練習の計算（物理・採否）には響かない。
/// </summary>
internal sealed class TrainingVideo(int width, int height, int fps)
{
    /// <summary>撮る 1 セット。<paramref name="Growth"/> は右の欄に出す育ちの行（無ければ出さない）。</summary>
    internal sealed record Clip(string Heading, string Title, string Subtitle, BotStyle Style, BodyBuild? Body, IReadOnlyList<BagRound> Schedule, int Seed,
        IReadOnlyList<string> Growth);

    private const float TitleSeconds = 2f;

    /// <summary>メーターの目盛りの上限 [J]（これを越える拳は満ちたまま、数字で出す）。</summary>
    private const float MeterFull = 10f;

    private static readonly Vector4 White = new(1f, 1f, 1f, 1f);
    private static readonly Vector4 Grey = new(0.78f, 0.8f, 0.86f, 1f);
    private static readonly Vector4 Gold = new(1f, 0.85f, 0.3f, 1f);
    private static readonly Vector4 Green = new(0.45f, 0.95f, 0.55f, 1f);
    private static readonly Vector4 Panel = new(0f, 0f, 0f, 0.55f);
    private static readonly Vector4 MeterBack = new(1f, 1f, 1f, 0.15f);

    public void Make(IReadOnlyList<Clip> clips, string outPath, TextWriter log)
    {
        var watch = Stopwatch.StartNew();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
        using var renderer = new HeadlessRenderer((uint)width, (uint)height);
        using var ffmpeg = Process.Start(new ProcessStartInfo("ffmpeg",
            $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {width}x{height} -r {fps} -i - -c:v libx264 -pix_fmt yuv420p -crf 20 -preset medium \"{outPath}\"")
        {
            RedirectStandardInput = true,
            UseShellExecute = false,
        }) ?? throw new IOException("ffmpeg を起動できません（PATH にありますか）。");
        var instances = new List<PrimitiveInstance>();
        var lines = new List<DebugLine>();
        foreach (var clip in clips)
        {
            var nextFrame = 0f;
            var titled = false;
            var best = new Dictionary<Technique, float>();
            BagPunch? shown = null;
            var shownAt = float.NegativeInfinity;
            var result = BagSession.Run(clip.Style, clip.Body, clip.Schedule, clip.Seed, (game, control, meter, t) =>
            {
                if (!titled)
                {
                    titled = true;
                    for (var k = 0f; k < TitleSeconds; k += 1f / fps)
                    {
                        Emit(game, [
                            new(clip.Heading, new Vector2(width * 0.5f, height * 0.3f), 34f, Grey, TextAnchor.Center),
                            new(clip.Title, new Vector2(width * 0.5f, height * 0.45f), 54f, White, TextAnchor.Center),
                            new(clip.Subtitle, new Vector2(width * 0.5f, height * 0.58f), 28f, Gold, TextAnchor.Center),
                        ], [], 0.6f);
                    }
                }

                if (meter.Last is { } last && last.Time > shownAt)
                {
                    shown = last;
                    shownAt = last.Time;
                    if (last.Technique is { } tech)
                    {
                        best[tech] = MathF.Max(best.GetValueOrDefault(tech), last.Energy);
                    }
                }

                if (t < nextFrame)
                {
                    return;
                }

                nextFrame = t + (1f / fps);
                var round = control.Round;
                var left = control.TotalSeconds - t;
                var text = new List<ScreenTextDraw>
                {
                    new(clip.Title, new Vector2(32f, 34f), 32f, White, TextAnchor.Left),
                    new(string.Create(CultureInfo.InvariantCulture, $"{clip.Heading}  ・  {ComboLabel(round.Combo)}  ・  残り {MathF.Max(0f, left):0} 秒"), new Vector2(32f, 74f), 24f, Grey, TextAnchor.Left),
                };
                var shapes = new List<UiShapeDraw> { new(new Vector2(32f + 300f - 16f, 58f), new Vector2(600f, 100f), Panel, new Vector4(10f)) }; // 題の欄の下地（明るい部屋の壁の上でも読める）
                // 1 発の威力のメーター（左下）: 直前に袋に入った拳のエネルギー。
                var meterAt = new Vector2(32f, height - 185f);
                const float barWidth = 420f;
                shapes.Add(new UiShapeDraw(meterAt + new Vector2(barWidth * 0.5f, 72f), new Vector2(barWidth + 24f, 180f), Panel, new Vector4(10f)));
                shapes.Add(new UiShapeDraw(meterAt + new Vector2(barWidth * 0.5f, 62f), new Vector2(barWidth - 20f, 22f), MeterBack, new Vector4(6f)));
                if (shown is { } punch)
                {
                    var fade = Math.Clamp(1f - ((t - punch.Time) / 1.5f), 0.35f, 1f);
                    var fill = Math.Clamp(punch.Energy / MeterFull, 0.02f, 1f) * (barWidth - 20f);
                    var color = Vector4.Lerp(new Vector4(0.3f, 0.8f, 1f, 1f), new Vector4(1f, 0.35f, 0.2f, 1f), Math.Clamp(punch.Energy / MeterFull, 0f, 1f)) with { W = fade };
                    shapes.Add(new UiShapeDraw(meterAt + new Vector2(10f + (fill * 0.5f), 62f), new Vector2(fill, 22f), color, new Vector4(6f)));
                    text.Add(new(string.Create(CultureInfo.InvariantCulture, $"{TechniqueLabel(punch.Technique)}  {punch.Energy:0.0} J"), meterAt + new Vector2(0f, 22f), 34f, White with { W = fade }, TextAnchor.Left));
                    text.Add(new(string.Create(CultureInfo.InvariantCulture, $"運動量 {punch.Impulse:0.0} N·s ・ 拳 {punch.Speed:0.0} m/s"), meterAt + new Vector2(0f, 96f), 22f, Grey, TextAnchor.Left));
                }
                else
                {
                    text.Add(new("POWER  —", meterAt + new Vector2(0f, 22f), 34f, Grey, TextAnchor.Left));
                }

                var bestHere = Enum.GetValues<Technique>().Where(x => x == control.TechniqueOf(Hand.Left) || x == control.TechniqueOf(Hand.Right))
                    .Select(x => best.GetValueOrDefault(x)).DefaultIfEmpty(0f).Max();
                text.Add(new(string.Create(CultureInfo.InvariantCulture, $"この型の最高 {bestHere:0.0} J ・ 袋に入った {meter.Punches.Count} 発"), meterAt + new Vector2(0f, 126f), 22f, Gold, TextAnchor.Left));

                // 育ちの欄（右上）。
                if (clip.Growth.Count > 0)
                {
                    var panelWidth = 520f;
                    var rows = clip.Growth.Count + 1;
                    var origin = new Vector2(width - panelWidth - 24f, 24f);
                    shapes.Add(new UiShapeDraw(origin + new Vector2(panelWidth * 0.5f, (rows * 28f * 0.5f) + 12f), new Vector2(panelWidth, (rows * 28f) + 24f), Panel, new Vector4(10f)));
                    text.Add(new("育ち（技の値: 前 → 後）", origin + new Vector2(16f, 26f), 24f, Green, TextAnchor.Left));
                    for (var i = 0; i < clip.Growth.Count; i++)
                    {
                        text.Add(new(clip.Growth[i], origin + new Vector2(16f, 26f + ((i + 1) * 28f)), 21f, White, TextAnchor.Left));
                    }
                }

                text.Add(new(string.Create(CultureInfo.InvariantCulture, $"{t:0.0} s"), new Vector2(width - 32f, height - 28f), 20f, Grey, TextAnchor.Right));
                Emit(game, text, shapes, 0f);
            });
            log.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{clip.Title}: 袋に入った {result.Punches.Count} 発 ({watch.Elapsed.TotalSeconds:0}s)"));
        }

        ffmpeg.StandardInput.Close();
        ffmpeg.WaitForExit();
        if (ffmpeg.ExitCode != 0)
        {
            throw new IOException($"ffmpeg failed with exit code {ffmpeg.ExitCode}.");
        }

        void Emit(BoxingGame game, IReadOnlyList<ScreenTextDraw> text, IReadOnlyList<UiShapeDraw> shapes, float dim)
        {
            BoxingRenderer.Fill(game, showTargetGhosts: false, instances, lines);
            var bag = game.Bag!.State.Position;
            var trainee = game.Cpu.ChestPosition;
            var mid = Vector3.Lerp(trainee, bag, 0.45f) with { Y = (trainee.Y + bag.Y) * 0.5f };
            var axis = (bag - trainee) with { Y = 0f };
            var side = axis.LengthSquared() > 1e-6f ? Vector3.Normalize(Vector3.Cross(axis, Vector3.UnitY)) : Vector3.UnitX;
            var eye = mid + (side * 3.3f) + new Vector3(0f, 0.3f, 0f); // 練習生と袋を結ぶ線の真横から（拳が袋に入る所が見える）
            var (vp, displayEye) = DisplaySpace.Standard.Camera(eye, mid, Vector3.UnitY, 42f * MathF.PI / 180f, (float)width / height, 0.02f, 40f);
            UiShapeDraw[] all = dim > 0f ? [new UiShapeDraw(new Vector2(width * 0.5f, height * 0.5f), new Vector2(width, height), new Vector4(0f, 0f, 0f, dim)), .. shapes] : [.. shapes];
            var rgba = renderer.RenderPrimitiveScene(ArenaLook.Background, vp, instances, lines, text, particles: game.BuildParticles(), lighting: game.BuildLighting(),
                shadow: game.BuildShadow(), cameraPosition: displayEye, shapes: all, postProcess: game.BuildPostProcess(), voxels: game.BuildVoxelVolumes());
            ffmpeg.StandardInput.BaseStream.Write(rgba);
        }
    }

    internal static string TechniqueLabel(Technique? technique) => technique switch
    {
        Technique.Jab => "ジャブ",
        Technique.Cross => "ストレート",
        Technique.LeadHook => "リードフック",
        Technique.RearHook => "リアフック",
        Technique.LeadUppercut => "リードアッパー",
        Technique.RearUppercut => "リアアッパー",
        Technique.BodyJab => "ボディジャブ",
        Technique.BodyCross => "ボディストレート",
        Technique.LeadBodyHook => "リードボディフック",
        Technique.RearBodyHook => "リアボディフック",
        Technique.Overhand => "オーバーハンド",
        Technique.Feint => "フェイント",
        _ => "構えの手", // この型で打たない方の手が袋に触れた
    };

    internal static string ComboLabel(string combo) => combo switch
    {
        "1" => "ジャブ (1)",
        "2" => "ストレート (2)",
        "3" => "リードフック (3)",
        "4" => "リアフック (4)",
        "5" => "リードアッパー (5)",
        "6" => "リアアッパー (6)",
        "1-2" => "ワンツー (1-2)",
        _ => combo,
    };
}
