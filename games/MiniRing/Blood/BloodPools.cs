using System.Numerics;
using Aigis.Render;

namespace MiniRing;

/// <summary>
/// 床の血だまり（描画だけ。試合に効かない）: 落ちた血が溜まって広がり、近い血だまりと融合し、血が止まれば乾く。
/// <list type="bullet">
/// <item>量 → 面積: 深さ <see cref="Depth"/> の膜として面積 = 量 / 深さ。量が増えれば（出血が続けば）広がる。</item>
/// <item>広がり方: 粘い液体なので目標の広さへ指数的に近づく（<see cref="SpreadSeconds"/>）。落ちた瞬間に丸が出るのでなく、にじんで広がる。</item>
/// <item>融合: 縁が触れた血だまりは 1 つになる（量を足し、中心は量の重み）。</item>
/// <item>見た目: 濡れている間は光沢のある薄い円盤を重ねる（縁は明るい薄膜、内側は暗い赤、芯は黒に近い赤。縁は揺れた丸の和）。
/// 乾く（<see cref="BloodLook.DryingSeconds"/> かけて、赤褐色・つや消しへ連続に変わる）と床の布へ焼き付けて円盤を消す。</item>
/// </list>
/// </summary>
internal sealed class BloodPools
{
    /// <summary>血だまりの膜の深さ [m]（溜まった血。布に染みた薄い膜より厚い）。</summary>
    public const float Depth = 1.5e-3f;

    /// <summary>血だまりとして描き始める量 [m³]（6 mL）。これより少なく散った滴は床に残さない。</summary>
    public const float MinVolume = 6e-6f;

    /// <summary>血だまりとして描き始める滴の数（同じ所へ何滴も落ちて溜まった所だけが血だまり）。</summary>
    public const int MinDrops = 20;

    /// <summary>落ちた滴をその血だまりに集める距離 [m]（血だまりの縁からの余り。床の血は流れて寄り合う）。</summary>
    public const float Gather = 0.5f;

    /// <summary>目標の広さへ近づく時間の目安 [s]（粘性: 血の粘度は水の約 4 倍。広がるのに数秒かかる）。</summary>
    public const float SpreadSeconds = 1.6f;

    /// <summary>血が止まってから乾き始めるまでの時間 [s]。</summary>
    public const float DryDelay = 8f;

    /// <summary>量が <see cref="MinVolume"/> に届かないまま放っておかれた血だまりを捨てる時間 [s]（数えるだけの血だまりが増え続けないように）。</summary>
    public const float StrayLifetime = 20f;

    /// <summary>同時に濡れて描く血だまりの上限（超えたら古いものから乾いたことにして焼き付ける）。</summary>
    public const int MaxWet = 20;

    /// <summary>円盤を床の布から浮かせる高さ [m]（物理の空間。布は 0.03 浮いている）と、層ごとの重ね高さ。</summary>
    private const float Lift = 0.0315f;
    private const float Layer = 0.0012f;

    private readonly List<Pool> _pools = [];
    private int _nextSeed = 1;

    /// <summary>描いている（<see cref="MinVolume"/> を超えた）血だまりの数。</summary>
    public int Drawn => _pools.Count(p => p.Radius > 0f);

    /// <summary>血だまりに焼き付ける指示（床の布の上の丸）。</summary>
    public readonly record struct Stamp(Vector2 Center, float Radius, Vector3 Color, bool Dry);

    /// <summary>落ちた滴（体積 <paramref name="volume"/>）を近くの血だまりに足す（無ければ作る）。</summary>
    public void Add(Vector2 at, float volume, float now)
    {
        var index = -1;
        var best = float.MaxValue;
        for (var i = 0; i < _pools.Count; i++)
        {
            var gap = Vector2.Distance(_pools[i].Center, at) - RadiusOf(_pools[i].Volume);
            if (gap < Gather && gap < best)
            {
                (best, index) = (gap, i);
            }
        }

        if (index < 0)
        {
            _pools.Add(new Pool(at, volume, 0f, 0f, 1, now, _nextSeed++));
            index = _pools.Count - 1;
        }
        else
        {
            var p = _pools[index];
            _pools[index] = p with { Volume = p.Volume + volume, Drops = p.Drops + 1, Fed = now };
        }

        MergeInto(index);
    }

    /// <summary>血だまりを時間で進める: 広がる・乾く。床の布に焼き付ける丸を <paramref name="stamps"/> に入れる。</summary>
    public void Step(float now, float dt, BloodLook look, List<Stamp> stamps)
    {
        var spread = 1f - MathF.Exp(-dt / SpreadSeconds);
        for (var i = _pools.Count - 1; i >= 0; i--)
        {
            var p = _pools[i];
            var drawable = p.Volume >= MinVolume && p.Drops >= MinDrops;
            if (!drawable)
            {
                if (now - p.Fed > StrayLifetime)
                {
                    _pools.RemoveAt(i);
                }

                continue;
            }

            var target = RadiusOf(p.Volume);
            var radius = p.Radius <= 0f ? target * 0.3f : p.Radius + ((target - p.Radius) * spread); // 初めは小さく、にじんで広がる
            var dry = DryOf(p, now, look);
            if (dry >= 1f)
            {
                stamps.Add(new Stamp(p.Center, radius, look.DryColor, Dry: true));
                _pools.RemoveAt(i);
                continue;
            }

            if (radius > p.Stamped * 1.04f)
            {
                stamps.Add(new Stamp(p.Center, radius, look.WetColor(Depth), Dry: false));
                p = p with { Stamped = radius };
            }

            _pools[i] = p with { Radius = radius };
        }

        while (_pools.Count(p => p.Radius > 0f) > MaxWet)
        {
            var oldest = _pools.Select((p, i) => (p, i)).Where(x => x.p.Radius > 0f).MinBy(x => x.p.Fed);
            stamps.Add(new Stamp(oldest.p.Center, oldest.p.Radius, look.DryColor, Dry: true));
            _pools.RemoveAt(oldest.i);
        }
    }

    /// <summary>濡れている血だまりを、光沢のある薄い円盤の重ね（物理の空間）で描く。</summary>
    public void WriteInstances(ICollection<PrimitiveInstance> into, BloodLook look, float floor, float now)
    {
        foreach (var p in _pools)
        {
            if (p.Radius <= 0.01f)
            {
                continue;
            }

            var dry = DryOf(p, now, look);
            var finish = new SurfaceFinish(look.Roughness(dry), look.Metallic);
            var baseY = floor + Lift;
            var rng = new Seeded((uint)p.Seed);
            // 縁の揺れた丸: 中心の円盤に、ずらした丸を重ねる（形は血だまりごとに決まり、広がっても変わらない）
            const int lobes = 7;
            for (var layer = 0; layer < 3; layer++)
            {
                // 縁は細い薄膜（明るめ）、内側は厚い膜（暗い赤）、芯は黒に近い赤。内側の層ほど小さく、縁から内へ色が深くなる。
                var scale = layer switch { 0 => 1f, 1 => 0.88f, _ => 0.5f };
                var wet = layer switch { 0 => Vector3.Lerp(look.ThinColor, look.ThickColor, 0.55f), 1 => look.ThickColor, _ => Vector3.Lerp(look.ThickColor, look.CoreColor, 0.7f) };
                var color = new Vector4(look.Aged(wet, dry), 1f);
                var y = baseY + (layer * Layer);
                AddDisc(into, p.Center, y, p.Radius * scale * 0.7f, color, finish);
                for (var k = 0; k < lobes; k++)
                {
                    // 同じ種で全部の層が同じ形になる（層ごとに縮めた相似形）。縁は丸の和なので真円にならない。
                    rng = new Seeded((uint)(p.Seed * 31) + (uint)k);
                    var angle = rng.Next() * MathF.Tau;
                    var reach = p.Radius * scale * (0.28f + (0.14f * rng.Next()));
                    var size = p.Radius * scale * (0.5f + (0.16f * rng.Next()));
                    AddDisc(into, p.Center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * reach), y, size, color, finish);
                }
            }
        }
    }

    private static void AddDisc(ICollection<PrimitiveInstance> into, Vector2 center, float y, float radius, Vector4 color, SurfaceFinish finish)
    {
        var model = Matrix4x4.CreateScale(radius * 2f, Layer, radius * 2f) * Matrix4x4.CreateTranslation(center.X, y + (Layer * 0.5f), center.Y);
        into.Add(new PrimitiveInstance(PrimitiveKind.Cylinder, model, Vector3.Zero, color, Finish: finish));
    }

    /// <summary>乾き具合（0 = 濡れ、1 = 乾いた）: 血が止まってから <see cref="DryDelay"/> 経って、<see cref="BloodLook.DryingSeconds"/> かけて 1 へ。</summary>
    private static float DryOf(Pool p, float now, BloodLook look) => Math.Clamp((now - p.Fed - DryDelay) / MathF.Max(1f, look.DryingSeconds), 0f, 1f);

    private static float RadiusOf(float volume) => MathF.Sqrt(volume / (MathF.PI * Depth));

    /// <summary>広がって重なった血だまりを 1 つにする（量を足し、中心は量の重み）。</summary>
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
                _pools[index] = new Pool(((a.Center * a.Volume) + (b.Center * b.Volume)) / volume, volume, MathF.Max(a.Radius, b.Radius), MathF.Max(a.Stamped, b.Stamped), a.Drops + b.Drops, MathF.Max(a.Fed, b.Fed), a.Seed);
                _pools.RemoveAt(i);
                if (i < index)
                {
                    index--;
                }
            }
        }
    }

    private readonly record struct Pool(Vector2 Center, float Volume, float Radius, float Stamped, int Drops, float Fed, int Seed);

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
