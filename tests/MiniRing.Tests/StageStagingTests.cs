using System.Numerics;
using Aigis.Render;
using Aigis.Render.Cinematic;
using MiniRing.Bots;
using MiniRing.Replay;
using MiniRing.Venues;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// 会場の見せ方（docs/STAGE_LOOK.md）: ファイルが会場と素材を正しく指し、間違いは読むときに断られ、描画だけに効いて試合を変えない。
/// 色や明るさの値は固定しない（目で見る）。GPU は使わない。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class StageStagingTests
{
    private static readonly Vector3 Surface = new(0f, 1f, 0f);

    public static IEnumerable<object[]> StagedVenues => StagingCatalog.Venues.Order(StringComparer.Ordinal).Select(v => new object[] { v });

    [TestMethod]
    [DynamicData(nameof(StagedVenues))]
    public void Looks_NameOnlyThingsThatExist(string id)
    {
        var staging = StagingCatalog.For(id)!;
        var venue = VenueCatalog.Get(id);
        foreach (var name in staging.Surfaces.Keys)
        {
            Assert.IsTrue(venue.Pieces.Any(p => name.EndsWith('*') ? p.Name.StartsWith(name[..^1], StringComparison.Ordinal) : p.Name == name), $"{id} に部品 {name} が無い");
        }

        if (staging.Sky is { } sky)
        {
            CollectionAssert.Contains(StageAssets.SkyNames.ToList(), sky);
        }

        foreach (var model in staging.Models.Concat(staging.Movers.Values.SelectMany(m => m.Models)))
        {
            CollectionAssert.Contains(StageAssets.ModelNames.ToList(), model.Model);
        }
    }

    /// <summary>上限を超えた灯りは黙って落ち、4 つ目からの影は出ない。書いた物は全部見えるように、ファイルの側で上限に収める。</summary>
    [TestMethod]
    [DynamicData(nameof(StagedVenues))]
    public void Looks_KeepWithinTheLightsTheRendererDraws(string id)
    {
        var staging = StagingCatalog.For(id)!;
        var written = staging.Lights.Sum(l => (l.Repeat ?? []).Aggregate(1, (n, r) => n * (int)r[0]));
        Assert.IsLessThanOrEqualTo(SceneEnvironment.MaxLights, written);
        var environment = VenueStage.Environment(staging, Surface, 3.7f);
        Assert.IsLessThanOrEqualTo(3, environment.Lights.Count(l => l.CastsShadow), "影つきの灯りは 3 つまで");
        Assert.IsNotNull(environment.Sky);
    }

    [TestMethod]
    [DataRow("""{}""", DisplayName = "no venue")]
    [DataRow("""{"Venues":["x"],"Fogg":{}}""", DisplayName = "unknown field")]
    [DataRow("""{"Venues":["x"],"SkyTint":[1,1]}""", DisplayName = "two channels")]
    [DataRow("""{"Venues":["x"],"Solids":{"WreckingBall":1.5}}""", DisplayName = "brighter than its material")]
    [DataRow("""{"Venues":["x"],"Boxes":[{"Name":"b","Center":[0,0,0],"Half":[1,0,1]}]}""", DisplayName = "flat box")]
    [DataRow("""{"Venues":["x"],"Models":[{"Model":"gear","Position":[0,0,0],"Scale":0}]}""", DisplayName = "no size")]
    [DataRow("""{"Venues":["x"],"Scatters":[{"Count":100000,"Center":[0,0,0],"Half":[1,1,1],"Size":[0.1,0.2],"Colors":[[1,1,1]]}]}""", DisplayName = "too many pieces")]
    [DataRow("""{"Venues":["x"],"Scatters":[{"Count":3,"Colors":[]}]}""", DisplayName = "chips of no colour")]
    [DataRow("""{"Venues":["x"],"Cities":[{"Count":3,"Colors":[]}]}""", DisplayName = "city of no colour")]
    [DataRow("""{"Venues":["x"],"Sun":null}""", DisplayName = "null section")]
    [DataRow("""{"Venues":["x"],"Boxes":null}""", DisplayName = "null list")]
    [DataRow("""{"Venues":["x"],"Lights":[null]}""", DisplayName = "null item")]
    [DataRow("""{"Venues":["x"],"Boxes":[{"Name":"b","Repeat":[[500,1,0,0],[500,0,0,1]]}]}""", DisplayName = "too many repeats")]
    public void FromJson_RejectsBrokenLooks(string json) => Assert.ThrowsExactly<ArgumentException>(() => VenueStaging.FromJson(json, "bad"));

    /// <summary>
    /// 会場の飾りはリプレイの場面どうしで共有する。場面ごとに持つと、飾りの多い会場ではメモリの上限を使い切って場面が間引かれ、短いパンチが補間で消える。
    /// </summary>
    [TestMethod]
    [DynamicData(nameof(StagedVenues))]
    public void ReplayFrames_ShareTheScenery(string id)
    {
        using var game = new BoxingGame(seed: 5, corners: BotCatalog.Corners("swarmer") with { RedBotStyle = BotCatalog.Style("champion"), Venue = VenueCatalog.Get(id) });
        using var stream = new MemoryStream();
        using (var recorder = new ReplayRecorder(stream, game, "test"))
        {
            for (var i = 0; i < 240 * 2; i++)
            {
                recorder.Step(game, default, 1f / 240f);
            }
        }

        using var scanner = new ReplayScanner(ReplayFile.Read(new MemoryStream(stream.ToArray())));
        scanner.ScanAll();
        Assert.IsNull(scanner.FirstDivergence);
        var scenery = VenueStage.Dress(game.Venue!, game.Staging!, game.VenueVisuals, game.Ring.SurfaceCenter).Count;
        foreach (var frame in scanner.Frames.Between(-1f, scanner.Duration + 1f).Skip(1))
        {
            Assert.IsGreaterThanOrEqualTo(scenery, frame.Instances.Count - frame.Instances.OwnCount, $"{id} {frame.Time:F2}s: 場面だけの部品 {frame.Instances.OwnCount}、飾り {scenery}");
        }
    }

    /// <summary>描画だけ: 見せ方を使って絵の材料を毎フレーム作っても、試合の状態は使わない試合とビット単位で同じ。</summary>
    [TestMethod]
    public void Staging_DoesNotTouchTheMatch()
    {
        static ulong Play(bool cinematic)
        {
            using var game = new BoxingGame(seed: 5, corners: BotCatalog.Corners("swarmer") with { Player = s => BotCatalog.Create("champion", s), PlayerName = "champion", Venue = VenueCatalog.Get("press-factory") })
            {
                CinematicStage = cinematic,
            };
            var instances = new List<PrimitiveInstance>();
            var lines = new List<DebugLine>();
            for (var i = 0; i < 120; i++)
            {
                game.Step(default, 1f / 60f);
                BoxingRenderer.Fill(game, showTargetGhosts: false, instances, lines);
                _ = game.BuildLighting();
                _ = game.BuildParticles();
            }

            Assert.AreEqual(cinematic, game.BuildLighting().Environment is not null);
            return game.StateChecksum();
        }

        Assert.AreEqual(Play(false), Play(true));
    }

    [TestMethod]
    public void Mover_FollowsTheMovingThing_AndUnlistedOnesKeepTheirOldShape()
    {
        var staging = StagingCatalog.For("press-factory")!;
        var into = new List<PrimitiveInstance>();
        Assert.IsFalse(VenueStage.Move(staging, "no-such-press", Vector3.Zero, Quaternion.Identity, into));
        Assert.IsEmpty(into);
        Assert.IsTrue(VenueStage.Move(staging, "press-1", Vector3.Zero, Quaternion.Identity, into));
        var still = into.ToArray();
        into.Clear();
        var drop = new Vector3(0f, -1.5f, 0f);
        Assert.IsTrue(VenueStage.Move(staging, "press-1", drop, Quaternion.Identity, into));
        for (var i = 0; i < still.Length; i++)
        {
            Assert.IsLessThan(1e-5f, Vector3.Distance(still[i].Model.Translation + drop, into[i].Model.Translation));
        }
    }

    /// <summary>面はまとめられても閉じている: 発散定理で出した体積が、詰まっているマスの体積に等しい。</summary>
    [TestMethod]
    public void ModelMesh_EnclosesExactlyItsCells()
    {
        const float Cell = 0.05f;
        var size = (X: 4, Y: 3, Z: 5);
        var cells = new byte[size.X * size.Y * size.Z];
        var random = new Random(3);
        for (var i = 0; i < cells.Length; i++)
        {
            cells[i] = random.Next(3) switch { 0 => 0, 1 => 7, _ => (byte)StageModelMesh.FirstGlow };
        }

        var mesh = StageModelMesh.From(new VoxScene([new VoxModel($"m@{Cell.ToString(System.Globalization.CultureInfo.InvariantCulture)}", size, cells)], new uint[256]), "m");
        var volume = 0f;
        foreach (var part in mesh.Parts)
        {
            var stride = MeshData.FloatsPerVertex;
            Vector3 At(int i) => new(part.Mesh.Vertices[i * stride], part.Mesh.Vertices[(i * stride) + 1], part.Mesh.Vertices[(i * stride) + 2]);
            for (var i = 0; i < part.Mesh.VertexCount; i += 3)
            {
                volume += Vector3.Dot(At(i), Vector3.Cross(At(i + 1), At(i + 2))) / 6f;
            }
        }

        Assert.AreEqual(cells.Count(c => c != 0) * Cell * Cell * Cell, MathF.Abs(volume), 1e-6f);
        Assert.IsTrue(mesh.Parts.Any(p => p.Kind == StageModelKind.Glow));
        Assert.ThrowsExactly<InvalidDataException>(() => StageModelMesh.From(new VoxScene([new VoxModel("m", size, cells)], new uint[256]), "m"));
    }

    [TestMethod]
    public void Sky_GradesItsOwnLightToo()
    {
        var sky = StageAssets.Sky(StageAssets.SkyNames[0]);
        Assert.AreSame(sky, StageAssets.Sky(StageAssets.SkyNames[0], 1f, 1f, Vector3.One), "何も変えなければ同じ物（GPU の写しも 1 つ）");
        var grey = sky.Graded(0f, 1f, Vector3.One);
        Assert.IsTrue(grey.Texels.All(t => MathF.Abs(t.X - t.Y) < 1e-3f && MathF.Abs(t.Y - t.Z) < 1e-3f), "彩度 0 は灰色");
        Assert.IsLessThan(1e-3f, MathF.Abs(grey.Harmonics[0].X - grey.Harmonics[0].Z), "環境光も灰色になる");

        var solid = SkyPanorama.Solid(new Vector3(0.6f));
        var red = solid.Graded(1f, 1f, new Vector3(2f, 1f, 1f));
        Assert.AreEqual(solid.Harmonics[0].X * 2f, red.Harmonics[0].X, 1e-4f);
        Assert.AreEqual(solid.Harmonics[0].Y, red.Harmonics[0].Y, 1e-4f);
    }

    /// <summary>影の地図の手前の面を光の側へ伸ばす: 横の細かさは同じまま、箱の上の屋根まで入り、前後の順は変わらない。</summary>
    [TestMethod]
    public void ShadowMap_ReachesARoofAboveItsBox_WithoutLosingGrain()
    {
        var toLight = Vector3.Normalize(new Vector3(0.3f, 1f, 0.2f));
        var box = Camera.DirectionalShadowViewProjection(new Vector3(-5f), new Vector3(5f), toLight);
        var longer = CinematicPipeline.TowardLight(box, 12f);
        var roof = toLight * 18f;
        Assert.IsLessThan(0f, Vector3.Transform(roof, box).Z, "元の地図では屋根は手前の面の外");
        var (floor, high) = (Vector3.Transform(Vector3.Zero, longer), Vector3.Transform(roof, longer));
        Assert.IsTrue(high.Z >= 0f && high.Z < floor.Z && floor.Z < 1f);
        var before = Vector3.Transform(new Vector3(2f, 1f, -3f), box);
        var after = Vector3.Transform(new Vector3(2f, 1f, -3f), longer);
        Assert.AreEqual(before.X, after.X, 1e-6f);
        Assert.AreEqual(before.Y, after.Y, 1e-6f);
    }

    /// <summary>画面の外の物も影は落とす。灯りの形は影を落とさない（自分の光を遮らない）。</summary>
    [TestMethod]
    public void Instances_OutOfViewStillCast_LampsDoNot()
    {
        static PrimitiveInstance Box(Vector3 at, MaterialKind material) => new(PrimitiveKind.Cube, Matrix4x4.CreateTranslation(at), Vector3.Zero, Vector4.One, material);
        var view = Matrix4x4.CreateLookAt(new Vector3(0f, 0f, 5f), Vector3.Zero, Vector3.UnitY) * Matrix4x4.CreatePerspectiveFieldOfView(1f, 1f, 0.1f, 100f);
        var pack = new CinematicInstances();
        pack.Pack([Box(Vector3.Zero, MaterialKind.Standard), Box(new Vector3(0f, 0f, 50f), MaterialKind.Standard), Box(Vector3.Zero, MaterialKind.Emissive), Box(new Vector3(0f, 0f, 50f), MaterialKind.Emissive)],
            view, new SceneEnvironment());
        Assert.HasCount(1, pack.Batches);
        var batch = pack.Batches[0];
        Assert.AreEqual((1, 1, 1), (batch.SeenOnly, batch.SeenAndCasting, batch.CastingOnly));
        Assert.AreEqual(3, pack.Count);
    }
}
