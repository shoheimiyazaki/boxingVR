using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics;
using Aigis.Physics.Voxels;
using Aigis.Render.Voxels;
using MiniRing.Voxels;

namespace MiniRing.Weapons;

/// <summary>
/// ボクセルでできた武器 1 本（または折れた破片）。長さはローカル X（+X が切っ先・打つ側）、剣の刃の幅は Y、厚さは Z。
/// 物理の箱の当たり判定はリング（床）とだけぶつかり、体や他の武器とはボクセル同士で当たる（<see cref="VoxelContact"/>）。
/// </summary>
public sealed partial class Weapon
{
    private HandSkinTint? _skinTint;
    private Vector4 _skinTintColor;

    private Weapon(WeaponKind kind, VoxelBody body, bool initializeHand = true)
    {
        Kind = kind;
        Body = body;
        _grids = [body];
        Volume = VoxelVolume.For(body.Grid);
        if (kind == WeaponKind.Fist && initializeHand)
        {
            _motion = new HandMotion(HandSkeleton.PoseOf(HandShape.Seiken));
            HandState = new BareHandState().Placed(_motion.Pose, out var grid);
            Body.ReplaceGrid(grid);
            Volume = VoxelVolume.For(Body.Grid);
        }
    }

    public WeaponKind Kind { get; }

    /// <summary>
    /// 物の格子（握りの位置などの武器のローカル座標はこの格子の中心からの値）。素手（<see cref="WeaponKind.Fist"/>）では、Body が手の格子そのもの
    /// （<see cref="HandState"/>）で、<see cref="Hands"/> は空: 手だけで物が無いので、手を別の格子に分けず、今の形のまま 1 つのモデルにまとめる。
    /// </summary>
    public VoxelBody Body { get; }

    private readonly List<WeaponHand> _hands = [];
    private VoxelBody[] _grids;

    /// <summary>物の格子に重ねた手の格子（はめる物・握る物の中の手。追加した順で固定）。素手は空（<see cref="Body"/> を参照）。</summary>
    public IReadOnlyList<WeaponHand> Hands => _hands;

    /// <summary>
    /// 同じ剛体に乗った全ての格子: 物の格子（<see cref="Body"/>）が先頭、続いて <see cref="Hands"/> の順。当たり・削れ・描画・チェックサムは
    /// この順（固定）で全ての格子について行う。手が無ければ <see cref="Body"/> 1 つ。
    /// </summary>
    public IReadOnlyList<VoxelBody> Grids => _grids;

    /// <summary>
    /// 手の格子 <paramref name="grid"/>（中心が武器のローカルの <paramref name="gridCenterLocal"/>）を、この武器の剛体に重ねる。
    /// 剛体の質量と当たりの箱は物と手の和になる（<see cref="VoxelBody.AddCompanion"/>）。<paramref name="massPerCell"/> は手の 1 セルの質量 [kg]
    /// （null なら物の格子と同じ）。
    /// </summary>
    internal WeaponHand AddHand(VoxelGrid grid, BareHandState state, Vector3 gridCenterLocal, float? massPerCell = null)
    {
        var hand = new WeaponHand(Body.AddCompanion(grid, gridCenterLocal, massPerCell), state);
        _hands.Add(hand);
        _grids = [Body, .. _hands.Select(h => h.Body)];
        return hand;
    }

    private readonly List<(object Owner, Hand Hand, WeaponHand Grip)> _gripHands = [];

    /// <summary>手に持つ物を握ったことのある拳（持ち主・手・格子。今は放している手も含む: <see cref="WeaponHand.Occupied"/>）。</summary>
    internal List<(object Owner, Hand Hand, WeaponHand Grip)> GripHands => _gripHands;

    /// <summary>
    /// <see cref="Grids"/> の <paramref name="index"/> 番目が、手に持つ物を握っている拳（<see cref="GripHandFor"/>）の格子か。拳は持ち主の手なので、
    /// 持ち主の体・持ち主のほかの物とは打ち合わない（素手の拳と同じ）。はめる物の中の手は物の一部として今まで通り。
    /// </summary>
    public bool IsHandGrid(int index) => index > 0 && !IsWorn(Kind);

    /// <summary>
    /// 手に持つ物（<see cref="IsWorn"/> でない）を握る拳の格子（<see cref="GripHand"/>）: 持ち主 <paramref name="owner"/> の手 <paramref name="hand"/> の分。
    /// 初めて握ったときに空の格子として重ね（<see cref="Hands"/> の終わりへ。以後その手の分はずっと同じ格子）、握っている間だけ組織を置く
    /// （<see cref="WeaponHand.Fill"/>・<see cref="WeaponHand.Empty"/>）。<paramref name="create"/> が false で、まだ無ければ null。
    /// </summary>
    internal WeaponHand? GripHandFor(object owner, Hand hand, bool create)
    {
        foreach (var (o, h, grip) in _gripHands)
        {
            if (ReferenceEquals(o, owner) && h == hand)
            {
                return grip;
            }
        }

        if (!create || IsPiece)
        {
            return null;
        }

        if (IsWorn(Kind))
        {
            throw new InvalidOperationException($"{Kind} は手にはめる物で、手を中に持っています。");
        }

        var empty = GripHand.EmptyGrid(HandleObliqueOf(Kind));
        var added = AddHand(empty, new BareHandState(), GripHand.CenterLocal(GripOf(Kind).X));
        added.Body.CarriesNoMass = true; // 握る手の質量は前腕の側（BoxerBody.SetHandMass）
        Body.UpdateMass();
        added.MarkEmpty();
        _gripHands.Add((owner, hand, added));
        return added;
    }

    /// <summary>
    /// 素手の拳（<see cref="WeaponKind.Fist"/>）の組織を、台帳 <paramref name="ledger"/>（武器を握っていた手の傷のまま）に置き換える
    /// （武器を放した手に拳をはめ直す: 手の傷は手と一緒に残る）。素手の拳でなければ何もしない。
    /// </summary>
    internal void RestoreHand(BareHandState ledger)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        if (Kind != WeaponKind.Fist || _motion is null)
        {
            return;
        }

        HandState = ledger.WithShape(HandShape.Seiken).Placed(_motion.Pose, out var grid);
        Body.ReplaceGrid(grid);
        Volume = VoxelVolume.For(Body.Grid);
        Body.UpdateMass();
    }

    /// <summary>描画用の 3D テクスチャ。</summary>
    public VoxelVolume Volume { get; private set; }

    public BareHandState? HandState { get; private set; }

    private readonly HandMotion? _motion;
    private float[] _strength = [];
    private (VoxelGrid Grid, int Version) _strengthOf;

    /// <summary>
    /// 手形を指令する（<see cref="BoxingGame"/> が毎歩呼ぶ）。手の関節は目標の曲げ角（<see cref="HandSkeleton.PoseOf"/>）を、バネ・ダンパ（<see cref="HandMotion"/>）で
    /// <paramref name="dt"/> 秒ぶん追う: 手形を変えるには時間がかかり、骨の欠けた指は力が入らない。関節の角度がセル 1 つぶん動くたびに、
    /// 親セルを節の向きに沿って置き直す（損傷は台帳のまま）。<paramref name="dt"/> が 0 以下なら、一気に目標の姿勢へ（損傷に依らない）。
    /// </summary>
    public void SetHandShape(HandShape shape, float dt = 0f)
    {
        if (!Enum.IsDefined(shape))
        {
            throw new ArgumentOutOfRangeException(nameof(shape));
        }

        if (HandState is null || _motion is null)
        {
            return;
        }

        var target = HandSkeleton.PoseOf(shape);
        if (dt <= 0f)
        {
            _motion.Snap(target);
        }
        else
        {
            var settled = _motion.Step(target, dt, BoneStrength());
            var drift = _motion.MaxDifference(HandState.Pose);
            if (drift < ReplaceAngle && !(settled && drift > 1e-6f))
            {
                if (HandState.Shape != shape)
                {
                    HandState = HandState.WithShape(shape);
                }

                return;
            }
        }

        if (HandState.Shape == shape && _motion.MaxDifference(HandState.Pose) < 1e-6f)
        {
            return;
        }

        HandState = HandState.Capture(Body.Grid).WithShape(shape).Placed(_motion.Pose, out var grid);
        Body.ReplaceGrid(grid);
        Volume = VoxelVolume.For(Body.Grid);
    }

    /// <summary>
    /// 打つ面の点: 手の骨格のいまの置き場（残っているセル）のうち、向き <paramref name="direction"/>（手の格子のローカル）に最も前にあるセル
    /// （前から半セル以内）の重心から、握りの点（<see cref="HandSkeleton.Wrist"/>）までのずれ。手形ごとに分けず、関節角が決めた形から 1 つの式で出す
    /// （貫手は指先、正拳は拳頭、掌底は掌の根元、裏拳は手の甲）。手の無い物（グローブなど）は null。
    /// </summary>
    public Vector3? StrikeOffset(Vector3 direction)
    {
        if (HandState is null || direction.LengthSquared() < 1e-12f)
        {
            return null;
        }

        var cells = StrikeCells(HandState);
        var unit = Vector3.Normalize(direction);
        var front = float.NegativeInfinity;
        foreach (var c in cells)
        {
            front = MathF.Max(front, Vector3.Dot(c, unit));
        }

        var sum = Vector3.Zero;
        var count = 0;
        foreach (var c in cells)
        {
            if (Vector3.Dot(c, unit) >= front - (0.5f * HandSkeleton.Cell))
            {
                sum += c;
                count++;
            }
        }

        return count == 0 ? null : (sum / count) - HandSkeleton.Wrist;
    }

    /// <summary><see cref="StrikeCells"/> の答えと、出したときの手の置き場・格子・格子の版。</summary>
    private (IReadOnlyList<int> Place, VoxelGrid Grid, int Version, Vector3[] Cells)? _strikeCells;

    /// <summary>
    /// 打つ面の点になりうる手のセルの中心（置き場の順）。素手の人の両手が毎歩使うので、手が動く・削れるまで使い回す。
    /// 6 つの隣がどれも残っている手のセルは入れない: 向きの成分のうち 1 つは 1/√3 以上なので、隣のセルが必ず 0.57 セル以上前にあり、「前から半セル以内」に入らない。
    /// </summary>
    private Vector3[] StrikeCells(BareHandState hand)
    {
        var grid = Body.Grid;
        var place = hand.Placement;
        if (_strikeCells is { } known && ReferenceEquals(known.Place, place) && ReferenceEquals(known.Grid, grid) && known.Version == grid.GeometryVersion)
        {
            return known.Cells;
        }

        var filled = new HashSet<(int X, int Y, int Z)>();
        foreach (var cell in place)
        {
            if (grid.MaterialAt(cell) != 0)
            {
                filled.Add(grid.Coordinates(cell));
            }
        }

        var cells = new List<Vector3>();
        foreach (var cell in place)
        {
            var (x, y, z) = grid.Coordinates(cell);
            var enclosed = filled.Contains((x - 1, y, z)) && filled.Contains((x + 1, y, z)) && filled.Contains((x, y - 1, z))
                && filled.Contains((x, y + 1, z)) && filled.Contains((x, y, z - 1)) && filled.Contains((x, y, z + 1));
            if (grid.MaterialAt(cell) != 0 && !enclosed)
            {
                cells.Add(grid.CellCenter(x, y, z));
            }
        }

        var result = cells.ToArray();
        _strikeCells = (place, grid, grid.GeometryVersion, result);
        return result;
    }

    /// <summary>
    /// 手の目標へ運ぶ点の、握りの点（手首）からのずれ（物のローカル）を返す関数。手の格子を持つ物は打つ面の点（<see cref="StrikeOffset"/>）、
    /// グローブは芯（拳の代わり）の中心: 入力の手の目標は「拳の所」で、手首はその後ろに来る（体の版 108 でグローブの拳が手首の前へ出た）。
    /// どちらも持たない物（鎌）は null（手首を目標へ）。
    /// </summary>
    public Func<Vector3, Vector3?>? StrikeReach => HandState is not null ? StrikeOffset : Kind == WeaponKind.Glove ? static _ => GloveFistOffset : null;

    /// <summary>中の拳の真ん中の、握りの点（手首）からのずれ（物のローカル）。グローブだけ（芯の中心）。ほかは null（拳の点は手首のまま）。</summary>
    public Vector3? FistOffset => Kind == WeaponKind.Glove ? GloveFistOffset : null;

    /// <summary>グローブの芯の中心の、手首（握りの点）からのずれ。</summary>
    private static Vector3 GloveFistOffset => new(GloveCoreCenter.X - GloveWristAt, 0f, 0f);

    /// <summary>
    /// 親セルを置き直す関節角のずれ [rad]: 指先がセル 1 つぶん動く角度（セル ÷ 中指の長さ）。これより細かいずれは、
    /// セルの置き場が変わらない。
    /// </summary>
    private static readonly float ReplaceAngle = HandSkeleton.Cell / HandSkeleton.MiddleFingerLength;

    /// <summary>関節ごとの骨の強さ（<see cref="BareHandState.Part"/> の最も傷んだ骨のセルの残り。格子が変わったときだけ数え直す）。</summary>
    private float[] BoneStrength()
    {
        if (_strengthOf.Grid != Body.Grid || _strengthOf.Version != Body.Grid.Version)
        {
            var state = HandState!.Capture(Body.Grid);
            var palm = state.Part(BareHandState.FingerCount, FingerSegment.Palm).BoneWeakest;
            var strength = new float[HandPose.JointCount];
            strength[0] = palm;
            strength[1] = palm;
            for (var f = 0; f < BareHandState.FingerCount; f++)
            {
                for (var j = 0; j < 3; j++)
                {
                    strength[2 + (f * 3) + j] = state.Part(f, (FingerSegment)j).BoneWeakest;
                }
            }

            _strength = strength;
            _strengthOf = (Body.Grid, Body.Grid.Version);
        }

        return _strength;
    }

    /// <summary>この武器を描く指示（格子の変化をテクスチャへ写す）。<paramref name="skin"/> があれば、素手の拳（手の皮膚）をその肌の色で描く。</summary>
    public VoxelVolumeDraw Draw(HandSkinTint? skin = null)
    {
        Volume.Sync(Body.Grid, skin?.Key ?? 0, skin?.Recolor);
        return new VoxelVolumeDraw(Volume, VoxelVolume.CellToWorld(Body.Grid, Body.GridToWorld()));
    }

    /// <summary><paramref name="grid"/> がこの武器の剛体に乗った格子（物か手）か。割り当てなし。</summary>
    public bool Carries(VoxelBody grid)
    {
        for (var i = 0; i < _grids.Length; i++)
        {
            if (_grids[i] == grid)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// この武器の全ての格子（物 → 手の順）を描く指示を <paramref name="draws"/> へ足す。<paramref name="skinColor"/> は持ち主の体の肌の色
    /// （<see cref="BoxerBody.SkinColor"/>）。あれば、手の皮膚をその色で描く（顔・首・体と手の肌をそろえる。見た目だけ）。
    /// </summary>
    public void AddDraws(List<VoxelVolumeDraw> draws, Vector4? skinColor = null, MiniRing.Body.Morphology? form = null)
    {
        ArgumentNullException.ThrowIfNull(draws);
        if (Kind == WeaponKind.SickleClaw && form is not null)
        {
            draws.Add(Draw(_clawTint ??= new HandSkinTint(form))); // 体から生えた鎌: 持ち主は替わらない
            return;
        }

        if (skinColor is { } color && (_skinTint is null || _skinTintColor != color))
        {
            (_skinTint, _skinTintColor) = (new HandSkinTint(color), color);
        }

        var tint = skinColor is null ? null : _skinTint;
        if (Firearm is { } firearm)
        {
            firearm.AddDraws(draws, Body.Grid, Body.GridToWorld(), HeldMagazineAt);
        }
        else
        {
            draws.Add(Draw(tint));
        }

        for (var i = 0; i < _hands.Count; i++)
        {
            draws.Add(_hands[i].Draw(tint));
        }

        if (Plasma is { Lit: true } plasma)
        {
            draws.Add(plasma.Draw(Body.GridToWorld()));
        }
    }

    private HandSkinTint? _clawTint;
    private int[][]? _mouthSlices;
    private int _mouthVersion = -1;
    private bool _mouthIntact = true;

    /// <summary>
    /// 刃の口（柄の先の鋼の筒、<c>SaberEmitterLength</c> の長さ）が刃を閉じ込められるか: 筒の輪切り（セルの 1 層）のうち、作ったときの形のまま
    /// 1 つでも全セルが残っている層があれば閉じ込められる。層のセルが 1 つでも欠ければその層は閉じ込められず、どの層も欠ければ刃は保てない
    /// （口が焼かれる・斬られる・折れて飛ぶ）。格子が変わったときだけ数え直す。ライトセーバー以外は常に true。
    /// </summary>
    public bool MouthIntact
    {
        get
        {
            if (_mouthSlices is not { } slices)
            {
                return true;
            }

            var grid = Body.Grid;
            if (grid.Version == _mouthVersion)
            {
                return _mouthIntact;
            }

            _mouthVersion = grid.Version;
            _mouthIntact = false;
            foreach (var slice in slices)
            {
                var whole = true;
                foreach (var index in slice)
                {
                    if (grid.MaterialAt(index) == 0)
                    {
                        whole = false;
                        break;
                    }
                }

                if (whole)
                {
                    _mouthIntact = true;
                    break;
                }
            }

            return _mouthIntact;
        }
    }

    /// <summary>作ったときの口の筒の、輪切りごとのセルの番号（筒の半径の中に中心があるセル）。</summary>
    private static int[][] MouthSlices(VoxelGrid grid)
    {
        var (nx, ny, nz) = grid.Dimensions;
        var slices = new List<int[]>();
        for (var x = 0; x < nx; x++)
        {
            var cells = new List<int>();
            var inSpan = false;
            for (var z = 0; z < nz; z++)
            {
                for (var y = 0; y < ny; y++)
                {
                    var c = grid.CellCenter(x, y, z);
                    inSpan = c.X <= SaberBladeFrom && c.X >= SaberBladeFrom - SaberEmitterLength;
                    if (!inSpan)
                    {
                        continue;
                    }

                    if ((c.Y * c.Y) + (c.Z * c.Z) <= SaberEmitterRadius * SaberEmitterRadius && grid.At(x, y, z) != 0)
                    {
                        cells.Add(grid.Index(x, y, z));
                    }
                }
            }

            if (cells.Count > 0)
            {
                slices.Add([.. cells]);
            }
        }

        return [.. slices];
    }

    /// <summary>ライトセーバーの刃（<see cref="WeaponKind.Lightsaber"/> の、折れていない物だけ）。ほかは null。</summary>
    public PlasmaBlade? Plasma { get; private set; }

    /// <summary>銃の仕掛け（銃の、折れていない物だけ）。ほかは null。</summary>
    public Firearm? Firearm { get; private set; }

    /// <summary>空いた手が持っている弾倉を描く所（弾倉の抜けた銃。格子のローカル → ワールド）。持っていなければ null。描くだけ。</summary>
    internal Matrix4x4? HeldMagazineAt { get; set; }

    /// <summary>弾を撃つ武器（拳銃・ショットガン・サブマシンガン）か。握り・形の種類の一覧の近道（CLAUDE.md §8）で、弾と反動の式は分けない。</summary>
    public static bool IsFirearm(WeaponKind kind) => kind is >= WeaponKind.Pistol and <= WeaponKind.AntiMaterielRifle;

    /// <summary>添える手の柄の向き（物の X と違う分の回転）。銃だけが持つ。</summary>
    internal static Quaternion? SupportTurnOf(WeaponKind kind) => IsFirearm(kind) ? FirearmSpec.For(kind).SupportTurn : null;

    /// <summary>折れて飛んだ破片を、同じ種類の武器として包む。</summary>
    internal static Weapon PieceOf(WeaponKind kind, VoxelBody piece) => new(kind, piece, initializeHand: false) { IsPiece = true };

    /// <summary>折れて飛んだ破片か（格子の座標が元の武器と違い、柄の範囲・握る所の値が当てはまらないので、握る拳は置かない: 球のまま）。</summary>
    public bool IsPiece { get; private init; }

    /// <summary>
    /// 武器を <paramref name="world"/> に置く。質量はボクセルの材質の密度 × 体積の合計（剛体の箱は格子の大きさ）。
    /// </summary>
    public static Weapon Create(PhysicsWorld world, WeaponKind kind, Vector3 position, Quaternion orientation) =>
        Create(world, kind, Build(kind), position, orientation);

    /// <summary>
    /// 手にはめる物（<see cref="IsWorn"/>）を置く。<paramref name="leather"/> はグローブと籠手の革の材質（コーナーの色:
    /// <see cref="BoxerAnatomy.RedGlove"/> か <see cref="BoxerAnatomy.BlueGlove"/>。革を使わない物では使わない）。
    /// </summary>
    public static Weapon CreateWorn(PhysicsWorld world, WeaponKind kind, byte leather, Vector3 position, Quaternion orientation, bool mirrored = false)
    {
        if (!IsWorn(kind))
        {
            throw new ArgumentException($"{kind} は手にはめる物ではありません。", nameof(kind));
        }

        return Create(world, kind, Build(kind, leather, WeaponVoxelOverrides.Shipped, mirrored), position, orientation, mirrored);
    }

    /// <summary>
    /// 左右が非対称な形（トンファーの棒は拳の片側にある）を、左右の手で鏡にするか。左の手の物は拳の幅の向き（Z）を裏返して作る
    /// （手の座標は左右とも同じ向きの回転で付くので、そのままだと棒が一方では外側・他方では内側になる）。左右が対称な物は裏返さない。
    /// </summary>
    public static bool MirroredOn(WeaponKind kind, Hand hand) => (kind is WeaponKind.Tonfa or WeaponKind.SickleClaw) && hand == Hand.Left;

    /// <summary>
    /// 手にはめる物か（グローブ・素手の拳・メリケンサック・カタール・籠手・トンファー）。はめた物は拳から離れず、拳の打撃（パンチ）として数え、
    /// 握った本人の体・同じ人のもう一方の手にはめた物とは当たらない。
    /// </summary>
    public static bool IsWorn(WeaponKind kind) => kind is WeaponKind.Glove or WeaponKind.Fist or WeaponKind.KnuckleDuster or WeaponKind.Katar or WeaponKind.Gauntlet or WeaponKind.Tonfa or WeaponKind.Shield or WeaponKind.SickleClaw;

    private static Weapon Create(PhysicsWorld world, WeaponKind kind, VoxelGrid grid, Vector3 position, Quaternion orientation, bool mirrored = false)
    {
        ArgumentNullException.ThrowIfNull(world);
        var id = world.AddDynamicBox(position, orientation, grid.HalfExtents, MassOf(grid));
        if (WornHandOf(kind) is not { } spec)
        {
            var plain = new Weapon(kind, new VoxelBody(world, id, grid) { Edge = EdgeOf(kind) }) { Plasma = kind == WeaponKind.Lightsaber ? new PlasmaBlade() : null };
            if (plain.Plasma is not null)
            {
                plain._mouthSlices = MouthSlices(grid);
            }

            if (IsFirearm(kind))
            {
                plain.Firearm = new Firearm(kind, grid);
            }

            return plain;
        }

        // 手にはめる物: 物の格子と中の手の格子（素手と同じ手のモデル）を同じ剛体に重ねる。質量は材質の密度 × 体積の和
        // （materialMass: 手の組織の材質の密度も数える。セル数に比例させると、細かい物のセルと粗い手のセルが同じ重さになってしまう）。
        var weapon = new Weapon(kind, new VoxelBody(world, id, grid, materialMass: true));
        var state = new BareHandState().Placed(spec.Pose, out var handGrid, spec.Held);
        weapon.AddHand(handGrid, state, HandCenterLocal(kind, mirrored));
        return weapon;
    }

    /// <summary>形を指定して置く（寸法を変えた竹の的など、<see cref="Build(WeaponKind)"/> の既定の形でない物。質量・剛体は <see cref="Create(PhysicsWorld, WeaponKind, Vector3, Quaternion)"/> と同じ式）。</summary>
    public static Weapon CreateShaped(PhysicsWorld world, WeaponKind kind, VoxelGrid grid, Vector3 position, Quaternion orientation) =>
        IsWorn(kind) ? throw new ArgumentException($"{kind} は手にはめる物です。", nameof(kind)) : Create(world, kind, grid, position, orientation);

    /// <summary>武器 <paramref name="kind"/> を作ったときの質量 [kg]（<see cref="Create(PhysicsWorld, WeaponKind, Vector3, Quaternion)"/> と同じ格子・同じ式）。</summary>
    public static float MassOf(WeaponKind kind) => MassOf(Build(kind));

    /// <summary>格子の質量 [kg]: ボクセルの材質の密度 × 体積の合計。</summary>
    internal static float MassOf(VoxelGrid grid)
    {
        var mass = 0f;
        for (var m = 1; m < grid.Palette.Count; m++)
        {
            mass += grid.Remaining((byte)m) * grid.CellVolume * grid.Palette[(byte)m].MechanicsOrDefault.Density;
        }

        return mass;
    }

    /// <summary>
    /// 片手で握る所（武器のローカル）: 剣は握りの真ん中、棍棒は握りの端から 4.2cm、両手持ちの刀剣は上の手（鍔の下）の所。
    /// </summary>
    public static Vector3 GripOf(WeaponKind kind, bool mirrored = false) => kind switch
    {
        WeaponKind.IronSword => new Vector3((GuardFrom + PommelAt) * 0.5f, 0f, 0f),
        WeaponKind.WoodenClub => new Vector3(-ClubHalfLength + 0.04225f, 0f, 0f),
        WeaponKind.Katana or WeaponKind.Lightsaber or WeaponKind.Longsword or WeaponKind.Staff or WeaponKind.Jo or WeaponKind.Bat => TwoHandGripsOf(kind).Top,
        WeaponKind.Glove => new Vector3(GloveWristAt, 0f, 0f) - GloveBounds.Center, // 手首（腕の先が手を握る点）。拳の代わりの芯は手首の前（GloveWristAt）
        WeaponKind.SickleClaw => SickleClawShape.Grip,
        _ when IsFirearm(kind) => FirearmSpec.For(kind).Grip,
        _ when WeaponDesign.Find(kind) is { } made => made.Grip,
        _ when PropShapes.IsProp(kind) => PropShapes.Grip(kind),
        WeaponKind.Fist => HandSkeleton.Wrist, // 腕の先が手を握る所（手首）
        WeaponKind.KnuckleDuster or WeaponKind.Katar or WeaponKind.Gauntlet or WeaponKind.Tonfa or WeaponKind.Shield => HandSkeleton.Wrist - WornBoundsOf(kind, mirrored).Center, // 中の手の手首（腕の先が手を握る点）
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "知らない武器です。"),
    };

    /// <summary>
    /// 手に持つ物（はめる物でない: 剣・刀・ロングソード・棍棒・バット・棒・杖）の、握る拳が置ける柄の範囲（ローカル X の最小・最大 [m]）。
    /// 拳は鍔・刀身へ食い込まない（鍔の手前まで）。柄頭の側は物の端まで（両手で握る長剣の下の手は柄頭を包む）。刃も鍔も無い棍棒・棒は全長。
    /// </summary>
    internal static (float Min, float Max) HandleSpanOf(WeaponKind kind) => kind switch
    {
        WeaponKind.IronSword => (-SwordHalfLength, GuardFrom),
        WeaponKind.Katana or WeaponKind.Lightsaber => (-KatanaHalfLength, KatanaGuardAt - KatanaTsubaHalf),
        WeaponKind.Longsword => (-LongHalfLength, LongGuardAt - LongGuardHalfThick),
        WeaponKind.WoodenClub or WeaponKind.Bat => (-ClubHalfLength, ClubHalfLength),
        WeaponKind.Staff or WeaponKind.Jo => (-RodOf(kind).HalfLength, RodOf(kind).HalfLength),
        _ when IsFirearm(kind) => FirearmSpec.For(kind).HandleSpan,
        _ when PropShapes.IsProp(kind) => PropShapes.HandleSpan(kind),
        _ when WeaponDesign.Find(kind) is { } made => made.Handle,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "手に持つ物だけ（はめる物は手を中に持つ）。"),
    };

    /// <summary>
    /// 柄のローカル X = <paramref name="x"/> の所の太さ（軸からの半径 [m]）。握る拳の指はこの外を巻く（<see cref="GripHand"/>）。
    /// 刀の柄は楕円なので、広い方（刃の向き）の半径。
    /// </summary>
    internal static float HandleRadiusAt(WeaponKind kind, float x) => kind switch
    {
        WeaponKind.IronSword => GripRadius,
        WeaponKind.Katana or WeaponKind.Lightsaber => KatanaGripHalfWidth,
        WeaponKind.Longsword => LongGripRadius,
        WeaponKind.WoodenClub or WeaponKind.Bat => ClubGripRadius + ((ClubHeadRadius - ClubGripRadius) * MathF.Pow(Math.Clamp((x + ClubHalfLength) / (2f * ClubHalfLength), 0f, 1f), 2f)),
        WeaponKind.Staff or WeaponKind.Jo => RodOf(kind).Radius,
        _ when IsFirearm(kind) => FirearmSpec.For(kind).HandleRadius,
        _ when PropShapes.IsProp(kind) => PropShapes.HandleRadius(kind),
        _ when WeaponDesign.Find(kind) is { } made => made.HandleRadiusAt(x),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "手に持つ物だけ（はめる物は手を中に持つ）。"),
    };

    /// <summary>
    /// 柄を上から添えて握る武器か（<see cref="GripHand"/>: 柄が掌を斜めに横切り、手首に人の可動域の止めが付く。体の版 131）。今は両手の剣（日本刀・ロングソード）だけ:
    /// 片手剣・こん棒・バット・棒は前の握り（拳を柄に沿わせる、<see cref="AlongGripHand"/>）のまま。片手の構え・型の経路が手首の可動域の中に収まって
    /// いない（こん棒の片手の構えで首・胸に触れ続け、片手剣の構えで胸を削った）ので、経路を測り直してから移す（DEBT「握る拳の形と向き」）。
    /// </summary>
    public static bool HeldFromAbove(WeaponKind kind) => IsFirearm(kind) || HandlingOf(kind) is WeaponKind.Katana or WeaponKind.Longsword;

    /// <summary>
    /// 上から添える握り（<see cref="HeldFromAbove"/>）で、柄が掌を斜めに渡る角 [rad]（<see cref="GripHand"/>: 手首が中立のとき刃と前腕のなす角は 90° − この角）。
    /// 刀の柄は掌を深く斜めに渡る（人さし指の第 2 関節から小指球へ）ので 35°: 15° では刃と前腕のなす角が尺屈しきっても 45° より狭まらず、切先を前へ
    /// 向ける構え・突きで前腕のひねりが止め（80°）に張り付き、逆袈裟・逆胴の振りかぶりで刃が自分の脚・胴へ向いた（自傷 51・76 セル）。35° で 0 セル、
    /// 肩と胴の割合は面 .49 → .66・小手 .62 → .79（wristcard jin 種 1、25°・45° より良い、2026-12-16）。ロングソードは手の格子の段からの 15°
    /// （<see cref="GripHand.DefaultObliqueRadians"/>）のまま: 型の経路（26 型）が 15° で作ってあり、35° にすると面の肩と胴の割合 .62 → .42・突き .57 → .19 と
    /// 手首で振る形に落ち、床の相手への振りかぶりが頭の上へ出なかった（wristcard konrad 種 1）。経路を作り直すまで（DEBT「握る拳の形と向き」）。
    /// </summary>
    public static float HandleObliqueOf(WeaponKind kind) => IsFirearm(kind) ? 0f : HandlingOf(kind) is WeaponKind.Katana ? 35f * MathF.PI / 180f : GripHand.DefaultObliqueRadians;

    /// <summary>
    /// 扱い（型・握り・構え・ボットの教科書）の上で同じ種類の武器: ライトセーバーは柄の寸法・握る所・切っ先が刀と同じなので刀（型の経路・教科書・受けの表を
    /// そのまま使う）、ファイルから作った武器はファイルの振り方の借り先（<see cref="WeaponDesign.Handling"/>）。ほかはその種類のまま。形と材質（当たり・重さ）は種類ごと（<see cref="Build(WeaponKind)"/>）で、扱いだけを寄せる。
    /// </summary>
    public static WeaponKind HandlingOf(WeaponKind kind) => kind == WeaponKind.Lightsaber ? WeaponKind.Katana : WeaponDesign.Find(kind)?.Handling ?? kind;

    /// <summary><see cref="HandlingOf(WeaponKind)"/> の null を通す版。</summary>
    public static WeaponKind? HandlingOf(WeaponKind? kind) => kind is { } k ? HandlingOf(k) : null;

    /// <summary>種類の名前（組み込みは種類の英語の名前、ファイルから作った武器はファイルの名前）。</summary>
    public static string NameOf(WeaponKind kind) => WeaponDesign.Find(kind)?.Name ?? kind.ToString();

    /// <summary>両手で握れる武器か（棍棒・日本刀・ロングソード・棒。片手剣の握りは片手ぶんの長さ）。</summary>
    public static bool CanTwoHand(WeaponKind kind) => IsFirearm(kind) || kind is WeaponKind.WoodenClub or WeaponKind.Bat or WeaponKind.Katana or WeaponKind.Lightsaber or WeaponKind.Longsword or WeaponKind.Staff or WeaponKind.Jo || PropShapes.CanTwoHand(kind) || WeaponDesign.Find(kind)?.TwoHandGrips is not null;

    /// <summary>
    /// 握る柄の芯が、ローカル X の軸からずれている量（Y・Z）。握る拳の見た目（<see cref="GripHand"/>）をここへずらす。椅子の背の柱だけがずれていて、ほかは 0。
    /// </summary>
    internal static Vector3 HandleAxisOf(WeaponKind kind) => IsFirearm(kind) ? FirearmSpec.For(kind).Grip with { X = 0f } : PropShapes.HandleAxis(kind);

    /// <summary>拾える物（武器として作られていない物: <see cref="PropShapes"/>）か。</summary>
    public static bool IsProp(WeaponKind kind) => PropShapes.IsProp(kind);

    /// <summary>
    /// 会場の備え付け（鉄球・壁、段 S1c）か: 形と大きさは会場のファイルから作り（<see cref="CreateFixture"/>）、誰も握らない・拾わない。体・武器とは他の物と同じボクセルの当たりで触れる。
    /// </summary>
    public static bool IsFixture(WeaponKind kind) => kind is WeaponKind.WreckingBall or WeaponKind.Wall;

    /// <summary>吊り具で吊った重い備え付けか: 当たりを毎歩調べる（区間の分だけ食い込むと、押し戻しが吊り具の継手から外れるほど物を動かす）。</summary>
    public static bool IsSuspended(WeaponKind kind) => kind is WeaponKind.WreckingBall;

    /// <summary>備え付けから割れて分かれた塊が、体へ当たったときの材質（鉄の梁の欠けもコンクリートとして数える近道、docs/DEBT.md「解体現場」）。</summary>
    internal static Venues.SurfaceMaterial RubbleSurface(WeaponKind kind) => kind is WeaponKind.WreckingBall ? Venues.SurfaceMaterials.Steel : Venues.SurfaceMaterials.Concrete;

    /// <summary>会場の備え付け（<see cref="IsFixture"/>）を、会場のファイルの値から作った格子 <paramref name="grid"/> で置く。質量は材質の密度 × 体積（他の物と同じ）。</summary>
    public static Weapon CreateFixture(PhysicsWorld world, WeaponKind kind, VoxelGrid grid, Vector3 position, Quaternion orientation)
    {
        if (!IsFixture(kind))
        {
            throw new ArgumentException($"{kind} は会場の備え付けではありません。", nameof(kind));
        }

        ArgumentNullException.ThrowIfNull(grid);
        return Create(world, kind, grid, position, orientation);
    }

    /// <summary>
    /// 丸棒（六尺棒・杖）か: 太さが一定の木の丸い軸で、両端が打つ所・握りを軸に沿って滑らせられる。形の種類（長さ・太さ）だけが違い、
    /// 握り・型・受けの扱いは同じ（CLAUDE.md §8 の種類の一覧の近道）。
    /// </summary>
    public static bool IsRod(WeaponKind kind) => kind is WeaponKind.Staff or WeaponKind.Jo;

    /// <summary>丸棒の半分の長さと半径 [m]（<see cref="IsRod"/> の物だけ）。</summary>
    private static (float HalfLength, float Radius) RodOf(WeaponKind kind) => kind switch
    {
        WeaponKind.Staff => (StaffHalfLength, StaffRadius),
        WeaponKind.Jo => (JoHalfLength, JoRadius),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "丸棒（六尺棒・杖）だけ。"),
    };

    /// <summary>
    /// 手の中で滑らせて握り直せる範囲（武器のローカル X の最小・最大 [m]。滑らせられない武器は null）。棒は、両端の半球と打つ所の手前
    /// （<see cref="StaffTipInset"/>）を除いた、軸が一定の太さのほぼ全体。刀・ロングソード・こんぼうは柄が短く握る所が決まっているので
    /// null（<see cref="HandCommand.Slide"/> は無視）。種類の一覧に足す形は <see cref="CanTwoHand"/> と同じ近道（CLAUDE.md §8）。
    /// </summary>
    public static (float Min, float Max)? SlideSpanOf(WeaponKind kind) => kind switch
    {
        WeaponKind.Staff or WeaponKind.Jo => (-(RodOf(kind).HalfLength - RodOf(kind).Radius - StaffTipInset), RodOf(kind).HalfLength - RodOf(kind).Radius - StaffTipInset),
        // 棒の振り方の武器は、柄の範囲の中（端は拳の半分ほど残す）。
        _ when WeaponDesign.Find(kind) is { } made && IsRod(made.Handling) => (made.Handle.Min + WeaponDesign.HandInset, made.Handle.Max - WeaponDesign.HandInset),
        _ => null,
    };

    /// <summary>
    /// 中で拳を握ってはめる物か（グローブ・素手の拳・ナックル・カタール・篭手）。はめた物の向き = 握った手の向きなので、手首の可動域（<c>Fighter.Arm.AddWristStops</c>）で止まる。
    /// トンファーは手の中で回り、盾は前腕に縛り、鎌は人の手でないので入らない。
    /// </summary>
    public static bool ClosesFist(WeaponKind kind) => kind is WeaponKind.Glove or WeaponKind.Fist or WeaponKind.KnuckleDuster or WeaponKind.Katar or WeaponKind.Gauntlet;

    /// <summary>
    /// はめた手が、柄を握るときと同じに握り込まれて手首が固まるか。拳を握れば前腕の屈筋と伸筋が一緒に縮んで手首が固まるのは、刀の柄を握るのと同じ現象なので、
    /// 同じ握り込んだ手首（<see cref="FighterTuning.GripWristServoHz"/>・<see cref="FighterTuning.GripWristMaxTorque"/>・<see cref="FighterTuning.GripWristDampingRatio"/>）で回す
    /// （体の版 179。それまで拳は 8.94 Hz・10 N·m で、当たる直前にカタールが中央値 29°・1 割は 92° 以上曲がっていた: <c>WornWristProbe</c>）。前腕の先に付いた鎌も同じ（体の版 103）。
    /// トンファー・盾は今まで通り（docs/DEBT.md「はめた鎌の向きと倒れた相手への鎌」）。
    /// </summary>
    public static bool ClenchesWrist(WeaponKind kind) => ClosesFist(kind) || kind is WeaponKind.SickleClaw;

    /// <summary>刃の無い（打って潰す）武器か。刃のある武器は、刃の形と材質だけで斬る（<see cref="VoxelContact"/>）。</summary>
    public static bool IsBlunt(WeaponKind kind) => IsFirearm(kind) || kind is WeaponKind.WoodenClub or WeaponKind.Bat or WeaponKind.Staff or WeaponKind.Jo or WeaponKind.Glove or WeaponKind.Fist or WeaponKind.KnuckleDuster or WeaponKind.Gauntlet or WeaponKind.Tonfa or WeaponKind.Shield || PropShapes.IsProp(kind) || IsFixture(kind) || WeaponDesign.Find(kind) is { Edge: null };

    private static readonly Lazy<bool>[] RigidFaces =
        Enum.GetValues<WeaponKind>().Select(k => new Lazy<bool>(() => StrikesWithRigidFace(k))).ToArray();

    /// <summary>
    /// 打つ所（<see cref="TipOf"/>）の表の材質が、曲がらない硬い物（ヤング率を持つ鉄・木）か。硬い面は、握った腕が押し込む力をそのまま
    /// 当たった所へ伝える（<see cref="VoxelContact.Resolve"/> の drive）。柔らかい面（グローブの革・素手の皮膚）は、その下の詰め物や肉が
    /// 腕の押す力を広い面で受けて散らす: 圧力のモデルは表の面だけを見るので、柔らかい面の下の腕の力を数えると、押し当てているだけで
    /// 肌が削れてしまう。種類ではなく、作った形の打つ所の材質から決まる。
    /// </summary>
    public static bool HasRigidFace(WeaponKind kind) => WeaponDesign.Find(kind)?.RigidFace ?? RigidFaces[(int)kind].Value;

    private static bool StrikesWithRigidFace(WeaponKind kind)
    {
        if (IsFixture(kind) || IsFirearm(kind))
        {
            return true; // 銃は鋼と硬い樹脂。 鉄球・壁（鉄・コンクリート・れんが: どれもヤング率を持つ）。形は会場のファイルから作るので、種類からは作れない
        }

        return RigidFaceAt(Build(kind), TipOf(kind)) ?? false;
    }

    /// <summary>打つ所 <paramref name="tip"/> の表の材質が曲がらない硬い物か（近くに埋まったセルが無ければ null）。</summary>
    internal static bool? RigidFaceAt(VoxelGrid grid, Vector3 tip)
    {
        var step = grid.CellSize.X * 0.5f;
        // 打つ所から内へ、最初に埋まったセルの材質（尖った切っ先は先の 1 cm ほどがセルにならないので、5.6 cm 内まで見る）。
        for (var i = 0; step * i <= 0.05634f; i++)
        {
            var at = grid.FilledCellAt(tip - new Vector3(step * i, 0f, 0f));
            if (at >= 0)
            {
                return grid.Palette[grid.MaterialAt(at)].MechanicsOrDefault.Stiffness is > 0f;
            }
        }

        return null;
    }

    /// <summary>両手で握るときの、2 つの拳の間隔 [m]（素手の拳の幅ほど）。</summary>
    public const float HandSpacing = 0.07887f;

    /// <summary>
    /// 両手で握る所（武器のローカル）: 下の手（添える手）は 1 本で握るときの所、上の手（利き手）はその 1 拳ぶん先。
    /// 野球のバットと同じく、右利きなら左手が下、右手が上。
    /// </summary>
    public static (Vector3 Top, Vector3 Bottom) TwoHandGripsOf(WeaponKind kind)
    {
        switch (kind)
        {
            case WeaponKind.Katana or WeaponKind.Lightsaber:
                // 右手は鍔のすぐ下、左手は柄頭（剣道の握り: 両手は柄の両端）。
                return (new Vector3(KatanaGuardAt - 0.0338f, 0f, 0f), new Vector3(-KatanaHalfLength + 0.03099f, 0f, 0f));
            case WeaponKind.Longsword:
                return (new Vector3(LongGuardAt - 0.03099f, 0f, 0f), new Vector3(LongPommelAt + LongPommelRadius + 0.02254f, 0f, 0f));
            case WeaponKind.WoodenClub or WeaponKind.Bat:
                var bottom = new Vector3(-ClubHalfLength + 0.04225f, 0f, 0f); // 片手で握る所（棍棒の握りの端から 4.2cm）
                return (bottom + new Vector3(HandSpacing, 0f, 0f), bottom);
            case WeaponKind.Staff:
                // 左手が前（2026-12-24、ユーザーが Studio で作った基本の構え）: 右手が −X の端（後ろの腰）、左手がその前。棒は対称なので、前の端がいつも +X。
                var end = SlideSpanOf(kind)!.Value.Min;
                return (new Vector3(end, 0f, 0f), new Vector3(end + BoHandSpacing, 0f, 0f));
            case WeaponKind.Jo:
                // 棒の真ん中をはさんで、両手を肩幅ほど離す（右手が +X 側、左手が −X 側。棒は対称で、どちらの端も打つ）。
                return (new Vector3(0.5f * StaffHandSpacing, 0f, 0f), new Vector3(-0.5f * StaffHandSpacing, 0f, 0f));
            case var _ when IsFirearm(kind):
                return (FirearmSpec.For(kind).Grip, FirearmSpec.For(kind).Support);
            case var _ when PropShapes.CanTwoHand(kind):
                // 上の手（利き手）は片手で握る所、下の手は柄に沿って端の側（棒の形は 1 拳ぶん、机・トレイの縁は肩幅ほど）。
                var top = PropShapes.Grip(kind);
                return (top, top - new Vector3(PropShapes.TwoHandSpacing(kind), 0f, 0f));
            case var _ when WeaponDesign.Find(kind)?.TwoHandGrips is { } grips:
                return grips;
            default:
                throw new ArgumentException($"{kind} は両手で握れません。", nameof(kind));
        }
    }

    /// <summary>打つ側の先（武器のローカル）: 剣の切っ先、棍棒の頭の端の少し手前。振りの速さはここで測る。</summary>
    public static Vector3 TipOf(WeaponKind kind) => kind switch
    {
        WeaponKind.IronSword => new Vector3(SwordHalfLength, 0f, 0f),
        WeaponKind.WoodenClub or WeaponKind.Bat => new Vector3(ClubHalfLength - 0.02817f, 0f, 0f),
        WeaponKind.Katana => new Vector3(KatanaHalfLength, KatanaSori, 0f),
        WeaponKind.Lightsaber => new Vector3(KatanaHalfLength, 0f, 0f), // まっすぐな刃の先
        WeaponKind.Longsword => new Vector3(LongHalfLength, 0f, 0f),
        WeaponKind.Staff or WeaponKind.Jo => new Vector3(RodOf(kind).HalfLength - StaffTipInset, 0f, 0f),
        WeaponKind.Glove => new Vector3(GloveFront, 0f, 0f) - GloveBounds.Center, // 拳頭の前の詰め物の外の面（手首の約 12 cm 前: GloveWristAt）
        WeaponKind.SickleClaw => SickleClawShape.Tip,
        _ when IsFirearm(kind) => FirearmSpec.For(kind).Muzzle, // 銃で突く・払うときの先
        _ when PropShapes.IsProp(kind) => PropShapes.Tip(kind),
        _ when WeaponDesign.Find(kind) is { } made => made.Tip,
        WeaponKind.Fist => HandSkeleton.SeikenTip,
        WeaponKind.KnuckleDuster or WeaponKind.Katar or WeaponKind.Gauntlet or WeaponKind.Tonfa or WeaponKind.Shield => WornTipInHand(kind) - WornBoundsOf(kind).Center, // 手の座標の打つ所を、物の格子の座標へ
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "知らない武器です。"),
    };

    /// <summary>
    /// 打つ端（武器のローカルの X。<see cref="TipOf"/> と同じ測り方）。棒は両端、刀・ロングソードは切っ先と柄頭。
    /// 接触の形と材質は変えず、入力元の間合いと見える速さを測る点だけを列挙する。
    /// </summary>
    public static IReadOnlyList<float> StrikeEndsX(WeaponKind kind) => kind switch
    {
        WeaponKind.Katana or WeaponKind.Lightsaber => [TipOf(kind).X, -KatanaHalfLength],
        WeaponKind.Longsword => [TipOf(kind).X, LongPommelAt - LongPommelRadius],
        WeaponKind.Bat => [TipOf(kind).X, -ClubHalfLength + 0.02817f], // 頭の端と、握りの端（グリップエンド。先と同じ 2.8cm 手前）
        // オリジナルの武器: 振り方を借りる武器が後ろの端でも打つなら（刀の柄当て・棒の石突）、先と握りの後ろの端。
        _ when WeaponDesign.Find(kind) is { } made => StrikeEndsX(made.Handling).Count > 1 ? [made.Tip.X, made.RearTipX] : [made.Tip.X],
        _ => IsRod(kind) ? [TipOf(kind).X, -TipOf(kind).X] : [TipOf(kind).X],
    };

    /// <summary>武器の格子（材質は <see cref="BoxerAnatomy.Palette"/> の鉄と木。手にはめる物の革は赤コーナーの色）。</summary>
    public static VoxelGrid Build(WeaponKind kind) => Build(kind, BoxerAnatomy.RedGlove);

    /// <summary>
    /// 武器の格子。<paramref name="leather"/> はグローブと籠手の革の材質（他の物では使わない）。ボクセル編集ソフトで直した中身
    /// （<see cref="WeaponVoxelOverrides.Shipped"/>、games/MiniRing/Voxels/weapons.vox）があればそれを使い、無ければ生成のまま。
    /// </summary>
    public static VoxelGrid Build(WeaponKind kind, byte leather) => Build(kind, leather, WeaponVoxelOverrides.Shipped);

    /// <summary>
    /// 武器の格子。<paramref name="overrides"/> にその種類の直しがあり、セルの数が生成した格子と同じならそれを使う（格子の大きさ・セルの大きさは生成と同じ。
    /// 革は直しの中の赤い革を <paramref name="leather"/> に置き換える）。null・無い・大きさが違えば生成のまま。
    /// 生成に付く後処理は、直しの対象の種類には無い（<see cref="WeaponKind.Fist"/> の外側を皮膚にする後処理だけで、拳は直しの対象外）。
    /// </summary>
    public static VoxelGrid Build(WeaponKind kind, byte leather, WeaponVoxelOverrides? overrides) => Build(kind, leather, overrides, mirrored: false);

    /// <summary>左右が非対称な形を鏡にして作る（<see cref="MirroredOn"/>）。それ以外は上と同じ。</summary>
    public static VoxelGrid Build(WeaponKind kind, byte leather, WeaponVoxelOverrides? overrides, bool mirrored)
    {
        var generated = Generate(kind, leather, mirrored);
        // バットは棍棒と同じ形（.vox で直した中身も同じ物を使う）。
        if (overrides?.For(kind == WeaponKind.Bat ? WeaponKind.WoodenClub : kind, generated.Dimensions) is not { } edited)
        {
            return generated;
        }

        var half = generated.HalfExtents;
        var dims = generated.Dimensions;
        var cell = 2f * half / new Vector3(dims.X, dims.Y, dims.Z);
        return new VoxelGrid(BoxerAnatomy.Palette, half, dims, (p, _) =>
        {
            var c = (p + half) / cell;
            var z = mirrored ? dims.Z - 1 - (int)c.Z : (int)c.Z;
            var m = edited[(int)c.X + (dims.X * ((int)c.Y + (dims.Y * z)))];
            return m == BoxerAnatomy.RedGlove ? leather : m == BoxerAnatomy.RedGloveThumb ? GloveThumbOf(leather) : m;
        });
    }

    private static VoxelGrid Generate(WeaponKind kind, byte leather, bool mirrored = false) => kind switch
    {
        WeaponKind.IronSword => Sword(),
        WeaponKind.WoodenClub or WeaponKind.Bat => Club(),
        WeaponKind.Katana => Katana(),
        WeaponKind.Lightsaber => LightsaberHilt(),
        WeaponKind.Longsword => Longsword(),
        WeaponKind.Staff or WeaponKind.Jo => Rod(kind),
        WeaponKind.Glove => Glove(leather),
        WeaponKind.SickleClaw => SickleClawShape.Build(mirrored),
        _ when IsFirearm(kind) => FirearmShapes.Of(kind).Build(),
        _ when PropShapes.IsProp(kind) => PropShapes.Build(kind),
        _ when WeaponDesign.Find(kind) is { } made => made.Build(),
        WeaponKind.Fist => BareHandState.InitialGrid(),
        WeaponKind.KnuckleDuster => Worn(kind, WornCell, KnuckleDusterAt),
        WeaponKind.Katar => Worn(kind, KatarCell, KatarAt),
        WeaponKind.Gauntlet => Worn(kind, WornCell, p => GauntletAt(p, leather)),
        WeaponKind.Tonfa => Worn(kind, WornCell, TonfaAt, mirrored),
        WeaponKind.Shield => Worn(kind, WornCell, ShieldAt, mirrored),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "知らない武器です。"),
    };
}
