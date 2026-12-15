using System.Text.Json;
using System.Text.Json.Nodes;
using MiniRing.FighterKit;
using MiniRing.Motion;

namespace MiniRing.Tests;

[TestClass]
public sealed class StudioMoveEditorTests
{
    [TestMethod]
    public void SaveValidatesBeforeReplacingAndLoadsDefaults()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var package = Path.Combine(root, "rookie");
        Directory.CreateDirectory(package);
        try
        {
            var manifest = JsonNode.Parse(CharacterRosterTests.RawRosterFileJson("marcus"))!.AsObject();
            manifest["id"] = "rookie";
            File.WriteAllText(Path.Combine(package, "fighter.json"), manifest.ToJsonString());
            using var valid = JsonDocument.Parse("{\"lateral\":0.4,\"low\":0.2,\"overshoot\":0.3}");
            StudioMoveEditor.Edit(root, "rookie", "jab", valid.RootElement);
            File.WriteAllText(Path.Combine(root, ".abandoned.tmp"), "partial");
            _ = MiniRing.Characters.CharacterRoster.LoadFile(package);
            var path = Path.Combine(package, "moves", "jab.move.json");
            Assert.AreEqual(.4f, MoveFile.Load(path).Punch!.Lateral, 1e-6f);
            var before = File.ReadAllText(path);
            using var invalid = JsonDocument.Parse("{\"lateral\":999}");
            Assert.ThrowsExactly<InvalidDataException>(() => StudioMoveEditor.Edit(root, "rookie", "jab", invalid.RootElement));
            Assert.AreEqual(before, File.ReadAllText(path));
            Assert.ThrowsExactly<InvalidDataException>(() => StudioMoveEditor.Load(root, "../rookie", "jab"));
        }
        finally { Directory.Delete(root, true); }
    }
}
