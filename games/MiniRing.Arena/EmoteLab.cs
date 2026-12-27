using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Aigis.Foundation;
using Aigis.Physics.Voxels;
using Aigis.Render;
using MiniRing.Break;

namespace MiniRing.Arena;

/// <summary>
/// 始め・休み・終わりの動作（エモート）で、腕が自分の体に入っていないかを測る（emotelab）。上腕（肩寄りの 4 割を除く）・前腕（拳を含む）の埋まったセルの中心が、
/// 胴・頭・脚・反対の腕の埋まったセルの中に何割あるかと、いちばん深いセルの深さを、動作ごとに並べる。構えて立つだけの体の同じ値も出す。
/// 物理は体の部位どうしを当てない（動作の経路が体を避ける責任を持つ）ので、経路・肘の向きを変えたらこれで確かめる。
/// <para>--cards は番組の札の入場をそのまま。--actions は指定の動作（all は始めの場面の全部）を 1 つずつ、左右の手で。--shots を付けると途中の 6 コマを撮る。</para>
/// </summary>
internal static class EmoteLab
{
    public static readonly string[] OptionNames = ["cards", "actions", "fighters", "org", "scene", "out", "shots", "parallel", "hands", "from"];

    private const float Dt = 1f / 60f;

    private sealed class Worst
    {
        public float Share;
        public float Depth;
        public string Where = "-";
        public float At;
        public int Steps;
        public int Deep;
    }

    internal sealed record Row(string Who, string Action, float Share, float Depth, string Where, float At, float DeepTime);

    public static int Run(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        var jobs = new List<Func<List<Row>>>();
        var shots = o.Get("shots");
        _from = float.Parse(o.Get("from") ?? "0", CultureInfo.InvariantCulture);
        if (o.Get("cards") is { } cards)
        {
            foreach (var path in cards.Split(','))
            {
                var card = JsonSerializer.Deserialize<FeatureCommand.Card>(File.ReadAllText(path), FeatureCommand.Json)!;
                jobs.Add(() => Card(card, Path.GetFileName(Path.GetDirectoryName(path)!), shots));
            }
        }

        if (o.Get("actions") is { } actions)
        {
            var scene = Enum.Parse<BreakScene>(o.Get("scene") ?? "Start", ignoreCase: true);
            var names = actions == "all" ? BreakBook.For(scene, 0.1f).Select(a => a.Name).ToArray() : actions.Split(',');
            foreach (var pair in (o.Get("fighters") ?? "jin:konrad").Split(','))
            {
                foreach (var name in names)
                {
                    foreach (var hand in (o.Get("hands") ?? "R,L").Split(','))
                    {
                        jobs.Add(() => One(pair.Split(':'), o.Get("org") ?? "vfc", scene, $"{name}:{hand}", shots));
                    }
                }
            }
        }

        var results = new List<Row>[jobs.Count];
        var parallel = shots is null ? int.Parse(o.Get("parallel") ?? "4", CultureInfo.InvariantCulture) : 1;
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = parallel }, i => results[i] = jobs[i]());
        var report = new StringBuilder("選手\t動作\t入った割合%\t深さcm\tどこ\t時刻\t入っていた秒\n");
        foreach (var row in results.SelectMany(r => r).OrderByDescending(r => r.Share))
        {
            report.AppendLine(CultureInfo.InvariantCulture, $"{row.Who}\t{row.Action}\t{100f * row.Share:F1}\t{100f * row.Depth:F1}\t{row.Where}\t{row.At:F2}\t{row.DeepTime:F2}");
        }

        if (o.Get("out") is { } output)
        {
            File.WriteAllText(output, report.ToString());
        }
        else
        {
            Console.Write(report);
        }

        return 0;
    }

    private static List<Row> Card(FeatureCommand.Card card, string label, string? shots)
    {
        using var game = FeatureCommand.Create(card);
        return Measure(game, label, shots, seconds: card.Intro);
    }

    private static List<Row> One(string[] pair, string org, BreakScene scene, string only, string? shots)
    {
        var name = only.Split(':')[0];
        var length = name == "none" ? 2f : BreakBook.All(0.1f).First(a => a.Name == name).Seconds + 1f;
        IBreakSource Source(int seed, Fighter fighter, BreakScene s) =>
            new BreakRoutine(seed, null, name == "none" ? [] : [only], s, busy: (fighter.Grips(Hand.Left), fighter.Grips(Hand.Right)));
        var card = new FeatureCommand.Card(pair, Org: org, Rounds: 1, Intro: length, Routines: true);
        using var game = FeatureCommand.Create(card, c => c with { EmoteSource = Source });
        return Measure(game, $"{pair[0]}:{pair[1]}", shots, length);
    }

    private static List<Row> Measure(BoxingGame game, string label, string? shots, float seconds)
    {
        var worst = new Dictionary<(int Seat, string Action), Worst>();
        var fighters = new[] { game.Player, game.Cpu };
        using var renderer = shots is null ? null : new HeadlessRenderer(Width, Height);
        var whole = fighters.Select(Whole).ToArray();
        for (var i = 0; i * Dt < seconds && game.InIntro; i++)
        {
            game.Step(default, Dt);
            for (var seat = 0; seat < 2; seat++)
            {
                var fighter = fighters[seat];
                var action = game.BreakSourceOf(fighter)?.CurrentName ?? "(構え)";
                if (i % 3 == 0 && i * Dt >= _from)
                {
                    var key = (seat, action);
                    if (!worst.TryGetValue(key, out var w))
                    {
                        worst[key] = w = new Worst();
                    }

                    var (share, depth, where) = Arms(fighter);
                    w.Steps++;
                    w.Deep += share > 0.08f ? 1 : 0;
                    if (share > w.Share)
                    {
                        (w.Share, w.Where, w.At) = (share, where, i * Dt);
                    }

                    w.Depth = MathF.Max(w.Depth, depth);
                }

                if (renderer is not null && i % 40 == 20)
                {
                    Shoot(game, fighter, renderer, Path.Combine(shots!, $"{label.Replace(':', '-')}_{seat}_{i:D4}_{action.Trim('(', ')')}.png"));
                }
            }
        }

        for (var seat = 0; seat < 2; seat++)
        {
            if (whole[seat] - Flesh(fighters[seat]) is > 0 and var lost)
            {
                Console.WriteLine($"{label}/{(seat == 0 ? "赤" : "青")} 試合の前に体のセルを {lost} 失った（自分の武器）");
            }
        }

        return [.. worst.Select(p => new Row($"{label}/{(p.Key.Seat == 0 ? "赤" : "青")}", p.Key.Action, p.Value.Share, p.Value.Depth, p.Value.Where, p.Value.At, p.Value.Deep * 3 * Dt))];
    }

    /// <summary>いま、腕のどの部分がいちばん多く体に入っているか（その部分のセルのうちの割合・深さ [m]・「前腕右→胴」の形の名前）。</summary>
    internal static (float Share, float Depth, string Where) Arms(Fighter fighter)
    {
        var parts = fighter.Voxels!.Parts;
        var best = (Share: 0f, Depth: 0f, Where: "-");
        foreach (var hand in new[] { Hand.Left, Hand.Right })
        {
            var other = hand == Hand.Left ? Hand.Right : Hand.Left;
            var shoulder = fighter.ShoulderPosition(hand);
            var elbow = fighter.ElbowPosition(hand);
            var length = Vector3.Distance(shoulder, elbow);
            foreach (var part in parts)
            {
                var upper = part.Kind == BodyPartKind.UpperArm;
                if (part.FragmentOf is not null || (!upper && part.Kind != BodyPartKind.Forearm) || SideOf(fighter, part) != hand)
                {
                    continue;
                }

                var cells = Cells(part.Body).Where(p => !upper || Vector3.Distance(p, shoulder) > 0.4f * length).ToList();
                foreach (var target in parts)
                {
                    var arm = target.Kind is BodyPartKind.UpperArm or BodyPartKind.Forearm;
                    if (target.FragmentOf is not null || (arm && SideOf(fighter, target) != other))
                    {
                        continue;
                    }

                    var (inside, depth) = Inside(cells, target.Body);
                    var share = inside / (float)Math.Max(1, cells.Count);
                    best.Depth = MathF.Max(best.Depth, depth);
                    if (share > best.Share)
                    {
                        best = (share, best.Depth, $"{part.Kind}{hand}→{target.Kind}");
                    }
                }
            }
        }

        return best;
    }

    /// <summary>無傷の体のセルの数。</summary>
    internal static int Whole(Fighter fighter)
    {
        var count = 0;
        foreach (var part in fighter.Voxels!.Parts.Where(p => p.FragmentOf is null))
        {
            foreach (var material in fighter.Voxels.OriginalMaterials(part).Span)
            {
                count += material != 0 ? 1 : 0;
            }
        }

        return count;
    }

    /// <summary>いま残っている体のセルの数。</summary>
    internal static int Flesh(Fighter fighter) => fighter.Voxels!.Parts.Where(p => p.FragmentOf is null).Sum(p => Cells(p.Body).Count());

    private static Hand SideOf(Fighter fighter, Voxels.VoxelPart part)
    {
        var center = Cells(part.Body).Aggregate(Vector3.Zero, (a, b) => a + b);
        var count = Cells(part.Body).Count();
        center /= Math.Max(1, count);
        float To(Hand h) => part.Kind == BodyPartKind.UpperArm
            ? Vector3.Distance(center, (fighter.ShoulderPosition(h) + fighter.ElbowPosition(h)) * 0.5f)
            : Vector3.Distance(center, (fighter.ElbowPosition(h) + fighter.WristPosition(h)) * 0.5f);
        return To(Hand.Left) < To(Hand.Right) ? Hand.Left : Hand.Right;
    }

    private static IEnumerable<Vector3> Cells(VoxelBody body)
    {
        var grid = body.Grid;
        var toWorld = body.GridToWorld();
        var (nx, ny, nz) = grid.Dimensions;
        for (var z = 0; z < nz; z++)
        {
            for (var y = 0; y < ny; y++)
            {
                for (var x = 0; x < nx; x++)
                {
                    if (grid.At(x, y, z) != 0)
                    {
                        yield return Vector3.Transform(grid.CellCenter(x, y, z), toWorld);
                    }
                }
            }
        }
    }

    private static (int Inside, float Depth) Inside(List<Vector3> cells, VoxelBody target)
    {
        var grid = target.Grid;
        var (nx, ny, nz) = grid.Dimensions;
        var cell = Vector3.Distance(Vector3.Transform(grid.CellCenter(0, 0, 0), target.GridToWorld()), Vector3.Transform(grid.CellCenter(1, 0, 0), target.GridToWorld()));
        var inside = 0;
        var deepest = 0;
        foreach (var p in cells)
        {
            var i = grid.CellAt(target.WorldToGrid(p));
            if (i < 0 || grid.MaterialAt(i) == 0)
            {
                continue;
            }

            inside++;
            var (x, y, z) = (i % nx, i / nx % ny, i / (nx * ny));
            int Way(int dx, int dy, int dz)
            {
                var n = 1;
                for (; x + (n * dx) >= 0 && x + (n * dx) < nx && y + (n * dy) >= 0 && y + (n * dy) < ny && z + (n * dz) >= 0 && z + (n * dz) < nz && grid.At(x + (n * dx), y + (n * dy), z + (n * dz)) != 0; n++)
                {
                }

                return n;
            }

            deepest = Math.Max(deepest, new[] { Way(1, 0, 0), Way(-1, 0, 0), Way(0, 1, 0), Way(0, -1, 0), Way(0, 0, 1), Way(0, 0, -1) }.Min());
        }

        return (inside, deepest * cell);
    }

    /// <summary>この時刻から測る [s]（生まれた直後の、体が目標へ落ち着く間を除く）。</summary>
    private static float _from;

    private const int Width = 480;
    private const int Height = 480;

    private static void Shoot(BoxingGame game, Fighter subject, HeadlessRenderer renderer, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var frame = subject.Frame;
        var chest = subject.ChestPosition;
        var target = chest + new Vector3(0f, 0.05f, 0f);
        var eye = chest + (frame.Forward * 2.6f) + (frame.Right * 1.3f) + new Vector3(0f, 0.35f, 0f);
        var (viewProjection, displayEye) = game.Display.Camera(eye, target, Vector3.UnitY, 50f * MathF.PI / 180f, 1f, 0.02f, 30f);
        var instances = new List<PrimitiveInstance>();
        var lines = new List<DebugLine>();
        BoxingRenderer.Fill(game, false, instances, lines);
        var rgba = renderer.RenderPrimitiveScene(ArenaLook.Background, viewProjection, instances, lines, [], particles: game.BuildParticles(), lighting: game.BuildLighting(),
            shadow: game.BuildShadow(), cameraPosition: displayEye, postProcess: game.BuildPostProcess(), voxels: game.BuildVoxelVolumes());
        PngWriter.WriteRgba(path, Width, Height, rgba);
    }
}
