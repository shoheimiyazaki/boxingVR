using MiniRing.Arena.Campaign;
using MiniRing.Characters;
using MiniRing.Weapons;

namespace MiniRing.Desktop;

/// <summary>キャンペーンのボクサーの置き場への頼み（メニューの殻 <see cref="MatchMenu"/> が実行して、一覧を読み直して <see cref="MenuState.SetBoxers"/> で戻す）。</summary>
internal abstract record CampaignRequest
{
    /// <summary>新しいボクサーを作る。</summary>
    public sealed record Create(CharacterDraft Draft) : CampaignRequest;

    /// <summary>ボクサーを作り変える（顔・名前・体・教科書。戦績と教育は残る）。</summary>
    public sealed record Remake(string BoxerId, CharacterDraft Draft) : CampaignRequest;

    /// <summary>ボクサーを消す。</summary>
    public sealed record Delete(string BoxerId) : CampaignRequest;

    /// <summary>減量・増量（試合と試合の間）。</summary>
    public sealed record ChangeWeight(string BoxerId, int TargetKg) : CampaignRequest;
}

/// <summary>キャンペーンの試合の札: どのボクサーが、どの大会に、どの武器で出たか（試合の後に戦績へ書く）。<paramref name="Climb"/> はランキング挑戦の試合（戦績の置き場が違う: <see cref="ClimbStore"/>）。</summary>
internal sealed record CampaignTicket(string BoxerId, CampaignEntry Entry, WeaponKind? Weapon, bool Climb = false);

/// <summary>
/// キャンペーン（2026-11-26、docs/plans/CAMPAIGN_PLAN.md）のページ: ボクサーの一覧（何人でも）→ 作る（作成画面 <see cref="MenuPage.Maker"/> と同じ物: ランダムの顔・名前・体から手で直す）/ ボクサー（団体 × 段の表から試合を選ぶ・作り変える・目標体重・消す）。
/// 出られる大会・理由・相手は <see cref="CampaignLadder.Check"/>（体と団体のファイルと戦績から）。状態は純粋で、ファイルは殻が扱う。
/// </summary>
internal sealed partial class MenuState
{

    /// <summary>ボクサーの一覧（置き場から読んだ物。殻が <see cref="SetBoxers"/> で入れる）。</summary>
    public IReadOnlyList<CampaignBoxer> Boxers { get; private set; } = [];

    /// <summary>一覧の行（0..ボクサーの数−1 = ボクサー、次 = 新しく作る、最後 = 戻る）。</summary>
    public int CampaignIndex { get; private set; }

    /// <summary>一覧の見えている先頭の行。</summary>
    public int CampaignFirst { get; private set; }

    /// <summary>一覧で一度に見せる行の数。</summary>
    public const int CampaignVisible = 10;

    public int CampaignRows => Boxers.Count + 2;

    /// <summary>選んでいるボクサー（ボクサーのページ）。</summary>
    public CampaignBoxer? Boxer => _boxerId is { } id ? Boxers.FirstOrDefault(b => b.Id == id) : null;

    private string? _boxerId;

    /// <summary>作るときに選べる教科書（名簿にある流派、出てくる順）。</summary>
    public IReadOnlyList<string> Textbooks => _textbooks ??= [.. Roster.Select(c => c.StyleName).Prepend(Bots.BotCatalog.Champion.Name).Distinct(StringComparer.Ordinal)];

    private IReadOnlyList<string>? _textbooks;

    /// <summary>置き場から読み直した一覧を入れる（作った・消した・試合の後）。選んでいたボクサーが消えていれば一覧へ戻る。</summary>
    public void SetBoxers(IReadOnlyList<CampaignBoxer> boxers)
    {
        Boxers = boxers ?? throw new ArgumentNullException(nameof(boxers));
        CampaignIndex = Math.Clamp(CampaignIndex, 0, CampaignRows - 1);
        if (Page == MenuPage.Boxer && Boxer is null)
        {
            Page = MenuPage.Campaign;
        }

        if (Page is MenuPage.Weight && Boxer is null)
        {
            Page = MenuPage.Campaign;
        }

        RefreshStops();
    }

    private void EnterCampaign()
    {
        Page = MenuPage.Campaign;
        ConfirmingDelete = false;
    }

    private static int ListMove(int index, int rows, MenuInput input, Func<int, System.Numerics.Vector2> center, System.Numerics.Vector2 size, int first, ref bool confirm)
    {
        if (input.Pointer is { } point && MenuLayout.HitCenters(point, Math.Min(rows - first, CampaignVisible + 2), center, size) is { } hit)
        {
            index = first + hit;
            confirm |= input.Click;
        }

        var y = input.Scroll != 0 ? Math.Sign(input.Scroll) : input.Y;
        return Wrap(index + y, rows);
    }

    private MenuOutcome ApplyCampaign(MenuInput input)
    {
        if (input.Cancel)
        {
            Page = MenuPage.Top;
            return new(Cue: MenuCue.Confirm);
        }

        var old = CampaignIndex;
        var confirm = input.Confirm;
        CampaignIndex = ListMove(CampaignIndex, CampaignRows, input, MenuLayout.CampaignRowCenter, MenuLayout.CampaignRowSize, CampaignFirst, ref confirm);
        CampaignFirst = Math.Clamp(CampaignFirst, Math.Max(0, CampaignIndex - CampaignVisible + 1), CampaignIndex);
        if (!confirm)
        {
            return new(Cue: CampaignIndex != old ? MenuCue.Move : MenuCue.None);
        }

        if (CampaignIndex < Boxers.Count)
        {
            OpenBoxer(Boxers[CampaignIndex].Id);
        }
        else if (CampaignIndex == Boxers.Count)
        {
            EnterMaker(MakerTarget.NewBoxer);
        }
        else
        {
            Page = MenuPage.Top;
        }

        return new(Cue: MenuCue.Confirm);
    }
}
