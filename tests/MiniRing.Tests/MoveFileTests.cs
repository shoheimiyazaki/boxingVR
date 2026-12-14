using MiniRing.Bots;
using MiniRing.Motion;

namespace MiniRing.Tests;

[TestClass]
public sealed class MoveFileTests
{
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
