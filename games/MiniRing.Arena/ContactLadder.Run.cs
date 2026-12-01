using System.Diagnostics;
using System.Globalization;
using System.Text;
using Aigis.Foundation.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Arena;

internal static partial class ContactLadder
{
    /// <summary>測る前の暖機の秒数（環境変数 MINIRING_PERF_WARM。JIT の段階が上がりきるまで、重い場面を時間で区切って走らせる）。</summary>
    private static readonly double WarmSeconds = double.TryParse(Environment.GetEnvironmentVariable("MINIRING_PERF_WARM"), CultureInfo.InvariantCulture, out var w) ? w : 8.0;

    /// <summary>接触が始まってから測り続けるフレーム数（1 秒の 3/4）。</summary>
    private const int AfterContactFrames = 45;

    /// <summary>
    /// 梯子の全段。基準 → 1 種類だけの段（相手・武器どうし・自傷）→ 2 種類の組み合わせ → 全部。
    /// 「Imposed」は腕が無限に強い（速さを保つ）上限、「stuck」は骨や自分の体に押し当てたまま食い込み続ける（押し続ける）場面。
    /// </summary>
    internal static IReadOnlyList<Spec> Rungs(WeaponKind blade, float speed)
    {
        var cut = new BladeCutLab.Case(blade, BladeCutLab.Target.Torso, speed, 0f, 1f, 0.12f, BladeCutLab.Mode.Imposed);
        var cutStuck = new BladeCutLab.Case(blade, BladeCutLab.Target.Torso, 8f, 300f, 1f, 0.12f, BladeCutLab.Mode.Free);
        var clash = new ClashSpec(blade, blade, speed / 2f, Cross: true, Imposed: true);
        var bind = new ClashSpec(blade, blade, speed / 4f, Cross: true, Imposed: false, Drive: 300f);
        var selfThrough = new SelfSpec(blade, NamedPose("through"));
        var selfChest = new SelfSpec(blade, NamedPose("chest"));
        return
        [
            new("base", "基準（何も当たらない）"),
            new("cut", "相手の体を斬り抜く（Other）", Cut: cut),
            new("cut-stuck", "相手の体へ押し当てる（Other + 掃き直し）", Cut: cutStuck),
            new("clash", "空中で刃どうし（Clash）", Clash: clash),
            new("self-through", "自分の腹を横に斬る（Self）", Self: selfThrough),
            new("self-chest", "自分の胸へ食い込んだまま押す（Self）", Self: selfChest),
            new("clash-bind", "空中で刃どうし、押し合う（Clash、鍔迫り合い）", Clash: bind),
            new("cut+clash", "相手を斬りながら刃どうし", Cut: cut, Clash: clash),
            new("cut+self", "相手を斬りながら自傷", Self: selfChest, Cut: cut),
            new("clash+self", "刃どうしと自傷", Self: selfChest, Clash: clash),
            new("all", "全部（相手 + 刃どうし + 自傷）", Self: selfChest, Cut: cut, Clash: clash),
            new("all-stuck", "全部、押し続ける（相手 + 刃どうし + 自傷）", Self: selfChest, Cut: cutStuck, Clash: clash),
            new("all-bind", "全部、押し続ける（相手 + 鍔迫り合い + 自傷）", Self: selfChest, Cut: cutStuck, Clash: bind),
        ];
    }

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        return sorted.Count == 0 ? 0 : sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[(sorted.Count / 2) - 1] + sorted[sorted.Count / 2]) / 2;
    }

    /// <summary>1 つの系を <paramref name="repeats"/> 回走らせ、フレームごとの中央値にまとめる（先に 1 回、その系のコードの経路を暖機）。</summary>
    private static List<Frame> Measure(Spec spec, Arrival arrival, int frames, int repeats)
    {
        Simulate(spec, arrival, frames);
        var runs = Enumerable.Range(0, repeats).Select(_ => Simulate(spec, arrival, frames)).ToList();
        var shapes = runs.Select(r => r.Removed).Distinct().ToList();
        if (shapes.Count > 1)
        {
            Console.Error.WriteLine($"警告: {spec.Id}: くり返しで削れたセル数が違う（物理が決定的でない）: {string.Join(" ", runs.Select(r => r.Removed))}");
        }

        var median = new List<Frame>();
        for (var i = 0; i < frames; i++)
        {
            var m = new Frame
            {
                Total = Median(runs.Select(r => r.Frames[i].Total)),
                NearSelf = runs[0].Frames[i].NearSelf,
                NearOther = runs[0].Frames[i].NearOther,
                NearRepass = runs[0].Frames[i].NearRepass,
                NearClash = runs[0].Frames[i].NearClash,
                Candidates = runs[0].Frames[i].Candidates,
                Counts = runs[0].Frames[i].Counts,
                RemovedSelf = runs[0].Frames[i].RemovedSelf,
                RemovedOther = runs[0].Frames[i].RemovedOther,
                RemovedClash = runs[0].Frames[i].RemovedClash,
            };
            for (var s = 0; s < m.Slots.Length; s++)
            {
                m.Slots[s] = Median(runs.Select(r => r.Frames[i].Slots[s]));
            }

            median.Add(m);
        }

        return median;
    }

    /// <summary>成分の種類。</summary>
    private enum Part { Self, Cut, Clash }

    private static Spec Only(Spec spec, Part part) => part switch
    {
        Part.Self => new Spec(spec.Id + "/self", spec.Label, Self: spec.Self),
        Part.Cut => new Spec(spec.Id + "/cut", spec.Label, Cut: spec.Cut),
        _ => new Spec(spec.Id + "/clash", spec.Label, Clash: spec.Clash),
    };

    private static IEnumerable<Part> PartsOf(Spec spec)
    {
        if (spec.Self is not null)
        {
            yield return Part.Self;
        }

        if (spec.Cut is not null)
        {
            yield return Part.Cut;
        }

        if (spec.Clash is not null)
        {
            yield return Part.Clash;
        }
    }

    private static long NearOf(Frame f, Part part) => part switch { Part.Self => f.NearSelf, Part.Cut => f.NearOther, _ => f.NearClash };

    /// <summary>その成分を 1 つだけ入れた試合で、成分が最初に当たるフレーム（現れてから数えて）。当たらなければ例外。</summary>
    private static int ContactFrame(Spec solo, Part part)
    {
        var swing = Simulate(solo, default, 90);
        var at = swing.Frames.FindIndex(f => NearOf(f, part) > 0);
        if (at < 0)
        {
            throw new InvalidOperationException($"{solo.Id}: {part} が当たりません（場面を直してください）。");
        }

        if (!AlignPeak)
        {
            return at;
        }

        // 最も重いフレームを揃える（最悪の重なり）。3 回の中央値で、暖機の揺れに引きずられないようにする。
        var median = Measure(solo, default, 90, 3);
        return median.FindIndex(f => f.Total == median.Max(g => g.Total));
    }

    /// <summary>true なら、成分の「最初の接触」ではなく「最も重いフレーム」が同じフレームに重なるよう現す（最悪の組み合わせ）。</summary>
    public static bool AlignPeak { get; set; }

    private static string Name(Part part) => part switch { Part.Self => "自傷", Part.Cut => "相手", _ => "武器どうし" };

    /// <summary>梯子を走らせて、表（markdown）にする。</summary>
    public static string Run(IReadOnlyList<Spec> specs, int repeats, bool series, TextWriter log)
    {
        var inv = CultureInfo.InvariantCulture;
        // 暖機: 一番重い系を時間で区切って走らせる（JIT の段階が上がりきってから測る）。
        var heaviest = specs.OrderByDescending(s => PartsOf(s).Count()).First();
        var lag = PartsOf(heaviest).ToDictionary(p => p, p => ContactFrame(Only(heaviest, p), p));
        var warmArrival = ArrivalFor(lag);
        var warmFrames = lag.Values.Max() + AfterContactFrames;
        var warmClock = Stopwatch.StartNew();
        while (warmClock.Elapsed.TotalSeconds < WarmSeconds)
        {
            Simulate(heaviest, warmArrival, warmFrames);
        }

        var sb = new StringBuilder();
        sb.AppendLine("## 武器の当たりの実験系の梯子（`ladder --mode run`）");
        sb.AppendLine();
        sb.AppendLine(inv, $"物理 {Fighter.PhysicsVersion}。1 フレーム = 240 Hz の 4 歩。各系を {repeats} 回（暖機 1 回は捨てる）走らせ、フレームごとの中央値を取った。接触が同じフレームに始まるよう、成分を現すフレームを合わせてある。窓 = 最初の接触から {AfterContactFrames} フレーム。拳の格子は作らない（グローブが Clash に数えられないため）。");
        sb.AppendLine();
        var results = new Dictionary<string, (Spec Spec, List<Frame> Frames, Arrival Arrival)>();
        var soloCache = new Dictionary<(string, Part), (List<Frame> Frames, int Lag)>();
        var baseMs = 0.0;
        foreach (var spec in specs)
        {
            var parts = PartsOf(spec).ToList();
            var lags = parts.ToDictionary(p => p, p => ContactFrame(Only(spec, p), p));
            var arrival = ArrivalFor(lags);
            var frames = (lags.Count == 0 ? 0 : lags.Values.Max()) + AfterContactFrames;
            log.WriteLine($"{spec.Id}: 現れるフレーム 自傷 {arrival.Self} 相手 {arrival.Cut} 武器どうし {arrival.Clash}、{frames} フレーム ...");
            var measured = Measure(spec, arrival, frames, repeats);
            results[spec.Id] = (spec, measured, arrival);
            if (spec.Id == "base")
            {
                baseMs = Median(measured.Select(f => f.Total));
            }
        }

        sb.AppendLine("### 1. 各系の結果（接触を含む窓）");
        sb.AppendLine();
        sb.AppendLine("| 系 | 種類 | 窓 | 最大 ms | p99 ms | 平均 ms | 14 ms 超 | 16.7 ms 超 | 近い掃き 自傷 / 相手 / 掃き直し / 武器どうし | 削れ 自傷 / 相手 / 武器どうし | 最も重いフレームの内訳 [ms]（武器・自傷・相手・掃き直し・武器どうし・Snap・RunCut） |");
        sb.AppendLine("|---|---|---:|---:|---:|---:|---:|---:|---|---|---|");
        foreach (var spec in specs)
        {
            var (_, frames, _) = results[spec.Id];
            var totals = frames.Select(f => f.Total).OrderBy(v => v).ToList();
            var p99 = totals[Math.Min(totals.Count - 1, (int)(totals.Count * 0.99))];
            var heavy = frames.OrderByDescending(f => f.Total).First();
            var kinds = string.Join("・", PartsOf(spec).Select(Name));
            string Slot(StepProfile.Slot s) => At(heavy, s).ToString("0.0", inv);
            sb.AppendLine(inv, $"| {spec.Id} | {(kinds.Length == 0 ? "なし" : kinds)} | {frames.Count} | {totals[^1]:0.0} | {p99:0.0} | {totals.Average():0.00} | {totals.Count(t => t > 14)} | {totals.Count(t => t > 1000.0 / 60.0)} | {frames.Sum(f => f.NearSelf)} / {frames.Sum(f => f.NearOther)} / {frames.Sum(f => f.NearRepass)} / {frames.Sum(f => f.NearClash)} | {frames.Sum(f => f.RemovedSelf)} / {frames.Sum(f => f.RemovedOther)} / {frames.Sum(f => f.RemovedClash)} | 全体 {heavy.Total:0.0}: {Slot(StepProfile.Slot.Weapons)}・{Slot(StepProfile.Slot.ContactSelf)}・{Slot(StepProfile.Slot.ContactOther)}・{Slot(StepProfile.Slot.ContactRepass)}・{Slot(StepProfile.Slot.ContactClash)}・{Slot(StepProfile.Slot.Snap)}・{Slot(StepProfile.Slot.RunCut)} |");
        }

        sb.AppendLine();
        sb.AppendLine("#### 最も重いフレームの枠（0.3 ms 以上）と数えた量");
        sb.AppendLine();
        foreach (var spec in specs)
        {
            var heavy = results[spec.Id].Frames.OrderByDescending(f => f.Total).First();
            var parts = Enum.GetValues<StepProfile.Slot>().Where(x => At(heavy, x) >= 0.3).OrderByDescending(x => At(heavy, x)).Select(x => $"{x} {At(heavy, x):0.0}");
            var counts = Enum.GetValues<StepProfile.Counter>().Where(x => heavy.Counts[(int)x] > 0 && x is not (StepProfile.Counter.NearSweepsSelf or StepProfile.Counter.NearSweepsOther or StepProfile.Counter.NearSweepsRepass or StepProfile.Counter.NearSweepsClash or StepProfile.Counter.CallsSelf or StepProfile.Counter.CallsOther or StepProfile.Counter.CallsRepass or StepProfile.Counter.CallsClash)).Select(x => $"{x} {heavy.Counts[(int)x]}");
            sb.AppendLine(inv, $"- {spec.Id}（全体 {heavy.Total:0.0} ms、削れ {heavy.Removed} セル）: {string.Join("、", parts)} / {string.Join("、", counts)}");
        }

        sb.AppendLine();
        sb.AppendLine("### 2. 足し算になるか（組み合わせの系を、1 種類だけの系の和と比べる）");
        sb.AppendLine();
        sb.AppendLine("予測 = 基準 + 各成分の（1 種類だけの系 − 基準）を、現れるフレームの差だけずらして足したもの。観測 / 予測 が 1 なら独立（足し算）、1 を超えれば成分どうしが互いの費用を増やしている。");
        sb.AppendLine();
        sb.AppendLine("| 系 | 観測の最大 ms | 予測の最大 ms | 窓の合計 観測 / 予測 [ms] | 比 | 種類別の合計 観測 / 1 種類だけの系の和（自傷・相手・掃き直し・武器どうし） |");
        sb.AppendLine("|---|---:|---:|---|---:|---|");
        foreach (var spec in specs.Where(s => PartsOf(s).Count() > 1))
        {
            var (_, frames, arrival) = results[spec.Id];
            var predicted = Enumerable.Repeat(baseMs, frames.Count).ToArray();
            var kindSums = new double[4];
            foreach (var part in PartsOf(spec))
            {
                var solo = Only(spec, part);
                if (!soloCache.TryGetValue((solo.Id, part), out var cached))
                {
                    var soloLag = ContactFrame(solo, part);
                    cached = (Measure(solo, default, soloLag + AfterContactFrames, repeats), soloLag);
                    soloCache[(solo.Id, part)] = cached;
                }

                var shift = part switch { Part.Self => arrival.Self, Part.Cut => arrival.Cut, _ => arrival.Clash };
                for (var f = 0; f < frames.Count; f++)
                {
                    var s = f - shift;
                    if (s >= 0 && s < cached.Frames.Count)
                    {
                        predicted[f] += Math.Max(0.0, cached.Frames[s].Total - baseMs);
                        kindSums[0] += At(cached.Frames[s], StepProfile.Slot.ContactSelf);
                        kindSums[1] += At(cached.Frames[s], StepProfile.Slot.ContactOther);
                        kindSums[2] += At(cached.Frames[s], StepProfile.Slot.ContactRepass);
                        kindSums[3] += At(cached.Frames[s], StepProfile.Slot.ContactClash);
                    }
                }
            }

            var obs = new[] { frames.Sum(f => At(f, StepProfile.Slot.ContactSelf)), frames.Sum(f => At(f, StepProfile.Slot.ContactOther)), frames.Sum(f => At(f, StepProfile.Slot.ContactRepass)), frames.Sum(f => At(f, StepProfile.Slot.ContactClash)) };
            var observedSum = frames.Sum(f => f.Total);
            var predictedSum = predicted.Sum();
            var cells = string.Join("、", obs.Select((o, i) => $"{o:0.0} / {kindSums[i]:0.0}"));
            sb.AppendLine(inv, $"| {spec.Id} | {frames.Max(f => f.Total):0.0} | {predicted.Max():0.0} | {observedSum:0.0} / {predictedSum:0.0} | {observedSum / predictedSum:0.00} | {cells} |");
        }

        if (series)
        {
            foreach (var spec in specs)
            {
                var (_, frames, arrival) = results[spec.Id];
                sb.AppendLine();
                sb.AppendLine(inv, $"#### {spec.Id}: {spec.Label}（現れるフレーム 自傷 {arrival.Self}・相手 {arrival.Cut}・武器どうし {arrival.Clash}）");
                sb.AppendLine();
                sb.AppendLine("| # | 全体 | 武器 | 自傷 | 相手 | 掃き直し | 武器どうし | RunCut | Snap | 掃き 自傷/相手/直し/刃 | 候補 | 削れ 自傷/相手/刃 | 作り直し 一覧/距離場/梁 [千セル、ms] | 標本 走査/全/重なり後 | 段 重なり/押し/圧力/判断/後始末 [ms] |");
                sb.AppendLine("|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|---:|---|---|---|---|");
                for (var i = 0; i < frames.Count; i++)
                {
                    var f = frames[i];
                    sb.AppendLine(inv, $"| {i} | {f.Total:0.00} | {At(f, StepProfile.Slot.Weapons):0.00} | {At(f, StepProfile.Slot.ContactSelf):0.00} | {At(f, StepProfile.Slot.ContactOther):0.00} | {At(f, StepProfile.Slot.ContactRepass):0.00} | {At(f, StepProfile.Slot.ContactClash):0.00} | {At(f, StepProfile.Slot.RunCut):0.00} | {At(f, StepProfile.Slot.Snap):0.00} | {f.NearSelf}/{f.NearOther}/{f.NearRepass}/{f.NearClash} | {f.Candidates} | {f.RemovedSelf}/{f.RemovedOther}/{f.RemovedClash} | {f.Counts[(int)StepProfile.Counter.FilledRebuildCells] / 1000}/{f.Counts[(int)StepProfile.Counter.DistanceRebuildCells] / 1000}/{f.Counts[(int)StepProfile.Counter.BeamRebuildCells] / 1000}、{At(f, StepProfile.Slot.CacheFilled):0.0}/{At(f, StepProfile.Slot.CacheDistance):0.0}/{At(f, StepProfile.Slot.CacheBeam):0.0} ms | {f.Counts[(int)StepProfile.Counter.ScanSamples]}/{f.Counts[(int)StepProfile.Counter.SweepSamples]}/{f.Counts[(int)StepProfile.Counter.RunSamples]} | {At(f, StepProfile.Slot.BlowOverlap):0.0}/{At(f, StepProfile.Slot.BlowGive):0.0}/{At(f, StepProfile.Slot.BlowPatch):0.0}/{At(f, StepProfile.Slot.BlowStep):0.0}/{At(f, StepProfile.Slot.BlowFinish):0.0} |");
                }
            }
        }

        return sb.ToString();
    }

    private static Arrival ArrivalFor(Dictionary<Part, int> lag)
    {
        var latest = lag.Count == 0 ? 0 : lag.Values.Max();
        int Of(Part p) => lag.TryGetValue(p, out var l) ? latest - l : 0;
        return new Arrival(Of(Part.Self), Of(Part.Cut), Of(Part.Clash));
    }
}
