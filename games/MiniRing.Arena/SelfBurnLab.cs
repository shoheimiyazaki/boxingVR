using System.Globalization;
using System.Text;
using MiniRing.Characters;

namespace MiniRing.Arena;

/// <summary>
/// ライトセーバーを握るキャラが、試合の中で自分の体を焼いたセルと相手を焼いたセルを数える（<c>selfburn</c>、docs/LIGHTSABER.md、判断 (a)）。
/// 読むだけ（試合は変えない）: 赤 = <c>--chars</c> のキャラ（名簿の id かファイル）、相手は <c>--opponents</c> の全員、種ごとに 1 試合。
/// 自分を焼く = 自分の刃が自分の体に触れて消えたセル（<see cref="PlasmaBurn.Victim"/> の握る武器が <see cref="PlasmaBurn.Blade"/> と同じ）。
/// 部位と時刻（先頭の 12 件）も出して、どの型のどの区間かを <c>bottrace</c> で見る手がかりにする。
/// </summary>
internal static class SelfBurnLab
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private sealed record Row(string Who, string Foe, int Seed, int Self, int FoeCells, string Parts, string Times, int Winner, double Weighted, double Taken, string Note);

    public static int Run(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        var whos = o.List("chars", ["hikaru"]).Select(Character).ToList();
        var opponents = o.List("opponents", ["konrad", "jin"]).Select(CharacterRoster.Get).ToList();
        var seeds = o.List("seeds", ["301", "302", "303", "304"]).Select(s => int.Parse(s, Inv)).ToList();
        var seconds = o.Float("seconds", 40f, min: 1f);
        var parallel = o.Int("parallel", 2, min: 1);
        var jobs = whos.SelectMany(w => opponents.SelectMany(opp => seeds.Select(seed => (Who: w, Opp: opp, Seed: seed)))).ToList();
        var rows = new Row[jobs.Count];
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = parallel }, i =>
        {
            var (who, opp, seed) = jobs[i];
            var self = 0;
            var foe = 0;
            var parts = new SortedDictionary<string, int>();
            var times = new List<string>();
            var note = "";
            var outcome = RosterLeague.RunBout(who, opp, seed, seconds, referee: true, observe: (game, step) =>
            {
                foreach (var b in game.PlasmaBurns)
                {
                    if (b.Victim is null || b.Cells <= 0 || game.WeaponOf(game.Player) != b.Blade)
                    {
                        continue; // 赤の刃だけ数える（赤 = 見るキャラ）
                    }

                    if (game.WeaponOf(b.Victim) == b.Blade)
                    {
                        self += b.Cells;
                        var form = (MiniRing.Brains.BrainControl.Executor(game.PlayerControl!) as MiniRing.Bots.SwordsmanBot)?.Current?.Name ?? (b.Victim.State != FighterState.Standing ? "-down" : b.Victim.Consciousness < 0.5f ? "-faint" : "-idle");
                        var part = $"{form}>{b.Part}";
                        parts[part] = parts.GetValueOrDefault(part) + b.Cells;
                        if (note.Length == 0)
                        {
                            var foeNow = game.Cpu;
                            var bf = (MiniRing.Brains.BrainControl.Executor(game.CpuControl) as MiniRing.Bots.SwordsmanBot)?.Current?.Name ?? "-";
                            var d = System.Numerics.Vector3.Distance(game.Player.ChestPosition * new System.Numerics.Vector3(1, 0, 1), foeNow.ChestPosition * new System.Numerics.Vector3(1, 0, 1));
                            note = string.Create(Inv, $"t{step / 240f:0.00} dist {d:0.00} m, red chest speed {game.Player.ChestVelocity.Length():0.0} m/s, foe form {bf}, red down {game.Player.State}");
                        }

                        if (times.Count < 12)
                        {
                            times.Add(string.Create(Inv, $"{step / 240f:0.00}s"));
                        }
                    }
                    else
                    {
                        foe += b.Cells;
                    }
                }
            });
            rows[i] = new Row(who.Id, opp.Id, seed, self, foe, string.Join(' ', parts.Select(p => $"{p.Key}:{p.Value}")), string.Join(' ', times),
                outcome.Winner, outcome.RedTally.WeightedScore, outcome.RedTally.TakenPoints, note);
        });

        var text = new StringBuilder();
        text.AppendLine(Inv, $"selfburn: opponents {string.Join(',', opponents.Select(c => c.Id))}; seeds {string.Join(',', seeds)}; {seconds:0} s");
        text.AppendLine("| who | foe | seed | self cells | foe cells | self % | winner | weighted | taken | parts | times | first burn |");
        text.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var r in rows)
        {
            var share = r.Self + r.FoeCells == 0 ? 0 : 100.0 * r.Self / (r.Self + r.FoeCells);
            text.AppendLine(Inv, $"| {r.Who} | {r.Foe} | {r.Seed} | {r.Self} | {r.FoeCells} | {share:0.0} | {r.Winner} | {r.Weighted:0.0} | {r.Taken:0.0} | {r.Parts} | {r.Times} | {r.Note} |");
        }

        text.AppendLine();
        text.AppendLine("| who | self cells | foe cells | self % | win points | weighted (mean) | taken (mean) |");
        text.AppendLine("|---|---|---|---|---|---|---|");
        foreach (var g in rows.GroupBy(r => r.Who))
        {
            var self = g.Sum(r => r.Self);
            var foe = g.Sum(r => r.FoeCells);
            var win = g.Average(r => r.Winner > 0 ? 1d : r.Winner == 0 ? 0.5d : 0d);
            text.AppendLine(Inv, $"| {g.Key} | {self} | {foe} | {(self + foe == 0 ? 0 : 100.0 * self / (self + foe)):0.0} | {win:0.000} | {g.Average(r => r.Weighted):0.0} | {g.Average(r => r.Taken):0.0} |");
        }

        Console.WriteLine(text.ToString());
        if (o.Get("out") is { } path)
        {
            File.WriteAllText(path, text.ToString());
        }

        return 0;
    }

    private static FighterCharacter Character(string value)
        => value.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || Directory.Exists(value) ? CharacterRoster.LoadFile(value) : CharacterRoster.Get(value);
}
