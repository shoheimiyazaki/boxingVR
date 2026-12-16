using System.Numerics;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 技の時計の進め方（<see cref="SwingPacing"/>）: 体は目標をバネで追うので速い振りは目標から遅れ、遅れた剣が自分の体を通る。
/// 経路は変えず、体が付いてこられない間は技の時計を遅らせる（体が追えた分だけ振りが進む）。
/// </summary>
[TestClass]
public sealed class SwingPacingTests
{
    private const float Reach = 0.4789f;
    private const float Dt = 1f / 60f;

    private static readonly MotionFrame Guard = new(new Vector3(-0.2f, -0.57f, 0.78f), new Vector3(0.03f, -0.86f, 0.5f), Vector3.Normalize(new Vector3(0f, 0.6f, 0.8f)),
        Vector3.Normalize(new Vector3(0f, -0.8f, 0.6f)), Vector3.Zero, 0f, Vector3.Zero);

    private static readonly MotionTechnique Men = new("men", WeaponKind.Katana, SwordForms.Katana()[0], 1.268f);

    private static FighterSense Sense(WeaponSense weapon)
    {
        var at = RingLayout.Boxing.Center with { Y = 2.817f };
        var chest = at + new Vector3(0f, 0f, 1.268f);
        return HeldSword.With(new(new BodyFrame(at, 0f), Reach, chest with { Y = 3.099f }, chest, OpponentAlive: true,
            OpponentLeft: new GloveSense(chest + new Vector3(0.0845f, 0.0563f, -0.2254f), Vector3.Zero),
            OpponentRight: new GloveSense(chest + new Vector3(-0.0845f, 0.0563f, -0.2254f), Vector3.Zero),
            OpponentBody: new BodySense(chest + new Vector3(0.1408f, 0.0845f, 0f), chest + new Vector3(-0.1408f, 0.0845f, 0f), chest - new Vector3(0f, 0.4225f, 0f)),
            SelfArmed: true, SelfWeapon: weapon));
    }

    /// <summary>技を出し始めてから出し終える（か捨てる）までの読みの回数と、終わる直前の技の進み・刃が止められて捨てた数。</summary>
    private static (int Steps, float Progress, int Stalls) Run(SwingPacing? pacing, WeaponSense weapon)
    {
        var bot = new SwordsmanBot([Men], Guard, seed: 1, rate: 1.055f, exact: true) { Pacing = pacing };
        var sense = Sense(weapon);
        for (var i = 0; i < 34 && bot.Current is null; i++)
        {
            _ = bot.Read(sense, Dt);
        }

        Assert.IsNotNull(bot.Current, "the swordsman starts the technique");
        var steps = 0;
        var progress = 0f;
        while (bot.Current is not null && steps < 3357)
        {
            progress = bot.TechniqueProgress;
            _ = bot.Read(sense, Dt);
            steps++;
        }

        return (steps, progress, bot.Stalls);
    }

    private static int Steps(SwingPacing? pacing, WeaponSense weapon) => Run(pacing, weapon).Steps;

    [TestMethod]
    public void TheClockRunsAtFullSpeed_WhenTheBodyIsOnTarget_AndHalfSpeedAtTheSlack()
    {
        var pacing = new SwingPacing(GripSlack: 0.25f, AngleSlack: 0.6f, Floor: 0.15f);
        Assert.AreEqual(1f, pacing.Gate(0f, 0f), 1e-6f);
        Assert.AreEqual(0.5f, pacing.Gate(0.25f, 0f), 1e-6f);
        Assert.AreEqual(0.5f, pacing.Gate(0f, 0.6f), 1e-6f);
    }

    [TestMethod]
    public void TheClock_SlowsAsTheBodyFallsBehind_ButNeverStops()
    {
        var pacing = new SwingPacing();
        var last = 1f;
        foreach (var error in new[] { 0f, 0.1f, 0.25f, 0.5f, 1f, 3f })
        {
            var gate = pacing.Gate(error, 0f);
            Assert.IsLessThanOrEqualTo(last, gate, "the farther behind, the slower");
            last = gate;
        }

        Assert.AreEqual(pacing.Floor, pacing.Gate(100f, 100f), 1e-6f, "the swing is never held still");
    }

    [TestMethod]
    public void ABladeHeldStillFarFromItsTarget_IsWaitedForAboutOneFormLength_ThenGivenUp()
    {
        // 握りが体から遠く離れた所で動かない（何かに止められて目標へ近づけない）剣。
        var stuck = new WeaponSense(true, 1.127f, 1.127f, new Vector3(1.690f, 4.507f, 0.5634f), Vector3.UnitY);
        var free = Run(null, stuck);
        var paced = Run(new SwingPacing(), stuck);
        Assert.AreEqual(0, free.Stalls, "without the clock nothing waits, so nothing is given up");
        Assert.IsGreaterThan(free.Steps, paced.Steps, "the clock waits for the body");
        Assert.IsLessThan(free.Steps * 1.5f, paced.Steps, "but a blade that does not move toward its target is not waited for much longer than the form itself");
        Assert.AreEqual(1, paced.Stalls, "the stuck technique is given up");
        Assert.IsLessThan(0.5f, paced.Progress, "before its path drives the blade through whatever holds it");
    }

    [TestMethod]
    public void TheLagThatSlowsTheClock_IsTheLagTheStallIsMeasuredIn()
    {
        var pacing = new SwingPacing();
        foreach (var (grip, angle) in new[] { (0f, 0f), (0.1f, 0.9f), (0.5f, 0.2f), (2f, 3f) })
        {
            var lag = pacing.Lag(grip, angle);
            Assert.AreEqual(MathF.Max(pacing.Floor, 1f / (1f + (lag * lag))), pacing.Gate(grip, angle), 1e-6f);
        }
    }

    [TestMethod]
    public void WithoutASwordInHand_PacingChangesNothing()
    {
        Assert.AreEqual(Steps(null, default), Steps(new SwingPacing(), default));
    }
}
