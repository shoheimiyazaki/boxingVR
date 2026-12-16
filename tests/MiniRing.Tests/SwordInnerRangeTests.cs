using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 間合いの内側の技（柄頭打ち・前蹴り・押し斬り）: 歩いて詰める計画の候補は剣の間合い（MinReach）以上の技だけ。
/// すでに近いときだけ、全部の技から今の距離に間合いが合う技を選ぶ（距離という連続の量と教科書の重みだけで決まり、技の種類の分岐は無い）。
/// </summary>
[TestClass]
public sealed class SwordInnerRangeTests
{
    private const float ArmReach = 0.5296f;

    private static SwordsmanBot Bot(WeaponKind weapon, int seed)
    {
        var style = WeaponCatalog.Textbook(weapon);
        var bot = FormSwordsman.Bot(weapon, seed, ArmReach, FighterTuning.Default, style);
        return (SwordsmanBot)bot.Armed;
    }

    [TestMethod]
    public void Katana_FarAway_PlansOnlyFromSwordReachForms_AndClose_PicksAFormThatFitsTheDistance()
    {
        var style = WeaponCatalog.Textbook(WeaponKind.Katana);
        var all = FormSwordsman.Techniques(WeaponKind.Katana, ArmReach, style.InnerMinReach!.Value, style.Forms); // 試合と同じ表（教科書の型の差分の Reach を足した間合い）
        Assert.IsTrue(all.Any(t => t.KindRange < style.MinReach), "内側の技が技の集まりに入っている");

        for (var seed = 1; seed <= 40; seed++)
        {
            var far = Bot(WeaponKind.Katana, seed).PlanAt(3.380f);
            Assert.IsGreaterThanOrEqualTo(style.MinReach, far.KindRange, $"遠間では剣の間合いの技だけ（型の形の間合いで分ける。seed {seed}: {far.Name}）");
        }

        // 近い距離では、重みが 0 でない技のうち、間合いが今の距離の窓（教科書の CloseWindow）に入る技（1 つも無ければいちばん近い技）から選ぶ。
        var chosenNames = new HashSet<string>();
        foreach (var distance in new[] { 0.338f, 0.5634f })
        {
            var live = all.Where(t => style.TechniqueWeights!.GetValueOrDefault(t.Name, 1f) > 0f).ToList();
            var fitting = live.Where(t => MathF.Abs(t.Range - distance) <= style.CloseWindow).Select(t => t.Name).ToHashSet();
            if (fitting.Count == 0)
            {
                fitting.Add(live.MinBy(t => MathF.Abs(t.Range - distance))!.Name);
            }

            for (var seed = 1; seed <= 40; seed++)
            {
                var chosen = Bot(WeaponKind.Katana, seed).PlanAt(distance);
                Assert.Contains(chosen.Name, fitting, $"距離 {distance} seed {seed}");
                chosenNames.Add(chosen.Name);
            }
        }

        Assert.IsGreaterThan(1, chosenNames.Count, "重みの付いた技がばらけて選ばれる");

        // 同じ種・同じ距離なら同じ技（決定的）。
        Assert.AreEqual(Bot(WeaponKind.Katana, 5).PlanAt(0.4225f).Name, Bot(WeaponKind.Katana, 5).PlanAt(0.4225f).Name);
    }

    /// <summary>
    /// 内側の技か（計画の候補か）は、型の形の間合い（<see cref="MotionTechnique.FormRange"/>）で分ける。教科書の型の差分の Reach で表を体が斬る距離へ寄せても
    /// （袈裟は近く、押し斬りはそのまま）、袈裟は剣の間合いの技のまま・押し斬りは内側の技のまま（docs/plans/SWORD_LUNGE_PLAN.md §9）。
    /// </summary>
    [TestMethod]
    public void ShiftingTheTableByFormReach_KeepsWhichFormsAreInsideTheSwordRange()
    {
        var style = WeaponCatalog.Textbook(WeaponKind.Katana);
        var plain = FormSwordsman.Techniques(WeaponKind.Katana, ArmReach, style.InnerMinReach!.Value);
        var shifted = FormSwordsman.Techniques(WeaponKind.Katana, ArmReach, style.InnerMinReach!.Value,
            new Dictionary<string, FormTune> { ["flow-kesa"] = new(Reach: -0.4f), ["flow-oshi-giri"] = new(Reach: 0.3f) });
        var kesa = shifted.Single(t => t.Name == "flow-kesa");
        var oshi = shifted.Single(t => t.Name == "flow-oshi-giri");
        Assert.IsLessThan(oshi.Range, kesa.Range, "寄せた表では袈裟の方が押し斬りより近い");
        Assert.AreEqual(plain.Single(t => t.Name == "flow-kesa").Range, kesa.KindRange, 1e-6f, "型の形の間合いは差分を足す前のまま");
        Assert.IsGreaterThanOrEqualTo(style.MinReach, kesa.KindRange, "袈裟は剣の間合いの技");
        Assert.IsLessThan(style.MinReach, oshi.KindRange, "押し斬りは内側の技");
        CollectionAssert.AreEqual(plain.Select(t => t.Name).ToList(), shifted.Select(t => t.Name).ToList(), "差分で技の集まりから落ちる技は無い");
    }

    /// <summary>
    /// 相手が詰めてきて、出している技の次の打ちが物打ちで届かなくなった（届く距離 − 今の距離 &gt; 教科書の Overrun）ら、振りかぶりを続けず、
    /// 今の距離に間合いが合う技を出し直す（技の種類でなく、距離と技の届きの差だけで決まる。2026-12-11、LogicVersion 86）。Overrun が無ければ最後まで出す。
    /// </summary>
    [TestMethod]
    public void AWindUpThatCanNoLongerReachWithTheBlade_IsDropped_ForATechniqueThatFitsTheDistance()
    {
        using var game = new BoxingGame();
        var reach = game.Player.ArmReach;
        var all = FormSwordsman.Techniques(WeaponKind.Katana, reach, WeaponCatalog.Textbook(WeaponKind.Katana).InnerMinReach!.Value);
        var men = all.Single(t => t.Name == "flow-men");
        var close = all.Single(t => t.Name == "flow-tsuka-ate");
        Assert.IsGreaterThan(0.2817f, men.Range - close.Range, "the two techniques are far apart in range");

        foreach (var overrun in new float?[] { null, 0.2817f })
        {
            var bot = new SwordsmanBot([men, close], FormSwordsman.Guard(WeaponKind.Katana), 1, SwordStance.Rate) { PlanMinReach = 0.93f, Overrun = overrun };
            var sense = HeldSword.With(game.PlayerSense);
            bot.Read(sense with { OpponentChest = sense.Self.Origin + (sense.Self.Forward * men.Range) }, 1f / 60f);
            Assert.AreEqual(men.Name, bot.Current?.Name, "starts the long cut at its own range");

            bot.Read(sense with { OpponentChest = sense.Self.Origin + (sense.Self.Forward * close.Range) }, 1f / 60f);
            if (overrun is null)
            {
                Assert.AreEqual(men.Name, bot.Current?.Name, "without Overrun the wind-up runs to the end");
                Assert.AreEqual(0, bot.Abandoned);
            }
            else
            {
                Assert.AreEqual(1, bot.Abandoned, "the long cut is dropped when the opponent is inside its reach");
                Assert.AreEqual(close.Name, bot.Current?.Name, "and the technique that fits the distance is thrown instead");
            }
        }
    }

    /// <summary>
    /// 届きの表（<see cref="MotionAim.Curve"/>）は的を通る時刻（Strikes）だけから作る: 1 つの的に 1 打、時刻の順。単独の斬りは Landing と同じ所 1 打だけ
    /// （前は Landing と的の時刻を混ぜ、単独の斬りが 2 度数えられ、つないだ型は最初の打ち（小手 → 面の小手）が抜けていた。レビュー 2026-12-11）。
    /// </summary>
    [TestMethod]
    public void TheReachCurve_HasOneStrikePerTargetTime_AndASingleCutMatchesItsLanding()
    {
        var all = FormSwordsman.Techniques(WeaponKind.Katana, ArmReach, WeaponCatalog.Textbook(WeaponKind.Katana).InnerMinReach!.Value);
        foreach (var technique in all.Where(t => t.Motion.Kick is null))
        {
            var curve = MotionAim.Curve(technique, ArmReach);
            var keys = technique.Motion.Strikes!;
            Assert.HasCount(keys.Count, curve.Strikes, technique.Name);
            CollectionAssert.AreEqual(curve.Strikes.OrderBy(s => s.Time).ToList(), curve.Strikes.ToList(), $"{technique.Name}: in time order");
            if (keys.Count == 1)
            {
                // 同じ測り方（打つ端がいちばん速い時の後の、物打ちのいちばん前）。窓が型全体でなく打ちの前後なので、フレームは 1〜2 つずれうる。
                Assert.AreEqual(MotionAim.Landing(technique, ArmReach).Point.Z, curve.Strikes[0].Reach, 0.01f, technique.Name);
            }
        }

        // 小手 → 面: 最初の打ち（小手）が表にあり、面より前の時刻。
        var koteMen = all.Single(t => t.Name == "flow-kote-men");
        var kote = all.Single(t => t.Name == "flow-kote");
        var first = MotionAim.Curve(koteMen, ArmReach).Strikes[0];
        Assert.IsLessThan(koteMen.Motion.Strikes![1], first.Time, "the kote comes before the men");
        Assert.AreEqual(MotionAim.Curve(kote, ArmReach).Strikes[0].Reach, first.Reach, 0.05f, "and reaches about as far as the kote alone");
    }

    [TestMethod]
    public void TechniquesOfTheSameReach_AreChosenByWeight_NotByListOrder()
    {
        var forms = FormSwordsman.Techniques(WeaponKind.Katana, ArmReach, 0f).Take(3).Select(t => t with { Range = 0.958f }).ToList();
        var weights = new Dictionary<string, float> { [forms[0].Name] = 1f, [forms[1].Name] = 1f, [forms[2].Name] = 0.0001f };
        var counts = new Dictionary<string, int>();
        for (var seed = 1; seed <= 200; seed++)
        {
            var bot = new SwordsmanBot(forms, FormSwordsman.Guard(WeaponKind.Katana), seed, SwordStance.Rate) { Weights = weights };
            var name = bot.NearestAt(0.958f).Name;
            counts[name] = counts.GetValueOrDefault(name) + 1;
        }

        Assert.IsGreaterThan(40, counts.GetValueOrDefault(forms[0].Name), "先頭の技");
        Assert.IsGreaterThan(40, counts.GetValueOrDefault(forms[1].Name), "先頭でない技も同じくらい選ばれる（並びの先頭へ偏らない）");
        Assert.IsLessThan(5, counts.GetValueOrDefault(forms[2].Name), "重みの小さい技はほとんど選ばれない");
    }

    // Longsword_InnerFormsAreWeightedOut（ロングソードの教科書が柄頭打ち・前蹴りを重み 0 にする）は 2026-12-10 に外した: ロングソードの既定の型をラボの流れる型にし、
    // 柄頭打ち・前蹴りは退避した型（LegacyLongswordForms）にだけある。教科書の重みも空にした（docs/plans/LAB_WEAPON_MOTIONS_PLAN.md §5）。

    /// <summary>退避した本体の手作りのロングソードの型（柄頭打ち・前蹴りを持つ）を技にしたもの（試合の既定はラボの流れる型）。</summary>
    private static List<MotionTechnique> LegacyLongsword(float armReach) =>
        [.. FormSwordsman.LegacyLongswordForms.Select(f => new MotionTechnique(f.Name, WeaponKind.Longsword, f, 1.408f)).Select(t => t with { Range = StrikeDrill.ReachOf(t, armReach) })];

    /// <summary>剣先が欠けても（握った剣が短くなっても）、柄頭打ちと前蹴りの間合いは縮まない（2026-11-20、SwordExpansionTests から移した）。</summary>
    [TestMethod]
    // 刀・ロングソードの柄頭打ち・前蹴りは退避した型だけにある（既定の型をラボの流れる型にした 2026-12-10。ラボの型に内側の技は無い）。退避した型の仕組みとして確かめる。
    [DataRow(WeaponKind.Longsword, "knaufschlag", "tritt")]
    public void LosingTheBladeTip_DoesNotShortenThePommelOrFoot(WeaponKind weapon, string pommel, string kick)
    {
        using var game = new BoxingGame();
        var close = LegacyLongsword(game.Player.ArmReach).Where(t => t.Weapon == weapon && (t.Name == pommel || t.Name == kick)).ToList();
        Assert.HasCount(2, close, "both close techniques exist");
        foreach (var technique in close)
        {
            var bot = new SwordsmanBot([technique], FormSwordsman.LegacyLongswordGuard, 1, SwordStance.Rate, exact: true);
            var sense = game.PlayerSense with
            {
                OpponentChest = game.PlayerSense.Self.Origin + (game.PlayerSense.Self.Forward * technique.Range),
                SelfWeapon = new WeaponSense(true, 0.5634f, 0.845f),
            };
            bot.Read(sense, 1f / 60f);
            Assert.IsNotNull(bot.Current, $"{technique.Name}: 剣先が 28 cm 欠けても脚・柄頭の間合いで出せる");
        }
    }

    /// <summary>
    /// 柄頭打ちは剣の握りより手前・腕の 1/3 未満の間合いで、前蹴りは蹴りの教科書の間合い（KickSpec）をそのまま使い、刃の技のどれより遠くから出す。
    /// 蹴る間、剣は構えより下へ下がらない（蹴り足の通り道から上へ外す）。2026-11-20、SwordExpansionTests から移した。
    /// </summary>
    [TestMethod]
    // 刀・ロングソードの柄頭打ち・前蹴りは退避した型だけにある（既定の型をラボの流れる型にした 2026-12-10）。退避した型の仕組みとして確かめる。
    [DataRow(WeaponKind.Longsword, "knaufschlag", "tritt")]
    public void CloseTechniques_UseThePommelAndTheExistingFrontKick(WeaponKind weapon, string pommel, string kick)
    {
        using var game = new BoxingGame();
        var reach = game.Player.ArmReach;
        var techniques = LegacyLongsword(reach).Where(t => t.Weapon == weapon).ToList();
        var hit = techniques.Single(t => t.Name == pommel);
        Assert.IsLessThan(Weapon.GripOf(weapon).X, MotionAim.StrikingEndX(hit, reach));
        Assert.IsLessThan(0.9296f, hit.Range);
        Assert.AreEqual(hit.Range / reach, MotionAim.Landing(hit, reach).Point.Z, 0.0001f);
        var front = techniques.Single(t => t.Name == kick);
        Assert.AreEqual(KickSpec.Of(KickTechnique.Front).Standoff * reach, front.Range, 0.0001f);
        var time = front.Motion.Duration * KickSpec.ContactShare;
        var command = MotionImitation.Command(front.Motion, time, game.PlayerSense, System.Numerics.Vector3.UnitZ, SwordStance.Rate, FighterTuning.Default.WalkSpeed, FighterTuning.Default.MaxTorsoTwistRadians);
        Assert.IsNotNull(command.RightLeg);
        Assert.IsGreaterThanOrEqualTo((front.Motion.Frames[0].Right * reach).Y - 0.0001f, command.Right.TargetLocal.Y, "蹴る間、剣は構えより下へ下がらない（蹴り足の通り道から上へ外す）");
        Assert.IsLessThan(techniques.Where(t => t.Motion.Kick is null).Max(t => t.Range), front.Range);
    }

    /// <summary>刀・ロングソードの型は、aimlab の実測で手・肩・顔・胴・脚のどこかを打てる型を持ち、全部の型が同じ 7 部位で測ってある（2026-11-20、SwordExpansionTests から移した）。</summary>
    [TestMethod]
    public void TheMeasuredSkills_CoverTheHandsShouldersFaceBodyAndLegs()
    {
        using var game = new BoxingGame();
        var techniques = new[] { WeaponKind.Katana, WeaponKind.Longsword }.SelectMany(w => FormSwordsman.Techniques(w, game.Player.ArmReach, 0f)).ToList();
        foreach (var target in new[] { BodyPartKind.Forearm, BodyPartKind.UpperArm, BodyPartKind.Head, BodyPartKind.Chest, BodyPartKind.Thigh })
        {
            Assert.IsTrue(techniques.Any(t => t.Skill?.GetValueOrDefault(target) > 0f), $"{target}: aimlab の実測で打てる型を少なくとも一つ持つ");
        }

        Assert.IsTrue(techniques.All(t => t.Skill is { Count: 7 }), "全型を同じ 7 部位・5 構えで測る");
    }
}
