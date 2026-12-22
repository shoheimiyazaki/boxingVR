using System.Globalization;
using System.Text;

namespace MiniRing.Training;

/// <summary>
/// 台帳（<see cref="DefenseLedger"/>）の試合ごとの数え（足し合わせられる形）。試合をまたぐ集計は、台帳の全部を持たずにこれを足す。
/// 数える組: 全部の打ち・結果ごと、頭へ上から入った打ち（<see cref="DefenseStrike.FromAbove"/> かつ <see cref="DefenseStrike.ToHead"/>）、
/// 決着の打ち（1 試合に 1 本: 最初に倒れた・死んだ側が、その前の 1 秒に受けた最後の打ち。§29 の数え `agg2.py` と同じ）と、そのうち頭へ上から、受けた打ち。判定（できている・付いている・覆えている・読めていた）と経路の内訳、
/// 許容値を変えたときの件数（<see cref="DefenseJudge.Sweep"/>）と、受けた打ちの差の分布（許容値を決める材料）。
/// </summary>
public sealed class DefenseSummary
{
    /// <summary>決着の打ちとみなす、倒れた・死んだ時刻より前の幅 [s]（weaponexcitement の「決着の打ち」と同じ 1 秒）。</summary>
    public const float DecidingWindow = 1f;

    private static readonly string[] Groups = ["全部", "頭へ上から", "決着の打ち", "決着: 頭へ上から", "刃が触れて入らず", "刃で止めた（迫る刃）"];

    public Dictionary<string, int> Counts { get; } = new(StringComparer.Ordinal);

    /// <summary>受けた打ちの、触れた時の差（命令・構えの目標との握り・切っ先、覆いの離れ）と、受けの枠を出してから触れるまで [s]。</summary>
    public Dictionary<string, List<float>> Blocked { get; } = new(StringComparer.Ordinal);

    /// <summary>頭へ上から入った打ちの、読み始め・受けの枠・守り始めから当たるまで [s]（無ければ数えない）。</summary>
    public Dictionary<string, List<float>> Leads { get; } = new(StringComparer.Ordinal);

    public DefenseTolerances Tolerances { get; private set; } = DefenseTolerances.Default;

    public int Bouts { get; private set; }

    public static DefenseSummary Of(DefenseLedger ledger, DefenseTolerances? tolerances = null)
    {
        var tol = tolerances ?? DefenseTolerances.Default;
        var summary = new DefenseSummary { Tolerances = tol, Bouts = 1 };
        var falls = ledger.Events.Where(e => e.Kind is DefenseEvent.Down or DefenseEvent.Death).GroupBy(e => e.Victim).ToDictionary(g => g.Key, g => g.Min(e => e.T));
        var strikes = ledger.Strikes(tol);
        summary.Count(strikes, falls, tol, prefix: string.Empty);
        foreach (var s in strikes)
        {
            if (s.Outcome == DefenseStrike.Blocked && s.AtContact is { } c)
            {
                // 触れて入らなかった打ちの、触れる直前に相手の切っ先が頭・胸へ迫っていた速さ（迫る刃の許容値を決める材料）。
                Add(summary.Blocked, "（触れて入らず全部）相手の切っ先が迫る速さ [m/s]", c.OpponentClosing);
            }

            if (DefenseJudge.Stopped(s, tol) && s.AtContact is { } a)
            {
                var (tg, tt) = DefenseJudge.TrackingError(a);
                var (sg, st) = DefenseJudge.StanceError(a);
                Add(summary.Blocked, "命令との差 握り", tg);
                Add(summary.Blocked, "命令との差 切っ先", tt);
                Add(summary.Blocked, "構えの目標との差 握り", sg);
                Add(summary.Blocked, "構えの目標との差 切っ先", st);
                Add(summary.Blocked, "頭の上の覆いの離れ", s.CoverDistance);
                Add(summary.Blocked, "受けの枠から触れるまで [s]", s.BlockLead ?? float.NaN);
                Add(summary.Blocked, "読み始めから触れるまで [s]", s.ReadLead ?? float.NaN);
            }

            if (s.FromAbove && s.ToHead)
            {
                Add(summary.Leads, "読み始めから", s.ReadLead ?? float.NaN);
                Add(summary.Leads, "見込みから", s.GuessLead ?? float.NaN);
                Add(summary.Leads, "受けの枠から", s.BlockLead ?? float.NaN);
                Add(summary.Leads, "守り始めから", s.DefendLead ?? float.NaN);
                Add(summary.Leads, "窓の中で最初に読んでから（途中で切れても）", s.ReadEver ?? float.NaN);
                Add(summary.Leads, "守りを解いてから", s.DefendEnded ?? float.NaN);
                Add(summary.Leads, "相手の刃が頭より上へ上がってから", s.WindupLead >= 0f ? s.WindupLead : float.NaN);
                // 当たった時の経路が何秒続いていたか（技に移って間もない打ちは、体はまだ前の形: 9005 は技に移って 0.07 s、体は上段の構えのまま）。
                Add(summary.Leads, $"当たった時の経路（{s.AtContact?.Path ?? "-"}）が続いていた時間", s.PathAge);
                Add(summary.Leads, "当たった時の意識", s.AtContact?.Consciousness ?? float.NaN);
            }
        }

        foreach (var name in DefenseTolerances.Names)
        {
            foreach (var k in DefenseJudge.SweepScales)
            {
                var scaled = tol.Scaled(name, k);
                summary.Count(name == nameof(DefenseTolerances.StrikeTail) ? ledger.Strikes(scaled) : strikes, falls, scaled, prefix: Key(name, k));
            }
        }

        return summary;
    }

    private static string Key(string name, float scale) => string.Create(CultureInfo.InvariantCulture, $"{name}×{scale:0.##}|");

    /// <summary>
    /// 決着の打ち: 最初に倒れた・死んだ側が、その時刻の前 <see cref="DecidingWindow"/> 秒に受けた最後の当たりと、それを含む打ち（「頭へ上から」はその当たりで決める）。
    /// 倒れなかった試合には無い。weaponexcitement の「決着の打ち」の行の最後の 1 本と同じ選び方。
    /// </summary>
    public static (DefenseStrike Strike, DefenseEvent Hit)? Decider(IReadOnlyList<DefenseStrike> strikes, Dictionary<int, float> falls)
    {
        ArgumentNullException.ThrowIfNull(strikes);
        ArgumentNullException.ThrowIfNull(falls);
        if (falls.Count == 0)
        {
            return null;
        }

        var (victim, fell) = falls.MinBy(p => p.Value);
        var last = strikes.SelectMany(s => s.Hits.Select(h => (Strike: s, Hit: h)))
            .Where(p => p.Hit.Victim == victim && p.Hit.T > fell - DecidingWindow && p.Hit.T <= fell + 1e-4f)
            .OrderBy(p => p.Hit.T).LastOrDefault();
        return last.Strike is null ? null : last;
    }

    private void Count(IReadOnlyList<DefenseStrike> strikes, Dictionary<int, float> falls, DefenseTolerances tol, string prefix)
    {
        var decider = Decider(strikes, falls);
        foreach (var s in strikes)
        {
            var headAbove = s.FromAbove && s.ToHead;
            var deciding = decider is { } d && ReferenceEquals(s, d.Strike);
            var decidingHeadAbove = deciding && DefenseStrike.IsHead(decider!.Value.Hit) && DefenseStrike.IsFromAbove(decider.Value.Hit);
            foreach (var (group, member) in new[] { (Groups[0], true), (Groups[1], headAbove), (Groups[2], deciding), (Groups[3], decidingHeadAbove), (Groups[4], s.Outcome == DefenseStrike.Blocked), (Groups[5], DefenseJudge.Stopped(s, tol)) })
            {
                if (!member)
                {
                    continue;
                }

                Inc(prefix + group);
                if (prefix.Length == 0)
                {
                    Inc($"{group}|結果 {s.Outcome}");
                    Inc($"{group}|経路 {s.AtContact?.Path ?? "-"}");
                }

                // 判定は渡された許容値で測り直す（s.Formed などは基準の許容値で決めた値。感度の表では倍率ごとに変わる）。
                var a = s.AtContact;
                Inc($"{prefix}{group}|上段ができている", a is not null && DefenseJudge.RaisedFormed(a, tol));
                Inc($"{prefix}{group}|できている", a is not null && DefenseJudge.StanceFormed(a, tol));
                Inc($"{prefix}{group}|付いている", a is not null && DefenseJudge.Tracking(a, tol));
                Inc($"{prefix}{group}|覆えている", a is not null && DefenseJudge.HeadCovered(a, tol));
                Inc($"{prefix}{group}|読めていた", DefenseJudge.ReadInTime(s, tol));
                Inc($"{prefix}{group}|重み 0.5 以上（代理）", s.AtContact is { RaisedWeight: >= 0.5f });
            }
        }
    }

    private void Inc(string key, bool when = true)
    {
        if (when)
        {
            Counts[key] = Counts.GetValueOrDefault(key) + 1;
        }
        else
        {
            Counts.TryAdd(key, 0);
        }
    }

    private static void Add(Dictionary<string, List<float>> into, string key, float value)
    {
        if (!into.TryGetValue(key, out var list))
        {
            into[key] = list = [];
        }

        if (float.IsFinite(value))
        {
            list.Add(value);
        }
    }

    /// <summary>ほかの試合の数えを足す（自分を書き換える。足し合わせは集計の時だけ）。</summary>
    public void Merge(DefenseSummary other)
    {
        Bouts += other.Bouts;
        Tolerances = other.Tolerances;
        foreach (var (k, v) in other.Counts)
        {
            Counts[k] = Counts.GetValueOrDefault(k) + v;
        }

        foreach (var (into, from) in new[] { (Blocked, other.Blocked), (Leads, other.Leads) })
        {
            foreach (var (k, v) in from)
            {
                if (!into.TryGetValue(k, out var list))
                {
                    into[k] = list = [];
                }

                list.AddRange(v);
            }
        }
    }

    private int Get(string key) => Counts.GetValueOrDefault(key);

    /// <summary>集計の Markdown（数・経路の内訳・判定・分布・感度）。</summary>
    public string Report()
    {
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"## 守りの台帳の集計（{Bouts} 試合）\n\n許容値: {Tolerances}。位置は頭から見た 右・上・前 [腕の長さ]。\n")
            .Append("「重み 0.5 以上」は脳の上段の構えの重み（代理の量）、「できている」は体の握り・切っ先が構えの目標の内（実測）。「付いている」は、その歩に体へ送った命令（技・受けの枠・構えのどれでも）の内。\n\n");
        sb.Append("| 組 | 数 | 上段ができている | できている | 付いている | 覆えている | 読めていた | 重み 0.5 以上（代理） |\n|---|---:|---:|---:|---:|---:|---:|---:|\n");
        foreach (var g in Groups)
        {
            var n = Get(g);
            string P(string what) => n == 0 ? "-" : string.Create(CultureInfo.InvariantCulture, $"{Get($"{g}|{what}")}（{100f * Get($"{g}|{what}") / n:0}%）");
            sb.Append(CultureInfo.InvariantCulture, $"| {g} | {n} | {P("上段ができている")} | {P("できている")} | {P("付いている")} | {P("覆えている")} | {P("読めていた")} | {P("重み 0.5 以上（代理）")} |\n");
        }

        sb.Append("\n**当たった・触れた時の経路**（命令を決めていた所）と結果:\n\n| 組 | 経路 | 結果 |\n|---|---|---|\n");
        foreach (var g in Groups)
        {
            var paths = Counts.Where(p => p.Key.StartsWith(g + "|経路 ", StringComparison.Ordinal)).OrderByDescending(p => p.Value).Select(p => $"{p.Key[(g.Length + 4)..]} {p.Value}");
            var outcomes = Counts.Where(p => p.Key.StartsWith(g + "|結果 ", StringComparison.Ordinal)).OrderByDescending(p => p.Value).Select(p => $"{p.Key[(g.Length + 4)..]} {p.Value}");
            sb.Append(CultureInfo.InvariantCulture, $"| {g} | {string.Join("・", paths)} | {string.Join("・", outcomes)} |\n");
        }

        sb.Append("\n**頭へ上から入った打ち: 当たるまでの時間** [s]（中央値・10%・90%、件数）\n\n");
        AppendDistribution(sb, Leads);
        sb.Append("\n**刃で止めた打ち（と触れて入らなかった打ち全部の迫る速さ）の、触れた時の差**（許容値を決める材料。中央値・10%・90%）\n\n");
        AppendDistribution(sb, Blocked);
        sb.Append("\n**許容値の感度**（欄を 1 つずつ倍率で変えたときの件数。頭へ上から入った打ちの内訳。打ちの後の窓は打ちの区切りも変える）\n\n");
        foreach (var what in new[] { "上段ができている", "できている", "付いている", "覆えている", "読めていた" })
        {
            var rows = DefenseTolerances.Names.Select(n => (n, BaseOf(n), DefenseJudge.SweepScales.Select(k => Get($"{Key(n, k)}頭へ上から|{what}")).ToArray())).ToList();
            sb.Append(DefenseJudge.SweepTable($"頭へ上から・{what}", rows)).Append('\n');
        }

        var counts = DefenseTolerances.Names.Select(n => (n, BaseOf(n), DefenseJudge.SweepScales.Select(k => Get($"{Key(n, k)}頭へ上から")).ToArray())).ToList();
        sb.Append(DefenseJudge.SweepTable("頭へ上からの件数", counts)).Append('\n');
        var stopped = DefenseTolerances.Names.Select(n => (n, BaseOf(n), DefenseJudge.SweepScales.Select(k => Get($"{Key(n, k)}{Groups[5]}")).ToArray())).ToList();
        sb.Append(DefenseJudge.SweepTable($"{Groups[5]}の件数", stopped)).Append('\n');
        return sb.ToString();
    }

    private float BaseOf(string name) => (float)typeof(DefenseTolerances).GetProperty(name)!.GetValue(Tolerances)!;

    private static void AppendDistribution(StringBuilder sb, Dictionary<string, List<float>> lists)
    {
        sb.Append("| 量 | 件数 | 中央値 | 10% | 90% |\n|---|---:|---:|---:|---:|\n");
        foreach (var (k, v) in lists.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            if (v.Count == 0)
            {
                sb.Append(CultureInfo.InvariantCulture, $"| {k} | 0 | - | - | - |\n");
                continue;
            }

            var sorted = v.OrderBy(x => x).ToList();
            float Q(float q) => sorted[Math.Clamp((int)MathF.Round(q * (sorted.Count - 1)), 0, sorted.Count - 1)];
            sb.Append(CultureInfo.InvariantCulture, $"| {k} | {sorted.Count} | {Q(0.5f):0.00} | {Q(0.1f):0.00} | {Q(0.9f):0.00} |\n");
        }
    }
}
