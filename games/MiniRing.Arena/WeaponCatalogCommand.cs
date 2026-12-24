using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Aigis.Foundation;
using MiniRing.Characters;
using MiniRing.Weapons;

namespace MiniRing.Arena;

/// <summary>武器カタログの 1 本の試し（<see cref="WeaponCatalogCommand"/>）: 同じ体・同じ教科書の人が握って、同じ相手と戦った結果。</summary>
internal sealed record CatalogTrial(string Id, int Bouts, float Dealt, float Taken, int Wins, int Losses, float LeftShare, float WorstFrameMs, float MeanFrameMs);

/// <summary>
/// <c>weapons</c>: 武器カタログ（<see cref="WeaponLibrary"/>）の一覧（長さ・重さ・振り方）、絵（<c>--cards</c>）、試し（<c>--bouts</c>: 基準の体の人が 1 本ずつ握って
/// 素手の基準の相手と短い試合をし、当たるか・折れないか・重くないかを見る）。測るだけで、武器の強さは変えない。
/// </summary>
internal static class WeaponCatalogCommand
{
    /// <summary>試しの体と相手（名簿の、基準に近い体。教育は外して教科書だけにする）。</summary>
    private const string HolderId = "jin", OpponentId = "yoandry";

    public static int Run(string[] argv)
    {
        var o = Options.Parse(argv, "only", "cards", "bouts", "seconds", "workers", "shard", "of", "out", "moves", "move", "video", "slow", "lag", "lead", "tempo", "reach", "tune", "org", "trace", "dir");
        var ids = o.Get("only") is { } only ? only.Split(',') : [.. WeaponLibrary.Ids];
        if (o.Get("tune") is not null)
        {
            return FormTuneSweep.Run(Organizations.Get(o.Get("org") ?? throw new ArgumentException("--tune には --org（有効打突の団体）が要ります。")), o);
        }

        if (o.Get("moves") is not null)
        {
            return WeaponMoveDrill.Run(ids, o);
        }

        if (o.Get("shard") is not null)
        {
            var (shard, of) = (o.Int("shard", 0, min: 0), o.Int("of", 1, min: 1));
            var part = ids.Where((_, i) => i % of == shard).Select(id => Try(id, o.Int("bouts", 1, min: 1), o.Int("seconds", 20, min: 1)));
            File.WriteAllLines(o.Get("out") ?? throw new ArgumentException("--shard には --out が要ります。"), part.Select(t => JsonSerializer.Serialize(t)));
            return 0;
        }

        // 壊れたファイルは 1 本ずつ理由を出す（最初の 1 本で止めない）。
        var broken = ids.Select(id => (Id: id, Why: WhyBroken(id))).Where(b => b.Why is not null).ToList();
        if (broken.Count > 0)
        {
            foreach (var b in broken)
            {
                Console.Error.WriteLine(b.Why);
            }

            return 1;
        }

        if (o.Get("cards") is { } cards)
        {
            Cards(ids, cards);
        }

        var trials = o.Get("bouts") is null ? [] : Trials(ids, o);
        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"武器カタログ {ids.Length} 本（{PhysicsVersions.Label}）");
        sb.AppendLine().AppendLine("| id | 名前 | 全長 [m] | 質量 [kg] | 振り方 | 刃 |" + (trials.Count > 0 ? " 与えた | 受けた | 勝-負 | 残った割合 | 1 フレーム 平均 / 最大 [ms] |" : ""));
        sb.AppendLine("|---|---|---:|---:|---|---|" + (trials.Count > 0 ? "---:|---:|---|---:|---:|" : ""));
        foreach (var id in ids)
        {
            var w = WeaponLibrary.Get(id);
            sb.Append(CultureInfo.InvariantCulture, $"| {id} | {w.Name} | {w.Length:0.00} | {w.Mass:0.00} | {FighterCharacter.WeaponLabel(w.Handling)} | {(w.Edge is null ? "—" : "研ぎ")} |");
            sb.AppendLine(trials.TryGetValue(id, out var t)
                ? string.Create(CultureInfo.InvariantCulture, $" {t.Dealt:0} | {t.Taken:0} | {t.Wins}-{t.Losses} | {t.LeftShare:0.00} | {t.MeanFrameMs:0.0} / {t.WorstFrameMs:0} |") : "");
        }

        Console.Write(sb);
        if (o.Get("out") is { } path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, sb.ToString());
        }

        return 0;
    }

    private static string? WhyBroken(string id)
    {
        try
        {
            _ = WeaponLibrary.Get(id);
            return null;
        }
        catch (InvalidDataException ex)
        {
            return ex.Message;
        }
    }

    /// <summary>試しを子のプロセスに分けて並べる（同じプロセスで試合を並列に回さない: <see cref="TvScout"/> の注記）。</summary>
    private static Dictionary<string, CatalogTrial> Trials(string[] ids, Options o)
    {
        var workers = Math.Min(o.Int("workers", 1, min: 1), ids.Length);
        var dir = Directory.CreateTempSubdirectory("weapons-").FullName;
        try
        {
            var procs = Enumerable.Range(0, workers).Select(i =>
            {
                var output = Path.Combine(dir, $"{i}.jsonl");
                string[] args = ["weapons", "--only", string.Join(',', ids), "--bouts", o.Int("bouts", 1, min: 1).ToString(CultureInfo.InvariantCulture),
                    "--seconds", o.Int("seconds", 20, min: 1).ToString(CultureInfo.InvariantCulture), "--shard", i.ToString(CultureInfo.InvariantCulture), "--of", workers.ToString(CultureInfo.InvariantCulture), "--out", output];
                return (Process: Process.Start(Circuit.CircuitLeague.ChildProcess(args)) ?? throw new InvalidOperationException("子のプロセスを起こせません。"), Output: output);
            }).ToList();
            foreach (var (p, _) in procs)
            {
                p.WaitForExit();
            }

            return procs.Any(p => p.Process.ExitCode != 0) ? throw new InvalidOperationException("武器の試しの子のプロセスが失敗しました。")
                : procs.SelectMany(p => File.ReadAllLines(p.Output)).Select(l => JsonSerializer.Deserialize<CatalogTrial>(l)!).ToDictionary(t => t.Id);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    /// <summary>1 本の試し: 基準の体が握り、素手の相手と <paramref name="seconds"/> 秒 × <paramref name="bouts"/> 試合（VFC の決まり）。</summary>
    internal static CatalogTrial Try(string id, int bouts, int seconds)
    {
        var kind = WeaponLibrary.Get(id).Kind;
        var holder = CharacterRoster.Get(HolderId) with { Weapon = kind, Education = CharacterEducation.Empty };
        var opponent = CharacterRoster.Get(OpponentId) with { Education = CharacterEducation.Empty };
        var org = Organizations.Get("vfc");
        var (red, blue) = (RosterLeague.ContenderOf(holder, opponent.Id, null), RosterLeague.ContenderOf(opponent, holder.Id, null));
        var (left, worst, total, frames) = (1f, 0.0, 0.0, 0);
        var watch = new Stopwatch();
        var results = new List<(float Dealt, float Taken, int Winner)>();
        for (var seed = 1; seed <= bouts; seed++)
        {
            var corners = TvShowRules.Stage(VideoMaker.WithCharacters(VideoMaker.Corners(red, blue,
                seed, holder.Wear, opponent.Wear, holder.Weapon, opponent.Weapon,
                s => blue.Create(s), s => red.Create(s), referee: false), holder, opponent), org);
            using var game = new BoxingGame(seed: seed, corners: corners, rules: TvShowRules.Rules(1, 10f, org));
            var whole = game.WeaponOf(game.Player)!.Body.Grid.FilledCount;
            for (var step = 0; step < seconds * 60 && !game.MatchOver; step++)
            {
                watch.Restart();
                game.Step(default, 1f / 60f);
                var ms = watch.Elapsed.TotalMilliseconds;
                (worst, total, frames) = (Math.Max(worst, step < 5 ? 0.0 : ms), total + ms, frames + 1);
            }

            left = MathF.Min(left, game.WeaponOf(game.Player) is { } held ? held.Body.Grid.FilledCount / (float)whole : 0f);
            results.Add((game.Cpu.Condition.TotalDamage, game.Player.Condition.TotalDamage, game.PlayerWins.CompareTo(game.CpuWins)));
        }

        return new CatalogTrial(id, bouts, results.Average(r => r.Dealt), results.Average(r => r.Taken), results.Count(r => r.Winner > 0), results.Count(r => r.Winner < 0),
            left, (float)worst, (float)(total / Math.Max(1, frames)));
    }

    /// <summary>1 本ずつの絵（<c>&lt;id&gt;.png</c>、2 mm = 1 画素、横から見た形）と表（<c>weapons.json</c>）。並べるのは tools/weapon-catalog/sheet.py。</summary>
    private static void Cards(string[] ids, string dir)
    {
        const float Pixel = 0.002f;
        Directory.CreateDirectory(dir);
        foreach (var id in ids)
        {
            var w = WeaponLibrary.Get(id);
            var grid = w.Build();
            var (nx, ny, nz) = grid.Dimensions;
            var (width, height) = ((int)MathF.Ceiling(nx * grid.CellSize.X / Pixel), (int)MathF.Ceiling(ny * grid.CellSize.Y / Pixel));
            var pixels = new byte[width * height * 4];
            for (var py = 0; py < height; py++)
            {
                for (var px = 0; px < width; px++)
                {
                    var (x, y) = (Math.Min(nx - 1, (int)(px * Pixel / grid.CellSize.X)), Math.Min(ny - 1, (int)((height - 1 - py) * Pixel / grid.CellSize.Y)));
                    for (var z = nz - 1; z >= 0; z--)
                    {
                        if (grid.At(x, y, z) is not 0 and var m)
                        {
                            // 手前ほど明るく（厚みが分かるように）。
                            var shade = 0.6f + (0.4f * (nz <= 1 ? 1f : z / (nz - 1f)));
                            var c = grid.Palette[m].SurfaceColor * shade;
                            var at = ((py * width) + px) * 4;
                            (pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]) = (Byte(c.X), Byte(c.Y), Byte(c.Z), 255);
                            break;
                        }
                    }
                }
            }

            PngWriter.WriteRgba(Path.Combine(dir, $"{id}.png"), width, height, pixels);
        }

        File.WriteAllText(Path.Combine(dir, "weapons.json"), JsonSerializer.Serialize(ids.Select(id => (Id: id, W: WeaponLibrary.Get(id)))
            .Select(p => new { id = p.Id, name = p.W.Name, length = p.W.Length, mass = p.W.Mass, handling = FighterCharacter.WeaponLabel(p.W.Handling) })));

        static byte Byte(float v) => (byte)(Math.Clamp(v, 0f, 1f) * 255f);
    }
}
