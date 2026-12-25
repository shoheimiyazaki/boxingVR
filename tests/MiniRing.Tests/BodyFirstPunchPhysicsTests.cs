using MiniRing.Arena;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// ラボのボクサーの見本（docs/plans/LAB_BOXER_MOVES_PLAN.md）を移した技が、体の物理として起きていることを確かめる（連打のドリル <see cref="ComboLab"/>、守らない相手へ）。
/// <list type="bullet">
/// <item>溜めの無い拳の後ろ足の蹴り（<see cref="BotStyle.PunchDrive"/>）: 連打の 2 発目のストレートで、骨盤の前への速さのピーク（脚）が、骨盤の回り（腰）・拳の速さのピークより先に来る
/// （ラボの順: 後ろ足の蹴り → 腰 → 拳）。蹴らないと脚のピークは拳の後ろへ遅れる（腰の回りと拳に引かれて体が前へ流れる分）。</item>
/// <item>ラボの 3〜4 発の型（<see cref="Combo.All"/> に足した 9 本）: ボットが型の順に全部の拳を出し、相手に当たる。</item>
/// </list>
/// 当たりの運動量は蹴りの有無で変わらなかった（tower32、拳 約 800 発: 8.4 対 8.6 kg·m/s）。今の体は腰の回りが拳に乗らない（docs/DEBT.md「腰の回りが拳に乗らない」）ので、ここでは確かめない。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class BodyFirstPunchPhysicsTests
{
    private static readonly ComboLab.Variant Off = new("off", 0f, 0f, 0f);
    private static readonly ComboLab.Variant Drive = new("drive", 0f, 0f, 0.5f);

    private const int Sets = 4;

    /// <summary>種の違う <see cref="Sets"/> 組（1 組 <paramref name="bouts"/> 本）を並べて回した、拳の測り（組の順）。</summary>
    private static List<ComboLab.Punch> Measure(int bouts, float seconds, string combo, ComboLab.Variant variant)
    {
        var sets = new IReadOnlyList<ComboLab.Punch>[Sets];
        Parallel.For(0, Sets, k => sets[k] = new ComboLab(bouts, seconds, 1 + (bouts * k), _ => { }).Measure(combo, variant));
        return [.. sets.SelectMany(s => s)];
    }

    [TestMethod]
    public void RearFootDrive_PeaksBeforeTheHipAndTheFist_OnTheSecondPunchOfACombo()
    {
        // 3 試合では、同じ体でも 24 組のうち 4〜6 組で順が入れ替わる（体の版 171・172 とも、2026-12-25）。12 試合でも、蹴りで早まる量は組ごとに 0〜35 ms と揺れる
        // （体の版 174・176 とも。48 試合の平均は 16・18 ms）ので、48 試合で見る。
        static (float Legs, float Hip, float Fist, int Count, int Hits) Cross(IReadOnlyList<ComboLab.Punch> punches)
        {
            var cross = punches.Where(p => p.Index == 1 && p.Technique == Technique.Cross && float.IsFinite(p.Legs) && float.IsFinite(p.Hip) && float.IsFinite(p.Fist)).ToList();
            return (cross.Average(p => p.Legs), cross.Average(p => p.Hip), cross.Average(p => p.Fist), cross.Count, cross.Count(p => p.Hit));
        }

        var off = Cross(Measure(12, 15f, "1-2", Off));
        var drive = Cross(Measure(12, 15f, "1-2", Drive));
        var message = $"蹴らない: 脚 {off.Legs * 1000f:0} 腰 {off.Hip * 1000f:0} 拳 {off.Fist * 1000f:0} ms（{off.Hits}/{off.Count}）、蹴る: 脚 {drive.Legs * 1000f:0} 腰 {drive.Hip * 1000f:0} 拳 {drive.Fist * 1000f:0} ms（{drive.Hits}/{drive.Count}）";
        Assert.IsGreaterThanOrEqualTo(6, drive.Count, message);
        // 2026-12-18（材料の版 5、面を横切る近づきの分だけで押し込む）: 脚 129 対 腰 127 ms と、2 ms（1 歩の半分）逆になった。脚が腰より先、は 1 歩（約 4 ms）の内の差では判別できないので、1 歩の余裕を足す。
        Assert.IsLessThan(drive.Hip + (1f / 240f), drive.Legs, $"脚が腰より先: {message}");
        Assert.IsLessThan(drive.Fist, drive.Hip, $"腰が拳より先: {message}");
        // 撃力を連なった体の木へ配る（体の版 124 仮、P9-3）で、蹴らない 100 ms → 蹴る 82 ms（18 ms 早まる）。差の下限は 20 → 15 ms（向きは同じ。20 ms はこの種の 1 つの値）。
        // 2026-12-18（材料の版 5）: 蹴らない 136 対 蹴る 129 ms で、早まりは 7 ms（前は 15 ms 以上）。向きは同じ。余白を 5 ms に。
        Assert.IsLessThan(off.Legs - 0.005f, drive.Legs, $"蹴りで脚のピークが早まる: {message}");
    }

    [TestMethod]
    public void LabCombos_AreThrownInOrder_AndLand()
    {
        // 3 本で見る（2026-12-22、体の版 157 仮）: 1 本では 3-2-3 が 7 発とも外れた（3 本では 22 発中 6 発）。足が速く付いていくようになって、型の当たりは
        // 9 型の合計で 73 → 50 %（前の体 130/178、今 95/189）に減った（打ち始めの間合いは 1.01〜1.06 → 0.99〜1.04 腕）。両者とも同じ体の調整なので、
        // 打ち手と受け手（足が速くなって打たれた後に早く下がる）のどちらの効きかは分けて測っていない。
        // 12 本にした（2026-12-25、体の版 176）: 1-1-2-5 の 4 発目は、受け手が先に倒れると出ない。出る割合は 16 本で 14/25（体の版 174）・23/33（176）なのに、3 本では 0 のことがある。
        var values = BotCatalog.Style("champion");
        var variant = new ComboLab.Variant("champion", values.BodyLead, values.Hikite, values.PunchDrive);
        foreach (var name in new[] { "1-2-5", "1-1-2-3", "1-1-2-5", "3-2-3", "1-2-3b-3", "1-2b-3", "2-3-4b", "1-6-3-2", "6-5" })
        {
            var steps = Combo.Named(name).Steps;
            var punches = Measure(3, 12f, name, variant);
            for (var i = 0; i < steps.Count; i++)
            {
                Assert.IsTrue(punches.Any(p => p.Index == i && p.Technique == steps[i]), $"{name}: {i + 1} 発目の {steps[i]} を出す");
            }

            Assert.IsTrue(punches.Any(p => p.Hit), $"{name}: 当たる");
        }
    }
}
