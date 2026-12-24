using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Gimmicks.Kinds;
using MiniRing.Venues;

namespace MiniRing.Arena;

/// <summary>
/// 這う小さな生き物の寄りの動画（pestvideo、docs/XENOBIOLOGY.md §7）: 1 匹を寄って追い、何をしているか・食べた量・獲物の血と意識を焼き込む。
/// 試合は変えない（同じ種・引数なら <c>video</c> と同じ）。<c>--stand yes</c> は、構えて立つだけの 2 人（動きそのものを見る）。
/// </summary>
internal static class PestVideo
{
    public static readonly string[] OptionNames = [VenueOption.OptionName, "red-char", "blue-char", "seed", "seconds", "from", "speed", "fps", "width", "height", "dist", "focus", "stand", "out", "no-video"];

    /// <summary>1 匹を追い続ける時間 [s]（この間は、死ぬまで替えない）。</summary>
    private const float Hold = 4f;

    public static int Run(Options o)
    {
        var path = o.Get("out") ?? throw new ArgumentException("--out <動画.mp4> が要ります（ワークツリーの外へ）。");
        var (width, height, fps) = (o.Int("width", 960, min: 64), o.Int("height", 540, min: 64), o.Int("fps", 60, min: 10));
        var (seconds, from, speed) = (o.Float("seconds", 15f, min: 0.1f), o.Float("from", 0f, min: 0f), o.Float("speed", 1f, min: 0.05f));
        var (red, blue) = (CharacterRoster.Get(o.Get("red-char") ?? "marcus"), CharacterRoster.Get(o.Get("blue-char") ?? "ramon"));
        var corners = CharacterBout.WithCharacters(BotCatalog.Corners("swarmer") with { Player = _ => new StandGuard(), Venue = VenueCatalog.Load(o.Get(VenueOption.OptionName) ?? "hatchery") }, red, blue);
        if (o.Get("stand") is not null)
        {
            corners = corners with { Player = _ => new StandGuard(), Cpu = _ => new StandGuard() };
        }

        using var game = new BoxingGame(null, o.Int("seed", 1), corners);
        using var renderer = new HeadlessRenderer((uint)width, (uint)height);
        using var ffmpeg = Process.Start(new ProcessStartInfo("ffmpeg",
            $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {width}x{height} -r {fps} -i - -c:v libx264 -pix_fmt yuv420p -crf 21 -preset fast \"{path}\"")
        {
            RedirectStandardInput = true,
            UseShellExecute = false,
        }) ?? throw new IOException("ffmpeg を起動できません（PATH にありますか）。");

        var instances = new List<PrimitiveInstance>();
        var lines = new List<DebugLine>();
        var steps = 0;
        var said = 0f;
        for (var frame = 0; ; frame++)
        {
            var until = frame * speed / fps;
            if (until > seconds)
            {
                break;
            }

            for (; steps < until * 240f; steps++)
            {
                game.Step(default, 1f / 240f);
            }

            var animals = game.GimmickStates<IReadOnlyList<CrawlSighting>>().SelectMany(s => s).ToArray();
            if (until >= said)
            {
                said += 1f;
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{until,5:0.0}s ") + string.Join(' ', animals.Where(a => a.Mood != CrawlMood.Egg).GroupBy(a => (a.Mood, On: a.Ridden)).OrderBy(g => g.Key.Mood)
                    .Select(g => $"{g.Key.Mood}{(g.Key.On ? "(体)" : "")}×{g.Count()}")) + $" 食べた {animals.Sum(a => a.Eaten) * 1e6f:0} cm³"
                    + string.Create(CultureInfo.InvariantCulture, $" | 赤 血 -{game.Player.BloodLoss:P0} 意識 {game.Player.Consciousness:0.00} {game.Player.State}{(game.Player.IsDead ? " 死" : "")} | 青 血 -{game.Cpu.BloodLoss:P0} 意識 {game.Cpu.Consciousness:0.00} {game.Cpu.State}{(game.Cpu.IsDead ? " 死" : "")}"));
            }

            if (until < from || Choose(animals, o.Int("focus", -1), until) is not { } a)
            {
                continue;
            }

            BoxingRenderer.Fill(game, showTargetGhosts: false, instances, lines);
            var (viewProjection, eye) = Camera(game, a, o.Float("dist", 0.62f, min: 0.1f), speed / fps, (float)width / height);
            ScreenTextDraw[] text =
            [
                new(string.Create(CultureInfo.InvariantCulture, $"{until,5:0.0} 秒  {Doing(a)}  腹 {a.Gut * 1e6f:0} cm³"), new Vector2(14f, 26f), 20f, new Vector4(1f, 1f, 1f, 1f), TextAnchor.Left),
                new(string.Create(CultureInfo.InvariantCulture, $"失った血 赤 {game.Player.BloodLoss * 100f:0} % 青 {game.Cpu.BloodLoss * 100f:0} %"), new Vector2(14f, 52f), 16f, new Vector4(0.9f, 0.9f, 0.9f, 1f), TextAnchor.Left),
            ];
            ffmpeg.StandardInput.BaseStream.Write(renderer.RenderPrimitiveScene(ArenaLook.BackgroundOf(game), viewProjection, instances, lines, text, particles: game.BuildParticles(), decals: game.BuildDecals(),
                lighting: game.BuildLighting(), shadow: game.BuildShadow(), cameraPosition: eye, postProcess: game.BuildPostProcess(), voxels: game.BuildVoxelVolumes()));
        }

        ffmpeg.StandardInput.Close();
        ffmpeg.WaitForExit();
        Console.WriteLine($"{path} checksum {game.StateChecksum():x16}");
        return ffmpeg.ExitCode;
    }

    private static string Doing(CrawlSighting a) => a.Mood switch
    {
        CrawlMood.Prowl => a.Ridden ? "体を這う" : "這う",
        CrawlMood.Coil => "跳ぶ前",
        CrawlMood.Loose => "宙",
        CrawlMood.Feed => "食い破る",
        CrawlMood.Purge => "吐く",
        CrawlMood.Dead => "潰れた",
        _ => "卵",
    };

    private static int _on = -1;
    private static float _since;
    private static Vector3 _aim, _eye;

    /// <summary>追う 1 匹: 食っている物・体の上の物・跳ぶ物・這う物の順に見どころとし、しばらくは替えない。</summary>
    private static CrawlSighting? Choose(CrawlSighting[] animals, int fixedOne, float time)
    {
        if (animals.Length == 0)
        {
            return null;
        }

        if (fixedOne >= 0)
        {
            return animals[Math.Min(fixedOne, animals.Length - 1)];
        }

        if (_on >= 0 && _on < animals.Length && time - _since < Hold && (animals[_on].Mood != CrawlMood.Dead || time - _since < 2f))
        {
            return animals[_on];
        }

        var best = Enumerable.Range(0, animals.Length).OrderByDescending(i => (animals[i].Mood switch
        {
            CrawlMood.Feed => 5f,
            CrawlMood.Purge => 4.5f,
            CrawlMood.Prowl => animals[i].Ridden ? 4f : 2f,
            CrawlMood.Coil => 3.5f,
            CrawlMood.Loose => 2.5f,
            CrawlMood.Egg => 1f,
            _ => 0f,
        }) - (i == _on ? 1.5f : 0f)).First();
        (_on, _since) = (best, time);
        return animals[best];
    }

    /// <summary>生き物の、面の外の側から寄る。急に切り替わらず、なめらかに追う。</summary>
    private static (Matrix4x4 ViewProjection, Vector3 Eye) Camera(BoxingGame game, CrawlSighting a, float distance, float dt, float aspect)
    {
        // 体に隠れない向き: 12 の向きのうち、間に部位が無く、今の向き・面の外に近い物。
        var best = float.NegativeInfinity;
        var out_ = Vector3.UnitZ;
        for (var k = 0; k < 12; k++)
        {
            var (s, c) = MathF.SinCos(k * MathF.Tau / 12f);
            var way = new Vector3(s, 0f, c);
            var from = a.Middle + (way * distance) + (Vector3.UnitY * distance * 0.45f);
            var score = (0.15f * Vector3.Dot(way, a.Out)) + (0.25f * Vector3.Dot(way, Vector3.Normalize((_eye - _aim) with { Y = 0f } + new Vector3(1e-4f, 0f, 0f))));
            foreach (var f in new[] { game.Player, game.Cpu })
            {
                foreach (var part in f.Voxels!.Parts)
                {
                    var p = game.World.GetState(part.Body.BodyId).Position;
                    var u = Math.Clamp(Vector3.Dot(p - a.Middle, from - a.Middle) / (from - a.Middle).LengthSquared(), 0.15f, 1f);
                    score -= MathF.Max(0f, 0.22f - Vector3.Distance(p, Vector3.Lerp(a.Middle, from, u))) * 8f;
                }
            }

            if (score > best)
            {
                (best, out_) = (score, way);
            }
        }

        var eye = a.Middle + (out_ * distance) + (Vector3.UnitY * distance * 0.45f);
        if (Vector3.Distance(_aim, a.Middle) > 0.8f)
        {
            (_aim, _eye) = (a.Middle, eye);
        }

        _aim = Vector3.Lerp(_aim, a.Middle, 1f - MathF.Exp(-dt / 0.12f));
        _eye = Vector3.Lerp(_eye, eye, 1f - MathF.Exp(-dt / 0.35f));
        return DisplaySpace.Standard.Camera(_eye, _aim, Vector3.UnitY, 42f * MathF.PI / 180f, aspect, 0.02f, 160f);
    }
}
