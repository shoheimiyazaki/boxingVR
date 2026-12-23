using System.Text.Json.Nodes;
using MiniRing.Arena;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>
/// <c>--overlay</c>（ファイルを変えずに教育の値を重ねる）が、ボクサーの教育にも重なり、何も変わらない書き方は止まること。
/// 前は武器のボットにしか重ならず、ボクサーでは黙って無効で「差なし」と読み違えた。
/// </summary>
[TestClass]
public sealed class EducationOverlayTests
{
    private static FighterCharacter Apply(string id, string json)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, json);
            return WeaponExcitementLab.WithOverlay(CharacterRoster.Get(id), path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void StyleSectionReachesABoxersEducation()
    {
        var before = CharacterRoster.Get("narong").Education;
        var after = Apply("narong", """{"narong":{"style":{"DefenseRate":0.45}}}""").Education;
        Assert.AreEqual(0.45, after.Style["DefenseRate"]!.GetValue<double>(), 1e-9);
        Assert.IsTrue(JsonNode.DeepEquals(before.Style["GamePlan"], after.Style["GamePlan"]), "ほかの教育は残る");
    }

    [TestMethod]
    public void WeaponBotSectionAndTheOlderBareFormMeanTheSame()
    {
        var bare = Apply("jin", """{"jin":{"Defense":{"ThreatSpeed":2.5}}}""").Education.WeaponBot;
        var named = Apply("jin", """{"jin":{"weaponBot":{"Defense":{"ThreatSpeed":2.5}}}}""").Education.WeaponBot;
        Assert.IsTrue(JsonNode.DeepEquals(bare, named));
    }

    [TestMethod]
    public void BuildSectionChangesOnlyTheNamedPartOfTheBody()
    {
        var before = CharacterRoster.Get("narong");
        var after = Apply("narong", """{"narong":{"build":{"muscle":1.2},"style":{"DefenseRate":0.45}}}""");
        Assert.AreEqual(before.Build with { Muscle = 1.2f }, after.Build);
        Assert.AreEqual(0.45, after.Education.Style["DefenseRate"]!.GetValue<double>(), 1e-9, "教育も一緒に重なる");
    }

    [TestMethod]
    public void AnOverlayThatWouldChangeNothingIsRefused()
    {
        Assert.ThrowsExactly<ArgumentException>(() => Apply("jin", """{"jin":{"build":{"muscles":1.2}}}"""));
        Assert.ThrowsExactly<ArgumentException>(() => Apply("narong", """{"narong":{"DefenseRate":0.45}}"""));
        Assert.ThrowsExactly<ArgumentException>(() => Apply("narong", """{"narong":{"style":{},"DefenseRate":0.45}}"""));
    }
}
