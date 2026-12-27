using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using Aigis.Render;

namespace MiniRing;

/// <summary>
/// 床の血の液膜（描画だけ。試合に効かない）: 床を格子に切り、セルごとに血の膜の厚さ [m] を持つ。
/// 床に落ちた血はすべてこの格子に足され（独立した円の跡を貼らない）、格子の上で 1 つの液体として振る舞う。
/// <list type="bullet">
/// <item>足す: 滴の体積を、量から出る広がり（<see cref="Depth"/>・着地の向きの細長さ・揺らいだ縁）の中へ体積を保って分ける。
/// 近くに濡れた膜があれば、小さな滴は毛管力で膜へ引き込まれて混ざる（<see cref="BloodLook.PoolMergeRadius"/>）。</item>
/// <item>広がる: 粘い液体が自分の重さで広がる薄膜の式 ∂h/∂t = ∇·(D(h) ∇h)、D = <see cref="BloodLook.PoolSpreadRate"/> × (h / <see cref="ReferenceDepth"/>)³。
/// 厚いほど速く、薄い膜はほとんど動かない。体積はセルの間で保たれる（流れは対称）。</item>
/// <item>縁: 床の粗さ（セルごとの引っかかる厚さ <see cref="PinDepth"/>。滑らかな雑音）より薄い膜は、隣へ広がれない（接触線の固着）。
/// だから縁は円にならず、不規則な輪郭で止まる。供給が続けば縁を越えて広がり、面積も厚みも増える。隣り合う膜は縁が触れて 1 つにつながる。</item>
/// <item>乾く: 最後に血が入ってから <see cref="DryDelay"/> 経つと、<see cref="BloodLook.DryingSeconds"/> かけて赤褐色・つや消しへ連続に変わり、流れも止まる。</item>
/// <item>描く: 変わったタイルだけを、厚さから色・不透明度（薄い膜は下の床が透ける）・縁と凹凸の光沢に直して床の布（<see cref="DynamicTexture"/>）へ書く。</item>
/// </list>
/// </summary>
internal sealed class BloodFilm
{
    /// <summary>格子の 1 タイルの一辺（セル）。動いているタイルだけを計算し、変わったタイルだけを描き直す。</summary>
    public const int TileSize = 32;

    /// <summary>液膜を進める間隔 [s]（30 Hz）。</summary>
    public const float StepSeconds = 1f / 30f;

    /// <summary>血だまりの膜の深さの上限の目安 [m]（落ちた滴が広がる初めの深さ）。</summary>
    public const float Depth = 1.0e-3f;

    /// <summary>広がる速さ <see cref="BloodLook.PoolSpreadRate"/> を測った膜の厚さ [m]。</summary>
    public const float ReferenceDepth = 1.5e-3f;

    /// <summary>この量 [m³]（6 mL）より少ない滴は、膜が薄い（深さ = <see cref="Depth"/> × ∛(量 / これ)）。</summary>
    public const float ThickFrom = 6e-6f;

    /// <summary>これ [m³] より小さい滴（直径 1.4 mm 未満の霧）は、見えず数だけ増えるので足さない。</summary>
    public const float MinMark = 3e-9f;

    /// <summary>これ [m³] より小さい滴（宙の 1 滴まで）は、近くの濡れた膜があればそこまで流れてつながる（それより大きな塊は落ちた所のまま）。</summary>
    public const float MinSeed = 1.5e-6f;

    /// <summary>血が最後に入ってから乾き始めるまでの時間 [s]。</summary>
    public const float DryDelay = 8f;

    /// <summary>この厚さ [m] 以上の所を「濡れている」と数える（見える下限の目安）。</summary>
    public const float MinWet = 1.2e-4f;

    /// <summary>床の引っかかる厚さの基準 [m]（これより薄い縁は止まる。セルごとに 0.5〜1.5 倍の雑音）。</summary>
    public const float PinDepth = 2.4e-4f;

    /// <summary>膜の不透明度が 1 − 1/e になる厚さ [m]（これより薄い膜は下の床が透ける）。</summary>
    public const float CoverDepth = 1.3e-4f;

    /// <summary>床に寝て当たる向きの伸び（横の速さ / 落ちる速さ）の上限。</summary>
    public const float MaxStretch = 6f;

    /// <summary>1 回の <see cref="Render"/> で描き直すタイルの上限。</summary>
    public const int RenderBudget = 48;

    private const float MaxFlowShare = 0.13f; // 1 歩で隣へ移せる差の割合の上限（これと対称な流れで、必ず安定して体積を保つ）
    private const int MaxFootprintCells = 90000;
    private const float FlowNoise = 1e-6f; // 1 歩にこれ [m] より小さい増減は動いたと見ない（1 µm: 膜の不透明度で 1 % 未満）

    private static readonly (int X, int Y, float Weight)[] Neighbours =
    [
        (1, 0, 1f), (-1, 0, 1f), (0, 1, 1f), (0, -1, 1f),
        (1, 1, 0.5f), (-1, 1, 0.5f), (1, -1, 0.5f), (-1, -1, 0.5f),
    ];

    private readonly int _n;
    private readonly bool _scalar;
    private readonly int[] _offsets; // 隣のセルへの、配列の中の差（Neighbours と同じ順）
    private readonly int _tiles;
    private readonly float[] _h;
    private readonly float[] _next;
    private readonly float[] _fed;
    private readonly float[] _pin;
    private readonly float[] _perPin; // 1 / _pin（流れの計算で割り算をしない）
    private readonly float[] _grain;
    private readonly bool[] _active;
    private readonly bool[] _sim;
    private readonly bool[] _dirty;
    private readonly bool[] _content;
    private readonly bool[] _settled;
    private readonly float[] _tileFed;
    private readonly float[] _tileRendered;
    private readonly int[] _weightCell = new int[MaxFootprintCells];
    private readonly float[] _weight = new float[MaxFootprintCells];
    private readonly float[] _smooth = new float[(TileSize + 4) * (TileSize + 4)];
    private readonly byte[] _pixels = new byte[TileSize * TileSize * 4];
    private Vector2 _origin;
    private float _cell = 0.007f;
    private bool _anyCopper; // 銅の血が 1 滴でも落ちたか（人だけの試合は色を運ぶ計算をしない）
    private float _accumulator;
    private readonly float[] _copper; // セルの血の銅の割合（色だけ。流れの計算には入らない）
    private float _now;

    /// <param name="cells">格子の一辺のセル数。</param>
    /// <param name="scalar">流れを 1 セルずつ計算する参照の道（テスト用。答えはまとめて計算する道と同じ）。</param>
    public BloodFilm(int cells, bool scalar = false)
    {
        if (cells <= 0 || cells % TileSize != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(cells), "the grid must be a whole number of tiles");
        }

        _n = cells;
        _scalar = scalar;
        _offsets = [.. Neighbours.Select(k => (k.Y * cells) + k.X)];
        _tiles = cells / TileSize;
        _h = new float[cells * cells];
        _next = new float[cells * cells];
        _fed = new float[cells * cells];
        _copper = new float[cells * cells];
        _pin = new float[cells * cells];
        _perPin = new float[cells * cells];
        _grain = new float[cells * cells];
        var tileCount = _tiles * _tiles;
        _active = new bool[tileCount];
        _sim = new bool[tileCount];
        _dirty = new bool[tileCount];
        _content = new bool[tileCount];
        _settled = new bool[tileCount];
        _tileFed = new float[tileCount];
        _tileRendered = new float[tileCount];
        BuildPins();
    }

    /// <summary>格子の一辺のセル数。</summary>
    public int Cells => _n;

    /// <summary>1 セルの一辺 [m]。</summary>
    public float CellSize => _cell;

    /// <summary>床の格子を置く（<paramref name="center"/> は床の XZ の中心、<paramref name="span"/> は一辺 [m]）。</summary>
    public void Place(Vector2 center, float span)
    {
        _cell = span / _n;
        _origin = center - new Vector2(span * 0.5f);
    }

    /// <summary>膜の体積の合計 [m³]（調べもの・テスト用。格子を全部数える）。</summary>
    public float Volume()
    {
        var sum = 0.0;
        for (var i = 0; i < _h.Length; i++)
        {
            sum += _h[i];
        }

        return (float)(sum * _cell * _cell);
    }

    /// <summary>濡れている面積 [m²]（厚さが <see cref="MinWet"/> 以上のセル。調べもの・テスト用）。</summary>
    public float WetArea()
    {
        var count = 0;
        for (var i = 0; i < _h.Length; i++)
        {
            if (_h[i] >= MinWet)
            {
                count++;
            }
        }

        return count * _cell * _cell;
    }

    /// <summary>濡れた膜の、つながった領域（上下左右でつながる）の数（調べもの・テスト用）。</summary>
    public int WetRegions()
    {
        var seen = new bool[_h.Length];
        var stack = new Stack<int>();
        var regions = 0;
        for (var start = 0; start < _h.Length; start++)
        {
            if (seen[start] || _h[start] < MinWet)
            {
                continue;
            }

            regions++;
            seen[start] = true;
            stack.Push(start);
            while (stack.Count > 0)
            {
                var i = stack.Pop();
                var x = i % _n;
                var y = i / _n;
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    var xx = x + dx;
                    var yy = y + dy;
                    if (xx < 0 || yy < 0 || xx >= _n || yy >= _n)
                    {
                        continue;
                    }

                    var j = (yy * _n) + xx;
                    if (!seen[j] && _h[j] >= MinWet)
                    {
                        seen[j] = true;
                        stack.Push(j);
                    }
                }
            }
        }

        return regions;
    }

    /// <summary>最も厚い所の厚さ [m]（調べもの・テスト用）。</summary>
    public float MaxThickness()
    {
        var max = 0f;
        for (var i = 0; i < _h.Length; i++)
        {
            max = MathF.Max(max, _h[i]);
        }

        return max;
    }

    /// <summary>床の位置 <paramref name="at"/> の膜の厚さ [m]（格子の外は 0）。</summary>
    public float ThicknessAt(Vector2 at)
    {
        var (x, y) = ToCell(at);
        return x < 0 || y < 0 || x >= _n || y >= _n ? 0f : _h[(y * _n) + x];
    }

    /// <summary>床の位置 <paramref name="at"/> の膜から、円（半径 <paramref name="radius"/>）の中の血を最大 <paramref name="share"/> の割合だけ取り、取った体積 [m³] を返す（足に付く血）。</summary>
    public float Take(Vector2 at, float radius, float share, float now)
    {
        var (cx, cy) = ToCell(at);
        var reach = Math.Max(1, (int)MathF.Ceiling(radius / _cell));
        var taken = 0f;
        for (var y = Math.Max(0, cy - reach); y <= Math.Min(_n - 1, cy + reach); y++)
        {
            for (var x = Math.Max(0, cx - reach); x <= Math.Min(_n - 1, cx + reach); x++)
            {
                var d = new Vector2(x - cx, y - cy).Length() * _cell;
                var i = (y * _n) + x;
                if (d > radius || _h[i] < MinWet)
                {
                    continue;
                }

                var part = _h[i] * share;
                _h[i] -= part;
                taken += part * _cell * _cell;
            }
        }

        TouchRect(cx - reach, cy - reach, cx + reach, cy + reach, now);
        return taken;
    }

    /// <summary>
    /// 落ちた滴（体積 <paramref name="volume"/>）を膜へ足す。<paramref name="slide"/> は床に着いたときの横の速さ、<paramref name="fall"/> は落ちる速さで、
    /// 横が勝つほど進む向きに細長い。量が少ないほど薄く広がる（深さ ∝ ∛量）ので、1 滴でも数 mm の跡になり、溜まれば深い血だまりになる。
    /// </summary>
    public void Deposit(Vector2 at, float volume, float now, Vector2 slide, float fall, BloodLook look, float copper = 0f)
    {
        if (volume < MinMark)
        {
            return;
        }

        _now = now;
        var (cx0, cy0) = ToCell(at);
        if (cx0 < 0 || cy0 < 0 || cx0 >= _n || cy0 >= _n)
        {
            return;
        }

        var depth = MathF.Max(2e-4f, Depth * MathF.Min(1f, MathF.Cbrt(volume / ThickFrom)));
        var radius = MathF.Sqrt(volume / (MathF.PI * depth));
        var stretch = slide.LengthSquared() < 1e-6f ? 1f : Math.Clamp(slide.Length() / MathF.Max(0.5f, fall), 1f, MaxStretch);
        var dir = stretch > 1f ? Vector2.Normalize(slide) : Vector2.UnitX;
        if (volume < MinSeed && look.PoolMergeRadius > 0f && NearestWet(cx0, cy0, look.PoolMergeRadius) is { } wet)
        {
            // 毛管力で膜へ引き込まれる: 落ちた所から膜の縁までを、同じ面積の細長い跡でつなぐ（離れた丸を残さない）。跡が切れるほど遠ければ膜の側へ寄せる。
            var edge = _origin + ((new Vector2(wet.X, wet.Y) + new Vector2(0.5f)) * _cell);
            var gap = Vector2.Distance(edge, at);
            if (gap > 0.5f * _cell)
            {
                dir = (edge - at) / gap;
                stretch = Math.Clamp(Square(((0.5f * gap) + (0.5f * radius)) / radius), 1f, 0.6f * MaxStretch);
                at = edge - (dir * MathF.Min(0.5f * gap, 0.8f * radius * MathF.Sqrt(stretch)));
            }
        }

        var root = MathF.Sqrt(stretch);
        var along = radius * root;
        var across = radius / root;
        var (cx, cy) = ToCell(at);
        var seed = Hash(cx, cy, BitConverter.SingleToUInt32Bits(volume));
        var phases = new Vector4(Unit(seed, 1) * MathF.Tau, Unit(seed, 2) * MathF.Tau, Unit(seed, 3) * MathF.Tau, Unit(seed, 4) * MathF.Tau);
        var reach = (int)MathF.Ceiling(MathF.Max(along, across) * 1.55f / _cell) + 1;
        var count = 0;
        var sum = 0f;
        var side = new Vector2(-dir.Y, dir.X);
        if (MathF.Max(along, across) < 0.7f * _cell)
        {
            DepositPoint(at, volume, now, copper);
            return;
        }

        reach = Math.Min(reach, 150);
        for (var y = Math.Max(0, cy - reach); y <= Math.Min(_n - 1, cy + reach) && count < MaxFootprintCells; y++)
        {
            for (var x = Math.Max(0, cx - reach); x <= Math.Min(_n - 1, cx + reach) && count < MaxFootprintCells; x++)
            {
                var p = _origin + ((new Vector2(x, y) + new Vector2(0.5f)) * _cell) - at;
                var u = Vector2.Dot(p, dir) / along;
                var v = Vector2.Dot(p, side) / across;
                var rho = MathF.Sqrt((u * u) + (v * v));
                var theta = MathF.Atan2(v, u);
                var edge = MathF.Max(0.45f, 1f + (0.2f * MathF.Cos((2f * theta) + phases.X)) + (0.15f * MathF.Cos((3f * theta) + phases.Y)) + (0.1f * MathF.Cos((5f * theta) + phases.Z)) + (0.07f * MathF.Cos((7f * theta) + phases.W)));
                var q = rho / edge;
                if (q >= 1f)
                {
                    continue;
                }

                var w = 1f - (q * q);
                _weightCell[count] = (y * _n) + x;
                _weight[count++] = w;
                sum += w;
            }
        }

        if (count == 0 || sum <= 0f)
        {
            DepositPoint(at, volume, now, copper);
            return;
        }

        var scale = volume / (sum * _cell * _cell);
        for (var k = 0; k < count; k++)
        {
            var i = _weightCell[k];
            Dye(i, _weight[k] * scale, copper);
            _h[i] += _weight[k] * scale;
            _fed[i] = now;
        }

        TouchRect(cx - reach, cy - reach, cx + reach, cy + reach, now);
    }

    /// <summary>膜を時間で進める: 広がる・縁で止まる・つながる。進める必要があるタイルだけを計算する。</summary>
    public void Step(float now, float dt, BloodLook look)
    {
        _now = now;
        _accumulator = MathF.Min(_accumulator + dt, 4f * StepSeconds);
        while (_accumulator >= StepSeconds)
        {
            _accumulator -= StepSeconds;
            Simulate(now, look);
        }
    }

    /// <summary>変わったタイル（と乾いていく途中のタイル）を、厚さから色・不透明度・光沢に直して <paramref name="target"/> へ書く。1 回に描き直すタイルは <paramref name="budget"/> まで（残りは次の回へ。急に大きく動いても 1 フレームが重くならない）。</summary>
    public void Render(float now, BloodLook look, DynamicTexture target, int budget = RenderBudget)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (target.Width != _n || target.Height != _n)
        {
            throw new ArgumentException("the texture must have one texel per grid cell", nameof(target));
        }

        var fade = look.DryingSeconds + DryDelay + 1f;
        for (var t = 0; t < _dirty.Length && budget > 0; t++)
        {
            if (!_content[t])
            {
                continue;
            }

            var drying = !_settled[t] && now - _tileRendered[t] >= 0.4f;
            if (!_dirty[t] && !drying)
            {
                continue;
            }

            budget--;
            RenderTile(t % _tiles, t / _tiles, now, look, target);
            _dirty[t] = false;
            _tileRendered[t] = now;
            if (now - _tileFed[t] > fade)
            {
                _settled[t] = true; // 乾ききって描いた: もう描き直さない
            }
        }
    }

    private void Simulate(float now, BloodLook look)
    {
        Array.Clear(_sim);
        var any = false;
        for (var ty = 0; ty < _tiles; ty++)
        {
            for (var tx = 0; tx < _tiles; tx++)
            {
                if (!_active[(ty * _tiles) + tx])
                {
                    continue;
                }

                any = true;
                for (var dy = -1; dy <= 1; dy++)
                {
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        var nx = tx + dx;
                        var ny = ty + dy;
                        if (nx >= 0 && ny >= 0 && nx < _tiles && ny < _tiles)
                        {
                            _sim[(ny * _tiles) + nx] = true;
                        }
                    }
                }
            }
        }

        if (!any)
        {
            return;
        }

        var rate = look.PoolSpreadRate * StepSeconds / (_cell * _cell);
        var perDrying = 1f / MathF.Max(1f, look.DryingSeconds);
        for (var t = 0; t < _sim.Length; t++)
        {
            if (!_sim[t])
            {
                continue;
            }

            var changed = FlowTile((t % _tiles) * TileSize, (t / _tiles) * TileSize, now, rate, perDrying);
            if (changed)
            {
                _dirty[t] = true;
                _content[t] = true;
                _tileFed[t] = now;
                _settled[t] = false;
            }

            _active[t] = changed;
        }

        // 動いたタイルの隣は次の歩で計算する（縁のセルへ流れ出した分を拾う）。
        for (var t = 0; t < _sim.Length; t++)
        {
            if (!_sim[t])
            {
                continue;
            }

            var x0 = (t % _tiles) * TileSize;
            var y0 = (t / _tiles) * TileSize;
            if (_anyCopper)
            {
                CarryCopper(x0, y0);
            }

            for (var y = y0; y < y0 + TileSize; y++)
            {
                Commit((y * _n) + x0, now);
            }
        }
    }

    /// <summary>
    /// タイル 1 つの流れを、歩の始めの厚さ・濡れた時刻だけから <see cref="_next"/> へ計算する（<see cref="_h"/>・<see cref="_fed"/> はこの歩の間は書き換えない）。
    /// 2 つのセルの間の流れを両側から同じ値で数えるので、体積が保たれ、タイルやセルを回る順に依らない。
    /// </summary>
    /// <returns><see cref="FlowNoise"/> より大きく変わったセルがあるか。</returns>
    private bool FlowTile(int x0, int y0, float now, float rate, float perDrying)
    {
        var changed = false;
        var inside = x0 > 0 && y0 > 0 && x0 + TileSize < _n && y0 + TileSize < _n; // 8 つの隣が必ず格子の中にある
        for (var y = y0; y < y0 + TileSize; y++)
        {
            var row = (y * _n) + x0;
            if (inside && !_scalar)
            {
                for (var i = row; i < row + TileSize; i += Vector256<float>.Count)
                {
                    changed |= FlowCells(i, now, rate, perDrying);
                }
            }
            else
            {
                for (var x = x0; x < x0 + TileSize; x++)
                {
                    changed |= FlowCell(x, y, now, rate, perDrying);
                }
            }
        }

        return changed;
    }

    /// <summary>セル 1 つの流れ（格子の端のタイルと、<see cref="FlowCells"/> と比べる参照の道）。</summary>
    private bool FlowCell(int x, int y, float now, float rate, float perDrying)
    {
        var i = (y * _n) + x;
        var hi = _h[i];
        var acc = 0f;
        foreach (var (nx, ny, weight) in Neighbours)
        {
            var xx = x + nx;
            var yy = y + ny;
            if (xx < 0 || yy < 0 || xx >= _n || yy >= _n)
            {
                continue;
            }

            var j = (yy * _n) + xx;
            var hj = _h[j];
            var diff = hi - hj;
            if (diff == 0f)
            {
                continue;
            }

            var from = diff > 0f ? i : j;
            var to = diff > 0f ? j : i;
            var source = _h[from];
            var over = (source * _perPin[to]) - 0.5f; // 引っかかる厚さを、半分から測ってどれだけ越えたか
            if (over < 0f)
            {
                continue; // 縁より薄い膜は、隣へ広がれない
            }

            var gate = Smooth(over); // 越えるほど通れる
            var wet = 1f - Math.Clamp((now - _fed[from] - DryDelay) * perDrying, 0f, 1f);
            var ratio = MathF.Min((hi + hj) * (0.5f / ReferenceDepth), 3f);
            var grain = 0.5f * (_grain[from] + _grain[to]);
            var share = MathF.Min(MaxFlowShare * weight, rate * ratio * ratio * ratio * weight * gate * grain * wet * wet);
            acc -= share * diff;
        }

        _next[i] = hi + acc;
        return MathF.Abs(acc) > FlowNoise;
    }

    /// <summary><see cref="FlowCell"/> を横に並んだ 8 セルまとめて（同じ式・同じ順の演算。分岐は印で選ぶ）。</summary>
    private bool FlowCells(int i, float now, float rate, float perDrying)
    {
        ref var h0 = ref MemoryMarshal.GetArrayDataReference(_h);
        ref var perPin0 = ref MemoryMarshal.GetArrayDataReference(_perPin);
        ref var fed0 = ref MemoryMarshal.GetArrayDataReference(_fed);
        ref var grain0 = ref MemoryMarshal.GetArrayDataReference(_grain);
        var hi = Vector256.LoadUnsafe(ref h0, (nuint)i);
        var any = hi;
        foreach (var offset in _offsets)
        {
            any |= Vector256.LoadUnsafe(ref h0, (nuint)(i + offset));
        }

        if (any == Vector256<float>.Zero)
        {
            hi.CopyTo(_next, i); // 空の床で、隣も空: 何も動かない
            return false;
        }

        var (zero, one, half) = (Vector256<float>.Zero, Vector256<float>.One, Vector256.Create(0.5f));
        var perPinI = Vector256.LoadUnsafe(ref perPin0, (nuint)i);
        var fedI = Vector256.LoadUnsafe(ref fed0, (nuint)i);
        var grainI = Vector256.LoadUnsafe(ref grain0, (nuint)i);
        var acc = zero;
        for (var k = 0; k < _offsets.Length; k++)
        {
            var j = (nuint)(i + _offsets[k]);
            var hj = Vector256.LoadUnsafe(ref h0, j);
            var diff = hi - hj;
            var outward = Vector256.GreaterThan(diff, zero);
            var source = Vector256.ConditionalSelect(outward, hi, hj);
            var perPinTo = Vector256.ConditionalSelect(outward, Vector256.LoadUnsafe(ref perPin0, j), perPinI);
            var beyond = (source * perPinTo) - half;
            var open = Vector256.GreaterThanOrEqual(beyond, zero); // 縁より薄い膜は、隣へ広がれない
            if (open == Vector256<float>.Zero)
            {
                continue;
            }

            var over = Vector256.Min(Vector256.Max(beyond, zero), one);
            var gate = over * over * (Vector256.Create(3f) - (Vector256.Create(2f) * over));
            var fedFrom = Vector256.ConditionalSelect(outward, fedI, Vector256.LoadUnsafe(ref fed0, j));
            var dry = Vector256.Min(Vector256.Max((Vector256.Create(now) - fedFrom - Vector256.Create(DryDelay)) * Vector256.Create(perDrying), zero), one);
            var wet = one - dry;
            var ratio = Vector256.Min((hi + hj) * Vector256.Create(0.5f / ReferenceDepth), Vector256.Create(3f));
            var grain = half * (grainI + Vector256.LoadUnsafe(ref grain0, j));
            var weight = Vector256.Create(Neighbours[k].Weight);
            var share = Vector256.Min(Vector256.Create(MaxFlowShare) * weight, Vector256.Create(rate) * ratio * ratio * ratio * weight * gate * grain * wet * wet);
            acc -= (share * diff) & open;
        }

        (hi + acc).CopyTo(_next, i);
        return Vector256.GreaterThanAny(Vector256.Abs(acc), Vector256.Create(FlowNoise));
    }

    /// <summary>1 タイルの横 1 列に、計算した厚さを入れる。増えたセルは濡れ直す（流れ込んだ所は乾くまでの時計が戻る）。</summary>
    /// <summary>タイルの中で厚くなるセルへ、厚い側の隣の血の色（銅の割合）を、流れ込む量だけ混ぜる（<see cref="Commit"/> の前。色だけで、流れは変えない）。</summary>
    private void CarryCopper(int x0, int y0)
    {
        for (var y = y0; y < y0 + TileSize; y++)
        {
            for (var x = x0; x < x0 + TileSize; x++)
            {
                var i = (y * _n) + x;
                var gain = _next[i] - _h[i];
                if (gain <= 0f)
                {
                    continue;
                }

                var (sum, weight) = (0f, 0f);
                foreach (var (dx, dy, _) in Neighbours)
                {
                    var (xx, yy) = (x + dx, y + dy);
                    var over = At(xx, yy) - _h[i];
                    if (over > 0f)
                    {
                        sum += over * _copper[(yy * _n) + xx];
                        weight += over;
                    }
                }

                if (weight > 0f)
                {
                    Dye(i, gain, sum / weight);
                }
            }
        }
    }

    private void Commit(int start, float now)
    {
        ref var h0 = ref MemoryMarshal.GetArrayDataReference(_h);
        ref var next0 = ref MemoryMarshal.GetArrayDataReference(_next);
        ref var fed0 = ref MemoryMarshal.GetArrayDataReference(_fed);
        for (var i = (nuint)start; i < (nuint)(start + TileSize); i += (nuint)Vector256<float>.Count)
        {
            var next = Vector256.LoadUnsafe(ref next0, i);
            var gained = Vector256.GreaterThan(next - Vector256.LoadUnsafe(ref h0, i), Vector256.Create(FlowNoise));
            Vector256.ConditionalSelect(gained, Vector256.Create(now), Vector256.LoadUnsafe(ref fed0, i)).StoreUnsafe(ref fed0, i);
            next.StoreUnsafe(ref h0, i);
        }
    }

    private void RenderTile(int tx, int ty, float now, BloodLook look, DynamicTexture target)
    {
        const int pad = 2;
        const int stride = TileSize + (2 * pad);
        var x0 = tx * TileSize;
        var y0 = ty * TileSize;
        // 縁をなだらかにするため、周りも含めて 3×3 でならした厚さを作る（セルの段差が輪郭のギザギザに出ない）。
        for (var y = -pad; y < TileSize + pad; y++)
        {
            for (var x = -pad; x < TileSize + pad; x++)
            {
                _smooth[((y + pad) * stride) + x + pad] = Blurred(x0 + x, y0 + y);
            }
        }

        var exponent = MathF.Max(1f, (2f / MathF.Max(0.02f, look.WetRoughness * look.WetRoughness)) - 2f);
        var drying = MathF.Max(1f, look.DryingSeconds);
        var lightHalf = Vector3.Normalize(new Vector3(0.2f, 0.95f, -0.15f));
        for (var y = 0; y < TileSize; y++)
        {
            for (var x = 0; x < TileSize; x++)
            {
                var s = ((y + pad) * stride) + x + pad;
                var h = _smooth[s];
                var o = ((y * TileSize) + x) * 4;
                if (h < 2e-5f)
                {
                    _pixels[o] = _pixels[o + 1] = _pixels[o + 2] = _pixels[o + 3] = 0;
                    continue;
                }

                var cellIndex = ((y0 + y) * _n) + x0 + x;
                var fed = _h[cellIndex] > 2e-5f ? _fed[cellIndex] : FreshestFed(x0 + x, y0 + y);
                var dry = Math.Clamp((now - fed - DryDelay) / drying, 0f, 1f);
                var thick = Smooth(h / 3.5e-3f);
                var core = Smooth((h - 2.5e-3f) / 3e-3f);
                var color = Vector3.Lerp(Vector3.Lerp(look.ThinColor, look.ThickColor, thick), look.CoreColor, core);
                color = BloodLook.Metal(look.Aged(color, dry), _copper[cellIndex]);
                var alpha = look.BloodFilmOpacity * (1f - MathF.Exp(-h / CoverDepth));

                // 光沢: 厚さの勾配から出した法線（縁は盛り上がった弯月面）と、固定の光のハーフベクトルの鏡面反射。乾くほど消える。
                var gx = (_smooth[s + 1] - _smooth[s - 1]) / (2f * _cell);
                var gz = (_smooth[s + stride] - _smooth[s - stride]) / (2f * _cell);
                var slope = new Vector2(gx, gz) * Meniscus;
                if (slope.LengthSquared() > 0.36f)
                {
                    slope *= 0.6f / slope.Length(); // 傾きの上限: 厚い血だまりの広い斜面が大きな光の面にならない（実物大の薄い液体に見える）
                }

                var normal = Vector3.Normalize(new Vector3(-slope.X, 1f, -slope.Y));
                var facing = Vector3.Dot(normal, lightHalf);
                var specular = facing > 0.9f ? MathF.Pow(facing, exponent) * (1f - dry) : 0f; // 0.9 未満は鏡面の裾（無視できる）
                var sheen = 0.07f * (1f - dry) * thick * (1f - dry);
                var shine = Math.Clamp((0.85f * specular) + sheen, 0f, 1f);
                color = Vector3.Lerp(color, new Vector3(1f, 0.82f, 0.80f), shine);
                alpha = MathF.Max(alpha, 0.6f * specular * look.BloodFilmOpacity);

                _pixels[o] = (byte)Math.Clamp(color.X * 255f + 0.5f, 0f, 255f);
                _pixels[o + 1] = (byte)Math.Clamp(color.Y * 255f + 0.5f, 0f, 255f);
                _pixels[o + 2] = (byte)Math.Clamp(color.Z * 255f + 0.5f, 0f, 255f);
                _pixels[o + 3] = (byte)Math.Clamp(alpha * 255f + 0.5f, 0f, 255f);
            }
        }

        target.PaintRegion(x0, y0, TileSize, TileSize, _pixels);
    }

    /// <summary>縁の傾きの強調（実物の厚さの勾配は緩すぎて光らない。縁の接触角の見た目の誇張）。</summary>
    private const float Meniscus = 12f;

    private float Blurred(int x, int y)
    {
        var centre = At(x, y);
        return (0.4f * centre) + (0.15f * (At(x - 1, y) + At(x + 1, y) + At(x, y - 1) + At(x, y + 1)));
    }

    /// <summary>セルとその 8 つの隣のうち、最も新しく血が入った時刻（縁のならした膜が、乾いた色の縁取りにならないように）。</summary>
    private float FreshestFed(int x, int y)
    {
        var best = 0f;
        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                var xx = x + dx;
                var yy = y + dy;
                if (xx >= 0 && yy >= 0 && xx < _n && yy < _n && _h[(yy * _n) + xx] > 2e-5f)
                {
                    best = MathF.Max(best, _fed[(yy * _n) + xx]);
                }
            }
        }

        return best;
    }

    private float At(int x, int y) => x < 0 || y < 0 || x >= _n || y >= _n ? 0f : _h[(y * _n) + x];

    /// <summary>このセルの血の銅の割合（床を踏んだ足が拾う色）。</summary>
    public float CopperAt(Vector2 at)
    {
        var (x, y) = ToCell(at);
        return x < 0 || y < 0 || x >= _n || y >= _n ? 0f : _copper[(y * _n) + x];
    }

    /// <summary>厚さ <paramref name="added"/> の血（銅の割合 <paramref name="copper"/>）がセルに混ざる（足す前に呼ぶ）。</summary>
    private void Dye(int i, float added, float copper)
    {
        _anyCopper |= copper > 0f;
        if (_copper[i] != copper)
        {
            _copper[i] = ((_copper[i] * _h[i]) + (copper * added)) / MathF.Max(1e-12f, _h[i] + added);
        }
    }

    private void DepositPoint(Vector2 at, float volume, float now, float copper)
    {
        var (cx, cy) = ToCell(at);
        if (cx < 0 || cy < 0 || cx >= _n || cy >= _n)
        {
            return;
        }

        var i = (cy * _n) + cx;
        Dye(i, volume / (_cell * _cell), copper);
        _h[i] += volume / (_cell * _cell);
        _fed[i] = now;
        Touch(cx, cy, now);
    }

    private static float Square(float x) => x * x;

    /// <summary>半径 <paramref name="radius"/> [m] 以内で、中心に最も近い濡れたセル。無ければ null。</summary>
    private (int X, int Y)? NearestWet(int cx, int cy, float radius)
    {
        var reach = Math.Max(1, (int)MathF.Ceiling(radius / _cell));
        var best = float.MaxValue;
        (int X, int Y)? found = null;
        for (var y = Math.Max(0, cy - reach); y <= Math.Min(_n - 1, cy + reach); y++)
        {
            for (var x = Math.Max(0, cx - reach); x <= Math.Min(_n - 1, cx + reach); x++)
            {
                if (_h[(y * _n) + x] < 2f * MinWet)
                {
                    continue;
                }

                var d = ((x - cx) * (x - cx)) + ((y - cy) * (y - cy));
                if (d < best && d * _cell * _cell <= radius * radius)
                {
                    best = d;
                    found = (x, y);
                }
            }
        }

        return found;
    }

    /// <summary>格子のセル範囲（両端を含む）にかかるタイル（と、縁の法線のために 1 つ外のタイル）を、計算・描き直しの対象にする。</summary>
    private void TouchRect(int x0, int y0, int x1, int y1, float now)
    {
        var tx0 = Math.Max(0, ((Math.Max(0, x0) - 3) / TileSize));
        var ty0 = Math.Max(0, ((Math.Max(0, y0) - 3) / TileSize));
        var tx1 = Math.Min(_tiles - 1, (Math.Min(_n - 1, x1) + 3) / TileSize);
        var ty1 = Math.Min(_tiles - 1, (Math.Min(_n - 1, y1) + 3) / TileSize);
        for (var ty = ty0; ty <= ty1; ty++)
        {
            for (var tx = tx0; tx <= tx1; tx++)
            {
                var t = (ty * _tiles) + tx;
                _active[t] = true;
                _dirty[t] = true;
                _content[t] = true;
                _settled[t] = false;
                _tileFed[t] = now;
            }
        }
    }

    private void Touch(int x, int y, float now)
    {
        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                var tx = (x / TileSize) + dx;
                var ty = (y / TileSize) + dy;
                if (tx < 0 || ty < 0 || tx >= _tiles || ty >= _tiles || ((dx != 0 || dy != 0) && !EdgeNear(x, y, dx, dy)))
                {
                    continue;
                }

                var t = (ty * _tiles) + tx;
                _active[t] = true;
                _dirty[t] = true;
                _content[t] = true;
                _settled[t] = false;
                _tileFed[t] = now;
            }
        }
    }

    private static bool EdgeNear(int x, int y, int dx, int dy)
    {
        var lx = x % TileSize;
        var ly = y % TileSize;
        var nearX = dx == 0 || (dx < 0 ? lx < 3 : lx >= TileSize - 3);
        var nearY = dy == 0 || (dy < 0 ? ly < 3 : ly >= TileSize - 3);
        return nearX && nearY;
    }

    private (int X, int Y) ToCell(Vector2 at)
    {
        var p = (at - _origin) / _cell;
        return ((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y));
    }

    /// <summary>床の粗さ: セルごとの、縁が引っかかる厚さ（広い起伏と細かい起伏の滑らかな雑音。決まった種）。</summary>
    private void BuildPins()
    {
        const int coarse = 6;
        const int fine = 2;
        for (var y = 0; y < _n; y++)
        {
            for (var x = 0; x < _n; x++)
            {
                var noise = (0.65f * ValueNoise(x, y, coarse, 11u)) + (0.35f * ValueNoise(x, y, fine, 29u));
                _pin[(y * _n) + x] = PinDepth * (0.45f + (1.1f * noise));
                _perPin[(y * _n) + x] = 1f / _pin[(y * _n) + x];
                var rough = (0.6f * ValueNoise(x, y, 10, 53u)) + (0.4f * ValueNoise(x, y, 4, 71u));
                _grain[(y * _n) + x] = 0.5f + (1.0f * rough); // 床の濡れやすさ: 濡れやすい所へは速く、そうでない所へは遅く広がる（縁が指のように伸びる）
            }
        }
    }

    private static float ValueNoise(int x, int y, int period, uint seed)
    {
        var gx = x / period;
        var gy = y / period;
        var fx = Smooth((x % period) / (float)period);
        var fy = Smooth((y % period) / (float)period);
        var a = Unit(Hash(gx, gy, seed), 0);
        var b = Unit(Hash(gx + 1, gy, seed), 0);
        var c = Unit(Hash(gx, gy + 1, seed), 0);
        var d = Unit(Hash(gx + 1, gy + 1, seed), 0);
        return float.Lerp(float.Lerp(a, b, fx), float.Lerp(c, d, fx), fy);
    }

    private static uint Hash(int x, int y, uint seed)
    {
        unchecked
        {
            var h = ((uint)x * 374761393u) + ((uint)y * 668265263u) + (seed * 2246822519u);
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }
    }

    private static float Unit(uint hash, uint salt)
    {
        unchecked
        {
            var h = (hash + (salt * 0x9E3779B9u)) * 2654435761u;
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }

    private static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - (2f * x));
    }
}
