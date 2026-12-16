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

    /// <summary>技の表を作る腕の長さ [m]（基準の体）。</summary>
    private const float ArmReach = 0.58f;

    public static int Run(Options o)
    {
        var weapon = Enum.Parse<WeaponKind>(o.Get("weapon") ?? "Katana", ignoreCase: true);
        var seed = o.Int("seed", 1);
        var style = WeaponCatalog.Textbook(weapon);
        var lunge = (style.Lunge ?? new SwordLunge()) with { Landing = o.Float("landing", (style.Lunge ?? new SwordLunge()).Landing), Reach = o.Float("reach", (style.Lunge ?? new SwordLunge()).Reach) };
        var techniques = FormSwordsman.Techniques(weapon, ArmReach, style.InnerMinReach ?? style.MinReach, style.Forms); // 試合と同じ: 近間の技も含め、教科書の型の差分（Forms の Reach など）を掛けた表
        if (o.Get("forms") == "list")
        {
            foreach (var t in techniques)
            {
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{t.Name} {t.Range:0.000} strikes {string.Join(",", t.Motion.Strikes ?? [])}"));
            }

            return 0;
        }

        var names = o.List("forms", [.. techniques.Select(t => t.Name).Take(7)]);
        var c = CultureInfo.InvariantCulture;
        if (o.Get("sweep") is { } sweep)
        {
            return Sweep(o, weapon, techniques, names, sweep, seed);
        }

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

    /// <summary>
    /// 間合いの掃き（docs/plans/SWORD_LUNGE_PLAN.md §9）: 技ごとに、始める胸の距離 <paramref name="sweep"/>（"から,まで,刻み" [m]）のそれぞれで、
    /// 歩いてちょうどその距離へ詰めて（exact）1 回打ち、最初の打ちの物打ちが斬った瞬間の胸と胸の距離を集める（押し離れてからの斬りは除く）。
    /// その削れで重みをつけた中央値（物打ちが的を通る距離）と、表が言う最初の打ちの距離（<see cref="StrikeDrill.ReachOf"/> ＋ 教科書の型の差分 <see cref="FormTune.Reach"/>）の差を、
    /// 型の差分の Reach に足す値として出す。表が物打ちの斬る距離になれば、踏み込みの <see cref="SwordLunge.Reach"/> は体の踏み込みの距離 1 つで済む。
    /// </summary>
    private static int Sweep(Options o, WeaponKind weapon, IReadOnlyList<MotionTechnique> techniques, IReadOnlyList<string> names, string sweep, int seed)
    {
        var c = CultureInfo.InvariantCulture;
        var parts = sweep.Split(',').Select(x => float.Parse(x, c)).ToArray();
        if (parts.Length != 3 || parts[2] <= 0f || parts[1] < parts[0])
        {
            throw new ArgumentException("--sweep は \"から,まで,刻み\" [m]（例: 0.6,1.3,0.05）。");
        }

        var distances = Enumerable.Range(0, (int)MathF.Round((parts[1] - parts[0]) / parts[2]) + 1).Select(i => parts[0] + (i * parts[2])).ToArray();
        var sb = new StringBuilder();
        sb.AppendLine(string.Create(c, $"# 間合いの掃き（{weapon}、種 {seed}、PhysicsVersion {Fighter.PhysicsVersion}・LogicVersion {BoxerBot.LogicVersion}）"));
        sb.AppendLine();
        sb.AppendLine("各列 = その胸の距離から歩いて打ったときの物打ちの削れ。表 = 表が言う最初の打ちの物打ちが届く胸の距離。始めの中央 = 設定した始めの距離（各列）の、物打ちの削れで重みをつけた中央値（参考。押し離れも含む）。斬った時の中央 = 物打ちが斬った瞬間の胸と胸の距離の、削れで重みをつけた中央値。詰めた = 始めから斬った時までに縮んだ距離の中央値。差 = 斬った時の中央 − 表。書く Reach = 今の教科書の Forms.<技>.Reach + 差（最初の打ちの物打ちが斬れた距離へ表を寄せる。物打ちで 1 つも斬れなければ NaN で、書かない）。最初の打ちの斬りだけ数え、始めより 0.05 m を越えて遠くで斬った分（体どうしが当たって押し離れてからの斬り）は中央値から除く。");
        sb.AppendLine();
        sb.AppendLine("| 技 | 表 | " + string.Join(" | ", distances.Select(d => d.ToString("0.00", c))) + " | 始めの中央 | 斬った時の中央 | 詰めた | 差 | 書く Reach |");
        sb.AppendLine("|---|---|" + string.Concat(distances.Select(_ => "---|")) + "---|---|---|---|---|");
        foreach (var name in names)
        {
            var technique = techniques.FirstOrDefault(t => t.Name == name) ?? throw new ArgumentException($"技 '{name}' は {weapon} にありません。");
            var cells = new int[distances.Length];
            var all = new List<(float Distance, float Closure, int Cells)>[distances.Length];
            Parallel.For(0, distances.Length, new ParallelOptions { MaxDegreeOfParallelism = o.Int("threads", 4) }, i =>
            {
                var r = RunOne(weapon, technique with { Range = distances[i] }, null, seed, exact: true);
                cells[i] = r.Monouchi;
                all[i] = [.. r.Cuts];
            });
            // 押し合って間が開いてから斬った分（始めより遠くで斬った）は、打ちが前へ届いた距離ではないので除く（近すぎる始めの距離では体どうしが当たって離れる）。
            // 0.05 m は胸の位置の揺れ（構えの息・足の踏み直し）より大きく、押し離れ（0.7〜0.8 m）よりずっと小さい幅（`--pushed` で変えられる）
            var flat = all.SelectMany(x => x).Where(x => x.Closure >= -o.Float("pushed", 0.05f)).ToList();
            var cutAt = WeightedMedian(flat.Select(x => (x.Distance, x.Cells)));
            var closure = WeightedMedian(flat.Select(x => (x.Closure, x.Cells)));
            var startAt = WeightedMedian(distances.Select((x, i) => (x, cells[i])));
            // 表が言う最初の打ちの物打ちの届く胸の距離: 表の間合い + （最初の打ちの届き − 技の落ちる所）× 腕（SwordsmanBot.ChoosePlan と同じずらし）
            var table = technique.Range + ((MotionAim.Curve(technique, ArmReach).Strikes[0].Reach - MotionAim.Landing(technique, ArmReach).Point.Z) * ArmReach);
            var tune = WeaponCatalog.Textbook(weapon).Forms?.GetValueOrDefault(name)?.Reach ?? 0f;
            sb.AppendLine(string.Create(c, $"| {name} | {table:0.000} | {string.Join(" | ", cells)} | {startAt:0.00} | {cutAt:0.000} | {closure:+0.00;-0.00} | {cutAt - table:+0.000;-0.000} | {tune + cutAt - table:+0.000;-0.000} |"));
            Console.WriteLine(string.Create(c, $"[{name}] table {table:0.000} start-median {startAt:0.00} cut-median {cutAt:0.000} closure {closure:0.00} write {tune + cutAt - table:+0.000} cells {string.Join(",", cells)}"));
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

    /// <summary>重みをつけた中央値（小さい方から重みを足して和の半分に届いた所の値）。重みが無ければ NaN。</summary>
    private static float WeightedMedian(IEnumerable<(float Value, int Weight)> items)
    {
        var sorted = items.Where(x => x.Weight > 0).OrderBy(x => x.Value).ToList();
        var total = sorted.Sum(x => x.Weight);
        var run = 0;
        foreach (var (value, weight) in sorted)
        {
            run += weight;
            if (run * 2 >= total)
            {
                return value;
            }
        }

        return float.NaN;
    }

    private readonly record struct Result(float Range, float Launch, float Share, float Released, float Peak, float Miss, int Monouchi, int Lost, IReadOnlyList<(float Distance, float Closure, int Cells)> Cuts);

    private static Result RunOne(WeaponKind weapon, MotionTechnique technique, SwordLunge? lunge, int seed, Action<BoxingGame, float, bool>? afterStep = null, bool exact = false)
    {
        // 始めは間合いの際（相手の剣先と触れる所）で構えて待ち、そこから狙う。相手は同じ武器を構えて立つだけ（打たない・守らない）。
        var twoHanded = weapon is not (WeaponKind.IronSword or WeaponKind.WoodenClub);
        var feet = WeaponCatalog.Textbook(weapon).Feet; // 構えの足は教科書のまま（刀は右足が前）
        var bot = new SwordsmanBot([technique], FormSwordsman.Guard(weapon), seed, SwordStance.Rate, rest: 1000f, exact: exact) { Lunge = lunge, StartRest = 2f, Feet = feet }; // 歩く: 踏み込み無し（今までの、遠間で構えて技の間合いへ歩いて詰める）
        var target = new SwordsmanBot([technique], FormSwordsman.Guard(weapon), seed, SwordStance.Rate) { Passive = true, Feet = feet };
        using var game = new BoxingGame(seed: seed, corners: new BoxingCorners("stand", _ => target, _ => bot, CpuWeapon: weapon, PlayerWeapon: weapon,
            CpuTwoHanded: twoHanded, PlayerTwoHanded: twoHanded));
        var victim = game.Cpu.Voxels!;
        var before = victim.Parts.Sum(p => p.Body.Grid.FilledCount);
        var sword = game.WeaponOf(game.Player)!;
        var guardX = Weapon.GripOf(sword.Kind).X + 0.0338f;
        var tipX = Weapon.TipOf(sword.Kind).X;
        var monouchi = 0;
        var cuts = new List<(float Distance, float Closure, int Cells)>();
        var startDistance = 0f;
        var firstUntil = float.MaxValue;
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
                startDistance = d;
                strikeAt = current.Motion.Strikes is { Count: > 0 } s ? t + (s[0] / SwordStance.Rate) : float.NaN;
                // 最初の打ちの斬りだけ数える（続く打ちは最初の打ちとの中ほどから。表の間合いは最初の打ちで合わせ、続く打ちは同じだけずれる）
                firstUntil = current.Motion.Strikes is { Count: > 1 } k ? t + ((k[0] + k[1]) * 0.5f / SwordStance.Rate) : float.MaxValue;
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
                if ((along - guardX) / (tipX - guardX) >= 0.6f && t < firstUntil)
                {
                    monouchi += cut.RemovedB.Count;
                    cuts.Add((d, startDistance - d, cut.RemovedB.Count));
                }
            }
        }

        var lost = before - victim.Parts.Sum(p => p.Body.Grid.FilledCount);
        return new Result(bot.UsedRange.FirstOrDefault(), bot.UsedAt.FirstOrDefault(), bot.UsedLunge.FirstOrDefault(), charge0 - minCharge, peak, miss, monouchi, lost, cuts);
    }
}
