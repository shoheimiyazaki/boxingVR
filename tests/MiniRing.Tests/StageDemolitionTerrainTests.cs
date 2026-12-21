using System.Numerics;
using MiniRing.Bots;
using MiniRing.Materials;
using MiniRing.Venues;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 段 S1c（解体現場、docs/plans/STAGES_PLAN.md §8）の、物理を回さない速い部分: 会場のファイル（壁・鉄球の欄）、壁と鉄球の形、材料の強さの順、
/// 鉄球の通り道の先読み（<see cref="HazardField"/>）とボットの足運びの曲げ（<see cref="TerrainRead"/>）。測った値の写しは持たず、順序・単調で確かめる。
/// 試合・崩れ方・記録の再生は <see cref="StageDemolitionTests"/>。
/// </summary>
[TestClass]
public sealed class StageDemolitionTerrainTests
{
    private const float Gravity = 9.81f;

    [TestMethod]
    public void DemolitionVenue_Loads_WithWallsAndABall_AndRoundTrips()
    {
        var venue = VenueCatalog.Get("demolition");
        Assert.IsFalse(venue.Ring, "リングの無い会場");
        Assert.IsNotNull(venue.Walls);
        Assert.IsNotNull(venue.Swings);
        Assert.IsTrue(venue.Walls.Any(w => w.Material == "brick") && venue.Walls.Any(w => w.Material == "concrete"), "れんがとコンクリートの壁がある");
        Assert.HasCount(2, venue.Swings);
        var again = Venue.FromJson(System.Text.Json.JsonSerializer.Serialize(venue));
        Assert.AreEqual(venue, again, "壁と鉄球の欄も JSON を往復して同じ会場になる（記録の見出しが会場を丸ごと持つ）");
    }

    [TestMethod]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Swings":[{"Name":"b","Pivot":[0,5,0],"Length":5,"Radius":5,"Amplitude":30,"Direction":[0,1],"Start":0}]}""", DisplayName = "ball as long as its cable")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Swings":[{"Name":"b","Pivot":[0,5,0],"Length":5,"Radius":0.3,"Amplitude":120,"Direction":[0,1],"Start":0}]}""", DisplayName = "amplitude past horizontal")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Swings":[{"Name":"b","Pivot":[0,5,0],"Length":5,"Radius":0.3,"Amplitude":30,"Direction":[0,0],"Start":0}]}""", DisplayName = "no swing direction")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Walls":[{"Name":"w","Center":[0,1,0],"Half":[1,1,0.1],"Material":"jelly"}]}""", DisplayName = "unknown wall material")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Walls":[{"Name":"w","Center":[0,1,0],"Half":[5,5,1],"Cell":0.02}]}""", DisplayName = "too many wall cells")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Walls":[{"Name":"a","Center":[0,1,0],"Half":[1,1,0.3]},{"Name":"b","Center":[0,1,2],"Half":[1,1,0.3]},{"Name":"c","Center":[0,1,4],"Half":[1,1,0.3]},{"Name":"d","Center":[0,1,6],"Half":[1,1,0.3]}]}""", DisplayName = "too many cells in all walls")]
    public void FromJson_RejectsBrokenWallsAndSwings(string json)
    {
        Assert.ThrowsExactly<ArgumentException>(() => Venue.FromJson(json));
    }

    /// <summary>れんがの壁は目地から割れる: 目地（モルタル）はれんがより弱く、れんがはコンクリートより弱い（材料の値の順。分岐は無い）。</summary>
    [TestMethod]
    public void Masonry_MortarIsWeakest_ThenBrick_ThenConcrete()
    {
        Assert.IsLessThan(MaterialTable.Brick.Strength, MaterialTable.Mortar.Strength);
        Assert.IsLessThan(MaterialTable.Concrete.Strength, MaterialTable.Brick.Strength);
        Assert.IsLessThan(MaterialTable.Concrete.Density, MaterialTable.Brick.Density, "コンクリートはれんがより重い");
    }

    /// <summary>れんがの壁は長手積み: 横目地と縦目地のモルタルが入り、セルの多くはれんが。コンクリートの壁は 1 つの材質。鉄球の体積は球の体積に近い。</summary>
    [TestMethod]
    public void SiteShapes_BrickHasMortarJoints_BallIsASphere()
    {
        var brick = SiteShapes.Wall(new Vector3(1f, 0.6f, 0.05f), 0.05f, BoxerAnatomy.Brick);
        var mortar = brick.Initial(BoxerAnatomy.Mortar);
        var bricks = brick.Initial(BoxerAnatomy.Brick);
        Assert.IsGreaterThan(0, mortar, "目地がある");
        Assert.IsGreaterThan(mortar, bricks, "セルの多くはれんが");
        var concrete = SiteShapes.Wall(new Vector3(1f, 0.6f, 0.05f), 0.05f, BoxerAnatomy.Concrete);
        Assert.AreEqual(concrete.FilledCount, concrete.Initial(BoxerAnatomy.Concrete), "コンクリートの壁は 1 つの材質");

        const float radius = 0.3f;
        const float cell = 0.03f;
        var ball = SiteShapes.Ball(radius, cell);
        var volume = ball.FilledCount * cell * cell * cell;
        var sphere = 4f / 3f * MathF.PI * radius * radius * radius;
        Assert.AreEqual(sphere, volume, 0.1f * sphere, "鉄球のセルの体積は球の体積（重さは見える大きさから、§1.7）");
    }

    /// <summary>
    /// 鉄球の通り道の先読み: 止まっている球は危なくない（運動エネルギー 0）。振れている球の今の通り道のそばは、通り道から離れた所より危ない。
    /// 同じ所でも、速く振れている球ほど危ない（エネルギーに単調）。
    /// </summary>
    [TestMethod]
    public void HazardField_NearThePathIsDangerous_AndGrowsWithEnergy()
    {
        var pivot = new Vector3(0f, 6.2f, 0f);
        var bottom = pivot - new Vector3(0f, 5f, 0f);
        SwingView Swing(float speed) => new(null!, pivot, bottom, new Vector3(0f, 0f, speed), 1400f, 0.35f, 0f);
        var gravity = new Vector3(0f, -Gravity, 0f);

        var still = HazardField.Forecast([Swing(0f)], gravity);
        Assert.AreEqual(0f, still.Cost(new Vector3(0f, 0f, 0f), 0f), 1e-3f, "止まって吊られている球は危なくない");

        var swinging = HazardField.Forecast([Swing(4f)], gravity);
        var onPath = swinging.Cost(new Vector3(0f, 0f, 0.5f), 0f);
        var beside = swinging.Cost(new Vector3(1.0f, 0f, 0.5f), 0f);
        var far = swinging.Cost(new Vector3(3f, 0f, 0.5f), 0f);
        Assert.IsGreaterThan(0.5f, onPath, "通り道の上は危ない");
        Assert.IsLessThan(onPath, beside, "通り道の横は通り道の上より危なくない");
        Assert.IsLessThan(beside, far, "遠いほど危なくない");

        var slow = HazardField.Forecast([Swing(0.5f)], gravity);
        Assert.IsLessThan(onPath, slow.Cost(new Vector3(0f, 0f, 0.5f), 0f), "遅い球の通り道は速い球の通り道より危なくない");
    }

    /// <summary>
    /// 足運びの曲げ: 床の真ん中（足場の危なさ 0）で、鉄球の通り道へ向かう歩みは弱められ、通り道の上に立っていれば離れる向きへ押される。
    /// 鉄球の無い同じ所では足運びを変えない（迫る物が足場の危なさと同じ式に入るだけで、逃げ方を別に書かない）。
    /// </summary>
    [TestMethod]
    public void Steer_HoldsStepsIntoTheBallPath_AndLeavesIt()
    {
        var venue = VenueCatalog.Get("demolition") with { Walls = [], Swings = [] };
        var origin = Vector3.Zero;
        var terrain = Terrain.For(venue, RingLayout.DrillBoxing, origin);
        var pivot = new Vector3(0f, 6.2f, 0f);
        var swing = new SwingView(null!, pivot, pivot - new Vector3(0f, 5f, 0f), new Vector3(0f, 0f, 4f), 1400f, 0.35f, 0f);
        var hazards = HazardField.Forecast([swing], new Vector3(0f, -Gravity, 0f));

        var beside = new Vector3(-0.9f, 0f, 0.3f); // 通り道（x = 0 の面）の横
        var toward = new Vector3(1f, 0f, 0f);
        var none = Vector3.Zero;
        var free = TerrainRead.Steer(terrain, beside, Vector3.Zero, toward, ref none);
        Assert.AreEqual(toward.X, free.X, 1e-4f, "鉄球が無ければ床の真ん中で足運びを変えない");

        var step = Vector3.Zero;
        var held = TerrainRead.Steer(terrain, beside, Vector3.Zero, toward, ref step, hazards);
        Assert.IsLessThan(toward.X * 0.5f, held.X, "通り道へ向かう歩みは弱められる");

        var onPath = new Vector3(-0.1f, 0f, 0.3f);
        var still = Vector3.Zero;
        var leave = TerrainRead.Steer(terrain, onPath, Vector3.Zero, Vector3.Zero, ref still, hazards);
        Assert.IsLessThan(0f, leave.X, "通り道の上では、通り道から離れる向き（-x）へ押される");
    }

    /// <summary>壊れる面の源の見本: 1 枚の箱（上面 y = 0）で、<see cref="Present"/> が偽なら面が無い。</summary>
    private sealed class OneTile : Terrain.ISurfaceSource
    {
        public bool Present { get; set; } = true;

        public int Count => 1;

        public bool TryGet(int i, out (Vector3 Center, Vector3 Half, Quaternion Inverse, float Y, SurfaceMaterial Material) box)
        {
            box = (new Vector3(8f, -0.15f, 0f), new Vector3(0.5f, 0.15f, 0.5f), Quaternion.Identity, 0f, SurfaceMaterials.Concrete);
            return Present;
        }
    }

    /// <summary>
    /// 壊れる面（床の板・壁）は足の下の面として静的な部品と同じ式で読まれ、板が無くなれば面も無くなる（同じ点の危なさが連続に変わる）。
    /// 壁の上面は、その脇を落ちる点（面より下の高さ）の「床」には読まない。
    /// </summary>
    [TestMethod]
    public void BreakableSurface_IsTheFloor_UntilItGoes()
    {
        var venue = VenueCatalog.Get("demolition") with { Walls = [], Swings = [] };
        var terrain = Terrain.For(venue, RingLayout.DrillBoxing, Vector3.Zero);
        var tile = new OneTile();
        terrain.Breakable = tile;
        var on = new Vector3(8f, 0f, 0f);

        Assert.AreEqual(0f, terrain.Below(on, 0.25f).Y, 1e-5f, "板の上面が足の下の面");
        Assert.AreEqual(0f, terrain.Danger(on, 0f), 1e-3f, "板の上は危なくない");
        Assert.AreEqual(0f, terrain.StandHeight(on), 1e-5f, "立っている面");
        Assert.IsLessThan(-1f, terrain.Below(new Vector3(8f, -1f, 0f), float.PositiveInfinity).Y, "面より低い点（脇を落ちる破片）は面の上へ引き上げられない");

        tile.Present = false;
        Assert.IsLessThan(-1f, terrain.Below(on, 0.25f).Y, "板が無くなればそこの面は無い");
        Assert.IsGreaterThan(0.9f, terrain.Danger(on, 0f), "面の無い所は危ない（落差が大きい）");
    }
}
