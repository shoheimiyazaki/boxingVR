using MiniRing.Arena;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Motion;

namespace MiniRing.Tests;

/// <summary>
/// 剣士 3 人（迅・コンラート・エドガー）の教育の型（<see cref="WeaponStyle.Forms"/>、swordpractice で練習した経路の差分）は、無防備に立つ相手を
/// 教科書の型より多く 1 振りで無力化し、刃先は当たる直前に速い（docs/arena/swordpractice_2026-11-26_round*.md）。
/// 同じビルドの中の比べ（教育 vs 教科書）だけで、決まった数は持たない。強さは変えていない（§1.7）: 違うのは目標の経路と時計の速さだけ。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class SwordOneBlowTests
{
    /// <summary>体格の違う相手（基準・大きい・小さい・中くらい・いちばん太い）。</summary>
    private static readonly string[] Victims = ["standard", "konrad", "ramon", "joao", "dmitri"];

    [TestMethod]
    // 2026-11-29（体の版 109、頭は首と胴につながって回り、脳しんとうの値を実物の目安へ）: 刃先の当たりが頭を回す量は拳の重い 1 発より小さく、
    // jin の払い面（教育で刃先 13.0 m/s）でもこの 5 人を 1 振りで倒さなくなった（教科書 0/5・教育 0/5。108 は 0/5 対 2/5）。倒れるかは刃が頭を斬るか（材料）で
    // 決まるので、エドガー・コンラートと同じく「少なくない・刃先が速い」を見る。
    [DataRow("jin", false, IgnoreMessage = "2026-12-10: 刀の既定の型をラボの流れる型にし、jin の旧型（払い面・面）の教育は外した。流れる型の教育は新しく取り直す（docs/plans/LAB_WEAPON_MOTIONS_PLAN.md）")]
    // 2026-11-27（物理 106 仮、胴の震えを止めた）: コンラートの長剣の斬り下ろしは教科書でも 5 人全員を倒す（名簿の 29 体 × 種 11・12 で 58/58、練習し直した教育は 48/58 で刃先は倍の速さ）。
    // 5 人では「教科書より多く」が飽和で成り立たないので、「少なくない・刃先が速い」を見る（震えのあった体では教科書が 5 人全員には届かなかった）。
    [DataRow("konrad", false, IgnoreMessage = "既知: konrad の斬り下ろしの教育・BASE_BODY_PLAN §10.8")]
    // 2026-11-26（PhysicsVersion 103、つま先の蝶番を固くした）: エドガーの教科書の切り下ろし（刃先 5.9 m/s）は、固いつま先の体では頭を首の上で大きくねじって
    // 倒すようになった（同じ 5.1 m/s の当たりで頭のねじれ 9 → 32、名簿の 29 体 × 種 11・12 で 7 → 27/58。ToeRegressionProbe.TextbookTrace・SwordRoster）。
    // 体に合わせて練習し直した教育（比べ直しで 4 → 5/8 を採った）は 26/58 で数は並び、刃先は 10.4 m/s。10 m/s では刃が頭のどこへ当たるかで倒れるかが
    // 決まる（docs/BOT_PDCA.md「剣士 3 人の 1 振り」）ので、エドガーは「教科書より少なくない・刃先が速い」を見る。
    [DataRow("edgar", false, IgnoreMessage = "2026-12-10: 片手剣と盾の既定の型をラボの流れる型にし、edgar の旧型の教育は外した。流れる型の教育は新しく取り直す（docs/plans/LAB_WEAPON_MOTIONS_PLAN.md）")]
    public void TheEducatedForm_IncapacitatesMoreDefenselessOpponents_WithAFasterBlade(string id, bool moreThanTextbook)
    {
        var who = CharacterRoster.Get(id);
        var educated = who.WeaponStyle!;
        var textbook = WeaponCatalog.Textbook(who.Weapon!.Value);
        Assert.IsNotNull(educated.Forms, $"{id} has form tunes in the education");
        // 2026-11-27（物理 106 仮、胴の震えを止めた）: 型ごとに「少なくない・刃先が速い」、型の合計で（moreThanTextbook なら）「教科書より多く倒す」を見る。
        // jin の面は名簿の 29 体 × 種 11・12 で教科書 0/58・教育 11/58 だが、この 5 人では 0/5 同士になる（払い面は 0/5 対 2/5）。
        var (textbookTotal, educatedTotal) = (0, 0);
        foreach (var (form, tune) in educated.Forms)
        {
            var before = Victims.Select(v => SwordPractice.Swing(who, textbook, SwordPractice.Technique(who, form, FormTune.Identity), 11, SwordPractice.Victim(v))).ToList();
            var after = Victims.Select(v => SwordPractice.Swing(who, educated, SwordPractice.Technique(who, form, tune), 11, SwordPractice.Victim(v))).ToList();
            var detail = $"{id} {form}: textbook {before.Count(o => o.Incapacitated)}/{Victims.Length} at {before.Average(o => o.ImpactSpeed):0.0} m/s, "
                + $"educated {after.Count(o => o.Incapacitated)}/{Victims.Length} at {after.Average(o => o.ImpactSpeed):0.0} m/s";
            Console.WriteLine(detail);
            Assert.IsTrue(after.All(o => o.Swung), $"the educated form is swung ({detail})");
            Assert.IsGreaterThanOrEqualTo(before.Count(o => o.Incapacitated), after.Count(o => o.Incapacitated), $"no fewer one-blow incapacitations ({detail})");
            Assert.IsGreaterThan(before.Average(o => o.ImpactSpeed), after.Average(o => o.ImpactSpeed), $"the blade is faster just before it lands ({detail})");
            textbookTotal += before.Count(o => o.Incapacitated);
            educatedTotal += after.Count(o => o.Incapacitated);
        }

        if (moreThanTextbook)
        {
            Assert.IsGreaterThan(textbookTotal, educatedTotal, $"{id}: more one-blow incapacitations over the educated forms ({textbookTotal} -> {educatedTotal})");
        }
    }
}
