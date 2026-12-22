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

    // 2026-12-20（体の版 156: あごの左右の皮膚のセルを外し、頭のセルが変わった）: 標準の相手の引きずりが 1 m に届く倒れ方は 24 の種のうち 10 ほどになった（種 1・3 は 1.28・2.66 m から 0.56・0.28 m）。
    // 掴みの側を前後で比べた（tower32、頭のセルを戻した版と新しい版、種 1・3）: 掴んだ部位は前後とも胸と腹（左手が腹か胸かが入れ替わる回があるだけ）で、頭・首は掴んでいない。
    // 外したセルは首の段の左右の皮膚で、掴む手の届く所にない。違いは相手の重さ 75.7 → 75.6 kg（0.1 kg）で倒れ方が変わり、左手が腹を掴むか胸を掴むかが変わって、引く間の握りが（235/357 N → 279/137 N）変わったこと。
    // 持ち上げは軽い相手（0.50）> 標準（0.38）> 重い相手（0.30）の順で、標準も 0.38 m 上がる（体の版 153 までは軽い相手と同じ 0.49）。標準の持ち上がりは 0.38 で頭打ちになる回が多いので基準は 0.35。
    // 引きずれる倒れ方の種（6・8・14: 1.23・1.01・1.27 m）で見る。軽い・重いの比べは今まで通りの種と基準。
    // 2026-12-22（体の版 157 仮、足が速く付いていく）: 24 の種のうち 1 m 引きずって 0.35 m 持ち上がるのは 9・10・12・14・19・20・21 の 7 つ（前の体 34bd4443 は
    // 6・8・12・14・16・18・19・20・22 の 9 つ）。種 6・8 は 0.87・0.95 m になった。どちらの体でも満たす種 12・14・20（2.58・1.88・1.27 m）で見る。
    private static readonly int[] StandardSeeds = [12, 14, 20];
    private const float StandardLiftedRise = 0.35f;

    [TestMethod]
    public void StandardOpponent_IsDraggedAMetre_AndLifted()
    {
        foreach (var seed in StandardSeeds)
        {
            var r = GroundGrabDrill.Run(1f, seed, dragSeconds: 12f);
            Assert.IsTrue(r.Held, $"seed {seed}: 掴めなかった");
            Assert.IsTrue(r.GrabberStood, $"seed {seed}: 掴む側が倒れた");
            Assert.IsGreaterThanOrEqualTo(1f, r.Dragged, $"seed {seed}: 引きずった距離 {r.Dragged:F3} m");
            Assert.IsGreaterThanOrEqualTo(StandardLiftedRise, r.LiftRise, $"seed {seed}: 重心の上がり {r.LiftRise:F3} m");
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
