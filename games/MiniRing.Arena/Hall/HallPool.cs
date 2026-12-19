using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MiniRing.Characters;

namespace MiniRing.Arena.Hall;

/// <summary>
/// 脳のスクリプトの群れを採点する（動きの形を変える進化の評価: docs/plans/BRAIN_EVOLUTION_PLAN.md）:
/// <c>hall pool --dir D --base B --scripts F [--top 4] [--seeds 12] [--seed-base 600000] [--parallel 12] [--out md]</c>。
/// <c>F</c> の <c>*.luau</c> ごとに、殿堂の <c>B</c> の体・教科書・教育に、その脳（<c>名前.params.json</c> があればその係数）を載せたファイターを作り、
/// 殿堂の上位を相手に同じ種・両コーナーで回す。点は殿堂の決まりの点の差（一本勝負なら 一本 +1・取られた −1・相打ちと一本なし 0）。
/// 結果は <c>F/pool.json</c>（脳ごとの点と内訳）と表。殿堂は変えない（読むだけ）。
/// </summary>
internal static class HallPool
{
    private static readonly bool[] Corners = [true, false];
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>脳 1 つの採点。</summary>
    /// <param name="Name">脳の名前（スクリプトのファイル名）。</param>
    /// <param name="Score">点の差の平均（自分 − 相手）。</param>
    /// <param name="Won">一本を取った割合（一本勝負でなければ点で勝った割合）。</param>
    /// <param name="Lost">一本を取られた割合。</param>
    /// <param name="Aiuchi">相打ちの割合。</param>
    /// <param name="NoIppon">時間内に一本なしの割合。</param>
    /// <param name="Seconds">決着までの平均の秒。</param>
    /// <param name="Bouts">回した試合の数。</param>
    /// <param name="ByOpponent">相手ごとの点の差の平均（相手の id → 点。上位の相手の並び）。</param>
    internal sealed record Entry(string Name, double Score, double Won, double Lost, double Aiuchi, double NoIppon, double Seconds, int Bouts,
        IReadOnlyDictionary<string, double> ByOpponent);

    public static int Run(HallStore store, Options o)
    {
        var baseId = o.Get("base") ?? throw new ArgumentException("--base に体と教育を借りる殿堂の人の id を。");
        var folder = o.Get("scripts") ?? throw new ArgumentException("--scripts に脳のスクリプト（*.luau）のフォルダを。");
        var top = o.Int("top", 4, min: 1);
        var seedCount = o.Int("seeds", 12, min: 1);
        var seedBase = o.Int("seed-base", 600000, min: 0);
        var parallel = o.Int("parallel", 2, min: 1);
        var scripts = Directory.GetFiles(folder, "*.luau").Order(StringComparer.Ordinal).ToList();
        if (scripts.Count == 0)
        {
            throw new ArgumentException($"{folder} に *.luau がありません。");
        }

        var baseNode = JsonNode.Parse(File.ReadAllText(store.MemberPath(baseId)))!.AsObject();
        var work = Path.Combine(folder, "packages");
        var names = new List<string>();
        var fighters = new List<FighterCharacter>();
        foreach (var script in scripts)
        {
            var name = Path.GetFileNameWithoutExtension(script);
            var paramsPath = Path.ChangeExtension(script, ".params.json");
            var parameters = File.Exists(paramsPath) ? JsonNode.Parse(File.ReadAllText(paramsPath))!.AsObject() : [];
            var package = Path.Combine(work, $"pool-{name}"); // 名簿はフォルダ名 = id を求める
            Directory.CreateDirectory(Path.Combine(package, "mind"));
            var node = baseNode.DeepClone().AsObject();
            node["id"] = $"pool-{name}";
            node["mind"] = new JsonObject { ["scripts"] = new JsonArray("mind/brain.luau"), ["params"] = parameters };
            File.WriteAllText(Path.Combine(package, "fighter.json"), node.ToJsonString(Pretty));
            File.Copy(script, Path.Combine(package, "mind", "brain.luau"), overwrite: true);
            names.Add(name);
            fighters.Add(CharacterRoster.LoadFile(Path.Combine(package, "fighter.json"))); // 組めない脳はここで理由つきで落ちる
        }

        var ratings = HallCommand.RatingsOf(store);
        var opponents = store.LoadMembers().OrderByDescending(m => ratings[m.Id]).ThenBy(m => m.Id, StringComparer.Ordinal).Take(top).ToList();
        var seeds = Enumerable.Range(seedBase, seedCount).ToArray();
        var rule = store.Hall.FirstBlow;
        var jobs = (from v in Enumerable.Range(0, fighters.Count)
                    from opp in Enumerable.Range(0, opponents.Count)
                    from s in seeds
                    from red in Corners
                    select (V: v, Opp: opp, Seed: s, Red: red)).ToList();
        var diff = new double[jobs.Count];
        var stop = new double[jobs.Count];
        var call = new string?[jobs.Count];
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = parallel }, i =>
        {
            var j = jobs[i];
            var me = fighters[j.V];
            var opp = opponents[j.Opp];
            var outcome = j.Red ? RosterLeague.RunBout(me, opp, j.Seed, store.Hall.Seconds, referee: true, firstBlow: rule, stopAtFirstBlow: rule is not null)
                : RosterLeague.RunBout(opp, me, j.Seed, store.Hall.Seconds, referee: true, firstBlow: rule, stopAtFirstBlow: rule is not null);
            var redMinusBlue = outcome.Early?.Diff ?? (outcome.RedTally.WeightedScore - outcome.BlueTally.WeightedScore);
            diff[i] = j.Red ? redMinusBlue : -redMinusBlue;
            stop[i] = outcome.Early?.Time ?? store.Hall.Seconds;
            call[i] = outcome.IpponResult;
        });

        var entries = Enumerable.Range(0, fighters.Count).Select(v =>
        {
            var mine = Enumerable.Range(0, jobs.Count).Where(i => jobs[i].V == v).ToArray();
            double Share(Func<int, bool> f) => mine.Count(f) / (double)mine.Length;
            return new Entry(names[v], mine.Average(i => diff[i]), Share(i => diff[i] > 0), Share(i => diff[i] < 0),
                Share(i => call[i] == "AIUCHI"), Share(i => call[i] == "NO IPPON"), mine.Average(i => stop[i]), mine.Length,
                opponents.Select((x, k) => (x.Id, Score: mine.Where(i => jobs[i].Opp == k).Average(i => diff[i]))).ToDictionary(t => t.Id, t => t.Score));
        }).OrderByDescending(e => e.Score).ThenBy(e => e.Name, StringComparer.Ordinal).ToList();

        var text = new StringBuilder();
        text.AppendLine(Inv, $"### 脳の群れ: {folder}（殿堂 {store.Hall.Name}、体と教育 {baseId}）");
        text.AppendLine();
        text.AppendLine(Inv, $"相手 {string.Join(", ", opponents.Select(x => x.Id))}、種 {seeds[0]}..{seeds[^1]} × 両コーナー、{store.Hall.Seconds:0} 秒{(store.Hall.Ippon > 0f ? $"、一本勝負（有効打 {store.Hall.Ippon:0.#}）" : "")}。{watch.Elapsed.TotalSeconds:0}s");
        text.AppendLine();
        text.AppendLine(Inv, $"| 脳 | 点 | 一本 | 取られた | 相打ち | 一本なし | 決着 [s] | {string.Join(" | ", opponents.Select(x => x.Id))} |");
        text.AppendLine(Inv, $"|---|---|---|---|---|---|---|{string.Concat(opponents.Select(_ => "---|"))}");
        foreach (var e in entries)
        {
            text.AppendLine(Inv, $"| {e.Name} | {e.Score:+0.000;-0.000} | {e.Won:P0} | {e.Lost:P0} | {e.Aiuchi:P0} | {e.NoIppon:P0} | {e.Seconds:0.0} | {string.Join(" | ", opponents.Select(x => e.ByOpponent[x.Id].ToString("+0.00;-0.00", Inv)))} |");
        }

        File.WriteAllText(Path.Combine(folder, "pool.json"), JsonSerializer.Serialize(entries, Pretty));
        var output = o.Get("out") ?? Path.Combine(folder, "pool.md");
        File.WriteAllText(output, text.ToString());
        Console.WriteLine(text.ToString());
        return 0;
    }
}
