using System.Numerics;
using System.Text.Json.Nodes;
using MiniRing.Arena;
using MiniRing.Arena.Ranking;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.FighterKit;
using MiniRing.Replay;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>構えの違う剣士と二刀流（2026-12-29）: 技は自分の構えから始まって戻る・左手の 2 本目を持ち、見え、記録に残る・団体が渡す・開始線から流れない。</summary>
[TestClass]
public sealed class StanceStyleTests
{
    private const string TwoSwords = "shun-nikaido";
    private static readonly Organization Vkf = Organizations.Get("vkf");
    private static readonly WeaponKind Bokken = WeaponLibrary.Get("bokken").Kind;
    private static readonly WeaponKind Kodachi = WeaponLibrary.Get("bokken-kodachi").Kind;

    private static FighterCharacter Ranked(string id) => RankedPool.Find(id)!;

    private static BoxingCorners Corners(string red, string blue, int seed)
    {
        var (r, b, division) = OrgBouts.Enter(Vkf, Ranked(red), Ranked(blue));
        return TvShowRules.Stage(CharacterBout.For(r, b, seed), Vkf.In(division));
    }

    /// <summary>自分の構えから出す選手の技は、始めと終わりがその構え。教科書の構えの選手の技は今までどおり教科書の構え。</summary>
    [TestMethod]
    [DataRow("tsuyoshi-iwaki")]
    [DataRow("ren-kazama")]
    [DataRow("daichi-domon")]
    [DataRow("toru-nagase")]
    [DataRow(TwoSwords)]
    [DataRow("wataru-ninomiya")]
    public void AMoveStartsFromAndReturnsToTheFightersOwnStance(string id)
    {
        var c = Ranked(id);
        var style = c.WeaponStyle!;
        var weapon = c.Weapon!.Value;
        var stance = FormSwordsman.StanceGuard(weapon, style, c.OneHanded, c.OffWeapon)!.Value;
        var book = FormSwordsman.Guard(weapon, c.OneHanded);
        Assert.IsLessThan(0.8f, Vector3.Dot(stance.Blade, book.Blade) - Vector3.Distance(stance.Right, book.Right), "手の位置と刀の向きが、中段から目で見えるほど離れている");
        foreach (var move in style.FlowMoves!.Values)
        {
            var form = FormSwordsman.BuildFlow(weapon, move, c.OneHanded, stance);
            foreach (var end in new[] { form.Frames[0], form.Frames[^1] })
            {
                Assert.IsLessThan(0.05f, Vector3.Distance(end.Right, stance.Right), $"{move.Id}: 右手");
                Assert.IsGreaterThan(0.99f, Vector3.Dot(end.Blade, stance.Blade), $"{move.Id}: 刀の向き");
                Assert.IsLessThan(0.05f, Vector3.Distance(end.Left, stance.Left), $"{move.Id}: 左手");
            }
        }

        Assert.IsNull(FormSwordsman.StanceGuard(Bokken, style with { MovesFromStance = false }, false, null), "指定しなければ教科書の構えから");
    }

    /// <summary>開始線で構えて待つ間、どの構えでも足で立ち位置を保つ（上段・下段の選手が流れて場外へ出ていた）。</summary>
    [TestMethod]
    [TestCategory("slow")]
    [DataRow("tsuyoshi-iwaki")]
    [DataRow("daichi-domon")]
    [DataRow(TwoSwords)]
    [DataRow("wataru-ninomiya")]
    public void AFighterStaysAtTheLineWhileWaiting(string id)
    {
        using var game = new BoxingGame(seed: 1, corners: Corners(id, "dongwook-park", 1), rules: TvShowRules.Rules(1, 10f, Vkf));
        var start = game.Player.PelvisPosition;
        Assert.IsTrue(game.InIntro);
        for (var i = 0; i < 240 * 5 && game.InIntro; i++)
        {
            game.Step(default, 1f / 240f);
        }

        var moved = game.Player.PelvisPosition - start;
        moved.Y = 0f;
        Assert.IsLessThan(0.5f, moved.Length());
    }

    /// <summary>二刀の選手は左手に小太刀を持って始め、相手には 2 本の刃が見え、自分の主の武器は右手の太刀のまま。</summary>
    [TestMethod]
    public void TheTwoSwordFighterHoldsAndShowsBothSwords()
    {
        var corners = Corners(TwoSwords, "dongwook-park", 1);
        Assert.AreEqual(Bokken, corners.PlayerWeapon);
        Assert.AreEqual(Kodachi, corners.PlayerOffWeapon);
        Assert.IsFalse(corners.PlayerTwoHanded);
        Assert.IsNull(corners.CpuOffWeapon);

        using var game = new BoxingGame(seed: 1, corners: corners);
        game.Step(default, 1f / 240f);
        Assert.AreEqual(Bokken, game.WeaponOf(game.Player)!.Kind);
        Assert.AreEqual(Kodachi, game.OffWeaponOf(game.Player)!.Kind);
        Assert.IsNull(game.OffWeaponOf(game.Cpu));
        Assert.IsTrue(game.Player.Wields(Hand.Left) && game.Player.Wields(Hand.Right));

        var seen = game.CpuSense;
        Assert.IsTrue(seen.OpponentBlade.Present && seen.OpponentOffBlade.Present);
        Assert.AreEqual(Kodachi, seen.OpponentOffBlade.Kind);
        var own = game.PlayerSense;
        Assert.IsTrue(own.SelfOffWeapon.Held && !own.OpponentOffBlade.Present);
    }

    /// <summary>二刀を認めない団体の設定では、二刀の選手も渡された 1 本を両手で持つ。</summary>
    [TestMethod]
    public void WithoutAnOffIssueTheFighterHoldsOneSwordInTwoHands()
    {
        var strict = Vkf with { Entry = Vkf.Entry with { OffIssue = null } };
        var (red, _, _) = OrgBouts.Enter(strict, Ranked(TwoSwords), Ranked("dongwook-park"));
        Assert.IsNull(red.OffWeapon);
        Assert.IsFalse(red.OneHanded);
    }

    /// <summary>デスクトップの大会の試合でも、中継と同じく 2 本を片手ずつ持つ（太刀 1 本の両手持ちになっていた）。</summary>
    [TestMethod]
    public void TheDesktopEventAlsoGivesBothSwords()
    {
        var corners = new MiniRing.Desktop.MatchSelection(MiniRing.Desktop.MatchMode.Spectate, Ranked(TwoSwords), Ranked("dongwook-park"),
            Competition: MiniRing.Desktop.Competition.Event(Vkf)).Corners;
        Assert.AreEqual(Kodachi, corners.PlayerOffWeapon);
        Assert.IsFalse(corners.PlayerTwoHanded);
        Assert.IsNull(corners.CpuOffWeapon);
        Assert.IsTrue(corners.CpuTwoHanded);
    }

    /// <summary>左の小太刀を放すと: 立っていれば反則、倒れている間なら反則なしの「やめ」。どちらも新しい小太刀を渡されて始まる。</summary>
    [TestMethod]
    [TestCategory("slow")]
    [DataRow(false)]
    [DataRow(true)]
    public void ALostSecondSwordIsGivenBack(bool whileDown)
    {
        const float dt = 1f / 240f;
        using var game = new BoxingGame(seed: 1, corners: Corners(TwoSwords, "dongwook-park", 1), rules: TvShowRules.Rules(1, 60f, Vkf));
        bool Has() => game.OffWeaponOf(game.Player) is { } off && game.HolderOf(off) == game.Player;
        void Until(Func<bool> done, float seconds, string what)
        {
            for (var i = 0; i < seconds * 240f && !done(); i++)
            {
                game.Step(default, dt);
            }

            Assert.IsTrue(done(), what);
        }

        Until(() => !game.InIntro && Has(), 60f, "始まって、2 本持っている");
        game.Step(default, dt);
        if (whileDown)
        {
            game.Player.Knockdown(Vector3.UnitX, permanent: false);
        }

        game.LetGo(game.Player, Hand.Left, otherLetsGoToo: false);
        Assert.IsFalse(Has());
        Until(() => Has() && game.Player.State == FighterState.Standing, 40f, "小太刀が戻る");
        Assert.AreEqual(!whileDown, game.PointCalls.Any(c => c.Fighter == game.Player && c.Name == "DROP"), "落とした反則");
    }

    /// <summary>左手の武器は記録に残り、読み戻しても同じ。</summary>
    [TestMethod]
    public void TheReplayKeepsTheSecondSword()
    {
        var corners = Corners(TwoSwords, "dongwook-park", 1);
        using var game = new BoxingGame(seed: 1, corners: corners);
        using var stream = new MemoryStream();
        using (var recorder = new ReplayRecorder(stream, game, "test")) { }
        AssertKept(corners, stream);
    }

    /// <summary>二刀の試合も、記録から同じ試合が再生される（両手の指令・2 本目の武器の支給を含む）。</summary>
    [TestMethod]
    [TestCategory("slow")]
    public void ATwoSwordBoutReplaysBitForBit()
    {
        using var game = new BoxingGame(seed: 5, corners: Corners(TwoSwords, "dongwook-park", 5), rules: TvShowRules.Rules(1, 10f, Vkf));
        using var stream = new MemoryStream();
        using (var recorder = new ReplayRecorder(stream, game, "test"))
        {
            for (var i = 0; i < 240 * 25; i++)
            {
                recorder.Step(game, default, 1f / 240f);
            }
        }

        var result = ReplayPlayer.Verify(ReplayFile.Read(new MemoryStream(stream.ToArray())));
        Assert.IsTrue(result.Reproduced);
        Assert.IsGreaterThan(5, result.ChecksumsMatched);
    }

    private static void AssertKept(BoxingCorners corners, MemoryStream stream)
    {
        var back = ReplayFile.Read(new MemoryStream(stream.ToArray())).Header.Corners;
        Assert.AreEqual(corners.PlayerOffWeapon, back.PlayerOffWeapon);
        Assert.AreEqual(corners.CpuOffWeapon, back.CpuOffWeapon);
    }

    /// <summary>ファイルの 2 本目は版 3・片手持ち・片手で持てる刀剣だけ。書き出しは使うときだけ版 3。</summary>
    [TestMethod]
    public void TheSecondWeaponNeedsFormat3AndAOneHandedFighter()
    {
        FighterCharacter Read(Action<JsonObject> edit)
        {
            var node = CharacterFile.ToNode(Ranked(TwoSwords));
            node["id"] = "two-test";
            edit(node);
            return CharacterRoster.FromFiles([("two-test.json", CharacterFile.Format(node))], new HashSet<string>()).Single();
        }

        var ok = Read(_ => { });
        Assert.AreEqual(Kodachi, ok.OffWeapon);
        var written = CharacterFile.ToNode(ok);
        Assert.AreEqual(3, (int)written["format"]!);
        Assert.AreEqual(0, SchemaValidator.Fighter.Validate(CharacterFile.Format(written)).Count);
        Assert.Contains("format 3", Assert.ThrowsExactly<InvalidDataException>(() => Read(n => n["format"] = 2)).Message);
        Assert.Contains("offWeapon", Assert.ThrowsExactly<InvalidDataException>(() => Read(n => ((JsonObject)n["body"]!).Remove("oneHanded"))).Message);
        Assert.Contains("offWeapon", Assert.ThrowsExactly<InvalidDataException>(() => Read(n => n["body"]!["offWeapon"] = "staff")).Message);
    }
}
