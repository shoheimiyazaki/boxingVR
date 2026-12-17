using System.Globalization;
using System.Text.Json.Nodes;
using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Arena.Hall;

/// <summary>
/// 殿堂で磨く武器の教育の遺伝子（docs/plans/LADDER_PLAN.md の L2）。教育の値（入力の側: CLAUDE.md §1.8）だけで、体・材料・倍率は持たない。
/// <list type="bullet">
/// <item>型ごとの選ばれやすさ（<see cref="WeaponStyle.TechniqueWeights"/>、0〜4。正規化の空間の x から w = 4x²: x = 0 で出さない、x = 0.5 で教科書の既定 1。0 を含み、小さい重みほど細かく探せる）。型の一覧はその武器の型（<see cref="FormSwordsman.Forms"/>）から取る（武器で分けない: §1.3）。</item>
/// <item>技の間（<see cref="WeaponStyle.Rest"/>）・近間の窓（<see cref="WeaponStyle.CloseWindow"/>）・振りを捨てる余り（<see cref="WeaponStyle.Overrun"/>）。</item>
/// <item>守りの 4 値（<see cref="SwordDefense"/> の Horizon・Margin・ThreatSpeed・BlockShare）。</item>
/// <item>間合いと踏み込み（<see cref="WeaponStyle.MinReach"/>・<see cref="SwordLunge"/> の Reach・Landing。Ready は 0 が最良で端なので磨かない）。</item>
/// </list>
/// CMA-ES の空間は各値を範囲で [0, 1] に正規化したもの。書き出すのは教育の差分（<c>education.weaponBot</c> の鍵）だけで、ほかの鍵（倒れた相手への攻めなど）は親のまま。
/// 範囲は教科書の検査（<see cref="WeaponStyle.Validated"/>）の内側に取り、教科書の値を含む。
/// </summary>
internal sealed class HallGenome
{
    private const double MaxWeight = 4d;

    /// <summary>1 つの値: 名前・範囲・型の重みか（重みは範囲 0..<see cref="MaxWeight"/> を x² で写す）。</summary>
    internal sealed record Gene(string Name, double Low, double High, bool Weight);

    private static readonly Gene[] Scalars =
    [
        new("Rest", 0.3, 1.6, false),          // 技の間 [s]（教科書 1.007）
        new("CloseWindow", 0.1, 0.6, false),   // 近間の窓 [m]（刀 0.2254）
        new("Overrun", 0.1, 0.6, false),       // 振りかぶりを捨てる余り [m]（刀 0.2817）
        new("Defense.Horizon", 0.15, 0.9, false),     // 守りの見込みの先 [s]（0.4196）
        new("Defense.Margin", 0.1, 1.0, false),       // 外す余り [m]（0.45）
        new("Defense.ThreatSpeed", 0.6, 4.0, false),  // 脅威と見る振りの速さ [腕/s]（1.5）
        new("Defense.BlockShare", 0.0, 1.0, false),   // 受ける割合（0.6）
        // 最初の一太刀までの間合い・踏み込み（hall sense で効くと測った: docs/arena/ladder/katana-first/sense/spacing1.md）
        new("MinReach", 0.6, 1.4, false),             // これより短い間合いの型は計画に入れない [m]（刀 0.93）
        new("Lunge.Reach", 0.4, 1.3, false),          // 踏み込みが運ぶ距離の見積もり [腕]（刀 0.86）
        new("Lunge.Landing", 0.05, 0.6, false),       // 脚のバネを放ってから打ちを合わせる時刻 [s]（刀 0.3）
    ];

    public HallGenome(WeaponKind weapon)
    {
        Weapon = weapon;
        FormNames = [.. FormSwordsman.Forms(weapon).Select(f => f.Name).Distinct(StringComparer.Ordinal)];
        Genes = [.. FormNames.Select(n => new Gene("TechniqueWeights." + n, 0d, MaxWeight, true)), .. Scalars];
    }

    public WeaponKind Weapon { get; }

    public IReadOnlyList<string> FormNames { get; }

    public IReadOnlyList<Gene> Genes { get; }

    public int Dimension => Genes.Count;

    /// <summary>解決した武器のスタイル（親の教育）を正規化の空間へ。範囲の外は端に寄せる。</summary>
    public double[] Encode(WeaponStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        return [.. Genes.Select(g => Normalize(g, ValueOf(style, g)))];
    }

    /// <summary>正規化の空間の点を、教育の差分（<c>education.weaponBot</c> に重ねる鍵）へ。</summary>
    public JsonObject Decode(IReadOnlyList<double> x)
    {
        ArgumentNullException.ThrowIfNull(x);
        if (x.Count != Dimension)
        {
            throw new ArgumentException($"遺伝子の長さは {Dimension}（{x.Count} が来た）。", nameof(x));
        }

        var weights = new JsonObject();
        var defense = new JsonObject();
        var lunge = new JsonObject();
        var top = new JsonObject();
        for (var i = 0; i < Dimension; i++)
        {
            var g = Genes[i];
            var v = Round(Denormalize(g, x[i]));
            if (g.Name.StartsWith("TechniqueWeights.", StringComparison.Ordinal))
            {
                weights[g.Name["TechniqueWeights.".Length..]] = v;
            }
            else if (g.Name.StartsWith("Defense.", StringComparison.Ordinal))
            {
                defense[g.Name["Defense.".Length..]] = v;
            }
            else if (g.Name.StartsWith("Lunge.", StringComparison.Ordinal))
            {
                lunge[g.Name["Lunge.".Length..]] = v;
            }
            else
            {
                top[g.Name] = v;
            }
        }

        top["TechniqueWeights"] = weights;
        top["Defense"] = defense;
        top["Lunge"] = lunge;
        return top;
    }

    /// <summary>親の <c>education.weaponBot</c>（無ければ空）に差分を鍵ごとに重ねた新しい教育（親は変えない）。</summary>
    public static JsonObject Overlay(JsonObject? parent, JsonObject genes)
    {
        ArgumentNullException.ThrowIfNull(genes);
        var result = parent?.DeepClone().AsObject() ?? [];
        foreach (var (key, value) in genes)
        {
            if (value is JsonObject inner && key != "TechniqueWeights" && result[key] is JsonObject existing)
            {
                foreach (var (k, v) in inner)
                {
                    existing[k] = v?.DeepClone();
                }
            }
            else
            {
                result[key] = value?.DeepClone(); // 型の重みは全部の型を書くので丸ごと替える
            }
        }

        return result;
    }

    /// <summary>遺伝子の値を読みやすく書く（記録用）。</summary>
    public string Describe(IReadOnlyList<double> x)
        => string.Join(", ", Genes.Select((g, i) => string.Create(CultureInfo.InvariantCulture, $"{g.Name.Replace("TechniqueWeights.", "w.", StringComparison.Ordinal)} {Denormalize(g, x[i]):0.###}")));

    private static double ValueOf(WeaponStyle style, Gene g) => g.Name switch
    {
        "Rest" => style.Rest,
        "CloseWindow" => style.CloseWindow,
        "Overrun" => style.Overrun ?? g.High,
        "Defense.Horizon" => style.Defense.Horizon,
        "Defense.Margin" => style.Defense.Margin,
        "Defense.ThreatSpeed" => style.Defense.ThreatSpeed,
        "Defense.BlockShare" => style.Defense.BlockShare,
        "MinReach" => style.MinReach,
        "Lunge.Reach" => style.Lunge?.Reach ?? throw new InvalidOperationException("踏み込み（Lunge）の無い武器のスタイルは磨けません。"),
        "Lunge.Landing" => style.Lunge!.Landing,
        _ when g.Weight => style.TechniqueWeights?.GetValueOrDefault(g.Name["TechniqueWeights.".Length..], 1f) ?? 1f,
        _ => throw new InvalidOperationException($"知らない遺伝子 {g.Name}"),
    };

    private static double Normalize(Gene g, double value)
    {
        var u = Math.Clamp((value - g.Low) / (g.High - g.Low), 0d, 1d);
        return g.Weight ? Math.Sqrt(u) : u;
    }

    private static double Denormalize(Gene g, double x)
    {
        var u = Math.Clamp(x, 0d, 1d);
        return g.Low + ((g.Weight ? u * u : u) * (g.High - g.Low));
    }

    // ファイルに書く値は 4 桁に丸める（読み書きで値が変わらないように、書いた値をそのまま試合に使う）
    private static double Round(double v) => Math.Round(v, 4, MidpointRounding.ToEven);
}
