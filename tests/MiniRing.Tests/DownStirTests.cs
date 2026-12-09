using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// 倒れている間の意識の細かさ: 意識が少しでもあれば起き上がろうとして体が動き（10 カウントが続く）、
/// まったく無ければ体は止まり、止まったまま <see cref="BoxingGame.StillKoSeconds"/> 続くとその場で K.O.。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class DownStirTests
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    public void OutCold_LiesStill_AndIsCountedOutOnTheSpot()
    {
        // 種 1〜8 のうち、ほとんどで「その場の K.O.」になること（1 部位が静止の時計を戻す揺れで、10 カウントまで続く種がある: 体の版 125 では 8 種とも
        // その場の K.O.（止まるまで 7.8〜13.5 秒）、126（脛の骨を太くした）では種 1 が 12.2 秒の揺れで 10 カウントに、種 7 が 15.1 秒と遅れて 6 種）。
        var counted = 0;
        for (var seed = 1; seed <= 8; seed++)
        {
            using var game = StillGame(seed);
            var f = game.Cpu;
            Settle(game);
            f.Concussion = 3f; // 意識 0 が 67 秒以上続く深さ

            var endedAt = -1f;
            var downAtEnd = 0f;
            for (var t = 0f; t < 20.14f; t += Dt)
            {
                game.Step(default, Dt);
                if (game.RoundOver)
                {
                    endedAt = t;
                    downAtEnd = f.DownTime;
                    break;
                }
            }

            Console.WriteLine($"seed {seed}: round over at {endedAt:0.00}s, down for {downAtEnd:0.00}s: '{game.Message}'");
            Assert.IsGreaterThan(0f, endedAt, $"seed {seed}: the referee stopped it");
            Assert.IsGreaterThan(BoxingGame.StillKoSeconds, downAtEnd);
            if (game.Message.Contains("OUT COLD", StringComparison.Ordinal) && downAtEnd < BoxingGame.CountSeconds - 1.678f)
            {
                counted++; // その場の K.O.（10 カウントのだいぶ手前）
            }
        }

        Assert.IsGreaterThanOrEqualTo(6, counted, "ほとんどの種で、意識の無い体は動かず、その場で K.O. になる");
    }

    [TestMethod]
    public void BarelyConscious_KeepsStirring_SoTheCountGoesOn()
    {
        // 張りが 0 の浅い意識（LimpConsciousness 未満）でも、試みのたびに体が動き、止まっている時間は StillKoSeconds に届かない。
        var consciousness = 0.04f;
        Assert.IsLessThan(FighterTuning.Default.LimpConsciousness, consciousness);
        using var game = StillGame();
        var f = game.Cpu;
        Settle(game);
        var longestStill = 0f;
        var attempts = 0;
        var wasStirring = false;
        for (var t = 0f; t < 15.94f; t += Dt)
        {
            f.Concussion = 1f - consciousness;
            game.Step(default, Dt);
            if (t > 3.357f)
            {
                longestStill = MathF.Max(longestStill, f.StillTime);
                attempts += f.Stir > 0.05f && !wasStirring ? 1 : 0;
            }

            wasStirring = f.Stir > 0.05f;
        }

        Console.WriteLine($"consciousness {consciousness}: {attempts} attempts in 12.6 s, longest still {longestStill:0.00}s, state {f.State}, round over {game.RoundOver}");
        Assert.AreNotEqual(FighterState.Standing, f.State, "too weak to get up");
        Assert.IsFalse(game.RoundOver, "not stopped: the body moves");
        Assert.IsLessThan(BoxingGame.StillKoSeconds * 0.75f, longestStill);
        Assert.IsGreaterThanOrEqualTo(3, attempts);
    }

    [TestMethod]
    public void Attempts_GrowWithConsciousness()
    {
        // 試みの大きさ（体のどこかの部位の、上下の振れ幅のいちばん大きいもの）は意識が深いほど大きい。意識 0 では動かない。
        // 浅い意識では腰はほとんど上がらず、頭や腕がわずかに持ち上がる。
        var levels = new[] { 0f, 0.04f, 0.2f };
        // 2026-11-28（体の版 108）: 1 つの種（倒れた形 1 つ）では、意識 0 の沈み込み 0.51 cm 対 0.04 の試み 0.98 cm と比 1/2 の縁に来た。倒れ方は種で変わる
        // 1 つの標本なので、種 1〜5 の倒れ方の中央値で比べる（判定の式・比は同じ）。
        var seeds = Enumerable.Range(1, 5).ToArray();
        static float Median(float[] v) => v.Order().ElementAt(v.Length / 2);
        var all = levels.Select(c => seeds.AsParallel().AsOrdered().Select(seed => BodySwing(c, seed)).ToArray()).ToArray();
        foreach (var (c, v) in levels.Zip(all))
        {
            Console.WriteLine($"consciousness {c:0.00}: swings {string.Join(", ", v.Select(x => $"{x * 100f:0.0}"))} cm");
        }

        var swings = all.Select(Median).ToArray();
        Console.WriteLine(string.Join(", ", levels.Zip(swings, (c, s) => $"consciousness {c:0.00} → largest part swing {s * 100f:0.0} cm")));
        // 意識 0 の体も倒れた後しばらくは沈み込み・滑りで少し動く（1.6 cm ほど）。起き上がろうとする動き（意識 0.04 で 4.2 cm、0.2 で 25 cm）より小さい。
        // （2026-11-24 まで、意識の戻る深さで倒していたので、起き上がりかけた体が倒れ直す分が両方に入っていた: 0.04 で 14 cm・0 で 0.8〜7.7 cm。
        // 寝かせてから測ると 0.04 の試みは Stir の上限 0.04 の弱い力で、意識 0 の沈み込みの 2 倍余り。比は 1/2 で見る。）
        Assert.IsLessThan(swings[1] / 2f, swings[0], "out cold: only settling, no attempts");
        Assert.IsGreaterThan(swings[0] + 0.01408f, swings[1], "barely conscious: it moves");
        Assert.IsGreaterThan(swings[1], swings[2], "more consciousness, bigger attempts");
    }

    private static float BodySwing(float consciousness, int seed)
    {
        using var game = StillGame(seed);
        var f = game.Cpu;
        Settle(game);
        // まず倒して、意識の戻らない深さ（OutCold と同じ）で寝かせておく。1 のままだと 5 秒の間に意識が戻って起き上がりかけ、意識を決めた直後に
        // 倒れ直す脚の沈み込みが測る窓に入った（その時刻は、倒れた体が向く相手の立つ所で変わる。2026-11-24、コーナーの立つ所の変更で 0.8 → 7.7 cm）。
        f.Concussion = 3f;
        for (var t = 0f; t < 5.035f; t += Dt)
        {
            game.Step(default, Dt);
        }

        var low = f.AllParts.ToDictionary(id => id, _ => float.MaxValue);
        var high = f.AllParts.ToDictionary(id => id, _ => float.MinValue);
        for (var t = 0f; t < 8.392f; t += Dt)
        {
            f.Concussion = 1f - consciousness;
            game.Step(default, Dt);
            if (t > 1.678f)
            {
                foreach (var id in f.AllParts)
                {
                    var y = game.World.GetState(id).Position.Y;
                    low[id] = MathF.Min(low[id], y);
                    high[id] = MathF.Max(high[id], y);
                }
            }
        }

        return f.AllParts.Max(id => high[id] - low[id]);
    }

    private static BoxingGame StillGame(int seed = 1)
    {
        var still = BotCatalog.Boxer with { Attacks = false, DefenseRate = 0f, Prediction = 0f, Aggression = 0f };
        return new BoxingGame(seed: seed, corners: new BoxingCorners("still", s => new BoxerBot(still, s), s => new BoxerBot(still, s)));
    }

    private static void Settle(BoxingGame game)
    {
        for (var t = 0f; t < 2.518f; t += Dt)
        {
            game.Step(default, Dt);
        }
    }
}
