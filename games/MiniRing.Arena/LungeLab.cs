using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Arena;

/// <summary>
/// 踏み込みの打ちのドリル（docs/plans/SWORD_LUNGE_PLAN.md 段 3・4）: 赤に武器の技を 1 つだけ持たせ、その場で構えて立つ青へ、
/// 歩いて技の間合いへ詰めて打つ（踏み込み無し）・踏み込みで届く所まで詰めて止まり、脚のバネの踏み込みで打つ、の 2 通りで 1 回ずつ出させ、
/// 打ち出しの距離・重心の最高速・放った脚のバネ・最初の打ちの時刻の距離（間合いとの差）・物打ちで斬った量を比べる。試合を変えない（読むだけ）。
/// </summary>
internal static class LungeLab
{
    private const float Dt = 1f / 240f;

    public static int Run(Options o)
    {
        var weapon = Enum.Parse<WeaponKind>(o.Get("weapon") ?? "Katana", ignoreCase: true);
        var seed = o.Int("seed", 1);
        var style = WeaponCatalog.Textbook(weapon);
        var lunge = (style.Lunge ?? new SwordLunge()) with { Landing = o.Float("landing", (style.Lunge ?? new SwordLunge()).Landing), Reach = o.Float("reach", (style.Lunge ?? new SwordLunge()).Reach) };
        var techniques = FormSwordsman.Techniques(weapon, 0.58f);
        var names = o.List("forms", [.. techniques.Select(t => t.Name).Take(7)]);
        var c = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine(string.Create(c, $"# 踏み込みの打ちのドリル（{weapon}、種 {seed}、Reach {lunge.Reach:0.00} 腕・Landing {lunge.Landing:0.00} s・Ready {lunge.Ready:0.00} s、PhysicsVersion {Fighter.PhysicsVersion}・LogicVersion {BoxerBot.LogicVersion}）"));
        sb.AppendLine();
        sb.AppendLine("出し方: 歩く = 技の間合いへ歩いて詰めて打つ、踏み込む = 踏み込みで届く所で止まり、脚のバネを放って打つ。打ちの余り = 最初の打ちの時刻の胸と胸の距離 − 技の間合い。物打ち = 物打ちで斬ったボクセル。");
        sb.AppendLine();
        sb.AppendLine("| 技 | 出し方 | 間合い | 打ち出しの距離 | 割合 | 放ったバネ | 重心の最高速 [m/s] | 打ちの余り | 物打ち | 失わせた |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
        foreach (var name in names)
        {
            var technique = techniques.FirstOrDefault(t => t.Name == name) ?? throw new ArgumentException($"技 '{name}' は {weapon} にありません。");
            foreach (var withLunge in new[] { false, true })
            {
                var r = RunOne(weapon, technique, withLunge ? lunge : null, seed);
                sb.AppendLine(string.Create(c, $"| {name} | {(withLunge ? "踏み込む" : "歩く")} | {r.Range:0.00} | {r.Launch:0.00} | {r.Share:0.00} | {r.Released:0.00} | {r.Peak:0.00} | {r.Miss:+0.00;-0.00} | {r.Monouchi} | {r.Lost} |"));
                Console.WriteLine($"[{name} {(withLunge ? "lunge" : "walk")}] done");
            }
        }

        if (o.Get("video") is { } video)
        {
            var shots = new List<SwingVideo.Shot>();
            foreach (var name in names)
            {
                var technique = techniques.First(t => t.Name == name);
                foreach (var withLunge in new[] { false, true })
                {
                    shots.Add(new SwingVideo.Shot(withLunge ? "間合いの際から踏み込んで打つ" : "歩いて詰めて打つ（今まで）", $"{weapon} {name}",
                        withLunge ? string.Create(c, $"剣先の触れる所で待ち、踏み込みで届く所から脚のバネを放つ（打ちは前足の着地の頃）") : "遠間で構えて技の間合いへ歩いて詰める",
                        afterStep =>
                        {
                            var r = RunOne(weapon, technique, withLunge ? lunge : null, seed, afterStep);
                            return string.Create(c, $"launch {r.Launch:0.00} peak {r.Peak:0.00} miss {r.Miss:+0.00;-0.00} lost {r.Lost}");
                        }));
                }
            }

            new SwingVideo(1280, 720, 30, o.Float("slow", 4f, min: 1f)).Make(shots, video, Console.Out);
        }

        var text = sb.ToString();
        Console.WriteLine(text);
        if (o.Get("out") is { } path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, text, Encoding.UTF8);
        }

        return 0;
    }

    private readonly record struct Result(float Range, float Launch, float Share, float Released, float Peak, float Miss, int Monouchi, int Lost);

    private static Result RunOne(WeaponKind weapon, MotionTechnique technique, SwordLunge? lunge, int seed, Action<BoxingGame, float, bool>? afterStep = null)
    {
        // 始めは間合いの際（相手の剣先と触れる所）で構えて待ち、そこから狙う。相手は同じ武器を構えて立つだけ（打たない・守らない）。
        var twoHanded = weapon is not (WeaponKind.IronSword or WeaponKind.WoodenClub);
        var feet = WeaponCatalog.Textbook(weapon).Feet; // 構えの足は教科書のまま（刀は右足が前）
        var bot = new SwordsmanBot([technique], FormSwordsman.Guard(weapon), seed, SwordStance.Rate, rest: 1000f) { Lunge = lunge, StartRest = 2f, Feet = feet }; // 歩く: 踏み込み無し（今までの、遠間で構えて技の間合いへ歩いて詰める）
        var target = new SwordsmanBot([technique], FormSwordsman.Guard(weapon), seed, SwordStance.Rate) { Passive = true, Feet = feet };
        using var game = new BoxingGame(seed: seed, corners: new BoxingCorners("stand", _ => target, _ => bot, CpuWeapon: weapon, PlayerWeapon: weapon,
            CpuTwoHanded: twoHanded, PlayerTwoHanded: twoHanded));
        var victim = game.Cpu.Voxels!;
        var before = victim.Parts.Sum(p => p.Body.Grid.FilledCount);
        var sword = game.WeaponOf(game.Player)!;
        var guardX = Weapon.GripOf(sword.Kind).X + 0.0338f;
        var tipX = Weapon.TipOf(sword.Kind).X;
        var monouchi = 0;
        var started = -1f;
        var finished = float.MaxValue;
        var peak = 0f;
        var charge0 = 0f;
        var minCharge = 1f;
        var miss = float.NaN;
        var strikeAt = float.NaN;
        for (var t = 0f; t < 10f && t < finished + 0.5f; t += Dt)
        {
            game.Step(default, Dt);
            afterStep?.Invoke(game, t, bot.Current is not null);
            var toOpponent = game.Cpu.ChestPosition - game.Player.ChestPosition;
            toOpponent.Y = 0f;
            var d = toOpponent.Length();
            if (bot.Current is { } current && started < 0f)
            {
                started = t;
                charge0 = game.Player.StepCharge;
                strikeAt = current.Motion.Strikes is { Count: > 0 } s ? t + (s[0] / SwordStance.Rate) : float.NaN;
            }
            else if (bot.Current is null && started >= 0f && finished == float.MaxValue)
            {
                finished = t;
            }

            if (started >= 0f && t - started < 0.8f)
            {
                var v = game.Player.CenterOfMassVelocity;
                peak = MathF.Max(peak, Vector3.Dot(v, toOpponent / MathF.Max(1e-4f, d)));
                minCharge = MathF.Min(minCharge, game.Player.StepCharge);
            }

            if (float.IsNaN(miss) && t >= strikeAt)
            {
                miss = d - bot.UsedRange[0];
            }

            foreach (var cut in game.RecentCuts.Where(c => c.A == sword.Body && c.RemovedB.Count > 0 && victim.Parts.Any(p => p.Body == c.B)))
            {
                var s = game.World.GetState(sword.Body.BodyId);
                var along = Vector3.Transform(cut.Point - s.Position, Quaternion.Conjugate(s.Orientation)).X;
                monouchi += (along - guardX) / (tipX - guardX) >= 0.6f ? cut.RemovedB.Count : 0;
            }
        }

        var lost = before - victim.Parts.Sum(p => p.Body.Grid.FilledCount);
        return new Result(bot.UsedRange.FirstOrDefault(), bot.UsedAt.FirstOrDefault(), bot.UsedLunge.FirstOrDefault(), charge0 - minCharge, peak, miss, monouchi, lost);
    }
}
