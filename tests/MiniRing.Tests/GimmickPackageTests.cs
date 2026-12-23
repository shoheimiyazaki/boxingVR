using MiniRing.Gimmicks;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>会場のギミックのパッケージ（docs/plans/STAGE_GIMMICK_DESIGN.md 段 G0）: 部品を置いて差し替えた会場が、値を直に書いた会場と同じ物になる。誤りは読む時に分かる。</summary>
[TestClass]
public sealed class GimmickPackageTests
{
    private const string Head = """ "Id": "test-site", "Name": "試験の現場", "Ring": false, "Starts": [[-1, 0, 0], [1, 0, 0]], "Pieces": [] """;

    private static Venue Read(string rest) => Venue.FromJson($$"""{ {{Head}}, {{rest}} }""");

    [TestMethod]
    public void PlacedPackages_AreTheVenueWrittenByHand()
    {
        var placed = Read("""
            "Gimmicks": [
              { "Name": "press", "Use": "hydraulic-press", "At": [0, 2.8, 0] },
              { "Name": "tile", "Use": "brick-floor-tile", "At": [4.5, -0.075, 0.55] },
              { "Name": "slab", "Use": "ceiling-slab", "At": [-1, 3.48, 0], "Yaw": 30, "Cue": "collapse", "With": { "Release": { "Lean": [0, 8] } } },
              { "Name": "ball", "Use": "wrecking-ball", "At": [2.2, 6.2, 0.6],
                "With": { "Swing": { "Amplitude": 55, "Slew": { "Axis": [0, 7], "Range": [-19, 13], "Speed": 5, "Dwell": [2, 6] } } } }
            ],
            "Cues": { "collapse": { "FirstAt": 7, "Interval": 7.5, "Jitter": 2.5, "Warn": [1, 2.3] } }
            """);
        var written = Read("""
            "Presses": [ { "Name": "press", "Center": [0, 2.8, 0], "Half": [0.8, 0.4, 1.5], "Stroke": 2.36, "Period": 6.4, "Phase": 0, "Warn": 1.5,
                           "DownSpeed": 1.6, "UpSpeed": 1.2, "Dwell": 0.6, "Pressure": 25e6, "PistonArea": 0.5, "Color": [0.9, 0.75, 0.1] } ],
            "Walls": [ { "Name": "tile", "Center": [4.5, -0.075, 0.55], "Half": [0.5, 0.075, 0.55], "Material": "brick", "Cell": 0.075, "Bond": "mortar" } ],
            "Swings": [ { "Name": "ball", "Pivot": [2.2, 6.2, 0.6], "Length": 5, "Radius": 0.35, "Amplitude": 55, "Direction": [0, 1], "Start": -10, "Cell": 0.035,
                          "Slew": { "Center": [2.2, 7.6], "Range": [-19, 13], "Speed": 5, "Dwell": [2, 6] } } ],
            "Collapse": { "FirstAt": 7, "Interval": 7.5, "Jitter": 2.5, "Warn": [1, 2.3],
                          "Loads": [ { "Name": "slab", "Center": [-1, 3.48, 0], "Half": [0.55, 0.075, 0.55], "YawDegrees": 30, "Sag": 0.12, "Lean": [0, 8] } ] }
            """);
        // 手で書いた会場は、どのパッケージを置いたかの印（Use・Hash）だけを持たない（筋書きの名前は、読み替えが付ける名前に合わせてある）。
        Assert.AreEqual(written, placed with { Gimmicks = [.. placed.Gimmicks!.Select(g => g with { Use = null, Hash = null })] });
    }

    [TestMethod]
    public void Override_ChangesOnlyTheWrittenField()
    {
        var press = Read("""
            "Gimmicks": [
              { "Name": "a", "Use": "hydraulic-press", "At": [0, 2.8, 0] },
              { "Name": "b", "Use": "hydraulic-press", "At": [0, 2.8, 0], "With": { "Timing": { "Period": 9 } } }
            ]
            """).Presses!;
        Assert.AreEqual(9f, press[1].Period);
        Assert.AreEqual(press[0] with { Name = "b", Period = 9f }, press[1]);
    }

    [TestMethod]
    public void Yaw_TurnsTheDirectionTheSameWayAsTheBox()
    {
        var ball = Read("""
            "Gimmicks": [ { "Name": "ball", "Use": "wrecking-ball", "At": [0, 6, 0], "Yaw": 90 } ]
            """).Swings![0];
        Assert.AreEqual(1f, ball.Direction[0], 1e-5f, "Z の向きの振りは、Y 軸まわりに 90 度回すと X の向きになる");
        Assert.AreEqual(0f, ball.Direction[1], 1e-5f);
    }

    [TestMethod]
    [DataRow(""" { "Name": "a", "Use": "no-such-thing", "At": [0, 3, 0] } """, "no-such-thing", DisplayName = "知らないパッケージ")]
    [DataRow(""" { "Name": "a", "Use": "hydraulic-press", "At": [0, 3, 0], "Damage": 5 } """, "Damage", DisplayName = "置き場所の知らない欄")]
    [DataRow(""" { "Name": "a", "Use": "hydraulic-press", "At": [0, 3, 0], "With": { "Damage": 5 } } """, "Damage", DisplayName = "差し替えの知らない欄")]
    [DataRow(""" { "Name": "a", "Use": "hydraulic-press", "At": [0, 3, 0], "With": { "Press": { "Force": 5 } } } """, "Force", DisplayName = "差し替えの中の知らない欄")]
    [DataRow(""" { "Name": "a", "Use": "hydraulic-press", "At": [0, 3, 0], "With": { "Kind": "swing" } } """, "Kind", DisplayName = "種類の差し替え")]
    [DataRow(""" { "Name": "a", "Use": "hydraulic-press", "At": [0, 3, 0], "With": { "Press": { "DownSpeed": -1 } } } """, "a", DisplayName = "範囲の外の差し替え")]
    [DataRow(""" { "Name": "a", "Use": "ceiling-slab", "At": [0, 3, 0] } """, "Cue", DisplayName = "合図の要る物に筋書きが無い")]
    [DataRow(""" { "Name": "a", "Use": "hydraulic-press", "At": [0, 3, 0], "Cue": "x" } """, "Cue", DisplayName = "自分で動く物に筋書き")]
    [DataRow(""" { "Name": "a", "Use": "ceiling-slab", "At": [0, 3, 0], "Cue": "x" } """, "x", DisplayName = "筋書きの名前が無い")]
    [DataRow(""" { "Name": "a", "Use": "hydraulic-press", "At": [0, 3, 0] }, { "Name": "a", "Use": "brick-wall", "At": [3, 1.2, 0] } """, "2 つ", DisplayName = "名前の重なり")]
    public void WrongPlacements_AreRefused(string placements, string says)
    {
        var error = Assert.ThrowsExactly<ArgumentException>(() => Read($"\"Gimmicks\": [ {placements} ]"));
        StringAssert.Contains(error.Message, says);
    }

    [TestMethod]
    public void WrongPackages_AreRefused()
    {
        static string Package(string rest) => $$"""{ "Format": 1, "Id": "x", "Name": "x", "Kind": "slab", "Body": { "Shape": "box", "Half": [1, 1, 0.1], "Material": "brick", "Cell": 0.05 }, {{rest}} }""";
        Assert.AreEqual("x", GimmickPackage.Parse(Package(""" "Footing": { "Bond": "rigid" } """), null).Id);
        foreach (var broken in new[] { """ "Footing": { "Bond": "rigid" }, "Damage": 3 """, """ "Footing": { } """, """ "Footing": { "Bond": "rigid" }, "Swing": { } """ })
        {
            Assert.ThrowsExactly<ArgumentException>(() => GimmickPackage.Parse(Package(broken), null), broken);
        }

        Assert.ThrowsExactly<ArgumentException>(() => GimmickPackage.Parse(Package(""" "Footing": { "Bond": "rigid" } """), """{ "Colour": [1, 0, 0] }"""), "見た目の知らない欄");
    }

    [TestMethod]
    public void Hash_CoversTheMatchValues_NotTheLook()
    {
        const string Manifest = """{ "Format": 1, "Id": "x", "Name": "x", "Kind": "slab", "Body": { "Shape": "box", "Half": [1, 1, 0.1], "Material": "brick", "Cell": 0.05 }, "Footing": { "Bond": "rigid" } }""";
        var plain = GimmickPackage.Parse(Manifest, null);
        Assert.AreEqual(plain.Hash, GimmickPackage.Parse(Manifest, """{ "Boxes": [ { "On": "body", "Fill": [1, 1, 1], "Color": [1, 0, 0] } ] }""").Hash);
        Assert.AreNotEqual(plain.Hash, GimmickPackage.Parse(Manifest.Replace("rigid", "mortar", StringComparison.Ordinal), null).Hash);
    }

    /// <summary>軸（CLAUDE.md §1.3・§1.8）: ギミックの違いはファイルの値だけで、コードはパッケージの名前を知らない。</summary>
    [TestMethod]
    public void Code_NeverNamesAPackage()
    {
        var root = RepositoryRoot();
        var ids = GimmickCatalog.Ids;
        Assert.IsTrue(ids.Count > 0);
        var named = Directory.EnumerateFiles(Path.Combine(root, "games"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(f => { var text = File.ReadAllText(f); return ids.Where(id => text.Contains($"\"{id}\"", StringComparison.Ordinal)).Select(id => $"{Path.GetFileName(f)}: {id}"); })
            .ToArray();
        Assert.AreEqual(0, named.Length, string.Join("\n", named));
    }

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (Directory.Exists(Path.Combine(folder.FullName, "games", "MiniRing", "Gimmicks")))
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException("リポジトリの根が見つかりません。");
    }
}
