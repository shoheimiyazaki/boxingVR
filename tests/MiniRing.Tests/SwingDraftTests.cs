using System.Numerics;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Motion;
using MiniRing.Training;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>スタジオの技づくりの芯（<see cref="SwingDraft"/>）と、一本にならない理由（<see cref="SwingMeter.Explain"/>）。</summary>
[TestClass]
public sealed class SwingDraftTests
{
    private static SwingDraft Draft(string id) => SwingDraft.From(MoveExport.KatanaFlows().Single(m => m.Id == id));

    private static SwordMotion Motion(SwingDraft draft) => FormSwordsman.BuildFlow(WeaponLibrary.Get("bokken").Kind, draft.Move);

    [TestMethod]
    public void KeyFrames_AreTheFramesOfTheBuiltForm()
    {
        foreach (var id in new[] { "flow-men", "flow-kesa", "flow-kote-men" })
        {
            var draft = Draft(id);
            var motion = Motion(draft);
            for (var key = 0; key < draft.Keys.Count; key++)
            {
                var frame = draft.FrameOf(key, SwordForms.KatanaSpacing);
                var built = motion.Sample(draft.Keys[key].Time);
                Assert.IsLessThan(0.05f, Vector3.Distance(frame.Right, built.Right), $"{id} 鍵 {key}: 握り");
                Assert.IsLessThan(0.05f, MathF.Abs(frame.Twist - built.Twist), $"{id} 鍵 {key}: ひねり");
            }
        }
    }

    [TestMethod]
    public void WithHand_PutsTheKeyWhereItIsAsked_AndLeavesTheOthers()
    {
        var draft = Draft("flow-kesa");
        var before = draft.FrameOf(3, SwordForms.KatanaSpacing);
        var target = before.Right + new Vector3(0.05f, 0.1f, -0.04f);
        var edited = draft.WithHand(3, target, before.Blade, before.Edge, alignEdge: false);
        var after = edited.FrameOf(3, SwordForms.KatanaSpacing);
        Assert.IsLessThan(1e-4f, Vector3.Distance(target, after.Right));
        Assert.IsLessThan(1e-3f, Vector3.Distance(before.Blade, after.Blade));
        Assert.IsLessThan(1e-3f, Vector3.Distance(before.Edge, after.Edge));
        Assert.AreEqual(draft.Move.Cuts![0].Hand[2], edited.Move.Cuts![0].Hand[2]);
        Assert.AreEqual(before.Right, draft.FrameOf(3, SwordForms.KatanaSpacing).Right, "元の下書きは変わらない");
    }

    /// <summary>どの型のどの鍵を何回消しても、組み立てられない型にはならない（つないだ斬りの胴の鍵が前の斬りを追い越す編集は受け付けない）。</summary>
    [TestMethod]
    public void RemovingKeys_NeverLeavesAFormThatCannotBeBuilt()
    {
        foreach (var move in MoveExport.KatanaFlows())
        {
            for (var key = 0; key < SwingDraft.From(move).Keys.Count; key++)
            {
                var draft = SwingDraft.From(move);
                for (var i = 0; i < 4 && key < draft.Keys.Count; i++)
                {
                    draft = draft.Remove(key);
                    _ = MiniRing.Bots.FormSwordsman.BuildFlow(WeaponKind.Katana, draft.Move);
                }
            }
        }
    }

    [TestMethod]
    public void AlignEdge_KeepsTheTextbookEdges_AndCorrectsATurnedOne()
    {
        foreach (var id in new[] { "flow-men", "flow-kesa", "flow-do", "flow-gyaku-do", "flow-kote", "flow-tsuki" })
        {
            var draft = Draft(id);
            var aligned = draft.AlignEdge(0);
            for (var i = 0; i < draft.Move.Cuts![0].Hand.Length; i++)
            {
                Assert.IsGreaterThan(0.99f, Vector3.Dot(Vector3.Normalize(draft.Move.Cuts[0].Hand[i].Side), aligned.Move.Cuts![0].Hand[i].Side), $"{id} 鍵 {i}");
            }
        }

        var men = Draft("flow-men");
        var frame = men.FrameOf(4, SwordForms.KatanaSpacing);
        var flat = Vector3.Cross(frame.Blade, frame.Edge); // 平打ち
        var turned = men.WithHand(4, frame.Right, frame.Blade, flat, alignEdge: false);
        Assert.IsLessThan(0.01f, MathF.Abs(Vector3.Dot(frame.Edge, turned.FrameOf(4, SwordForms.KatanaSpacing).Edge)));
        Assert.IsGreaterThan(0.99f, Vector3.Dot(frame.Edge, men.WithHand(4, frame.Right, frame.Blade, flat, alignEdge: true).FrameOf(4, SwordForms.KatanaSpacing).Edge));
    }

    [TestMethod]
    public void WithTime_KeepsTheOrder_AndMovesTheBodyAlong()
    {
        var draft = Draft("flow-kesa");
        var key = 2; // 0.31 秒: 胴・腰・脚も同じ時刻に鍵を持つ
        var moved = draft.WithTime(key, draft.Keys[key].Time + 0.05f);
        Assert.AreEqual(draft.Keys[key].Time + 0.05f, moved.Keys[key].Time, 1e-5f);
        Assert.AreEqual(draft.BodyOf(key).Lean, moved.BodyOf(key).Lean, 1e-4f, "体の鍵も一緒に動く");
        Assert.AreEqual(draft.Keys[key + 1].Time, moved.Keys[key + 1].Time);
        foreach (var time in new[] { -1f, 99f })
        {
            var clamped = draft.WithTime(key, time).Keys.Select(k => k.Time).ToArray();
            CollectionAssert.AreEqual(clamped.Order().Distinct().ToArray(), clamped, "隣の鍵は追い越さない");
        }

        var combo = Draft("flow-kote-men");
        var first = combo.Keys.Select((k, i) => (k, i)).First(x => x.k.Cut == 1).i;
        var later = combo.WithTime(first, combo.Keys[first].Time + 0.1f);
        Assert.AreEqual(combo.End + 0.1f, later.End, 1e-4f, "つないだ斬りは全部がずれる");
    }

    [TestMethod]
    public void EveryEdit_StaysAFormTheBotCanRun()
    {
        foreach (var id in new[] { "flow-men", "flow-tsuki", "flow-tsubame", "flow-men-do" })
        {
            var draft = Draft(id);
            for (var key = 0; key < draft.Keys.Count; key++)
            {
                _ = Motion(draft.Insert(key).Draft);
                _ = Motion(draft.Remove(key));
                _ = Motion(draft.WithStrikeAt(key));
                _ = Motion(draft.WithBody(key, new SwingBody(0.3f, 0.2f, -0.1f, 0.1f, 0.1f)));
                var body = draft.WithBody(key, new SwingBody(0.3f, 0.2f, -0.1f, 0.1f, 0.1f)).BodyOf(key);
                Assert.AreEqual(0.3f, body.Lean, 1e-4f);
                Assert.AreEqual(0.1f, body.Drop, 1e-4f);
            }
        }

        var small = Draft("flow-men");
        for (var i = 0; i < 20; i++) { small = small.Remove(small.Keys.Count - 1); }
        Assert.AreEqual(2, small.Keys.Count);
        _ = Motion(small);
    }

    [TestMethod]
    public void TheStudioLine_IsTheLineOfTheOrganization()
        => Assert.AreEqual(MiniRing.Arena.Organizations.Get("vkf").Match.Points, PointRules.Bokuto);

    [TestMethod]
    public void Explain_SaysNothingForAPoint_AndNamesEachMiss()
    {
        var men = new StrikeReading(HitZone.Head, BodyPartKind.Head, 12f, 0.2f, 10f, 85f, 0f, 60f);
        Assert.AreEqual("", SwingMeter.Explain(men, PointRules.Bokuto));
        StringAssert.Contains(SwingMeter.Explain(men with { Speed = 5f }, PointRules.Bokuto), "遅い");
        StringAssert.Contains(SwingMeter.Explain(men with { EdgeDegrees = 80f }, PointRules.Bokuto), "刃筋");
        StringAssert.Contains(SwingMeter.Explain(men with { FromTip = 0.7f }, PointRules.Bokuto), "近すぎ");
        StringAssert.Contains(SwingMeter.Explain(men with { Zone = HitZone.Shoulder }, PointRules.Bokuto), "的");
        StringAssert.Contains(SwingMeter.Explain(null, PointRules.Bokuto), "当たっていない");
    }
}

/// <summary>試し切り 1 回（<see cref="SwingTrial"/>）が、試合と同じ体と実行で起きること。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class SwingTrialTests
{
    private static (SwingOutcome? Result, StalkState? Bamboo) Swing(string id, WeaponKind weapon, SwingOpponent opponent, Func<SwingDraft, SwingDraft>? edit = null)
    {
        var fighter = CharacterRoster.All.First(c => c.Id == "jin");
        var draft = SwingDraft.From(MoveExport.KatanaFlows().Single(m => m.Id == id));
        var body = CharacterBout.For(fighter, CharacterRoster.All.First(c => c.Id != "jin"), 1, referee: false);
        return SwingTrial.Run(body, weapon, (edit?.Invoke(draft) ?? draft).Move, opponent, SwingTrial.StandoffOf(weapon, id));
    }

    [TestMethod]
    public void TheSameForm_GivesTheSameResult_AndASlowerOneIsSlower()
    {
        var bokken = WeaponLibrary.Get("bokken").Kind;
        var first = Swing("flow-men", bokken, SwingOpponent.Bare).Result!;
        Assert.AreEqual(first, Swing("flow-men", bokken, SwingOpponent.Bare).Result);
        Assert.IsNotNull(first.Hit, "立っている相手に当たる");
        // 振り下ろしの鍵の間を 2 倍に伸ばすと、同じ道をゆっくり通る。
        var slow = Swing("flow-men", bokken, SwingOpponent.Bare, d =>
        {
            for (var key = d.Keys.Count - 1; key >= 3; key--) { d = d.WithTime(key, d.Keys[2].Time + ((d.Keys[key].Time - d.Keys[2].Time) * 2f)); }
            return d;
        }).Result!;
        Assert.IsLessThan(first.PeakTip, slow.PeakTip, $"{slow.PeakTip} m/s < {first.PeakTip} m/s");
    }

    [TestMethod]
    public void TurningThePathTowardTheHead_MakesTheMenAPoint()
    {
        var bokken = WeaponLibrary.Get("bokken").Kind;
        var raw = Swing("flow-men", bokken, SwingOpponent.Bare).Result!;
        Assert.IsNull(raw.Point, "素の面は頭の横を抜けて体に当たる");
        Assert.AreNotEqual("", raw.Why, "足りない理由を言う");
        var turned = Swing("flow-men", bokken, SwingOpponent.Bare, d => d.Turned(0.25f)).Result!;
        Assert.AreEqual("MEN", turned.Point?.Name, turned.Why);
        Assert.AreEqual("", turned.Why);
    }

    [TestMethod]
    public void EveryOpponent_CanBeStruckAt()
    {
        var bokken = WeaponLibrary.Get("bokken").Kind;
        foreach (var opponent in new[] { SwingOpponent.Guard, SwingOpponent.Defend })
        {
            var result = Swing("flow-men", bokken, opponent).Result;
            Assert.IsNotNull(result, $"{opponent}: 振れた");
            Assert.IsGreaterThan(5f, result.PeakTip);
        }

        var (cut, bamboo) = Swing("flow-kesa", WeaponKind.Katana, SwingOpponent.Bamboo);
        Assert.IsNotNull(cut);
        Assert.IsGreaterThan(0, bamboo!.CellsLost, "刀は竹に食い込む");
    }

    /// <summary>出ばな: 中段で待つ相手には出ず、振りかぶりが始まってから、相手の打ちが着く前に突きが届く。</summary>
    [TestMethod]
    public void AgainstARaisingOpponent_TheThrustWaitsForTheRaise_AndArrivesBeforeTheCut()
    {
        const float dt = 1f / 240f;
        var bokken = WeaponLibrary.Get("bokken").Kind;
        var body = CharacterBout.For(CharacterRoster.Get("jin"), CharacterRoster.Get("konrad"), 1, referee: false);
        var trial = new SwingTrial(bokken, MoveExport.KatanaFlows().Single(m => m.Id == "flow-tsuki"), SwingTrial.ArmReachOf(body.PlayerBody), SwingOpponent.Raise);
        RaisingOpponent? raising = null;
        var corners = SwingTrial.Corners(body, bokken, trial.Gap, SwingOpponent.Raise, trial);
        using var game = new BoxingGame(seed: 1, corners: corners with { Cpu = seed => raising = (RaisingOpponent)corners.Cpu(seed) });
        trial.Bind(game);
        var (raised, thrust, mine, theirs) = (-1f, -1f, -1f, -1f);
        for (var t = 0f; !trial.Done; t += dt)
        {
            game.Step(default, dt);
            trial.Observe(dt);
            raised = raised < 0f && raising!.Striking ? t : raised;
            thrust = thrust < 0f && trial.Striking ? t : thrust;
            mine = mine < 0f && game.WeaponHits.Any(h => h.Attacker == game.Player) ? t : mine;
            theirs = theirs < 0f && game.WeaponHits.Any(h => h.Attacker == game.Cpu) ? t : theirs;
        }

        Assert.IsGreaterThan(0f, raised, "相手が振りかぶる");
        Assert.IsGreaterThan(raised, thrust, "振りかぶる前には出ない");
        Assert.IsLessThan(raised + 0.25f, thrust, "振りかぶりの途中で出る");
        Assert.IsGreaterThan(0f, mine, "届く");
        Assert.IsTrue(theirs < 0f || mine < theirs, $"相手の打ちより先に届く（自分 {mine:F2} s、相手 {theirs:F2} s）");
    }
}

/// <summary>調査用: 教科書の型を木刀で相手へ出した一覧。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class SwingTrialProbe
{
    private static readonly string[] Turnable = ["flow-men", "flow-kote", "flow-kesa"];

    [TestMethod]
    public void Table()
    {
        var bokken = WeaponLibrary.Get("bokken").Kind;
        var fighter = CharacterRoster.All.First(c => c.Id == "jin");
        var body = CharacterBout.For(fighter, CharacterRoster.All.First(c => c.Id != "jin"), 1, referee: false);
        var jobs = (from id in Turnable
                    from opponent in new[] { SwingOpponent.Guard, SwingOpponent.Bare }
                    from yaw in new[] { -0.2f, -0.1f, 0.1f, 0.15f, 0.2f, 0.25f, 0.3f, 0.35f }
                    let move = SwingDraft.From(MoveExport.KatanaFlows().Single(m => m.Id == id)).Turned(yaw).Move
                    select (move, opponent, standoff: SwingTrial.StandoffOf(bokken, id), yaw)).ToArray();
        var lines = new string[jobs.Length];
        Parallel.For(0, jobs.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
        {
            var (move, opponent, standoff, yaw) = jobs[i];
            var (r, b) = SwingTrial.Run(body, bokken, move, opponent, standoff);
            lines[i] = $"{move.Id,-16} {opponent,-6} 回し {yaw,5:0.00} {(r is null ? "振れず" : $"{r.PeakTip,5:0.0} m/s {r.Point?.Name ?? "-",-5} {r.Hit?.Zone} {r.Hit?.Speed:0.0} m/s 先 {r.Hit?.FromTip:0.00} 刃筋 {r.Hit?.EdgeDegrees:0} 脇 {r.Hit?.FlankDegrees:0} @{r.HitAt:0.00} 削 {r.Cells} {(r.Clash ? "刀" : "")}")} {(b is null ? "" : $"竹 {b.CellsLost} {b.Cut}")}";
        });
        foreach (var line in lines) { Console.WriteLine(line); }
    }
}
