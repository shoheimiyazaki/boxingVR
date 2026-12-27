using System.Numerics;
using MiniRing.Arena;
using MiniRing.Arena.Ranking;
using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>三本勝負の進み方（docs/KENDO.md）: 立っているだけの 2 人に、審判が読む打ちを 1 つずつ渡して、一本・相打ち・反則・延長の境目を確かめる。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class KendoPointsTests
{
    private const float Dt = 1f / 60f;

    private static readonly Organization Vkf = Organizations.Get("vkf");

    /// <summary>構えて立つだけで、技を出さない剣士。</summary>
    private static GuardOnly Stand(int seed)
    {
        var kind = Vkf.Entry.Issue!.Value;
        var still = WeaponCatalog.Textbook(kind) with { Defense = SwordDefense.None, TechniqueWeights = FormSwordsman.Forms(kind).ToDictionary(f => f.Name, _ => 0f) };
        return new GuardOnly(FormSwordsman.Bot(kind, seed, 0.581f, FighterTuning.Default, still));
    }

    internal static BoxingGame Bout(float seconds = 30f, int rounds = 3)
    {
        var fighters = RankedPool.Ids.Select(id => RankedPool.Find(id)!).Where(f => f.Org == "vkf").Take(2).ToList();
        var (red, blue, division) = OrgBouts.Enter(Vkf, fighters[0], fighters[1]);
        var corners = TvShowRules.Stage(VideoMaker.WithCharacters(
            MiniRing.Characters.CharacterBout.Corners(MiniRing.Characters.CharacterBout.ContenderOf(red, blue.Id), MiniRing.Characters.CharacterBout.ContenderOf(blue, red.Id), 1,
                red.Wear, blue.Wear, red.Weapon, blue.Weapon, Stand, Stand), red, blue), Vkf.In(division)) with { UseWeaponBots = false };
        return new BoxingGame(seed: 1, corners: corners, rules: TvShowRules.Rules(rounds, 10f, Vkf) with { RoundSeconds = seconds, IntroSeconds = 0f }) { PointWords = Vkf.Text.PointWords };
    }

    /// <summary>面に当たる打ち（真上から、刃筋よく、物打ちで）。</summary>
    internal static WeaponHitEvent Men(BoxingGame game, Fighter by)
    {
        var victim = by == game.Player ? game.Cpu : game.Player;
        var at = victim.HeadPosition;
        var reach = Weapon.TipOf(game.WeaponOf(by)!.Kind).X - 0.1f;
        return new WeaponHitEvent(by, victim, BodyPartKind.Head, HitZone.Head, at, 0, 14f, 5f, 0f, 0f, Swing: new Vector3(0f, -14f, 0f))
        {
            WeaponPosition = at - (Vector3.UnitX * reach), // 局所 +X が切っ先、−Y が刃: 向きは単位のまま、切っ先は +X、刃は下
            WeaponOrientation = Quaternion.Identity,
        };
    }

    internal static void Judge(BoxingGame game, params WeaponHitEvent[] hits)
    {
        game.WeaponHits.Clear();
        game.WeaponHits.AddRange(hits);
        game.CheckPoints(game.Rules!.PointRules!, Dt);
        game.WeaponHits.Clear();
    }

    private static void Run(BoxingGame game, float seconds, Func<bool>? until = null)
    {
        for (var t = 0f; t < seconds && !(until?.Invoke() ?? false); t += Dt)
        {
            game.Step(default, Dt);
        }
    }

    [TestMethod]
    public void OneStrike_IsAPoint_AfterTheMomentForAnAnswer_AndBothReturnToTheirLines()
    {
        using var game = Bout();
        Judge(game, Men(game, game.Player));
        Assert.AreEqual(0, game.PointsOf(game.Player), "相打ちの間を待つ");
        Run(game, 0.2f);
        Assert.AreEqual((1, 0), (game.PointsOf(game.Player), game.PointsOf(game.Cpu)));
        Assert.IsTrue(game.InReset);
        Assert.AreEqual("MEN", game.PointCalls[^1].Name);
    }

    [TestMethod]
    public void TwoStrikesTogether_AreNoPoint()
    {
        using var game = Bout();
        Judge(game, Men(game, game.Player));
        Judge(game, Men(game, game.Cpu));
        Run(game, 0.2f);
        Assert.AreEqual((0, 0), (game.PointsOf(game.Player), game.PointsOf(game.Cpu)));
        Assert.AreEqual("AIUCHI", game.PointCalls.Single().Name);
        Assert.IsFalse(game.InReset);
    }

    /// <summary>時計が切れる間際の一本は、開始線へ戻らずそのまま試合を終える（戻る間に負けうる・終わった試合に「始め」が出る）。</summary>
    [TestMethod]
    public void APointAtTheBell_EndsTheBoutAtOnce()
    {
        using var game = Bout(seconds: 0.5f);
        Run(game, 1f, () => game.RoundLeft < 0.04f);
        Judge(game, Men(game, game.Cpu));
        var reset = false;
        Run(game, 0.3f, () => (reset |= game.InReset) || game.MatchOver);
        Assert.IsFalse(reset);
        Assert.IsTrue(game.MatchOver);
        Assert.IsGreaterThan(game.PlayerWins, game.CpuWins);
    }

    [TestMethod]
    public void LevelScores_GoToOvertime_AndThenToADraw()
    {
        using var game = Bout(seconds: 0.2f, rounds: 2);
        Run(game, 1f, () => game.InReset);
        Assert.AreEqual(2, game.MatchRound);
        Run(game, 15f, () => game.MatchOver);
        Assert.AreEqual("DRAW", game.Decision);
        Assert.AreEqual((0, 0), (game.PlayerWins, game.CpuWins));
    }

    /// <summary>
    /// ダウンを数える間、立っている側は審判の指示で白線の外のコーナーへ下がる。それを場外の反則に取らず、立ち直ったら両者が開始線へ戻って始める
    /// （2026-12-25: 相手を 2 度倒した側が場外 2 回で、倒された側に一本を取られていた）。
    /// </summary>
    [TestMethod]
    public void WaitingOutADownIsNoFoul_AndBothReturnToTheirLinesAfterIt()
    {
        using var game = Bout();
        Run(game, 1f);
        game.Cpu.Concussion = 0.95f;
        var outside = false;
        Run(game, 25f, () => // 数え終わる（16.78 s）まで待つ
        {
            outside |= game.Counting && game.Layout.EdgeDistance(game.Player.PelvisPosition) < game.Layout.Half - game.Layout.PlayHalf;
            return game.InReset || game.RoundOver;
        });
        Assert.IsTrue(outside, "立っている側が白線の外のコーナーまで下がっていない（この試合では確かめられない）");
        Assert.IsFalse(game.PointCalls.Any(c => c.Name is "OUT" or "HANSOKU"), string.Join(", ", game.PointCalls.Select(c => c.Name)));
        Assert.AreEqual(0, game.FoulsOf(game.Player));
        Assert.IsTrue(game.InReset, $"{game.Message} lawless {game.Lawless} {game.Cpu.State}");
        Run(game, game.Rules!.PointRules!.ResetSeconds + 1f, () => !game.InReset);
        Assert.IsFalse(game.InReset || game.RoundOver, game.Message);
        foreach (var fighter in new[] { game.Player, game.Cpu })
        {
            var off = fighter.PelvisPosition - game.Layout.Center;
            Assert.AreEqual(game.Layout.StartGap * 0.5f, new Vector2(off.X, off.Z).Length(), game.Rules.CornerArrive * 2f, "開始線へ戻っていない");
        }

        Run(game, 1f);
        Assert.IsFalse(game.PointCalls.Any(c => c.Name is "OUT" or "HANSOKU"), "開始線へ戻って始めた後に反則が付いた");
    }

    /// <summary>
    /// 先行する側が倒れている間に時計が切れても、時計は救わない: 数え終えるまで待ち、起きられなければ負け、立てば（開始線へは戻らず）本数で決める
    /// （2026-12-25: 床に倒れたままの側が「TIME」で勝てた）。
    /// </summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheClockDoesNotSaveAFighterWhoIsDown(bool staysDown)
    {
        using var game = Bout(seconds: 5f); // 始めの直後に倒すので、数えている間に切れる
        Judge(game, Men(game, game.Player));
        Run(game, 0.2f);
        Run(game, 15f, () => !game.InReset);
        Assert.AreEqual((1, 0), (game.PointsOf(game.Player), game.PointsOf(game.Cpu)));
        game.Player.Concussion = 0.95f;
        var (waited, reset) = (false, false);
        Run(game, 30f, () =>
        {
            waited |= game.Counting && game.RoundLeft <= 0f;
            if (staysDown || waited)
            {
                game.Player.Concussion = staysDown ? 0.95f : 0f; // 起きる側は、時計が切れた後に気が付く
            }

            reset |= game.InReset;
            return game.MatchOver;
        });
        Assert.IsTrue(waited, "数えている間に時計が切れていない（この試合では確かめられない）");
        Assert.IsTrue(game.MatchOver, game.Message);
        Assert.IsFalse(reset, "時計が切れた後に開始線へ戻した");
        Assert.AreEqual(staysDown, game.Decision is null, game.Decision ?? game.Message);
        Assert.AreEqual(staysDown ? (0, 1) : (1, 0), (game.PlayerWins, game.CpuWins));
    }

    /// <summary>同じ歩に両者が木刀を落とせば、両者に反則。片方だけなら片方に付き、2 回で相手の一本。</summary>
    [TestMethod]
    public void Fouls_AreGivenToEveryoneWhoCommitsThem_AndTwoMakeAPoint()
    {
        using var game = Bout();
        void Drop(params Fighter[] who)
        {
            foreach (var f in who)
            {
                game.LetGo(f, BoxingGame.WeaponHand, otherLetsGoToo: true);
            }

            Judge(game);
        }

        Drop(game.Player, game.Cpu);
        Assert.AreEqual((1, 1), (game.FoulsOf(game.Player), game.FoulsOf(game.Cpu)));
        Run(game, 12f, () => !game.InReset);
        Assert.IsFalse(game.RoundOver, game.Message);

        Drop(game.Player, game.Cpu);
        Assert.AreEqual((0, 0, 0, 0), (game.FoulsOf(game.Player), game.FoulsOf(game.Cpu), game.PointsOf(game.Player), game.PointsOf(game.Cpu)), "同時なら相殺");
        Run(game, 12f, () => !game.InReset);

        Drop(game.Player);
        Run(game, 12f, () => !game.InReset);
        Drop(game.Player);
        Assert.AreEqual((0, 1), (game.PointsOf(game.Player), game.PointsOf(game.Cpu)));
        Assert.AreEqual("HANSOKU", game.PointCalls[^1].Name);
    }
}
