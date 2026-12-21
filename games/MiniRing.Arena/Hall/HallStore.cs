using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using MiniRing.Characters;

namespace MiniRing.Arena.Hall;

/// <summary>
/// 殿堂のディスクの形（docs/plans/LADDER_PLAN.md）。1 つの殿堂 = 1 つのフォルダ:
/// <code>
/// &lt;dir&gt;/hall.json             目録（名前・試合の秒数・入った人の id・世代・親・メモ）
/// &lt;dir&gt;/members/&lt;id&gt;/fighter.json  入った時のまま凍結したキャラ（以後は書き換えない。育ちの記録に入った時の関門の結果を足してある）
/// &lt;dir&gt;/bouts.jsonl           試合の記録（1 行 1 試合。体・判断の版つき: 版が変わった試合はレーティングに使わない）
/// </code>
/// 凍結したキャラは教育だけが違う同じ体（刀の段: jin の体）。試合の計算は読まず、読み書きだけ。
/// </summary>
internal sealed class HallStore
{
    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };
    private static readonly JsonSerializerOptions Line = new() { WriteIndented = false };

    /// <summary>目録の 1 人。</summary>
    public sealed record Member(string Id, int Generation, string? Parent, string Date, string Note);

    /// <summary>目録。</summary>
    /// <param name="Name">殿堂の名前。</param>
    /// <param name="Seconds">試合の秒数。</param>
    /// <param name="Members">入った人（入った順）。</param>
    /// <param name="Gates">今までに始めた関門の数（通った・落ちたを問わない）。関門の種はこの通し番号から決め、2 度の関門に同じ種を使わない。</param>
    /// <param name="FirstPoints">0 でなければ、殿堂の全部の試合（総当たり・関門・練習）を最初の決定的な一撃で終える（<see cref="RosterLeague.FirstBlow"/>）。
    /// 間合い・拍子・立ち回りを測る殿堂（2026-12-17、ユーザーの判断）。</param>
    /// <param name="FirstGrace">最初の一撃の後に続ける秒。</param>
    /// <param name="Ippon">0 でなければ、殿堂の全部の試合を一本勝負（<see cref="MatchRules.Ippon"/>、有効打の得点の線 = これ）で行う。
    /// 点は一本を取った側が 1、取られた側・相打ち・一本なしは 0（2026-12-19、ユーザーの指定「避けながら華麗に勝つ」剣の練習）。</param>
    public sealed record Manifest(string Name, float Seconds, IReadOnlyList<Member> Members, int Gates = 0, float FirstPoints = 0f, float FirstGrace = 0f, float Ippon = 0f)
    {
        /// <summary>試合を終える決まり（無ければ全長）。</summary>
        public RosterLeague.FirstBlow? FirstBlow => Ippon > 0f ? new RosterLeague.FirstBlow(0f, 0f, Ippon)
            : FirstPoints > 0f ? new RosterLeague.FirstBlow(FirstPoints, FirstGrace) : null;
    }

    /// <summary>次の関門の通し番号を取って目録に書く（試合を回す前に書く: 途中で止まっても同じ種を 2 度使わない）。</summary>
    public int TakeGate()
    {
        Hall = Hall with { Gates = Hall.Gates + 1 };
        Save();
        return Hall.Gates;
    }

    /// <summary>
    /// 新しく入る人の id を、試合を回す前に確かめる: 名簿の id・殿堂の人・一度でも試合の記録に出た id（落ちた挑戦者を含む）は断る
    /// （別人の試合が同じ id のレーティングに混ざらないように）。
    /// </summary>
    public void ValidateNewId(string id)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        if (CharacterRoster.Find(id) is not null)
        {
            throw new ArgumentException($"{id} は組み込みの名簿の id です。殿堂の人には別の id を（例: jin-k1）。");
        }

        if (Hall.Members.Any(m => m.Id == id))
        {
            throw new InvalidOperationException($"殿堂にはすでに {id} がいます。");
        }

        if (AllBouts().Any(b => b.Red == id || b.Blue == id))
        {
            throw new InvalidOperationException($"{id} は前の試合の記録に出ています（落ちた挑戦者の id は使い回さない。新しい id を）。");
        }
    }

    /// <summary>1 試合の記録。<see cref="Kind"/> は fill（総当たりの埋め）か gate（関門）。<see cref="Winner"/> は赤から見て 1・0・−1。</summary>
    public sealed record Bout(string Kind, string Red, string Blue, int Seed, float Seconds, int Winner, double RedScore, double BlueScore, int Body, int Material, int Logic);

    public string Directory { get; }

    public Manifest Hall { get; private set; }

    private HallStore(string directory, Manifest hall)
    {
        Directory = directory;
        Hall = hall;
    }

    private string ManifestPath => Path.Combine(Directory, "hall.json");

    private string BoutsPath => Path.Combine(Directory, "bouts.jsonl");

    public string MemberPath(string id) => Path.Combine(Directory, "members", id, "fighter.json");

    /// <summary>新しい殿堂を作る。すでにあれば断る（黙って上書きしない）。</summary>
    public static HallStore Create(string directory, string name, float seconds, float firstPoints = 0f, float firstGrace = 0f, float ippon = 0f)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        if (File.Exists(Path.Combine(directory, "hall.json")))
        {
            throw new InvalidOperationException($"{directory} にはすでに殿堂があります。");
        }

        System.IO.Directory.CreateDirectory(directory);
        var store = new HallStore(directory, new Manifest(name, seconds, [], 0, firstPoints, firstPoints > 0f ? firstGrace : 0f, ippon));
        store.Save();
        return store;
    }

    public static HallStore Open(string directory)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        var path = Path.Combine(directory, "hall.json");
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"{directory} に殿堂（hall.json）がありません。先に hall init を。", path);
        }

        var hall = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(path)) ?? throw new InvalidDataException($"{path} が読めません。");
        return new HallStore(directory, hall);
    }

    /// <summary>入った人を全員読む（凍結したファイルから。名簿の検証を通る）。</summary>
    public IReadOnlyList<FighterCharacter> LoadMembers() => [.. Hall.Members.Select(m => CharacterRoster.LoadFile(MemberPath(m.Id)))];

    /// <summary>
    /// キャラを凍結して殿堂に入れる: 元のファイルの id を <paramref name="id"/> に替え、育ちの記録に <paramref name="record"/> を足して書く。
    /// 書いた後に名簿の検証で読み直し、読めなければ消して断る（壊れた人を殿堂に残さない）。
    /// </summary>
    public FighterCharacter Admit(string sourcePath, string id, int generation, string? parent, string note, JsonObject record)
    {
        ArgumentException.ThrowIfNullOrEmpty(sourcePath);
        ArgumentException.ThrowIfNullOrEmpty(id);
        ArgumentNullException.ThrowIfNull(record);
        if (Hall.Members.Any(m => m.Id == id))
        {
            throw new InvalidOperationException($"殿堂にはすでに {id} がいます。");
        }

        if (CharacterRoster.Find(id) is not null)
        {
            throw new ArgumentException($"{id} は組み込みの名簿の id です。殿堂の人には別の id を（例: jin-k1）。");
        }

        var source = File.Exists(sourcePath) ? sourcePath : Path.Combine(sourcePath, "fighter.json");
        var root = JsonNode.Parse(File.ReadAllText(source))?.AsObject() ?? throw new InvalidDataException($"{source} が JSON のオブジェクトではありません。");
        root["id"] = id;
        var records = root["record"] as JsonArray ?? [];
        root["record"] = records;
        records.Add(record);
        var path = MemberPath(id);
        var folder = Path.GetDirectoryName(path)!;
        if (System.IO.Directory.Exists(folder))
        {
            // 目録に無いのにフォルダがある = 前の実行の残り。黙って上書きも削除もしない
            throw new InvalidOperationException($"{folder} がすでにあります（目録にはいない前の残り）。中を見てから消してください。");
        }

        System.IO.Directory.CreateDirectory(folder);
        File.WriteAllText(path, root.ToJsonString(Pretty));
        // 脳のスクリプト（パッケージの mind/*.luau）も一緒に凍結する（docs/plans/LUAU_BRAIN_PLAN.md）
        var mind = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(source))!, "mind");
        if (System.IO.Directory.Exists(mind))
        {
            System.IO.Directory.CreateDirectory(Path.Combine(folder, "mind"));
            foreach (var script in System.IO.Directory.GetFiles(mind, "*.luau"))
            {
                File.Copy(script, Path.Combine(folder, "mind", Path.GetFileName(script)));
            }
        }

        FighterCharacter loaded;
        try
        {
            loaded = CharacterRoster.LoadFile(path);
        }
        catch
        {
            System.IO.Directory.Delete(folder, recursive: true); // 今作ったフォルダだけ
            throw;
        }

        Hall = Hall with { Members = [.. Hall.Members, new Member(id, generation, parent, Today(), note)] };
        Save();
        return loaded;
    }

    /// <summary>試合の記録を足す（並列で回した試合は、呼び出し側が決まった順に並べてから渡す）。</summary>
    public void Append(IEnumerable<Bout> bouts)
    {
        ArgumentNullException.ThrowIfNull(bouts);
        File.AppendAllLines(BoutsPath, bouts.Select(b => JsonSerializer.Serialize(b, Line)));
    }

    /// <summary>今の体・材料・判断の版で回した試合だけ（版が変われば同じ教育でも別の試合: 古い試合はレーティングに混ぜない）。</summary>
    public IReadOnlyList<Bout> CurrentBouts()
        => [.. AllBouts().Where(b => b.Body == Fighter.BodyVersion && b.Material == Materials.MaterialTable.Version && b.Logic == Bots.BoxerBot.LogicVersion)];

    /// <summary>版を問わない全部の試合の記録。</summary>
    public IReadOnlyList<Bout> AllBouts()
    {
        if (!File.Exists(BoutsPath))
        {
            return [];
        }

        return [.. File.ReadLines(BoutsPath)
            .Where(l => l.Length > 0)
            .Select(l => JsonSerializer.Deserialize<Bout>(l) ?? throw new InvalidDataException($"{BoutsPath} に読めない行があります: {l}"))];
    }

    private void Save() => File.WriteAllText(ManifestPath, JsonSerializer.Serialize(Hall, Pretty));

    private static string Today() => DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
