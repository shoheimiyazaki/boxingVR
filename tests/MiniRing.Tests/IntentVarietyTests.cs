using System.Numerics;
using MiniRing.Bots;
using MiniRing.Desktop;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>意図操作の技の選び方（docs/INTENT_CONTROL.md「技の選び方」）: 同じボタンでも続ければ違う技が出る・意図の側（弱 = 前の手、強 = 後ろの手、方向）は守る・乱数は無い。</summary>
[TestClass]
[TestCategory("L5")]
public sealed class IntentVarietyTests
{
    private const float Dt = 1f / 60f;

    private static FighterSense At(float gap) => new(new BodyFrame(Vector3.Zero, 0f), 0.5634f,
        new(0f, 0.169f, gap * 0.5634f), new(0f, 0f, gap * 0.5634f), true, new(0f, 0.169f, 0f));

    /// <summary>同じ意図を、技が終わる間（1.2 秒）をおいてくり返し押す。</summary>
    private static IntentControl Tap(FighterIntent press, int times, float gap = 1.35f, float rest = 1.2f)
    {
        var control = new IntentControl();
        for (var n = 0; n < times; n++)
        {
            control.Input = press;
            _ = control.Read(At(gap), Dt);
            control.Input = default;
            for (var t = 0f; t < rest; t += Dt) { _ = control.Read(At(gap), Dt); }
        }

        return control;
    }

    [TestMethod]
    [DataRow(0f, 0f, false)]
    [DataRow(0f, 0f, true)]
    [DataRow(1f, 0f, true)]
    [DataRow(0f, -1f, false)]
    public void RepeatingTheSamePress_VariesThePunch_AndKeepsTheHand(float x, float y, bool heavy)
    {
        var started = Tap(new FighterIntent(new Vector2(x, y), Light: !heavy, Heavy: heavy), 8).StartedTechniques;
        Assert.HasCount(8, started);
        Assert.IsGreaterThanOrEqualTo(3, started.Distinct().Count(), string.Join(", ", started));
        foreach (var technique in started)
        {
            Assert.AreEqual(!heavy, BotCatalog.Boxer.Punches.Of(technique).Lead, $"弱は前の手、強は後ろの手: {technique}");
            Assert.AreNotEqual(Technique.Feint, technique, "打つボタンから、打たない技は出さない");
        }
    }

    [TestMethod]
    public void ThePressedDirection_DecidesTheFirstPunch()
    {
        Assert.AreEqual(Technique.Jab, Tap(new FighterIntent(Vector2.Zero, Light: true), 1).StartedTechniques[0]);
        Assert.AreEqual(Technique.LeadHook, Tap(new FighterIntent(Vector2.UnitX, Light: true), 1).StartedTechniques[0]);
        Assert.AreEqual(Technique.RearUppercut, Tap(new FighterIntent(-Vector2.UnitY, Heavy: true), 1).StartedTechniques[0]);
        Assert.AreEqual(Technique.BodyJab, Tap(new FighterIntent(Vector2.Zero, Light: true), 1, gap: 0.8f).StartedTechniques[0]);
    }

    [TestMethod]
    public void AfterAWhile_TheFavouriteComesBack()
    {
        Assert.AreEqual(Technique.Cross, Tap(new FighterIntent(Vector2.Zero, Heavy: true), 2, rest: 25f).StartedTechniques[1]);
    }

    [TestMethod]
    [DataRow(0f, 1f)]
    [DataRow(0f, -1f)]
    [DataRow(1f, 0f)]
    public void RepeatingTheSameEvade_VariesTheDefense(float x, float y)
    {
        var defended = Tap(new FighterIntent(new Vector2(x, y), Evade: true), 5).StartedDefenses;
        Assert.HasCount(5, defended);
        Assert.IsGreaterThanOrEqualTo(2, defended.Distinct().Count(), string.Join(", ", defended));
        Assert.IsTrue(defended.All(d => d is not (Defense.Block or Defense.Parry)), "方向を入れた回避は体を動かす");
    }

    private static List<string> Play(Func<DesktopFighterControl> make, bool heavy, float gap, int times, float rest = 1.6f, float again = 0f)
    {
        var control = make();
        for (var n = 0; n < times; n++)
        {
            _ = control.Read(new FighterIntent(Vector2.Zero, Light: !heavy, Heavy: heavy), Armed(gap), Dt);
            for (var t = 0f; t < rest; t += Dt)
            {
                var pressAgain = again > 0f && t >= again && t < again + Dt;
                _ = control.Read(new FighterIntent(Vector2.Zero, Light: pressAgain && !heavy, Heavy: pressAgain && heavy), Armed(gap), Dt);
            }
        }

        return [.. control.StartedMoves];

        FighterSense Armed(float g) => make == Unarmed ? At(g) : At(g) with { SelfWeapon = new WeaponSense(true, 1f, 1f) };
    }

    private static DesktopFighterControl Unarmed() => new(style: BotCatalog.MuayThai);

    [TestMethod]
    [DataRow(WeaponKind.Katana)]
    [DataRow(WeaponKind.Longsword)]
    [DataRow(WeaponKind.IronSword)]
    [DataRow(WeaponKind.WoodenClub)]
    [DataRow(WeaponKind.Staff)]
    public void Weapons_ShowSeveralForms_AndTheChoiceIsRepeatable(WeaponKind kind)
    {
        const float Reach = 0.5634f;
        var ranges = new FormChoice(kind, Reach, WeaponCatalog.Textbook(kind)).Entries.Select(e => e.Technique.Range).Order().ToArray();
        var gap = ranges[ranges.Length / 2] / Reach; // その武器の型の、真ん中の間合い
        var moves = Play(() => new DesktopFighterControl(kind), heavy: true, gap, times: 8, rest: 4f);
        Assert.HasCount(8, moves);
        Assert.IsGreaterThanOrEqualTo(3, moves.Distinct().Count(), string.Join(", ", moves));
        CollectionAssert.AreEqual(moves, Play(() => new DesktopFighterControl(kind), heavy: true, gap, times: 8, rest: 4f), "同じ入力なら同じ技（乱数を使わない）");
    }

    [TestMethod]
    public void APressDuringAForm_WaitsAndComesOutAfterwards()
    {
        // 突きなど 1 打の型は 1 秒ほど。0.7 秒の時に押した分は、型が終わってから出る（前は捨てていた）。
        Assert.HasCount(2, Play(() => new DesktopFighterControl(WeaponKind.Katana), heavy: false, gap: 2.4f, times: 1, rest: 2f, again: 0.7f));
    }

    [TestMethod]
    public void AWeaponSwing_FollowsThePressedSide()
    {
        var reach = 0.5634f;
        var choice = new FormChoice(WeaponKind.Katana, reach, WeaponCatalog.Textbook(WeaponKind.Katana));
        foreach (var side in new[] { -1f, 1f })
        {
            var picked = choice.Pick(0.85f, new Vector2(side, 0f), heavy: true, new ChoiceMemory())!;
            var way = choice.Entries.Single(e => e.Technique.Name == picked.Name).Way;
            Assert.IsGreaterThan(0.2f, -way.X * side, $"押した側へ走る斬り（体のローカル +X は左）: {picked.Name} {way}");
        }
    }

    [TestMethod]
    public void MuayThai_KicksFromAfar_AndOnlyStylesWithKicksKick()
    {
        var far = Play(Unarmed, heavy: true, gap: 1.6f, times: 6);
        Assert.IsTrue(far.Any(m => m.StartsWith("kick-", StringComparison.Ordinal)), string.Join(", ", far));
        var near = Play(Unarmed, heavy: true, gap: 0.85f, times: 6);
        Assert.IsTrue(near.Any(m => m.StartsWith("elbow-", StringComparison.Ordinal)), string.Join(", ", near));
        Assert.IsFalse(Play(() => new DesktopFighterControl(style: BotCatalog.Boxer), heavy: true, gap: 1.6f, times: 6).Any(m => m.Contains('-')), "ボクサーは拳だけ");
    }

    [TestMethod]
    public void NeutralEvade_IsAlwaysAGuard()
        => Assert.IsTrue(Tap(new FighterIntent(Vector2.Zero, Evade: true), 8).StartedDefenses.All(d => d == Defense.Block));

    /// <summary>1 歩だけ押し、残りは何も押さない。</summary>
    private static void Run(DesktopFighterControl control, FighterIntent press, float seconds, FighterSense sense)
    {
        _ = control.Read(press, sense, Dt);
        for (var t = Dt; t < seconds; t += Dt) { _ = control.Read(default, sense, Dt); }
    }

    [TestMethod]
    public void BothButtonsAtOnce_ThrowBothHands()
    {
        var control = new DesktopFighterControl(style: BotCatalog.Boxer);
        Run(control, new FighterIntent(Vector2.Zero, Light: true, Heavy: true), 1.5f, At(1.35f));
        Assert.AreEqual("Jab,Cross", string.Join(",", control.StartedMoves));
    }

    [TestMethod]
    public void AWaitingPunch_KeepsTheDirectionItWasPressedWith()
    {
        foreach (var side in new[] { false, true })
        {
            var control = Unarmed();
            var way = side ? Vector2.UnitX : Vector2.Zero;
            for (var n = 0; n < 7; n++) { Run(control, new FighterIntent(way, Heavy: true), 0.4f, At(1.35f)); }
            Run(control, default, 2f, At(1.35f));
            var fists = control.StartedMoves.Where(m => !m.Contains('-')).ToArray();
            Assert.IsNotEmpty(fists, string.Join(", ", control.StartedMoves));
            Assert.AreEqual(side ? "RearHook" : "Cross", fists[0], string.Join(", ", control.StartedMoves));
        }
    }

    [TestMethod]
    public void RightAfterAnEvade_TheCounterIsAPunch()
    {
        var control = new DesktopFighterControl(style: BotCatalog.Karate, karate: true);
        Run(control, new FighterIntent(Vector2.UnitY, Evade: true), 0.05f, At(1.35f));
        Run(control, new FighterIntent(Vector2.Zero, Heavy: true), 1f, At(1.35f));
        Assert.IsFalse(control.StartedMoves[0].Contains('-'), string.Join(", ", control.StartedMoves));
    }

    [TestMethod]
    [TestCategory("slow")]
    public void ABladePlan_UsesUpItsPress()
    {
        const float Step = 1f / 240f;
        using var game = new BoxingGame(new FighterTuning(), corners: SwordTraining.Corners(WeaponKind.Katana, 0.85f, HandWear.Glove, opponent: SwordTraining.Defenseless));
        var control = new DesktopFighterControl(WeaponKind.Katana, bladePlan: true);
        for (var i = 0; i < 180; i++) { game.Step(new BoxingInput(control.Read(default, game.PlayerSense, Step)), Step); }
        for (var i = 0; i < 360 && !GroundStrike.Applies(game.PlayerSense); i++)
        {
            game.Step(new BoxingInput(control.Read(new FighterIntent(Vector2.Zero, Heavy: i == 0), game.PlayerSense, Step)), Step);
        }

        Assert.IsEmpty(control.StartedMoves, "計画の斬りに使った押下から、続けて型が出てはいけない");
    }

    [TestMethod]
    public void Grabbing_DropsTheKickAndTheWaitingPress()
    {
        var control = Unarmed();
        var sense = At(1.6f);
        _ = control.Read(new FighterIntent(Vector2.Zero, Heavy: true), sense, Dt);
        _ = control.Read(default, sense, Dt);
        _ = control.Read(new FighterIntent(Vector2.Zero, Heavy: true), sense, Dt); // 蹴りの間の押下は待つ
        var near = sense with { Prop = new Grab.PropSense(WeaponKind.IronPipe, new Vector3(0.1f, 0f, 0.3f), new Vector3(0.1f, 0f, 0.3f), Vector3.Zero, 0.2f, 0.2f, false) };
        for (var i = 0; i < 6; i++) { _ = control.Read(new FighterIntent(Vector2.Zero, Grab: true), near, Dt); }
        var after = control.Read(default, sense, Dt);
        for (var i = 0; i < 90; i++) { _ = control.Read(default, sense, Dt); }
        Assert.HasCount(1, control.StartedMoves, string.Join(", ", control.StartedMoves));
        Assert.IsTrue(control.StartedMoves[0].StartsWith("kick-", StringComparison.Ordinal));
        Assert.AreEqual(default, after.RightLeg, "掴む前の蹴りの続きが出てはいけない");
    }
}
