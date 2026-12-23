using System.Text.Json;
using System.Text.Json.Nodes;
using MiniRing.Characters;

namespace MiniRing.Arena.Campaign;

/// <summary>順位表の 1 行（<paramref name="Seat"/> = 画面の席。0 = 王者、1.. = 順位、null = ランキング外の挑戦者）。</summary>
/// <param name="Id">選手の id（王座が空位の行は空文字）。</param>
/// <param name="Seat">挑戦者を差し込んで数えた席。</param>
/// <param name="Challenger">挑戦者の行か。</param>
/// <param name="Open">今、挑めるか。</param>
internal sealed record ClimbRow(string Id, int? Seat, bool Challenger, bool Open);

/// <summary>
/// ランキング挑戦（docs/RANKING.md）: 鍛えたファイターが、団体の記録（<see cref="OrgStandings"/>）の 100 位から王者まで勝ち抜く。
/// 挑める席・勝った後の席はキャンペーンのランキング戦と同じ式（<see cref="CampaignLadder.Reach"/>・<see cref="CampaignLadder.SeatAfter"/>）で、
/// 違うのは、新人戦の戦績を問わないことと、届く範囲から相手を自分で選ぶことだけ。
/// 挑戦者が記録の選手でもある（名簿の選手で挑む）ときは、記録から本人を抜いて、ランキング外から始める。
/// </summary>
internal sealed class RankingClimb
{
    private readonly CampaignBoxer _boxer;
    private readonly IReadOnlyList<string> _others; // 先頭 = 王者（空位は空文字）、k 番目 = k 位（挑戦者を除く）

    private RankingClimb(Organization org, OrgDivision division, CampaignBoxer boxer, IReadOnlyList<string> others)
    {
        (Org, Division, _boxer, _others) = (org, division, boxer, others);
        Seat = boxer.Career.SeatIn(org.Id, division.Id) is { } s ? Math.Min(s, others.Count) : null;
        var climb = Event(CampaignTier.Ranking).Climb;
        // 王者は 1 位（前の王者）を迎え、1 位は王者に挑み（空位なら 2 位との王座決定戦）、ほかは届く範囲の席に挑む。
        Open = Seat switch
        {
            0 => (1, 1),
            1 => others[0].Length > 0 ? (0, 0) : (2, 2),
            _ => CampaignLadder.Reach(Seat, others.Count - 1, climb) ?? (0, 0),
        };
        var rows = others.Select(id => (Id: id, Me: false)).ToList();
        rows.Insert(Seat ?? rows.Count, (boxer.Id, true));
        if (Seat == 0 && others[0].Length == 0) { rows.RemoveAt(1); } // 空位の王座に座った
        Rows = [.. rows.Select((r, i) => new ClimbRow(r.Id, r.Me ? Seat : i, r.Me, !r.Me && i >= Open.Best && i <= Open.Worst))];
    }

    public Organization Org { get; }
    public OrgDivision Division { get; }

    /// <summary>挑戦者の席（0 = 王者、null = ランキング外）。</summary>
    public int? Seat { get; }

    /// <summary>今挑める席の範囲（上・下。画面の席）。</summary>
    public (int Best, int Worst) Open { get; }

    /// <summary>王者から下への順位表（挑戦者を差し込んだ物）。挑戦者がランキング外なら最後の行。</summary>
    public IReadOnlyList<ClimbRow> Rows { get; }

    /// <summary>挑戦の表。出場の条件に合わない・相手がいないときは null と理由。</summary>
    public static (RankingClimb? Climb, string? Reason) Of(Organization org, CampaignBoxer boxer, OrgStandings? standings = null)
    {
        ArgumentNullException.ThrowIfNull(org);
        ArgumentNullException.ThrowIfNull(boxer);
        if (OrgBouts.Ineligible(org, boxer.Character) is { } why) { return (null, why); }
        var division = OrgBouts.DivisionOf(org, boxer.Character)!; // 出られる = 階級・部門がある
        var stand = (standings ?? OrgStandings.Of(org)).For(division);
        if (stand.Ranking.All(id => id == boxer.Id)) { return (null, $"{division.Name}に相手がいません（順位がまだありません）。"); }
        // 空位の王座は席として残す（1 位の人を王者に見せない）。記録の王者が本人なら、1 位の人が王者の席に上がる。
        var others = stand.Ranking.Prepend(stand.Champion ?? "").Where(id => id != boxer.Id).ToList();
        return (new RankingClimb(org, division, boxer, others), null);
    }

    /// <summary>行 <paramref name="row"/> の相手との組み合わせ（挑めない席・読めない選手なら null と理由）。</summary>
    public (CampaignEntry? Entry, string? Reason) Enter(int row)
    {
        var org = Org.In(Division);
        var target = Rows[row];
        if (target.Challenger) { return (null, "あなたの席です。"); }
        if (!target.Open) { return (null, $"まだ挑めません（今挑めるのは {OpenText}）。"); }
        if (Ranking.RankedPool.Find(target.Id) is not { } opponent) { return (null, $"選手 {target.Id} が見つかりません。"); }
        if (OrgBouts.Ineligible(org, opponent) is { } why) { return (null, why); }
        var tier = Seat is 0 or 1 ? CampaignTier.Title : CampaignTier.Ranking;
        return (new CampaignEntry(Event(tier), Division, opponent, [org.Entry.Issue ?? _boxer.Character.Weapon], target.Seat), null);
    }

    /// <summary>この団体・階級のランキング戦の大会の id（続けて勝てなかった数を戦績から数える: <see cref="CampaignCareer.SetbacksIn"/>）。</summary>
    public string RankingEventId => Event(CampaignTier.Ranking).Id;

    /// <summary>挑める席の言い方（「王者」「56〜74 位」）。</summary>
    public string OpenText => Open.Best == Open.Worst ? CampaignLadder.SeatName(Open.Best) : $"{Open.Best}〜{Open.Worst} 位";

    private CampaignEvent Event(CampaignTier tier) => CampaignEvents.All.First(e => e.Org == Org.Id && e.Division == Division && e.Tier == tier);
}

/// <summary>
/// ランキング挑戦の戦績の置き場（挑戦者 1 人 1 ファイル <c>&lt;id&gt;.json</c>、中身は戦績だけ）。体と教育はファイターのファイルから毎回読むので、
/// 試合と試合の間に鍛え直せば、次の試合から新しい教育で出る。
/// </summary>
internal sealed class ClimbStore(string directory)
{
    public string Directory { get; } = directory ?? throw new ArgumentNullException(nameof(directory));

    /// <summary>既定の置き場 <c>%LOCALAPPDATA%\MiniRing\ladder</c>（キャンペーンと同じ根）。</summary>
    public static string DefaultDirectory(string fallback) => CampaignStore.DefaultDirectory(fallback, "ladder");

    /// <summary>1 人の戦績（まだ無ければ空。今は無い部門の席は本籍へ移す: <see cref="CampaignCareer.Placed"/>）。壊れていれば、ファイル名を書いた例外（黙って 0 勝に戻さない）。</summary>
    public CampaignCareer Load(FighterCharacter fighter)
    {
        ArgumentNullException.ThrowIfNull(fighter);
        var path = PathOf(fighter.Id);
        if (!File.Exists(path)) { return CampaignCareer.Empty; }
        try
        {
            return CampaignStore.ParseCareer(JsonNode.Parse(File.ReadAllText(path))).Placed(fighter);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"ランキング挑戦の戦績 {path} が読めません: {ex.Message}", ex);
        }
    }

    public void Save(string id, CampaignCareer career)
    {
        ArgumentNullException.ThrowIfNull(career);
        System.IO.Directory.CreateDirectory(Directory);
        var path = PathOf(id);
        File.WriteAllText(path + ".tmp", CharacterFile.Format(CampaignStore.CareerNode(career).AsObject()));
        File.Move(path + ".tmp", path, overwrite: true);
    }

    private string PathOf(string id) => string.IsNullOrWhiteSpace(id) || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || id.Contains("..", StringComparison.Ordinal)
        ? throw new ArgumentException($"ファイターの id '{id}' はファイル名に使えません。", nameof(id))
        : Path.Combine(Directory, id + ".json");
}
