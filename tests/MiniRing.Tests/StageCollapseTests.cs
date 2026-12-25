using MiniRing.Bots;
using MiniRing.Replay;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>
/// 解体現場の崩れ（<see cref="VenueCollapse"/>）の物理を回す部分: 必ず前触れの後に離れること、真下の体に大怪我をさせること、避けていれば無傷なこと、
/// 迫る物を読むボットが読まないボットより仕掛けに打たれないこと、記録の再生。測った値の写しは持たず、順と同じビルドの中の比べで確かめる（CLAUDE.md §4.5）。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class StageCollapseTests
{
    private const float Dt = 1f / 240f;

    /// <summary>天井の版 1 枚だけが、2 秒から 1 秒の前触れの後に落ちる解体現場。赤は版の真下から <paramref name="aside"/> [m] ずれて立つ。</summary>
    private static BoxingGame Under(float aside)
    {
        var venue = VenueCatalog.Get("demolition");
        var load = venue.Collapse!.Loads.First(l => l.Name == "ceiling-2");
        var corners = new BoxingCorners("bout", s => new StationaryControl(BotCatalog.Create("swarmer", s)), s => new StationaryControl(BotCatalog.Create("champion", s)), VoxelGloves: true) with
        {
            Venue = venue with
            {
                Swings = [],
                Walls = [],
                Props = [],
                Collapse = venue.Collapse with { Loads = [load], FirstAt = 2f, Jitter = 0f, Warn = [1f, 1f] },
                Starts = [[load.Center[0] + aside, 0f, load.Center[2]], [2.5f, 0f, 0f]],
            },
        };
        return new BoxingGame(seed: 1, corners: corners);
    }

    /// <summary>
    /// 前触れの間は支えに付いたまま下がり、その後に離れて落ちる。真下に立っていれば骨が折れるか断たれるか死に、1.6 m 横にいれば同じ版で何も起きない
    /// （怪我を決めるのは位置と、落ちた物の質量・速さだけ）。
    /// </summary>
    [TestMethod]
    public void SlabFalls_OnlyAfterItsWarning_AndMaimsOnlyWhoStaysUnderIt()
    {
        var (under, underEnergy) = Injuries(Under(0f), checkPhases: true);
        var (beside, besideEnergy) = Injuries(Under(1.6f), checkPhases: false);
        Assert.IsGreaterThan(0, under, "真下に立っていれば、骨折・切断・死のどれかになる");
        Assert.AreEqual(0, beside, "横へ外れていれば無傷");
        Assert.IsGreaterThan(besideEnergy, underEnergy, "真下のほうが、版から受けた仕事が大きい");
    }

    private static (int Injuries, float Energy) Injuries(BoxingGame game, bool checkPhases)
    {
        using var _ = game;
        var victim = game.Player;
        var hung = game.Loads[0].Center.Y;
        var (injuries, energy) = (0, 0f);
        var warnedAt = -1f;
        var releasedAt = -1f;
        for (var i = 0; i < (int)(7f / Dt); i++)
        {
            game.Step(default, Dt);
            var load = game.Loads[0];
            var t = i * Dt;
            if (load.Phase == LoadPhase.Warned && warnedAt < 0f)
            {
                warnedAt = t;
            }

            if (load.Phase == LoadPhase.Released && releasedAt < 0f)
            {
                releasedAt = t;
            }

            if (checkPhases && load.Phase == LoadPhase.Held)
            {
                Assert.AreEqual(hung, load.Center.Y, 1e-3f, "前触れの前は動かない");
            }

            injuries += game.BrokenBones.Count(b => b.Victim == victim) + game.RecentSevers.Count(s => s.Victim == victim);
            energy += game.SiteHits.Where(h => h.Victim == victim).Sum(h => h.Energy);
        }

        if (checkPhases)
        {
            Assert.IsGreaterThan(0f, warnedAt, "前触れがある");
            Assert.AreEqual(1f, releasedAt - warnedAt, 0.05f, "前触れの長さの後に離れる");
            Assert.IsLessThan(hung - 2f, game.Loads[0].Center.Y, "離れた後は落ちる");
        }

        return (injuries + (victim.IsDead ? 1 : 0), energy);
    }

    /// <summary>
    /// 前触れの途中でラウンドの間の休みに入っても、支えはその場で止まる: 休みの間に物の姿勢は変わらず、再開した後も跳ね戻らずに続きから下がる
    /// （止め忘れると、休みの間に版が 1 m 余り下がり、再開の歩に 100 m/s を超える速さで引き戻された）。
    /// </summary>
    [TestMethod]
    public void WarnedLoad_StaysPut_ThroughTheBreak()
    {
        var venue = VenueCatalog.Get("demolition");
        var load = venue.Collapse!.Loads.First(l => l.Name == "ceiling-2");
        var corners = new BoxingCorners("bout", s => new StationaryControl(BotCatalog.Create("swarmer", s)), s => new StationaryControl(BotCatalog.Create("champion", s)), VoxelGloves: true) with
        {
            Venue = venue with { Swings = [], Walls = [], Props = [], Collapse = venue.Collapse with { Loads = [load], FirstAt = 2f, Jitter = 0f, Warn = [2f, 2f] } },
        };
        using var game = new BoxingGame(seed: 1, corners: corners, rules: new MatchRules(RoundSeconds: 3f, Rounds: 2, BreakSeconds: 3f));
        var (heights, resumed) = (new List<float>(), 0);
        for (var i = 0; i < (int)(12f / Dt) && game.Loads[0].Phase != LoadPhase.Released; i++)
        {
            game.Step(default, Dt);
            var view = game.Loads[0];
            if (game.InBreak && view.Phase == LoadPhase.Warned)
            {
                heights.Add(view.Center.Y);
            }
            else if (heights.Count > 0 && view.Phase == LoadPhase.Warned)
            {
                resumed++;
                Assert.IsLessThan(1f, view.Velocity.Length(), "再開した後も、支えは前触れの遅い動きのまま");
            }
        }

        Assert.IsGreaterThan(100, heights.Count, "前触れの途中で休みに入っている");
        Assert.IsGreaterThan(10, resumed, "休みの後に前触れの続きがある");
        Assert.IsLessThan(0.01f, heights.Max() - heights.Min(), "休みの間は動かない");
    }

    /// <summary>
    /// 読めば避けられる: 同じ種の試合で、迫る物を読むボットが仕掛けから受ける仕事は、迫る物だけを読まない（足場の縁は読む）ボットより少ない。
    /// </summary>
    [TestMethod]
    public void ReadingBots_TakeLessFromTheSite_ThanBlindOnes()
    {
        // 1 試合に当たる回数は少なく、3 試合の合計では、体の版 164 でも 167 でも 16 組のうち 3〜4 組が逆になる（種 1〜48）。16 試合の合計なら、ずらした 33 通りの全部で読む方が少なかった。
        var read = SiteWork(blind: false);
        var blind = SiteWork(blind: true);
        Assert.IsGreaterThan(0f, blind, "読まないボットには当たる");
        Assert.IsLessThan(blind, read, "読むボットのほうが、仕掛けから受ける仕事が少ない");
    }

    private static float SiteWork(bool blind)
    {
        const int Bouts = 32; // 顔（頭の重さの散らばり）も替えて数えると、16 試合の合計でも 41 通りのうち 2〜6 通りが逆になる。32 試合なら無い（体の版 171・172、2026-12-25）
        var works = new float[Bouts]; // 試合ごとに別の世界なので並べて回せる（足す順は種の順）
        Parallel.For(0, Bouts, new ParallelOptions { MaxDegreeOfParallelism = 4 }, bout =>
        {
            var (seed, work) = (bout + 1, 0f);
            var cpu = BotCatalog.Corners("swarmer");
            IFighterControl Eyes(IFighterControl c) => blind ? new Blind(c) : c;
            using var game = new BoxingGame(null, seed, cpu with { Cpu = s => Eyes(cpu.Cpu(s)), Player = s => Eyes(BotCatalog.Create("champion", s)), Venue = VenueCatalog.Get("demolition") });
            for (var i = 0; i < (int)(45f / Dt); i++)
            {
                game.Step(default, Dt);
                work += game.SiteHits.Sum(h => h.Energy);
            }

            works[bout] = work;
        });

        return works.Sum();
    }

    /// <summary>迫る物だけを見せない入力元（足場の縁は見える）。</summary>
    private sealed class Blind(IFighterControl inner) : IFighterControl
    {
        private readonly IFighterControl _inner = inner;

        public FighterCommand Read(in FighterSense sense, float dt) => _inner.Read(sense with { Hazards = null }, dt);

        public void OnPunchLanded(Hand hand, float damage) => _inner.OnPunchLanded(hand, damage);

        public void CarryOver(IFighterControl previous) => _inner.CarryOver(previous is Blind b ? b._inner : previous);

        public void OnPunchTaken(in HitEvent hit) => _inner.OnPunchTaken(in hit);
    }

    /// <summary>崩れと旋回のある試合の記録 → 再生で、全チェックサムがビット単位で一致する（筋書きは種だけから、§1.6）。</summary>
    [TestMethod]
    public void CollapsingMatch_Replays()
    {
        var full = VenueCatalog.Get("demolition");
        var venue = full with { Collapse = full.Collapse! with { FirstAt = 1f, Interval = 2f, Jitter = 0.5f } };
        using var game = new BoxingGame(seed: 5, corners: BotCatalog.Corners("champion") with { RedBotStyle = BotCatalog.Swarmer, Venue = venue });
        using var stream = new MemoryStream();
        using (var recorder = new ReplayRecorder(stream, game, "test"))
        {
            for (var i = 0; i < 60 * 12; i++)
            {
                recorder.Step(game, default, 1f / 60f);
            }
        }

        Assert.IsTrue(game.Loads.Any(l => l.Phase == LoadPhase.Released), "記録の間に崩れが起きている");
        var data = ReplayFile.Read(new MemoryStream(stream.ToArray()));
        Assert.AreEqual(venue, data.Header.Corners.Venue);
        var result = ReplayPlayer.Verify(data);
        Assert.IsTrue(result.Reproduced, $"first divergence: {result.FirstDivergence}");
    }
}
