using MiniRing.Body;
using System.Numerics;
using MiniRing.Arena;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// 蹴りで振られる脚の関節が開かない（2026-11-25、ユーザーの指摘「つま先がかかとから離れないように。蹴りで大きな隙間ができる」）。
/// つま先の蝶番の位置の拘束が柔らかい（10.72 Hz）と、足を振る間につま先が母指球の点から 9〜44 cm 開いた。
/// 肘と同じ固さ（<see cref="FighterTuning.ToeHingeHz"/>）では、足が相手に触れる前の振りの間は数 mm〜2 cm。足首・膝の開きは測って出すだけ（docs/plans/TOE_GAP_STUDY.md の残り）。
/// 当たった瞬間の開き（止める力積が足だけに掛かる）は docs/plans/TOE_GAP_STUDY.md の残り。
/// </summary>
[TestClass]
[TestCategory("L2")]
[TestCategory("slow")]
public sealed class LegJointGapTests
{
    internal static (float Toe, float Ankle, float Knee) SwingGaps(FighterTuning tuning, KickShin.Height h, bool rear)
    {
        var tunes = KickTunes.Load(h.File);
        var tune = rear ? tunes.Rear : tunes.Front;
        var spec = KickSpec.Of(h.Technique) with { Tunes = new KickTunes(tune, tune) };
        var foot = rear ? Footwork.Rear : Footwork.Lead;
        var heelHalf = tuning.HalfExtents.Foot;
        float toe = 0f, ankle = 0f, knee = 0f;
        var touched = false;
        KickMocap.Doll(BodyBuild.Standard, spec, rear ? Hand.Right : Hand.Left, tune.Standoff, tune.Seconds, 1, (game, _, time) =>
        {
            touched |= game.RecentHits.Any(x => x.Kick); // RecentCuts は最初の歩から空でなく、足したままでは何も測れていなかった（2026-12-08、P3 で直した）
            if (touched || time > tune.Seconds)
            {
                return;
            }

            var me = game.Player;
            var heel = game.World.GetState(me.HeelId(foot));
            var tip = game.World.GetState(me.ToeId(foot));
            toe = MathF.Max(toe, Vector3.Distance(heel.Position + Vector3.Transform(FootGeometry.BallOnHeel(heelHalf), heel.Orientation),
                tip.Position + Vector3.Transform(FootGeometry.BallOnToe(heelHalf), tip.Orientation)));
            foreach (var joint in new[] { HumanoidRagdoll.RagdollJoint.LeftAnkle, HumanoidRagdoll.RagdollJoint.RightAnkle })
            {
                ankle = MathF.Max(ankle, me.JointGap(joint) ?? 0f);
            }

            foreach (var joint in new[] { HumanoidRagdoll.RagdollJoint.LeftKnee, HumanoidRagdoll.RagdollJoint.RightKnee })
            {
                knee = MathF.Max(knee, me.JointGap(joint) ?? 0f);
            }
        }, tuning: tuning);
        return (toe, ankle, knee);
    }

    [TestMethod]
    public void AKickingLeg_StaysJoinedWhileItSwings()
    {
        var mid = KickShin.Heights.First(x => x.File == "roundhouse_mid");
        var now = SwingGaps(FighterTuning.Default, mid, rear: true);
        Console.WriteLine($"振りの間の最大の開き（中段・後ろの足）: つま先 {now.Toe * 1000f:0} mm・足首 {now.Ankle * 1000f:0} mm・膝 {now.Knee * 1000f:0} mm");
        Assert.IsLessThan(0.03f, now.Toe, "the toe stays on its hinge at the ball of the foot");
        // 体の版 119（P3）: 股・膝・足首の位置の拘束を 20 Hz に。8.94 / 10.72 Hz の体では、蹴りの振りで膝 68 mm・足首 63 mm 開いた（測り直して判明: 以前の測り方は
        // 最初の歩で測りを止めていて 0 mm と出ていた）。上限はその半分。
        Assert.IsLessThan(0.034f, now.Knee, "the knee stays at most half as open as with the built-in 8.94 Hz spring (68 mm)");
        Assert.IsLessThan(0.032f, now.Ankle, "the ankle stays at most half as open as with the built-in 10.72 Hz spring (63 mm)");
    }
}
