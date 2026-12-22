using System.Numerics;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>
/// 駅のホーム（docs/plans/STAGES_PLAN.md 段 S2）: 会場のファイルの検査、種付きの時刻表、電車が体へ与える衝撃が「速さの 2 乗」で増えること（轢かれて死ぬのは当たったときの運動量・エネルギーから）、
/// 電車の通り道の外（ホームの縁・線路脇）にいれば轢かれないこと、迫る電車をボットの先読みが見えている手がかりだけから出すこと。数値の金型は持たず、順序・単調・保存で書く。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class StationTests
{
    private const float Dt = 1f / 240f;

    private static Venue Station => VenueCatalog.Get("station");

    /// <summary>電車の通り道の真ん中の Z（会場の基準から。電車の箱の中心から少し外へ）と、ホームの縁の脇（電車の側面から 0.4 m 離れた所）の Z。</summary>
    private const float PathZ = -4.8f;

    private const float EdgeZ = -3.5f;

    private static BoxingCorners Standing(Venue venue) =>
        new BoxingCorners("bout", s => new StationaryControl(Bots.BotCatalog.Create("swarmer", s)), s => new StationaryControl(Bots.BotCatalog.Create("champion", s)), VoxelGloves: true) with { Venue = venue };

    /// <summary>電車の通り道（箱の幅の中）に立たせ、最初の電車が通り過ぎるまで回して、電車が体へ与えた衝撃の合計と生死を返す。</summary>
    private static (float Energy, bool AnyDead, int Impacts) RunOnTrack(float speed, float z, float x = -2f, float y = -1.1f)
    {
        var train = Station.Trains![0] with { Speed = speed, FirstAt = 3f, Interval = 60f, Travel = 30f };
        var venue = Station with { Starts = [[x, y, z], [x + 1.5f, y, z]], Trains = [train] };
        using var game = new BoxingGame(seed: 1, corners: Standing(venue));
        var energy = 0f;
        var impacts = 0;
        var steps = (int)((train.FirstAt + (train.Travel / speed) + (train.Half[0] / speed) + 2f) / Dt);
        for (var i = 0; i < steps; i++)
        {
            game.Step(default, Dt);
            foreach (var impact in game.TrainImpacts)
            {
                energy += impact.Energy;
                impacts++;
            }

            Assert.AreEqual(game.TrainImpacts.Count, game.SiteHits.Count(h => h.Name == train.Name), "電車の衝撃は、ほかの仕掛けと同じ当たりの記録にも入る");
        }

        return (energy, game.AllFighters.Any(f => f.IsDead), impacts);
    }

    /// <summary>会場のファイルは検査を通り、電車・材質・手がかりの値が揃っている。往復して同じ。</summary>
    [TestMethod]
    public void StationFile_Validates_AndRoundTrips()
    {
        var venue = Station;
        Assert.IsFalse(venue.Ring);
        Assert.HasCount(1, venue.Trains!);
        Assert.IsGreaterThan(0f, venue.Trains![0].Warn, "接近の手がかりがある");
        Assert.AreEqual("steel", venue.Trains[0].SurfaceMaterial.Name);
        var again = Venue.FromJson(System.Text.Json.JsonSerializer.Serialize(venue));
        Assert.AreEqual(venue, again);
        var bad = venue.Trains[0] with { Interval = 1f };
        Assert.Throws<ArgumentException>(() => (venue with { Trains = [bad] }).Validated(), "電車が重なる間隔は誤り");
    }

    /// <summary>時刻表は種付き: 同じ種なら同じ、種が違えば（ずれの幅の中で）違う。ずれは ± Jitter の中。手がかりは先頭が関所へ着く Warn 秒前から。</summary>
    [TestMethod]
    public void Timetable_IsSeeded_AndTheCueComesWarnSecondsBeforeTheFront()
    {
        var train = Station.Trains![0];
        var a = new TrainState(train, 1);
        var b = new TrainState(train, 1);
        var c = new TrainState(train, 2);
        var differs = false;
        for (var k = 0; k < 6; k++)
        {
            Assert.AreEqual(a.GateTime(k), b.GateTime(k), "同じ種は同じ時刻表");
            differs |= a.GateTime(k) != c.GateTime(k);
            Assert.IsLessThanOrEqualTo(train.Jitter + 1e-3f, MathF.Abs(a.GateTime(k) - (train.FirstAt + (k * train.Interval))), "ずれは Jitter の中");
        }

        Assert.IsTrue(differs, "種が違えば時刻表も違う");
        var front = a.GateTime(0) - (train.Half[0] / train.Speed);
        Assert.IsFalse(a.Cue(front - train.Warn - 0.5f), "手がかりが出る前");
        Assert.IsTrue(a.Cue(front - train.Warn + 0.1f), "先頭が着く Warn 秒前から手がかりが出る");
        Assert.AreEqual(-1, a.At(front - train.Warn).Index, "手がかりが出ている間、電車はまだ関所へ着いていない（走り出しているかは別）");
    }

    /// <summary>
    /// 電車が体へ与える衝撃のエネルギーは、体重 × 電車の速さの 2 乗の ½ のオーダーで、速さの 2 乗で増える（種類・場所で分けない）。通り道の上の体は轢かれて死ぬ。
    /// 基準: 当たった部位の質量の和 M が電車の速さまで加速される運動エネルギー ½ M v²。測った値は M の見積もり（35〜200 kg）の範囲に入る。
    /// </summary>
    [TestMethod]
    public void TrainImpact_GrowsWithSpeedSquared_AndKillsOnThePath()
    {
        var slow = RunOnTrack(7f, PathZ);
        var fast = RunOnTrack(14f, PathZ);
        var express = RunOnTrack(28f, PathZ);
        Assert.IsGreaterThan(0, fast.Impacts, "通り道の上の体は電車に当たる");
        Assert.IsGreaterThan(slow.Energy, fast.Energy, "速いほど衝撃は大きい");
        Assert.IsGreaterThan(fast.Energy, express.Energy);
        Assert.IsGreaterThan(2.5f, express.Energy / fast.Energy, "速さが 2 倍なら衝撃は 4 倍のオーダー（ぴったりでないのは、体が崩れて受ける質量が変わるから）");
        Assert.IsLessThan(5.5f, express.Energy / fast.Energy);
        Assert.IsGreaterThan(0.5f * 35f * 14f * 14f, fast.Energy, "½ M v² の下限（M = 35 kg）より大きい");
        Assert.IsLessThan(0.5f * 400f * 14f * 14f, fast.Energy, "2 体分の質量の上限より小さい（保存: 電車が与えるのは体を電車の速さへ加速する分まで）");
        Assert.IsTrue(fast.AnyDead, "14 m/s の電車に轢かれた体は死ぬ");
    }

    /// <summary>電車の通り道の外（ホームの端の段の先、線路脇の帯 Z = 0.5）にいる体は、電車が通り過ぎても轢かれない（衝撃 0・生きている）。</summary>
    [TestMethod]
    public void BesideTheTrain_NoImpact_AndSurvives()
    {
        var beside = RunOnTrack(14f, 0.5f, x: 13.5f);
        Assert.AreEqual(0, beside.Impacts, "通り道の外には当たらない");
        Assert.IsFalse(beside.AnyDead);
    }

    /// <summary>
    /// ホームの壁に張り付いた体（線路の上でも電車の側面から 0.4 m 以上離れた、ホームの縁の脇）は、電車が通り過ぎても轢かれない（生きている）。腕・肩の先がかすめるので衝撃は 0 でないが、
    /// 通り道の真ん中で受ける衝撃の 1/10 より小さい。
    /// </summary>
    [TestMethod]
    public void HuggingThePlatformWall_Survives_WithOnlyAGraze()
    {
        var hugging = RunOnTrack(14f, EdgeZ);
        var onPath = RunOnTrack(14f, PathZ);
        Assert.IsFalse(hugging.AnyDead, $"壁際の体は生きている（壁際 {hugging.Energy:0} J・{hugging.Impacts} 回、通り道 {onPath.Energy:0} J）");
        Assert.IsLessThan(0.1f * onPath.Energy, hugging.Energy, "壁際で受ける衝撃は、通り道の真ん中の 1/10 より小さい");
    }

    /// <summary>電車の見た目（通勤電車のモデルと砂利の面）は埋め込まれていて、会場から引ける。見た目だけなので当たりの箱は変わらない。</summary>
    [TestMethod]
    public void TrainLook_UsesTheEmbeddedCarModels_AndTheGravelSurface()
    {
        Assert.IsNotEmpty(Station.LookOf(Station.Trains![0].Name).Cars, "通勤電車のモデルで描く");
        foreach (var name in new[] { "train-city-a", "train-city-c" })
        {
            var (min, max) = RoomAssets.Instance.Scenery(name).Bounds;
            Assert.IsGreaterThan(0.5f, max.Y - min.Y, name);
        }

        Assert.IsNotNull(RoomAssets.Instance.Surface("gravel"));
    }

    /// <summary>時刻の来ない電車（FirstAt が試合の長さより後）を置いても、試合は電車の無い会場と同じ（電車は別の剛体で、来るまで何にも触れない）。</summary>
    [TestMethod]
    public void ATrainThatNeverComes_ChangesNothing()
    {
        var none = Station with { Trains = null };
        var late = Station with { Trains = [Station.Trains![0] with { FirstAt = 1000f, Interval = 100f }] };
        using var a = new BoxingGame(seed: 3, corners: Standing(none));
        using var b = new BoxingGame(seed: 3, corners: Standing(late));
        for (var i = 0; i < 2400; i++)
        {
            a.Step(default, Dt);
            b.Step(default, Dt);
        }

        for (var f = 0; f < 2; f++)
        {
            Assert.AreEqual(a.AllFighters[f].CenterOfMass, b.AllFighters[f].CenterOfMass, "電車が来なければ体の動きは同じ");
        }
    }

    /// <summary>迫る電車の先読み: 手がかり（ベル）が出ている間は通り道が危なく、ホームの奥は危なくない。手がかりが無ければ（まだ遠い電車）先読みに入らない。通り道は電車が近いほど危ない。</summary>
    [TestMethod]
    public void HazardField_ReadsTheTrainFromItsCues_AndOnlyThen()
    {
        var train = Station.Trains![0];
        var gate = new Vector3(0f, 2.1f + train.Center[1], 2.7f + train.Center[2]);
        TrainView View(bool cue, float timeToFront, bool running = false) =>
            new(train, gate, train.HalfVector, train.Orientation, running ? new Vector3(train.Speed, 0f, 0f) : Vector3.Zero, running, cue, timeToFront, 0f, gate);
        var onTrack = new Vector3(-2f, 0f, gate.Z + 0.4f);
        var deepPlatform = new Vector3(-2f, 0f, gate.Z + 4.8f);
        const float StandTrack = 1.0f;
        const float StandPlatform = 2.1f;

        var far = HazardForecast.Of([], new Vector3(0f, -9.81f, 0f), null, [View(cue: false, 12f)]);
        Assert.AreEqual(0, far.Count, "手がかりの無い電車は先読みしない（見えていない物は読まない）");

        var soon = HazardForecast.Of([], new Vector3(0f, -9.81f, 0f), null, [View(cue: true, 1.5f)]);
        var later = HazardForecast.Of([], new Vector3(0f, -9.81f, 0f), null, [View(cue: true, 6f)]);
        Assert.IsGreaterThan(0.3f, soon.Cost(onTrack, StandTrack), "あと 1.5 s で通る線路の上は危ない");
        Assert.IsGreaterThan(later.Cost(onTrack, StandTrack), soon.Cost(onTrack, StandTrack), "電車が近いほど危ない");
        Assert.IsLessThan(0.02f, soon.Cost(deepPlatform, StandPlatform), "ホームの奥は危なくない");
        Assert.IsGreaterThan(soon.Cost(deepPlatform, StandPlatform), soon.Cost(onTrack, StandTrack));
    }
}
