using MiniRing.Arena;
using MiniRing.Arena.Ranking;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Replay;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>剣道の団体（VKF、docs/KENDO.md）: 有効打突の線、防具なし・木刀の決まり、竹刀のしなり、防具を着た体の関節、試合の決まりの記録への往復。</summary>
[TestClass]
public sealed class KendoTests
{
    private static readonly Organization Vkf = Organizations.Get("vkf");

    private static PointRules Points => Vkf.Match.Points!;

    private static BoxingCorners Corners(int seed)
    {
        var fighters = RankedPool.Ids.Select(id => RankedPool.Find(id)!).Where(f => f.Org == "vkf").Take(2).ToList();
        var (red, blue, division) = OrgBouts.Enter(Vkf, fighters[0], fighters[1]);
        return TvShowRules.Stage(CharacterBout.For(red, blue, seed), Vkf.In(division));
    }

    /// <summary>斬る打ちは、的・打突部・速さ・刃筋がそろったときだけ一本。どれが欠けても取らない。</summary>
    [TestMethod]
    [DataRow(12f, 0.1f, 10f, true, DisplayName = "物打ちで、速く、刃筋よく")]
    [DataRow(2f, 0.1f, 10f, false, DisplayName = "触れただけ")]
    [DataRow(12f, 0.8f, 10f, false, DisplayName = "鍔元")]
    [DataRow(12f, 0.1f, 85f, false, DisplayName = "平打ち")]
    public void ACutScoresOnlyWithTheRightPartOfTheBladeAtSpeed(float speed, float fromTip, float edge, bool scores)
    {
        foreach (var target in Points.Targets.Where(t => !t.Thrust))
        {
            var strike = new StrikeReading(target.Zones[0], target.Parts?[0] ?? BodyPartKind.Head, speed, fromTip, edge, 90f, 90f, 0f);
            Assert.AreEqual(scores ? target : null, Points.Judge(strike), target.Name);
        }
    }

    /// <summary>突きの的は突いたときだけ、斬る的は斬ったときだけ。</summary>
    [TestMethod]
    public void AThrustAndACutHaveTheirOwnTargets()
    {
        foreach (var target in Points.Targets)
        {
            var axis = target.Thrust ? 5f : 90f;
            var strike = new StrikeReading(target.Zones[0], target.Parts?[0] ?? BodyPartKind.Head, 12f, 0.05f, 5f, axis, 90f, 0f);
            Assert.AreEqual(target, Points.Judge(strike), target.Name);
            Assert.AreNotEqual(target, Points.Judge(strike with { AxisDegrees = 90f - axis }), $"{target.Name}: 逆の打ち方では取れない");
        }
    }

    /// <summary>しなる武器の後ろの腕と体は、当たっている間にしなりを通る分しか伝わらない。しならない武器は全部。</summary>
    [TestMethod]
    public void AFlexibleWeaponPassesOnlyPartOfTheBodyBehindIt()
    {
        var shinai = WeaponLibrary.Get("shinai").Kind;
        Assert.IsLessThan(1f, WeaponDesign.MassThroughFlex(shinai), "後ろの腕と体は、しなりを通る分しか伝わらない");
        foreach (var rigid in new[] { WeaponKind.Bat, WeaponKind.Katana, WeaponLibrary.Get("iron-staff").Kind })
        {
            Assert.AreEqual(float.PositiveInfinity, WeaponDesign.MassThroughFlex(rigid), $"{rigid}");
        }
    }

    /// <summary>VKF は防具を着けず、全員が木刀を両手で持つ（2026-12-25、ユーザーの指定）。</summary>
    [TestMethod]
    public void TheBoutIsFoughtWithWoodenSwordsAndNoArmor()
    {
        var corners = Corners(3);
        Assert.AreEqual(Voxels.ArmorKind.None, corners.Armor);
        Assert.AreEqual(WeaponLibrary.Get("bokken").Kind, corners.PlayerWeapon);
        Assert.AreEqual(WeaponLibrary.Get("bokken").Kind, corners.CpuWeapon);
        Assert.IsTrue(corners.PlayerTwoHanded && corners.CpuTwoHanded);
    }

    /// <summary>撲刀に使える技の制限は無い（2026-12-28）: 団体の重みに加えて、木刀の種類の技（「脛から面」など）も、選手が自分で鍛えた型（袈裟など）も候補に入る。</summary>
    [TestMethod]
    [DataRow("jin", DisplayName = "刀の選手")]
    [DataRow("yoandry", DisplayName = "ボクサー")]
    public void AnyFormMayBeUsed(string id)
    {
        Assert.IsNull(Vkf.Entry.Forms);
        var (fighter, _, _) = OrgBouts.Enter(Vkf, CharacterRoster.Get(id), CharacterRoster.Get("konrad"));
        var weights = fighter.WeaponStyle!.TechniqueWeights!;
        foreach (var name in new[] { "flow-men", "flow-kote", "flow-do", "flow-kesa", "katana-sune-men" })
        {
            Assert.IsGreaterThan(0f, weights[name], name);
        }
    }

    /// <summary>使える技の一覧（<c>entry.forms</c>）を持つ団体では、一覧の型だけが候補に残る（ほかは、武器の種類の技も自分で鍛えた型も重み 0）。</summary>
    [TestMethod]
    [DataRow("jin", DisplayName = "刀の選手")]
    [DataRow("yoandry", DisplayName = "ボクサー")]
    public void AListOfFormsLimitsWhatIsUsed(string id)
    {
        var listed = Vkf with { Entry = Vkf.Entry with { Forms = ["flow-men", "flow-kote"] } };
        var (fighter, _, _) = OrgBouts.Enter(listed, CharacterRoster.Get(id), CharacterRoster.Get("konrad"));
        var style = fighter.WeaponStyle!;
        CollectionAssert.AreEquivalent(listed.Entry.Forms!.ToList(), style.TechniqueWeights!.Where(p => p.Value > 0f).Select(p => p.Key).ToList());
        var unlisted = Bots.FormSwordsman.FormNames(fighter.Weapon!.Value).Concat(style.FlowMoves?.Keys ?? []).Where(n => !style.TechniqueWeights!.ContainsKey(n)).ToList();
        Assert.AreEqual(0, unlisted.Count, $"重みの無い技は選ばれうる: {string.Join(", ", unlisted)}");
    }

    /// <summary>ランキングの選手は全員が木刀で、得意技は木刀の技の名前にある。</summary>
    [TestMethod]
    public void EveryRankedSwordsmanHasASignatureOfTheIssuedSword()
    {
        foreach (var fighter in RankedPool.Ids.Select(id => RankedPool.Find(id)!).Where(f => f.Org == "vkf"))
        {
            Assert.AreEqual(Vkf.Entry.Issue, fighter.Weapon, fighter.Id);
            foreach (var (name, _) in fighter.Education.WeaponBot?["TechniqueWeights"]?.AsObject() ?? [])
            {
                Assert.IsTrue(WeaponCatalog.Textbook(fighter.Weapon!.Value).TechniqueWeights!.ContainsKey(name) || fighter.Moves.Flows.ContainsKey(name), $"{fighter.Id}: {name}"); // 教科書の技か、選手のファイルが持つ自分の技
            }
        }
    }

    /// <summary>防具は関節を弱くしない: 着た体の肩・肘・膝の保持力は、同じ選手の裸の体と同じ。</summary>
    [TestMethod]
    public void ArmorDoesNotWeakenTheJoints()
    {
        var corners = Corners(3) with { Armor = Voxels.ArmorKind.Kendo };
        using var armored = new BoxingGame(seed: 3, corners: corners);
        using var bare = new BoxingGame(seed: 3, corners: corners with { Armor = Voxels.ArmorKind.None });
        var (a, b) = (armored.Player, bare.Player);
        foreach (var (parent, child, name) in new[]
        {
            (a.Parts.Chest, a.Parts.LeftUpperArm, "肩"), (a.Parts.LeftUpperArm, a.Parts.LeftForearm, "左肘"), (a.Parts.RightUpperArm, a.Parts.RightForearm, "右肘"),
            (a.Parts.LeftThigh, a.Parts.LeftShin, "膝"),
        })
        {
            var hold = a.Voxels!.JointHoldNow(parent, child);
            Assert.IsTrue(float.IsFinite(hold), name);
            Assert.AreEqual(b.Voxels!.JointHoldNow(parent, child), hold, hold * 1e-4f, name);
        }
    }

    /// <summary>団体の、渡す武器の教科書への差分（型の重み・補正）が選手に届き、選手の自分の教育（得意技の重み・補正・拍子）はその上に残る。自分で鍛えた型の重みと、持ち込んだ新しい技もそのまま届く。</summary>
    [TestMethod]
    public void TheIssuedWeaponCarriesTheOrganizationsTuning()
    {
        var vkf = Organizations.Get("vkf");
        var kind = vkf.Entry.Issue!.Value;
        var (jin, yoandry, _) = OrgBouts.Enter(vkf, CharacterRoster.Get("jin"), CharacterRoster.Get("yoandry"));
        var tuned = WeaponEducation.Resolve(kind, vkf.Entry.WeaponBot)!;
        foreach (var fighter in new[] { jin, yoandry })
        {
            var style = WeaponEducation.Resolve(kind, fighter.Education.WeaponBot)!;
            Assert.AreEqual(tuned.Forms!["flow-men"], style.Forms!["flow-men"], fighter.Id);
        }

        Assert.AreNotEqual(WeaponCatalog.Textbook(kind).Forms?.GetValueOrDefault("flow-men"), tuned.Forms!["flow-men"], "団体の差分が教科書と同じ");

        // 同じ種類の武器の選手が、団体の差分と違う値を教育に持つ。
        var mine = tuned.TechniqueWeights!["flow-men"] + 5f;
        var education = new System.Text.Json.Nodes.JsonObject
        {
            ["Rest"] = 0.123f,
            ["TechniqueWeights"] = new System.Text.Json.Nodes.JsonObject { ["flow-men"] = mine, ["flow-kesa"] = 9f },
            ["Forms"] = new System.Text.Json.Nodes.JsonObject { ["flow-men"] = new System.Text.Json.Nodes.JsonObject { ["Reach"] = 0.07f } },
        };
        var own = CharacterRoster.Get("jin");
        var move = new MiniRing.Motion.MoveFile { Id = "own-cut", Kind = "weapon" };
        own = own with
        {
            Weapon = kind,
            Education = own.Education with { WeaponBot = education },
            Moves = MiniRing.Characters.FighterMoves.None with { Flows = new Dictionary<string, MiniRing.Motion.MoveFile> { ["own-cut"] = move } },
        };
        var entered = OrgBouts.Equip(vkf, own);
        var taught = entered.Education.WeaponBot!;
        var weights = taught["TechniqueWeights"]!.AsObject();
        Assert.AreEqual(0.123f, taught["Rest"]!.GetValue<float>());
        Assert.AreEqual(0.07f, taught["Forms"]!["flow-men"]!["Reach"]!.GetValue<float>(), "団体の差分が選手の教育を上書きした");
        Assert.AreEqual(mine, weights["flow-men"]!.GetValue<float>());
        Assert.AreEqual(9f, weights["flow-kesa"]!.GetValue<float>(), "自分で鍛えた型の重み");
        Assert.IsTrue(entered.Moves.Flows.ContainsKey("own-cut"), "持ち込んだ新しい技");
    }

    /// <summary>有効打突の決まり・コート・防具は、記録に往復しても同じ。</summary>
    [TestMethod]
    public void TheReplayKeepsTheRulesTheCourtAndTheArmor()
    {
        var corners = Corners(4) with { Armor = Voxels.ArmorKind.Kendo }; // 今の団体は着けないが、防具の記録も再生できる
        var rules = TvShowRules.Rules(3, 10f, Vkf);
        using var game = new BoxingGame(seed: 4, corners: corners, rules: rules);
        using var stream = new MemoryStream();
        using (var recorder = new ReplayRecorder(stream, game, "test")) { }
        var header = ReplayFile.Read(new MemoryStream(stream.ToArray())).Header;
        Assert.AreEqual(Points, header.MatchSettings!.Rules!.PointRules);
        Assert.AreEqual(corners.Ring, header.Corners.Ring);
        Assert.AreEqual(corners.Armor, header.Corners.Armor);

        // ダウンの扱いが変わる前（形式 32 まで）の三本勝負の記録は、黙ってずれずに断る。
        var old = stream.ToArray();
        BitConverter.GetBytes(32).CopyTo(old, 4); // "MRRP" の次が版
        StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => ReplayFile.Read(new MemoryStream(old))).Message, "point-match");
    }

    /// <summary>胴は、脇を横へ払った打ちだけ。胸の正面と、頭を外れて脇に落ちた振り下ろしは取らない。</summary>
    [TestMethod]
    [DataRow(80f, 10f, true, DisplayName = "脇を横へ払う")]
    [DataRow(10f, 10f, false, DisplayName = "胸の正面")]
    [DataRow(80f, 70f, false, DisplayName = "脇に落ちた面")]
    public void TheBodyScoresOnlyOnAFlankSweep(float flank, float down, bool scores)
    {
        var target = Points.Targets.Single(t => t.MinFlankDegrees > 0f);
        var strike = new StrikeReading(target.Zones[0], target.Parts![0], 12f, 0.1f, 5f, 90f, flank, down);
        Assert.AreEqual(scores ? target : null, Points.Judge(strike));
    }

    /// <summary>審判の宣告は、的の全部・反則・相打ちに団体の言葉がある（中継の画面と台本に英字の符号が出ない）。</summary>
    [TestMethod]
    public void EveryCallOfTheRefereeHasItsWord()
    {
        var words = Vkf.Text.PointWords!;
        PointCall[] calls = [.. Points.Targets.Select(t => new PointCall(null, t.Name, true, 0f, 1)), new(null, "HANSOKU", true, 0f, 1), new(null, "OUT", false, 0f, 1), new(null, "DROP", false, 0f, 1), new(null, "AIUCHI", false, 0f, 1)];
        foreach (var call in calls)
        {
            Assert.IsTrue(words.ContainsKey(call.Point ? call.Name + " ARI" : call.Name), call.Name);
        }

        Assert.AreEqual("面あり", PointCallHud.Word(calls[0], words));
    }

    /// <summary>白線の試合場では、ボットは床の縁でなく白線を境界と読む（線の際では内へ戻る）。線の無い場は縁のまま。</summary>
    [TestMethod]
    public void BotsReadTheLineAsTheBoundary()
    {
        var ring = Vkf.Match.Ring!;
        var plain = ring with { Court = null };
        Assert.AreEqual(plain.Half, plain.PlayHalf);
        Assert.IsLessThan(ring.Half, ring.PlayHalf);
        var nearLine = ring.Center + new System.Numerics.Vector3(ring.PlayHalf - 0.05f, 0f, 0f);
        Assert.IsLessThan(0f, MiniRing.Bots.BoxerBot.StayInside(nearLine, 0.6f, ring).X, "線の際では内へ");
        Assert.AreEqual(0f, MiniRing.Bots.BoxerBot.StayInside(nearLine, 0.6f, plain).X, "線が無ければ、まだ縁は遠い");
    }

    /// <summary>真剣之部は木刀之部と、握る物と出られる国だけが違う: 審判の線・時間・試合場は同じで、刀には木刀に合わせた型の補正を掛けない（docs/BOKUTO.md §5）。</summary>
    [TestMethod]
    public void TheLiveBladeDivisionChangesOnlyTheSword()
    {
        var live = Vkf.In(Vkf.Division("shinken"));
        Assert.AreEqual(Vkf.Match, live.Match);
        Assert.IsNull(live.Entry.Forms);
        Assert.AreEqual(WeaponKind.Katana, live.Entry.Issue);

        var (jin, takumi, division) = OrgBouts.Enter(live, CharacterRoster.Get("jin"), CharacterRoster.Get("takumi-ishiguro"));
        Assert.AreEqual("shinken", division.Id);
        foreach (var fighter in new[] { jin, takumi })
        {
            Assert.AreEqual(WeaponKind.Katana, fighter.Weapon);
        }

        var textbook = WeaponCatalog.Textbook(WeaponKind.Katana).Forms?.GetValueOrDefault("flow-men");
        Assert.AreEqual(textbook, takumi.WeaponStyle!.Forms?.GetValueOrDefault("flow-men"), "刀の教科書のまま");
    }

    /// <summary>木刀で育った選手も、真剣之部で刀を握って戦える: 木刀だけの技（だまし技など）は置いて来て、自分で作った技とその重みは付いて来る。</summary>
    [TestMethod]
    [DataRow("daichi-domon")]
    [DataRow("shun-nikaido")]
    [DataRow("wataru-ninomiya")]
    [DataRow("haruki-miyagi")]
    public void AWoodenSwordFighterCanTakeUpTheLiveBlade(string id)
    {
        var fighter = MiniRing.Arena.Ranking.RankedPool.Find(id)!;
        var wooden = OrgBouts.Equip(Vkf.In(Vkf.Division("open")), fighter).WeaponStyle!;
        var live = OrgBouts.Equip(Vkf.In(Vkf.Division("shinken")), fighter);
        Assert.AreEqual(WeaponKind.Katana, live.Weapon);
        var steel = live.WeaponStyle!;
        var known = MiniRing.Bots.FormSwordsman.FormNames(WeaponKind.Katana, fighter.Moves.Flows);
        Assert.IsEmpty(steel.TechniqueWeights!.Keys.Where(k => !known.Contains(k)).ToList());
        foreach (var own in fighter.Moves.Flows.Keys)
        {
            Assert.AreEqual(wooden.TechniqueWeights!.GetValueOrDefault(own, 1f), steel.TechniqueWeights!.GetValueOrDefault(own, 1f), own);
        }
    }

    /// <summary>全日本の大会（真剣之部）に出られるのは日本の選手だけ。世界の大会（木刀之部）は国を問わない（docs/BOKUTO.md §5）。</summary>
    [TestMethod]
    public void OnlyJapaneseFightersEnterTheAllJapanDivision()
    {
        var (home, abroad) = (CharacterRoster.Get("jin"), CharacterRoster.Get("konrad"));
        var (world, japan) = (Vkf.In(Vkf.Division("open")), Vkf.In(Vkf.Division("shinken")));
        Assert.IsNull(OrgBouts.Ineligible(world, abroad));
        Assert.IsNull(OrgBouts.Ineligible(japan, home));
        Assert.Contains("日本", OrgBouts.Ineligible(japan, abroad)!);
        Assert.IsNull(OrgBouts.Ineligible(Vkf, abroad), "団体には出られる");
        Assert.AreEqual("open", string.Join(' ', OrgBouts.DivisionsOf(Vkf, abroad).Select(d => d.Id)));
        Assert.AreEqual("open shinken", string.Join(' ', OrgBouts.DivisionsOf(Vkf, home).Select(d => d.Id)));
    }

    /// <summary>誰も本籍を置かない真剣之部には、キャンペーンの大会を置かない。木刀之部の大会の id は前のまま（作ったボクサーの戦績が引く）。</summary>
    [TestMethod]
    public void OnlyTheWoodenSwordDivisionHasCampaignEvents()
    {
        var events = MiniRing.Arena.Campaign.CampaignEvents.All.Where(e => e.Org == "vkf").ToList();
        Assert.AreEqual("vkf-rookie vkf-ranking vkf-title", string.Join(' ', events.Select(e => e.Id)));
        Assert.IsTrue(events.All(e => e.Division.Id == "open"));
        Assert.AreEqual("open", OrgBouts.DivisionOf(Vkf, CharacterRoster.Get("jin"))!.Id, "本籍は木刀之部");
        Assert.ThrowsExactly<InvalidDataException>(() => MiniRing.Arena.Campaign.CampaignEvents.FromJson(
            """{ "events": [ { "id": "x", "name": "x", "org": "vkf", "tier": "title", "divisions": ["nope"] } ] }"""));
    }

    /// <summary>構えられなくなった決着にも、画面に出す言葉がある。</summary>
    [TestMethod]
    public void LosingTheGripIsCalledByItsOwnWord()
        => Assert.AreEqual("体崩れ", new TvResult(1, "UNABLE TO CONTINUE  RED WINS", 1, 10f, [], []).Cause);

    /// <summary>しなる武器は、ほかの武器と同じ材質のまま、止まるまでの距離だけが長い（接触の力 = エネルギー ÷ 距離が下がる）。</summary>
    [TestMethod]
    public void AFlexibleWeaponStopsOverALongerDistance()
    {
        var shinai = WeaponLibrary.Get("shinai").Build().Palette;
        var rigid = WeaponLibrary.Get("iron-staff").Build().Palette;
        Assert.AreEqual(rigid.Count, shinai.Count);
        for (var m = 1; m < rigid.Count; m++)
        {
            var (a, b) = (rigid[(byte)m].MechanicsOrDefault, shinai[(byte)m].MechanicsOrDefault);
            Assert.IsGreaterThan(a.Give + 0.01f, b.Give, rigid[(byte)m].Name);
            Assert.AreEqual(a with { Give = 0f }, b with { Give = 0f }, rigid[(byte)m].Name);
        }
    }
}
