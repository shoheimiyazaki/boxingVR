using System.Text.RegularExpressions;
using MiniRing.Arena;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// テストの動画の画面（<see cref="TestVideoHud"/>）は描くだけで、試合を変えない（CLAUDE.md §1.6）: 同じ種の試合を、新しい画面と前の画面で
/// 描かずに回し（<c>render: false</c> でも画面の中身は毎コマ作る）、終わりのチェックサムが一致することを確かめる。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed partial class TestVideoHudTests
{
    [TestMethod]
    [DataRow(false, DisplayName = "拳どうし")]
    [DataRow(true, DisplayName = "刀（jin）対 素手（albert）: 武器の当たり・骨折・傷の図を読む")]
    public void TestHud_DoesNotChangeTheMatch(bool characters)
    {
        var withHud = FinalChecksum(testHud: true, characters);
        var without = FinalChecksum(testHud: false, characters);
        Assert.AreEqual(without, withHud, "テストの動画の画面が試合を変えた（描画が試合の状態を読む以上のことをしている）");
    }

    [TestMethod]
    public void ConsciousNote_CountsDownAConcussion_AndCrossesOutWhatWaitingCannotFix()
    {
        static ConsciousnessParts Parts(float clear, float concussion, float tissue = 1f, float supply = 1f, float toWake = 0.36f)
        {
            var line = FighterTuning.Default.KnockoutConsciousness;
            var shed = MathF.Max(0f, concussion - (clear - line));
            var wait = clear < line ? float.PositiveInfinity : shed / FighterTuning.Default.ConcussionRecoveryRate;
            return new ConsciousnessParts(Math.Clamp(clear - concussion, 0f, 1f), tissue, clear / tissue, clear, concussion, line, shed, wait,
                clear, supply, 1f, toWake, 1f, 1f, 1f, 0f, 1f, 0f, true);
        }

        Assert.IsNull(TestVideoHud.ConsciousNote(Parts(1f, 0f)), "立ち直れる線より上なら訳は出さない");

        var early = TestVideoHud.ConsciousNote(Parts(1f, 1.9f))!.Value;
        var later = TestVideoHud.ConsciousNote(Parts(1f, 1.5f))!.Value;
        Assert.IsFalse(early.Hopeless, "脳しんとうは待てば抜ける");
        Assert.AreNotEqual(early.Text, later.Text, "脳しんとうが抜けるにつれ、立てるまでの秒が減っていく");

        Assert.IsTrue(TestVideoHud.ConsciousNote(Parts(0f, 0f, supply: 0.1f))!.Value.Hopeless, "脳へ届く酸素が戻すのに要る量より少なければ ✕");
        Assert.IsFalse(TestVideoHud.ConsciousNote(Parts(0.1f, 0f, supply: 0.8f))!.Value.Hopeless, "届く酸素が足りていれば、蓄えは戻っていく（✕ にしない）");
        Assert.IsTrue(TestVideoHud.ConsciousNote(Parts(0.2f, 0f, tissue: 0.2f))!.Value.Hopeless, "脳の組織が線より下なら ✕");
    }

    [TestMethod]
    public void Ledger_CountsHitsAndOwnsWoundsOnlyFromEvents()
    {
        using var game = new BoxingGame(seed: 5, corners: new BoxingCorners("swarmer",
            s => new BoxerBot(BotCatalog.Swarmer, s), s => new BoxerBot(BotCatalog.Champion, s)));
        var ledger = new TestHudLedger(15f, "赤", "青");
        var hits = 0;
        for (var i = 0; i < 240 * 6; i++)
        {
            game.Step(default, 1f / 240f);
            hits += game.RecentHits.Count + game.WeaponHits.Count;
            ledger.Observe(game, i / 240f);
        }

        Assert.IsTrue(hits > 0, "6 秒で当たりが出る組み合わせ");
        Assert.AreEqual(hits, ledger.RedHits + ledger.BlueHits, "当てた数は試合の当たりの出来事の数と同じ");
        Assert.AreEqual(hits, ledger.Marks.Count, "当たりの印は当たりごとに 1 つ");
        Assert.IsTrue(ledger.Events.All(e => e.Time >= 0f), "出来事の時刻は試合の秒");
    }

    private static string FinalChecksum(bool testHud, bool characters)
    {
        var path = Path.Combine(Path.GetTempPath(), $"testhud_{Guid.NewGuid():N}.mp4");
        var log = new StringWriter();
        try
        {
            var maker = new VideoMaker(640, 360, 30, hitSounds: false, render: false) { TestHud = testHud };
            if (characters)
            {
                var jin = MiniRing.Characters.CharacterRoster.Get("jin");
                var albert = MiniRing.Characters.CharacterRoster.Get("albert");
                maker.Make(RosterLeague.ContenderOf(jin, albert.Id, null), RosterLeague.ContenderOf(albert, jin.Id, null), seed: 12023, seconds: 12f, path, log,
                    redWear: jin.Wear, blueWear: albert.Wear, redWeapon: jin.Weapon, blueWeapon: albert.Weapon, redCharacter: jin, blueCharacter: albert);
            }
            else
            {
                maker.Make(
                    new Contender("champion", s => new BoxerBot(BotCatalog.Champion, s)),
                    new Contender("swarmer", s => new BoxerBot(BotCatalog.Swarmer, s)),
                    seed: 7, seconds: 6f, path, log);
            }
        }
        finally
        {
            foreach (var file in Directory.GetFiles(Path.GetTempPath(), Path.GetFileNameWithoutExtension(path) + ".*"))
            {
                File.Delete(file);
            }
        }

        var match = ChecksumLine().Match(log.ToString());
        Assert.IsTrue(match.Success, "動画の道具が終わりのチェックサムを書く: " + log);
        return match.Groups[1].Value;
    }

    [GeneratedRegex("final checksum ([0-9a-f]{16})")]
    private static partial Regex ChecksumLine();
}
