using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.Arena;

/// <summary>
/// 剣士どうしが胸の付くほど近づく理由を測る（docs/plans/SWORD_LUNGE_PLAN.md §10。試合を変えない、読むだけ）。
/// 両方が立っている歩ごとに、胸と胸の水平距離 d・剣先が触れる距離（自分の切っ先の出 + 相手の切っ先の出）・両方の胸の相手への近づく速さ・
/// ボットの状態（待つ・詰める・打つ・踏み込んで打つ・守る・下がる・武器なし）を取り、
/// 間合いの内側（d が剣先の触れる距離より近い）・近間（d が <c>--close</c> より近い）にいた時間の割合と、近間へ入った時に距離を詰めたのはどちらのどの状態か
/// （入る前 1 秒の、それぞれの胸の近づいた道のり）を数える。<c>--series x.tsv</c> で時系列を書く（<c>py -3 tools/closeplot.py</c> で絵）。
/// </summary>
internal static class CloseLab
{
    private static readonly string[] States = ["待つ", "詰める", "打つ", "踏み込んで打つ", "守る", "下がる", "武器なし"];

    private sealed class Tally
    {
        public float Standing { get; set; }
        public float Inside { get; set; }
        public float Close { get; set; }
        public int Entries { get; set; }
        public Dictionary<string, float> InsideByState { get; } = [];
        public Dictionary<string, float> CloseByState { get; } = [];
        public Dictionary<string, float> ApproachByState { get; } = []; // 近間へ入る前 1 秒に、この選手の胸が相手へ近づいた道のり [m]（状態ごと）
        public float Approach { get; set; }
    }

    public static int Run(Options o)
    {
        var chars = o.List("chars", ["jin", "konrad"]).Select(CharacterRoster.Get).ToList();
        if (chars.Count != 2)
        {
            throw new ArgumentException("--chars は 2 人（赤,青）。");
        }

        var bouts = o.Int("bouts", 4, min: 1);
        var seconds = o.Float("seconds", 60f, min: 1f);
        var seed = o.Int("seed", 1);
        var close = o.Float("close", 0.7f, min: 0.1f);
        var c = CultureInfo.InvariantCulture;
        var tallies = new Dictionary<string, Tally>();
        var lost = new List<string>();
        var series = o.Get("series") is { } seriesPath ? new StringBuilder("bout\tt\td\ttouch\tred_v\tblue_v\tred_state\tblue_state\n") : null;
        foreach (var (red, blue) in new[] { (chars[0], chars[1]), (chars[1], chars[0]) })
        {
            for (var b = 0; b < bouts; b++)
            {
                var r = Get(tallies, red.Id);
                var bl = Get(tallies, blue.Id);
                var window = new Queue<(float Dt, string RedState, float RedApproach, string BlueState, float BlueApproach)>();
                var wasClose = false;
                var unarmedRed = false;
                var unarmedBlue = false;
                var bout = $"{red.Id}-{blue.Id}-{seed + b}";
                MaaiLab.RunBout(red, blue, seed + b, seconds, referee: true, onStep: (game, now) =>
                {
                    var dt = MaaiLab.StepDt;
                    unarmedRed = NoteDisarm(lost, bout, red.Id, now, game.Player, game.PlayerControl, game.PlayerSense, unarmedRed);
                    unarmedBlue = NoteDisarm(lost, bout, blue.Id, now, game.Cpu, game.CpuControl, game.CpuSense, unarmedBlue);
                    if (game.Player.State != FighterState.Standing || game.Cpu.State != FighterState.Standing)
                    {
                        window.Clear();
                        wasClose = false;
                        return;
                    }

                    var toBlue = game.Cpu.ChestPosition - game.Player.ChestPosition;
                    toBlue.Y = 0f;
                    var d = toBlue.Length();
                    if (d < 1e-3f)
                    {
                        return;
                    }

                    var face = toBlue / d;
                    var touch = TipOut(game.PlayerSense, game.Player.ChestPosition, face) + TipOut(game.CpuSense, game.Cpu.ChestPosition, -face);
                    var redV = Vector3.Dot(Flat(game.Player.CenterOfMassVelocity), face);
                    var blueV = Vector3.Dot(Flat(game.Cpu.CenterOfMassVelocity), -face);
                    var redState = StateOf(game.PlayerControl);
                    var blueState = StateOf(game.CpuControl);
                    var inside = float.IsFinite(touch) && d < touch;
                    var isClose = d < close;
                    foreach (var (t, state, isInside) in new[] { (r, redState, inside), (bl, blueState, inside) })
                    {
                        t.Standing += dt;
                        if (isInside)
                        {
                            t.Inside += dt;
                            t.InsideByState[state] = t.InsideByState.GetValueOrDefault(state) + dt;
                        }

                        if (isClose)
                        {
                            t.Close += dt;
                            t.CloseByState[state] = t.CloseByState.GetValueOrDefault(state) + dt;
                        }
                    }

                    window.Enqueue((dt, redState, MathF.Max(0f, redV) * dt, blueState, MathF.Max(0f, blueV) * dt));
                    while (window.Count > (int)(1f / dt))
                    {
                        window.Dequeue();
                    }

                    if (isClose && !wasClose)
                    {
                        r.Entries++;
                        bl.Entries++;
                        foreach (var w in window)
                        {
                            r.Approach += w.RedApproach;
                            r.ApproachByState[w.RedState] = r.ApproachByState.GetValueOrDefault(w.RedState) + w.RedApproach;
                            bl.Approach += w.BlueApproach;
                            bl.ApproachByState[w.BlueState] = bl.ApproachByState.GetValueOrDefault(w.BlueState) + w.BlueApproach;
                        }
                    }

                    wasClose = isClose;
                    series?.Append(string.Create(c, $"{bout}\t{now:0.000}\t{d:0.000}\t{touch:0.000}\t{redV:0.000}\t{blueV:0.000}\t{redState}\t{blueState}\n"));
                });
                Console.WriteLine($"[{bout}] done");
            }
        }

        var sb = new StringBuilder();
        sb.AppendLine(string.Create(c, $"# 剣士どうしの近さ（{chars[0].Id} 対 {chars[1].Id}、赤青を入れ替えて各 {bouts} 試合 × {seconds:0} 秒、種 {seed}〜、PhysicsVersion {Fighter.PhysicsVersion}・LogicVersion {BoxerBot.LogicVersion}）"));
        sb.AppendLine();
        sb.AppendLine(string.Create(c, $"両方が立っている歩だけ。間合いの内側 = 胸と胸の距離が、その歩の剣先が触れる距離（両方の切っ先の出の和）より近い。近間 = 胸と胸が {close:0.00} m より近い。"));
        sb.AppendLine("近づいた道のり = 近間へ入った各回の、入る前 1 秒にその選手の胸が相手の方へ動いた道のり（離れる向きは 0）の和。状態ごとの内訳つき。");
        sb.AppendLine();
        sb.AppendLine("| 選手 | 立っている [s] | 間合いの内側 | 近間 | 近間へ入った回 | 近づいた道のり [m] |");
        sb.AppendLine("|---|---|---|---|---|---|");
        foreach (var (id, t) in tallies)
        {
            sb.AppendLine(string.Create(c, $"| {id} | {t.Standing:0} | {Pct(t.Inside, t.Standing)} | {Pct(t.Close, t.Standing)} | {t.Entries} | {t.Approach:0.00} |"));
        }

        foreach (var (title, pick, total) in new (string, Func<Tally, Dictionary<string, float>>, Func<Tally, float>)[]
        {
            ("間合いの内側にいた時間の、自分の状態の内訳", t => t.InsideByState, t => t.Inside),
            ("近間にいた時間の、自分の状態の内訳", t => t.CloseByState, t => t.Close),
            ("近間へ入る前 1 秒に近づいた道のりの、自分の状態の内訳", t => t.ApproachByState, t => t.Approach),
        })
        {
            sb.AppendLine();
            sb.AppendLine(title + ":");
            sb.AppendLine();
            sb.AppendLine("| 選手 | " + string.Join(" | ", States) + " |");
            sb.AppendLine("|---|" + string.Concat(States.Select(_ => "---|")));
            foreach (var (id, t) in tallies)
            {
                sb.AppendLine($"| {id} | " + string.Join(" | ", States.Select(s => Pct(pick(t).GetValueOrDefault(s), total(t)))) + " |");
            }
        }

        sb.AppendLine();
        sb.AppendLine("武器を失った時（理由: 腕を断たれた・折れて短くなり捨てた・放した）:");
        sb.AppendLine();
        foreach (var line in lost)
        {
            sb.AppendLine("- " + line);
        }

        var text = sb.ToString();
        Console.WriteLine(text);
        if (o.Get("out") is { } path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, text, Encoding.UTF8);
        }

        if (series is not null)
        {
            var seriesFile = o.Get("series")!;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(seriesFile))!);
            File.WriteAllText(seriesFile, series.ToString(), Encoding.UTF8);
        }

        return 0;
    }

    /// <summary>武器を失った瞬間に、なぜ失ったか（腕を断たれた・折れて捨てた・放した）を 1 行残す。戻り値は今、武器を失っているか。</summary>
    private static bool NoteDisarm(List<string> lost, string bout, string id, float now, Fighter self, IFighterControl? control, in FighterSense sense, bool was)
    {
        var unarmed = control is DisarmedFallback { Disarmed: true };
        if (unarmed && !was)
        {
            var why = self.ArmSevered(Hand.Right) || self.ArmSevered(Hand.Left) ? "腕を断たれた"
                : control is DisarmedFallback { Discarded: true } ? "折れて短くなり捨てた"
                : "放した";
            lost.Add(string.Create(CultureInfo.InvariantCulture, $"{bout} {now:0.0} 秒 {id}: {why}（右腕 {(self.ArmSevered(Hand.Right) ? "断" : "有")}・左腕 {(self.ArmSevered(Hand.Left) ? "断" : "有")}・{self.State}）"));
        }

        return unarmed;
    }

    private static Tally Get(Dictionary<string, Tally> tallies, string id) => tallies.TryGetValue(id, out var t) ? t : tallies[id] = new Tally();

    private static string Pct(float part, float whole) => whole > 0f ? (100f * part / whole).ToString("0", CultureInfo.InvariantCulture) + " %" : "-";

    private static Vector3 Flat(Vector3 v) => new(v.X, 0f, v.Z);

    /// <summary>ボットの今の状態（剣士のボットでなければ「武器なし」）。踏み込んで打つ = 打っている技が脚のバネを放った技。</summary>
    private static string StateOf(IFighterControl? control)
    {
        var bot = control is DisarmedFallback { Disarmed: false } df ? df.Armed as SwordsmanBot : control as SwordsmanBot;
        return bot switch
        {
            null => "武器なし",
            { Striking: true } when bot.UsedLunge.Count > 0 && bot.UsedLunge[^1] > 0f => "踏み込んで打つ",
            { Striking: true } => "打つ",
            { Defending: true } => "守る",
            { Retreating: true } => "下がる",
            { Attacking: true } => "詰める",
            _ => "待つ",
        };
    }

    /// <summary>握っている武器の切っ先が、胸 <paramref name="chest"/> から向き <paramref name="face"/> へ出ている長さ [m]（武器が無ければ NaN）。</summary>
    private static float TipOut(in FighterSense sense, Vector3 chest, Vector3 face)
    {
        var w = sense.SelfWeapon;
        return !w.Held || w.Blade.LengthSquared() < 1e-6f ? float.NaN : Vector3.Dot(w.Grip + (w.Blade * w.Reach) - chest, face);
    }
}
