using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Training;

/// <summary>
/// 試し斬りの的（docs/TAMESHIGIRI.md）: 木の台に立てた竹を横に並べる。値はどれも実物の量（長さ [m]・角度 [度]）で、倍率ではない。
/// 竹は材料（<see cref="BoxerAnatomy.Bamboo"/>）でできたボクセルの剛体で、刃との接触・削れ・断ち切りは武器どうしの接触（<c>BoxingGame.Clash</c>）と同じ式を通る。
/// </summary>
/// <param name="Count">竹の本数。</param>
/// <param name="Spacing">竹と竹の中心の間隔 [m]。0.3 m は竹の径の 10 倍（振りが次の竹へ届くまでに、前の竹を断った刃が通り抜ける広さ）。</param>
/// <param name="Diameter">竹の径 [m]（稈の外径）。孟宗竹の細めの稈 3 cm（試し斬りの青竹は 3〜5 cm）。</param>
/// <param name="Height">台の上の竹の高さ [m]。</param>
/// <param name="BaseHeight">床から竹の根元までの高さ [m]（試し斬り台の高さ: 竹を立てる木の柱。柱の上に 10 cm の台座が付く）。0.3 m で竹は床上 0.4〜1.4 m（人の腹から首の高さ。刀の胴・袈裟・面の斬りが竹の途中を通る）。</param>
/// <param name="NodeSpacing">節の間隔 [m]。0 なら節なし。孟宗竹の節間は 20〜30 cm。</param>
/// <param name="RowAngle">並べる向き [度]: 斬る人の正面に対し、0 = 横に（左右へ）、90 = 奥へ（前の竹の後ろに次の竹）。</param>
/// <param name="Distance">並びの中心の、斬る人の足元からの距離 [m]に足す量。0 なら型の刃先が相手の胸に届く所（既定 −0.25 m は、型が竹の列を斬り抜ける間合いに手前へ寄せたもの。jin の流れる型で測った）（<see cref="Weapons.WeaponKind"/> の型の間合い）。</param>
/// <param name="WeldFrequency">台を床へ留める強さ [Hz]（Bepu の質量で割った振動数）。台は動かない物として扱うので、打たれて動かない程度に固く。</param>
public sealed record TameshigiriSpec(
    int Count = 4,
    float Spacing = 0.3f,
    float Diameter = TameshigiriSpec.DefaultDiameter,
    float Height = TameshigiriSpec.DefaultHeight,
    float BaseHeight = 0.3f,
    float NodeSpacing = TameshigiriSpec.DefaultNodeSpacing,
    float RowAngle = 0f,
    float Distance = -0.25f,
    float WeldFrequency = 60f)
{
    /// <summary>竹の既定の径 [m]。</summary>
    public const float DefaultDiameter = 0.03f;

    /// <summary>台の上の竹の既定の高さ [m]。</summary>
    public const float DefaultHeight = 1.0f;

    /// <summary>節の既定の間隔 [m]。</summary>
    public const float DefaultNodeSpacing = 0.25f;

    /// <summary>ふつうの試し斬り: 4 本を 30 cm おきに横へ（本数は偶数: 中央の線は構えた刃が通るので、竹を線の上に置かない）。</summary>
    public static TameshigiriSpec Standard { get; } = new();

    /// <summary>範囲を確かめた値（壊れた値で世界を作らない）。</summary>
    public TameshigiriSpec Validated()
    {
        static bool Positive(float v) => float.IsFinite(v) && v > 0f;
        if (Count is < 1 or > 16 || !Positive(Spacing) || !Positive(Diameter) || Diameter > 0.12f || !Positive(Height) || !float.IsFinite(BaseHeight) || BaseHeight < 0f
            || !float.IsFinite(NodeSpacing) || NodeSpacing < 0f || !float.IsFinite(RowAngle) || !float.IsFinite(Distance) || !Positive(WeldFrequency))
        {
            throw new ArgumentOutOfRangeException(nameof(TameshigiriSpec), "竹は 1〜16 本、間隔・径（12 cm まで）・高さ・留める強さは正の有限値、台の高さ・節の間隔は 0 以上にしてください。");
        }

        return this;
    }
}

/// <summary>竹 1 本の、ある時刻の様子。</summary>
/// <param name="Index">並びの番号（0 から。並びの端から数える）。</param>
/// <param name="Top">残った竹の先の床からの高さ [m]（台に付いている部分の、いちばん高いセル）。</param>
/// <param name="Cut">断たれたか: 竹の先が元の高さより 2 セル以上低い（上の部分が離れて落ちた）。</param>
/// <param name="CellsLost">失ったセル（竹と台）の数。断たれなくても、刃が食い込んで削れた分。</param>
/// <param name="CutAt">断たれた時刻 [s]（<see cref="BambooRow.Observe"/> に渡した時刻。断たれていなければ NaN）。</param>
/// <param name="AtRoot">断たれた所が台の上面（竹の根元）か: 竹がまるごと台から外れた。刃が根元を通ったか、竹が根元で曲げ折れた（鈍い打撃・峰打ち・遅い刃の押し）。
/// 竹の途中で断たれた（偽）なら刃が通った所の断面。測るのは断面の高さだけで、力の閾値ではない。</param>
public sealed record StalkState(int Index, float Top, bool Cut, int CellsLost, float CutAt, bool AtRoot = false);

/// <summary>
/// 世界に立てた竹の並び。作る（<see cref="Build"/>）と、歩ごとに <see cref="Observe"/> で断たれた様子を読む（読むだけ。物理に響かない）。
/// 世界ごと作り直される（ラウンドの作り直しで消える）。
/// </summary>
public sealed class BambooRow
{
    private readonly Weapon[] _stalks;
    private readonly int[] _initialCells;
    private readonly int[] _lastVersion;
    private readonly float[] _top;
    private readonly float[] _cutAt;
    private readonly float _originalTop;
    private readonly float _standTop;
    private readonly float _topTolerance;
    private readonly float _surface;

    private BambooRow(TameshigiriSpec spec, Weapon[] stalks, float surface)
    {
        Spec = spec;
        _stalks = stalks;
        _surface = surface;
        _initialCells = [.. stalks.Select(s => s.Body.Grid.FilledCount)];
        _lastVersion = new int[stalks.Length];
        Array.Fill(_lastVersion, -1);
        _top = new float[stalks.Length];
        _cutAt = new float[stalks.Length];
        Array.Fill(_cutAt, float.NaN);
        _standTop = spec.BaseHeight + PropShapes.BambooStandHeight;
        _originalTop = _standTop + spec.Height;
        _topTolerance = 2f * stalks[0].Body.Grid.CellSize.X; // 2 セル: 刃が先の節を削っただけで断ったと数えない
        Array.Fill(_top, _originalTop);
    }

    public TameshigiriSpec Spec { get; }

    /// <summary>竹の剛体（並びの順）。</summary>
    public IReadOnlyList<Weapon> Stalks => _stalks;

    /// <summary>竹の先の元の高さ（床から: 台 + 竹）[m]。</summary>
    public float OriginalTop => _originalTop;

    /// <summary>
    /// 竹を <paramref name="game"/> に立てる。<paramref name="center"/> は並びの中心（ワールドの水平の位置）、<paramref name="facing"/> は斬る人の向き（水平の単位ベクトル）。
    /// 台の底はリングの面に載せ、台は動かない点（当たりを持たない運動学の球）へ固く留める。竹は上向きに立つ。
    /// </summary>
    public static BambooRow Build(BoxingGame game, TameshigiriSpec spec, Vector3 center, Vector3 facing)
    {
        ArgumentNullException.ThrowIfNull(game);
        spec = (spec ?? throw new ArgumentNullException(nameof(spec))).Validated();
        var surface = game.Ring.SurfaceHeight;
        facing = facing with { Y = 0f };
        facing = facing.LengthSquared() > 1e-8f ? Vector3.Normalize(facing) : Vector3.UnitZ;
        var lateral = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, facing)); // 斬る人から見て左（向きが +Z なら +X）
        var angle = spec.RowAngle * MathF.PI / 180f;
        var along = (lateral * MathF.Cos(angle)) + (facing * MathF.Sin(angle));
        var up = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f); // ローカル X（長い向き）→ 上
        var half = BambooGrid(spec).HalfExtents.X;
        var stalks = new Weapon[spec.Count];
        for (var i = 0; i < spec.Count; i++)
        {
            var offset = (i - ((spec.Count - 1) * 0.5f)) * spec.Spacing;
            var foot = center + (along * offset);
            var position = new Vector3(foot.X, surface + half, foot.Z); // 底が面に載る
            var stalk = game.AddWeapon(WeaponKind.BambooStalk, BambooGrid(spec), position, up);
            game.World.SetSleepThreshold(stalk.Body.BodyId, -1f);
            var anchor = game.World.AddKinematicSphere(position, 0.02f);
            game.World.SetCollisionEnabled(anchor, false);
            game.World.AddWeld(anchor, stalk.Body.BodyId, spec.WeldFrequency, 1f);
            stalks[i] = stalk;
        }

        return new BambooRow(spec, stalks, surface);
    }

    /// <summary>台に立てた竹の格子（太さ・高さ・節は <paramref name="spec"/>。台は <see cref="TameshigiriSpec.BaseHeight"/> の高さの柱）。</summary>
    internal static VoxelGrid BambooGrid(TameshigiriSpec spec) => PropShapes.BambooStalk(spec.Diameter, spec.Height, spec.NodeSpacing, spec.BaseHeight + PropShapes.BambooStandHeight);

    /// <summary>
    /// 歩の終わりに呼ぶ: 竹ごとの様子を読む。時刻 <paramref name="time"/> は、断たれた時刻を残すため。格子が削れた歩（形の版が変わった竹）だけ数え直す。
    /// </summary>
    public IReadOnlyList<StalkState> Observe(float time)
    {
        var states = new StalkState[_stalks.Length];
        for (var i = 0; i < _stalks.Length; i++)
        {
            var body = _stalks[i].Body;
            var grid = body.Grid;
            if (_lastVersion[i] != grid.GeometryVersion)
            {
                _lastVersion[i] = grid.GeometryVersion;
                _top[i] = TopOf(body, _surface);
                if (float.IsNaN(_cutAt[i]) && _top[i] < _originalTop - _topTolerance)
                {
                    _cutAt[i] = time;
                }
            }

            states[i] = new StalkState(i, _top[i], !float.IsNaN(_cutAt[i]), _initialCells[i] - grid.FilledCount, _cutAt[i], !float.IsNaN(_cutAt[i]) && _top[i] <= _standTop + _topTolerance);
        }

        return states;
    }

    /// <summary>台に付いている竹（元の剛体）の、いちばん高いセルの床からの高さ [m]。</summary>
    private static float TopOf(VoxelBody body, float surface)
    {
        var grid = body.Grid;
        var (nx, ny, nz) = grid.Dimensions;
        var best = float.NegativeInfinity;
        for (var x = nx - 1; x >= 0 && float.IsNegativeInfinity(best); x--)
        {
            for (var z = 0; z < nz && float.IsNegativeInfinity(best); z++)
            {
                for (var y = 0; y < ny; y++)
                {
                    if (grid.At(x, y, z) != 0)
                    {
                        best = Vector3.Transform(grid.CellCenter(x, y, z), body.GridToWorld()).Y - surface + (0.5f * grid.CellSize.Y);
                        break;
                    }
                }
            }
        }

        return float.IsNegativeInfinity(best) ? 0f : best;
    }
}

/// <summary>一太刀の試し斬りの結果。</summary>
/// <param name="Stalks">竹ごとの様子（並びの順）。</param>
/// <param name="Swung">ボットが振ったか。</param>
/// <param name="TipPeak">振りの間の刃先の最大の速さ [m/s]。</param>
/// <param name="EdgeDegrees">刃筋のずれ [deg]: 刃先の速さが刃の面から外れた角度の、速さで重みづけた平均（<c>MotionMetrics.EdgeOffPlaneDegrees</c>）。</param>
public sealed record TameshigiriResult(IReadOnlyList<StalkState> Stalks, bool Swung, float TipPeak, float EdgeDegrees)
{
    /// <summary>断った本数（竹の先が離れて落ちた。根元での曲げ折れも含む）。</summary>
    public int Cut => Stalks.Count(s => s.Cut);

    /// <summary>竹の途中で断った本数（<see cref="StalkState.AtRoot"/> でない断面: 刃が通った所）。</summary>
    public int CutMidway => Stalks.Count(s => s.Cut && !s.AtRoot);

    /// <summary>刃が触れて削ったが、断てなかった本数（止まった）。</summary>
    public int Stopped => Stalks.Count(s => !s.Cut && s.CellsLost > 0);

    /// <summary>断った竹の断面の高さ（残った先の高さ）[m]。断てた竹だけ。</summary>
    public IEnumerable<float> CutHeights => Stalks.Where(s => s.Cut).Select(s => s.Top);

    /// <summary>
    /// 試し斬りの点（教育を磨く目的関数）: 断った本数。断てなかった竹は、削れた割合（0〜1）の半分だけ足す（あと少しで断てた振りを、全く触れなかった振りより上に置くため）。
    /// どれも物理の量（断たれた・削れた）の連続な関数で、型の種類では分けない（CLAUDE.md §1.3）。
    /// </summary>
    public float Score(float cellsPerStalk) => !Swung ? 0f
        : Cut + (0.5f * Stalks.Where(s => !s.Cut).Sum(s => cellsPerStalk > 0f ? MathF.Min(1f, s.CellsLost / cellsPerStalk) : 0f));
}
