using MiniRing.Characters;
using MiniRing.Training;

namespace MiniRing.Tests;

/// <summary>
/// 守りの台帳（<see cref="DefenseLedger"/>、docs/WEAPON_DEFENSE.md §31）が読むだけであること（付けても付けなくても試合の状態のチェックサムが同じ）、
/// 同じ種なら同じ台帳になること（同じビルドの中の比べ。金型は持たない）、打ちの区切りと結果が出来事と食い違わないこと。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class DefenseLedgerTests
{
    private const float Dt = 1f / 60f;
    private const int Steps = 480; // 8 秒: 種 9006 の jin 対 konrad は 6.1 秒に倒れる（2026-12-23、体の版 163 で種 9005 は 8 秒までに倒れなくなった。24 種のうち倒れて終わるのは前の版 9・今 7 で、9006 はどちらでも倒れる）。前の種 9005 は 7.2 秒（ジンの筋肉 1.05 から。0.95 の体では 5.9 秒だった。打ちと当たりと刃の接触を含む）

    private static (ulong Checksum, string? Ledger, IReadOnlyList<DefenseStrike>? Strikes, DefenseLedger? Kept) Run(bool withLedger, int seed = 9006)
    {
        var red = CharacterRoster.Get("jin");
        var blue = CharacterRoster.Get("konrad");
        using var game = new BoxingGame(seed: seed, corners: CharacterBout.For(red, blue, seed));
        var ledger = withLedger ? new DefenseLedger(game) : null;
        for (var i = 0; i < Steps; i++)
        {
            game.Step(default, Dt);
            ledger?.Observe((i + 1) * Dt);
            if (game.Player.IsDead || game.Cpu.IsDead || game.Player.IsKnockedDown || game.Cpu.IsKnockedDown)
            {
                break;
            }
        }

        if (ledger is null)
        {
            return (game.StateChecksum(), null, null, null);
        }

        using var text = new StringWriter();
        ledger.Write(text, new Dictionary<string, string> { ["command"] = "test" }, ["jin", "konrad"]);
        return (game.StateChecksum(), text.ToString(), ledger.Strikes(), ledger);
    }

    [TestMethod]
    public void TheLedger_DoesNotChangeTheBout()
    {
        // 台帳は剣士のボットの読みの記録（ProbeReads）を入れ、世界の状態を毎歩読む。付けない試合と状態のチェックサムが同じであること。
        var plain = Run(withLedger: false);
        var watched = Run(withLedger: true);
        Assert.AreEqual(plain.Checksum, watched.Checksum, "台帳を付けると試合が変わった（読むだけでない所がある）");
    }

    [TestMethod]
    public void TheSameSeed_WritesTheSameLedger()
    {
        var a = Run(withLedger: true);
        var b = Run(withLedger: true);
        Assert.AreEqual(a.Checksum, b.Checksum);
        Assert.AreEqual(a.Ledger, b.Ledger, "同じ種・同じビルドで台帳の中身が変わった（時計・順番・種なしの乱数が入っている）");
    }

    [TestMethod]
    public void EveryHit_BelongsToExactlyOneStrike_AndOutcomesAgreeWithTheEvents()
    {
        // 頭へ上から決まる打ちは 8 秒の試合の 3 つに 1 つほどにしか無く、どの種かは体の版で変わる（種 9001〜9016 で 6 つ）。出る種まで順に見る。どの試合でも区切りと結果を確かめる。
        DefenseStrike? head = null;
        for (var seed = 9001; seed <= 9016 && head is null; seed++)
        {
            head = CheckBout(seed);
        }

        Assert.IsNotNull(head, "種 9001〜9016 のどれかに、頭へ上から入る打ちがある");
        Assert.IsNotNull(head.Hit, "体への当たりを含む試合を見た");
        Assert.IsNotNull(head.AtContact);
        Assert.IsTrue(head.AtContact.Path is DefenseSample.PathTechnique or DefenseSample.PathBlock or DefenseSample.PathEvade or DefenseSample.PathStance);
    }

    /// <summary>1 試合の打ちの区切りと結果が出来事と食い違わないことを確かめ、頭へ上から決まった最後の打ち（無ければ null）を返す。</summary>
    private static DefenseStrike? CheckBout(int seed)
    {
        var (_, _, strikes, ledger) = Run(withLedger: true, seed);
        Assert.IsNotNull(strikes);
        Assert.IsNotNull(ledger);
        var hits = ledger.Events.Where(e => e.Kind == DefenseEvent.Hit).ToList();
        // 体への当たりは、どれもちょうど 1 つの打ちに入る（数え落とさない・2 度数えない。同じ打ちの 2 本目からも Hits に残る）。
        var assigned = strikes.SelectMany(s => s.Hits).ToList();
        Assert.AreEqual(assigned.Count, assigned.Distinct().Count(), "同じ当たりを 2 つの打ちに数えた");
        CollectionAssert.AreEquivalent(hits, assigned, "打ちに入らなかった当たりがある");
        foreach (var s in strikes)
        {
            switch (s.Outcome)
            {
                case DefenseStrike.Landed:
                    Assert.IsNotNull(s.Hit);
                    Assert.IsTrue(s.Clash is null || s.Clash.T >= s.Hit.T - 1e-5f);
                    break;
                case DefenseStrike.BlockedThenLanded:
                    Assert.IsTrue(s.Hit is not null && s.Clash is not null && s.Clash.T < s.Hit.T);
                    break;
                case DefenseStrike.Blocked:
                    Assert.IsTrue(s.Hit is null && s.Clash is not null);
                    break;
                default:
                    Assert.IsTrue(s.Hit is null && s.Clash is null);
                    break;
            }

            if (s.Contact is { } c && s.AtContact is { } a)
            {
                // 判定は当たる・触れる直前の歩で取る（当たった歩の行は当たりの後の体と脳）。
                Assert.IsTrue(a.T < c - 1e-4f, $"判定の歩 {a.T} が当たった・触れた時 {c} より前でない");
            }

            if (s.Hit is { } h)
            {
                Assert.AreEqual(s.Attacker, h.Attacker, "当たりは打った側の打ちに入る");
                Assert.AreEqual(s.Contact, MathF.Min(h.T, s.Clash?.T ?? float.MaxValue));
            }
        }

        return strikes.LastOrDefault(s => s.ToHead && s.FromAbove);
    }

    [TestMethod]
    public void ThePath_FollowsTheBrainsOrder()
    {
        // 技を出していれば技、守っていれば受けの枠か外し、どちらでもなければ構え（SwordsmanBot.ReadCore の順）。毎歩の行と脳の欄が食い違わない。
        var (_, _, _, ledger) = Run(withLedger: true);
        foreach (var s in ledger!.Samples)
        {
            var expected = s.Striking ? DefenseSample.PathTechnique : s.Defending ? (s.Block ? DefenseSample.PathBlock : DefenseSample.PathEvade) : DefenseSample.PathStance;
            Assert.AreEqual(expected, s.Path, $"t={s.T} side={s.Side}");
            Assert.AreEqual(s.Path == DefenseSample.PathBlock, s.Block, $"t={s.T}: 受けの枠の欄は、受けの枠が命令を決めた歩だけ（脳に枠が残っていても命令に使われない歩は立てない）");
            Assert.IsTrue(s.Technique is null == !s.Striking, $"t={s.T}: 技の名前は技の最中だけ");
        }

        Assert.AreEqual(DefenseSample.PathOther, DefenseLedger.PathOf(null));
    }

    [TestMethod]
    public void OneBout_HasAtMostOneDecidingStrike_AndItIsTheLastHitBeforeTheFall()
    {
        // 決着の打ちは 1 試合に 1 本（§29 の数えと同じ）で、倒れた側が倒れる前の 1 秒に受けた最後の当たり（打ちの最初の当たりではない）。
        // どの種が 8 秒までに打たれて倒れるかは体の版で変わる（174 で種 9006 は倒れなくなった）ので、出る種まで順に見る。
        IReadOnlyList<DefenseStrike>? strikes = null;
        Dictionary<int, float> falls = [];
        (DefenseStrike Strike, DefenseEvent Hit)? decider = null;
        for (var seed = 9001; seed <= 9024 && decider is null; seed++)
        {
            (_, _, strikes, var ledger) = Run(withLedger: true, seed);
            Assert.IsTrue(DefenseSummary.Of(ledger!).Counts.GetValueOrDefault("決着の打ち") <= 1);
            falls = ledger!.Events.Where(e => e.Kind is DefenseEvent.Down or DefenseEvent.Death).GroupBy(e => e.Victim).ToDictionary(g => g.Key, g => g.Min(e => e.T));
            decider = DefenseSummary.Decider(strikes!, falls);
        }

        Assert.IsNotNull(decider, "種 9001〜9024 のどれかは、打たれて倒れて終わる");
        var (strike, hit) = decider.Value;
        Assert.AreNotEqual(hit.Attacker, hit.Victim);
        CollectionAssert.Contains(strike.Hits.ToList(), hit);
        var fell = falls.Values.Min();
        Assert.IsFalse(strikes!.SelectMany(s => s.Hits).Any(h => h.Victim == hit.Victim && h.T > hit.T && h.T <= fell + 1e-4f), "決着の当たりの後、倒れるまでに同じ側が受けた当たりは無い");
    }

    [TestMethod]
    public void TheSensitivityTable_JudgesWithTheScaledTolerance()
    {
        // 回帰: 感度の表が基準の許容値で決めた判定を数え、どの倍率でも同じ件数になっていた。
        // 倍率ごとの件数は、その許容値で当たった時の行を測り直した数と同じで、許容値を広げて減らない。
        var (_, _, strikes, ledger) = Run(withLedger: true);
        var summary = DefenseSummary.Of(ledger!);
        var tol = DefenseTolerances.Default;
        foreach (var (name, judge) in new (string, Func<DefenseSample, DefenseTolerances, bool>)[]
        {
            (nameof(DefenseTolerances.GripTolerance), DefenseJudge.Tracking),
            (nameof(DefenseTolerances.TipTolerance), DefenseJudge.StanceFormed),
            (nameof(DefenseTolerances.CoverRadius), DefenseJudge.HeadCovered),
        })
        {
            var what = name == nameof(DefenseTolerances.CoverRadius) ? "覆えている" : name == nameof(DefenseTolerances.TipTolerance) ? "できている" : "付いている";
            var previous = -1;
            foreach (var k in DefenseJudge.SweepScales)
            {
                var scaled = tol.Scaled(name, k);
                var expected = strikes!.Count(s => s.AtContact is { } a && judge(a, scaled));
                var key = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{name}×{k:0.##}|全部|{what}");
                var counted = summary.Counts.GetValueOrDefault(key);
                Assert.AreEqual(expected, counted, key);
                Assert.IsTrue(counted >= previous, $"{key}: 許容値を広げて減らない");
                previous = counted;
            }
        }
    }
}
