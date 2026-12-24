using MiniRing.Bots;
using MiniRing.Motion;

namespace MiniRing.Tests;

[TestClass]
[TestCategory("slow")]
public sealed class MoveFileTests
{
    [TestMethod]
    public void FlowMovesAreRejectedForOtherWeapons()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var package = Path.Combine(root, "rookie");
        Directory.CreateDirectory(package);
        try
        {
            var manifest = System.Text.Json.Nodes.JsonNode.Parse(CharacterRosterTests.RawRosterFileJson("marcus"))!.AsObject();
            manifest["id"] = "rookie";
            File.WriteAllText(Path.Combine(package, "fighter.json"), manifest.ToJsonString());
            MoveExport.Write(Path.Combine(package, "moves"));
            var error = Assert.ThrowsExactly<InvalidDataException>(() => MiniRing.Characters.CharacterRoster.LoadFile(package));
            StringAssert.Contains(error.Message, "kind: flow");
        }
        finally { Directory.Delete(root, true); }
    }

    [TestMethod]
    public void PunchIdentityMustMatchTechniqueDefaults()
    {
        var original = PunchBook.Default.MoveOf(Technique.Jab);
        var file = new MoveFile { Id = "jab", Kind = "punch", Punch = original };
        foreach (var (bad, field) in new[] { (original with { Lead = !original.Lead }, "lead"), (original with { ToBody = !original.ToBody }, "toBody"), (original with { Extend = .5f }, "extend") })
        {
            var error = Assert.ThrowsExactly<InvalidDataException>(() => (file with { Punch = bad }).Validate());
            StringAssert.Contains(error.Message, field);
        }
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try { MoveExport.Write(dir); foreach (var path in Directory.GetFiles(dir)) { _ = MoveFile.Load(path); } }
        finally { Directory.Delete(dir, true); }
    }

    [TestMethod]
    public void KatanaPackageDefaultsPreserveBoutAndEditedFlowMovesBladeTip()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var package = Path.Combine(root, "rookie");
        var moves = Path.Combine(package, "moves");
        Directory.CreateDirectory(package);
        try
        {
            var manifest = System.Text.Json.Nodes.JsonNode.Parse(CharacterRosterTests.RawRosterFileJson("jin"))!.AsObject();
            manifest["id"] = "rookie";
            File.WriteAllText(Path.Combine(package, "fighter.json"), manifest.ToJsonString());
            var original = MiniRing.Characters.CharacterRoster.LoadFile(package);
            MoveExport.Write(moves);
            var exported = MiniRing.Characters.CharacterRoster.LoadFile(package);
            var opponent = MiniRing.Characters.CharacterRoster.Get("akira");
            const int seed = 5;
            using (var a = new BoxingGame(seed: seed, corners: MiniRing.Characters.CharacterBout.For(original, opponent, seed)))
            using (var b = new BoxingGame(seed: seed, corners: MiniRing.Characters.CharacterBout.For(exported, opponent, seed)))
            {
                for (var step = 0; step < 240; step++)
                {
                    a.Step(default, 1f / 60f);
                    b.Step(default, 1f / 60f);
                    Assert.AreEqual(a.StateChecksum(), b.StateChecksum(), $"step {step}");
                }
            }
            var path = Path.Combine(moves, "flow-men.move.json");
            var move = MoveFile.Load(path);
            var cut = move.Cuts![0];
            var hand = cut.Hand.ToArray();
            hand[1] = hand[1] with { Fist = hand[1].Fist + new System.Numerics.Vector3(0.4f, 0f, 0f) };
            (move with { Cuts = [cut with { Hand = hand }] }).Save(path);
            var changed = MiniRing.Characters.CharacterRoster.LoadFile(package);
            var restored = WeaponStyle.FromJson(changed.WeaponStyle!.ToJson());
            Assert.AreEqual(hand[1].Fist, restored.FlowMoves!["flow-men"].Cuts![0].Hand[1].Fist);
            // 重みが書いていない技は既定の 1 で選ばれる（SwordsmanBot.Pool）ので、ほかの型を 0 にして flow-men だけを出させる
            // （刀の型が増えると flow-men が 25 秒出ないことがあり、編集が刃先に出るかを確かめられなかった）。
            var weights = MiniRing.Bots.FormSwordsman.Forms(MiniRing.Weapons.WeaponKind.Katana).ToDictionary(f => f.Name, f => f.Name == "flow-men" ? 1f : 0f);
            var baseCorners = MiniRing.Characters.CharacterBout.For(exported, opponent, seed);
            var changedCorners = MiniRing.Characters.CharacterBout.For(changed, opponent, seed);
            baseCorners = baseCorners with { PlayerWeaponStyle = baseCorners.PlayerWeaponStyle! with { TechniqueWeights = weights } };
            changedCorners = changedCorners with { PlayerWeaponStyle = changedCorners.PlayerWeaponStyle! with { TechniqueWeights = weights } };
            using var baseline = new BoxingGame(seed: seed, corners: baseCorners);
            using var edited = new BoxingGame(seed: seed, corners: changedCorners);
            var changedTip = false;
            for (var step = 0; step < 360; step++)
            {
                baseline.Step(default, 1f / 60f);
                edited.Step(default, 1f / 60f);
                var a = baseline.Player.BladeTipWorld(Hand.Right);
                var b = edited.Player.BladeTipWorld(Hand.Right);
                changedTip |= a.HasValue && b.HasValue && System.Numerics.Vector3.Distance(a.Value, b.Value) > 0.001f;
            }
            Assert.IsTrue(changedTip, "the simulated blade tip follows the changed flow");
            using var replayGame = new BoxingGame(seed: seed, corners: changedCorners);
            using var buffer = new MemoryStream();
            using (var recorder = new MiniRing.Replay.ReplayRecorder(buffer, replayGame, "test"))
            {
                for (var step = 0; step < 240; step++) { recorder.Step(replayGame, default, 1f / 60f); }
            }
            var replay = MiniRing.Replay.ReplayFile.Read(new MemoryStream(buffer.ToArray()));
            Assert.IsTrue(MiniRing.Replay.ReplayPlayer.Verify(replay).Reproduced);
        }
        finally { Directory.Delete(root, true); }
    }

    [TestMethod]
    public void AFlowWithANewNameIsANewFormNotAReplacement()
    {
        var move = new MoveFile { Id = "flow-unknown", Kind = "flow", Cuts = [SwordForms.KatanaFlowCuts.Men], Gaps = [] };
        var path = Path.GetTempFileName();
        try
        {
            move.Save(path);
            var moves = MiniRing.Characters.FighterPackage.ReadMoveSet([("moves/flow-unknown.move.json", File.ReadAllBytes(path))]);
            Assert.AreEqual("flow-unknown", moves.Flows.Keys.Single());
            Assert.ThrowsExactly<InvalidDataException>(() => MiniRing.Characters.FighterPackage.ReadMoveSet([("moves/other-name.move.json", File.ReadAllBytes(path))]),
                "the id and the file name must agree");
        }
        finally { File.Delete(path); }
    }
    [TestMethod]
    public void ExportedPunchesPreserveBoutAndEditedPunchReplays()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var package = Path.Combine(root, "rookie");
        var moves = Path.Combine(package, "moves");
        Directory.CreateDirectory(package);
        try
        {
            var manifest = System.Text.Json.Nodes.JsonNode.Parse(CharacterRosterTests.RawRosterFileJson("marcus"))!.AsObject();
            manifest["id"] = "rookie";
            manifest["education"] = new System.Text.Json.Nodes.JsonObject();
            File.WriteAllText(Path.Combine(package, "fighter.json"), manifest.ToJsonString());
            var original = MiniRing.Characters.CharacterRoster.LoadFile(package);
            Directory.CreateDirectory(moves);
            foreach (var (name, technique) in PunchBook.Names)
            {
                new MoveFile { Id = name, Kind = "punch", Punch = PunchBook.Default.MoveOf(technique) }.Save(Path.Combine(moves, name + ".move.json"));
            }
            var exported = MiniRing.Characters.CharacterRoster.LoadFile(package);
            var opponent = MiniRing.Characters.CharacterRoster.Get("akira");
            const int seed = 5;
            using (var a = new BoxingGame(seed: seed, corners: MiniRing.Characters.CharacterBout.For(original, opponent, seed)))
            using (var b = new BoxingGame(seed: seed, corners: MiniRing.Characters.CharacterBout.For(exported, opponent, seed)))
            {
                for (var step = 0; step < 240; step++)
                {
                    a.Step(default, 1f / 60f);
                    b.Step(default, 1f / 60f);
                    Assert.AreEqual(a.StateChecksum(), b.StateChecksum(), $"step {step}");
                }
            }
            new MoveFile { Id = "jab", Kind = "punch", Punch = PunchBook.Default.Jab with { Duration = 1f } }.Save(Path.Combine(moves, "jab.move.json"));
            var changed = MiniRing.Characters.CharacterRoster.LoadFile(package);
            Assert.AreEqual(PunchBook.Default.Jab.Duration, exported.Style.Punches.Jab.Duration);
            Assert.AreNotEqual(exported.PackageHash, changed.PackageHash);
            static float FistAdvance(PunchSpec spec)
            {
                using var simulation = new BoxingGame(seed: 12);
                var fighter = simulation.Player;
                var guard = new System.Numerics.Vector3(0.15f, 0.1f, 0.3f);
                var aim = new System.Numerics.Vector3(0.15f, 0.1f, 1.1f);
                for (var step = 0; step < 90; step++)
                {
                    var time = Math.Max(0, step - 80) / 60f;
                    var target = step < 80 ? guard : spec.Evaluate(Hand.Left, time, spec.Duration, guard, aim, fighter.ArmReach);
                    var command = new FighterCommand(System.Numerics.Vector3.Zero, fighter.Frame.Forward,
                        new HandCommand(target, false), new HandCommand(new System.Numerics.Vector3(-0.15f, 0.1f, 0.3f), false));
                    simulation.Step(new BoxingInput(command), 1f / 60f);
                }
                return fighter.Frame.WorldToLocal(fighter.GloveCenter(Hand.Left)).Z;
            }
            var quickDistance = FistAdvance(original.Style.Punches.Jab.ToSpec());
            var slowDistance = FistAdvance(changed.Style.Punches.Jab.ToSpec());
            Assert.AreNotEqual(quickDistance, slowDistance, "the simulated glove follows the edited trajectory");
            using var game = new BoxingGame(seed: seed, corners: MiniRing.Characters.CharacterBout.For(changed, opponent, seed));
            using var buffer = new MemoryStream();
            using (var recorder = new MiniRing.Replay.ReplayRecorder(buffer, game, "test"))
            {
                for (var step = 0; step < 240; step++) { recorder.Step(game, default, 1f / 60f); }
            }
            var data = MiniRing.Replay.ReplayFile.Read(new MemoryStream(buffer.ToArray()));
            Assert.AreEqual(1f, BotStyle.FromJson(data.Header.MatchSettings!.RedControlStyleJson!).Punches.Jab.Duration);
            Assert.IsTrue(MiniRing.Replay.ReplayPlayer.Verify(data).Reproduced);
        }
        finally { Directory.Delete(root, true); }
    }
    [TestMethod]
    public void PackagePunchOverridesEducationAndRejectsUnknownNames()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var package = Path.Combine(root, "rookie");
        var moves = Path.Combine(package, "moves");
        Directory.CreateDirectory(moves);
        try
        {
            var manifest = System.Text.Json.Nodes.JsonNode.Parse(CharacterRosterTests.RawRosterFileJson("marcus"))!.AsObject();
            manifest["id"] = "rookie";
            File.WriteAllText(Path.Combine(package, "fighter.json"), manifest.ToJsonString());
            var path = Path.Combine(moves, "jab.move.json");
            new MoveFile { Id = "jab", Kind = "punch", Punch = PunchBook.Default.Jab with { Duration = 1f } }.Save(path);
            var fighter = MiniRing.Characters.CharacterRoster.LoadFile(package);
            Assert.AreEqual(1f, fighter.Style.Punches.Jab.Duration);
            new MoveFile { Id = "unknown", Kind = "punch", Punch = PunchBook.Default.Jab }.Save(path);
            Assert.ThrowsExactly<InvalidDataException>(() => MiniRing.Characters.CharacterRoster.LoadFile(package));
            new MoveFile { Id = "jab", Kind = "flow", Cuts = [SwordForms.KatanaFlowCuts.Men], Gaps = [] }.Save(path);
            StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => MiniRing.Characters.CharacterRoster.LoadFile(package)).Message, "kind");
            new MoveFile { Id = "jab", Kind = "punch", Punch = PunchBook.Default.Jab }.Save(path);
            File.WriteAllText(path, File.ReadAllText(path).Replace("0.5035", "9.0"));
            StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => MiniRing.Characters.CharacterRoster.LoadFile(package)).Message, "Duration");
        }
        finally { Directory.Delete(root, true); }
    }
    [TestMethod]
    public void PunchesRoundTrip()
    {
        var path = Path.GetTempFileName();
        try
        {
            foreach (var technique in Enum.GetValues<Technique>())
            {
                var punch = PunchBook.Default.MoveOf(technique);
                new MoveFile { Id = technique.ToString().ToLowerInvariant(), Kind = "punch", Punch = punch }.Save(path);
                Assert.AreEqual(punch.ToSpec(), MoveFile.Load(path).Punch!.ToSpec());
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void RejectsUnknownAndOutOfRange()
    {
        var path = Path.GetTempFileName();
        try
        {
            new MoveFile { Id = "jab", Kind = "punch", Punch = PunchBook.Default.Jab }.Save(path);
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"kind\":", "\"unknown\": 1, \"kind\":"));
            StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => MoveFile.Load(path)).Message, "unknown");
            var move = new MoveFile { Id = "jab", Kind = "punch", Punch = PunchBook.Default.Jab with { Lateral = 5 } };
            Assert.ThrowsExactly<InvalidDataException>(move.Validate);
        }
        finally
        {
            File.Delete(path);
        }
    }
    [TestMethod]
    public void ExportedKatanaCutsRebuildOriginalFrames()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            MoveExport.Write(dir);
            Assert.AreEqual(29, Directory.GetFiles(dir, "*.move.json").Length);
            var originals = SwordForms.KatanaFlow().ToDictionary(m => m.Name);
            foreach (var path in Directory.GetFiles(dir, "flow-*.move.json"))
            {
                var move = MoveFile.Load(path);
                var actual = FlowForms.Build(move.Id, SwordForms.KatanaFlowGuard, move.Cuts!, move.Gaps!, SwordForms.KatanaSpacing, singleEdge: true);
                var expected = originals[move.Id].Frames;
                Assert.AreEqual(expected.Count, actual.Frames.Count);
                for (var i = 0; i < expected.Count; i++)
                {
                    static int[] Bits(System.Numerics.Vector3 v) => [BitConverter.SingleToInt32Bits(v.X), BitConverter.SingleToInt32Bits(v.Y), BitConverter.SingleToInt32Bits(v.Z)];
                    var a = expected[i];
                    var b = actual.Frames[i];
                    foreach (var (left, right) in new[] { (a.Right, b.Right), (a.Left, b.Left), (a.Blade, b.Blade), (a.Edge, b.Edge), (a.Head, b.Head), (a.Velocity, b.Velocity), (a.LeftFacing, b.LeftFacing) })
                    {
                        CollectionAssert.AreEqual(Bits(left), Bits(right));
                    }
                    Assert.AreEqual(BitConverter.SingleToInt32Bits(a.Twist), BitConverter.SingleToInt32Bits(b.Twist));
                }
            }
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [TestMethod]
    public void RejectsMissingNonfiniteAndInvalidFlowKeys()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => MoveFile.Parse("{}", "empty.move.json"));
        var path = Path.GetTempFileName();
        try
        {
            new MoveFile { Id = "jab", Kind = "punch", Punch = PunchBook.Default.Jab }.Save(path);
            var punch = File.ReadAllText(path);
            Assert.ThrowsExactly<InvalidDataException>(() => MoveFile.Parse(punch.Replace("0.334", "1e999"), path));
            var cut = SwordForms.KatanaFlowCuts.Men;
            var move = new MoveFile { Id = "flow-men", Kind = "flow", Cuts = [cut], Gaps = [] };
            move.Save(path);
            var json = File.ReadAllText(path);
            Assert.ThrowsExactly<InvalidDataException>(() => MoveFile.Parse(json.Replace("\"time\": 0.24", "\"time\": 0.01"), path));
            Assert.ThrowsExactly<InvalidDataException>(() => (move with { Cuts = [cut with { Hand = [] }] }).Validate());
        }
        finally
        {
            File.Delete(path);
        }
    }}
