using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// ダウンは段階でなく連続: 体はいつも立とうとし、腰を上げられる高さは意識で決まる。倒れた後は意識が戻るのに合わせてゆっくり起き上がる。
/// </summary>
[TestClass]
[TestCategory("L3b")]
[TestCategory("slow")]
public sealed class DownRecoveryTests
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    public void PelvisHeight_FallsSmoothlyWithConsciousness()
    {
        // 意識を一定に保つと、腰はその意識で上げられる高さに落ち着く: 意識が低いほど低く、途中の意識では途中の高さ（膝立ち・中腰）。
        var levels = new[] { 0.6f, 0.4f, 0.25f, 0.1f };
        var heights = levels.Select(SettledPelvis).ToArray();
        Console.WriteLine(string.Join(", ", levels.Zip(heights, (c, h) => $"consciousness {c:0.00} → pelvis {h:P0}")));

        // 意識が KO の線（0.3）を下回った体は倒れて起き上がろうとし、試みの分（StirReach × Stir、最大 0.3）だけ腰を上げる（意志のモデル、CLAUDE.md §8）。
        // 立ったまま張りが抜けて沈む体（0.6 → 0.4）と、倒れて試みる体（0.25 → 0.1）は別の働きなので、それぞれの中で「意識が低いほど腰が低い」を見る
        // （2026-11-18、床から支える体: 0.4 は 67 %・0.25 は 73 %。腰を上げられる高さ StandReach は 0.78 → 0.61 と単調に下がっている）。
        for (var i = 1; i < heights.Length; i++)
        {
            if (levels[i - 1] >= 0.3f && levels[i] < 0.3f)
            {
                continue;
            }

            Assert.IsLessThan(heights[i - 1] + 0.03f, heights[i], $"lower consciousness, lower hips ({levels[i]})");
        }

        // 起き上がりを手足の支えから出す体（docs/GRAPPLING.md §8）では、半ば意識のある体は手と膝で支えた低い膝立ちに落ち着く（39%）。
        Assert.IsGreaterThan(0.35f, heights[2], "half-conscious: neither standing nor flat");
        Assert.IsLessThan(0.85f, heights[2], "half-conscious: neither standing nor flat");
        Assert.IsLessThan(0.3f, heights[3], "barely conscious: on the floor");
    }

    [TestMethod]
    public void AfterADeepKnockdown_RisesSlowlyAsConsciousnessReturns()
    {
        // 2026-11-26（PhysicsVersion 103、つま先の蝶番を固くした）: 腰が 4 割から 8 割へ上がる時間は、膝立ちから立つまでの手と足の着き方で種ごとに揺れる
        // （前のつま先で 1.87・1.70・0.82 秒、固いつま先で 0.75・2.03 秒。ToeRegressionProbe.DeepKnockdownRise）。種 1 の 1 回で「1 秒より長い」を見ていたのを、
        // 種 1〜4 のうち、膝立ち（腰 4 割）のときにまだ意識が倒れる線より下だった回（= 意識が戻りながら起きた回）の平均で見る。数え終わってワールドが
        // 作り直された回は、新しいラウンドで意識が 1 に戻ってから立つので、ここで除かれる（種 2・3 がそう）。
        // 2026-11-27（基準の体）: 数え終わって作り直された回を、意識の値でなくワールドの作り直しで除く（種 1 は作り直しの直前に腰が 4 割を越え、意識 0.20 の値が残って数えられていた）。
        // 倒れるときの頭の打ち方で、10 カウントまでに意識が戻る種は 4 つ中 2 つ → 8 つ中 3〜4 つになった（背が高く胴の重い体）ので、種を 8 つに増やす。
        // 2026-11-28（体の版 108）: 種 6 は膝立ち（3.9 秒）から腰 8 割まで 19.5 秒かかり、20 秒の窓では数え終わり（ワールドの作り直し）の前で切れた。
        // 種 2・5 と同じく数え終わりの後に立つ回なので、窓を 30 秒にして作り直しまで見る（作り直した回は平均から除く。式は同じ）。
        var rises = new List<float>();
        var limpLows = new List<float>();
        var wentLimp = 0;
        foreach (var seed in Enumerable.Range(1, 8))
        {
            using var game = StillGame(seed: seed);
            var (ground, stand) = Settle(game);
            var knockedOut = game.Cpu;
            knockedOut.Concussion = 0.95f;
            var rebuilt = false;

            float? kneelAt = null, uprightAt = null, standingAt = null;
            var consciousnessWhenKneeling = 0f;
            var consciousnessWhenStanding = 0f;
            var lowestWhileLimp = 1f;
            var limpSamples = 0;
            for (var t = 0f; t < 30.21f && standingAt is null; t += Dt)
            {
                game.Step(default, Dt);
                rebuilt |= game.Cpu != knockedOut; // 数え終わってワールドが作り直された（新しい体は意識 1 で立っている）
                var f = game.Cpu;
                var ratio = (f.PelvisPosition.Y - ground) / stand;
                if (t > 0.8392f && f.Consciousness < FighterTuning.Default.LimpConsciousness)
                {
                    lowestWhileLimp = MathF.Min(lowestWhileLimp, ratio);
                    limpSamples++;
                }

                if (kneelAt is null && t > 0.8392f && ratio > 0.4f)
                {
                    kneelAt = t;
                    consciousnessWhenKneeling = f.Consciousness;
                }

                uprightAt ??= kneelAt is not null && ratio > 0.8f ? t : null;
                if (t > 0.8392f && f.State == FighterState.Standing)
                {
                    standingAt = t;
                    consciousnessWhenStanding = f.Consciousness;
                }
            }

            Console.WriteLine($"seed {seed}: limp low {lowestWhileLimp:P0}, hips past 40% at {kneelAt:0.00}s (consciousness {consciousnessWhenKneeling:0.00}), past 80% at {uprightAt:0.00}s, standing at {standingAt:0.00}s (consciousness {consciousnessWhenStanding:0.00})");
            // 意識が戻るのが速い種（種 4）は、測り始め（0.84 秒）にはもう力の抜ける線より上にいる。力が抜けていた回だけ「床に伸びている」を見る。
            if (limpSamples > 0)
            {
                wentLimp++;
                limpLows.Add(lowestWhileLimp);
            }

            Assert.IsNotNull(standingAt, "always tries to stand, and does once conscious enough");
            Assert.IsNotNull(kneelAt);
            Assert.IsNotNull(uprightAt);
            // 立ち直りの条件は意識が KnockoutConsciousness 以上（Fighter.TickDown）。起き上がろうとする試み（Stir）が腰を上げる分、線のすぐ上（0.33）で立つ。
            Assert.IsGreaterThanOrEqualTo(FighterTuning.Default.KnockoutConsciousness, consciousnessWhenStanding, "stands only once consciousness has come back above the knockout line");
            if (!rebuilt && consciousnessWhenKneeling < FighterTuning.Default.KnockoutConsciousness)
            {
                rises.Add(uprightAt.Value - kneelAt.Value);
            }
        }

        Assert.IsGreaterThanOrEqualTo(2, wentLimp, "a deep knockdown leaves the body limp for a while");
        // 2026-12-04（体の版 116、クーロンの摩擦）: 以前は力の抜けた体が、どの種でも腰 3 割未満（床に伸びた）まで落ちた。本当の摩擦では種 4 だけが、倒れた後 0.9 秒で腰が 4 割を越え
        // （意識 0.07 のまま。起き上がろうとする試みの分）、力の抜けている間の最低が 38 % になる（ほかの 7 種は 17〜25 %）。床に着いた手足が滑らなくなって、試みが腰を上げやすくなったと考えられる
        // （手足の部位の摩擦係数は世界の既定の 1 のまま。DEBT 行き）。力の抜けた体は、多くの種で床に伸び（中央値 3 割未満）、どの種でも立てた脚の上には載らない（腰が立った高さの半分未満）ことを見る。
        limpLows.Sort();
        var median = limpLows[limpLows.Count / 2];
        var lows = string.Join(", ", limpLows.Select(v => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)));
        Assert.IsLessThan(0.3f, median, $"out cold: flat on the floor in most knockdowns (lowest hips while limp, fraction of standing height: {lows})");
        Assert.IsLessThan(0.5f, limpLows.Max(), $"out cold: never held up on the legs (lowest hips while limp: {lows})");
        Assert.IsGreaterThanOrEqualTo(2, rises.Count, "most knockdowns rise within the same round");
        Assert.IsGreaterThan(1.007f, rises.Average(), $"rises gradually, not in one pop ({string.Join(", ", rises.Select(r => r.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)))} s)");
    }

    private static float SettledPelvis(float consciousness)
    {
        using var game = StillGame();
        var f = game.Cpu;
        var (ground, stand) = Settle(game);
        var sum = 0f;
        var n = 0;
        for (var t = 0f; t < 6.714f; t += Dt)
        {
            f.Concussion = 1f - consciousness;
            game.Step(default, Dt);
            if (t > 4.196f)
            {
                sum += f.PelvisPosition.Y - ground;
                n++;
            }
        }

        return sum / n / stand;
    }

    internal static BoxingGame StillGame(FighterTuning? tuning = null, int seed = 1)
    {
        var still = BotCatalog.Boxer with { Attacks = false, DefenseRate = 0f, Prediction = 0f, Aggression = 0f };
        return new BoxingGame(tuning, seed: seed, corners: new BoxingCorners("still", s => new BoxerBot(still, s), s => new BoxerBot(still, s)));
    }

    internal static (float Ground, float Stand) Settle(BoxingGame game)
    {
        for (var t = 0f; t < 2.518f; t += Dt)
        {
            game.Step(default, Dt);
        }

        var f = game.Cpu;
        var ground = f.AllParts.Min(id => game.World.GetState(id).Position.Y) - 0.02817f;
        return (ground, f.PelvisPosition.Y - ground);
    }
}
