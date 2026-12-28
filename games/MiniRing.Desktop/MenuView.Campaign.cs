using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Arena.Campaign;
using MiniRing.Characters;

namespace MiniRing.Desktop;

/// <summary>フリーバトル（誰が操るか）とキャンペーン（一覧・作る・ボクサー）のページの描画（2026-11-26）。</summary>
internal sealed partial class MenuView
{
    private static readonly string[] FreeLabels = ["シングルプレイ", "対戦", "観戦モード", "戻る"];
    private static readonly string[] FreeDetails = ["人 VS CPU", "人 VS 人", "CPU VS CPU", "最初の画面へ"];

    // ── フリーバトル
    private void DrawFree(List<UiShapeDraw> shapes, MenuCanvas canvas, PlateFn plate, FrameFn frame, LabelFn label)
    {
        for (var i = 0; i < MenuState.FreeRows; i++)
        {
            var c = MenuLayout.ModeRowCenter(i);
            var size = MenuLayout.ModeRowSize;
            var selected = i == state.FreeIndex;
            Row(plate, frame, c, size, selected);
            var ink = selected ? Gold : Pale;
            if (i < 3)
            {
                MenuIcons.Draw(shapes, canvas.At(c.X - 95, c.Y), 34 * canvas.Scale, (MenuIcon)i, ink, selected ? Cyan : Dim,
                    selected ? new(0.16f, 0.50f, 0.72f, 1) : new(0.10f, 0.28f, 0.40f, 1));
            }

            label(FreeLabels[i], c.X - 66, c.Y - 19, 19, ink);
            label(FreeDetails[i], c.X - 66, c.Y + 3, 13, selected ? Pale : Dim);
        }

        Panel(plate, frame);
        label("フリーバトル", 326, 124, 21, Gold);
        label("好きな選手どうしで 1 試合。", 326, 156, 14, Pale);
        label("練習試合（標準・各団体の決まり）か、", 326, 178, 14, Pale);
        label("団体の大会（出場の条件・計量）を選べます。", 326, 200, 14, Pale);
        label("戦績は残りません。", 326, 232, 14, Dim);
    }

    // ── キャンペーン: 一覧
    private void DrawCampaign(PlateFn plate, FrameFn frame, LabelFn label)
    {
        var rows = Math.Min(state.CampaignRows - state.CampaignFirst, MenuState.CampaignVisible + 2);
        for (var r = 0; r < rows; r++)
        {
            var i = state.CampaignFirst + r;
            var c = MenuLayout.CampaignRowCenter(r);
            var selected = i == state.CampaignIndex;
            Row(plate, frame, c, MenuLayout.CampaignRowSize, selected);
            var ink = selected ? Gold : Pale;
            var left = c.X - (MenuLayout.CampaignRowSize.X / 2) + 14;
            if (i < state.Boxers.Count)
            {
                var b = state.Boxers[i];
                label(b.Character.HudName, left, c.Y - 9, 15, ink);
                label(string.Create(CultureInfo.InvariantCulture, $"{b.WeightKg} kg  {b.Career.RecordText}"), c.X + 130, c.Y - 8, 13, selected ? Pale : Dim, TextAnchor.Right);
            }
            else
            {
                label(i == state.Boxers.Count ? "＋ 新しく作る" : "戻る", left, c.Y - 9, 15, ink);
            }
        }

        Panel(plate, frame);
        if (state.CampaignIndex < state.Boxers.Count)
        {
            DrawBoxerCard(state.Boxers[state.CampaignIndex], label);
        }
        else if (state.CampaignIndex == state.Boxers.Count)
        {
            label("新しいボクサー", 326, 124, 21, Gold);
            label("顔・名前・体はランダムで決まり、全部直せます。", 326, 156, 14, Pale);
            label("何人でも作れて、後からも作り変えられます。", 326, 178, 14, Pale);
            label("体重の階級と戦績で出られる大会が決まり、", 326, 210, 14, Pale);
            label("新人戦 → ランキング戦 → タイトルへ。", 326, 232, 14, Pale);
        }
        else
        {
            label("最初の画面へ戻ります", 326, 128, 17, Pale);
        }

        if (state.Boxers.Count == 0)
        {
            label("まだボクサーがいません", 326, 300, 14, Dim);
        }
    }

    private static void DrawBoxerCard(CampaignBoxer b, LabelFn label)
    {
        var c = b.Character;
        label(c.HudName, 326, 124, 21, Gold, maxWidth: 270);
        label(string.Create(CultureInfo.InvariantCulture, $"身長 {CharacterProfile.HeightOf(c.Build)} cm・計量 {b.WeightKg} kg"), 326, 156, 14, Pale);
        label($"教科書 {c.StyleName}・{b.Career.RecordText}", 326, 178, 14, Pale);
        var y = 206f;
        foreach (var seat in b.Career.Seats)
        {
            label($"{seat.Org.ToUpperInvariant()} {seat.Division}: {CampaignLadder.SeatName(seat.Seat)}", 326, y, 13, Pale);
            y += 18f;
        }

        foreach (var bout in b.Career.Bouts.TakeLast(5).Reverse())
        {
            var word = bout.Result switch { BoutResult.Win => "○", BoutResult.Loss => "●", _ => "△" };
            label($"{word} {bout.Opponent}（{bout.Event}）", 326, y, 12, Dim);
            y += 16f;
        }
    }

    /// <summary>見込みの絵の置き場（同じ置き場の前の絵は、新しい絵ができるまで出しておく）。</summary>
    private enum PreviewSlot { WeightNow, WeightTarget, Opponent }

    /// <summary>値が止まってから絵を作るまでの間 [s]（スライダーを動かしている間に重い構築を積まない）。</summary>
    private const double PreviewSettleSeconds = 0.15;

    private readonly Dictionary<PreviewSlot, (string Key, double Since)> _wanted = [];
    private readonly Dictionary<PreviewSlot, CharacterPortrait> _shown = [];

    /// <summary>
    /// 置き場 <paramref name="slot"/> の絵: 鍵 <paramref name="key"/> の絵ができていればそれ、まだなら前の絵（<paramref name="stale"/> = true）。
    /// 鍵が <see cref="PreviewSettleSeconds"/> 変わらなかったら作り始める。
    /// </summary>
    private CharacterPortrait? Preview(PreviewSlot slot, string key, Func<FighterCharacter> make, out bool stale)
    {
        var now = Clock();
        if (!_wanted.TryGetValue(slot, out var wanted) || wanted.Key != key) { _wanted[slot] = wanted = (key, now); }
        var ready = previews.Ready(key);
        if (ready is null && (previews.Synchronous || now - wanted.Since >= PreviewSettleSeconds)) { ready = previews.Get(key, make); }
        stale = ready is null;
        if (ready is not null) { _shown[slot] = ready; }
        return ready ?? _shown.GetValueOrDefault(slot);
    }

    /// <summary>
    /// 全身の絵の枠: 足元をそろえ、背の高さ <paramref name="heightMeters"/> [m] が枠に収まる縮尺で描く（同じ骨格の 2 枚は同じ縮尺: 太さの違いがそのまま見える）。
    /// </summary>
    private static void BodyBox(List<UiShapeDraw> shapes, MenuCanvas canvas, PlateFn plate, FrameFn frame, LabelFn label,
        Vector2 center, Vector2 size, CharacterPortrait? portrait, bool stale, float heightMeters, string caption, Vector4 ink)
    {
        plate(center.X, center.Y, size.X, size.Y, new(0.08f, 0.22f, 0.32f, 1), new(0.03f, 0.10f, 0.20f, 1), 6);
        frame(center.X, center.Y, size.X, size.Y, new(0.19f, 0.38f, 0.51f, 1), 1.5f, 6);
        var top = center.Y - (size.Y / 2);
        label(caption, center.X - (size.X / 2) + 6, top + 4, 14, ink, maxWidth: size.X - 12);
        var feetY = top + size.Y - 8f;
        plate(center.X, feetY + 1, size.X * 0.6f, 5, Shadow, Shadow, 3); // 足元の影
        if (portrait is { Body: var body })
        {
            var pixelsPerMeter = (size.Y - 30f) / MathF.Max(0.5f, heightMeters * 1.06f);
            var pixel = MathF.Min(body.PixelMeters * pixelsPerMeter, (size.X - 8f) / body.Width);
            DrawPortrait(shapes, canvas, body, new Vector2(center.X, feetY), pixel, blue: false, anchorBottom: true);
        }

        if (portrait is null || stale)
        {
            label("…", center.X + (size.X / 2) - 8, top + 4, 14, Dim, TextAnchor.Right); // 作っている間
        }
    }

    /// <summary>左右で変える値の ◀ ▶（クリック・押しっぱなしで変わる）。</summary>
    private void ArrowButtons(PlateFn plate, FrameFn frame, LabelFn label, Func<int, Vector2> at, bool active)
    {
        var size = MouseLayout.ArrowSize;
        foreach (var side in new[] { -1, 1 })
        {
            var c = at(side);
            var lit = state.IsHovered(c, size);
            plate(c.X, c.Y, size.X, size.Y, lit ? new(0.30f, 0.70f, 0.95f, 1) : active ? new(0.22f, 0.60f, 0.85f, 1) : new(0.12f, 0.30f, 0.42f, 1), new(0.04f, 0.13f, 0.26f, 1), 4);
            frame(c.X, c.Y, size.X, size.Y, lit || active ? Cyan : new(0.19f, 0.38f, 0.51f, 1), 1.2f, 4);
            label(side < 0 ? "◀" : "▶", c.X, c.Y - 8, 14, lit || active ? Gold : Pale, TextAnchor.Center, shadow: false);
        }
    }

    /// <summary>行の戻るが無いページ（キャラ選択・リプレイ）の、左上の隅の「戻る」。</summary>
    private void CornerBack(PlateFn plate, FrameFn frame, LabelFn label)
    {
        var c = MouseLayout.CornerBackCenter;
        var size = MouseLayout.CornerBackSize;
        var lit = state.IsHovered(c, size);
        plate(c.X, c.Y, size.X, size.Y, lit ? SelectedTop : new(0.12f, 0.30f, 0.42f, 1), new(0.04f, 0.13f, 0.26f, 1), 5);
        frame(c.X, c.Y, size.X, size.Y, lit ? Cyan : new(0.19f, 0.38f, 0.51f, 1), 1.2f, 5);
        label("◀ 戻る", c.X, c.Y - 8, 14, lit ? Gold : Pale, TextAnchor.Center, shadow: false);
    }

    /// <summary>右の説明の板の文字が使える右端（設計の座標。板の右の縁 612 から内側へ 8）。</summary>
    private const float PanelRight = 604f;

    private static void Row(PlateFn plate, FrameFn frame, Vector2 c, Vector2 size, bool selected)
    {
        plate(c.X + 3, c.Y + 2, size.X, size.Y, Shadow, Shadow, 4);
        plate(c.X, c.Y, size.X, size.Y, selected ? new(0.16f, 0.50f, 0.72f, 1) : new(0.10f, 0.28f, 0.40f, 1), new(0.04f, 0.13f, 0.26f, 1), 4);
        frame(c.X, c.Y, size.X, size.Y, selected ? Cyan : new(0.19f, 0.38f, 0.51f, 1), selected ? 2f : 1.2f, 4);
        if (selected) { plate(c.X - (size.X / 2) + 5, c.Y, 4, size.Y - 8, Gold, Gold, 2); }
    }

    /// <summary>右の説明の板（x = 312〜612）。</summary>
    private static void Panel(PlateFn plate, FrameFn frame)
    {
        plate(462, 238, 300, 284, new(0.08f, 0.22f, 0.32f, 1), new(0.03f, 0.10f, 0.20f, 1), 6);
        frame(462, 238, 300, 284, new(0.19f, 0.38f, 0.51f, 1), 1.5f, 6);
    }
}
