using System.Numerics;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 受けの形の式（<see cref="WeaponDefense.SolveParry"/>）: 選んだ形は、腕の届き・手首・交わる角の条件の内にあり、同じ入力なら同じ答え。
/// 来る向き（上・横・下・突き）で分けず、どれも同じ式の答えが条件を満たすことを確かめる。
/// </summary>
[TestClass]
public sealed class ParrySolverTests
{
    /// <summary>腕の長さ [m]（実物大の体の上腕 + 前腕）。</summary>
    private const float Reach = 0.6f;

    private static readonly Vector3 RightShoulder = new(-0.2f, 0f, 0f);
    private static readonly Vector3 LeftShoulder = new(0.2f, 0f, 0f);
    private static readonly MotionFrame Guard = FormSwordsman.Guard(WeaponKind.Katana);
    private static readonly float BladeLength = FormSwordsman.BladeLength(WeaponKind.Katana, Reach);

    /// <summary>自分は原点（肩の中心）で +Z を向いて立つ。頭は肩の 25 cm 上。</summary>
    private static FighterSense Sense(bool shoulders = true) =>
        new(new BodyFrame(Vector3.Zero, 0f), Reach, new Vector3(0f, 0.25f, 1.3f), new Vector3(0f, 0f, 1.3f), OpponentAlive: true,
            SelfHead: new Vector3(0f, 0.25f, 0f), SelfArmed: true, Ring: RingLayout.Weapons,
            SelfBody: shoulders ? new BodySense(LeftShoulder, RightShoulder, new Vector3(0f, -0.5f, 0f)) : default);

    /// <summary>握りから先までの線が <paramref name="velocity"/> で体の点 <paramref name="bodyPoint"/> へ来る（0.25 s 後）。</summary>
    private static WeaponThreat Blow(Vector3 hilt, Vector3 tip, Vector3 velocity, Vector3 bodyPoint)
    {
        var line = new WeaponLine(hilt, tip, velocity, velocity, hilt + new Vector3(0f, 0f, 0.3f), Reach * WeaponDefense.ShoulderReach, default);
        return new WeaponThreat(tip, velocity, 0.25f, bodyPoint, 1f, line);
    }

    /// <summary>上から頭・横から胴・下から腰・真っすぐの突き。</summary>
    private static IEnumerable<(string Name, WeaponThreat Threat)> Blows()
    {
        yield return ("上から頭", Blow(new Vector3(0f, 0.75f, 0.75f), new Vector3(0f, 0.85f, 0.2f), new Vector3(0f, -6f, -1f), new Vector3(0f, 0.25f, 0f)));
        yield return ("横から胴", Blow(new Vector3(0.6f, -0.1f, 0.7f), new Vector3(-0.1f, -0.15f, 0.55f), new Vector3(-1f, 0f, -6f), new Vector3(0f, -0.2f, 0f)));
        yield return ("下から腰", Blow(new Vector3(-0.3f, -0.8f, 0.7f), new Vector3(-0.2f, -0.6f, 0.1f), new Vector3(0.5f, 5f, -2f), new Vector3(0f, -0.45f, 0f)));
        yield return ("突き", Blow(new Vector3(-0.05f, 0.05f, 1.1f), new Vector3(-0.05f, 0.05f, 0.35f), new Vector3(0f, 0f, -6f), new Vector3(0f, 0f, 0f)));
    }

    [TestMethod]
    public void TheChosenPose_IsWithinReach_Wrist_AndCrossingLimits()
    {
        var defense = SwordDefense.Parrying;
        var fit = defense.ParryFit;
        var sense = Sense();
        var shoulderRight = RightShoulder / Reach;
        var shoulderLeft = LeftShoulder / Reach;
        foreach (var (name, threat) in Blows())
        {
            var solved = WeaponDefense.SolveParry(sense, threat, defense, BladeLength, SwordForms.KatanaSpacing, Guard.Blade, Guard.Right);
            Assert.AreEqual(0f, solved.Violation, $"{name}: 条件の内の形がある");
            var arm = solved.Right - shoulderRight;
            Assert.IsLessThanOrEqualTo(fit.Extension + 1e-4f, arm.Length(), $"{name}: 右の拳は右の肩から腕の届く内");
            var left = solved.Right - (solved.Axis * SwordForms.KatanaSpacing);
            Assert.IsLessThanOrEqualTo(fit.Extension + 1e-4f, Vector3.Distance(left, shoulderLeft), $"{name}: 左の拳も左の肩から届く");
            var wrist = MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(arm), solved.Axis), -1f, 1f));
            Assert.IsLessThanOrEqualTo(fit.MaxWrist + 1e-4f, wrist, $"{name}: 手首の開きの内");
            var incoming = Vector3.Normalize(threat.Line.Tip - threat.Line.Hilt);
            var cross = MathF.Acos(Math.Clamp(MathF.Abs(Vector3.Dot(solved.Axis, incoming)), 0f, 1f));
            Assert.IsGreaterThanOrEqualTo(fit.MinCross - 1e-4f, cross, $"{name}: 来る線と交わる角が下限より大きい（平行に近いと刃の上を滑る）");
            Assert.AreEqual(0f, Vector3.Dot(solved.Press, solved.Axis), 1e-4f, $"{name}: 押す向きは受ける刃に直角");
            Assert.AreEqual(0f, Vector3.Dot(solved.Press, incoming), 1e-4f, $"{name}: 押す向きは来る線に直角（線は線に沿って押せない）");
        }
    }

    [TestMethod]
    public void TheRightAngleBlade_WouldBeOutOfReach_WhereTheSolverStaysWithin()
    {
        // 上からの打ちを、来る刃と直角の刀で、決まった接触点（Forte）で迎えると、拳は肩から腕の長さを超える（ラボで物理の体が届かなかった形）。
        // 式は届く形を選ぶ: 直角の決め打ちより肩に近い。
        var defense = SwordDefense.Parrying;
        var (_, threat) = Blows().First();
        var sense = Sense();
        var solved = WeaponDefense.SolveParry(sense, threat, defense, BladeLength, SwordForms.KatanaSpacing, Guard.Blade, Guard.Right);
        var strict = defense with { Shape = ParryShape.Default with { MinCross = MathF.PI / 2f - 0.01f, ContactSpan = 0f, BindSpan = 0f, MaxWrist = MathF.PI, Extension = 10f } };
        var rightAngle = WeaponDefense.SolveParry(sense, threat, strict, BladeLength, SwordForms.KatanaSpacing, Guard.Blade, Guard.Right);
        var shoulder = RightShoulder / Reach;
        Assert.IsLessThan(Vector3.Distance(rightAngle.Right, shoulder), Vector3.Distance(solved.Right, shoulder) + 1e-4f);
        Assert.IsLessThanOrEqualTo(defense.ParryFit.Extension + 1e-4f, Vector3.Distance(solved.Right, shoulder));
    }

    [TestMethod]
    public void TheSameInputs_GiveTheSameBitsEveryTime()
    {
        var defense = SwordDefense.Continuous;
        foreach (var shoulders in new[] { true, false })
        {
            var sense = Sense(shoulders);
            foreach (var (name, threat) in Blows())
            {
                var a = WeaponDefense.Parry(sense, threat, defense, BladeLength, SwordForms.KatanaSpacing, Guard.Blade, Guard.Right);
                var b = WeaponDefense.Parry(sense, threat, defense, BladeLength, SwordForms.KatanaSpacing, Guard.Blade, Guard.Right);
                Assert.AreEqual(a, b, $"{name}: 同じ入力なら同じ受け");
            }
        }
    }

    [TestMethod]
    public void AOneHandedWeapon_IsNotHeldToTheLeftShoulder()
    {
        // 片手の武器（両手の間隔 0）の左手は盾・グローブの所へ別に動くので、右手を左の肩から届く所に縛らない: 体の右（-X）遠くへの受けでも、
        // 右の肩から届けば条件の内（2026-12-15 のレビュー: 左手の届きを片手でも数えて、右への受けを外れと見ていた）。
        var defense = SwordDefense.Parrying;
        var sense = Sense();
        var threat = Blow(new Vector3(-0.7f, 0.1f, 0.8f), new Vector3(-0.75f, 0.15f, 0.1f), new Vector3(0f, 0f, -6f), new Vector3(-0.1f, 0f, 0f));
        var oneHanded = WeaponDefense.SolveParry(sense, threat, defense, BladeLength, 0f, Guard.Blade, Guard.Right);
        Assert.AreEqual(0f, oneHanded.Violation, "片手なら右の肩からの届きと手首だけが条件");
        Assert.IsGreaterThan(defense.ParryFit.Extension, Vector3.Distance(oneHanded.Right, LeftShoulder / Reach), "右手は左の肩から腕の届きより遠くてよい");
    }

    [TestMethod]
    public void TheShapeValues_RoundTripThroughTheTextbookJson()
    {
        Assert.IsFalse(WeaponCatalog.Textbook(WeaponKind.Katana).ToJson().Contains("ParryFit", StringComparison.Ordinal), "ファイルの欄は Shape だけ（ParryFit は読み出しの便利な口）");
        var style = WeaponCatalog.Textbook(WeaponKind.Katana) with { Defense = SwordDefense.Parrying with { Shape = ParryShape.Default with { MinCross = 0.7f } } };
        var back = WeaponStyle.FromJson(style.ToJson());
        Assert.AreEqual(0.7f, back.Defense.ParryFit.MinCross);
        Assert.AreEqual(ParryShape.Default.MaxWrist, back.Defense.ParryFit.MaxWrist);
        Assert.AreEqual(ParryShape.Default, WeaponCatalog.Textbook(WeaponKind.Katana).Defense.ParryFit, "教科書の JSON に無ければ既定の値");
    }
}
