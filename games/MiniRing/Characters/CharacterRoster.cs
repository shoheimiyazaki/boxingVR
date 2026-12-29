using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using MiniRing.Bots;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Characters;

/// <summary>
/// キャラクターの名簿。1 人 1 パッケージ（組み込みは <c>Characters/roster/&lt;id&gt;/fighter.json</c>、<see cref="FighterPackage"/>。国の旗の表は <c>countries.json</c>）。
/// 目録は体（<c>look</c>・<c>body</c>）＋ 教科書（<c>textbook</c>、スタイルの名前）＋ 教育（<c>education</c>、教科書からの差分）＋ 育ちの記録（<c>record</c>）＋ 入力元（<c>mind</c>）。
/// 1 つのファイルのキャラ（<c>&lt;id&gt;.json</c>: 新人・キャラメイクの保存）は、目録だけのパッケージとして同じ検証で読む。
/// ここは読み込みと検証だけ（解決は <see cref="FighterCharacter.Resolve(string)"/>）。
/// 値の範囲（体格・色・顔の部位）・教科書の名前・国・武器の名前・教育の鍵・<c>vs</c> の相手が壊れていれば、どの人のどの欄かを書いた例外で止める
/// （黙って既定に直さない: 見た目と強さが食い違う）。ファイルのパスから読む入口（<see cref="LoadFile(string)"/>・<see cref="LoadDirectory"/>）は、
/// プレイヤーが作ったキャラ・新人（アプリのデータの場所）を読むためのもの。
/// </summary>
public static class CharacterRoster
{
    private const string RosterPrefix = "MiniRing.Characters.roster.";
    private const string CountriesResource = "MiniRing.Characters.countries.json";

    /// <summary>旗の横：縦（3:2）。</summary>
    public const float FlagAspect = 1.5f;

    private static readonly Lazy<IReadOnlyDictionary<string, CountryInfo>> LoadedCountries = new(() =>
    {
        using var stream = typeof(CharacterRoster).Assembly.GetManifestResourceStream(CountriesResource)
            ?? throw new InvalidOperationException($"組み込みの国の表 {CountriesResource} が見つかりません（MiniRing.csproj の EmbeddedResource）。");
        using var reader = new StreamReader(stream);
        return CountriesFromJson(reader.ReadToEnd());
    });

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<IReadOnlyList<FighterCharacter>>> LoadedByLanguage = new();

    private static IReadOnlyList<FighterCharacter> LoadBuiltIn(string language)
    {
        var assembly = typeof(CharacterRoster).Assembly;
        var packages = new SortedDictionary<string, List<(string RelativePath, byte[] Bytes)>>(StringComparer.Ordinal);
        foreach (var resource in assembly.GetManifestResourceNames()
                     .Where(n => n.StartsWith(RosterPrefix, StringComparison.Ordinal))
                     .Order(StringComparer.Ordinal))
        {
            // 論理名は MiniRing.Characters.roster.<id>\<パッケージの中のパス>（MSBuild の RecursiveDir。区切りは \ か /）。
            var name = resource[RosterPrefix.Length..].Replace('\\', '/');
            var slash = name.IndexOf('/', StringComparison.Ordinal);
            if (slash <= 0)
            {
                throw new InvalidOperationException($"組み込みの名簿の {name} はパッケージの中にありません（roster/<id>/{FighterPackage.ManifestName} にしてください）。");
            }

            using var stream = assembly.GetManifestResourceStream(resource)!;
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            var id = name[..slash];
            if (!packages.TryGetValue(id, out var files))
            {
                packages[id] = files = [];
            }

            files.Add((name[(slash + 1)..], copy.ToArray()));
        }

        if (packages.Count == 0)
        {
            throw new InvalidOperationException($"組み込みの名簿 {RosterPrefix}<id>/{FighterPackage.ManifestName} が 1 つもありません（MiniRing.csproj の EmbeddedResource）。");
        }

        var sources = new List<FighterSource>();
        foreach (var (id, files) in packages)
        {
            try
            {
                FighterPackage.CheckFiles(id, files.Select(f => f.RelativePath));
                var content = FighterPackage.ReadContent(files);
                sources.Add(new FighterSource($"roster/{id}/{FighterPackage.ManifestName}", content.Manifest, content.Hash, id, content));
            }
            catch (InvalidDataException ex)
            {
                throw new InvalidOperationException($"組み込みの名簿: {ex.Message}", ex);
            }
        }

        return FromSources(sources, null, language);
    }

    /// <summary>
    /// 組み込みの名簿の id の目録（<c>fighter.json</c>）の文字そのまま（BOM を外す）。新しいパッケージの雛形にするため（ファイターキットの <c>new --from</c>）。
    /// 組み込みに無い id は <see cref="ArgumentException"/>。
    /// </summary>
    public static string BuiltInManifest(string id)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        var assembly = typeof(CharacterRoster).Assembly;
        var resource = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.StartsWith(RosterPrefix, StringComparison.Ordinal) && n[RosterPrefix.Length..].Replace('\\', '/') == $"{id}/{FighterPackage.ManifestName}")
            ?? throw new ArgumentException($"組み込みのキャラクター '{id}' はいません。", nameof(id));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return FighterPackage.DecodeText(copy.ToArray());
    }

    /// <summary>
    /// 読み込む 1 人ぶんの元: 表示のためのファイル名・目録の JSON・パッケージの中身のハッシュ・パッケージの id（フォルダの名前。1 つのファイルのキャラなら null）。
    /// </summary>
    private sealed record FighterSource(string FileName, string Json, string Hash, string? PackageId, FighterPackageContent? Content = null)
    {
        public FighterMoves Moves => Content?.Moves ?? FighterMoves.None;

        /// <summary>脳のスクリプト（1 つのファイルのキャラなら null）。</summary>
        public IReadOnlyDictionary<string, string>? Scripts => Content?.Scripts;
    }

    /// <summary>指定した言語の名簿（言語ごとに 1 回だけ読む。<c>locales.&lt;言語&gt;</c> が本体に重なる）。テストなど、全体の言語を触りたくないとき。</summary>
    public static IReadOnlyList<FighterCharacter> ForLanguage(string language)
        => LoadedByLanguage.GetOrAdd(DisplayLanguage.Validate(language), l => new Lazy<IReadOnlyList<FighterCharacter>>(() => LoadBuiltIn(l))).Value;

    /// <summary>国の表（組み込みの <c>countries.json</c>）。キャラクターの <c>country</c> はこの id。</summary>
    public static IReadOnlyDictionary<string, CountryInfo> Countries => LoadedCountries.Value;

    /// <summary>名簿の全員（表示の順: ファイルの <c>order</c>、同じなら id）。</summary>
    public static IReadOnlyList<FighterCharacter> All => ForLanguage(DisplayLanguage.Current);

    /// <summary>id から探す。</summary>
    public static FighterCharacter Get(string id) => All.FirstOrDefault(c => c.Id == id)
        ?? throw new ArgumentException($"キャラクター '{id}' はいません（{string.Join(", ", All.Select(c => c.Id))}）。", nameof(id));

    /// <summary>id から探す（いなければ null）。</summary>
    public static FighterCharacter? Find(string id) => All.FirstOrDefault(c => c.Id == id);

    /// <summary>id の名簿の中の位置。</summary>
    public static int IndexOf(string id)
    {
        for (var i = 0; i < All.Count; i++)
        {
            if (All[i].Id == id)
            {
                return i;
            }
        }

        throw new ArgumentException($"キャラクター '{id}' はいません。", nameof(id));
    }

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>国の表の JSON（<c>{ "countries": { id: { name, flag } } }</c>）を読んで検証する。</summary>
    public static IReadOnlyDictionary<string, CountryInfo> CountriesFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        CountriesDto root;
        try
        {
            root = JsonSerializer.Deserialize<CountriesDto>(json, Options) ?? throw new InvalidDataException("国の表が空です。");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"国の表の JSON が読めません: {ex.Message}", ex);
        }

        return (root.Countries ?? throw new InvalidDataException("国の表に countries がありません。"))
            .ToDictionary(p => p.Key, p => ToCountry(p.Key, p.Value));
    }

    /// <summary>
    /// キャラクターのファイル（ファイル名と JSON の組）から名簿を作って検証する。壊れていれば <see cref="InvalidDataException"/>。
    /// ファイル名（拡張子を除く）は id と同じ。<paramref name="knownIds"/> は、この中に無くても <c>education.vs</c> の相手として認める id
    /// （プレイヤーのファイルが組み込みのキャラを相手に挙げるとき）。
    /// </summary>
    public static IReadOnlyList<FighterCharacter> FromFiles(IEnumerable<(string FileName, string Json)> files, IReadOnlyCollection<string>? knownIds = null, string language = DisplayLanguage.Japanese)
    {
        ArgumentNullException.ThrowIfNull(files);
        return FromSources([.. files.Select(f => new FighterSource(f.FileName, f.Json ?? throw new ArgumentNullException(nameof(files)), FighterPackage.HashOfManifest(f.Json), null))],
            knownIds, language);
    }

    /// <summary>目録の文字列と、オリジナルの武器の中身（<c>body.weapon: "custom"</c> のとき。無ければ null）から 1 人を読む。</summary>
    public static FighterCharacter FromFile(string fileName, string json, WeaponSource? weapon, IReadOnlyCollection<string>? knownIds = null, string language = DisplayLanguage.Japanese)
    {
        ArgumentNullException.ThrowIfNull(json);
        var hash = FighterPackage.HashOfManifest(json);
        var content = weapon is null ? null : new FighterPackageContent(json, hash, FighterMoves.None, new Dictionary<string, string>(), weapon);
        return FromSources([new FighterSource(fileName, json, hash, null, content)], knownIds, language).Single();
    }

    private static IReadOnlyList<FighterCharacter> FromSources(IReadOnlyList<FighterSource> sources, IReadOnlyCollection<string>? knownIds, string language)
    {
        var parsed = new List<(string FileName, FileDto Dto, FighterSource Source)>();
        var ids = new HashSet<string>();
        foreach (var source in sources)
        {
            var (fileName, json) = (source.FileName, source.Json);
            FileDto dto;
            try
            {
                dto = JsonSerializer.Deserialize<FileDto>(LocaleOverlay.Apply(json, language), Options) ?? throw new InvalidDataException("ファイルが空です。");
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException($"キャラクターのファイル {fileName} の JSON が読めません: {ex.Message}", ex);
            }

            var id = dto.Id ?? throw new InvalidDataException($"キャラクターのファイル {fileName} に id がありません。");
            if (!FighterPackage.IsValidId(id))
            {
                throw new InvalidDataException($"id '{id}'（{fileName}）は 1〜64 文字の小文字・数字・-・_ だけにしてください（リプレイの見出しのパッケージの印と同じ決まり）。");
            }

            if (source.PackageId is { } packageId ? packageId != id : Path.GetFileNameWithoutExtension(fileName) != id)
            {
                throw new InvalidDataException(source.PackageId is not null
                    ? $"パッケージのフォルダ名 '{source.PackageId}' と id '{id}' が違います（<id>/{FighterPackage.ManifestName} にしてください）。"
                    : $"ファイル名 {fileName} と id '{id}' が違います（<id>.json にしてください）。");
            }

            // 形式の版: パッケージの目録には必須。1 つのファイルのキャラ（パッケージより前の形）は無くてもよい（書くなら同じ版）。
            if (dto.Format is { } format ? format is < FighterPackage.OldestFormat or > FighterPackage.Format : source.PackageId is not null)
            {
                throw new InvalidDataException(dto.Format is null
                    ? $"{fileName} に format（パッケージの形式の版）がありません（\"format\": {FighterPackage.OldestFormat}〜{FighterPackage.Format}）。"
                    : $"{fileName} の format {dto.Format} は読めません（このビルドが読むのは {FighterPackage.OldestFormat}〜{FighterPackage.Format}）。");
            }

            if (dto.Body?.OneHanded is not null && dto.Format is not (2 or 3))
            {
                throw new InvalidDataException($"{fileName} の body.oneHanded は format 2 の欄です（\"format\": 2 にしてください）。");
            }

            if (dto.Body?.OffWeapon is not null && dto.Format != 3)
            {
                throw new InvalidDataException($"{fileName} の body.offWeapon は format 3 の欄です（\"format\": 3 にしてください）。");
            }

            if (!ids.Add(id))
            {
                throw new InvalidDataException($"id '{id}' が重複しています。");
            }

            parsed.Add((fileName, dto, source));
        }

        if (parsed.Count == 0)
        {
            throw new InvalidDataException("名簿が空です。");
        }

        var known = new HashSet<string>(ids);
        known.UnionWith(knownIds ?? []);
        var list = new List<(int Order, FighterCharacter Character)>();
        foreach (var (fileName, dto, source) in parsed)
        {
            try
            {
                var order = dto.Order ?? throw new InvalidDataException("order（名簿の並び順）がありません。");
                var inline = ToInlineMoves(dto.Moves);
                var moves = inline.Count == 0 ? source.Moves
                    : source.Moves.IsEmpty ? FighterPackage.ReadInlineMoves(inline)
                    : throw new InvalidDataException("技は目録の moves か、フォルダの moves/ のどちらか一方に書いてください。");
                var character = ToCharacter(dto, Countries, source) with { PackageHash = source.Hash, Moves = moves, InlineMoves = inline, MindScript = MindScriptOf(dto.Mind, source), MindParams = MindParamsOf(dto.Mind) };
                if (moves.Flows.Count > 0 && !(character.Weapon is { } held && FormSwordsman.HasForms(held)))
                {
                    throw new InvalidDataException($"武器の型の技（kind: flow。{string.Join("・", moves.Flows.Keys)}）がありますが、型で動く武器を握っていません（body.weapon）。");
                }

                ValidateEducation(character, known);
                list.Add((order, character));
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidDataException)
            {
                throw new InvalidDataException($"キャラクター '{dto.Id}'（{fileName}）: {ex.Message}", ex);
            }
        }

        return [.. list.OrderBy(p => p.Order).ThenBy(p => p.Character.Id, StringComparer.Ordinal).Select(p => p.Character)];
    }

    /// <summary>
    /// パスから 1 人読む（プレイヤーが作ったキャラ・新人。<c>education.vs</c> の相手は組み込みの名簿の id を認める）。
    /// パスはパッケージのフォルダ・その目録（<c>&lt;id&gt;/fighter.json</c>）・1 つのファイルのキャラ（<c>&lt;id&gt;.json</c>）のどれでもよい。
    /// 組み込みの id と同じ id は断る。
    /// </summary>
    public static FighterCharacter LoadFile(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return LoadFiles([path]).Single();
    }

    /// <summary>
    /// <see cref="LoadFile(string)"/> と同じ検証で 1 人読む。<paramref name="otherIds"/> は、組み込みの名簿のほかに <c>education.vs</c> の相手として認める id
    /// （プレイヤーのフォルダにいる別のパッケージ。ファイターキットが使う）。
    /// </summary>
    public static FighterCharacter LoadFile(string path, IReadOnlyCollection<string> otherIds)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(otherIds);
        return LoadFiles([path], otherIds).Single();
    }

    /// <summary>
    /// ディレクトリの中を全部読む: 1 つのファイルのキャラ（<c>*.json</c>）と、目録を持つパッケージのフォルダ（<c>&lt;id&gt;/fighter.json</c>）。
    /// <see cref="LoadFile(string)"/> と同じ検証。名簿の並び順。
    /// </summary>
    public static IReadOnlyList<FighterCharacter> LoadDirectory(string directory)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"キャラクターのディレクトリ {directory} がありません。");
        }

        var packages = FighterPackage.Ids(directory).Select(id => FighterPackage.DirectoryOf(directory, id));
        return LoadFiles(Directory.GetFiles(directory, "*.json").Order(StringComparer.Ordinal).Concat(packages));
    }

    /// <summary>
    /// 確かめるために 1 人読む（<c>fighter check</c>）: <see cref="LoadFile(string)"/> と同じ検証だが、組み込みの名簿と同じ id でも断らない
    /// （ディスクの上の名簿のパッケージを、ビルドし直す前に確かめるため）。試合に出す名簿には入れない。
    /// </summary>
    public static FighterCharacter ReadForCheck(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return FromSources([SourceOf(path)], All.Select(c => c.Id).ToHashSet(), DisplayLanguage.Japanese).Single();
    }

    /// <summary>パス（パッケージのフォルダ・目録・1 つのファイル）から読む元。</summary>
    private static FighterSource SourceOf(string path)
    {
        var packageDirectory = Directory.Exists(path) ? path
            : Path.GetFileName(path) == FighterPackage.ManifestName ? Path.GetDirectoryName(Path.GetFullPath(path))
            : null;
        if (packageDirectory is null)
        {
            var json = File.ReadAllText(path);
            return new FighterSource(Path.GetFileName(path), json, FighterPackage.HashOfManifest(json), null);
        }

        var content = FighterPackage.ReadContent(packageDirectory);
        var id = Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(packageDirectory)));
        return new FighterSource($"{id}/{FighterPackage.ManifestName}", content.Manifest, content.Hash, id, content);
    }

    private static IReadOnlyList<FighterCharacter> LoadFiles(IEnumerable<string> paths, IReadOnlyCollection<string>? otherIds = null)
    {
        var builtIn = All.Select(c => c.Id).ToHashSet();
        var known = otherIds is null ? builtIn : builtIn.Union(otherIds).ToHashSet();
        var loaded = FromSources([.. paths.Select(SourceOf)], known, DisplayLanguage.Japanese);
        if (loaded.FirstOrDefault(c => builtIn.Contains(c.Id)) is { } clash)
        {
            throw new InvalidDataException($"id '{clash.Id}' は組み込みの名簿と重複しています。");
        }

        return loaded;
    }

    /// <summary>教育を、試しに全部解決して確かめる（鍵の綴り・値の範囲・<c>vs</c> の相手・予約の欄）。試合の途中で初めて壊れるのを避ける。</summary>
    private static void ValidateEducation(FighterCharacter character, HashSet<string> known)
    {
        var education = character.Education;
        _ = character.WeaponStyle; // 武器の教科書に重ねて検査（鍵の綴り・値の範囲・武器にボットがあるか）

        var textbook = character.Textbook;
        var resolved = EducationResolver.Resolve(textbook, education, null);
        if (character.DeclaredController is { } declared)
        {
            // 目録で選んだ入力元は、体と解決したスタイル（教育で組み技の教科書を足し引きした後）が今動かすボットと合うときだけ（段 P0）
            FighterPackage.CheckController(declared, FighterPackage.AutomaticController(character.Weapon, character.Build, resolved.Grapple));
        }

        foreach (var opponent in education.Vs.Keys)
        {
            if (!known.Contains(opponent))
            {
                throw new InvalidDataException($"education.vs の相手 '{opponent}' は名簿にいません（{string.Join(", ", known.Order(StringComparer.Ordinal))}）。");
            }

            _ = EducationResolver.Resolve(textbook, education, opponent);
        }
    }

    private static FighterCharacter ToCharacter(FileDto c, IReadOnlyDictionary<string, CountryInfo> countries, FighterSource source)
    {
        static string Need(string? value, string field) => string.IsNullOrWhiteSpace(value)
            ? throw new InvalidDataException($"{field} がありません。") : value;

        var name = Need(c.Name, "name");
        var country = countries.TryGetValue(Need(c.Country, "country"), out var info) ? info
            : throw new InvalidDataException($"国 '{c.Country}' は countries にありません。");
        var textbook = Need(c.Textbook, "textbook");
        if (!BotCatalog.Styles.Any(s => s.Name == textbook))
        {
            throw new InvalidDataException($"教科書（スタイル）'{textbook}' は BotCatalog にありません（{string.Join(", ", BotCatalog.Styles.Select(s => s.Name))}）。");
        }

        var body = c.Body ?? throw new InvalidDataException("body がありません。");
        var wear = HandWears.Parse(Need(body.Wear, "body.wear"));
        var weapon = WeaponOf(body.Weapon, source.Content?.Weapon);
        if (body.OneHanded == true && !FormSwordsman.CanOneHand(weapon))
        {
            throw new InvalidDataException($"body.oneHanded は刀かロングソード（か、その振り方の武器）だけです（武器は {body.Weapon ?? "なし"}）。");
        }

        var second = body.OffWeapon is { } secondName ? ParseWeaponName(secondName) : (WeaponKind?)null;
        if (second is { } left && (body.OneHanded != true || Weapon.HandlingOf(left) is not (WeaponKind.IronSword or WeaponKind.Katana)))
        {
            throw new InvalidDataException("body.offWeapon（左手の 2 本目）は、body.oneHanded の選手が片手で持てる刀剣だけです。");
        }

        var build = (body.Build ?? throw new InvalidDataException("body.build がありません。")).ToBuild();
        // 体の組織の状態（2026-12-09）: 状態の束（body.conditions）とキャラだけの係数（body.tissues）を掛け合わせて体に乗せる。範囲の外はここで落とす。
        var conditionIds = body.Conditions ?? [];
        var ownTissues = BodyConditions.ParseTissues(body.Tissues, "body.tissues");
        build = build with { Condition = BodyConditions.Combine(conditionIds, ownTissues) };
        var face = c.Look ?? throw new InvalidDataException("look がありません。");
        if (!Enum.IsDefined(face.Hairstyle))
        {
            throw new InvalidDataException($"髪型 {face.Hairstyle} は知りません。");
        }

        var look = new FaceLook(Color(face.Skin, "look.skin"), Color(face.Hair, "look.hair"), Color(face.Eyes, "look.eyes"),
            face.Hairstyle, face.Brows, face.Beard) { Parts = ValidParts(face.Parts) };
        if (c.Extends is not null)
        {
            throw new InvalidDataException($"extends（テンプレート '{c.Extends}' からの差分）はまだ使えません（段 P1 以降の予定）。");
        }

        var declared = ReadMind(c.Mind); // 体と解決したスタイルとの照合は ValidateEducation（教育を重ねた後）

        var org = c.Org ?? FighterCharacter.DefaultOrg;
        if (org.Length == 0 || !org.All(ch => ch is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '_'))
        {
            throw new InvalidDataException($"org '{org}' は小文字・数字・-・_ の団体の id にしてください（wvc・vfc）。");
        }

        return new FighterCharacter(c.Id!, name, Need(c.Reading, "reading"), Need(c.HudName, "hudName"),
            Need(c.Origin, "origin"), country, wear, weapon, textbook, build, look, Need(c.Tagline, "tagline"),
            ToEducation(c.Education), ToRecord(c.Record))
        {
            OneHanded = body.OneHanded == true,
            OffWeapon = second,
            Profile = c.Profile?.Validate(build),
            Face = ReadFace(c.Face, c.Id!, look),
            Org = org,
            Order = c.Order ?? 0,
            Conditions = conditionIds,
            Tissues = ownTissues,
            DeclaredController = declared,
        };
    }

    /// <summary>目録の <c>mind</c>: 入力元の名前（無ければ null = 体と教科書から自動）。スクリプトは <see cref="MindScriptOf"/>。</summary>
    private static FighterController? ReadMind(MindDto? mind)
    {
        if (mind is null)
        {
            return null;
        }

        return mind.Controller is { } name ? FighterPackage.ParseController(name) : null;
    }

    /// <summary>
    /// 目録の <c>mind.scripts</c>: 脳のスクリプト（docs/plans/LUAU_BRAIN_PLAN.md）。今は入口の 1 本だけ。パッケージ（フォルダ）の中の mind/*.luau を指す。
    /// 読み込みのときに一度組んで確かめる（試合の途中で初めて壊れるのを避ける）。
    /// </summary>
    private static SortedDictionary<string, double>? MindParamsOf(MindDto? mind)
    {
        if (mind?.Params is not { Count: > 0 } p)
        {
            return null;
        }

        if (mind.Scripts is not { Length: > 0 })
        {
            throw new InvalidDataException("mind.params は脳のスクリプト（mind.scripts）の数: スクリプトが無ければ使えない。");
        }

        foreach (var (k, v) in p)
        {
            if (!double.IsFinite(v) || k.Length == 0 || !k.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '_' or '.' or '-'))
            {
                throw new InvalidDataException($"mind.params の '{k}' = {v}: 名前は英数字・_・.・-、値は有限の数。");
            }
        }

        return new SortedDictionary<string, double>(p, StringComparer.Ordinal);
    }

    private static string? MindScriptOf(MindDto? mind, FighterSource source)
    {
        if (mind?.Scripts is not { Length: > 0 } scripts)
        {
            return null;
        }

        if (scripts.Length != 1)
        {
            throw new InvalidDataException($"mind.scripts は脳の入口の 1 本だけ（{string.Join(", ", scripts)}）。");
        }

        var path = scripts[0].Replace('\\', '/');
        if (source.Scripts is null)
        {
            throw new InvalidDataException($"mind.scripts（{path}）: スクリプトはパッケージ（フォルダ）の mind/ に置いてください（1 つの json のファイルでは読めません）。");
        }

        if (!source.Scripts.TryGetValue(path, out var text))
        {
            throw new InvalidDataException($"mind.scripts（{path}）: パッケージに無い（mind/ の .luau: {string.Join(", ", source.Scripts.Keys)}）。");
        }

        using var check = new Brains.LuauBrain(text, Brains.BrainControl.SenseFields, parameters: mind.Params);
        return text;
    }

    private static CharacterEducation ToEducation(EducationDto? e)
    {
        if (e is null)
        {
            return CharacterEducation.Empty;
        }

        var vs = new Dictionary<string, JsonObject>();
        foreach (var (opponent, layer) in e.Vs ?? [])
        {
            vs[opponent] = layer ?? throw new InvalidDataException($"education.vs.{opponent} が null です（上書きが無いなら {{}} にしてください）。");
        }

        return new CharacterEducation(e.Style ?? new JsonObject(), vs, e.WeaponBot);
    }

    private static IReadOnlyList<JsonObject> ToInlineMoves(List<JsonObject?>? moves)
        => [.. (moves ?? []).Select((m, i) => m ?? throw new InvalidDataException($"moves[{i}] が null です。"))];

    private static IReadOnlyList<JsonObject> ToRecord(List<JsonObject?>? record)
        => [.. (record ?? []).Select((r, i) => r ?? throw new InvalidDataException($"record[{i}] が null です。"))];

    private static FaceSpec ReadFace(JsonElement? face, string id, FaceLook look)
    {
        // "face" が無いキャラは、名前と look の髪型・眉・ひげから決める（新人・ボットと同じ決め方）。
        if (face is not { } element)
        {
            return FaceSpec.FromLook(look, id).Validate();
        }

        try
        {
            return FaceSpec.FromJson(element, id);
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidDataException($"face: {ex.Message}", ex);
        }
    }

    private static FaceParts ValidParts(FaceParts? parts)
    {
        try
        {
            return (parts ?? FaceParts.Default).Validate();
        }
        catch (ArgumentOutOfRangeException ex)
        {
            throw new InvalidDataException($"look.parts: {ex.Message}", ex);
        }
    }

    /// <summary>目録の <c>body.weapon</c>: 組み込みの名前か、パッケージの武器（<see cref="FighterPackage.CustomWeaponName"/>）。weapon/ があるのに握らない目録は断る（黙って無視しない）。</summary>
    private static WeaponKind? WeaponOf(string? name, WeaponSource? packed)
    {
        if (name is not null && WeaponLibrary.TryParse(name, out var listed) && (packed is null || WeaponDesign.Load(packed).Kind == listed.Kind))
        {
            return listed.Kind; // 武器カタログの武器（catalog:<id>）
        }

        if (name?.Trim().Equals(FighterPackage.CustomWeaponName, StringComparison.OrdinalIgnoreCase) != true)
        {
            return packed is null ? name is null ? null : ParseWeapon(name)
                : throw new InvalidDataException($"{FighterPackage.WeaponPath} がありますが、body.weapon が \"{FighterPackage.CustomWeaponName}\" ではありません（{name ?? "なし"}）。");
        }

        if (packed is null)
        {
            throw new InvalidDataException($"body.weapon \"{FighterPackage.CustomWeaponName}\" には、パッケージの {FighterPackage.WeaponPath} が要ります。");
        }

        try
        {
            return WeaponDesign.Load(packed).Kind;
        }
        catch (InvalidDataException e)
        {
            throw new InvalidDataException($"{FighterPackage.WeaponPath}: {e.Message}", e);
        }
    }

    /// <summary>ファイルの武器の名前（<c>katana</c>・<c>catalog:&lt;id&gt;</c>…）から武器の種類。知らない名前は <see cref="InvalidDataException"/>。</summary>
    public static WeaponKind ParseWeaponName(string name) => WeaponLibrary.TryParse(name, out var listed) ? listed.Kind : ParseWeapon(name);

    private static WeaponKind ParseWeapon(string name) => name.Trim().ToLowerInvariant() switch
    {
        "katana" => WeaponKind.Katana,
        "longsword" => WeaponKind.Longsword,
        "ironsword" => WeaponKind.IronSword,
        "club" or "woodenclub" => WeaponKind.WoodenClub,
        "staff" or "bo" => WeaponKind.Staff,
        "jo" => WeaponKind.Jo,
        "bat" => WeaponKind.Bat,
        "lightsaber" => WeaponKind.Lightsaber,
        { } id when FirearmCatalog.Find(id) is { } gun => gun.Kind,
        _ => throw new InvalidDataException($"武器 '{name}' は知りません（katana|longsword|ironSword|club|staff|jo|bat|lightsaber|{FirearmCatalog.Ids}、武器カタログは catalog:<id>、オリジナルの武器は custom）。"),
    };

    private static Vector3 Color(float[]? rgb, string field)
    {
        if (rgb is not { Length: 3 } || rgb.Any(v => !float.IsFinite(v) || v is < 0f or > 1f))
        {
            throw new InvalidDataException($"{field} は 0〜1 の有限値 3 つ（RGB）で指定してください。");
        }

        return new Vector3(rgb[0], rgb[1], rgb[2]);
    }

    private static CountryInfo ToCountry(string id, CountryDto c)
    {
        var name = string.IsNullOrWhiteSpace(c.Name) ? throw new InvalidDataException($"国 '{id}' に name がありません。") : c.Name;
        var flag = c.Flag ?? throw new InvalidDataException($"国 '{id}' に flag がありません。");
        if (flag.Stripes is not { Length: > 0 })
        {
            throw new InvalidDataException($"国 '{id}' の旗に色の帯がありません。");
        }

        var marks = new List<FlagMark>();
        foreach (var m in flag.Marks ?? [])
        {
            if (!float.IsFinite(m.X) || !float.IsFinite(m.Y) || m.X is < 0f or > 1f || m.Y is < 0f or > 1f)
            {
                throw new InvalidDataException($"国 '{id}' の旗の図形の位置は 0〜1 にしてください。");
            }

            // 円は旗の高さに対する直径 d（旗は 3:2 なので、幅に対しては d / 1.5）。四角は幅・高さの割合。
            var size = m.Shape == FlagShape.Disc ? new Vector2(m.D / FlagAspect, m.D) : new Vector2(m.W, m.H);
            if (!float.IsFinite(size.X) || !float.IsFinite(size.Y) || size.X <= 0f || size.Y <= 0f || size.X > 1.01f || size.Y > 1.01f)
            {
                throw new InvalidDataException($"国 '{id}' の旗の図形の大きさが不正です。");
            }

            marks.Add(new FlagMark(m.Shape, new Vector2(m.X, m.Y), size, Color(m.Color, $"国 '{id}' の旗の図形の色")));
        }

        return new CountryInfo(id, name, new FlagSpec(flag.Vertical, [.. flag.Stripes.Select(s => Color(s, $"国 '{id}' の帯の色"))], marks));
    }

    private sealed class CountriesDto
    {
        public Dictionary<string, CountryDto>? Countries { get; init; }
    }

    private sealed class CountryDto
    {
        public string? Name { get; init; }
        public FlagDto? Flag { get; init; }
    }

    private sealed class FlagDto
    {
        public bool Vertical { get; init; }
        public float[][]? Stripes { get; init; }
        public List<MarkDto>? Marks { get; init; }
    }

    private sealed class MarkDto
    {
        public FlagShape Shape { get; init; }
        public float X { get; init; }
        public float Y { get; init; }
        public float W { get; init; }
        public float H { get; init; }
        public float D { get; init; }
        public float[]? Color { get; init; }
    }

    private sealed class BuildDto
    {
        public float Height { get; init; } = 1f;
        public float Arms { get; init; } = 1f;
        public float Legs { get; init; } = 1f;
        public float Muscle { get; init; } = 1f;

        public bool FourLegged { get; init; }

        public int ExtraLegPairs { get; init; }

        public System.Text.Json.Nodes.JsonObject? Form { get; init; }

        public BodyBuild ToBuild()
        {
            try
            {
                return new BodyBuild(Height, Arms, Legs, Muscle, FourLegged, ExtraLegPairs) { Form = MiniRing.Body.Morphology.Read(Form) }.Validate();
            }
            catch (Exception ex) when (ex is ArgumentOutOfRangeException or JsonException)
            {
                throw new InvalidDataException(ex.Message, ex);
            }
        }
    }

    private sealed class FaceDto
    {
        public float[]? Skin { get; init; }
        public float[]? Hair { get; init; }
        public float[]? Eyes { get; init; }
        public Hairstyle Hairstyle { get; init; }
        public bool Brows { get; init; }
        public bool Beard { get; init; }
        public FaceParts? Parts { get; init; }
    }

    private sealed class BodyDto
    {
        public BuildDto? Build { get; init; }
        public System.Text.Json.Nodes.JsonObject? Tissues { get; init; }
        public string[]? Conditions { get; init; }
        public string? Wear { get; init; }
        public string? Weapon { get; init; }

        /// <summary>刀・ロングソードを片手で持つ（形式の版 2）。</summary>
        public bool? OneHanded { get; init; }

        /// <summary>左手に持つ 2 本目の武器（形式の版 3）。</summary>
        public string? OffWeapon { get; init; }
    }

    private sealed class EducationDto
    {
        public JsonObject? Style { get; init; }
        public Dictionary<string, JsonObject?>? Vs { get; init; }
        public JsonObject? WeaponBot { get; init; }
    }

    private sealed class MindDto
    {
        /// <summary>入力元の名前（<see cref="FighterController"/> の小文字）。</summary>
        public string? Controller { get; init; }

        /// <summary>脳のスクリプト（mind/*.luau の入口の 1 本、docs/plans/LUAU_BRAIN_PLAN.md）。</summary>
        public string[]? Scripts { get; init; }

        /// <summary>脳の数（スクリプトの全局 <c>params</c>）: 教育として鍛える係数。有限の数だけ。</summary>
        public Dictionary<string, double>? Params { get; init; }
    }

    private sealed class FileDto
    {
        /// <summary>パッケージの形式の版（<see cref="FighterPackage.Format"/>）。</summary>
        public int? Format { get; init; }

        /// <summary>予約: 基にするテンプレートのパッケージ（段 P1 以降）。書かれていれば断る。</summary>
        public string? Extends { get; init; }

        /// <summary>入力元の選び方（と予約のスクリプト）。</summary>
        public MindDto? Mind { get; init; }

        public string? Id { get; init; }
        public int? Order { get; init; }
        public string? Name { get; init; }
        public string? Reading { get; init; }
        public string? HudName { get; init; }
        public string? Origin { get; init; }
        public string? Country { get; init; }
        public string? Tagline { get; init; }
        public string? Org { get; init; }
        public FaceDto? Look { get; init; }
        public JsonElement? Face { get; init; }
        public BodyDto? Body { get; init; }
        public string? Textbook { get; init; }
        public EducationDto? Education { get; init; }

        /// <summary>技のファイルの中身の並び（moves/*.move.json と同じ形。1 つのファイルのキャラが技を持つ口）。</summary>
        public List<JsonObject?>? Moves { get; init; }
        public List<JsonObject?>? Record { get; init; }
        public CharacterProfile? Profile { get; init; }
    }
}

