using System.Numerics;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 出血と脳の酸素（2026-12-16、<see cref="Fighter"/> の Circulation・docs/VOXEL_DAMAGE.md「出血と脳の酸素」）: 見えている傷（切れた動脈・臓器の残り）だけが
/// 血の量・圧・脳へ届く酸素を通って意識へつながること。値の写しは持たず、傷の無い体との比べ・傷の大きさの順・時間の順で確かめる。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class BleedingTests
{
    private const float Step = 1f / 60f;

    [TestMethod]
    public void UnhurtBody_DoesNotBleed_AndTheBrainStaysFull()
    {
        using var game = WeaponDrills.StillMatch();
        Run(game, 5f);
        var cpu = game.Cpu;
        Assert.AreEqual(0f, cpu.BloodLoss, "傷の無い体は血を失わない");
        Assert.AreEqual(0f, cpu.BleedRate);
        Assert.AreEqual(1f, cpu.BrainPerfusion, "傷の無い体の脳の働きは満ちている（意識は今までと同じ）");
        Assert.AreEqual(0f, cpu.BrainDebt);
        Assert.IsTrue(cpu.CardiacOutput > 0f && cpu.BloodVolume > 0f);
    }

    [TestMethod]
    public void CutArmArtery_BleedsSteadily_ButTheFighterKeepsGoing()
    {
        using var game = WeaponDrills.StillMatch();
        var cpu = game.Cpu;
        BleedWound.CutArtery(cpu, cpu.Parts.LeftUpperArm, 1f);
        var losses = new List<float>();
        for (var i = 0; i < 4; i++)
        {
            Run(game, 5f);
            losses.Add(cpu.BloodLoss);
        }

        Assert.IsTrue(losses[0] > 0f, "上腕の動脈が断たれれば血が出る");
        for (var i = 1; i < losses.Count; i++)
        {
            Assert.IsTrue(losses[i] > losses[i - 1], $"出血は続く: {string.Join(", ", losses)}");
        }

        Assert.IsTrue(cpu.Consciousness >= FighterTuning.Default.FullToneConsciousness,
            $"腕の動脈の出血は秒〜分で効く: 20 秒ではまだ戦える（意識 {cpu.Consciousness}、喪失 {cpu.BloodLoss:P1}）");
        Assert.IsFalse(cpu.IsDead);
    }

    [TestMethod]
    public void BothCarotidsCut_StillSwingsForSeconds_ThenFaints()
    {
        using var game = WeaponDrills.StillMatch();
        var cpu = game.Cpu;
        BleedWound.CutArtery(cpu, cpu.Parts.Head, 1f, axis: 1);
        Run(game, 2f);
        var knockout = FighterTuning.Default.KnockoutConsciousness;
        Assert.IsTrue(cpu.Consciousness >= knockout, $"脳の酸素の蓄えで数秒はまだ意識がある（2 秒で {cpu.Consciousness}）");
        var faintAt = float.NaN;
        for (var t = 2f; t < 40f; t += Step)
        {
            game.Step(default, Step);
            if (cpu.Consciousness < knockout)
            {
                faintAt = t;
                break;
            }
        }

        Assert.IsFalse(float.IsNaN(faintAt), "両方の頸動脈が断たれれば数十秒のうちに意識を失う");
        Assert.IsTrue(cpu.BrainSupply < 1f, "頭へ入る流れが減っている");
    }

    [TestMethod]
    public void HeartWound_FaintsBeforeTheBloodRunsOut()
    {
        using var game = WeaponDrills.StillMatch();
        var cpu = game.Cpu;
        BleedWound.RemoveOrgan(cpu, BoxerAnatomy.Heart, 0.44f);
        var faintAt = float.NaN;
        for (var t = 0f; t < 60f; t += Step)
        {
            game.Step(default, Step);
            if (cpu.Consciousness < FighterTuning.Default.KnockoutConsciousness)
            {
                faintAt = t;
                break;
            }
        }

        Assert.IsFalse(float.IsNaN(faintAt), "心臓の 4 割を失えば、押し出す圧が落ちて 1 分のうちに意識を失う");
        Assert.IsTrue(cpu.BloodLoss < FighterTuning.Default.ArrestLoss, "倒れるのは血が尽きる前（圧が落ちた脳の酸素の不足で）");
        Assert.IsTrue(cpu.BleedRate > 0f, "心臓の傷からも血が出る");
    }

    [TestMethod]
    public void BiggerArteries_BleedFaster()
    {
        float FirstRate(Func<Fighter, int> part)
        {
            using var game = WeaponDrills.StillMatch();
            BleedWound.CutArtery(game.Cpu, part(game.Cpu), 1f);
            Run(game, 0.1f);
            return game.Cpu.BleedRate;
        }

        var arm = FirstRate(f => f.Parts.LeftUpperArm);
        var thigh = FirstRate(f => f.Parts.LeftThigh);
        var aorta = FirstRate(f => f.Parts.Chest);
        Assert.IsTrue(arm > 0f && arm < thigh && thigh < aorta, $"養う組織が多い（太い）動脈ほど速く出る: 上腕 {arm}・腿 {thigh}・大動脈 {aorta} m³/s");
    }

    /// <summary>
    /// 首の頸動脈は肉の材質のまま、出血のモデルだけが数える（回帰: 動脈の材質で塗ると当たりの形の分け方が変わり、傷の無い刀の試合まで変わって
    /// WristRangeTests などが落ちた）。左右に 1 本ずつの管がある。
    /// </summary>
    [TestMethod]
    public void Carotids_AreCountedByTheBloodModel_ButTheNeckStaysMuscle()
    {
        using var game = WeaponDrills.StillMatch();
        var body = game.Cpu.Voxels!;
        var head = body.PartOf(game.Cpu.Parts.Head)!;
        var map = Vasculature.Of(body);
        var cells = map.CellsOf(head).ToList();
        Assert.AreEqual(2, map.TubesOf(head).Count(), "左右の頸動脈");
        Assert.IsTrue(cells.All(i => head.Body.Grid.AtIndex(i) == BoxerAnatomy.Muscle), "頸動脈の壁は肉の材質");
        Assert.AreEqual(0, head.Body.Grid.Initial(BoxerAnatomy.Artery), "頭の格子に動脈の材質を塗らない");

        // 首の前（頸椎より前・気管の両脇）を、縦につながって通る（2026-12-25、ユーザーの指定「前に吹き出しやすい位置に」）。
        var grid = head.Body.Grid;
        var spine = Enumerable.Range(0, grid.CellCount).Where(i => grid.AtIndex(i) == BoxerAnatomy.Cord).Select(i => grid.Coordinates(i)).ToList();
        var middle = (grid.Dimensions.X - 1) / 2f;
        for (var tube = 0; tube < 2; tube++)
        {
            var wall = map.CellsOf(head, tube).Select(i => grid.Coordinates(i)).ToList();
            Assert.IsTrue(wall.All(c => c.Z > spine.Max(s => s.Z)), "脊髄より前");
            Assert.AreEqual(1, wall.Select(c => Math.Sign(c.X - middle)).Distinct().Count(), "左右のどちらかの側だけを通る");
            Assert.AreEqual(BoxerSpine.NeckRows, wall.Select(c => c.Y).Distinct().Count(), "首のどの高さで断たれても切れる");
        }
    }

    [TestMethod]
    public void ArteryOpening_PartialCutBleedsMoreThanAFullTransection()
    {
        var retraction = FighterTuning.Default.ArteryRetraction;
        Assert.AreEqual(0f, Fighter.ArteryOpening(0f, retraction));
        Assert.IsTrue(Fighter.ArteryOpening(0.8f, retraction) > Fighter.ArteryOpening(1f, retraction), "断たれきった動脈は縮んで、途中まで切れた動脈より少ない");
        Assert.IsTrue(Fighter.ArteryOpening(0.2f, retraction) < Fighter.ArteryOpening(0.5f, retraction), "小さな裂け目ほど少ない");
    }

    [TestMethod]
    public void PressureOfLoss_HoldsWhileCompensated_ThenCollapsesToZero()
    {
        var t = FighterTuning.Default;
        Assert.AreEqual(1f, Fighter.PressureOfLoss(0f, t));
        var last = 1f;
        for (var loss = 0f; loss <= 1f; loss += 0.01f)
        {
            var p = Fighter.PressureOfLoss(loss, t);
            Assert.IsTrue(p <= last + 1e-6f, $"血を失うほど圧は下がるか同じ（喪失 {loss}）");
            last = p;
        }

        Assert.IsTrue(Fighter.PressureOfLoss(t.CompensatedLoss, t) >= 1f - t.CompensatedDrop - 1e-6f, "代償の範囲では圧を保つ");
        Assert.AreEqual(0f, Fighter.PressureOfLoss(t.ArrestLoss, t), "血が心臓を満たせなければ圧は 0（心停止）");
    }

    [TestMethod]
    public void ConsciousnessBreakdown_SplitsTheSameFormula_AndNamesWhatHoldsItDown()
    {
        using var game = WeaponDrills.StillMatch();
        var cpu = game.Cpu;
        Run(game, 0.5f);
        var tuning = FighterTuning.Default;
        var whole = cpu.ConsciousnessBreakdown();
        Assert.AreEqual("none", whole.Limiter, "傷の無い体に足かせは無い");
        Assert.AreEqual(cpu.Consciousness, Math.Clamp(whole.Clear - whole.Concussion, 0f, 1f), 1e-6f, "内訳は意識の式そのもの");

        // 脳しんとう: 待てば抜ける。待つ秒 = 線を越えるまでに抜ける量 ÷ 抜ける速さ。
        cpu.Concussion = 1f;
        var dazed = cpu.ConsciousnessBreakdown();
        Assert.AreEqual("concussion", dazed.Limiter);
        var shed = 1f - (dazed.Clear - dazed.RecoverLine);
        Assert.AreEqual(shed, dazed.ConcussionToShed, 1e-5f);
        Assert.AreEqual(shed / tuning.ConcussionRecoveryRate, dazed.WaitSeconds, 1e-3f);
        cpu.Concussion = 0f;

        // 両方の頸動脈: 脳へ届く酸素が足かせになり、待っても戻らない（届く量が 0 から戻すのに要る量より少ない）。
        BleedWound.CutArtery(cpu, cpu.Parts.Head, 1f, axis: 1);
        for (var t = 0f; t < 40f && cpu.Consciousness >= tuning.KnockoutConsciousness; t += Step)
        {
            game.Step(default, Step);
        }

        var faint = cpu.ConsciousnessBreakdown();
        Assert.AreEqual("oxygen", faint.Limiter, $"意識 {faint.Consciousness}");
        Assert.IsTrue(float.IsPositiveInfinity(faint.WaitSeconds), "酸素が足かせなら、待っても戻らない");
        Assert.IsTrue(faint.BrainSupply < faint.SupplyNeeded, "届く酸素が使う量に足りず、蓄えが減っている");
        Assert.IsTrue(faint.NeckPatency < 1f, "首の通りが減っている");
    }

    [TestMethod]
    public void SupplyToWake_IsWhereTheBrainOxygenSettlesAtTheRecoverLine()
    {
        var tuning = FighterTuning.Default;
        var line = tuning.KnockoutConsciousness;
        var oxygen = Fighter.OxygenForWork(line, tuning);
        Assert.AreEqual(line, Fighter.BrainWorkOf(oxygen, tuning), 1e-4f, "働きの逆は働きへ戻る");

        // 0 から戻すのに要る届く量で、蓄えはちょうど線の働きの所で入る = 使うになる（それより多ければ線を越え、少なければ届かない）。
        using var game = WeaponDrills.StillMatch();
        var toWake = game.Cpu.ConsciousnessBreakdown().SupplyToWake;
        var inflow = toWake * (1f + (tuning.BrainExtractionReserve * (1f - oxygen)));
        var demand = tuning.BrainBasalDemand + ((1f - tuning.BrainBasalDemand) * line);
        Assert.AreEqual(demand, inflow, 1e-4f);
        Assert.IsTrue(toWake is > 0f and < 1f, $"立ち直りの線へ戻すのに要る届く量は無傷より少ない（{toWake}）");
    }

    /// <summary>
    /// 回帰（2026-12-20、ユーザーの指摘「刀で切断したら血が出るのに、落ちて腕が外れたら出血しない」）: 肘の肉がちぎれて前腕が外れても
    /// （<see cref="BoxingGame"/> の TearJoints と同じ道: <see cref="BoxerBody.BreakJointTorn"/> → BreakBone）、上腕の動脈の管は肘の手前で終わっていて
    /// 失うセルが無く、出血しなかった。今は、つなぎ目を越える管（前腕から先の流れを運ぶ）が断たれる: 切り株の出血は、同じ流れを運ぶ前腕の動脈を
    /// 刀で断ったときと同じ桁で、外れた前腕の側からも中の血が滴る。
    /// </summary>
    [TestMethod]
    public void ElbowTornApart_BleedsFromTheStump_LikeACutForearm_AndTheArmDrips()
    {
        float Rate(Action<BoxingGame, Fighter> wound, out List<BleedOutlet> outlets, out bool attached)
        {
            using var game = WeaponDrills.StillMatch();
            var cpu = game.Cpu;
            wound(game, cpu);
            Run(game, 0.5f);
            outlets = [];
            cpu.WriteBleedOutlets(outlets);
            attached = cpu.Owns(cpu.Parts.LeftForearm);
            return cpu.BleedRate;
        }

        var torn = Rate((game, cpu) => game.BreakBone(cpu, cpu.Voxels!.BreakJointTorn(cpu.Parts.LeftUpperArm)!, 1f, "joint-torn"), out var tornOutlets, out var forearmOn);
        var cut = Rate((_, cpu) => BleedWound.Sever(cpu.Voxels!.PartOf(cpu.Parts.LeftForearm)!, 0), out _, out _);
        Assert.IsFalse(forearmOn, "肘でちぎれた前腕は体から外れた");
        Assert.IsTrue(torn > 0f, "肘でちぎれた腕の切り株から血が出る");
        Assert.IsTrue(torn > 0.3f * cut && torn < 3f * cut, $"関節でちぎれた切り株の出血は、同じ流れを運ぶ動脈を刀で断ったときと同じ桁: ちぎれ {torn * 1e6f:F2}・刀 {cut * 1e6f:F2} ml/s");
        Assert.IsTrue(tornOutlets.Any(o => o.Artery && o.Part.Kind == BodyPartKind.UpperArm), "切り株（上腕）の口から脈を打って出る");
        Assert.IsTrue(tornOutlets.Any(o => !o.Artery && o.Rate > 0f), "外れた腕の側からも、中の血が重さで滴る");
    }

    /// <summary>
    /// 骨だけが折れて肉でぶら下がる手足は、動脈も肉の中でつながっているので出血しない（2026-12-20、ユーザーの指定）。折れ目をつなぐ肉を断ち切って
    /// ぶら下がる先が落ちれば、そこで動脈が断たれて出血する（落ちた先へ移った動脈の壁は、つながりが切れた時に失ったものになる）。
    /// </summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ABoneBrokenButHangingByFlesh_DoesNotBleed_UntilTheFleshIsCut(bool leg)
    {
        using var game = WeaponDrills.StillMatch();
        var cpu = game.Cpu;
        var part = leg ? cpu.Parts.LeftShin : cpu.Parts.LeftUpperArm;
        var axis = leg ? 1 : 0;
        var dims = cpu.Voxels!.PartOf(part)!.Body.Grid.Dimensions;
        var broken = cpu.Voxels.BreakBent(part, new Aigis.Physics.Voxels.VoxelBreak(axis, (leg ? dims.Y : dims.X) / 2, true, 2f))!;
        game.BreakBone(cpu, broken, 1f);
        Assert.IsTrue(broken.Hangs);
        Run(game, 1f);
        Assert.IsTrue(cpu.HangsByFlesh(broken.Fragment!.Body.BodyId), "まだぶら下がっている");
        Assert.AreEqual(0f, cpu.BleedRate, $"骨だけが折れた手足は出血しない: {string.Join(", ", cpu.BleedSources().Where(s => s.Rate > 0f).Select(s => s.Name))}");

        var removed = new List<Aigis.Foundation.Voxels.RemovedVoxel>();
        foreach (var cell in broken.Bridge!.Cells)
        {
            broken.Bridge.Stub.Grid.Break(cell.StubIndex, removed);
        }

        Run(game, 0.5f);
        Assert.IsFalse(cpu.HangsByFlesh(broken.Fragment.Body.BodyId));
        Assert.IsTrue(cpu.BleedRate > 0f, "折れ目の肉を断てば、落ちた先との間で動脈が断たれて出血する");
    }

    /// <summary>上腕の真ん中を断てば、上腕の動脈の口から出て、肘のつなぎ目を越える管は数えない（前腕は外れているが、流れは上流で断たれている: 二重に数えない）。</summary>
    [TestMethod]
    public void ArmCutAboveTheElbow_DoesNotAlsoBleedFromTheElbow()
    {
        using var game = WeaponDrills.StillMatch();
        var cpu = game.Cpu;
        BleedWound.Sever(cpu.Voxels!.PartOf(cpu.Parts.LeftUpperArm)!, 0);
        Run(game, 0.5f);
        Assert.IsFalse(cpu.Owns(cpu.Parts.LeftForearm));
        var sources = cpu.BleedSources().Where(s => s.Rate > 0f).ToList();
        Assert.IsTrue(sources.Count == 1 && !sources[0].Name.Contains('>', StringComparison.Ordinal),
            $"上腕の動脈の口だけ: {string.Join(", ", sources.Select(s => $"{s.Name} {s.Rate * 1e6f:F2}"))}");
    }

    /// <summary>
    /// 心臓に近い弾性の動脈（頸動脈）は断たれても縮まず、外へ開いた傷では、深い筋性の動脈と同じ式の元の速さより 2〜3 倍速く出る。腿の動脈はほとんど変わらない
    /// （2026-12-24、ユーザーの指定「頸動脈が切れたときに激しく噴き出す」。部位の名前でなく心臓からの道のりで決まる）。
    /// </summary>
    [TestMethod]
    public void AnOpenNeck_BleedsTwoToThreeTimesFaster_WhileTheLimbStaysAsBefore()
    {
        float Release(Action<Fighter> wound, out float elastic)
        {
            using var game = WeaponDrills.StillMatch();
            wound(game.Cpu);
            Run(game, 0.1f);
            var source = game.Cpu.BleedSources().Single(s => s.Rate > 0f);
            elastic = source.Elastic;
            return source.Release;
        }

        var neck = Release(f => BleedWound.OpenCarotid(f, 0), out var neckWall);
        var thigh = Release(f => BleedWound.Sever(f.Voxels!.PartOf(f.Parts.LeftThigh)!, 1), out var thighWall);
        Assert.IsTrue(neckWall > 0.6f && thighWall < 0.1f, $"首は弾性の壁・腿は筋性の壁: {neckWall:F2}・{thighWall:F2}");
        Assert.IsTrue(neck is > 2f and < 3f, $"開いた首の片側: {neck:F2} 倍");
        Assert.IsTrue(thigh is >= 1f and < 1.1f, $"断たれた腿: {thigh:F2} 倍");
    }

    [TestMethod]
    public void Release_GrowsWithTheElasticWallAndTheOpening_ButNeverPastWhatTheHeartSends()
    {
        var t = FighterTuning.Default;
        Assert.AreEqual(1f, Fighter.Release(1f, 1f, 0f, 100f, t), 1e-6f, "筋性の壁の動脈は、傷が開いていても前と同じ");
        Assert.IsTrue(Fighter.Release(1f, 0f, 0.8f, 100f, t) > Fighter.Release(1f, 0f, 0.2f, 100f, t), "弾性の壁ほど縮まない");
        Assert.IsTrue(Fighter.Release(1f, 1f, 0.8f, 100f, t) > Fighter.Release(1f, 0.2f, 0.8f, 100f, t), "開いた傷ほど押さえられない");
        Assert.AreEqual(1.5f, Fighter.Release(1f, 1f, 1f, 1.5f, t), 1e-6f, "増えた分は心臓が送り出せる速さまで");
        Assert.AreEqual(1f, Fighter.Release(1f, 1f, 1f, 0.5f, t), 1e-6f, "元から心臓の速さを越えている口（大動脈）は、前より増えも減りもしない");
        Assert.IsTrue(Fighter.ElasticShare(0.1f, t) > Fighter.ElasticShare(0.3f, t) && Fighter.ElasticShare(0.3f, t) > Fighter.ElasticShare(0.6f, t), "心臓から離れるほど筋性の壁");
    }

    /// <summary>
    /// 左右の頸動脈は別々の口から、それぞれの側の外へ噴く。頭の格子の下端の先は胸なので「外」ではない（回帰: 口の向きが胴の中を向き、噴いた血が全部体に当たって見えなかった）。
    /// </summary>
    [TestMethod]
    public void BothCarotids_SpurtFromTheirOwnSides_NotDownIntoTheChest()
    {
        using var game = WeaponDrills.StillMatch();
        var cpu = game.Cpu;
        BleedWound.OpenCarotid(cpu, 0);
        BleedWound.OpenCarotid(cpu, 1);
        Run(game, 0.1f);
        var outlets = new List<BleedOutlet>();
        cpu.WriteBleedOutlets(outlets);
        Assert.HasCount(2, outlets, "左右に 1 つずつの口");
        Assert.IsTrue(Vector3.Dot(outlets[0].Outward - outlets[1].Outward, Vector3.Normalize(outlets[0].Point - outlets[1].Point)) > 0.5f, $"それぞれの側へ離れていく: {outlets[0].Outward}・{outlets[1].Outward}");
        var ahead = Vector3.Normalize((game.Player.ChestPosition - cpu.ChestPosition) with { Y = 0f });
        Assert.IsTrue(outlets.All(o => Vector3.Dot(o.Outward, ahead) > 0f), "首の前を通るので、前（向き合う相手の側）へ噴く");
        Assert.IsTrue(outlets.All(o => o.Outward.Y > -0.2f), "胸の中へは噴かない");

        Run(game, 1f);
        var feet = new Vector2(cpu.ChestPosition.X, cpu.ChestPosition.Z);
        var far = Enumerable.Range(0, 72 * 20).Any(i =>
        {
            var (sin, cos) = MathF.SinCos(i % 72 * MathF.PI / 36f);
            return game.Spill.FilmThicknessAt(feet + (new Vector2(cos, sin) * (0.7f + (0.1f * (i / 72))))) > 0f;
        });
        Assert.IsTrue(far, "噴いた血は体に当たって消えず、体から 0.7 m より遠い床まで飛ぶ（伝って滴る血は足元に落ちる）");
    }

    /// <summary>首をはねられた体は、動脈に残った圧で数秒だけ噴き、圧が抜けて止まる。血の量・出血の速さ（試合の値）は死んだ時のまま動かない。</summary>
    [TestMethod]
    public void ABeheadedBody_SpurtsForSeconds_ThenRunsDry_WithoutTouchingTheBout()
    {
        using var game = BleedWound.Match();
        var cpu = game.Cpu;
        BleedWound.Behead(game, cpu);
        Assert.IsTrue(cpu.IsDead);
        var lost = cpu.BloodLost;
        float Rate()
        {
            var outlets = new List<BleedOutlet>();
            cpu.WriteBleedOutlets(outlets);
            return outlets.Where(o => o.Artery).Sum(o => o.Rate);
        }

        Run(game, 0.2f);
        var first = Rate();
        Run(game, 2f);
        var later = Rate();
        Run(game, 12f);
        Assert.IsTrue(first > 0f && later > 0f && later < first, $"弱りながら噴く: {first * 1e6f:F1} → {later * 1e6f:F1} ml/s");
        Assert.AreEqual(0f, Rate(), "残った圧が抜ければ止まる");
        Assert.AreEqual(lost, cpu.BloodLost, "死んだ後の血は描画だけ");
        Assert.AreEqual(0f, cpu.BleedRate);
    }

    /// <summary>つなぎ目を越える管の壁は、続く先の部位の動脈と同じ: 首の付け根は弾性の壁、肩で落ちた腕は上腕と同じ筋性の壁（肩だけ多く出ない）。</summary>
    [TestMethod]
    public void AJointVessel_HasTheWallOfTheArteryItFeeds()
    {
        using var game = WeaponDrills.StillMatch();
        var cpu = game.Cpu;
        Run(game, 0.1f);
        float Wall(string name) => cpu.BleedSources().Where(s => s.Name == name).Select(s => s.Elastic).Single();
        var chest = $"Chest#{cpu.Parts.Chest}";
        Assert.AreEqual(Wall($"UpperArm#{cpu.Parts.LeftUpperArm}"), Wall($"{chest}>{cpu.Parts.LeftUpperArm}"), 1e-5f);
        Assert.IsTrue(Wall($"{chest}>{cpu.Parts.LeftUpperArm}") < 0.3f && Wall($"{chest}>{cpu.Parts.Head}") > 0.6f);
    }

    /// <summary>
    /// 死んだ歩の傷も、死後の噴き出しに効く（回帰: 死んだ体の更新は別の枝で、焼いて塞ぐ印を読まず、心臓を壊した一撃の前の圧で噴いた）。
    /// </summary>
    [TestMethod]
    public void TheFatalStep_CountsForTheBloodAfterDeath_SealedNeckAndRuinedHeart()
    {
        float Spurt(Action<BoxingGame, Fighter> wound)
        {
            using var game = WeaponDrills.StillMatch();
            var cpu = game.Cpu;
            Run(game, 0.1f);
            wound(game, cpu);
            Assert.IsTrue(cpu.IsDead);
            Run(game, 0.1f);
            var outlets = new List<BleedOutlet>();
            cpu.WriteBleedOutlets(outlets);
            return outlets.Where(o => o.Artery).Sum(o => o.Rate);
        }

        void Burn(BoxingGame game, Fighter f)
        {
            var chest = f.Voxels!.PartOf(f.Parts.Chest)!;
            var grid = chest.Body.Grid;
            BleedWound.Behead(game, f);
            f.Cauterize(chest, [.. Enumerable.Range(0, grid.CellCount).Select(i => grid.Coordinates(i)).Where(c => c.Y == grid.Dimensions.Y - 1)
                .Select(c => new Aigis.Foundation.Voxels.RemovedVoxel(grid.CellCenter(c.X, c.Y, c.Z), BoxerAnatomy.Muscle, true))]);
        }

        var cut = Spurt(BleedWound.Behead);
        Assert.IsTrue(cut > 0f);
        Assert.AreEqual(0f, Spurt(Burn), "焼いて断った首は、死んだ後も塞がっている");
        var ruined = Spurt((game, f) =>
        {
            BleedWound.RemoveOrgan(f, BoxerAnatomy.Heart, 1f);
            BleedWound.Behead(game, f);
        });
        Assert.IsTrue(ruined < 0.2f * cut, $"心臓を失った体には押し出す圧が無い: {ruined * 1e6f:F1}・{cut * 1e6f:F1} ml/s");
    }

    /// <summary>傷の開きは試合の値なので、描画（口を読む側）は数え直さない: 読む時刻で出血の速さが変わらない。</summary>
    [TestMethod]
    public void ReadingTheOutlets_DoesNotRemeasureTheWound_OnlyThePhysicsStepDoes()
    {
        using var game = WeaponDrills.StillMatch();
        var cpu = game.Cpu;
        var head = cpu.Voxels!.PartOf(cpu.Parts.Head)!;
        foreach (var i in Vasculature.Of(cpu.Voxels).CellsOf(head, 0))
        {
            head.Body.Grid.SetCellState(i, (0, 0f, false, 0f)); // 管だけが断たれた、埋まった傷
        }

        float Openness()
        {
            var outlets = new List<BleedOutlet>();
            cpu.WriteBleedOutlets(outlets);
            return outlets.Single().Openness;
        }

        Run(game, 0.1f);
        var buried = Openness();
        BleedWound.OpenCarotid(cpu, 0);
        Assert.AreEqual(buried, Openness(), "物理の歩の前は控えのまま");
        Run(game, 0.1f);
        Assert.IsTrue(Openness() > buried, $"物理の歩で、開いた傷を数え直す: {buried:F2} → {Openness():F2}");
    }

    /// <summary>頸動脈は肉の材質のまま、弾と熱にも管として見える: 壁のセルを通った弾の穴から出血し、焼けた側だけが塞がる。</summary>
    [TestMethod]
    public void TheCarotid_IsAVesselForBulletsAndHeat_ThoughItsMaterialIsMuscle()
    {
        using var game = WeaponDrills.StillMatch();
        var cpu = game.Cpu;
        Run(game, 0.1f);
        var body = cpu.Voxels!;
        var head = body.PartOf(cpu.Parts.Head)!;
        var grid = head.Body.Grid;
        var map = Vasculature.Of(body);
        var wall = map.CellsOf(head, 0)[0];
        var flesh = Enumerable.Range(0, grid.CellCount).First(i => grid.AtIndex(i) == BoxerAnatomy.Muscle && !map.CellsOf(head).Contains(i));
        Assert.IsTrue(cpu.Bleeds(head, BoxerAnatomy.Muscle, wall));
        Assert.IsFalse(cpu.Bleeds(head, BoxerAnatomy.Muscle, flesh), "ふつうの肉は血の通り道でない");
        Assert.AreEqual(0, cpu.PathwayOf(head, BoxerAnatomy.Muscle, flesh));
        Assert.AreNotEqual(cpu.PathwayOf(head, BoxerAnatomy.Muscle, wall), cpu.PathwayOf(head, BoxerAnatomy.Muscle, map.CellsOf(head, 1)[0]), "肉から管へ入る弾は新しい壁を破る（材質が同じでも）");
        cpu.Puncture(head, BoxerAnatomy.Muscle, wall, 1e-5f, 0f);
        Run(game, 0.1f);
        Assert.AreEqual(1, cpu.BleedSources().Count(s => s.Rate > 0f), "弾が通った側だけ");

        BleedWound.OpenCarotid(cpu, 1);
        var (x, y, z) = grid.Coordinates(wall);
        cpu.Cauterize(head, [new Aigis.Foundation.Voxels.RemovedVoxel(grid.CellCenter(x, y, z), BoxerAnatomy.Muscle, false)]);
        Run(game, 0.1f);
        var open = cpu.BleedSources().Where(s => s.Rate > 0f).ToList();
        Assert.IsTrue(open.Count == 1 && open[0].Name.EndsWith("/1", StringComparison.Ordinal), $"焼いた側だけが塞がる: {string.Join(", ", open.Select(s => s.Name))}");
    }

    private static void Run(BoxingGame game, float seconds)
    {
        for (var t = 0f; t < seconds; t += Step)
        {
            game.Step(default, Step);
        }
    }
}
