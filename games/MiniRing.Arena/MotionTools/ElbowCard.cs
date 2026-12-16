using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Characters;

namespace MiniRing.Arena.MotionTools;

/// <summary>
/// elbowcard（2026-12-16、刀を体の近くに置いたときの肘の向き）: 名簿のキャラ同士の試合（<see cref="CharacterBout.For"/>、rosterleague と同じ組み立て）を回し、
/// 柄を握っている手ごとに、肘がどちらを向いているかを毎歩測る。読むだけで試合を変えない。
/// <list type="bullet">
/// <item>肘の向き θ: 肩 → 拳の線の周りで、肘が自然な向き（腕の IK の既定の極: 肩から下・外・やや後ろを線に垂直へ落とした向き）からどれだけ回っているか [°]。
/// 正 = 体の中心の側へ（肘が内へ入る）、負 = 外・上へ（肘を張る）。外・内は両肩の中点から握る手の側の肩への向き（水平）。自然な向きは Tuck 0 の極で決め打ちにしている
/// （脇を締める指令 Tuck のある間は、体の使う極と少しずれる）。手が体の前を横切ると内・外の区別があいまいになる。</item>
/// <item>内へ曲がる: θ &gt; <see cref="InwardDegrees"/>。外へ張る: θ &lt; −<see cref="InwardDegrees"/>。</item>
/// <item>手の近さ: 拳と胸の中心（両肩の中点）の距離を腕の長さで割った値（1 = 腕を伸ばしきった長さ）。</item>
/// </list>
/// </summary>
internal static class ElbowCard
{
    public static readonly string[] OptionNames = ["red", "blue", "seeds", "seconds", "out"];

    /// <summary>肘が体の内へ向いたとみなす角 [°]（下から内へ）。</summary>
    public const float InwardDegrees = 45f;


    private const float Dt = 1f / 60f;

    internal readonly record struct Sample(int Seed, float Time, string Who, Hand Hand, float Theta, float Near);

    /// <summary>手 <paramref name="hand"/> の肘の向き θ [°]（上の定義）。</summary>
    internal static float Theta(Fighter f, Hand hand)
    {
        var shoulder = f.ShoulderPosition(hand);
        var other = f.ShoulderPosition(hand == Hand.Left ? Hand.Right : Hand.Left);
        var line = f.GloveCenter(hand) - shoulder;
        var d = line.LengthSquared() > 1e-8f ? Vector3.Normalize(line) : Vector3.UnitZ;
        var outward = (shoulder - other) with { Y = 0f };
        outward = outward.LengthSquared() > 1e-8f ? Vector3.Normalize(outward) : Vector3.UnitX;
        // 自然な肘の向き = 腕の IK の既定の極（肩から下・外・やや後ろ: Fighter.Arm.Pole の Tuck 0）を、肩 → 拳の線に垂直へ落とした向き。
        var natural = -Vector3.UnitY + (0.6f * outward) - (0.3f * f.Frame.Forward);
        var e1 = natural - (d * Vector3.Dot(natural, d));
        if (e1.LengthSquared() < 1e-8f)
        {
            return 0f;
        }

        e1 = Vector3.Normalize(e1);
        var e2 = Vector3.Cross(d, e1);
        if (Vector3.Dot(e2, -outward) < 0f)
        {
            e2 = -e2; // 正 = 体の中心の側へ回る
        }

        var off = f.ElbowPosition(hand) - shoulder;
        off -= d * Vector3.Dot(off, d);
        return MathF.Atan2(Vector3.Dot(off, e2), Vector3.Dot(off, e1)) * 180f / MathF.PI;
    }

    /// <summary>拳と胸の中心（両肩の中点）の距離を腕の長さで割った値。</summary>
    internal static float Near(Fighter f, Hand hand)
    {
        var mid = 0.5f * (f.ShoulderPosition(Hand.Left) + f.ShoulderPosition(Hand.Right));
        return Vector3.Distance(f.GloveCenter(hand), mid) / MathF.Max(1e-3f, f.ArmReach);
    }

    internal static bool Grips(Fighter f, Hand hand) => !f.WearsGlove(hand) && f.WristAngles(hand) is not null;

    public static int Run(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        var red = CharacterRoster.Get(o.Get("red") ?? "jin");
        var blue = CharacterRoster.Get(o.Get("blue") ?? "jin");
        var seeds = (o.Get("seeds") ?? "3").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        var seconds = float.Parse(o.Get("seconds") ?? "25", CultureInfo.InvariantCulture);
        var outPath = o.Get("out") ?? "media_tmp/motion/elbowcard";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);

        List<Sample> samples = [];
        foreach (var seed in seeds)
        {
            using var game = new BoxingGame(seed: seed, corners: CharacterBout.For(red, blue, seed, referee: false));
            for (var t = 0f; t < seconds && !game.MatchOver; t += Dt)
            {
                game.Step(default, Dt);
                foreach (var (f, who) in new[] { (game.Player, "red:" + red.Id), (game.Cpu, "blue:" + blue.Id) })
                {
                    if (f.State != FighterState.Standing)
                    {
                        continue;
                    }

                    foreach (var hand in new[] { Hand.Left, Hand.Right })
                    {
                        if (Grips(f, hand))
                        {
                            samples.Add(new Sample(seed, t, who, hand, Theta(f, hand), Near(f, hand)));
                        }
                    }
                }
            }
        }

        var c = CultureInfo.InvariantCulture;
        var summary = new StringBuilder();
        summary.AppendLine(string.Create(c, $"# elbowcard {red.Id} vs {blue.Id} seeds {string.Join(",", seeds)} {seconds:0} s | physics {Fighter.BodyVersion} logic {MiniRing.Bots.BoxerBot.LogicVersion}"));
        summary.AppendLine(c, $"who\thand\tsamples\tinward share (θ>{InwardDegrees:0})\toutward share (θ<-{InwardDegrees:0})\tmost inward θ\tp90 θ\tmean θ\tinward share when near (<0.6)\tnear samples");
        foreach (var g in samples.GroupBy(s => (s.Who, s.Hand)).OrderBy(g => g.Key.Who).ThenBy(g => g.Key.Hand))
        {
            var list = g.ToList();
            var near = list.Where(s => s.Near < 0.6f).ToList();
            summary.AppendLine(string.Create(c, $"{g.Key.Who}\t{g.Key.Hand}\t{list.Count}\t{Share(list, s => s.Theta > InwardDegrees):0.00}\t{Share(list, s => s.Theta < -InwardDegrees):0.00}\t{list.Max(s => s.Theta):0}\t{list.Select(s => s.Theta).Order().ElementAt((int)(0.9f * (list.Count - 1))):0}\t{list.Average(s => s.Theta):0}\t{Share(near, s => s.Theta > InwardDegrees):0.00}\t{near.Count}"));
        }

        summary.AppendLine("worst moments (most inward, one per second):");
        foreach (var s in samples.Where(s => s.Theta > InwardDegrees).GroupBy(s => (s.Seed, s.Who, (int)s.Time)).Select(g => g.MaxBy(s => s.Theta)).OrderByDescending(s => s.Theta).Take(12))
        {
            summary.AppendLine(string.Create(c, $"  seed {s.Seed} t {s.Time:0.00} {s.Who} {s.Hand} θ {s.Theta:0} near {s.Near:0.00}"));
        }

        File.WriteAllText(outPath + ".txt", summary.ToString());
        var tsv = new StringBuilder("seed\tt\twho\thand\ttheta\tnear\n");
        foreach (var s in samples)
        {
            tsv.AppendLine(string.Create(c, $"{s.Seed}\t{s.Time:0.000}\t{s.Who}\t{s.Hand}\t{s.Theta:0.0}\t{s.Near:0.000}"));
        }

        File.WriteAllText(outPath + ".tsv", tsv.ToString());
        Console.Write(summary.ToString());
        return 0;
    }

    private static float Share(List<Sample> list, Func<Sample, bool> pred) => list.Count == 0 ? 0f : list.Count(pred) / (float)list.Count;
}
