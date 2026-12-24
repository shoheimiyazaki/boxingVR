using System.Numerics;
using MiniRing.Motion;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 2026-11-25（PhysicsVersion 100）: 武器を握る手は、素手と同じボクセルの握り拳（<see cref="GripHand"/>）。2026-12-16: 柄は掌を横切り、手は上から添える。柄の上に置く位置の決め方。
/// </summary>
[TestClass]
public sealed class GripHandTests
{
    [TestMethod]
    public void TheHandSitsOnItsGrip_UnlessTheGuardIsInTheWay()
    {
        var (back, front) = GripHand.Extent(GripHand.DefaultObliqueRadians);
        var span = Weapon.HandleSpanOf(WeaponKind.IronSword);
        var grip = Weapon.GripOf(WeaponKind.IronSword).X;
        var center = GripHand.Centers(span, [grip], GripHand.DefaultObliqueRadians)[0];
        Assert.IsLessThanOrEqualTo(span.Max + 1e-5f, center + front, "the hand stops behind the guard");
        Assert.IsTrue(center - back <= grip + 1e-5f && grip <= center + front + 1e-5f, "and still holds the grip point");

        // 棒（鍔が無い）: 手は握る所そのものに。
        var staff = Weapon.HandleSpanOf(WeaponKind.Staff);
        Assert.AreEqual(0.1f, GripHand.Centers(staff, [0.1f], GripHand.DefaultObliqueRadians)[0], 1e-6f);
    }

    [TestMethod]
    public void TwoHandsOnOneHandle_DoNotOverlap_AndEachHoldsItsGrip()
    {
        foreach (var kind in new[] { WeaponKind.Katana, WeaponKind.Longsword, WeaponKind.WoodenClub, WeaponKind.Staff })
        {
            var (top, bottom) = Weapon.TwoHandGripsOf(kind);
            var span = Weapon.HandleSpanOf(kind);
            var (back, front) = GripHand.Extent(Weapon.HandleObliqueOf(kind));
            var centers = GripHand.Centers(span, [top.X, bottom.X], Weapon.HandleObliqueOf(kind));
            var (upper, lower) = centers[0] >= centers[1] ? (centers[0], centers[1]) : (centers[1], centers[0]); // 六尺棒は左手が +X の側
            Assert.IsGreaterThanOrEqualTo(lower + front - 1e-5f, upper - back, $"{kind}: the top hand is above the bottom hand (back {back} front {front} centers {centers[0]} {centers[1]} grips {top.X} {bottom.X} span {span})");
            for (var i = 0; i < 2; i++)
            {
                var grip = i == 0 ? top.X : bottom.X;
                Assert.IsTrue(centers[i] - back <= grip + 1e-5f && grip <= centers[i] + front + 1e-5f, $"{kind}: hand {i} holds its grip");
            }
        }
    }

    [TestMethod]
    public void TheGrippingHandIsAsHeavyAsTheBareFist_InEitherHand()
    {
        // 握る手の質量 = 素手の拳と同じ組織の、密度 × 体積（見た目と質量が同じ: CLAUDE.md §1.7）。柄を掌に横切らせて回しても（左手は鏡にしても）組織は減らない。
        var bare = Weapon.Build(WeaponKind.Fist);
        foreach (var hand in new[] { Hand.Right, Hand.Left })
        {
            _ = new BareHandState().Placed(GripHand.Pose, out var grip, GripHand.Held(Weapon.HandleRadiusAt(WeaponKind.IronSword, 0f)), GripHand.Placement(hand, Weapon.HandleObliqueOf(WeaponKind.Katana)));
            Assert.AreEqual(bare.FilledCount, grip.FilledCount, $"{hand}: the handle pushes tissue aside, it does not remove any");
            Assert.AreEqual(Weapon.MassOf(bare), Weapon.MassOf(grip), 1e-4f, $"{hand}: the gripping hand is the same tissue as the bare fist");
        }
    }

    [TestMethod]
    public void TheHandleCrossesThePalm_TheBladeLeavesOnTheThumbSide_AndTheWristSitsOnTheSpineSide()
    {
        // 2026-12-16（ユーザーの指定「上から手を添えるような持ち方」）: 柄は掌を横切り（前腕の延長ではない）、刃は親指の側へ出る。手首の点は柄の峰（+Y）の側・
        // 柄頭の側にあり、左右の手で横（Z）の側が鏡になる。
        foreach (var hand in new[] { Hand.Right, Hand.Left })
        {
            var handle = GripHand.HandleInHand(hand, Weapon.HandleObliqueOf(WeaponKind.Katana));
            var fingers = GripHand.ToWeapon(Vector3.UnitX, hand, Weapon.HandleObliqueOf(WeaponKind.Katana)); // 指先の向き（物のローカル）
            var blade = Vector3.UnitX;
            var angle = MathF.Acos(Vector3.Dot(fingers, blade)) * 180f / MathF.PI;
            Assert.AreEqual(90f - (Weapon.HandleObliqueOf(WeaponKind.Katana) * 180f / MathF.PI), angle, 0.01f, $"{hand}: the handle crosses the palm, not along the forearm");
            Assert.IsGreaterThan(0.75f, Vector3.Dot(handle, new Vector3(0f, 0f, GripHand.ThumbSign(hand))), $"{hand}: the blade leaves on the thumb side (across the palm, cos 35° = 0.82)");
            var wrist = GripHand.WristFromHandle(hand, Weapon.HandleObliqueOf(WeaponKind.Katana));
            Assert.IsGreaterThan(0.05f, wrist.Y, $"{hand}: the wrist sits on the spine side of the handle (the hand rests on it from above)");
            Assert.IsLessThan(0f, wrist.X, $"{hand}: and toward the pommel");
            var q = GripHand.WeaponInHand(hand, Weapon.HandleObliqueOf(WeaponKind.Katana));
            Assert.AreEqual(1f, Vector3.Dot(Vector3.Transform(Vector3.UnitX, q), handle), 1e-5f, $"{hand}: the weapon's X is the handle");
        }

        Assert.AreEqual(GripHand.WristFromHandle(Hand.Right, Weapon.HandleObliqueOf(WeaponKind.Katana)).Z, -GripHand.WristFromHandle(Hand.Left, Weapon.HandleObliqueOf(WeaponKind.Katana)).Z, 1e-6f, "the two hands are mirror images");
    }
}

/// <summary>試合の中の握る拳: 両手の刀・放す・傷の引き継ぎ。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class GripHandMatchTests
{
    private const float Dt = 1f / 240f;
    private static readonly Vector3 Head = new(0f, 1.62f, 0f);

    private static float Bones(Aigis.Foundation.Voxels.VoxelGrid grid) => grid.Remaining(BoxerAnatomy.HandBone);

    [TestMethod]
    public void BothHandsOnTheKatana_AreVoxelFists_ThatAddTheirMass_AndLettingGoKeepsTheirWounds()
    {
        using var game = new BoxingGame(FighterTuning.Default with { PlayerFatigue = false }, corners: SwordTraining.Corners(WeaponKind.Katana, 2.535f));
        var mapper = new VrPlayerMapper(weaponMode: true) { GripHolds = true, FirstPerson = true, HeldWeapon = WeaponKind.Katana };
        void Run(float left, float right, float seconds)
        {
            var frame = new VrRawFrame(Head, Quaternion.Identity, new Vector3(-0.1f, 1.3f, -0.3f), new Vector3(0.1f, 1.3f, -0.35f), true, true,
                Vector2.Zero, Vector2.Zero, left, right, false, true, Quaternion.Identity, Quaternion.Identity);
            for (var i = 0; i < (int)(seconds * 240f); i++)
            {
                game.Step(mapper.Read(frame, game.PlayerSense, Dt), Dt);
            }
        }

        Run(1f, 1f, 2.2f); // 柄が掌を 35° 斜めに渡る握り（体の版 133）では手首の点が柄頭の側へ 2.5 cm 下がり、横に置いた左の手が添えるまで 1.7 秒より少し長い
        Assert.IsTrue(game.Player.Wields(Hand.Left) && game.Player.Wields(Hand.Right), "両手で持つ");
        var katana = game.WeaponOf(game.Player)!;
        var fists = katana.Hands.Where(h => h.Occupied).ToList();
        Assert.HasCount(2, fists, "両手とも柄を握る拳");
        Assert.IsTrue(game.Player.FistCovered(Hand.Left) && game.Player.FistCovered(Hand.Right), "球は描かない");
        var bare = Bones(Weapon.Build(WeaponKind.Fist));
        foreach (var fist in fists)
        {
            Assert.AreEqual(bare, Bones(fist.Body.Grid), "素手と同じ手の骨");
        }

        var expected = Weapon.MassOf(WeaponKind.Katana);
        Assert.AreEqual(expected, game.World.GetMass(katana.Body.BodyId), expected * 0.02f, "刀の剛体は刀だけの重さ（手の質量は前腕の側）");
        var forearmBase = game.Player.Voxels!.PartOf(game.Player.ForearmId(Hand.Right))!.Body;
        Assert.IsTrue(forearmBase.HasPointMass(0, Weapon.MassOf(fists[0].Body.Grid)) || forearmBase.HasPointMass(0, Weapon.MassOf(fists[1].Body.Grid)), "握る手の組織は前腕の質量に足されている");

        // 拳は柄の上で重ならない。
        var x = fists.Select(f => f.GridCenterLocal.X).Order().ToList();
        Assert.IsGreaterThanOrEqualTo(GripHand.Extent(Weapon.HandleObliqueOf(WeaponKind.Katana)).Back + GripHand.Extent(Weapon.HandleObliqueOf(WeaponKind.Katana)).Front - (0.5f * HandSkeleton.Cell), x[1] - x[0]);

        // 右の拳の骨を 1 つ削ってから両手を放す: 右手にはめ直す素手の拳は、削れたまま。
        var right = katana.GripHandFor(game.Player, Hand.Right, create: false)!;
        var grid = right.Body.Grid;
        var bone = Enumerable.Range(0, grid.CellCount).First(i => grid.MaterialAt(i) == BoxerAnatomy.HandBone);
        grid.SetCellState(bone, (0, 0f, false, 0f));
        Run(0f, 0f, 1.5f);
        Assert.IsFalse(game.Player.Wields(Hand.Right) || game.Player.Wields(Hand.Left), "放した");
        Assert.IsFalse(right.Occupied, "放した手の拳は刀から外れる");
        Assert.AreEqual(Weapon.MassOf(WeaponKind.Katana), game.World.GetMass(katana.Body.BodyId), Weapon.MassOf(WeaponKind.Katana) * 0.02f, "刀は刀の重さに戻る");
        var bareFist = game.GloveOf(game.Player, Hand.Right);
        Assert.IsNotNull(bareFist, "放した手には素手の拳");
        Assert.AreEqual(WeaponKind.Fist, bareFist.Kind);
        Assert.AreEqual(bare - 1, Bones(bareFist.Body.Grid), "手の傷は手と一緒");
    }

    /// <summary>
    /// 回帰（2026-12-16、2026-12-18 の統合で直した）: 柄を放した生きた手は、放した刀の格子の箱から離れたら素手の拳になる（放した歩にはめると VR の片手持ちの刀が振れた）。
    /// 柄に重なって始まった拳は、柄と打ち合わない（拳の骨が削れない）。
    /// </summary>
    [TestMethod]
    public void ALiveHandThatLetsGo_IsABareFistOnceClear_AndDoesNotCutItselfOnTheHandle()
    {
        using var game = new BoxingGame(FighterTuning.Default with { PlayerFatigue = false }, corners: SwordTraining.Corners(WeaponKind.Katana, 2.535f));
        var mapper = new VrPlayerMapper(weaponMode: true) { GripHolds = true, FirstPerson = true, HeldWeapon = WeaponKind.Katana };
        void Step(float grip)
        {
            var frame = new VrRawFrame(Head, Quaternion.Identity, new Vector3(-0.1f, 1.3f, -0.3f), new Vector3(0.1f, 1.3f, -0.35f), true, true,
                Vector2.Zero, Vector2.Zero, grip, grip, false, true, Quaternion.Identity, Quaternion.Identity);
            game.Step(mapper.Read(frame, game.PlayerSense, Dt), Dt);
        }

        for (var i = 0; i < (int)(1.7f * 240f); i++)
        {
            Step(1f);
        }

        Assert.IsTrue(game.Player.Wields(Hand.Right), "刀を握っている");
        var steps = 0;
        while (game.Player.Wields(Hand.Right) && steps++ < 240)
        {
            Step(0f);
        }

        Assert.IsFalse(game.Player.Wields(Hand.Right), "放した");
        // 2026-12-18 の統合（体の版 143）: 生きた手は、放した刀の格子の箱から離れてから素手の拳になる（master と同じ。放した歩にはめると VR の片手持ちの刀が振れた）。
        var wait = 0;
        while (!game.Player.FistCovered(Hand.Right) && wait++ < 240)
        {
            Step(0f);
        }

        var fist = game.GloveOf(game.Player, Hand.Right);
        Assert.IsTrue(game.Player.FistCovered(Hand.Right) && fist is { Kind: WeaponKind.Fist }, $"放した刀が離れたら（1 秒以内に）素手の拳（{wait} 歩）");
        var bones = Bones(fist!.Body.Grid);
        for (var i = 0; i < 120; i++)
        {
            Step(0f);
        }

        Assert.AreEqual(bones, Bones(fist.Body.Grid), "放した柄に重なって始まった拳は、柄で削れない");
    }

    /// <summary>
    /// 回帰（2026-12-16、ユーザーの指摘「切られた腕の先が古い球体の拳になる」）: 刀を握った腕が前腕で切り落とされ、力の抜けた手が刀を放すと、
    /// 手は何にも覆われず、描画は昔の球（肌色の小さな拳）を描いていた。切り落とされた手も、素手と同じボクセルの拳（同じ手の傷のまま）を
    /// 破片の先にはめたままぶら下がる（素手の拳をはめていた腕が切れたときと同じ: 力の抜けた手の、はめた物）。
    /// </summary>
    [TestMethod]
    public void ACutOffHand_ThatLetsGoOfTheKatana_IsTheVoxelFist_NotTheOldSphere()
    {
        using var game = new BoxingGame(seed: 1, corners: SwordTraining.Corners(WeaponKind.Katana, 2.535f));
        void Play(float seconds)
        {
            for (var i = 0; i < (int)(seconds * 240f); i++)
            {
                game.Step(default, Dt);
            }
        }

        Play(1.7f);
        var f = game.Cpu;
        Assert.IsTrue(f.Wields(Hand.Right), "刀を握っている");
        var katana = game.WeaponOf(f)!;
        var grip = katana.GripHandFor(f, Hand.Right, create: false)!;
        Assert.IsTrue(grip.Occupied, "右手は柄を握る拳");
        var grid = grip.Body.Grid;
        var bone = Enumerable.Range(0, grid.CellCount).First(i => grid.MaterialAt(i) == BoxerAnatomy.HandBone);
        grid.SetCellState(bone, (0, 0f, false, 0f)); // 手の傷: 切り落とされた手に残るか

        // 右の前腕を肘から 3 割の所で断つ（スライスを消して骨を切る）。
        var forearm = f.ForearmId(Hand.Right);
        var part = f.Voxels!.PartOf(forearm)!;
        var cells = part.Body.Grid;
        var n = cells.Dimensions.X;
        var cutAt = part.DistalHigh ? (int)(n * 0.3f) : n - 1 - (int)(n * 0.3f);
        var axis = part.SeverAxis ?? 0;
        var removed = new List<Aigis.Foundation.Voxels.RemovedVoxel>();
        for (var i = 0; i < cells.CellCount; i++)
        {
            var c = cells.Coordinates(i);
            if ((axis == 0 ? c.X : axis == 1 ? c.Y : c.Z) == cutAt && cells.MaterialAt(i) != 0)
            {
                cells.Break(i, removed);
            }
        }

        var broken = f.Voxels.BreakIfSevered(forearm);
        Assert.IsNotNull(broken, "前腕が断たれた");
        game.BreakBone(f, broken, 1f);
        Assert.IsTrue(f.ArmSevered(Hand.Right));

        // 力の抜けた手が刀を放し、破片が刀から離れるまで。
        Play(5.5f); // 力の抜けた手は約 5 秒で刀を放す（握りの力 exp(−t / 0.84 s) が手と刀の軽い方の重さを下回る）。手は柄の上に重なったまま止まる
        Assert.IsFalse(grip.Occupied, "切り落とされた手は刀を放した");
        Assert.IsTrue(f.FistCovered(Hand.Right), "切り落とされた手に球を描かない");
        var fist = game.GloveOf(f, Hand.Right);
        Assert.IsNotNull(fist, "切り落とされた手は素手のボクセルの拳");
        Assert.AreEqual(WeaponKind.Fist, fist.Kind);
        Assert.AreEqual(f.GloveBody(Hand.Right), f.DeadHandOn(fist.Body.BodyId)?.Hand, "拳は切り落とされた破片の先に付いている");
        Assert.AreEqual(Bones(Weapon.Build(WeaponKind.Fist)) - 1, Bones(fist.Body.Grid), "手の傷は切り落とされた手と一緒");
        Assert.IsLessThan(0.12f, Vector3.Distance(game.World.GetState(fist.Body.BodyId).Position, f.GloveCenter(Hand.Right)), "拳は手の所にある");
    }
}
