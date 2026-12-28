using System.Globalization;
using System.Numerics;
using MiniRing.Arena.Campaign;
using MiniRing.Characters;
using MiniRing.Weapons;

namespace MiniRing.Desktop;

/// <summary>
/// キャンペーンのボクサーの画面の配置（設計の画面 640 × 464）。描画と指す位置の判定が同じ値を使う。
/// 1 画面の選べる項目は 6 つ以下（2026-11-26 UI の作り直し: 21 の大会を 1 つの一覧に並べていたのが分かりにくかった）。
/// </summary>
internal static class CampaignLayout
{
    /// <summary>試合を選ぶ表: 行 = 団体（部門）、列 = 段（新人戦 → ランキング戦 → タイトル）。</summary>
    public static readonly Vector2 CellSize = new(114f, 27f);
    public static Vector2 CellCenter(int row, int tier) => new(311f + (tier * 119f), 163f + (row * 30f));

    /// <summary>表の列の見出しの高さ（文字の上）。</summary>
    public const float ColumnHeadY = 130f;

    /// <summary>選んでいる試合の中身の板と、その中の「試合を始める」。</summary>
    public static readonly Vector2 DetailCenter = new(320f, 328f);
    public static readonly Vector2 DetailSize = new(584f, 50f);
    public static readonly Vector2 StartCenter = new(546f, 328f);
    public static readonly Vector2 StartSize = new(120f, 38f);

    /// <summary>下の小さな札（作り変える・体重を変える・消す・戻る）。</summary>
    public static readonly Vector2 HomeButtonSize = new(138f, 24f);
    public static Vector2 HomeButtonCenter(int index) => new(98f + (index * 148f), 371f);

    /// <summary>ランキング挑戦の団体の札（団体 × 部門で 5 つ）。</summary>
    public static readonly Vector2 OrgSize = new(584f, 40f);
    public static Vector2 OrgCenter(int index) => new(320f, 122f + (index * 45f));

    /// <summary>
    /// 減量・増量（2026-11-26 マウス向け）: 左上に今の体と目標の体の全身の絵、その下に目標体重のスライダー（行 0）、−5 / −1 / +1 / +5 kg、
    /// 決める（行 1）・戻る（行 2）。右の板に数字と、押すとその階級へ合わせる階級の表。
    /// </summary>
    public static readonly Vector2 PreviewSize = new(132f, 150f);
    public static Vector2 PreviewCenter(int index) => new(96f + (index * 140f), 170f);

    /// <summary>スライダー（行 0）の当たりの範囲と、溝の左右の端・高さ。</summary>
    public static readonly Vector2 SliderCenter = new(166f, 270f);
    public static readonly Vector2 SliderSize = new(276f, 40f);
    public const float SliderLeft = 50f;
    public const float SliderRight = 282f;
    public const float SliderY = 280f;

    /// <summary>スライダーの位置 <paramref name="x"/> の体重（作れる範囲 [<paramref name="lo"/>, <paramref name="hi"/>] の整数 kg）。</summary>
    public static int SliderKg(float x, int lo, int hi) =>
        lo + (int)MathF.Round(Math.Clamp((x - SliderLeft) / (SliderRight - SliderLeft), 0f, 1f) * (hi - lo));

    /// <summary>体重 <paramref name="kg"/> のスライダーの位置。</summary>
    public static float SliderX(int kg, int lo, int hi) => hi > lo ? SliderLeft + ((SliderRight - SliderLeft) * (kg - lo) / (hi - lo)) : SliderLeft;

    /// <summary>−5 / −1 / +1 / +5 kg のボタン。</summary>
    public static readonly IReadOnlyList<int> WeightSteps = [-5, -1, 1, 5];
    public static readonly Vector2 StepSize = new(58f, 26f);
    public static Vector2 StepCenter(int index) => new(67f + (index * 66f), 314f);

    /// <summary>行 0 = スライダー、1 = 決める、2 = 戻る。</summary>
    public static Vector2 WeightRowCenter(int index) => index == 0 ? SliderCenter : new(100f + ((index - 1) * 134f), 354f);
    public static Vector2 WeightRowSize(int index) => index == 0 ? SliderSize : new(128f, 32f);

    /// <summary>右の板の階級の表の行（押すとその階級へ）。</summary>
    public static readonly Vector2 DivisionRowSize = new(284f, 20f);
    public static Vector2 DivisionRowCenter(int index) => new(462f, 254f + (index * 21f));
}

/// <summary>
/// キャンペーンのボクサーの画面:
/// <list type="number">
/// <item>試合を選ぶ（<see cref="MenuPage.Boxer"/>、2026-12-28 作り直し）: 団体 × 段の表が 1 枚。上下左右で選び、決定でその場で試合へ。下の板に相手・武器・出られない理由、
/// その下に 作り変える・体重・消す・戻る。前は 団体と大会 → 団体の道 → 本拠地へ戻って決定、と行き来していた。</item>
/// <item>減量・増量（<see cref="MenuPage.Weight"/>）: 目標体重と、その体重で入る階級。</item>
/// </list>
/// 試合の後は、前後の差から作った札（<see cref="CampaignCard"/>）を 1 枚ずつ見せ、Enter で次へ・最後で消える。
/// </summary>
internal sealed partial class MenuState
{
    // 試合を選ぶ画面のカーソル（表か、下の札）。
    public const int HomeBoard = 0;
    public const int HomeRemake = 1;
    public const int HomeWeight = 2;
    public const int HomeDelete = 3;
    public const int HomeBack = 4;
    public const int HomeRows = 5;

    /// <summary>段の数（表の列）。</summary>
    public const int Tiers = 3;

    /// <summary>カーソル（0 = 表、1 = 作り変える、2 = 体重、3 = 消す、4 = 戻る）。</summary>
    public int HomeIndex { get; private set; }

    /// <summary>表で選んでいる団体の行と段の列（下の札へ移っても残る）。</summary>
    public int BoardRow { get; private set; }
    public int BoardTier { get; private set; }

    /// <summary>減量・増量のカーソル（0 = 目標体重、1 = 決める、2 = 戻る）。</summary>
    public int WeightIndex { get; private set; }
    public const int WeightRows = 3;

    /// <summary>目標体重 [kg]（決めるで減量・増量）。</summary>
    public int TargetKg { get; private set; }

    /// <summary>消すの確かめ（もう一度決定で消す）。</summary>
    public bool ConfirmingDelete { get; private set; }

    private readonly Dictionary<string, int> _weaponChoice = new(StringComparer.Ordinal);

    /// <summary>大会ごとに選んでいる武器（<see cref="CampaignEntry.Weapons"/> の添字。大会ごとに選び直せる）。</summary>
    public WeaponKind? WeaponFor(CampaignEntry entry) => entry.Weapons[Math.Clamp(_weaponChoice.GetValueOrDefault(entry.Event.Id), 0, entry.Weapons.Count - 1)];

    /// <summary>全大会の見え方（出られるか・あと何で開くか）。</summary>
    public IReadOnlyList<CampaignStop> Stops { get; private set; } = [];

    /// <summary>選んでいる試合の武器を選び直せるか（武器が 2 つ以上: 板に ◀ ▶ が出る）。</summary>
    public bool WeaponChoosable => Selected?.Entry is { Weapons.Count: > 1 };

    /// <summary>表の 1 マス（自分の階級の、その団体・その段の大会。無ければ null）。</summary>
    public CampaignStop? StopAt(int row, int tier) =>
        Boxer is { } boxer ? CampaignPlan.Path(Stops, CampaignPlan.Orgs[row], boxer).FirstOrDefault(s => (int)s.Event.Tier == tier) : null;

    /// <summary>表で選んでいる大会。</summary>
    public CampaignStop? Selected => StopAt(BoardRow, BoardTier);

    /// <summary>表のカーソルを、おすすめの試合（<see cref="CampaignPlan.AutoNext"/>。無ければ左上）へ置く。</summary>
    private void SelectSuggested()
    {
        (HomeIndex, BoardRow, BoardTier) = (HomeBoard, 0, 0);
        if (CampaignPlan.AutoNext(Stops) is not { } next) { return; }
        for (var row = 0; row < CampaignPlan.Orgs.Count; row++)
        {
            if (StopAt(row, (int)next.Event.Tier)?.Event.Id == next.Event.Id) { (BoardRow, BoardTier) = (row, (int)next.Event.Tier); }
        }
    }

    /// <summary>試合の後に見せる札（先頭が今の札。Enter で次へ）。</summary>
    public IReadOnlyList<CampaignCard> Cards { get; private set; } = [];

    /// <summary>試合の後の札を並べる。カーソルはおすすめの試合へ（新しく開いた大会へ移る）。</summary>
    public void Celebrate(IReadOnlyList<CampaignCard> cards)
    {
        ArgumentNullException.ThrowIfNull(cards);
        Cards = Boxer is null ? [] : cards;
        SelectSuggested();
        if (Boxer is not null) { Page = MenuPage.Boxer; }
    }

    /// <summary>ボクサーの本拠地を開く。</summary>
    public void OpenBoxer(string id)
    {
        _boxerId = id;
        CampaignIndex = Math.Max(0, Boxers.ToList().FindIndex(b => b.Id == id));
        Page = MenuPage.Boxer;
        ConfirmingDelete = false;
        _weaponChoice.Clear(); // 武器の選びはボクサーごと
        Cards = [];
        RefreshStops();
        SelectSuggested();
    }

    private void RefreshStops()
    {
        if (Boxer is not { } boxer)
        {
            Stops = [];
            return;
        }

        TargetKg = boxer.WeightKg;
        Stops = CampaignPlan.Stops(boxer, Roster);
    }

    private static int? Hit(MenuInput input, int count, Func<int, Vector2> center, Func<int, Vector2> size)
    {
        if (input.Pointer is not { } point) { return null; }
        for (var i = 0; i < count; i++)
        {
            var delta = Vector2.Abs(point - center(i));
            var s = size(i);
            if (delta.X <= s.X / 2 && delta.Y <= s.Y / 2) { return i; }
        }

        return null;
    }

    // ── 試合の後の札
    private MenuOutcome ApplyCard(MenuInput input)
    {
        if (!(input.Confirm || input.Cancel || input.Click)) { return new(); }
        Cards = [.. Cards.Skip(1)];
        return new(Cue: MenuCue.Confirm);
    }

    // ── 本拠地
    private MenuOutcome ApplyBoxer(MenuInput input)
    {
        if (input.Cancel || Boxer is not { } boxer)
        {
            Page = MenuPage.Campaign;
            ConfirmingDelete = false;
            return new(Cue: MenuCue.Confirm);
        }

        var weaponArrow = WeaponChoosable && input.Pointer is { } at && (MouseLayout.Inside(at, MouseLayout.WeaponArrow(-1), MouseLayout.ArrowSize) || MouseLayout.Inside(at, MouseLayout.WeaponArrow(1), MouseLayout.ArrowSize));
        if (weaponArrow) { input = Arrows(input, MouseLayout.WeaponArrow, "weapon"); }
        var oldIndex = HomeIndex;
        var oldWeapons = _weaponChoice.ToDictionary(p => p.Key, p => p.Value);
        var oldCell = (BoardRow, BoardTier);
        var confirm = input.Confirm;
        var rows = CampaignPlan.Orgs.Count;
        if (Hit(input, HomeRows - 1, CampaignLayout.HomeButtonCenter, _ => CampaignLayout.HomeButtonSize) is { } button)
        {
            HomeIndex = button + 1;
            confirm |= input.Click;
        }

        // マウスは、押したマスを選ぶ（指しただけでは選ばない: 下の「試合を始める」へ動かす途中で選びが変わるため）。もう一度押すか、ボタンで始める。
        if (input.Click && Hit(input, rows * Tiers, i => CampaignLayout.CellCenter(i / Tiers, i % Tiers), _ => CampaignLayout.CellSize) is { } cell)
        {
            confirm |= HomeIndex == HomeBoard && oldCell == (cell / Tiers, cell % Tiers);
            (HomeIndex, BoardRow, BoardTier) = (HomeBoard, cell / Tiers, cell % Tiers);
        }

        if (input.Click && Hit(input, 1, _ => CampaignLayout.StartCenter, _ => CampaignLayout.StartSize) is not null)
        {
            HomeIndex = HomeBoard;
            confirm = true;
        }

        // 上下: 団体の行を送り、いちばん下の次は下の札。左右: 段（表の端で止まる）か、下の札を送る。武器は Q・E / 肩ボタン・ホイール・板の ◀ ▶。
        if (input.Y != 0)
        {
            var line = Wrap((HomeIndex == HomeBoard ? BoardRow : rows) + input.Y, rows + 1);
            HomeIndex = line == rows ? (HomeIndex == HomeBoard ? HomeRemake : HomeIndex) : HomeBoard;
            if (line < rows) { BoardRow = line; }
        }

        if (input.X != 0)
        {
            if (HomeIndex == HomeBoard && !weaponArrow) { BoardTier = Math.Clamp(BoardTier + input.X, 0, Tiers - 1); }
            else if (HomeIndex != HomeBoard && !weaponArrow) { HomeIndex = 1 + Wrap(HomeIndex - 1 + input.X, HomeRows - 1); }
        }

        var weaponStep = (weaponArrow ? input.X : 0) + input.Tab + Math.Sign(input.Scroll);
        if (weaponStep != 0 && Selected?.Entry is { } entry)
        {
            _weaponChoice[entry.Event.Id] = Wrap(_weaponChoice.GetValueOrDefault(entry.Event.Id) + weaponStep, entry.Weapons.Count);
        }

        if (HomeIndex != oldIndex) { ConfirmingDelete = false; }
        if (!confirm)
        {
            var moved = HomeIndex != oldIndex || (BoardRow, BoardTier) != oldCell || !oldWeapons.SequenceEqual(_weaponChoice);
            return new(Cue: moved ? MenuCue.Move : MenuCue.None);
        }

        switch (HomeIndex)
        {
            case HomeBoard:
                if (Selected?.Entry is not { } next)
                {
                    return new(Cue: MenuCue.Move, Notice: "この大会にはまだ出られません。緑のマスを選んでください。");
                }

                var weapon = WeaponFor(next);
                var red = boxer.Character with { Weapon = weapon };
                var match = new MatchSelection(MatchMode.Single, red, next.Opponent, Settings.Referee, Competition.Event(next.Event.Organization))
                {
                    Campaign = new CampaignTicket(boxer.Id, next, weapon),
                };
                return new(MenuAction.StartMatch, match, Cue: MenuCue.Confirm);
            case HomeRemake:
                EnterMaker(MakerTarget.Remake);
                return new(Cue: MenuCue.Confirm);
            case HomeWeight:
                Page = MenuPage.Weight;
                WeightIndex = 0;
                TargetKg = boxer.WeightKg;
                return new(Cue: MenuCue.Confirm);
            case HomeDelete:
                if (!ConfirmingDelete)
                {
                    ConfirmingDelete = true;
                    return new(Cue: MenuCue.Move, Notice: $"{boxer.Character.HudName} を消します。もう一度決定で消します（元に戻せません）。");
                }

                ConfirmingDelete = false;
                _boxerId = null;
                Page = MenuPage.Campaign;
                return new(MenuAction.Campaign, Cue: MenuCue.Confirm, Request: new CampaignRequest.Delete(boxer.Id));
            default:
                Page = MenuPage.Campaign;
                return new(Cue: MenuCue.Confirm);
        }
    }

    // ── 減量・増量
    private MenuOutcome ApplyWeight(MenuInput input)
    {
        if (input.Cancel || Boxer is not { } boxer)
        {
            Page = Boxer is null ? MenuPage.Campaign : MenuPage.Boxer;
            return new(Cue: MenuCue.Confirm);
        }

        var (oldIndex, oldKg) = (WeightIndex, TargetKg);
        var (lo, hi) = boxer.WeightRange;
        var confirm = input.Confirm;
        string? notice = null;
        if (input.Pointer is { } point)
        {
            // スライダー: 押した所から、放すまでドラッグで目標体重（作れる範囲の中）。
            if (input.Click && MouseLayout.Inside(point, CampaignLayout.SliderCenter, CampaignLayout.SliderSize)) { _dragging = true; }
            if (_dragging)
            {
                WeightIndex = 0;
                TargetKg = CampaignLayout.SliderKg(point.X, lo, hi);
            }

            // −5 / −1 / +1 / +5 kg（押しっぱなしで連続）。
            if (!_dragging && Hit(input, CampaignLayout.WeightSteps.Count, CampaignLayout.StepCenter, _ => CampaignLayout.StepSize) is { } step)
            {
                WeightIndex = 0;
                TargetKg = Math.Clamp(TargetKg + (CampaignLayout.WeightSteps[step] * Fire(input, $"kg{step}")), lo, hi);
            }

            // 階級の表の行: その階級へ入る一番近い体重（重い側からなら上限、軽い側からなら下限）。
            if (input.Click && Hit(input, WeightOrg.Divisions.Count, CampaignLayout.DivisionRowCenter, _ => CampaignLayout.DivisionRowSize) is { } row)
            {
                WeightIndex = 0;
                (TargetKg, notice) = IntoDivision(row, lo, hi);
            }

            if (Hit(input, WeightRows, CampaignLayout.WeightRowCenter, CampaignLayout.WeightRowSize) is { } hit)
            {
                WeightIndex = hit;
                confirm |= input.Click && hit != 0; // スライダーの行は押しても決めない（決めるのボタンで決める）
            }
        }

        WeightIndex = Wrap(WeightIndex + (input.Scroll != 0 ? Math.Sign(input.Scroll) : input.Y), WeightRows);
        if (WeightIndex == 0 && input.X != 0)
        {
            TargetKg = Math.Clamp(TargetKg + input.X, lo, hi);
        }

        if (!confirm) { return new(Cue: notice is not null || (WeightIndex, TargetKg) != (oldIndex, oldKg) ? MenuCue.Move : MenuCue.None, Notice: notice); }
        if (WeightIndex == 2)
        {
            Page = MenuPage.Boxer;
            return new(Cue: MenuCue.Confirm);
        }

        if (TargetKg == boxer.WeightKg)
        {
            return new(Cue: MenuCue.Move, Notice: "スライダー・ボタン・← → で目標の体重を決めてから決めます。");
        }

        Page = MenuPage.Boxer;
        return new(MenuAction.Campaign, Cue: MenuCue.Confirm, Request: new CampaignRequest.ChangeWeight(boxer.Id, TargetKg));
    }

    /// <summary>スライダーをドラッグしている間（押した所から放すまで）。</summary>
    private bool _dragging;

    /// <summary>減量・増量の画面の階級の表の団体（階級制の最初の団体 = IVF）。</summary>
    public static MiniRing.Arena.Organization WeightOrg => CampaignPlan.Orgs.First(o => o.HasWeightClasses);

    /// <summary>
    /// 階級の表の行 <paramref name="row"/> を押したときの目標体重: 今の目標より軽い階級ならその上限、重い階級ならその下限（一つ下の上限 + 1）。
    /// 作れる範囲 [<paramref name="lo"/>, <paramref name="hi"/>] で届かなければ、届く端と、届かないことの知らせ。
    /// </summary>
    private (int Kg, string? Notice) IntoDivision(int row, int lo, int hi)
    {
        var divisions = WeightOrg.Divisions;
        var division = divisions[row];
        var floor = row == 0 ? 0 : (divisions[row - 1].MaxWholeKg ?? 0) + 1;
        var ceiling = division.MaxWholeKg ?? int.MaxValue;
        var wanted = TargetKg > ceiling ? ceiling : TargetKg < floor ? floor : TargetKg;
        var kg = Math.Clamp(wanted, lo, hi);
        return WeightOrg.DivisionOf(kg) == division
            ? (kg, null)
            : (kg, string.Create(CultureInfo.InvariantCulture, $"この骨格では {division.Name}に届きません（作れる体重 {lo}〜{hi} kg）。"));
    }

    /// <summary>目標体重にしたときの体（画面の見込み: 計量・階級・力の変わり方。決めるまでファイルは変わらない）。</summary>
    public BodyBuild? TargetBuild => Boxer is { } boxer && TargetKg != boxer.WeightKg ? BodySizing.WithWeight(boxer.Character.Build, TargetKg) : null;

    /// <summary>目標体重での力の変わり方（筋肉の断面の比 − 1。変えなければ 0）。</summary>
    public float TargetPower => Boxer is { } boxer && TargetBuild is { } target ? (target.SectionRatio / boxer.Character.Build.SectionRatio) - 1f : 0f;
}
