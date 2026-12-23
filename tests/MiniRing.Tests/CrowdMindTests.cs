using System.Numerics;
using MiniRing.Crowd;
using MiniRing.Venues;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 段 S4（レストラン、docs/plans/STAGES_PLAN.md §5）の、物理を回さない速い部分: 会場のファイルの NPC の欄の検査、NPC の頭（<see cref="CrowdMind"/>）の目標の作り方、
/// 店の物の形（質量・材質）。どれも順序・向き・保存の不変量で確かめ、測った値の写しは持たない（CLAUDE.md §4.5）。試合は <see cref="StageRestaurantTests"/>。
/// </summary>
[TestClass]
public sealed class CrowdMindTests
{
    /// <summary>
    /// 止まって持つ物へ相手がぶつかっても、持つ人は何も打っていない: 腕と体の運動量を乗せる割合は、近づく速さのうち自分が動いた分（歩く店員のトレイに当たった選手の腕が折れていた不具合の再発防止）。
    /// </summary>
    [TestMethod]
    public void HeldThing_CarriesOnlyTheHoldersOwnShareOfTheClosingSpeed()
    {
        var to = System.Numerics.Vector3.UnitX;
        Assert.AreEqual(0f, BoxingGame.OwnShare(default, -5f * to, to), 1e-4f, "止まったトレイへ肘がぶつかった");
        Assert.AreEqual(1f, BoxingGame.OwnShare(5f * to, default, to), 1e-4f, "止まった相手へ振った");
        Assert.AreEqual(0.2f, BoxingGame.OwnShare(1f * to, -4f * to, to), 1e-4f, "歩く店員に、相手が 4 倍の速さで来た");
        Assert.AreEqual(1f, BoxingGame.OwnShare(5f * to, 2f * to, to), 1e-4f, "逃げる相手に追いついた");
    }

    private const float Dt = 1f / 240f;
    private static readonly Vector3[] NoOne = [];

    private static CrowdSense Sense(Vector3 at, IReadOnlyList<Vector3>? fighters = null, IReadOnlyList<Vector3>? velocities = null, IReadOnlyList<Vector3>? others = null, bool standing = true, bool holding = false)
        => new(new BodyFrame(at + new Vector3(0f, 1.4f, 0f), 0f), at + new Vector3(0f, 1f, 0f), standing, 0.65f, holding,
            fighters ?? NoOne, velocities ?? NoOne, others ?? NoOne);

    [TestMethod]
    public void Restaurant_LoadsWithItsCrowdAndShopProps()
    {
        var venue = VenueCatalog.Get("restaurant");
        Assert.IsFalse(venue.Ring);
        Assert.IsNotNull(venue.Crowd);
        Assert.IsTrue(venue.Crowd.Any(c => c.Role == VenueExtra.Waiter && c.PathPoints.Count >= 2 && c.Tray is { Count: > 0 }), "道を歩きトレイを運ぶ店員がいる");
        Assert.IsTrue(venue.Crowd.Any(c => c.Role == VenueExtra.Diner), "客がいる");
        foreach (var diner in venue.Crowd.Where(c => c.Role == VenueExtra.Diner))
        {
            Assert.IsTrue(venue.Pieces.Any(p => p.Solid && MathF.Abs(p.Center[1] + p.Half[1] - diner.Seat!.Value) < 0.01f && MathF.Abs(p.Center[0] - diner.Start[0]) < p.Half[0] && MathF.Abs(p.Center[2] - diner.Start[2]) < p.Half[2]), "客の下に座面がある");
        }
        var kinds = venue.Props!.Select(p => p.WeaponKind).ToHashSet();
        Assert.IsTrue(venue.Pieces.Any(p => p.Solid && MathF.Abs(p.Center[0]) < p.Half[0] && MathF.Abs(-8f - p.Center[2]) < p.Half[2] && p.Center[1] + p.Half[1] is > -0.5f and < 0.01f),
            "店の手前（カメラの側）へ流された体は歩道に乗る（底なしに落ちない）");
        foreach (var kind in new[] { WeaponKind.Table, WeaponKind.Chair, WeaponKind.Plate, WeaponKind.Cup })
        {
            Assert.Contains(kind, kinds, $"{kind} が置いてある");
        }

        Assert.AreEqual(venue, Venue.FromJson(System.Text.Json.JsonSerializer.Serialize(venue)), "記録の往復（会場は記録に丸ごと入る）で同じ会場");
    }

    [TestMethod]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Crowd":[{"Role":"chef","Start":[0,0,0]}]}""", DisplayName = "unknown role")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Crowd":[{"Role":"waiter","Start":[0,0]}]}""", DisplayName = "short start")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Crowd":[{"Role":"waiter","Start":[0,0,0],"Path":[[0]]}]}""", DisplayName = "short path point")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Crowd":[{"Role":"waiter","Start":[0,0,0],"Tray":["chair"]}]}""", DisplayName = "chair on a tray")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Crowd":[{"Role":"waiter","Start":[0,0,0],"Pace":50}]}""", DisplayName = "faster than the body")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Crowd":[{"Role":"waiter","Start":[0,0,0],"Temper":2}]}""", DisplayName = "temper above one")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Crowd":[{"Role":"diner","Start":[0,0,0],"Seat":0.46,"Tray":["cup"]}]}""", DisplayName = "diner with a tray")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Crowd":[{"Role":"diner","Start":[0,0,0]}]}""", DisplayName = "diner without a seat")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Crowd":[{"Role":"waiter","Start":[0,0,0],"Seat":0.46}]}""", DisplayName = "waiter with a seat")]
    public void FromJson_RejectsBrokenCrowd(string json)
    {
        Assert.ThrowsExactly<ArgumentException>(() => Venue.FromJson(json));
    }

    /// <summary>店員は道の点へ向かい、着けば次の点へ、端で折り返す（往復）。</summary>
    [TestMethod]
    public void Waiter_WalksToTheNextPoint_AndTurnsBackAtTheEnd()
    {
        var waiter = new VenueExtra(VenueExtra.Waiter, [0f, 0f, 0f], [[0f, 0f], [2f, 0f]]);
        var mind = new CrowdMind(waiter, Vector3.Zero, Vector3.UnitZ);
        var start = mind.Read(Sense(Vector3.Zero, holding: true), Dt);
        Assert.AreEqual(1, mind.NextPoint, "最初の点の上に立っていれば次の点へ");
        Assert.IsGreaterThan(0f, start.MoveWorld.X, "次の点（+X）へ歩く");
        _ = mind.Read(Sense(new Vector3(2f, 0f, 0f), holding: true), Dt);
        Assert.AreEqual(0, mind.NextPoint, "端に着いたら折り返す");
        var back = mind.Read(Sense(new Vector3(2f, 0f, 0f), holding: true), Dt);
        Assert.IsLessThan(0f, back.MoveWorld.X, "戻る向きへ歩く");
        Assert.IsTrue(back.Left.Grip && back.Right.Grip, "立って運んでいる間はトレイを握る");
    }

    /// <summary>倒れた店員は握りを開き（持ち物を放す）、起き上がるまで歩こうとしない。立てば、向かっていた点へまた歩く。</summary>
    [TestMethod]
    public void FallenWaiter_LetsGoOfTheTray_AndWalksOnOnlyOnceUp()
    {
        var waiter = new VenueExtra(VenueExtra.Waiter, [0f, 0f, 0f], [[0f, 0f], [2f, 0f]]);
        var mind = new CrowdMind(waiter, Vector3.Zero, Vector3.UnitZ);
        var down = mind.Read(Sense(new Vector3(-1f, 0f, 0f), standing: false, holding: true), Dt);
        Assert.IsTrue(down.Left.LetGo && down.Right.LetGo, "倒れたらトレイを放す");
        Assert.AreEqual(Vector3.Zero, down.MoveWorld, "床では歩き出さない");
        Assert.IsGreaterThan(0f, mind.Read(Sense(new Vector3(-1f, 0f, 0f)), Dt).MoveWorld.X, "立てば、向かっていた点へ歩く");
    }

    /// <summary>店の物の材質と重さ: 皿・コップは陶器、机・トレイは木で、どれも質量はボクセルの体積 × 密度（重い順: 机 > 椅子 > トレイ > 皿・コップ）。</summary>
    [TestMethod]
    public void ShopProps_AreBuiltFromTheirMaterials()
    {
        var plate = Weapon.Build(WeaponKind.Plate);
        Assert.IsGreaterThan(0, plate.Remaining(MiniRing.Voxels.BoxerAnatomy.Ceramic), "皿は陶器");
        Assert.AreEqual(0, plate.Remaining(MiniRing.Voxels.BoxerAnatomy.Wood));
        Assert.IsGreaterThan(0, Weapon.Build(WeaponKind.Cup).Remaining(MiniRing.Voxels.BoxerAnatomy.Ceramic), "コップは陶器");
        Assert.IsGreaterThan(0, Weapon.Build(WeaponKind.Table).Remaining(MiniRing.Voxels.BoxerAnatomy.Wood), "机は木");
        Assert.IsGreaterThan(Weapon.MassOf(WeaponKind.Chair), Weapon.MassOf(WeaponKind.Table));
        Assert.IsGreaterThan(Weapon.MassOf(WeaponKind.Tray), Weapon.MassOf(WeaponKind.Chair));
        Assert.IsGreaterThan(Weapon.MassOf(WeaponKind.Plate), Weapon.MassOf(WeaponKind.Tray));
        Assert.IsTrue(Weapon.IsProp(WeaponKind.Table) && Weapon.IsProp(WeaponKind.Plate) && Weapon.IsProp(WeaponKind.Cup) && Weapon.IsProp(WeaponKind.Tray), "拾える物と同じ道");
        Assert.IsGreaterThan(MiniRing.Materials.MaterialTable.Wood.Density, MiniRing.Materials.MaterialTable.Ceramic.Density, "陶器は木より密");
    }

    /// <summary>頭を <paramref name="seconds"/> だけ同じ状況で回し、最後の指令を返す。</summary>
    private static FighterCommand Run(CrowdMind mind, CrowdSense sense, float seconds)
    {
        var command = default(FighterCommand);
        for (var t = 0f; t < seconds; t += Dt)
        {
            command = mind.Read(sense, Dt);
        }

        return command;
    }

    private static readonly Vector3[] Still = [Vector3.Zero, Vector3.Zero];

    /// <summary>NPC の体は選手より粗いセルで、体格と意識の戻りは選手と同じ。立たせる力は足の裏が出せる分までで、選手より小さなずれで支えを失う。</summary>
    [TestMethod]
    public void CrowdBody_IsAFightersBuild_Coarser_AndHeldOnlyOverItsFeet()
    {
        var match = FighterTuning.Default;
        var tuning = CrowdBody.For(match);
        Assert.IsGreaterThan(match.VoxelSize, tuning.VoxelSize);
        Assert.AreEqual(match.Build, tuning.Build, "体格を言わなければ選手と同じ");
        Assert.AreEqual(match.ConcussionRecoveryRate, tuning.ConcussionRecoveryRate, "意識の戻りは選手と同じ");
        Assert.AreEqual(SupportModel.SoftCop, tuning.SupportModel, "起こす力は足の裏の中の作用点で出せる分まで");
        Assert.IsLessThan(1f, tuning.SupportRecovery, "捕捉点が脚の長さより手前で支えを失う");
        var tall = new BodyBuild(Height: 1.1f, Muscle: 0.8f);
        Assert.AreEqual(tall, CrowdBody.For(match, tall).Build);
    }

    private static readonly VenueExtra Guest = new(VenueExtra.Diner, [0f, 0f, 0f], Seat: 0.46f, Temper: 0.9f);

    private static CrowdMind Mind(VenueExtra role) => new(role, Vector3.Zero, Vector3.UnitZ);

    /// <summary>
    /// 客も店員も、危害を受けない限り選手に手を出さない: 選手が触れる近さで打ち合っていても、客は席で食べ続け（手が皿と口の間を往復する）、顔だけを戦いへ向ける。
    /// </summary>
    [TestMethod]
    public void UnharmedNpcs_NeverActOnTheFighters()
    {
        Vector3[] beside = [new(0f, 1.3f, 0.6f), new(0.3f, 1.3f, 1.1f)];
        Vector3[] rushing = [new(0f, 0f, -2f), new(0f, 0f, -1f)];
        var diner = Mind(Guest);
        var (low, high) = (float.MaxValue, float.MinValue);
        for (var t = 0f; t < 20f; t += Dt)
        {
            var command = diner.Read(Sense(Vector3.Zero, beside, rushing), Dt);
            Assert.AreEqual(CrowdAct.Station, diner.Act);
            Assert.IsNotNull(command.Seat, "座ったまま");
            Assert.AreEqual(Vector3.Zero, command.MoveWorld, "席を動かない");
            Assert.IsNotNull(command.Gaze);
            (low, high) = (MathF.Min(low, command.Right.TargetLocal.Y), MathF.Max(high, command.Right.TargetLocal.Y));
        }

        Assert.IsGreaterThan(low + 0.2f, high, "右手が皿と口の間を往復する");
        Assert.AreEqual(0f, diner.Grudge);

        var waiter = Mind(new VenueExtra(VenueExtra.Waiter, [0f, 0f, 0f], [[0f, 0f], [0f, -3f]], Temper: 1f));
        for (var t = 0f; t < 20f; t += Dt)
        {
            _ = waiter.Read(Sense(Vector3.Zero, beside, rushing, holding: true), Dt);
            Assert.AreEqual(CrowdAct.Station, waiter.Act, "店員は道を歩くだけ");
        }
    }

    /// <summary>危害の種類ごとに: 殴られた・ぶつかられて転んだ・皿を払い落とされた客は腹を立てて席を立つ。ひとりでに転んだ（近くに選手がいない）客は怒らない。</summary>
    [TestMethod]
    public void HarmFromAFighter_MakesTheDinerStandUpAngry_ButAnAccidentDoesNot()
    {
        Vector3[] near = [new(2.5f, 1.3f, 2f), new(0f, 1.3f, 0.7f)];
        Vector3[] far = [new(2.5f, 1.3f, 2f), new(0f, 1.3f, 3f)];
        Vector3[] home = [new(0f, 0.77f, 0.5f), new(0.8f, 0.77f, 0.5f)];
        Vector3[] thrown = [new(0.2f, 0.02f, 1.2f), new(0.8f, 0.77f, 0.5f)];

        CrowdMind After(Func<CrowdMind, CrowdSense> harm)
        {
            var mind = Mind(Guest);
            _ = Run(mind, Sense(Vector3.Zero, far, Still) with { Dishes = home }, 0.5f);
            _ = Run(mind, harm(mind), 0.1f);
            return mind;
        }

        var hit = After(_ => Sense(Vector3.Zero, far, Still) with { Dishes = home, Hurt = 5f, HurtBy = 1 });
        Assert.IsFalse(hit.Seated, "殴られて立つ");
        Assert.IsGreaterThan(0.3f, hit.Boldness);
        var upset = After(_ => Sense(Vector3.Zero, near, Still) with { Dishes = thrown });
        Assert.IsFalse(upset.Seated, "皿を払い落とされて立つ");
        Assert.IsGreaterThan(0.3f, upset.Boldness);
        var bystander = After(_ => Sense(Vector3.Zero, far, Still) with { Dishes = thrown });
        Assert.AreEqual(0f, bystander.Grudge, "皿のそばに誰もいなければ（隣の客が取った・物が飛んできた）、遠くの選手のせいにしない");
        var knocked = Mind(Guest);
        _ = Run(knocked, Sense(Vector3.Zero, near, Still), 0.1f);
        _ = Run(knocked, Sense(Vector3.Zero, near, Still, standing: false), 0.1f);
        Assert.IsGreaterThan(0.3f, knocked.Boldness, "ぶつかられて転んだ");
        var slipped = Mind(Guest);
        _ = Run(slipped, Sense(Vector3.Zero, far, Still), 0.1f);
        _ = Run(slipped, Sense(Vector3.Zero, far, Still, standing: false), 0.1f);
        Assert.AreEqual(0f, slipped.Grudge, "ひとりでに転んだのは誰のせいでもない");
        var meek = Mind(Guest with { Temper = 0f });
        _ = Run(meek, Sense(Vector3.Zero, far, Still) with { Hurt = 5f, HurtBy = 1 }, 0.1f);
        Assert.IsFalse(meek.Seated, "怖くて席を立つ");
        var away = Run(meek, Sense(Vector3.Zero, far, Still) with { Hurt = 5f, HurtBy = 1 }, 1f);
        Assert.IsLessThan(0f, away.MoveWorld.Z, "気の弱い人は、危害を加えた選手から離れる");
        Assert.AreEqual(0, meek.Shoves);
    }

    /// <summary>
    /// 体当たりは、与えられた速さで連続に効く: 肩が触れたくらいでは食べ続け、転ぶほどの体当たりなら転ばなくても（席に掛けていても）腹を立てて立つ。同じ体当たりは 1 度だけ感じ、
    /// 後から別の選手の肩が触れても、恨む相手は変わらない。
    /// </summary>
    [TestMethod]
    public void BodyCheck_AngersBySpeedGiven_AndTheBrushOfAnotherDoesNotShiftTheBlame()
    {
        Vector3[] near = [new(0.5f, 1.3f, 0.4f), new(0f, 1.3f, 0.7f)];
        CrowdMind Bumped(float speed, float seconds)
        {
            var mind = Mind(Guest);
            _ = Run(mind, Sense(Vector3.Zero, near, Still), 0.1f);
            _ = Run(mind, Sense(Vector3.Zero, near, Still) with { Bump = speed, BumpBy = 1 }, seconds);
            return mind;
        }

        float[] speeds = [0f, 0.2f, 0.6f, 1f, 2f];
        var grudges = speeds.Select(v => Bumped(v, 0.05f).Grudge).ToArray();
        Assert.IsTrue(grudges.Zip(grudges.Skip(1)).All(p => p.Second > p.First), $"強い体当たりほど腹が立つ: {string.Join(" ", grudges)}");
        Assert.IsTrue(Bumped(0.2f, 0.05f).Seated, "肩が触れたくらいでは食べ続ける");
        var hard = Bumped(1.5f, 0.05f);
        Assert.IsFalse(hard.Seated, "強い体当たりで立つ");
        Assert.IsLessThan(1.2f * hard.Grudge, Bumped(1.5f, 0.3f).Grudge, "続く 1 度の体当たりを、毎歩数え直さない");
        _ = Run(hard, Sense(Vector3.Zero, near, Still) with { Bump = 0.2f, BumpBy = 0 }, 0.05f);
        Assert.AreEqual(1, hard.Offender, "肩が触れただけの別の選手のせいにしない");
    }

    /// <summary>押されて腰が座面から外れた客は、怒っていなくても、宙で食べ続けずに立つ。座面が一瞬軽くなったくらいでは席にいる。</summary>
    [TestMethod]
    public void DinerPushedOffTheSeat_StandsInsteadOfEatingOnTheFloor()
    {
        Vector3[] far = [new(2.5f, 1.3f, 2f), new(0f, 1.3f, 3f)];
        CrowdMind Unloaded(float seconds)
        {
            var mind = Mind(Guest);
            _ = Run(mind, Sense(Vector3.Zero, far, Still), 0.1f);
            _ = Run(mind, Sense(Vector3.Zero, far, Still) with { SeatLoad = 0f }, seconds);
            return mind;
        }

        Assert.IsTrue(Unloaded(0.2f).Seated, "一瞬腰が浮いただけ");
        var off = Unloaded(2f);
        Assert.IsFalse(off.Seated, "座面から外れて立つ");
        Assert.AreEqual(0f, off.Grudge, "外れたことだけでは怒らない");
    }

    /// <summary>腹を立てた客は、危害を加えた選手だけを突き飛ばす（近くにいる別の選手には手を出さない）。倒れた相手には手を出さない。</summary>
    [TestMethod]
    public void AngryDiner_ShovesTheOneWhoDidIt()
    {
        Vector3[] close = [new(0.4f, 1.3f, 0.2f), new(0f, 1.3f, 0.55f)];
        CrowdMind Hit(int by, bool[]? up = null)
        {
            var mind = Mind(Guest);
            _ = Run(mind, Sense(Vector3.Zero, close, Still), 0.1f);
            _ = Run(mind, Sense(Vector3.Zero, close, Still) with { Hurt = 6f, HurtBy = by, FightersUp = up }, 0.05f);
            return mind;
        }

        var mind = Hit(1);
        Assert.AreEqual(CrowdAct.Shove, mind.Act);
        Assert.AreEqual(1, mind.Target);
        var drive = Run(mind, Sense(Vector3.Zero, close, Still) with { Hurt = 6f, HurtBy = 1 }, 0.17f);
        Assert.IsTrue(drive.Left.Spring > 0f && drive.Right.Spring > 0f, "体のバネを両手へ移す");
        Assert.AreEqual(0, Hit(1, [true, false]).Shoves, "倒れた相手には手を出さない");
    }

    /// <summary>ぶつかられてトレイを落とした店員は、その選手を掴みに行き、握れたら、もう片方の選手から離れる向きへ歩く速さで引く。いつまでも掴んでいない。</summary>
    [TestMethod]
    public void Waiter_WhoseTrayIsKnockedAway_GrabsThatFighter_AndPullsThemFromTheOther()
    {
        var role = new VenueExtra(VenueExtra.Waiter, [0f, 0f, 0f], [[0f, 0f], [0f, -3f]], Temper: 0.8f);
        Vector3[] fighters = [new(0f, 1.3f, 0.7f), new(0f, 1.3f, 1.6f)];
        var mind = Mind(role);
        _ = Run(mind, Sense(Vector3.Zero, fighters, Still, holding: true), 0.5f);
        _ = Run(mind, Sense(Vector3.Zero, fighters, Still), 0.05f);
        Assert.AreEqual(CrowdAct.PullApart, mind.Act, "トレイを落とされて掴みに行く");
        Assert.AreEqual(0, mind.Target, "触れていた選手のせい");
        var held = Sense(Vector3.Zero, fighters, Still) with { Grapple = default(GrappleSense) with { HoldingLeft = true, HoldingRight = true }, GrappleTarget = 0 };
        var pull = Run(mind, held, 0.1f);
        Assert.IsTrue(pull.Left.Grip && pull.Right.Grip, "掴んだまま");
        Assert.IsLessThan(0f, pull.MoveWorld.Z, "もう片方（+Z）から離れる向きへ引く");
        Assert.IsLessThanOrEqualTo((role.Pace / CrowdBody.WalkSpeed) + 1e-3f, pull.MoveWorld.Length(), "歩く速さで引く（体の全速で引くと、選手の足が追いつかず店の外まで滑った）");
        _ = Run(mind, held, 3f);
        Assert.AreEqual(1, mind.Pulls);
        Assert.AreNotEqual(CrowdAct.PullApart, mind.Act, "いつまでも掴んでいない（試合は続く）");

        var clumsy = Mind(role);
        Vector3[] far = [new(0f, 1.3f, 3f), new(0f, 1.3f, 4f)];
        _ = Run(clumsy, Sense(Vector3.Zero, far, Still, holding: true), 0.5f);
        _ = Run(clumsy, Sense(Vector3.Zero, far, Still), 1f);
        Assert.AreEqual(CrowdAct.Station, clumsy.Act, "自分で落としたのなら誰も掴まない");
    }

    /// <summary>射線の確認は、店の人だけでなく、もう 1 人の選手も見る（危害を加えていない選手を撃たない）。的の後ろの人・脇の人は妨げない。</summary>
    [TestMethod]
    public void LineOfFire_IsBlockedByAnyoneButTheTarget()
    {
        var muzzle = new Vector3(0f, 1.3f, 0f);
        bool Clear(Vector3 rival, params Vector3[] others) =>
            CrowdMind.OthersClear(Sense(Vector3.Zero, [rival, new Vector3(0f, 1.3f, 3f)], Still, others), muzzle, 1);
        Assert.IsFalse(Clear(new(0.1f, 1.3f, 2f)), "間にもう 1 人の選手");
        Assert.IsFalse(Clear(new(2f, 1.3f, 2f), new Vector3(0f, 1f, 1f)), "間に店の人");
        Assert.IsTrue(Clear(new(1f, 1.3f, 2f)), "脇");
        Assert.IsTrue(Clear(new(0f, 1.3f, 4f)), "的の後ろ");
    }

    /// <summary>自分でトレイを放して掴みに行くのは「落とされた」に数えない（同じ危害を 2 度怒らない・そばにいた別の選手のせいにしない）。</summary>
    [TestMethod]
    public void Waiter_WhoLetsGoOfTheTray_BlamesNoOneForIt()
    {
        var mind = Mind(new VenueExtra(VenueExtra.Waiter, [0f, 0f, 0f], [[0f, 0f], [0f, -3f]], Temper: 0.8f));
        Vector3[] fighters = [new(0f, 1.3f, 0.7f), new(0f, 1.3f, 1.6f)]; // 0 が触れる近さ、殴ったのは 1
        _ = Run(mind, Sense(Vector3.Zero, fighters, Still, holding: true), 0.5f);
        var hit = Sense(Vector3.Zero, fighters, Still, holding: true) with { Hurt = 6f, HurtBy = 1 };
        var command = Run(mind, hit, 0.05f);
        Assert.AreEqual(CrowdAct.PullApart, mind.Act);
        Assert.IsTrue(command.Left.LetGo, "両手で掴むためにトレイを放す");
        var angry = mind.Grudge;
        _ = mind.Read(hit with { Holding = false }, Dt);
        Assert.AreEqual(1, mind.Offender, "そばにいた 0 のせいにしない");
        Assert.IsLessThanOrEqualTo(angry, mind.Grudge);
    }

    /// <summary>腹を立てて席を立った客は、手の届かない相手には近くの皿を取って投げ、手を開く。</summary>
    [TestMethod]
    public void AngryDiner_FetchesADishAndThrowsIt()
    {
        Vector3[] fighters = [new(-0.5f, 1.3f, 2f), new(0.5f, 1.3f, 2f)];
        var loose = new MiniRing.Grab.PropSense(WeaponKind.Plate, new Vector3(0.4f, 0.8f, 0f), new Vector3(0.4f, 0.8f, 0f), Vector3.Zero, 0.5f, 0.5f, Held: false);
        var mind = Mind(Guest);
        _ = Run(mind, Sense(Vector3.Zero, fighters, Still), 0.1f);
        var sense = Sense(Vector3.Zero, fighters, Still) with { Hurt = 6f, HurtBy = 1 };
        for (var t = 0f; t < 10f && mind.Act != CrowdAct.Fetch; t += Dt)
        {
            _ = mind.Read(mind.WantsProp ? sense with { Prop = loose } : sense, Dt);
        }

        Assert.AreEqual(CrowdAct.Fetch, mind.Act, "皿を取りに行く");
        var held = sense with { Holding = true, Prop = loose with { Held = true } };
        _ = mind.Read(held, Dt);
        Assert.AreEqual(CrowdAct.Throw, mind.Act, "取れたら投げる");
        Assert.AreEqual(1, mind.Target, "危害を加えた選手へ");
        var opened = false;
        for (var t = 0f; t < 3f && mind.Act == CrowdAct.Throw; t += Dt)
        {
            opened |= mind.Read(held, Dt).Right.LetGo;
        }

        Assert.IsTrue(opened, "振りの途中で手を開く");
        Assert.AreEqual(1, mind.Throws);
    }

    /// <summary>トレイを運ぶ店員は選手から広く離れて回り、迫られたら下がる。</summary>
    [TestMethod]
    public void WaiterWithATray_KeepsClearOfTheFight_AndBacksAwayFromAFighterComingAtThem()
    {
        // トレイの硬い縁に打つ選手の肘が当たって腕が落ちた（2026-12-23）: 運んでいる間は、手ぶらより広くよけ、迫られたら下がる。
        var waiter = new VenueExtra(VenueExtra.Waiter, [0f, 0f, 0f], [[0f, 0f], [4f, 0f]], Temper: 0f);
        Vector3[] beside = [new(1f, 1.3f, 0.8f), new(1f, 1.3f, 3f)];
        FighterCommand Walk(bool holding, Vector3[] velocities)
            => Run(new CrowdMind(waiter, Vector3.Zero, Vector3.UnitX), Sense(Vector3.Zero, beside, velocities, holding: holding), 0.5f); // 歩幅の速さは少しずつ乗る

        Assert.AreEqual(0f, Walk(holding: false, Still).MoveWorld.Z, 1e-3f, "手ぶらなら 0.8 m 横の選手の脇をまっすぐ通る");
        Assert.IsLessThan(-0.02f, Walk(holding: true, Still).MoveWorld.Z, "トレイを持つと同じ選手から離れる側へ曲がる");
        var rushed = Walk(holding: true, [new Vector3(-2f, 0f, -1.6f), Vector3.Zero]);
        Assert.IsLessThan(Walk(holding: true, Still).MoveWorld.X, rushed.MoveWorld.X, "迫られると進むのをやめて下がる");
    }

    /// <summary>歩く行く手の机は、ずれている側へ曲がってよける。</summary>
    [TestMethod]
    public void Waiter_WalksAroundATable()
    {
        var waiter = new VenueExtra(VenueExtra.Waiter, [0f, 0f, 0f], [[0f, 0f], [4f, 0f]]);
        Vector3[] tables = [new(1f, 0.4f, 0.2f)];
        var mind = new CrowdMind(waiter, Vector3.Zero, Vector3.UnitX);
        var move = Run(mind, Sense(Vector3.Zero, holding: true) with { Tables = tables }, 0.1f).MoveWorld;
        Assert.IsGreaterThan(0f, move.X, "先へは進む");
        Assert.IsLessThan(0f, move.Z, "机（+Z 側）と反対へ曲がる");
    }
}
