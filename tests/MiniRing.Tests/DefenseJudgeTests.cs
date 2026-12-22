using System.Numerics;
using MiniRing.Training;

namespace MiniRing.Tests;

/// <summary>
/// 守りの言葉の定義（<see cref="DefenseJudge"/>、docs/WEAPON_DEFENSE.md §31）: 頭から見た向き（右が右）、頭の上の覆い、刃どうしの離れ、
/// 「できている」（実測）と重み（代理）が別の量であること、許容値を広げると件数が減らないこと。
/// </summary>
[TestClass]
public sealed class DefenseJudgeTests
{
    private static DefenseSample Sample(HeadVec grip, HeadVec tip, HeadVec? command = null, HeadVec? commandTip = null, HeadVec? guard = null, HeadVec? guardTip = null, float weight = 0f) =>
        new(0f, 0, DefenseSample.PathStance, null, 0f, false, false, false, false, weight, false, -1f, 0f, 0f, -1f, null,
            grip, tip, command, commandTip, guard, guardTip, null, null, default, null, -1f, 2f, 1.7f, 1.7f);

    [TestMethod]
    public void RaisedFormed_ComparesWithTheFullRaisedStance_NotTheBlendedTarget()
    {
        // 重みで混ざった今の目標（低い構え）に体があれば「できている」だが、上段の構えの完成形からは遠い（9116 の 8.6〜9.0 s）。
        var low = new HeadVec(0f, -0.5f, 0.5f);
        var lowTip = new HeadVec(0f, 0f, 1.5f);
        var high = new HeadVec(-0.26f, 0.03f, 0.46f);
        var highTip = new HeadVec(0.53f, 0.90f, 0.30f);
        var tol = DefenseTolerances.Default;
        var atLow = Sample(low, lowTip, guard: low, guardTip: lowTip, weight: 0.3f) with { RaisedGrip = high, RaisedTip = highTip };
        Assert.IsTrue(DefenseJudge.StanceFormed(atLow, tol));
        Assert.IsFalse(DefenseJudge.RaisedFormed(atLow, tol));
        var atHigh = atLow with { Grip = high, Tip = highTip };
        Assert.IsTrue(DefenseJudge.RaisedFormed(atHigh, tol));
        Assert.IsFalse(DefenseJudge.RaisedFormed(atHigh with { RaisedGrip = null, RaisedTip = null }, tol), "上段の構えを重ねない設定では数えない");
    }

    [TestMethod]
    public void Stopped_NeedsTheirBladeClosingIn_NotJustATouch()
    {
        // 刃どうしが触れて体へ入らなくても、相手の切っ先が頭・胸へ迫っていなければ止めたと数えない（9015 の 22.58 s: 離れていく刃に触れただけ）。
        var tol = DefenseTolerances.Default;
        var clash = new DefenseEvent(1f, DefenseEvent.Clash, -1, -1, "Weapon", 1f, default, default);
        DefenseStrike Strike(float closing) => new(1, "x", 0f, 1f, DefenseStrike.Blocked, 1f, null, clash,
            Sample(default, new HeadVec(0f, 1f, 0f)) with { OpponentClosing = closing },
            false, false, false, 0f, 0f, null, null, null, null, null, null, null, -1f, 0f, 0f, [], 0f);
        Assert.IsFalse(DefenseJudge.Stopped(Strike(-2f), tol), "離れていく刃");
        Assert.IsFalse(DefenseJudge.Stopped(Strike(tol.ThreatSpeed * 0.9f), tol), "迫る速さが許容値に届かない");
        Assert.IsTrue(DefenseJudge.Stopped(Strike(tol.ThreatSpeed * 1.1f), tol), "迫る刃を刃で止めた");
        Assert.IsFalse(DefenseJudge.Stopped(Strike(9f) with { Outcome = DefenseStrike.BlockedThenLanded }, tol), "体へ入った打ちは止めていない");
    }

    [TestMethod]
    public void HeadVec_RightIsTheBodysRight_NotLocalX()
    {
        // 体の枠のローカルは +X が左（BodyFrame.Right はヨー 0 で −X）。頭から体の右へ 1 腕の点は「右 +1」。
        foreach (var yaw in new[] { 0f, 0.7f, -2.1f })
        {
            var frame = new BodyFrame(new Vector3(1f, 1.2f, -3f), yaw);
            var head = new Vector3(1.1f, 1.7f, -2.9f);
            const float Reach = 0.62f;
            var right = HeadVec.FromWorld(frame, head, head + (frame.Right * Reach), Reach);
            var forward = HeadVec.FromWorld(frame, head, head + (frame.Forward * Reach), Reach);
            Assert.AreEqual(1f, right.Right, 1e-4f, $"yaw {yaw}: 右");
            Assert.AreEqual(0f, right.Forward, 1e-4f);
            Assert.AreEqual(1f, forward.Forward, 1e-4f, $"yaw {yaw}: 前");
            Assert.AreEqual(0f, forward.Right, 1e-4f);
            // 体の枠のローカル（+X が左）からの変換も同じ向き
            var local = frame.WorldToLocal(head + (frame.Right * Reach)) / Reach;
            Assert.AreEqual(1f, HeadVec.FromLocal(local, frame.WorldToLocal(head) / Reach).Right, 1e-4f);
        }
    }

    [TestMethod]
    public void CoverDistance_IsTheHorizontalGapOfTheBladeAboveTheHead()
    {
        // 頭の真上を左右に横切る刃は 0、頭の前を通る刃は前の離れ、頭より低い刃は覆わない（+∞）。
        Assert.AreEqual(0f, DefenseJudge.CoverDistance(new HeadVec(-0.6f, 0.4f, 0f), new HeadVec(0.6f, 0.4f, 0f), 0.15f), 1e-5f);
        Assert.AreEqual(0.5f, DefenseJudge.CoverDistance(new HeadVec(-0.6f, 0.4f, 0.5f), new HeadVec(0.6f, 0.4f, 0.5f), 0.15f), 1e-5f);
        Assert.IsTrue(float.IsPositiveInfinity(DefenseJudge.CoverDistance(new HeadVec(-0.6f, 0.1f, 0f), new HeadVec(0.6f, 0.1f, 0f), 0.15f)));
        // 斜めの刃は、高さより上の部分だけを見る: 握りは頭の真下の高さ 0（覆わない）、切っ先は右 0.6・上 0.6。高さ 0.3 で切ると右 0.3 から先。
        Assert.AreEqual(0.3f, DefenseJudge.CoverDistance(new HeadVec(0f, 0f, 0f), new HeadVec(0.6f, 0.6f, 0f), 0.3f), 1e-4f);
    }

    [TestMethod]
    public void SegmentDistance_MatchesKnownCases()
    {
        Assert.AreEqual(1f, DefenseJudge.SegmentDistance(new Vector3(-1, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 1, -1), new Vector3(0, 1, 1)), 1e-5f, "ねじれの位置で交わらない線分");
        Assert.AreEqual(0f, DefenseJudge.SegmentDistance(new Vector3(-1, 0, 0), new Vector3(1, 0, 0), new Vector3(0, -1, 0), new Vector3(0, 1, 0)), 1e-5f, "交わる");
        Assert.AreEqual(MathF.Sqrt(2f), DefenseJudge.SegmentDistance(new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(2, 1, 0), new Vector3(3, 1, 0)), 1e-5f, "端どうし");
    }

    [TestMethod]
    public void Formed_IsMeasuredFromTheBody_NotFromTheWeight()
    {
        // 脳の重みが 1 でも、体が構えの目標から離れていれば「できていない」。重みが 0 でも体がそこにあれば「できている」（2026-12-21 の取り違え 1）。
        var guard = new HeadVec(-0.26f, 0.03f, 0.46f);
        var guardTip = new HeadVec(0.53f, 0.90f, 0.30f);
        var away = Sample(new HeadVec(0.2f, -0.6f, 0.8f), new HeadVec(0.4f, -0.1f, 1.8f), guard: guard, guardTip: guardTip, weight: 1f);
        var there = Sample(guard + new HeadVec(0.05f, 0f, 0f), guardTip, guard: guard, guardTip: guardTip, weight: 0f);
        var tol = DefenseTolerances.Default;
        Assert.IsFalse(DefenseJudge.StanceFormed(away, tol));
        Assert.IsTrue(DefenseJudge.StanceFormed(there, tol));
        // 構えの目標が無い（剣士のボットでない）なら、できているとは言わない
        Assert.IsFalse(DefenseJudge.StanceFormed(Sample(guard, guardTip), tol));
    }

    [TestMethod]
    public void Tracking_ComparesWithTheCommandOfThatStep()
    {
        var grip = new HeadVec(0f, -0.4f, 0.6f);
        var tip = new HeadVec(0.2f, 0.5f, 1.2f);
        var tol = DefenseTolerances.Default;
        Assert.IsTrue(DefenseJudge.Tracking(Sample(grip, tip, grip, tip), tol));
        Assert.IsFalse(DefenseJudge.Tracking(Sample(grip, tip, grip + new HeadVec(0f, 0f, 0.5f), tip), tol), "握りが命令から 0.5 腕");
        Assert.IsFalse(DefenseJudge.Tracking(Sample(grip, tip), tol), "命令に武器の向きが無ければ付いているとは言わない");
    }

    [TestMethod]
    public void WideningATolerance_NeverLowersTheCount()
    {
        // 感度の表の前提: 許容値を広げると「できている」「覆えている」の件数は減らない（単調）。
        var rng = new Random(7);
        // 体の刃は目標（命令・構え）のまわり 0〜0.6 腕に散らす（許容値の 0.5〜2 倍をまたぐ）。覆いは頭の上の高さで前後に散らす。
        HeadVec Near(HeadVec at) => at + new HeadVec((float)((rng.NextDouble() - 0.5) * 0.7), (float)((rng.NextDouble() - 0.5) * 0.7), (float)((rng.NextDouble() - 0.5) * 0.7));
        var grip = new HeadVec(-0.26f, 0.35f, 0.2f);
        var tip = new HeadVec(0.53f, 0.6f, 0.1f);
        var samples = Enumerable.Range(0, 400).Select(_ => Sample(Near(grip), Near(tip), grip, tip, grip, tip)).ToList();
        var tol = DefenseTolerances.Default;
        foreach (var (name, count) in new (string, Func<DefenseTolerances, int>)[]
        {
            (nameof(DefenseTolerances.GripTolerance), t => samples.Count(s => DefenseJudge.StanceFormed(s, t))),
            (nameof(DefenseTolerances.TipTolerance), t => samples.Count(s => DefenseJudge.Tracking(s, t))),
            (nameof(DefenseTolerances.CoverRadius), t => samples.Count(s => DefenseJudge.HeadCovered(s, t))),
        })
        {
            var row = DefenseJudge.Sweep(tol, count, [name]).Single();
            for (var i = 1; i < row.Counts.Length; i++)
            {
                Assert.IsTrue(row.Counts[i] >= row.Counts[i - 1], $"{name}: {string.Join(",", row.Counts)}");
            }

            Assert.IsTrue(row.Counts[^1] > row.Counts[0], $"{name}: 広げると数が変わる（感度が 0 の表は出さない）: {string.Join(",", row.Counts)}");
        }
    }

    [TestMethod]
    public void Scaled_ChangesOnlyTheNamedTolerance()
    {
        var tol = DefenseTolerances.Default;
        foreach (var name in DefenseTolerances.Names)
        {
            var scaled = tol.Scaled(name, 2f);
            foreach (var other in DefenseTolerances.Names)
            {
                var before = (float)typeof(DefenseTolerances).GetProperty(other)!.GetValue(tol)!;
                var after = (float)typeof(DefenseTolerances).GetProperty(other)!.GetValue(scaled)!;
                Assert.AreEqual(other == name ? before * 2f : before, after, 1e-6f, $"{name} を 2 倍 → {other}");
            }
        }

        Assert.Throws<ArgumentException>(() => tol.Scaled("Nope", 2f));
    }
}
