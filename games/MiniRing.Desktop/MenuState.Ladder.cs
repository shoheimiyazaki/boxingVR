using MiniRing.Arena;
using MiniRing.Arena.Campaign;
using MiniRing.Characters;

namespace MiniRing.Desktop;

/// <summary>
/// ランキング挑戦（docs/RANKING.md）のページ: 挑戦者を選ぶ → 団体を選ぶ → 順位表（挑める席の相手を選んで試合）。試合はボット対ボットの観戦で、
/// 勝てば相手の席に座る。判定は <see cref="RankingClimb"/>、戦績のファイルは殻（<see cref="MatchMenu"/>）が扱う。
/// </summary>
internal sealed partial class MenuState
{
    /// <summary>一度に見せる行の数（挑戦者の一覧・順位表）。</summary>
    public const int LadderVisible = 11;

    private static readonly HashSet<string> BuiltInIds = CharacterRoster.All.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);

    /// <summary>挑戦者の戦績を読む口（殻が入れる。無ければ全員 0 戦）。読めなければ理由を返し、その挑戦者では始めない（黙って 0 戦に戻さない）。</summary>
    public Func<FighterCharacter, (CampaignCareer Career, string? Problem)> CareerOf { get; set; } = _ => (CampaignCareer.Empty, null);

    /// <summary>挑戦者になれる人: ユーザーのファイターが先、あとは名簿。</summary>
    public IReadOnlyList<FighterCharacter> Challengers => [.. Roster.OrderBy(c => BuiltInIds.Contains(c.Id))];

    public int ChallengerIndex { get; private set; }
    public int ChallengerFirst { get; private set; }

    /// <summary>選んでいる挑戦者と、その戦績（団体・順位表のページ）。</summary>
    public CampaignBoxer? Challenger { get; private set; }

    public int LadderOrgIndex { get; private set; }
    public Organization LadderOrg => Organizations[LadderOrgIndex];

    /// <summary>団体（部門）ごとの挑戦の表（出られない団体は理由）。並びは <see cref="Organizations"/>。</summary>
    public IReadOnlyList<(RankingClimb? Climb, string? Reason)> Climbs { get; private set; } = [];

    /// <summary>今見ている順位表。</summary>
    public RankingClimb? Ladder => Climbs.Count > LadderOrgIndex ? Climbs[LadderOrgIndex].Climb : null;

    public int LadderIndex { get; private set; }
    public int LadderFirst { get; private set; }

    /// <summary>戦績を読み直して、順位表のカーソルを挑める一番近い席へ置く（ページに入ったとき・試合の後）。読めなければ何も変えずに理由を返す。</summary>
    public string? RefreshLadder()
    {
        if (Challenger is not { } old) { return null; }
        var (career, problem) = CareerOf(old.Character);
        if (problem is not null) { return problem; }
        Challenger = new CampaignBoxer(old.Character, career);
        Climbs = [.. Organizations.Select(o => RankingClimb.Of(o, Challenger))];
        if (Ladder is not { } ladder) { return null; }
        LadderIndex = Math.Max(0, ladder.Rows.ToList().FindLastIndex(r => r.Open));
        LadderFirst = Math.Clamp(LadderIndex - (LadderVisible / 2), 0, Math.Max(0, ladder.Rows.Count - LadderVisible));
        return null;
    }

    private MenuOutcome ApplyChallenger(MenuInput input)
    {
        input = CornerBack(input);
        if (input.Cancel)
        {
            Page = MenuPage.Top;
            return new(Cue: MenuCue.Confirm);
        }

        var (index, first, confirm) = MoveInList(input, ChallengerIndex, ChallengerFirst, Roster.Count, page: 0);
        var moved = index != ChallengerIndex;
        (ChallengerIndex, ChallengerFirst) = (index, first);
        if (!confirm) { return new(Cue: moved ? MenuCue.Move : MenuCue.None); }
        Challenger = new CampaignBoxer(Challengers[index], CampaignCareer.Empty);
        if (RefreshLadder() is { } broken) { return new(Cue: MenuCue.Move, Notice: broken); }
        Page = MenuPage.LadderOrg;
        return new(Cue: MenuCue.Confirm);
    }

    private MenuOutcome ApplyLadderOrg(MenuInput input)
    {
        input = CornerBack(input);
        if (input.Cancel)
        {
            Page = MenuPage.Challenger;
            return new(Cue: MenuCue.Confirm);
        }

        var old = LadderOrgIndex;
        var confirm = input.Confirm;
        if (Hit(input, Organizations.Count, CampaignLayout.OrgCenter, _ => CampaignLayout.OrgSize) is { } hit)
        {
            LadderOrgIndex = hit;
            confirm |= input.Click;
        }

        LadderOrgIndex = Wrap(LadderOrgIndex + (input.Scroll != 0 ? Math.Sign(input.Scroll) : input.Y), Organizations.Count);
        if (!confirm) { return new(Cue: LadderOrgIndex != old ? MenuCue.Move : MenuCue.None); }
        if (Ladder is null) { return new(Cue: MenuCue.Move, Notice: Climbs[LadderOrgIndex].Reason); }
        if (RefreshLadder() is { } broken) { return new(Cue: MenuCue.Move, Notice: broken); }
        Page = MenuPage.Ladder;
        return new(Cue: MenuCue.Confirm);
    }

    private MenuOutcome ApplyLadder(MenuInput input)
    {
        input = CornerBack(input);
        if (input.Cancel || Ladder is not { } ladder || Challenger is not { } challenger)
        {
            Page = MenuPage.LadderOrg;
            return new(Cue: MenuCue.Confirm);
        }

        var (index, first, confirm) = MoveInList(input, LadderIndex, LadderFirst, ladder.Rows.Count, page: 10);
        var moved = index != LadderIndex;
        (LadderIndex, LadderFirst) = (index, first);
        if (!confirm) { return new(Cue: moved ? MenuCue.Move : MenuCue.None); }
        if (ladder.Enter(index) is not { Entry: { } entry })
        {
            return new(Cue: MenuCue.Move, Notice: ladder.Enter(index).Reason);
        }

        var weapon = entry.Weapons[0]; // 団体が渡す武器なら、その武器
        var match = new MatchSelection(MatchMode.Spectate, challenger.Character, entry.Opponent, Settings.Referee, Competition.Event(ladder.Org.In(ladder.Division)))
        {
            Campaign = new CampaignTicket(challenger.Id, entry, weapon, Climb: true),
        };
        return new(MenuAction.StartMatch, match, Cue: MenuCue.Confirm);
    }

    /// <summary>長い一覧のカーソル: 指す・押す、ホイールと上下で 1 行（端で反対へ回る）、左右で <paramref name="page"/> 行（端で止まる）。</summary>
    private static (int Index, int First, bool Confirm) MoveInList(MenuInput input, int index, int first, int count, int page)
    {
        var confirm = input.Confirm;
        var pointed = false;
        if (input.Scroll == 0 && input.Pointer is { } point
            && MenuLayout.HitCenters(point, Math.Min(LadderVisible, count - first), MenuLayout.CampaignRowCenter, MenuLayout.CampaignRowSize) is { } hit)
        {
            (index, pointed) = (first + hit, true);
            confirm |= input.Click;
        }

        index = Wrap(index + (input.Scroll != 0 ? Math.Sign(input.Scroll) : input.Y), count);
        index = Math.Clamp(index + (input.X * page), 0, count - 1);
        // 見えている端の 2 行手前から送る（指しているときは動かさない）。
        return (index, pointed ? first : Math.Clamp(Math.Clamp(first, index - LadderVisible + 3, index - 2), 0, Math.Max(0, count - LadderVisible)), confirm);
    }
}
