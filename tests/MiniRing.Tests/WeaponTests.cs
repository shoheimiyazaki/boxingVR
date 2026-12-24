using System.Numerics;
using Aigis.Foundation.Voxels;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 試合の世界に置いた鉄の剣と木の棍棒（<see cref="Weapon"/>）。実験場の各項目（<see cref="WeaponDrills.Trials"/>）を走らせ、
/// 刃は斬り・腹は止められ・強い振りは腕を落とし・切っ先は腹の中まで届き・棍棒は斬れず・鉄は木を欠き・木は鉄を欠けないことを確かめる。
/// どれも、触れた形と材質（<see cref="BoxerAnatomy"/> の力学の値）だけから出てくる。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class WeaponTests
{
    private static WeaponOutcome Run(string name, int frames = 34) // 0.56 s（人形の単位で 20 フレーム = 0.33 s）
    {
        var trial = WeaponDrills.Trials.Single(t => t.Name == name);
        using var game = WeaponDrills.StillMatch();
        var shot = trial.Setup(game);
        return WeaponDrills.Run(trial, game, shot, frames, 1f / 60f);
    }

    /// <summary>1 フレーム後の、打った武器の飛ぶ向きの速さ（止められたか）。</summary>
    internal static float SpeedAfterOneFrame(string name, int frames = 1)
    {
        var trial = WeaponDrills.Trials.Single(t => t.Name == name);
        using var game = WeaponDrills.StillMatch();
        var shot = trial.Setup(game);
        WeaponDrills.Run(trial, game, shot, frames, 1f / 60f);
        return Vector3.Dot(game.World.GetState(shot.Weapon.Body.BodyId).LinearVelocity, shot.Heading);
    }

    [TestMethod]
    public void TheSwordsEdge_CutsIntoTheForearm_ButItsFlat_IsStopped()
    {
        var edge = Run("sword-edge");
        var flat = Run("sword-flat");

        Assert.IsGreaterThan(2, edge.Lost(VoxelTissue.Flesh), "the edge cuts skin and muscle");
        // 平らな面そのものの当たり（最初の接触）は、体の 14 mm のボクセルの角に斜めに当たって皮膚が少し擦れる程度。
        // （手に持っていない剣は、中心から外れて腹を打たれると長さの軸まわりに速く回り、回ってきた刃が後から当たる。それは刃の仕事。）
        // 2026-11-24（PhysicsVersion 93）: セルは刃がその奥行きを斬り抜けたときに断たれるので、ふつうの振りの刃も最初の接触で断つセルは 0〜2 と少ない。
        // 最初の接触でなく、腹が最初に触れたときに壊したセルが刃の斬った肉の 1/3 より少ないかで見る。
        Assert.IsLessThan(edge.Lost(VoxelTissue.Flesh) / 3f, flat.FirstContactLost, "the flat itself breaks little");
        // 2026-11-25（PhysicsVersion 105）: 剣が実物の重さ（0.88 → 1.19 kg）になり、同じ速さで当たる剣の運動量が増えたので、前腕に止められた後の速さの
        // 固定の上限（5.035 m/s、軽い剣で決めた値）は物理として当てはまらない（重い物ほど止まりにくい）。同じビルドの中で、腹で打った剣は、刃で斬り込んだ剣より
        // 前腕に止められる（1 コマ後に遅い）ことを見る。
        // 1 コマ（1/60 s）では重い剣はまだ前腕に届き切らず、腹も刃も同じ速さ（5.70 m/s）なので、当たった後で比べる。
        // 2026-12-01（手に持つ武器の当たりを 2 歩に 1 度にした: BoxingGame.WeaponContactEvery 既定 2、docs/PERFORMANCE.md §12.8）: 比べる時刻を 4 コマ後から 3 コマ後へ。
        // 手に持たない剣の当たりを 2 歩おきの区間で掃くと、刃は最初に見つかったときに 1 歩ぶん深く入っていて、押し戻されて跳ね返る（4 コマ後の刃は −0.75 m/s まで戻り、
        // 10 コマ後に −0.99 m/s。毎歩なら −0.05 m/s のまま）。腹の剣は 3 コマ後に −0.45 m/s で止まったまま。跳ね返りの大きさは物理の量というより最初に見つかる深さの差なので、
        // 跳ね返る前の 3 コマ後（毎歩: 刃 0.32・腹 −0.32 m/s、2 歩おき: 刃 0.15・腹 −0.45 m/s）で「腹のほうが前腕に止められる」を見る（比べる向きと強さは変えない）。
        var flatSpeed = SpeedAfterOneFrame("sword-flat", 3);
        var edgeSpeed = SpeedAfterOneFrame("sword-edge", 3);
        Console.WriteLine($"3 コマ後の速さ: 腹 {flatSpeed:0.00} m/s、刃 {edgeSpeed:0.00} m/s");
        // 2026-12-04（体の版 116、クーロン摩擦）: 3 コマ後の腹は 0.35 m/s（前は −0.45）になり、刃（0.15）より遅いとは言えなくなった。刃の値は摩擦で変わらない。
        // 比べ方が時刻の差に頼っていた: 腹は 1 コマ目から前腕に触れて 5.70 → 3.79 m/s と落ち始めるが、刃は 2 コマ目に初めて触れる（5.70 → 2.63）ので、
        // 同じ 3 コマ後では腹のほうが 1 コマ先の段階にあるだけだった（触れてからの同じコマ数で見ると、1 コマ目の落ち方は腹 1.9・刃 3.1 m/s で、刃のほうが大きく止められる。
        // 旧摩擦でも同じ）。前腕の受け取る運動量は腹と刃でほぼ同じ（ピーク 6.1 と 6.2 kg·m/s ≒ 剣の 1.19 kg × 5.7 m/s = 6.8 kg·m/s の 9 割）で、
        // 「腹のほうが止められる」は物理の量としては出ていない。腹と刃の違いは斬るか斬らないか（上の欠けたセル）で、止まる点は同じ: 前腕はどちらの剣も
        // 3 コマ後に打ち出しの速さの 1/10 以下まで止める（旧・新の摩擦とも）。
        var launch = WeaponDrills.OrdinarySpeed;
        Assert.IsLessThan(0.1f * launch, flatSpeed, "the arm stops the flat");
        // 2026-12-24（体の版 171・材料 9）: 刃は前腕の面の傾きで逸らされなくなり、弾かれず（前は 4 コマ後から −1.0 m/s で跳ね返った）、肉に食い込んだまま腕と一緒に動く
        // （3 コマ後 1.49・6 コマ後 1.32・12 コマ後 0.63 m/s）。止まる = 打ち出しの速さの大半を失い、その後も遅くなり続ける、で見る。
        var later = SpeedAfterOneFrame("sword-edge", 12);
        Assert.IsLessThan(0.35f * launch, edgeSpeed, "the arm takes most of the speed of the edge that cuts into it, within the same few frames");
        Assert.IsLessThan(edgeSpeed, MathF.Abs(later), "and goes on slowing it: the edge stays in the flesh and does not cut on through");
        Assert.AreEqual(0, edge.WeaponLost + flat.WeaponLost, "flesh does not hurt iron");
    }

    [TestMethod]
    public void AnOrdinarySlash_StopsInTheBone_AHardOne_TakesTheArmOff()
    {
        var ordinary = Run("sword-edge");
        Assert.IsGreaterThan(0, ordinary.Lost(VoxelTissue.Flesh));
        Assert.IsFalse(ordinary.Severed, "the bone stops an ordinary slash");

        var hard = Run("sword-hard");
        Assert.IsGreaterThan(0, hard.Lost(VoxelTissue.Bone));
        Assert.IsTrue(hard.Severed, "a hard slash cuts through the bone");
    }

    [TestMethod]
    public void AThrust_ReachesTheGuts_WhereTheClubDoesNot()
    {
        Assert.IsGreaterThan(0, Run("sword-thrust").Lost(VoxelTissue.Organ), "the point goes in to the gut");
        Assert.AreEqual(0, Run("club-thrust").Lost(VoxelTissue.Organ), "the club's end does not");
    }

    [TestMethod]
    public void TheClub_DoesNotCut_ButIsStoppedByTheArm()
    {
        var blow = Run("club-swing", frames: 1);
        Assert.IsLessThan(3, blow.BodyLost.Values.Sum(), "no cut (a scuff of skin at most)");
        Assert.AreEqual(0, blow.Lost(VoxelTissue.Bone));
        // 頭の側で当たるので、当たった点は止まっても棍棒は回りながら重心の速さを少し残す。
        Assert.IsLessThan(7.553f, SpeedAfterOneFrame("club-swing"), "the arm takes a good part of the club's momentum");
    }

    [TestMethod]
    public void TheIronEdge_NotchesTheClub_AndStaysWhole()
    {
        var clash = Run("edge-on-club", frames: 10);
        Assert.IsGreaterThan(0, clash.TargetLost, "the edge bites into the wood");
        Assert.AreEqual(0, clash.WeaponLost, "the iron is not hurt");
    }

    [TestMethod]
    public void TheClub_CannotNotchTheSwordsFlat()
    {
        var clash = Run("club-on-flat", frames: 10);
        Assert.IsGreaterThan(0f, clash.PeakPressure, "they meet");
        Assert.AreEqual(0, clash.TargetLost, "wood cannot cut iron");
    }

    [TestMethod]
    public void Weapons_AreDrawnAsVoxelVolumes()
    {
        using var game = WeaponDrills.StillMatch();
        var before = game.BuildVoxelVolumes().Count;
        game.AddWeapon(WeaponKind.IronSword, BoxingGame.RingCenter + new Vector3(0.8451f, 0.8451f, 0f), Quaternion.Identity);
        game.AddWeapon(WeaponKind.WoodenClub, BoxingGame.RingCenter + new Vector3(-0.8451f, 0.8451f, 0f), Quaternion.Identity);
        Assert.AreEqual(before + 2, game.BuildVoxelVolumes().Count);
    }

    [TestMethod]
    public void TheSword_IsIronWithAWoodenGrip_AndTheClubIsAllWood()
    {
        var sword = Weapon.Build(WeaponKind.IronSword);
        var club = Weapon.Build(WeaponKind.WoodenClub);
        Assert.IsGreaterThan(sword.Remaining(BoxerAnatomy.Wood) * 3, sword.Remaining(BoxerAnatomy.Iron));
        Assert.IsGreaterThan(0, sword.Remaining(BoxerAnatomy.Wood));
        Assert.AreEqual(0, club.Remaining(BoxerAnatomy.Iron));
        Assert.IsGreaterThan(1000, club.Remaining(BoxerAnatomy.Wood));
    }

    [TestMethod]
    public void EveryMaterial_StatesHowItStandsUpToAContact()
    {
        var palette = BoxerAnatomy.Palette;
        for (var m = 1; m < palette.Count; m++)
        {
            Assert.IsNotNull(palette[(byte)m].Mechanics, palette[(byte)m].Name);
        }

        Assert.IsNotNull(palette[BoxerAnatomy.Iron].Mechanics!.Tensile, "iron can snap");
        Assert.IsNotNull(palette[BoxerAnatomy.Wood].Mechanics!.Tensile, "wood can snap");
        Assert.IsNotNull(palette[BoxerAnatomy.Bone].Mechanics!.Tensile, "bone carries a limb's bending: it snaps where a blow bends it too far");
        Assert.IsNull(palette[BoxerAnatomy.Muscle].Mechanics!.Tensile, "flesh only adds its mass to the limb as a beam");
        Assert.IsGreaterThan(palette[BoxerAnatomy.Muscle].Mechanics!.Strength, palette[BoxerAnatomy.Skin].Mechanics!.Strength, "skin is tougher than muscle");
        Assert.IsGreaterThan(palette[BoxerAnatomy.Skin].Mechanics!.Strength * 10f, palette[BoxerAnatomy.Bone].Mechanics!.Strength);
        Assert.IsGreaterThan(palette[BoxerAnatomy.Wood].Mechanics!.Strength * 10f, palette[BoxerAnatomy.Iron].Mechanics!.Strength);
    }
}
