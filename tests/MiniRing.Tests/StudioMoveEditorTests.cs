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

    private static string NewRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var package = Path.Combine(root, "rookie");
        Directory.CreateDirectory(package);
        var manifest = JsonNode.Parse(CharacterRosterTests.RawRosterFileJson("marcus"))!.AsObject();
        manifest["id"] = "rookie";
        File.WriteAllText(Path.Combine(package, "fighter.json"), manifest.ToJsonString());
        return root;
    }

    private static void Edit(string root, string json)
    {
        using var doc = JsonDocument.Parse(json);
        StudioMoveEditor.Edit(root, "rookie", "jab", doc.RootElement);
    }

    [TestMethod]
    public void UndoRestoresBytesAndDeletesFileThatDidNotExist()
    {
        var root = NewRoot();
        try
        {
            var path = Path.Combine(root, "rookie", "moves", "jab.move.json");
            Assert.IsFalse(StudioMoveEditor.Undo(root, "rookie", "jab"));
            Edit(root, "{\"lateral\":0.4}");
            var first = File.ReadAllBytes(path);
            Edit(root, "{\"lateral\":0.6}");
            Assert.IsTrue(StudioMoveEditor.Undo(root, "rookie", "jab"));
            CollectionAssert.AreEqual(first, File.ReadAllBytes(path));
            Assert.IsTrue(StudioMoveEditor.Undo(root, "rookie", "jab"));
            Assert.IsFalse(File.Exists(path));
            Assert.IsFalse(StudioMoveEditor.Undo(root, "rookie", "jab"));
        }
        finally { Directory.Delete(root, true); }
    }

    [TestMethod]
    public void HistoryKeepsOnlyTheNewestEntries()
    {
        var root = NewRoot();
        try
        {
            var path = Path.Combine(root, "rookie", "moves", "jab.move.json");
            for (var i = 0; i < StudioMoveEditor.HistoryLimit + 5; i++) { Edit(root, "{\"lateral\":" + (0.1 + 0.01 * i).ToString(System.Globalization.CultureInfo.InvariantCulture) + "}"); }
            var undone = 0;
            while (StudioMoveEditor.Undo(root, "rookie", "jab")) { undone++; }
            Assert.AreEqual(StudioMoveEditor.HistoryLimit, undone);
            Assert.IsTrue(File.Exists(path), "古い履歴は落ちるので、最初の無い状態までは戻らない");
        }
        finally { Directory.Delete(root, true); }
    }
}
