using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Arena;

/// <summary>1 つの型 × 差分を、体格の違う相手たちへ 1 回ずつ出した結果: 相手ごとに、審判が取った的の名前（時間の順、取らなければ空）。</summary>
internal sealed record TunedTrial(string Form, float Reach, float Lift, float Tilt, float Yaw, IReadOnlyList<string> Calls);

/// <summary>剣士の中段の構えだけを出し続ける相手: 技に入ったら最後の構えの指令を保ち、その場から動かない（技の重みを全部 0 にしても、剣士は 1 つを選んで打ち返す）。</summary>
internal sealed class GuardOnly(DisarmedFallback bot) : IFighterControl
{
    private FighterCommand? _guard;

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        var command = bot.Read(sense, dt);
        _guard = ((SwordsmanBot)bot.Armed).Current is null || _guard is null ? command : _guard;
        return _guard.Value with { MoveWorld = System.Numerics.Vector3.Zero, Step = System.Numerics.Vector3.Zero, FaceDirection = command.FaceDirection };
    }
}

/// <summary>
/// <c>weapons --tune</c>: 有効打突の団体（<see cref="PointRules"/>）の渡す武器で、型ごとの差分（<see cref="FormTune"/> の間合い・高さ・横向き）を総当たりし、
/// 同じ武器を中段に構えて動かない相手から一本を取れる値を探す。長さの違う武器（竹刀は刀より 4 割長い）に、同じ型の教科書の値を合わせるための測り。
/// 値の採用は、使っていない試合で比べてから（<c>Weapons/movesets.json</c> の <c>style.Forms</c>）。読むだけで、型も武器も変えない。
/// </summary>
internal static class FormTuneSweep
{
    private const float Dt = 1f / 240f, Limit = 8f, After = 0.15f, BodyReach = 0.581f;
    private const string BodyId = "jin";
    private static readonly string[] Targets = ["jin", "yoandry", "konrad"];
    private static readonly float[] Reaches = [-0.1f, 0.1f, 0.25f, 0.4f], Lifts = [0f, 0.2f, 0.4f], Tilts = [0f, 0.25f, 0.5f], Yaws = [-0.25f, 0f, 0.25f];

    public static int Run(Organization org, Options o)
    {
        var points = org.Match.Points ?? throw new ArgumentException($"--org {org.Id} は有効打突の団体ではありません。");
        var kind = org.Entry.Issue ?? throw new ArgumentException($"--org {org.Id} は武器を渡しません。");
        var forms = o.List("move", [.. org.Entry.Forms ?? FormSwordsman.FormNames(kind)]);
        var jobs = (from f in forms from r in Reaches from l in Lifts from u in Tilts from t in Yaws select (Form: f, Reach: r, Lift: l, Tilt: u, Yaw: t)).ToList();
        if (o.Get("shard") is not null)
        {
            var (shard, of) = (o.Int("shard", 0, min: 0), o.Int("of", 1, min: 1));
            File.WriteAllLines(o.Get("out") ?? throw new ArgumentException("--shard には --out が要ります。"), jobs.Where((_, i) => i % of == shard)
                .Select(j => JsonSerializer.Serialize(new TunedTrial(j.Form, j.Reach, j.Lift, j.Tilt, j.Yaw, [.. Targets.Select(t => Calls(kind, points, j.Form, new FormTune(Reach: j.Reach, Lift: j.Lift, Tilt: j.Tilt, Yaw: j.Yaw, Follow: 1f), t))]))));
            return 0;
        }

        var report = Report(Workers(org, forms, Math.Min(o.Int("workers", 1, min: 1), jobs.Count)), points);
        if (o.Get("out") is { } path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, report);
        }

        Console.Write(report);
        return 0;
    }

    /// <summary>型の名前が狙う的（<c>flow-kote-men</c> なら小手と面）。名前は的の名前（KOTE・MEN…）と同じ言葉。</summary>
    private static bool Wants(string form, string call) => form.Split('-').Contains(call, StringComparer.OrdinalIgnoreCase);

    private static float Score(TunedTrial t) => t.Calls.Average(c => c.Split(' ', StringSplitOptions.RemoveEmptyEntries) is { Length: > 0 } got ? got.Any(g => Wants(t.Form, g)) ? 1f : 0.3f : 0f);

    private static string Report(IReadOnlyList<TunedTrial> trials, PointRules points)
    {
        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"型ごとの差分の総当たり（{PhysicsVersions.Label}、的 {string.Join('・', points.Targets.Select(t => t.Name))}、相手 {string.Join('・', Targets)}）").AppendLine();
        sb.AppendLine("点 = 狙いの的を取れば 1、別の的なら 0.3 の、相手の平均。ならし = 格子の隣も入れた平均（一点だけ当たる値を採らない）。").AppendLine();
        sb.AppendLine("| 型 | Reach | Lift | Tilt | Yaw | 点 | ならし | 取った的 |").AppendLine("|---|---:|---:|---:|---:|---:|---:|---|");
        foreach (var form in trials.GroupBy(t => t.Form))
        {
            var ranked = form.Select(t => (Trial: t, Smooth: form.Where(n => MathF.Abs(n.Reach - t.Reach) < 0.21f && MathF.Abs(n.Lift - t.Lift) < 0.21f && MathF.Abs(n.Tilt - t.Tilt) < 0.26f && MathF.Abs(n.Yaw - t.Yaw) < 0.26f).Average(Score)))
                .OrderByDescending(x => Score(x.Trial) + x.Smooth).Take(3).ToList();
            foreach (var (t, smooth) in ranked)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"| {t.Form} | {t.Reach:0.00} | {t.Lift:0.0} | {t.Tilt:0.00} | {t.Yaw:0.00} | {Score(t):0.00} | {smooth:0.00} | {string.Join(" / ", t.Calls.Select(c => c.Length > 0 ? c : "—"))} |");
            }
        }

        return sb.ToString();
    }

    private static List<TunedTrial> Workers(Organization org, IReadOnlyList<string> forms, int workers)
    {
        var dir = Directory.CreateTempSubdirectory("tune-").FullName;
        try
        {
            var procs = Enumerable.Range(0, workers).Select(i =>
            {
                var output = Path.Combine(dir, $"{i}.jsonl");
                string[] args = ["weapons", "--tune", "yes", "--org", org.Id, "--move", string.Join(',', forms),
                    "--shard", i.ToString(CultureInfo.InvariantCulture), "--of", workers.ToString(CultureInfo.InvariantCulture), "--out", output];
                return (Process: Process.Start(Circuit.CircuitLeague.ChildProcess(args)) ?? throw new InvalidOperationException("子のプロセスを起こせません。"), Output: output);
            }).ToList();
            foreach (var (p, _) in procs)
            {
                p.WaitForExit();
            }

            return procs.Any(p => p.Process.ExitCode != 0) ? throw new InvalidOperationException("差分の測りの子のプロセスが失敗しました。")
                : [.. procs.SelectMany(p => File.ReadAllLines(p.Output)).Select(l => JsonSerializer.Deserialize<TunedTrial>(l)!)];
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    /// <summary>1 つの型だけを選ぶ剣士に、中段に構えて打たない相手へ 1 回出させ、審判が取った的の名前を時間の順に返す。</summary>
    private static string Calls(WeaponKind kind, PointRules points, string form, FormTune tune, string target)
    {
        var textbook = WeaponCatalog.Textbook(kind);
        var names = FormSwordsman.FormNames(kind, textbook.FlowMoves); // 型のほか、武器の種類ごとの技（木刀の「脛から面」など）も止める: 残すと測る型の代わりにそれが選ばれる
        var still = textbook with { Defense = SwordDefense.None, TechniqueWeights = names.ToDictionary(n => n, _ => 0f) };
        var style = still with
        {
            Overrun = null,
            Lunge = textbook.Lunge is { } lunge ? lunge with { Approach = 0f } : null, // 止まった相手には、詰める歩きが踏み込みの手前で止まる（WeaponMoveDrill と同じ）
            TechniqueWeights = names.ToDictionary(n => n, n => n == form ? 1f : 0f),
            Forms = new Dictionary<string, FormTune> { [form] = tune },
        };
        SwordsmanBot? sword = null;
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("tune",
            s => new GuardOnly(FormSwordsman.Bot(kind, s, BodyReach, FighterTuning.Default, still)),
            s => FormSwordsman.Bot(kind, s, BodyReach, FighterTuning.Default, style) is var bot && (sword = (SwordsmanBot)bot.Armed) is not null ? bot : throw new InvalidOperationException(),
            PlayerWeapon: kind, CpuWeapon: kind, PlayerTwoHanded: true, CpuTwoHanded: true, PlayerWear: HandWear.None, CpuWear: HandWear.None)
        { PlayerBody = CharacterRoster.Get(BodyId).Build, CpuBody = CharacterRoster.Get(target).Build }.StartingAtCorners());
        var calls = new List<string>();
        var finished = float.MaxValue;
        for (var t = 0f; t < Limit && t < finished + After && sword!.Used.Count <= 1; t += Dt)
        {
            game.Step(default, Dt);
            if (game.WeaponOf(game.Player) is { } weapon)
            {
                calls.AddRange(game.WeaponHits.Where(h => h.Attacker == game.Player && h.Victim == game.Cpu).Select(h => points.Judge(BoxingGame.ReadStrike(h, weapon))?.Name).OfType<string>());
            }

            finished = finished == float.MaxValue && sword!.Used.Count > 0 && sword.Current is null ? t : finished;
        }

        return sword!.Used.FirstOrDefault() is { } used && used != form
            ? throw new InvalidOperationException($"{form} を測るはずが {used} が出ました（ほかの技の重みが 0 になっていない）。") : string.Join(' ', calls.Distinct());
    }
}
