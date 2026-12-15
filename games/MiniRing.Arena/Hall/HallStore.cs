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
    public sealed record Manifest(string Name, float Seconds, IReadOnlyList<Member> Members);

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
    public static HallStore Create(string directory, string name, float seconds)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        if (File.Exists(Path.Combine(directory, "hall.json")))
        {
            throw new InvalidOperationException($"{directory} にはすでに殿堂があります。");
        }

        System.IO.Directory.CreateDirectory(directory);
        var store = new HallStore(directory, new Manifest(name, seconds, []));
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
        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, root.ToJsonString(Pretty));
        FighterCharacter loaded;
        try
        {
            loaded = CharacterRoster.LoadFile(path);
        }
        catch
        {
            System.IO.Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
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
    {
        if (!File.Exists(BoutsPath))
        {
            return [];
        }

        return [.. File.ReadLines(BoutsPath)
            .Where(l => l.Length > 0)
            .Select(l => JsonSerializer.Deserialize<Bout>(l) ?? throw new InvalidDataException($"{BoutsPath} に読めない行があります: {l}"))
            .Where(b => b.Body == Fighter.BodyVersion && b.Material == Materials.MaterialTable.Version && b.Logic == Bots.BoxerBot.LogicVersion)];
    }

    private void Save() => File.WriteAllText(ManifestPath, JsonSerializer.Serialize(Hall, Pretty));

    private static string Today() => DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
