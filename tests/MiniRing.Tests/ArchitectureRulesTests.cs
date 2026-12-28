using System.Text.RegularExpressions;

namespace MiniRing.Tests;

/// <summary>
/// CLAUDE.md の軸のうち、ソースの書き方で破られうるものを機械で確かめる（どのエージェントが書いても同じ所で止まるように）。
/// <list type="bullet">
/// <item>§1.6 決定的であること: 試合を計算するコード（games/MiniRing・src/Aigis.Physics・src/Aigis.Foundation）に、種なしの乱数・時計を書かない。
/// 試合の外で使う所（記録のファイル名・見出しの日時など）は、その行かすぐ上の行に <c>// determinism-ok: 理由</c> を書く。</item>
/// <item>§3 Bepu の型は Aigis.Physics の外へ出さない: ほかのプロジェクトのソースが BepuPhysics・BepuUtilities を参照しない。</item>
/// </list>
/// </summary>
[TestClass]
[TestCategory("L0")]
public sealed class ArchitectureRulesTests
{
    private const string DeterminismMarker = "determinism-ok:";

    private static readonly (Regex Pattern, string Why)[] Nondeterministic =
    [
        (new Regex(@"new\s+(System\.)?Random\s*\(\s*\)"), "種なしの Random（種を渡す: new Random(seed)）"),
        (new Regex(@"\bRandom\.Shared\b"), "共有の Random（種が無い）"),
        (new Regex(@"\bDateTime(Offset)?\.(Now|UtcNow|Today)\b"), "時計"),
        (new Regex(@"\bEnvironment\.TickCount(64)?\b"), "時計"),
        (new Regex(@"\bGuid\.NewGuid\s*\("), "毎回違う値"),
    ];

    private static readonly Regex BepuReference = new(@"^\s*(global\s+)?using\s+(static\s+)?Bepu|\bglobal::Bepu|\bBepu(Physics|Utilities)\.[A-Z]");

    [TestMethod]
    public void MatchCode_HasNoClockOrUnseededRandom_ExceptMarkedLines()
    {
        var root = RepoRoot();
        var violations = new List<string>();
        foreach (var dir in new[] { "games/MiniRing", "src/Aigis.Physics", "src/Aigis.Foundation" })
        {
            foreach (var (path, lines) in Sources(Path.Combine(root, dir)))
            {
                for (var i = 0; i < lines.Length; i++)
                {
                    var code = StripComment(lines[i]);
                    foreach (var (pattern, why) in Nondeterministic)
                    {
                        if (pattern.IsMatch(code) && !lines[i].Contains(DeterminismMarker) && (i == 0 || !lines[i - 1].Contains(DeterminismMarker)))
                        {
                            violations.Add($"{Path.GetRelativePath(root, path)}:{i + 1}: {why}: {lines[i].Trim()}");
                        }
                    }
                }
            }
        }

        Assert.AreEqual(0, violations.Count,
            "試合の計算に時計・種なしの乱数を入れない（CLAUDE.md §1.6）。試合の外の用途なら // " + DeterminismMarker + " 理由 を書く:\n" + string.Join("\n", violations));
    }

    /// <summary>リポジトリの根の探し方は <see cref="TestPaths"/> の 1 か所。写しが増えると、目印のファイルを動かしたときに全部を直すことになる。</summary>
    [TestMethod]
    public void Tests_FindTheRepositoryRoot_InOnePlace()
    {
        var search = new Regex(@"File\.Exists\(.*""(CLAUDE\.md|MiniRing\.slnx)""");
        var copies = Sources(Path.Combine(RepoRoot(), "tests"))
            .Where(s => Path.GetFileName(s.Path) is not ("TestPaths.cs" or "ArchitectureRulesTests.cs") && s.Lines.Any(l => search.IsMatch(l)))
            .Select(s => Path.GetFileName(s.Path)).ToList();
        Assert.IsEmpty(copies, "TestPaths.RepoRoot を使う: " + string.Join(", ", copies));
    }

    /// <summary>Arena の Program.cs はコマンドの振り分けだけを持つ。コマンドの中身は Commands/ の題ごとのファイルか、専用のクラスへ。</summary>
    [TestMethod]
    public void TheArenaProgram_OnlyDispatches()
    {
        var functions = File.ReadLines(Path.Combine(RepoRoot(), "games", "MiniRing.Arena", "Program.cs"))
            .Select(l => Regex.Match(l, @"^static \S+ (\w+)\(")).Where(m => m.Success).Select(m => m.Groups[1].Value).ToList();
        Assert.IsEmpty(functions.Where(f => f is not ("Print" or "Usage" or "Help")).ToList(), "Program.cs に足さず、games/MiniRing.Arena/Commands/ へ置く。");
    }

    [TestMethod]
    public void OnlyAigisPhysics_ReferencesBepu()
    {
        var root = RepoRoot();
        var violations = new List<string>();
        foreach (var dir in new[] { "games", "src", "tests" })
        {
            foreach (var (path, lines) in Sources(Path.Combine(root, dir)))
            {
                var relative = Path.GetRelativePath(root, path).Replace('\\', '/');
                if (relative.StartsWith("src/Aigis.Physics/", StringComparison.Ordinal))
                {
                    continue;
                }

                for (var i = 0; i < lines.Length; i++)
                {
                    if (BepuReference.IsMatch(StripComment(lines[i])))
                    {
                        violations.Add($"{relative}:{i + 1}: {lines[i].Trim()}");
                    }
                }
            }
        }

        Assert.AreEqual(0, violations.Count, "Bepu の型は Aigis.Physics の外へ出さない（CLAUDE.md §3）:\n" + string.Join("\n", violations));
    }

    // ── 依存の向き（物理の憲法 §2.1・地図 V14、2026-11-28）: 下の層は上の層の型・名前を知らない。今守れている所は 0 件で固め、
    // 破っている所は「既知」の一覧に書く（直したら一覧から消す。一覧の外が増えたら落ちる。一覧の物が直ったのに残っていても落ちる）。

    /// <summary>L0（数値の土台・解き手）と L1 の局所の式が人体の部位の名前を持つファイル。V3（HumanoidRagdoll は S2-2 で games/MiniRing/Body へ移し、StepProfile の欄名 Elbows は LimbContacts にして、一覧は空: 2026-12-08 physics-layers P1）。</summary>
    private static readonly HashSet<string> KnownEngineBodyNames = [];

    private static readonly Regex BodyPartName = new(@"\b(Humanoid|Elbow|Knee|Pelvis|Shoulder|Forearm)");

    [TestMethod]
    public void TheEngine_DoesNotKnowTheHumanBody_ExceptTheKnownFiles()
    {
        var found = FilesMatching(["src/Aigis.Physics", "src/Aigis.Foundation"], BodyPartName);
        AssertKnown(found, KnownEngineBodyNames, "L0/L1（Aigis）が人体の部位の名前を持つ（物理の憲法 §1 L0「持たない」・DEBT「L0 が人体を知る」）");
    }

    /// <summary>
    /// 体の生成（寸法・質量・関節・ボクセル）は体の種類を尋ねず、体の記述（<c>BodyBuild.Plan</c>: <c>BodyPlan</c>）の値だけを読む（地図 V2・P2、2026-12-08）。
    /// <c>FourLegged</c> を読んでよいのは、(a) 体の記述を選ぶ入力の境界（キャラクターのファイル・キャラメイク・体格の解き）と、
    /// (b) 足の運び・歩き方・ボットの判断・操作・描画など生成の外（立つ・歩くはこの計画の外で、DEBT として残す）だけ。新しい生成のコードが読んだら落ちる。
    /// 限界: 見るのはファイル単位。一覧にある <c>Fighter.cs</c> には生成（<c>BuildDetachable</c>・<c>AddToes</c>・<c>AddRearRig</c>）と制御が同居し、
    /// 残る読み（2806・3386・3494・3516・4248・5861 行付近）は制御・IK で、生成の側の新しい読みはこのテストでは拾えない（P6(c) で層ごとにファイルを分けると拾える）。
    /// </summary>
    private static readonly HashSet<string> KnownFourLeggedReaders =
    [
        // (a) 入力の境界: 体の記述を選ぶ印を読み書きする
        "games/MiniRing/Characters/CharacterFile.cs", "games/MiniRing/Characters/CharacterMaker.cs", "games/MiniRing/Characters/CharacterRoster.cs",
        // (b) 生成の外: 足の運び・歩き方・立つ制御（DEBT。この計画では触らない）
        "games/MiniRing/Fighter.cs", "games/MiniRing/Fighter.ArmControl.cs", "games/MiniRing/Fighter.LegControl.cs", "games/MiniRing/Fighter.Support.cs", "games/MiniRing/Fighter.Balance.cs", "games/MiniRing/Fighter.Crouch.cs",
        "games/MiniRing/Locomotion/FootActuator.cs", "games/MiniRing/Locomotion/FootSole.cs", "games/MiniRing/Locomotion/LocomotionState.cs", "games/MiniRing/Locomotion/PairFootDrive.cs",
        // (b) 生成の外: ボットの判断・操作・武器の持ち方・分類（見える体の特徴を読む）
        "games/MiniRing/Bots/BoxerBot.cs", "games/MiniRing/Bots/BoxerBot.Attack.cs", "games/MiniRing/FrontLegStrike.cs", "games/MiniRing/BoxingGame.Weapons.cs", "games/MiniRing/Motion/VrPlayerMapper.cs",
        "games/MiniRing/Characters/FighterCategory.cs", "games/MiniRing.Desktop/DesktopFighterControl.cs", "games/MiniRing.Desktop/KeyboardControl.cs",
    ];

    [TestMethod]
    public void BodyGeneration_ReadsThePlan_NotTheSpeciesFlag()
    {
        var found = FilesMatching(["games"], new Regex(@"FourLegged")).Where(f => !f.StartsWith("games/MiniRing/BodyBuild.cs", StringComparison.Ordinal)).ToHashSet();
        AssertKnown(found, KnownFourLeggedReaders, "体の生成が体の種類の印 FourLegged を読んだ（BodyBuild.Plan の値を読む。足す種類はここではなく BodyPlan の値で）");
    }

    /// <summary>L1 の材料の表（games/MiniRing/Materials）は体・試合・判断・キャラを知らない。</summary>
    [TestMethod]
    public void TheMaterialTable_KnowsNothingAboveIt()
    {
        var above = new Regex(@"\b(Fighter|BoxingGame|BoxerAnatomy|BoxerBody|MatchRules|Organization|CharacterFile|BotStyle|BoxerBot)\b|MiniRing\.(Bots|Characters|Voxels)");
        AssertKnown(FilesMatching(["games/MiniRing/Materials"], above), [], "L1 の材料の表が上の層を参照した");
    }

    /// <summary>
    /// L5（ボット: games/MiniRing/Bots）は剛体・ボクセル・体の真の状態（<c>Fighter</c>）・試合（<c>BoxingGame</c>）を直接読まない（感覚の出口 <c>FighterSense</c> だけ）。
    /// 既知: 試合の定数（どちらの手が武器の手か）を読む所と、ドリルの台（L6 の道具がボットの棚にある）。
    /// </summary>
    private static readonly HashSet<string> KnownBotReachesDown =
    [
        "games/MiniRing/Bots/GroundStrike.cs", // BoxingGame.WeaponHand（試合の決まりの定数）
        "games/MiniRing/Bots/BotArena.cs", "games/MiniRing/Bots/DefenseDrill.cs", // 試合を組むドリルの台（L6 の道具。Arena へ移せば消える）
    ];

    [TestMethod]
    public void Bots_ReadOnlyTheirSense_ExceptTheKnownFiles()
    {
        var below = new Regex(@"\b(PhysicsWorld|VoxelBody|VoxelGrid|BoxingGame)\b|\bFighter\b(?=\s*[.\s,)>\]])");
        AssertKnown(FilesMatching(["games/MiniRing/Bots"], below), KnownBotReachesDown, "L5 が感覚の出口の外（剛体・ボクセル・体・試合）を読んだ");
    }

    /// <summary>
    /// L3（体: Fighter の partial・FighterTuning・FighterCommand・FighterMath）は上の層（L5 ボット・L6 試合・団体）の型を読まない（物理の憲法 §2.1: 下は上を知らない）。
    /// 既知（コードの行だけを見る。注釈は数えない）:
    /// <list type="bullet">
    /// <item>Fighter.Crouch.cs: <c>BoxingGame.RingSurfaceHeight</c>（多足の体を生成の直後に床へ降ろす高さ）。直し方: リングの床の高さを L6 から環境の値（<c>Fighter.Spawn</c> の引数）で渡す。</item>
    /// </list>
    /// </summary>
    private static readonly HashSet<string> KnownBodyReachesUp = ["games/MiniRing/Fighter.Crouch.cs"];

    [TestMethod]
    public void TheBody_DoesNotKnowTheMatchOrTheBots_ExceptTheKnownFiles()
    {
        var above = new Regex(@"\b(BoxingGame|MatchRules|Organization|BoxerBot|BotStyle|CharacterFile)\b|MiniRing\.(Bots|Characters)");
        var found = FilesMatching(["games/MiniRing"], above, relative => IsBodyFile(relative));
        AssertKnown(found, KnownBodyReachesUp, "L3（体）が上の層（ボット・試合・団体・キャラ）を参照した（体は入力の契約 FighterCommand と環境の値だけを受け取る。物理の憲法 §2.1）");
    }

    private static bool IsBodyFile(string relative) =>
        relative.StartsWith("games/MiniRing/Fighter", StringComparison.Ordinal) && relative.IndexOf('/', "games/MiniRing/".Length) < 0
        && !relative.StartsWith("games/MiniRing/FighterSense", StringComparison.Ordinal);

    /// <summary>
    /// L2（体の記述と剛体の表: Voxels/・Body/）は L3（<c>Fighter</c>）を読まない: L2 は体の記述・剛体の表だけを受け取る形にする（逆向きの参照）。
    /// 既知（今は 4 つ。直し方はどれも「<c>Fighter</c> を渡す」を「必要な値（記述・剛体の表・寸法）を渡す」に変える。DEBT「層の混ざり」）:
    /// <list type="bullet">
    /// <item>BoxerBody.cs: コンストラクタが <c>Fighter</c> を受け取る → 部位の剛体の表と体の寸法を受け取る。</item>
    /// <item>BoxerVoxelModel.cs: <c>Fighter.Spawn</c> を呼んで見本の体を作る → 見本の体の生成は L3 側（呼ぶ側）へ移し、L2 は結果の表を受け取る。</item>
    /// <item>EyeLook.cs: <c>TargetOf(Fighter, Fighter)</c> → 目と相手の位置の値を受け取る。</item>
    /// <item>BodyGraph.cs: <c>From(Fighter)</c> → 体の記述（<c>BodyPlan</c>）と剛体の表から作る。</item>
    /// </list>
    /// </summary>
    private static readonly HashSet<string> KnownVoxelsReachUp =
    [
        "games/MiniRing/Voxels/BoxerBody.cs", "games/MiniRing/Voxels/BoxerVoxelModel.cs", "games/MiniRing/Voxels/EyeLook.cs", "games/MiniRing/Body/BodyGraph.cs",
    ];

    [TestMethod]
    public void TheBodyDescription_DoesNotKnowTheFighter_ExceptTheKnownFiles()
    {
        var found = FilesMatching(["games/MiniRing/Voxels", "games/MiniRing/Body"], new Regex(@"\bFighter\b"));
        AssertKnown(found, KnownVoxelsReachUp, "L2（体の記述・剛体の表）が L3（Fighter）を参照した（逆向き。体の記述の値だけを受け取る）");
    }

    /// <summary>L2・L3 は L5（ボット）・L6（試合・団体・キャラクターのファイル）の型を読まない（Fighter.Crouch.cs の既知の 1 つは上の <see cref="KnownBodyReachesUp"/>）。</summary>
    [TestMethod]
    public void TheBodyAndItsDescription_DoNotKnowBotsMatchOrCharacters()
    {
        var above = new Regex(@"\b(BoxingGame|MatchRules|Organization|BoxerBot|BotStyle|CharacterFile)\b|MiniRing\.(Bots|Characters)");
        var found = FilesMatching(["games/MiniRing/Voxels", "games/MiniRing/Body"], above);
        AssertKnown(found, [], "L2（体の記述）が上の層（ボット・試合・団体・キャラ）を参照した");
    }

    /// <summary>L6（試合・団体）が体の状態を直接書く所（V5 は 2026-12-08 に直した: 休みの再生は体の側（<c>Fighter.Regrow</c>）が行い、試合は環境の値を渡すだけ。今は無い）。</summary>
    private static readonly HashSet<string> KnownMatchWritesBody = [];

        [TestMethod]
    public void TheMatch_DoesNotHealTheBodyDirectly_ExceptTheKnownFiles()
    {
        var heal = new Regex(@"Voxels[!?]?\.Regrow\s*\(");
        var found = FilesMatching(["games/MiniRing"], heal).Where(f => !f.StartsWith("games/MiniRing/Voxels/", StringComparison.Ordinal) && !f.StartsWith("games/MiniRing/Fighter.", StringComparison.Ordinal)).ToHashSet(); // 体の側（Fighter の partial）が治すのは正しい持ち主
        AssertKnown(found, KnownMatchWritesBody, "L6 が体（ボクセル）を直接治した（物理の憲法 §2.2: L6 → 下は環境の値と時間だけ）");
    }

    /// <summary>
    /// 感覚の出口（L3c → L5）の欄の分類（V7）。<c>FighterSense</c> の欄が増えたら、どれに当たるかをここに書く（分類の無い欄が足されたら落ちる）。
    /// <list type="bullet">
    /// <item>Own: 自分の体の感覚（関節・疲れ・傷み・自分の位置）。</item>
    /// <item>Seen: 相手について目で見て知る値。今は真の値をそのまま渡す（V7）。感覚の段（ユーザーの決定 B）で、位置・手・刃の位置を目の残りに応じて遅らせ・ぶらす欄は SeenDelayed。</item>
    /// <item>Match: 試合・場の情報（決まり・リング・時刻）。</item>
    /// </list>
    /// </summary>
    private static readonly Dictionary<string, string> SenseFields = new()
    {
        ["Self"] = "Own", ["ArmReach"] = "Own", ["SelfHead"] = "Own", ["SelfFaintness"] = "Own", ["SelfArmed"] = "Own", ["SelfWeapon"] = "Own",
        ["SelfStamina"] = "Own", ["SelfVision"] = "Own", ["SelfBuild"] = "Own", ["SelfLegLeft"] = "Own", ["SelfLegRight"] = "Own", ["SelfInjury"] = "Own",
        ["SelfSupplies"] = "Own", ["Grapple"] = "SeenTrue", ["Prop"] = "SeenTrue", ["SelfDowned"] = "Own", ["SelfLegOxygenLeft"] = "Own", ["SelfLegOxygenRight"] = "Own",
        ["SelfBody"] = "Own", ["SelfChin"] = "Own", ["SelfBladeArmLeft"] = "Own", ["SelfBladeArmRight"] = "Own", ["SelfBladeGripLeft"] = "Own", ["SelfBladeGripRight"] = "Own", ["SelfFirearm"] = "Own",
        ["OpponentHead"] = "SeenDelayed", ["OpponentChest"] = "SeenDelayed", ["OpponentLeft"] = "SeenDelayed", ["OpponentRight"] = "SeenDelayed",
        ["OpponentVelocity"] = "SeenDelayed", ["OpponentBody"] = "SeenDelayed", ["OpponentBlade"] = "SeenDelayed",
        ["OpponentAlive"] = "Seen", ["OpponentTargets"] = "Seen", ["OpponentVision"] = "Seen", ["OpponentArmReach"] = "Seen", ["OpponentDowned"] = "Seen",
        ["OpponentBuild"] = "Seen", ["OpponentInjury"] = "Seen", ["OpponentWinded"] = "Seen",
        ["Ring"] = "Match", ["Terrain"] = "Match", // 会場の足の下の面（静的な形と材質。段 S1）
        ["SelfFloor"] = "Own", ["Hazards"] = "SeenTrue", // 振れている鉄球の通り道の先読み（球の真の位置・速さから。目を通らない: docs/DEBT.md「解体現場」(6)。段 S1c）
        ["MayStrikeDowned"] = "Match", ["Match"] = "Match",
        ["Bag"] = "Seen", // 練習の場面のサンドバッグ（真の値。試合では null）
    };

    [TestMethod]
    public void EverySenseField_IsClassified()
    {
        var fields = typeof(FighterSense).GetConstructors().OrderByDescending(c => c.GetParameters().Length).First().GetParameters().Select(p => p.Name!).ToList();
        var unclassified = fields.Where(f => !SenseFields.ContainsKey(f)).ToList();
        var gone = SenseFields.Keys.Except(fields).ToList();
        Assert.IsEmpty(unclassified, "FighterSense に分類の無い欄（ArchitectureRulesTests.SenseFields に Own / Seen / SeenDelayed / SeenTrue / Match を書く）: " + string.Join(", ", unclassified));
        Assert.IsEmpty(gone, "SenseFields に無くなった欄が残っている: " + string.Join(", ", gone));
    }

    /// <summary>
    /// 感覚の出口 <see cref="FighterSense"/> を組み立てるのは <c>BoxingGame.Sense</c> の 1 か所（と、VR の人形の動きの合成・Arena の棒人間の調べもの 2 つ・会場の NPC の頭が自分用に作る見え方。NPC は目の状態を持たない: docs/DEBT.md「会場の NPC と店の物」）だけ。
    /// 組み立ての所が増えると、目の状態を通らない道（V7）が増える。
    /// </summary>
    [TestMethod]
    public void FighterSense_IsBuiltInOnePlace()
    {
        var found = FilesMatching(["games"], new Regex(@"new FighterSense\("));
        AssertKnown(found, new HashSet<string> { "games/MiniRing/BoxingGame.cs", "games/MiniRing/Crowd/CrowdMind.cs", "games/MiniRing/Motion/VrMotionSynth.cs", "games/MiniRing.Arena/StickGround.cs", "games/MiniRing.Arena/StickKick.cs" }, "FighterSense の組み立て");
    }

    // ── 体の組織の状態（docs/plans/BODY_CONDITION_PLAN.md、2026-12-09）: 層は一方向 ──

    /// <summary>係数を材質へ入れる（<c>MaterialTable.Conditioned</c>・<c>MaterialFactors.Apply</c>）のは材料の表と <c>BoxerAnatomy.Conditioned</c> の 1 か所だけ。</summary>
    [TestMethod]
    public void TissueFactors_BecomeMaterials_InOnePlace()
    {
        var found = FilesMatching(["games", "src"], new Regex(@"\bConditioned\s*\(\s*(human|MaterialTable\.)|MaterialTable\.Conditioned\s*\(|\.Apply\s*\(\s*(human|MaterialTable\.Human)"));
        AssertKnown(found, ["games/MiniRing/Materials/MaterialTable.cs", "games/MiniRing/Voxels/BoxerAnatomy.cs"], "組織の係数から材質を作る所");
    }

    /// <summary>L1 の材料（games/MiniRing/Materials）に書き換えられる static の値を置かない（係数で材質を作り直しても、表の値は変わらない）。</summary>
    [TestMethod]
    public void TheMaterialLayer_HasNoMutableStaticValues()
    {
        var mutable = new Regex(@"^\s*(public|internal|private|protected)?\s*static\s+(?!readonly\b|class\b|partial\b)[\w<>\[\],.?\s]+\s+\w+\s*(=[^>]|;)");
        AssertKnown(FilesMatching(["games/MiniRing/Materials"], mutable), [], "L1 の材料に書き換えられる static の値");
    }

    /// <summary>L5（ボット）は自分・相手の組織の状態を読まない。自分の弱さは感覚の欄（息・疲れ・傷み）からだけ知る。</summary>
    [TestMethod]
    public void Bots_DoNotReadTheBodyCondition()
    {
        var condition = new Regex(@"\b(TissueCondition|MaterialFactors|BodyConditions|BodyConditionEntry|TissuePhysiology)\b|\.Condition\b");
        AssertKnown(FilesMatching(["games/MiniRing/Bots"], condition), [], "L5 が体の組織の状態を読んだ（感覚の欄を通す）");
    }

    /// <summary>感覚の出口へ渡す体格は、組織の状態を消した見える体（<c>Fighter.SeenBuild</c>）。</summary>
    [TestMethod]
    public void TheSense_CarriesOnlyTheSeenBuild()
    {
        var root = RepoRoot();
        var game = File.ReadAllText(Path.Combine(root, "games/MiniRing/BoxingGame.cs"));
        Assert.IsTrue(Regex.IsMatch(game, @"SelfBuild:\s*self\.SeenBuild,\s*OpponentBuild:\s*opponent\.SeenBuild"), "BoxingGame.Sense は SelfBuild・OpponentBuild に SeenBuild（組織の状態を消した体格）を渡す");
    }

    /// <summary>
    /// 組織の状態を体に書くのは、試合の前の入口（キャラクターファイルの読み込み・質量の表の鍵・見える体を作る所・調べものの道具）だけ。
    /// L6（試合・団体）は試合の中で状態を変えない（§1.6: 状態は試合の中で固定）。
    /// </summary>
    private static readonly HashSet<string> KnownConditionWriters =
    [
        "games/MiniRing/Characters/CharacterRoster.cs", // 読み込みの入口
        "games/MiniRing/Fighter.cs", // SeenBuild: 感覚へ渡す体格から状態を消す
        "games/MiniRing/Voxels/BodyMassTable.cs", // 質量の表の鍵の体（状態の密度を数える）
        "games/MiniRing.Arena/BoutStat.cs", // 調べもの（--redconditions: 試合の前に赤の体を作る）
        "games/MiniRing.Studio/StudioGame.cs", // プレビューの世界を作る前に体質を重ねる。既存の試合中の体は変更しない
    ];

    [TestMethod]
    public void TheBodyCondition_IsSetOnlyBeforeTheMatch()
    {
        var found = FilesMatching(["games"], new Regex(@"(?<![(\w.])Condition\s*=(?![=>])")); // 属性の名前付き引数（JsonIgnore(Condition = ...)）は除く
        AssertKnown(found, KnownConditionWriters, "体の組織の状態を書いた所（試合の前の入口だけ。試合の中では変えない）");
    }

    private static HashSet<string> FilesMatching(string[] dirs, Regex pattern, Func<string, bool>? include = null)
    {
        var root = RepoRoot();
        var found = new HashSet<string>();
        foreach (var dir in dirs)
        {
            var full = Path.Combine(root, dir);
            if (!Directory.Exists(full))
            {
                continue;
            }

            foreach (var (path, lines) in Sources(full))
            {
                var relative = Path.GetRelativePath(root, path).Replace('\\', '/');
                if ((include is null || include(relative)) && lines.Any(l => pattern.IsMatch(StripComment(l))))
                {
                    found.Add(relative);
                }
            }
        }

        return found;
    }

    private static void AssertKnown(HashSet<string> found, HashSet<string> known, string what)
    {
        var added = found.Except(known).Order().ToList();
        var fixedOnes = known.Except(found).Order().ToList();
        Assert.IsEmpty(added, what + "（新しく破った所）:\n" + string.Join("\n", added));
        Assert.IsEmpty(fixedOnes, "直った所が既知の一覧に残っている（一覧から消す）:\n" + string.Join("\n", fixedOnes));
    }

    private static string StripComment(string line)
    {
        var trimmed = line.TrimStart();
        if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith('*'))
        {
            return string.Empty;
        }

        var at = line.IndexOf("//", StringComparison.Ordinal);
        return at >= 0 ? line[..at] : line;
    }

    private static IEnumerable<(string Path, string[] Lines)> Sources(string dir)
    {
        foreach (var path in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
        {
            var sep = Path.DirectorySeparatorChar;
            if (path.Contains($"{sep}bin{sep}", StringComparison.Ordinal) || path.Contains($"{sep}obj{sep}", StringComparison.Ordinal))
            {
                continue;
            }

            yield return (path, File.ReadAllLines(path));
        }
    }

    private static string RepoRoot() => TestPaths.RepoRoot;
}
