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
    public void ABladeHeldStillOffThePath_IsStillGivenUp_WithALagWindow()
    {
        // 経路の上の遅れを待たない窓があっても、経路から離れて止まった剣は窓の中のどの点からも遠いので、待った分が数えられて捨てる。
        var stuck = new WeaponSense(true, 1.127f, 1.127f, new Vector3(1.690f, 4.507f, 0.5634f), Vector3.UnitY);
        var paced = Run(new SwingPacing(Lag: 0.5f), stuck);
        Assert.AreEqual(1, paced.Stalls, "the stuck technique is given up");
    }

    [TestMethod]
    public void TheLagThatSlowsTheClock_IsTheLagTheStallIsMeasuredIn()
    {
        var pacing = new SwingPacing();
        foreach (var (grip, angle) in new[] { (0f, 0f), (0.1f, 0.9f), (0.5f, 0.2f), (2f, 3f) })
        {
            var lag = pacing.Error(grip, angle);
            Assert.AreEqual(MathF.Max(pacing.Floor, 1f / (1f + (lag * lag))), pacing.Gate(grip, angle), 1e-6f);
        }
    }

    [TestMethod]
    public void WithoutASwordInHand_PacingChangesNothing()
    {
        Assert.AreEqual(Steps(null, default), Steps(new SwingPacing(), default));
    }

    /// <summary>握りが 1 秒で x を 0 → 1 へ等速で進み、剣は +Z を向いたままの経路（60 フレーム / s）。</summary>
    private static readonly SwordMotion Line = new("line", 1f / 60f,
        [.. Enumerable.Range(0, 61).Select(i => new MotionFrame(new Vector3(i / 60f, 0f, 0.5f), Vector3.Zero, Vector3.UnitZ, Vector3.UnitY, Vector3.Zero, 0f, Vector3.Zero))]);

    private static Vector3 GripAt(float t) => Line.Sample(t).Right;

    [TestMethod]
    public void BodyBehindOnThePath_DoesNotSlowTheClock_WhenWithinTheLagWindow()
    {
        var behind = GripAt(0.4f); // 目標（t = 0.5）より 0.1 秒ぶん後ろの経路の上
        var gate = new SwingPacing(Lag: 0.2f).Gate(Line, 0.5f, behind, Vector3.UnitZ);
        var without = new SwingPacing().Gate(Line, 0.5f, behind, Vector3.UnitZ);

        Assert.AreEqual(1f, gate, 1e-4f, "経路の上の遅れはバネが伸びている分で、待たない");
        Assert.IsLessThan(0.9f, without, "遅れの窓が 0 なら前と同じく待つ");
    }

    [TestMethod]
    public void WithoutALagWindow_TheGateIsTheOldOneFromTheCurrentTarget()
    {
        var pacing = new SwingPacing();
        var grip = GripAt(0.3f) + new Vector3(0f, 0.1f, 0f);
        var blade = Vector3.Normalize(new Vector3(0f, 0.3f, 1f));
        var target = Line.Sample(0.5f);
        var old = pacing.Gate(Vector3.Distance(grip, target.Right), MathF.Acos(Vector3.Dot(blade, target.Blade)));

        Assert.AreEqual(old, pacing.Gate(Line, 0.5f, grip, blade), 1e-6f);
    }

    [TestMethod]
    public void BodyOffThePath_SlowsTheClock_EvenWithTheLagWindow()
    {
        var off = GripAt(0.45f) + new Vector3(0f, 0.25f, 0f); // 経路から横へ GripSlack ぶん外れた

        Assert.AreEqual(0.5f, new SwingPacing(Lag: 0.2f).Gate(Line, 0.5f, off, Vector3.UnitZ), 1e-3f, "横へ外れた遅れは前と同じく待つ（GripSlack で 1/2）");
    }

    [TestMethod]
    public void LagBeyondTheWindow_StillSlowsTheClock()
    {
        Assert.IsLessThan(0.5f, new SwingPacing(Lag: 0.1f).Gate(Line, 0.5f, GripAt(0.1f), Vector3.UnitZ), "窓より大きい遅れは追いつきを待つ");
    }

    [TestMethod]
    public void EarlyInTheTechnique_TheWindowStopsAtTheStart()
    {
        // 型の始めから 0.1 秒（窓 0.5 秒より短い）: 始めより前の経路は無いので、始めの点に合う体は待たない、経路の外は待つ。
        var pacing = new SwingPacing(Lag: 0.5f);
        Assert.AreEqual(1f, pacing.Gate(Line, 0.1f, GripAt(0f), Vector3.UnitZ), 1e-4f);
        Assert.IsLessThan(0.5f, pacing.Gate(Line, 0.1f, GripAt(0f) - new Vector3(0.4f, 0f, 0f), Vector3.UnitZ));
    }

    [TestMethod]
    public void BladeAngleOffThePath_SlowsTheClock()
    {
        var tilted = Vector3.Normalize(new Vector3(0f, MathF.Sin(0.6f), MathF.Cos(0.6f)));
        Assert.AreEqual(0.5f, new SwingPacing(Lag: 0.2f).Gate(Line, 0.5f, GripAt(0.5f), tilted), 1e-3f, "剣の向きが AngleSlack ずれれば 1/2");
    }

    [TestMethod]
    public void TheKatanaTextbook_WaitsOnlyForLagOffThePath()
    {
        var pacing = WeaponCatalog.Textbook(WeaponKind.Katana).Pacing;
        Assert.IsNotNull(pacing);
        Assert.IsGreaterThan(0f, pacing.Lag, "刀の教科書は経路の上の遅れを待たない");
    }

    [TestMethod]
    public void ALagWindowOutOfRange_IsRejected()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => WeaponStyle.Check(new SwingPacing(Lag: 0.6f)));
    }

    [TestMethod]
    public void TheWindowAppliesOnlyBeforeAStrike_WhenLeadIsSet()
    {
        // 的を通る時刻 0.8 s、その前 0.25 s だけ経路の上の遅れを待たない。振りかぶり（0.4 s）は今の目標から測って待つ。
        var struck = Line with { Strikes = [0.8f] };
        var pacing = new SwingPacing(Lag: 0.2f, Lead: 0.25f);

        Assert.AreEqual(1f, pacing.Gate(struck, 0.7f, GripAt(0.6f), Vector3.UnitZ), 1e-4f, "斬る区間の遅れは待たない");
        Assert.IsLessThan(0.9f, pacing.Gate(struck, 0.4f, GripAt(0.3f), Vector3.UnitZ), "振りかぶりの遅れは待つ");
        Assert.IsLessThan(0.9f, pacing.Gate(Line, 0.7f, GripAt(0.6f), Vector3.UnitZ), "的の無い型は待つ");
    }

    [TestMethod]
    public void TheLeadWindow_CoversEveryStrikeAndItsEdges()
    {
        // 2 つの的（0.4・0.8 s）。窓は各打ちの前 0.1 s の両端を含み、打ちを過ぎたら今の目標から測る（振り抜きは待つ）。
        var struck = Line with { Strikes = [0.4f, 0.8f] };
        var pacing = new SwingPacing(Lag: 0.2f, Lead: 0.1f);

        Assert.AreEqual(1f, pacing.Gate(struck, 0.35f, GripAt(0.25f), Vector3.UnitZ), 1e-4f, "1 つ目の打ちの前");
        Assert.AreEqual(1f, pacing.Gate(struck, 0.8f, GripAt(0.7f), Vector3.UnitZ), 1e-4f, "2 つ目の打ちの時刻ちょうど");
        Assert.IsLessThan(0.9f, pacing.Gate(struck, 0.6f, GripAt(0.5f), Vector3.UnitZ), "打ちの間（窓の外）は待つ");
        Assert.IsLessThan(0.9f, pacing.Gate(struck, 0.85f, GripAt(0.75f), Vector3.UnitZ), "打ちを過ぎたら待つ");
    }

    [TestMethod]
    public void ALeadOutOfRange_IsRejected()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => WeaponStyle.Check(new SwingPacing(Lag: 0.5f, Lead: 1.5f)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => WeaponStyle.Check(new SwingPacing(Lag: 0.5f, Lead: -0.1f)));
    }
}
