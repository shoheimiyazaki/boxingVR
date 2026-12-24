using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.Arena.MotionTools;

/// <summary>
/// <c>griproll</c>（握った武器が、手の中で柄の軸まわりに回っていないか、2026-12-23）: 試合（<c>--pairs daichi:jin,daichi@naginata:jin</c>）か技のドリル
/// （<c>--drill naginata,iron-staff</c>: 立つ相手へ技を 1 つずつ）を回し、武器の軸まわりの回りだけを 240 Hz で読む（読むだけ。試合は変えない）。
/// <list type="bullet">
/// <item>手に対する回り: 武器と前腕の角速度の差の、武器の軸の成分 [°/s]（二乗平均の根）と、それを握っている間ずっと積んだ角の幅 [°]（最大 − 最小）。</item>
/// <item>指令からのずれ: 武器の向きの指令（<see cref="HandCommand.Orientation"/>）と実際の向きの差のうち、軸まわりの分 [°]（中央値・95 %）。軸の向きのずれは別の列。</item>
/// </list>
/// 場面は、当たりの直後（自分の武器の当たりから 0.2 s）・技の最中・歩き（胸が 0.3 m/s より速い）・構え に分け、両手 / 右手だけ / 左手だけ（握っている手）も分ける。
/// </summary>
internal static class GripRollCommand
{
    public static readonly string[] OptionNames = ["pairs", "drill", "move", "seed", "bouts", "seconds", "parallel", "out", "tune"];

    private const float Dt = 1f / 240f, AfterHit = 0.2f, Walking = 0.3f, Degrees = 180f / MathF.PI;
    private static readonly string[] Phases = ["構え", "歩き", "技", "当たりの直後"];

    /// <summary>1 つの行（武器 × 場面 × 握っている手）に集めた標本。</summary>
    private sealed class Cell
    {
        public double SumSquare, SumCommand;
        public int Count;
        public List<float> RollError { get; } = [];
        public List<float> AxisError { get; } = [];
    }

    /// <summary>1 つの握りの続き（握る手の組が変わるまで）の、積んだ回り。</summary>
    private sealed class Meter(Fighter fighter)
    {
        public Fighter Fighter { get; } = fighter;
        public Dictionary<(int Phase, string Hands), Cell> Cells { get; } = [];
        public float[] Angle { get; } = new float[2];
        public float[] Low { get; } = new float[2];
        public float[] High { get; } = new float[2];
        public float[] Span { get; } = new float[2];
        public float SinceHit = 9f;
        public Quaternion? LastDesired;
    }

    public static int Run(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        var tuning = TuningOverride.Parse(o.Get("tune"));
        var seeds = Enumerable.Range(o.Int("seed", 1), o.Int("bouts", 2, min: 1)).ToList();
        var seconds = o.Float("seconds", 20f, min: 1f);
        var jobs = new List<(string Label, Action<Action<BoxingGame, float, bool?>> Play)>();
        foreach (var pair in o.List("pairs", []))
        {
            var (red, blue) = pair.Split(':') is [var a, var b] ? (WeaponExcitementLab.Named(a), WeaponExcitementLab.Named(b)) : throw new ArgumentException($"--pairs は 赤:青 です: {pair}");
            jobs.AddRange(seeds.Select(seed => (pair, (Action<Action<BoxingGame, float, bool?>>)(watch =>
            {
                using var game = new BoxingGame(tuning, seed: seed, corners: CharacterBout.For(red, blue, seed));
                for (var i = 0; i < seconds / Dt; i++)
                {
                    game.Step(default, Dt);
                    watch(game, i * Dt, null);
                }
            }))));
        }

        foreach (var (weapon, move) in WeaponMoveDrill.Jobs(o.List("drill", []), o.Get("move")))
        {
            jobs.AddRange(seeds.Select(seed => (weapon, (Action<Action<BoxingGame, float, bool?>>)(watch => WeaponMoveDrill.One(weapon, move, seed, (g, t, swinging) => watch(g, t, swinging), tuning)))));
        }

        if (jobs.Count == 0)
        {
            throw new ArgumentException("--pairs か --drill が要ります。");
        }

        var meters = new ConcurrentBag<(string Label, Meter Meter)>();
        Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = o.Int("parallel", 2, min: 1) }, job =>
        {
            Meter? meter = null;
            job.Play((game, _, swinging) => Sample(meter ??= new Meter(game.Player), game, swinging ?? Swinging(game.PlayerControl)));
            meters.Add((job.Label, meter!));
        });

        var text = Report(meters, $"griproll {(o.Get("pairs") is null ? "技のドリル" : $"試合 {seconds:0} 秒")}・種 {seeds[0]}〜{seeds[^1]}{(o.Get("tune") is { } t ? $"・--tune {t}" : "")}（{PhysicsVersions.Label}・判断 {BoxerBot.LogicVersion}）");
        Console.Write(text);
        if (o.Get("out") is { } path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, text);
        }

        return 0;
    }

    private static bool Swinging(object? control) => (control is DisarmedFallback d ? d.Armed : control) is SwordsmanBot { Current: not null };

    private static void Sample(Meter m, BoxingGame game, bool swinging)
    {
        var fighter = m.Fighter;
        m.SinceHit = game.WeaponHits.Any(h => h.Attacker == fighter) ? 0f : m.SinceHit + Dt;
        if (game.WeaponOf(fighter) is not { } weapon || fighter.State != FighterState.Standing)
        {
            m.LastDesired = null;
            return;
        }

        var hands = string.Concat(new[] { Hand.Right, Hand.Left }.Where(h => fighter.GripsWeapon(h)).Select(h => h == Hand.Right ? "右" : "左"));
        if (hands.Length == 0)
        {
            Array.Clear(m.Angle);
            Array.Clear(m.Low);
            Array.Clear(m.High); // 握り直したら数え直す
            return;
        }

        var body = game.World.GetState(weapon.Body.BodyId);
        var axis = Vector3.Transform(Vector3.UnitX, body.Orientation);
        var chest = game.World.GetState(fighter.Parts.Chest).LinearVelocity;
        var phase = m.SinceHit < AfterHit ? 3 : swinging ? 2 : new Vector2(chest.X, chest.Z).Length() > Walking ? 1 : 0;
        if (!m.Cells.TryGetValue((phase, hands), out var cell))
        {
            m.Cells[(phase, hands)] = cell = new Cell();
        }

        foreach (var hand in new[] { Hand.Left, Hand.Right })
        {
            var i = (int)hand;
            if (!fighter.GripsWeapon(hand))
            {
                (m.Angle[i], m.Low[i], m.High[i]) = (0f, 0f, 0f); // 握り直したら数え直す
                continue;
            }

            var rate = Vector3.Dot(body.AngularVelocity - fighter.ForearmSpin(hand), axis);
            cell.SumSquare += rate * rate;
            cell.Count++;
            m.Angle[i] += rate * Dt;
            (m.Low[i], m.High[i]) = (MathF.Min(m.Low[i], m.Angle[i]), MathF.Max(m.High[i], m.Angle[i]));
            m.Span[i] = MathF.Max(m.Span[i], m.High[i] - m.Low[i]);
        }

        if (fighter.LastCommand.For(Hand.Right).Orientation is { } local)
        {
            var desired = Quaternion.Concatenate(local, Quaternion.CreateFromAxisAngle(Vector3.UnitY, fighter.Frame.YawRadians));
            var (roll, swing) = Error(body.Orientation, desired);
            cell.RollError.Add(MathF.Abs(roll) * Degrees);
            cell.AxisError.Add(swing * Degrees);
            if (m.LastDesired is { } last)
            {
                var step = Error(last, desired).Roll / Dt; // 指令そのものの、軸まわりに回る速さ
                cell.SumCommand += step * step;
            }

            m.LastDesired = desired;
        }
        else
        {
            m.LastDesired = null;
        }
    }

    /// <summary>向き <paramref name="actual"/> から <paramref name="desired"/> への差を、武器の軸（ローカル X）まわりの分（符号つき）と、軸の向きの差に分ける [rad]。</summary>
    internal static (float Roll, float Axis) Error(Quaternion actual, Quaternion desired)
    {
        var q = Quaternion.Concatenate(desired, Quaternion.Conjugate(actual)); // actual のローカルで見た差
        if (q.W < 0f)
        {
            q = Quaternion.Negate(q);
        }

        var axis = MathF.Acos(Math.Clamp(Vector3.Transform(Vector3.UnitX, q).X, -1f, 1f));
        return (2f * MathF.Atan2(q.X, q.W) is var r && r > MathF.PI ? r - (2f * MathF.PI) : r, axis);
    }

    private static string Report(IEnumerable<(string Label, Meter Meter)> meters, string title)
    {
        var sb = new StringBuilder();
        sb.AppendLine(title).AppendLine();
        sb.AppendLine("| 武器・組 | 場面 | 握る手 | 秒 | 手に対する回り [°/s, rms] | 指令の回り [°/s, rms] | 軸まわりのずれ 中央値 / 95 % [°] | 軸の向きのずれ 中央値 / 95 % [°] |");
        sb.AppendLine("|---|---|---|---:|---:|---:|---:|---:|");
        var groups = meters.GroupBy(m => m.Label).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
        foreach (var g in groups)
        {
            foreach (var key in g.SelectMany(m => m.Meter.Cells.Keys).Distinct().OrderBy(k => k.Hands.Length).ThenBy(k => k.Hands, StringComparer.Ordinal).ThenBy(k => k.Phase))
            {
                var cells = g.Select(m => m.Meter.Cells.GetValueOrDefault(key)).OfType<Cell>().ToList();
                var count = cells.Sum(c => c.Count);
                var (roll, axis) = (cells.SelectMany(c => c.RollError).Order().ToList(), cells.SelectMany(c => c.AxisError).Order().ToList());
                sb.AppendLine(CultureInfo.InvariantCulture,
                    $"| {g.Key} | {Phases[key.Phase]} | {(key.Hands.Length > 1 ? "両手" : key.Hands + "手だけ")} | {count * Dt / key.Hands.Length:0.0} | {Math.Sqrt(cells.Sum(c => c.SumSquare) / count) * Degrees:0} | {Math.Sqrt(cells.Sum(c => c.SumCommand) / Math.Max(1, roll.Count)) * Degrees:0} | {At(roll, .5f):0} / {At(roll, .95f):0} | {At(axis, .5f):0} / {At(axis, .95f):0} |");
            }
        }

        sb.AppendLine().AppendLine("握っている間に、手（前腕）に対して軸まわりに回った角の幅（1 本の試し・試合ごとの最大の、中央値 / 最大 [°]）").AppendLine();
        sb.AppendLine("| 武器・組 | 右手 | 左手 |").AppendLine("|---|---:|---:|");
        foreach (var g in groups)
        {
            string Turned(Hand hand) => g.Select(m => m.Meter.Span[(int)hand] * Degrees).Order().ToList() is var s ? string.Create(CultureInfo.InvariantCulture, $"{At(s, .5f):0} / {s[^1]:0}") : "";
            sb.AppendLine(CultureInfo.InvariantCulture, $"| {g.Key} | {Turned(Hand.Right)} | {Turned(Hand.Left)} |");
        }

        return sb.ToString();
    }

    private static float At(List<float> sorted, float share) => sorted.Count == 0 ? float.NaN : sorted[Math.Min(sorted.Count - 1, (int)(share * sorted.Count))];
}
