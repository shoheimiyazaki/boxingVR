using System.Security.Cryptography;
using System.Text;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Characters;

/// <summary>
/// 判断の入力元（ボット）の種類。ファイルの <c>mind.controller</c> の名前（小文字）で選ぶ。書かれていなければ体と教科書から今までどおり決める
/// （<see cref="FighterPackage.AutomaticController"/>）。入力元の違いであって体の強さではない（CLAUDE.md §1.7・§1.8）。
/// </summary>
public enum FighterController
{
    /// <summary>拳と蹴りの教科書のボット（<see cref="BoxerBot"/>）。</summary>
    Boxer,

    /// <summary>武器の型で動くボット（刀・ロングソード・棒・杖・バット・片手剣。<see cref="FormSwordsman"/>）。</summary>
    Swordsman,

    /// <summary>こんぼうのボット（<see cref="ClubBot"/>）。</summary>
    Club,

    /// <summary>四足の爪のボット（<see cref="BoxerBot"/> が四足の体で <see cref="ClawBot"/> を使う）。</summary>
    Claw,

    /// <summary>組み技の教科書を持つボット（<see cref="JujutsuBot"/> が <see cref="BoxerBot"/> を包む）。</summary>
    Jujutsu,
}

/// <summary>
/// 記録（リプレイ）に残す、席ごとのファイターのパッケージの印: 席（0 = 赤・1 = 青・2 から追加の席）・id・中身のハッシュ（<see cref="FighterPackage.Hash"/>）。
/// 記録は解決済みの値を持つので、パッケージが後で変わっても再生できる。これはどの版のパッケージで撮ったかを後から見分けるための印。
/// </summary>
public sealed record FighterPackageRef(int Seat, string Id, string Hash)
{
    /// <summary>記録できる席の上限（赤・青 ＋ バトルロイヤルの追加の席）。</summary>
    public const int MaxSeats = 16;

    /// <summary>記録の値を確かめる（壊れた記録を画面・報告に出さない）。</summary>
    public FighterPackageRef Validated()
    {
        if (Seat is < 0 or >= MaxSeats)
        {
            throw new InvalidDataException($"パッケージの席 {Seat} は 0〜{MaxSeats - 1} にしてください。");
        }

        if (!FighterPackage.IsValidId(Id))
        {
            throw new InvalidDataException($"パッケージの id '{Id}' は 1〜64 文字の小文字・数字・-・_ にしてください。");
        }

        if (!FighterPackage.IsValidHash(Hash))
        {
            throw new InvalidDataException($"パッケージ '{Id}' のハッシュ '{Hash}' は sha256:<16 進 64 桁> にしてください。");
        }

        return this;
    }

    /// <summary>キャラクターの並び（赤・青・追加の席の順。null の席は飛ばす）から、パッケージを持つ人の印。誰も持たなければ null。</summary>
    public static IReadOnlyList<FighterPackageRef>? Seats(params FighterCharacter?[] seats)
    {
        ArgumentNullException.ThrowIfNull(seats);
        var list = seats.Select((c, i) => c?.PackageHash is { } hash ? new FighterPackageRef(i, c.Id, hash) : null).OfType<FighterPackageRef>().ToList();
        return list.Count > 0 ? list : null;
    }

    /// <summary>今の名簿のパッケージと比べた 1 行（同じ・変わった・名簿にいない）。</summary>
    public string Compare(IReadOnlyList<FighterCharacter> roster)
    {
        ArgumentNullException.ThrowIfNull(roster);
        var now = roster.FirstOrDefault(c => c.Id == Id);
        return now is null ? $"席 {Seat} {Id}: 今の名簿にいません（記録 {Short(Hash)}）"
            : now.PackageHash == Hash ? $"席 {Seat} {Id}: 同じパッケージ（{Short(Hash)}）"
            : $"席 {Seat} {Id}: パッケージが変わっています（記録 {Short(Hash)} → 今 {Short(now.PackageHash)}）。再生は記録の解決済みの値で回る";
    }

    private static string Short(string? hash) => hash is null ? "なし" : hash.Length > 19 ? hash[..19] : hash;
}

/// <summary>パッケージの中身: 目録の文字・ハッシュ・技・脳のスクリプト・武器（無ければ null）。</summary>
public sealed record FighterPackageContent(string Manifest, string Hash, FighterMoves Moves, IReadOnlyDictionary<string, string> Scripts, WeaponSource? Weapon);

/// <summary>
/// パッケージの技（moves/*.move.json）: 組み込みの拳の差し替え・新しい拳・新しい連打・武器の型（差し替えと新しい型。どちらかは握る武器で決まる）・新しい拳と連打を選ぶ重み。
/// </summary>
public sealed record FighterMoves(IReadOnlyDictionary<Technique, PunchMove> Punches, IReadOnlyDictionary<string, PunchMove> NewPunches,
    IReadOnlyDictionary<string, CustomCombo> Combos, IReadOnlyDictionary<string, MoveFile> Flows, IReadOnlyDictionary<string, float> Weights)
{
    public static FighterMoves None { get; } = new(new Dictionary<Technique, PunchMove>(), new Dictionary<string, PunchMove>(), new Dictionary<string, CustomCombo>(),
        new Dictionary<string, MoveFile>(), new Dictionary<string, float>());

    /// <summary>技が 1 つも無いか。</summary>
    public bool IsEmpty => Punches.Count + NewPunches.Count + Combos.Count + Flows.Count == 0;

    /// <summary>
    /// 教科書に新しい拳・連打と、その重みを足す（教育を重ねる前。教育は新しい名前にも重みを書ける）。足す物が無ければ <paramref name="textbook"/> そのもの。
    /// 組み込みの拳の差し替えは入れない（教育の後に重ねる: <see cref="FighterCharacter.Resolve(string)"/>）。
    /// </summary>
    public BotStyle AddTo(BotStyle textbook)
    {
        ArgumentNullException.ThrowIfNull(textbook);
        if (NewPunches.Count == 0 && Combos.Count == 0)
        {
            return textbook;
        }

        var weights = new Dictionary<string, float>(textbook.ComboWeights);
        foreach (var (name, weight) in Weights)
        {
            weights[name] = weight;
        }

        return textbook with { Punches = textbook.Punches with { Custom = NewPunches }, CustomCombos = Combos.Count > 0 ? Combos : null, ComboWeights = weights };
    }
}

/// <summary>
/// ファイターのパッケージ（1 フォルダ = 1 ファイター、docs/plans/FIGHTER_PACKAGE_DESIGN.md の段 P0）。
/// <code>
/// roster/&lt;id&gt;/
///   fighter.json   目録（manifest）: format・id・名前・顔・体・教科書・教育・育ちの記録・mind（今の roster/&lt;id&gt;.json の後継。欄は同じ）
///   body/          （予約: 段 P3 体のボクセルと部位の表）
///   moves/         技のファイル *.move.json（組み込みの名前なら差し替え、違う名前なら新しい技）
///   weapon/        オリジナルの武器: weapon.json と、形を .vox で書いたときの *.vox（目録の body.weapon を "custom" に）
///   mind/          （予約: 段 P2 判断の表 mind.json、段 P4 Luau のスクリプト *.luau）
///   card/          （自動で作る絵。読み込みもハッシュも見ない）
/// </code>
/// 読み込みは厳しく: 予約のフォルダに物があれば、どの段で使えるようになるかを書いた例外で止める（黙って無視しない）。
/// 中身のハッシュ（<see cref="Hash"/>）は card/ を除く全部のファイルから作り、リプレイの見出しに残す（<see cref="FighterPackageRef"/>）。
/// </summary>
public static class FighterPackage
{
    /// <summary>
    /// このビルドが読むパッケージの形式の版の新しい方（目録の <c>format</c>）。2（2026-12-13）で体に <c>body.oneHanded</c>（刀・ロングソードを片手で持つ）が、3（2026-12-29）で <c>body.offWeapon</c>（左手の 2 本目）が加わった。
    /// 1 の目録もそのまま読める（<see cref="OldestFormat"/> 以上 <see cref="Format"/> 以下）。書くときは足りる版のうち古い方（<see cref="FormatFor"/>）。
    /// </summary>
    public const int Format = 3;

    /// <summary>このビルドが読める古い方の版。</summary>
    public const int OldestFormat = 1;

    /// <summary>目録に書く版: 版 3 の欄（<c>body.offWeapon</c>）を使うなら 3、版 2 の欄（<c>body.oneHanded</c>）を使うなら 2、使わなければ 1（古いビルドでも読める）。</summary>
    public static int FormatFor(bool oneHanded, bool offWeapon = false) => offWeapon ? 3 : oneHanded ? 2 : OldestFormat;

    /// <summary>オリジナルの武器のフォルダと、そのファイル（docs/FIGHTER_KIT.md「オリジナルの武器」）。</summary>
    public const string WeaponFolder = "weapon";

    public const string WeaponPath = "weapon/weapon.json";

    /// <summary>目録の <c>body.weapon</c> で、パッケージの weapon/ の武器を握ると書く名前。</summary>
    public const string CustomWeaponName = "custom";

    /// <summary>目録のファイル名。</summary>
    public const string ManifestName = "fighter.json";

    /// <summary>自動で作る絵のフォルダ（読み込みとハッシュの外）。</summary>
    public const string CardFolder = "card";

    /// <summary>ハッシュの頭（<c>sha256:</c> + 16 進 64 桁）。</summary>
    public const string HashPrefix = "sha256:";

    /// <summary>予約のフォルダと、使えるようになる段。</summary>
    public static IReadOnlyDictionary<string, string> ReservedFolders { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["body"] = "段 P3（体のボクセルと部位の表）",
        ["mind"] = "段 P2（判断の表 mind.json。脳のスクリプト *.luau は置けます）",
    };

    /// <summary>Luau のスクリプトの拡張子（段 P4 の予定。今は読まない）。</summary>
    public const string ScriptExtension = ".luau";


    /// <summary>id の形（小文字・数字・-・_、1〜64 文字）。</summary>
    public static bool IsValidId(string? id)
        => id is { Length: > 0 and <= 64 } && id.All(ch => ch is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '_');

    /// <summary>ハッシュの形（<c>sha256:</c> + 小文字の 16 進 64 桁）。</summary>
    public static bool IsValidHash(string? hash)
        => hash is { Length: 71 } && hash.StartsWith(HashPrefix, StringComparison.Ordinal) && hash[HashPrefix.Length..].All(ch => ch is (>= '0' and <= '9') or (>= 'a' and <= 'f'));

    /// <summary>名簿のディレクトリの中の、id のパッケージのフォルダ。</summary>
    public static string DirectoryOf(string rosterDirectory, string id) => Path.Combine(rosterDirectory, id);

    /// <summary>名簿のディレクトリの中の、id の目録のパス（<c>&lt;id&gt;/fighter.json</c>）。</summary>
    public static string ManifestPath(string rosterDirectory, string id) => Path.Combine(rosterDirectory, id, ManifestName);

    /// <summary>名簿のディレクトリにあるパッケージの id（目録を持つフォルダ。名前の順）。</summary>
    public static IReadOnlyList<string> Ids(string rosterDirectory)
    {
        ArgumentException.ThrowIfNullOrEmpty(rosterDirectory);
        return [.. Directory.GetDirectories(rosterDirectory)
            .Where(d => File.Exists(Path.Combine(d, ManifestName)))
            .Select(Path.GetFileName).OfType<string>()
            .Order(StringComparer.Ordinal)];
    }

    /// <summary>
    /// パッケージの中のファイルの並び（フォルダからの相対パス、区切りは /）を確かめる: 目録が 1 つあり、予約のフォルダ・知らないファイルが無いこと。
    /// card/ の中は見ない。壊れていれば、どのファイルが何の段の予約かを書いた <see cref="InvalidDataException"/>。
    /// </summary>
    public static void CheckFiles(string id, IEnumerable<string> relativePaths)
    {
        ArgumentNullException.ThrowIfNull(relativePaths);
        var paths = relativePaths.Select(Normalize).ToList();
        if (!paths.Contains(ManifestName))
        {
            throw new InvalidDataException($"パッケージ '{id}' に目録 {ManifestName} がありません。");
        }

        foreach (var path in paths.Where(p => p != ManifestName && !InCard(p)).Order(StringComparer.Ordinal))
        {
            var top = path.Split('/')[0];
            if (top == "moves" && path.Count(c => c == '/') == 1 && path.EndsWith(".move.json", StringComparison.Ordinal))
            {
                continue;
            }
            if (top == "mind" && path.Count(c => c == '/') == 1 && path.EndsWith(ScriptExtension, StringComparison.Ordinal))
            {
                continue; // 脳のスクリプト（docs/plans/LUAU_BRAIN_PLAN.md）。目録の mind.scripts が指す
            }

            if (path == WeaponPath || (top == WeaponFolder && path.Count(c => c == '/') == 1 && path.EndsWith(".vox", StringComparison.Ordinal)))
            {
                continue; // オリジナルの武器（目録の body.weapon: "custom"）
            }

            throw new InvalidDataException(path.Contains('/') && ReservedFolders.TryGetValue(top, out var stage)
                ? $"パッケージ '{id}' の {path}: {top}/ は {stage} のための予約で、このビルドではまだ読めません。"
                : $"パッケージ '{id}' の {path} は知らないファイルです（目録 {ManifestName} と、自動の絵の {CardFolder}/ だけを置けます）。");
        }
    }

    /// <summary>
    /// パッケージの中身のハッシュ（<c>sha256:</c> + 16 進 64 桁）。card/ を除く全部のファイルを、相対パスの順に「パス・長さ・中身」で並べたものの SHA-256。
    /// 文字のファイル（.json・.luau・.md・.txt）は UTF-8 の BOM を外し、改行を LF にそろえてから数える（チェックアウトの改行の違いでハッシュが変わらない）。
    /// </summary>
    public static string Hash(IEnumerable<(string RelativePath, byte[] Bytes)> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> length = stackalloc byte[8];
        foreach (var (path, bytes) in files.Select(f => (Path: Normalize(f.RelativePath), f.Bytes)).Where(f => !InCard(f.Path)).OrderBy(f => f.Path, StringComparer.Ordinal))
        {
            var content = IsText(path) ? NormalizeText(bytes) : bytes;
            hash.AppendData(Encoding.UTF8.GetBytes(path));
            hash.AppendData([0]);
            System.Buffers.Binary.BinaryPrimitives.WriteInt64LittleEndian(length, content.Length);
            hash.AppendData(length);
            hash.AppendData(content);
        }

        return HashPrefix + Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    /// <summary>Validate every move from the same bytes used to compute the package hash.</summary>
    public static void ValidateMoves(IEnumerable<(string RelativePath, byte[] Bytes)> files) => _ = ReadMoveSet(files);

    /// <summary>組み込みの拳の差し替え（<see cref="ReadMoveSet"/> の <see cref="FighterMoves.Punches"/>）。</summary>
    public static IReadOnlyDictionary<Technique, PunchMove> ReadMoves(IEnumerable<(string RelativePath, byte[] Bytes)> files) => ReadMoveSet(files).Punches;

    /// <summary>組み込みの武器の型の名前（どの武器のものでも）。</summary>
    private static readonly Lazy<HashSet<string>> BuiltInFlows = new(() =>
        [.. WeaponDesign.Handlings.Values.Append(WeaponKind.Lightsaber).SelectMany(k => FormSwordsman.Forms(k)).Select(f => f.Name)]);

    /// <summary>目録の <c>moves</c> に書かれた技（中身は moves/*.move.json と同じ。ファイル名は id から）。</summary>
    public static FighterMoves ReadInlineMoves(IReadOnlyList<System.Text.Json.Nodes.JsonObject> inline)
    {
        ArgumentNullException.ThrowIfNull(inline);
        return ReadMoveSet(inline.Select((m, i) => ($"moves/{(m["id"] is System.Text.Json.Nodes.JsonValue v && v.TryGetValue<string>(out var id) ? id : $"[{i}]")}.move.json", Encoding.UTF8.GetBytes(m.ToJsonString()))));
    }

    /// <summary>
    /// 技のファイル（moves/*.move.json）を全部読む。id が組み込みの技なら差し替え、違う名前なら新しい技（<see cref="FighterMoves"/>）。
    /// 連打の手順がどれも引けることまで確かめる（同じパッケージの新しい拳も使える）。
    /// </summary>
    public static FighterMoves ReadMoveSet(IEnumerable<(string RelativePath, byte[] Bytes)> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var punches = new Dictionary<Technique, PunchMove>();
        var newPunches = new Dictionary<string, PunchMove>(StringComparer.Ordinal);
        var combos = new Dictionary<string, CustomCombo>(StringComparer.Ordinal);
        var flows = new Dictionary<string, MoveFile>(StringComparer.Ordinal);
        var weights = new Dictionary<string, float>(StringComparer.Ordinal);
        foreach (var (path, bytes) in files.Where(f => Normalize(f.RelativePath).StartsWith("moves/", StringComparison.Ordinal)).OrderBy(f => f.RelativePath, StringComparer.Ordinal))
        {
            var move = MoveFile.Parse(DecodeText(bytes), path);
            if (!ids.Add(move.Id))
            {
                throw new InvalidDataException($"{path}: duplicate move id {move.Id}");
            }

            if (move.Kind == "punch" && PunchBook.Names.TryGetValue(move.Id, out var technique))
            {
                punches[technique] = move.Punch!;
                continue;
            }

            if (PunchBook.Names.ContainsKey(move.Id))
            {
                throw new InvalidDataException($"{path}: kind: expected punch for '{move.Id}'");
            }

            // 新しい名前の技は、ファイル名と id が同じ物だけ: 雛形を写して片方だけ直した・綴りを間違えた物が、黙って新しい技にならないように。
            var isNew = move.Kind != "flow" || !BuiltInFlows.Value.Contains(move.Id);
            if (isNew && Path.GetFileName(Normalize(path)) != move.Id + ".move.json")
            {
                throw new InvalidDataException($"{path}: 新しい技 '{move.Id}' のファイル名は {move.Id}.move.json にしてください（id とファイル名を同じに）。");
            }

            if (move.Kind == "flow")
            {
                flows[move.Id] = move;
                continue;
            }

            if (move.Kind == "punch")
            {
                newPunches[move.Id] = move.Punch!;
            }
            else
            {
                combos[move.Id] = move.Gap is { } gap ? new CustomCombo(move.Steps!, gap) : new CustomCombo(move.Steps!);
            }

            weights[move.Id] = move.Weight ?? 1f;
        }

        var set = new FighterMoves(punches, newPunches, combos, flows, weights);
        try
        {
            _ = set.AddTo(BotCatalog.Boxer).Validated(); // 名前のぶつかり・連打の手順をここで確かめる
        }
        catch (ArgumentException e)
        {
            throw new InvalidDataException($"moves: {e.Message}", e);
        }

        return set;
    }

    /// <summary>パッケージの武器（weapon/weapon.json と、形を .vox で書いたときのその中身）。無ければ null。形はまだ作らない（<see cref="WeaponDesign.Load"/>）。</summary>
    public static WeaponSource? ReadWeapon(IEnumerable<(string RelativePath, byte[] Bytes)> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var mine = files.Select(f => (Path: Normalize(f.RelativePath), f.Bytes)).Where(f => f.Path.StartsWith(WeaponFolder + "/", StringComparison.Ordinal)).ToList();
        if (mine.Count == 0)
        {
            return null;
        }

        if (mine.FirstOrDefault(f => f.Path == WeaponPath).Bytes is not { } manifest)
        {
            throw new InvalidDataException($"{WeaponFolder}/ に {WeaponPath} がありません。");
        }

        var json = DecodeText(manifest);
        var wanted = WeaponFile.Parse(json).Vox;
        var voxes = mine.Where(f => f.Path != WeaponPath).ToList();
        if (voxes.FirstOrDefault(f => f.Path != $"{WeaponFolder}/{wanted}") is { Path: { } unused })
        {
            throw new InvalidDataException($"{unused} は使われていません（{WeaponPath} の vox に名前を書いてください）。");
        }

        return new WeaponSource(json, voxes.Count == 0 ? null : Convert.ToBase64String(voxes[0].Bytes));
    }

    /// <summary>オリジナルの武器の中身を、パッケージのフォルダの <c>weapon/</c> へ書く（形が .vox なら、weapon.json に書いた名前で隣に）。</summary>
    public static void WriteWeapon(string directory, WeaponSource weapon)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        ArgumentNullException.ThrowIfNull(weapon);
        var name = WeaponFile.Parse(weapon.Json).Vox;
        if (name is not null && name.AsSpan().IndexOfAny("/\\:") >= 0)
        {
            throw new InvalidDataException($"{WeaponPath} の vox '{name}' はファイルの名前だけを書いてください（フォルダの外へは書けません）。");
        }

        Directory.CreateDirectory(Path.Combine(directory, WeaponFolder));
        File.WriteAllText(Path.Combine(directory, WeaponPath), weapon.Json, new UTF8Encoding(false));
        if (weapon.VoxBase64 is { } vox && name is not null)
        {
            File.WriteAllBytes(Path.Combine(directory, WeaponFolder, name), Convert.FromBase64String(vox));
        }
    }

    /// <summary>
    /// 専用の武器を握らないキャラを、専用の武器が残るフォルダへ上書きしようとしたら断る（書いた後では、目録と武器が食い違って読めなくなる。人の作った武器なので黙って消さない）。
    /// 何かを書く前に呼ぶ。
    /// </summary>
    public static void RefuseLeftoverWeapon(string directory, FighterCharacter character)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        var left = Path.Combine(directory, WeaponPath);
        if (CharacterFile.CustomWeapon(character) is null && File.Exists(left))
        {
            throw new InvalidDataException($"このフォルダには専用の武器が残っています（{left}）。ほかの武器で上書きするなら {WeaponFolder}/ を先にどけるか、別の id で保存してください。");
        }
    }

    /// <summary>目録だけのパッケージ（1 つのファイルのキャラ: 新人・キャラメイクの保存）のハッシュ。</summary>
    public static string HashOfManifest(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return Hash([(ManifestName, Encoding.UTF8.GetBytes(json))]);
    }

    /// <summary>フォルダのパッケージを読む: ファイルの並びを確かめ、目録の中身とハッシュを返す。</summary>
    public static (string Json, string Hash) ReadDirectory(string directory)
    {
        var result = ReadContent(directory);
        return (result.Manifest, result.Hash);
    }

    /// <summary>パッケージの脳のスクリプト（mind/*.luau、相対パス → 中身。改行は LF・BOM なし）。</summary>
    public static IReadOnlyDictionary<string, string> ReadScripts(IEnumerable<(string RelativePath, byte[] Bytes)> files)
        => files.Select(f => (Path: Normalize(f.RelativePath), f.Bytes))
            .Where(f => f.Path.StartsWith("mind/", StringComparison.Ordinal) && f.Path.EndsWith(ScriptExtension, StringComparison.Ordinal))
            .ToDictionary(f => f.Path, f => DecodeText(NormalizeText(f.Bytes)), StringComparer.Ordinal);

    /// <summary>フォルダのパッケージの中身を全部読む（目録・技・脳のスクリプト・武器）。</summary>
    public static FighterPackageContent ReadContent(string directory)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"パッケージのフォルダ {directory} がありません。");
        }

        var id = Path.GetFileName(Path.TrimEndingDirectorySeparator(directory));
        var files = Directory.GetFiles(directory, "*", SearchOption.AllDirectories)
            .Select(p => (Path: Path.GetRelativePath(directory, p), Full: p))
            .ToList();
        CheckFiles(id, files.Select(f => f.Path));
        var content = files.Where(f => !InCard(Normalize(f.Path))).Select(f => (f.Path, File.ReadAllBytes(f.Full))).ToList();
        return ReadContent(content);
    }

    /// <summary>並びを確かめたファイルの中身から（組み込みの名簿とフォルダで共通）。</summary>
    public static FighterPackageContent ReadContent(IReadOnlyList<(string RelativePath, byte[] Bytes)> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var manifest = files.Single(f => Normalize(f.RelativePath) == ManifestName).Bytes;
        return new FighterPackageContent(DecodeText(manifest), Hash(files), ReadMoveSet(files), ReadScripts(files), ReadWeapon(files));
    }

    /// <summary>
    /// 体と教科書から決まる、今までの入力元（目録に <c>mind.controller</c> が無いときの既定）: 武器を握るならその武器のボット（型で動く武器は
    /// <see cref="FighterController.Swordsman"/>、こんぼうは <see cref="FighterController.Club"/>）、四足なら <see cref="FighterController.Claw"/>、
    /// 解決したスタイル（教科書 ＋ 教育）に組み技の教科書（<paramref name="grapple"/> = <see cref="BotStyle.Grapple"/>）があれば <see cref="FighterController.Jujutsu"/>、
    /// ほかは <see cref="FighterController.Boxer"/>。試合の組み立て（<c>BoxingGame</c> の武器のボット、解決したスタイルを見る <see cref="BotCatalog.Bot"/>、
    /// <see cref="BoxerBot"/> の四足）と同じ順。
    /// </summary>
    public static FighterController AutomaticController(WeaponKind? weapon, BodyBuild build, string? grapple)
    {
        ArgumentNullException.ThrowIfNull(build);
        return Weapon.HandlingOf(weapon) switch
        {
            WeaponKind.WoodenClub => FighterController.Club,
            { } held when FormSwordsman.HasForms(held) => FighterController.Swordsman,
            { } held => throw new InvalidDataException($"武器 {held} を動かすボットがありません。"),
            null when build.Plan == Body.BodyPlan.Quadruped => FighterController.Claw,
            null when GrappleBook.Named(grapple) is not null => FighterController.Jujutsu,
            null => FighterController.Boxer,
        };
    }

    /// <summary>入力元の名前（目録の <c>mind.controller</c>。小文字）。</summary>
    public static string ControllerName(FighterController controller) => controller.ToString().ToLowerInvariant();

    /// <summary>目録の <c>mind.controller</c> の名前を読む。</summary>
    public static FighterController ParseController(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        foreach (var controller in Enum.GetValues<FighterController>())
        {
            if (ControllerName(controller) == name)
            {
                return controller;
            }
        }

        throw new InvalidDataException($"mind.controller '{name}' は知りません（{string.Join("|", Enum.GetValues<FighterController>().Select(ControllerName))}）。");
    }

    /// <summary>
    /// 目録で選んだ入力元が、この体と教科書で動かせるか。自動の選び方と同じか、組み技の教科書を持つ人が組み技を使わない拳のボット（<see cref="FighterController.Boxer"/>）を選ぶときだけ受け付ける。
    /// ほかの組み合わせ（武器を握ったまま拳のボット、人の体で爪のボット…）は、席ごとに入力元を差し替える口（段 P2）ができるまで断る。
    /// </summary>
    public static void CheckController(FighterController declared, FighterController automatic)
    {
        if (declared == automatic || (declared == FighterController.Boxer && automatic == FighterController.Jujutsu))
        {
            return;
        }

        throw new InvalidDataException(
            $"mind.controller '{ControllerName(declared)}' はこの体と教科書では選べません（自動の選び方は '{ControllerName(automatic)}'。違う入力元へ差し替える口は段 P2 の予定）。");
    }

    /// <summary>目録のバイト列を文字にする（UTF-8、BOM があれば外す）。</summary>
    public static string DecodeText(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        return new UTF8Encoding(false, true).GetString(StripBom(bytes));
    }

    private static string Normalize(string relativePath) => relativePath.Replace('\\', '/');

    private static bool InCard(string normalizedPath) => normalizedPath.StartsWith(CardFolder + "/", StringComparison.Ordinal);

    private static bool IsText(string path)
        => path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || path.EndsWith(ScriptExtension, StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".md", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase);

    private static byte[] StripBom(byte[] bytes) => bytes is [0xEF, 0xBB, 0xBF, ..] ? bytes[3..] : bytes;

    private static byte[] NormalizeText(byte[] bytes)
    {
        var body = StripBom(bytes);
        var result = new List<byte>(body.Length);
        for (var i = 0; i < body.Length; i++)
        {
            if (body[i] == (byte)'\r' && i + 1 < body.Length && body[i + 1] == (byte)'\n')
            {
                continue;
            }

            result.Add(body[i]);
        }

        return [.. result];
    }
}

