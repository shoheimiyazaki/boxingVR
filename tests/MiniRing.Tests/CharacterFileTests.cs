using System.Text.Json;
using System.Text.Json.Nodes;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Desktop;
using MiniRing.Replay;

namespace MiniRing.Tests;

/// <summary>
/// E0（CLAUDE.md §1.8）: キャラクター 1 人 1 ファイル（体 ＋ 教科書 ＋ 教育 ＋ 育ちの記録）の読み込み・検証、
/// 教育の解決（教科書 → education.style → education.vs[相手]）、解決したスタイルが試合・意図操作・記録に通ること。
/// 教育が空なら今と同じ試合になること自体は <see cref="CharacterSamenessTests"/>。
/// </summary>
[TestClass]
[TestCategory("L4")]
[TestCategory("slow")]
public sealed class CharacterFileTests
{
    private static string Json(string id) => CharacterRosterTests.RosterFileJson(id);

    /// <summary>名簿のキャラの education.weaponBot が持ってよい鍵（倒れた相手への攻め・型の経路の差分・狙いの切り替え・型の選び方・振りかぶりを捨てる間合い）。</summary>
    // 2026-12-19: Defense = 武器の守りの教育（hikaru: 予告を読む守り、docs/WEAPON_DEFENSE.md §20.6・docs/LIGHTSABER.md）。
    private static readonly HashSet<string> WeaponBotEducated = ["Ground", "Forms", "AutoAim", "TechniqueWeights", "Overrun", "CloseWindow", "Defense", "Lunge"];

    /// <summary>組み込みの 1 人ぶんのファイルの education を差し替えた JSON。</summary>
    private static string WithEducation(string id, string education) => CharacterRosterTests.WithEducation(Json(id), education);

    private static FighterCharacter Load(string id, string education)
        => CharacterRoster.FromFiles([(id + ".json", WithEducation(id, education))], CharacterRoster.All.Select(c => c.Id).ToList()).Single();

    [TestMethod]
    public void BuiltInRoster_IsOneFilePerCharacter_InTheDecidedOrder_WithOnlyTheGamePlanEducated()
    {
        // 手で作った名簿（新人リーグで作られ登録された選手 = record の kind: generated は CircuitTests・下の行が見る）。2026-11-18: 柔術家 ren を足して 18 人。
        var handMade = MiniRing.Arena.Circuit.ProspectFactory.ReservedIds(CharacterRoster.All).ToHashSet();
        var all = CharacterRoster.All.Where(c => handMade.Contains(c.Id)).ToList();
        Assert.HasCount(21, all); // 2026-12-23: 大型の六足 orgud で 21 人、2026-11-25: 四足の galva で 19 人、2026-12-19: ライトセーバーの hikaru で 20 人
        // 2026-11-25: IVF の新人リーグの上位 10 人。教育は生成の小さな揺らぎ（FighterCommand を出す側の値）と、物語から入れた休みの好みだけ、記録は生成の 1 行。
        var allowed = MiniRing.Arena.Circuit.CircuitConfig.Of("ivf").Education.Keys.Select(k => k.Key).Concat(["Southpaw", "BreakLikes"]).ToHashSet();
        foreach (var c in CharacterRoster.All.Where(c => !handMade.Contains(c.Id)))
        {
            Assert.IsTrue(c.Education.Style.All(p => allowed.Contains(p.Key)), c.Id);
            Assert.AreEqual(0, c.Education.Vs.Count, c.Id);
            // 生成の 1 行は必ず残る。鍛えて採った教育の値は kind: education の行（種と結果）を足す（2026-12-23、andre-bishop の手数、docs/BOT_PDCA.md）。
            var kinds = c.Record.Select(r => r["kind"]!.GetValue<string>()).ToList();
            Assert.AreEqual(1, kinds.Count(k => k == "generated"), c.Id);
            Assert.IsTrue(kinds.All(k => k is "generated" or "education"), $"{c.Id}: {string.Join(",", kinds)}");
        }

        Assert.HasCount(14, CharacterRoster.Countries.Keys.Where(k => all.Any(c => c.Country.Id == k)).ToList()); // 2026-12-24: 多足の 2 体の出身（turga）
        // 多足の 2 体（galva・orgud）は、鎌の経路と前脚の蹴りを練習した教育と、その育ちの記録（record: claw-plane）を持つ（docs/plans/SIX_LIMBED_ALIEN_PLAN.md）。
        foreach (var c in all.Where(c => c.Id is not ("galva" or "orgud")))
        {
            // 2026-11-18: 教育は休みの動作の好み（BreakLikes）と戦略の層（GamePlan: 得意な間合いの表）。2026-11-24: VFC の練習したキャラは倒れた相手への攻め
            // （Ground*、武器を握るなら education.weaponBot.Ground）も。ほかの値は教科書そのもの。
            Assert.AreEqual("BreakLikes,GamePlan", string.Join(",", c.Education.Style.Select(p => p.Key).Where(k => !CharacterRosterTests.GroundKeys.Contains(k)).Order()), c.Id);
            Assert.AreEqual(0, c.Education.Vs.Count, c.Id);
            // 2026-11-26: 剣士 3 人は、無防備な相手を 1 振りで倒す型の経路の差分（Forms）と狙いの切り替え（AutoAim）も（docs/BOT_PDCA.md「剣士 3 人の 1 振り」）。
            Assert.IsTrue(c.Education.WeaponBot is null || c.Education.WeaponBot.All(p => WeaponBotEducated.Contains(p.Key)), c.Id);
            // 2026-11-26: 剣の型を練習し直した剣士は、その比べ直しの結果を育ちの記録（record の kind: swordpractice）に残す（CLAUDE.md §1.8。エドガー、物理 103）。
            // 2026-12-11: 流れる型の選び方を比べ直した剣士は kind: formchoice（docs/plans/LAB_WEAPON_MOTIONS_PLAN.md §5 第 7 段）。
            // 2026-12-19: 別のキャラから写して作ったキャラは、何を写したかを kind: origin に残す（hikaru = jin の体と教育 ＋ ライトセーバー）。
            // 2026-12-19: 試し斬りで探した型の値（採らなかった物も）は kind: tameshigiri（jin の首の高さの袈裟、docs/TAMESHIGIRI.md §6）。
            // 2026-12-19: 教育を比べ直して採った値は kind: education（hikaru の Lunge、docs/LIGHTSABER.md §9）。
            // 2026-12-23: ユーザーが選んだ体格の変更は kind: build（jin の筋肉 0.95 → 1.05、docs/WEAPON_DEFENSE.md §37.3）。
            Assert.IsTrue(c.Record.All(r => r["kind"]?.GetValue<string>() is "swordpractice" or "formchoice" or "origin" or "education" or "tameshigiri" or "build"), c.Id);
            var textbook = BotCatalog.Style(c.StyleName);
            CharacterRosterTests.AssertTextbookPlusGamePlan(textbook, c.Resolve(), c.Id);
            CharacterRosterTests.AssertTextbookPlusGamePlan(textbook, c.Resolve("marcus"), c.Id);
            CharacterRosterTests.AssertTextbookPlusGamePlan(textbook, c.Style, c.Id);
            Assert.IsNotEmpty(c.Style.GamePlan!.Own, c.Id);
            Assert.IsEmpty(c.Style.GamePlan.Foe, "no opponent, no foe table: " + c.Id);
        }
    }

    // ---- 読み込みの検証 ----

    [TestMethod]
    public void Load_RejectsAFileNameThatIsNotTheId_ADuplicateId_AndAMissingOrder()
    {
        var jin = Json("jin");
        var wrongName = Assert.ThrowsExactly<InvalidDataException>(() => CharacterRoster.FromFiles([("someone.json", jin)]));
        Assert.Contains("someone.json", wrongName.Message);
        Assert.Contains("jin", wrongName.Message);

        var duplicate = Assert.ThrowsExactly<InvalidDataException>(() => CharacterRoster.FromFiles([("jin.json", jin), ("jin.json", jin)]));
        Assert.Contains("重複", duplicate.Message);

        var noOrder = jin.Replace("\"order\": 1,", string.Empty, StringComparison.Ordinal);
        Assert.AreNotEqual(jin, noOrder);
        Assert.Contains("order", Assert.ThrowsExactly<InvalidDataException>(() => CharacterRoster.FromFiles([("jin.json", noOrder)])).Message);
    }

    [TestMethod]
    [DataRow("{ \"style\": { \"Agression\": 0.5 }, \"vs\": {}, \"weaponBot\": null }", "education.style.Agression")]
    [DataRow("{ \"style\": { \"Aim\": { \"Chinn\": 2 } }, \"vs\": {}, \"weaponBot\": null }", "Chinn")]
    [DataRow("{ \"style\": { \"Name\": \"x\" }, \"vs\": {}, \"weaponBot\": null }", "education.style.Name")]
    [DataRow("{ \"style\": { \"Build\": { \"Height\": 2 } }, \"vs\": {}, \"weaponBot\": null }", "education.style.Build")]
    [DataRow("{ \"style\": { \"ComboWeights\": { \"no-such-combo\": 1 } }, \"vs\": {}, \"weaponBot\": null }", "no-such-combo")]
    [DataRow("{ \"style\": {}, \"vs\": { \"akira\": { \"Aggresion\": 1 } }, \"weaponBot\": null }", "education.vs.akira.Aggresion")]
    [DataRow("{ \"style\": {}, \"vs\": { \"nobody\": { \"Aggression\": 1 } }, \"weaponBot\": null }", "nobody")]
    [DataRow("{ \"style\": {}, \"vs\": {}, \"weaponBot\": { \"Anything\": 1 } }", "weaponBot")]
    public void Load_RejectsABrokenEducation_WithAMessageThatNamesTheKey(string education, string expected)
    {
        var error = Assert.ThrowsExactly<InvalidDataException>(() => Load("marcus", education));
        Assert.Contains(expected, error.Message);
        Assert.Contains("marcus", error.Message);
    }

    [TestMethod]
    public void Load_RejectsANullRecordEntry_AndAnUnknownFileKey_AndKeepsTheRecord()
    {
        var marcus = Json("marcus");
        Assert.ThrowsExactly<InvalidDataException>(() => CharacterRoster.FromFiles([("marcus.json", marcus.Replace("\"record\": []", "\"record\": [null]", StringComparison.Ordinal))]));
        Assert.ThrowsExactly<InvalidDataException>(() => CharacterRoster.FromFiles([("marcus.json", marcus.Replace("\"record\": []", "\"record\": [], \"power\": 1", StringComparison.Ordinal))]));
        var kept = marcus.Replace("\"record\": []", "\"record\": [ { \"date\": \"2026-11-17\", \"method\": \"cma-es\", \"adopted\": true } ]", StringComparison.Ordinal);
        var loaded = CharacterRoster.FromFiles([("marcus.json", kept)]).Single();
        Assert.HasCount(1, loaded.Record);
        Assert.AreEqual("cma-es", loaded.Record[0]["method"]!.GetValue<string>());
    }

    // ---- 解決: 重ね方 ----

    [TestMethod]
    public void Resolve_MergesObjectsByKey_ReplacesValues_AndKeepsTheTextbooksName()
    {
        var marcus = Load("marcus", "{ \"style\": { \"Aggression\": 0.3, \"Aim\": { \"Chin\": 5 }, \"ComboWeights\": { \"1-2\": 99 } }, \"vs\": {}, \"weaponBot\": null }");
        var textbook = BotCatalog.Champion;
        var resolved = marcus.Resolve();
        Assert.AreEqual(0.3f, resolved.Aggression, "a value is replaced");
        Assert.AreEqual(5f, resolved.Aim!.Chin, "the object is merged by key: Chin replaced");
        Assert.AreEqual(textbook.Aim!.Temple, resolved.Aim.Temple, "the other Aim keys stay from the textbook (recursion)");
        Assert.AreEqual(textbook.Aim.ExposedBrain, resolved.Aim.ExposedBrain);
        Assert.AreEqual(99f, resolved.ComboWeights["1-2"]);
        Assert.AreEqual(textbook.ComboWeights["1-2-3"], resolved.ComboWeights["1-2-3"], "the other combos stay");
        Assert.AreEqual(textbook.ComboWeights.Count, resolved.ComboWeights.Count);
        Assert.AreEqual(textbook.PunchSpeed, resolved.PunchSpeed, "keys that were not written are the textbook's");
        Assert.AreEqual("champion", resolved.Name, "the name stays the textbook's (karate etc. are decided by name)");
        Assert.AreEqual(1f, textbook.Aggression, "resolving never touches the shared textbook");
    }

    [TestMethod]
    public void Resolve_VsLayersOnTopOfStyle_ForThatOpponentOnly()
    {
        var marcus = Load("marcus", "{ \"style\": { \"Aggression\": 0.3, \"ComboWeights\": { \"1-2\": 99 } }, \"vs\": { \"akira\": { \"Aggression\": 0.9 } }, \"weaponBot\": null }");
        var general = marcus.Resolve("dmitri");
        var vsAkira = marcus.Resolve("akira");
        Assert.AreEqual(0.3f, general.Aggression);
        Assert.AreEqual(0.3f, marcus.Resolve().Aggression, "no opponent: the general education only");
        Assert.AreEqual(0.9f, vsAkira.Aggression, "vs wins over style");
        Assert.AreEqual(99f, vsAkira.ComboWeights["1-2"], "the general education still holds under vs");
        Assert.AreEqual("champion", vsAkira.Name);
    }

    // ---- 解決したスタイルが試合・意図操作・記録に通る ----

    private static (FighterCharacter Red, FighterCharacter Blue) Educated()
    {
        // GuardHeight: 構えの高さはいつも見える違い（手数 Aggression と RangePress は攻めの間にしか効かず、打ち合いの続く試合では、弱った相手を詰める層（LogicVersion 36）が間を縮めて差が出ないことがある）。
        var red = Load("marcus", "{ \"style\": { \"Aggression\": 0.2, \"RangePress\": 3, \"GuardHeight\": 1.4 }, \"vs\": { \"dmitri\": { \"Aggression\": 0.4 } }, \"weaponBot\": null }");
        var blue = Load("dmitri", "{ \"style\": { \"Aggression\": 0.6 }, \"vs\": {}, \"weaponBot\": null }");
        return (red, blue);
    }

    [TestMethod]
    public void Match_PassesTheResolvedStyle_ToBothBotsAndBothIntentControls()
    {
        var (red, blue) = Educated();
        var spectate = new MatchSelection(MatchMode.Spectate, red, blue).Corners;
        Assert.AreEqual(0.4f, spectate.RedBotStyle!.Aggression, "red: the vs dmitri layer");
        Assert.AreEqual(0.6f, spectate.CpuStyle!.Aggression, "blue: its general education");
        Assert.AreEqual(0.6f, BotStyle.FromJson(spectate.CpuStyleJson!).Aggression, "the recorded CPU style is the resolved whole");
        Assert.AreEqual("champion", spectate.PlayerName, "names stay the textbooks (IsKarate etc.)");
        Assert.AreEqual("slugger", spectate.CpuName);

        // 別の相手なら、赤は一般の教育だけ。
        var other = new MatchSelection(MatchMode.Spectate, red, CharacterRoster.Get("albert")).Corners;
        Assert.AreEqual(0.2f, other.RedBotStyle!.Aggression);

        // 人が操る側の意図の解釈（赤・2P の青）に同じ解決済みのスタイルが届く。
        var single = new MatchSelection(MatchMode.Single, red, blue).Corners;
        Assert.IsNull(single.RedBotStyle, "a human plays red");
        Assert.AreEqual(0.4f, single.PlayerStyle!.Aggression);
        Assert.AreEqual(0.4f, LocalVersusControl.RedControl(single).Style!.Aggression);
        var versus = new MatchSelection(MatchMode.Versus, red, blue).Corners;
        Assert.AreEqual(0.4f, LocalVersusControl.RedControl(versus).Style!.Aggression);
        Assert.AreEqual(0.6f, LocalVersusControl.BlueControl(versus).Style!.Aggression, "2P blue plays with its own resolved style");

        // 教育の無いキャラは教科書そのもの（今までの名前引きと同じ物）。
        var plain = new MatchSelection(MatchMode.Single, CharacterRoster.Get("marcus"), CharacterRoster.Get("dmitri")).Corners;
        CharacterRosterTests.AssertTextbookPlusGamePlan(BotCatalog.Champion, plain.PlayerStyle!, "marcus");
    }

    [TestMethod]
    public void Education_ChangesTheMatch_AndReplayKeepsTheRecordedStyleWhateverTheFilesSayLater()
    {
        var (red, blue) = Educated();
        // 途中の毎秒の状態で比べる（試合の終わりの 1 点だけでは、ダウンでラウンドが作り直されると両方が同じ初めの状態に戻り、差が見えないことがある: LogicVersion 36 で起きた）。
        var plainChecksum = RunChecksums(new MatchSelection(MatchMode.Spectate, CharacterRoster.Get("marcus"), CharacterRoster.Get("dmitri")).Corners, 13.43f);
        var educatedChecksum = RunChecksums(new MatchSelection(MatchMode.Spectate, red, blue).Corners, 13.43f);
        Assert.IsTrue(plainChecksum.Zip(educatedChecksum).Any(p => p.First != p.Second), "the education reaches the bots");

        foreach (var mode in new[] { MatchMode.Spectate, MatchMode.Single })
        {
            var corners = new MatchSelection(mode, red, blue, Referee: false).Corners;
            using var game = new BoxingGame(seed: 7, corners: corners);
            using var stream = new MemoryStream();
            using (var recorder = new ReplayRecorder(stream, game, "test"))
            {
                for (var i = 0; i < 2 * ReplayRecorder.ChecksumInterval; i++)
                {
                    recorder.Step(game, default, 1f / 60f);
                }
            }

            // 名簿のファイル（教育）が後で変わっても、記録の見出しの解決済みのスタイルで同じ試合になる（名簿は引かない）。
            var data = ReplayFile.Read(new MemoryStream(stream.ToArray()));
            var header = data.Header.Corners;
            Assert.AreEqual(0.6f, header.CpuStyle!.Aggression, mode.ToString());
            Assert.AreEqual(0.4f, header.PlayerStyle!.Aggression, mode.ToString());
            Assert.AreEqual(mode == MatchMode.Spectate ? 0.4f : (float?)null, header.RedBotStyle?.Aggression, mode.ToString());
            var result = ReplayPlayer.Verify(data);
            Assert.IsTrue(result.Reproduced, mode.ToString());
            Assert.AreEqual(2, result.ChecksumsMatched, mode.ToString());
        }
    }

    [TestMethod]
    public void OldRecordings_WithoutAPlayerStyle_StillRead_AndTheVersionWasRaised()
    {
        var version = ReplayFile.Version;
        Assert.AreEqual(35, version, "v35: both seats may hold a second weapon in the left hand (PlayerOffWeapon, CpuOffWeapon); v34: the match rules may carry the bokuto referee (Official); v33: the point match waits out knockdowns; v32: v31 with the armour and the point rules of v30 (two branches used 31 for different files); v31: the command may carry a firearm part (trigger, release, fingers, pump), and the venue crowd may carry a seat, a facing and a look, and has a new body and mind; v30: matchSettings may carry the point rules (kendo: targets, blade angle, stops, fouls); v29: the venue crowd may carry Pace and Temper, and the crowd has the fighters' body and a new mind; v28: the venue carries its gimmicks as one list (Gimmicks: kind, resolved values, package mark) and the scripts (Cues); older venues are upgraded on read; v27: the venue may carry the collapse (Collapse: seeded falling loads) and the crane slew (Slew); v26: matchSettings may carry the custom weapons (CustomWeapons); v25: the venue may turn the count off (Count); v24: the venue may carry trains (kinematic trains with a seeded timetable); v23: the venue may carry bonded floor tiles (Bond mortar: the foot weld breaks); v22: the venue may carry breakable walls and the crane wrecking ball; v21: the venue may carry the crowd (waiter and onlooker NPCs) and the shop props (table, plate, cup, tray); v20: matchSettings may carry the venue presses and belts; v19: matchSettings may carry the whole venue (static pieces); v18: commands carry the stance feet (FighterCommand.Stance, a flag and 4 floats); v17: matchSettings may carry the control styles of bot-vs-bot bouts without RedBotStyle or CpuStyleJson (roster league, fighter kit); v16: the header carries the fighter package marks (seat, id, content hash) after the material version; v15: the header carries the material version (L1) after the match settings; v14: leg commands carry the foot point (ankle or heel); v13: steps carry the step command; v12: leg commands carry the knee control; v11: steps carry the hand Slide flags; v10: steps carry the elbow tuck; v9: matchSettings may carry PlayerStyleJson (v8) and the weapon-bot style JSONs (v9)");
        var corners = new MatchSelection(MatchMode.Single, CharacterRoster.Get("marcus"), CharacterRoster.Get("dmitri")).Corners;
        var options = new JsonSerializerOptions { IncludeFields = true };
        var node = JsonNode.Parse(JsonSerializer.Serialize(ReplayMatchSettings.From(corners, null), options))!.AsObject();
        Assert.IsNotNull(node["PlayerStyleJson"], "the new field is written");
        node.Remove("PlayerStyleJson");
        var old = JsonSerializer.Deserialize<ReplayMatchSettings>(node.ToJsonString(), options)!;
        Assert.IsNull(old.PlayerStyleJson, "a record without the field reads as null (the old way of deciding)");
        Assert.IsNull(old.Apply(corners).PlayerStyle);
    }

    private static List<ulong> RunChecksums(BoxingCorners corners, float seconds)
    {
        using var game = new BoxingGame(seed: 3, corners: corners);
        var sums = new List<ulong>();
        for (var i = 0; i < (int)(seconds * 60f); i++)
        {
            game.Step(default, 1f / 60f);
            if (i % 60 == 59)
            {
                sums.Add(game.StateChecksum());
            }
        }

        return sums;
    }

    private static ulong RunChecksum(BoxingCorners corners, float seconds)
    {
        using var game = new BoxingGame(seed: 3, corners: corners);
        for (var i = 0; i < (int)(seconds * 60f); i++)
        {
            game.Step(default, 1f / 60f);
        }

        return game.StateChecksum();
    }

    // ---- ファイルのパスから読む入口 ----

    [TestMethod]
    public void LoadFile_And_LoadDirectory_ReadAPlayersCharacter_AndRefuseBuiltInIds()
    {
        var builtIn = CharacterRoster.All.Count;
        var dir = Path.Combine(Path.GetTempPath(), "miniring_chars_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var mine = CharacterRosterTests.WithEducation(Json("jin").Replace("\"id\": \"jin\"", "\"id\": \"newbie\"", StringComparison.Ordinal)
                .Replace("\"order\": 1", "\"order\": 100", StringComparison.Ordinal),
                "{ \"style\": { \"Aggression\": 0.5 }, \"vs\": { \"marcus\": { \"Aggression\": 0.8 } }, \"weaponBot\": null }");
            File.WriteAllText(Path.Combine(dir, "newbie.json"), mine);
            var one = CharacterRoster.LoadFile(Path.Combine(dir, "newbie.json"));
            Assert.AreEqual("newbie", one.Id);
            Assert.AreEqual(0.8f, one.Resolve("marcus").Aggression, "vs a built-in character is allowed");
            Assert.AreEqual(0.5f, one.Resolve("akira").Aggression);
            Assert.HasCount(1, CharacterRoster.LoadDirectory(dir));
            Assert.HasCount(21, MiniRing.Arena.Circuit.ProspectFactory.ReservedIds(CharacterRoster.All), "the built-in roster is untouched");

            File.WriteAllText(Path.Combine(dir, "jin.json"), Json("jin"));
            Assert.Contains("組み込み", Assert.ThrowsExactly<InvalidDataException>(() => CharacterRoster.LoadDirectory(dir)).Message);
            File.Delete(Path.Combine(dir, "jin.json"));

            File.WriteAllText(Path.Combine(dir, "wrong.json"), mine);
            Assert.ThrowsExactly<InvalidDataException>(() => CharacterRoster.LoadFile(Path.Combine(dir, "wrong.json")));
            Assert.ThrowsExactly<DirectoryNotFoundException>(() => CharacterRoster.LoadDirectory(Path.Combine(dir, "nothing")));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
