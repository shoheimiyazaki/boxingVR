using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using MiniRing.Characters;

namespace MiniRing.Arena.Hall;

/// <summary>
/// 教育の値の感度（docs/plans/LADDER_PLAN.md）: <c>hall sense --dir D --parent P --variants V.json [--top 4] [--seeds 12] [--parallel 12] [--out md]</c>。
/// 親の <c>education.weaponBot</c> に、<c>V.json</c> の名前ごとの差分（鍵ごとに深く重ねる）を当てた変種を作り、殿堂の上位を相手に同じ種・両コーナーで回す。
/// 点は殿堂の決まり（最初の一撃で終えるなら同じく）の重みつきの点の差。親自身も同じ種で回し、変種 − 親 の差を種と相手の組で対にして区間を出す。
/// 種は練習（<see cref="HallTrain"/>）・関門・firstcheck と重ならない 800000 から。殿堂は変えない（読むだけ）。
/// </summary>
internal static class HallSense
{
    private const int SeedBase = 800000;
    private static readonly bool[] Corners = [true, false];
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static int Run(HallStore store, Options o)
    {
        var parentId = o.Get("parent") ?? throw new ArgumentException("--parent に殿堂の親の id を。");
        var variantsPath = o.Get("variants") ?? throw new ArgumentException("--variants に変種の JSON（名前 → weaponBot への差分）を。");
        var top = o.Int("top", 4, min: 1);
        var seedCount = o.Int("seeds", 12, min: 2);
        var parallel = o.Int("parallel", 2, min: 1);
        var parentPath = store.MemberPath(parentId);
        var parentNode = JsonNode.Parse(File.ReadAllText(parentPath))!.AsObject();
        var parentBot = parentNode["education"]?["weaponBot"] as JsonObject ?? [];
        var variants = JsonNode.Parse(File.ReadAllText(variantsPath)) as JsonObject ?? throw new InvalidDataException($"{variantsPath} は JSON のオブジェクトではありません。");

        var work = Path.Combine(store.Directory, "sense", Path.GetFileNameWithoutExtension(variantsPath));
        Directory.CreateDirectory(work);
        var names = new List<string> { "parent" };
        var fighters = new List<FighterCharacter> { CharacterRoster.LoadFile(parentPath) };
        foreach (var (name, patch) in variants)
        {
            var bot = Merge(parentBot, patch as JsonObject ?? throw new InvalidDataException($"変種 {name} の差分がオブジェクトではありません。"));
            var file = HallTrain.Write(work, $"{parentId}-s-{name.Replace('.', '_')}", parentNode, bot);
            names.Add(name);
            fighters.Add(CharacterRoster.LoadFile(file)); // 読めない値（範囲の外）はここで落ちる
        }

        var ratings = HallCommand.RatingsOf(store);
        var opponents = store.LoadMembers().Where(m => m.Id != parentId).OrderByDescending(m => ratings[m.Id]).ThenBy(m => m.Id, StringComparer.Ordinal).Take(top).ToList();
        var seeds = Enumerable.Range(SeedBase, seedCount).ToArray();
        var rule = store.Hall.FirstBlow;
        var jobs = (from v in Enumerable.Range(0, fighters.Count)
                    from opp in Enumerable.Range(0, opponents.Count)
                    from s in seeds
                    from red in Corners
                    select (V: v, Opp: opp, Seed: s, Red: red)).ToList();
        var diff = new double[jobs.Count];
        var stop = new double[jobs.Count];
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
        });

        var perVariant = Enumerable.Range(0, fighters.Count).Select(v => jobs.Select((j, i) => (j, i)).Where(x => x.j.V == v).Select(x => x.i).ToArray()).ToArray();
        var text = new StringBuilder();
        text.AppendLine(Inv, $"### 感度: {parentId} の教育の変種（殿堂 {store.Hall.Name}、{variantsPath}）");
        text.AppendLine();
        text.AppendLine(Inv, $"相手 {string.Join("・", opponents.Select(x => x.Id))} × 種 {seeds[0]}..{seeds[^1]} × 両コーナー（変種ごとに {perVariant[0].Length} 試合）、{(rule is null ? "全長" : $"与えた点 {rule.Points:0} の {rule.Grace:0.#} 秒後に終える")}。{watch.Elapsed.TotalSeconds:0}s");
        text.AppendLine("差 = 変種 − 親（同じ相手・種・コーナーで対）。区間は 95%（正規近似）。");
        text.AppendLine();
        text.AppendLine("| 変種 | 点の差の平均 | 親との差 [区間] | 止まる時刻の平均 | 差分 |");
        text.AppendLine("|---|---|---|---|---|");
        for (var v = 0; v < fighters.Count; v++)
        {
            var mine = perVariant[v];
            var paired = mine.Select((i, k) => diff[i] - diff[perVariant[0][k]]).ToArray();
            var mean = paired.Average();
            var se = paired.Length > 1 ? Math.Sqrt(paired.Sum(x => (x - mean) * (x - mean)) / (paired.Length - 1) / paired.Length) : 0d;
            var patch = v == 0 ? "" : variants[names[v]]!.ToJsonString();
            text.AppendLine(Inv, $"| {names[v]} | {mine.Average(i => diff[i]):+0.0;-0.0} | {(v == 0 ? "—" : $"{mean:+0.0;-0.0} [{mean - (1.96 * se):+0.0;-0.0}, {mean + (1.96 * se):+0.0;-0.0}]")} | {mine.Average(i => stop[i]):0.0} s | `{patch}` |");
        }

        Console.WriteLine(text.ToString());
        if (o.Get("out") is { } outPath)
        {
            File.WriteAllText(outPath, text.ToString());
        }

        return 0;
    }

    /// <summary>親の教育に差分を鍵ごとに深く重ねた新しい教育（親は変えない）。値が null の鍵は null で上書き。</summary>
    internal static JsonObject Merge(JsonObject parent, JsonObject patch)
    {
        var result = parent.DeepClone().AsObject();
        foreach (var (key, value) in patch)
        {
            result[key] = value is JsonObject inner && result[key] is JsonObject existing ? Merge(existing, inner) : value?.DeepClone();
        }

        return result;
    }
}
