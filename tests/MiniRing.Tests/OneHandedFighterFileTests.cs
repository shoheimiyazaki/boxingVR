using System.Text.Json.Nodes;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.FighterKit;

namespace MiniRing.Tests;

/// <summary>
/// ファイルの片手持ち（<c>body.oneHanded</c>、パッケージの形式の版 2。2026-12-13）: 版 2 の目録だけが持てる・刀かロングソードだけ・
/// 書き出しは使うときだけ版 2・試合では片手の型で組まれる（両手の型のままにならない）。
/// </summary>
[TestClass]
public sealed class OneHandedFighterFileTests
{
    private static HashSet<string> Known => [.. CharacterRoster.All.Select(c => c.Id)];

    private static string Jin(Action<JsonObject> edit)
    {
        var node = JsonNode.Parse(CharacterRosterTests.RawRosterFileJson("jin"))!.AsObject();
        node["id"] = "jin-one";
        edit(node);
        return CharacterFile.Format(node);
    }

    private static FighterCharacter Read(string json) => CharacterRoster.FromFiles([("jin-one.json", json)], Known).Single();

    [TestMethod]
    public void OneHanded_NeedsFormat2_AndASwordThatCanBeHeldInOneHand()
    {
        var ok = Read(Jin(n => { n["format"] = 2; n["body"]!["oneHanded"] = true; }));
        Assert.IsTrue(ok.OneHanded);
        Assert.IsFalse(Read(Jin(_ => { })).OneHanded, "a format 1 file is the two-handed grip as before");

        Assert.Contains("format 2", Assert.ThrowsExactly<InvalidDataException>(() => Read(Jin(n => n["body"]!["oneHanded"] = true))).Message);
        Assert.Contains("刀かロングソード", Assert.ThrowsExactly<InvalidDataException>(() => Read(Jin(n => { n["format"] = 2; n["body"]!["oneHanded"] = true; n["body"]!["weapon"] = "staff"; }))).Message);
    }

    [TestMethod]
    public void WrittenFile_UsesFormat2_OnlyWhenItNeedsIt()
    {
        var one = Read(Jin(n => { n["format"] = 2; n["body"]!["oneHanded"] = true; }));
        var written = CharacterFile.ToNode(one);
        Assert.AreEqual(2, (int)written["format"]!);
        Assert.IsTrue((bool)written["body"]!["oneHanded"]!);
        Assert.IsTrue(Read(CharacterFile.Format(written)).OneHanded, "round trip");

        var two = CharacterFile.ToNode(CharacterRoster.Get("jin"));
        Assert.AreEqual(1, (int)two["format"]!, "a two-handed fighter stays readable by older builds");
        Assert.IsNull(two["body"]!["oneHanded"]);
    }

    [TestMethod]
    public void SchemaAcceptsOneHanded_AndTheBoutUsesTheOneHandedForms()
    {
        var json = Jin(n => { n["format"] = 2; n["body"]!["oneHanded"] = true; });
        Assert.AreEqual(0, SchemaValidator.Fighter.Validate(json).Count, string.Join("; ", SchemaValidator.Fighter.Validate(json)));

        var one = Read(json);
        var corners = CharacterBout.For(one, CharacterRoster.Get("marcus"), seed: 1);
        Assert.IsFalse(corners.PlayerTwoHanded, "the one-handed fighter's corner holds the sword in one hand");
        Assert.IsTrue(CharacterBout.For(CharacterRoster.Get("jin"), CharacterRoster.Get("marcus"), seed: 1).PlayerTwoHanded);
        using var game = new BoxingGame(seed: 1, corners: corners);
        Assert.IsTrue(game.PlayerControl is not null);
        Assert.IsTrue(FormSwordsman.CanOneHand(one.Weapon));
    }
}
