using MiniRing.Voxels;

namespace MiniRing.Attire;

/// <summary>
/// 選手の服 1 着（描画だけ。docs/CLOTHING.md）: 体に沿う布（<see cref="ClothCover"/>: 体のボクセルの外側の布の殻）と、揺れる布（<see cref="Panels"/>: 荒い板をつないだ布、<see cref="ClothPanel"/>）。
/// 服は強さ・重さ・当たりを変えない。体のセルが壊れた所・刃が通った所で裂け、血を吸う。
/// 色と柄の決めは会場の人の服と同じ <see cref="Voxels.Clothes"/>。
/// </summary>
public sealed record Costume
{
    public string Name { get; init; } = "";

    /// <summary>色と小物。</summary>
    public Clothes Clothes { get; init; } = new();

    /// <summary>袖の長さ（0 = 袖なし、1 = 肘まで、2 = 手首まで）。負なら上は着ない。</summary>
    public float Sleeve { get; init; } = 2f;

    /// <summary>ズボンの長さ（0 = 腰だけ、1 = 膝まで、2 = 足首まで）。</summary>
    public float Leg { get; init; } = 2f;

    /// <summary>素足か（靴のセルを、着る人の肌の色に染める。<see cref="Voxels.Clothes.Shoes"/> は使わない）。</summary>
    public bool Barefoot { get; init; }

    /// <summary>上・下の布の厚み [セル]。0 は体の表を染めるだけ（ぴったりした布）。</summary>
    public int TopThick { get; init; } = 1;

    public int LegThick { get; init; } = 1;

    /// <summary>上をいつも体に沿うボクセルの殻で作るか（<see cref="BoxingGame.AllCloth"/> の撮影でも布（PBD）にしない。ぴったりした T シャツ）。</summary>
    public bool VoxelTop { get; init; }

    /// <summary>たすきの色（肩の前から脇の下を通り、背中で交わる揺れる帯 <see cref="TasukiCloth"/>。上が裸でも掛ける）。席ごとの色は <see cref="Wardrobe.For"/> が入れる。</summary>
    public string? Tasuki { get; init; }

    /// <summary>胴・腕・すねに巻く横の帯の色（作業着の反射材・ジャージの線）。</summary>
    public string? Bands { get; init; }

    public Hat? Hat { get; init; }

    public IReadOnlyList<PanelSpec> Panels { get; init; } = [];

    /// <summary>
    /// コーナーの色 <paramref name="color"/> に染めた同じ服: 上に着る物（いちばん外の 1 枚。上が裸ならズボン・袴）と、それと同じ色の揺れる布、帯、かぶり物。
    /// 服の形と、ほかの色は残る（引いた画面でも、どちらの選手か一目で分かるように）。
    /// </summary>
    public Costume InCorner(string color)
    {
        var bare = Sleeve < 0f;
        var main = bare ? Clothes.Trousers : Clothes.Jacket ?? Clothes.Vest ?? Clothes.Shirt;
        return this with
        {
            Clothes = Clothes with
            {
                Trousers = bare ? color : Clothes.Trousers,
                Jacket = !bare && Clothes.Jacket is not null ? color : Clothes.Jacket,
                Vest = !bare && Clothes.Jacket is null && Clothes.Vest is not null ? color : Clothes.Vest,
                Shirt = !bare && Clothes.Jacket is null && Clothes.Vest is null ? color : Clothes.Shirt,
                Belt = Clothes.Belt is null || bare ? Clothes.Belt : color,
            },
            Bands = Bands is null ? null : color,
            Hat = Hat is null ? null : Hat with { Color = color },
            Panels = [.. Panels.Select(p => string.Equals(p.Color, main, StringComparison.OrdinalIgnoreCase) || (bare && p.Part == BodyPartKind.Pelvis) ? p with { Color = color } : p)],
        };
    }

    internal Costume Validated(string where)
    {
        if (Clothes is null || Panels is null || Panels.Any(p => p is null))
        {
            throw new ArgumentException($"{where}: Clothes・Panels に null は書けません。");
        }

        _ = Clothes.Validate();
        if (!(Sleeve is >= -1f and <= 2f && Leg is >= 0f and <= 2f && TopThick is >= 0 and <= 2 && LegThick is >= 0 and <= 2))
        {
            throw new ArgumentException($"{where}: Sleeve は −1〜2、Leg は 0〜2、TopThick・LegThick は 0〜2 です。");
        }

        foreach (var color in new[] { Bands, Tasuki, Hat?.Color }.Concat(Panels.SelectMany(p => new[] { p.Color, p.Hem })))
        {
            _ = color is null ? default : Clothes.Rgb(color);
        }

        if (Hat is { } hat && !(hat.Thick is >= 1 and <= 4 && hat.Brim is >= 0 and <= 16 && float.IsFinite(hat.Front) && float.IsFinite(hat.Back)))
        {
            throw new ArgumentException($"{where}: Hat の Thick は 1〜4、Brim は 0〜16 です。");
        }

        foreach (var p in Panels)
        {
            if (!(p.Length is > 0f and <= 2f && p.To > p.From && p.To - p.From <= 360f && p.Y is >= -1f and <= 1f && float.IsFinite(p.Flare) && p.Off is >= 0f and <= 0.3f && p.Cell is >= 0.02f and <= 0.2f))
            {
                throw new ArgumentException($"{where}: 揺れる布は Length 0〜2 m、From < To（360° まで）、Y −1〜1、Off 0〜0.3 m、Cell 0.02〜0.2 m です。");
            }
        }

        return this;
    }
}

/// <summary>頭に被る物（頭の箱の −1〜1 の高さで、前は <see cref="Front"/>・後ろは <see cref="Back"/> から上を覆う）。</summary>
/// <param name="Color">色。</param>
/// <param name="Front">前の縁の高さ。</param>
/// <param name="Back">後ろの縁の高さ。</param>
/// <param name="Thick">厚み [顔の層のセル]。</param>
/// <param name="Brim">前のつばの長さ [セル]。</param>
public sealed record Hat(string Color, float Front = 0.45f, float Back = 0.1f, int Thick = 2, int Brim = 0);

/// <summary>
/// 揺れる布 1 枚: 部位のまわりの帯（<see cref="From"/>〜<see cref="To"/>、0° が前・90° が +X）に上の端を留め、下へ垂らす。
/// 腕の部位では、腕の下の線（長さ方向の −1〜1 を From〜To の角の代わりに使わず、全長）に留める袂（たもと）になる。
/// </summary>
/// <param name="Part">留める部位（腕は左右の両方）。</param>
/// <param name="Length">長さ [m]。</param>
/// <param name="Color">色。</param>
/// <param name="Y">留める高さ（部位の箱の −1〜1）。</param>
/// <param name="From">帯の始めの角 [°]。</param>
/// <param name="To">帯の終わりの角 [°]。</param>
/// <param name="Flare">下へ 1 m で外へ広がる長さ [m]。</param>
/// <param name="Off">体の表からの離れ [m]。</param>
/// <param name="Hem">裾の色（無ければ同じ色）。</param>
/// <param name="Cell">板の一辺 [m]。</param>
public sealed record PanelSpec(BodyPartKind Part, float Length, string Color, float Y = 0f, float From = -180f, float To = 180f, float Flare = 0.1f, float Off = 0.02f, string? Hem = null, float Cell = 0.055f);
