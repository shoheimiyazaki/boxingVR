using System.Globalization;
using System.Text.Json.Nodes;
using MiniRing.Arena.Evolution;
using MiniRing.Characters;

namespace MiniRing.Arena.Hall;

/// <summary>
/// 殿堂を相手に教育を磨く（<c>hall train</c>、docs/plans/LADDER_PLAN.md の L2）。親（殿堂の 1 人）の教育から始め、CMA-ES（<see cref="CmaEs"/>）で
/// <see cref="HallGenome"/> の値を探す。目的 = 殿堂の上位の相手との試合の点の差（自分の重みつきの点 − 相手の、両コーナー・相手・種の平均）。関門と同じ量。
/// <list type="bullet">
/// <item>1 世代の候補は全員が同じ相手・同じ種（共通の乱数）。種は 100000 + 世代 × 100 + s（総当たり 1.. と関門 700000.. と重ならない）。</item>
/// <item>試合の記録は殿堂の bouts.jsonl に入れない（候補は殿堂の人ではない）。世代ごとの点と分布は <c>&lt;dir&gt;/train/&lt;id&gt;/log.md</c>、CMA-ES の状態は <c>cma.json</c>（続きから回せる）。</item>
/// <item>終わりに分布の平均 m（世代の最良の候補ではない: 勝者の呪い）を候補のファイル <c>&lt;dir&gt;/train/&lt;id&gt;/&lt;id&gt;.json</c> に書く。採るかは <c>hall challenge</c> の関門で決める。</item>
/// </list>
/// 試合は種と教育で決定的で、CMA-ES の種も固定なので、同じ引数なら同じ候補になる（並列の数に依らない）。
/// </summary>
internal static class HallTrain
{
    /// <summary>練習の種の始まり。</summary>
    public const int TrainSeedBase = 100000;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly bool[] Corners = [true, false];
    private static readonly System.Text.Json.JsonSerializerOptions Pretty = new() { WriteIndented = true };

    public static int Run(HallStore store, Options o)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(o);
        var parentId = o.Get("parent") ?? throw new ArgumentException("--parent に殿堂の親の id を。");
        var id = o.Get("id") ?? throw new ArgumentException("--id に候補の id を（関門でもこの id を使う）。");
        if (store.Hall.Members.All(m => m.Id != parentId))
        {
            throw new ArgumentException($"{parentId} は殿堂にいません。");
        }

        store.ValidateNewId(id);
        var gens = o.Int("gens", 20, min: 1);
        var lambda = o.Int("lambda", 12, min: 4);
        var seedsPerGen = o.Int("seeds", 4, min: 1);
        var opponentCount = o.Int("top", 4, min: 1);
        var parallel = o.Int("parallel", 2, min: 1);
        var sigma = o.Float("sigma", 0.15f, min: 0.01f);
        var cmaSeed = o.Int("seed", 1);
        // 殿堂が最初の一撃で終えるなら、練習も同じ決まり（目的と関門を同じ物差しに）。
        // 1 位の相手の試合の重み（1 = 均等）。下位に大勝ちして 1 位への負けを隠さないため。
        var focus = o.Float("focus", 1f, min: 1f);
        var firstPoints = o.Float("first-points", store.Hall.FirstPoints, min: 0f);
        var firstGrace = o.Float("first-grace", store.Hall.FirstPoints > 0f ? store.Hall.FirstGrace : 2f, min: 0f);
        var work = Path.Combine(store.Directory, "train", id);
        Directory.CreateDirectory(work);
        var parentPath = store.MemberPath(parentId);
        var parent = CharacterRoster.LoadFile(parentPath);
        var weapon = parent.Weapon ?? throw new InvalidOperationException($"{parentId} は武器を持っていません（殿堂の練習は武器の教育を磨く）。");
        var genome = new HallGenome(weapon);
        // 脳の数を磨く（--brain spec.json、docs/plans/LUAU_BRAIN_PLAN.md）: 遺伝子は mind.params、候補は脳つきのパッケージ。
        var brain = o.Get("brain") is { } spec ? new BrainGenome(spec) : null;
        var dimension = brain?.Dimension ?? genome.Dimension;
        var parentNode = JsonNode.Parse(File.ReadAllText(parentPath))!.AsObject();
        var parentBot = parentNode["education"]?["weaponBot"] as JsonObject;

        if (brain is null && parent.WeaponStyle?.Overrun is null)
        {
            // 遺伝子は Overrun を必ず値で書く。null（技を最後まで出す）の親を値へ写すと、始めの平均が親と違う教育になる
            throw new InvalidOperationException($"{parentId} の武器のスタイルは Overrun が null です（遺伝子は値で書くので、親と同じ所から始められない）。");
        }

        var ratings = HallCommand.RatingsOf(store);
        var members = store.LoadMembers();
        var fresh = new TrainArgs(parentId, gens, lambda, seedsPerGen, sigma, cmaSeed, store.Hall.Seconds, dimension,
            [.. members.OrderByDescending(m => ratings[m.Id]).ThenBy(m => m.Id, StringComparer.Ordinal).Take(opponentCount).Select(m => m.Id)])
        {
            FirstPoints = firstPoints,
            FirstGrace = firstPoints > 0f ? firstGrace : 0f,
            Focus = focus,
        };
        var argsPath = Path.Combine(work, "args.json");
        var statePath = Path.Combine(work, "cma.json");
        var args = TrainArgs.Resume(argsPath, statePath, fresh);
        var opponents = args.Opponents.Select(x => members.Single(m => m.Id == x)).ToList();
        var cma = File.Exists(statePath)
            ? CmaEs.LoadState(File.ReadAllText(statePath))
            : new CmaEs(brain is not null ? brain.Encode(parent.MindParams)
                : genome.Encode(parent.WeaponStyle ?? throw new InvalidOperationException("親の武器のスタイルが解決できません。")), cmaSeed, sigma, maximize: true, lambda: lambda, maxGenerations: gens);
        if (cma.Dimension != dimension)
        {
            throw new InvalidOperationException($"{statePath} の次元 {cma.Dimension} が今の遺伝子の {dimension} と違います（型の数が変わった）。別の id で始め直してください。");
        }

        var logPath = Path.Combine(work, "log.md");
        if (!File.Exists(logPath))
        {
            File.WriteAllText(logPath, string.Create(Inv,
                $"### 練習 {id}（親 {parentId}、殿堂 {store.Hall.Name}）\n\n相手 {string.Join(", ", opponents.Select(x => x.Id))}、λ {cma.Lambda}、種 {seedsPerGen}/世代 × 両コーナー、{store.Hall.Seconds:0} 秒{(args.FirstPoints > 0f ? $"（最初の一撃で終える: 与えた点 {args.FirstPoints:0} の {args.FirstGrace:0.#} 秒後）" : "")}、σ0 {sigma}、CMA の種 {cmaSeed}、次元 {dimension}{(brain is null ? "" : "（脳の数 mind.params）")}。点 = 重みつきの点の差（自分 − 相手）の平均。\n\n| 世代 | σ | 最良 | 平均 | 最悪 | 秒 |\n|---|---|---|---|---|---|\n"));
        }

        while (cma.Generation < gens && cma.StopReason == CmaStop.None)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var g = cma.Generation;
            var seeds = Enumerable.Range(0, seedsPerGen).Select(s => TrainSeedBase + (g * 100) + s).ToList();
            var points = cma.Ask();
            var candidates = points.Select((x, k) => brain is not null
                ? brain.WritePackage(Path.Combine(work, "candidates"), $"{id}-g{g}-c{k}", parentNode, brain.Decode(x, parent.MindParams))
                : Write(work, $"{id}-g{g}-c{k}", parentNode, HallGenome.Overlay(parentBot, genome.Decode(x)))).ToList();
            var fighters = candidates.Select(CharacterRoster.LoadFile).ToList();
            var rule = store.Hall.Ippon > 0f ? store.Hall.FirstBlow : args.FirstPoints > 0f ? new RosterLeague.FirstBlow(args.FirstPoints, args.FirstGrace) : null;
            var scores = Score(fighters, opponents, seeds, store.Hall.Seconds, parallel, rule, args.Focus);
            cma.Tell(scores);
            File.WriteAllText(statePath, cma.SaveState());
            foreach (var c in candidates)
            {
                if (Directory.Exists(c))
                {
                    Directory.Delete(c, recursive: true);
                }
                else
                {
                    File.Delete(c);
                }
            }

            File.AppendAllText(logPath, string.Create(Inv, $"| {g} | {cma.Sigma:0.000} | {scores.Max():+0.0;-0.0} | {scores.Average():+0.0;-0.0} | {scores.Min():+0.0;-0.0} | {watch.Elapsed.TotalSeconds:0} |\n"));
            Console.WriteLine(string.Create(Inv, $"gen {g}: best {scores.Max():+0.0;-0.0} mean {scores.Average():+0.0;-0.0} sigma {cma.Sigma:0.000} ({watch.Elapsed.TotalSeconds:0}s)"));
        }

        var mean = cma.Best;
        var record = new JsonObject
        {
            ["kind"] = "halltrain",
            ["date"] = DateTime.UtcNow.ToString("yyyy-MM-dd", Inv),
            ["hall"] = store.Hall.Name,
            ["parent"] = parentId,
            ["opponents"] = string.Join(",", opponents.Select(x => x.Id)),
            ["search"] = string.Create(Inv, $"CMA-ES lambda {cma.Lambda}, {cma.Generation} gens, sigma0 {sigma}, cma seed {cmaSeed}, {seedsPerGen} seeds/gen x both corners, seeds {TrainSeedBase}+gen*100+s, {store.Hall.Seconds:0} s{(args.FirstPoints > 0f ? $", ends {args.FirstGrace:0.#} s after the first blow of {args.FirstPoints:0} points" : "")}"),
            ["genes"] = brain?.Describe(mean) ?? genome.Describe(mean),
            ["versions"] = $"body {Fighter.BodyVersion}, material {Materials.MaterialTable.Version}, logic {Bots.BoxerBot.LogicVersion}",
        };
        var final = brain is not null
            ? brain.WritePackage(work, id, parentNode, brain.Decode(mean, parent.MindParams), record)
            : Write(work, id, parentNode, HallGenome.Overlay(parentBot, genome.Decode(mean)), record);
        File.AppendAllText(logPath, $"\n分布の平均 m: {brain?.Describe(mean) ?? genome.Describe(mean)}\n\n候補: {final}（止めた理由 {cma.StopReason}）。採るかは hall challenge で。\n");
        Console.WriteLine($"候補 {final}");
        return 0;
    }

    /// <summary>
    /// 練習の引数（最初の回で <c>args.json</c> に書く）。再開は同じ引数でだけ続ける: 相手・種の数・λ などが違えば、同じ分布に別の目的の点が混ざる。
    /// 相手は最初の回のレーティングの上位で決め、以後は書いた id を読む（間に関門が入っても変わらない）。
    /// </summary>
    internal sealed record TrainArgs(string Parent, int Gens, int Lambda, int Seeds, float Sigma, int CmaSeed, float Seconds, int Dimension, IReadOnlyList<string> Opponents)
    {
        /// <summary>練習の試合を最初の一撃で終える点（0 = 終えない。<see cref="RosterLeague.FirstBlow"/>）。</summary>
        public float FirstPoints { get; init; }

        /// <summary>最初の一撃の後に続ける秒。</summary>
        public float FirstGrace { get; init; }

        /// <summary>1 位の相手（Opponents[0]）の試合の重み（1 = 均等）。</summary>
        public float Focus { get; init; } = 1f;

        /// <summary>最初の回なら <paramref name="fresh"/> を書いて返す。続きなら書いてある引数を返す（相手以外が <paramref name="fresh"/> と違えば断る）。</summary>
        public static TrainArgs Resume(string argsPath, string statePath, TrainArgs fresh)
        {
            if (!File.Exists(argsPath))
            {
                if (File.Exists(statePath))
                {
                    throw new InvalidOperationException($"{statePath} はあるのに {argsPath} がありません（引数の分からない状態からは続けない）。別の id で始め直してください。");
                }

                File.WriteAllText(argsPath, System.Text.Json.JsonSerializer.Serialize(fresh, Pretty));
                return fresh;
            }

            var saved = System.Text.Json.JsonSerializer.Deserialize<TrainArgs>(File.ReadAllText(argsPath)) ?? throw new InvalidDataException($"{argsPath} が読めません。");
            var same = saved.Parent == fresh.Parent && saved.Gens == fresh.Gens && saved.Lambda == fresh.Lambda && saved.Seeds == fresh.Seeds
                && saved.Sigma == fresh.Sigma && saved.CmaSeed == fresh.CmaSeed && saved.Seconds == fresh.Seconds && saved.Dimension == fresh.Dimension
                && saved.FirstPoints == fresh.FirstPoints && saved.Focus == fresh.Focus && saved.FirstGrace == fresh.FirstGrace;
            return same ? saved : throw new InvalidOperationException(
                $"続きの引数が最初の回と違います（{argsPath}: 親 {saved.Parent}・世代 {saved.Gens}・λ {saved.Lambda}・種 {saved.Seeds}・σ {saved.Sigma}・CMA の種 {saved.CmaSeed}・{saved.Seconds} 秒・次元 {saved.Dimension}）。同じ引数で続けるか、別の id で始め直してください。");
        }
    }

    /// <summary>親のファイルの教育を <paramref name="weaponBot"/> に替えた候補を <c>&lt;id&gt;.json</c> に書く（名簿の決まり: ファイル名 = id）。</summary>
    internal static string Write(string work, string id, JsonObject parentNode, JsonObject weaponBot, JsonObject? record = null)
    {
        var node = parentNode.DeepClone().AsObject();
        node["id"] = id;
        var education = node["education"] as JsonObject ?? [];
        node["education"] = education;
        education["weaponBot"] = weaponBot;
        if (record is not null)
        {
            var records = node["record"] as JsonArray ?? [];
            node["record"] = records;
            records.Add(record);
        }

        var path = Path.Combine(work, id + ".json");
        File.WriteAllText(path, node.ToJsonString(Pretty));
        return path;
    }

    /// <summary>候補ごとの点: 相手・種・両コーナーの全試合の（自分の重みつきの点 − 相手の）の平均。試合は並列に回し、添字の位置に書く（決定的）。</summary>
    private static double[] Score(List<FighterCharacter> candidates, List<FighterCharacter> opponents, IReadOnlyList<int> seeds, float seconds, int parallel, RosterLeague.FirstBlow? firstBlow, float focus = 1f)
    {
        var jobs = (from c in Enumerable.Range(0, candidates.Count)
                    from opp in opponents
                    from seed in seeds
                    from red in Corners
                    select (Candidate: c, Opp: opp, Seed: seed, Red: red)).ToList();
        var diff = new double[jobs.Count];
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = parallel }, i =>
        {
            var j = jobs[i];
            var me = candidates[j.Candidate];
            var outcome = j.Red ? RosterLeague.RunBout(me, j.Opp, j.Seed, seconds, referee: true, firstBlow: firstBlow, stopAtFirstBlow: true)
                : RosterLeague.RunBout(j.Opp, me, j.Seed, seconds, referee: true, firstBlow: firstBlow, stopAtFirstBlow: true);
            var redMinusBlue = outcome.Early?.Diff ?? (outcome.RedTally.WeightedScore - outcome.BlueTally.WeightedScore);
            diff[i] = j.Red ? redMinusBlue : -redMinusBlue;
        });
        double WeightOf(int i) => jobs[i].Opp == opponents[0] ? focus : 1d;
        return [.. Enumerable.Range(0, candidates.Count).Select(c =>
        {
            var mine = Enumerable.Range(0, jobs.Count).Where(i => jobs[i].Candidate == c).ToList();
            return mine.Sum(i => WeightOf(i) * diff[i]) / mine.Sum(WeightOf);
        })];
    }
}
