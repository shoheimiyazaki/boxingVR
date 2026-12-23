using System.Numerics;
using Aigis.Physics.Voxels;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// ファイルから作る武器（<see cref="WeaponFile"/>・<see cref="WeaponDesign"/>、docs/FIGHTER_KIT.md「オリジナルの武器」）: 重さ・握り・打つ端・刃は書いた形と材質から出る、
/// 壊れたファイルは理由つきで断る、振り方は借りた武器の口を通る。試合を回すものは <see cref="CustomFighterBoutTests"/>。
/// </summary>
[TestClass]
public sealed class CustomWeaponTests
{
    private static WeaponPart Rod(string material, float from, float to, float radius) =>
        new() { Shape = "rod", Material = material, From = [from, 0f, 0f], To = [to, 0f, 0f], Radius = radius };

    /// <summary>木の柄に、研いだ鉄の板の頭を付けた斧。</summary>
    internal static WeaponFile Axe(string name = "試しの斧", float headThickness = 0.008f) => new()
    {
        Format = 1, Name = name, Handling = "katana", Grip = 0.32f, Handle = new WeaponHandle(0f, 0.7f), Tip = [0.83f, -0.13f],
        Parts =
        [
            Rod("wood", 0f, 0.9f, 0.0145f),
            new WeaponPart
            {
                Shape = "plate", Material = "iron", Thickness = headThickness, Bevel = 0.03f,
                Points = [[0.79f, 0.03f], [0.87f, 0.03f], [0.92f, -0.12f], [0.83f, -0.142f], [0.74f, -0.12f]],
            },
        ],
    };

    private static WeaponDesign Load(WeaponFile file) => WeaponDesign.Load(new WeaponSource(file.ToJson()));

    [TestMethod]
    public void MassAndBalanceComeFromTheShapeAndMaterial()
    {
        WeaponDesign Club(string material) => Load(new WeaponFile
        {
            Format = 1, Name = "棒" + material, Handling = "club", Grip = 0.1f, Handle = new WeaponHandle(0f, 0.3f), Parts = [Rod(material, 0f, 0.7f, 0.02f)],
        });

        var (wood, iron) = (Club("wood"), Club("iron"));
        Assert.AreEqual(BoxerAnatomy.Palette[BoxerAnatomy.Iron].Mechanics!.Density / BoxerAnatomy.Palette[BoxerAnatomy.Wood].Mechanics!.Density, iron.Mass / wood.Mass, 0.01f,
            "the same shape weighs as its material's density");
        Assert.IsTrue(Load(Axe("厚い斧", 0.024f)).Mass > Load(Axe()).Mass, "a thicker head weighs more");
        Assert.AreEqual(wood.Length, Weapon.TipOf(wood.Kind).X * 2f, 0.01f, "the tip is the far end when the file names none");
    }

    [TestMethod]
    public void TheSameFileIsTheSameWeaponWhateverItsLayout()
    {
        var json = Axe().ToJson();
        var one = WeaponDesign.Load(new WeaponSource(json));
        var two = WeaponDesign.Load(new WeaponSource(json.Replace("\n", "\r\n   ", StringComparison.Ordinal)));
        Assert.AreEqual(one.Kind, two.Kind);
        Assert.AreNotEqual(one.Kind, Load(Axe("別の斧")).Kind);
        Assert.IsFalse(Enum.IsDefined(one.Kind));
        Assert.IsTrue(WeaponDesign.IsKnown(one.Kind));
        Assert.IsFalse(WeaponDesign.IsKnown((WeaponKind)0x7ABCDEF0), "a number nobody registered is not a weapon");
    }

    [TestMethod]
    public void TheHoningCountsOnTheBladeOnly()
    {
        var axe = Load(Axe());
        Assert.IsTrue(axe.Edge is { ThinPartsOnly: true });
        var grid = axe.Build();
        var axis = axe.Edge!.Value.ThinAxis;
        Assert.IsTrue(EdgeSection.IsThin(grid, axis, axe.Tip + new Vector3(0f, 0.25f * grid.CellSize.Y, 0f)), "the honed edge is one cell thick");
        Assert.IsFalse(EdgeSection.IsThin(grid, axis, axe.Grip), "the shaft is not a blade");
        Assert.IsFalse(Weapon.EdgeOf(WeaponKind.Katana) is { ThinPartsOnly: true }, "the built-in blades keep their whole-body wedge");
    }

    [TestMethod]
    public void ItIsHeldAndSwungThroughTheHandlingItNames()
    {
        var axe = Load(Axe());
        Assert.AreEqual(WeaponKind.Katana, Weapon.HandlingOf(axe.Kind));
        Assert.IsTrue(FormSwordsman.Handles(axe.Kind));
        var (top, bottom) = Weapon.TwoHandGripsOf(axe.Kind);
        var (katanaTop, katanaBottom) = Weapon.TwoHandGripsOf(WeaponKind.Katana);
        Assert.AreEqual(katanaTop.X - katanaBottom.X, top.X - bottom.X, 1e-4f, "the forms' left hand is written for this spacing");
        Assert.IsTrue(bottom.X >= axe.Handle.Min, "the lower hand is on the shaft");
    }

    [TestMethod]
    public void TheNearestHandlingIsChosenWhenTheFileNamesNone()
    {
        var staff = Load(new WeaponFile { Format = 1, Name = "長い棒", Grip = 1.0f, Handle = new WeaponHandle(0f, 1.75f), Parts = [Rod("wood", 0f, 1.75f, 0.014f)] });
        Assert.IsTrue(Weapon.IsRod(staff.Handling), $"a 1.75 m wooden rod swings as a staff, not a {staff.Handling}");
    }

    [TestMethod]
    public void BadWeaponsAreRefusedWithTheFieldNamed()
    {
        void Refused(WeaponFile file, string says)
        {
            var error = Assert.ThrowsExactly<InvalidDataException>(() => Load(file), says);
            StringAssert.Contains(error.Message, says);
        }

        var axe = Axe();
        Refused(axe with { Handling = "excalibur" }, "handling");
        Refused(axe with { Grip = 0.01f }, "grip");
        Refused(axe with { Tip = [0.1f, 0f] }, "tip");
        Refused(axe with { Parts = [Rod("adamantium", 0f, 0.9f, 0.0145f)] }, "adamantium");
        Refused(axe with { Parts = [Rod("wood", 0f, 0.4f, 0.0145f), Rod("wood", 0.5f, 0.9f, 0.0145f)] }, "離れて");
        Refused(axe with { Tip = null, Handling = "club", Grip = 0.1f, Parts = [Rod("iron", 0f, 0.7f, 0.0145f), Rod("iron", 0.7f, 1.4f, 0.06f)], Cell = 0.007f }, "質量");
        Refused(axe with { Parts = [Rod("wood", 0f, 30f, 0.0145f)] }, "");
        Refused(axe with { Parts = null }, "parts");
        Assert.ThrowsExactly<InvalidDataException>(() => WeaponDesign.Load(new WeaponSource(axe.ToJson().Replace("\"name\"", "\"damage\": 5, \"name\"", StringComparison.Ordinal))),
            "there is no field for a strength (CLAUDE.md §1.7)");
        Assert.ThrowsExactly<InvalidDataException>(() => WeaponDesign.Load(new WeaponSource(axe.ToJson(), Convert.ToBase64String([1, 2, 3]))));
    }

    [TestMethod]
    public void AVoxWeaponIsTheShapeThatWasDrawn()
    {
        var axe = Load(Axe());
        using var vox = new MemoryStream();
        MagicaVox.Write(vox, WeaponVoxelModel.ShapeToVox("axe", axe.Build()));
        var file = Axe() with { Parts = null, Vox = "axe.vox", Edge = new WeaponEdge(0.008f, 0.03f) };
        var drawn = WeaponDesign.Load(new WeaponSource(file.ToJson(), Convert.ToBase64String(vox.ToArray())));
        Assert.AreEqual(axe.Build().FilledCount, drawn.Build().FilledCount);
        Assert.AreEqual(axe.Mass, drawn.Mass, 1e-4f);
        Assert.AreEqual(axe.Edge, drawn.Edge);

        var error = Assert.ThrowsExactly<InvalidDataException>(() => WeaponDesign.Load(new WeaponSource(file.ToJson(), Convert.ToBase64String(HugeEmptyVox()))));
        StringAssert.Contains(error.Message, "too large");
    }

    /// <summary>A small file that declares 200 models of 256³ cells (3.3 GB of grids).</summary>
    private static byte[] HugeEmptyVox()
    {
        using var body = new MemoryStream();
        using (var w = new BinaryWriter(body, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            for (var i = 0; i < 200; i++)
            {
                w.Write("SIZE"u8); w.Write(12); w.Write(0); w.Write(256); w.Write(256); w.Write(256);
                w.Write("XYZI"u8); w.Write(4); w.Write(0); w.Write(0);
            }
        }

        using var file = new MemoryStream();
        using (var w = new BinaryWriter(file, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            w.Write("VOX "u8); w.Write(200); w.Write("MAIN"u8); w.Write(0); w.Write((int)body.Length); w.Write(body.ToArray());
        }

        return file.ToArray();
    }

    [TestMethod]
    public void ANewFormJoinsTheWeaponsFormsAndAnOldNameReplacesOne()
    {
        var men = MoveExport.KatanaFlows().Single(m => m.Id == "flow-men");
        var flows = new Dictionary<string, MoveFile> { ["wood-splitter"] = men with { Id = "wood-splitter" } };
        foreach (var kind in new[] { WeaponKind.Katana, WeaponKind.Longsword, WeaponKind.IronSword, WeaponKind.WoodenClub, WeaponKind.Bat, WeaponKind.Staff, Load(Axe()).Kind })
        {
            var style = WeaponEducation.Resolve(kind, null, flows)!;
            var names = FormSwordsman.FormNames(kind, style.FlowMoves);
            CollectionAssert.AreEqual(FormSwordsman.Forms(kind).Select(f => f.Name).Append("wood-splitter").ToList(), names.ToList(), $"{kind}: the new form is added after its own");
            var form = FormSwordsman.BuildFlow(kind, flows["wood-splitter"]);
            Assert.IsTrue(form.Duration > 0f && form.Name == "wood-splitter");
            Assert.AreEqual(1f, WeaponStyle.FromJson(style.ToJson()).FlowMoves!.Count, "the replay's style carries the new form");
        }

        var weights = new System.Text.Json.Nodes.JsonObject { ["TechniqueWeights"] = new System.Text.Json.Nodes.JsonObject { ["wood-splitter"] = 3 } };
        Assert.AreEqual(3f, WeaponEducation.Resolve(WeaponKind.Katana, weights, flows)!.TechniqueWeights!["wood-splitter"], "education can weigh a new form");
        Assert.ThrowsExactly<InvalidDataException>(() => WeaponEducation.Resolve(WeaponKind.Katana, weights), "without the move file the name is unknown");
    }
}
