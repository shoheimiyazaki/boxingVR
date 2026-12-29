using System.Numerics;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 武器を選ばない守り（<see cref="WeaponDefense"/>）: 相手の武器を握りから先までの線として読む・受け流す（自分の刀は自分の体から離す）・
/// 足と頭で外す、と、見て覚えた相手の届く距離（<see cref="SwordsmanBot.SeenReach"/>）。
/// </summary>
[TestClass]
public sealed class WeaponDefenseTests
{
    private const float Reach = 0.4789f;

    /// <summary>刀の構えの右手（受けの形は、ここからの動きが小さいものを選ぶ）。</summary>
    private static readonly Vector3 KatanaGuard = FormSwordsman.Guard(WeaponKind.Katana).Right;
    private static readonly MotionFrame KatanaGuardFrame = FormSwordsman.Guard(WeaponKind.Katana);

    /// <summary>
    /// 自分はリングの真ん中で +Z を向いて立つ（形は原点で書き、<see cref="Moved"/> で真ん中へ移す。足の見積もりはロープまでの距離を連続に数えるので、
    /// リングの外に立たせると前へ出るほど良く見えた）。相手は 99 cm 前、肩は 85 cm 前。
    /// </summary>
    private static FighterSense Sense(BladeSense blade, GloveSense right = default, GloveSense left = default, float shoulderZ = 0.8451f) => Moved(
        new(new BodyFrame(Vector3.Zero, 0f), Reach, new Vector3(0f, 0.2817f, 0.9859f), new Vector3(0f, 0f, 0.9859f), OpponentAlive: true,
            OpponentLeft: left, OpponentRight: right,
            SelfHead: new Vector3(0f, 0.2254f, 0f),
            OpponentBody: new BodySense(new Vector3(0.1408f, 0.1408f, shoulderZ), new Vector3(-0.1408f, 0.1408f, shoulderZ), new Vector3(0f, -0.4225f, 0.9859f)),
            OpponentBlade: blade, SelfArmed: true, Ring: RingLayout.Weapons), RingLayout.Weapons.Center);

    /// <summary>
    /// 横に寝かせた棍棒が、握りから先まで平行にこちらへ来る: 先は体の横 127 cm を通り過ぎるが、線の中ほどが胸へ当たる。
    /// </summary>
    private static FighterSense ShaftComing()
    {
        var hilt = new Vector3(0.4225f, 0.1408f, 0.7042f);
        var tip = new Vector3(-1.268f, 0.1408f, 0.7042f);
        return Sense(new BladeSense(true, hilt, tip, new Vector3(0f, 0f, -6.714f)), right: new GloveSense(hilt, new Vector3(0f, 0f, -3.357f)));
    }

    [TestMethod]
    public void TheWholeWeaponLine_IsRead_NotOnlyTheTip()
    {
        var sense = ShaftComing();
        var defense = new SwordDefense(Mode: DefenseMode.Parry);
        var threat = WeaponDefense.Read(sense, WeaponDefense.Lines(sense, watchFists: false), defense);
        Assert.IsNotNull(threat, "the middle of the shaft reaches the body even though the tip passes wide");
        Assert.IsLessThan(0.9f, threat.Value.Along, "it is the shaft, not the tip, that comes at the body");
        Assert.IsGreaterThan(0f, threat.Value.Time);
    }

    [TestMethod]
    public void AFist_IsAWeaponLineOfZeroLength()
    {
        var fist = new GloveSense(new Vector3(-0.0845f, 0.2254f, 0.6197f), new Vector3(0f, 0f, -5.035f));
        var sense = Sense(default, right: fist, shoulderZ: 0.6761f); // 拳は肩から腕の長さまでしか届かない: 肩を近くに
        var threat = WeaponDefense.Read(sense, WeaponDefense.Lines(sense, watchFists: true), new SwordDefense(Mode: DefenseMode.Parry));
        Assert.IsNotNull(threat);
        Assert.AreEqual(0f, threat.Value.Line.Length);
    }

    [TestMethod]
    public void AWeaponMovingAway_IsNotAThreat()
    {
        var hilt = new Vector3(0.4225f, 0.1408f, 0.7042f);
        var sense = Sense(new BladeSense(true, hilt, new Vector3(-1.268f, 0.1408f, 0.7042f), new Vector3(0f, 0f, 6.714f)), right: new GloveSense(hilt, new Vector3(0f, 0f, 3.357f)));
        Assert.IsNull(WeaponDefense.Read(sense, WeaponDefense.Lines(sense, watchFists: false), new SwordDefense(Mode: DefenseMode.Parry)));
    }

    [TestMethod]
    public void TheParryingBlade_CrossesTheIncomingLine_AndStaysClearOfTheOwnBody()
    {
        // 上から頭へ振り下ろされる刀。
        var hilt = new Vector3(0f, 0.7042f, 0.6197f);
        var tip = new Vector3(0f, 0.8451f, 0.1408f);
        var sense = Sense(new BladeSense(true, hilt, tip, new Vector3(0f, -5.035f, -0.8392f)), right: new GloveSense(hilt, new Vector3(0f, -1.678f, 0f)));
        var defense = new SwordDefense(Mode: DefenseMode.Parry, Deflect: 0.5f);
        var threat = WeaponDefense.Read(sense, WeaponDefense.Lines(sense, false), defense)!.Value;
        var guardBlade = Vector3.Normalize(new Vector3(0f, 0.6f, 0.8f));
        var bladeLength = 3f;
        var frame = WeaponDefense.Parry(sense, threat, defense, bladeLength, SwordForms.KatanaSpacing, guardBlade, KatanaGuard);
        var incoming = Vector3.Normalize(tip - hilt);
        Assert.IsLessThan(0.5f, MathF.Abs(Vector3.Dot(frame.Blade, incoming)), "the blade lies across the incoming line");
        Assert.IsGreaterThanOrEqualTo(0f, Vector3.Dot(frame.Blade, guardBlade), "it turns the shorter way from the guard");
        // 左手から先まで、体の線（頭から腰。腕の長さ単位）から Clearance 以上離れている（押し負けても自分を斬らない）。
        var top = new Vector3(0f, 0.2254f, 0f) / Reach;
        var bottom = new Vector3(0f, -1.2f, 0f);
        var closest = float.MaxValue;
        for (var i = 0; i <= 20; i++)
        {
            var p = Vector3.Lerp(frame.Left, frame.Right + (frame.Blade * bladeLength), i / 20f);
            closest = MathF.Min(closest, Vector3.Distance(p, WeaponDefense.ClosestOnSegment(p, top, bottom)));
        }

        Assert.IsGreaterThanOrEqualTo(defense.Clearance - 0.02f, closest);
    }

    [TestMethod]
    public void Deflecting_TiltsThePush_TowardTheOutside()
    {
        // 突きが体の右（-X）寄りへ来る: 受け流しは、来る向きの真逆より右（体の外）へ押す。
        var hilt = new Vector3(-0.1408f, 0.0f, 0.8451f);
        var tip = new Vector3(-0.1972f, 0.0f, 0.338f);
        var sense = Sense(new BladeSense(true, hilt, tip, new Vector3(0f, 0f, -5.035f)), right: new GloveSense(hilt, new Vector3(0f, 0f, -5.035f)));
        var straight = new SwordDefense(Mode: DefenseMode.Parry, Deflect: 0f);
        var threat = WeaponDefense.Read(sense, WeaponDefense.Lines(sense, false), straight)!.Value;
        foreach (var deflect in new[] { 0f, 0.9f })
        {
            var frame = WeaponDefense.Parry(sense, threat, straight with { Deflect = deflect }, 3f, SwordForms.KatanaSpacing, Vector3.UnitZ, KatanaGuard);
            // 押す向きは体の外（-X）の側で、突きの線に直角。真横（-X）そのものではない: 迎える所は体の 1.7 腕の長さ前で、そこへ届く刀は前へ向くしかなく
            // （来る刃と直角に横たえると、拳が肩から届かない）、押し合いの向きは外へ押し下げる向きになる（2026-12-15 の受けの形の式）。
            Assert.IsLessThan(0f, frame.Edge.X, $"deflect {deflect}: pushes toward the outside");
            Assert.AreEqual(0f, Vector3.Dot(frame.Edge, Vector3.Normalize(tip - hilt)), 0.02f, "the push is across the thrust line");
            var cross = MathF.Acos(MathF.Abs(Vector3.Dot(frame.Blade, Vector3.Normalize(tip - hilt))));
            Assert.IsGreaterThanOrEqualTo(straight.ParryFit.MinCross - 1e-4f, cross, "the blade crosses the thrust (not near parallel, where it would slide along)");
        }
    }

    [TestMethod]
    public void TheChosenStep_GetsTheBodyOutOfTheWay()
    {
        var sense = ShaftComing();
        var defense = new SwordDefense(Mode: DefenseMode.Step);
        var lines = WeaponDefense.Lines(sense, false);
        var (move, head) = WeaponDefense.BestStep(sense, lines, defense, walkSpeed: 1.007f, face: Vector3.UnitZ);
        Assert.IsTrue(move != Vector3.Zero || head != Vector3.Zero, "standing still is hit, so it moves");
        Assert.IsLessThanOrEqualTo(0f, Vector3.Dot(move, Vector3.UnitZ), "it does not step into the swing");
    }

    [TestMethod]
    public void Exposure_IsOrderedByHowFarTheStepTakesTheBody()
    {
        // 立ったままなら来る線の届く範囲の中にいる（受ける理由がある）。来る線から遠ざかる足ほど残る深さは小さく、近づく足ほど大きい（形からの順）。
        // 十分に遠くへ出る足では 0（刃を出さない）。
        var sense = ShaftComing();
        var defense = new SwordDefense(Mode: DefenseMode.ParryAndStep, BlockWhenExposed: true);
        var threat = WeaponDefense.Read(sense, WeaponDefense.Lines(sense, false), defense)!.Value;
        var away = Vector3.Normalize(sense.Self.Rotate(Vector3.UnitZ) * -1f);
        float At(Vector3 move, float walkSpeed) => WeaponDefense.Exposure(sense, threat, defense, move, Vector3.Zero, walkSpeed);
        var still = At(Vector3.Zero, 1.007f);
        Assert.IsGreaterThan(0f, still, "standing still, the body is inside the reach");
        Assert.IsLessThanOrEqualTo(still, At(away, 1.007f), "stepping back does not go deeper");
        Assert.IsGreaterThanOrEqualTo(still, At(-away, 1.007f), "stepping in does not get shallower");
        Assert.AreEqual(0f, At(away, 100f), 1e-6f, "a step far enough leaves the reach entirely");
        Assert.IsFalse(float.IsNaN(WeaponDefense.Exposure(sense, threat, defense with { HeadTime = 0f }, Vector3.Zero, Vector3.UnitX, 1.007f)), "no 0/0 when the head turns at once");
    }

    [TestMethod]
    public void NothingComing_NoStep()
    {
        var sense = Sense(default);
        var (move, head) = WeaponDefense.BestStep(sense, WeaponDefense.Lines(sense, true), new SwordDefense(Mode: DefenseMode.Step), 1.007f, Vector3.UnitZ);
        Assert.AreEqual(Vector3.Zero, move);
        Assert.AreEqual(Vector3.Zero, head);
    }

    [TestMethod]
    public void ANewBlowFromAnotherSide_IsParriedAfresh()
    {
        // 上からの打ちを受けた直後（守りの続く間）に、横から別の打ちが来たら、受けの構えを決め直す（最初の構えのままにしない）。
        var guard = new MotionFrame(new Vector3(-0.2f, -0.57f, 0.78f), new Vector3(0.03f, -0.86f, 0.5f), Vector3.Normalize(new Vector3(0f, 0.6f, 0.8f)),
            Vector3.Normalize(new Vector3(0f, -0.8f, 0.6f)), Vector3.Zero, 0f, Vector3.Zero);
        var bot = new SwordsmanBot([new MotionTechnique("men", WeaponKind.Katana, SwordForms.Katana()[0], 0.45f)], guard, seed: 1, rate: 1.055f,
            defense: new SwordDefense(Mode: DefenseMode.Parry, Counter: false));
        var overheadHilt = new Vector3(0f, 0.7042f, 0.6197f);
        var overhead = Sense(new BladeSense(true, overheadHilt, new Vector3(0f, 0.8451f, 0.1408f), new Vector3(0f, -5.035f, -0.8392f)), right: new GloveSense(overheadHilt, new Vector3(0f, -1.678f, 0f)));
        var first = bot.Read(overhead, 1f / 240f);
        var second = bot.Read(ShaftComing(), 1f / 240f);
        Assert.AreEqual(2, bot.Blocks);
        Assert.IsGreaterThan(0.1408f, Vector3.Distance(first.Right.TargetLocal, second.Right.TargetLocal), "the blade moves to meet the new blow");
    }

    [TestMethod]
    public void ASwordsman_RemembersHowFarTheOpponentReached()
    {
        var guard = new MotionFrame(new Vector3(-0.2f, -0.57f, 0.78f), new Vector3(0.03f, -0.86f, 0.5f), Vector3.Normalize(new Vector3(0f, 0.6f, 0.8f)),
            Vector3.Normalize(new Vector3(0f, -0.8f, 0.6f)), Vector3.Zero, 0f, Vector3.Zero);
        var bot = new SwordsmanBot([new MotionTechnique("men", WeaponKind.Katana, SwordForms.Katana()[0], 0.45f)], guard, seed: 1, rate: 1.055f,
            defense: new SwordDefense(Mode: DefenseMode.Parry));
        // 相手の胸（z = 0.986）から、こちらへ 85 cm 出た先が速く動いている。
        var hilt = new Vector3(0f, 0.1408f, 0.7042f);
        var sense = Sense(new BladeSense(true, hilt, new Vector3(0f, 0.1408f, 0.1408f), new Vector3(3.357f, 0f, 0f)), right: new GloveSense(hilt, Vector3.Zero));
        _ = bot.Read(sense, 1f / 60f);
        Assert.AreEqual(0.8451f, bot.SeenReach, 1e-4f);
        // 振っていない（遅い）先は覚えない。
        var still = new SwordsmanBot([new MotionTechnique("men", WeaponKind.Katana, SwordForms.Katana()[0], 0.45f)], guard, seed: 1, rate: 1.055f);
        _ = still.Read(sense with { OpponentBlade = sense.OpponentBlade with { TipVelocity = Vector3.Zero } }, 1f / 60f);
        Assert.AreEqual(0f, still.SeenReach);
    }

    [TestMethod]
    public void AWithheldBlock_IsMade_WhenTheSameBlowCanNoLongerBeStepped()
    {
        // 打ち始めは足で届く範囲の外へ出られる（受けない）。同じ打ちのまま相手が踏み込んで外し切れなくなったら、その歩で刃を出す
        // （受けない決めを打ちの終わりまで持ち越さない）。足で外した数は 1 つの打ちで 1 回のまま。
        var guard = new MotionFrame(new Vector3(-0.2f, -0.57f, 0.78f), new Vector3(0.03f, -0.86f, 0.5f), Vector3.Normalize(new Vector3(0f, 0.6f, 0.8f)),
            Vector3.Normalize(new Vector3(0f, -0.8f, 0.6f)), Vector3.Zero, 0f, Vector3.Zero);
        var defense = new SwordDefense(Mode: DefenseMode.ParryAndStep, BlockWhenExposed: true, Counter: false);
        var bot = new SwordsmanBot([new MotionTechnique("men", WeaponKind.Katana, SwordForms.Katana()[0], 0.45f)], guard, seed: 1, rate: 1.055f, defense: defense);
        var far = Thrust(1.55f);
        var near = Thrust(1.4f);
        Assert.AreEqual(0f, Exposure(far, defense), 1e-6f, "far: the step clears the reach");
        Assert.IsGreaterThan(0f, Exposure(near, defense), "near: the step no longer clears it");

        _ = bot.Read(far, 1f / 240f);
        Assert.AreEqual(0, bot.Blocks, "no blade while the feet can clear the blow");
        Assert.IsTrue(bot.Defending);
        _ = bot.Read(near, 1f / 240f);
        Assert.AreEqual(1, bot.Blocks, "the same blow, now cornered: the blade goes in");
        Assert.IsTrue(bot.Blocking);
        Assert.AreEqual(1, bot.Evasions, "still one evasion for one blow");
    }

    /// <summary>頭の真上から、刃が下向き <paramref name="speed"/> [m/s] で振り下ろされてくる。</summary>
    private static FighterSense Overhead(float speed)
    {
        var hilt = new Vector3(0f, 0.7042f, 0.8f);
        var tip = new Vector3(0f, 1.2f, 0.45f);
        return Sense(new BladeSense(true, hilt, tip, new Vector3(0f, -speed, -0.4f * speed)), right: new GloveSense(hilt, new Vector3(0f, -0.3f * speed, -0.15f * speed)));
    }

    [TestMethod]
    [DataRow(0f)]
    [DataRow(1.2f)]
    public void AnInterceptingBlade_MeetsTheBlowOnItsWay_WithinReachOfTheHands(float deflect)
    {
        // 止める（押す向きが真っすぐ）も流す（横へ押す）も、来る刃の道の途中へ刀を渡す（docs/WEAPON_DEFENSE.md §36）。
        var sense = Overhead(2.5f);
        var defense = new SwordDefense(Mode: DefenseMode.Parry, Meet: 0.01f, Deflect: deflect, Out: 3f);
        var threat = WeaponDefense.Read(sense, WeaponDefense.Lines(sense, false), defense)!.Value;
        const float blade = 1.5f;
        var frame = WeaponDefense.InterceptParry(sense, threat, defense, KatanaGuardFrame, KatanaGuardFrame.Right, KatanaGuardFrame.Blade, blade, SwordForms.KatanaSpacing);
        Assert.IsNotNull(frame, $"a blow that can still be reached is met ({threat.Time:0.00} s left)");
        var from = frame.Value.Right;
        var to = from + (frame.Value.Blade * blade);
        var closest = float.MaxValue;
        for (var i = 0; i <= 40; i++)
        {
            var tau = threat.Time * i / 40f;
            for (var j = 0; j <= 20; j++)
            {
                var p = sense.Self.WorldToLocal(threat.PointAt(j / 20f, tau)) / Reach;
                closest = MathF.Min(closest, Vector3.Distance(p, WeaponDefense.ClosestOnSegment(p, from, to)));
            }
        }

        Assert.IsLessThan(0.25f, closest, "the blade lies in the way of the blow");
        Assert.IsLessThanOrEqualTo(1.6f, from.Length(), "the hand stays within the arm's reach");

        // 手が動ける時間の残っていない打ちには、届かない所へ刀を出さない（足と頭だけで外す）。
        var late = Overhead(12f);
        var soon = WeaponDefense.Read(late, WeaponDefense.Lines(late, false), defense)!.Value;
        Assert.IsNull(WeaponDefense.InterceptParry(late, soon, defense, KatanaGuardFrame, KatanaGuardFrame.Right, KatanaGuardFrame.Blade, blade, SwordForms.KatanaSpacing), $"{soon.Time:0.00} s is too late for the hands");
    }

    [TestMethod]
    [DataRow(0f)]
    [DataRow(1.2f)]
    public void ASweepingParry_IsAskedToGoPastTheMeetingPoint(float deflect)
    {
        // はじく（Sweep）: 刀の先の目標だけが、来る刃を押す向きへ、受ける所よりその角だけ先まで進む。
        var sense = Overhead(2.5f);
        var still = new SwordDefense(Mode: DefenseMode.Parry, Meet: 0.01f, Deflect: deflect, Out: 3f);
        var threat = WeaponDefense.Read(sense, WeaponDefense.Lines(sense, false), still)!.Value;
        MotionFrame Parry(float sweep) => WeaponDefense.InterceptParry(sense, threat, still with { Sweep = sweep }, KatanaGuardFrame, KatanaGuardFrame.Right, KatanaGuardFrame.Blade, 1.5f, SwordForms.KatanaSpacing)!.Value;
        var angle = MathF.Acos(Math.Clamp(Vector3.Dot(Parry(0f).Blade, Parry(0.4f).Blade), -1f, 1f));
        Assert.AreEqual(0.4f, angle, 0.01f, "the blade is asked to go that far past the meeting point");
    }

    [TestMethod]
    public void TheSweep_TurnsThePointTowardsThePush_AndNotAtAllAtZero()
    {
        var turned = WeaponDefense.SweepToward(Vector3.UnitZ, Vector3.UnitY, 0.4f);
        Assert.AreEqual(MathF.Sin(0.4f), turned.Y, 1e-4f, "the point moves the way the blade pushes");
        Assert.AreEqual(MathF.Cos(0.4f), turned.Z, 1e-4f);
        Assert.AreEqual(Vector3.UnitZ, WeaponDefense.SweepToward(Vector3.UnitZ, Vector3.UnitY, 0f), "0 is the old parry");
        Assert.AreEqual(Vector3.UnitZ, WeaponDefense.SweepToward(Vector3.UnitZ, Vector3.UnitZ, 0.4f), "a push along the blade turns nothing");
    }

    [TestMethod]
    public void ABlowComing_ReleasesTheLegs_AwayFromIt_OnlyWhenHopIsOn()
    {
        // 下がって抜く（Hop）: 着く直前の打ちに、歩かず脚のバネを放つ。切（0）なら脚のバネの指令は出ない。
        Vector3 StepOf(float hop)
        {
            var defense = new SwordDefense(Mode: DefenseMode.ParryAndStep, Counter: false, Hop: hop);
            var bot = new SwordsmanBot([new MotionTechnique("men", WeaponKind.Katana, SwordForms.Katana()[0], 0.45f)], KatanaGuardFrame, seed: 1, rate: 1.055f, defense: defense);
            return bot.Read(Thrust(1.55f), 1f / 240f).Step;
        }

        Assert.AreEqual(0f, StepOf(0f).Length(), "off: the feet only walk");
        var step = StepOf(1f);
        Assert.AreEqual(1f, step.Length(), 1e-3f, "on: the legs push off");
        Assert.IsLessThan(0f, step.Z, "away from the opponent (who is at +Z)");
    }

    [TestMethod]
    public void AStepAtTheRope_SlidesAlongIt_AndDoesNotGoThrough()
    {
        // ロープを背負った体: ロープへ向かう成分は削られ（下がる足は止まるのと同じ）、ロープ沿いの成分はそのまま動く。中へ戻る足は削られない。
        foreach (var ring in new[] { RingLayout.Weapons, RingLayout.WeaponsCage })
        {
            var margin = WeaponDefense.RopeMargin * Reach;
            var atRope = ring.Center + new Vector3(0f, 0f, -(ring.Half - (0.3f * margin)));
            var back = WeaponDefense.Reachable(ring, atRope, new Vector3(0f, 0f, -0.4f), margin);
            Assert.AreEqual(0f, back.Length(), 1e-5f, $"{ring.Shape}: stepping back into the rope does not move the body");
            var slide = WeaponDefense.Reachable(ring, atRope, new Vector3(0.4f, 0f, -0.2f), margin);
            Assert.AreEqual(0.4f, slide.X, 1e-5f, $"{ring.Shape}: the part along the rope is kept");
            Assert.IsGreaterThanOrEqualTo(ring.EdgeDistance(atRope) - 1e-5f, ring.EdgeDistance(atRope + slide), $"{ring.Shape}: no nearer the rope than before");
            var inward = new Vector3(0.1f, 0f, 0.4f);
            Assert.AreEqual(0f, (WeaponDefense.Reachable(ring, atRope, inward, margin) - inward).Length(), 1e-5f, $"{ring.Shape}: stepping in is free");
            var middle = ring.Center;
            var toward = new Vector3(0f, 0f, -ring.Half);
            Assert.AreEqual(ring.Half - margin, -WeaponDefense.Reachable(ring, middle, toward, margin).Z, 1e-4f, $"{ring.Shape}: from the middle, the step stops at the margin");
        }
    }

    [TestMethod]
    public void WithTheRopeBehind_TheStepGoesSideways_NotIntoTheSwing()
    {
        // 正面から突きが来て、背中にロープ: 下がる足はロープで止まるので、届く範囲の外へ出るには横へ回る（前の二択では前の斜めか止まるしか残らなかった）。
        var ring = RingLayout.Weapons;
        var at = ring.Center + new Vector3(0f, 0f, -(ring.Half - 0.1f));
        var sense = Thrust(1.4f);
        sense = Moved(sense, at) with { Ring = ring };
        var defense = new SwordDefense(Mode: DefenseMode.Step);
        var (move, _) = WeaponDefense.BestStep(sense, WeaponDefense.Lines(sense, defense.WatchFists), defense, Walk, Vector3.UnitZ);
        Assert.IsGreaterThan(0.5f, MathF.Abs(move.X), $"it steps along the rope ({move})");
        Assert.IsLessThanOrEqualTo(0.1f, move.Z, $"it does not step into the thrust ({move})");
    }

    /// <summary>感覚の全部の位置を <paramref name="to"/> − 自分の位置だけずらす（形はそのまま）。</summary>
    private static FighterSense Moved(FighterSense s, Vector3 to)
    {
        var d = to - s.Self.Origin;
        return s with
        {
            Self = s.Self with { Origin = to },
            OpponentHead = s.OpponentHead + d,
            OpponentChest = s.OpponentChest + d,
            SelfHead = s.SelfHead + d,
            OpponentLeft = s.OpponentLeft with { Position = s.OpponentLeft.Position + d },
            OpponentRight = s.OpponentRight with { Position = s.OpponentRight.Position + d },
            OpponentBody = new BodySense(s.OpponentBody.LeftShoulder + d, s.OpponentBody.RightShoulder + d, s.OpponentBody.Pelvis + d),
            OpponentBlade = s.OpponentBlade with { Hilt = s.OpponentBlade.Hilt + d, Tip = s.OpponentBlade.Tip + d },
        };
    }

    /// <summary>ボットが足の運びに使う歩く速さ（体の既定）。</summary>
    private static readonly float Walk = new FighterTuning().WalkSpeed;

    private static float Exposure(FighterSense sense, SwordDefense defense)
    {
        var lines = WeaponDefense.Lines(sense, defense.WatchFists);
        var threat = WeaponDefense.Read(sense, lines, defense)!.Value;
        var (move, head) = WeaponDefense.BestStep(sense, lines, defense, Walk, Vector3.UnitZ);
        return WeaponDefense.Exposure(sense, threat, defense, move, head, Walk);
    }

    /// <summary>相手は <paramref name="d"/> 前に立ち、胸の高さから刀を真っすぐこちらへ突き出してくる（先は握りの 0.7 m 前）。</summary>
    private static FighterSense Thrust(float d)
    {
        var hilt = new Vector3(0f, 0.1408f, d - 0.3f);
        var tip = hilt - new Vector3(0f, 0f, 0.7f);
        var v = new Vector3(0f, 0f, -2f);
        return Moved(new(new BodyFrame(Vector3.Zero, 0f), Reach, new Vector3(0f, 0.2817f, d), new Vector3(0f, 0f, d), OpponentAlive: true,
            OpponentRight: new GloveSense(hilt, v), SelfHead: new Vector3(0f, 0.2254f, 0f),
            OpponentBody: new BodySense(new Vector3(0.1408f, 0.1408f, d - 0.14f), new Vector3(-0.1408f, 0.1408f, d - 0.14f), new Vector3(0f, -0.4225f, d)),
            OpponentBlade: new BladeSense(true, hilt, tip, v), SelfArmed: true, Ring: RingLayout.Weapons), RingLayout.Weapons.Center);
    }
}
