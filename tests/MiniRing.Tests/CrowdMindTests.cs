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
        Assert.IsTrue(venue.Crowd.Any(c => c.Role == VenueExtra.Onlooker), "野次馬がいる");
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
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Crowd":[{"Role":"onlooker","Start":[0,0,0],"Ring":0.1}]}""", DisplayName = "tiny ring")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Crowd":[{"Role":"waiter","Start":[0,0,0],"Tray":["chair"]}]}""", DisplayName = "chair on a tray")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Crowd":[{"Role":"onlooker","Start":[0,0,0],"Pace":50}]}""", DisplayName = "faster than the body")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Crowd":[{"Role":"onlooker","Start":[0,0,0],"Temper":2}]}""", DisplayName = "temper above one")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Crowd":[{"Role":"onlooker","Start":[0,0,0],"Tray":["cup"]}]}""", DisplayName = "onlooker with a tray")]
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

    /// <summary>野次馬は戦いの中点からの輪の距離を保つ: 近すぎれば外へ、遠すぎれば内へ（ずれに連続に比例）。</summary>
    [TestMethod]
    public void Onlooker_KeepsTheRingDistance()
    {
        var onlooker = new VenueExtra(VenueExtra.Onlooker, [0f, 0f, 0f], Ring: 2f);
        Vector3[] fighters = [new(-0.5f, 1.3f, 0f), new(0.5f, 1.3f, 0f)];
        Vector3[] still = [Vector3.Zero, Vector3.Zero];
        float Radial(float x) => new CrowdMind(onlooker, Vector3.Zero, Vector3.UnitZ).Read(Sense(new Vector3(x, 0f, 0f), fighters, still), Dt).MoveWorld.X;
        Assert.IsGreaterThan(0f, Radial(1.5f), "近すぎれば外へ（手の届く 0.9 m より近い選手は突き飛ばす: 下のテスト）");
        Assert.IsLessThan(0f, Radial(3f), "遠すぎれば内へ");
        Assert.IsLessThan(Radial(1.6f), Radial(1.8f), "ずれが小さいほど弱く（ずれ 0.5 m 以上は全力で頭打ち）");
    }

    /// <summary>飛んでくる人から離れる強さは、近づく速さが大きいほど・近いほど大きい（閾値で分けない）。離れていく人からは逃げない。</summary>
    [TestMethod]
    public void Onlooker_FleesHarderFromFasterAndCloserBodies()
    {
        var onlooker = new VenueExtra(VenueExtra.Onlooker, [0f, 0f, 0f], Ring: 2f);
        var self = new Vector3(2f, 0f, 0f); // 輪の上（輪の距離のずれは 0）
        float Away(Vector3 fighter, Vector3 velocity)
        {
            Vector3[] fighters = [fighter, -fighter with { Y = fighter.Y }];
            Vector3[] velocities = [velocity, Vector3.Zero];
            return new CrowdMind(onlooker, Vector3.Zero, Vector3.UnitZ).Read(Sense(self, fighters, velocities), Dt).MoveWorld.X;
        }

        var near = new Vector3(1f, 1.3f, 0f);
        var slow = Away(near, new Vector3(0.5f, 0f, 0f));
        var fast = Away(near, new Vector3(2f, 0f, 0f));
        var leaving = Away(near, new Vector3(-2f, 0f, 0f));
        Assert.IsGreaterThan(slow, fast, "速く飛んでくるほど強く離れる");
        Assert.IsGreaterThan(leaving, slow, "近づいてくる人からは離れる");
        Assert.AreEqual(0f, leaving, 1e-3f, "離れていく人からは逃げない（輪の上なら止まっている）");
    }

    /// <summary>野次馬どうしは近いほど押し合う（輪に広がる）。</summary>
    [TestMethod]
    public void Onlookers_SpreadApart()
    {
        var onlooker = new VenueExtra(VenueExtra.Onlooker, [0f, 0f, 0f], Ring: 2f);
        Vector3[] fighters = [new(-2.3f, 1.3f, 0f), new(-1.7f, 1.3f, 0f)]; // 中点 (−2, 0): 自分（0, 0）は輪の上
        Vector3[] still = [Vector3.Zero, Vector3.Zero];
        Vector3[] neighbour = [new(0f, 1f, 0.3f)];
        var push = new CrowdMind(onlooker, Vector3.Zero, Vector3.UnitZ).Read(Sense(Vector3.Zero, fighters, still, neighbour), Dt).MoveWorld;
        Assert.IsLessThan(0f, push.Z, "隣（+Z）から離れる");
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

    /// <summary>NPC の体は選手より粗いセルで、体格（寸法・筋の太さ）と意識の戻りは選手と同じ。立っている間の外からの補助は 0。</summary>
    [TestMethod]
    public void CrowdBody_IsAFightersBuild_CoarserAndWithoutStandingHelp()
    {
        var match = FighterTuning.Default;
        var tuning = CrowdBody.For(match);
        Assert.IsGreaterThan(match.VoxelSize, tuning.VoxelSize);
        Assert.AreEqual(match.Build, tuning.Build, "体格は選手と同じ");
        Assert.AreEqual(match.ConcussionRecoveryRate, tuning.ConcussionRecoveryRate, "意識の戻りは選手と同じ");
        Assert.AreEqual(0f, tuning.JointSupportAssist, "立っている間の補助は無い");
        Assert.AreEqual(0f, tuning.Locomotion!.AssistSoleMargin, "仮想の足裏も無い");
        Assert.AreEqual(0f, match.JointRiseAssist, "起き上がりの補助は NPC だけ（選手の体は変えない）");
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

    /// <summary>手の届く所へ来た選手は両手で突き飛ばす: 手の目標が相手の胸へ出て、体のバネを手へ移す。届かない所の選手には手を出さない。倒れた選手にも出さない。</summary>
    [TestMethod]
    public void Onlooker_ShovesAFighterWithinReach_ButNotADistantOrFallenOne()
    {
        var onlooker = new VenueExtra(VenueExtra.Onlooker, [0f, 0f, 0f], Ring: 2f);
        Vector3[] close = [new(0f, 1.3f, 0.6f), new(0f, 1.3f, 3f)];
        var mind = new CrowdMind(onlooker, Vector3.Zero, Vector3.UnitZ);
        _ = Run(mind, Sense(Vector3.Zero, close, Still), 0.1f);
        Assert.AreEqual(CrowdAct.Shove, mind.Act);
        var drive = Run(mind, Sense(Vector3.Zero, close, Still), 0.15f);
        Assert.IsTrue(drive.Left.Spring > 0f && drive.Right.Spring > 0f, "体のバネを両手へ移す");
        Assert.IsGreaterThan(0.6f, drive.Left.TargetLocal.Z, "手の目標は相手の胸を突き抜ける");

        Vector3[] far = [new(0f, 1.3f, 1.8f), new(0f, 1.3f, 3f)];
        var calm = new CrowdMind(onlooker, Vector3.Zero, Vector3.UnitZ);
        _ = Run(calm, Sense(Vector3.Zero, far, Still), 0.5f);
        Assert.AreEqual(0, calm.Shoves, "届かない選手には手を出さない");
        var kind = new CrowdMind(onlooker, Vector3.Zero, Vector3.UnitZ);
        _ = Run(kind, Sense(Vector3.Zero, close, Still) with { FightersUp = [false, true] }, 0.5f);
        Assert.AreEqual(0, kind.Shoves, "倒れた選手には手を出さない");
    }

    /// <summary>トレイを落とされた店員は腹を立て、選手を掴みに行く（握れたら、もう片方の選手から離れる向きへ引く）。運んでいる間は手を出さない。</summary>
    [TestMethod]
    public void Waiter_WhoLosesTheTray_GrabsAFighterAndPullsThemFromTheOther()
    {
        var waiter = new VenueExtra(VenueExtra.Waiter, [0f, 0f, 0f], [[0f, 0f], [0f, -3f]], Temper: 0.8f);
        Vector3[] fighters = [new(0f, 1.3f, 0.7f), new(0f, 1.3f, 1.6f)];
        var mind = new CrowdMind(waiter, Vector3.Zero, Vector3.UnitZ);
        _ = Run(mind, Sense(Vector3.Zero, fighters, Still, holding: true), 0.5f);
        Assert.AreEqual(CrowdAct.Station, mind.Act, "運んでいる間は道を歩く");
        _ = Run(mind, Sense(Vector3.Zero, fighters, Still), 0.05f);
        Assert.AreEqual(CrowdAct.PullApart, mind.Act, "トレイを失うと止めに入る");
        var held = Sense(Vector3.Zero, fighters, Still) with { Grapple = default(GrappleSense) with { HoldingLeft = true, HoldingRight = true }, GrappleTarget = 0 };
        var pull = Run(mind, held, 0.1f);
        Assert.IsTrue(pull.Left.Grip && pull.Right.Grip, "掴んだまま");
        Assert.IsLessThan(0f, pull.MoveWorld.Z, "もう片方（+Z）から離れる向きへ引く");
        Assert.IsLessThanOrEqualTo((waiter.Pace / CrowdBody.WalkSpeed) + 1e-3f, pull.MoveWorld.Length(), "歩く速さで引く（体の全速で引くと、選手の足が追いつかず店の外まで滑った）");
        _ = Run(mind, held, 3f);
        Assert.AreEqual(1, mind.Pulls);
        Assert.AreNotEqual(CrowdAct.PullApart, mind.Act, "いつまでも掴んでいない（試合は続く）");
    }

    /// <summary>
    /// 掴みに行く間に近い選手が入れ替わっても、狙いは変わらない。違う人を掴んでしまったら、その人をもう片方から離れる向きへ引く
    /// （前は狙いのままの向きへ引いて、2 人を引き寄せえた）。
    /// </summary>
    [TestMethod]
    public void Waiter_KeepsTheTarget_AndPullsWhoeverWasActuallyGrabbed()
    {
        var waiter = new VenueExtra(VenueExtra.Waiter, [0f, 0f, 0f], [[0f, 0f], [0f, -3f]], Temper: 0.8f);
        var mind = new CrowdMind(waiter, Vector3.Zero, Vector3.UnitZ);
        Vector3[] before = [new(-0.8f, 1.3f, 0.5f), new(1.2f, 1.3f, 0.5f)];
        _ = Run(mind, Sense(Vector3.Zero, before, Still, holding: true), 0.1f);
        _ = Run(mind, Sense(Vector3.Zero, before, Still), 0.05f);
        Assert.AreEqual(0, mind.Target);
        Vector3[] swapped = [new(-1.2f, 1.3f, 0.5f), new(0.6f, 1.3f, 0.5f)];
        _ = Run(mind, Sense(Vector3.Zero, swapped, Still), 0.05f);
        Assert.AreEqual(0, mind.Target, "近い人が入れ替わっても狙いは同じ");
        var pull = Run(mind, Sense(Vector3.Zero, swapped, Still) with { Grapple = default(GrappleSense) with { HoldingRight = true }, GrappleTarget = 1 }, 0.05f);
        Assert.AreEqual(1, mind.Target, "掴んだ人を引く");
        Assert.IsGreaterThan(0f, pull.MoveWorld.X, "もう片方（−X）から離れる向き");
    }

    /// <summary>気の強さ 0 の客は、選手が手の届く所へ来ても突き飛ばさない。</summary>
    [TestMethod]
    public void MeekOnlooker_DoesNotShove()
    {
        Vector3[] close = [new(0f, 1.3f, 0.5f), new(0f, 1.3f, 3f)];
        var meek = new CrowdMind(new VenueExtra(VenueExtra.Onlooker, [0f, 0f, 0f], Ring: 2f, Temper: 0f), Vector3.Zero, Vector3.UnitZ);
        _ = Run(meek, Sense(Vector3.Zero, close, Still), 1f);
        Assert.AreEqual(0, meek.Shoves);
    }

    /// <summary>場が熱いほど客は輪を縮め、腕を高く上げて囃す（熱に連続）。</summary>
    [TestMethod]
    public void Onlooker_ClosesInAndRaisesTheArms_AsTheFightHeatsUp()
    {
        var onlooker = new VenueExtra(VenueExtra.Onlooker, [0f, 0f, 0f], Ring: 2f, Temper: 0f);
        Vector3[] fighters = [new(-0.5f, 1.3f, 0f), new(0.5f, 1.3f, 0f)];
        (float Radial, float Hands) At(float heat)
        {
            var command = new CrowdMind(onlooker, Vector3.Zero, Vector3.UnitZ).Read(Sense(new Vector3(2f, 0f, 0f), fighters, Still) with { Heat = heat }, Dt);
            return (command.MoveWorld.X, command.Left.TargetLocal.Y + command.Right.TargetLocal.Y);
        }

        var cold = At(0f);
        var warm = At(0.3f);
        var hot = At(0.6f);
        Assert.IsLessThan(cold.Radial, warm.Radial, "熱いほど内へ");
        Assert.IsLessThan(warm.Radial, hot.Radial);
        Assert.IsGreaterThan(cold.Hands, warm.Hands, "熱いほど手が高い");
        Assert.IsGreaterThan(warm.Hands, hot.Hands);
    }

    /// <summary>焦れた客は、手に取れる物があれば取りに行き、取れたら投げて、手を開く。気の強さ 0 の客は何もしない。</summary>
    [TestMethod]
    public void RestlessOnlooker_FetchesADishAndThrowsIt()
    {
        var onlooker = new VenueExtra(VenueExtra.Onlooker, [0f, 0f, 0f], Ring: 2f, Temper: 1f);
        Vector3[] fighters = [new(-0.5f, 1.3f, 2f), new(0.5f, 1.3f, 2f)];
        var loose = new MiniRing.Grab.PropSense(WeaponKind.Plate, new Vector3(0.4f, 0.8f, 0f), new Vector3(0.4f, 0.8f, 0f), Vector3.Zero, 0.5f, 0.5f, Held: false);
        var mind = new CrowdMind(onlooker, Vector3.Zero, Vector3.UnitZ);
        var sense = Sense(Vector3.Zero, fighters, Still) with { Heat = 1f };
        for (var t = 0f; t < 10f && mind.Act != CrowdAct.Fetch; t += Dt)
        {
            _ = mind.Read(mind.WantsProp ? sense with { Prop = loose } : sense, Dt);
        }

        Assert.AreEqual(CrowdAct.Fetch, mind.Act, "皿を取りに行く");
        var held = sense with { Holding = true, Prop = loose with { Held = true } };
        _ = mind.Read(held, Dt);
        Assert.AreEqual(CrowdAct.Throw, mind.Act, "取れたら投げる");
        var opened = false;
        for (var t = 0f; t < 3f && mind.Act == CrowdAct.Throw; t += Dt)
        {
            opened |= mind.Read(held, Dt).Right.LetGo;
        }

        Assert.IsTrue(opened, "振りの途中で手を開く");
        Assert.AreEqual(1, mind.Throws);

        var meek = new CrowdMind(onlooker with { Temper = 0f }, Vector3.Zero, Vector3.UnitZ);
        _ = Run(meek, sense with { Prop = loose }, 10f);
        Assert.AreEqual(CrowdAct.Station, meek.Act, "気の強さ 0 は手を出さない");
    }

    /// <summary>トレイを運ぶ店員は選手から広く離れて回り、迫られたら下がる。</summary>
    [TestMethod]
    public void WaiterWithATray_KeepsClearOfTheFight_AndBacksAwayFromAFighterComingAtThem()
    {
        // トレイの硬い縁に打つ選手の肘が当たって腕が落ちた（2026-12-23）: 運んでいる間は、手ぶらより広くよけ、迫られたら下がる。
        var waiter = new VenueExtra(VenueExtra.Waiter, [0f, 0f, 0f], [[0f, 0f], [4f, 0f]], Temper: 0f);
        Vector3[] beside = [new(1f, 1.3f, 0.8f), new(1f, 1.3f, 3f)];
        FighterCommand Walk(bool holding, Vector3[] velocities)
            => Run(new CrowdMind(waiter, Vector3.Zero, Vector3.UnitX), Sense(Vector3.Zero, beside, velocities, holding: holding), 0.1f);

        Assert.AreEqual(0f, Walk(holding: false, Still).MoveWorld.Z, 1e-3f, "手ぶらなら 0.8 m 横の選手の脇をまっすぐ通る");
        Assert.IsLessThan(-0.05f, Walk(holding: true, Still).MoveWorld.Z, "トレイを持つと同じ選手から離れる側へ曲がる");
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
