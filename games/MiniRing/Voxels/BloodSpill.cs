using System.Numerics;
using Aigis.Render;

namespace MiniRing.Voxels;

/// <summary>
/// 傷口から出る血を見せ、床に落ちた血を床の染みとして残す（描画だけ。試合に効かない: 試合の乱数・物理を読まず、書かない）。
/// <para>
/// 血の出どころと量は体のモデルの値（<see cref="Fighter.WriteBleedOutlets"/>: 傷の場所・外向き・出る速さ [m³/s]・動脈の圧）をそのまま使い、
/// 見た目のための倍率を掛けない。出た量を滴（<see cref="DropVolume"/>）に分け、滴は重力だけで飛び、床に着いたら、その体積が
/// 薄い膜（<see cref="FilmThickness"/>）に広がった丸として床の布（<see cref="DynamicTexture"/>）に描く。
/// 動脈から出る滴は √(2P/ρ) の速さ（今の圧で）を心拍で脈打たせて噴き出し、臓器からの血は傷からにじみ出る。
/// </para>
/// </summary>
public sealed class BloodSpill
{
    /// <summary>滴 1 つの体積 [m³]（0.4 mL）。細かくすると数が増えるだけで、床の染みの量は同じ。</summary>
    public const float DropVolume = 4e-7f;

    /// <summary>床に広がった血の膜の厚さ [m]（キャンバスの布に染みた薄い膜）。染みの丸の大きさ = 体積 / 厚さ。</summary>
    public const float FilmThickness = 6e-4f;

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

    private readonly List<Drop> _drops = [];
    private readonly List<BleedOutlet> _outlets = [];
    private readonly Dictionary<(Fighter, int), float> _owed = [];
    private DynamicTexture? _sheet;
    private Vector3 _sheetCenter;
    private float _sheetSize;
    private float _floor;
    private float _time;
    private uint _noise = 0x9E3779B9u; // 描画だけの揺らぎ（試合の乱数とは別）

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

    /// <summary>出血を滴にし、滴を飛ばし、床に着いた滴を染みにする。</summary>
    public void Step(IEnumerable<Fighter> fighters, float dt)
    {
        ArgumentNullException.ThrowIfNull(fighters);
        _time += dt;
        foreach (var fighter in fighters)
        {
            _outlets.Clear();
            fighter.WriteBleedOutlets(_outlets);
            for (var i = 0; i < _outlets.Count; i++)
            {
                Emit(fighter, i, _outlets[i], dt);
            }
        }

        for (var i = _drops.Count - 1; i >= 0; i--)
        {
            var d = _drops[i];
            var velocity = d.Velocity + (Gravity * dt);
            var position = d.Position + (velocity * dt);
            if (position.Y <= _floor)
            {
                Stain(position, velocity, d.Volume);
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
            _drops.Add(new Drop(outlet.Point, outlet.PartVelocity + (direction * speed * (0.85f + (0.3f * Unit()))), volume));
        }

        _owed[key] = owed;
    }

    /// <summary>心拍の脈（0.35〜1）: 収縮期に強く噴き、拡張期に弱まる。</summary>
    private float Pulse()
    {
        var phase = (_time * HeartRate) - MathF.Floor(_time * HeartRate);
        return 0.35f + (0.65f * MathF.Exp(-phase * 6f));
    }

    private void Stain(Vector3 at, Vector3 velocity, float volume)
    {
        if (_sheet is null || _sheetSize <= 0f)
        {
            return;
        }

        var u = ((at.X - _sheetCenter.X) / _sheetSize) + 0.5f;
        var v = ((at.Z - _sheetCenter.Z) / _sheetSize) + 0.5f;
        if (u is < 0f or > 1f || v is < 0f or > 1f)
        {
            return;
        }

        // 体積を膜の厚さで割った面積の丸。斜めに落ちた滴は、横の速さの向きに伸びた跡（同じ面積を細長く）になる。
        var radius = MathF.Sqrt(volume / (MathF.PI * FilmThickness));
        var pixels = MathF.Max(0.8f, radius / _sheetSize * SheetPixels);
        var center = new Vector2(u * SheetPixels, v * SheetPixels);
        var slide = new Vector2(velocity.X, velocity.Z);
        var fall = MathF.Max(0.5f, -velocity.Y);
        var stretch = MathF.Min(4f, slide.Length() / fall); // 横 / 縦の速さ: 寝かせて当たるほど長い
        if (stretch > 0.4f)
        {
            var half = slide / slide.Length() * (pixels * stretch);
            var thin = pixels / MathF.Sqrt(1f + stretch);
            _sheet.StampOver(center - (half * 0.3f), pixels, StainColor, 0.85f);
            _sheet.StampStrokeMax(center - (half * 0.3f), center + half, thin, StainColor, 0.8f);
        }
        else
        {
            _sheet.StampOver(center, pixels, StainColor, 0.85f);
        }
    }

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
    }

    private float Unit()
    {
        _noise ^= _noise << 13;
        _noise ^= _noise >> 17;
        _noise ^= _noise << 5;
        return (_noise & 0xFFFFFF) / 16777216f;
    }

    private Vector3 Jitter() => new((Unit() * 2f) - 1f, (Unit() * 2f) - 1f, (Unit() * 2f) - 1f);

    private readonly record struct Drop(Vector3 Position, Vector3 Velocity, float Volume);
}
