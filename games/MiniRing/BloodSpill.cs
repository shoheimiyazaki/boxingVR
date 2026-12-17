using System.Numerics;
using Aigis.Render;

namespace MiniRing;

/// <summary>
/// 傷口から出る血を見せ、床に落ちた血を床の染みとして残す（描画だけ。試合に効かない: 試合の乱数・物理を読まず、書かない）。
/// <para>
/// 血の出どころと量は体のモデルの値（<see cref="Fighter.WriteBleedOutlets"/>: 傷の場所・外向き・出る速さ [m³/s]・動脈の圧）をそのまま使い、
/// 見た目のための倍率を掛けない。出た量を滴（<see cref="DropVolume"/>）に分け、滴は重力だけで飛び、床に着いたら、その体積が
/// 薄い膜（<see cref="FilmThickness"/>）に広がった丸として床の布（<see cref="DynamicTexture"/>）に描く。
/// 動脈から出る滴は √(2P/ρ) の速さ（今の圧で）を心拍で脈打たせて噴き出し、臓器からの血は傷からにじみ出る。
/// </para>
/// <para>
/// 床の跡は 3 種類（2026-12-17、ユーザーの指定。細かい点のまだらをやめてメリハリを付ける）:
/// <list type="number">
/// <item>体から滴った血（<see cref="BloodKind.Body"/>）: 近くに落ちた滴は 1 つの血だまりに集め、集まった量が <see cref="MinPoolVolume"/> を超え、
/// <see cref="MinPoolDrops"/> 滴以上が溜まったら、
/// 量の膜（<see cref="PoolFilm"/>）の広さの縁の揺れた丸として描く。それより少ない散った滴は描かない（細かい点を残さない）。</item>
/// <item>武器から飛んだ血（<see cref="BloodKind.CastOff"/>）: 刃が肉を断った瞬間（<see cref="WeaponHitEvent"/>）、当たった点の武器の速度で、振りの向きへ血を飛ばす。
/// 量は壊したセルの数、速さは振りの速さから。床に寝て当たるほど細長い筋（頭の丸 + 進む向きへ伸びる尾 + 先の小さな飛沫）になり、
/// 筋の向き = 振った向き、長さ = 振りの速さ、本数と太さ = ダメージの量が床から読める。</item>
/// <item>破片の血（<see cref="BloodKind.Tissue"/>）: 切り落とされた破片が床に落ちた所に、血と、破片の断面の組織（肉・脂・骨）の色を混ぜたまだらの跡を焼き付ける。</item>
/// </list>
/// </para>
/// </summary>
public sealed class BloodSpill
{
    /// <summary>滴 1 つの体積 [m³]（0.4 mL）。細かくすると数が増えるだけで、床の染みの量は同じ。</summary>
    public const float DropVolume = 4e-7f;

    /// <summary>床に広がった血の膜の厚さ [m]（キャンバスの布に染みた薄い膜）。染みの丸の大きさ = 体積 / 厚さ。</summary>
    public const float FilmThickness = 6e-4f;

    /// <summary>血だまりの膜の厚さ [m]（溜まった血。キャンバスに薄く染みた <see cref="FilmThickness"/> より厚い）。</summary>
    public const float PoolFilm = 1.5e-3f;

    /// <summary>刃から飛んで床に寝て当たった血の膜の厚さ [m]（勢いで薄く伸びる）。</summary>
    public const float CastFilm = 2e-4f;

    /// <summary>血だまりを描き始める量 [m³]（6 mL。1.5 mL では噴いた滴が別々の小さな丸として床一面に散った）。これより少なく散った滴は床に残さない。</summary>
    public const float MinPoolVolume = 6e-6f;

    /// <summary>血だまりを描き始める滴の数（同じ所へ何滴も落ちて溜まった所だけが血だまり。4 滴では、動いている体から噴いた血が床一面に小さな丸を 62 個残した: 種 701100）。</summary>
    public const int MinPoolDrops = 20;

    /// <summary>落ちた滴をその血だまりに集める距離 [m]（血だまりの縁からの余り。床の血は流れて寄り合う: 0.1 m では噴いた血が別々の丸として散った）。</summary>
    public const float PoolGather = 0.5f;

    /// <summary>刃から飛ぶ血の量 [m³/セル]（断った 1 セルあたり 0.5 mL）。</summary>
    public const float CastOffPerCell = 5e-7f;

    /// <summary>刃から 1 回に飛ぶ血の量の上下 [m³]（3〜30 mL）。</summary>
    public const float CastOffMin = 3e-6f, CastOffMax = 3e-5f;

    /// <summary>刃から 1 回に飛ぶ滴の数の上下（ダメージの点で増える。細かく多くすると 1 滴が小さすぎて床の細かい点に紛れた）。</summary>
    public const int CastOffDropsMin = 3, CastOffDropsMax = 9;

    /// <summary>破片が床に「落ちた」と見る、床に着く前の下向きの速さ [m/s]。</summary>
    public const float TissueImpactSpeed = 0.8f;

    /// <summary>同時に飛んでいる滴の上限（超えたら古いものから床に描かずに消す）。</summary>
    public const int Capacity = 1500;

    /// <summary>1 か所から 1 秒に出す滴の上限（大動脈が開いた体でも描画が重くならないように。超えた分は滴を大きくして量を保つ）。</summary>
    public const float MaxDropsPerSecond = 90f;

    /// <summary>心拍 [Hz]（噴き出しの脈）。</summary>
    public const float HeartRate = 2.2f;

    /// <summary>臓器・静脈からにじみ出る速さ [m/s]。</summary>
    public const float OozeSpeed = 0.25f;

    /// <summary>噴き出す血の流れの広がり（向きの揺らぎ。動脈の噴流はまとまった 1 本の流れ）。</summary>
    public const float JetSpread = 0.08f;

    /// <summary>にじみ出る血の広がり。</summary>
    public const float OozeSpread = 0.5f;

    /// <summary>床の布の解像度 [px]（一辺）。</summary>
    public const int SheetPixels = 1024;

    /// <summary>床の布の広さ（リングの一辺の何倍か。エプロンに落ちた血も残す）。</summary>
    public const float SheetSpan = 1.35f;

    /// <summary>染みの布を床から浮かせる高さ [m]（物理の空間。表示で 1 cm ほど: 床の面と深度で負けない）。</summary>
    private const float StainLift = 0.03f;

    private static readonly Vector3 Gravity = new(0f, -9.81f, 0f);
    private static readonly Vector4 DropColor = new(0.5f, 0.015f, 0.02f, 0.95f);
    private static readonly Vector3 StainColor = new(0.33f, 0.01f, 0.015f);
    private static readonly Vector3 PoolColor = new(0.24f, 0.005f, 0.01f); // 溜まって暗い
    private static readonly Vector3 CastColor = new(0.45f, 0.02f, 0.025f); // 薄く伸びて明るい

    private readonly List<Drop> _drops = [];
    private readonly List<BleedOutlet> _outlets = [];
    private readonly Dictionary<(Fighter, int), float> _owed = [];
    private readonly List<Pool> _pools = [];
    private readonly List<Voxels.VoxelPart> _falling = [];
    private readonly Dictionary<Voxels.VoxelPart, FragmentTrack> _fragments = [];
    private DynamicTexture? _sheet;
    private Vector3 _sheetCenter;
    private float _sheetSize;
    private float _floor;
    private float _time;
    private uint _noise = 0x9E3779B9u; // 描画だけの揺らぎ（試合の乱数とは別）

    /// <summary>刃から血を飛ばした回数（調べもの・テスト用）。</summary>
    public int CastOffs { get; private set; }

    /// <summary>破片の落ちた跡を付けた回数（調べもの・テスト用）。</summary>
    public int TissueMarks { get; private set; }

    /// <summary>描いた血だまりの数（調べもの・テスト用）。</summary>
    public int Pools => _pools.Count(p => p.Drawn > 0f);

    /// <summary>今飛んでいる滴の数。</summary>
    public int Count => _drops.Count;

    /// <summary>床に描いた染みの量（テスト・調べもの用: 布の覆いの和）。</summary>
    public long StainCoverage => _sheet?.CoverageSum ?? 0;

    /// <summary>床の布をリングに合わせて作る（試合ごとに 1 度。染みはラウンドをまたいで残す）。</summary>
    public void Place(Vector3 ringCenter, float ringSize, float floorHeight)
    {
        _sheetCenter = new Vector3(ringCenter.X, floorHeight, ringCenter.Z);
        _sheetSize = ringSize * SheetSpan;
        _floor = floorHeight;
        _sheet ??= new DynamicTexture(SheetPixels, SheetPixels);
    }

    /// <summary>出血を滴にし、滴を飛ばし、床に着いた滴を染みにする（武器の打撃は無し）。</summary>
    public void Step(IEnumerable<Fighter> fighters, float dt) => Step(fighters, [], dt);

    /// <summary>出血を滴にし、この歩の刃の当たり（<paramref name="hits"/>）から血を飛ばし、落ちた破片の跡を付け、滴を飛ばし、床に着いた滴を染みにする。</summary>
    public void Step(IEnumerable<Fighter> fighters, IReadOnlyList<WeaponHitEvent> hits, float dt)
    {
        ArgumentNullException.ThrowIfNull(fighters);
        ArgumentNullException.ThrowIfNull(hits);
        _time += dt;
        foreach (var fighter in fighters)
        {
            _outlets.Clear();
            fighter.WriteBleedOutlets(_outlets);
            for (var i = 0; i < _outlets.Count; i++)
            {
                Emit(fighter, i, _outlets[i], dt);
            }

            if (fighter.Voxels is { } body)
            {
                // 落ちる物: つながりで分かれた破片と、関節から外れた部位（切り落とされた腕・脚・頭）
                _falling.Clear();
                _falling.AddRange(body.Fragments);
                foreach (var layer in body.Layers)
                {
                    if (!fighter.Owns(layer.Body.BodyId))
                    {
                        _falling.Add(layer);
                    }
                }

                TrackFragments(_falling, dt);
            }
        }

        foreach (var hit in hits)
        {
            CastOff(hit);
        }

        for (var i = _drops.Count - 1; i >= 0; i--)
        {
            var d = _drops[i];
            var velocity = d.Velocity + (Gravity * dt);
            var position = d.Position + (velocity * dt);
            if (position.Y <= _floor)
            {
                Stain(position, velocity, d.Volume, d.Kind);
                _drops.RemoveAt(i);
                continue;
            }

            _drops[i] = d with { Position = position, Velocity = velocity };
        }

        if (_drops.Count > Capacity)
        {
            _drops.RemoveRange(0, _drops.Count - Capacity);
        }
    }

    private void Emit(Fighter fighter, int index, BleedOutlet outlet, float dt)
    {
        var key = (fighter, index);
        var owed = _owed.GetValueOrDefault(key) + (outlet.Rate * dt);
        var size = MathF.Max(DropVolume, outlet.Rate / MaxDropsPerSecond);
        while (owed >= size)
        {
            owed -= size;
            var speed = outlet.Artery
                ? MathF.Sqrt(2f * FighterTuning.Default.MeanArterialPressure * MathF.Max(0f, outlet.Pressure) / FighterTuning.Default.BloodDensity) * Pulse()
                : OozeSpeed;
            var direction = Vector3.Normalize(outlet.Outward + (Jitter() * (outlet.Artery ? JetSpread : OozeSpread)));
            var volume = size * (0.5f + (1.5f * Unit() * Unit())); // 大きさにむら（平均はほぼ size: 量は保つ）
            _drops.Add(new Drop(outlet.Point, outlet.PartVelocity + (direction * speed * (0.85f + (0.3f * Unit()))), volume, BloodKind.Body));
        }

        _owed[key] = owed;
    }

    /// <summary>心拍の脈（0.35〜1）: 収縮期に強く噴き、拡張期に弱まる。</summary>
    private float Pulse()
    {
        var phase = (_time * HeartRate) - MathF.Floor(_time * HeartRate);
        return 0.35f + (0.65f * MathF.Exp(-phase * 6f));
    }

    /// <summary>刃が肉を断った 1 回: 当たった点から、武器の速度（振りの向き）で血を飛ばす。量はセルの数、本数はダメージの点で決まる。</summary>
    private void CastOff(WeaponHitEvent hit)
    {
        if (hit.Cells <= 0 || hit.Swing.LengthSquared() < 1f)
        {
            return; // 肉を断っていない（受け・かすり）、または振りの向きが分からない
        }

        CastOffs++;
        var total = Math.Clamp(hit.Cells * CastOffPerCell, CastOffMin, CastOffMax);
        var count = Math.Clamp(CastOffDropsMin + (int)(hit.Damage * 0.2f), CastOffDropsMin, CastOffDropsMax);
        var along = Vector3.Normalize(hit.Swing);
        var side = Vector3.Cross(along, Vector3.UnitY);
        side = side.LengthSquared() > 1e-6f ? Vector3.Normalize(side) : Vector3.UnitX;
        var speed = hit.Swing.Length();
        for (var i = 0; i < count; i++)
        {
            // 刃に乗った血は振りの面の中で、刃の速さの 0.25〜0.8 倍で離れる（刃の根元ほど遅く先ほど速い）。刃の速さのままだと 5 m 飛んでリングの外に落ち、
            // 0.5 倍以下では高さ 1.2 m から真上近くに落ちて丸い点になり、振りの向きが床から読めなかった。
            var v = (along * speed * (0.25f + (0.55f * Unit()))) + (side * speed * 0.06f * ((Unit() * 2f) - 1f)) + new Vector3(0f, 0.6f * Unit(), 0f);
            var volume = total / count * (0.4f + (1.2f * Unit() * Unit() * 2f));
            _drops.Add(new Drop(hit.Point, v, volume, BloodKind.CastOff));
        }
    }

    /// <summary>
    /// 切り落とされた破片を追い、床に落ちた（下向きの速さが <see cref="TissueImpactSpeed"/> を超えていたのが止まった）ときに、
    /// 血と断面の組織の色のまだらを焼き付ける。速さは描画の中で位置の差から見積もる（試合の物理を読むだけ）。
    /// </summary>
    private void TrackFragments(IReadOnlyList<Voxels.VoxelPart> fragments, float dt)
    {
        foreach (var part in fragments)
        {
            var grid = part.Body.Grid;
            if (grid.OccupiedBounds() is not { } bounds)
            {
                continue;
            }

            var toWorld = part.Body.GridToWorld();
            var center = Vector3.Transform(bounds.Center, toWorld);
            if (!_fragments.TryGetValue(part, out var track))
            {
                _fragments[part] = new FragmentTrack(center, 0f, false);
                continue;
            }

            var fall = (track.Position.Y - center.Y) / MathF.Max(dt, 1e-4f); // 下向きの速さ
            var near = center.Y - _floor < 0.35f;
            if (near && track.Falling > TissueImpactSpeed && fall < 0.3f * track.Falling)
            {
                var extent = Vector3.TransformNormal(bounds.HalfExtents, toWorld);
                TissueMark(new Vector3(center.X, _floor, center.Z), MathF.Max(MathF.Abs(extent.X), MathF.Abs(extent.Z)), track.Falling, ExposedColors(grid));
            }

            _fragments[part] = new FragmentTrack(center, fall, track.Landed || near);
        }
    }

    /// <summary>破片の断面（元の表面でないセル）の材質の色を最大 3 つ（多い順）。肉・脂・骨の混ざり。</summary>
    private static Vector3[] ExposedColors(Aigis.Foundation.Voxels.VoxelGrid grid)
    {
        var counts = new Dictionary<byte, int>();
        var (w, h, d) = grid.Dimensions;
        for (var z = 0; z < d; z += 2)
        {
            for (var y = 0; y < h; y += 2)
            {
                for (var x = 0; x < w; x += 2)
                {
                    var m = grid.At(x, y, z);
                    if (m != 0 && !grid.IsOriginalSurface(x, y, z))
                    {
                        counts[m] = counts.GetValueOrDefault(m) + 1;
                    }
                }
            }
        }

        return [.. counts.OrderByDescending(c => c.Value).Take(3).Select(c => { var k = grid.Palette[c.Key].Color; return new Vector3(k.X, k.Y, k.Z); })];
    }

    /// <summary>破片の落ちた跡: 破片の広さの血の丸に、組織の色の小さなかけらを散らす（血と組織が混ざった跡）。落ちる速さが大きいほど広く跳ねる。</summary>
    private void TissueMark(Vector3 at, float size, float speed, Vector3[] tissue)
    {
        if (!ToPixels(at, out var center))
        {
            return;
        }

        TissueMarks++;
        var px = MathF.Max(3f, size / _sheetSize * SheetPixels);
        var splash = 1f + MathF.Min(1.5f, speed / 4f);
        _sheet!.StampOver(center, px * 1.1f * splash, PoolColor, 0.9f);
        for (var i = 0; i < 7; i++)
        {
            var off = new Vector2((Unit() * 2f) - 1f, (Unit() * 2f) - 1f) * px * splash;
            _sheet.StampOver(center + off, px * (0.3f + (0.4f * Unit())), StainColor, 0.85f);
        }

        if (tissue.Length == 0)
        {
            return;
        }

        for (var i = 0; i < 12; i++)
        {
            var off = new Vector2((Unit() * 2f) - 1f, (Unit() * 2f) - 1f) * px * 0.9f;
            var color = Vector3.Lerp(tissue[i % tissue.Length], StainColor, 0.15f + (0.35f * Unit())); // 組織に血がにじむ
            _sheet.StampOver(center + off, px * (0.12f + (0.22f * Unit())), color, 0.95f);
        }
    }

    private bool ToPixels(Vector3 at, out Vector2 pixels)
    {
        pixels = default;
        if (_sheet is null || _sheetSize <= 0f)
        {
            return false;
        }

        var u = ((at.X - _sheetCenter.X) / _sheetSize) + 0.5f;
        var v = ((at.Z - _sheetCenter.Z) / _sheetSize) + 0.5f;
        if (u is < 0f or > 1f || v is < 0f or > 1f)
        {
            return false;
        }

        pixels = new Vector2(u * SheetPixels, v * SheetPixels);
        return true;
    }

    private void Stain(Vector3 at, Vector3 velocity, float volume, BloodKind kind)
    {
        if (!ToPixels(at, out var center))
        {
            return;
        }

        if (kind == BloodKind.CastOff)
        {
            CastMark(center, velocity, volume);
            return;
        }

        Pour(at, volume);
    }

    /// <summary>
    /// 刃から飛んだ滴の跡: 床に寝て当たるほど（横の速さ / 落ちる速さ）細長い。頭の丸（当たった所）から、進む向きへ細る尾を伸ばし、
    /// 尾の先に小さな飛沫を落とす（飛んだ血の跡の尾は進む向きを指す）。面積は滴の体積の膜の広さに保つ。
    /// </summary>
    private void CastMark(Vector2 center, Vector3 velocity, float volume)
    {
        var radius = MathF.Sqrt(volume / (MathF.PI * CastFilm));
        var pixels = MathF.Max(1.5f, radius / _sheetSize * SheetPixels);
        var slide = new Vector2(velocity.X, velocity.Z);
        var fall = MathF.Max(0.5f, -velocity.Y);
        var stretch = MathF.Min(9f, slide.Length() / fall);
        if (stretch < 0.4f || slide.LengthSquared() < 1e-6f)
        {
            _sheet!.StampOver(center, pixels, CastColor, 0.9f);
            return;
        }

        var dir = slide / slide.Length();
        var head = pixels / MathF.Sqrt(1f + (0.5f * stretch));
        var tail = center + (dir * pixels * stretch * 1.6f);
        _sheet!.StampOver(center, head, CastColor, 0.9f);
        _sheet.StampStrokeMax(center, center + (dir * pixels * stretch * 0.8f), head * 0.6f, CastColor, 0.85f);
        _sheet.StampStrokeMax(center + (dir * pixels * stretch * 0.8f), tail, head * 0.3f, CastColor, 0.75f);
        if (stretch > 2f)
        {
            _sheet.StampOver(tail + (dir * head * 2.5f), head * 0.45f, CastColor, 0.8f); // 先へ跳ねた小さな飛沫
        }
    }

    /// <summary>体から落ちた滴を近くの血だまりに足す（無ければ作る）。<see cref="MinPoolVolume"/> を超えた血だまりだけ、量の広さで描く。</summary>
    private void Pour(Vector3 at, float volume)
    {
        var point = new Vector2(at.X, at.Z);
        var index = -1;
        var best = float.MaxValue;
        for (var i = 0; i < _pools.Count; i++)
        {
            var gap = Vector2.Distance(_pools[i].Center, point) - PoolRadius(_pools[i].Volume);
            if (gap < PoolGather && gap < best)
            {
                (best, index) = (gap, i);
            }
        }

        if (index < 0)
        {
            _pools.Add(new Pool(point, volume, 0f, 1));
            index = _pools.Count - 1;
        }
        else
        {
            var p = _pools[index];
            _pools[index] = p with { Volume = p.Volume + volume, Drops = p.Drops + 1 };
        }

        index = MergeInto(index);
        var pool = _pools[index];
        var r = PoolRadius(pool.Volume);
        if (pool.Volume < MinPoolVolume || pool.Drops < MinPoolDrops || r < pool.Drawn * 1.04f)
        {
            return; // まだ小さい、または描いた広さから増えていない（描き直さない）
        }

        _pools[index] = pool with { Drawn = r };
        if (!ToPixels(new Vector3(pool.Center.X, _floor, pool.Center.Y), out var c))
        {
            return;
        }

        var px = r / _sheetSize * SheetPixels;
        _sheet!.StampOver(c, px, PoolColor, 0.95f);
        for (var i = 0; i < 4; i++)
        {
            // 縁の揺れ: 少しずらした丸を重ねて、真円でない血だまりに
            var angle = Unit() * MathF.Tau;
            _sheet.StampOver(c + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * px * 0.35f), px * (0.55f + (0.25f * Unit())), PoolColor, 0.95f);
        }
    }

    /// <summary>広がって重なった血だまりを 1 つにする（量を足し、中心は量の重み）。残った血だまりの添字を返す。</summary>
    private int MergeInto(int index)
    {
        for (var i = _pools.Count - 1; i >= 0; i--)
        {
            if (i == index)
            {
                continue;
            }

            var a = _pools[index];
            var b = _pools[i];
            if (Vector2.Distance(a.Center, b.Center) < PoolRadius(a.Volume) + PoolRadius(b.Volume))
            {
                var volume = a.Volume + b.Volume;
                _pools[index] = new Pool(((a.Center * a.Volume) + (b.Center * b.Volume)) / volume, volume, MathF.Max(a.Drawn, b.Drawn), a.Drops + b.Drops);
                _pools.RemoveAt(i);
                if (i < index)
                {
                    index--;
                }
            }
        }

        return index;
    }

    private static float PoolRadius(float volume) => MathF.Sqrt(volume / (MathF.PI * PoolFilm));

    /// <summary>飛んでいる滴を描く。</summary>
    public void WriteParticles(ICollection<ParticleInstance> into)
    {
        ArgumentNullException.ThrowIfNull(into);
        foreach (var d in _drops)
        {
            var diameter = 2f * MathF.Cbrt(3f * d.Volume / (4f * MathF.PI));
            into.Add(new ParticleInstance(d.Position, MathF.Max(0.006f, diameter * 1.6f), DropColor, Blend: ParticleBlend.Alpha));
        }
    }

    /// <summary>床の染みの布（物理の空間。表示の空間へは呼ぶ側が直す）。まだ何も落ちていなければ空。</summary>
    public void WriteDecals(ICollection<DecalQuadDraw> into, DisplaySpace display)
    {
        ArgumentNullException.ThrowIfNull(into);
        if (_sheet is null || _sheet.CoverageSum == 0)
        {
            return;
        }

        var center = display.Point(_sheetCenter + new Vector3(0f, StainLift, 0f)); // 床の面とちらつかないよう、わずかに上
        var half = display.Length(_sheetSize * 0.5f);
        into.Add(new DecalQuadDraw(_sheet, center, new Vector2(half, half)));
    }

    /// <summary>飛んでいる滴を消す（ラウンドの作り直し）。床の染みは残す。</summary>
    public void ClearDrops()
    {
        _drops.Clear();
        _owed.Clear();
        _fragments.Clear();
    }

    private float Unit()
    {
        _noise ^= _noise << 13;
        _noise ^= _noise >> 17;
        _noise ^= _noise << 5;
        return (_noise & 0xFFFFFF) / 16777216f;
    }

    private Vector3 Jitter() => new((Unit() * 2f) - 1f, (Unit() * 2f) - 1f, (Unit() * 2f) - 1f);

    private readonly record struct Drop(Vector3 Position, Vector3 Velocity, float Volume, BloodKind Kind);

    private readonly record struct Pool(Vector2 Center, float Volume, float Drawn, int Drops);

    private readonly record struct FragmentTrack(Vector3 Position, float Falling, bool Landed);
}

/// <summary>床の血の跡の種類（<see cref="BloodSpill"/>）。</summary>
public enum BloodKind
{
    /// <summary>体（傷口）から滴った血: 血だまり。</summary>
    Body,

    /// <summary>刃から振り飛ばされた血: 振りの向きの細長い筋。</summary>
    CastOff,

    /// <summary>落ちた破片の血と組織。</summary>
    Tissue,
}
