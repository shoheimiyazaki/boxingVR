using System.Numerics;
using Aigis.Foundation.Voxels;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Materials;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 多足の狩り手（2026-12-23、docs/BOT_PDCA.md「多足の狩りを攻撃的に」）: 自分の振りで自分の腕がちぎれない・大型の高さと歩き・攻めの教育の口が、
/// 物理の動き（近づいた距離・刃の高さ）として出ていること。
/// </summary>
[TestClass]
public sealed class MultiLegHuntTests
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    public void AlienFlesh_BearsTheStressItsOwnMusclePulls_AndCutsLikeHumanFlesh()
    {
        var human = BoxerAnatomy.Palette;
        var alien = AlienAnatomy.Palette;
        var ratio = TissuePhysiology.Alien.MuscleStress / TissuePhysiology.Human.MuscleStress;
        foreach (var cell in new[] { BoxerAnatomy.Skin, BoxerAnatomy.Muscle })
        {
            var (h, a) = (human[cell].MechanicsOrDefault, alien[cell].MechanicsOrDefault);
            Assert.AreEqual(VoxelTissue.Flesh, alien[cell].Tissue);
            Assert.AreEqual(ratio * (h.Rupture ?? h.Strength), a.Rupture!.Value, 1f, "引っぱりに耐える応力は、筋の応力と同じ比");
            Assert.AreEqual(h.Strength, a.Strength, "刃・打撃への強さは人と同じ");
        }
    }

    [TestMethod]
    public void AlienFlesh_KeepsItsTearRatio_WhenTheTissueConditionIsApplied()
    {
        var weak = new TissueCondition { Muscle = MaterialFactors.Identity with { Strength = 0.8f } };
        var (human, alien) = (BoxerAnatomy.Conditioned(BoxerAnatomy.Palette, weak)[BoxerAnatomy.Muscle].MechanicsOrDefault,
            BoxerAnatomy.Conditioned(AlienAnatomy.Palette, weak)[BoxerAnatomy.Muscle].MechanicsOrDefault);
        Assert.AreEqual(TissuePhysiology.Alien.MuscleStress, (alien.Rupture ?? alien.Strength) / (human.Rupture ?? human.Strength), 0.01f);
        Assert.AreEqual(human.Strength, alien.Strength);
    }

    [TestMethod]
    [TestCategory("slow")]
    [DataRow("galva")]
    [DataRow("orgud")]
    public void Swinging_NeverTearsItsOwnHealthyArms(string id)
    {
        using var game = CreateGame(id, gap: 2.8f);
        var bot = new BoxerBot(CharacterRoster.Get(id).Style, seed: 5);
        for (var i = 0; i < 240 * 8; i++)
        {
            Step(game, bot.Read(game.PlayerSense, Dt));
            Assert.IsFalse(game.RecentSevers.Any(s => s.Victim == game.Player), $"{id}: 打たれていないのに腕が落ちた（{i * Dt:0.00} s）");
        }

        Assert.IsGreaterThan(2, bot.Stats.Combos.GetValueOrDefault("claw-sweep"), "振っていること");
    }

    [TestMethod]
    [TestCategory("slow")]
    public void Orgud_StandsAboutTwoPointThreeMetresTall_AndWalksWithoutFalling()
    {
        using var game = CreateGame("orgud", gap: 3.2f);
        var f = game.Player;
        for (var i = 0; i < 360; i++)
        {
            Step(game, Guard(f));
        }

        var top = f.HeadPosition.Y + f.HalfExtents.Head.Y - BoxingGame.RingSurfaceHeight;
        Assert.IsTrue(top is > 2.1f and < 2.5f, $"いちばん高い所（頭）{top:0.00} m");
        Assert.AreEqual(6, f.AllParts.Count(p => f.KindOf(p) == BodyPartKind.Toe));
        var start = f.PelvisPosition;
        var low = start.Y;
        for (var i = 0; i < 240 * 4; i++)
        {
            Step(game, Guard(f) with { MoveWorld = Vector3.UnitX });
            // 走りは速く、1 秒でロープに着く。ぶつかった瞬間の沈み（79〜85 %）は自重で潰れたのではないので、着くまでと最後の高さで見る（2026-12-24）。
            low = f.PelvisPosition.X < 2.5f || i == (240 * 4) - 1 ? MathF.Min(low, f.PelvisPosition.Y) : low;
            Assert.AreEqual(FighterState.Standing, f.State);
        }

        Assert.IsGreaterThan(0.8f, f.PelvisPosition.X - start.X, "歩いた距離");
        Assert.IsGreaterThan(0.8f * (start.Y - BoxingGame.RingSurfaceHeight), low - BoxingGame.RingSurfaceHeight, "脚が自重で潰れない");
    }

    [TestMethod]
    [TestCategory("slow")]
    public void Chase_KeepsClosingWhileTheClawSwings()
    {
        // 同じ相手・同じ種で、振っている間の「前へ歩く」指令だけが違う。届かない所から始め、体が近づいた距離を比べる。
        var still = Closed(CharacterRoster.Get("galva").Style with { KickRate = 0f, ClawChase = 0f, ClawReach = 1.2f });
        var chase = Closed(CharacterRoster.Get("galva").Style with { KickRate = 0f, ClawChase = 1f, ClawReach = 1.2f });
        Assert.IsGreaterThan(still + 0.05f, chase, $"詰めた距離 {chase:0.00} m、止まって振ると {still:0.00} m");

        static float Closed(BotStyle style)
        {
            using var game = CreateGame("galva", gap: 2.4f);
            var bot = new BoxerBot(style, seed: 5);
            var start = Gap(game);
            for (var i = 0; i < 480; i++)
            {
                Step(game, bot.Read(game.PlayerSense, Dt));
            }

            return start - Gap(game);
        }

        static float Gap(BoxingGame game) => Vector3.Distance(game.Player.PelvisPosition with { Y = 0f }, game.Cpu.PelvisPosition with { Y = 0f });
    }

    [TestMethod]
    public void Stroke_TiltsTheBladeDownContinuously_OnlyBelowTheHandsReach()
    {
        const float reach = 0.82f;
        float TipDrop(float y)
        {
            var stroke = ClawStroke.Create(Hand.Right, reach, new Vector3(0f, y, 0.9f), sweep: true);
            var at = stroke.Sample((stroke.CutStart + stroke.CutEnd) * 0.5f);
            return at.Root.Y - at.Tip.Y;
        }

        var standing = TipDrop(-0.5f * reach);
        var edge = TipDrop(-0.66f * reach);
        var justBelow = TipDrop((-0.66f * reach) - 0.01f);
        var floor = TipDrop(-1.2f * reach);
        Assert.AreEqual(standing, edge, 0.02f, "手が届く高さの狙いでは傾けない");
        Assert.AreEqual(edge, justBelow, 0.05f, "届く高さの境目で飛ばない");
        Assert.IsGreaterThan(edge + 0.2f, floor, "床の狙いへは刃先を下げる");
    }

    [TestMethod]
    [TestCategory("slow")]
    public void GroundClaws_AreUsedOnlyWhileAClawRemains()
    {
        using var game = CreateGame("galva", gap: 2.2f);
        var bot = new BoxerBot(CharacterRoster.Get("galva").Style, seed: 5);
        for (var i = 0; i < 60; i++)
        {
            Step(game, Guard(game.Player));
        }

        game.Cpu.Knockdown(Vector3.UnitZ, permanent: true);
        for (var i = 0; i < 480 && !bot.ClawsGround(game.PlayerSense); i++)
        {
            Step(game, Guard(game.Player));
        }

        Assert.IsTrue(bot.ClawsGround(game.PlayerSense), "両方の鎌があれば鎌で攻める");
        Lose(Hand.Right);
        Assert.IsTrue(bot.ClawsGround(game.PlayerSense), "片方でも残っていれば鎌で攻める");
        Assert.IsNull(game.PlayerSense.BladeGrip(Hand.Right));
        Lose(Hand.Left);
        Assert.IsFalse(bot.ClawsGround(game.PlayerSense), "両方なくしたら、踏みつけに任せる");

        void Lose(Hand hand)
        {
            GameWarmup.Sever(game, game.Player, game.Player.UpperArmId(hand), boneOnly: false);
            for (var i = 0; i < 24; i++)
            {
                Step(game, Guard(game.Player));
            }
        }
    }

    private static BoxingGame CreateGame(string id, float gap)
    {
        var c = CharacterRoster.Get(id);
        return new BoxingGame(seed: 1, corners: BotCatalog.Corners("boxer") with
        {
            PlayerBody = c.Build, PlayerWear = c.Wear, PlayerLook = c.Look, PlayerFaceSpec = c.Face,
            Ring = RingLayout.WeaponsCage with { StartGap = gap }, ExternalBlue = true, Referee = false,
        });
    }

    private static FighterCommand Guard(Fighter f) => new(Vector3.Zero, Vector3.UnitZ,
        new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false),
        new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false));

    private static void Step(BoxingGame game, FighterCommand command) =>
        game.Step(new BoxingInput(command, Blue: Guard(game.Cpu) with { FaceDirection = -Vector3.UnitZ }), Dt);
}
