using MiniRing.Grab;

namespace MiniRing.Tests;

/// <summary>
/// 倒れた相手を掴んで引きずる・持ち上げる（docs/GRAB.md、STAGES_PLAN §6.4a の完了の条件①）。掴む側の指令は同じ実行部（<see cref="GroundGrab"/>）で、
/// 相手の体重の比だけを変える。引けるか・持ち上がるかは、相手の質量・床の摩擦と、腕の筋（体の質量を借りる割合）・握り・脚の支え
/// （手にぶら下がる重さを脚が感じる: <see cref="Fighter.HandLoad"/>）だけで決まる。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class GroundGrabTests
{
    /// <summary>持ち上がったと見る、相手の重心の上がり [m]（上体が腰の高さほどへ起きる）。軽い・重いで同じ式。</summary>
    private const float LiftedRise = 0.4f;

    // 頭の側から胸を掴める倒れ方になる種（種 2 は横から近づいて腕が前へ伸び、どの体重でも持ち上がらない: docs/GRAB.md）。
    private static readonly int[] Seeds = [1, 3];

    [TestMethod]
    public void StandardOpponent_IsDraggedAMetre_AndLifted()
    {
        foreach (var seed in Seeds)
        {
            var r = GroundGrabDrill.Run(1f, seed, dragSeconds: 12f);
            Assert.IsTrue(r.Held, $"seed {seed}: 掴めなかった");
            Assert.IsTrue(r.GrabberStood, $"seed {seed}: 掴む側が倒れた");
            Assert.IsGreaterThanOrEqualTo(1f, r.Dragged, $"seed {seed}: 引きずった距離 {r.Dragged:F3} m");
            Assert.IsGreaterThanOrEqualTo(LiftedRise, r.LiftRise, $"seed {seed}: 重心の上がり {r.LiftRise:F3} m");
        }
    }

    [TestMethod]
    public void LightOpponent_IsLifted_HeavyOpponentIsNot()
    {
        foreach (var seed in Seeds)
        {
            var light = GroundGrabDrill.Run(0.6f, seed, dragSeconds: 0f);
            var heavy = GroundGrabDrill.Run(1.5f, seed, dragSeconds: 0f);
            Assert.IsTrue(light.Held && heavy.Held, $"seed {seed}: 掴めなかった");
            Assert.IsGreaterThanOrEqualTo(LiftedRise, light.LiftRise, $"seed {seed}: 軽い相手（体重の比 0.6）の重心の上がり {light.LiftRise:F3} m");
            Assert.IsLessThan(LiftedRise, heavy.LiftRise, $"seed {seed}: 重い相手（体重の比 1.5）の重心の上がり {heavy.LiftRise:F3} m");
        }
    }
}
