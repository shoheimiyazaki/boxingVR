using System.Globalization;
using System.Text;

namespace MiniRing.FighterKit;

/// <summary>
/// <c>bout --red &lt;id|パス&gt; --blue &lt;id|パス&gt; [--seconds 30] [--seed 1] [--out result.json]</c>: 試合を描かずに回し、結果（勝ち・当たり・量・ダウン・骨折・切断・技ごとの数・
/// チェックサム）を出す。同じ種・同じパッケージ・同じ版なら同じ結果。<c>--video</c> はこのビルドでは作れない（終わりの番号 3。動画は開発用の対戦場の <c>video</c>）。
/// </summary>
internal static class BoutCommand
{
    public static int Run(KitArgs args, KitReport report)
    {
        args.Allow(0, "red", "blue", "seconds", "seed", "out", "video", "replay");
        if (args.Get("video") is not null)
        {
            throw new KitException(ExitCodes.NotAvailable, "video-unavailable",
                "動画はこのビルドでは作れません（描くには GPU と開発用の対戦場 miniring-arena video が要る）。--video を外すと試合の結果だけを出します。",
                "Video is not available in this build (rendering needs a GPU and the dev Arena 'video' command). Drop --video to get the result only.");
        }

        var root = Kit.Root(args);
        var red = Kit.Find(root, args.Get("red") ?? throw KitException.Usage("--red <id|パス> を書いてください。", "Missing --red <id|path>."));
        var blue = Kit.Find(root, args.Get("blue") ?? throw KitException.Usage("--blue <id|パス> を書いてください。", "Missing --blue <id|path>."));
        var seconds = args.Float("seconds", 30f, 1f, 900f);
        var seed = args.Int("seed", 1);
        var replayPath = args.Get("replay") is { } replayRequested ? Kit.OutputPath(replayRequested, "--replay") : null;
        BoutSummary bout;
        var stagedReplay = replayPath is not null && McpExecution.Current.Value is not null
            ? Path.Combine(Path.GetDirectoryName(replayPath)!, ".vgv-replay-" + Guid.NewGuid().ToString("N"))
            : null;
        try
        {
            using (var replay = replayPath is null ? null : new FileStream(stagedReplay ?? replayPath, FileMode.Create, FileAccess.Write, FileShare.Read))
            {
                bout = KitBout.Run(red.Character, blue.Character, seed, seconds, replay: replay);
            }
            McpExecution.Check();
            if (stagedReplay is not null)
            {
                File.Move(stagedReplay, replayPath!, overwrite: true);
            }
        }
        catch (Exception e) when (e is not (KitException or IOException or UnauthorizedAccessException or OperationCanceledException))
        {
            throw new KitException(ExitCodes.CheckFailed, "bout", $"試合の中で例外: {e.GetType().Name}: {e.Message}", $"Exception during the bout: {e.GetType().Name}: {e.Message}");
        }
        finally
        {
            if (stagedReplay is not null && File.Exists(stagedReplay))
            {
                File.Delete(stagedReplay);
            }
        }

        if (replayPath is not null)
        {
            report.Result["replay"] = replayPath;
            report.Line($"記録: {replayPath}（確かめる: vgv-fighter replay {Path.GetFileName(replayPath)}）");
        }

        report.Result["red"] = red.Describe();
        report.Result["blue"] = blue.Describe();
        report.Result["bout"] = bout.ToJson();
        report.Line(string.Create(CultureInfo.InvariantCulture,
            $"{red.Character.Id}（赤）対 {blue.Character.Id}（青）、{seconds:0.#} 秒・種 {seed}: 勝ち {bout.WinnerId}"));
        foreach (var (side, t) in new[] { ("赤", bout.Red), ("青", bout.Blue) })
        {
            report.Line(string.Create(CultureInfo.InvariantCulture,
                $"  {side} {t.Id}: 取ったラウンド {t.RoundsWon}・当てた {t.Hits}・与えた量 {t.Damage:0.#}・ダウンを取った {t.Knockdowns}・折った骨 {t.BonesBroken}・断った部位 {t.Severs}・自分の武器で自分に {t.SelfHits}・倒れていた {t.DownSeconds:0.0} 秒{(t.Dead ? "・死亡" : "")}"));
            foreach (var (name, c) in t.Techniques)
            {
                report.Line(string.Create(CultureInfo.InvariantCulture, $"      {name,-16} 出した {c.Thrown,3}  当てた {c.Landed,3}  量 {c.Damage,6:0.0}"));
            }
        }

        report.Line($"  チェックサム {bout.Checksum:x16}（同じ種・同じパッケージ・同じ版なら同じ）");
        if (args.Get("out") is { } requested)
        {
            var path = Kit.OutputPath(requested, "--out");
            File.WriteAllText(path, KitReport.ToJson(report.Result) + "\n", new UTF8Encoding(false));
            report.Result["written"] = path;
            report.Line($"書いた: {path}");
        }

        return ExitCodes.Ok;
    }
}
