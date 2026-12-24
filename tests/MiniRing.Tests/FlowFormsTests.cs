using System.Numerics;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// ラボの流れる型（<see cref="FlowForms"/>・<see cref="SwordForms.KatanaFlow"/>）: 端だけ止まるエルミート、ラボの枠から本体の体フレームへの写し方、
/// 流れる型が今の（退避した）型より握りの道のりが長いこと、物打ちの届き。金型（固定の値の写し）は持たない。
/// </summary>
[TestClass]
public sealed class FlowFormsTests
{
    private static readonly string[] CloseNames = ["flow-tsuka-ate", "flow-oshi-giri", "flow-hiki-do", "flow-mae-geri", "flow-katate-tsuki"];

    private static float GripPath(SwordMotion m) => m.Frames.Zip(m.Frames.Skip(1)).Sum(p => Vector3.Distance(p.First.Right, p.Second.Right));

    [TestMethod]
    public void Hermite_StopsAtTheEnds_AndPassesTheMiddleKeysWithoutStopping()
    {
        float[] times = [0f, 1f, 2f, 3f];
        var values = times.Select(t => new[] { t * 2f }).ToArray(); // 一定の速さ 2 の 4 つの鍵
        Assert.AreEqual(0f, FlowForms.Slope(times, values, 0, 0), "最初の鍵は止まる");
        Assert.AreEqual(0f, FlowForms.Slope(times, values, 3, 0), "最後の鍵は止まる");
        Assert.AreEqual(2f, FlowForms.Slope(times, values, 1, 0), 1e-5f, "途中の鍵は前後の差で通る");
        for (var i = 0; i < times.Length; i++)
        {
            Assert.AreEqual(values[i][0], FlowForms.Sample(times, values, times[i])[0], 1e-5f, "鍵を通る");
        }

        const float h = 0.001f;
        var speedAtKey = (FlowForms.Sample(times, values, 1f + h)[0] - FlowForms.Sample(times, values, 1f - h)[0]) / (2f * h);
        Assert.AreEqual(2f, speedAtKey, 0.01f, "途中の鍵で止まらない");
        var speedAtStart = (FlowForms.Sample(times, values, h)[0] - FlowForms.Sample(times, values, 0f)[0]) / h;
        Assert.IsLessThan(0.1f, speedAtStart, "端は止まった所から出る");
        Assert.AreEqual(values[0][0], FlowForms.Sample(times, values, -1f)[0], "範囲の外は端");
        Assert.AreEqual(values[3][0], FlowForms.Sample(times, values, 9f)[0], "範囲の外は端");
    }

    [TestMethod]
    public void ToFrame_TurnsByTheHip_DividesByTheArmLength_AndMovesTheOriginToTheShoulderCentre()
    {
        float[] hand = [0f, FlowForms.LabShoulderHeight, FlowForms.BaseArmReach, 0f, 0f, 1f, 0f, -1f, 0f]; // 肩の高さ・腕の長さだけ前、刃は前、刃の向きは下
        var straight = FlowForms.ToFrame(hand, FlowForms.LabGuardLean, FlowForms.LabGuardTwist, 0f, 0f, 0f, 0.4f);
        Assert.AreEqual(1f, straight.Right.Z, 1e-4f, "腕の長さで割る: 肩から腕の長さだけ前 = 1");
        Assert.AreEqual(0f, straight.Right.Y, 1e-4f, "原点は肩の中心（質点から肩の高さ分下げる）");
        Assert.AreEqual(0f, straight.Twist, 1e-5f, "構えでねじれ 0");

        var turned = FlowForms.ToFrame(hand, FlowForms.LabGuardLean, FlowForms.LabGuardTwist, MathF.PI / 2f, 0f, 0f, 0.4f);
        Assert.AreEqual(1f, turned.Right.X, 1e-4f, "腰を左へ 90° 回すと、前の握りは左（+X）へ");
        Assert.AreEqual(0f, turned.Right.Z, 1e-4f);
        Assert.AreEqual(1f, turned.Blade.X, 1e-4f, "軸も同じ回し");
        Assert.AreEqual(MathF.PI / 2f, turned.Twist, 1e-5f, "胸の向き = 腰の回り + ねじれ − 構え");
        Assert.AreEqual(0f, Vector3.Dot(turned.Blade, turned.Edge), 1e-4f, "刃の向きは軸に垂直");
        Assert.AreEqual(0.4f, Vector3.Distance(straight.Left, straight.Right), 1e-4f, "左手は軸に沿って間隔だけ後ろ");
    }

    [TestMethod]
    public void ToFrame_LeanTiltsTheHandsDown_AndLeansTheHead()
    {
        float[] hand = [0f, FlowForms.LabShoulderHeight, 0.5f, 0f, 0f, 1f, 0f, -1f, 0f];
        var upright = FlowForms.ToFrame(hand, FlowForms.LabGuardLean, FlowForms.LabGuardTwist, 0f, 0f, 0f, 0.4f);
        var leaning = FlowForms.ToFrame(hand, FlowForms.LabGuardLean + 0.4f, FlowForms.LabGuardTwist, 0f, 0f, 0f, 0.4f);
        Assert.IsLessThan(upright.Right.Y, leaning.Right.Y, "前傾すると、胸の枠の前の握りは体フレームでは低い");
        Assert.IsGreaterThan(0f, leaning.Head.Z, "前傾は頭を前へ");
        var untilted = FlowForms.ToFrame(hand, FlowForms.LabGuardLean + 0.4f, FlowForms.LabGuardTwist, 0f, 0f, 0f, 0.4f, leanTilt: false);
        Assert.AreEqual(upright.Right.Y, untilted.Right.Y, 1e-5f, "前傾の回りを入れない近似では握りは動かない");
        var dropped = FlowForms.ToFrame(hand, FlowForms.LabGuardLean, FlowForms.LabGuardTwist, 0f, 0.1f, 0f, 0.4f);
        Assert.IsLessThan(0f, dropped.Head.Y, "沈みは頭を下へ");
    }

    [TestMethod]
    public void KatanaFlow_StartsAndEndsAtTheGuard_AndHasEveryForm()
    {
        var forms = SwordForms.KatanaFlow();
        Assert.HasCount(23, forms, "斬り 9 + つないだ 8 + 近間 5 + 首斬り 1");
        Assert.AreEqual(forms.Count, forms.Select(f => f.Name).Distinct().Count());
        Assert.IsTrue(forms.All(f => f.Name.StartsWith(SwordForms.FlowPrefix, StringComparison.Ordinal)), "今の型と名前が重ならない");
        var guard = SwordForms.KatanaFlowGuard;
        foreach (var form in forms)
        {
            Assert.AreEqual(0f, Vector3.Distance(guard.Right, form.Frames[0].Right), 1e-4f, form.Name); Assert.IsLessThan(0.1f, MathF.Abs(form.Frames[0].Velocity.Z), form.Name + ": 構えから静かに出る");
            Assert.IsLessThan(0.05f, Vector3.Distance(guard.Right, form.Frames[^1].Right), form.Name + " は構えへ戻る");
            Assert.IsTrue(form.Frames.All(f => float.IsFinite(f.Right.X + f.Right.Y + f.Right.Z + f.Blade.X + f.Edge.X + f.Twist)), form.Name);
            Assert.IsTrue(form.Frames.All(f => MathF.Abs(Vector3.Dot(f.Blade, f.Edge)) < 1e-3f && MathF.Abs(f.Blade.Length() - 1f) < 1e-3f), form.Name + ": 刃の向きは軸に垂直");
        }
    }

    [TestMethod]
    public void KatanaFlow_TheDefaultKatanaFormsAreTheFlowForms()
    {
        Assert.AreEqual(SwordForms.KatanaFlow().Count, FormSwordsman.Forms(WeaponKind.Katana).Count);
        Assert.AreEqual(SwordForms.KatanaFlowGuard, FormSwordsman.Guard(WeaponKind.Katana));
        Assert.IsTrue(FormSwordsman.LegacyKatanaForms.Any(f => f.Name == "shomen"), "退避した今までの型が残っている");
    }

    [TestMethod]
    [DataRow(WeaponKind.Longsword, 26)]
    [DataRow(WeaponKind.IronSword, 16)]
    [DataRow(WeaponKind.WoodenClub, 16)]
    [DataRow(WeaponKind.Bat, 19)]
    public void OtherWeapons_DefaultToTheLabFlowForms_StartingAndEndingAtTheirGuard(WeaponKind weapon, int count)
    {
        // ラボと同じく、刀の技の表から切り返しを除いた 8 + つないだ 8（バットは振り 3、ロングソードはリヒテナウアーの打ち 10 を足す: ラボ 47ea1aa）。
        var forms = FormSwordsman.Forms(weapon);
        Assert.HasCount(count, forms);
        Assert.AreEqual(forms.Count, forms.Select(f => f.Name).Distinct().Count());
        Assert.IsTrue(forms.All(f => f.Name.StartsWith(SwordForms.FlowPrefix, StringComparison.Ordinal)));
        Assert.IsFalse(forms.Any(f => f.Name == "flow-kirikaeshi"), "切り返しは刀だけ（ラボ Supports）");
        var guard = FormSwordsman.Guard(weapon);
        var spacing = FormSwordsman.Spacing(weapon);
        foreach (var form in forms)
        {
            Assert.AreEqual(0f, Vector3.Distance(guard.Right, form.Frames[0].Right), 1e-4f, form.Name);
            Assert.IsLessThan(0.05f, Vector3.Distance(guard.Right, form.Frames[^1].Right), form.Name + " は構えへ戻る");
            Assert.IsLessThan(0.05f, Vector3.Distance(guard.Left, form.Frames[^1].Left), form.Name + " の前の手も構えへ戻る");
            Assert.IsTrue(form.Frames.All(f => MathF.Abs(Vector3.Dot(f.Blade, f.Edge)) < 1e-3f && MathF.Abs(f.Blade.Length() - 1f) < 1e-3f), form.Name);
            if (spacing > 0f)
            {
                Assert.IsTrue(form.Frames.All(f => MathF.Abs(Vector3.Distance(f.Right, f.Left) - spacing) < 1e-3f), form.Name + ": 両手は握りの間隔");
            }
        }
    }

    [TestMethod]
    public void OneHandedFlowForms_KeepTheOffHandAtTheLabGuard_AndOnlyTheShieldHasAFacing()
    {
        // 片手の武器の前の手は、ラボの構えの位置を握りと同じ回し（腰の回り・前傾）で写したもの: 斬りの間も体の前・左にある。
        foreach (var (weapon, facing) in new[] { (WeaponKind.IronSword, true), (WeaponKind.WoodenClub, false) })
        {
            Assert.AreEqual(0f, FormSwordsman.Spacing(weapon));
            foreach (var form in FormSwordsman.Forms(weapon))
            {
                foreach (var f in form.Frames)
                {
                    Assert.IsGreaterThan(0f, f.Left.Z, $"{weapon} {form.Name}: 前の手は体の前");
                    Assert.AreEqual(facing, f.LeftFacing.LengthSquared() > 0.5f, $"{weapon} {form.Name}: 盾だけが表の向きを持つ");
                }
            }
        }

        var shield = SwordForms.SwordShieldFlowGuard;
        Assert.IsGreaterThan(0.9f, shield.LeftFacing.Z, "構えの盾の表は前（ラボの盾の X × Y）");
        Assert.AreEqual(0.12f / FlowForms.BaseArmReach, shield.Left.X, 1e-4f, "盾の拳はラボの構えの位置（左 0.12 m）");
    }

    [TestMethod]
    public void WeaponScaling_StretchesTheTime_ShortensTheFollowThrough_AndDrivesTheBody()
    {
        var katana = SwordForms.KatanaFlow().First(f => f.Name == "flow-men");
        var longsword = SwordForms.LongswordFlow().First(f => f.Name == "flow-men");
        // 面の手の最後の鍵 0.70 s × Tempo 1.45 + 戻し 0.45 s（ラボ Stretch(…, 0, Tempo)）。
        Assert.AreEqual((0.70f * 1.45f) + FlowForms.ReturnSeconds, longsword.Duration, 1.5f / FlowForms.Rate);
        Assert.AreEqual(0.70f + FlowForms.ReturnSeconds, katana.Duration, 1.5f / FlowForms.Rate);

        // 振り抜き 0.6: 的（0.5 s）の後の手の鍵が、的の後の最初の鍵から 6 割だけ進む（ラボ Follow）。
        var cut = SwordForms.KatanaFlowCuts.Men;
        var follow = FlowForms.Follow(cut, 0.6f);
        var anchor = cut.Hand[5];
        Assert.AreEqual(Vector3.Lerp(anchor.Fist, cut.Hand[6].Fist, 0.6f), follow.Hand[6].Fist);
        Assert.AreEqual(cut.Hand[5], follow.Hand[5], "的までの鍵はそのまま");
        Assert.AreSame(cut, FlowForms.Follow(cut, 1f), "1 は同じ斬り");

        // 体の倍率 1.3: 構えからの差が 1.3 倍（ラボ Drive。構えの前傾 0.04・ねじれ −0.25 が基準）。
        var driven = FlowForms.Drive(SwordForms.KatanaFlowCuts.Kesa, 1.3f);
        var t0 = SwordForms.KatanaFlowCuts.Kesa.Torso[0];
        Assert.AreEqual(FlowForms.LabGuardTwist + ((t0.Twist - FlowForms.LabGuardTwist) * 1.3f), driven.Torso[0].Twist, 1e-5f);
        Assert.AreEqual(SwordForms.KatanaFlowCuts.Kesa.Hip[0].Hip * 1.3f, driven.Hip[0].Hip, 1e-5f);
        Assert.AreEqual(SwordForms.KatanaFlowCuts.Kesa.Legs[1].Drop * 1.3f, driven.Legs[1].Drop, 1e-5f);
    }

    /// <summary>目標の経路の、当たりの時刻 <paramref name="t"/> の刃の向き（切先の進む向きのうち軸に垂直な分との余弦）と、切先が軸を横切る速さ・全部の速さ [腕の長さ / s]。</summary>
    private static (float Lead, float Across, float Speed) EdgeLead(SwordMotion form, float t, float bladeArm)
    {
        var h = form.FrameTime;
        var (a, b, f) = (form.Sample(t - h), form.Sample(t + h), form.Sample(t));
        var velocity = ((b.Right + (b.Blade * bladeArm)) - (a.Right + (a.Blade * bladeArm))) / (2f * h);
        var across = velocity - (Vector3.Dot(velocity, f.Blade) * f.Blade);
        return (across.LengthSquared() < 1e-8f ? 0f : Vector3.Dot(Vector3.Normalize(f.Edge), Vector3.Normalize(across)), across.Length(), velocity.Length());
    }

    [TestMethod]
    public void KatanaFlow_TheEdgeLeadsAtEveryStrike_IncludingTheJoinedSecondCuts()
    {
        // 本体の刀は片刃（刃は 1 セル、峰は 3 セル）。どの型のどの当たりの時刻でも、目標の刃の向きが切先の進む向き（軸に垂直な分）の前に立つ。
        // 前の作り（つなぐときに刃の向きの符号を返した）では、単独の斬りは +1、つないだ型の 2 つ目の当たりと燕返しの戻りは −1 だった（レビューの測り）。
        // 突き・柄当てのように切先が軸に沿って進む当たり（軸を横切る速さが全部の半分未満）は、刃の向きが決まらないので見ない。
        var bladeArm = (Weapon.TipOf(WeaponKind.Katana).X - Weapon.GripOf(WeaponKind.Katana).X) / FlowForms.BaseArmReach;
        var cuts = 0;
        foreach (var form in SwordForms.KatanaFlow())
        {
            Assert.IsNotNull(form.Strikes, form.Name);
            foreach (var t in form.Strikes)
            {
                var (lead, across, speed) = EdgeLead(form, t, bladeArm);
                Console.WriteLine($"{form.Name} t={t:0.00} lead={lead:+0.00;-0.00} across={across:0.0} speed={speed:0.0}");
                if (across < 0.5f * speed)
                {
                    continue;
                }

                cuts++;
                Assert.IsGreaterThan(0f, lead, $"{form.Name} の {t:0.00} s の当たりは峰が先（刃の向き {lead:0.00}）");
            }
        }

        Assert.IsGreaterThan(20, cuts, "斬りの当たりを見ている");
    }

    [TestMethod]
    public void JoinedCuts_DoubleEdgedWeaponsStillFlipTheEdgeSign_TheKatanaTurnsTheHand()
    {
        // 両刃のロングソードは前のとおり符号を揃える（つなぎで手を返さない: ラボ 4b90eaa）。刀は符号を返さず、前の斬りの止めの鍵で刃を半分返す。
        var cuts = new[] { SwordForms.KatanaFlowCuts.Kesa, SwordForms.KatanaFlowCuts.GyakuKesa };
        var guard = SwordForms.KatanaFlowGuard;
        var katana = FlowForms.Build("k", guard, cuts, [FlowForms.DefaultGap], SwordForms.KatanaSpacing, singleEdge: true);
        var flipped = FlowForms.Build("d", guard, cuts, [FlowForms.DefaultGap], SwordForms.KatanaSpacing);
        var second = katana.Strikes![1];
        Assert.IsLessThan(-0.5f, Vector3.Dot(katana.Sample(second).Edge, flipped.Sample(second).Edge), "2 つ目の斬りの刃の向きは、片刃と両刃で逆");
        Assert.IsGreaterThan(0.95f, Vector3.Dot(katana.Sample(katana.Strikes[0]).Edge, flipped.Sample(flipped.Strikes![0]).Edge), "1 つ目の斬りはほぼ同じ（止めの鍵の返しがエルミートの傾きで少し前へ響くだけ）");
    }

    [TestMethod]
    public void LongswordLichtenauerStrikes_TheShortEdgeLeadsOnlyInTheThreeTurnedStrikes_AndTheTargetBladeStaysOutOfTheBody()
    {
        // ラボ 47ea1aa（docs/notes/2026-12-11-longsword-forms.md）: 横の打ち（右）・曲がった打ち・睨み打ちは手首を返して裏の刃で打ち（刃の向き < 0）、ほかの斬りは表の刃が先。
        // 切先が軸に沿って進む当たりは刃の向きを見ない。どの型も目標の刃は自分の体の箱の外（本体の測りで最小 0.23 m: docs/arena/labweapons/longsword_flow_v3.tsv）。
        var bladeArm = (Weapon.TipOf(WeaponKind.Longsword).X - Weapon.GripOf(WeaponKind.Longsword).X) / FlowForms.BaseArmReach;
        var forms = FormSwordsman.Forms(WeaponKind.Longsword).Where(f => SwordForms.LongswordLichtenauerNames.Contains(f.Name)).ToList();
        Assert.HasCount(10, forms);
        string[] shortEdge = ["flow-zwerchhau", "flow-krumphau", "flow-schielhau"];
        var cuts = 0;
        foreach (var form in forms)
        {
            Assert.IsNotNull(form.Strikes, form.Name);
            Assert.HasCount(1, form.Strikes, form.Name + " は打ち 1 つ");
            var (lead, across, speed) = EdgeLead(form, form.Strikes[0], bladeArm);
            if (across >= 0.5f * speed)
            {
                cuts++;
                if (shortEdge.Contains(form.Name))
                {
                    Assert.IsLessThan(-0.5f, lead, form.Name + " は裏の刃が先");
                }
                else
                {
                    Assert.IsGreaterThan(0.5f, lead, form.Name + " は表の刃が先");
                }
            }

            foreach (var f in form.Frames)
            {
                for (var s = 0.45f; s <= bladeArm; s += 0.05f)
                {
                    Assert.IsGreaterThan(0f, SelfClearance.Nearest(f.Right + (f.Blade * s), f.Head).Distance, form.Name + ": 目標の刃が自分の体の箱に入る");
                }
            }
        }

        Assert.IsGreaterThanOrEqualTo(8, cuts, "8 つの斬りを見ている（突きは当たりの時刻に切先がまだ下りながら進むので、刃（下向き）の向きも見ることがある）");
    }

    [TestMethod]
    public void HalfTurn_IsTheMiddleOfTwoEdges_AndTurnsTowardTheMotionWhenTheyAreOpposite()
    {
        var axis = Vector3.UnitY;
        var mid = FlowForms.HalfTurn(axis, Vector3.UnitX, Vector3.UnitZ, Vector3.Zero);
        Assert.AreEqual(0f, Vector3.Distance(Vector3.Normalize(new Vector3(1f, 0f, 1f)), mid), 1e-5f);
        Assert.AreEqual(0f, Vector3.Distance(Vector3.UnitZ, FlowForms.HalfTurn(axis, Vector3.UnitX, -Vector3.UnitX, Vector3.UnitZ)), 1e-5f, "逆向きなら動く向きの側へ 90°");
        Assert.AreEqual(0f, Vector3.Distance(-Vector3.UnitZ, FlowForms.HalfTurn(axis, Vector3.UnitX, -Vector3.UnitX, -Vector3.UnitZ)), 1e-5f);
    }

    [TestMethod]
    public void KatanaCloseForms_AreInnerTechniques_AndTheKickUsesTheFrontKick()
    {
        float arm;
        using (var game = new BoxingGame(SwordStance.Tuning, seed: 1))
        {
            arm = game.Player.ArmReach;
        }

        var style = WeaponCatalog.Textbook(WeaponKind.Katana);
        var inner = style.InnerMinReach!.Value;
        var techniques = FormSwordsman.Techniques(WeaponKind.Katana, arm, inner);
        foreach (var name in CloseNames)
        {
            var t = techniques.FirstOrDefault(x => x.Name == name);
            Assert.IsNotNull(t, $"{name} は内側の技の集まりに入る（届き ≥ InnerMinReach {inner}）");
            Console.WriteLine($"{name} range={t.Range:0.000}");
        }

        var men = techniques.Single(x => x.Name == "flow-men");
        Assert.IsTrue(CloseNames.Where(n => n != "flow-katate-tsuki").All(n => techniques.Single(x => x.Name == n).Range < men.Range), "近間の技（片手突きを除く: 遠くへ突く）は面より近くで出す");
        var kick = SwordForms.KatanaFlow().Single(f => f.Name == "flow-mae-geri");
        Assert.AreEqual(KickTechnique.Front, kick.Kick!.Value.Technique, "前蹴りは本体の前蹴りの経路（退避した mae-geri と同じ口）");
        Assert.AreEqual(kick.Kick.Value.Duration * SwordStance.Rate, kick.Duration, 1.5f / FlowForms.Rate, "型の長さ = 蹴りの長さ");
    }

    /// <summary>
    /// ラボ 31e924f の首斬り（docs/plans/LADDER_PLAN.md L2.5）: 胴の薙ぎを首の高さへ上げた型で、試合の技の集まりに入る届きがあり、拳は胴より高い所を通る。
    /// 刀の教科書では重み 0（出さない: 既定の刀の試合は変わらない）。
    /// </summary>
    [TestMethod]
    public void KubiGiri_IsAFullReachTechnique_HigherThanDo_AndOffInTheTextbook()
    {
        float arm;
        using (var game = new BoxingGame(SwordStance.Tuning, seed: 1))
        {
            arm = game.Player.ArmReach;
        }

        var techniques = FormSwordsman.Techniques(WeaponKind.Katana, arm);
        var kubi = techniques.SingleOrDefault(t => t.Name == "flow-kubi-giri");
        Assert.IsNotNull(kubi, $"首斬りは物打ちの届きが MinReach {FormSwordsman.MinReach} 以上で技に入る");
        Console.WriteLine($"kubi range={kubi.Range:0.000} do range={techniques.Single(t => t.Name == "flow-do").Range:0.000}");
        var forms = SwordForms.KatanaFlow();
        var kubiForm = forms.Single(f => f.Name == "flow-kubi-giri");
        var doForm = forms.Single(f => f.Name == "flow-do");
        Assert.IsGreaterThan(doForm.Frames.Max(f => f.Right.Y) + 0.1f, kubiForm.Frames.Max(f => f.Right.Y), "首の高さの薙ぎは胴より高い");
        Assert.AreEqual(0f, WeaponCatalog.Textbook(WeaponKind.Katana).TechniqueWeights!["flow-kubi-giri"], "教科書では出さない");
    }

    [TestMethod]
    public void FlowMen_TheGripTravelsFartherThanTheRetiredMen()
    {
        var flow = SwordForms.KatanaFlow().First(f => f.Name == "flow-men");
        var shomen = FormSwordsman.LegacyKatanaForms.First(f => f.Name == "shomen");
        Assert.IsGreaterThan(GripPath(shomen), GripPath(flow), "手を大きな弧で動かす（手首だけで振らない）");
        // 同じ時間あたりの握りの最高の速さも上
        float Peak(SwordMotion m) => m.Frames.Zip(m.Frames.Skip(1)).Max(p => Vector3.Distance(p.First.Right, p.Second.Right)) / m.FrameTime;
        Assert.IsGreaterThan(Peak(shomen), Peak(flow));
    }

    [TestMethod]
    public void BaseConstants_MatchTheStandardBody()
    {
        using var game = new BoxingGame(seed: 1);
        var p = game.Player;
        Assert.AreEqual(FlowForms.BaseArmReach, p.ArmReach, 0.002f, "腕の長さ: 基準の体が変わったら割り直す");
        Assert.AreEqual(FlowForms.TorsoPerArmReach, (p.HeadPosition.Y - p.PelvisPosition.Y) / p.ArmReach, 0.02f, "胴の長さ / 腕の長さ（前傾 → 頭のずれ）");
    }

    [TestMethod]
    public void Build_RejectsHandKeysWhoseTimesDoNotIncrease()
    {
        var men = SwordForms.KatanaFlowCuts.Men;
        var guard = SwordForms.KatanaFlowGuard;
        FlowForms.Build("ok", guard, [men], [], SwordForms.KatanaSpacing); // 元の表は通る

        // 斬りの中で、手の鍵の時刻が前の鍵と同じ（増えない）
        FlowForms.HandKey[] repeated = [.. men.Hand.Select((k, i) => i == 2 ? k with { Time = men.Hand[1].Time } : k)];
        Assert.ThrowsExactly<ArgumentException>(() => FlowForms.Build("repeated", guard, [men with { Hand = repeated }], [], SwordForms.KatanaSpacing));

        // 斬りの最初の手の鍵が構え（0 s）と同じ時刻
        FlowForms.HandKey[] atZero = [.. men.Hand.Select((k, i) => i == 0 ? k with { Time = 0f } : k)];
        Assert.ThrowsExactly<ArgumentException>(() => FlowForms.Build("at-zero", guard, [men with { Hand = atZero }], [], SwordForms.KatanaSpacing));

        // つなぎの間が負で、次の斬りの最初の手の鍵が前の斬りの最後の鍵より前へ来る
        Assert.ThrowsExactly<ArgumentException>(() => FlowForms.Build("overlap", guard, [men, men], [-0.05f], SwordForms.KatanaSpacing));
    }

    [TestMethod]
    public void KatanaFlowGuard_IsTheSharedLabGuard_WithTheKatanaSpacing()
    {
        // 刀の構えは、ほかの武器と同じラボの中段から写す（同じ値を二か所に書かない）。両手の武器の構えは握りの間隔だけが違う。
        var katana = SwordForms.KatanaFlowGuard;
        var longsword = SwordForms.LongswordFlowGuard;
        Assert.AreEqual(longsword.Right, katana.Right);
        Assert.AreEqual(longsword.Blade, katana.Blade);
        Assert.AreEqual(longsword.Edge, katana.Edge);
        Assert.AreEqual(SwordForms.KatanaSpacing, Vector3.Distance(katana.Right, katana.Left), 1e-5f);
    }

    [TestMethod]
    public void AClubCorner_TwoHandedKeepsTheClubBot_OneHandedUsesTheFlowForms()
    {
        // 片手の型は左手を守り（グローブの拳）へ出すので、両手で握るこん棒は今までのボット（ClubBot）のまま。
        static IFighterControl CpuControlOf(bool twoHanded)
        {
            using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("club", _ => new StandGuard(), _ => new StandGuard(),
                CpuWeapon: WeaponKind.WoodenClub, CpuTwoHanded: twoHanded, UseWeaponBots: true));
            return game.CpuControl;
        }

        Assert.IsInstanceOfType<ClubBot>(CpuControlOf(twoHanded: true), "両手のこん棒は ClubBot");
        var oneHanded = CpuControlOf(twoHanded: false);
        Assert.IsInstanceOfType<DisarmedFallback>(oneHanded, "片手のこん棒は型の剣士");
        Assert.IsInstanceOfType<SwordsmanBot>(((DisarmedFallback)oneHanded).Armed);
    }

    [TestMethod]
    [TestCategory("slow")]
    public void FlowTechniques_ReachAtLeastMinReach_AndExcludeTheShortOnes()
    {
        float arm;
        using (var game = new BoxingGame(SwordStance.Tuning, seed: 1))
        {
            arm = game.Player.ArmReach;
        }

        var techniques = FormSwordsman.Techniques(WeaponKind.Katana, arm);
        Assert.IsNotEmpty(techniques);
        Assert.IsTrue(techniques.All(t => t.Range >= FormSwordsman.MinReach), "物打ちの届きは MinReach 以上だけが技になる");
        Assert.IsTrue(techniques.Any(t => t.Name == "flow-men"));
        Assert.IsTrue(techniques.Any(t => t.Name == "flow-kesa"));
        Assert.IsTrue(techniques.Any(t => t.Name == "flow-do"));
    }

    private static int Cells(Voxels.BoxerBody body) => body.Layers.Sum(p => p.Body.Grid.FilledCount);

    /// <summary>
    /// 刀以外の武器どうしの短い試合 1 本（試合の口 <c>BoxingGame.WeaponBot</c> を通す: こん棒も型の剣士）: 流れる型の技が出て当たり（削れる・潰れる）、
    /// 試合が止まらず進む（両者が立ったまま止まり合わない。倒れて起き上がれないのは体の結果として許す）。方針（docs/plans/LAB_WEAPON_MOTIONS_PLAN.md）の「試合が壊れない」だけを見る。
    /// </summary>
    [TestMethod]
    [TestCategory("slow")]
    [DataRow(WeaponKind.Longsword)]
    [DataRow(WeaponKind.IronSword)]
    [DataRow(WeaponKind.WoodenClub)]
    [DataRow(WeaponKind.Bat)]
    public void TwoFightersWithTheWeaponsFlowForms_SwingAndHit_AndTheBoutKeepsGoing(WeaponKind weapon)
    {
        // 片手剣と盾は互いに受けて、90 秒のあいだ 1 つも削れない試合が、体の版 164 で 16 種に 1 つ・168 で 3 つある。「当たって削れる」は 3 試合の合計で見る（ほかの主張は 1 試合ずつ）。
        int[] seeds = weapon == WeaponKind.IronSword ? [3, 4, 5] : [3];
        Assert.IsGreaterThan(0, seeds.Sum(seed => FlowBout(weapon, seed)), "当たって削れる・潰れる");
    }

    /// <summary>流れる型どうしの試合 1 本を確かめ、両者の削れたセルの数を返す。</summary>
    private static int FlowBout(WeaponKind weapon, int seed)
    {
        var twoHanded = FormSwordsman.Handles(weapon);
        var wear = weapon == WeaponKind.IronSword ? HandWear.Shield : HandWear.Glove;
        var corners = BoxingCorners.Default with
        {
            RedBotStyle = BotCatalog.Style("champion"),
            PlayerWeapon = weapon, CpuWeapon = weapon, PlayerTwoHanded = twoHanded, CpuTwoHanded = twoHanded,
            PlayerWear = wear, CpuWear = wear, UseWeaponBots = true,
        };
        using var game = new BoxingGame(SwordStance.Tuning, seed: seed, corners: corners);
        var (redBefore, blueBefore) = (Cells(game.Player.Voxels!), Cells(game.Cpu.Voxels!));
        var used = new HashSet<string>();
        var moved = 0f;
        var last = game.Player.ShoulderCenter;
        // 2026-12-18（材料の版 5、面を横切る近づきの分だけで押し込む）: 片手剣と盾の二人は、間合いを測って回り続け、最初の型は 80 秒に出た（以前は 30 秒の内）。盾は守りの道具で、互いに踏み込まない間が長い。
        // 試合は 90 秒まで回し、最後の 15 秒の動きもその終わりで測る。
        var steps = weapon == WeaponKind.IronSword ? 5400 : 1800;
        for (var i = 0; i < steps && !game.Player.IsDead && !game.Cpu.IsDead; i++)
        {
            game.Step(default, 1f / 60f);
            foreach (var control in new[] { game.PlayerControl, game.CpuControl })
            {
                if (control is DisarmedFallback { Armed: SwordsmanBot bot })
                {
                    used.UnionWith(bot.Used);
                }
                else
                {
                    Assert.Fail($"{weapon}: 型の剣士（DisarmedFallback の中の SwordsmanBot）で戦う");
                }
            }

            if (i >= steps - 900)
            {
                moved += Vector3.Distance(last, game.Player.ShoulderCenter);
            }

            last = game.Player.ShoulderCenter;
        }

        var lost = (redBefore - Cells(game.Player.Voxels!)) + (blueBefore - Cells(game.Cpu.Voxels!));
        Console.WriteLine($"{weapon} flow bout: used {string.Join(",", used)}; cells lost {lost}, red dead {game.Player.IsDead}, blue dead {game.Cpu.IsDead}, red moved in the last 15 s {moved:F2} m, " +
            $"red {game.Player.State} c {game.Player.Consciousness:F2} tone {game.Player.Tone:F2} leg cut {game.Player.LegSevered}, blue {game.Cpu.State} c {game.Cpu.Consciousness:F2} tone {game.Cpu.Tone:F2} leg cut {game.Cpu.LegSevered}, distance {Vector3.Distance(game.Player.ShoulderCenter, game.Cpu.ShoulderCenter):F2}");
        Assert.IsNotEmpty(used, "流れる型の技が出る");
        CollectionAssert.IsSubsetOf(used.ToList(), FormSwordsman.Forms(weapon).Select(f => f.Name).ToList(), "出た技はその武器の流れる型");
        Assert.IsTrue(game.Player.IsDead || game.Cpu.IsDead || game.Player.State != FighterState.Standing || moved > 0.5f,
            "どちらも生きて立っているなら、最後の 15 秒も動いている（構えたまま止まり合わない）");
        return lost;
    }

    /// <summary>
    /// 刀どうしの短い試合 1 本: 流れる型が既定の剣士が技を出し（斬れる）、試合が止まらず進む（倒れて動かなくならない）。
    /// ラウンドが K.O. で決まったら（<see cref="BoxingGame.RoundOver"/>）そこで止めて測る: 決まったラウンドの数秒後に次のラウンドの世界が作り直され、
    /// 削れた体が新しい体に替わる（削れを 0 と数え、コーナーへ戻る移動を動いたと数えてしまう。LogicVersion 87 で K.O. が 14 秒へ早まって 30 秒の中に入った）。
    /// </summary>
    [TestMethod]
    [TestCategory("slow")]
    public void TwoKatanaFightersWithTheFlowForms_SwingAndCut_AndTheBoutKeepsGoing()
    {
        float arm;
        using (var probe = new BoxingGame(SwordStance.Tuning, seed: 1))
        {
            arm = probe.Player.ArmReach;
        }

        var red = FormSwordsman.Bot(WeaponKind.Katana, 3, arm, SwordStance.Tuning);
        var blue = FormSwordsman.Bot(WeaponKind.Katana, 4, arm, SwordStance.Tuning);
        using var game = new BoxingGame(SwordStance.Tuning, seed: 3, corners: new BoxingCorners("flow-bout", _ => red, _ => blue,
            PlayerWeapon: WeaponKind.Katana, CpuWeapon: WeaponKind.Katana, PlayerTwoHanded: true, CpuTwoHanded: true, Referee: true));
        var (redBefore, blueBefore) = (Cells(game.Player.Voxels!), Cells(game.Cpu.Voxels!));
        var moved = 0f;
        var last = game.Player.ShoulderCenter;
        var seconds = 0f;
        for (var i = 0; i < 1800 && !game.Player.IsDead && !game.Cpu.IsDead && !game.RoundOver; i++)
        {
            game.Step(default, 1f / 60f);
            seconds = (i + 1) / 60f;
            if (i >= 900)
            {
                moved += Vector3.Distance(last, game.Player.ShoulderCenter);
            }

            last = game.Player.ShoulderCenter;
        }

        var lost = (redBefore - Cells(game.Player.Voxels!)) + (blueBefore - Cells(game.Cpu.Voxels!));
        Console.WriteLine($"flow bout: {seconds:F2} s, round over {game.RoundOver} ({game.FinishReason}), cells lost {lost}, red dead {game.Player.IsDead}, blue dead {game.Cpu.IsDead}, red moved in the last 15 s {moved:F2} m");
        Assert.IsGreaterThan(0, lost, "流れる型の斬りが当たって削れる");
        Assert.IsTrue(game.Player.IsDead || game.Cpu.IsDead || game.RoundOver || moved > 0.5f,
            "どちらも生きていてラウンドが決まっていないなら、最後の 15 秒も動いている（倒れて止まったままではない）");
    }
}
