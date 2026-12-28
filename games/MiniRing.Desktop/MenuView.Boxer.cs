using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Arena;
using MiniRing.Arena.Campaign;
using MiniRing.Characters;

namespace MiniRing.Desktop;

/// <summary>
/// キャンペーンのボクサーの画面の描画（2026-11-26 UI の作り直し）: 試合を選ぶ表・減量・増量と、試合の後の札（解放・席・王座・勝敗）。
/// 文字は DotGothic16 の 1 倍（16 px）以上。札の動きは描画の時計だけで、試合の計算に入らない。
/// </summary>
internal sealed partial class MenuView
{
    private static readonly Vector4 Green = new(0.45f, 0.95f, 0.55f, 1f);
    private static readonly Vector4 Locked = new(0.40f, 0.48f, 0.54f, 1f);
    private static readonly Vector4 CardBlue = new(0.10f, 0.28f, 0.40f, 1);
    private static readonly Vector4 CardDeep = new(0.04f, 0.13f, 0.26f, 1);
    private static readonly Vector4 Edge = new(0.19f, 0.38f, 0.51f, 1);
    private static readonly Vector4 SelectedTop = new(0.16f, 0.50f, 0.72f, 1);

    private static readonly Stopwatch Watch = Stopwatch.StartNew();

    /// <summary>描画の時計 [s]（札の動きだけに使う）。</summary>
    public Func<double> Clock { get; set; } = () => Watch.Elapsed.TotalSeconds;

    private CampaignCard? _shownCard;
    private double _shownAt;

    /// <summary>今の札を見せ始めてからの時間 [s]。</summary>
    private float CardAge(CampaignCard card)
    {
        var now = Clock();
        if (!ReferenceEquals(card, _shownCard))
        {
            _shownCard = card;
            _shownAt = now;
        }

        return (float)Math.Max(0, now - _shownAt);
    }

    private static void Box(PlateFn plate, FrameFn frame, Vector2 c, Vector2 size, bool selected, Vector4? edge = null, bool dim = false)
    {
        plate(c.X + 3, c.Y + 3, size.X, size.Y, Shadow, Shadow, 6);
        var top = selected ? SelectedTop : dim ? new(0.07f, 0.15f, 0.21f, 1) : CardBlue;
        plate(c.X, c.Y, size.X, size.Y, top, CardDeep, 6);
        frame(c.X, c.Y, size.X, size.Y, selected ? Cyan : edge ?? Edge, selected ? 2.5f : 1.5f, 6);
        if (selected) { plate(c.X - (size.X / 2) + 6, c.Y, 5, size.Y - 12, Gold, Gold, 2); }
    }

    private static string Seat(int? seat) => seat == 0 ? "王者" : CampaignLadder.SeatName(seat);

    // ── 試合を選ぶ（団体 × 段の表）
    private void DrawHome(MenuCanvas canvas, PlateFn plate, FrameFn frame, LabelFn label)
    {
        if (state.Boxer is not { } boxer) { return; }
        var career = boxer.Career;

        // 上の 1 行: 名前・体重・戦績。
        plate(320, 111, 584, 30, new(0.08f, 0.22f, 0.32f, 1), new(0.03f, 0.10f, 0.20f, 1), 5);
        frame(320, 111, 584, 30, Edge, 1.2f, 5);
        label(boxer.Character.HudName, 40, 103, 14, Gold, maxWidth: 190);
        label(Invariant($"{boxer.WeightKg} kg   {career.Wins}勝 {career.Losses}敗 {career.Draws}分"), 236, 103, 14, Pale);
        var recent = string.Concat(career.Bouts.TakeLast(8).Select(b => b.Result switch { BoutResult.Win => "○", BoutResult.Loss => "●", _ => "△" }));
        label(recent.Length > 0 ? $"直近 {recent}" : "まだ試合をしていません", 600, 103, 14, Dim, TextAnchor.Right);

        // 列の見出し。
        for (var tier = 0; tier < MenuState.Tiers; tier++)
        {
            var x = CampaignLayout.CellCenter(0, tier).X;
            label(CampaignPlan.TierName((CampaignTier)tier), x, CampaignLayout.ColumnHeadY, 14, Pale, TextAnchor.Center);
            if (tier > 0) { label("▶", x - 59.5f, CampaignLayout.ColumnHeadY, 14, Dim, TextAnchor.Center); }
        }

        var suggested = CampaignPlan.AutoNext(state.Stops)?.Event.Id;
        for (var row = 0; row < CampaignPlan.Orgs.Count; row++)
        {
            var org = CampaignPlan.Orgs[row];
            var division = CampaignPlan.DivisionFor(org, boxer);
            var seat = career.SeatIn(org.Id, division.Id);
            var y = CampaignLayout.CellCenter(row, 0).Y;
            var active = state.HomeIndex == MenuState.HomeBoard && state.BoardRow == row;
            label(org.LogoText, 32, y - 8, 14, org.Colors.Accent with { W = 1f }, maxWidth: 50);
            label(division.Name, 84, y - 8, 14, active ? Gold : Pale, maxWidth: 106);
            label(seat is null ? "圏外" : Seat(seat), 249, y - 8, 14, seat is null ? Dim : Gold, TextAnchor.Right, maxWidth: 58);
            for (var tier = 0; tier < MenuState.Tiers; tier++)
            {
                if (state.StopAt(row, tier) is not { } stop) { continue; }
                var c = CampaignLayout.CellCenter(row, tier);
                var size = CampaignLayout.CellSize;
                var chosen = state.BoardRow == row && state.BoardTier == tier;
                var top = stop.Open ? new Vector4(0.16f, 0.48f, 0.27f, 1) : new(0.09f, 0.15f, 0.21f, 1);
                plate(c.X, c.Y, size.X, size.Y, chosen ? top * new Vector4(1.35f, 1.35f, 1.35f, 1f) : top, stop.Open ? new(0.06f, 0.26f, 0.13f, 1) : new(0.05f, 0.09f, 0.14f, 1), 4);
                var lit = chosen ? (active ? Gold : Pale) : state.IsHovered(c, size) ? Cyan : stop.Open ? Green : Locked;
                frame(c.X, c.Y, size.X, size.Y, lit, chosen ? 2.5f : 1.2f, 4);
                label(CellText(stop, suggested), c.X, c.Y - 8, 14, chosen ? Gold : stop.Open ? Pale : Dim, TextAnchor.Center, maxWidth: size.X - 8);
            }
        }

        DrawSelected(canvas, plate, frame, label);

        string[] names = ["作り変える", "体重を変える", state.ConfirmingDelete ? "もう一度で消す" : "消す", "戻る"];
        for (var i = 0; i < names.Length; i++)
        {
            var bc = CampaignLayout.HomeButtonCenter(i);
            var selected = state.HomeIndex == i + 1;
            Box(plate, frame, bc, CampaignLayout.HomeButtonSize, selected);
            label(names[i], bc.X + 3, bc.Y - 8, 14, selected ? Gold : Pale, TextAnchor.Center);
        }
    }

    /// <summary>マスの言葉: 出られる（おすすめには ★）か、あと何で開くか。</summary>
    private static string CellText(CampaignStop stop, string? suggested) => stop.Gate.Kind switch
    {
        CampaignGateKind.Open => stop.Event.Id == suggested ? "★ 出られる" : "出られる",
        CampaignGateKind.Wins => Invariant($"あと {stop.Gate.Need - stop.Gate.Have} 勝"),
        CampaignGateKind.Seat => Invariant($"{stop.Gate.Need} 位で挑戦"),
        CampaignGateKind.Graduated => "卒業",
        _ => "出られない",
    };

    /// <summary>選んでいる試合の板: 大会・相手・武器と「試合を始める」、出られなければ理由。</summary>
    private void DrawSelected(MenuCanvas canvas, PlateFn plate, FrameFn frame, LabelFn label)
    {
        var (center, size) = (CampaignLayout.DetailCenter, CampaignLayout.DetailSize);
        plate(center.X, center.Y, size.X, size.Y, new(0.08f, 0.22f, 0.32f, 1), new(0.03f, 0.10f, 0.20f, 1), 6);
        frame(center.X, center.Y, size.X, size.Y, Edge, 1.5f, 6);
        if (state.Selected is not { } stop) { return; }
        var top = center.Y - (size.Y / 2);
        if (stop.Entry is not { } entry)
        {
            var y = top + 7;
            foreach (var line in MenuText.Wrap($"{stop.Event.Name}: {stop.Gate.Reason ?? CampaignPlan.GateText(stop)}", 560 * canvas.Scale, 14 * canvas.Scale).Take(2))
            {
                label(line, 40, y, 14, Pale);
                y += 21f;
            }

            return;
        }

        var opponent = entry.Opponent;
        label(stop.Event.Name, 40, top + 7, 14, Gold, maxWidth: 436);
        label(Invariant($"相手 {opponent.HudName}（{OrgBouts.WeightOf(opponent)} kg）"), 40, top + 29, 14, Pale, maxWidth: 262);
        var weapon = state.WeaponFor(entry) is { } w ? FighterCharacter.WeaponLabel(w) : "素手";
        var (left, right) = (MouseLayout.WeaponArrow(-1).X, MouseLayout.WeaponArrow(1).X);
        label(weapon, (left + right) / 2, MouseLayout.WeaponArrow(1).Y - 8, 14, Pale, TextAnchor.Center, maxWidth: right - left - MouseLayout.ArrowSize.X - 4);
        if (state.WeaponChoosable) { ArrowButtons(plate, frame, label, MouseLayout.WeaponArrow, false); }

        var (sc, ss) = (CampaignLayout.StartCenter, CampaignLayout.StartSize);
        var ready = state.HomeIndex == MenuState.HomeBoard || state.IsHovered(sc, ss);
        plate(sc.X, sc.Y, ss.X, ss.Y, ready ? new(0.95f, 0.62f, 0.16f, 1) : CardBlue, ready ? new(0.70f, 0.32f, 0.05f, 1) : CardDeep, 6);
        frame(sc.X, sc.Y, ss.X, ss.Y, state.IsHovered(sc, ss) ? Cyan : ready ? Gold : Edge, 2f, 6);
        label("試合開始", sc.X, sc.Y - 8, 14, Pale, TextAnchor.Center);
    }

    // ── 減量・増量（2026-11-26 マウス向け: 全身の絵 2 枚・スライダー・±kg・階級の表のボタン）
    private void DrawWeight(List<UiShapeDraw> shapes, MenuCanvas canvas, PlateFn plate, FrameFn frame, LabelFn label)
    {
        if (state.Boxer is not { } boxer) { return; }
        var character = boxer.Character;
        var target = state.TargetBuild is { } build ? CharacterProfile.WeightOf(build) : boxer.WeightKg;
        var changed = state.TargetBuild is not null;
        var (lo, hi) = boxer.WeightRange;

        // 左上: 今の体と目標の体（同じ骨格・同じ縮尺。筋肉の太さの違いがそのまま見える）。
        var nowPortrait = Preview(PreviewSlot.WeightNow, Invariant($"{boxer.Id}:{boxer.WeightKg}"), () => character, out var nowStale);
        var targetBuild = state.TargetBuild ?? character.Build;
        var targetPortrait = Preview(PreviewSlot.WeightTarget, Invariant($"{boxer.Id}:{target}"), () => character with { Build = targetBuild }, out var targetStale);
        var height = nowPortrait?.HeightMeters ?? targetPortrait?.HeightMeters ?? 1.8f;
        BodyBox(shapes, canvas, plate, frame, label, CampaignLayout.PreviewCenter(0), CampaignLayout.PreviewSize, nowPortrait, nowStale, height,
            Invariant($"今 {boxer.WeightKg} kg"), Pale);
        BodyBox(shapes, canvas, plate, frame, label, CampaignLayout.PreviewCenter(1), CampaignLayout.PreviewSize, targetPortrait, targetStale, height,
            Invariant($"目標 {target} kg"), changed ? Gold : Pale);

        // スライダー（行 0）: 溝・今の体重の印・つまみ。
        var sliderSelected = state.WeightIndex == 0;
        var slider = CampaignLayout.SliderCenter;
        var sliderSize = CampaignLayout.SliderSize;
        if (sliderSelected) { frame(slider.X, slider.Y, sliderSize.X, sliderSize.Y, Cyan, 1.5f, 6); }
        label("目標体重", CampaignLayout.SliderLeft - 4, slider.Y - 18, 14, sliderSelected ? Gold : Pale);
        label(Invariant($"{lo}〜{hi} kg"), CampaignLayout.SliderRight + 4, slider.Y - 18, 14, Dim, TextAnchor.Right);
        var trackW = CampaignLayout.SliderRight - CampaignLayout.SliderLeft;
        var trackX = (CampaignLayout.SliderLeft + CampaignLayout.SliderRight) / 2;
        plate(trackX, CampaignLayout.SliderY, trackW + 8, 8, new(0.02f, 0.06f, 0.12f, 1), new(0.02f, 0.06f, 0.12f, 1), 4);
        var nowX = CampaignLayout.SliderX(boxer.WeightKg, lo, hi);
        var knobX = CampaignLayout.SliderX(target, lo, hi);
        var (from, to) = (MathF.Min(nowX, knobX), MathF.Max(nowX, knobX));
        if (to > from) { plate((from + to) / 2, CampaignLayout.SliderY, to - from, 8, Gold with { W = 0.7f }, Gold with { W = 0.7f }, 4); }
        plate(nowX, CampaignLayout.SliderY, 3, 16, Pale, Pale, 1);
        plate(knobX, CampaignLayout.SliderY, 14, 20, sliderSelected ? Gold : Pale, sliderSelected ? new(0.85f, 0.55f, 0.15f, 1) : Dim, 4);
        frame(knobX, CampaignLayout.SliderY, 14, 20, Shadow, 1.2f, 4);

        // −5 / −1 / +1 / +5 kg（押しっぱなしで連続）。
        for (var i = 0; i < CampaignLayout.WeightSteps.Count; i++)
        {
            var c = CampaignLayout.StepCenter(i);
            var step = CampaignLayout.WeightSteps[i];
            var can = step < 0 ? target > lo : target < hi;
            var lit = can && state.IsHovered(c, CampaignLayout.StepSize);
            Box(plate, frame, c, CampaignLayout.StepSize, lit, dim: !can);
            label(Invariant($"{(step < 0 ? "−" : "+")}{Math.Abs(step)} kg"), c.X + (lit ? 3 : 0), c.Y - 8, 14, lit ? Gold : can ? Pale : Locked, TextAnchor.Center);
        }

        // 決める（行 1）・戻る（行 2）。
        string[] buttons = ["決める", "戻る"];
        for (var i = 1; i < MenuState.WeightRows; i++)
        {
            var c = CampaignLayout.WeightRowCenter(i);
            var selected = state.WeightIndex == i;
            Box(plate, frame, c, CampaignLayout.WeightRowSize(i), selected, dim: i == 1 && !changed);
            label(buttons[i - 1], c.X + 3, c.Y - 8, 14, selected ? Gold : i == 1 && !changed ? Locked : Pale, TextAnchor.Center);
        }

        // 右の板: 数字と、押すとその階級へ合わせる表。
        Panel(plate, frame);
        // 見出しは画面の上にある（板の中では繰り返さない）。32 px の行の下は 34 空ける。
        label("骨格はそのまま、筋肉の太さが変わる", 326, 104, 14, Dim, maxWidth: PanelRight - 326);
        label(Invariant($"{boxer.WeightKg} kg ▶ {target} kg"), 326, 124, 21, changed ? Gold : Pale, maxWidth: PanelRight - 326);
        label(Invariant($"力 {state.TargetPower:+0%;-0%;±0%}（筋肉の断面から）"), 326, 162, 14, state.TargetPower < 0 ? new(1f, 0.6f, 0.5f, 1) : changed ? Green : Pale, maxWidth: PanelRight - 326);
        label(Invariant($"身長 {CharacterProfile.HeightOf(character.Build)} cm・作れる {lo}〜{hi} kg"), 326, 186, 14, Pale, maxWidth: PanelRight - 326);
        var org = MenuState.WeightOrg;
        label($"{org.LogoText} の階級（押すとその階級へ）", 326, 224, 14, Dim, maxWidth: PanelRight - 326);
        var lower = 0f;
        for (var i = 0; i < org.Divisions.Count; i++)
        {
            var division = org.Divisions[i];
            var c = CampaignLayout.DivisionRowCenter(i);
            var size = CampaignLayout.DivisionRowSize;
            var now = org.DivisionOf(boxer.WeightKg) == division;
            var then = org.DivisionOf(target) == division;
            plate(c.X, c.Y, size.X, size.Y, then ? new(0.30f, 0.26f, 0.08f, 1) : CardBlue, then ? new(0.18f, 0.14f, 0.03f, 1) : CardDeep, 3);
            frame(c.X, c.Y, size.X, size.Y, state.IsHovered(c, size) ? Cyan : then ? Gold : Edge, state.IsHovered(c, size) ? 2f : 1f, 3);
            var range = division.LimitKg is { } limit ? Invariant($"〜{OrgDivision.KgText(limit)} kg") : Invariant($"{OrgDivision.KgText(lower)} kg 超");
            var left = c.X - (size.X / 2) + 6;
            label(then ? "▶" : now ? "・" : "", left, c.Y - 8, 14, then ? Gold : Pale, shadow: false);
            label(division.Name, left + 18, c.Y - 8, 14, then ? Gold : now ? Pale : Dim, shadow: false);
            label(range, c.X + (size.X / 2) - 6, c.Y - 8, 14, then ? Gold : Dim, TextAnchor.Right, shadow: false);
            lower = division.LimitKg ?? lower;
        }

        label("WVC・VFC は無差別級", 326, CampaignLayout.DivisionRowCenter(org.Divisions.Count).Y - 8, 14, Dim);
    }

    private static string Invariant(FormattableString value) => value.ToString(CultureInfo.InvariantCulture);

    // ── 試合の後の札
    private void DrawCard(PlateFn plate, FrameFn frame, LabelFn label)
    {
        if (state.Cards.Count == 0) { return; }
        var card = state.Cards[0];
        var t = CardAge(card);
        var appear = Math.Clamp(t / 0.25f, 0f, 1f);
        plate(320, 232, 640, 464, new(0f, 0.02f, 0.06f, 0.72f * appear), new(0f, 0.02f, 0.06f, 0.72f * appear));

        var (glow, deep) = card switch
        {
            CampaignCard.Result { Outcome: not BoutResult.Win } => (new Vector4(0.30f, 0.42f, 0.55f, 1), new Vector4(0.08f, 0.13f, 0.20f, 1)),
            CampaignCard.Title => (Gold, new Vector4(0.45f, 0.25f, 0.02f, 1)),
            _ => (Cyan, new Vector4(0.03f, 0.12f, 0.26f, 1)),
        };
        var calm = card is CampaignCard.Result { Outcome: not BoutResult.Win };
        const float W = 540f, H = 270f, Cx = 320f, Cy = 226f;
        plate(Cx + 4, Cy + 5, W, H, Shadow, Shadow, 10);
        plate(Cx, Cy, W, H, deep with { W = 1f } * new Vector4(1.4f, 1.4f, 1.4f, 1f), deep, 10);
        if (!calm)
        {
            // 光る帯（左から右へ流れる）と、脈打つ縁。
            var pulse = 0.5f + (0.5f * MathF.Sin(t * 5f));
            frame(Cx, Cy, W + 8 + (pulse * 6), H + 8 + (pulse * 6), glow with { W = 0.35f + (0.3f * pulse) }, 3f, 12);
            plate(Cx, Cy - 72, W - 24, 46, glow with { W = 0.20f }, glow with { W = 0.05f }, 6);
            // 光は 3 秒ごとに 1 回、左から右へ走る（枠の外では描かない）。
            var bandX = Cx - (W / 2) + 30 + (t % 3f * 600f);
            if (bandX < Cx + (W / 2) - 30) { plate(bandX, Cy, 40, H - 12, new(1f, 1f, 1f, 0.10f), new(1f, 1f, 1f, 0.02f), 4); }
        }

        frame(Cx, Cy, W, H, glow, 2.5f, 10);
        var pop = 1f + (0.25f * MathF.Max(0f, 1f - (t / 0.3f))); // 出だしに少し大きく
        switch (card)
        {
            case CampaignCard.Result r: DrawResult(r, t, pop, label); break;
            case CampaignCard.RankUp up: DrawRankUp(up, t, pop, plate, label); break;
            case CampaignCard.Title title: DrawTitle(title, t, pop, plate, frame, label); break;
            case CampaignCard.Unlocked unlocked: DrawUnlocked(unlocked, t, pop, plate, label); break;
        }

        var more = state.Cards.Count - 1;
        label(more > 0 ? $"Enter で次へ（あと {more}）" : "Enter で閉じる", Cx, Cy + (H / 2) - 26, 14, Dim, TextAnchor.Center);
    }

    private static void DrawResult(CampaignCard.Result r, float t, float pop, LabelFn label)
    {
        var (word, ink) = r.Outcome switch
        {
            BoutResult.Win => ("勝利！", Gold),
            BoutResult.Loss => ("敗戦", new Vector4(0.70f, 0.80f, 0.90f, 1)),
            _ => ("引き分け", Pale),
        };
        var how = r.Outcome switch
        {
            BoutResult.Win => r.Finish ? "倒して勝ち" : "判定で勝ち",
            BoutResult.Loss => r.Finish ? "倒されて負け" : "判定で負け",
            _ => "決着つかず",
        };
        label(word, 320, 112, r.Outcome == BoutResult.Win ? 41 * pop : 34, ink, TextAnchor.Center);
        label($"{r.EventName}・{how}", 320, 170, 14, Pale, TextAnchor.Center, maxWidth: 500);
        label($"相手 {r.Opponent}", 320, 192, 14, Dim, TextAnchor.Center, maxWidth: 500);
        static string Rec((int W, int L, int D) x) => string.Create(CultureInfo.InvariantCulture, $"{x.W}勝{x.L}敗{x.D}分");
        label(Rec(r.Before), 300, 222, 21, Dim, TextAnchor.Right);
        label("▶", 320, 222, 21, Dim, TextAnchor.Center);
        var lit = t > 0.4f && r.Outcome == BoutResult.Win && (int)(t * 4) % 2 == 0;
        label(Rec(r.After), 340, 222, 21, lit ? Gold : Pale);
        label($"次の目標  {r.NextGoal}", 320, 268, 14, Cyan, TextAnchor.Center, maxWidth: 500);
    }

    private static void DrawRankUp(CampaignCard.RankUp up, float t, float pop, PlateFn plate, LabelFn label)
    {
        label("ランキング上昇！", 320, 112, 34 * pop, Gold, TextAnchor.Center);
        // 数字が前の席から今の席へ動く（0.9 秒）。
        var from = up.From ?? (up.To + 3);
        var k = Math.Clamp((t - 0.3f) / 0.9f, 0f, 1f);
        var shown = (int)MathF.Round(from + ((up.To - from) * k));
        var start = up.From is null ? "圏外" : string.Create(CultureInfo.InvariantCulture, $"{up.From} 位");
        label(up.Where, 320, 162, 14, Pale, TextAnchor.Center);
        label(start, 250, 196, 28, Dim, TextAnchor.Right);
        label("▶", 290, 196, 28, Dim, TextAnchor.Center);
        label(k >= 1f || up.From is not null ? string.Create(CultureInfo.InvariantCulture, $"{shown} 位") : "…", 330, 196, 41, k >= 1f ? Gold : Pale);
        var rise = MathF.Sin(t * 6f) * 4f;
        label("▲", 470, 192 - rise, 41, Green, TextAnchor.Center);
        plate(320, 262, 360, 26, new(0.20f, 0.55f, 0.30f, 0.6f), new(0.08f, 0.30f, 0.14f, 0.6f), 4);
        label($"{up.Passed} を追い越した", 320, 254, 14, Pale, TextAnchor.Center, maxWidth: 340);
    }

    private static void DrawTitle(CampaignCard.Title title, float t, float pop, PlateFn plate, FrameFn frame, LabelFn label)
    {
        label(title.Defense ? "防衛成功！" : "新王者！", 320, 104, 41 * pop, Gold, TextAnchor.Center);
        // ベルト: 帯・左右の飾り板・中央の金の板（光が走る）。
        var shine = 0.5f + (0.5f * MathF.Sin(t * 4f));
        plate(320, 196, 420, 34, new(0.55f, 0.12f, 0.10f, 1), new(0.30f, 0.05f, 0.05f, 1), 6);
        frame(320, 196, 420, 34, Gold, 2f, 6);
        foreach (var side in new[] { -1f, 1f })
        {
            plate(320 + (side * 120), 196, 54, 46, new(0.95f, 0.80f, 0.35f, 1), new(0.60f, 0.40f, 0.08f, 1), 6);
            frame(320 + (side * 120), 196, 54, 46, new(1f, 0.95f, 0.70f, 1), 1.5f, 6);
        }

        plate(320, 196, 140, 80, new Vector4(1f, 0.88f, 0.45f, 1) * new Vector4(0.85f + (0.15f * shine), 0.85f + (0.15f * shine), 0.85f + (0.15f * shine), 1f), new(0.70f, 0.45f, 0.05f, 1), 10);
        frame(320, 196, 140, 80, new(1f, 0.97f, 0.80f, 1), 2.5f, 10);
        frame(320, 196, 120, 62, new(0.55f, 0.32f, 0.02f, 1), 1.5f, 8);
        label("★", 320, 170, 21, new(0.55f, 0.20f, 0.05f, 1), TextAnchor.Center, shadow: false);
        label("CHAMP", 320, 196, 14, new(0.40f, 0.18f, 0.02f, 1), TextAnchor.Center, shadow: false);
        label($"{title.Where} 王者", 320, 248, 21, Gold, TextAnchor.Center, maxWidth: 500);
        label(title.Defense ? $"挑戦者 {title.Defeated} を退けた" : $"王者 {title.Defeated} を破った", 320, 278, 14, Pale, TextAnchor.Center, maxWidth: 500);
    }

    private static void DrawUnlocked(CampaignCard.Unlocked unlocked, float t, float pop, PlateFn plate, LabelFn label)
    {
        var blink = (int)(t * 3) % 2 == 0;
        plate(320, 112, 120 * pop, 40 * pop, blink ? new(1f, 0.30f, 0.25f, 1) : new(0.85f, 0.20f, 0.18f, 1), new(0.55f, 0.08f, 0.08f, 1), 8);
        label("NEW!", 320, 98, 28 * pop, new(1f, 0.97f, 0.85f, 1), TextAnchor.Center);
        label("新しい大会に出られる！", 320, 146, 21, Gold, TextAnchor.Center, maxWidth: 500);
        var y = 200f;
        foreach (var ev in unlocked.Events.Take(3))
        {
            label($"{CampaignPlan.TierName(ev.Tier)}に挑戦できる！", 320, y, 17, Green, TextAnchor.Center, maxWidth: 500);
            label(ev.Name, 320, y + 20, 14, Pale, TextAnchor.Center, maxWidth: 500);
            y += 46f;
        }

        if (unlocked.Events.Count > 3) { label($"ほか {unlocked.Events.Count - 3} 大会", 320, y, 14, Dim, TextAnchor.Center); }
    }
}
