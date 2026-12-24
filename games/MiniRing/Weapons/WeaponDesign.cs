using System.Collections.Concurrent;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels;
using MiniRing.Grab;
using MiniRing.Voxels;

namespace MiniRing.Weapons;

/// <summary>記録（リプレイ）・パッケージが持つ武器の中身: <see cref="WeaponFile"/> の JSON と、形を .vox で書いたときのその中身（base64）。</summary>
public sealed record WeaponSource(string Json, string? VoxBase64 = null);

/// <summary>
/// ファイルから作った武器（オリジナルの武器、2026-12-22）。作った格子・握る所・打つ端・刃の断面・振り方の借り先を持ち、<see cref="Weapon"/> の種類ごとの関数が
/// 組み込みの武器と同じ口で引く（<see cref="Find"/>）。当たり・重さ・壊れ方は組み込みの武器と同じ物理を通る: 質量は材質の密度 × 体積、斬れ方は形と刃の断面と材質だけ。
/// <para>
/// 種類の番号（<see cref="Kind"/>）は中身のハッシュから決まる（読む順に依らない）。同じファイルならどの PC でも同じ番号になり、記録は中身ごと持って再生の前に登録する。
/// </para>
/// </summary>
public sealed class WeaponDesign
{
    /// <summary>セルの大きさの範囲 [m]。下は刀剣のセル（これより細かいと接触が重い）、上はこれより粗いと柄が握る太さを表せない。</summary>
    public const float MinCell = 0.0035f;

    public const float MaxCell = 0.0075f;

    /// <summary>セルの大きさの既定 [m]（刀・片手剣と同じ）。</summary>
    public const float DefaultCell = 0.003521f;

    /// <summary>書ける座標の範囲 [m]（±）。</summary>
    public const float MaxCoordinate = 3f;

    /// <summary>全長の範囲 [m]。上は長い棒（六尺棒 1.75 m）より少し長い槍まで。</summary>
    public const float MinLength = 0.2f;

    public const float MaxLength = 2.2f;

    /// <summary>柄の芯から幅・厚さの向きへ出てよい距離 [m]。</summary>
    public const float MaxOffAxis = 0.4f;

    /// <summary>質量の範囲 [kg]。下は軽い木の棒、上は人が両手で振れる物の上（戦槌・大剣は 2〜4 kg）。物理が破綻しない幅で、強さの調整ではない（重い物は振りが遅れる）。</summary>
    public const float MinMass = 0.1f;

    /// <summary>しなりの固さ（<see cref="WeaponFile.Flex"/>）の範囲 [N/m]: 下は細い鞭、上は木刀（曲げ剛性 ≈ 1 kN·m² ÷ 長さ³ × 3 で 10 kN/m ほど。これより固い物は書かない = しならない棒）。</summary>
    public const float MinFlex = 20f;

    public const float MaxFlex = 10_000f;

    /// <summary>打撃で武器の端が体に触れている長さ [s]（竹刀の面打ちの実測は 5〜10 ms ほど。長い側）。</summary>
    public const float FlexContactSeconds = 0.01f;

    /// <summary>打たれた肉のばねの固さ [N/m]（骨の上の軟部組織を棒の先で押したときの 1〜3 万 N/m の中ほど）。</summary>
    public const float TissueStiffness = 20_000f;

    public const float MaxMass = 8f;

    /// <summary>格子の数・埋まったセルの数の上限（読み込みの大きさと接触の重さ）。</summary>
    public const int MaxGridCells = 6_000_000;

    public const int MaxFilledCells = 60_000;

    /// <summary>握る所の太さ（軸からの半径）の範囲 [m]。指が巻ける太さ。</summary>
    public const float MinHandleRadius = 0.006f;

    public const float MaxHandleRadius = 0.035f;

    /// <summary>板・刃の最も薄い厚さ [m]（1 セルより薄い板は 1 セルに太って実物より強くなるので、大きくは外れない所で止める）。</summary>
    public const float MinBladeThickness = 0.003f;

    /// <summary>刃の楔の半角の正接の下限（組み込みの刀剣と同じくらいの鋭さまで。1 セルの厚さの鋼の強さのまま、それより鋭い楔にはできない）。</summary>
    public const float MinEdgeTangent = 0.1f;

    /// <summary>柄の端から拳の中心まで残す距離 [m]。</summary>
    internal const float HandInset = 0.03f;

    /// <summary>刃と背が違う形とみなす <see cref="MirrorMismatch"/> の割合（同じ形の武器の格子の端数と、薙刀・斧の差の間）。</summary>
    private const float OneSidedShare = 0.12f;

    /// <summary>使える材質（組み込みの武器・拾える物と同じ材質の表の値。値そのものは書けない）。<c>none</c> は前の部品を削る。</summary>
    public static IReadOnlyDictionary<string, byte> Materials { get; } = new Dictionary<string, byte>(StringComparer.Ordinal)
    {
        ["iron"] = BoxerAnatomy.Iron,
        ["wood"] = BoxerAnatomy.Wood,
        ["bamboo"] = BoxerAnatomy.Bamboo,
        ["leather"] = BoxerAnatomy.RedGlove,
        ["padding"] = BoxerAnatomy.Padding,
        ["glass"] = BoxerAnatomy.Glass,
        ["ceramic"] = BoxerAnatomy.Ceramic,
        ["none"] = 0,
    };

    /// <summary>振り方を借りられる武器（ファイルの <c>handling</c>）。</summary>
    public static IReadOnlyDictionary<string, WeaponKind> Handlings { get; } = new Dictionary<string, WeaponKind>(StringComparer.Ordinal)
    {
        ["katana"] = WeaponKind.Katana,
        ["longsword"] = WeaponKind.Longsword,
        ["ironSword"] = WeaponKind.IronSword,
        ["club"] = WeaponKind.WoodenClub,
        ["bat"] = WeaponKind.Bat,
        ["staff"] = WeaponKind.Staff,
        ["jo"] = WeaponKind.Jo,
    };

    /// <summary>種類の番号の印: 組み込みの種類（0〜数十）と重ならない。</summary>
    private const int CustomBit = 0x40000000;

    private static readonly ConcurrentDictionary<WeaponKind, WeaponDesign> Registry = new();

    private readonly byte[] _cells;
    private readonly Vector3 _half;
    private readonly (int X, int Y, int Z) _dims;
    private readonly float[] _handleRadii;

    private WeaponDesign(WeaponFile file, WeaponSource source, byte[]? vox)
    {
        Source = source;
        Name = CheckName(file.Name);
        var cell = file.Cell ?? DefaultCell;
        Require(float.IsFinite(cell) && cell >= MinCell && cell <= MaxCell, $"cell: {MinCell}〜{MaxCell} m にしてください（{cell}）。");

        float originX;
        WeaponEdge? edge;
        (_dims, _cells, originX, edge) = vox is null ? FromParts(file, cell) : FromVox(file, vox, cell);
        _half = new Vector3(_dims.X, _dims.Y, _dims.Z) * (0.5f * cell);
        Require(_half.Y <= MaxOffAxis + cell && _half.Z <= MaxOffAxis + cell, $"柄の芯（Y = Z = 0）から {MaxOffAxis} m より外へ出ています。");
        Edge = edge is null ? null : new EdgeSection(2, 0.5f * edge.Thickness / edge.Bevel, Weapon.BladeEdgeRadius, cell, ThinPartsOnly: true);

        var grid = Build();
        Length = 2f * _half.X;
        Require(Length >= MinLength && Length <= MaxLength, $"全長 {Length:0.###} m は {MinLength}〜{MaxLength} m にしてください。");
        var filled = _cells.Count(m => m != 0);
        Require(filled <= MaxFilledCells, $"埋まったセルが {filled} 個あります（上限 {MaxFilledCells}。cell を粗くするか、形を小さくしてください）。");
        var pieces = grid.ConnectedComponents().Count;
        Require(pieces == 1, $"形が {pieces} つに離れています（面で接していないセルは破片になります。細い所を太く、中空の肉厚は 1.75 セル以上に）。");
        Mass = Weapon.MassOf(grid);
        Require(Mass >= MinMass && Mass <= MaxMass, $"質量 {Mass:0.###} kg は {MinMass}〜{MaxMass} kg にしてください（材質の密度 × 体積）。");

        // ここから握る所: ファイルの X を格子の座標（箱の真ん中が 0）へ。
        float Local(float x) => x - originX;
        Require(file.Handle is not null, "handle がありません。");
        Handle = (MathF.Max(-_half.X, Local(file.Handle.From)), MathF.Min(_half.X, Local(file.Handle.To)));
        Require(float.IsFinite(Handle.Min) && float.IsFinite(Handle.Max) && Handle.Max - Handle.Min >= 2f * HandInset, "handle: from < to で、6 cm 以上（拳 1 つぶん）にしてください。");
        Grip = new Vector3(Local(file.Grip), 0f, 0f);
        Require(Grip.X >= Handle.Min + HandInset - 1e-4f && Grip.X <= Handle.Max - HandInset + 1e-4f,
            $"grip: 柄の端から {HandInset} m 以上内側にしてください（この武器では {Handle.Min + HandInset + originX:0.###}〜{Handle.Max - HandInset + originX:0.###}）。");
        _handleRadii = Radii(grid, cell);

        Tip = file.Tip switch
        {
            null => FarEnd(grid),
            { Length: 2 } t when float.IsFinite(t[0]) && float.IsFinite(t[1]) => new Vector3(Local(t[0]), t[1], 0f),
            _ => throw new InvalidDataException("tip: [x, y] の 2 つの数 [m] にしてください。"),
        };
        Require(MathF.Abs(Tip.X) <= _half.X + 1e-4f && MathF.Abs(Tip.Y) <= _half.Y + 1e-4f, "tip: 形の箱の中にしてください。");
        Require(Tip.X >= Grip.X + 0.1f, "tip: 握る所より 10 cm 以上 +X の側にしてください（打つ端は +X）。");

        OneSided = MirrorMismatch(grid) > OneSidedShare;
        Edge = Edge is { } section ? section with { CutAxis = 1, CutSign = OneSided ? -1 : 0 } : null; // 片刃の刃は −Y の側（WeaponFile の座標の決まり）
        RigidFace = Weapon.RigidFaceAt(grid, Tip) ?? throw new InvalidDataException("tip: 打つ端から 5 cm 内側までに形がありません（形の上の点にしてください）。");
        RearTipX = -_half.X;

        Require(file.Flex is null || (float.IsFinite(file.Flex.Value) && file.Flex >= MinFlex && file.Flex <= MaxFlex), $"flex: {MinFlex}〜{MaxFlex} N/m にしてください（{file.Flex}）。");
        Flex = file.Flex;

        var features = NearestWeapon.Measure(grid, Grip, Tip);
        if (file.Handling is { } wanted)
        {
            Require(Handlings.TryGetValue(wanted, out var named), $"handling: '{wanted}' は知りません（{string.Join("・", Handlings.Keys)}）。");
            Require(FitsHands(named), $"handling '{wanted}' は両手の間隔 {HandSpacingOf(named):0.###} m が要ります。もう一方の手が柄に収まるように grip を寄せる（staff は左手が前なので −X の端へ、ほかは +X へ）か、handle を伸ばしてください。");
            Handling = named;
            HandlingDistance = features.DistanceTo(NearestWeapon.FeaturesOf(named));
        }
        else
        {
            (Handling, HandlingDistance) = Handlings.Values.Where(FitsHands)
                .Select(k => (Kind: k, Distance: features.DistanceTo(NearestWeapon.FeaturesOf(k)))).MinBy(x => x.Distance);
        }

        Kind = KindOf(source);
    }

    /// <summary>決まった書き方の中身（<see cref="WeaponFile.ToJson"/>）のハッシュから決まる番号。</summary>
    internal static WeaponKind KindOf(WeaponSource source)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(source.Json + "\n" + source.VoxBase64));
        return (WeaponKind)(CustomBit | (System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(hash) & (CustomBit - 1)));
    }

    /// <summary>ファイルから作った武器の番号か（組み込みの種類でない）。</summary>
    internal static bool IsMade(WeaponKind kind) => ((int)kind & CustomBit) != 0;

    /// <summary>中身のハッシュから決まる種類の番号。</summary>
    public WeaponKind Kind { get; }

    public string Name { get; }

    public WeaponSource Source { get; }

    /// <summary>振り方（型・構え・握り・教科書）を借りる武器。</summary>
    public WeaponKind Handling { get; }

    /// <summary>借りる武器との形の距離（<see cref="NearestWeapon"/> の物差し。0 = 同じ形）。</summary>
    public float HandlingDistance { get; }

    public float Length { get; }

    public float Mass { get; }

    /// <summary>握る所（格子の座標）。</summary>
    public Vector3 Grip { get; }

    /// <summary>打つ端（格子の座標）。</summary>
    public Vector3 Tip { get; }

    /// <summary>握りの後ろの端の X（柄頭・石突）。</summary>
    public float RearTipX { get; }

    /// <summary>打つ端の表が曲がらない硬い物か（<see cref="Weapon.HasRigidFace"/>）。</summary>
    internal bool RigidFace { get; }

    /// <summary>手を置ける柄の範囲（格子の X）。</summary>
    public (float Min, float Max) Handle { get; }

    /// <summary>しなりの固さ [N/m]（しならない武器は null）。</summary>
    public float? Flex { get; }

    /// <summary>
    /// 武器の後ろの腕と体が、当たっている間に端へ伝えられる質量の上限 [kg]: 速さ v で進む手元と、体に止められた端の間のばね（固さ k）が、時間 t の間に伝える運動量 k·v·t²/2 を v で割った物。
    /// しならない武器は上限なし。
    /// </summary>
    public static float MassThroughFlex(WeaponKind kind) => Find(kind)?.Flex is { } k ? 0.5f * k * FlexContactSeconds * FlexContactSeconds : float.PositiveInfinity;

    /// <summary>
    /// 打撃のエネルギーのうち、体を潰す側へ行く割合: 武器のしなりと肉は直列のばねなので、同じ力で溜まるエネルギーは固さに反比例し、
    /// 肉の分は 武器の固さ ÷（武器の固さ + 肉の固さ）。しならない武器は 1（全部が体へ）、竹刀は 1% ほど（残りは竹刀が跳ね返って持ち帰る）。
    /// </summary>
    public static float CrushShare(WeaponKind kind) => Find(kind)?.Flex is { } k ? k / (k + TissueStiffness) : 1f;

    /// <summary>しなる武器を打ち込む速さの目安 [m/s]（竹刀の面打ちの剣先は 10〜15 m/s。有効打突の線 8 m/s の少し上）。</summary>
    private const float FlexStrikeSpeed = 12f;

    /// <summary>
    /// しなる武器が当たってから止まるまでに、しなりで進む距離 [m]: 接触の時間 T を半周期とするばねでは、力の山 = エネルギー ÷（v·T/2π）なので、その v·T/2π（≈ 1.9 cm）。
    /// 接触のモデルは「力 = エネルギー ÷ 止まる距離」なので、これが無いと、しなる竹刀が硬い棒として 1〜5 mm で止まり、剣先の細い所に力が集まって袖ごと骨を削った（2026-12-23）。
    /// </summary>
    private const float FlexGive = FlexStrikeSpeed * FlexContactSeconds / (2f * MathF.PI);

    /// <summary>しなる武器の材質の表: 体・ほかの武器と同じ表で、たわみにだけ <see cref="FlexGive"/> を足した物（強さ・重さ・色は同じ）。</summary>
    private static readonly Lazy<VoxelPalette> FlexPalette = new(() => new VoxelPalette([.. Enumerable.Range(0, BoxerAnatomy.Palette.Count)
        .Select(m => BoxerAnatomy.Palette[(byte)m]).Select(m => m with { Mechanics = m.MechanicsOrDefault with { Give = m.MechanicsOrDefault.Give + FlexGive } })]));

    /// <summary>
    /// 柄より先の形が、刃の向き（−Y）と背（+Y）で違うか（薙刀・斧・鉤。槍・叉・丸棒は同じ形）。違う物は、連続技の次の打ちで背から当てないように手を返す
    /// （<see cref="Motion.FlowForms.Build"/> の singleEdge）。種類の名前でなく、埋まったセルの左右の差から決まる。
    /// </summary>
    public bool OneSided { get; }

    /// <summary>研いだ刃の楔（刃の無い武器は null）。薄い所（刃）だけに効き、柄・峰の厚い所は面のまま。</summary>
    public EdgeSection? Edge { get; }

    /// <summary>
    /// 両手で握るときの、上の手と下の手（両手で握れなければ null）。間隔は振り方を借りる武器と同じ（型の左手の経路がその間隔で作ってある）。
    /// こん棒だけは片手の握りが下の手（組み込みと同じ）。
    /// </summary>
    public (Vector3 Top, Vector3 Bottom)? TwoHandGrips
    {
        get
        {
            if (!Weapon.CanTwoHand(Handling))
            {
                return null;
            }

            var apart = new Vector3(HandSpacingOf(Handling), 0f, 0f);
            if (Handling == WeaponKind.Staff)
            {
                return (Grip, Grip + apart); // 長柄: 右手が後ろ、左手がその前（六尺棒の基本の構えと同じ）
            }

            if (Handling != WeaponKind.WoodenClub)
            {
                return (Grip, Grip - apart);
            }

            return Grip.X + apart.X <= Handle.Max - HandInset + 1e-4f ? (Grip + apart, Grip) : null;
        }
    }

    /// <summary>登録した武器を番号から探す（組み込みの種類・登録していない番号は null）。</summary>
    public static WeaponDesign? Find(WeaponKind kind) => ((int)kind & CustomBit) != 0 && Registry.TryGetValue(kind, out var design) ? design : null;

    /// <summary>使える種類か（組み込みか、登録済みの武器）。記録・設定の値の検査に使う。</summary>
    public static bool IsKnown(WeaponKind kind) => Enum.IsDefined(kind) || Find(kind) is not null;

    /// <summary>武器のファイルを読み、形を作って確かめ、登録する。同じ中身なら前に作った物を返す。壊れていれば <see cref="InvalidDataException"/>。</summary>
    public static WeaponDesign Load(WeaponSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var file = WeaponFile.Parse(source.Json);
        byte[]? vox = null;
        if (source.VoxBase64 is { } text)
        {
            Require(text.Length <= (WeaponFile.MaxVoxBytes / 3 * 4) + 4, $"武器の .vox が大きすぎます（上限 {WeaponFile.MaxVoxBytes} バイト）。");
            try
            {
                vox = Convert.FromBase64String(text);
            }
            catch (FormatException e)
            {
                throw new InvalidDataException("武器の .vox の中身（base64）を読めません。", e);
            }
        }

        Require(file.Vox is null == vox is null, file.Vox is null ? "使われない .vox があります（weapon.json の vox に名前を書いてください）。" : $"vox: weapon/{file.Vox} がありません。");
        Require(file.Vox is null != file.Parts is null, "形は parts か vox のどちらか 1 つで書いてください。");

        // 決まった書き方へ直してから番号を作る（空白・改行・欄の順の違いで別の武器にならない）。
        var design = new WeaponDesign(file, new WeaponSource(file.ToJson(), vox is null ? null : Convert.ToBase64String(vox)), vox);
        var known = Registry.GetOrAdd(design.Kind, design);
        return known.Source == design.Source ? known
            : throw new InvalidDataException($"武器 '{design.Name}' と '{known.Name}' の番号がぶつかりました（中身を少し変えてください）。");
    }

    /// <summary>作ったままの格子（呼ぶたびに新しい物: 試合で壊れる）。</summary>
    public VoxelGrid Build()
    {
        var i = 0; // VoxelGrid は番号の順（x が最も速く回る）に 1 回ずつ聞く
        return new VoxelGrid(Flex is null ? BoxerAnatomy.Palette : FlexPalette.Value, _half, _dims, (_, _) => _cells[i++]);
    }

    /// <summary>柄の X（格子の座標）の所の太さ [m]。</summary>
    internal float HandleRadiusAt(float x) => _handleRadii[Math.Clamp((int)((x + _half.X) / (2f * _half.X) * _dims.X), 0, _dims.X - 1)];

    /// <summary>刃の断面が、実物の刃物の幅に収まるか。</summary>
    internal static WeaponEdge CheckEdge(WeaponEdge edge, string at)
    {
        Require(float.IsFinite(edge.Thickness) && float.IsFinite(edge.Bevel) && edge.Thickness >= MinBladeThickness && edge.Thickness <= 0.1f && edge.Bevel > 0f,
            $"{at}: 刃の thickness は {MinBladeThickness}〜0.1 m、bevel は正にしてください。");
        var tangent = 0.5f * edge.Thickness / edge.Bevel;
        Require(tangent >= MinEdgeTangent - 1e-4f,
            $"{at}: 刃の楔が鋭すぎます（厚さの半分 ÷ bevel = {tangent:0.###}、下限 {MinEdgeTangent}）。bevel を {0.5f * edge.Thickness / MinEdgeTangent:0.####} m 以下にしてください。");
        return edge;
    }

    private static ((int X, int Y, int Z) Dims, byte[] Cells, float OriginX, WeaponEdge? Edge) FromParts(WeaponFile file, float cell)
    {
        Require(file.Parts is { Length: > 0 and <= 128 }, "parts: 1〜128 個にしてください。");
        Require(file.Edge is null, "edge: .vox の形だけの欄です（部品の刃は plate の bevel で書いてください）。");
        var solids = file.Parts.Select(WeaponSolid.From).ToArray();
        var body = solids.Where(s => s.Material != 0).ToArray();
        Require(body.Length > 0, "parts: 中身のある部品がありません。");
        var (minX, maxX) = (body.Min(s => s.Min.X), body.Max(s => s.Max.X));

        // Y・Z は柄の芯をはさんで対称の箱・奇数のセル（真ん中の列が芯を通る。組み込みの剣と同じ）。
        int Odd(float reach) => (2 * (int)MathF.Ceiling(MathF.Max(0f, (reach / cell) - 0.5f - 1e-3f))) + 1;
        var reachY = body.Max(s => MathF.Max(MathF.Abs(s.Min.Y), MathF.Abs(s.Max.Y)));
        var reachZ = body.Max(s => MathF.Max(MathF.Abs(s.Min.Z), MathF.Abs(s.Max.Z)));
        Require(reachY <= MaxOffAxis && reachZ <= MaxOffAxis, $"柄の芯（Y = Z = 0）から {MaxOffAxis} m より外へ出ています。");
        Require(maxX - minX <= MaxLength + cell, $"全長 {maxX - minX:0.###} m は {MaxLength} m までにしてください。");
        var dims = (X: Math.Max(1, (int)MathF.Ceiling(((maxX - minX) / cell) - 1e-3f)), Y: Odd(reachY), Z: Odd(reachZ));
        CheckGrid(dims);
        var cells = new byte[dims.X * dims.Y * dims.Z];
        foreach (var solid in solids)
        {
            // 部品を囲む箱のセルだけを見る（板は 1 セルの厚さまで太るので、1 セル広く取る）。
            var (x0, x1) = Range(solid.Min.X - minX, solid.Max.X - minX, dims.X);
            var (y0, y1) = Range(solid.Min.Y + (0.5f * dims.Y * cell), solid.Max.Y + (0.5f * dims.Y * cell), dims.Y);
            var (z0, z1) = Range(solid.Min.Z + (0.5f * dims.Z * cell), solid.Max.Z + (0.5f * dims.Z * cell), dims.Z);
            for (var z = z0; z <= z1; z++)
            {
                for (var y = y0; y <= y1; y++)
                {
                    for (var x = x0; x <= x1; x++)
                    {
                        var p = new Vector3(minX + ((x + 0.5f) * cell), (y - (dims.Y / 2)) * cell, (z - (dims.Z / 2)) * cell);
                        if (solid.Contains(p, 0.5f * cell))
                        {
                            cells[x + (dims.X * (y + (dims.Y * z)))] = solid.Material;
                        }
                    }
                }
            }
        }

        // 研いだ板が何枚あっても楔は 1 つ（いちばん鈍い物: 鋭い小片を足しても、大きい刃が鋭くならない。docs/DEBT.md「オリジナルの武器」）。
        var edge = solids.OfType<WeaponSolid.Plate>().Select(p => p.Edge).OfType<WeaponEdge>().OrderByDescending(e => e.Thickness / e.Bevel).FirstOrDefault();
        return (dims, cells, minX + (0.5f * dims.X * cell), edge);

        (int From, int To) Range(float from, float to, int count) =>
            (Math.Clamp((int)MathF.Floor(from / cell) - 1, 0, count - 1), Math.Clamp((int)MathF.Ceiling(to / cell) + 1, 0, count - 1));
    }

    private static ((int X, int Y, int Z) Dims, byte[] Cells, float OriginX, WeaponEdge? Edge) FromVox(WeaponFile file, byte[] vox, float cell)
    {
        (int X, int Y, int Z) size;
        byte[] cells;
        try
        {
            (size, cells) = WeaponVoxelModel.ReadShape(vox);
        }
        catch (Exception e) when (e is EndOfStreamException or ArgumentException or OverflowException or IndexOutOfRangeException)
        {
            throw new InvalidDataException($"weapon/{file.Vox} を読めません: {e.Message}", e);
        }

        CheckGrid(size);
        Require(size.Y % 2 == 1 && size.Z % 2 == 1, $".vox の幅と厚さ（Y = {size.Y}・Z = {size.Z} セル）は奇数にしてください（真ん中の列が柄の芯）。");
        var allowed = Materials.Values.ToHashSet();
        var bad = cells.Where(m => !allowed.Contains(m)).Distinct().Select(m => BoxerAnatomy.Palette[m].Name).ToList();
        Require(bad.Count == 0, $".vox に武器で使えない材質の色があります: {string.Join("・", bad)}（使えるのは {string.Join("・", Materials.Keys.Where(k => k != "none"))}）。");
        return (size, cells, 0.5f * size.X * cell, file.Edge is { } edge ? CheckEdge(edge, "edge") : null);
    }

    private static void CheckGrid((int X, int Y, int Z) dims) =>
        Require((long)dims.X * dims.Y * dims.Z <= MaxGridCells, $"格子 {dims.X}×{dims.Y}×{dims.Z} が大きすぎます（上限 {MaxGridCells} セル。cell を粗くしてください）。");

    /// <summary>組み込みの武器の両手の間隔 [m]（片手の武器は 0）。</summary>
    private static float HandSpacingOf(WeaponKind handling)
    {
        if (!Weapon.CanTwoHand(handling))
        {
            return 0f;
        }

        var (top, bottom) = Weapon.TwoHandGripsOf(handling);
        return MathF.Abs(top.X - bottom.X);
    }

    /// <summary>その武器の振り方で、もう一方の手まで柄に収まるか（こん棒は片手でも振れるので問わない。長柄は左手が前、ほかは左手が後ろ）。</summary>
    private bool FitsHands(WeaponKind handling) =>
        handling == WeaponKind.Staff ? Grip.X + HandSpacingOf(handling) <= Handle.Max - HandInset + 1e-3f :
        handling == WeaponKind.WoodenClub || !Weapon.CanTwoHand(handling) || Grip.X - HandSpacingOf(handling) >= Handle.Min + HandInset - 1e-3f;

    /// <summary>
    /// 柄より先の埋まったセルのうち、柄の芯について刃の側と背の側をひっくり返すと重ならない割合（0 = 同じ形）。槍・叉・丸棒は格子の端数の数 % まで、薙刀・斧・鉤は 2 割を超える。
    /// </summary>
    private float MirrorMismatch(VoxelGrid grid)
    {
        var (all, alone) = (0, 0);
        for (var x = 0; x < _dims.X; x++)
        {
            for (var y = 0; y < _dims.Y; y++)
            {
                for (var z = 0; z < _dims.Z; z++)
                {
                    if (_cells[x + (_dims.X * (y + (_dims.Y * z)))] != 0 && grid.CellCenter(x, y, z).X > Handle.Max)
                    {
                        all++;
                        alone += _cells[x + (_dims.X * (_dims.Y - 1 - y + (_dims.Y * z)))] == 0 ? 1 : 0;
                    }
                }
            }
        }

        return all == 0 ? 0f : (float)alone / all;
    }

    /// <summary>+X の端の点（端の 1 列の埋まったセルのうち、柄の芯にいちばん近い所の外の面）。</summary>
    private Vector3 FarEnd(VoxelGrid grid)
    {
        for (var x = _dims.X - 1; x >= 0; x--)
        {
            var column = from y in Enumerable.Range(0, _dims.Y)
                         from z in Enumerable.Range(0, _dims.Z)
                         where _cells[x + (_dims.X * (y + (_dims.Y * z)))] != 0
                         select grid.CellCenter(x, y, z);
            if (column.OrderBy(c => MathF.Abs(c.Y) + MathF.Abs(c.Z)).Cast<Vector3?>().FirstOrDefault() is { } end)
            {
                return new Vector3(end.X + (0.5f * grid.CellSize.X), end.Y, 0f);
            }
        }

        throw new InvalidDataException("形が空です。");
    }

    /// <summary>X の列ごとの、軸から埋まったセルの外の面までの距離（Y・Z の広い方）。手を置く柄の範囲では、握れる太さか確かめる。</summary>
    private float[] Radii(VoxelGrid grid, float cell)
    {
        var radii = new float[_dims.X];
        var (cy, cz) = (_dims.Y / 2, _dims.Z / 2);
        for (var x = 0; x < _dims.X; x++)
        {
            bool Filled(int y, int z) => y >= 0 && y < _dims.Y && z >= 0 && z < _dims.Z && _cells[x + (_dims.X * (y + (_dims.Y * z)))] != 0;
            for (var k = Math.Max(cy, cz); k >= 0; k--)
            {
                if (Filled(cy - k, cz) || Filled(cy + k, cz) || Filled(cy, cz - k) || Filled(cy, cz + k))
                {
                    radii[x] = (k + 0.5f) * cell;
                    break;
                }
            }

            var center = grid.CellCenter(x, 0, 0).X;
            Require(center < Handle.Min || center > Handle.Max || (radii[x] >= MinHandleRadius && radii[x] <= MaxHandleRadius),
                $"handle の範囲の柄の太さ（芯から {radii[x]:0.####} m）が {MinHandleRadius}〜{MaxHandleRadius} m の外です。柄は Y = Z = 0 を通し、鍔・刃は handle の外に置いてください。");
        }

        return radii;
    }

    private static string CheckName(string? name) =>
        name is { Length: > 0 and <= 24 } && name.Trim() == name && !name.Any(char.IsControl) ? name : throw new InvalidDataException("name: 1〜24 文字（前後の空白・制御文字なし）にしてください。");

    private static void Require([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok, string message)
    {
        if (!ok)
        {
            throw new InvalidDataException(message);
        }
    }
}
