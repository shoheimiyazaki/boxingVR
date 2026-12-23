using System.Reflection;
using System.Text.Json.Nodes;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.FighterKit;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// 目録のスキーマ（games/MiniRing.FighterKit/schemas/fighter.schema.json）とゲームの読み込みが一致すること: 組み込みの 30 人が両方を通る・
/// 名前の表（国・教科書・髪型・はめる物・入力元・体の状態）が同じ・読み込みの DTO の欄とスキーマの欄が同じ・読み込みが断る直し方はスキーマも断る。
/// </summary>
[TestClass]
public sealed class FighterKitSchemaTests
{
    private static readonly System.Text.Json.JsonSerializerOptions CaseInsensitive = new() { PropertyNameCaseInsensitive = true };

    private static JsonObject Schema => JsonNode.Parse(SchemaValidator.FighterSchemaText)!.AsObject();

    private static JsonObject Def(string name) => Schema["$defs"]![name]!.AsObject();

    private static JsonObject Props(JsonObject node) => node["properties"]!.AsObject();

    private static List<string?> Enum(JsonNode node) => [.. node["enum"]!.AsArray().Select(v => v is null ? null : (string?)v)];

    [TestMethod]
    public void AllBuiltInManifests_PassTheSchema_AndTheLoader()
    {
        Assert.AreEqual(30, CharacterRoster.All.Count, "組み込みの名簿の人数が変わったらこの数も");
        foreach (var c in CharacterRoster.All)
        {
            var errors = SchemaValidator.Fighter.Validate(CharacterRoster.BuiltInManifest(c.Id));
            Assert.AreEqual(0, errors.Count, $"{c.Id}: {string.Join(" / ", errors.Select(e => $"{e.Path}: {e.Message}"))}");
        }
    }

    [TestMethod]
    public void NameTables_MatchTheGame()
    {
        var p = Props(Schema);
        CollectionAssert.AreEquivalent(CharacterRoster.Countries.Keys.ToList(), Enum(p["country"]!), "国");
        CollectionAssert.AreEquivalent(BotCatalog.Styles.Select(s => s.Name).ToList(), Enum(p["textbook"]!), "教科書");
        CollectionAssert.AreEquivalent(System.Enum.GetNames<Hairstyle>().ToList(), Enum(p["look"]!["properties"]!["hairstyle"]!), "髪型");
        CollectionAssert.AreEquivalent(Weapons.HandWears.Names.Split('|').ToList(), Enum(p["body"]!["properties"]!["wear"]!), "はめる物");
        CollectionAssert.AreEquivalent(System.Enum.GetValues<FighterController>().Select(FighterPackage.ControllerName).ToList(),
            Enum(p["mind"]!["properties"]!["controller"]!), "入力元");
        var conditions = typeof(BodyConditions).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith("MiniRing.Characters.conditions.", StringComparison.Ordinal))
            .Select(n => n["MiniRing.Characters.conditions.".Length..^".json".Length]).ToList();
        CollectionAssert.AreEquivalent(conditions, Enum(p["body"]!["properties"]!["conditions"]!["items"]!), "体の状態");
        CollectionAssert.AreEqual(Enumerable.Range(FighterPackage.OldestFormat, FighterPackage.Format - FighterPackage.OldestFormat + 1).ToList(), p["format"]!["enum"]!.AsArray().Select(n => (int)n!).ToList(), "format");
        Assert.AreEqual(BodyBuild.MaxExtraLegPairs, (int)p["body"]!["properties"]!["build"]!["properties"]!["extraLegPairs"]!["maximum"]!);
    }

    [TestMethod]
    public void EverySchemaWeapon_IsReadByTheLoader()
    {
        var weapons = Enum(Props(Schema)["body"]!["properties"]!["weapon"]!["anyOf"]![0]!).OfType<string>().ToList();
        Assert.IsTrue(weapons.Count >= 7);
        var parse = typeof(CharacterRoster).GetMethod("ParseWeapon", BindingFlags.NonPublic | BindingFlags.Static)!;
        Assert.IsTrue(weapons.Remove(FighterPackage.CustomWeaponName), "オリジナルの武器（weapon/。読み込みは CustomFighterBoutTests が確かめる）");
        foreach (var weapon in weapons)
        {
            var kind = parse.Invoke(null, [weapon]);
            Assert.IsNotNull(kind, weapon);
            Assert.AreEqual(weapon, CharacterFile.WeaponName((Weapons.WeaponKind)kind!), $"スキーマの武器の名前は書き出しの名前と同じ綴りにする（{weapon}）");
        }

        CollectionAssert.AreEquivalent(CharacterFile.Weapons.Select(CharacterFile.WeaponName).ToList(), weapons, "握れる武器が増えたらスキーマにも");
    }

    [TestMethod]
    public void CatalogWeapons_PassTheSchema_AndOtherNamesPointAtTheField()
    {
        IReadOnlyList<SchemaError> With(string weapon)
        {
            var manifest = JsonNode.Parse(CharacterRoster.BuiltInManifest("jin"))!.AsObject();
            manifest["body"]!["weapon"] = weapon;
            return SchemaValidator.Fighter.Validate(manifest.ToJsonString());
        }

        foreach (var id in Weapons.WeaponLibrary.Ids) { Assert.IsEmpty(With("catalog:" + id), id); }
        foreach (var wrong in new[] { "halberd", "catalog:", "catalog:Halberd" })
        {
            Assert.AreEqual("body.weapon", With(wrong).Single().Path, wrong);
        }
    }

    [TestMethod]
    public void LoaderFields_AndSchemaFields_AreTheSame()
    {
        static List<string> Fields(Type type) => [.. type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanWrite)
            .Select(p => char.ToLowerInvariant(p.Name[0]) + p.Name[1..])];
        static Type Dto(string name) => typeof(CharacterRoster).GetNestedType(name, BindingFlags.NonPublic)!;

        var schema = Props(Schema);
        var body = schema["body"]!["properties"]!.AsObject();
        void Same(Type type, JsonObject props, string where)
            => CollectionAssert.AreEquivalent(Fields(type), props.Select(p => p.Key).ToList(), $"{where}: 読み込みの欄とスキーマの欄");

        // 目録の根は locales（言語ごとの上書き: 読み込みの前に重ねて外す）だけスキーマに多い
        CollectionAssert.AreEquivalent(Fields(Dto("FileDto")).Append("locales").ToList(), schema.Select(p => p.Key).ToList(), "目録の根");
        Same(Dto("MindDto"), schema["mind"]!["properties"]!.AsObject(), "mind");
        Same(Dto("BodyDto"), body, "body");
        Same(Dto("BuildDto"), body["build"]!["properties"]!.AsObject(), "body.build");
        Same(Dto("FaceDto"), schema["look"]!["properties"]!.AsObject(), "look");
        Same(Dto("EducationDto"), schema["education"]!["properties"]!.AsObject(), "education");
        Same(typeof(CharacterProfile), Props(Def("profile")), "profile");
        Same(typeof(FightRecord), Def("profile")["properties"]!["fightRecord"]!["properties"]!.AsObject(), "profile.fightRecord");
        CollectionAssert.AreEquivalent(typeof(FaceParts).GetConstructors().OrderByDescending(c => c.GetParameters().Length).First().GetParameters()
            .Select(p => char.ToLowerInvariant(p.Name![0]) + p.Name[1..]).ToList(), Props(Def("faceParts")).Select(p => p.Key).ToList(), "顔の値");
    }

    [TestMethod]
    public void FacePartRanges_MatchTheGame()
    {
        foreach (var (name, range) in Props(Def("faceParts")))
        {
            var min = (double)range!["minimum"]!;
            var max = (double)range["maximum"]!;
            Assert.IsTrue(Accepts(name, min) && Accepts(name, max), $"{name}: スキーマの端 {min}〜{max} を読み込みも受け付ける");
            Assert.IsFalse(Accepts(name, min - 0.01) || Accepts(name, max + 0.01), $"{name}: スキーマの外は読み込みも断る");
        }

        static bool Accepts(string name, double value)
        {
            var parts = System.Text.Json.JsonSerializer.Deserialize<FaceParts>($"{{\"{name}\": {value.ToString(System.Globalization.CultureInfo.InvariantCulture)}}}",
                CaseInsensitive)!;
            try
            {
                _ = parts.Validate();
                return true;
            }
            catch (ArgumentOutOfRangeException)
            {
                return false;
            }
        }
    }

    [TestMethod]
    public void EditsTheLoaderRefuses_TheSchemaRefusesToo()
    {
        var edits = new (string What, Action<JsonObject> Edit)[]
        {
            ("知らない欄", m => m["strength"] = 99),
            ("身長の比が範囲の外", m => m["body"]!["build"]!["height"] = 1.6),
            ("筋肉の比が範囲の外", m => m["body"]!["build"]!["muscle"] = 0.5),
            ("format が無い", m => m.Remove("format")),
            ("format が未来の版", m => m["format"] = FighterPackage.Format + 1),
            ("知らない教科書", m => m["textbook"] = "ninja"),
            ("知らない国", m => m["country"] = "atlantis"),
            ("知らないはめる物", m => m["body"]!["wear"] = "claws"),
            ("mind/ の外のスクリプト", m => m["mind"] = new JsonObject { ["scripts"] = new JsonArray("plan.luau") }),
            ("extends（段 P1）", m => m["extends"] = "akira"),
            ("色が 0〜1 の外", m => m["look"]!["skin"] = new JsonArray(1.2, 0.5, 0.5)),
            ("名前が空", m => m["name"] = " "),
            ("年齢が範囲の外", m => m["profile"]!["age"] = 12),
            ("体の欄の綴り違い", m => m["body"]!["build"]!["hieght"] = 1.0),
        };

        var root = Path.Combine(Path.GetTempPath(), "vgv_schema_" + Guid.NewGuid().ToString("N"));
        try
        {
            foreach (var (what, edit) in edits)
            {
                var manifest = JsonNode.Parse(CharacterRoster.BuiltInManifest("akira"))!.AsObject();
                manifest["id"] = "schema-probe";
                edit(manifest);
                var json = manifest.ToJsonString();
                Assert.AreNotEqual(0, SchemaValidator.Fighter.Validate(json).Count, $"スキーマが通した: {what}");
                var dir = Path.Combine(root, "schema-probe");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "fighter.json"), json);
                Assert.ThrowsExactly<InvalidDataException>(() => CharacterRoster.LoadFile(dir), $"読み込みが通した: {what}");
            }
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [TestMethod]
    public void Validator_PointsAtTheField()
    {
        var manifest = JsonNode.Parse(CharacterRoster.BuiltInManifest("akira"))!.AsObject();
        manifest["body"]!["build"]!["legs"] = 2.0;
        manifest["look"]!["eyes"] = new JsonArray(0.1, 0.1);
        var paths = SchemaValidator.Fighter.Validate(manifest.ToJsonString()).Select(e => e.Path).ToList();

        CollectionAssert.Contains(paths, "body.build.legs");
        CollectionAssert.Contains(paths, "look.eyes");
    }
}
