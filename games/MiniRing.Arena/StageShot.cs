using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Aigis.Foundation;
using Aigis.Render;
using MiniRing.Bots;
using MiniRing.Venues;

namespace MiniRing.Arena;

/// <summary>
/// 会場の静止画（stageshot、docs/STAGE_LOOK.md）: 試合を決まった時刻まで進めて、動画と同じ横のカメラ（または --eye / --target）で 1 枚ずつ撮る。
/// 会場の見た目を直しながら見比べるための道具。試合は変えない（同じ種なら同じ瞬間が撮れる）。
/// </summary>
internal static class StageShot
{
    public static readonly string[] OptionNames =
    [
        VenueOption.OptionName, "times", "seed", "red", "blue", "out", "width", "height", "camera-scale", "eye", "target", "fov", "looks", "classic", "supersample", "bench", "red-char", "blue-char", "follow", "name", "occasion", "bare", "fight",
    ];

    public static int Run(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        if (o.Get("looks") is { } looks)
        {
            StagingCatalog.Try(looks);
        }

        var venues = (o.Get(VenueOption.OptionName) ?? string.Join(',', StagingCatalog.Venues.Order(StringComparer.Ordinal))).Split(',');
        if (o.Get("red-char") is not null && o.Get(VenueOption.OptionName) is null)
        {
            venues = ["ring"]; // 体を見る写し: 普通のリング
        }

        var times = (o.Get("times") ?? "2").Split(',').Select(t => float.Parse(t, CultureInfo.InvariantCulture)).Order().ToArray();
        var width = o.Int("width", 1280, min: 64);
        var height = o.Int("height", 720, min: 64);
        var directory = o.Get("out") ?? throw new ArgumentException("--out <フォルダ> が要ります（画像はワークツリーの外へ）。");
        var classic = o.Get("classic") is not null;
        Directory.CreateDirectory(directory);
        using var renderer = new HeadlessRenderer((uint)width, (uint)height);
        foreach (var name in venues)
        {
            var venue = name == "ring" ? null : VenueCatalog.Load(name);
            var blue = o.Get("blue") ?? "swarmer";
            var cpu = BotCatalog.Corners(blue);
            var red = o.Get("red") ?? "champion";
            var corners = cpu with { Player = s => BotCatalog.Create(red, s), PlayerName = red, Venue = venue };
            if (o.Get("red-char") is { } redChar)
            {
                // 名簿の 2 人を立たせて撮る（--follow red|blue と、体の座標の --eye / --target。形・色・質感を近くで見る）。
                corners = MiniRing.Characters.CharacterBout.WithCharacters(corners with { Player = _ => new StandGuard() },
                    MiniRing.Characters.CharacterRoster.Get(redChar), MiniRing.Characters.CharacterRoster.Get(o.Get("blue-char") ?? "marcus"))
                    with { Cpu = _ => new StandGuard(), PlayerWear = MiniRing.Characters.CharacterRoster.Get(redChar).Wear, CpuWear = MiniRing.Characters.CharacterRoster.Get(o.Get("blue-char") ?? "marcus").Wear };
            }

            if (o.Get("fight") is not null && o.Get("red-char") is { } fighter)
            {
                // --fight yes: 立っているだけでなく、名簿の 2 人が自分の武器で戦う（時刻は --times）。
                corners = MiniRing.Characters.CharacterBout.For(MiniRing.Characters.CharacterRoster.Get(fighter), MiniRing.Characters.CharacterRoster.Get(o.Get("blue-char") ?? "marcus"), o.Int("seed", 1), referee: false) with { Venue = venue };
            }

            using var game = new BoxingGame(null, o.Int("seed", 1), corners)
            {
                CinematicStage = !classic,
                StageSupersample = o.Float("supersample", 1f, min: 0.25f),
            };
            game.Occasion = o.Get("occasion");
            game.Dressed = o.Get("bare") is null;
            var instances = new List<PrimitiveInstance>();
            var lines = new List<DebugLine>();
            var steps = 0;
            foreach (var time in times)
            {
                for (; steps < time * 240f; steps++)
                {
                    game.Step(default, 1f / 240f);
                }

                BoxingRenderer.Fill(game, showTargetGhosts: false, instances, lines);
                var (viewProjection, eye) = Camera(game, o, (float)width / height);
                byte[] Draw() => renderer.RenderPrimitiveScene(ArenaLook.BackgroundOf(game), viewProjection, instances, lines, [], particles: game.BuildParticles(), decals: game.BuildDecals(),
                    lighting: game.BuildLighting(), shadow: game.BuildShadow(), cameraPosition: eye, postProcess: game.BuildPostProcess(), voxels: game.BuildVoxelVolumes());
                var rgba = Draw();
                var path = Path.Combine(directory, $"{o.Get("name") ?? Path.GetFileNameWithoutExtension(name)}-{time.ToString("0.##", CultureInfo.InvariantCulture)}.png");
                PngWriter.WriteRgba(path, width, height, rgba);
                Console.WriteLine($"{path}（部品 {instances.Count}）");
                if (o.Int("bench", 0) is var frames and > 0)
                {
                    // 描く時間（画像を読み戻すまで。窓に出すときはこれより短い）。
                    var watch = Stopwatch.StartNew();
                    for (var i = 0; i < frames; i++)
                    {
                        Draw();
                    }

                    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  描画 {watch.Elapsed.TotalMilliseconds / frames:0.0} ms/枚（{frames} 枚の平均、{width}×{height}、読み戻しこみ）"));
                }
            }
        }

        return 0;
    }

    private static (Matrix4x4 ViewProjection, Vector3 Eye) Camera(BoxingGame game, Options o, float aspect)
    {
        Vector3 At(string option, string text)
        {
            var v = text.Split(',').Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray();
            if (o.Get("follow") is { } who && v.Length == 3)
            {
                var body = who == "blue" ? game.Cpu : game.Player;
                return body.PelvisPosition + body.Frame.Rotate(new Vector3(v[0], v[1], v[2])); // 体の座標（左 +X・上 +Y・前 +Z）
            }

            return v.Length == 3 ? game.Ring.SurfaceCenter + new Vector3(v[0], v[1], v[2]) : throw new ArgumentException($"--{option} は x,y,z（基準点から [m]）です。");
        }

        Vector3 eye, target;
        if (o.Get("eye") is { } from)
        {
            (eye, target) = (At("eye", from), At("target", o.Get("target") ?? "0,1,0"));
        }
        else
        {
            var view = game.Venue?.ViewDirection ?? -Vector3.UnitZ;
            var (middle, reach, yaw) = VideoMaker.SideStageAim(game, view, o.Float("camera-scale", 1f, min: 0.1f));
            (eye, target) = VideoMaker.SideStageEye(game, middle, reach, yaw);
        }

        return DisplaySpace.Standard.Camera(eye, target, Vector3.UnitY, o.Float("fov", 45f, min: 5f) * MathF.PI / 180f, aspect, 0.05f, 160f);
    }
}
