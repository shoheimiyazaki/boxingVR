using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Bots;
using MiniRing.Training;

namespace MiniRing.Arena;

/// <summary>
/// ミット打ちの練習（<c>trainlab --drill mitts</c>、docs/plans/BOXER_TRAINING_PLAN.md T2）: 拳の値はミットに入るエネルギーへ、守りの値はトレーナーの返しをかわす割合へ、
/// 個性（<see cref="TrainingStyle.DefenseShare"/>）の割合で交互に一歩ずつ。採る門・使わなかった種での比べ直しは袋と同じ。
/// </summary>
internal static class MittLab
{
    /// <summary>守りの一歩を測る区切り: ワンツーを打たせながら返しを出す（周期 2.4 s なら 8 本）。</summary>
    internal const string DefenseCombo = "1-2";

    /// <summary>採った 1 歩（拳か守り）と、使わなかった種での比べ。</summary>
    internal sealed record Step(int Index, string Kind, string What, float From, float To, double Before, double After, bool Accepted, PairedResult? HeldOut)
    {
        public bool Holds => HeldOut is { } r && r.MeanDiff > 0d && r.CiLow > 0d;
    }

    internal sealed record Run(BotStyle Initial, BotStyle Final, IReadOnlyList<Step> Steps, PairedResult Evade, PairedResult Energy,
        IReadOnlyList<string> Growth, float Seconds, int Evals, int HeldOutCount);

    /// <summary>ミットの点: 技があればその単発の型の、技が null（打つ間合い）なら鍛える技を続けて打った技ごとの、打った 1 本あたりのミットのエネルギーの平均（袋と同じ: <see cref="TrainLab.Score"/>）。</summary>
    internal static double[] EnergyScore(BotStyle style, BodyBuild? body, Technique? technique, float seconds, IReadOnlyList<int> seeds)
    {
        IReadOnlyList<Technique> techniques = technique is { } t ? [t] : TrainLab.DrillTechniques(style);
        var schedule = techniques.Select(x => new BagRound(BagRound.ComboOf(x), TrainLab.SegmentSeconds(seconds, techniques.Count))).ToList();
        var values = new double[seeds.Count];
        Parallel.For(0, seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = TrainLab.Parallelism }, i =>
        {
            var set = MittSession.Run(style, body, schedule, seeds[i]);
            values[i] = techniques.Average(x => set.EnergyPerThrow(x));
        });
        return values;
    }

    private static string DefenseWhat(Defense? defense, string value)
        => defense is { } d ? $"{DefenseTraining.DefenseLabel(d)} {DefenseTraining.Label(value)}" : StyleTraining.Label(value);

    internal static double[] EvadeScore(BotStyle style, BodyBuild? body, float seconds, IReadOnlyList<int> seeds)
    {
        var values = new double[seeds.Count];
        Parallel.For(0, seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = TrainLab.Parallelism }, i =>
            values[i] = MittSession.Run(style, body, [new BagRound(DefenseCombo, seconds)], seeds[i]).EvadeRate);
        return values;
    }

    /// <summary>ふつうのセット（7 区切り）の、打った全部あたりのミットのエネルギー [J]。</summary>
    internal static double[] SetEnergy(BotStyle style, BodyBuild? body, float seconds, IReadOnlyList<int> seeds)
    {
        var values = new double[seeds.Count];
        Parallel.For(0, seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = TrainLab.Parallelism }, i =>
            values[i] = MittSession.Run(style, body, BagRound.Standard(seconds / 2f), seeds[i]).EnergyPerThrow());
        return values;
    }

    internal static Run Train(BotStyle style, BodyBuild? body, int steps, int evals, int heldOut, float seconds, int seed, TextWriter log, bool record = true)
    {
        var punches = new PunchTrainer(style, seed);
        var defenses = new DefenseTrainer(style, seed + 1);
        var personality = punches.Personality;
        var chooser = new Random(unchecked((seed * 7919) + 3));
        var defenseSeconds = seconds * 1.6f;
        // 練習の前に、返しに対して実際に出る守りを数える（使わない守りの値は動かしても点が変わらない）。
        var usage = new Dictionary<Defense, int>();
        foreach (var s in Enumerable.Range((seed * 1000) + 900, 4))
        {
            foreach (var (d, n) in MittSession.Run(style, body, [new BagRound(DefenseCombo, defenseSeconds)], s).Defenses)
            {
                usage[d] = usage.GetValueOrDefault(d) + n;
            }
        }

        defenses.Usage = usage;
        log.WriteLine($"[mitts] 返しに出た守り: {string.Join(" ", usage.OrderByDescending(p => p.Value).Select(p => $"{p.Key}:{p.Value}"))}");
        var held = Enumerable.Range((seed * 1000) + 700, heldOut).ToList();
        var list = new List<Step>();
        for (var i = 1; i <= steps; i++)
        {
            var stepSeeds = Enumerable.Range((seed * 100_000) + 50_000 + (i * evals), evals).ToList();
            if (chooser.NextSingle() < personality.DefenseShare)
            {
                var p = defenses.Propose();
                var before = defenses.Current;
                var candidate = defenses.Candidate(p);
                var a = EvadeScore(before, body, defenseSeconds, stepSeeds);
                var b = EvadeScore(candidate, body, defenseSeconds, stepSeeds);
                var trial = defenses.Decide(i, p, a, b);
                PairedResult? check = null;
                if (trial.Accepted)
                {
                    punches.Rebase(defenses.Current);
                    check = PairedEvaluation.Confirm(s => EvadeScore(candidate, body, defenseSeconds, s), s => EvadeScore(before, body, defenseSeconds, s), held);
                }

                list.Add(new Step(i, "守り", DefenseWhat(p.Defense, p.Value), p.From, p.To, trial.Before, trial.After, trial.Accepted, check));
            }
            else
            {
                var p = punches.Propose();
                var before = punches.Current;
                var candidate = punches.Candidate(p);
                var a = EnergyScore(before, body, p.Technique, seconds, stepSeeds);
                var b = EnergyScore(candidate, body, p.Technique, seconds, stepSeeds);
                var trial = punches.Decide(i, p, a, b);
                PairedResult? check = null;
                if (trial.Accepted)
                {
                    defenses.Rebase(punches.Current);
                    check = PairedEvaluation.Confirm(s => EnergyScore(candidate, body, p.Technique, seconds, s), s => EnergyScore(before, body, p.Technique, seconds, s), held);
                }

                list.Add(new Step(i, "拳", TrainLab.ValueLabel(p.Technique, p.Value), p.From, p.To, trial.Before, trial.After, trial.Accepted, check));
            }

            var s = list[^1];
            log.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"[mitts] {i}/{steps} {s.Kind} {s.What} {s.From:0.000} → {s.To:0.000}: {s.Before:0.000} → {s.After:0.000} {(s.Accepted ? "採る" : "戻す")}{(s.HeldOut is { } r ? $"（使わなかった種: {r.MeanDiff:+0.000;-0.000} [{r.CiLow:0.000}〜{r.CiHigh:0.000}]）" : "")}"));
        }

        var final = (punches.Current with { Defenses = defenses.Current.Defenses, DefenseRate = defenses.Current.DefenseRate }).Validated();
        var evade = PairedEvaluation.Confirm(s => EvadeScore(final, body, defenseSeconds, s), s => EvadeScore(punches.Initial, body, defenseSeconds, s), held);
        var energy = PairedEvaluation.Confirm(s => SetEnergy(final, body, seconds, s), s => SetEnergy(punches.Initial, body, seconds, s), held);
        log.WriteLine($"[mitts] 使わなかった種で、かわした割合: {evade}");
        log.WriteLine($"[mitts] 使わなかった種で、ミットのエネルギー（1 セット）: {energy}");
        if (record)
        {
            ConfirmLog.Append("trainlab-mitts", $"ミット打ちの練習で返しをかわす割合は上がったか（{style.Name}）", "練習の後", "練習の前", held, evade, new Dictionary<string, string> { ["steps"] = steps.ToString(CultureInfo.InvariantCulture) });
            ConfirmLog.Append("trainlab-mitts", $"ミット打ちの練習でミットに入るエネルギーは上がったか（{style.Name}）", "練習の後", "練習の前", held, energy, new Dictionary<string, string> { ["steps"] = steps.ToString(CultureInfo.InvariantCulture) });
        }

        var growth = new List<string>();
        growth.AddRange(punches.Changes().Select(c => string.Create(CultureInfo.InvariantCulture, $"{TrainLab.ValueLabel(c.Technique, c.Value)} {c.Before:0.00} → {c.After:0.00}")));
        growth.AddRange(defenses.Changes().Select(c => string.Create(CultureInfo.InvariantCulture, $"{DefenseWhat(c.Defense, c.Value)} {c.Before:0.00} → {c.After:0.00}")));
        return new Run(punches.Initial, final, list, evade, energy, growth, seconds, evals, heldOut);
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
