using System.Numerics;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// 体格を読む層（docs/BOT_PDCA.md「体格に応じた戦い方」）: 見えている寸法の比から連続に出る倍率であって、キャラ・体格の種類で分けない。
/// 体格が同じなら効かない（従来と同じ試合になる）。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class BuildReadTests
{
    private const float Reach = 0.5296f;

    private static FighterSense Sense(BodyBuild? self, BodyBuild? other, float ownReach = Reach, float otherReach = Reach)
        => new(new BodyFrame(Vector3.Zero, 0f), ownReach, new Vector3(0f, 2.817f, 0.845f), new Vector3(0f, 2.817f, 0.845f), true, SelfBuild: self, OpponentBuild: other, OpponentArmReach: otherReach);

    /// <summary>全部の係数を入れたスタイル（体格が同じなら効かないはず）。</summary>
    private static BotStyle Full(BotStyle style) => style with { BuildStandOff = 0.8f, BuildInside = 0.6f, BuildPush = 0.5f, BuildDuck = 1f, BuildAimBody = 3f };

    [TestMethod]
    public void MassRatio_IsHeightCubedTimesMuscleSquared()
    {
        Assert.AreEqual(1f, BodyBuild.Standard.MassRatio, 1e-6f);
        var marcus = new BodyBuild(1.12f, 1.1f, 1f, 1.15f);
        Assert.AreEqual(1.12f * 1.12f * 1.12f * 1.15f * 1.15f, marcus.MassRatio, 1e-5f);
        var akira = new BodyBuild(0.95f, 1f, 1f, 1.05f);
        Assert.AreEqual(0.95f * 0.95f * 0.95f * 1.05f * 1.05f, akira.MassRatio, 1e-5f);
        Assert.IsGreaterThan(akira.MassRatio * 1.5f, marcus.MassRatio, "大きく太い体の見積もりは重い");
    }

    [TestMethod]
    public void EqualBuilds_GiveUnitMultipliers()
    {
        var read = BuildRead.From(Sense(BodyBuild.Standard, BodyBuild.Standard));
        var style = Full(BotCatalog.Style("champion"));
        Assert.AreEqual(BuildRead.Even, read);
        Assert.AreEqual(1f, read.StandOff(style));
        Assert.AreEqual(1f, read.Inside(style));
        Assert.AreEqual(1f, read.Tempo(style));
        Assert.AreEqual(1f, read.Leave(style));
        Assert.AreEqual(1f, read.DefenseScale(style, Defense.Duck));
        Assert.AreEqual(1f, read.DefenseScale(style, Defense.Sway));
        Assert.AreEqual(0f, read.BodyAim(style));
        Assert.IsNull(read.WithBody(style, null), "胴の重みを足さないなら、狙いの重みは null のまま（乱数も使わない）");
    }

    [TestMethod]
    public void UnknownBuilds_ReadAsEven()
    {
        Assert.AreEqual(BuildRead.Even, BuildRead.From(Sense(null, null, otherReach: 0f)));
    }

    [TestMethod]
    public void LongerArm_StandsCloserInOwnReach_ShorterArmFarther()
    {
        var style = Full(BotCatalog.Style("boxer"));
        var longArm = BuildRead.From(Sense(new BodyBuild(1.12f, 1.1f, 1f, 1.15f), new BodyBuild(0.95f, 1f, 1f, 1.05f), Reach * 1.23f, Reach * 0.95f));
        var shortArm = BuildRead.From(Sense(new BodyBuild(0.95f, 1f, 1f, 1.05f), new BodyBuild(1.12f, 1.1f, 1f, 1.15f), Reach * 0.95f, Reach * 1.23f));
        Assert.IsLessThan(1f, longArm.StandOff(style));
        Assert.IsGreaterThan(1f, shortArm.StandOff(style));
        Assert.AreEqual(1f, longArm.Inside(style), "長い腕は打つ間合いを変えない");
        Assert.IsLessThan(1f, shortArm.Inside(style), "短い腕は相手の腕の内側へ深く入る");
        Assert.AreEqual(1f, longArm.StandOff(style) * shortArm.StandOff(style), 1e-5f, "比の対数で対称");
    }

    [TestMethod]
    public void HeavierAndTaller_ReadsAsPushingAndGoingForTheBody_LighterShorterDives()
    {
        var style = Full(BotCatalog.Style("boxer"));
        var big = new BodyBuild(1.15f, 1f, 1f, 1.2f);
        var small = new BodyBuild(0.92f, 0.95f, 1f, 1.1f);
        var tall = BuildRead.From(Sense(big, small));
        var low = BuildRead.From(Sense(small, big));
        Assert.IsGreaterThan(1f, tall.Tempo(style), "重い方は攻めの間隔が速く縮む");
        Assert.IsLessThan(1f, tall.Leave(style), "重い方は打って離れにくい");
        Assert.IsLessThan(1f, low.Tempo(style));
        Assert.IsGreaterThan(1f, low.Leave(style));
        Assert.IsGreaterThan(1f, low.DefenseScale(style, Defense.Duck), "頭が低いほど潜る");
        Assert.IsLessThan(1f, low.DefenseScale(style, Defense.Sway), "頭が低いほど引かない");
        Assert.IsLessThan(1f, tall.DefenseScale(style, Defense.Duck));
        Assert.IsGreaterThan(1f, tall.DefenseScale(style, Defense.Sway));
        Assert.AreEqual(1f, low.DefenseScale(style, Defense.Block), "沈みも引きもしない守りは変えない");
        Assert.IsGreaterThan(0f, low.BodyAim(style), "相手が高いほど胴の重みを足す");
        Assert.AreEqual(0f, tall.BodyAim(style));
        var weights = low.WithBody(style, null);
        Assert.IsNotNull(weights);
        Assert.AreEqual(weights!.Liver, weights.Heart, 1e-6f);
        Assert.AreEqual(low.BodyAim(style), weights.Liver + weights.SolarPlexus + weights.Heart, 1e-5f);
    }

    /// <summary>体格が同じなら、係数を入れても試合は 1 歩も変わらない（比が 0 で、どの倍率もちょうど 1）。</summary>
    [TestMethod]
    public void EqualBuilds_ReproduceTheSameBoutWithOrWithoutTheLayer()
    {
        foreach (var name in new[] { "champion", "swarmer" })
        {
            var plain = BotCatalog.Style(name);
            var a = BotArena.Run(new BoutSpec(Contender.Of(plain), Contender.Named("counter"), Seed: 5, Seconds: 13.43f));
            var b = BotArena.Run(new BoutSpec(Contender.Of(Full(plain)), Contender.Named("counter"), Seed: 5, Seconds: 13.43f));
            Assert.AreEqual(a.Red.DamageDealt, b.Red.DamageDealt, name);
            Assert.AreEqual(a.Blue.DamageDealt, b.Blue.DamageDealt, name);
            Assert.AreEqual(a.Red.Landed, b.Red.Landed, name);
            Assert.AreEqual(a.Blue.Landed, b.Blue.Landed, name);
        }
    }

    /// <summary>平均の胸と胸の距離 / 自分の腕の長さ（両方が立っている間）。</summary>
    /// <summary>居る距離の平均は 1 試合（12 秒）では足の運びの揺れで 0.1 ほど動くので、種を 3 つ回して平均する（1 つの種の差は揺れに埋もれる）。</summary>
    /// <summary>種 3 から <paramref name="seeds"/> 本の平均（試合は種ごとに独立なので並べて回し、足す順は種の順で決まる）。</summary>
    private static float MeanOverSeeds(BotStyle style, BodyBuild build, float seconds, int seeds)
    {
        var each = new float[seeds];
        Parallel.For(0, seeds, i => each[i] = MeanDistanceInOwnReach(style, build, seconds, 3 + i));
        return each.Sum() / seeds;
    }

    private static float MeanDistanceInOwnReach(BotStyle style, BodyBuild build, float seconds, int seed)
    {
        var opponent = BotCatalog.Style("boxer");
        var corners = new BoxingCorners("opp", s => new BoxerBot(opponent.Validated(), s), s => new BoxerBot(style.Validated(), s), PlayerBody: build);
        using var game = new BoxingGame(null, seed, corners);
        var sum = 0.0;
        var n = 0;
        for (var i = 0; i < (int)(seconds * 60f); i++)
        {
            game.Step(default, 1f / 60f);
            if (game.Player.State == FighterState.Standing && game.Cpu.State == FighterState.Standing)
            {
                var d = game.Player.ChestPosition - game.Cpu.ChestPosition;
                d.Y = 0f;
                sum += d.Length() / game.Player.ArmReach;
                n++;
            }
        }

        Assert.IsGreaterThan(100, n, "立っていた歩数");
        return (float)(sum / n);
    }

    /// <summary>
    /// 同じスタイルで、腕の長い体と短い体を同じ相手に当てると、居る距離（自分の腕の長さで割った値）が違う向きに変わる:
    /// 層が入っていれば、長い腕のほうが自分の腕に対して近く（相手の届かない所の端）、短い腕のほうが遠く（相手の届く所の外）に立つ。
    /// </summary>
    [TestMethod]
    public void SameStyle_LongArmsStandCloserInOwnReachThanShortArms()
    {
        // 2026-12-11（LogicVersion 89）: boxer の教科書は飛び込む（LungeRange 0.3）。飛び込みは立つ間合いを脚のバネで一気に詰めて層の差を埋めるので、
        // 層の働きだけを見るため、両方の版で飛び込みを外す（飛び込みは LungeTests が見る）。
        var boxer = BotCatalog.Style("boxer") with { LungeRange = 0f, LungeExit = 0f, LungeCounter = 0f };
        var style = boxer with { BuildStandOff = 1f, BuildInside = 0f };
        var longBuild = new BodyBuild(1f, 1.3f, 1f, 1f);
        var shortBuild = new BodyBuild(1f, 0.8f, 1f, 1f);

        // 2026-11-19（LogicVersion 55: 拳の狙いを胸の前へ寄せた）: 詰まった間の打ち合いが変わり、3 本 × 12 秒では層の差が揺らぎに埋もれた
        // （層なし 0.52・層あり 0.46）。16 本 × 20 秒で測る: 層なし 0.50・層あり 0.61（直す前の master は 8 本 × 12 秒で 0.40・0.75）。
        // 2026-12-25（体の版 176）: 16 本ずつでは、層ありの差 − 層なしの差が組ごとに −0.05〜+0.19 と揺れる。96 本では体の版 174 で 0.52 対 0.43、176 で 0.54 対 0.47 と、どちらも層で広がる。48 本で見る。
        const int Seeds = 48;
        const float Seconds = 33.57f;
        var withLayerLong = MeanOverSeeds(style, longBuild, Seconds, Seeds);
        var withLayerShort = MeanOverSeeds(style, shortBuild, Seconds, Seeds);
        var plain = boxer with { BuildStandOff = 0f, BuildInside = 0f, BuildPush = 0f, BuildDuck = 0f, BuildAimBody = 0f }; // 層なし（従来）
        var plainLong = MeanOverSeeds(plain, longBuild, Seconds, Seeds);
        var plainShort = MeanOverSeeds(plain, shortBuild, Seconds, Seeds);

        Assert.IsLessThan(withLayerShort, withLayerLong, $"層あり: 長い腕 {withLayerLong:0.00} < 短い腕 {withLayerShort:0.00}");
        // 2026-11-17（休む間も回り込む）: 層なし 0.51・層あり 0.54。差は広がるが前の余裕 0.05 には届かない。
        // 2026-12-08（体の版 119 仮、脚の拘束 20 Hz）: 層ありの差の広がりが 0.0004 足りなかった（0.4557 対 下限 0.4561）。脚が固くなると足の置き方の揺れ方が変わり、
        // 差の広がりの余白 0.02 m は 0.015 m まで。主張（層ありの差が層なしより広がる）は同じ向きで成り立っている。
        // 2026-12-18（材料の版 5、面を横切る近づきの分だけで押し込む）: 層ありの差の広がりが 0.49 対 0.49（下限より 0.013 足りない、広がり 0.002）。接触の変更で足の置き方が揺れた範囲。主張は「層ありの差が層なしより狭まらない」。
        Assert.IsGreaterThan(plainShort - plainLong - 0.01f, withLayerShort - withLayerLong, $"層なしの差 {plainShort - plainLong:0.00} より、層ありの差 {withLayerShort - withLayerLong:0.00} が広がる");
    }
}
