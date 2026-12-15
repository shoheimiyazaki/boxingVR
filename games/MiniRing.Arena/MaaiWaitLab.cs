using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.Arena;

/// <summary>
/// 武器の選手の待つ距離と打ち出す距離（docs/plans/SWORD_LUNGE_PLAN.md 段 1）: 名簿の武器の選手どうしの試合で、毎歩
/// 胸と胸の水平距離・自分の切っ先が自分の胸から相手の向きへ出ている長さ（構えの剣先の出）を測り、
/// 「待っている」（剣士のボットが技を出していない・詰めていない・下がっていない）歩の距離と、技を打ち出した瞬間の距離を、
/// 剣先が触れる距離（自分の剣先の出 + 相手の剣先の出）と比べる。試合を読むだけで変えない。
/// </summary>
internal static class MaaiWaitLab
{
    private sealed class Side(string id)
    {
        public string Id { get; } = id;
        public List<float> WaitD { get; } = [];
        public List<float> TipOut { get; } = [];
        public List<float> TouchD { get; } = [];
        public List<float> LaunchD { get; } = [];
        public List<float> LaunchGap { get; } = [];
        public int LastUsed { get; set; }
    }

    public static int Run(Options o)
    {
        var chars = o.List("chars", ["jin", "konrad"]).Select(CharacterRoster.Get).ToList();
        var bouts = o.Int("bouts", 2, min: 1);
        var seconds = o.Float("seconds", 60f, min: 1f);
        var seed = o.Int("seed", 1);
        var sides = new Dictionary<string, Side>();
        var lines = new List<string>();
        for (var i = 0; i < chars.Count; i++)
        {
            for (var j = 0; j < chars.Count; j++)
            {
                if (i == j)
                {
                    continue;
                }

                for (var b = 0; b < bouts; b++)
                {
                    var red = chars[i];
                    var blue = chars[j];
                    var r = sides.TryGetValue(red.Id, out var sr) ? sr : sides[red.Id] = new Side(red.Id);
                    var bl = sides.TryGetValue(blue.Id, out var sb) ? sb : sides[blue.Id] = new Side(blue.Id);
                    r.LastUsed = 0;
                    bl.LastUsed = 0;
                    MaaiLab.RunBout(red, blue, seed + b, seconds, referee: true, onStep: (game, _) =>
                    {
                        Observe(game, game.Player, game.Cpu, game.PlayerSense, game.CpuSense, game.PlayerControl, r);
                        Observe(game, game.Cpu, game.Player, game.CpuSense, game.PlayerSense, game.CpuControl, bl);
                    });
                    Console.WriteLine($"[{red.Id} vs {blue.Id} #{b + 1}] done");
                }
            }
        }

        var c = CultureInfo.InvariantCulture;
        var sb2 = new StringBuilder();
        sb2.AppendLine(string.Create(c, $"# 武器の選手の待つ距離と打ち出す距離（{string.Join(", ", chars.Select(x => x.Id))}、各組 {bouts} 試合 × {seconds:0} 秒、種 {seed}〜、PhysicsVersion {Fighter.PhysicsVersion}・LogicVersion {BoxerBot.LogicVersion}）"));
        sb2.AppendLine();
        sb2.AppendLine("距離は胸と胸の水平距離 [m]。剣先の出 = 自分の切っ先が自分の胸から相手の向きへ出ている長さ（待っている歩）。剣先が触れる距離 = 自分の剣先の出 + 相手の剣先の出（同じ歩）。");
        sb2.AppendLine("待っている = 剣士のボットが技を出していない・詰めていない・下がっていない歩。打ち出し = 技を始めた歩。差 = 打ち出しの距離 − その歩の剣先が触れる距離（負 = 剣先が交わった内側から打ち出した）。");
        sb2.AppendLine();
        sb2.AppendLine("| 選手 | 待つ距離 中央 (P10〜P90) | 剣先の出 中央 | 剣先が触れる距離 中央 | 打ち出し 回 | 打ち出しの距離 中央 (P10〜P90) | 差 中央 |");
        sb2.AppendLine("|---|---|---|---|---|---|---|");
        foreach (var s in sides.Values)
        {
            sb2.AppendLine(string.Create(c, $"| {s.Id} | {Q(s.WaitD, 0.5f):0.00} ({Q(s.WaitD, 0.1f):0.00}〜{Q(s.WaitD, 0.9f):0.00}) | {Q(s.TipOut, 0.5f):0.00} | {Q(s.TouchD, 0.5f):0.00} | {s.LaunchD.Count} | {Q(s.LaunchD, 0.5f):0.00} ({Q(s.LaunchD, 0.1f):0.00}〜{Q(s.LaunchD, 0.9f):0.00}) | {Q(s.LaunchGap, 0.5f):+0.00;-0.00} |"));
        }

        var text = sb2.ToString();
        Console.WriteLine(text);
        if (o.Get("out") is { } path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, text, Encoding.UTF8);
        }

        return 0;
    }

    private static void Observe(BoxingGame game, Fighter self, Fighter opponent, FighterSense mine, FighterSense theirs, IFighterControl? control, Side side)
    {
        if (self.State != FighterState.Standing || opponent.State != FighterState.Standing)
        {
            return;
        }

        var bot = control is DisarmedFallback { Disarmed: false } df ? df.Armed as SwordsmanBot : control as SwordsmanBot;
        var toOpponent = opponent.ChestPosition - self.ChestPosition;
        toOpponent.Y = 0f;
        var d = toOpponent.Length();
        if (d < 1e-3f)
        {
            return;
        }

        var face = toOpponent / d;
        var myOut = TipOut(mine, self.ChestPosition, face);
        var theirOut = TipOut(theirs, opponent.ChestPosition, -face);
        if (bot is null)
        {
            return;
        }

        if (bot.Used.Count > side.LastUsed)
        {
            side.LastUsed = bot.Used.Count;
            side.LaunchD.Add(d);
            if (float.IsFinite(myOut) && float.IsFinite(theirOut))
            {
                side.LaunchGap.Add(d - (myOut + theirOut));
            }
        }

        if (!bot.Striking && !bot.Attacking && !bot.Retreating && !bot.Defending && float.IsFinite(myOut))
        {
            side.WaitD.Add(d);
            side.TipOut.Add(myOut);
            if (float.IsFinite(theirOut))
            {
                side.TouchD.Add(myOut + theirOut);
            }
        }
    }

    /// <summary>自分の握っている武器の切っ先が、胸 <paramref name="chest"/> から向き <paramref name="face"/> へ出ている長さ [m]（武器が無ければ NaN）。</summary>
    private static float TipOut(in FighterSense sense, Vector3 chest, Vector3 face)
    {
        var w = sense.SelfWeapon;
        if (!w.Held || w.Blade.LengthSquared() < 1e-6f)
        {
            return float.NaN;
        }

        var tip = w.Grip + (w.Blade * w.Reach);
        return Vector3.Dot(tip - chest, face);
    }

    private static float Q(List<float> xs, float q)
    {
        if (xs.Count == 0)
        {
            return float.NaN;
        }

        var sorted = xs.Order().ToList();
        return sorted[(int)MathF.Min(sorted.Count - 1, MathF.Floor(q * sorted.Count))];
    }
}
