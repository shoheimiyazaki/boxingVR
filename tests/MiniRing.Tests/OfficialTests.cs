using System.Numerics;
using MiniRing.Arena;
using MiniRing.Arena.Ranking;
using MiniRing.Audio;
using MiniRing.Characters;
using MiniRing.Crowd;
using MiniRing.Replay;

namespace MiniRing.Tests;

/// <summary>撲刀の主審（docs/BOKUTO.md）: 物理の体で動き、旗の手の側に選手を見続け、笛と旗で試合を進め、倒れたら規則が無くなる。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class OfficialTests
{
    private const float Dt = 1f / 60f;

    private static List<OfficialCall> Run(BoxingGame game, float seconds, Func<bool>? until = null)
    {
        var calls = new List<OfficialCall>();
        for (var t = 0f; t < seconds && !(until?.Invoke() ?? false); t += Dt)
        {
            game.Step(default, Dt);
            calls.AddRange(game.RecentOfficialCalls);
        }

        return calls;
    }

    [TestMethod]
    public void TheOfficialIsAPhysicalBodyWithAFlagInEachHand()
    {
        using var game = KendoPointsTests.Bout();
        var official = game.Official!;
        Assert.IsFalse(game.AllFighters.Contains(official), "選手ではない");
        Assert.IsGreaterThan(30f, official.TotalMass, "体の質量");
        Assert.IsTrue(official.Wields(Hand.Left) && official.Wields(Hand.Right));
        Run(game, 3f);
        Assert.AreEqual(FighterState.Standing, official.State);
        Assert.IsFalse(game.Lawless);
    }

    /// <summary>どちらへ回っても、入れ替わっても、赤方は右手の側・白方は左手の側に見える所へ動き続け、間を突っ切らない。</summary>
    [TestMethod]
    public void TheOfficialKeepsRedAtTheRightHand_WhileTheyCircle()
    {
        var layout = new RingLayout(10.1f, 2.8f, ArenaShape.OpenFloor);
        var mind = new OfficialMind(2.6f, -Vector3.UnitX);
        var at = layout.Center + (OfficialMind.SideOf(Vector3.UnitZ) * 2.6f);
        var (closest, seen, good) = (float.MaxValue, 0, 0);
        for (var i = 0; i < 60 * 30; i++)
        {
            var angle = 0.8f * i * Dt; // 両者が 1 周 8 秒ほどで回る
            var half = 0.8f * new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle));
            var frame = new BodyFrame(at, 0f);
            var wish = mind.Read(new OfficialSense(frame, at, true, 0.7f, layout.Center - half, layout.Center + half, layout, false), Dt);
            at += wish.MoveWorld * CrowdBody.WalkSpeed * Dt;
            closest = MathF.Min(closest, Vector3.Distance(at with { Y = 0f }, layout.Center with { Y = 0f }));
            var right = -Vector3.Cross(Vector3.UnitY, wish.FaceDirection);
            seen++;
            good += Vector3.Dot(-half, right) > 0f ? 1 : 0;
        }

        Assert.IsGreaterThan(0.97f, (float)good / seen);
        Assert.IsGreaterThan(1.5f, closest, "両者の間へ入った");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void APoint_IsCalled_AndTheFlagOfTheScorerGoesUp(bool red)
    {
        using var game = KendoPointsTests.Bout();
        Run(game, 1.5f);
        KendoPointsTests.Judge(game, KendoPointsTests.Men(game, red ? game.Player : game.Cpu));
        var calls = Run(game, 0.9f);
        Assert.AreEqual("MEN", calls.Single(c => c.Word.Length > 0).Word);
        Assert.AreSame(red ? game.Player : game.Cpu, calls[0].For);
        var official = game.Official!;
        var (up, down) = red ? (Hand.Right, Hand.Left) : (Hand.Left, Hand.Right); // 赤旗は右手
        Assert.IsGreaterThan(official.GloveCenter(down).Y + 0.4f, official.GloveCenter(up).Y, "取った側の旗が上がっていない");
        Assert.AreEqual("NIHONME", Run(game, 12f, () => !game.InReset).Concat(Run(game, 1.5f)).Last(c => c.Word.Length > 0).Word);
    }

    [TestMethod]
    public void TheBoutStartsAndEndsWithTheVoice_AndNoBell()
    {
        using var game = KendoPointsTests.Bout();
        var bells = 0;
        var calls = Run(game, 1f, () => (bells += game.RecentBell == RoundBell.None ? 0 : 1) > 99);
        for (var i = 0; i < 2; i++)
        {
            KendoPointsTests.Judge(game, KendoPointsTests.Men(game, game.Player));
            calls.AddRange(Run(game, 14f, () => (bells += game.RecentBell == RoundBell.None ? 0 : 1) > 99 || (!game.InReset && game.PointsOf(game.Player) == i + 1)));
        }

        calls.AddRange(Run(game, 3f));
        Assert.IsTrue(game.MatchOver);
        Assert.AreEqual(0, bells);
        Assert.AreEqual("HAJIME MEN NIHONME MEN SHOBUARI", string.Join(' ', calls.Where(c => c.Word.Length > 0).Select(c => c.Word)));
        Assert.AreSame(game.Player, calls[^1].For);
    }

    /// <summary>誰にも触られずに両者を追って回るだけでは転ばない（足の幅が狭いと、横へ歩く足が体に追いつかずに 1 分で転んだ: docs/BOKUTO.md §4.5）。</summary>
    [TestMethod]
    [DataRow(0f)]
    [DataRow(2f)]
    [DataRow(4f)]
    public void TheOfficialDoesNotFallByItself_WhileFollowingThem(float phase)
    {
        using var game = KendoPointsTests.Bout(seconds: 60f);
        var angle = 0f;
        game.OfficialSight = () =>
        {
            var half = 0.8f * new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle));
            return (game.Layout.Center - half, game.Layout.Center + half);
        };
        for (var i = 0; i < 60 * 25; i++)
        {
            angle += 0.5f * (MathF.Sin((0.9f * i * Dt) + phase) >= 0f ? Dt : -Dt);
            game.Step(default, Dt);
            Assert.IsFalse(game.Lawless, $"{i * Dt:0.0} 秒で転んだ");
        }
    }

    /// <summary>主審が倒れたら、一本も「やめ」もカウントも無くなる。起き上がっても戻らない。</summary>
    [TestMethod]
    public void WhenTheOfficialGoesDown_ThereAreNoRules()
    {
        using var game = KendoPointsTests.Bout();
        Run(game, 1f);
        Assert.IsTrue(game.Referee && game.CountsDowns);
        game.Official!.Concussion = 0.95f;
        Run(game, 5f, () => game.Lawless);
        Assert.IsTrue(game.Lawless);
        Assert.IsFalse(game.Referee || game.CountsDowns);
        game.Official.Concussion = 0f;
        KendoPointsTests.Judge(game, KendoPointsTests.Men(game, game.Player));
        var calls = Run(game, 1f);
        Assert.IsEmpty(calls);
        Assert.AreEqual(0, game.PointsOf(game.Player), "規則が無いのに一本が付いた");
        Run(game, 8f, () => game.Official.State == FighterState.Standing);
        Assert.IsTrue(game.Lawless, "起き上がったら規則が戻った");

        game.Cpu.Concussion = 0.95f;
        Run(game, BoxingGame.CountSeconds + 15f, () => { game.Cpu.Concussion = 0.95f; return game.MatchOver; });
        Assert.IsTrue(game.MatchOver, "意識を失って倒れたまま 10 カウントで決まる");
        Assert.AreEqual((1, 0), (game.PlayerWins, game.CpuWins));
    }

    [TestMethod]
    public void TheSameSeed_IsTheSameBout_WithTheOfficial()
    {
        ulong Sum()
        {
            using var game = KendoPointsTests.Bout();
            Run(game, 6f);
            return game.StateChecksum();
        }

        Assert.AreEqual(Sum(), Sum());
    }

    /// <summary>主審のいるボットの試合も、記録（形式 34）からビット単位で同じに再生できる。</summary>
    [TestMethod]
    public void ABoutWithTheOfficial_ReplaysBitIdentically()
    {
        var org = Organizations.Get("vkf");
        var pool = RankedPool.Ids.Select(id => RankedPool.Find(id)!).Where(f => f.Org == "vkf").Take(2).ToList();
        var (red, blue, division) = OrgBouts.Enter(org, pool[0], pool[1]);
        using var buffer = new MemoryStream();
        using (var game = new BoxingGame(seed: 5, corners: TvShowRules.Stage(CharacterBout.For(red, blue, 5), org.In(division)), rules: TvShowRules.Rules(3, 10f, org) with { RoundSeconds = 30f, IntroSeconds = 0f }))
        using (var recorder = new ReplayRecorder(buffer, game, "test"))
        {
            for (var i = 0; i < 480; i++)
            {
                recorder.Step(game, default, Dt);
            }
        }

        var data = ReplayFile.Read(new MemoryStream(buffer.ToArray()));
        Assert.IsNotNull(data.Header.MatchSettings!.Rules!.Official, "記録に主審が残っていない");
        var result = ReplayPlayer.Verify(data);
        Assert.IsTrue(result.Reproduced, $"{result.FirstDivergence} 歩目でずれた");
    }

    [TestMethod]
    public void TheWhistleTellsTheCallsApartByLengthAndCount()
    {
        var rules = Arena.Organizations.Get("vkf").Match.Points!;
        foreach (var word in rules.Targets.Select(t => t.Name).Concat(["HAJIME", "NIHONME", "SHOBU", "ENCHO", "YAME", "IPPON"]))
        {
            Assert.IsTrue(OfficialWhistle.Blows(word) is [< 0.3f], $"{word} は短く 1 回");
            Assert.IsNotNull(OfficialWhistle.Synthesize(word));
        }

        Assert.IsTrue(OfficialWhistle.Blows("HANSOKU") is [< 0.3f, < 0.3f], "反則は 2 回");
        Assert.IsTrue(OfficialWhistle.Blows("SHOBUARI") is [> 0.8f], "終わりは長く 1 回");
        Assert.IsTrue(OfficialWhistle.Blows("HIKIWAKE") is [> 0.8f]);
        Assert.IsNull(OfficialWhistle.Synthesize("AIUCHI"), "相打ちは一本でないので吹かない");
    }
}
