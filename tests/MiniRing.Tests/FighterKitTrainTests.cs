using System.Globalization;
using System.Text.Json.Nodes;
using MiniRing.Bots;
using MiniRing.FighterKit;
using MiniRing.Training;

namespace MiniRing.Tests;

/// <summary>
/// ファイターキットの <c>train</c>（docs/FIGHTER_KIT.md §5.5）: 練習の結果は目録の <c>education.style</c> と <c>record</c> だけを変え、値は練習の範囲に収まり、
/// 読み直したスタイルが練習の後と同じで、同じ引数なら同じファイルになる。練習を回さない書き込みの往復と断る場合（速い）。
/// 実際に練習を回す往復は <see cref="FighterKitTrainRunTests"/>（slow）。
/// </summary>
[TestClass]
public sealed class FighterKitTrainTests
{
    private readonly List<string> _roots = [];

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var root in _roots.Where(Directory.Exists))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    internal static string NewRoot(List<string> roots)
    {
        var root = Path.Combine(Path.GetTempPath(), "vgv_train_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        roots.Add(root);
        return root;
    }

    /// <summary>目録から教育と記録を除いた物（練習が触ってはいけない所）。</summary>
    internal static JsonObject WithoutEducation(string manifestPath)
    {
        var manifest = JsonNode.Parse(File.ReadAllText(manifestPath))!.AsObject();
        manifest.Remove("education");
        manifest.Remove("record");
        return manifest;
    }

    private static string Manifest(string root, string id) => Path.Combine(root, id, "fighter.json");

    /// <summary>範囲の外を頼んだ 3 つの値（拳の技の値・守りの値・技ごとでない値）を、練習と同じ関数で重ねて書く。</summary>
    private static (TrainingOutcome Outcome, byte[] Before) SaveSynthetic(string root, string id)
    {
        Assert.AreEqual(ExitCodes.Ok, FighterKitTests.Kit(root, "new", id, "--from", "akira").Code);
        var style = MiniRing.FighterKit.Kit.Find(root, id).Character.Style;
        TrainingChange[] held =
        [
            new(TrainingChange.Punch, nameof(Technique.Cross), nameof(PunchMove.StepIn), 0f, 99f),
            new(TrainingChange.Defense, nameof(Defense.Slip), nameof(DefenseMove.Duration), 0f, -5f),
            new(TrainingChange.Punch, null, nameof(BotStyle.AttackRange), 0f, 0.9f),
        ];
        var (kept, changes) = TrainingOutcome.Compose(style, held);
        var outcome = new TrainingOutcome(style, kept, changes, [], 3, 3, 3, [501, 502]);
        var before = File.ReadAllBytes(Manifest(root, id));
        TrainCommand.Save(root, id, outcome, TrainCommand.RecordEntry("bag", 1, 3, 2, 2, 4f, outcome));
        return (outcome, before);
    }

    [TestMethod]
    public void Save_ChangesOnlyEducationAndRecord_WithinBounds_AndReloadsAsTrained()
    {
        var root = NewRoot(_roots);
        var beforeEducation = WithoutEducationOf(root, "kit-tr", out var outcome, out var beforeBytes);
        Assert.IsTrue(JsonNode.DeepEquals(beforeEducation, WithoutEducation(Manifest(root, "kit-tr"))), "教育と記録の外は変わらない（体・名前・顔…）");

        Assert.AreEqual(3, outcome.Changes.Count(c => c.Value != nameof(BotStyle.NeutralRange)), "頼んだ 3 つの値が変わる");
        foreach (var c in outcome.Changes.Where(c => c.Value != nameof(BotStyle.NeutralRange)))
        {
            var range = c.Part is null ? StyleTraining.Range(c.Value) : c.Side == TrainingChange.Defense ? DefenseTraining.Range(c.Value) : PunchMoveValues.Range(c.Value);
            Assert.IsTrue(c.After >= range.Min && c.After <= range.Max, $"{TrainCommand.Key(c)} = {c.After} は範囲 {range.Min}〜{range.Max} の中");
        }

        var reloaded = MiniRing.FighterKit.Kit.Find(root, "kit-tr").Character;
        Assert.AreEqual(outcome.Kept.ToJson(), reloaded.Style.ToJson(), "読み直したスタイル = 練習の後");
        var manifest = JsonNode.Parse(File.ReadAllText(Manifest(root, "kit-tr")))!.AsObject();
        var last = manifest["record"]!.AsArray()[^1]!.AsObject();
        Assert.AreEqual("train", (string?)last["kind"]);
        Assert.AreEqual(outcome.Changes.Count, last["changes"]!.AsArray().Count);
        CollectionAssert.AreEqual(beforeBytes, File.ReadAllBytes(Path.Combine(root, "kit-tr", "card", "train-backup.json")), "元の目録を写す");
        Assert.IsNotNull(reloaded.PackageHash);
    }

    [TestMethod]
    public void Compose_AddsOnlyTheHeldStepsWidth_NotTheDroppedStepBeforeIt()
    {
        var style = BotCatalog.Style("swarmer");
        var start = PunchTrainer.ValueOf(style, Technique.Cross, nameof(PunchMove.StepIn));
        // 一歩目（start → start+0.1）は持ちこたえず捨てた。二歩目（start+0.1 → start+0.2）だけ持ちこたえた: 書くのは二歩目の幅 +0.1 だけ。
        TrainingChange second = new(TrainingChange.Punch, nameof(Technique.Cross), nameof(PunchMove.StepIn), start + 0.1f, start + 0.2f);
        var (kept, changes) = TrainingOutcome.Compose(style, [second]);
        var after = PunchTrainer.ValueOf(kept, Technique.Cross, nameof(PunchMove.StepIn));
        Assert.AreEqual(start + 0.1f, after, 1e-5f, "捨てた一歩の分を持ち込まない");
        Assert.AreEqual(1, changes.Count);
    }

    [TestMethod]
    public void AttackRange_UpThenDown_ReloadsTheSameStyle()
    {
        // 構えて待つ間合いの低い教科書で、打つ間合いを上げてから下げる: 確かめが押し上げた NeutralRange も差分に入り、読み直しで同じスタイルになる。
        var root = NewRoot(_roots);
        Assert.AreEqual(ExitCodes.Ok, FighterKitTests.Kit(root, "new", "kit-ar", "--from", "akira", "--textbook", "swarmer").Code);
        var style = MiniRing.FighterKit.Kit.Find(root, Path.Combine(root, "kit-ar")).Character.Style;
        var a0 = style.AttackRange;
        TrainingChange[] held =
        [
            new(TrainingChange.Punch, null, nameof(BotStyle.AttackRange), a0, 1.24f),
            new(TrainingChange.Punch, null, nameof(BotStyle.AttackRange), 1.24f, 1.0f),
        ];
        var (kept, changes) = TrainingOutcome.Compose(style, held);
        Assert.IsTrue(kept.NeutralRange > style.NeutralRange, "前提: 押し上げられた構えの間合いが残る");
        Assert.IsTrue(changes.Any(c => c.Value == nameof(BotStyle.NeutralRange)));
        var outcome = new TrainingOutcome(style, kept, changes, [], 2, 2, 2, [501, 502]);
        TrainCommand.Save(root, "kit-ar", outcome, TrainCommand.RecordEntry("bag", 1, 2, 2, 2, 4f, outcome));
        Assert.AreEqual(kept.ToJson(), MiniRing.FighterKit.Kit.Find(root, Path.Combine(root, "kit-ar")).Character.Style.ToJson());
    }

    [TestMethod]
    public void Save_IsDeterministic()
    {
        var a = NewRoot(_roots);
        var b = NewRoot(_roots);
        _ = SaveSynthetic(a, "kit-td");
        _ = SaveSynthetic(b, "kit-td");
        CollectionAssert.AreEqual(File.ReadAllBytes(Manifest(a, "kit-td")), File.ReadAllBytes(Manifest(b, "kit-td")), "同じ結果なら同じファイル（日時を書かない）");
    }

    [TestMethod]
    public void Train_RefusesBuiltIns_Weapons_AndBadArguments()
    {
        var root = NewRoot(_roots);
        Assert.AreEqual(ExitCodes.Usage, FighterKitTests.Kit(root, "train", "akira", "--drill", "bag").Code, "組み込みは読むだけ");
        Assert.AreEqual(ExitCodes.Ok, FighterKitTests.Kit(root, "new", "kit-tw", "--from", "jin").Code);
        Assert.AreEqual(ExitCodes.Usage, FighterKitTests.Kit(root, "train", "kit-tw", "--drill", "bag").Code, "武器のファイターは袋・ミットで練習しない");
        Assert.AreEqual(ExitCodes.Ok, FighterKitTests.Kit(root, "new", "kit-tb", "--from", "akira").Code);
        Assert.AreEqual(ExitCodes.Usage, FighterKitTests.Kit(root, "train", "kit-tb").Code, "--drill が要る");
        Assert.AreEqual(ExitCodes.Usage, FighterKitTests.Kit(root, "train", "kit-tb", "--drill", "rope").Code);
        Assert.AreEqual(ExitCodes.Usage, FighterKitTests.Kit(root, "train", "kit-tb", "--drill", "bag", "--steps", "0").Code);
        Assert.AreEqual(ExitCodes.Usage, FighterKitTests.Kit(root, "train", "nobody", "--drill", "bag").Code);
    }

    private static JsonObject WithoutEducationOf(string root, string id, out TrainingOutcome outcome, out byte[] beforeBytes)
    {
        Assert.AreEqual(ExitCodes.Ok, FighterKitTests.Kit(root, "new", id + "-x", "--from", "akira").Code); // 別の id のパッケージがあっても良い
        (outcome, beforeBytes) = SaveSynthetic(root, id);
        var before = JsonNode.Parse(System.Text.Encoding.UTF8.GetString(beforeBytes))!.AsObject();
        before.Remove("education");
        before.Remove("record");
        return before;
    }
}

/// <summary>実際に練習を回す <c>train</c>（短い袋の練習、教科書 swarmer）: 持ちこたえた一歩が書かれ、同じ引数なら同じファイル・教育と記録の外は変わらない・練習の後も check を通る。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class FighterKitTrainRunTests
{
    private readonly List<string> _roots = [];

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var root in _roots.Where(Directory.Exists))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public void TrainBag_Short_IsDeterministic_TouchesOnlyEducation_AndStillPassesCheck()
    {
        // 6 歩・8 試合の短い練習で一歩が持ちこたえるのは、種の 3 つに 1 つほど（体の版 168 の種 1〜10 で 3 つ。比べる試合を 16・24 に増やしても 4 つ）で、どの種かは体の版で変わる。
        // 前は版のたびに種と教科書を手で選び直していた。持ちこたえる種まで順に練習し、その種でもう一度回して同じ結果になることを見る。
        var kept = Enumerable.Range(1, 12).Select(seed => (Seed: seed, Result: TrainBag(seed))).FirstOrDefault(r => r.Result.Changes > 0);
        Assert.IsNotNull(kept.Result.File, "種 1〜12 のどれかで、持ちこたえた一歩が教育に入る");
        byte[][] files = [kept.Result.File, TrainBag(kept.Seed).File];

        CollectionAssert.AreEqual(files[0], files[1], "同じ引数なら同じ fighter.json");
        var (checkCode, checkJson) = FighterKitTests.Kit(_roots[^1], "check", "kit-run", "--quick");
        Assert.AreEqual(ExitCodes.Ok, checkCode, checkJson.ToJsonString());
    }

    /// <summary>新しい置き場でキャラを作り、種 <paramref name="seed"/> で短く袋を打たせる。教育と記録の外が変わらないことを確かめ、目録の中身と、教育に入った一歩の数を返す。</summary>
    private (byte[] File, int Changes) TrainBag(int seed)
    {
        var root = FighterKitTrainTests.NewRoot(_roots);
        Assert.AreEqual(ExitCodes.Ok, FighterKitTests.Kit(root, "new", "kit-run", "--from", "akira", "--textbook", "swarmer").Code);
        var manifest = Path.Combine(root, "kit-run", "fighter.json");
        var before = FighterKitTrainTests.WithoutEducation(manifest);
        var (code, json) = FighterKitTests.Kit(root, "train", "kit-run", "--drill", "bag", "--steps", "6", "--evals", "4", "--heldout", "8", "--seconds", "6",
            "--seed", seed.ToString(CultureInfo.InvariantCulture));
        Assert.AreEqual(ExitCodes.Ok, code, json.ToJsonString());
        Assert.AreEqual("train", (string?)json["result"]!["record"]!["kind"]);
        Assert.IsTrue(JsonNode.DeepEquals(before, FighterKitTrainTests.WithoutEducation(manifest)), "教育と記録の外は変わらない");
        return (File.ReadAllBytes(manifest), json["result"]!["record"]!["changes"]!.AsArray().Count);
    }
}
