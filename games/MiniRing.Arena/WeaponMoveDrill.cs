using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Weapons;

namespace MiniRing.Arena;

/// <summary>1 つの技の測り: 出した回数（その技が選ばれなければ 0 = 間合いが短くて教科書から除かれた）・当たった回数・最初の当たりの部位・始めた距離・技の最中にいちばん寄った距離・武器の先が胸にいちばん近づいた隙間・技の長さ（実際 / 型）・途中で捨てた回数・当たりの速さと運んだ運動量・壊したセル・自分を削ったセル・武器を失った回数。</summary>
internal sealed record MoveTrial(string Weapon, string Move, float Range, int Started, int Hits, string Zones, float Speed, float Momentum, float Cells, float Self, int Lost, float From = 0f, float Nearest = 0f, float Gap = 0f, float Seconds = 0f, float Plan = 0f, int Abandoned = 0);

/// <summary>
/// <c>weapons --moves</c>: 武器の種類ごとの技（<see cref="WeaponMovesets"/>）を 1 つずつ、試合と同じ剣士（その技だけを選ぶ重み）に、腕を下ろして立つ基準の相手へ出させ、
/// 届くか・どこに当たるか・自分を削らないかを測る。読むだけで、技も武器も変えない。
/// </summary>
internal static class WeaponMoveDrill
{
    private const float Dt = 1f / 240f, Limit = 10f, After = 0.3f;
    private const string BodyId = "jin", TargetId = "yoandry";

    /// <summary><paramref name="ids"/> の武器 × その種類の技を、子のプロセス <c>--workers</c> 本に分けて測る（<c>--shard</c> は子の側）。</summary>
    public static int Run(IReadOnlyList<string> ids, Options o)
    {
        var jobs = Jobs(ids, o.Get("move"));

        var seeds = o.Int("bouts", 2, min: 1);
        if (o.Get("video") is { } video)
        {
            var shots = jobs.Select(j => new SwingVideo.Shot(WeaponLibrary.Get(j.Weapon).Name, WeaponMovesets.Names.TryGetValue(j.Move, out var n) ? n.Ja : j.Move, j.Move, after =>
            {
                var r = One(j.Weapon, j.Move, 1, after);
                return $"{j.Weapon} {r.Zones} self {r.Self:0}";
            })).ToList();
            new SwingVideo(960, 540, 30, o.Float("slow", 2f, min: 1f)).Make(shots, video, Console.Out);
            return 0;
        }

        if (o.Get("shard") is not null)
        {
            var (shard, of) = (o.Int("shard", 0, min: 0), o.Int("of", 1, min: 1));
            File.WriteAllLines(o.Get("out") ?? throw new ArgumentException("--shard には --out が要ります。"),
                jobs.Where((_, i) => i % of == shard).Select(j => JsonSerializer.Serialize(Measure(j.Weapon, j.Move, seeds))));
            return 0;
        }

        var trials = Workers(ids, o, Math.Min(o.Int("workers", 1, min: 1), jobs.Count)).OrderBy(t => t.Weapon, StringComparer.Ordinal).ThenBy(t => t.Move, StringComparer.Ordinal).ToList();
        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"武器の種類ごとの技（{PhysicsVersions.Label}、種 1〜{seeds}、立つ相手へ 1 回ずつ）").AppendLine();
        sb.AppendLine("| 武器 | 技 | 名前 | 間合い [m] | 出した | 当たった | 部位 | 速さ [m/s] | 運動量 [N·s] | 壊したセル | 自分を削った | 武器を失った | 始めた距離 [m] | いちばん寄った [m] | 先と胸の隙間 [m] | 技の長さ [s] | 型の長さ [s] | 捨てた |");
        sb.AppendLine("|---|---|---|---:|---:|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
        foreach (var t in trials)
        {
            sb.AppendLine(CultureInfo.InvariantCulture,
                $"| {t.Weapon} | {t.Move} | {(WeaponMovesets.Names.TryGetValue(t.Move, out var n) ? n.Ja : "（組み込みの型）")} | {t.Range:0.00} | {t.Started} | {t.Hits} | {t.Zones} | {t.Speed:0.0} | {t.Momentum:0} | {t.Cells:0} | {t.Self:0} | {t.Lost} | {t.From:0.00} | {t.Nearest:0.00} | {t.Gap:0.00} | {t.Seconds:0.00} | {t.Plan:0.00} | {t.Abandoned} |");
        }

        Console.Write(sb);
        if (o.Get("out") is { } path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, sb.ToString());
        }

        return 0;
    }

    /// <summary>武器 × その種類の技（<paramref name="only"/> は技の名前をカンマで並べたもの。null なら全部）。</summary>
    internal static List<(string Weapon, string Move)> Jobs(IReadOnlyList<string> ids, string? only) =>
        [.. ids.SelectMany(id => MovesOf(id).Select(move => (Weapon: id, Move: move))).Where(j => only is null || only.Split(',').Contains(j.Move))];

    private static IReadOnlyList<string> MovesOf(string id) => WeaponMovesets.FamilyOf(WeaponLibrary.Get(id).Kind) is { } f ? [.. f.Moves.Keys, .. f.Base.Keys] : [];

    private static List<MoveTrial> Workers(IReadOnlyList<string> ids, Options o, int workers)
    {
        var dir = Directory.CreateTempSubdirectory("moves-").FullName;
        try
        {
            var procs = Enumerable.Range(0, workers).Select(i =>
            {
                var output = Path.Combine(dir, $"{i}.jsonl");
                List<string> args = ["weapons", "--moves", "yes", "--only", string.Join(',', ids), "--bouts", o.Int("bouts", 2, min: 1).ToString(CultureInfo.InvariantCulture),
                    "--shard", i.ToString(CultureInfo.InvariantCulture), "--of", workers.ToString(CultureInfo.InvariantCulture), "--out", output];
                if (o.Get("move") is { } move)
                {
                    args.AddRange(["--move", move]);
                }

                return (Process: Process.Start(Circuit.CircuitLeague.ChildProcess([.. args])) ?? throw new InvalidOperationException("子のプロセスを起こせません。"), Output: output);
            }).ToList();
            foreach (var (p, _) in procs)
            {
                p.WaitForExit();
            }

            return procs.Any(p => p.Process.ExitCode != 0) ? throw new InvalidOperationException("技の測りの子のプロセスが失敗しました。")
                : [.. procs.SelectMany(p => File.ReadAllLines(p.Output)).Select(l => JsonSerializer.Deserialize<MoveTrial>(l)!)];
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    private static MoveTrial Measure(string weapon, string move, int seeds)
    {
        var all = Enumerable.Range(1, seeds).Select(seed => One(weapon, move, seed)).ToList();
        var hit = all.Where(t => t.Hits > 0).ToList();
        return new MoveTrial(weapon, move, all[0].Range, all.Sum(t => t.Started), hit.Count, string.Join(' ', all.Select(t => t.Zones)), hit.Count > 0 ? hit.Average(t => t.Speed) : 0f,
            hit.Count > 0 ? hit.Average(t => t.Momentum) : 0f, all.Average(t => t.Cells), all.Average(t => t.Self), all.Sum(t => t.Lost), all.Average(t => t.From), all.Average(t => t.Nearest), all.Average(t => t.Gap), all.Average(t => t.Seconds), all[0].Plan, all.Sum(t => t.Abandoned));
    }

    internal static MoveTrial One(string weapon, string move, int seed, Action<BoxingGame, float, bool>? afterStep = null, FighterTuning? tuning = null)
    {
        var kind = WeaponLibrary.Get(weapon).Kind;
        var body = CharacterRoster.Get(BodyId).Build;
        var target = CharacterRoster.Get(TargetId).Build;
        var textbook = WeaponCatalog.Textbook(kind);
        var style = textbook with
        {
            Defense = SwordDefense.None,
            // 動かない相手には、振りかぶりながら詰める歩き（SwordLunge.Approach）が止まる幅の手前で止まり、踏み込みを放たずに技を捨てる。詰めてから踏み込ませる。
            Lunge = textbook.Lunge is { } lunge ? lunge with { Approach = 0f } : null,
            TechniqueWeights = textbook.TechniqueWeights!.ToDictionary(p => p.Key, p => p.Key == move ? 1f : 0f),
        };
        var twoHanded = Weapon.CanTwoHand(kind) && Weapon.HandlingOf(kind) != WeaponKind.WoodenClub;
        SwordsmanBot? sword = null;
        using var game = new BoxingGame(tuning, seed: seed, corners: new BoxingCorners("stand", _ => new PassiveControl(),
            s => FormSwordsman.Bot(kind, s, BodyReach, FighterTuning.Default, style) is var bot && (sword = (SwordsmanBot)bot.Armed) is not null ? bot : throw new InvalidOperationException(),
            PlayerWeapon: kind, PlayerTwoHanded: twoHanded, PlayerWear: twoHanded ? HandWear.Glove : HandWear.Shield) { PlayerBody = body, CpuBody = target }.StartingAtCorners());
        var (finished, self, cells) = (float.MaxValue, 0, 0);
        var (nearest, gap) = (float.MaxValue, float.MaxValue);
        var (ran, plan) = (0f, 0f);
        var hits = new List<WeaponHitEvent>();
        for (var t = 0f; t < Limit && t < finished + After; t += Dt)
        {
            game.Step(default, Dt);
            afterStep?.Invoke(game, t, sword!.Current is not null);
            if (sword!.Current is not null)
            {
                hits.AddRange(game.WeaponHits.Where(h => h.Attacker == game.Player)); // 技の最中の当たりだけ（構えて寄る間に触れた分は技の測りでない）
                if (sword.Used.Count == 1 && game.WeaponOf(game.Player) is { } held)
                {
                    var flat = game.Cpu.ChestPosition - game.Player.ChestPosition;
                    ran += Dt;
                    plan = sword.Current.Motion.Duration;
                    nearest = MathF.Min(nearest, new System.Numerics.Vector2(flat.X, flat.Z).Length());
                    var pose = game.World.GetState(held.Body.BodyId);
                    var tip = pose.Position + System.Numerics.Vector3.Transform(Weapon.TipOf(held.Kind), pose.Orientation);
                    var to = tip - game.Cpu.ChestPosition;
                    gap = MathF.Min(gap, new System.Numerics.Vector2(to.X, to.Z).Length());
                }

                self += game.SelfTouches.Where(s => s.Fighter == game.Player).Sum(s => s.Removed);
            }

            if (finished == float.MaxValue && sword.Used.Count > 0 && sword.Current is null)
            {
                finished = t;
            }

            if (sword.Used.Count > 1)
            {
                break;
            }
        }

        cells = hits.Sum(h => h.Cells);
        return new MoveTrial(weapon, move, sword!.UsedRange.FirstOrDefault(), sword.Used.FirstOrDefault() == move ? 1 : 0, hits.Count, hits.Count > 0 ? string.Join('+', hits.Select(h => h.Part)) : "—",
            hits.Count > 0 ? hits.Max(h => h.Speed) : 0f, hits.Sum(h => h.Momentum), cells, self, game.WeaponOf(game.Player) is null ? 1 : 0, sword.UsedAt.FirstOrDefault(), nearest, gap, ran, plan, sword.Abandoned);
    }

    /// <summary>技の間合いの表を作る腕の長さ [m]（基準の体）。</summary>
    private const float BodyReach = 0.581f;
}
