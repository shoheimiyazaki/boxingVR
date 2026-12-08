using System.Numerics;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// 体を先に動かす拳（2026-12-08、ラボのボクサーの見本: docs/plans/LAB_BOXER_MOVES_PLAN.md）の、共有の実行部（<see cref="TechniqueExecution"/>）の性質。
/// 体を先に（<see cref="BotStyle.BodyLead"/>）・引き手（<see cref="BotStyle.Hikite"/>）・溜めの無い拳の後ろ足の蹴り（<see cref="BotStyle.PunchDrive"/>）は、
/// どれも値 0 で今までと同じ目標を出し、値を入れると「脚・腰が拳より先」の順に目標が動く。物理として起きていることは <see cref="BodyFirstPunchPhysicsTests"/> が見る。
/// </summary>
[TestClass]
public sealed class BodyFirstPunchTests
{
    private const float Reach = 0.62f;
    private static readonly Vector3 Head = new(0f, 0.1f * Reach, 0f);
    private static readonly Vector3 Aim = new(0f, 0.12f * Reach, 1.1f * Reach);

    private static Vector3 Guard(Hand hand) => TechniqueExecution.Guard(hand, Hand.Left, Reach, Head, 1f, 1f, 1f, 0f);

    private static Vector3 Fist(PunchAction action, float bodyLead)
        => TechniqueExecution.Punch(TechniqueExecution.HandPhase(action, bodyLead), Hand.Right, Hand.Left, Guard(Hand.Right), Aim, Reach);

    [TestMethod]
    public void ZeroValues_GiveTheSameTargetsAsBefore()
    {
        foreach (var technique in Enum.GetValues<Technique>())
        {
            var spec = PunchBook.Default.Of(technique);
            foreach (var load in new[] { 0f, 0.1f, BotStyle.MaxTelegraph })
            {
                for (var t = -load; t <= spec.Duration; t += 0.01f)
                {
                    var action = new PunchAction(technique, spec, t, spec.Duration, false, Load: load);
                    Assert.AreEqual(TechniqueExecution.HandPhase(action), TechniqueExecution.HandPhase(action, 0f), $"{technique} load {load} t {t}");
                    Assert.AreEqual(Vector3.Zero, TechniqueExecution.GroundDrive(action, Vector3.UnitZ, 0f, 1f, 0f) - TechniqueExecution.GroundDrive(action, Vector3.UnitZ, 0f, 1f));
                }
            }
        }

        Assert.AreEqual(Guard(Hand.Left), TechniqueExecution.Hikite(Guard(Hand.Left), Vector3.One, 0f));
    }

    [TestMethod]
    public void BodyLead_HoldsTheFistAtGuard_ThenTheFistArrivesLater_AndTheTechniqueKeepsItsDuration()
    {
        var spec = PunchBook.Default.Of(Technique.Cross);
        const float lead = 0.04f;
        float ArrivalTime(float bodyLead)
        {
            for (var t = 0f; t < spec.Duration; t += 0.001f)
            {
                var fist = Fist(new PunchAction(Technique.Cross, spec, t, spec.Duration, false), bodyLead);
                if (fist.Z >= 0.95f * Fist(new PunchAction(Technique.Cross, spec, spec.Duration * PunchSpec.ArrivalShare, spec.Duration, false), 0f).Z)
                {
                    return t;
                }
            }

            return float.NaN;
        }

        // 体が先に動く間、拳の目標は構えのまま。
        Assert.AreEqual(Guard(Hand.Right), Fist(new PunchAction(Technique.Cross, spec, 0.5f * lead, spec.Duration, false), lead));
        // 拳はその分遅れて打ち抜く先へ着く（経路を残りの時間に詰めるので、遅れは lead より少し短い）。
        var delay = ArrivalTime(lead) - ArrivalTime(0f);
        Assert.IsTrue(delay > 0.5f * lead && delay <= lead + 0.002f, $"拳の着く遅れ {delay:F3} s（体を先に {lead} s）");
        // 技の終わりには同じく構えへ戻る（次の拳までの間は変わらない）。
        var end = Fist(new PunchAction(Technique.Cross, spec, spec.Duration - 1e-4f, spec.Duration, false), lead);
        Assert.IsLessThan(0.01f * Reach, Vector3.Distance(end, Guard(Hand.Right)), "技の時間の終わりで構えへ戻る");
    }

    [TestMethod]
    public void BodyLead_ShrinksWithTheWindUp_AFullyLoadedPunchIsUnchanged()
    {
        var spec = PunchBook.Default.Of(Technique.Cross);
        Assert.AreEqual(0.04f, TechniqueExecution.BodyLead(new PunchAction(Technique.Cross, spec, 0f, spec.Duration, false), 0.04f), 1e-6f);
        Assert.AreEqual(0.02f, TechniqueExecution.BodyLead(new PunchAction(Technique.Cross, spec, 0f, spec.Duration, false, Load: 0.5f * TechniqueExecution.FullLoad), 0.04f), 1e-6f);
        Assert.AreEqual(0f, TechniqueExecution.BodyLead(new PunchAction(Technique.Cross, spec, 0f, spec.Duration, false, Load: TechniqueExecution.FullLoad), 0.04f));
    }

    /// <summary>
    /// 半分溜めた拳: 溜めの終わり（時刻 0）をまたいで体を先に動かしても、拳の目標は体を先に動かさない拳より大きく跳ばない
    /// （時刻を負へ写すと、溜めた拳が溜めを巻き戻してから引き直していた。レビューの指摘の再発防止）。
    /// </summary>
    [TestMethod]
    public void BodyLead_OnAPartlyLoadedPunch_DoesNotReCock()
    {
        var spec = PunchBook.Default.Of(Technique.Cross);
        var load = 0.5f * TechniqueExecution.FullLoad;
        float LargestJump(float lead)
        {
            var previous = Fist(new PunchAction(Technique.Cross, spec, -load, spec.Duration, false, Load: load), lead);
            var largest = 0f;
            for (var t = -load + 0.001f; t <= spec.Duration; t += 0.001f)
            {
                var fist = Fist(new PunchAction(Technique.Cross, spec, t, spec.Duration, false, Load: load), lead);
                largest = MathF.Max(largest, Vector3.Distance(fist, previous));
                previous = fist;
            }

            return largest;
        }

        var plain = LargestJump(0f);
        var led = LargestJump(0.04f);
        Assert.IsLessThanOrEqualTo(plain + (0.002f * Reach), led, $"1 ms ごとの拳の目標の跳び: 体を先に {led:F4} m・先にしない {plain:F4} m");
        for (var t = 0f; t <= 0.04f; t += 0.001f)
        {
            var mapped = TechniqueExecution.HandPhase(new PunchAction(Technique.Cross, spec, t, spec.Duration, false, Load: load), 0.04f).Time;
            Assert.IsTrue(mapped >= -1e-3f, $"t {t:F3}: 体を先に動かす間の拳の時計 {mapped:F4} は溜めへ戻らない");
        }
    }

    /// <summary>
    /// 引き手は打つ手の側へ胴を先にひねる: 標準の体の腰・胴のひねりの目標は両手の目標の差から出る（<see cref="PunchMechanics.TorsoTwist"/>）ので、
    /// 前の手をあごへ引くと、右ストレートの拳が構えにある間（体を先に動かす間）から胴の目標が右肩を前へ回す向きへ動き、打ち出しの間ずっと大きい。
    /// フックでも同じ式で、打つ手の側へ回る（種類で分けない）。
    /// </summary>
    [TestMethod]
    public void Hikite_TurnsTheTorsoTarget_TowardThePunchingHand_BeforeTheFistMoves()
    {
        const float lead = 0.04f;
        const float maxTwist = 35f * MathF.PI / 180f;
        foreach (var technique in new[] { Technique.Cross, Technique.LeadHook, Technique.RearUppercut })
        {
            var spec = PunchBook.Default.Of(technique);
            var puncher = spec.Lead ? Hand.Left : Hand.Right;
            var other = spec.Lead ? Hand.Right : Hand.Left;
            var sign = puncher == Hand.Right ? 1f : -1f;
            var chin = TechniqueExecution.ChinGuard(other, Hand.Left, Reach, Head, 1f, 1f, 1f, 0f);
            for (var t = 0.005f; t <= spec.Duration * PunchSpec.OutboundShare; t += 0.005f)
            {
                var action = new PunchAction(technique, spec, t, spec.Duration, false);
                var fist = TechniqueExecution.Punch(TechniqueExecution.HandPhase(action, lead), puncher, Hand.Left, Guard(puncher), Aim, Reach);
                var plain = Guard(other);
                var pulled = TechniqueExecution.Hikite(plain, chin, TechniqueExecution.HikiteShare(action, lead));
                float Twist(Vector3 idle) => sign * (puncher == Hand.Right ? PunchMechanics.TorsoTwist(idle, fist, Reach, maxTwist) : PunchMechanics.TorsoTwist(fist, idle, Reach, maxTwist));
                if (puncher == Hand.Right)
                {
                    Assert.IsGreaterThan(Twist(plain), Twist(pulled) + 1e-6f, $"{technique} t {t:F3}: 引き手で打つ手の側へ回る");
                }
                else
                {
                    Assert.IsGreaterThanOrEqualTo(Twist(plain) - 1e-6f, Twist(pulled), $"{technique} t {t:F3}: 後ろの手は構えがあごの前なので、引き手で回りを減らさない");
                }
            }
        }
    }

    [TestMethod]
    public void PunchDrive_KicksForPunchesWithoutWindUp_ButNotForFeints()
    {
        var cross = PunchBook.Default.Of(Technique.Cross);
        var feint = PunchBook.Default.Of(Technique.Feint);
        var forward = Vector3.UnitZ;
        Assert.AreEqual(Vector3.Zero, TechniqueExecution.GroundDrive(new PunchAction(Technique.Cross, cross, 0.04f, cross.Duration, false), forward, 0f, 1f));
        var kick = TechniqueExecution.GroundDrive(new PunchAction(Technique.Cross, cross, 0.04f, cross.Duration, false), forward, 0f, 1f, 0.5f);
        Assert.AreEqual(0.5f, kick.Z, 1e-5f, "80 ms の山の頂（40 ms）で割合どおり");
        Assert.AreEqual(Vector3.Zero, TechniqueExecution.GroundDrive(new PunchAction(Technique.Feint, feint, 0.04f, feint.Duration, false), forward, 0f, 1f, 0.5f));
        // 溜めた拳は溜めの割合との大きい方（足し合わせない: 脚のバネは 1 本）。
        var loaded = new PunchAction(Technique.Cross, cross, 0.04f, cross.Duration, false, Load: TechniqueExecution.FullLoad);
        Assert.AreEqual(TechniqueExecution.GroundDrive(loaded, forward, 0f, 1f), TechniqueExecution.GroundDrive(loaded, forward, 0f, 1f, 0.5f));
    }

    [TestMethod]
    public void LabCombos_AreNamed()
    {
        foreach (var name in new[] { "1-2-5", "1-1-2-3", "1-1-2-5", "3-2-3", "1-2-3b-3", "1-2b-3", "2-3-4b", "1-6-3-2", "6-5" })
        {
            var steps = Combo.Named(name).Steps;
            Assert.IsGreaterThanOrEqualTo(2, steps.Count, name);
        }
    }
}
