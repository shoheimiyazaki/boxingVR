using Aigis.Render;
using System.Numerics;
using MiniRing.Characters;

namespace MiniRing.Desktop;

/// <summary>作成画面（ファイター作成）の描画。状態は <see cref="MenuState"/> のものを読むだけ。</summary>
internal sealed partial class MenuView
{
    /// <summary>頭の絵（殻が入れる。null なら枠だけ）。</summary>
    internal HeadPreviews? Heads { get; set; }

    private static readonly string[] MakerTabNames = ["基本", "顔のパーツ", "顔の寸法"];
    private static readonly string[] MakerButtonNames = ["おまかせ", "顔だけ", "名前だけ", "体だけ", "保存", "戻る"];

    private string MakerHint() => state.MakerEditing
        ? "文字を打つ   Backspace: 消す   Enter / Esc: 入力を終える"
        : "← →: 変える   ↑ ↓: 選ぶ   Enter: 決定   Q / E: タブ   Esc: 戻る";

    private void DrawMaker(List<UiShapeDraw> shapes, MenuCanvas canvas, PlateFn plate, FrameFn frame, LabelFn label)
    {
        if (state.MakerDraft is not { } draft) { return; }

        // タブ。
        for (var tab = 0; tab < MakerTabNames.Length; tab++)
        {
            var c = MakerLayout.TabCenter(tab);
            var on = (int)state.MakerTabNow == tab;
            plate(c.X, c.Y, MakerLayout.TabSize.X, MakerLayout.TabSize.Y, on ? new(0.16f, 0.50f, 0.72f, 1) : new(0.10f, 0.24f, 0.34f, 1), new(0.04f, 0.13f, 0.26f, 1), 4);
            frame(c.X, c.Y, MakerLayout.TabSize.X, MakerLayout.TabSize.Y, on ? Cyan : new(0.19f, 0.38f, 0.51f, 1), 2, 4);
            label(MakerTabNames[tab], c.X, c.Y - 8, 16, on ? Gold : Pale, TextAnchor.Center);
        }

        // 行（スクロールする）。
        var rows = state.MakerRows;
        var visible = Math.Min(MakerLayout.VisibleRows, rows.Count - state.MakerFirst);
        for (var vi = 0; vi < visible; vi++)
        {
            var row = rows[state.MakerFirst + vi];
            var c = MakerLayout.RowCenter(vi);
            var selected = !state.MakerOnButtons && state.MakerFirst + vi == state.MakerIndex;
            plate(c.X, c.Y, MakerLayout.RowSize.X, MakerLayout.RowSize.Y, selected ? new(0.16f, 0.50f, 0.72f, 1) : new(0.09f, 0.22f, 0.33f, 1), new(0.04f, 0.13f, 0.26f, 1), 3);
            if (selected) { frame(c.X, c.Y, MakerLayout.RowSize.X, MakerLayout.RowSize.Y, Cyan, 2, 3); }
            var ink = selected ? Gold : Pale;
            var left = c.X - (MakerLayout.RowSize.X / 2f);
            label(row.Label, left + 6, c.Y - 7, 14, ink, maxWidth: 124f);
            var value = state.MakerValueText(row);
            switch (row.Kind)
            {
                case MakerRowKind.Text:
                    var editing = selected && state.MakerEditing;
                    label(editing ? value + "_" : value, left + 134, c.Y - 7, 14, editing ? Cyan : ink, maxWidth: 180f);
                    break;
                case MakerRowKind.Choice:
                    DrawArrows(plate, label, vi, ink);
                    label(value, 237, c.Y - 7, 14, ink, TextAnchor.Center, maxWidth: 150f);
                    if (state.MakerSwatch(row) is { } swatch) { DrawSwatch(plate, frame, 306, c.Y, swatch); }
                    break;
                default:
                    DrawArrows(plate, label, vi, ink);
                    var barY = c.Y;
                    plate(MakerLayout.BarLeft + (MakerLayout.BarWidth / 2f), barY, MakerLayout.BarWidth, 6, new(0.03f, 0.08f, 0.15f, 1), new(0.03f, 0.08f, 0.15f, 1), 3);
                    var knobX = MakerLayout.BarLeft + (state.MakerFraction(row) * MakerLayout.BarWidth);
                    plate(knobX, barY, 8, 14, selected ? Gold : Cyan, selected ? Gold : new(0.14f, 0.56f, 0.8f, 1), 3);
                    if (state.MakerSwatch(row) is { } skin) { DrawSwatch(plate, frame, 306, c.Y, skin); }
                    else { label(value, 298, c.Y - 7, 14, ink, TextAnchor.Center, maxWidth: 36f); }
                    break;
            }
        }

        if (rows.Count > MakerLayout.VisibleRows)
        {
            label(state.MakerFirst > 0 ? "▲" : " ", 172, 126, 10, Dim, TextAnchor.Center);
            label(state.MakerFirst + MakerLayout.VisibleRows < rows.Count ? "▼" : " ", 172, 374, 10, Dim, TextAnchor.Center);
        }

        // 右: 頭の絵（正面・斜め）。
        var images = Heads?.Get(state.MakerRevision, state.MakerPreviewCharacter);
        for (var view = 0; view < 2; view++)
        {
            var c = MakerLayout.PreviewCenter(view);
            plate(c.X, c.Y, MakerLayout.PreviewSize.X, MakerLayout.PreviewSize.Y, new(0.12f, 0.30f, 0.42f, 1), new(0.05f, 0.14f, 0.26f, 1), 4);
            frame(c.X, c.Y, MakerLayout.PreviewSize.X, MakerLayout.PreviewSize.Y, new(0.19f, 0.38f, 0.51f, 1), 2, 4);
            if (images is not null && view < images.Count)
            {
                var image = images[view];
                var pixel = MathF.Min((MakerLayout.PreviewSize.Y - 8f) / image.Height, (MakerLayout.PreviewSize.X - 8f) / image.Width);
                DrawPortrait(shapes, canvas, image, c, pixel, blue: false, anchorBottom: false);
            }
            else
            {
                label("…", c.X, c.Y - 8, 14, Dim, TextAnchor.Center);
            }

            label(view == 0 ? "正面" : "斜め", c.X, c.Y - (MakerLayout.PreviewSize.Y / 2f) + 3, 12, Dim, TextAnchor.Center);
        }

        var shown = string.IsNullOrWhiteSpace(draft.HudName) ? draft.Name : draft.HudName;
        label($"{(string.IsNullOrWhiteSpace(shown) ? "（名前なし）" : shown)}   {draft.HeightCm} cm / {draft.WeightKg} kg", 487, 262, 15, Pale, TextAnchor.Center, maxWidth: 280f);
        var country = CharacterRoster.Countries.TryGetValue(draft.Country, out var info) ? info : null;
        if (country is not null) { MenuIcons.DrawFlag(shapes, canvas.At(352, 292), 12 * canvas.Scale, country.Flag); }
        label(country?.Name ?? "（国 未設定）", 362, 285, 14, Dim, maxWidth: state.MakerFor == MakerTarget.Roster ? 200f : 115f);

        if (state.MakerFor != MakerTarget.Roster)
        {
            var org = MenuState.WeightOrg;
            label($"{org.Id.ToUpperInvariant()} では {org.DivisionOf(draft.WeightKg)?.Name ?? "階級なし"}", 620, 285, 12, Dim, TextAnchor.Right, maxWidth: 150f);
        }

        // 右下: ボタン（上の 4 つは、ランダムで作り直す範囲）。
        label("ランダムで作る:", 340, 309, 12, Dim);
        for (var i = 0; i < MakerButtonNames.Length; i++)
        {
            var c = MakerLayout.ButtonCenter(i);
            var selected = state.MakerOnButtons && state.MakerButtonIndex == i;
            var primary = i == (int)MakerButton.Save;
            plate(c.X + 2, c.Y + 3, MakerLayout.ButtonSize.X, MakerLayout.ButtonSize.Y, Shadow, Shadow, 5);
            plate(c.X, c.Y, MakerLayout.ButtonSize.X, MakerLayout.ButtonSize.Y,
                selected ? new(0.18f, 0.54f, 0.78f, 1) : primary ? new(0.14f, 0.42f, 0.30f, 1) : new(0.10f, 0.28f, 0.40f, 1), new(0.04f, 0.13f, 0.26f, 1), 5);
            frame(c.X, c.Y, MakerLayout.ButtonSize.X, MakerLayout.ButtonSize.Y, selected ? Cyan : new(0.19f, 0.38f, 0.51f, 1), 2, 5);
            label(primary && state.MakerFor != MakerTarget.Roster ? "決める" : MakerButtonNames[i], c.X, c.Y - 7, 14, selected ? Gold : Pale, TextAnchor.Center, maxWidth: 82f);
        }
    }

    private static void DrawArrows(PlateFn plate, LabelFn label, int visibleIndex, Vector4 ink)
    {
        _ = plate;
        label("◀", MakerLayout.Arrow(visibleIndex, -1).X, MakerLayout.Arrow(visibleIndex, -1).Y - 6, 12, ink, TextAnchor.Center);
        label("▶", MakerLayout.Arrow(visibleIndex, 1).X, MakerLayout.Arrow(visibleIndex, 1).Y - 6, 12, ink, TextAnchor.Center);
    }

    private static void DrawSwatch(PlateFn plate, FrameFn frame, float x, float y, Vector3 color)
    {
        var c = new Vector4(color.X, color.Y, color.Z, 1f);
        plate(x, y, 18, 12, c, c, 2);
        frame(x, y, 18, 12, Pale, 1, 2);
    }
}
