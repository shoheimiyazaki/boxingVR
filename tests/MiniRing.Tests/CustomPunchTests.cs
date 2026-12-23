using System.Text;
using System.Text.Json.Nodes;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Motion;

namespace MiniRing.Tests;

/// <summary>
/// キャラの新しい拳と連打（技のファイルの id が組み込みに無い名前。<see cref="PunchBook.Custom"/>・<see cref="BotStyle.CustomCombos"/>）: 組み込みの技と同じ口で引ける・
/// 教育が重みを書ける・記録（スタイルの JSON）に入る・無ければ何も変わらない。
/// </summary>
[TestClass]
public sealed class CustomPunchTests
{
    private static readonly PunchMove Leap = PunchBook.Default.LeadHook with { StepIn = 0.9f, Duration = 0.8f };

    private static (string RelativePath, byte[] Bytes) File(MoveFile move)
    {
        var path = Path.GetTempFileName();
        try
        {
            move.Save(path);
            return ($"moves/{move.Id}.move.json", System.IO.File.ReadAllBytes(path));
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }

    private static readonly MoveFile LeapFile = new() { Id = "leap", Kind = "punch", Punch = Leap };
    private static readonly MoveFile ComboFile = new() { Id = "leap-cross", Kind = "combo", Steps = ["jab", "leap", "cross"], Gap = 0.6f, Weight = 2f };

    private static BotStyle Style() => FighterPackage.ReadMoveSet([File(LeapFile), File(ComboFile)]).AddTo(BotCatalog.Champion).Validated();

    [TestMethod]
    public void NewPunchesAndCombosAreFoundByName()
    {
        var style = Style();
        var leap = style.Punches.Find("leap");
        Assert.AreEqual("leap", style.Punches.NameOf(leap));
        Assert.AreEqual(Leap.ToSpec(), style.Punches.Of(leap));
        CollectionAssert.AreEqual(new[] { Technique.Jab, leap, Technique.Cross }, style.ComboNamed("leap-cross").Steps.ToArray());
        CollectionAssert.AreEqual(new[] { leap }, style.ComboNamed("leap").Steps.ToArray(), "a new punch is a combo of one by its own name");
        Assert.AreEqual((1f, 2f), (style.ComboWeights["leap"], style.ComboWeights["leap-cross"]));
        var bot = new BoxerBot(style, 1);
        Assert.IsTrue(bot.TechniqueNames.Contains("leap") && bot.TechniqueNames.Contains("leap-cross") && bot.Request("leap-cross"), "the bot and its brain can pick them");
    }

    [TestMethod]
    public void TheReplaysStyleCarriesThem()
    {
        var style = Style();
        var read = BotStyle.FromJson(style.ToJson());
        Assert.AreEqual(style.Punches.Of(style.Punches.Find("leap")), read.Punches.Of(read.Punches.Find("leap")));
        CollectionAssert.AreEqual(style.ComboNamed("leap-cross").Steps.ToArray(), read.ComboNamed("leap-cross").Steps.ToArray());
        Assert.AreEqual(style.ToJson(), read.ToJson());
    }

    [TestMethod]
    public void AStyleWithoutThemIsUntouched()
    {
        Assert.AreSame(BotCatalog.Champion, FighterMoves.None.AddTo(BotCatalog.Champion));
        var json = BotCatalog.Champion.ToJson();
        Assert.IsFalse(json.Contains("Custom", StringComparison.Ordinal), "no new field for those who have no new moves");
    }

    [TestMethod]
    public void EducationWeighsThemAndDefencesCounterWithThem()
    {
        var textbook = FighterPackage.ReadMoveSet([File(LeapFile), File(ComboFile)]).AddTo(BotCatalog.Champion);
        var education = new CharacterEducation(JsonNode.Parse("""{ "ComboWeights": { "leap": 0 }, "FinishCombos": { "leap-cross": 1 }, "Defenses": { "Slip": { "CounterStraight": "leap" } } }""")!.AsObject(),
            new Dictionary<string, JsonObject>(), null);
        var style = EducationResolver.Resolve(textbook, education, null);
        Assert.AreEqual(0f, style.ComboWeights["leap"]);
        Assert.AreEqual(1f, style.FinishCombos["leap-cross"]);
        Assert.AreEqual("leap", style.Defenses.Slip.CounterStraight);
        Assert.ThrowsExactly<InvalidDataException>(() => EducationResolver.Resolve(BotCatalog.Champion, education, null), "the names mean nothing without the move files");
    }

    [TestMethod]
    public void BadMovesAreRefused()
    {
        void Refused(string says, params MoveFile[] moves)
        {
            var error = Assert.ThrowsExactly<InvalidDataException>(() => FighterPackage.ReadMoveSet([.. moves.Select(File)]), says);
            StringAssert.Contains(error.Message, says);
        }

        Refused("leap", ComboFile); // the combo's punch is not in the package
        Refused("1-2", new MoveFile { Id = "1-2", Kind = "combo", Steps = ["jab"] });
        Refused("jab", new MoveFile { Id = "jab", Kind = "combo", Steps = ["cross"] });
        var text = Encoding.UTF8.GetString(File(LeapFile).Bytes);
        Assert.ThrowsExactly<InvalidDataException>(() => MoveFile.Parse(text.Replace("\"stepIn\"", "\"power\": 9, \"stepIn\"", StringComparison.Ordinal), "x"), "no field for a strength");
        Assert.ThrowsExactly<InvalidDataException>(() => MoveFile.Parse(text.Replace("0.9", "9", StringComparison.Ordinal), "x"), "outside what a body can do");
        Assert.ThrowsExactly<InvalidDataException>(() => (ComboFile with { Gap = 0f }).Validate());
        Assert.ThrowsExactly<InvalidDataException>(() => (ComboFile with { Steps = [] }).Validate());
    }
}
