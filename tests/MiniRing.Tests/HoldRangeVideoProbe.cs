using MiniRing.Arena;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>
/// 調べ物: closelab と同じ試合（<see cref="MaaiLab.RunBout"/>、1/60 秒の歩み）を動画にする。既定は jin 対 konrad 種 8402（konrad が 14.3 秒に折れた長剣を捨て、
/// jin が自分の間合いを保つ、判断の版 111）。環境変数 HOLD_RED・HOLD_BLUE・HOLD_SEED・HOLD_FROM・HOLD_TO・HOLD_VIDEO で変える。
/// 出力は media_tmp/close/。docs/plans/SWORD_LUNGE_PLAN.md §11。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class HoldRangeVideoProbe
{
    [TestMethod]
    public void VideoOfACloseLabBout()
    {
        var red = Environment.GetEnvironmentVariable("HOLD_RED") ?? "jin";
        var blue = Environment.GetEnvironmentVariable("HOLD_BLUE") ?? "konrad";
        var seed = int.Parse(Environment.GetEnvironmentVariable("HOLD_SEED") ?? "8402", System.Globalization.CultureInfo.InvariantCulture);
        var from = float.Parse(Environment.GetEnvironmentVariable("HOLD_FROM") ?? "10", System.Globalization.CultureInfo.InvariantCulture);
        var to = float.Parse(Environment.GetEnvironmentVariable("HOLD_TO") ?? "40", System.Globalization.CultureInfo.InvariantCulture);
        var shots = new[]
        {
            new SwingVideo.Shot($"{red} 対 {blue}", $"種 {seed}（closelab と同じ試合）", "間合い", afterStep =>
            {
                MaaiLab.RunBout(CharacterRoster.Get(red), CharacterRoster.Get(blue), seed, to, referee: true, onStep: (game, now) =>
                {
                    if (now >= from)
                    {
                        afterStep(game, now, false);
                    }
                });
                return $"{red}-{blue}-{seed}";
            }),
        };
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "CLAUDE.md")))
        {
            root = root.Parent;
        }

        Assert.IsNotNull(root);
        var dir = Path.Combine(root.FullName, "media_tmp", "close");
        Directory.CreateDirectory(dir);
        new SwingVideo(1280, 720, 30, 1f).Make(shots, Path.Combine(dir, Environment.GetEnvironmentVariable("HOLD_VIDEO") ?? "hold_range.mp4"), Console.Out);
    }
}
