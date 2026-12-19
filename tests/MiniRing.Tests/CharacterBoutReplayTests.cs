using MiniRing.Characters;
using MiniRing.Replay;

namespace MiniRing.Tests;

/// <summary>
/// 名簿のキャラ同士のボットの試合（<see cref="CharacterBout.For"/>: 名簿のリーグ・ファイターキット）を記録でき、記録からビット単位で同じ試合を再生できる
/// （素手・組み技・武器の組。操作元のスタイルを記録に持つ: 記録の版 17）。記録しても試合は変わらない。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class CharacterBoutReplayTests
{
    [TestMethod]
    [DataRow("akira", "andre-bishop")]
    [DataRow("ren", "akira")]
    [DataRow("jin", "akira")]
    [DataRow("akira", "konrad")]
    [DataRow("hikaru", "konrad")] // ライトセーバーの焼き切り・焼灼も記録からビット単位で同じ
    public void RosterBout_RecordsAndReplaysBitIdentically(string redId, string blueId)
    {
        var red = CharacterRoster.Get(redId);
        var blue = CharacterRoster.Get(blueId);
        const int seed = 5;
        const int steps = 240; // 1/60 s で 4 秒: チェックサム 4 つ

        using var buffer = new MemoryStream();
        ulong recorded;
        using (var game = new BoxingGame(seed: seed, corners: CharacterBout.For(red, blue, seed)))
        using (var recorder = new ReplayRecorder(buffer, game, "test"))
        {
            for (var i = 0; i < steps; i++)
            {
                recorder.Step(game, default, 1f / 60f);
            }

            recorded = game.StateChecksum();
        }

        ulong plain;
        using (var game = new BoxingGame(seed: seed, corners: CharacterBout.For(red, blue, seed)))
        {
            for (var i = 0; i < steps; i++)
            {
                game.Step(default, 1f / 60f);
            }

            plain = game.StateChecksum();
        }

        Assert.AreEqual(plain, recorded, "記録しても試合は変わらない");
        var data = ReplayFile.Read(new MemoryStream(buffer.ToArray()));
        var result = ReplayPlayer.Verify(data);
        Assert.IsTrue(result.Reproduced, $"{redId} 対 {blueId}: {result.FirstDivergence} 歩目でずれた");
        Assert.AreEqual(steps / ReplayRecorder.ChecksumInterval, result.ChecksumsMatched);
        CollectionAssert.AreEqual(new[] { redId, blueId }, data.Header.Packages!.Select(p => p.Id).ToArray(), "どのパッケージで撮ったかの印");
    }
}
