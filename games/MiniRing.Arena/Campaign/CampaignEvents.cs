using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using MiniRing.Characters;

namespace MiniRing.Arena.Campaign;

/// <summary>大会の格: 相手の選び方と、勝ったときに席がどう動くか（<see cref="CampaignLadder"/>）。</summary>
internal enum CampaignTier { Rookie, Ranking, Title }

/// <summary>
/// 相手の教育をどこまで重ねるか（CLAUDE.md §1.8: 教育は技の側で、体の強さではない）。<see cref="Textbook"/> は教科書そのもの（まだ磨いていない新人）、
/// <see cref="Full"/> は名簿の教育のすべて。強さに見えない倍率は掛けず、相手の「上手さ」だけを段で変える。
/// </summary>
internal enum EducationDepth { Textbook, Full }

/// <summary>戦績を数える範囲: プロの通算（全団体）・この団体・この団体のこの階級。</summary>
internal enum RecordScope { Career, Org, Division }

/// <summary>
/// 戦績の条件（events.json の <c>record</c>）。<paramref name="Scope"/> の範囲の試合を数えて、
/// 「この試合を含めた試合の数 ≤ <paramref name="MaxBouts"/>」「勝ちの数 ≥ <paramref name="MinWins"/>」を見る。どの大会も同じ式。
/// </summary>
internal sealed record CareerRequirement(RecordScope Scope, int? MaxBouts, int MinWins)
{
    public static CareerRequirement None { get; } = new(RecordScope.Career, null, 0);
}

/// <summary>
/// キャンペーンの大会 1 つ（<c>games/MiniRing.Arena/Campaign/events.json</c> の型 1 行 × 団体の階級 1 つ）。
/// 出られるかは、体重（計量の階級）・団体のファイル（出場の条件・計量の有無）・この値・ボクサーの戦績だけで決まる（大会名・団体名で分けない）。
/// </summary>
/// <param name="Id">大会の id（階級のある団体では <c>&lt;型の id&gt;-&lt;階級の id&gt;</c>）。</param>
/// <param name="Name">画面の名前（型の名前の {division} を階級の名前にした物）。</param>
/// <param name="Org">団体の id。</param>
/// <param name="Division">この大会の階級（計量の体重でこの階級に入る選手だけが出る）。</param>
/// <param name="Tier">格（相手の選び方と席の動き）。</param>
/// <param name="Record">戦績の条件。</param>
/// <param name="MaxSeat">出るのに要る席（null = 不問）。</param>
/// <param name="Note">画面の説明。</param>
/// <param name="Education">相手の教育の深さ（新人戦は教科書そのもの、上の段は名簿の教育のすべて）。</param>
/// <param name="Climb">ランキング戦で一度に越えられる席の割合（今の席に掛ける。0 なら一つ上だけ。<see cref="CampaignLadder.Reach"/>）。</param>
internal sealed record CampaignEvent(string Id, string Name, string Org, OrgDivision Division, CampaignTier Tier, CareerRequirement Record, int? MaxSeat, string Note,
    EducationDepth Education = EducationDepth.Full, float Climb = 0f)
{
    /// <summary>この大会の団体。</summary>
    public Organization Organization => Organizations.Get(Org).In(Division);
}

/// <summary>大会の表（組み込みの <c>Campaign/events.json</c>）の読み込みと検査。</summary>
internal static class CampaignEvents
{
    private const string Resource = "MiniRing.Arena.Campaign.events.json";

    private static readonly Lazy<IReadOnlyList<CampaignEvent>> BuiltIn = new(() =>
    {
        using var stream = typeof(CampaignEvents).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException($"組み込みの大会の表 {Resource} がありません（MiniRing.Arena.csproj の EmbeddedResource）。");
        using var reader = new StreamReader(stream);
        return FromJson(reader.ReadToEnd());
    });

    /// <summary>全大会（団体ごとに、階級の軽い順 × 表の並び）。</summary>
    public static IReadOnlyList<CampaignEvent> All => BuiltIn.Value;

    /// <summary>id から探す。無ければ、ある id を書いた例外。</summary>
    public static CampaignEvent Get(string id) => All.FirstOrDefault(e => e.Id == id)
        ?? throw new ArgumentException($"大会 '{id}' はありません（{string.Join(", ", All.Select(e => e.Id))}）。", nameof(id));

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    /// <summary>
    /// JSON から読んで、団体の階級ごとに広げて確かめる（知らない団体・重なる id・負の値・階級の無い団体に書いた {division} は、どの大会のどの欄かを書いた例外）。
    /// </summary>
    public static IReadOnlyList<CampaignEvent> FromJson(string json)
    {
        FileDto file;
        try
        {
            file = JsonSerializer.Deserialize<FileDto>(json, Options) ?? throw new InvalidDataException("大会の表が空です。");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"大会の表の JSON が読めません: {ex.Message}", ex);
        }

        var templates = new List<EventDto>();
        foreach (var dto in file.Events)
        {
            if (templates.Any(x => x.Id == dto.Id)) { throw new InvalidDataException($"大会の id '{dto.Id}' が重なっています。"); }
            if (!Organizations.All.ContainsKey(dto.Org)) { throw new InvalidDataException($"大会 {dto.Id}: 団体 '{dto.Org}' はありません。"); }
            var record = dto.Record?.ToRequirement() ?? CareerRequirement.None;
            if (record.MinWins < 0 || record.MaxBouts < 1 || dto.MaxSeat < 1) { throw new InvalidDataException($"大会 {dto.Id}: maxBouts・maxSeat は 1 以上、minWins は 0 以上にしてください。"); }
            if (dto.Climb is not (>= 0f and < 1f)) { throw new InvalidDataException($"大会 {dto.Id}: climb は 0 以上 1 未満にしてください。"); }
            if (dto.Divisions is { } only && (only.Length == 0 || only.Except(Organizations.Get(dto.Org).Divisions.Select(d => d.Id), StringComparer.Ordinal).Any()))
            {
                throw new InvalidDataException($"大会 {dto.Id}: divisions は {dto.Org} の階級の id を 1 つ以上書いてください（{string.Join(", ", Organizations.Get(dto.Org).Divisions.Select(d => d.Id))}）。");
            }

            templates.Add(dto);
        }

        // 団体ごとに（表に出てくる順）、階級の軽い順 × 表の並び。画面でも同じ階級の新人戦 → ランキング戦 → タイトルが並ぶ。
        var events = new List<CampaignEvent>();
        foreach (var orgId in templates.Select(t => t.Org).Distinct(StringComparer.Ordinal))
        {
            var org = Organizations.Get(orgId);
            foreach (var division in org.Divisions)
            {
                foreach (var t in templates.Where(t => t.Org == orgId && t.Divisions?.Contains(division.Id) != false))
                {
                    var id = org.HasDivisions && t.Divisions?.Length != 1 ? $"{t.Id}-{division.Id}" : t.Id; // 1 つの部門だけの大会は、表の id のまま
                    if (events.Any(e => e.Id == id) || templates.Any(x => x.Id == id && !ReferenceEquals(x, t))) { throw new InvalidDataException($"大会の id '{id}' が重なっています。"); }
                    events.Add(new CampaignEvent(id, t.Name.Replace("{division}", division.Name, StringComparison.Ordinal), orgId, division, t.Tier,
                        t.Record?.ToRequirement() ?? CareerRequirement.None, t.MaxSeat, t.Note, t.Education, t.Climb));
                }
            }
        }

        return events;
    }

    private sealed class FileDto
    {
        public required EventDto[] Events { get; init; }
    }

    private sealed class EventDto
    {
        public required string Id { get; init; }
        public required string Name { get; init; }
        public required string Org { get; init; }

        /// <summary>大会を置く階級・部門の id。書かなければ団体の全部。</summary>
        public string[]? Divisions { get; init; }

        public required CampaignTier Tier { get; init; }
        public RecordDto? Record { get; init; }
        public int? MaxSeat { get; init; }
        public string Note { get; init; } = "";
        public EducationDepth Education { get; init; } = EducationDepth.Full;
        public float Climb { get; init; }
    }

    private sealed class RecordDto
    {
        public required RecordScope Scope { get; init; }
        public int? MaxBouts { get; init; }
        public int MinWins { get; init; }

        public CareerRequirement ToRequirement() => new(Scope, MaxBouts, MinWins);
    }
}

/// <summary>大会が開くまでに止まっている所（<see cref="CampaignLadder.Gate"/>）。</summary>
internal enum CampaignGateKind { Open, Wins, Seat, Graduated, Other }

/// <summary>
/// 大会の開き具合: <paramref name="Have"/> / <paramref name="Need"/> は勝ちの数（Open・Wins）、席（Seat: Have は今の席、ランキング外は −1、Need は要る席）、
/// 試合の数（Graduated: 新人の枠の上限）。<paramref name="Reason"/> は <see cref="CampaignLadder.Check"/> の理由そのもの。
/// </summary>
internal sealed record CampaignGate(CampaignGateKind Kind, int Have, int Need, string? Reason)
{
    public bool IsOpen => Kind == CampaignGateKind.Open;
}

/// <summary>大会に出るときの組み合わせ（出られるときだけ作る）。</summary>
/// <param name="Event">大会。</param>
/// <param name="Division">計量で決まった階級（= 大会の階級）。</param>
/// <param name="Opponent">相手（名簿のキャラ）。</param>
/// <param name="Weapons">この大会で選べる武器（先頭は「素手」の null。武器を持てない団体なら null だけ）。</param>
/// <param name="OpponentSeat">相手の席（0 = 王者、1.. = 記録の順位、null = ランキング外）。ランキング戦に勝てばこの席に座る。</param>
internal sealed record CampaignEntry(CampaignEvent Event, OrgDivision Division, FighterCharacter Opponent, IReadOnlyList<MiniRing.Weapons.WeaponKind?> Weapons, int? OpponentSeat);

/// <summary>
/// 大会の並びの判定（純粋: ファイルを持たない）。出られるか・相手・勝ったときの席の動きを、体重・団体のファイル・王座とランキングの記録・戦績から出す。
/// <para>
/// 席（<see cref="CampaignSeat"/>）: 0 = 王者、1.. = ランキングの何位か。団体の記録（<see cref="OrgStandings"/>）の順位の間に差し込んで数える
/// （席 k なら、記録の k 位の人の前）。席は団体 × 階級ごとに別（IVF は階級ごとに別の順位・別の王者）。
/// 記録そのもの（名簿のキャラの席）はキャンペーンでは書き換えない（ボクサーごとの物語。docs/plans/CAMPAIGN_PLAN.md）。
/// </para>
/// </summary>
internal static class CampaignLadder
{
    /// <summary>
    /// 出られない理由（出られるなら null）と、出られるときの組み合わせ。どの大会も同じ順・同じ式で見る:
    /// 団体の出場の条件 → 階級（計量）→ 戦績（数える範囲の試合の数の上限・勝ちの数の下限）→ 席。身長・体型では弾かない。
    /// </summary>
    public static (CampaignEntry? Entry, string? Reason) Check(CampaignEvent ev, CampaignBoxer boxer, IReadOnlyList<FighterCharacter> roster, OrgStandings? standings = null)
    {
        ArgumentNullException.ThrowIfNull(ev);
        ArgumentNullException.ThrowIfNull(boxer);
        ArgumentNullException.ThrowIfNull(roster);
        var org = ev.Organization;
        var division = ev.Division;
        var body = boxer.Character with { Weapon = null }; // 武器は大会ごとに選び直す（出られるかは素手の体で見る）
        if ((OrgBouts.Ineligible(org, body) ?? DivisionReason(org, division, OrgBouts.ScaleWeightOf(body)) ?? RecordReason(ev, boxer.Career)) is { } why)
        {
            return (null, why);
        }

        var career = boxer.Career;
        var seat = career.SeatIn(org.Id, division.Id);
        if (ev.MaxSeat is { } maxSeat && (seat is not { } s || s > maxSeat))
        {
            return (null, $"{division.Name}の席が{SeatName(seat)}です（{ev.Name} はランキング {maxSeat} 位から）。");
        }

        standings ??= OrgStandings.Of(org);
        var boutsHere = Count(career, RecordScope.Division, org.Id, division.Id).Bouts;
        if (Opponent(ev, org, division, seat, standings, roster, boutsHere, career.SetbacksIn(ev.Id)) is not { } found) { return (null, $"{division.Name}に相手がいません。"); }

        IReadOnlyList<MiniRing.Weapons.WeaponKind?> weapons = org.Entry.Issue is { } issue ? [issue] : org.Entry.Weapons ? [null, .. CharacterFile.Weapons.Cast<MiniRing.Weapons.WeaponKind?>()] : [null];
        return (new CampaignEntry(ev, division, TrainedTo(ev.Education, found.Who), weapons, found.Seat), null);
    }

    /// <summary>この大会での相手: 教育を深さまでだけ重ねたキャラ（体・武器・教科書はそのまま。教育の浅い相手は技が教科書のまま）。</summary>
    private static FighterCharacter TrainedTo(EducationDepth depth, FighterCharacter opponent)
        => depth == EducationDepth.Textbook ? opponent with { Education = CharacterEducation.Empty } : opponent;

    /// <summary>
    /// 相手の強さの目安（大きいほど強い。画面には出さず、段と席で単調に上がることをテストが見る）: 教育の深さ（教科書 → 全部）を一番上の位に、
    /// 同じ深さの中ではその階級の記録の席（ランキング外 0 &lt; 最下位 … &lt; 1 位 &lt; 王者）。席の元は実際の総当たりの順位（<see cref="OrgStandings"/>）なので、
    /// 見えない倍率ではなく勝ち負けの記録から出る。
    /// </summary>
    public static int StrengthOf(CampaignEntry entry, OrgStandings standings)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(standings);
        var stand = standings.For(entry.Division);
        var id = entry.Opponent.Id;
        var rank = stand.Ranking.ToList().IndexOf(id);
        var standing = stand.Champion == id ? stand.Ranking.Count + 1 : rank >= 0 ? stand.Ranking.Count - rank : 0;
        return (int)entry.Event.Education * 1000 + standing;
    }

    /// <summary>
    /// 閉じている大会が「あと何で開くか」（画面の道しるべ。2026-11-26 UI の作り直し）。新しい判定ではなく、<see cref="Check"/> と同じ順・同じ値
    /// （出場の条件 → 階級 → 戦績の数 → 席）のどこで止まったかと、その数（持っている数・要る数）を返すだけ。開いていれば <see cref="CampaignGateKind.Open"/>。
    /// </summary>
    public static CampaignGate Gate(CampaignEvent ev, CampaignBoxer boxer, IReadOnlyList<FighterCharacter> roster, OrgStandings? standings = null)
    {
        ArgumentNullException.ThrowIfNull(ev);
        ArgumentNullException.ThrowIfNull(boxer);
        var (entry, reason) = Check(ev, boxer, roster, standings);
        var need = ev.Record;
        var (bouts, wins) = Count(boxer.Career, need.Scope, ev.Org, ev.Division.Id);
        if (entry is not null) { return new(CampaignGateKind.Open, wins, need.MinWins, null); }
        var body = boxer.Character with { Weapon = null };
        if ((OrgBouts.Ineligible(ev.Organization, body) ?? DivisionReason(ev.Organization, ev.Division, OrgBouts.ScaleWeightOf(body))) is not null)
        {
            return new(CampaignGateKind.Other, 0, 0, reason);
        }

        if (need.MaxBouts is { } maxBouts && bouts + 1 > maxBouts) { return new(CampaignGateKind.Graduated, bouts, maxBouts, reason); }
        if (wins < need.MinWins) { return new(CampaignGateKind.Wins, wins, need.MinWins, reason); }
        var seat = boxer.Career.SeatIn(ev.Org, ev.Division.Id);
        return ev.MaxSeat is { } maxSeat && (seat is not { } s || s > maxSeat)
            ? new(CampaignGateKind.Seat, seat ?? -1, maxSeat, reason)
            : new(CampaignGateKind.Other, 0, 0, reason);
    }

    private static string Kg(float v) => OrgDivision.KgText(v) + " kg";

    /// <summary>
    /// 階級: 計量の体重で入る階級（<see cref="Organization.DivisionOf"/>）が大会の階級でなければ出られない。計量のある団体で上限を超えていれば前日計量で失格、
    /// 軽すぎれば自分の階級の大会へ。計量のない団体（<see cref="OrgEntry.WeighIn"/> が false）は体重を発表するだけで弾かない。
    /// </summary>
    private static string? DivisionReason(Organization org, OrgDivision division, float weight)
    {
        if (!org.Entry.WeighIn || !org.HasWeightClasses) { return null; }
        var own = org.DivisionOf(weight);
        if (own == division) { return null; }
        return division.LimitKg is { } limit && weight > limit
            ? $"前日計量 {Kg(weight)}。{division.Name}の上限 {Kg(limit)} を超えて失格です（{own.Name}の大会へ）。"
            : $"計量 {Kg(weight)} は{own.Name}です（{division.Name}は{LowerLimit(org, division)}）。";
    }

    private static string LowerLimit(Organization org, OrgDivision division)
    {
        var index = org.Divisions.ToList().IndexOf(division);
        return index > 0 && org.Divisions[index - 1].LimitKg is { } below ? $" {Kg(below)} を超える体重から" : "";
    }

    /// <summary>戦績: 数える範囲の「この試合を含めた試合の数」が上限以下か、勝ちの数が下限以上か。</summary>
    private static string? RecordReason(CampaignEvent ev, CampaignCareer career)
    {
        var need = ev.Record;
        var (bouts, wins) = Count(career, need.Scope, ev.Org, ev.Division.Id);
        var where = ScopeName(need.Scope, ev);
        if (need.MaxBouts is { } maxBouts && bouts + 1 > maxBouts)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{where} {bouts} 戦しています（{ev.Name} は {maxBouts} 戦目までの新人だけ）。");
        }

        return wins < need.MinWins
            ? string.Create(CultureInfo.InvariantCulture, $"{where}の勝ちが {wins} です（{ev.Name} は {need.MinWins} 勝から）。")
            : null;
    }

    private static (int Bouts, int Wins) Count(CampaignCareer career, RecordScope scope, string org, string division)
    {
        var bouts = career.Bouts.Where(b => scope switch
        {
            RecordScope.Org => b.Org == org,
            RecordScope.Division => b.Org == org && b.Division == division,
            _ => true,
        }).ToList();
        return (bouts.Count, bouts.Count(b => b.Result == BoutResult.Win));
    }

    private static string ScopeName(RecordScope scope, CampaignEvent ev) => scope switch
    {
        RecordScope.Org => ev.Organization.LogoText + " で",
        RecordScope.Division => $"{ev.Organization.LogoText} {ev.Division.Name}で",
        _ => "プロ通算で",
    };

    /// <summary>席の言い方（「王者」「3 位」「ランキング外」）。</summary>
    public static string SeatName(int? seat) => seat switch
    {
        null => "ランキング外",
        0 => "王者",
        { } s => s.ToString(CultureInfo.InvariantCulture) + " 位",
    };

    /// <summary>
    /// 相手: 新人戦はランキング外の人（全員が席にいるなら、最下位の人。教育は教科書のまま）を試合の数で順に、ランキング戦は届く席（<see cref="Reach"/>）のうち一番上の人（勝てない試合が続くと一つずつ下の人）、
    /// タイトルは王者（自分が王者なら 1 位の挑戦者）。席の人は名簿かランキングの選手（<see cref="Ranking.RankedPool"/>）から探し、いなければ null。
    /// </summary>
    private static (FighterCharacter Who, int? Seat)? Opponent(CampaignEvent ev, Organization org, OrgDivision division, int? seat, OrgStandings standings,
        IReadOnlyList<FighterCharacter> roster, int boutsInDivision, int setbacks)
    {
        var byId = roster.ToDictionary(c => c.Id, StringComparer.Ordinal);
        var stand = standings.For(division);
        // 記録の席の人でも、出られない・計量で別の階級になった人とは組まない（OrgBouts.Enter が止める組み合わせを出さない）。
        FighterCharacter? Find(string? id) => id is not null && (byId.GetValueOrDefault(id) ?? Ranking.RankedPool.Find(id)) is { } c && OrgBouts.DivisionsOf(org, c).Contains(division) ? c : null;
        (FighterCharacter, int?)? At(int place) => Find(place == 0 ? stand.Champion : place <= stand.Ranking.Count ? stand.Ranking[place - 1] : null) is { } c ? (c, place) : null;
        switch (ev.Tier)
        {
            case CampaignTier.Rookie:
                var seated = new HashSet<string>(stand.Ranking, StringComparer.Ordinal);
                if (stand.Champion is { } champ) { seated.Add(champ); }
                var pool = OrgBouts.Pool(org, roster)[division.Id];
                var unranked = pool.Where(c => !seated.Contains(c.Id)).ToList();
                // 全員が席にいても王者・上位とは組まない（新人戦が王者と当たる穴）。一番弱い席の人を、教科書の教育で（TrainedTo）。
                var bottom = stand.Ranking.Count > 0 ? Find(stand.Ranking[^1]) : null;
                var candidates = unranked.Count > 0 ? unranked : bottom is null ? [.. pool] : [bottom];
                return candidates.Count == 0 ? null : (candidates[boutsInDivision % candidates.Count], unranked.Count > 0 ? null : stand.Ranking.Count);
            case CampaignTier.Ranking:
                if (Reach(seat, stand.Ranking.Count, ev.Climb) is not { } reach) { return null; }
                var first = Math.Min(reach.Worst, reach.Best + setbacks);
                // 席の人と組めなければ、その下、それもいなければ上の席から探す。
                return Enumerable.Range(first, reach.Worst - first + 1).Concat(Enumerable.Range(reach.Best, first - reach.Best).Reverse()).Select(At).FirstOrDefault(o => o is not null);
            default:
                return At(seat == 0 ? 1 : 0);
        }
    }

    /// <summary>
    /// ランキング戦で挑める席の範囲（<paramref name="ranked"/> = 記録の順位の人数。挑める席が無ければ null）。ランキング外なら最下位だけ。
    /// 席 k（記録の k 位の前）なら、一つ上（k−1）から、席の <paramref name="climb"/> 倍（切り捨て、少なくとも 1）だけ上まで。
    /// 下の席ほど大きく跳べ、上へ行くほど一つずつになる（100 位から 1 位まで、割合 0.25 なら 16 勝ほど）。
    /// </summary>
    public static (int Best, int Worst)? Reach(int? seat, int ranked, float climb)
    {
        if (ranked < 1) { return null; }
        if (seat is not { } k) { return (ranked, ranked); }
        k = Math.Min(k, ranked + 1);
        return k <= 1 ? null : (Math.Max(1, k - Math.Max(1, (int)(k * climb))), k - 1);
    }

    /// <summary>
    /// 試合の後の席: ランキング戦に勝てば相手の席（<paramref name="opponentSeat"/>）、タイトルに勝てば王者、王者が負ければ 1 位、ほかは動かない。
    /// </summary>
    public static int? SeatAfter(CampaignTier tier, int? seat, BoutResult result, int? opponentSeat)
    {
        return (tier, result) switch
        {
            (CampaignTier.Ranking, BoutResult.Win) => opponentSeat ?? seat,
            (CampaignTier.Title, BoutResult.Win) => 0,
            (CampaignTier.Title, BoutResult.Loss) when seat == 0 => 1,
            _ => seat,
        };
    }
}
