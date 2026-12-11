using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Bots;
using MiniRing.Training;
using Run = MiniRing.Training.MittTraining.Run;

namespace MiniRing.Arena;

/// <summary>
/// ミット打ちの練習（<c>trainlab --drill mitts</c>、docs/plans/BOXER_TRAINING_PLAN.md T2）の報告。練習そのものは本体の <see cref="MittTraining"/>（ファイターキットの <c>train --drill mitts</c> と同じ）。
/// </summary>
internal static class MittLab
{
    /// <summary>練習（本体の <see cref="MittTraining.Train"/>）。<paramref name="record"/> なら、使わなかった種での比べ直しを <see cref="ConfirmLog"/> に残す。</summary>
    internal static Run Train(BotStyle style, BodyBuild? body, int steps, int evals, int heldOut, float seconds, int seed, TextWriter log, bool record = true)
    {
        var run = MittTraining.Train(style, body, steps, evals, heldOut, seconds, seed, log.WriteLine);
        if (record)
        {
            ConfirmLog.Append("trainlab-mitts", $"ミット打ちの練習で返しをかわす割合は上がったか（{style.Name}）", "練習の後", "練習の前", run.HeldOut, run.Evade, new Dictionary<string, string> { ["steps"] = steps.ToString(CultureInfo.InvariantCulture) });
            ConfirmLog.Append("trainlab-mitts", $"ミット打ちの練習でミットに入るエネルギーは上がったか（{style.Name}）", "練習の後", "練習の前", run.HeldOut, run.Energy, new Dictionary<string, string> { ["steps"] = steps.ToString(CultureInfo.InvariantCulture) });
        }

        return run;
    }
    internal static string Markdown(Run run, string who)
    {
        var p = (run.Initial.Training ?? TrainingStyle.Default).Validated();
        var accepted = run.Steps.Where(s => s.Accepted).ToList();
        var lines = new List<string>
        {
            $"# ミット打ちの練習: {who}",
            "",
            string.Create(CultureInfo.InvariantCulture, $"- 版: physics {PhysicsVersions.Body} material {PhysicsVersions.Material} logic {BoxerBot.LogicVersion}"),
            string.Create(CultureInfo.InvariantCulture, $"- 点: 拳 = 単発の型を {run.Seconds:0} 秒打った、打った 1 本あたりのミット（トレーナーの拳・前腕）のエネルギー [J]。守り = ワンツーを {run.Seconds * 1.6f:0} 秒打つ間のトレーナーの返しを、頭に入れずにかわした割合"),
            string.Create(CultureInfo.InvariantCulture, $"- 一歩ごとに新しい種 {run.Evals} 個の前後の差で採否（慎重さ × 標準誤差の門）、採った一歩は使わなかった種 {run.HeldOutCount} 個で比べ直す"),
            string.Create(CultureInfo.InvariantCulture, $"- 個性: 守りの割合 {p.DefenseShare:0.00}・一歩 {p.Step:0.00}・頑固さ {p.Stubbornness}・慎重さ {p.Caution:0.00}"),
            "",
            string.Create(CultureInfo.InvariantCulture, $"## 結果: 採った一歩 {accepted.Count} / {run.Steps.Count}、使わなかった種でも良かった {accepted.Count(s => s.Holds)} / {accepted.Count}"),
            "",
            "| 比べ（使わなかった種） | 前 | 後 | 差 | 95% 区間 | 判定 |",
            "|---|---|---|---|---|---|",
            string.Create(CultureInfo.InvariantCulture, $"| かわした割合 | {run.Evade.MeanB:0.000} | {run.Evade.MeanA:0.000} | {run.Evade.MeanDiff:+0.000;-0.000} | {run.Evade.CiLow:0.000}〜{run.Evade.CiHigh:0.000} | {run.Evade.Verdict} |"),
            string.Create(CultureInfo.InvariantCulture, $"| ミットのエネルギー [J/本] | {run.Energy.MeanB:0.00} | {run.Energy.MeanA:0.00} | {run.Energy.MeanDiff:+0.00;-0.00} | {run.Energy.CiLow:0.00}〜{run.Energy.CiHigh:0.00} | {run.Energy.Verdict} |"),
            "",
            "## 一歩ごと",
            "",
            "| # | 種類 | 値 | 前 → 候補 | 点 前 | 点 候補 | 採否 | 使わなかった種の差 [95% 区間] |",
            "|---|---|---|---|---|---|---|---|",
        };
        lines.AddRange(run.Steps.Select(s => string.Create(CultureInfo.InvariantCulture,
            $"| {s.Index} | {s.Kind} | {s.What} | {s.From:0.000} → {s.To:0.000} | {s.Before:0.000} | {s.After:0.000} | {(s.Accepted ? "採る" : "戻す")} | {(s.HeldOut is { } r ? $"{r.MeanDiff:+0.000;-0.000} [{r.CiLow:0.000}〜{r.CiHigh:0.000}]{(s.Holds ? " 持ちこたえた" : "")}" : "")} |")));
        lines.AddRange(["", "## 変わった値", ""]);
        lines.AddRange(run.Growth.Select(g => $"- {g}"));
        lines.Add("");
        return string.Join('\n', lines);
    }
}

/// <summary>ミット打ちの動画: 練習生とトレーナーを横から撮り、呼んだ型・ミットに入った 1 発のエネルギー・返しをかわした数・育ちの表を出す（描画だけ）。</summary>
internal sealed class MittVideo(int width, int height, int fps)
{
    internal sealed record Clip(string Heading, string Title, BotStyle Style, BodyBuild? Body, IReadOnlyList<BagRound> Schedule, int Seed, IReadOnlyList<string> Growth);

    private const float MeterFull = 10f;
    private static readonly Vector4 White = new(1f, 1f, 1f, 1f);
    private static readonly Vector4 Grey = new(0.78f, 0.8f, 0.86f, 1f);
    private static readonly Vector4 Gold = new(1f, 0.85f, 0.3f, 1f);
    private static readonly Vector4 Green = new(0.45f, 0.95f, 0.55f, 1f);
    private static readonly Vector4 Red = new(1f, 0.4f, 0.35f, 1f);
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
            var result = MittSession.Run(clip.Style, clip.Body, clip.Schedule, clip.Seed, afterStep: (game, control, trainer, meter, t) =>
            {
                if (t < nextFrame)
                {
                    return;
                }

                nextFrame = t + (1f / fps);
                var returns = meter.Returns(trainer);
                var text = new List<ScreenTextDraw>
                {
                    new(clip.Title, new Vector2(32f, 34f), 32f, White, TextAnchor.Left),
                    new(string.Create(CultureInfo.InvariantCulture, $"{clip.Heading}  ・  呼び: {TrainingVideo.ComboLabel(control.Round.Combo)}  ・  残り {MathF.Max(0f, control.TotalSeconds - t):0} 秒"), new Vector2(32f, 74f), 24f, Grey, TextAnchor.Left),
                };
                var shapes = new List<UiShapeDraw> { new(new Vector2(316f, 58f), new Vector2(600f, 100f), Panel, new Vector4(10f)) };
                var meterAt = new Vector2(32f, height - 185f);
                const float barWidth = 420f;
                shapes.Add(new UiShapeDraw(meterAt + new Vector2(barWidth * 0.5f, 72f), new Vector2(barWidth + 24f, 180f), Panel, new Vector4(10f)));
                shapes.Add(new UiShapeDraw(meterAt + new Vector2(barWidth * 0.5f, 62f), new Vector2(barWidth - 20f, 22f), MeterBack, new Vector4(6f)));
                if (meter.Last is { } hit)
                {
                    var fade = Math.Clamp(1f - ((t - hit.Time) / 1.5f), 0.35f, 1f);
                    var fill = Math.Clamp(hit.Energy / MeterFull, 0.02f, 1f) * (barWidth - 20f);
                    shapes.Add(new UiShapeDraw(meterAt + new Vector2(10f + (fill * 0.5f), 62f), new Vector2(fill, 22f), Vector4.Lerp(new Vector4(0.3f, 0.8f, 1f, 1f), new Vector4(1f, 0.35f, 0.2f, 1f), Math.Clamp(hit.Energy / MeterFull, 0f, 1f)) with { W = fade }, new Vector4(6f)));
                    text.Add(new(string.Create(CultureInfo.InvariantCulture, $"{TrainingVideo.TechniqueLabel(hit.Technique)}  {hit.Energy:0.0} J"), meterAt + new Vector2(0f, 22f), 34f, White with { W = fade }, TextAnchor.Left));
                    text.Add(new(string.Create(CultureInfo.InvariantCulture, $"拳 {hit.Speed:0.0} m/s"), meterAt + new Vector2(0f, 96f), 22f, Grey, TextAnchor.Left));
                }
                else
                {
                    text.Add(new("MITT  —", meterAt + new Vector2(0f, 22f), 34f, Grey, TextAnchor.Left));
                }

                text.Add(new(string.Create(CultureInfo.InvariantCulture, $"ミットに入った {meter.Hits.Count} 発 ・ 返しをかわした {returns.Count(r => r.Evaded)} / {returns.Count}"), meterAt + new Vector2(0f, 126f), 22f, Gold, TextAnchor.Left));
                if (trainer.Returning)
                {
                    text.Add(new("返し！", new Vector2(width * 0.5f, 140f), 40f, Red, TextAnchor.Center));
                }

                if (clip.Growth.Count > 0)
                {
                    const float panelWidth = 560f;
                    var rows = clip.Growth.Count + 1;
                    var origin = new Vector2(width - panelWidth - 24f, 24f);
                    shapes.Add(new UiShapeDraw(origin + new Vector2(panelWidth * 0.5f, (rows * 28f * 0.5f) + 12f), new Vector2(panelWidth, (rows * 28f) + 24f), Panel, new Vector4(10f)));
                    text.Add(new("育ち（前 → 後）", origin + new Vector2(16f, 26f), 24f, Green, TextAnchor.Left));
                    for (var i = 0; i < clip.Growth.Count; i++)
                    {
                        text.Add(new(clip.Growth[i], origin + new Vector2(16f, 26f + ((i + 1) * 28f)), 21f, White, TextAnchor.Left));
                    }
                }

                text.Add(new(string.Create(CultureInfo.InvariantCulture, $"{t:0.0} s"), new Vector2(width - 32f, height - 28f), 20f, Grey, TextAnchor.Right));
                BoxingRenderer.Fill(game, showTargetGhosts: false, instances, lines);
                var a = game.Cpu.ChestPosition;
                var b = game.Player.ChestPosition;
                var mid = Vector3.Lerp(a, b, 0.5f);
                var axis = (b - a) with { Y = 0f };
                var side = axis.LengthSquared() > 1e-6f ? Vector3.Normalize(Vector3.Cross(axis, Vector3.UnitY)) : Vector3.UnitX;
                var eye = mid + (side * 3.2f) + new Vector3(0f, 0.35f, 0f); // 二人を結ぶ線の真横から
                var (vp, displayEye) = DisplaySpace.Standard.Camera(eye, mid, Vector3.UnitY, 42f * MathF.PI / 180f, (float)width / height, 0.02f, 40f);
                var rgba = renderer.RenderPrimitiveScene(ArenaLook.Background, vp, instances, lines, text, particles: game.BuildParticles(), lighting: game.BuildLighting(),
                    shadow: game.BuildShadow(), cameraPosition: displayEye, shapes: [.. shapes], postProcess: game.BuildPostProcess(), voxels: game.BuildVoxelVolumes());
                ffmpeg.StandardInput.BaseStream.Write(rgba);
            });
            log.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{clip.Title}: ミット {result.Hits.Count} 発・返しをかわした {result.Returns.Count(r => r.Evaded)} / {result.Returns.Count} ({watch.Elapsed.TotalSeconds:0}s)"));
        }

        ffmpeg.StandardInput.Close();
        ffmpeg.WaitForExit();
        if (ffmpeg.ExitCode != 0)
        {
            throw new IOException($"ffmpeg failed with exit code {ffmpeg.ExitCode}.");
        }
    }
}
