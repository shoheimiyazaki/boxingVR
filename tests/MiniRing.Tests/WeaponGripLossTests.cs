using System.Numerics;
using Aigis.Foundation.Voxels;
using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 握っている所の柄が削れて無くなった手は、武器を放す（2026-12-26、柄を失った斧の頭が手に触れずに浮いて動いた不具合の再発防止）。折れた・削れて
/// 分かれた武器は、大きさに依らず、握られた側が手に残る。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class WeaponGripLossTests
{
    private const float Step = 1f / 240f;

    /// <summary>両手を構えに置き、握る指令（VR のグリップ）を出し続けるかだけを変える操作元。</summary>
    private sealed class Hold(bool grip = false) : IFighterControl
    {
        public FighterCommand Read(in FighterSense s, float dt)
        {
            var face = s.OpponentChest - s.Self.Origin;
            face.Y = 0f;
            var reach = s.ArmReach;
            return new FighterCommand(Vector3.Zero, Vector3.Normalize(face),
                new HandCommand(new Vector3(0.1f * reach, 0.05f * reach, 0.5f * reach), grip),
                new HandCommand(new Vector3(-0.1f * reach, 0.1f * reach, 0.5f * reach), grip));
        }
    }

    private static BoxingGame Armed(WeaponKind kind, bool twoHanded = false, bool grip = false) =>
        new(seed: 1, corners: new BoxingCorners("hold", _ => new Hold(grip), _ => new StandGuard(), CpuWeapon: kind, CpuTwoHanded: twoHanded));

    private static void Play(BoxingGame game, float seconds)
    {
        for (var t = 0f; t < seconds; t += Step)
        {
            game.Step(default, Step);
        }
    }

    /// <summary>武器のローカル X が <paramref name="from"/>〜<paramref name="to"/> の所のセルを全部消す。</summary>
    private static void Erase(Weapon weapon, float from, float to)
    {
        var grid = weapon.Body.Grid;
        var removed = new List<RemovedVoxel>();
        for (var i = 0; i < grid.CellCount; i++)
        {
            var (x, y, z) = grid.Coordinates(i);
            var at = weapon.Body.GridCenterLocal.X + grid.CellCenter(x, y, z).X;
            if (grid.MaterialAt(i) != 0 && at >= from && at <= to)
            {
                grid.Break(i, removed);
            }
        }

        weapon.Body.UpdateMass();
    }

    private static int SliceAt(Weapon weapon, float x)
    {
        var grid = weapon.Body.Grid;
        return (int)MathF.Floor((x - weapon.Body.GridCenterLocal.X + grid.HalfExtents.X) / grid.CellSize.X);
    }

    /// <summary>手に持てる物の全部（組み込み・拾える物・銃・武器カタログ）。</summary>
    private static IEnumerable<WeaponKind> Holdables() =>
        Enum.GetValues<WeaponKind>().Where(k => !Weapon.IsWorn(k) && !Weapon.IsFixture(k)).Concat(WeaponLibrary.Ids.Select(id => WeaponLibrary.Get(id).Kind)).Distinct();

    /// <summary>無傷の物は、握れるどの所でも拳の中にセルがあり、滑らせられる範囲も狭まらない（無傷の武器を落とさない・試合を変えない）。</summary>
    [TestMethod]
    public void EveryWholeWeapon_HasCellsInTheFist_WhereverItCanBeHeld()
    {
        using var game = new BoxingGame(seed: 1);
        var empty = new List<string>();
        var kinds = Holdables().ToList();
        foreach (var kind in kinds)
        {
            var weapon = game.AddWeapon(kind, new Vector3(0f, 50f, 0f), Quaternion.Identity);
            var points = new List<Vector3> { Weapon.GripOf(kind) };
            if (Weapon.CanTwoHand(kind))
            {
                var (top, bottom) = Weapon.TwoHandGripsOf(kind);
                points.AddRange(Enumerable.Range(0, 11).Select(i => Vector3.Lerp(top, bottom, i / 10f)));
            }

            if (Weapon.SlideSpanOf(kind) is { } span)
            {
                points.Add(new Vector3(span.Min, 0f, 0f));
                points.Add(new Vector3(span.Max, 0f, 0f));
            }

            foreach (var hand in new[] { Hand.Left, Hand.Right })
            {
                empty.AddRange(points.Where(p => !BoxingGame.HasCellsToHold(weapon, hand, p)).Select(p => $"{Weapon.NameOf(kind)} {hand} {p}"));
            }

            Assert.AreEqual(Weapon.SlideSpanOf(kind), BoxingGame.SlideSpanLeft(weapon), $"{kind}: a whole pole slides as far as it always did");
        }

        Assert.IsGreaterThan(100, kinds.Count, "the catalog is in the list");
        Assert.IsEmpty(empty, string.Join('\n', empty));
    }

    /// <summary>握る所の柄が無くなると、頭は手に付いたまま浮かずに落ち、ボットの感覚でも武器を失っている。</summary>
    [TestMethod]
    public void TheHandleIsGoneFromTheFist_TheHeadFalls_AndTheHandIsEmpty()
    {
        using var game = Armed(WeaponKind.WoodenClub);
        Play(game, 1.5f);
        var club = game.WeaponOf(game.Cpu)!;
        var grip = game.Cpu.WieldedGrip(BoxingGame.WeaponHand)!.Value.X;
        var height = game.World.GetState(club.Body.BodyId).Position.Y;
        Assert.AreSame(game.Cpu, game.HolderOf(club));

        Erase(club, float.NegativeInfinity, grip + 0.12f);
        Play(game, Step);
        Assert.IsFalse(game.Cpu.Wields(BoxingGame.WeaponHand), "nothing of the club is left in the fist");
        Assert.IsNull(game.HolderOf(club));
        Assert.AreEqual(false, game.CpuSense.SelfArmed, "and the bot feels it (null would mean it does not know)");

        Play(game, 1.5f);
        Assert.IsLessThan(height - 0.5f, game.World.GetState(club.Body.BodyId).Position.Y, "the head fell to the floor");
        Assert.IsTrue(game.Cpu.WearsGlove(BoxingGame.WeaponHand), "the hand is a bare fist again");
    }

    /// <summary>握りの中の断面の一部が残っていれば、まだ握っている。</summary>
    [TestMethod]
    public void AHandleCarvedHalfThrough_IsStillHeld()
    {
        using var game = Armed(WeaponKind.WoodenClub);
        Play(game, 0.5f);
        var club = game.WeaponOf(game.Cpu)!;
        var grid = club.Body.Grid;
        var removed = new List<RemovedVoxel>();
        for (var i = 0; i < grid.CellCount; i++)
        {
            if (grid.MaterialAt(i) != 0 && grid.Coordinates(i).Y >= grid.Dimensions.Y / 2)
            {
                grid.Break(i, removed);
            }
        }

        Play(game, 0.5f);
        Assert.AreSame(game.Cpu, game.HolderOf(club));
    }

    /// <summary>握りのすぐ先で分かれたら、折れても（どちらの側が小さくても）削れても、柄が手に残り、頭が飛ぶ。</summary>
    [TestMethod]
    [DataRow("snap, the head leaving")]
    [DataRow("snap, the handle leaving")]
    [DataRow("carved")]
    public void PartedJustPastTheGrip_TheHandleStaysInTheHand(string how)
    {
        using var game = Armed(WeaponKind.WoodenClub);
        Play(game, 0.5f);
        var club = game.WeaponOf(game.Cpu)!;
        var grip = game.Cpu.WieldedGrip(BoxingGame.WeaponHand)!.Value.X;
        var whole = club.Body.Grid.FilledCount;
        var weapons = game.Weapons.Count;
        if (how == "carved")
        {
            Erase(club, grip + 0.03f, grip + 0.04f);
        }
        else
        {
            // 小さい側が飛ぶ規則は、握りの側が小さければ takeHigh = false を渡す（VoxelBending）。
            Assert.IsNotNull(club.Body.SplitAt(0, SliceAt(club, grip + 0.03f), takeHigh: how == "snap, the head leaving"));
        }

        Play(game, Step);
        Assert.AreSame(game.Cpu, game.HolderOf(club), "the hand still holds the handle");
        Assert.IsLessThan(whole / 2, club.Body.Grid.FilledCount, "only the short handle is left in it");
        Assert.IsLessThan(DisarmedFallback.DefaultKeepReach * game.Cpu.ArmReach, game.CpuSense.SelfWeapon.Reach, "and the bot feels how short it is");
        if (how == "carved")
        {
            Assert.AreEqual(weapons + 1, game.Weapons.Count, "the head is a body of its own");
        }
    }

    /// <summary>削れて分かれたとき残るのは、握る点に近い方ではなく、拳の中にある方（拳は握る点から先の側を包む。柄の端は拳の外）。</summary>
    [TestMethod]
    public void CarvedWhereTheFistBegins_WhatIsInTheFistStays_NotTheButtBehindIt()
    {
        using var game = Armed(WeaponKind.WoodenClub);
        Play(game, 0.5f);
        var club = game.WeaponOf(game.Cpu)!;
        var grip = game.Cpu.WieldedGrip(BoxingGame.WeaponHand)!.Value.X;
        var whole = club.Body.Grid.FilledCount;
        Erase(club, grip - 0.015f, grip + 0.03f);
        Play(game, Step);
        Assert.AreSame(game.Cpu, game.HolderOf(club));
        Assert.IsGreaterThan(whole / 2, club.Body.Grid.FilledCount, "the fist still closes on the long part");
    }

    /// <summary>棒が折れたら、手を滑らせられる範囲も残った棒の端まで（先へ滑らせて棒を落とさない）。今握っている点は範囲に残る。</summary>
    [TestMethod]
    public void OnABrokenStaff_TheHandsSlideNoFurtherThanTheWood()
    {
        using var game = Armed(WeaponKind.Staff, twoHanded: true);
        Play(game, 2f);
        var staff = game.WeaponOf(game.Cpu)!;
        var upper = MathF.Max(game.Cpu.GripX(Hand.Left)!.Value, game.Cpu.GripX(Hand.Right)!.Value);
        Assert.IsGreaterThan(upper + 0.5f, game.Cpu.SlideSpanOf(Hand.Right)!.Value.Max, "the whole staff before");
        Erase(staff, upper + 0.2f, float.PositiveInfinity);
        Play(game, Step);
        foreach (var hand in new[] { Hand.Left, Hand.Right })
        {
            var span = game.Cpu.SlideSpanOf(hand)!.Value;
            Assert.IsLessThanOrEqualTo(upper + 0.21f, span.Max, $"{hand}");
            Assert.IsTrue(game.Cpu.GripX(hand) is { } x && x >= span.Min && x <= span.Max, $"{hand} stays where it holds");
        }
    }

    /// <summary>切れた腕の手が銃の握りを握っているとき、先台が壊れても放さず、握りが壊れたら放す（拳は継手のある所にある）。</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ADeadHandOnAGun_HoldsItByThePistolGrip(bool gripGone)
    {
        using var game = Armed(WeaponKind.Shotgun);
        Play(game, 0.5f);
        var gun = game.WeaponOf(game.Cpu)!;
        SeverWeaponArm(game);
        Assert.AreEqual(1, game.Cpu.DeadGrips);
        var (grip, support) = (gun.Firearm!.Spec.Grip, gun.Firearm.Spec.Support);
        EraseAround(gun, gripGone ? grip : support, 0.14f);
        Play(game, Step);
        Assert.AreEqual(gripGone ? 0 : 1, game.Cpu.DeadGrips);
    }

    /// <summary>床の物の握る所として知らせる点には、いつも握るセルがある（いつもの所が欠けた机は、もう片方の縁を取る）。</summary>
    [TestMethod]
    public void APropWithItsUsualGripGone_IsTakenByTheOther()
    {
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("prop", _ => new Hold(), _ => new StandGuard()));
        Play(game, 0.2f);
        var table = game.AddWeapon(WeaponKind.Table, game.Cpu.ChestPosition + new Vector3(0f, 1.5f, 0f), Quaternion.Identity);
        Play(game, Step);
        Assert.AreEqual(WeaponKind.Table, game.CpuSense.Prop!.Value.Kind);
        EraseAround(table, Weapon.GripOf(WeaponKind.Table), 0.1f);
        Play(game, Step);
        var prop = game.CpuSense.Prop!.Value;
        var s = game.World.GetState(table.Body.BodyId);
        var local = Vector3.Transform(prop.Grip - s.Position, Quaternion.Conjugate(s.Orientation));
        Assert.IsTrue(BoxingGame.HasCellsToHold(table, BoxingGame.WeaponHand, local), $"there is wood to hold at {local}");
    }

    /// <summary>点 <paramref name="at"/>（武器のローカル）から <paramref name="radius"/> 以内のセルを全部消す。</summary>
    private static void EraseAround(Weapon weapon, Vector3 at, float radius)
    {
        var grid = weapon.Body.Grid;
        var removed = new List<RemovedVoxel>();
        for (var i = 0; i < grid.CellCount; i++)
        {
            var (x, y, z) = grid.Coordinates(i);
            if (grid.MaterialAt(i) != 0 && Vector3.Distance(weapon.Body.GridCenterLocal + grid.CellCenter(x, y, z), at) <= radius)
            {
                grid.Break(i, removed);
            }
        }

        weapon.Body.UpdateMass();
    }

    /// <summary>武器を持つ腕を上腕で切る。</summary>
    private static void SeverWeaponArm(BoxingGame game)
    {
        var id = game.Cpu.UpperArmId(BoxingGame.WeaponHand);
        var grid = game.Cpu.Voxels!.PartOf(id)!.Body.Grid;
        var removed = new List<RemovedVoxel>();
        for (var i = 0; i < grid.CellCount; i++)
        {
            if (grid.MaterialAt(i) != 0 && Math.Abs(grid.Coordinates(i).X - (grid.Dimensions.X / 2)) <= 1)
            {
                grid.Break(i, removed);
            }
        }

        game.BreakBone(game.Cpu, game.Cpu.Voxels.BreakIfSevered(id)!, 1f);
        Play(game, 0.1f);
    }

    /// <summary>両手で握っていて、片方の手の所だけが無くなれば、残った手だけで持つ。</summary>
    [TestMethod]
    [DataRow(Hand.Left)]
    [DataRow(Hand.Right)]
    public void TwoHanded_OneHandsPlaceIsGone_TheOtherHandHoldsOn(Hand lost)
    {
        using var game = Armed(WeaponKind.Staff, twoHanded: true);
        Play(game, 2f);
        var kept = lost == Hand.Left ? Hand.Right : Hand.Left;
        Assert.AreEqual(BoxingGame.SupportHand, game.Cpu.SupportOf(BoxingGame.WeaponHand), "both hands on the staff");
        var staff = game.WeaponOf(game.Cpu)!;
        var (at, other) = (game.Cpu.GripX(lost)!.Value, game.Cpu.GripX(kept)!.Value);

        // 拳は握る点から棒の +X の側を包む: 上の手の握る点のすぐ手前から、失う手の側を全部消す（下の手の拳の中は、そこまで残る）。
        var cut = MathF.Max(at, other) - 0.01f;
        Erase(staff, at < other ? float.NegativeInfinity : cut, at < other ? cut : float.PositiveInfinity);
        Play(game, Step);
        Assert.IsFalse(game.Cpu.Wields(lost), "nothing is left for that hand");
        Assert.AreEqual(staff.Body.BodyId, game.Cpu.WieldedBody(kept), "the other hand holds it by itself");
        Assert.AreSame(game.Cpu, game.HolderOf(staff));
        Assert.AreEqual(kept != BoxingGame.WeaponHand, game.CpuSense.SelfWeapon.OffHand);
        var span = BoxingGame.SlideSpanLeft(staff)!.Value;
        Assert.IsTrue(at < other ? span.Min >= cut - 0.01f : span.Max <= cut + 0.01f, "and there is nothing to slide to where the staff is gone");
    }

    /// <summary>両手の間で断たれたら、利き手の側が元の剛体に残り、添えた手は（空の所に付いたままにならず）放す。</summary>
    [TestMethod]
    public void CutBetweenTheHands_TheMainHandKeepsItsPart_AndTheOtherLetsGo()
    {
        using var game = Armed(WeaponKind.Katana, twoHanded: true);
        Play(game, 2f);
        Assert.AreEqual(BoxingGame.SupportHand, game.Cpu.SupportOf(BoxingGame.WeaponHand));
        var sword = game.WeaponOf(game.Cpu)!;
        var main = game.Cpu.GripX(BoxingGame.WeaponHand)!.Value;
        var support = game.Cpu.GripX(BoxingGame.SupportHand)!.Value;
        Assert.IsNotNull(sword.Body.SplitAt(0, SliceAt(sword, main - (0.3f * (main - support))), takeHigh: true), "asked to take the blade's side off");
        Assert.IsGreaterThan(0.5f, game.CpuSense.SelfWeapon.Reach, "the blade's side stays: the main hand holds it");
        Erase(sword, float.NegativeInfinity, support + 0.09f); // 断面に残った端も、添えた手の中から消す
        Play(game, Step);
        Assert.AreSame(game.Cpu, game.HolderOf(sword));
        Assert.IsFalse(game.Cpu.Wields(BoxingGame.SupportHand), "nothing is left in the supporting hand");
    }

    /// <summary>握る指令（VR のグリップ）を出し続けても、握る所の無い武器を握り直さない・剛体を増やし続けない。折れた先も拾わない。</summary>
    [TestMethod]
    public void HoldingTheGripDown_DoesNotTakeUpAWeaponWithNoHandle()
    {
        using var game = Armed(WeaponKind.WoodenClub, grip: true);
        Play(game, 0.5f);
        var club = game.WeaponOf(game.Cpu)!;
        var height = game.World.GetState(club.Body.BodyId).Position.Y;
        Erase(club, float.NegativeInfinity, Weapon.HandleSpanOf(club.Kind).Max + 0.12f); // 柄のどこを掴んでも、拳の中に何も無い
        for (var t = 0f; t < 2f; t += Step)
        {
            game.Step(default, Step);
            Assert.IsNull(game.HolderOf(club), $"at {t:0.000} s");
        }

        // 歩の中で握り直しては放す、を繰り返していれば、頭は手の高さに浮いたまま（歩の終わりの持ち主だけでは分からない）。
        Assert.IsLessThan(height - 0.5f, game.World.GetState(club.Body.BodyId).Position.Y, "the head lies on the floor");
        Assert.IsTrue(game.Cpu.WearsGlove(BoxingGame.WeaponHand), "the hand is a bare fist");
        var bodies = game.Weapons.Count;
        Play(game, 1f);
        Assert.AreEqual(bodies, game.Weapons.Count, "no new bare fist is made every time round");
    }

    /// <summary>力の抜けた手（切れた腕の先）も、柄が無くなれば放す。</summary>
    [TestMethod]
    public void ADeadHand_LetsGoToo_WhenItsHandleIsGone()
    {
        using var game = Armed(WeaponKind.WoodenClub);
        Play(game, 0.5f);
        var club = game.WeaponOf(game.Cpu)!;
        var grip = game.Cpu.WieldedGrip(BoxingGame.WeaponHand)!.Value.X;
        SeverWeaponArm(game);
        Assert.AreEqual(1, game.Cpu.DeadGrips, "the dead hand still grips the club for a moment");

        Erase(club, float.NegativeInfinity, grip + 0.12f);
        Play(game, Step);
        Assert.AreEqual(0, game.Cpu.DeadGrips, "but not when there is nothing in it");
    }

    /// <summary>腕に生えた鎌は、根元で折れても・削れて分かれても、腕に付いた側が残る。</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ASickleClaw_KeepsTheRootOnTheArm(bool carved)
    {
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("claw", _ => new Hold(), _ => new StandGuard(), CpuWear: HandWear.SickleClaw));
        Play(game, 0.2f);
        var claw = game.GloveOf(game.Cpu, Hand.Right)!;
        Assert.AreEqual(WeaponKind.SickleClaw, claw.Kind);
        var whole = claw.Body.Grid.FilledCount;
        var root = Weapon.GripOf(claw.Kind).X;
        if (carved)
        {
            Erase(claw, root + 0.05f, root + 0.06f);
        }
        else
        {
            Assert.IsNotNull(claw.Body.SplitAt(0, SliceAt(claw, root + 0.05f), takeHigh: false), "asked to throw off the short root");
        }

        Play(game, Step);
        Assert.IsLessThan(whole / 2, claw.Body.Grid.FilledCount, "the blade fell off, the short root stays");
        Assert.AreEqual(claw.Body.BodyId, game.Cpu.WieldedBody(Hand.Right));
    }

    /// <summary>添える手だけに武器が残ったボットは、それを捨てて拳で戦う（その手で振る型は無い）。</summary>
    [TestMethod]
    public void ABotLeftWithTheWeaponInItsOffHand_ThrowsItAway()
    {
        var bot = new DisarmedFallback(new Hold(), new StandGuard());
        var sense = new FighterSense(default, 0.4789f, new Vector3(0f, 2.817f, 1.408f), new Vector3(0f, 2.535f, 1.408f), true, SelfArmed: true,
            SelfWeapon: new WeaponSense(true, 1f, 1.2f, OffHand: true));
        var command = bot.Read(sense, Step);
        Assert.IsTrue(command.Left.LetGo && command.Right.LetGo);
        Assert.IsTrue(bot.Discarded);
        Assert.IsFalse(new DisarmedFallback(new Hold(), new StandGuard()).Read(sense with { SelfWeapon = new WeaponSense(true, 1f, 1.2f) }, Step).Left.LetGo, "held in the main hand it is still worth using");
    }
}
