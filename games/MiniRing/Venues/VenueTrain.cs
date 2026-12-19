using System.Numerics;

namespace MiniRing.Venues;

/// <summary>
/// 線路を走る電車（docs/plans/STAGES_PLAN.md 段 S2「駅のホーム」）。会場のファイルの値だけで決まり、コードに会場の名前での分岐は無い。
/// <para>
/// 電車は物理のワールドのキネマティックな箱（質量が無限大）で、<see cref="Speed"/> で線路に沿って走り、体を押す。轢かれて壊れるのは「電車に当たったら死ぬ」と書いたからではなく、
/// 体の部位が電車に押されて加速される間に失う相対運動のエネルギー（½ m (v_電車 − v_部位)² の差し引き）が、床に落ちた衝撃と同じ道（<c>BoxingGame.Trains.cs</c>・<c>Land</c>）で
/// 材質の固さ（<see cref="Material"/>、鋼）に応じてボクセルを潰し・頭をねじり・臓器を打つからである。
/// </para>
/// <para>
/// 時刻表は種付き: k 番目の電車が中心（<see cref="Center"/>）を通る時刻は <c>FirstAt + k × Interval ± Jitter</c>（ずれは試合の種と k から決まる: 同じ種なら同じ時刻表）。
/// 接近の手がかり（ベル・ヘッドライト・線路の振動）は、先頭が危険な範囲へ入る <see cref="Warn"/> 秒前から出る。ボットの「迫る物」の読み（<see cref="HazardField"/>）も同じ手がかりを使う。
/// </para>
/// </summary>
/// <param name="Name">電車の名前（試合には響かない）。</param>
/// <param name="Center">電車の中心が線路の「関所」（ホームの真ん中）を通るときの箱の中心 [m]（X, Y, Z。リングの面の中心から）。</param>
/// <param name="Half">箱の半分の大きさ [m]（X = 長さの半分、Y、Z。走る向きが箱の X 軸になる）。</param>
/// <param name="Axis">走る向き（水平の X, Z。0 でない向き。正規化して使う）。</param>
/// <param name="Speed">走る速さ [m/s]。</param>
/// <param name="Mass">電車の質量 [kg]（ボットが先読みする運動量の見積もり用。物理の箱は質量が無限大）。</param>
/// <param name="Travel">関所から出発点（と終点）までの距離 [m]。電車はここから関所を通ってここまで走り、箱を地下へしまう。</param>
/// <param name="FirstAt">最初の電車が関所を通る時刻 [s]。</param>
/// <param name="Interval">電車の間隔 [s]（平均）。</param>
/// <param name="Jitter">時刻のずれの幅 [s]（± まで、種付き）。</param>
/// <param name="Warn">先頭が関所へ着く何秒前から接近の手がかり（ベル・ヘッドライト）を出すか [s]。</param>
/// <param name="Color">車体の色（R, G, B、0〜1）。無ければ銀色。描画だけ。</param>
/// <param name="Material">車体の材質（<see cref="SurfaceMaterials"/> の名前。無ければ鋼）。</param>
/// <param name="Look">車体の見た目。無ければ箱。"city" は通勤電車のモデル（Kenney Train Kit、先頭と後ろが先頭車、間が中間車）を箱の寸法に合わせて並べる。描画だけ（当たりは箱のまま）。</param>
/// <param name="Gap">車体の側面からホームの縁までのすき間 [m]（ホームの縁の警報灯を縁の上へ置く位置に使う。描画だけ）。</param>
public sealed record VenueTrain(string Name, float[] Center, float[] Half, float[] Axis, float Speed, float Mass, float Travel, float FirstAt, float Interval,
    float Jitter, float Warn, float[]? Color = null, string? Material = null, float Gap = 0.15f, string? Look = null)
{
    /// <summary>1 つの会場に置ける電車（線路）の上限。</summary>
    public const int MaxTrains = 4;

    /// <summary>通勤電車のモデルの見た目（<see cref="Look"/>）。</summary>
    public const string CityLook = "city";

    /// <summary>電車の速さの上限 [m/s]（実物の特急は 40 m/s 前後）。</summary>
    public const float MaxSpeed = 60f;

    /// <summary>車体の材質。</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public SurfaceMaterial SurfaceMaterial => Material is { } name ? SurfaceMaterials.Get(name) : SurfaceMaterials.Steel;

    /// <summary>箱の中心（関所を通るとき）。</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Vector3 CenterVector => new(Center[0], Center[1], Center[2]);

    /// <summary>箱の半分の大きさ。</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Vector3 HalfVector => new(Half[0], Half[1], Half[2]);

    /// <summary>走る向きの単位ベクトル（水平）。</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Vector3 Direction => Vector3.Normalize(new Vector3(Axis[0], 0f, Axis[1]));

    /// <summary>箱の向き（箱の X 軸が走る向き）。</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Quaternion Orientation
    {
        get
        {
            var d = Direction;
            return Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(-d.Z, d.X));
        }
    }

    /// <summary>描画の色（不透明）。</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Vector4 ColorVector => Color is { } c ? new Vector4(c[0], c[1], c[2], 1f) : new Vector4(0.75f, 0.78f, 0.8f, 1f);

    /// <summary>関所の前後 <see cref="Travel"/> を走りきるのにかかる時間 [s]。</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public float RunTime => 2f * Travel / Speed;

    /// <summary>電車の運動エネルギー [J]（ボットの先読みの見積もり）。</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public float KineticEnergy => 0.5f * Mass * Speed * Speed;

    internal void Validate(string venue)
    {
        string Where() => $"会場 {venue} の電車 {Name}";
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 64 || Name.Any(char.IsControl))
        {
            throw new ArgumentException($"会場 {venue} の電車の Name は 1〜64 文字の制御文字なしです。");
        }

        if (Center is not { Length: 3 } || !Center.All(float.IsFinite) || CenterVector.Length() > VenuePiece.MaxReach)
        {
            throw new ArgumentException($"{Where()}: Center は有限の数 3 つで、リングの面の中心から {VenuePiece.MaxReach} m 以内です。");
        }

        if (Half is not { Length: 3 } || !Half.All(h => float.IsFinite(h) && h >= VenuePiece.MinHalf && h <= VenuePiece.MaxHalf))
        {
            throw new ArgumentException($"{Where()}: Half は {VenuePiece.MinHalf}〜{VenuePiece.MaxHalf} m の数 3 つです。");
        }

        if (Axis is not { Length: 2 } || !Axis.All(float.IsFinite) || (Axis[0] * Axis[0]) + (Axis[1] * Axis[1]) < 1e-6f)
        {
            throw new ArgumentException($"{Where()}: Axis は 0 でない水平の向き（X, Z の数 2 つ）です。");
        }

        static bool Positive(float v) => float.IsFinite(v) && v > 0f;
        if (!Positive(Speed) || Speed > MaxSpeed || !Positive(Mass) || Mass > 1e7f || !Positive(Travel) || Travel > VenuePiece.MaxReach || !Positive(Interval)
            || !float.IsFinite(FirstAt) || FirstAt < 0f || !float.IsFinite(Jitter) || Jitter < 0f || !float.IsFinite(Warn) || Warn < 0f)
        {
            throw new ArgumentException($"{Where()}: Speed（{MaxSpeed} m/s まで）・Mass・Travel・Interval は正の有限、FirstAt・Jitter・Warn は 0 以上です。");
        }

        if (Interval < RunTime + (2f * Jitter))
        {
            throw new ArgumentException($"{Where()}: Interval は走りきる時間 + ずれの幅の 2 倍（{RunTime + (2f * Jitter):0.##} s）以上です（電車が重ならない）。");
        }

        if (Color is not null && (Color.Length != 3 || !Color.All(c => float.IsFinite(c) && c is >= 0f and <= 1f)))
        {
            throw new ArgumentException($"{Where()}: Color は 0〜1 の数 3 つです。");
        }

        if (!float.IsFinite(Gap) || Gap is < 0f or > 20f)
        {
            throw new ArgumentException($"{Where()}: Gap は 0〜20 m です。");
        }

        if (Look is not null && Look != CityLook)
        {
            throw new ArgumentException($"{Where()}: Look は {CityLook} か無し（箱）です（{Look}）。");
        }

        if (Material is not null && !SurfaceMaterials.Names.Contains(Material))
        {
            throw new ArgumentException($"{Where()}: Material は {string.Join("・", SurfaceMaterials.Names)} のどれかです（{Material}）。");
        }
    }

    /// <summary>配列の中身まで値で比べる。</summary>
    public bool Equals(VenueTrain? other) =>
        other is not null && Name == other.Name && Center.SequenceEqual(other.Center) && Half.SequenceEqual(other.Half) && Axis.SequenceEqual(other.Axis)
        && Speed.Equals(other.Speed) && Mass.Equals(other.Mass) && Travel.Equals(other.Travel) && FirstAt.Equals(other.FirstAt) && Interval.Equals(other.Interval)
        && Jitter.Equals(other.Jitter) && Warn.Equals(other.Warn) && Material == other.Material && Gap.Equals(other.Gap) && Look == other.Look
        && (Color is null ? other.Color is null : other.Color is not null && Color.SequenceEqual(other.Color));

    public override int GetHashCode() => HashCode.Combine(Name, Speed, Interval, FirstAt);
}

/// <summary>
/// 電車 1 本の時刻表と動き（時計だけを持つ。箱の位置は物理のワールドの剛体）。固定の歩で進め、同じ種・同じ入力なら同じ動き（時計は歩の和だけ）。
/// </summary>
public sealed class TrainState
{
    private double _clock;

    public TrainState(VenueTrain train, int seed)
    {
        Train = train ?? throw new ArgumentNullException(nameof(train));
        Seed = seed;
    }

    /// <summary>この電車。</summary>
    public VenueTrain Train { get; }

    /// <summary>試合の種（時刻表のずれに使う）。</summary>
    public int Seed { get; }

    /// <summary>試合の時計 [s]（歩の和）。</summary>
    public float Clock => (float)_clock;

    /// <summary>k 番目の電車が関所（箱の中心が <see cref="VenueTrain.Center"/>）を通る時刻 [s]。ずれは種と k だけから決まる（種付き）。</summary>
    public float GateTime(int k) => ScheduledGateTime(Train, Seed, k);

    /// <summary>種 <paramref name="seed"/> の試合で、k 番目の電車が関所を通る時刻 [s]。</summary>
    public static float ScheduledGateTime(VenueTrain train, int seed, int k)
    {
        ArgumentNullException.ThrowIfNull(train);
        return train.FirstAt + (k * train.Interval) + (train.Jitter * ((2f * Unit(seed, k)) - 1f));
    }

    /// <summary>種と k から決まる [0, 1) の数（分割ミックス。時計・種なしの乱数を使わない）。</summary>
    private static float Unit(int seed, int k)
    {
        unchecked
        {
            var z = ((ulong)(uint)seed * 0x9E3779B97F4A7C15UL) + ((ulong)(uint)k * 0xBF58476D1CE4E5B9UL) + 0x94D049BB133111EBUL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return (float)((z >> 40) / (double)(1UL << 24));
        }
    }

    /// <summary>1 歩進める。</summary>
    public void Advance(float dt) => _clock += dt;

    /// <summary>時刻 <paramref name="t"/> に走っている電車の番号（走っていなければ −1）と、関所からの道のり s [m]（負は手前）。</summary>
    public (int Index, float Along) At(float t)
    {
        var t0 = Train.FirstAt - Train.Jitter - (Train.Travel / Train.Speed);
        var k0 = Math.Max(0, (int)MathF.Floor((t - t0) / Train.Interval) - 1);
        for (var k = k0; k <= k0 + 2; k++)
        {
            var along = Train.Speed * (t - GateTime(k));
            if (MathF.Abs(along) <= Train.Travel)
            {
                return (k, along);
            }
        }

        return (-1, 0f);
    }

    /// <summary>今走っている電車の、関所からの道のり [m]。走っていなければ null。</summary>
    public float? Along => At(Clock) is { Index: >= 0 } now ? now.Along : null;

    /// <summary>次に（今走っていればその電車が）関所へ先頭が着くまでの時間 [s]（先頭が関所を過ぎたら次の電車）。</summary>
    public float TimeToFront(float t)
    {
        var head = Train.HalfVector.X; // 先頭は箱の中心から長さの半分だけ前
        var k0 = Math.Max(0, (int)MathF.Floor((t - Train.FirstAt) / Train.Interval) - 1);
        for (var k = k0; k < k0 + 4; k++)
        {
            var front = GateTime(k) - (head / Train.Speed);
            if (front >= t)
            {
                return front - t;
            }
        }

        return float.PositiveInfinity;
    }

    /// <summary>接近の手がかり（ベル・ヘッドライト・線路の振動）が出ているか: 先頭が関所へ着く <see cref="VenueTrain.Warn"/> 秒前から、電車の尻が関所を過ぎるまで。</summary>
    public bool Cue(float t) => TimeToFront(t) <= Train.Warn || At(t).Index >= 0 && Train.Speed * (t - GateTime(At(t).Index)) < Train.HalfVector.X;
}
