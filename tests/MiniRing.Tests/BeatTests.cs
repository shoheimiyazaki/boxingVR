using System.Text.Json.Nodes;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>
/// 相手の打ちより先に届く技だけを始める（<see cref="SwordDefense.Beat"/>、docs/WEAPON_DEFENSE.md §37）: 比べるのは、踏み込みと詰める歩きを含めた自分の最初の打ちが着くまでの時間と、
/// 相手の型に残っている次の打ちが着くまでの時間だけ。
/// </summary>
[TestClass]
public sealed class BeatTests
{
    private static FighterCharacter Jin(float beat)
    {
        var jin = CharacterRoster.Get("jin");
        var education = jin.Education;
        var bot = (JsonObject)(education.WeaponBot?.DeepClone() ?? new JsonObject());
        EducationResolver.Merge(bot, new JsonObject { ["Defense"] = new JsonObject { ["KnowForms"] = true, ["Beat"] = beat } });
        return jin with { Education = education with { WeaponBot = bot } };
    }

    /// <summary>型がよく読める相手（鉄の剣の edgar）と 20 秒ずつ。種ごとに独立なので並べて回す。</summary>
    private static SwordsmanBot[] Fight(float beat, int seeds, Action<SwordsmanBot>? step = null) =>
        [.. Enumerable.Range(1, seeds).AsParallel().AsOrdered().WithDegreeOfParallelism(3).Select(seed =>
        {
            using var game = new BoxingGame(seed: seed, corners: CharacterBout.For(Jin(beat), CharacterRoster.Get("edgar"), seed));
            SwordsmanBot? bot = null;
            for (var i = 0; i < 20 * 60 && !game.Player.IsDead && !game.Cpu.IsDead; i++)
            {
                game.Step(default, 1f / 60f);
                bot = (game.PlayerControl is DisarmedFallback d ? d.Armed : game.PlayerControl) as SwordsmanBot;
                if (bot is not null)
                {
                    step?.Invoke(bot);
                }
            }

            return bot!;
        })];

    [TestMethod]
    public void TheMarginIsOffByDefault_AndRangeChecked()
    {
        Assert.AreEqual(0f, new SwordDefense().Beat, "既定 0 = 旧");
        Assert.Throws<ArgumentOutOfRangeException>(() => (new SwordDefense() with { Beat = -0.1f }).Validated());
    }

    [TestMethod]
    [TestCategory("slow")]
    public void EveryTechniqueStartsWithTimeToLandFirst()
    {
        const float Beat = 0.1f;
        var old = Fight(0f, 3).SelectMany(b => b.UsedLead).ToList();
        var bots = Fight(Beat, 3);
        var leads = bots.SelectMany(b => b.UsedLead).ToList();
        Console.WriteLine($"旧: 始めた技 {old.Count}、読めた {old.Count(float.IsFinite)}、余裕 {string.Join(' ', old.Where(float.IsFinite).Select(l => FormattableString.Invariant($"{l:0.00}")))}");
        Console.WriteLine($"Beat: 始めた技 {leads.Count}、読めた {leads.Count(float.IsFinite)}、待った歩 {bots.Sum(b => b.Withheld)}、選び直し {bots.Sum(b => b.Replanned)}");
        Assert.IsTrue(old.Any(l => l < 0f), "前提: 切っていれば、相手の刃の方が先に着く時にも始めている");
        Assert.IsTrue(leads.Count > 0, "待つだけにならず、技を出している");
        Assert.IsTrue(leads.All(l => l >= Beat - 1e-4f), $"始めた技の余裕の最小 {leads.Min():0.000} s");
        Assert.IsTrue(bots.Sum(b => b.Withheld) > 0, "間に合わない時は待っている");
    }

    [TestMethod]
    [TestCategory("slow")]
    public void TheSoonestStrike_IsNeverLaterThanAtThePresentPace()
    {
        var (read, slower) = (0, 0);
        Fight(0f, 1, bot =>
        {
            if (bot.Reader is { Cue: not null } reader && float.IsFinite(reader.NextStrike()))
            {
                read++;
                slower += reader.NextStrike() > reader.SoonestStrike() + 0.05f ? 1 : 0;
                Assert.IsTrue(reader.SoonestStrike() <= reader.NextStrike() + 1e-4f, $"いちばん早ければ {reader.SoonestStrike():0.000} s・今の進みなら {reader.NextStrike():0.000} s");
            }
        });
        Assert.IsTrue(slower > 0, $"時計が遅い歩がある（読めた {read} 歩）");
    }

    [TestMethod]
    [TestCategory("slow")]
    public void TheArrivalEstimate_NeverShrinksWithDistance()
    {
        var bot = Fight(0f, 1)[0];
        foreach (var technique in bot.Pool)
        {
            var previous = 0f;
            for (var distance = 0.6f; distance < 3.5f; distance += 0.1f)
            {
                var arrival = bot.ArrivalFrom(technique, distance);
                Assert.IsTrue(arrival >= previous - 1e-4f, $"{technique.Name}: {distance:0.0} m で {arrival:0.000} s（手前では {previous:0.000} s）");
                previous = arrival;
            }
        }
    }
}
