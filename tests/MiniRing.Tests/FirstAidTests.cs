using System.Numerics;
using Aigis.Physics;
using Aigis.Physics.Voxels;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>休みの応急処置（<see cref="Fighter.FirstAid"/>）: 包帯は傷の口を押す圧力で血を減らし、添え木は折れ目を板の強さで支える。どちらも体は治さない。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class FirstAidTests
{
    private const float Dt = 1f / 240f;

    private static BoxingGame Match(Func<MatchRules, MatchRules>? change = null)
    {
        var rules = MatchRules.Tv with { RoundSeconds = 3f, Rounds = 3 };
        return new BoxingGame(seed: 1, corners: new BoxingCorners("still", _ => new StandGuard(), _ => new StandGuard()), rules: change?.Invoke(rules) ?? rules);
    }

    private static List<FirstAidEvent> PlayUntil(BoxingGame game, Func<bool> done, float limit = 60f)
    {
        var events = new List<FirstAidEvent>();
        for (var t = 0f; t < limit && !done(); t += Dt)
        {
            game.Step(default, Dt);
            events.AddRange(game.RecentFirstAid);
        }

        return events;
    }

    private static int BreakForearm(BoxingGame game, Fighter f)
    {
        var forearm = f.ForearmId(Hand.Right);
        var part = f.Voxels!.PartOf(forearm)!;
        var broken = f.Voxels.BreakBent(forearm, new VoxelBreak(0, part.Body.Grid.Dimensions.X / 2, part.DistalHigh, 2f))!;
        game.BreakBone(f, broken, 1f);
        return broken.Fragment!.Body.BodyId;
    }

    private static float Bend(BoxingGame game, int a, int b) => MathF.Acos(Math.Clamp(Vector3.Dot(
        Vector3.Transform(Vector3.UnitX, game.World.GetState(a).Orientation), Vector3.Transform(Vector3.UnitX, game.World.GetState(b).Orientation)), -1f, 1f));

    /// <summary>休みの前と後の出血の速さ。</summary>
    private static (float Before, float After, List<FirstAidEvent> Aid) BleedOverABreak(Func<Fighter, int> part, Func<MatchRules, MatchRules>? change = null)
    {
        using var game = Match(change);
        PlayUntil(game, () => game.RoundLeft < 1f);
        var f = game.Cpu;
        BleedWound.CutArtery(f, part(f), 0.6f);
        PlayUntil(game, () => game.InBreak);
        var before = f.BleedRate;
        var aid = PlayUntil(game, () => !game.InBreak);
        return (before, f.BleedRate, aid);
    }

    [TestMethod]
    public void ABandage_StopsALimb_AndOnlySlowsTheTrunk()
    {
        var bare = BleedOverABreak(f => f.Parts.LeftThigh, r => r with { BandageSeconds = 0f });
        var thigh = BleedOverABreak(f => f.Parts.LeftThigh);
        var chest = BleedOverABreak(f => f.Parts.Chest);
        Console.WriteLine($"ml/s before → after the break: thigh bare {bare.Before * 1e6f:0.0} → {bare.After * 1e6f:0.0}, bandaged {thigh.Before * 1e6f:0.0} → {thigh.After * 1e6f:0.0}; chest {chest.Before * 1e6f:0.0} → {chest.After * 1e6f:0.0}");
        Assert.IsEmpty(bare.Aid);
        Assert.IsGreaterThan(0.3f * bare.Before, bare.After, "nobody dressed it: it still bleeds");
        Assert.IsTrue(thigh.Aid is [{ Splinted: false, Part: BodyPartKind.Thigh }], "one bandage on the thigh");
        Assert.AreEqual(0f, thigh.After, "the pressure of the bandage is above the pressure in the artery");
        Assert.IsTrue(chest.Aid.Count > 0 && chest.After > 0f && chest.After < chest.Before, "the chest cannot be squeezed hard enough");
    }

    [TestMethod]
    public void AFreshWound_BleedsUnderAnOldBandage()
    {
        using var game = Match();
        var f = game.Cpu;
        BleedWound.CutArtery(f, f.Parts.LeftThigh, 1f); // 断たれきった動脈は縮んで、口が管の断面より細い
        PlayUntil(game, () => game.MatchRound == 2);
        Assert.AreEqual(0f, f.BleedRate);
        var leg = f.Voxels!.PartOf(f.Parts.LeftThigh)!;
        f.Puncture(leg, BoxerAnatomy.Artery, Vasculature.Of(f.Voxels!).CellsOf(leg).First(), 1e-4f, 0f); // 同じ動脈に新しい穴
        PlayUntil(game, () => false, 0.1f);
        Assert.IsGreaterThan(0f, f.BleedRate);
    }

    [TestMethod]
    public void ASplint_GivesBackAWeakArm_WithTheBoneStillBroken_AndSnapsWhenWrenched()
    {
        using var game = Match();
        PlayUntil(game, () => game.RoundLeft < 1f);
        var f = game.Cpu;
        var forearm = f.ForearmId(Hand.Right);
        var glove = f.WieldedBody(Hand.Right);
        Assert.IsNotNull(glove);
        var piece = BreakForearm(game, f);
        Assert.IsEmpty(PlayUntil(game, () => game.InBreak), "no first aid during the round");
        Assert.IsTrue(f.ArmSevered(Hand.Right));
        var aid = PlayUntil(game, () => !game.InBreak);
        Assert.IsTrue(aid is [{ Splinted: true }] && f.IsSplinted(piece));
        Assert.IsFalse(f.ArmSevered(Hand.Right), "the arm is driven again");
        Assert.AreEqual(glove, f.WieldedBody(Hand.Right), "the laced glove is still on the hand");
        Assert.IsFalse(f.Voxels!.BoneWhole(forearm) || f.IsKnit(piece), "the bone is not healed");
        var (weak, sound) = (f.ArmStrength(Hand.Right), f.ArmStrength(Hand.Left));
        PlayUntil(game, () => false, 1f);
        Assert.AreEqual(piece, f.GloveBody(Hand.Right), "the hand is on the broken-off side");
        Assert.AreEqual(1, game.World.ConstraintsBetween(piece, glove!.Value).Count(c => c == JointType.BallSocket), "so the glove is tied to that side, and a punch goes through the splint");
        Assert.IsEmpty(game.World.ConstraintsBetween(forearm, glove.Value));
        Console.WriteLine($"splinted arm {weak:0.00} of {sound:0.00}, bend {Bend(game, forearm, piece) * 57.3f:0}°");
        Assert.IsTrue(weak > 0.05f && weak < 0.9f * sound, $"{weak} of {sound}");
        Assert.IsLessThan(0.3f, Bend(game, forearm, piece), "held nearly straight");

        for (var i = 0; i < 60 && f.IsSplinted(piece); i++)
        {
            game.World.ApplyAngularImpulse(piece, Vector3.Transform(Vector3.UnitY, game.World.GetState(forearm).Orientation) * (150f * Dt));
            game.Step(default, Dt);
        }

        Assert.IsFalse(f.IsSplinted(piece), "bent past what the boards take");
        Assert.IsTrue(f.ArmSevered(Hand.Right) && f.HangsByFlesh(piece), "it hangs by the flesh again");
        PlayUntil(game, () => false, 0.5f);
        Assert.IsTrue(float.IsFinite(game.World.GetState(piece).Position.Y));
    }

    [TestMethod]
    public void ASplintedLeg_StandsAgain_WhenItsStrengthAllows()
    {
        using var game = Match();
        PlayUntil(game, () => game.RoundLeft < 1f);
        var f = game.Cpu;
        var shin = f.Voxels!.PartOf(f.Parts.LeftShin)!;
        var axis = shin.SeverAxis ?? 0;
        var n = axis == 0 ? shin.Body.Grid.Dimensions.X : axis == 1 ? shin.Body.Grid.Dimensions.Y : shin.Body.Grid.Dimensions.Z;
        var broken = f.Voxels.BreakBent(f.Parts.LeftShin, new VoxelBreak(axis, n / 2, shin.DistalHigh, 2f))!;
        game.BreakBone(f, broken, 1f);
        PlayUntil(game, () => game.InBreak);
        var hurt = f.LegShortfall;
        var aid = PlayUntil(game, () => !game.InBreak);
        Console.WriteLine($"shin: shortfall {hurt:0.00} → {f.LegShortfall:0.00} m, leg {f.LegCondition(true):0.00} / {f.LegCondition(false):0.00}, {f.State}, splints {f.Splints}");
        Assert.IsTrue(hurt > 0f && aid.Exists(a => a.Splinted));
        Assert.IsLessThan(f.LegCondition(false), f.LegCondition(true));
        Assert.AreEqual(f.LegCondition(true) >= FighterTuning.Default.StandStrength ? 0f : hurt, f.LegShortfall, 1e-3f);
    }

    [TestMethod]
    public void ASplintedUpperArm_ThatKnits_HasOneElbowMuscle_AndWhenTheSplintIsLost_TheForearmHitsTheBodyAgain()
    {
        foreach (var knits in new[] { true, false })
        {
            using var game = Match(r => r with { RegrowthSpeed = 0f });
            PlayUntil(game, () => game.RoundLeft < 1f);
            var f = game.Cpu;
            var upper = f.UpperArmId(Hand.Right);
            var part = f.Voxels!.PartOf(upper)!;
            var broken = f.Voxels.BreakBent(upper, new VoxelBreak(0, part.Body.Grid.Dimensions.X / 2, part.DistalHigh, 2f))!;
            game.BreakBone(f, broken, 1f);
            var piece = broken.Fragment!.Body.BodyId;
            PlayUntil(game, () => game.MatchRound == 2);
            Assert.IsTrue(f.IsSplinted(piece) && !f.ArmSevered(Hand.Right));
            Assert.IsFalse(game.World.IsPairCollisionEnabled(f.ForearmId(Hand.Right), f.Parts.Chest));
            if (knits)
            {
                var random = new Random(1);
                for (var i = 0; i < 400 && !f.IsKnit(piece); i++)
                {
                    f.Regrow(random, 0.014f);
                }

                Assert.IsTrue(f.IsKnit(piece));
                Assert.AreEqual(0, f.Splints, "a knit bone needs no splint");
            }

            Assert.AreEqual(1, game.World.ConstraintsBetween(piece, f.ForearmId(Hand.Right)).Count(c => c == JointType.TwistServo));
            if (!knits)
            {
                for (var i = 0; i < 400 && f.IsSplinted(piece); i++)
                {
                    game.World.ApplyAngularImpulse(piece, Vector3.Transform(Vector3.UnitY, game.World.GetState(upper).Orientation) * (300f * Dt));
                    game.Step(default, Dt);
                }

                Assert.IsFalse(f.IsSplinted(piece));
                Assert.IsTrue(game.World.IsPairCollisionEnabled(f.ForearmId(Hand.Right), f.Parts.Chest), "the hanging forearm does not pass through the chest");
                Assert.AreEqual(0, game.World.ConstraintsBetween(piece, f.ForearmId(Hand.Right)).Count(c => c == JointType.TwistServo), "and nothing drives it");
            }
        }
    }
}
