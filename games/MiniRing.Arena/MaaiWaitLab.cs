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
        public List<float> LungeD { get; } = [];
        public List<float> LungeShare { get; } = [];
        public List<float> LungePeak { get; } = [];
        public List<float> Edge { get; } = [];
        public int LungeSteps { get; set; }
        public float Peak { get; set; } = -1f;
        public float Charge { get; set; }
        public float MinCharge { get; set; }
        public List<float> StrikeMiss { get; } = [];
        public List<float> WalkMiss { get; } = [];
        public bool WalkPending { get; set; }
        /// <summary>最初の打ちの型の時刻 [s]（録った時刻）。負なら待っていない。型の時計（遅れ・振りかぶりながら詰める間の遅れも入る）がここへ来た歩で余りを測る。</summary>
        public float StrikeAt { get; set; } = -1f;

        /// <summary>踏み込みの技を出し、まだ脚のバネを放ち始めていない。</summary>
        public bool LungeArmed { get; set; }
        public float StrikeRange { get; set; }
    }

    private static bool Verbose;

    public static int Run(Options o)
    {
        Verbose = o.Get("verbose") is "1";
        var chars = o.List("chars", ["jin", "konrad"]).Select(id => CharacterRoster.Find(id) ?? CharacterRoster.LoadFile(id)).ToList();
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
        sb2.AppendLine("| 選手 | 待つ距離 中央 (P10〜P90) | 剣先の出 中央 | 剣先が触れる距離 中央 | ボットの際の読み 中央 | 打ち出し 回 | 打ち出しの距離 中央 (P10〜P90) | 差 中央 |");
        sb2.AppendLine("|---|---|---|---|---|---|---|---|");
        foreach (var s in sides.Values)
        {
            sb2.AppendLine(string.Create(c, $"| {s.Id} | {Q(s.WaitD, 0.5f):0.00} ({Q(s.WaitD, 0.1f):0.00}〜{Q(s.WaitD, 0.9f):0.00}) | {Q(s.TipOut, 0.5f):0.00} | {Q(s.TouchD, 0.5f):0.00} | {Q(s.Edge, 0.5f):0.00} | {s.LaunchD.Count} | {Q(s.LaunchD, 0.5f):0.00} ({Q(s.LaunchD, 0.1f):0.00}〜{Q(s.LaunchD, 0.9f):0.00}) | {Q(s.LaunchGap, 0.5f):+0.00;-0.00} |"));
        }

        sb2.AppendLine();
        sb2.AppendLine("踏み込み（脚のバネを放って打ち出した技）: 割合 = 放った脚のバネの割合、最高速 = 脚のバネを放ち始めてから 0.6 秒の重心の水平の速さの最大 [m/s]（振りかぶりながら詰める間は数えない）。");
        sb2.AppendLine();
        sb2.AppendLine("打ちの時の余り = 型の時計（体の遅れ・振りかぶりながら詰める間の遅れを含む）が最初の打ちの時刻へ来た歩の距離 − その技の間合い（正 = 届かない側、負 = 近すぎ）。");
        sb2.AppendLine();
        sb2.AppendLine("| 選手 | 踏み込み 回 / 打ち出し | 踏み込みの打ち出しの距離 中央 (P10〜P90) | 割合 中央 | 最高速 中央 (P10〜P90) | 打ちの時の余り 中央 (P10〜P90) | 歩いて出した技の打ちの時の余り 中央 (回) |");
        sb2.AppendLine("|---|---|---|---|---|---|---|");
        foreach (var s in sides.Values)
        {
            sb2.AppendLine(string.Create(c, $"| {s.Id} | {s.LungeD.Count} / {s.LaunchD.Count} | {Q(s.LungeD, 0.5f):0.00} ({Q(s.LungeD, 0.1f):0.00}〜{Q(s.LungeD, 0.9f):0.00}) | {Q(s.LungeShare, 0.5f):0.00} | {Q(s.LungePeak, 0.5f):0.00} ({Q(s.LungePeak, 0.1f):0.00}〜{Q(s.LungePeak, 0.9f):0.00}) | {Q(s.StrikeMiss, 0.5f):+0.00;-0.00} ({Q(s.StrikeMiss, 0.1f):+0.00;-0.00}〜{Q(s.StrikeMiss, 0.9f):+0.00;-0.00}) | {Q(s.WalkMiss, 0.5f):+0.00;-0.00} ({s.WalkMiss.Count}) |"));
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

        if (side.LungeSteps > 0)
        {
            var v = self.CenterOfMassVelocity;
            side.MinCharge = MathF.Min(side.MinCharge, self.StepCharge);
            side.Peak = MathF.Max(side.Peak, MathF.Sqrt((v.X * v.X) + (v.Z * v.Z)));
            if (--side.LungeSteps == 0)
            {
                side.LungePeak.Add(side.Peak);
                if (Verbose)
                {
                    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  lunge {side.Id} d0={side.LungeD[^1]:0.00} share={side.LungeShare[^1]:0.00} charge0={side.Charge:0.00} min={side.MinCharge:0.00} abandoned={(bot.Current is null ? 1 : 0)} peak={side.Peak:0.00} d={d:0.00} {self.State}"));
                }
            }
        }

        if (side.LungeArmed && bot.IsLunging)
        {
            // 脚のバネを放ち始めた歩から 0.6 秒の重心の最高速（振りかぶりながら詰める間は数えない）。
            side.LungeArmed = false;
            side.LungeSteps = (int)(0.6f / MaaiLab.StepDt);
            side.Peak = 0f;
            side.Charge = self.StepCharge;
            side.MinCharge = self.StepCharge;
        }

        if (side.StrikeAt >= 0f && bot.Current is { } running && running.Motion.Duration > 0f && bot.TechniqueProgress * running.Motion.Duration >= side.StrikeAt)
        {
            (side.WalkPending ? side.WalkMiss : side.StrikeMiss).Add(d - side.StrikeRange);
            if (Verbose)
            {
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  strike {side.Id} {running.Name} launch d={side.LaunchD[^1]:0.00} strike d={d:0.00} range={side.StrikeRange:0.00} miss={d - side.StrikeRange:+0.00;-0.00} lunge={(side.WalkPending ? 0 : 1)}"));
            }

            side.StrikeAt = -1f;
        }
        else if (side.StrikeAt >= 0f && bot.Current is null)
        {
            side.StrikeAt = -1f; // 最初の打ちの前に技を捨てた
        }

        if (bot.Used.Count > side.LastUsed)
        {
            side.LastUsed = bot.Used.Count;
            if (bot.UsedLunge[^1] <= 0f && bot.Current?.Motion.Strikes is { Count: > 0 } walkStrikes)
            {
                side.StrikeAt = walkStrikes[0];
                side.StrikeRange = bot.UsedRange[^1];
                side.WalkPending = true;
            }

            if (bot.UsedLunge[^1] > 0f)
            {
                side.WalkPending = false;
                side.LungeD.Add(d);
                side.LungeShare.Add(bot.UsedLunge[^1]);
                side.LungeArmed = true;
                side.LungeSteps = 0;
                if (bot.Current?.Motion.Strikes is { Count: > 0 } strikes)
                {
                    side.StrikeAt = strikes[0];
                    side.StrikeRange = bot.UsedRange[^1];
                }
            }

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
            if (bot.Edge > 0f)
            {
                side.Edge.Add(bot.Edge);
            }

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
