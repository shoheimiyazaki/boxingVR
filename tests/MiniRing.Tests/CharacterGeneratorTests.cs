using MiniRing.Characters;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// ランダム生成（<see cref="CharacterGenerator"/>）: 同じ種 → 同じ顔・名前・体、違う種 → 違う、生成した 200 人が全員検証を通って名簿として読める、
/// 目・眉は 1 部品、顔だけ・名前だけを作り直しても他は変わらない、名前は国に合う、体格は作れる範囲の中。
/// </summary>
[TestClass]
public sealed class CharacterGeneratorTests
{
    private const int Population = 200;

    private static IReadOnlyCollection<string> BuiltIn => [.. CharacterRoster.All.Select(c => c.Id)];

    private static CharacterDraft Make(ulong seed, GenerateScope scope = GenerateScope.All, IReadOnlyCollection<string>? taken = null)
        => CharacterGenerator.Generate(seed, scope, takenIds: taken ?? BuiltIn);

    [TestMethod]
    public void TheSameSeed_GivesTheSameFaceNameAndBody_AndOtherSeedsDiffer()
    {
        var a = JsonOf(Make(7));
        Assert.AreEqual(a, JsonOf(Make(7)), "同じ種は同じ顔・名前・体（ビット単位の JSON で同じ）");
        var distinct = Enumerable.Range(0, 40).Select(i => JsonOf(Make((ulong)i))).Distinct().Count();
        Assert.AreEqual(40, distinct, "違う種はみな違うファイルになる");
        var faces = Enumerable.Range(0, 60).Select(i => FaceJson(Make((ulong)i, GenerateScope.Face))).Distinct().Count();
        Assert.AreEqual(60, faces, "顔もみな違う");
    }

    [TestMethod]
    public void TwoHundredGeneratedPeople_AllPassValidation_AndReadBackAsRosterFiles()
    {
        var taken = BuiltIn.ToList();
        for (ulong seed = 1; seed <= Population; seed++)
        {
            var draft = Make(seed * 7919UL, taken: taken);
            taken.Add(draft.Id);
            var (loaded, json) = CharacterMaker.ToFile(draft with { Org = "wvc" }, BuiltIn);
            var back = CharacterRoster.FromFiles([($"{loaded.Id}.json", json)], BuiltIn).Single();
            Assert.AreEqual(json, CharacterFile.Write(back), $"seed {seed}: 書いて読んで書いた物が同じ");
            Assert.IsGreaterThan(0, loaded.Name.Length);
            _ = draft.Face.ToSpec(); // FaceSpec.Validate（部位・部品・重み・色・FaceParts の幅）
            Assert.AreEqual(1, draft.Face.Parts["eyes"].Count, $"seed {seed}: 目は 1 部品（名簿の決まり）");
            Assert.IsLessThanOrEqualTo(1, draft.Face.Parts["brows"].Count, $"seed {seed}: 眉は無いか 1 部品");
            Assert.IsTrue(draft.Face.Parts.Where(p => p.Key is not ("eyes" or "brows")).All(p => p.Value.Count <= 2), $"seed {seed}: 混ぜるのは 2 つまで");
        }
    }

    [TestMethod]
    public void TheGeneratedFaces_FillTheFaceLayer_WithoutTrouble()
    {
        for (ulong seed = 1; seed <= 25; seed++)
        {
            var spec = Make(seed, GenerateScope.Face).Face.ToSpec();
            var volume = FaceComposer.Compose(spec, 20, 28, 20);
            Assert.IsGreaterThan(300, volume.Cells.Count(c => c != 0), $"seed {seed}: 顔が組み立つ");
        }
    }

    [TestMethod]
    public void RebuildingOnlyTheFace_ChangesNothingElse_AndTheNameBelongsToTheCountry()
    {
        var all = Make(11);
        var faceOnly = CharacterGenerator.Generate(99, GenerateScope.Face, all);
        Assert.AreEqual(all with { Face = faceOnly.Face }, faceOnly, "顔だけ作り直すと、名前・体・id は変わらない");
        Assert.AreNotEqual(FaceJson(all), FaceJson(faceOnly));
        var nameOnly = CharacterGenerator.Generate(99, GenerateScope.Name, all, takenIds: BuiltIn);
        Assert.AreEqual(FaceJson(all), FaceJson(nameOnly));
        Assert.AreEqual(all.HeightCm, nameOnly.HeightCm);
        Assert.AreEqual(all.WeightKg, nameOnly.WeightKg);
        var bodyOnly = CharacterGenerator.Generate(99, GenerateScope.Body, all);
        Assert.AreEqual(all.Name, bodyOnly.Name);
        Assert.AreEqual(FaceJson(all), FaceJson(bodyOnly));
        // 顔の種と名前の種は別の乱数: 同じ種で顔だけ・名前だけ・全部を作っても同じ部分は同じ。
        Assert.AreEqual(FaceJson(Make(5)), FaceJson(Make(5, GenerateScope.Face)));
        // 名前だけ作るときは、顔のルーツを渡せば（全部のときと同じ）そのルーツの国から選ぶ。
        Assert.AreEqual(Make(5).Name, CharacterGenerator.Generate(5, GenerateScope.Name, rootId: CharacterGenerator.RootFor(5).Id, takenIds: BuiltIn).Name);
        Assert.AreEqual(Make(5).HeightCm, Make(5, GenerateScope.Body).HeightCm);
    }

    [TestMethod]
    public void NamesFitTheirCountry_AndUseOnlyTheTable_AndNeverCollideWithTakenIds()
    {
        var countries = CharacterRoster.Countries;
        var rootCounts = new Dictionary<string, int>();
        foreach (var root in CharacterMaker.Roots)
        {
            for (ulong seed = 0; seed < 30; seed++)
            {
                var name = CharacterGenerator.Name(seed, rootId: root.Id);
                Assert.Contains(name.Country, CharacterGenerator.CountriesOf(root.Id), $"{root.Id}: 名前の国はルーツの国から");
                Assert.IsTrue(countries.ContainsKey(name.Country));
                var region = CharacterGenerator.RegionOf(name.Country);
                var first = region.FamilyFirst ? region.Family : region.Given;
                Assert.IsTrue(first.Any(p => name.Name.StartsWith(p.Display + region.Joiner, StringComparison.Ordinal)), $"{name.Name}: 並べ方が地域の表どおり");
                Assert.IsTrue(name.Reading.Contains(' '), "読みは名と姓の間が空白");
                rootCounts[root.Id] = rootCounts.GetValueOrDefault(root.Id) + 1;
            }
        }

        Assert.AreEqual(CharacterMaker.Roots.Count, rootCounts.Count);
        var taken = new List<string>(BuiltIn);
        var id = CharacterGenerator.IdFor("Jin Onizuka", taken);
        taken.Add(id);
        Assert.AreEqual("jin-onizuka", id);
        Assert.AreEqual("jin-onizuka-2", CharacterGenerator.IdFor("Jin Onizuka", taken), "重なれば番号が付く");
        Assert.AreEqual("fighter", CharacterGenerator.IdFor("鬼塚 迅", []), "英字が無ければ仮の id");
        Assert.AreEqual("marcus-2", CharacterGenerator.IdFor("marcus", BuiltIn), "組み込みの id とも重ならない");
        Assert.IsTrue(FighterPackage.IsValidId(CharacterGenerator.IdFor("  Ünï Cødé!! 1 ", [])), "どんな文字でも id の決まりを満たす");
    }

    [TestMethod]
    public void TheBody_IsInsideTheMakableRange_AndStrengthComesFromTheBuildOnly()
    {
        var range = CharacterMaker.Range;
        for (ulong seed = 1; seed <= Population; seed++)
        {
            var draft = Make(seed, GenerateScope.Body);
            var (lo, hi) = CharacterMaker.HeightRange(draft.Legs);
            Assert.IsTrue(draft.HeightCm >= Math.Max(lo, range.MinHeightCm) && draft.HeightCm <= Math.Min(hi, range.MaxHeightCm), $"seed {seed}: 身長 {draft.HeightCm}");
            var build = BodySizing.Solve(draft.HeightCm, draft.WeightKg, draft.Arms, draft.Legs);
            Assert.IsTrue(build.Muscle >= range.MinMuscle - 0.02f && build.Muscle <= range.MaxMuscle + 0.02f, $"seed {seed}: 太さ {build.Muscle}");
            Assert.IsTrue(CharacterGenerator.Textbooks.Contains(draft.Textbook));
        }

        // 顔・名前を変えても体は同じ（顔と名前は見た目と名札だけ）。
        var a = Make(3);
        var b = CharacterGenerator.Generate(4, GenerateScope.Face | GenerateScope.Name, a, takenIds: BuiltIn);
        Assert.AreEqual(BodySizing.Solve(a.HeightCm, a.WeightKg, a.Arms, a.Legs), BodySizing.Solve(b.HeightCm, b.WeightKg, b.Arms, b.Legs));
    }

    [TestMethod]
    public void EveryFacePart_HasAJapaneseLabel_AndTheFaceValueTableIsTheValidationRange()
    {
        foreach (var category in FacePartLibrary.Default.AllCategories)
        {
            foreach (var part in FacePartLibrary.Default.Parts(category))
            {
                Assert.AreNotEqual(part.Id, CharacterGenerator.PartLabel(part.Id), $"{part.Id} に日本語名がある");
            }
        }

        foreach (var field in FaceParts.Fields)
        {
            var low = field.With(FaceParts.Default, field.Min);
            var high = field.With(FaceParts.Default, field.Max);
            _ = low.Validate();
            _ = high.Validate();
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => field.With(FaceParts.Default, field.Max + 0.01f).Validate(), $"{field.Key}: 幅の外は検証が断る");
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => field.With(FaceParts.Default, field.Min - 0.01f).Validate());
        }

        Assert.AreEqual(typeof(FaceParts).GetProperties().Count(p => p.PropertyType == typeof(float)), FaceParts.Fields.Count, "値の表は FaceParts の全部の値を持つ");
    }

    [TestMethod]
    public void ABrokenGeneratorTable_IsRefusedWithTheField()
    {
        var table = new StreamReader(typeof(CharacterGenerator).Assembly.GetManifestResourceStream("MiniRing.Characters.generator.json")!).ReadToEnd();
        var broken = table.Replace("\"countries\": [\"japan\"]", "\"countries\": [\"atlantis\"]", StringComparison.Ordinal);
        var ex = Assert.ThrowsExactly<InvalidDataException>(() => CharacterGenerator.TableFromJson(broken));
        StringAssert.Contains(ex.Message, "atlantis");
        var noLabel = table.Replace("\"nose.6\": \"曲がった鼻\"", "\"nose.x\": \"曲がった鼻\"", StringComparison.Ordinal);
        Assert.ThrowsExactly<InvalidDataException>(() => CharacterGenerator.TableFromJson(noLabel));
    }

    private static string FaceJson(CharacterDraft draft) => System.Text.Json.JsonSerializer.Serialize(draft.Face);

    private static string JsonOf(CharacterDraft draft) => CharacterMaker.ToFile(draft, BuiltIn).Json;
}
