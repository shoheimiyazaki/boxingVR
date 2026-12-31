using System.Globalization;
using System.Numerics;

namespace MiniRing.Tests;

/// <summary>
/// ユーザーの仕様（2026-11-22、PhysicsVersion 87）: 体重を乗せたラッシュ（弱・強のボタンを交互に連打）が 5 秒続き、その後の 5 秒で動きが鈍り、
/// 酸素の供給と釣り合ったノロノロのパンチになる（物理 86 までの目標は 17 秒ずつだった）。
/// 意図操作で、ガードを固めた相手へ 20 秒連打し、5 秒ごとの窓で、0.83 秒ごとの拳の最大の速さを平均して比べる。
/// 測定（基準体格、種 3、TrunkWorkProbe / StaminaRushTests）: 0〜5 秒 約 5.6 m/s、5〜10 秒 約 3.1 m/s（0.56 倍）、10〜15 秒・15〜20 秒 約 2.1 m/s（満タンの 4 割）。
/// 相手が倒れて連打が止まった間は数えない（脳しんとうは切る。崩れて倒れることはある）。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class StaminaRushTests
{
    private const float Dt = 1f / 60f;

    // 2026-12-20（体の版 156: あごの左右の皮膚のセルを外し、頭のセルが変わって試合の筋がずれた）: 3 つの種の平均で 10〜15 秒と 15〜20 秒の差が上限すれすれ（3.82 対 2.89）になった。
    // 主張（供給と釣り合って速さが落ち続けない）は変えず、揺れを平均で打ち消す種を 6 つに増やした（6 つで 3.93 対 3.25、差は上限の 7 割）。
    // 2026-12-24（体の版 168）: 種 27〜98 で測ると、10〜15 秒 4.2・15〜20 秒 3.6 m/s で版 164 と 168 に差は無いが、1 種ごとの揺れが大きく（標準偏差 約 1 m/s）、
    // 6 つの平均では体を変えなくても 13〜22 % の種の組で上限を超える。36 の平均なら 0.5 % 以下。主張と上限は変えない。
    // 2026-12-31（体の版 182）: 種 3〜98 の 96 試合が全部同じ値だった（意図操作の 2 人は乱数を使わないので、種では試合が変わらない）。36 の平均のつもりが 1 試合の値で、
    // 上限を越えた（4.96 対 3.72）。打ち始めを 1 コマずつずらして本当に違う試合にした。72 試合で、版 181 と 182 の差はどの窓も誤差の内（10〜15 秒 +0.11 ± 0.13 m/s）。
    private static readonly int[] RushSeeds = [.. Enumerable.Range(3, 36)];

    /// <summary>
    /// 拳の中心の速さを前腕の剛体の動きから出す（前腕の速さ ＋ 前腕の角速度 × 前腕から拳の中心まで）。2026-11-29（体の版 110）: 拳の速さを
    /// <see cref="Fighter.GloveVelocity"/>（はめたグローブの剛体の回り × 半径を含む）で測ると、当たった直後にグローブの剛体だけが手首のまわりで 100〜670 rad/s 回り、
    /// 拳の速さの山が 13〜20 m/s と出た（前腕は 1〜2 m/s。`HipVariantProbe.CrossPath`、体の版 109 の値でも同じ形: DEBT「当たった直後のグローブの回り」）。
    /// 全力の 5 秒の山が当たりの跳ねで決まると、割合（落ち方）の主張が測れない。打つ腕の速さは前腕の剛体で見る。
    /// </summary>
    internal static Vector3 ForearmFistVelocity(BoxingGame game, Hand hand)
    {
        var f = game.Player;
        var fore = game.World.GetState(hand == Hand.Left ? f.Parts.LeftForearm : f.Parts.RightForearm);
        return fore.LinearVelocity + Vector3.Cross(fore.AngularVelocity, f.GloveCenter(hand) - fore.Position);
    }

    internal static double[] RushWindows(float seconds, Action<BoxingGame>? setup = null, FighterTuning? tuning = null, int seed = 3, int wait = 0)
    {
        var corners = BoxingCorners.Default with { Player = _ => new IntentControl(), Cpu = _ => new IntentControl() };
        // 意識（ConcussionSpin を無限大に）に加え、腹の打撲による体の張りの低下（CoreToneFloor）も切る: 的の相手は胴を打たれ続けて倒れる。
        // 倒れて待つ間に打つ側のスタミナが戻ると全力が延びてしまう。測るのは打つ側の拳とスタミナ。
        using var game = new BoxingGame((tuning ?? FighterTuning.Default) with { ConcussionSpin = float.PositiveInfinity, CoreToneFloor = 1f }, seed: seed, corners: corners);
        setup?.Invoke(game);
        var control = (IntentControl)game.PlayerControl!;
        ((IntentControl)game.CpuControl!).Input = new FighterIntent(Vector2.Zero, Evade: true);
        for (var i = 0; i < wait; i++)
        {
            game.Step(new BoxingInput(default), Dt); // 打ち始めの前に待つコマ数。試合を互いに違うものにする
        }

        var rushing = 0f;
        var clock = 0f;
        var tap = 0f;
        var second = 0f;
        var peak = 0f;
        var windows = new (double Sum, int Count)[(int)(seconds / 5f)];
        while (rushing < seconds - 1e-3f && clock < 3f * seconds)
        {
            var standing = game.Player.State == FighterState.Standing && game.Cpu.State == FighterState.Standing;
            var phase = tap / 0.2014f;
            var index = (int)MathF.Floor(phase);
            var down = standing && phase - index < 0.67f;
            control.Input = new FighterIntent(Vector2.Zero, Light: down && index % 2 == 0, Heavy: down && index % 2 == 1);
            game.Step(new BoxingInput(default), Dt);
            clock += Dt;
            if (!standing)
            {
                continue;
            }

            tap += Dt;
            rushing += Dt;
            second += Dt;
            foreach (var hand in new[] { Hand.Left, Hand.Right })
            {
                peak = MathF.Max(peak, (ForearmFistVelocity(game, hand) - game.Player.ChestVelocity).Length());
            }

            if (second >= 0.8333f)
            {
                var window = Math.Min(windows.Length - 1, (int)((rushing - 1e-3f) / 5f));
                windows[window] = (windows[window].Sum + peak, windows[window].Count + 1);
                second = 0f;
                peak = 0f;
            }
        }

        Assert.IsTrue(windows.All(w => w.Count >= 4), "どの 5 秒も連打できている");
        return [.. windows.Select(w => w.Count > 0 ? w.Sum / w.Count : 0.0)];
    }

    [TestMethod]
    public void AlternatingRush_FullForFiveSeconds_ThenFadesOverTheNextFive_AndSettlesAtTheSupply()
    {
        // 2026-11-26（PhysicsVersion 103、つま先の蝶番を固くした）: 種 3 だけでは 10〜15 秒と 15〜20 秒の差が上限すれすれ（0.61 対 0.59 m/s）。連打の拳の速さは、
        // 打たれた的が揺れる・下がる拍子で窓ごとに揺れる（種 3・4・5 で 10〜15 秒が 2.50〜2.77 m/s、ToeRegressionProbe.RushFade）。3 つの種の平均で見る。
        var runs = new double[RushSeeds.Length][]; // 試合ごとに別の世界なので並べて回せる
        Parallel.For(0, runs.Length, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i => runs[i] = RushWindows(20f, seed: RushSeeds[i], wait: i));
        var mean = Enumerable.Range(0, runs[0].Length).Select(i => runs.Average(r => r[i])).ToArray();
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"rush fist peak per 0.83 s: 0-5 s {mean[0]:F2}, 5-10 s {mean[1]:F2}, 10-15 s {mean[2]:F2}, 15-20 s {mean[3]:F2} m/s"));
        Assert.IsGreaterThan(4.5, mean[0], "始めの 5 秒は全力（体重を乗せた満タンの拳）");
        Assert.IsTrue(mean[1] < 0.8 * mean[0] && mean[1] > 0.4 * mean[0], "次の 5 秒で落ちていく");
        Assert.IsTrue(mean[3] > 0.25 * mean[0] && mean[3] < 0.6 * mean[0], "その後は酸素の供給と釣り合ったノロノロのパンチ（満タンの 3〜6 割）");
        Assert.IsTrue(Math.Abs(mean[2] - mean[3]) < 0.3 * mean[3], "10 秒を過ぎたら速さが落ち続けない（供給と釣り合って止まる）");
    }
}
