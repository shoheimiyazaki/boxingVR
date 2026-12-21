namespace MiniRing.Venues;

/// <summary>
/// 床・地面・足場の材質（docs/plans/STAGES_PLAN.md §1「地面・物の違いは材質の値」）。落ちた体が床に当たったとき、止まるまでの間に
/// 床がどれだけ沈む（たわむ）か <paramref name="Give"/> [m] で、衝撃のエネルギーのうち体が受け持つ割合が決まる。
/// <para>
/// 体と床を直列のばねと見る: 同じ力 F がどちらにも掛かり、沈みは x = F / k、たまるエネルギーは F x / 2。体の受け持つ割合は
/// 体の沈み ÷（体の沈み ＋ 床の沈み）＝ <see cref="SurfaceMaterials.BodyGive"/> ÷（<see cref="SurfaceMaterials.BodyGive"/> ＋ <paramref name="Give"/>）
/// （<see cref="SurfaceMaterials.BodyShare"/>）。固いコンクリートはほぼ全部を体へ返し、たわむ防護ネットはほとんどを自分で受ける。
/// </para>
/// <para>
/// 近道（docs/DEBT.md「会場の部品」）: 物理の当たりは今も固い箱で、体は床の材質に依らず同じように止まる（ネットは伸びず、跳ね返さない）。
/// 材質が効くのは、止められたエネルギーのうち体を壊す分の割合だけ。
/// </para>
/// </summary>
/// <param name="Name">材質の名前（会場のファイルの <c>Material</c>）。</param>
/// <param name="Give">体ほどの重さが落ちて止まるまでに床が沈む距離 [m]。</param>
public sealed record SurfaceMaterial(string Name, float Give);

/// <summary>床の材質の表（<see cref="SurfaceMaterial"/>）。名前で引く。</summary>
public static class SurfaceMaterials
{
    /// <summary>
    /// 体の側の沈み [m]: 落ちた体が床に当たって止まるまでに、皮膚・脂肪・筋肉がつぶれる距離（骨の上の軟組織 2〜4 cm の真ん中）。
    /// </summary>
    public const float BodyGive = 0.03f;

    /// <summary>
    /// リングのキャンバス（詰め物の上の帆布と、その下の板のたわみ）: 7 cm。体の受け持つ割合が 0.03 ÷ 0.10 = 0.3 になり、
    /// 今までの手の値 <see cref="FighterTuning.CanvasCarveShare"/>（0.3、docs/GRAPPLING.md §9）と同じ。床の衝撃の潰し方はこの材質を基準に測る。
    /// </summary>
    public static SurfaceMaterial Canvas { get; } = new("canvas", 0.07f);

    /// <summary>打ったコンクリート（地上・床の版）: 0.5 mm（ほぼ沈まない）。</summary>
    public static SurfaceMaterial Concrete { get; } = new("concrete", 0.0005f);

    /// <summary>鉄骨・鋼の床板: 0.2 mm（コンクリートよりさらに固い）。</summary>
    public static SurfaceMaterial Steel { get; } = new("steel", 0.0002f);

    /// <summary>足場の木の板・部屋の床・台: 2 cm（支えの間で板がしなる）。</summary>
    public static SurfaceMaterial Wood { get; } = new("wood", 0.02f);

    /// <summary>防護ネット: 1.5 m（落ちた体を受け止めて大きくたわむ。建設現場の落下防護ネットの許されるたわみの目安）。</summary>
    public static SurfaceMaterial Net { get; } = new("net", 1.5f);

    /// <summary>砂袋・砂の山: 15 cm（砂が流れて沈む）。</summary>
    public static SurfaceMaterial Sand { get; } = new("sand", 0.15f);

    /// <summary>線路の砂利（バラスト）: 5 cm（砕石の粒が動いて沈む。砂ほど流れない）。摩擦の違い（足元の不安定さ）は今は表さない: docs/DEBT.md「駅のホーム」。</summary>
    public static SurfaceMaterial Gravel { get; } = new("gravel", 0.05f);

    private static readonly SurfaceMaterial[] All = [Canvas, Concrete, Steel, Wood, Net, Sand, Gravel];

    /// <summary>材質の名前の一覧。</summary>
    public static IReadOnlyList<string> Names => [.. All.Select(m => m.Name)];

    /// <summary>名前で引く。無ければ <see cref="ArgumentException"/>（あるものの一覧を添える）。</summary>
    public static SurfaceMaterial Get(string name) =>
        All.FirstOrDefault(m => m.Name == name)
        ?? throw new ArgumentException($"床の材質 {name} はありません（{string.Join(", ", Names)}）。", nameof(name));

    /// <summary>衝撃のエネルギーのうち体が受け持つ割合（直列のばね: 体の沈み ÷ 両方の沈み）。</summary>
    public static float BodyShare(SurfaceMaterial material)
    {
        ArgumentNullException.ThrowIfNull(material);
        return BodyGive / (BodyGive + material.Give);
    }

    /// <summary>
    /// キャンバスに対する、体が受け持つ割合の比（キャンバスでちょうど 1）。床の衝撃の潰し方・臓器の打撲は、キャンバスで合わせた手の値
    /// （<see cref="FighterTuning.CanvasCarveShare"/>・<see cref="FighterTuning.BruisePerJoule"/>）にこれを掛ける。
    /// </summary>
    public static float RelativeToCanvas(SurfaceMaterial material) => BodyShare(material) / BodyShare(Canvas);
}
