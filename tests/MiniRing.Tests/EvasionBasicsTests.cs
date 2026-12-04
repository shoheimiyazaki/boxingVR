using System.Numerics;
using Aigis.Physics;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>回避の基本動作: 腰から沈む体、外側へのスリップ、ブロックの下へ入る頭、打ち出したら直せない拳。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class EvasionBasicsTests
{
    private const float Reach = 0.5352f;
    private const float Dt = 1f / 240f;

    private static readonly DefenseMove SlipOutside = new()
    {
        Outside = true, HeadX = 0.3f, HeadY = -0.45f, Duration = 0.6714f, Rate = 15.49f, HandsUp = 1f, GloveAnchor = 1f, VsStraight = 1f,
    };

    [TestMethod]
    public void Crouch_BendsTheLegs_SoTheHeadReallyGoesDown()
    {
        using var world = new PhysicsWorld();
        world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
        var f = Fighter.Spawn(world, FighterTuning.Default, "f", Vector3.Zero, 0f);
        var idle = new FighterCommand(Vector3.Zero, f.Frame.Forward,
            new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false), new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false));
        Run(world, f, idle, 2.518f);
        var head = f.HeadPosition.Y;
        var pelvis = f.PelvisPosition.Y;

        Run(world, f, idle with { HeadOffset = new Vector3(0f, -0.6f * f.ArmReach, 0f) }, 0.5035f);

        // 以前は脚が歩きの角度のまま伸びていて、0.6 腕の長さを命じても 0.12 しか沈まなかった（回避の基本動作 B1）。
        Assert.IsGreaterThan(0.4f * f.ArmReach, head - f.HeadPosition.Y, $"head drop {(head - f.HeadPosition.Y) / f.ArmReach:0.00} R");
        // 2026-11-12: 沈み込みの最大を 0.4 → 0.28 にした（膝が床近くまで落ちてダウンと見分けにくかった）。頭は腰から折る分で下がる。
        Assert.IsGreaterThan(0.15f * f.ArmReach, pelvis - f.PelvisPosition.Y, "the hips go down, not just the head");
        Assert.AreEqual(FighterState.Standing, f.State);
    }

    [TestMethod]
    public void OutsideSlip_AgainstARightStraight_GoesToTheLeft_AndAgainstAJabToTheRight()
    {
        Assert.IsGreaterThan(0.05634f, HeadAfterCue(SlipOutside, Hand.Right, PunchKind.Straight).X, "outside the right hand = own left (+X)");
        Assert.IsLessThan(-0.05634f, HeadAfterCue(SlipOutside, Hand.Left, PunchKind.Straight).X, "outside the left hand = own right");
    }

    [TestMethod]
    public void WithoutOutside_OrAgainstHooks_TheHeadMovesAwayFromTheGlove()
    {
        Assert.IsLessThan(-0.05634f, HeadAfterCue(SlipOutside with { Outside = false }, Hand.Right, PunchKind.Straight).X, "away from the right hand");
        Assert.IsLessThan(-0.05634f, HeadAfterCue(SlipOutside with { VsHook = 1f }, Hand.Right, PunchKind.Hook).X, "the outside of a hook is where it comes from");
    }

    [TestMethod]
    public void GloveAnchor_KeepsTheGloveHeight_WhileTheHeadDropsUnderIt()
    {
        var anchored = GloveYWithHeadDropped(SlipOutside with { GloveAnchor = 1f });
        var following = GloveYWithHeadDropped(SlipOutside with { GloveAnchor = 0f });

        Assert.AreEqual(0.2817f, anchored - following, 0.02817f, "anchored gloves stay at the stance height (the head dropped 0.28 m)");
        // 腰から沈むと肩（体フレームの原点）も一緒に下がる。拳の高さはワールドで残す（レビュー指摘: 肩の高さで覚えていた）。
        Assert.AreEqual(0.2817f, GloveYWithHeadDropped(SlipOutside with { GloveAnchor = 1f }, shouldersToo: true)
            - GloveYWithHeadDropped(SlipOutside with { GloveAnchor = 0f }, shouldersToo: true), 0.02817f, "the gloves stay up when the whole body squats");
    }

    [TestMethod]
    public void KindOf_ReadsThePunchFromItsPath()
    {
        Assert.AreEqual(PunchKind.Straight, BoxerBot.KindOf(Technique.Cross));
        Assert.AreEqual(PunchKind.Straight, BoxerBot.KindOf(Technique.Jab));
        Assert.AreEqual(PunchKind.Hook, BoxerBot.KindOf(Technique.LeadHook));
        Assert.AreEqual(PunchKind.Uppercut, BoxerBot.KindOf(Technique.RearUppercut));
        Assert.AreEqual(PunchKind.Body, BoxerBot.KindOf(Technique.BodyJab));
    }

    [TestMethod]
    public void GuardHeight_CanGoAboveTheChin_UpToEyeLevel()
    {
        Assert.AreEqual(1.3f, (BotCatalog.Boxer with { GuardHeight = 1.3f }).Validated().GuardHeight);
        Assert.AreEqual(BotStyle.MaxGuardHeight, (BotCatalog.Boxer with { GuardHeight = 9f }).Validated().GuardHeight);

        var bot = new BoxerBot(BotCatalog.Boxer with { GuardHeight = 1.5f }, 1);
        var low = new BoxerBot(BotCatalog.Boxer with { GuardHeight = 1f }, 1);
        var head = new Vector3(0f, 0.3f * Reach, 0f);
        Assert.IsGreaterThan(low.Guard(Hand.Right, Reach, head).Y, bot.Guard(Hand.Right, Reach, head).Y);
    }

    [TestMethod]
    [Ignore("摩擦をクーロンの法則にした（BodyVersion 116）あと、グローブ・前腕の摩擦が未調整の世界の既定 1.0 のままなので、拳が相手のグローブをこすって頭に届かない（前腕の摩擦 0.3 なら当たる）。docs/DEBT.md「グローブ・前腕の摩擦が未調整」。")]
    public void Punches_AreAimedWhenThrown_SoAnEarlySlipBeatsThem()
    {
        // 以前は拳が当たるまで頭を追い直していて、合図と同時に回避を始めても頭に当たった（回避の基本動作 B2）。
        // 右ストレートは外側（打つ腕の肩の側）から来るので、内側へ横下に外すのがいちばん近い（基本動作編 B10）。
        var inside = new DefenseMove { HeadX = 0.5f, HeadY = -0.5f, HeadZ = -0.2f, Step = 1f, Duration = 0.5035f, Rate = 35.75f, HandsUp = 0.3f, VsStraight = 1f };
        var book = DefenseBook.Default.With(Defense.Duck, inside);
        // 相手は打つ前に溜める（狙いは溜めの始めに決まる）。溜めの始めに外せば、拳は頭のあった所を通る（予測編 P2）。
        // 狙いの確定時点の検証なので、疲労による手数減と回避出力の低下は対照から除く。
        static void KeepFresh(BoxingGame game, BoxerBot _)
        {
            game.Player.Stamina = 1f;
            game.Cpu.Stamina = 1f;
        }

        // 同じ種で初撃だけを比較し、ダウンまでの手数に測定を依存させない。
        // 2026-11-27（物理 106 仮）: 3.6 → 3.3 秒。種 1 の外す試しで、2 発目が 3.3〜3.6 秒の間に出るようになった（初撃だけを見る窓）。3.0・3.3 秒では物理 105 と 106 で
        // 拳の数・頭へ当たった割合（外さない 100%・外す 0%）が同じ（UprightSeedProbe.SlipWindow）。
        // 2026-11-27（基準の体）: 3.3 → 3.6 秒（元に戻した）。基準の体では初撃の守りの勘定（Defenses = 回避を出した回数）が 3.4〜3.5 秒の間に付き、3.3・3.4 秒では
        // 外した 1 発が数えられなかった（回避は成功していて頭への命中は 0）。3.5〜3.8 秒は 8 種とも拳 1 発・回避 1 回・外す 0% 対 外さない 100%で、2 発目は 4.0 秒から。
        // 2026-11-28（体の版 108・LogicVersion 78）: 3.6 → 3.4 秒。種 1 の外す試しで 2 発目が 3.4〜3.5 秒の間に出るようになった。3.4 秒では 8 種とも拳 1 発で、守りの勘定も付く。
        // 窓の時刻で初撃を切り出す判定は、拳の出る時刻が変わるたびに縁に来る（初撃だけを数える道具が DefenseDrill に無い。残り）。
        const float FirstPunchWindowSeconds = 3.4f;
        var seeds = Enumerable.Range(1, 8).ToArray();
        var openRuns = new PunchDrillResult[seeds.Length];
        var slippedRuns = new PunchDrillResult[seeds.Length];
        Parallel.For(0, seeds.Length, i =>
        {
            openRuns[i] = DefenseDrill.Punch("2", Defense.Duck, DefenseDrill.Defender(book, defend: false, counters: false), seed: seeds[i], seconds: FirstPunchWindowSeconds, telegraph: 0.1343f, observe: KeepFresh);
            slippedRuns[i] = DefenseDrill.Punch("2", Defense.Duck, DefenseDrill.Defender(book, defend: true, counters: false), seed: seeds[i], seconds: FirstPunchWindowSeconds, cue: 0f, telegraph: 0.1343f, observe: KeepFresh);
        });
        Assert.IsTrue(openRuns.All(r => r.Punches == 1), $"each open trial records one punch: {string.Join(",", openRuns.Select(r => r.Punches))}");
        Assert.IsTrue(slippedRuns.All(r => r.Punches == 1), $"each slip trial records one punch: {string.Join(",", slippedRuns.Select(r => r.Punches))}");
        Assert.IsGreaterThan(0, slippedRuns.Sum(r => r.Defenses));
        static float HeadShare(PunchDrillResult[] runs) => runs.Sum(r => r.HeadHits + r.OpenHeadHits) / (float)runs.Sum(r => r.Punches);
        var openHead = HeadShare(openRuns);
        var slippedHead = HeadShare(slippedRuns);
        var slippedEvade = 1f - (slippedRuns.Sum(r => r.Failed) / (float)slippedRuns.Sum(r => r.Defenses));
        Console.WriteLine($"open {openRuns.Sum(r => r.Punches)} punches head {openHead:P0}, slipped head {slippedHead:P0} evade {slippedEvade:P0}; punches per seed {string.Join(",", openRuns.Select(r => r.Punches))}");

        Assert.IsGreaterThan(0.4f, openHead, "standing still, the right straight lands on a large share (arm-only punches that arrive slower than about 1 m/s count as a touch)");
        Assert.IsLessThanOrEqualTo(0.5f * openHead, slippedHead, "and slipping as it is thrown makes it far less likely");
        Assert.IsLessThan(0.6f, slippedHead, "slipping as it is thrown, the head is often missed");
        Assert.IsGreaterThan(0.3f, slippedEvade, "and the punch passes without touching anything");
    }

    /// <summary>合図（相手の拳と種類）で守りを始め、何度か読んだ後の頭の指令（体フレーム、相手は正面）。</summary>
    private static Vector3 HeadAfterCue(DefenseMove move, Hand opponentHand, PunchKind kind)
    {
        var bot = new BoxerBot(BotCatalog.Boxer with { Attacks = false, Defenses = DefenseBook.Default.With(Defense.Duck, move) }, 1, Defense.Duck);
        var sense = Facing(new Vector3(0f, 2.986f, 0.02817f));
        bot.Read(sense, Dt);
        bot.Cue(opponentHand, kind);
        var command = default(FighterCommand);
        for (var i = 0; i < 50; i++)
        {
            command = bot.Read(sense, Dt);
        }

        return command.HeadOffset;
    }

    /// <summary>守りを始めた後、頭が 0.28 m 下がったとき（<paramref name="shouldersToo"/> なら肩も）の左の拳の目標の高さ（体フレーム）。</summary>
    private static float GloveYWithHeadDropped(DefenseMove move, bool shouldersToo = false)
    {
        var bot = new BoxerBot(BotCatalog.Boxer with { Attacks = false, Defenses = DefenseBook.Default.With(Defense.Duck, move) }, 1, Defense.Duck);
        bot.Read(Facing(new Vector3(0f, 2.986f, 0.02817f)), Dt);
        bot.Cue(Hand.Right, PunchKind.Straight);
        return bot.Read(Facing(new Vector3(0f, 2.704f, 0.02817f), shouldersToo ? 2.535f : 2.817f), Dt).Left.TargetLocal.Y;
    }

    /// <summary>肩の高さ <paramref name="shoulderY"/> で +Z を向いた自分と、正面で構えたまま動かない相手。</summary>
    private static FighterSense Facing(Vector3 selfHead, float shoulderY = 2.817f) => new(new BodyFrame(new Vector3(0f, shoulderY, 0f), 0f), Reach,
        OpponentHead: new Vector3(0f, 2.986f, 0.6761f), OpponentChest: new Vector3(0f, 2.761f, 0.6761f), OpponentAlive: true,
        SelfHead: selfHead,
        OpponentLeft: new GloveSense(new Vector3(-0.08451f, 2.817f, 0.3944f), Vector3.Zero),
        OpponentRight: new GloveSense(new Vector3(0.08451f, 2.817f, 0.4789f), Vector3.Zero));

    private static void Run(PhysicsWorld world, Fighter fighter, FighterCommand command, float seconds)
    {
        for (var i = 0; i < (int)(seconds / Dt); i++)
        {
            fighter.ApplyControl(command, Dt);
            world.Step(Dt);
        }
    }
}
