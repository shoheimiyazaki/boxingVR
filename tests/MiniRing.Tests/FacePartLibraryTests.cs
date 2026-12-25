using System.Text.Json;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>顔の部品の表（値の束の JSON）と、組み立て（格子に依らない・混ぜられる・決定的）。docs/CHARACTERS.md §2。</summary>
[TestClass]
public sealed class FacePartLibraryTests
{
    private static FaceSpec Spec(params (string Category, string Id, float Weight)[] choice)
    {
        var parts = FacePartLibrary.Categories.ToDictionary(c => c, c => (IReadOnlyDictionary<string, float>)new Dictionary<string, float> { [$"{c}.1"] = 1f });
        parts["beard"] = new Dictionary<string, float>();
        foreach (var group in choice.GroupBy(c => c.Category))
        {
            parts[group.Key] = group.ToDictionary(c => c.Id, c => c.Weight);
        }

        return new FaceSpec(parts, FaceParts.Default);
    }

    private static readonly string[] Names = ["Taro", "Ren", "Gaston", "Narong", "Yoandry"];

    private static string Embedded(string name)
    {
        using var s = typeof(FacePartLibrary).Assembly.GetManifestResourceStream($"MiniRing.Voxels.FaceParts.{name}.json")!;
        return new StreamReader(s).ReadToEnd();
    }

    [TestMethod]
    public void Library_HasAtLeastSixPartsPerCategory_AndEveryPartHasEveryValue()
    {
        var library = FacePartLibrary.Default;
        foreach (var category in FacePartLibrary.Categories)
        {
            Assert.IsGreaterThanOrEqualTo(6, library.Parts(category).Count, category);
        }

        foreach (var category in library.AllCategories)
        {
            foreach (var part in library.Parts(category))
            {
                CollectionAssert.AreEquivalent(FacePartLibrary.Schema[category].Select(s => s.Key).ToList(), part.Values.Keys.ToList(), part.Id);
            }
        }
    }

    [TestMethod]
    public void Load_StopsOnBrokenFiles()
    {
        var all = FacePartLibrary.Categories.ToDictionary(c => c, Embedded);
        _ = FacePartLibrary.Load(all); // 壊す前は読める

        void Refuses(string category, string from, string to)
        {
            var broken = all.ToDictionary(p => p.Key, p => p.Value);
            broken[category] = all[category].Replace(from, to, StringComparison.Ordinal);
            Assert.AreNotEqual(all[category], broken[category], $"{category}: '{from}' がファイルに無い");
            Assert.ThrowsExactly<InvalidDataException>(() => FacePartLibrary.Load(broken), $"{category}: {from} → {to}");
        }

        Refuses("eyes", "\"fold\": 1,", "\"folds\": 1,"); // 知らない値
        Refuses("eyes", "\"fold\": 1,", "\"fold\": 1.5,"); // 幅の外
        Refuses("hair", "\"id\": \"hair.2\"", "\"id\": \"hair.1\""); // id の重なり
        Refuses("hair", "\"id\": \"hair.2\"", "\"id\": \"beard.2\""); // 別の部位の id
        Refuses("mouth", "{", "{ broken");

        var missing = all.Where(p => p.Key != "nose").ToDictionary(p => p.Key, p => p.Value);
        Assert.ThrowsExactly<InvalidDataException>(() => FacePartLibrary.Load(missing));
    }

    [TestMethod]
    public void Spec_ValidationRejectsUnknownPartsAndBadWeights()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => Spec(("nose", "nose.9", 1f)).Validate());
        Assert.ThrowsExactly<InvalidDataException>(() => Spec(("nose", "nose.1", -1f)).Validate());
        Assert.ThrowsExactly<InvalidDataException>(() => Spec(("nose", "nose.1", float.NaN)).Validate());
        Assert.ThrowsExactly<InvalidDataException>(() => Spec(("nose", "eyes.1", 1f)).Validate());
        Assert.ThrowsExactly<InvalidDataException>(() => Spec(("cheeks", "cheeks.1", 1f)).Validate());
        var noNose = new FaceSpec(Spec().Parts.Where(p => p.Key != "nose").ToDictionary(p => p.Key, p => p.Value), FaceParts.Default);
        Assert.ThrowsExactly<InvalidDataException>(() => noNose.Validate());
        Assert.ThrowsExactly<InvalidDataException>(() => (Spec() with { Values = FaceParts.Default with { EyeSize = 9f } }).Validate());
        Assert.ThrowsExactly<InvalidDataException>(() => (Spec() with { Skin = new System.Numerics.Vector3(2f, 0, 0) }).Validate());
        _ = Spec(("nose", "nose.2", 0.3f), ("nose", "nose.3", 0.7f)).Validate();
    }

    [TestMethod]
    public void FromJson_ReadsPartsWeightsValuesAndColours_AndFillsTheRestFromTheName()
    {
        using var doc = JsonDocument.Parse("""{ "parts": { "nose": { "nose.2": 0.6, "nose.3": 0.4 }, "beard": {} }, "values": { "NoseWidth": 1.2 }, "skin": [0.5, 0.4, 0.3] }""");
        var spec = FaceSpec.FromJson(doc.RootElement, "tester");
        Assert.AreEqual(0.6f, spec.Parts["nose"]["nose.2"]);
        Assert.IsEmpty(spec.Parts["beard"]);
        Assert.AreEqual(1.2f, spec.Values.NoseWidth);
        Assert.AreEqual(0.4f, spec.Skin!.Value.Y);
        Assert.AreEqual(FaceSpec.For("tester").Parts["eyes"].Keys.Single(), spec.Parts["eyes"].Keys.Single(), "parts the file does not name come from the name");

        using var bad = JsonDocument.Parse("""{ "parts": { "nose": { "nose.7": 1 } } }""");
        Assert.ThrowsExactly<InvalidDataException>(() => FaceSpec.FromJson(bad.RootElement, "tester"));
        using var unknown = JsonDocument.Parse("""{ "partz": {} }""");
        Assert.ThrowsExactly<InvalidDataException>(() => FaceSpec.FromJson(unknown.RootElement, "tester"));
    }

    [TestMethod]
    public void SameName_SameFace_AndDifferentNamesDiffer()
    {
        var a = FaceComposer.Compose(FaceSpec.For("Taro"), 20, 28, 20);
        var b = FaceComposer.Compose(FaceSpec.For("Taro"), 20, 28, 20);
        CollectionAssert.AreEqual(a.Cells, b.Cells);
        var faces = Names.Select(n => FaceComposer.Compose(FaceSpec.For(n), 20, 28, 20).Cells).ToList();
        Assert.IsGreaterThan(3, faces.Select(f => string.Concat(f.Select(c => (char)('a' + (int)c)))).Distinct().Count());
    }

    [TestMethod]
    public void Blend_EndsAreTheParts_AndTheMiddleIsBetween()
    {
        FaceVolume Of(params (string, string, float)[] c) => FaceComposer.Compose(Spec(c), 33, 48, 42);
        static int Hair(FaceVolume v) => v.Count(FaceMaterial.Hair) + v.Count(FaceMaterial.HairDark) + v.Count(FaceMaterial.HairLight);
        var crop = Of(("hair", "hair.2", 1f));
        var afro = Of(("hair", "hair.6", 1f));
        CollectionAssert.AreEqual(crop.Cells, Of(("hair", "hair.2", 7f)).Cells, "weights are normalised, a single part at any weight is that part");
        var mid = Of(("hair", "hair.2", 0.5f), ("hair", "hair.6", 0.5f));
        Assert.IsTrue(Hair(crop) < Hair(mid) && Hair(mid) < Hair(afro), $"hair {Hair(crop)} < {Hair(mid)} < {Hair(afro)}");

        static int Opening(FaceVolume v) => v.Count(FaceMaterial.White) + v.Count(FaceMaterial.Iris) + v.Count(FaceMaterial.Pupil);
        var monolid = Opening(Of(("eyes", "eyes.1", 1f)));
        var wide = Opening(Of(("eyes", "eyes.5", 1f)));
        var halfway = Opening(Of(("eyes", "eyes.1", 0.5f), ("eyes", "eyes.5", 0.5f)));
        Assert.IsTrue(monolid < wide && halfway >= monolid && halfway <= wide, $"eye {monolid} <= {halfway} <= {wide}");
    }

    [TestMethod]
    public void Resolution_DoesNotChangeWhichPartsAreThere()
    {
        var spec = FaceSpec.For("Gaston");
        var coarse = FaceComposer.Compose(spec, 20, 28, 20);
        var fine = FaceComposer.Compose(spec, 40, 56, 40);
        // 体積は解像度の 3 乗に比例して増える（±15% 以内で一致 = 同じ形を細かく切っただけ）。
        var ratio = fine.Cells.Count(c => c != FaceMaterial.Empty) / 8.0 / coarse.Cells.Count(c => c != FaceMaterial.Empty);
        Assert.IsTrue(ratio is > 0.85 and < 1.15, $"volume ratio {ratio}");
        foreach (var m in new[] { FaceMaterial.White, FaceMaterial.Lip, FaceMaterial.Pupil })
        {
            Assert.IsGreaterThan(0, fine.Count(m), m.ToString());
            Assert.IsGreaterThan(0, coarse.Count(m), m.ToString());
        }

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => FaceComposer.Compose(spec, 0, 28, 20));
    }

    [TestMethod]
    public void EveryValue_MovesTheFace()
    {
        // どの値も形に効く（前は目の大きさ・傾きが効かなかった）。眉・ひげ・髪・眉の骨のある顔で、値の両端が違う顔になる。
        var spec = Spec(("hair", "hair.7", 1f), ("browridge", "browridge.4", 1f));
        foreach (var field in FaceParts.Fields)
        {
            var low = FaceComposer.Compose(spec with { Values = field.With(FaceParts.Default, field.Min) }, 33, 48, 42);
            var high = FaceComposer.Compose(spec with { Values = field.With(FaceParts.Default, field.Max) }, 33, 48, 42);
            CollectionAssert.AreNotEqual(low.Cells, high.Cells, field.Key);
        }
    }

    [TestMethod]
    public void Values_MoveTheFeaturesTheWayTheyAreNamed()
    {
        var spec = Spec();
        FaceVolume Of(FaceParts v) => FaceComposer.Compose(spec with { Values = v }, 33, 48, 42);
        static int Filled(FaceVolume v) => v.Cells.Count(c => c != FaceMaterial.Empty);
        static int Eye(FaceVolume v) => v.Count(FaceMaterial.White) + v.Count(FaceMaterial.Iris) + v.Count(FaceMaterial.Pupil);
        Assert.IsGreaterThan(Filled(Of(FaceParts.Default with { NoseWidth = 0.7f })), Filled(Of(FaceParts.Default with { NoseWidth = 1.5f })), "a wider nose, more cells");
        Assert.IsGreaterThan(Filled(Of(FaceParts.Default with { FaceWidth = 0.9f })), Filled(Of(FaceParts.Default with { FaceWidth = 1.15f })), "wider face, more cells");
        Assert.IsGreaterThan(Eye(Of(FaceParts.Default with { EyeSize = 0.7f })), Eye(Of(FaceParts.Default with { EyeSize = 1.35f })), "bigger eyes");
        Assert.AreEqual(0, Of(FaceParts.Default).Count(FaceMaterial.Freckle));
        Assert.IsGreaterThan(0, Of(FaceParts.Default with { Freckles = 1f }).Count(FaceMaterial.Freckle));
    }

    [TestMethod]
    public void EveryRosterCharacter_HasAFaceThatComposes()
    {
        foreach (var character in MiniRing.Characters.CharacterRoster.All)
        {
            var volume = FaceComposer.Compose(character.Face, 20, 28, 20);
            Assert.IsGreaterThan(0, volume.Count(FaceMaterial.White), character.Id);
            Assert.IsGreaterThan(0, volume.Count(FaceMaterial.Lip), character.Id);
        }
    }

    [TestMethod]
    public void EveryRosterCharacter_HasFaceColours_AndNoTwoShareAFace()
    {
        var faces = new HashSet<string>();
        foreach (var c in MiniRing.Characters.CharacterRoster.All)
        {
            Assert.IsNotNull(c.Face.Skin, c.Id + " skin");
            Assert.IsNotNull(c.Face.Hair, c.Id + " hair");
            Assert.IsNotNull(c.Face.Iris, c.Id + " iris");
            var v = FaceComposer.Compose(c.Face, 20, 28, 20);
            faces.Add(string.Concat(v.Cells.Select(m => (char)('a' + (int)m))) + c.Face.Skin + c.Face.Hair + c.Face.Iris);
        }

        Assert.HasCount(MiniRing.Characters.CharacterRoster.All.Count, faces, "no two fighters share a face");
    }
}
