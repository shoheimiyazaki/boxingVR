using Aigis.Physics.Voxels;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.FighterKit;
using MiniRing.Replay;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// キットの見本のパッケージ（games/MiniRing.FighterKit/release/samples）で、オリジナルの武器と新しい技が試合・記録・zip まで通ること。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class CustomFighterBoutTests
{
    private const float Dt = 1f / 60f;

    private static string Samples => Path.Combine(AppContext.BaseDirectory, "samples");

    private static FighterCharacter Sample(string id) => CharacterRoster.LoadFile(Path.Combine(Samples, id));

    [TestMethod]
    public void TheAxemanFightsWithTheAxeAndTheRecordingReplays()
    {
        var axeman = Sample("sample-axe");
        var axe = WeaponDesign.Find(axeman.Weapon!.Value)!;
        using var game = new BoxingGame(seed: 3, corners: CharacterBout.For(axeman, CharacterRoster.Get("marcus"), 3));
        using var buffer = new MemoryStream();
        using (var recorder = new ReplayRecorder(buffer, game, "test"))
        {
            for (var i = 0; i < 60 * 20 && !game.MatchOver; i++)
            {
                recorder.Step(game, default, Dt);
            }
        }

        Assert.AreEqual(axe.Kind, game.WeaponOf(game.Player)!.Kind);
        var replay = ReplayFile.Read(new MemoryStream(buffer.ToArray()));
        Assert.AreEqual(axe.Source, replay.Header.MatchSettings!.CustomWeapons!.Single(), "the recording holds the weapon itself, so it replays without the package");
        Assert.IsTrue(ReplayPlayer.Verify(replay).Reproduced);
    }

    [TestMethod]
    public void TheAxemanChoosesTheNewFormAmongTheOthers()
    {
        // 試合の 1 本では出る回数が少なく偶然に左右されるので、試合のボットに技の抽選だけを何度も引かせる。
        using var game = new BoxingGame(seed: 1, corners: CharacterBout.For(Sample("sample-axe"), CharacterRoster.Get("jin"), 1));
        game.Step(default, Dt);
        var bot = (SwordsmanBot)((DisarmedFallback)game.PlayerControl!).Armed;
        var picks = Enumerable.Range(0, 3000).Select(_ => bot.PlanAt(3f).Name).CountBy(n => n).ToDictionary();
        var counts = string.Join(", ", picks.OrderByDescending(p => p.Value).Select(p => $"{p.Key} {p.Value}"));
        Console.WriteLine(counts);
        var kesa = picks.GetValueOrDefault("flow-kesa");
        Assert.IsTrue(kesa > 0 && picks.GetValueOrDefault("wood-splitter") > 1.5f * kesa, $"the sample weighs the new form above a plain one ({counts})");
    }

    [TestMethod]
    public void TheContactKernelGivesTheReferenceMatchForAPartlyHonedWeapon()
    {
        var corners = CharacterBout.For(Sample("sample-axe"), CharacterRoster.Get("jin"), 1);
        ulong Run(bool reference)
        {
            var before = VoxelContact.ReferencePath;
            VoxelContact.ReferencePath = reference;
            try
            {
                using var game = new BoxingGame(seed: 1, corners: corners);
                int Cells() => game.AllFighters.Sum(f => f.Voxels!.Layers.Sum(l => l.Body.Grid.FilledCount));
                var cellsAtStart = Cells();
                for (var i = 0; i < 60 * 8 && !game.MatchOver; i++)
                {
                    game.Step(default, Dt);
                }

                Assert.IsTrue(Cells() < cellsAtStart, "the weapons must cut, or the comparison says nothing");
                return game.StateChecksum();
            }
            finally
            {
                VoxelContact.ReferencePath = before;
            }
        }

        Assert.AreEqual(Run(reference: true), Run(reference: false));
    }

    [TestMethod]
    public void TheNewPunchIsThrownAndTheRecordingReplays()
    {
        var fighter = Sample("sample-fists");
        using var game = new BoxingGame(seed: 4, corners: CharacterBout.For(fighter, CharacterRoster.Get("akira"), 4));
        using var buffer = new MemoryStream();
        using (var recorder = new ReplayRecorder(buffer, game, "test"))
        {
            for (var i = 0; i < 60 * 25 && !game.MatchOver; i++)
            {
                recorder.Step(game, default, Dt);
            }
        }

        var bot = MiniRing.Diagnostics.BotTraceReport.BotOf(game.PlayerControl)!;
        var hook = bot.Style.Punches.Find("gazelle-hook");
        Assert.IsTrue(bot.Stats.Techniques.TryGetValue(hook, out var count) && count.Thrown > 0, "the new punch is thrown");
        Assert.IsTrue(ReplayPlayer.Verify(ReplayFile.Read(new MemoryStream(buffer.ToArray()))).Reproduced);
    }

    [TestMethod]
    public void AFighterWithItsWeaponAndMovesTravelsAsAZip()
    {
        var root = Path.Combine(Path.GetTempPath(), "vgv_custom_" + Guid.NewGuid().ToString("N"));
        var (mine, theirs) = (Path.Combine(root, "mine"), Path.Combine(root, "theirs"));
        Directory.CreateDirectory(mine);
        Directory.CreateDirectory(theirs);
        try
        {
            foreach (var sample in new[] { "sample-axe", "sample-fists" })
            {
                var id = "my-" + sample;
                var made = FighterKitTests.Kit(mine, "new", id, "--from", sample);
                Assert.AreEqual(ExitCodes.Ok, made.Code, made.Json.ToJsonString());
                var zip = Path.Combine(root, id + ".zip");
                Assert.AreEqual(ExitCodes.Ok, FighterKitTests.Kit(mine, "pack", id, "--out", zip).Code);
                var imported = FighterKitTests.Kit(theirs, "import", zip);
                Assert.AreEqual(ExitCodes.Ok, imported.Code, imported.Json.ToJsonString());
                var (sent, got) = (CharacterRoster.LoadFile(Path.Combine(mine, id)), CharacterRoster.LoadFile(Path.Combine(theirs, id)));
                Assert.AreEqual(sent.PackageHash, got.PackageHash);
                Assert.AreEqual(sent.Weapon, got.Weapon);
                Assert.AreEqual(sent.Style.ToJson(), got.Style.ToJson());
            }

            File.Delete(Path.Combine(theirs, "my-sample-axe", "weapon", "weapon.json"));
            var error = Assert.ThrowsExactly<InvalidDataException>(() => CharacterRoster.LoadFile(Path.Combine(theirs, "my-sample-axe")));
            StringAssert.Contains(error.Message, "weapon/weapon.json");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
