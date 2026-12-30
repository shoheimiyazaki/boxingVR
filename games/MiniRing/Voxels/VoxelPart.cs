using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels;
using Aigis.Render.Voxels;

namespace MiniRing.Voxels;

/// <summary>体の 1 部位（または切り落とされた破片）: ボクセルの剛体と、その描画のキャッシュ。</summary>
/// <param name="Kind">どの部位か（破片なら元の部位）。</param>
/// <param name="Body">ボクセルの剛体。</param>
/// <param name="Volume">描画用の 3D テクスチャ（GPU がここから表面を作る）。格子が変わったら <see cref="VoxelVolume.Sync(VoxelGrid)"/> で写す。</param>
/// <param name="SeverAxis">骨が断たれたらこの軸（部位のローカル 0/1/2）で切り離す。null なら切れない（胴・頭・足）。</param>
/// <param name="DistalHigh">切れたとき、軸の正の側が体から遠い側か。</param>
/// <param name="FragmentOf">破片なら、元の部位の剛体 id。</param>
public sealed record VoxelPart(BodyPartKind Kind, VoxelBody Body, VoxelVolume Volume, int? SeverAxis, bool DistalHigh, int? FragmentOf = null)
{
    /// <summary>セルごとの見た目の色（顔の層: <see cref="FaceLayer"/>。影・眉・唇・白目・無精ひげの色）。null なら材質の色だけ。見た目だけ。</summary>
    public FaceCellColors? CellColors { get; init; }

    /// <summary>この部位の血の銅の割合（0 = 鉄の赤い血、1 = 銅の青い血。色だけ、<see cref="MiniRing.Body.Morphology.CopperBlood"/>）。</summary>
    public float BloodCopper { get; init; }

    /// <summary>この部位から分かれた破片: 体色と血の色を受け継ぐ（描画だけ）。</summary>
    internal VoxelPart Piece(VoxelBody piece, int? severAxis, int fragmentOf) =>
        new(Kind, piece, VoxelVolume.For(piece.Grid, Volume.StainColor), severAxis, DistalHigh, fragmentOf) { CellColors = CellColors?.Carry(Body, piece), BloodCopper = BloodCopper, Cover = Cover?.Carry(Body, piece), Worn = Worn };

    /// <summary>上に布（<see cref="Attire.ClothGarment"/>）が掛かっているセルと、その版（描画だけ）。布が食い込んでも布が前に見えるよう、奥行きを沈めて描く。</summary>
    internal (bool[] Cells, int Revision)? Shelter
    {
        get => _cache.Shelter;
        set => _cache.Shelter = value;
    }

    /// <summary>この部位を覆う布の番号（着ている人と、胴と脚・左腕・右腕の別。0 = 布の服を着ていない。描画だけ）: 腕の後ろにある上着が、腕の肌に勝たないように分ける。</summary>
    internal int Worn
    {
        get => _cache.Worn;
        set => _cache.Worn = value;
    }

    /// <summary>この部位が着ている布（<see cref="Attire.ClothCover"/>。描画だけ）。値の比較に入らない箱に置く（<see cref="_cache"/>）。</summary>
    internal Attire.ClothCover? Cover
    {
        get => _cache.Cover;
        set => _cache.Cover = value;
    }

    /// <summary>白目を明るい面として描く印（<see cref="VoxelVolume"/> の alpha 0.5: 照明の陰でも白目が灰色に沈まない。見た目だけ）。</summary>
    private const float BrightWhite = 0.5f;

    /// <summary>顔の層の肌のセルの明るさの扱い（W。1 未満は明るい面として描く: 白目と同じ仕組み）。顔の細かい格子は凹凸の影が深く、肌の値が同じでも体より暗く灰色に見えた（ユーザー、2026-11-23）。見た目だけ。</summary>
    private const float FaceSkinBright = 0.8f;

    /// <summary>チアノーゼを丸める段の数（テクスチャの書き直しはこの段が変わったときだけ）。</summary>
    private const int CyanosisSteps = 16;

    /// <summary>
    /// いちばん強いチアノーゼで、皮膚の色を寄せる割合。0.6 とくすんだ青灰色では照明の下で肌の陰と見分けられなかった（ユーザーの指摘）ので、
    /// ゲームとして読める強さ（ほぼ寄せきる）と色にした。
    /// </summary>
    private const float MaxCyanosis = 0.85f;

    /// <summary>
    /// 顔のグラデーションの曲がり方（高さ 0..1 の何乗で青くするか）。1 未満で、首の近くだけ元の色を残して顔の大部分をしっかり青くする
    /// （1 だと口元まで薄く、顔の青さが読めなかった）。
    /// </summary>
    private const float CyanosisRise = 0.6f;

    /// <summary>いちばん強い青白さで、顔の皮膚の色を寄せる割合（顔全体に一様。チアノーゼのような下から上へのグラデーションは付けない）。</summary>
    private const float MaxPallor = 0.75f;

    /// <summary>血の気の引いた顔の色（灰色がかった白。チアノーゼの青紫と見分けられるよう、青みを入れない）。</summary>
    private static readonly Vector4 PaleSkin = new(0.86f, 0.86f, 0.80f, 1f);

    /// <summary>チアノーゼの皮膚の色（青紫。現実よりはっきりさせた、ゲームの合図の色）。</summary>
    private static readonly Vector4 CyanoticSkin = new(0.36f, 0.34f, 0.86f, 1f);

    /// <summary>死んだ体の皮膚の色（青黒い。チアノーゼの青紫より暗く、生きている顔色の合図と見分けられる）。</summary>
    private static readonly Vector4 DeadSkin = new(0.16f, 0.18f, 0.30f, 1f);

    /// <summary>死後の変色が満ちたとき、皮膚の色を青黒へ寄せる割合（傷・あざが少し透けて見える程度に残す）。</summary>
    private const float MaxLividity = 0.85f;

    /// <summary>
    /// 塗り直しの関数の置き場（段ごとに作り直す）。record の値の比較・ハッシュ（<c>_originals</c> の鍵）が描画で変わらないよう、
    /// 中身を書き換える別の箱に入れて、この部位は箱への参照だけを持つ。
    /// </summary>
    private readonly RecolorCache _cache = new();

    private sealed class RecolorCache
    {
        public VoxelRecolor? Recolor { get; set; }

        public int Step { get; set; }

        /// <summary>いま塗ってある視線とまぶた（<see cref="Step"/> に含めない: 変わっても目のセルだけを塗り直す）。</summary>
        public EyeScan Scan { get; set; } = EyeScan.None;

        public Attire.ClothCover? Cover { get; set; }

        public (bool[] Cells, int Revision)? Shelter { get; set; }

        public int Worn { get; set; }

        /// <summary>皮膚のあざの量（セルごと 0..1）。見た目だけ（試合の計算には使わない）。</summary>
        public float[]? Bruise { get; set; }

        /// <summary>そのセルのあざがいちばん新しく増えた時刻 [体の時計の s]（赤く腫れた色から、時間がたつと青紫へ）。</summary>
        public float[]? BruiseSince { get; set; }

        /// <summary>目のセル（<see cref="EyeGaze.Cells"/>）。格子の版が変わったら数え直す。</summary>
        public EyeCells? Eyes { get; set; }

        /// <summary>あざが増えるたびに上がる番号（テクスチャの書き直しの鍵）。</summary>
        public int BruiseVersion { get; set; }

        /// <summary>この部位の、いちばん新しくあざが増えた時刻。</summary>
        public float LastBruise { get; set; }

        /// <summary>体の時計 [s]（<see cref="BoxerBody.CalmReflexes"/> が進める）。</summary>
        public float Clock { get; set; }
    }

    // あざの色は赤・橙・桃色の暖色だけにする（2026-11-18、ユーザーの指定: 青紫のあざは息切れの青い顔 CyanoticSkin と見分けにくかった）。
    // ゲームとして読めるよう、現実よりはっきりさせた色。

    /// <summary>できたばかりの腫れの色（橙。セルごとに <see cref="SwollenPink"/> と混ぜてまだらにする）。</summary>
    private static readonly Vector4 SwollenOrange = new(0.98f, 0.46f, 0.16f, 1f);

    /// <summary>できたばかりの腫れの色（濃い桃色）。</summary>
    private static readonly Vector4 SwollenPink = new(0.96f, 0.30f, 0.52f, 1f);

    /// <summary>時間がたったあざの色（深い赤: 中で血がたまった）。</summary>
    private static readonly Vector4 BloodBruise = new(0.66f, 0.06f, 0.10f, 1f);

    /// <summary>とても強いあざの色（黒ずんだ血の色: 中で骨が折れたような）。</summary>
    private static readonly Vector4 DeepBruise = new(0.28f, 0.02f, 0.05f, 1f);

    /// <summary>腫れの色から深い赤へ変わる時間の目安 [s]（見た目の合図。生理の時間ではない: 試合の中で色の変化が見えるよう短くした）。</summary>
    private const float BruiseAgeSeconds = 13.43f;

    /// <summary>あざを描く最小の量（これより薄いと元の肌の色）。</summary>
    private const float BruiseVisible = 0.04f;

    /// <summary>体の時計を進める（あざの色が時間で変わる）。</summary>
    internal void Tick(float clock) => _cache.Clock = clock;

    /// <summary>皮膚のあざの量に <paramref name="factor"/>（0..1）を掛ける。変わったら塗り直しの鍵を上げる。見た目だけ。</summary>
    internal void FadeBruise(float factor)
    {
        if (_cache.Bruise is not { } bruise)
        {
            return;
        }

        var changed = false;
        for (var i = 0; i < bruise.Length; i++)
        {
            if (bruise[i] > 0f)
            {
                var faded = bruise[i] * factor;
                bruise[i] = faded < 0.01f ? 0f : faded;
                changed = true;
            }
        }

        if (changed)
        {
            _cache.BruiseVersion++;
        }
    }

    /// <summary>皮膚のあざの量の合計（見た目だけ。テスト・調べ用）。</summary>
    internal float BruiseTotal() => _cache.Bruise?.Sum() ?? 0f;

    /// <summary>
    /// 打撲を皮膚の色として残す（見た目だけ）: 打たれた点の近くの皮膚のセルに、<paramref name="dose"/> を距離で減らしながら足す
    /// （<paramref name="radius"/> の距離で 1/e）。中の傷（臓器の打撲・脳しんとう）は外から見えないので、皮膚の色で伝える
    /// （2026-11-17、ユーザーの指定: 赤く腫れる・真っ青・まだら）。
    /// </summary>
    internal void AddSkinBruise(Vector3 point, float dose, float radius)
    {
        var grid = Body.Grid;
        var local = Body.WorldToGrid(point);
        var outside = Vector3.Max(Vector3.Abs(local) - grid.HalfExtents, Vector3.Zero).Length();
        if (dose <= 0f || outside > 3f * radius)
        {
            return;
        }

        if (_cache.Bruise is null || _cache.Bruise.Length != grid.CellCount)
        {
            _cache.Bruise = new float[grid.CellCount];
            _cache.BruiseSince = new float[grid.CellCount];
        }

        var (dx, dy, dz) = grid.Dimensions;
        var changed = false;
        for (var z = 0; z < dz; z++)
        {
            for (var y = 0; y < dy; y++)
            {
                for (var x = 0; x < dx; x++)
                {
                    var i = grid.Index(x, y, z);
                    if (!BoxerAnatomy.IsBodySkin(grid.AtIndex(i)))
                    {
                        continue;
                    }

                    var d = Vector3.Distance(grid.CellCenter(x, y, z), local);
                    if (d > 3f * radius)
                    {
                        continue;
                    }

                    var add = dose * MathF.Exp(-d / radius);
                    if (add < 0.01f)
                    {
                        continue;
                    }

                    _cache.Bruise[i] = MathF.Min(1f, _cache.Bruise[i] + add);
                    _cache.BruiseSince![i] = _cache.Clock;
                    changed = true;
                }
            }
        }

        if (changed)
        {
            _cache.BruiseVersion++;
            _cache.LastBruise = _cache.Clock;
        }
    }

    /// <summary>あざの色: 量が多いほど濃く、できてすぐは橙と桃色のまだらの腫れ、時間がたつほど深い赤、とても強いと黒ずんだ血の色。セルごとの決まった揺らぎでまだらにする。</summary>
    private static Vector4 BruiseColor(Vector4 skin, float amount, float age, int x, int y, int z)
    {
        // セルごとの決まった揺らぎ（0..1。座標のハッシュ）。
        var h = unchecked((uint)((x * 73856093) ^ (y * 19349663) ^ (z * 83492791)));
        h ^= h >> 13;
        h *= 0x5bd1e995;
        h ^= h >> 15;
        var noise = (h & 0xffff) / 65535f;
        var hue = (h >> 16) / 65535f; // 腫れの色合い（橙 ↔ 桃色）の揺らぎ
        var mottled = Math.Clamp(amount * (0.45f + (1.1f * noise)), 0f, 1f);
        if (mottled < BruiseVisible)
        {
            return skin;
        }

        var fresh = MathF.Exp(-age / BruiseAgeSeconds);
        var swollen = Vector4.Lerp(SwollenOrange, SwollenPink, hue);
        var tint = Vector4.Lerp(BloodBruise, swollen, fresh);
        tint = Vector4.Lerp(tint, DeepBruise, Math.Clamp((amount - 0.7f) / 0.3f, 0f, 1f));
        return Vector4.Lerp(skin, tint, MathF.Min(0.9f, mottled)) with { W = skin.W };
    }

    /// <summary>この部位を描く指示: 格子の変化をテクスチャへ写し、セル座標をワールドへ置く行列を付ける。</summary>
    public VoxelVolumeDraw Draw() => Draw(0f);

    /// <summary>
    /// この部位を描く指示。頭なら <paramref name="cyanosis"/>（0..1）だけ顔の皮膚を青紫へ寄せる（チアノーゼ: 息が上がり酸素が足りない）。
    /// 顔だけ、下から上へのグラデーション: 頭の箱の下の端（首とのつなぎ目）は元の肌の色のまま、上へ行くほど青い（ユーザーの指定。
    /// 全身を青くすると照明の陰と混ざって分かりにくかった）。16 段に丸めて、段が変わったときだけテクスチャを書き直す。見た目だけ。
    /// </summary>
    public VoxelVolumeDraw Draw(float cyanosis) => Draw(cyanosis, null);

    /// <summary>
    /// 頭なら <paramref name="eyes"/> で目も動かして描く（見た目だけ。<see cref="EyeGaze"/>）: 黒目は見ている点にいちばん近い白目のセルを塗り、
    /// まばたき・まぶたの落ちは目のセルを上の段から顔の皮膚の色（あざ・チアノーゼの色を含む）へ塗り替える。
    /// 材質のセルは変えない（打撃・視覚・チェックサムに響かない）。<paramref name="pallor"/>（0..1）は顔全体を灰色がかった白へ寄せる
    /// （心臓が送りきれず顔から血の気が引く。チアノーゼの青はその上に重なる）。
    /// </summary>
    public VoxelVolumeDraw Draw(float cyanosis, EyePose? eyes, float pallor = 0f, float lividity = 0f)
    {
        var eyeScan = EyeScan.None;
        var eyeOn = Kind == BodyPartKind.Head && eyes is not null;
        if (eyeOn && Matrix4x4.Invert(Body.GridToWorld(), out var worldToGrid))
        {
            if (_cache.Eyes is not { } cells || cells.Version != Body.Grid.Version)
            {
                _cache.Eyes = cells = EyeGaze.Cells(Body.Grid);
            }

            eyeScan = EyeGaze.Scan(Body.Grid, cells, worldToGrid, eyes!.Value.Target, eyes.Value.Closure);
        }
        else
        {
            eyeOn = false;
        }

        var cyan = Kind == BodyPartKind.Head ? (int)MathF.Round(Math.Clamp(cyanosis, 0f, 1f) * CyanosisSteps) : 0;
        var pale = Kind == BodyPartKind.Head ? (int)MathF.Round(Math.Clamp(pallor, 0f, 1f) * CyanosisSteps) : 0;
        // あざの色は、増えたとき（版）と、いちばん新しいあざの古さの段（1 秒ごと、赤から青紫へ変わる間だけ）で書き直す。
        var bruise = _cache.Bruise is { } b && b.Length == Body.Grid.CellCount ? b : null;
        var ageStep = bruise is null ? 0 : (int)MathF.Min(3f * BruiseAgeSeconds, _cache.Clock - _cache.LastBruise);
        var livid = (int)MathF.Round(Math.Clamp(lividity, 0f, 1f) * CyanosisSteps); // 全身の皮膚（頭に限らない）
        var step = cyan + ((CyanosisSteps + 1) * (pale + ((CyanosisSteps + 1) * ((bruise is null ? 0 : _cache.BruiseVersion * 64) + ageStep))));
        step = livid == 0 ? step : HashCode.Combine(step, livid);
        if (CellColors is not null)
        {
            step = HashCode.Combine(step, 1); // 色の付いたセル（服の柄）は、顔色・あざの無い段 0 でも塗る
        }

        var cover = Cover;
        cover?.Update(Body.Grid);
        if (cover is not null)
        {
            step = HashCode.Combine(step, cover.Revision);
        }

        var shelter = Shelter is { } s && s.Cells.Length == Body.Grid.CellCount ? s.Cells : null;
        if (shelter is not null)
        {
            step = HashCode.Combine(step, 2, Shelter!.Value.Revision);
        }

        if (eyeOn)
        {
            step = HashCode.Combine(step, 3);
        }

        // 視線・まばたきは試合中ほぼいつも動くので、頭全体（約 7 万セル）を書き直さず、目のセルだけを塗り直す。
        var eyesMoved = step == _cache.Step && eyeScan != _cache.Scan;
        if (step != _cache.Step || eyesMoved)
        {
            // 塗り直しの関数は段が変わったときだけ作る（毎フレーム作ると描画の道でごみが出る。VR で効く）。
            var height = MathF.Max(1f, Body.Grid.Dimensions.Y - 1);
            var amount = MaxCyanosis * cyan / CyanosisSteps;
            var paleAmount = MaxPallor * pale / CyanosisSteps;
            var lividAmount = MaxLividity * livid / CyanosisSteps;
            var since = _cache.BruiseSince;
            var clock = _cache.Clock;
            var grid = Body.Grid;
            var palette = grid.Palette;
            var scan = eyeScan;
            var half = grid.Dimensions.X / 2;
            var cellColors = CellColors;
            VoxelRecolor? recolor = null;
            recolor = cyan == 0 && pale == 0 && livid == 0 && bruise is null && !eyeOn && cellColors is null && cover is null ? null : (m, color, x, y, z) =>
            {
                if (cover?.Painted(grid.Index(x, y, z)) is { } cloth)
                {
                    return cloth;
                }

                if (cellColors?.At(grid.Index(x, y, z), m == BoxerAnatomy.JointSkin ? BoxerAnatomy.Skin : m) is { } own) // 色の表は、関節の皮膚を分ける前の材質で引く
                {
                    color = cellColors.OwnBrightness ? own : own with { W = BoxerAnatomy.IsBodySkin(m) ? FaceSkinBright : color.W };
                }

                if (eyeOn && m is BoxerAnatomy.Eye or BoxerAnatomy.Pupil)
                {
                    var first = x >= half;
                    var surface = grid.IsOriginalSurface(x, y, z);
                    if (y > (first ? scan.ClosedAbove0 : scan.ClosedAbove1))
                    {
                        // まぶた: 目のセルを顔の皮膚の色にする（あざ・チアノーゼはその上に重なる）。
                        var lid = palette[BoxerAnatomy.Skin];
                        return recolor!(BoxerAnatomy.Skin, (surface ? lid.SurfaceColor : lid.Color) with { W = cellColors is null ? lid.Color.W : FaceSkinBright }, x, y, z);
                    }

                    var zone = EyeScan.ZoneOf(grid, first ? scan.Pupil0 : scan.Pupil1, x, y);
                    var isPupil = zone != EyeZone.White;
                    var material = palette[isPupil ? BoxerAnatomy.Pupil : BoxerAnatomy.Eye];
                    if (!isPupil && cellColors is not null && m == BoxerAnatomy.Eye)
                    {
                        return color with { W = m == BoxerAnatomy.Eye ? BrightWhite : 1f }; // 白目・瞳の色（顔の色の表）。白目は明るい面として描く
                    }

                    var shade = zone == EyeZone.Pupil ? FacePalette.PupilShade : 1f;
                    return ((surface ? material.SurfaceColor : material.Color) * shade) with { W = isPupil ? 1f : BrightWhite };
                }

                if (!BoxerAnatomy.IsBodySkin(m))
                {
                    return color;
                }

                if (bruise is not null)
                {
                    var i = grid.Index(x, y, z);
                    if (bruise[i] > 0f)
                    {
                        color = BruiseColor(color, bruise[i], clock - since![i], x, y, z);
                    }
                }

                if (pale != 0)
                {
                    color = Vector4.Lerp(color, PaleSkin, paleAmount) with { W = color.W };
                }

                color = cyan == 0 ? color : Vector4.Lerp(color, CyanoticSkin, amount * MathF.Pow(y / height, CyanosisRise)) with { W = color.W };
                return livid == 0 ? color : Vector4.Lerp(color, DeadSkin, lividAmount) with { W = color.W };
            };
            if (shelter is not null)
            {
                var plain = recolor;
                var wrapped = SeverAxis is null && FragmentOf is null && Volume.CellCount > 0 && Body.Massless; // 関節のつなぎ（描くためだけの格子）は、どのセルも表になりうる
                recolor = (m, color, x, y, z) =>
                {
                    var painted = plain?.Invoke(m, color, x, y, z) ?? color;
                    return painted.W >= 0.999f && shelter[grid.Index(x, y, z)] && (wrapped || grid.IsOriginalSurface(x, y, z)) ? painted with { W = VoxelVolume.Sheltered } : painted;
                };
            }

            _cache.Recolor = recolor;
            _cache.Step = step;
            _cache.Scan = eyeScan;
        }

        Volume.Sync(Body.Grid, step, _cache.Recolor);
        if (eyesMoved)
        {
            Volume.Repaint(Body.Grid, _cache.Eyes!.All, _cache.Recolor);
        }

        return new VoxelVolumeDraw(Volume, VoxelVolume.CellToWorld(Body.Grid, Body.GridToWorld()));
    }
}
