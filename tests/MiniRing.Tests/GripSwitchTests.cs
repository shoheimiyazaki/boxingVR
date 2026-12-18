using System.Numerics;
using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>持ち替えの判断（<see cref="GripSwitchBot"/>、2026-12-13、ラボの W6）: 握りごとの打ち込める度合いの大小だけで持ち替える・入力の契約で持ち替える・物理が付いてくる。</summary>
[TestClass]
public sealed class GripSwitchTests
{
    private sealed class Stub(HandCommand left) : IFighterControl
    {
        public FighterCommand Read(in FighterSense sense, float dt) => new(Vector3.Zero, Vector3.UnitZ, left, default);
    }

    private static FighterSense SenseAt(float distance) => new(new BodyFrame(Vector3.Zero, 0f), 1f, Vector3.UnitY, new Vector3(0f, 0f, distance), true,
        SelfWeapon: new WeaponSense(true, 1f, 1f, Grip: new Vector3(0f, 1f, 0.3f), Blade: Vector3.UnitZ));

    private static GripSwitchBot Bot(bool twoHanded, GripSwitch? tuning = null) =>
        new(new Stub(new HandCommand(Vector3.Zero, false)), new Stub(new HandCommand(Vector3.Zero, false)), tuning ?? new GripSwitch(OneHandPower: 0.9f, FitWidth: 0.3f, Margin: 0.2f, Hold: 0.5f), reachTwo: 1f, startTwoHanded: twoHanded);

    [TestMethod]
    public void TheGripWithTheBetterValueAtThatDistanceWins_ByTheSameFormulaEverywhere()
    {
        var bot = Bot(twoHanded: true);
        for (var i = 0; i < 20; i++)
        {
            Assert.IsFalse(FighterCommandGrip(bot.Read(SenseAt(1f), 0.05f)), "at the two-handed reach it stays two-handed and does not touch the free hand");
        }

        Assert.IsTrue(bot.TwoHanded);
        // 片手の届き（両手 + 両手の間隔）で、両手の値が下がり片手の値が上がる: 持ち替える（左手の LetGo が 1 歩だけ出る）
        var letGo = 0;
        for (var i = 0; i < 20; i++)
        {
            letGo += bot.Read(SenseAt(1f + Weapon.HandSpacing), 0.05f).Left.LetGo ? 1 : 0;
        }

        Assert.IsFalse(bot.TwoHanded);
        Assert.AreEqual(1, letGo, "one release, in the contract (HandCommand.LetGo)");
        Assert.AreEqual(1, bot.Switches);
    }

    [TestMethod]
    public void ASmallGainDoesNotSwitch_AndTheHoldKeepsItFromFlipping()
    {
        // 余裕（Margin 0.2）に届かない差では持ち替えない
        var close = Bot(twoHanded: true);
        for (var i = 0; i < 40; i++)
        {
            close.Read(SenseAt(1f + (0.2f * Weapon.HandSpacing)), 0.05f);
        }

        Assert.AreEqual(0, close.Switches, "gain below the margin");

        // 持ち替えた直後は、値が逆転しても Hold の間は戻らない
        var bot = Bot(twoHanded: true, new GripSwitch(OneHandPower: 0.9f, FitWidth: 0.3f, Margin: 0.2f, Hold: 1f));
        bot.Read(SenseAt(1f + Weapon.HandSpacing), 0.05f);
        Assert.AreEqual(1, bot.Switches);
        for (var i = 0; i < 10; i++)
        {
            bot.Read(SenseAt(1f - 0.15f), 0.05f); // 両手が有利な距離（0.5 秒 < Hold 1 秒）
        }

        Assert.AreEqual(1, bot.Switches, "no flip inside the hold time");
    }

    [TestMethod]
    public void SwitchingToTwoHands_ReachesForTheHandleAndGrips()
    {
        var bot = Bot(twoHanded: false);
        var commands = Enumerable.Range(0, 5).Select(_ => bot.Read(SenseAt(1f), 0.05f)).ToList();
        Assert.IsTrue(bot.TwoHanded);
        var gripping = commands.Where(c => c.Left.Grip).ToList();
        Assert.IsNotEmpty(gripping, "the free hand grips");
        // 握りの所（右手の握りから刃の向きへ両手の間隔だけ先。体フレームのローカル）へ出す
        Assert.AreEqual(0.3f + Weapon.HandSpacing, gripping[0].Left.TargetLocal.Z, 1e-4f);
    }

    private static (BoxingGame Game, GripSwitchBot Bot) Match(bool startTwoHanded, bool oneHandFits)
    {
        var textbook = WeaponCatalog.Textbook(WeaponKind.WoodenClub);
        using (var probe = new BoxingGame(seed: 1, corners: new BoxingCorners("club", _ => new StandGuard(), _ => new StandGuard(), CpuWeapon: WeaponKind.WoodenClub, CpuTwoHanded: true, CpuWear: HandWear.None)))
        {
            var distance = Vector3.Distance(probe.Cpu.ChestPosition with { Y = 0f }, probe.Player.ChestPosition with { Y = 0f });
            // 片手の届き（両手 + 間隔）を今の距離に合わせる（片手が合う）か、両手の届きを合わせる（両手が合う）。
            textbook = textbook with
            {
                ClubRange = oneHandFits ? distance - Weapon.HandSpacing : distance,
                GripSwitch = new GripSwitch(OneHandPower: 1f, FitWidth: 0.25f, Margin: 0.1f, Hold: 0.5f),
                // 持ち替えの判断だけを見る: 距離は始めの立ち位置のまま（教科書の踏み込み（判断の版 124）は際から詰めて距離を変え、片手 / 両手の合う距離の前提が崩れる）。
                Lunge = null,
            };
        }

        var game = new BoxingGame(seed: 1, corners: new BoxingCorners("club", _ => new StandGuard(), _ => new StandGuard(), CpuWeapon: WeaponKind.WoodenClub,
            CpuTwoHanded: startTwoHanded, CpuWear: HandWear.None, CpuWeaponStyle: textbook, UseWeaponBots: true));
        var control = game.CpuControl;
        while (control is GroundStriker striker)
        {
            control = striker.Inner;
        }

        if (control is DisarmedFallback fallback)
        {
            control = fallback.Armed;
        }

        Assert.IsInstanceOfType<GripSwitchBot>(control, "the club's textbook with a GripSwitch builds the switching bot");
        return (game, (GripSwitchBot)control);
    }

    private static void Play(BoxingGame game, float seconds)
    {
        for (var t = 0f; t < seconds; t += 1f / 60f)
        {
            game.Step(default, 1f / 60f);
        }
    }

    [TestMethod]
    [TestCategory("slow")]
    public void ClubFighterWhoseGripFitsBetterInOneHand_LetsGoOfTheFreeHandInTheMatch()
    {
        var (game, bot) = Match(startTwoHanded: true, oneHandFits: true);
        using (game)
        {
            Play(game, 4f);
            Assert.IsGreaterThan(0, bot.Switches, "the better value at this distance switched the grip");
            Assert.IsFalse(bot.TwoHanded);
            Assert.IsNull(game.Cpu.SupportOf(BoxingGame.WeaponHand), "the contract's LetGo reached the physics: the free hand has let go");
            Assert.IsTrue(game.Cpu.Wields(BoxingGame.WeaponHand), "the club stays in the main hand");
        }
    }

    [TestMethod]
    [TestCategory("slow")]
    public void ClubFighterWhoseGripFitsBetterInTwoHands_GripsTheHandleWithTheFreeHand()
    {
        var (game, bot) = Match(startTwoHanded: false, oneHandFits: false);
        using (game)
        {
            Assert.IsNull(game.Cpu.SupportOf(BoxingGame.WeaponHand), "starts in one hand");
            // 試合の距離が揺れるので、ボットは 4 秒の間にも両手・片手を何度か持ち替える（master の体の版 129 でも 5 回: 2026-12-16 に測った）。
            // 最後の歩の握りでなく、両手へ持ち替えた後に空いた手が柄を握り、握りが続いた（0.25 秒以上。止めのバネで弾かれて外れるのでない）かを見る。
            var run = 0;
            var longest = 0;
            for (var t = 0f; t < 4f; t += 1f / 60f)
            {
                game.Step(default, 1f / 60f);
                run = game.Cpu.SupportOf(BoxingGame.WeaponHand) == BoxingGame.SupportHand ? run + 1 : 0;
                longest = Math.Max(longest, run);
            }

            Assert.IsGreaterThan(0, bot.Switches);
            Assert.IsGreaterThanOrEqualTo(15, longest, $"the free hand reached the handle and kept its grip (Grip in the contract; longest {longest / 60f:0.00} s)");
        }
    }

    private static bool FighterCommandGrip(FighterCommand command) => command.Left.Grip || command.Left.LetGo;
}
