using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Arena.Campaign;
using MiniRing.Arena.Ranking;
using MiniRing.Characters;

namespace MiniRing.Desktop;

/// <summary>ランキング挑戦のページの描画（挑戦者の一覧・団体・順位表）。右の板に、カーソルの人の全身（試合の体のボクセル）と体・技・装備を出す。</summary>
internal sealed partial class MenuView
{
    private static readonly Vector2 FighterBoxCenter = new(544f, 206f);
    private static readonly Vector2 FighterBoxSize = new(124f, 204f);

    // ── 挑戦者を選ぶ
    private void DrawChallenger(List<UiShapeDraw> shapes, MenuCanvas canvas, PlateFn plate, FrameFn frame, LabelFn label)
    {
        var people = state.Challengers;
        for (var r = 0; r < Math.Min(MenuState.LadderVisible, people.Count - state.ChallengerFirst); r++)
        {
            var i = state.ChallengerFirst + r;
            ListRow(canvas, plate, frame, label, r, i == state.ChallengerIndex, "", people[i], i == state.ChallengerIndex ? Gold : Pale);
        }

        Panel(plate, frame);
        var focused = people[state.ChallengerIndex];
        FighterCard(shapes, canvas, plate, frame, label, focused, portraits.TryGet(state.Roster.ToList().IndexOf(focused)));
        var y = 318f;
        foreach (var line in new[] { "育てたファイターが先頭に並びます。", "試合はボットが自分で戦います（観戦）。" })
        {
            label(line, 326, y, 13, Dim, maxWidth: PanelRight - 326);
            y += 18f;
        }
    }

    // ── 団体を選ぶ
    private void DrawLadderOrg(PlateFn plate, FrameFn frame, LabelFn label)
    {
        if (state.Challenger is not { } challenger) { return; }
        for (var i = 0; i < state.Organizations.Count; i++)
        {
            var org = state.Organizations[i];
            var (climb, reason) = state.Climbs[i];
            var c = CampaignLayout.OrgCenter(i);
            var selected = i == state.LadderOrgIndex;
            var accent = org.Colors.Accent with { W = 1f };
            Box(plate, frame, c, CampaignLayout.OrgSize, selected, accent with { W = 0.6f }, dim: climb is null);
            label(org.LogoText, 44, c.Y - 16, 28, selected ? Gold : climb is null ? Locked : accent);
            label(org.Section is { } section ? $"{section.Name}　{org.Name}" : org.Name, 140, c.Y - 18, 13, Dim, maxWidth: 456);
            var text = climb is null ? reason!
                : $"{climb.Division.Name}・{climb.Rows.Count - 1} 人・今の席 {CampaignLadder.SeatName(climb.Seat)}・挑めるのは {climb.OpenText}";
            label(text, 140, c.Y + 1, 14, climb is null ? Locked : selected ? Gold : Pale, maxWidth: 456);
        }

        label($"{challenger.Character.Name}　{challenger.Career.RecordText}", 320, 344, 16, Pale, TextAnchor.Center, maxWidth: 580);
    }

    // ── 順位表
    private void DrawLadder(List<UiShapeDraw> shapes, MenuCanvas canvas, PlateFn plate, FrameFn frame, LabelFn label)
    {
        if (state.Ladder is not { } ladder || state.Challenger is not { } challenger) { return; }
        for (var r = 0; r < Math.Min(MenuState.LadderVisible, ladder.Rows.Count - state.LadderFirst); r++)
        {
            var i = state.LadderFirst + r;
            var row = ladder.Rows[i];
            var who = row.Challenger ? challenger.Character : RankedPool.Find(row.Id);
            var selected = i == state.LadderIndex;
            var ink = row.Challenger ? Cyan : selected ? Gold : row.Open ? Green : Dim;
            ListRow(canvas, plate, frame, label, r, selected, row.Seat is null ? "圏外" : CampaignLadder.SeatName(row.Seat), who, ink);
        }

        Panel(plate, frame);
        var focus = ladder.Rows[state.LadderIndex];
        if ((focus.Challenger ? challenger.Character : RankedPool.Find(focus.Id)) is { } fighter)
        {
            var portrait = Preview(PreviewSlot.Opponent, $"ladder:{fighter.Id}", () => fighter, out var stale);
            FighterCard(shapes, canvas, plate, frame, label, fighter, stale ? null : portrait);
        }

        label(focus.Challenger ? "あなたの挑戦者" : focus.Open ? "Enter で挑戦" : "まだ挑めない", 326, 318, 15, focus.Challenger ? Cyan : focus.Open ? Green : Locked);
        label($"席 {CampaignLadder.SeatName(ladder.Seat)}・挑めるのは {ladder.OpenText}", 326, 338, 13, Pale, maxWidth: PanelRight - 326);
        label(challenger.Career.RecordText, 326, 356, 13, Dim);
    }

    private static void ListRow(MenuCanvas canvas, PlateFn plate, FrameFn frame, LabelFn label, int row, bool selected, string seat, FighterCharacter? who, Vector4 ink)
    {
        var c = MenuLayout.CampaignRowCenter(row);
        Row(plate, frame, c, MenuLayout.CampaignRowSize, selected);
        var left = c.X - (MenuLayout.CampaignRowSize.X / 2) + 14;
        var right = c.X + (MenuLayout.CampaignRowSize.X / 2) - 8;
        if (seat.Length > 0)
        {
            label(seat, left + 44, c.Y - 9, 15, ink, TextAnchor.Right);
            left += 54;
        }

        if (who is null)
        {
            label("空位", left, c.Y - 9, 15, ink);
            return;
        }

        // フルネームが入らない人だけ、画面の短い名前にする（同じ短い名前の人が何人もいるので、入るならフルネーム）。
        var width = right - left;
        var fits = MenuText.Fit(who.Name, 15 * canvas.Scale, width * canvas.Scale).Text == who.Name;
        label(fits ? who.Name : who.HudName, left, c.Y - 9, 15, ink, maxWidth: width);
    }

    /// <summary>右の板の人の札: 名前・国・体・技・装備と全身。</summary>
    private void FighterCard(List<UiShapeDraw> shapes, MenuCanvas canvas, PlateFn plate, FrameFn frame, LabelFn label, FighterCharacter who, CharacterPortrait? portrait)
    {
        const float Width = 150f;
        var y = 106f;
        foreach (var line in MenuText.WrapName(who.Name, Width * canvas.Scale, 16 * canvas.Scale))
        {
            label(line, 326, y, 16, Gold);
            y += 18f;
        }

        y += 6f;
        string[] facts =
        [
            who.Country.Name,
            string.Create(CultureInfo.InvariantCulture, $"身長 {CharacterProfile.HeightOf(who.Build)} cm"),
            string.Create(CultureInfo.InvariantCulture, $"体重 {CharacterProfile.WeightOf(who.Build)} kg"),
            $"流儀 {who.StyleName}",
            $"装備 {who.EquipmentName}",
        ];
        foreach (var part in facts.SelectMany(f => MenuText.Wrap(f, Width * canvas.Scale, 14 * canvas.Scale)))
        {
            label(part, 326, y, 14, Pale);
            y += 18f;
        }

        // 一言（ランキングの選手は癖と攻略のヒント。Orgs/ranking/quirks.json）。
        y += 4f;
        foreach (var part in MenuText.Wrap(who.Tagline, Width * canvas.Scale, 11 * canvas.Scale))
        {
            label(part, 326, y, 11, Gold);
            y += 14f;
        }

        BodyBox(shapes, canvas, plate, frame, label, FighterBoxCenter, FighterBoxSize, portrait, portrait is null, MathF.Max(RosterTallestMeters, portrait?.HeightMeters ?? 0f), "", Pale);
    }
}
