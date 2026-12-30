using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MiniRing.Characters;

namespace MiniRing.Arena;

/// <summary>1 つの階級の王座とランキング。</summary>
/// <param name="Division">階級の id（団体のファイルの <c>divisions</c>）。</param>
/// <param name="Champion">王者のキャラの id。null なら空位。</param>
/// <param name="Ranking">挑戦者の順位（王者を除く、強い順のキャラの id）。</param>
internal sealed record DivisionStanding(string Division, string? Champion, IReadOnlyList<string> Ranking);

/// <summary>
/// 団体の王座とランキングの記録（<c>games/MiniRing.Arena/Orgs/standings/&lt;org&gt;.json</c>、2026-11-19）。
/// 試合の中では読むだけで、変わるのは試合と試合の間（<c>rankings</c>・<c>title</c> のコマンド。CLAUDE.md §1.6・§1.8 と同じ）。強さは持たない（順位は試合の結果から）。
/// </summary>
/// <param name="Org">団体の id。</param>
/// <param name="AsOf">いつの記録か（日付）。</param>
/// <param name="Basis">順位の出どころ（どの総当たり・どの版の物理とボットか）。</param>
/// <param name="Divisions">階級ごとの王座とランキング。</param>
internal sealed record OrgStandings(string Org, string AsOf, string Basis, IReadOnlyList<DivisionStanding> Divisions)
{
    private const string Prefix = "MiniRing.Arena.Standings.";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>空の記録（全階級が空位・順位なし）。</summary>
    public static OrgStandings Empty(Organization org)
    {
        ArgumentNullException.ThrowIfNull(org);
        return new OrgStandings(org.Id, "", "", [.. org.Divisions.Select(d => new DivisionStanding(d.Id, null, []))]);
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, OrgStandings> AsOfOverrides = new(StringComparer.Ordinal);

    /// <summary>
    /// このプロセスの間、団体の席を組み込みの記録でなくこのファイルの記録にする（過去の試合を撮るとき、その試合の時点の王座とランキングで見出し・席を出す:
    /// <c>video --standings</c>）。試合には響かない（席は見出しと台本の資料だけ）。
    /// </summary>
    public static void UseFile(Organization org, string path)
    {
        ArgumentNullException.ThrowIfNull(org);
        AsOfOverrides[org.Id] = FromJson(File.ReadAllText(path), org, Ranking.RankedPool.KnownIds);
    }

    /// <summary>組み込みの記録（無ければ空。<see cref="UseFile"/> で置き換えていればそれ）。</summary>
    public static OrgStandings Of(Organization org)
    {
        ArgumentNullException.ThrowIfNull(org);
        if (AsOfOverrides.TryGetValue(org.Id, out var asOf))
        {
            return asOf;
        }
        using var stream = typeof(OrgStandings).Assembly.GetManifestResourceStream($"{Prefix}{org.Id}.json");
        if (stream is null)
        {
            return Empty(org);
        }

        using var reader = new StreamReader(stream);
        return FromJson(reader.ReadToEnd(), org, Ranking.RankedPool.KnownIds);
    }

    /// <summary>JSON から読んで確かめる（団体の違い・知らない階級・名簿に無いキャラ・同じキャラの重複は、どこが悪いかを書いた例外）。</summary>
    public static OrgStandings FromJson(string json, Organization org, IReadOnlySet<string> knownCharacters)
    {
        ArgumentNullException.ThrowIfNull(org);
        ArgumentNullException.ThrowIfNull(knownCharacters);
        OrgStandings standings;
        try
        {
            standings = JsonSerializer.Deserialize<OrgStandings>(json, Options) ?? throw new InvalidDataException("記録が空です。");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{org.Id} の王座とランキングの記録が読めません: {ex.Message}", ex);
        }

        if (standings.Org != org.Id)
        {
            throw new InvalidDataException($"王座とランキングの記録の org '{standings.Org}' が団体 '{org.Id}' と違います。");
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var division in standings.Divisions ?? throw new InvalidDataException("divisions がありません。"))
        {
            org.Division(division.Division); // 知らない階級は例外
            foreach (var id in (division.Champion is { } c ? [c] : Array.Empty<string>()).Concat(division.Ranking ?? []))
            {
                if (!knownCharacters.Contains(id))
                {
                    throw new InvalidDataException($"{org.Id} の {division.Division}: キャラ '{id}' は名簿にありません。");
                }

                if (!seen.Add(id))
                {
                    throw new InvalidDataException($"{org.Id}: キャラ '{id}' が 2 か所に入っています（1 人は 1 つの階級の 1 つの席だけ）。");
                }
            }
        }

        // 記録に無い階級は空位で足す（階級を増やしたとき）。
        var missing = org.Divisions.Where(d => standings.Divisions.All(s => s.Division != d.Id)).Select(d => new DivisionStanding(d.Id, null, []));
        return standings with { Divisions = [.. org.Divisions.Select(d => standings.Divisions.Concat(missing).First(s => s.Division == d.Id))] };
    }

    /// <summary>JSON に書く（組み込みの記録の元のファイルの中身）。</summary>
    public string ToJson() => JsonSerializer.Serialize(this, Options) + "\n";

    /// <summary>階級の王座とランキング。</summary>
    public DivisionStanding For(OrgDivision division)
    {
        ArgumentNullException.ThrowIfNull(division);
        return Divisions.First(d => d.Division == division.Id);
    }

    /// <summary>
    /// 名簿の選手だけで席を決め直すコマンド（rankings・circuit）が、ランキングの選手（docs/RANKING.md）のいる席を消さないように止める。
    /// </summary>
    public void RequireRosterOnly(string command)
    {
        var outside = Divisions.SelectMany(d => d.Ranking.Append(d.Champion)).OfType<string>().Count(id => MiniRing.Characters.CharacterRoster.All.All(c => c.Id != id));
        if (outside > 0)
        {
            throw new ArgumentException($"{command} は名簿の選手だけで席を決め直すので使えません（今の席に、名簿に無い選手が {outside} 人います）。rankleague を使ってください（docs/RANKING.md）。");
        }
    }

    /// <summary>キャラの席（「王者」「1位」）。どこにもいなければ null。</summary>
    public string? SeatOf(string characterId)
    {
        foreach (var d in Divisions)
        {
            if (d.Champion == characterId)
            {
                return "王者";
            }

            var rank = d.Ranking.ToList().IndexOf(characterId);
            if (rank >= 0)
            {
                return string.Create(CultureInfo.InvariantCulture, $"{rank + 1}位");
            }
        }

        return null;
    }

    /// <summary>
    /// 階級の席を置き換え、その席に入った選手をほかの階級から外す（体重が変わって階級を移った選手が 2 か所に入らないように）。
    /// </summary>
    public OrgStandings WithSeat(DivisionStanding seat)
    {
        ArgumentNullException.ThrowIfNull(seat);
        var moved = (seat.Champion is { } c ? [c] : Array.Empty<string>()).Concat(seat.Ranking).ToHashSet(StringComparer.Ordinal);
        return this with
        {
            Divisions = [.. Divisions.Select(s => s.Division == seat.Division ? seat
                : new DivisionStanding(s.Division, s.Champion is { } held && moved.Contains(held) ? null : s.Champion, [.. s.Ranking.Where(id => !moved.Contains(id))]))],
        };
    }

    /// <summary>
    /// 試合の結果で王座を動かす: 負けた側が王者なら、王座は勝った側へ移り、前の王者はランキングの 1 位へ。挑戦者どうしなら、勝った側が負けた側より下にいれば
    /// 負けた側のすぐ上へ上がる。引き分け・王座に関係しない試合は何も変えない。
    /// </summary>
    public OrgStandings AfterBout(OrgDivision division, string winner, string loser)
    {
        ArgumentNullException.ThrowIfNull(division);
        ArgumentException.ThrowIfNullOrWhiteSpace(winner);
        ArgumentException.ThrowIfNullOrWhiteSpace(loser);
        if (winner == loser)
        {
            throw new ArgumentException($"勝者と敗者が同じ選手（{winner}）です。");
        }

        var d = For(division);
        var ranking = d.Ranking.ToList();
        var champion = d.Champion;
        if (champion == loser)
        {
            champion = winner; // 王座が移る
            ranking.Remove(winner);
            ranking.Insert(0, loser);
        }
        else
        {
            if (champion != winner && !ranking.Contains(winner))
            {
                ranking.Add(winner);
            }

            if (!ranking.Contains(loser))
            {
                ranking.Add(loser);
            }

            var w = ranking.IndexOf(winner);
            var l = ranking.IndexOf(loser);
            if (w > l)
            {
                ranking.RemoveAt(w);
                ranking.Insert(l, winner); // 上の相手に勝てば、そのすぐ上へ
            }
        }

        return this with { Divisions = [.. Divisions.Select(s => s.Division == division.Id ? new DivisionStanding(s.Division, champion, ranking) : s)] };
    }
}

/// <summary>計量と出場の判定（団体のファイルの <c>entry</c>・<c>divisions</c>）。</summary>
internal static class OrgBouts
{
    /// <summary>計量した体重 [kg]（見えている体から: <see cref="CharacterProfile.WeightOf"/>）。</summary>
    public static int WeightOf(FighterCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return CharacterProfile.WeightOf(character.Build);
    }

    /// <summary>計量の体重 [kg]（秤の 0.1 kg の目盛り: <see cref="CharacterProfile.ScaleWeightOf"/>）。階級はこの値で決まる。</summary>
    public static float ScaleWeightOf(FighterCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return CharacterProfile.ScaleWeightOf(character.Build);
    }

    /// <summary>出られない理由（出られるなら null）。武器・教科書・国・指定装備を着用できるかを見る（体重は階級を選ぶだけ）。</summary>
    public static string? Ineligible(Organization org, FighterCharacter character)
    {
        ArgumentNullException.ThrowIfNull(org);
        ArgumentNullException.ThrowIfNull(character);
        if (org.HasWeightClasses || org.Variants.Count == 0 || org.Section is not null)
        {
            return IneligibleHere(org, character);
        }

        // 部門のある団体は、出られる部門が 1 つでもあれば出られる（どの部門かは DivisionsOf）。無ければ先頭の部門の理由。
        var reasons = org.Divisions.Select(d => IneligibleHere(org.In(d), character)).ToList();
        return reasons.Any(r => r is null) ? null : reasons[0];
    }

    /// <summary>この決まり（団体そのものか、1 つの部門）の出場の条件だけで見た、出られない理由。</summary>
    private static string? IneligibleHere(Organization org, FighterCharacter character)
    {
        if (org.Entry.Issue is null && !org.Entry.Weapons && character.Weapon is { } weapon)
        {
            return $"{org.LogoText} は武器を持てません（{character.HudName} は {FighterCharacter.WeaponLabel(weapon)}）。";
        }

        if (org.Entry.Wears is { } wears && !wears.Contains(character.Wear))
        {
            return $"{org.LogoText} では着けられません（{character.HudName} は {character.EquipmentName}）。";
        }

        if (character.Weapon is { } held && MiniRing.Weapons.Weapon.IsFirearm(held))
        {
            return $"{org.LogoText} では銃を使えません（{character.HudName} は {FighterCharacter.WeaponLabel(held)}）。";
        }

        if ((org.Entry.Gear is not null || org.Entry.Issue is not null) && character.Wear == MiniRing.Weapons.HandWear.SickleClaw && org.Entry.Gear != character.Wear)
        {
            return $"{org.LogoText} の指定装備を着用できません（{character.HudName} の手は鎌状）。";
        }

        if (org.Entry.Textbooks is { } books && !books.Contains(character.StyleName))
        {
            return $"{org.LogoText} に出られる流派ではありません（{character.HudName} の教科書は {character.StyleName}）。";
        }

        if (org.Entry.Countries is { } countries && !countries.Contains(character.Country.Id))
        {
            var names = string.Join("・", countries.Select(c => CharacterRoster.Countries[c].Name));
            return $"{org.LogoText} {org.Section?.Name}に出られるのは {names} の選手だけです（{character.HudName} は {character.Country.Name}）。";
        }

        return null;
    }

    /// <summary>
    /// 出られる階級・部門。体重の階級制なら計量の 1 つ、決まりの違う部門（<see cref="Organization.Variants"/>）なら出場の条件を満たす部門の全部
    /// （ボクサーはボクシング部門と総合格闘技部門の両方）。先頭が本籍（ランキングの席を持つ所）。出られなければ空。
    /// </summary>
    public static IReadOnlyList<OrgDivision> DivisionsOf(Organization org, FighterCharacter character)
    {
        ArgumentNullException.ThrowIfNull(org);
        ArgumentNullException.ThrowIfNull(character);
        return org.HasWeightClasses
            ? Ineligible(org, character) is null ? [org.DivisionOf(ScaleWeightOf(character))] : []
            : [.. (org.Section is { } section ? [section] : org.Divisions).Where(d => IneligibleHere(org.In(d), character) is null)];
    }

    /// <summary>本籍の階級・部門（<see cref="DivisionsOf"/> の先頭）。出られなければ null。</summary>
    public static OrgDivision? DivisionOf(Organization org, FighterCharacter character) => DivisionsOf(org, character) is [var first, ..] ? first : null;

    /// <summary>団体が着けさせるはめる物を着け、渡す武器（<see cref="OrgEntry.Issue"/>）を持った選手（どちらも無ければそのまま）。</summary>
    public static FighterCharacter Equip(Organization org, FighterCharacter character)
    {
        ArgumentNullException.ThrowIfNull(org);
        ArgumentNullException.ThrowIfNull(character);
        character = org.Entry.Gear is { } gear ? character with { Wear = gear } : character;
        return org.Entry.Issue is { } issue ? Issued(character, issue, org) : character;
    }

    private const string TechniqueWeights = nameof(MiniRing.Bots.WeaponStyle.TechniqueWeights);

    /// <summary>団体が渡す武器の、使ってよい型の重み（選手の教育を重ねる前。使えない型は 0）。渡す武器か型の決まりが無ければ null。</summary>
    public static IReadOnlyDictionary<string, float>? IssuedWeights(Organization org) => IssuedWeights(org, org.Entry.Forms);

    /// <summary><see cref="IssuedWeights(Organization)"/> の、型の一覧を渡す形（ランキングの選手の得意技を選ぶ一覧: <see cref="Circuit.RankingRules.SignatureForms"/>）。</summary>
    public static IReadOnlyDictionary<string, float>? IssuedWeights(Organization org, IReadOnlyList<string>? allowed)
    {
        ArgumentNullException.ThrowIfNull(org);
        if (org.Entry.Issue is not { } issue || allowed is not { } forms)
        {
            return null;
        }

        // 型のほかに、武器の種類ごとの技（木刀の「脛から面」など、Weapons/movesets.json）も数える。
        var (own, textbook) = (org.Entry.WeaponBot?[TechniqueWeights]?.AsObject(), MiniRing.Bots.WeaponCatalog.Textbook(issue).TechniqueWeights);
        float Weight(string name) => own?[name]?.GetValue<float>() ?? textbook?.GetValueOrDefault(name, 1f) ?? 1f;
        return MiniRing.Bots.FormSwordsman.FormNames(issue).Concat(textbook?.Keys ?? []).Concat(own?.Select(p => p.Key) ?? []).Distinct(StringComparer.Ordinal)
            .ToDictionary(name => name, name => !forms.Contains(name) ? 0f : Weight(name) is > 0f and var w ? w : 1f, StringComparer.Ordinal);
    }

    /// <summary>
    /// 団体の武器 <paramref name="issue"/> を両手で持った選手。自分の武器が同じ扱い（刀と木刀）なら武器の教育はそのまま、違う武器の教育は置いて来る（型の名前が違う）。
    /// 団体の差分（<see cref="OrgEntry.WeaponBot"/>）の上に、選手の教育を重ねる。使ってよい型（<see cref="OrgEntry.Forms"/>）があれば、ほかの型と技の重みを 0 にする（使ってよい型だけから、いつもの判断で選ぶ）。
    /// </summary>
    private static FighterCharacter Issued(FighterCharacter character, MiniRing.Weapons.WeaponKind issue, Organization org)
    {
        var same = character.Weapon is { } own && MiniRing.Weapons.Weapon.HandlingOf(own) == MiniRing.Weapons.Weapon.HandlingOf(issue);
        var bot = org.Entry.WeaponBot?.DeepClone().AsObject() ?? [];
        if (same && character.Education.WeaponBot is { } mine)
        {
            EducationResolver.Merge(bot, mine);
        }

        if (same && character.Weapon != issue)
        {
            KeepOnlyKnownMoves(bot, issue, character.Moves.Flows);
        }

        if (IssuedWeights(org) is { } allowed)
        {
            // 選手の重みは、使ってよい型の分だけ取る（選手が持ち込んだ新しい技も、団体の一覧に名前が無ければ 0）。
            var weights = bot[TechniqueWeights]?.AsObject() ?? [];
            foreach (var name in allowed.Keys.Concat(weights.Select(p => p.Key)).Concat(character.Moves.Flows.Keys).Distinct(StringComparer.Ordinal).ToList())
            {
                var weight = allowed.GetValueOrDefault(name);
                weights[name] = weight > 0f && weights[name]?.GetValue<float>() is > 0f and var taught ? taught : weight;
            }

            bot[TechniqueWeights] = weights;
        }

        var two = same && character.OffWeapon is not null ? org.Entry.OffIssue : null; // 二刀の選手には、左手の短い武器も団体が渡す
        return character with
        {
            Weapon = issue,
            Wear = MiniRing.Weapons.HandWear.None,
            OneHanded = two is not null,
            OffWeapon = two,
            Education = character.Education with { WeaponBot = bot.Count > 0 ? bot : null },
            Moves = same ? character.Moves : MiniRing.Characters.FighterMoves.None,
        };
    }

    /// <summary>
    /// 技の名前で引く教育の欄から、渡された武器には無い技を外す: 木刀だけの技（武器カタログの種類ごとの技。だまし技・二段など）を教わった選手が、真剣之部で刀を渡されるとき。
    /// 選手が自分で持つ技（<see cref="MiniRing.Characters.FighterMoves"/>）は、同じ扱いの武器なら付いて来るので残す。
    /// </summary>
    private static void KeepOnlyKnownMoves(System.Text.Json.Nodes.JsonObject bot, MiniRing.Weapons.WeaponKind issue, IReadOnlyDictionary<string, MiniRing.Motion.MoveFile> own)
    {
        var known = MiniRing.Bots.FormSwordsman.FormNames(issue, own).Concat(MiniRing.Bots.WeaponCatalog.Textbook(issue).FlowMoves?.Keys ?? []).ToHashSet(StringComparer.Ordinal);
        foreach (var field in new[] { TechniqueWeights, nameof(MiniRing.Bots.WeaponStyle.Forms), nameof(MiniRing.Bots.WeaponStyle.VrForms) })
        {
            if (bot[field] is System.Text.Json.Nodes.JsonObject byMove)
            {
                foreach (var name in byMove.Select(p => p.Key).Where(name => !known.Contains(name)).ToList())
                {
                    byMove.Remove(name);
                }
            }
        }
    }

    /// <summary>
    /// 両者を計量して試合を組む: 出られない選手・階級の違う組み合わせは、体重と階級を書いた例外で止める。通れば、はめる物を着けた両者と階級を返す。
    /// 部門のある団体は <paramref name="divisionId"/> の部門（null なら両者が出られる最初の部門）。
    /// </summary>
    public static (FighterCharacter Red, FighterCharacter Blue, OrgDivision Division) Enter(Organization org, FighterCharacter red, FighterCharacter blue, string? divisionId = null)
    {
        ArgumentNullException.ThrowIfNull(org);
        ArgumentNullException.ThrowIfNull(red);
        ArgumentNullException.ThrowIfNull(blue);
        var wanted = divisionId is null ? org.Section : org.Division(divisionId);
        var entered = wanted is null || org.HasWeightClasses ? org : org.In(wanted);
        if ((Ineligible(entered, red) ?? Ineligible(entered, blue)) is { } why)
        {
            throw new ArgumentException(why);
        }

        if (!org.HasWeightClasses)
        {
            var open = DivisionsOf(org, red).Intersect(DivisionsOf(org, blue)).ToList();
            var division = wanted ?? (open.Count > 0 ? open[0] : null)
                ?? throw new ArgumentException($"{org.LogoText} には {red.HudName} と {blue.HudName} の両方が出られる部門がありません。");
            return (Equip(org.In(division), red), Equip(org.In(division), blue), division);
        }

        var redDivision = org.DivisionOf(ScaleWeightOf(red));
        var blueDivision = org.DivisionOf(ScaleWeightOf(blue));
        if (redDivision != blueDivision)
        {
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture,
                $"{org.LogoText} は同じ階級どうししか組めません: {red.HudName} {WeightOf(red)} kg（{redDivision.Name}）・{blue.HudName} {WeightOf(blue)} kg（{blueDivision.Name}）。"));
        }

        if (wanted is not null && wanted != redDivision)
        {
            throw new ArgumentException($"{red.HudName} と {blue.HudName} は{redDivision.Name}です（{wanted.Name}の試合には出られません）。");
        }

        return (Equip(org, red), Equip(org, blue), redDivision);
    }

    /// <summary>
    /// 試合の見出しと、台本の資料に足す行: 王者が出るなら「ミドル級タイトルマッチ」、階級制なら階級の名前。無差別の団体で王者が出なければ見出しは空。
    /// </summary>
    public static (string Billing, IReadOnlyList<string> SheetLines) Billing(Organization org, OrgStandings standings, OrgDivision division, FighterCharacter red, FighterCharacter blue)
    {
        ArgumentNullException.ThrowIfNull(org);
        ArgumentNullException.ThrowIfNull(standings);
        ArgumentNullException.ThrowIfNull(red);
        ArgumentNullException.ThrowIfNull(blue);
        var seat = standings.For(division);
        var titleBout = seat.Champion == red.Id || seat.Champion == blue.Id;
        var lines = new List<string>();
        if (org.HasWeightClasses)
        {
            lines.Add(string.Create(CultureInfo.InvariantCulture,
                $"計量: {red.HudName} {WeightOf(red)} kg・{blue.HudName} {WeightOf(blue)} kg。{division.Name}（{(division.LimitKg is { } limit ? $"{OrgDivision.KgText(limit)} kg まで" : "上限なし")}）の試合。"));
        }
        else if (org.HasDivisions)
        {
            lines.Add($"{division.Name}の試合。");
        }

        string Seat(FighterCharacter c) => standings.SeatOf(c.Id) is { } s ? $"{c.HudName}は{(s == "王者" ? org.BeltName(division) + "の王者" : $"ランキング{s}")}" : $"{c.HudName}はランキング外";
        lines.Add($"{(titleBout ? $"この試合は{org.BeltName(division)}を懸けたタイトルマッチ。" : "")}{Seat(red)}、{Seat(blue)}。");
        return (org.BoutName(division, titleBout), lines);
    }

    /// <summary>名簿の計量の表（体重・階級・出られるか・席）を Markdown で。</summary>
    public static string WeighIn(Organization org, OrgStandings standings, IEnumerable<FighterCharacter> roster)
    {
        ArgumentNullException.ThrowIfNull(org);
        ArgumentNullException.ThrowIfNull(standings);
        ArgumentNullException.ThrowIfNull(roster);
        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"# {org.LogoText} 計量（{org.Name}）");
        sb.AppendLine();
        sb.AppendLine("| 選手 | 所属 | 体重 | 階級 | 出場 | 席 |");
        sb.AppendLine("|---|---|---:|---|---|---|");
        foreach (var c in roster.OrderBy(WeightOf).ThenBy(c => c.Id, StringComparer.Ordinal))
        {
            var why = Ineligible(org, c);
            var member = !org.Ranking.MembersOnly || c.Org == org.Id;
            var entry = why ?? (member ? "可" : $"可（所属が {c.Org.ToUpperInvariant()} なので順位には入らない）");
            sb.AppendLine(CultureInfo.InvariantCulture, $"| {c.HudName}（{c.Id}） | {c.Org.ToUpperInvariant()} | {WeightOf(c)} kg | {DivisionOf(org, c)?.Name ?? "—"} | {entry} | {standings.SeatOf(c.Id) ?? "—"} |");
        }

        return sb.ToString();
    }

    /// <summary>順位に入る選手（出場の条件を満たし、<see cref="OrgRanking.MembersOnly"/> なら所属の選手）を階級ごとに。</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<FighterCharacter>> Pool(Organization org, IEnumerable<FighterCharacter> roster)
    {
        ArgumentNullException.ThrowIfNull(org);
        ArgumentNullException.ThrowIfNull(roster);
        var eligible = roster.Where(c => Ineligible(org, c) is null && (!org.Ranking.MembersOnly || c.Org == org.Id)).ToList();
        return org.Divisions.ToDictionary(d => d.Id,
            d => (IReadOnlyList<FighterCharacter>)[.. eligible.Where(c => DivisionOf(org, c) == d).OrderBy(c => c.Id, StringComparer.Ordinal)]);
    }
}
