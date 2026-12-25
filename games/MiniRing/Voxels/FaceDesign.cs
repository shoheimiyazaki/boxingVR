namespace MiniRing.Voxels;

/// <summary>
/// 1 人の顔の設計値（すべて解いた後の数）: <see cref="FaceSpec"/> の部品の値の重み付きの平均に、顔の値 <see cref="FaceParts"/>（倍率とずれ）を掛けたもの。
/// 座標は頭の箱の中心を原点とした実寸 [cm]（x = +X、y = 上、z = 顔の前。箱は <see cref="HalfWidth"/>・<see cref="HalfHeight"/>・<see cref="HalfDepth"/>）。
/// 体格の違う頭は箱ごと伸び縮みするので、設計は基準の体格の寸法で書く。
/// <para>部位どうしの釣り合い（目が顔の横へ回り込まない・鼻が口に重ならない・あごが箱に収まる…）は、ここで連続の上限として掛ける。
/// どの値の組み合わせでも顔になる。形を作る側（<see cref="HeadShape"/>・<see cref="HairShape"/>・<see cref="FaceComposer"/>）は上限を持たない。</para>
/// </summary>
public sealed class FaceDesign
{
    /// <summary>頭の箱の半分の大きさ [cm]（基準の体格の頭: 168 × 239 × 210 mm）。</summary>
    public const float HalfWidth = 8.4f;

    public const float HalfHeight = 11.94f;

    public const float HalfDepth = 10.5f;

    /// <summary>基準の目・眉・口・鼻の下の端の高さ（頭のてっぺん 10.9 からあご先 −10.1 の真ん中が目、生え際・眉・鼻の下・あご先が 3 等分: デッサンの比）。</summary>
    public const float EyeRow = 0.3f;

    public const float BrowRow = 2.35f;

    public const float NoseRow = -3.9f;

    public const float MouthRow = -6.0f;

    /// <summary>左右の目の中心の間の半分（瞳孔間 62 mm）。</summary>
    public const float EyeHalfSpacing = 3.15f;

    /// <summary>目尻が届いてよい所（その高さの顔の半分の幅に対する比）。これより外は顔の側面へ回り込む。</summary>
    public const float EyeOuterLimit = 0.74f;

    /// <summary>顔の値 <see cref="FaceParts"/> の位置の 1（鼻の長さは倍率の 1）あたりに部位が動く長さ [cm]。似顔絵（<c>Caricature</c>）が測ったずれを値へ戻すのにも使う。</summary>
    public const float EyeHeightScale = HalfHeight * 0.75f;

    public const float BrowHeightScale = HalfHeight * 0.7f;

    public const float MouthHeightScale = HalfHeight * 0.6f;

    public const float NoseLengthScale = 2f;

    /// <summary>目の間隔の値 1 あたりに、瞳孔間の幅が動く割合（値 1.4 で 1.24 倍: 値の幅の端でも人の顔に収まる）。</summary>
    public const float EyeSpacingShare = 0.6f;

    public const float HairlineScale = HalfHeight;

    /// <summary>虹彩と瞳孔の半径 [cm]（実物より少し大きめ: 遠目で視線が読めるように）。組み立て（<see cref="FaceComposer"/>）と視線の描画（<see cref="EyeGaze"/>）が同じ値を使う。</summary>
    public const float IrisRadius = 0.72f;

    public const float PupilRadius = 0.3f;

    private readonly Dictionary<string, Dictionary<string, float>?> _mixed = [];

    public FaceDesign(FaceSpec spec, FacePartLibrary? library = null)
    {
        ArgumentNullException.ThrowIfNull(spec);
        library ??= FacePartLibrary.Default;
        spec.Validate(library);
        foreach (var (category, schema) in FacePartLibrary.Schema)
        {
            var parts = library.AllCategories.Contains(category) ? spec.Weighted(category, library) : [];
            _mixed[category] = parts.Count == 0 ? null : schema.ToDictionary(s => s.Key, s => parts.Sum(p => p.Weight * p.Part.Values[s.Key]));
        }

        var p = spec.Values;

        // 頭とあご。幅は箱（耳の出を残す）に収める。
        Cranium = MathF.Min(MaxCranium, Of("jaw", "cranium") * p.FaceWidth);
        var narrowed = Cranium / Of("jaw", "cranium");
        Cheek = MathF.Min(Cranium, Of("jaw", "cheek") * narrowed * (1f + (0.06f * (p.Cheekbones - 1f))));
        JawWidth = MathF.Min(Cheek * 0.98f, Of("jaw", "jawWidth") * narrowed * p.JawWidth);
        JawRow = Of("jaw", "jawRow");
        ChinWidth = MathF.Min(JawWidth * 0.72f, Of("jaw", "chinWidth") * narrowed * (0.5f + (0.5f * p.JawWidth)));
        ChinRow = Of("jaw", "chinRow");
        ChinForward = Of("jaw", "chinForward") + ((p.Jaw - 1f) * 3f);
        LowerFace = Of("jaw", "lowerFace");
        Hollow = Of("jaw", "hollow") + (0.25f * MathF.Max(0f, p.Cheekbones - 1f));
        Fullness = Of("jaw", "fullness");
        CheekBone = p.Cheekbones;
        BrowRidge = Of("browridge", "ridge", 0.3f) + (0.35f * p.BrowRidge);
        NoseRoot = Of("browridge", "root", 0.45f);

        // 目。幅と間隔は、目頭が鼻筋の外・目尻が顔の前の面に収まるように決める。
        EyeWidth = Of("eyes", "width") * p.EyeSize;
        EyeOpen = Of("eyes", "open") * p.EyeSize;
        EyeLower = Of("eyes", "lower") * p.EyeSize;
        EyeTilt = Of("eyes", "tilt") + p.EyeTilt;
        EyeFold = Of("eyes", "fold");
        EyeCrease = Of("eyes", "crease");
        Socket = Of("eyes", "socket");
        EyeY = EyeRow + (p.EyeHeight * EyeHeightScale);
        var outer = EyeOuterLimit * Cheek;
        EyeWidth = MathF.Min(EyeWidth, (outer - MinEyeInner) / 2f);
        EyeX = MathF.Max(MinEyeInner + EyeWidth, MathF.Min(EyeHalfSpacing * (1f - EyeSpacingShare + (EyeSpacingShare * p.EyeSpacing)) * (0.6f + (0.4f * narrowed)), outer - EyeWidth));

        // 眉。
        HasBrows = _mixed["brows"] is not null;
        BrowLength = Of("brows", "length") * (0.5f + (0.5f * p.EyeSize));
        BrowThick = Of("brows", "thick") * p.BrowThickness;
        BrowArch = Of("brows", "arch");
        BrowTilt = Of("brows", "tilt") + (0.6f * p.BrowTilt);
        BrowTaper = Of("brows", "taper");
        BrowY = EyeY + (BrowRow - EyeRow) - Of("brows", "drop") + (p.BrowHeight * BrowHeightScale);

        // 口と鼻。鼻の下の端は口の上、鼻の付け根は目の高さ。
        MouthY = MouthRow - Of("mouth", "philtrum") + (p.MouthHeight * MouthHeightScale);
        MouthWidth = MathF.Min(Of("mouth", "width") * p.MouthWidth, 0.62f * JawWidth);
        LipUpper = Of("mouth", "upper") * p.Lips;
        LipLower = Of("mouth", "lower") * p.Lips;
        MouthCorner = Of("mouth", "corner");
        NoseBase = MathF.Max(MouthY + LipUpper + 0.75f, NoseRow - Of("nose", "length") - ((p.NoseLength - 1f) * NoseLengthScale));
        NoseWing = MathF.Min(Of("nose", "wing") * p.NoseWidth, 3f);
        NoseTip = MathF.Min(Of("nose", "tip") * (0.5f + (0.5f * p.NoseWidth)), NoseWing * 0.8f);
        NoseBridge = Of("nose", "bridge");
        NoseHeight = Of("nose", "height") * p.Nose;
        NoseHump = Of("nose", "hump");
        NoseCrook = Of("nose", "crook");
        NoseTipDrop = Of("nose", "tipDrop");

        // 耳。
        EarHeight = Of("ears", "height") * p.EarSize;
        EarDepth = Of("ears", "depth") * (0.4f + (0.6f * p.EarSize));
        EarOut = MathF.Min(Of("ears", "out") * (0.5f + (0.5f * p.EarSize)), HalfWidth - Cranium);
        EarLobe = Of("ears", "lobe");
        EarPoint = Of("ears", "point");
        EarSwell = Of("ears", "swell");
        EarY = -0.9f + (p.EarHeight * HalfHeight);
        Freckles = p.Freckles;
        HairlineShift = -p.Hairline * HairlineScale;
    }

    /// <summary>頭の半分の幅の上限（箱の端までに耳が入る）。</summary>
    private const float MaxCranium = 7.75f;

    /// <summary>目頭がこれより内側へ来ない（鼻筋の幅）。</summary>
    private const float MinEyeInner = 1.15f;

    public float Cranium { get; }
    public float Cheek { get; }
    public float JawWidth { get; }
    public float JawRow { get; }
    public float ChinWidth { get; }
    public float ChinRow { get; }
    public float ChinForward { get; }
    public float LowerFace { get; }
    public float Hollow { get; }
    public float Fullness { get; }
    public float CheekBone { get; }
    public float BrowRidge { get; }
    public float NoseRoot { get; }
    public float EyeX { get; }
    public float EyeY { get; }
    public float EyeWidth { get; }
    public float EyeOpen { get; }
    public float EyeLower { get; }
    public float EyeTilt { get; }
    public float EyeFold { get; }
    public float EyeCrease { get; }
    public float Socket { get; }
    public bool HasBrows { get; }
    public float BrowY { get; }
    public float BrowLength { get; }
    public float BrowThick { get; }
    public float BrowArch { get; }
    public float BrowTilt { get; }
    public float BrowTaper { get; }
    public float MouthY { get; }
    public float MouthWidth { get; }
    public float LipUpper { get; }
    public float LipLower { get; }
    public float MouthCorner { get; }
    public float NoseBase { get; }
    public float NoseWing { get; }
    public float NoseTip { get; }
    public float NoseBridge { get; }
    public float NoseHeight { get; }
    public float NoseHump { get; }
    public float NoseCrook { get; }
    public float NoseTipDrop { get; }
    public float EarY { get; }
    public float EarHeight { get; }
    public float EarDepth { get; }
    public float EarOut { get; }
    public float EarLobe { get; }
    public float EarPoint { get; }
    public float EarSwell { get; }
    public float Freckles { get; }

    /// <summary>額の生え際のずれ [cm]（+ = 上）。</summary>
    public float HairlineShift { get; }

    /// <summary>髪・ひげの値（部位が空なら 0。毛の量も 0 なので何も生えない）。</summary>
    public float Hair(string key) => Of("hair", key, 0f);

    public float Beard(string key) => Of("beard", key, 0f);

    /// <summary>部位の値の重み付きの平均。部位が空なら <paramref name="absent"/>（指定が無ければ基準の値）。</summary>
    private float Of(string category, string key, float? absent = null)
        => _mixed[category] is { } values ? values[key] : absent ?? FacePartLibrary.Schema[category].First(s => s.Key == key).Default;
}
