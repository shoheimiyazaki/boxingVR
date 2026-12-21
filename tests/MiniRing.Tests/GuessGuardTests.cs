using System.Numerics;
using MiniRing.Bots;
using MiniRing.Brains;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 見込みの守り（<see cref="WeaponDefense.Guess"/>、<see cref="SwordDefense.Guess"/>）: 読みが打ちを見つけていない間も、相手の武器が今から振られたら着く時間が、
/// 自分が届く範囲の外へ歩いて出る時間より短ければ、その見込みの打ちを守る。比べるのは 2 つの時間だけ（技の種類は見ない）。
/// </summary>
[TestClass]
public sealed class GuessGuardTests
{
    private const float Reach = 0.4789f;

    private const float WalkSpeed = 0.92f;

    /// <summary>相手が構えて止まっている（刀は前へ、動いていない）。相手の胸は自分の前 <paramref name="distance"/>。</summary>
    private static FighterSense StillGuard(float distance)
    {
        var chest = new Vector3(0f, 0f, distance);
        var shoulder = chest + new Vector3(-0.1408f, 0.1408f, -0.14f);
        var hilt = shoulder + new Vector3(0.1f, -0.1f, -0.2f);
        var tip = hilt + (Vector3.Normalize(new Vector3(0f, 0.4f, -1f)) * 0.45f);
        return new(new BodyFrame(Vector3.Zero, 0f), Reach, chest + new Vector3(0f, 0.2817f, 0f), chest, OpponentAlive: true,
            SelfHead: new Vector3(0f, 0.2254f, 0f), OpponentBlade: new BladeSense(true, hilt, tip, Vector3.Zero), SelfArmed: true, Ring: RingLayout.Weapons,
            OpponentRight: new GloveSense(hilt, Vector3.Zero),
            OpponentBody: new BodySense(shoulder + new Vector3(0.28f, 0f, 0f), shoulder, chest + new Vector3(0f, -0.4225f, 0f)));
    }

    private static SwordDefense Defense() => new(Mode: DefenseMode.ParryAndStep, ThreatSpeed: 1.5f, Forecast: true, StrikeSpeed: 10f, Guess: true, Horizon: 1f);

    [TestMethod]
    public void EscapeTime_GrowsWithDistance_AndShrinksWithAStartingSpeed()
    {
        var previous = 0f;
        foreach (var d in new[] { 0.02f, 0.05f, 0.1f, 0.3f, 0.6f, 1.2f })
        {
            var t = WeaponDefense.EscapeTime(d, 0f, WalkSpeed, 6f);
            Assert.IsTrue(t > previous, $"{d} m で {t} s（前 {previous} s）");
            Assert.IsTrue(WeaponDefense.EscapeTime(d, 0.5f, WalkSpeed, 6f) < t, "動き出していれば早く出られる");
            previous = t;
        }

        // 加速を終えた後は歩く速さで進む: 1 m 余分に進むと 1 / 歩く速さだけ長い。
        Assert.AreEqual(1f / WalkSpeed, WeaponDefense.EscapeTime(2.2f, 0f, WalkSpeed, 6f) - WeaponDefense.EscapeTime(1.2f, 0f, WalkSpeed, 6f), 1e-4f);
    }

    [TestMethod]
    public void StillOpponent_IsNotReadButIsGuessed_OnlyDeepInsideTheirReach()
    {
        var near = StillGuard(1.1f);
        var lines = WeaponDefense.Lines(near, watchFists: false);
        Assert.IsNull(WeaponDefense.Read(near, lines, Defense()), "止まった刀は打ちとして読まない");
        var guessed = WeaponDefense.Guess(near, lines, Defense(), WalkSpeed);
        Assert.IsNotNull(guessed, "届く範囲の奥では、今振られたら外へ出る前に着く");
        Assert.IsNotNull(guessed.Value.Swing, "見込みの打ちは予備動作の読みと同じ軌道");

        var far = StillGuard(3f);
        Assert.IsNull(WeaponDefense.Guess(far, WeaponDefense.Lines(far, watchFists: false), Defense(), WalkSpeed), "届く範囲の外では見込まない");
    }

    [TestMethod]
    public void SlowerStrikesLeaveTimeToWalkOut_SoTheGuessStopsFirstForThem()
    {
        // 同じ間合いで、相手の打ちの見込みの速さを下げていくと、どこかで外へ歩いて出る方が早くなり、見込まなくなる（その先の速さでも見込まない）。
        var sense = StillGuard(1.1f);
        var lines = WeaponDefense.Lines(sense, watchFists: false);
        var stopped = false;
        foreach (var speed in new[] { 20f, 10f, 5f, 2.5f, 1.2f, 0.6f })
        {
            var guessed = WeaponDefense.Guess(sense, lines, Defense() with { StrikeSpeed = speed }, WalkSpeed) is not null;
            Assert.IsFalse(stopped && guessed, $"打ちの速さ {speed} で、遅い打ちの方が見込まれた");
            stopped |= !guessed;
        }

        Assert.IsTrue(stopped, "十分遅い打ちは、歩いて外へ出られるので見込まない");
    }

    [TestMethod]
    public void ReadGuess_GivesTheEarliestStrikeAndItsEscape_EvenWhenThereIsTimeToWalkOut()
    {
        // 脳へ渡す 2 つの時間: 速い見込みの打ちは出る前に着き（守る打ち = いちばん早い打ち）、遅い打ちは出る方が早い（守る打ちは無いが、時間は読める）。
        var sense = StillGuard(1.1f);
        var lines = WeaponDefense.Lines(sense, watchFists: false);
        var fast = WeaponDefense.ReadGuess(sense, lines, Defense(), WalkSpeed);
        Assert.IsNotNull(fast.Guard);
        Assert.IsTrue(fast.Arrival < fast.Escape, $"着く {fast.Arrival} s・出る {fast.Escape} s");
        Assert.AreEqual(fast.Guard.Value.Time, fast.Arrival, 1e-6f);

        // 打ちの速さを下げていくと、着くのは読めても歩いて出る方が早い所がある（教育の見込みは守らず、脳には時間が渡る）。
        var readableButEscapable = false;
        foreach (var speed in new[] { 5f, 3.5f, 2.5f, 1.8f, 1.2f, 0.9f, 0.6f })
        {
            var r = WeaponDefense.ReadGuess(sense, lines, Defense() with { StrikeSpeed = speed }, WalkSpeed);
            Assert.AreEqual(r.Earliest is not null && r.Arrival < r.Escape, r.Guard is not null, $"速さ {speed}: 守る打ちは、出る前に着く見込みの打ち");
            readableButEscapable |= r.Earliest is not null && r.Guard is null;
        }

        Assert.IsTrue(readableButEscapable, "着く時間は読めるが歩いて出られる打ちがある");

        var far = StillGuard(3f);
        Assert.IsTrue(float.IsPositiveInfinity(WeaponDefense.ReadGuess(far, WeaponDefense.Lines(far, watchFists: false), Defense(), WalkSpeed).Arrival), "届く範囲の外では見込みの打ちが無い");
    }

    [TestMethod]
    public void TheBrainDecidesTheGuess_OverTheEducation()
    {
        // 教育で切っていても脳の guess(…, true) で見込み、教育で入れていても guess(…, false) で見込まない。添えなければ教育のまま。
        Assert.IsTrue(GuessesWith("return function(s) return guess(hold(), s.guessTime < s.escapeTime) end", educated: false));
        Assert.IsFalse(GuessesWith("return function(s) return guess(hold(), false) end", educated: true));
        Assert.IsTrue(GuessesWith("return function(s) return hold() end", educated: true));
        Assert.IsFalse(GuessesWith("return function(s) return hold() end", educated: false));
    }

    private static bool GuessesWith(string script, bool educated)
    {
        var motion = SwordForms.Katana()[0];
        var bot = new SwordsmanBot([new MotionTechnique(motion.Name, WeaponKind.Katana, motion, 0.2817f)], motion.Frames[0], 31, 1.77f,
            defense: Defense() with { Guess = educated });
        var brain = BrainControl.Wrap(bot, script, seed: 1);
        Assert.IsNotNull(brain.Guesser, "剣士のボットは見込みの口を持つ");
        _ = brain.Read(StillGuard(1.1f), 1f / 240f);
        return bot.Guessing;
    }
}
