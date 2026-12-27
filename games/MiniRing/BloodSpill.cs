using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Render;

namespace MiniRing;

/// <summary>
/// 傷口から出る血を見せ、床に落ちた血を床の染みとして残す（描画だけ。試合に効かない: 試合の乱数・物理を読まず、書かない）。
/// <para>
/// 血の出どころと量は体のモデルの値（<see cref="Fighter.WriteBleedOutlets"/>: 傷の場所・外向き・出る速さ [m³/s]・動脈の圧）をそのまま使い、
/// 見た目のための倍率を掛けない（見やすさの倍率だけ <see cref="BloodLook.RadiusGain"/>）。出た量は <see cref="BloodStreams"/> が液体の糸と滴にして重力・空気抵抗で飛ばし
/// （糸はレイリー・プラトーの時間で切れる）、床に着いたら、その体積が
/// 薄い膜（<see cref="FilmThickness"/>）に広がった丸として床の布（<see cref="DynamicTexture"/>）に描く。
/// 動脈から出る滴は √(2P/ρ) の速さ（今の圧で）を心拍で脈打たせて噴き出し、臓器からの血は傷からにじみ出る。
/// </para>
/// <para>
/// 床の血は 1 つの液膜（<see cref="BloodFilm"/>: 床を切った格子のセルごとの膜の厚さ）に溜まる（2026-12-18）: 体から滴った血（<see cref="BloodKind.Body"/>）も、
/// 武器から飛んだ血（<see cref="BloodKind.CastOff"/>: 断った瞬間に刃の速度で振りの向きへ飛ぶ。量は壊したセルの数）も、床に着けば同じ格子へ足される。
/// 独立した円の跡は貼らない。近い滴は混ざり、粘い液体として縁が不規則に広がって 1 つの血だまりになり、足し続ければ面積も厚みも増す。厚さから色・不透明度・光沢が出る。
/// 破片の血（<see cref="BloodKind.Tissue"/>）だけは、切り落とされた破片の断面の組織（肉・脂・骨）の色を混ぜたまだらの跡を布に直接焼き付ける。
/// </para>
/// </summary>
public sealed class BloodSpill
{
    /// <summary>滴 1 つの体積 [m³]（0.4 mL）。細かくすると数が増えるだけで、床の染みの量は同じ。</summary>
    public const float DropVolume = 4e-7f;

    /// <summary>床に広がった血の膜の厚さ [m]（キャンバスの布に染みた薄い膜）。染みの丸の大きさ = 体積 / 厚さ。</summary>
    public const float FilmThickness = 6e-4f;

    /// <summary>刃から飛ぶ血の量 [m³/セル]（断った 1 セルあたり 0.5 mL）。</summary>
    public const float CastOffPerCell = 5e-7f;

    /// <summary>刃から 1 回に飛ぶ血の量の上下 [m³]（3〜30 mL）。</summary>
    public const float CastOffMin = 3e-6f, CastOffMax = 3e-5f;

    /// <summary>刃から 1 回に飛ぶ滴の数の上下（ダメージの点で増える。細かく多くすると 1 滴が小さすぎて床の細かい点に紛れた）。</summary>
    public const int CastOffDropsMin = 3, CastOffDropsMax = 9;

    /// <summary>破片が床に「落ちた」と見る、床に着く前の下向きの速さ [m/s]。</summary>
    public const float TissueImpactSpeed = 0.8f;

    /// <summary>1 回の打撃の飛沫とみなす距離 [m] と時間 [s]（刃が肉を通り抜ける間）。</summary>
    public const float BurstReach = 0.12f, BurstSeconds = 0.01f;

    /// <summary>飛沫の舌 1 本の体積の下限 [m³]（1.5 mL）と、1 回に出る舌の最大数。</summary>
    public const float TongueVolume = 1.5e-6f;

    /// <inheritdoc cref="TongueVolume"/>
    public const int MaxTongues = 6;

    /// <summary>床に着いて跳ねる小さな滴の最大数（1 つの塊から）。</summary>
    public const int MaxSplashPieces = 2;

    /// <summary>跳ねるとき、塊の体積のうち小さな滴になる割合の最大。</summary>
    public const float SplashShare = 0.3f;

    /// <summary>足が床に着いていると見る、かかとの床からの高さ [m]。</summary>
    public const float FootContactHeight = 0.05f;

    /// <summary>足が血を拾う円の半径 [m]。</summary>
    public const float FootRadius = 0.07f;

    /// <summary>足が踏んだ血を拾う割合 [1/s]（足の下の膜のうち、1 秒あたりに足へ移る割合）。</summary>
    public const float FootPickUp = 4f;

    /// <summary>足に付いて運べる血の量の上限 [m³]（3 mL）。</summary>
    public const float FootCarryMax = 3e-6f;

    /// <summary>足の血が床へ塗られて 1/e になるまでに動く距離 [m]。</summary>
    public const float FootSmearLength = 0.45f;

    /// <summary>床の布の解像度 [px]（一辺）。</summary>
    public const int SheetPixels = 1024;

    /// <summary>床の布の広さ（リングの一辺の何倍か。エプロンに落ちた血も残す）。</summary>
    public const float SheetSpan = 1.35f;

    /// <summary>染みの布を床から浮かせる高さ [m]（物理の空間。表示で 1 cm ほど: 床の面と深度で負けない）。</summary>
    private const float StainLift = 0.03f;

    private static readonly Vector3 StainColor = new(0.24f, 0.008f, 0.012f);
    private static readonly Vector3 PoolColor = new(0.24f, 0.005f, 0.01f); // 溜まって暗い

    /// <summary>血を出して飛ばす歩の大きさ [s]（240 Hz。糸の間隔が 1 つの歩で進む長さになる）。</summary>
    public const float SubStep = 1f / 240f;

    private readonly BloodNoise _rng = new(); // 描画だけの揺らぎ（試合の乱数とは別）
    private readonly BloodStreams _streams;
    private readonly List<BloodStreams.Parcel> _landed = [];
    private readonly List<BleedOutlet> _outlets = [];
    private readonly List<(object Key, BleedOutlet Outlet)> _emitters = [];
    private readonly BloodFilm _film = new(SheetPixels);
    private readonly Dictionary<(Fighter, int), FootBlood> _feet = [];
    private readonly BodyBlood _body = new();
    private readonly List<Burst> _bursts = [];
    private readonly List<Voxels.VoxelPart> _falling = [];
    private readonly Dictionary<Voxels.VoxelPart, FragmentTrack> _fragments = [];
    private DynamicTexture? _sheet;
    private DynamicTexture? _filmSheet;
    private Vector3 _sheetCenter;
    private float _sheetSize;
    private float _floor;
    private float _time;

    public BloodSpill() => _streams = new BloodStreams(_rng);

    /// <summary>体の表面で濡れているセルの数（調べもの・テスト用）。</summary>
    public int WetCells => _body.WetCells;

    /// <summary>血の色・光沢・乾く速さ・見やすさの倍率（外から差し替えられる）。</summary>
    public BloodLook Look { get; set; } = BloodLook.Default;

    /// <summary>刃から血を飛ばした回数（調べもの・テスト用）。</summary>
    public int CastOffs { get; private set; }

    /// <summary>破片の落ちた跡を付けた回数（調べもの・テスト用）。</summary>
    public int TissueMarks { get; private set; }

    /// <summary>床の血の液膜の濡れている面積 [m²]（調べもの・テスト用）。</summary>
    public float WetArea => _film.WetArea();

    /// <summary>床の血の液膜の体積 [m³]（調べもの・テスト用）。</summary>
    public float FilmVolume => _film.Volume();

    /// <summary>床の血の液膜の最も厚い所 [m]（調べもの・テスト用）。</summary>
    public float FilmMaxThickness => _film.MaxThickness();

    /// <summary>床の液膜の位置 <paramref name="at"/>（XZ）の厚さ [m]（調べもの・テスト用）。</summary>
    public float FilmThicknessAt(Vector2 at) => _film.ThicknessAt(at);

    /// <summary>今飛んでいる滴の数。</summary>
    public int Count => _streams.Count;

    /// <summary>空中で離れて見える血の塊の数（つながった筋は 1 つ。調べもの・テスト用）。</summary>
    public int AirbornePieces => _streams.Pieces();

    /// <summary>空中の血の体積 [m³]（調べもの・テスト用）。</summary>
    public float AirborneVolume => _streams.AirborneVolume();

    /// <summary>床に描いた染みの量（テスト・調べもの用: 布の覆いの和。まだ描いていない液膜を全部描いてから数える）。</summary>
    public long StainCoverage
    {
        get
        {
            PaintFilm(int.MaxValue);
            return (_sheet?.CoverageSum ?? 0) + (_filmSheet?.CoverageSum ?? 0);
        }
    }

    /// <summary>1 つの部位の、血で濡れたセルの数（調べもの・テスト用）。</summary>
    internal int WetCellsOn(Voxels.VoxelPart part) => _body.WetCellsOn(part);

    /// <summary>1 つの部位の表面にある血の体積 [m³]（調べもの・テスト用）。</summary>
    internal float BloodOn(Voxels.VoxelPart part) => _body.VolumeOn(part);

    /// <summary>床の布をリングに合わせて作る（試合ごとに 1 度。染みはラウンドをまたいで残す）。</summary>
    public void Place(Vector3 ringCenter, float ringSize, float floorHeight)
    {
        _sheetCenter = new Vector3(ringCenter.X, floorHeight, ringCenter.Z);
        _sheetSize = ringSize * SheetSpan;
        _floor = floorHeight;
        _sheet ??= new DynamicTexture(SheetPixels, SheetPixels);
        _filmSheet ??= new DynamicTexture(SheetPixels, SheetPixels);
        _film.Place(new Vector2(ringCenter.X, ringCenter.Z), _sheetSize);
    }

    /// <summary>出血を滴にし、滴を飛ばし、床に着いた滴を染みにする（武器の打撃は無し）。</summary>
    public void Step(IEnumerable<Fighter> fighters, float dt) => Step(fighters, [], dt);

    /// <summary>出血を滴にし、この歩の刃の当たり（<paramref name="hits"/>）から血を飛ばし、落ちた破片の跡を付け、滴を飛ばし、床に着いた滴を染みにする。</summary>
    public void Step(IEnumerable<Fighter> fighters, IReadOnlyList<WeaponHitEvent> hits, float dt)
    {
        ArgumentNullException.ThrowIfNull(fighters);
        ArgumentNullException.ThrowIfNull(hits);
        var sub = Math.Max(1, (int)MathF.Ceiling(dt / SubStep - 1e-3f));
        var h = dt / sub;
        var readStart = StepProfile.Begin();
        _emitters.Clear();
        _body.Prepare(fighters);
        _body.VolumeScale = Look.VisualBloodVolumeMultiplier; // 体に溜まる量の見た目の倍率（描画だけ）
        foreach (var fighter in fighters)
        {
            _outlets.Clear();
            fighter.WriteBleedOutlets(_outlets);
            for (var i = 0; i < _outlets.Count; i++)
            {
                _emitters.Add((_outlets[i].Key ?? (fighter, i), _outlets[i]));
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
                _body.TrackDetached(_falling, Look);
            }
        }

        foreach (var hit in hits)
        {
            CastOff(hit, hit.Victim?.Build.Shape.CopperBlood ?? 0f);
        }

        ReleaseBursts(dt);
        _body.MoveTips(dt);
        StepFootTrails(fighters, dt);
        StepProfile.End(StepProfile.Slot.BloodRead, readStart);

        var airStart = StepProfile.Begin();
        for (var k = 1; k <= sub; k++)
        {
            _time += h;
            foreach (var (key, outlet) in _emitters)
            {
                // 小さな歩ごとに「出す → 進める」を交互に行う（まとめて出すと塊が同じ場所に重なって数珠になる）。
                // 傷の場所は歩の終わりの値なので、部位の速さで小さな歩の分だけ戻す。心拍の位相も小さな歩ごとに進める。
                var here = outlet with { Point = outlet.Point - (outlet.PartVelocity * ((sub - k) * h)) };
                var surface = _streams.Emit(key, here, outlet.HeartPhase + (k * h * outlet.BeatsPerSecond), h, Look);
                if (surface > 0f)
                {
                    _body.DepositAtWound(outlet.Part, outlet.LocalWound, surface);
                }
            }

            _body.Pour(h, (sub - k) * h, _streams, _rng, Look);
            _landed.Clear();
            _streams.Step(h, _floor, _landed, _body, Look);
            foreach (var parcel in _landed)
            {
                Land(parcel);
            }
        }

        StepProfile.End(StepProfile.Slot.BloodAir, airStart);
        var bodyStart = StepProfile.Begin();
        _body.Step(dt, _time, Look);
        StepProfile.End(StepProfile.Slot.BloodBody, bodyStart);
        var flowStart = StepProfile.Begin();
        _film.Step(_time, dt, Look);
        StepProfile.End(StepProfile.Slot.BloodFlow, flowStart);
    }

    /// <summary>
    /// 床に着いた塊: ウェーバー数（ρ v² d / σ）が境を超えていれば、体積の一部が小さな滴に砕けて跳ね、残りが床の染みになる。
    /// 速い滴ほど砕ける量が多い（遅い滴は跳ねない）。
    /// </summary>
    private void Land(BloodStreams.Parcel parcel)
    {
        var volume = parcel.Volume;
        var speed = parcel.Velocity.Length();
        var weber = BloodFluid.Density * speed * speed * 2f * BloodFluid.SphereRadius(volume) / BloodFluid.SurfaceTension;
        var share = SplashShare * Math.Min(1f, weber / (4f * BloodFluid.SplashWeber));
        // 跳ねる滴は、描く下限（BloodLook.MinDropVolume）より小さくなるほどには砕けない（細かい飛沫の点描にしない）。
        var pieces = Math.Min(Math.Min(MaxSplashPieces, (int)(weber / BloodFluid.SplashWeber)), (int)(volume * share / Look.MinDropVolume));
        if (pieces > 0)
        {
            var side = new Vector3(parcel.Velocity.X, 0f, parcel.Velocity.Z);
            for (var i = 0; i < pieces; i++)
            {
                var around = new Vector3(_rng.Signed(), 0f, _rng.Signed());
                var v = (side * 0.3f) + (around * speed * 0.18f) + new Vector3(0f, speed * (0.12f + (0.2f * _rng.Unit())), 0f);
                _streams.AddLoose(parcel.Position + new Vector3(0f, 0.004f, 0f), v, volume * share / pieces, BloodKind.Body, parcel.Copper);
            }

            volume *= 1f - share;
        }

        // 床に溜まる量は見た目の倍率（描画だけ）。体の表面で倍率を掛け済みの血（体から滴った分）は掛け直さない。
        var visual = parcel.Kind == BloodKind.BodyDrip ? 1f : Look.VisualBloodVolumeMultiplier;
        Stain(parcel.Position, parcel.Velocity, volume * visual, parcel.Copper);
    }

    /// <summary>
    /// 命中した瞬間の飛沫（持続する出血とは別の系）: 肉の削れた所から、体積 <paramref name="volume"/> の血が速度 <paramref name="velocity"/>
    /// （当たった向きと体の動きを含む）で出る。同じ打撃で削れたセルの血は 1 つの液体なので、近い所（<see cref="BurstReach"/>）・短い間
    /// （<see cref="BurstSeconds"/>）の分をまとめてから、つながった舌にして飛ばす（<see cref="ReleaseBursts"/>）。セルごとに滴にすると、削れたセルの数だけ粒が散る。
    /// </summary>
    public void Splash(Vector3 position, Vector3 velocity, float volume, float copper = 0f)
    {
        volume *= Look.SplashScale;
        if (volume <= 0f)
        {
            return;
        }

        var burst = _bursts.Find(b => Vector3.DistanceSquared(b.Position, position) < BurstReach * BurstReach);
        if (burst is null)
        {
            _bursts.Add(burst = new Burst { Position = position });
        }

        var share = volume / (burst.Volume + volume);
        burst.Position = Vector3.Lerp(burst.Position, position, share);
        burst.Velocity = Vector3.Lerp(burst.Velocity, velocity, share);
        burst.Speed = float.Lerp(burst.Speed, velocity.Length(), share);
        burst.Copper = float.Lerp(burst.Copper, copper, share);
        burst.Volume += volume;
    }

    /// <summary>
    /// まとまった飛沫を、根もとの近い数本の舌にして飛ばす。先ほど速く、根ほど遅いので、舌は飛びながら伸びて薄くなり、切れて少数の塊になる。
    /// 舌の数は量から（1 本が <see cref="TongueVolume"/> を下回らない）、広がりは、削れたセルの速さの向きのばらつき（平均の速さに対する合成の速さ）から出る。
    /// </summary>
    private void ReleaseBursts(float dt)
    {
        for (var i = _bursts.Count - 1; i >= 0; i--)
        {
            var burst = _bursts[i];
            burst.Age += dt;
            if (burst.Age < BurstSeconds)
            {
                continue;
            }

            _bursts.RemoveAt(i);
            var mean = burst.Velocity.Length();
            var toward = mean > 1e-3f ? burst.Velocity / mean : Vector3.UnitY;
            var spread = 0.25f + (0.6f * (1f - Math.Clamp(mean / MathF.Max(1e-3f, burst.Speed), 0f, 1f)));
            var count = Math.Clamp((int)(burst.Volume / TongueVolume), 1, MaxTongues);
            var weights = new float[count];
            var total = 0f;
            for (var k = 0; k < count; k++)
            {
                total += weights[k] = MathF.Exp(0.9f * _rng.Signed()); // 太さはまちまち
            }

            for (var k = 0; k < count; k++)
            {
                var direction = Vector3.Normalize(toward + (_rng.Jitter() * spread) + (Vector3.UnitY * 0.001f));
                var tip = direction * (burst.Speed * Look.SplashSpeedScale * (0.6f + (0.8f * _rng.Unit())));
                _streams.AddRibbon(burst.Position, tip, Vector3.Lerp(burst.Velocity, tip, 0.5f) * 0.3f, burst.Volume * weights[k] / total, BloodKind.Body, burst.Copper, Look);
            }
        }
    }

    /// <summary>刃が肉を断った 1 回: 当たった点から、武器の速度（振りの向き）で血を飛ばす。量はセルの数、本数はダメージの点で決まる。</summary>
    private void CastOff(WeaponHitEvent hit, float copper)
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
        // 刃に乗った血は振りの面の中で、刃の速さの 0.25〜0.8 倍で離れる（刃の根元ほど遅く先ほど速い）。刃の速さのままだと 5 m 飛んでリングの外に落ち、
        // 0.5 倍以下では高さ 1.2 m から真上近くに落ちて丸い点になり、振りの向きが床から読めなかった。
        // 刃に沿ってつながった帯で離れ、速さの差で引き伸ばされて切れる（3 滴ぶんで 1 本）。
        var bands = Math.Max(1, count / 3);
        for (var i = 0; i < bands; i++)
        {
            var low = 0.25f + (0.55f * i / bands);
            var high = low + (0.55f / bands);
            var drift = (side * speed * 0.06f * _rng.Signed()) + new Vector3(0f, 0.6f * Unit(), 0f);
            _streams.AddRibbon(hit.Point, (along * speed * high) + drift, (along * speed * low) + drift, total / bands, BloodKind.CastOff, copper, Look);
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
                var (tissue, sealedOnly) = ExposedColors(grid);
                if (!sealedOnly)
                {
                    // 断面が全部熱で塞がれた破片（ライトセーバーで断った、VoxelGrid.IsSealed）は血も組織も床に残さない。
                    TissueMark(new Vector3(center.X, _floor, center.Z), MathF.Max(MathF.Abs(extent.X), MathF.Abs(extent.Z)), track.Falling, tissue, part.BloodCopper);
                }
            }

            _fragments[part] = new FragmentTrack(center, fall, track.Landed || near);
        }
    }

    /// <summary>
    /// 破片の断面（元の表面でないセル）の材質の色を最大 3 つ（多い順）。肉・脂・骨の混ざり。
    /// <c>SealedOnly</c> は、外に出た断面のセルが全部熱で塞がれていたとき（ライトセーバーで断った: 血がにじむ断面が無い）。
    /// </summary>
    private static (Vector3[] Colors, bool SealedOnly) ExposedColors(Aigis.Foundation.Voxels.VoxelGrid grid)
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

        Vector3[] colors = [.. counts.OrderByDescending(c => c.Value).Take(3).Select(c => { var k = grid.Palette[c.Key].Color; return new Vector3(k.X, k.Y, k.Z); })];
        return (colors, CutIsSealed(grid));
    }

    /// <summary>外に出た断面（元の表面でない、空いた隣のあるセル）が 1 つ以上あり、その全部が熱で塞がれている。</summary>
    private static bool CutIsSealed(Aigis.Foundation.Voxels.VoxelGrid grid)
    {
        var (w, h, d) = grid.Dimensions;
        var sealedCells = 0;
        for (var z = 0; z < d; z++)
        {
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    if (grid.At(x, y, z) == 0 || grid.IsOriginalSurface(x, y, z) || !grid.IsExposed(x, y, z))
                    {
                        continue;
                    }

                    if (!grid.IsSealed(grid.Index(x, y, z)))
                    {
                        return false;
                    }

                    sealedCells++;
                }
            }
        }

        return sealedCells > 0;
    }

    /// <summary>破片の落ちた跡: 破片の広さの血の丸に、組織の色の小さなかけらを散らす（血と組織が混ざった跡）。落ちる速さが大きいほど広く跳ねる。</summary>
    private void TissueMark(Vector3 at, float size, float speed, Vector3[] tissue, float copper)
    {
        if (!ToPixels(at, out var center))
        {
            return;
        }

        TissueMarks++;
        var px = MathF.Max(3f, size / _sheetSize * SheetPixels);
        var splash = 1f + MathF.Min(1.5f, speed / 4f);
        _sheet!.StampOver(center, px * 1.1f * splash, BloodLook.Metal(PoolColor, copper), 0.9f);
        for (var i = 0; i < 7; i++)
        {
            var off = new Vector2((Unit() * 2f) - 1f, (Unit() * 2f) - 1f) * px * splash;
            _sheet.StampOver(center + off, px * (0.3f + (0.4f * Unit())), BloodLook.Metal(StainColor, copper), 0.85f);
        }

        if (tissue.Length == 0)
        {
            return;
        }

        for (var i = 0; i < 12; i++)
        {
            var off = new Vector2((Unit() * 2f) - 1f, (Unit() * 2f) - 1f) * px * 0.9f;
            var color = Vector3.Lerp(tissue[i % tissue.Length], BloodLook.Metal(StainColor, copper), 0.15f + (0.35f * Unit())); // 組織に血がにじむ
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

    /// <summary>
    /// 床に着いた血: 滴でも刃から飛んだ筋でも、同じ溜まりのモデル（<see cref="BloodFilm"/>）に入る。床に寝て当たるほど（横の速さ / 落ちる速さ）
    /// 進む向きに細長い跡になる。濡れて光る間も、乾いて布に焼き付いた後も、同じ形・同じ色でつながる。
    /// </summary>
    private void Stain(Vector3 at, Vector3 velocity, float volume, float copper)
    {
        if (!ToPixels(at, out _))
        {
            return;
        }

        _film.Deposit(new Vector2(at.X, at.Z), volume, _time, new Vector2(velocity.X, velocity.Z), -velocity.Y, Look, copper);
    }

    /// <summary>足が床の血を踏むと取り、歩く道に沿って塗り広げる: 血を帯びた足から、動いた距離に応じて血が床へ移り、細くなって消える連続した跡になる。</summary>
    private void StepFootTrails(IEnumerable<Fighter> fighters, float dt)
    {
        foreach (var fighter in fighters)
        {
            foreach (var leg in new[] { Hand.Left, Hand.Right })
            {
                Vector3 heel;
                try
                {
                    heel = fighter.HeelPosition(leg);
                }
                catch (ArgumentOutOfRangeException)
                {
                    continue; // 脚の数が足りない体
                }

                var at = new Vector2(heel.X, heel.Z);
                var key = (fighter, (int)leg);
                _feet.TryGetValue(key, out var state);
                var onFloor = heel.Y - _floor < FootContactHeight;
                if (onFloor && state.Seen)
                {
                    var moved = Vector2.Distance(at, state.At);
                    var carry = state.Carry;
                    if (carry > 0f && moved > 1e-3f)
                    {
                        var put = carry * (1f - MathF.Exp(-moved / FootSmearLength)); // 動いた距離に応じて塗られ、血が尽きれば跡も尽きる
                        carry -= put;
                        _film.Deposit(at, put, _time, at - state.At, 2f, Look, state.Copper);
                    }

                    var under = _film.CopperAt(at);
                    var picked = _film.Take(at, FootRadius, MathF.Min(0.5f, FootPickUp * dt), _time);
                    var copper = picked > 0f ? ((state.Copper * carry) + (under * picked)) / (carry + picked) : state.Copper; // 拾った分だけ混ざる
                    carry = MathF.Min(FootCarryMax, carry + picked);
                    _feet[key] = new FootBlood(at, carry, true, copper);
                }
                else
                {
                    _feet[key] = new FootBlood(at, state.Carry, onFloor, state.Copper);
                }
            }
        }
    }

    /// <summary>
    /// 液膜の変わった所を床の布へ描く。試合の歩では描かず、布を読むとき（<see cref="WriteDecals"/>）に描く:
    /// 布は見る側のためだけにあり、絵を出さない試合（対戦場・テスト）や床の布を出さない画面では、描く時間が丸ごと無駄になる。
    /// </summary>
    private void PaintFilm(int budget)
    {
        if (_filmSheet is null)
        {
            return;
        }

        var start = StepProfile.Begin();
        _film.Render(_time, Look, _filmSheet, budget);
        StepProfile.End(StepProfile.Slot.BloodPaint, start);
    }

    /// <summary>空中の血（液体の糸と伸びた滴）を、光沢のある立体として描く（物理の空間。表示の空間へは呼ぶ側が直す）。</summary>
    public void WriteInstances(ICollection<PrimitiveInstance> into)
    {
        ArgumentNullException.ThrowIfNull(into);
        _streams.WriteInstances(into, Look);
        _body.WriteInstances(into, Look, _time);
        _body.WriteHanging(into, Look);
    }

    /// <summary>床の染みの布（物理の空間。表示の空間へは呼ぶ側が直す）。まだ何も落ちていなければ空。</summary>
    public void WriteDecals(ICollection<DecalQuadDraw> into, DisplaySpace display)
    {
        ArgumentNullException.ThrowIfNull(into);
        if (_sheet is null || _filmSheet is null)
        {
            return;
        }

        PaintFilm(BloodFilm.RenderBudget);
        var center = display.Point(_sheetCenter + new Vector3(0f, StainLift, 0f)); // 床の面とちらつかないよう、わずかに上
        var half = display.Length(_sheetSize * 0.5f);
        if (_sheet.CoverageSum > 0)
        {
            into.Add(new DecalQuadDraw(_sheet, center, new Vector2(half, half))); // 破片の跡
        }

        if (_filmSheet.CoverageSum > 0)
        {
            into.Add(new DecalQuadDraw(_filmSheet, display.Point(_sheetCenter + new Vector3(0f, StainLift + 0.002f, 0f)), new Vector2(half, half))); // 液膜は破片の跡の上
        }
    }

    /// <summary>飛んでいる滴を消す（ラウンドの作り直し）。床の染みは残す。</summary>
    public void ClearDrops()
    {
        _streams.Clear();
        _bursts.Clear();
        _body.Clear();
        _fragments.Clear();
    }

    private float Unit() => _rng.Unit();

    private Vector3 Jitter() => _rng.Jitter();

    /// <summary>1 回の打撃で出た飛沫（離れる前にまとめる）。</summary>
    private sealed class Burst
    {
        public Vector3 Position, Velocity; // 体積で重みを付けた平均
        public float Speed, Volume, Copper, Age; // Speed は速さの平均（向きがばらつくほど、平均の速度より大きい）
    }

    private readonly record struct FragmentTrack(Vector3 Position, float Falling, bool Landed);

    private readonly record struct FootBlood(Vector2 At, float Carry, bool Seen, float Copper);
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

    /// <summary>体の表面に溜まって滴った血: 量は体の表面で見た目の倍率を掛け済み（床では掛け直さない）。</summary>
    BodyDrip,
}
