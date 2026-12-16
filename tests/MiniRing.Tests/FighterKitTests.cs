using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using MiniRing.Characters;
using MiniRing.FighterKit;

namespace MiniRing.Tests;

/// <summary>
/// ファイターキット（vgv-fighter、docs/FIGHTER_KIT.md）: 雛形から作る・JSON の答えの形と版・終わりの番号・ユーザーのフォルダ・pack と import の往復と検証・
/// まだ使えないコマンド。試合を回すものは <see cref="FighterKitBoutTests"/>（slow）。
/// </summary>
[TestClass]
public sealed class FighterKitTests
{
    private string _root = "";

    [TestInitialize]
    public void Setup()
    {
        _root = Path.Combine(Path.GetTempPath(), "vgv_kit_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    /// <summary>キットを 1 回動かし、終わりの番号と JSON の答えを返す（--json と --root を足す）。</summary>
    internal static (int Code, JsonObject Json) Kit(string root, params string[] args)
    {
        var output = new StringWriter();
        var code = MiniRing.FighterKit.Kit.Run([.. args, "--json", "--root", root], output);
        return (code, JsonNode.Parse(output.ToString())!.AsObject());
    }

    private (int Code, JsonObject Json) Run(params string[] args) => Kit(_root, args);

    private static string FirstError(JsonObject json) => (string)json["errors"]![0]!["code"]!;

    [TestMethod]
    public void Json_Answer_HasSchemaVersionExitCodeAndVersions()
    {
        var (code, json) = Run("version");

        Assert.AreEqual(ExitCodes.Ok, code);
        Assert.AreEqual(MiniRing.FighterKit.Kit.OutputSchema, (string?)json["schema"]);
        Assert.AreEqual("vgv-fighter-kit/1", (string?)json["schema"], "答えの形の版を変えるときは文書（docs/FIGHTER_KIT.md）と一緒に");
        Assert.IsTrue((bool)json["ok"]!);
        Assert.AreEqual(0, (int)json["exitCode"]!);
        Assert.AreEqual(Fighter.BodyVersion, (int)json["versions"]!["body"]!);
        Assert.AreEqual(FighterPackage.Format, (int)json["versions"]!["packageFormat"]!);
        Assert.IsNotNull(json["errors"] as JsonArray);
        Assert.IsNotNull(json["warnings"] as JsonArray);
    }

    [TestMethod]
    public void UnknownCommandOrOption_IsUsageError_Exit2()
    {
        var (code, json) = Run("fly");
        Assert.AreEqual(ExitCodes.Usage, code);
        Assert.IsFalse((bool)json["ok"]!);
        Assert.AreEqual("usage", FirstError(json));
        Assert.IsFalse(string.IsNullOrEmpty((string?)json["errors"]![0]!["messageEn"]), "英語の説明もある");

        Assert.AreEqual(ExitCodes.Usage, Run("list", "--colour", "red").Code);
        Assert.AreEqual(ExitCodes.Usage, Run("new", "x").Code, "--from が無い");
    }

    [TestMethod]
    public void New_FromBuiltIn_WritesLoadablePackageWithNewIdAndEmptyRecord()
    {
        var (code, json) = Run("new", "kit-test", "--from", "akira", "--name", "試し");

        Assert.AreEqual(ExitCodes.Ok, code, json.ToJsonString());
        var manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(_root, "kit-test", "fighter.json")))!.AsObject();
        Assert.AreEqual(1, (int)manifest["format"]!);
        Assert.AreEqual("kit-test", (string?)manifest["id"]);
        Assert.AreEqual("試し", (string?)manifest["name"]);
        Assert.AreEqual(MiniRing.FighterKit.Kit.UserOrder, (int)manifest["order"]!);
        Assert.AreEqual(0, manifest["record"]!.AsArray().Count);
        Assert.IsFalse(manifest.ContainsKey("locales"), "雛形の英語の名前が残らない");
        var template = JsonNode.Parse(CharacterRoster.BuiltInManifest("akira"))!.AsObject();
        Assert.IsTrue(JsonNode.DeepEquals(template["body"], manifest["body"]), "体は雛形のまま");
        Assert.IsTrue(JsonNode.DeepEquals(template["education"], manifest["education"]), "教育は雛形のまま");

        var loaded = CharacterRoster.LoadFile(Path.Combine(_root, "kit-test"));
        Assert.AreEqual(loaded.PackageHash, (string?)json["result"]!["fighter"]!["hash"]);
        Assert.AreEqual(FighterPackage.ReadDirectory(Path.Combine(_root, "kit-test")).Hash, loaded.PackageHash);
        Assert.IsFalse(Directory.EnumerateDirectories(_root).Any(d => Path.GetFileName(d).StartsWith('.')), "一時のフォルダを残さない");
    }

    [TestMethod]
    public void New_WithTextbook_ClearsEducation()
    {
        var (code, _) = Run("new", "kit-tb", "--from", "akira", "--textbook", "slugger");

        Assert.AreEqual(ExitCodes.Ok, code);
        var c = CharacterRoster.LoadFile(Path.Combine(_root, "kit-tb"));
        Assert.AreEqual("slugger", c.StyleName);
        Assert.AreEqual(0, c.Education.Style.Count);
        Assert.AreEqual(0, c.Education.Vs.Count);
    }

    [TestMethod]
    public void New_Refuses_BuiltInIdExistingFolderAndUnknownTemplate()
    {
        Assert.AreEqual(ExitCodes.Usage, Run("new", "akira", "--from", "jin").Code, "組み込みの id");
        Assert.AreEqual(ExitCodes.Usage, Run("new", "Bad Id", "--from", "jin").Code, "id の形");
        Assert.AreEqual(ExitCodes.Usage, Run("new", "kit-x", "--from", "nobody-here").Code, "雛形が無い");
        Assert.AreEqual(ExitCodes.Ok, Run("new", "kit-x", "--from", "jin").Code);
        Assert.AreEqual(ExitCodes.Usage, Run("new", "kit-x", "--from", "jin").Code, "既にある");
        Assert.AreEqual(ExitCodes.Ok, Run("new", "kit-x", "--from", "akira", "--force").Code, "--force で上書き");
        Assert.AreEqual("karate", CharacterRoster.LoadFile(Path.Combine(_root, "kit-x")).StyleName);
    }

    [TestMethod]
    public void New_FromOwnPackage_CopiesIt()
    {
        Assert.AreEqual(ExitCodes.Ok, Run("new", "kit-a", "--from", "akira", "--textbook", "counter").Code);
        Assert.AreEqual(ExitCodes.Ok, Run("new", "kit-b", "--from", "kit-a").Code);
        Assert.AreEqual("counter", CharacterRoster.LoadFile(Path.Combine(_root, "kit-b")).StyleName);
    }

    [TestMethod]
    public void Root_InsideInstallFolder_IsRefused()
    {
        var inside = Path.Combine(AppContext.BaseDirectory, "fighters");
        var (code, json) = Kit(inside, "new", "kit-y", "--from", "akira");

        Assert.AreEqual(ExitCodes.Usage, code);
        Assert.IsFalse(Directory.Exists(Path.Combine(inside, "kit-y")), "インストールのフォルダに書かない");
        StringAssert.Contains((string)json["errors"]![0]!["message"]!, "インストールのフォルダ");
    }

    [TestMethod]
    public void Check_BrokenPackage_FailsWithFieldPointingErrors_Exit1()
    {
        Assert.AreEqual(ExitCodes.Ok, Run("new", "kit-bad", "--from", "akira").Code);
        var path = Path.Combine(_root, "kit-bad", "fighter.json");
        var manifest = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        manifest["body"]!["build"]!["height"] = 1.9;
        File.WriteAllText(path, manifest.ToJsonString());

        var (code, json) = Run("check", "kit-bad");

        Assert.AreEqual(ExitCodes.CheckFailed, code);
        var errors = json["errors"]!.AsArray();
        Assert.IsTrue(errors.Any(e => (string?)e!["field"] == "body.build.height" && (string?)e["code"] == "schema"), json.ToJsonString());
        Assert.IsTrue(errors.Any(e => (string?)e!["code"] == "load"), "読み込みも同じ所で止まる");
        Assert.IsFalse((bool)json["result"]!["passed"]!);
    }

    [TestMethod]
    public void Check_InvalidMovesReportsMovesFailure()
    {
        Assert.AreEqual(ExitCodes.Ok, Run("new", "kit-move", "--from", "akira").Code);
        var directory = Path.Combine(_root, "kit-move", "moves");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "bad.move.json"), "{}");
        var (code, json) = Run("check", "kit-move", "--quick");
        Assert.AreEqual(ExitCodes.CheckFailed, code);
        Assert.IsTrue(json["result"]!["steps"]!.AsArray().Any(s => (string?)s!["name"] == "moves" && (string?)s["status"] == "fail"), json.ToJsonString());
    }
    [TestMethod]
    public void PackImport_RoundTrip_KeepsHash_AndZipIsDeterministic()
    {
        Assert.AreEqual(ExitCodes.Ok, Run("new", "kit-share", "--from", "akira").Code);
        var zipA = Path.Combine(_root, "a.zip");
        var zipB = Path.Combine(_root, "b.zip");
        Assert.AreEqual(ExitCodes.Ok, Run("pack", "kit-share", "--out", zipA).Code);
        Assert.AreEqual(ExitCodes.Ok, Run("pack", "kit-share", "--out", zipB).Code);
        CollectionAssert.AreEqual(File.ReadAllBytes(zipA), File.ReadAllBytes(zipB), "同じ中身なら同じ zip");

        var other = Path.Combine(_root, "other");
        var (code, json) = Kit(other, "import", zipA);

        Assert.AreEqual(ExitCodes.Ok, code, json.ToJsonString());
        Assert.AreEqual(FighterPackage.ReadDirectory(Path.Combine(_root, "kit-share")).Hash, FighterPackage.ReadDirectory(Path.Combine(other, "kit-share")).Hash);
        Assert.AreEqual(ExitCodes.Usage, Kit(other, "import", zipA).Code, "既にある（--force なし）");
        Assert.AreEqual(ExitCodes.Ok, Kit(other, "import", zipA, "--force").Code);
    }

    [TestMethod]
    public void Import_Refuses_TamperedHashBuiltInIdAndEscapingPaths()
    {
        Assert.AreEqual(ExitCodes.Ok, Run("new", "kit-z", "--from", "akira").Code);
        var good = Path.Combine(_root, "good.zip");
        Assert.AreEqual(ExitCodes.Ok, Run("pack", "kit-z", "--out", good).Code);
        var other = Path.Combine(_root, "other");

        // 中身を書き換えた（ハッシュが合わない）
        var tampered = Rewrite(good, Path.Combine(_root, "tampered.zip"), (name, bytes) =>
            name == "kit-z/fighter.json" ? Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(bytes).Replace("\"age\": 28", "\"age\": 29", StringComparison.Ordinal)) : bytes);
        var (code, json) = Kit(other, "import", tampered);
        Assert.AreEqual(ExitCodes.CheckFailed, code);
        Assert.AreEqual("hash", FirstError(json));
        Assert.IsFalse(Directory.Exists(Path.Combine(other, "kit-z")), "不合格なら何も残さない");

        // 組み込みの id
        var builtIn = Path.Combine(_root, "builtin.zip");
        using (var zip = ZipFile.Open(builtIn, ZipArchiveMode.Create))
        {
            Add(zip, "vgv-package.json", $"{{\"schema\":\"vgv-fighter-package/1\",\"id\":\"akira\",\"hash\":\"{CharacterRoster.Get("akira").PackageHash}\"}}");
            Add(zip, "akira/fighter.json", CharacterRoster.BuiltInManifest("akira"));
        }

        Assert.AreEqual(ExitCodes.Usage, Kit(other, "import", builtIn).Code);

        // 親へ出るパス
        var escaping = Rewrite(good, Path.Combine(_root, "escape.zip"), (_, bytes) => bytes, extra: ("kit-z/../evil.json", "{}"));
        Assert.AreEqual(ExitCodes.CheckFailed, Kit(other, "import", escaping).Code);
        Assert.IsFalse(File.Exists(Path.Combine(other, "evil.json")));
    }

    [TestMethod]
    public void Force_NeverReplacesAFolderThatIsNotAPackage()
    {
        var notPackage = Path.Combine(_root, "projects");
        Directory.CreateDirectory(notPackage);
        File.WriteAllText(Path.Combine(notPackage, "keep.txt"), "mine");

        var (code, json) = Run("new", "projects", "--from", "akira", "--force");

        Assert.AreEqual(ExitCodes.Usage, code, json.ToJsonString());
        Assert.IsTrue(File.Exists(Path.Combine(notPackage, "keep.txt")), "--force でもパッケージでないフォルダは消さない");
        Assert.IsFalse(Directory.EnumerateDirectories(_root).Any(d => Path.GetFileName(d).StartsWith('.')), "一時のフォルダ・脇へ置いた物を残さない");
    }

    [TestMethod]
    public void Outputs_InsideInstallOrPackageFolder_AreRefused_AndMissingFoldersAreCreated()
    {
        Assert.AreEqual(ExitCodes.Ok, Run("new", "kit-o", "--from", "akira").Code);
        Assert.AreEqual(ExitCodes.Usage, Run("schema", "--out", Path.Combine(AppContext.BaseDirectory, "x.json")).Code);
        Assert.AreEqual(ExitCodes.Usage, Run("check", "kit-o", "--report", Path.Combine(AppContext.BaseDirectory, "r")).Code);
        Assert.AreEqual(ExitCodes.Usage, Run("pack", "kit-o", "--out", Path.Combine(_root, "kit-o", "x.zip")).Code, "パッケージの中に zip を置くと読めなくなる");
        Assert.AreEqual(ExitCodes.Ok, Run("schema", "--out", Path.Combine(_root, "new", "dir", "s.json")).Code, "無い親のフォルダは作る");
        Assert.AreEqual(ExitCodes.Usage, Run("pack", "akira").Code, "組み込みは共有しない");
    }

    [TestMethod]
    public void UnexpectedContent_StillAnswersWithTheEnvelope()
    {
        Assert.AreEqual(ExitCodes.Ok, Run("new", "kit-c", "--from", "akira").Code);
        var path = Path.Combine(_root, "kit-c", "fighter.json");
        File.WriteAllText(path, "// 注釈\n" + File.ReadAllText(path));
        Assert.AreEqual(ExitCodes.Ok, Run("fit-profile", "kit-c").Code, "読み込みと同じく注釈を許す");

        File.WriteAllText(path, "{ \"body\": [1, 2] }");
        var (code, json) = Run("fit-profile", "kit-c");
        Assert.AreEqual(ExitCodes.CheckFailed, code);
        Assert.IsFalse((bool)json["ok"]!);

        var broken = Path.Combine(_root, "broken.zip");
        File.WriteAllBytes(broken, [0x50, 0x4B, 0x03, 0x04, 1, 2, 3]);
        Assert.AreEqual(ExitCodes.CheckFailed, Kit(Path.Combine(_root, "other"), "import", broken).Code);
    }

    [TestMethod]
    public void FitProfile_AfterChangingTheBuild_MakesThePackageLoadAgain()
    {
        Assert.AreEqual(ExitCodes.Ok, Run("new", "kit-fit", "--from", "akira").Code);
        var path = Path.Combine(_root, "kit-fit", "fighter.json");
        var manifest = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        manifest["body"]!["build"]!["height"] = 1.1;
        File.WriteAllText(path, manifest.ToJsonString());
        var error = Assert.ThrowsExactly<KitException>(() => MiniRing.FighterKit.Kit.Find(_root, "kit-fit"));
        Assert.AreEqual("profile.heightCm", error.Field, "読み込みの誤りから欄の場所を言う");

        var (code, json) = Run("fit-profile", "kit-fit");

        Assert.AreEqual(ExitCodes.Ok, code, json.ToJsonString());
        var loaded = CharacterRoster.LoadFile(Path.Combine(_root, "kit-fit"));
        Assert.AreEqual(CharacterProfile.HeightOf(loaded.Build), loaded.Profile!.HeightCm);
        Assert.AreEqual(CharacterProfile.WeightOf(loaded.Build), loaded.Profile.WeightKg);
        Assert.AreEqual(ExitCodes.Usage, Run("fit-profile", "akira").Code, "組み込みは直さない");
    }

    [TestMethod]
    public void NotYetAvailable_Video_Exit3()
    {
        Assert.AreEqual(ExitCodes.Ok, Run("new", "kit-t", "--from", "akira").Code);
        Assert.AreEqual(ExitCodes.NotAvailable, Run("bout", "--red", "kit-t", "--blue", "akira", "--video", "x.mp4").Code);
    }

    [TestMethod]
    public void Find_PrefersUserPackage_AndFallsBackToBuiltIn()
    {
        Assert.AreEqual(ExitCodes.Ok, Run("new", "kit-f", "--from", "akira").Code);
        Assert.AreEqual("user", MiniRing.FighterKit.Kit.Find(_root, "kit-f").Source);
        Assert.AreEqual("builtin", MiniRing.FighterKit.Kit.Find(_root, "akira").Source);
        Assert.AreEqual("path", MiniRing.FighterKit.Kit.Find(_root, Path.Combine(_root, "kit-f")).Source);
        Assert.ThrowsExactly<KitException>(() => MiniRing.FighterKit.Kit.Find(_root, "nobody-here"));
    }

    private static void Add(ZipArchive zip, string name, string text)
    {
        using var stream = zip.CreateEntry(name).Open();
        stream.Write(Encoding.UTF8.GetBytes(text));
    }

    private static string Rewrite(string source, string target, Func<string, byte[], byte[]> change, (string Name, string Text)? extra = null)
    {
        using var input = ZipFile.OpenRead(source);
        using var output = ZipFile.Open(target, ZipArchiveMode.Create);
        foreach (var entry in input.Entries)
        {
            using var read = entry.Open();
            using var copy = new MemoryStream();
            read.CopyTo(copy);
            using var write = output.CreateEntry(entry.FullName).Open();
            write.Write(change(entry.FullName, copy.ToArray()));
        }

        if (extra is { } e)
        {
            Add(output, e.Name, e.Text);
        }

        return target;
    }
}
