using System.Numerics;
using Aigis.Render;

namespace MiniRing;

/// <summary>
/// 床の血（描画だけ。試合に効かない）: 床に落ちた血はすべて 1 つのモデルを通る。小さな滴の着地の跡も、何滴も落ちて溜まった血だまりも、
/// 刃から飛んだ筋の跡も、同じ「濡れた血の溜まり」で、光沢のある濡れた状態から連続に乾いて床の布に焼き付く（途中で消えたり、別の絵に切り替わったりしない）。
/// <list type="bullet">
/// <item>量 → 面積: 面積 = 量 / 深さ。量が少ないほど膜は薄い（深さ ∝ ∛量、<see cref="Depth"/> が上限。滴は相似に潰れて広がる）ので、1 滴は数 mm の薄い跡、溜まれば深い血だまり。</item>
/// <item>形: 床に寝て当たった滴は進む向きに細長い（<see cref="Pool.Stretch"/>）。面積は量で決まり、広がっても形は変わらない。融合すれば丸へ近づく。</item>
/// <item>広がり方: 粘い液体なので目標の広さへ指数的に近づく（<see cref="SpreadSeconds"/>）。</item>
/// <item>融合: 縁が触れた溜まりは 1 つになる（量を足し、中心は量の重み）。</item>
/// <item>見た目: 濡れている間は光沢のある薄い円盤（縁は明るい薄膜、内側は暗い赤、芯は黒に近い赤。縁は揺れた丸の和）。
/// 乾く（<see cref="BloodLook.DryingSeconds"/> かけて赤褐色・つや消しへ連続に変わる）と、<b>同じ形・同じ色</b>で床の布へ焼き付けて円盤を消す。</item>
/// </list>
/// </summary>
internal sealed class BloodPools
{
    /// <summary>血だまりの膜の深さの上限 [m]（溜まった血。布に染みた薄い膜より厚い）。</summary>
    public const float Depth = 1.5e-3f;

    /// <summary>この量 [m³]（6 mL）より少ない溜まりは、膜が薄い（深さ = <see cref="Depth"/> × ∛(量 / これ)、半径は量の 1/3 乗で小さくなる）。</summary>
    public const float ThickFrom = 6e-6f;

    /// <summary>これ [m³] より小さい滴（直径 約 1.4 mm 未満の霧）は、床に濡れた跡を残さない（細かすぎて見えず、数だけが増えて床が水玉になる）。</summary>
    public const float MinMark = 3e-9f;

    /// <summary>落ちた滴をその溜まりに集める距離 [m]（溜まりの縁からの余り。ほぼ接したものだけ）。</summary>
    public const float Gather = 0.05f;

    /// <summary>
    /// これ [m³]（直径 約 6.6 mm）より小さい滴は、単独では床に跡を作らない（点々のまだらになる）。近くの溜まりに落ちれば、その血に混ざって量を足す
    /// （<see cref="FeedReach"/> まで）。ひとまとまりの液体として溜まるのは、大きな滴か、何滴も落ちて寄った所だけ。
    /// </summary>
    public const float MinSeed = 1.5e-7f;

    /// <summary>種に届かない小さな滴を同じ所へ合わせる距離 [m] と、覚えておく数の上限。</summary>
    public const float PendingReach = 0.04f;
    public const int MaxPending = 64;

    /// <summary>小さな滴が近くの溜まりに引き寄せられて混ざる距離 [m]（縁からの余り。濡れた縁が表面張力で滴を引き込む）。</summary>
    public const float FeedReach = 0.2f;

    /// <summary>目標の広さへ近づく時間の目安 [s]（粘性: 血の粘度は水の約 4 倍。広がるのに数秒かかる）。</summary>
    public const float SpreadSeconds = 1.6f;

    /// <summary>血が止まってから乾き始めるまでの時間 [s]。</summary>
    public const float DryDelay = 8f;

    /// <summary>同時に濡れて描く溜まりの上限（超えたら古いものから、今の色のまま焼き付ける）。</summary>
    public const int MaxWet = 220;

    /// <summary>この半径 [m] より小さい溜まりは、縁・内側・芯の層に分けず、1 枚の円盤で描く（描く数を抑える）。</summary>
    public const float SimpleBelow = 0.012f;

    /// <summary>床に寝て当たる向きの伸び（横の速さ / 落ちる速さ）の上限。</summary>
    public const float MaxStretch = 6f;

    /// <summary>円盤を床の布から浮かせる高さ [m]（物理の空間。布は 0.03 浮いている）と、層ごとの重ね高さ。</summary>
    private const float Lift = 0.0315f;
    private const float Layer = 0.0012f;
    private const int Lobes = 7;

    private readonly List<Pool> _pools = [];
    private readonly List<Footprint> _scratch = [];
    private readonly List<(Vector2 At, float Volume)> _pending = [];
    private int _nextSeed = 1;

    /// <summary>描いている溜まりの数。</summary>
    public int Drawn => _pools.Count;

    /// <summary>床の布に焼き付ける丸（<paramref name="From"/> から <paramref name="To"/> までの太さ <paramref name="Radius"/> の線。同じ点なら丸）。</summary>
    public readonly record struct Stamp(Vector2 From, Vector2 To, float Radius, Vector3 Color, bool Dry);

    /// <summary>
    /// 落ちた滴（体積 <paramref name="volume"/>）を近くの溜まりに足す（無ければ作る）。<paramref name="slide"/> は床に着いたときの横の速さ、
    /// <paramref name="fall"/> は落ちる速さで、横の速さが勝つほど進む向きに細長い跡になる。
    /// </summary>
    public void Add(Vector2 at, float volume, float now, Vector2 slide, float fall)
    {
        if (volume < MinMark)
        {
            return;
        }

        var stretch = slide.LengthSquared() < 1e-6f ? 1f : Math.Clamp(slide.Length() / MathF.Max(0.5f, fall), 1f, MaxStretch);
        var dir = stretch > 1f ? Vector2.Normalize(slide) : Vector2.UnitX;
        var index = -1;
        var best = float.MaxValue;
        var reach = volume < MinSeed ? FeedReach : Gather;
        for (var i = 0; i < _pools.Count; i++)
        {
            var gap = Vector2.Distance(_pools[i].Center, at) - RadiusOf(_pools[i].Volume);
            if (gap < reach && gap < best)
            {
                (best, index) = (gap, i);
            }
        }

        if (index < 0)
        {
            if (volume < MinSeed && !Accumulate(at, ref volume))
            {
                return;
            }

            _pools.Add(new Pool(at, volume, 0f, now, _nextSeed++, dir, stretch));
            index = _pools.Count - 1;
        }
        else
        {
            var p = _pools[index];
            var total = p.Volume + volume;
            var blended = 1f + ((((p.Stretch - 1f) * p.Volume) + ((stretch - 1f) * volume)) / total); // 混ざれば丸へ近づく
            var center = p.Center + ((at - p.Center) * (volume / total)); // 引き込んだ滴の方へ、量の重みで中心が寄る（筋になって伸びる）
            _pools[index] = p with { Center = center, Volume = total, Fed = now, Stretch = blended, Dir = volume > p.Volume ? dir : p.Dir };
        }

        MergeInto(index);
    }

    /// <summary>
    /// 小さな滴（<see cref="MinSeed"/> 未満）を、近くの落ちた滴と合わせる。合計が <see cref="MinSeed"/> に届けば true（<paramref name="volume"/> を合計にして、新しい溜まりの種にする）。
    /// 届かないうちは跡を作らない（滴り続ける血は、同じ所に落ちて溜まる）。
    /// </summary>
    private bool Accumulate(Vector2 at, ref float volume)
    {
        for (var i = 0; i < _pending.Count; i++)
        {
            if (Vector2.Distance(_pending[i].At, at) < PendingReach)
            {
                var total = _pending[i].Volume + volume;
                if (total >= MinSeed)
                {
                    volume = total;
                    _pending.RemoveAt(i);
                    return true;
                }

                _pending[i] = (_pending[i].At + ((at - _pending[i].At) * (volume / total)), total);
                return false;
            }
        }

        if (_pending.Count >= MaxPending)
        {
            _pending.RemoveAt(0);
        }

        _pending.Add((at, volume));
        return false;
    }

    /// <summary>溜まりを時間で進める: 広がる・乾く。床の布に焼き付ける丸を <paramref name="stamps"/> に入れる。</summary>
    public void Step(float now, float dt, BloodLook look, List<Stamp> stamps)
    {
        var spread = 1f - MathF.Exp(-dt / SpreadSeconds);
        for (var i = _pools.Count - 1; i >= 0; i--)
        {
            if (i < _pools.Count)
            {
                MergeInto(i); // 広がって縁が触れた溜まりは 1 つになる
            }
        }

        for (var i = _pools.Count - 1; i >= 0; i--)
        {
            var p = _pools[i];
            var target = RadiusOf(p.Volume);
            var radius = p.Radius <= 0f ? target * 0.3f : p.Radius + ((target - p.Radius) * spread); // 初めは小さく、にじんで広がる
            p = p with { Radius = radius };
            if (DryOf(p, now, look) >= 1f)
            {
                Bake(p, look, 1f, stamps);
                _pools.RemoveAt(i);
                continue;
            }

            _pools[i] = p;
        }

        while (_pools.Count > MaxWet)
        {
            var oldest = 0;
            for (var i = 1; i < _pools.Count; i++)
            {
                if (_pools[i].Fed < _pools[oldest].Fed)
                {
                    oldest = i;
                }
            }

            Bake(_pools[oldest], look, DryOf(_pools[oldest], now, look), stamps);
            _pools.RemoveAt(oldest);
        }
    }

    /// <summary>濡れている溜まりを、光沢のある薄い円盤の重ね（物理の空間）で描く。</summary>
    public void WriteInstances(ICollection<PrimitiveInstance> into, BloodLook look, float floor, float now)
    {
        foreach (var p in _pools)
        {
            if (p.Radius <= 0.0005f)
            {
                continue;
            }

            var dry = DryOf(p, now, look);
            var finish = new SurfaceFinish(look.Roughness(dry), look.Metallic);
            var baseY = floor + Lift;
            if (p.Radius < SimpleBelow)
            {
                var color = new Vector4(look.Aged(LayerColor(look, 1), dry), 1f);
                AddFootprints(into, p, 1f, false, baseY, color, finish);
                continue;
            }

            for (var layer = 0; layer < 3; layer++)
            {
                // 縁は細い薄膜（明るめ）、内側は厚い膜（暗い赤）、芯は黒に近い赤。内側の層ほど小さい相似形（縁から内へ色が深くなる）。
                var color = new Vector4(look.Aged(LayerColor(look, layer), dry), 1f);
                AddFootprints(into, p, LayerScale(layer), true, baseY + (layer * Layer), color, finish);
            }
        }
    }

    private static float LayerScale(int layer) => layer switch { 0 => 1f, 1 => 0.88f, _ => 0.5f };

    private static Vector3 LayerColor(BloodLook look, int layer) => layer switch
    {
        0 => Vector3.Lerp(look.ThinColor, look.ThickColor, 0.55f),
        1 => look.ThickColor,
        _ => Vector3.Lerp(look.ThickColor, look.CoreColor, 0.7f),
    };

    /// <summary>濡れた溜まりの最外層と同じ形を、床の布へ焼き付ける（色は乾き具合 <paramref name="dry"/> での最外層の色。乾ききれば乾いた血の色）。</summary>
    private void Bake(Pool p, BloodLook look, float dry, List<Stamp> stamps)
    {
        var color = look.Aged(LayerColor(look, 0), dry);
        _scratch.Clear();
        Footprints(p, 1f, p.Radius >= SimpleBelow, _scratch);
        foreach (var f in _scratch)
        {
            var half = MathF.Max(0f, f.Along - f.Across);
            var axis = f.Direction * half;
            stamps.Add(new Stamp(f.Center - axis, f.Center + axis, f.Across, color, Dry: dry >= 1f));
        }
    }

    private void AddFootprints(ICollection<PrimitiveInstance> into, Pool p, float scale, bool lobes, float y, Vector4 color, SurfaceFinish finish)
    {
        _scratch.Clear();
        Footprints(p, scale, lobes, _scratch);
        foreach (var f in _scratch)
        {
            var angle = MathF.Atan2(-f.Direction.Y, f.Direction.X);
            var model = Matrix4x4.CreateScale(f.Along * 2f, Layer, f.Across * 2f) * Matrix4x4.CreateRotationY(angle) * Matrix4x4.CreateTranslation(f.Center.X, y + (Layer * 0.5f), f.Center.Y);
            into.Add(new PrimitiveInstance(PrimitiveKind.Cylinder, model, Vector3.Zero, color, Finish: finish));
        }
    }

    /// <summary>
    /// 溜まりの形 = 中心の楕円に、ずらした楕円を重ねたもの（縁が真円にならない）。面積は量で決まり、細長さは <see cref="Pool.Stretch"/>
    /// （長い半径 = r√s、短い半径 = r/√s）。同じ種で全部の層が同じ形になる（層ごとに縮めた相似形）ので、焼き付けても形が変わらない。
    /// </summary>
    private static void Footprints(Pool p, float scale, bool lobes, List<Footprint> into)
    {
        var root = MathF.Sqrt(p.Stretch);
        var along = p.Radius * scale * root;
        var across = p.Radius * scale / root;
        var dir = p.Dir;
        var side = new Vector2(-dir.Y, dir.X);
        into.Add(new Footprint(p.Center, along * 0.7f, across * 0.7f, dir));
        if (!lobes)
        {
            return;
        }

        for (var k = 0; k < Lobes; k++)
        {
            var rng = new Seeded((uint)(p.Seed * 31) + (uint)k);
            var angle = rng.Next() * MathF.Tau;
            var reach = 0.28f + (0.14f * rng.Next());
            var size = 0.5f + (0.16f * rng.Next());
            var offset = (dir * (MathF.Cos(angle) * reach * along)) + (side * (MathF.Sin(angle) * reach * across));
            into.Add(new Footprint(p.Center + offset, along * size, across * size, dir));
        }
    }

    /// <summary>乾き具合（0 = 濡れ、1 = 乾いた）: 血が止まってから <see cref="DryDelay"/> 経って、<see cref="BloodLook.DryingSeconds"/> かけて 1 へ。</summary>
    private static float DryOf(Pool p, float now, BloodLook look) => Math.Clamp((now - p.Fed - DryDelay) / MathF.Max(1f, look.DryingSeconds), 0f, 1f);

    /// <summary>量から出る、同じ面積の円の半径。少量は膜が薄い（深さ ∝ ∛量）ので、1 滴でも数 mm の跡になる。</summary>
    private static float RadiusOf(float volume)
    {
        var depth = Depth * MathF.Min(1f, MathF.Cbrt(volume / ThickFrom));
        return MathF.Sqrt(volume / (MathF.PI * MathF.Max(depth, 1e-6f)));
    }

    /// <summary>広がって重なった溜まりを 1 つにする（量を足し、中心は量の重み、形は丸へ近づく）。</summary>
    private void MergeInto(int index)
    {
        for (var i = _pools.Count - 1; i >= 0; i--)
        {
            if (i == index)
            {
                continue;
            }

            var a = _pools[index];
            var b = _pools[i];
            if (Vector2.Distance(a.Center, b.Center) < RadiusOf(a.Volume) + RadiusOf(b.Volume))
            {
                var volume = a.Volume + b.Volume;
                var stretch = 1f + ((((a.Stretch - 1f) * a.Volume) + ((b.Stretch - 1f) * b.Volume)) / volume);
                var big = a.Volume >= b.Volume ? a : b;
                _pools[index] = new Pool(((a.Center * a.Volume) + (b.Center * b.Volume)) / volume, volume, MathF.Max(a.Radius, b.Radius), MathF.Max(a.Fed, b.Fed), a.Seed, big.Dir, stretch);
                _pools.RemoveAt(i);
                if (i < index)
                {
                    index--;
                }
            }
        }
    }

    private readonly record struct Pool(Vector2 Center, float Volume, float Radius, float Fed, int Seed, Vector2 Dir, float Stretch);

    private readonly record struct Footprint(Vector2 Center, float Along, float Across, Vector2 Direction);

    private struct Seeded(uint state)
    {
        private uint _state = (state * 2654435761u) | 1u;

        public float Next()
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return (_state & 0xFFFFFF) / 16777216f;
        }
    }
}
