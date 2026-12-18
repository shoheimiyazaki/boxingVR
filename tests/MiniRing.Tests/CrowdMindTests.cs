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
        var start = mind.Read(Sense(Vector3.Zero, holding: true));
        Assert.AreEqual(1, mind.NextPoint, "最初の点の上に立っていれば次の点へ");
        Assert.IsGreaterThan(0f, start.MoveWorld.X, "次の点（+X）へ歩く");
        _ = mind.Read(Sense(new Vector3(2f, 0f, 0f), holding: true));
        Assert.AreEqual(0, mind.NextPoint, "端に着いたら折り返す");
        var back = mind.Read(Sense(new Vector3(2f, 0f, 0f), holding: true));
        Assert.IsLessThan(0f, back.MoveWorld.X, "戻る向きへ歩く");
        Assert.IsTrue(back.Left.Grip && back.Right.Grip, "立って運んでいる間はトレイを握る");
    }

    /// <summary>倒れた店員は握りを開く（持ち物を放す）。それでも次の点を目標に持ち続ける（起き上がりと手足の振りは体の側）。</summary>
    [TestMethod]
    public void FallenWaiter_LetsGoOfTheTray_ButKeepsItsGoal()
    {
        var waiter = new VenueExtra(VenueExtra.Waiter, [0f, 0f, 0f], [[0f, 0f], [2f, 0f]]);
        var mind = new CrowdMind(waiter, Vector3.Zero, Vector3.UnitZ);
        var down = mind.Read(Sense(new Vector3(-1f, 0f, 0f), standing: false, holding: true));
        Assert.IsTrue(down.Left.LetGo && down.Right.LetGo, "倒れたらトレイを放す");
        Assert.IsGreaterThan(0f, down.MoveWorld.X, "目標の点は変わらない");
    }

    /// <summary>野次馬は戦いの中点からの輪の距離を保つ: 近すぎれば外へ、遠すぎれば内へ（ずれに連続に比例）。</summary>
    [TestMethod]
    public void Onlooker_KeepsTheRingDistance()
    {
        var onlooker = new VenueExtra(VenueExtra.Onlooker, [0f, 0f, 0f], Ring: 2f);
        Vector3[] fighters = [new(-0.5f, 1.3f, 0f), new(0.5f, 1.3f, 0f)];
        Vector3[] still = [Vector3.Zero, Vector3.Zero];
        float Radial(float x) => new CrowdMind(onlooker, Vector3.Zero, Vector3.UnitZ).Read(Sense(new Vector3(x, 0f, 0f), fighters, still)).MoveWorld.X;
        Assert.IsGreaterThan(0f, Radial(1f), "近すぎれば外へ");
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
            return new CrowdMind(onlooker, Vector3.Zero, Vector3.UnitZ).Read(Sense(self, fighters, velocities)).MoveWorld.X;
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
        var push = new CrowdMind(onlooker, Vector3.Zero, Vector3.UnitZ).Read(Sense(Vector3.Zero, fighters, still, neighbour)).MoveWorld;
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

    /// <summary>NPC の体は選手の体と同じ式でボクセルを粗くしただけ: ボクセルの 1 辺は倍、立つのは関節の道。</summary>
    [TestMethod]
    public void CrowdBody_IsCoarserAndStandsOnItsJoints()
    {
        var tuning = CrowdBody.For(FighterTuning.Default);
        Assert.AreEqual(FighterTuning.Default.VoxelSize * CrowdBody.VoxelScale, tuning.VoxelSize, 1e-7f);
        Assert.IsNotNull(tuning.Locomotion);
        Assert.AreEqual(MiniRing.Locomotion.FootDriveKind.Joint, tuning.Locomotion.FootDrive);
    }
}
