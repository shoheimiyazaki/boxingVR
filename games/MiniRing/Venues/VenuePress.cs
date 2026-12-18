using System.Numerics;

namespace MiniRing.Venues;

/// <summary>
/// 周期で下りる油圧プレス（docs/plans/STAGES_PLAN.md 段 S1b、§10.2 の 1）。会場のファイルの値だけで決まり、コードに会場の名前での分岐は無い。
/// <para>
/// 動きは固定の周期: 予告（ランプ <see cref="Warn"/> 秒）→ 下りる（<see cref="DownSpeed"/>）→ 底で止まる（<see cref="Dwell"/> 秒）→ 上がる（<see cref="UpSpeed"/>）→ 待つ。
/// 板は物理のワールドのキネマティックな箱で、体を押す。挟まれた体が潰れるかは種類で決めず、<b>板の力 ÷ 板が押している面積 = 応力</b>と、
/// 押されているボクセルの材質の強さ（<see cref="Aigis.Foundation.Voxels.VoxelMechanics.Strength"/>）の比べで決まる（<c>BoxingGame.Machines.cs</c>）。
/// 応力が材質の強さに届かなければ、油圧は押し返されて板は止まる（力の上限）。「挟まれたら死ぬ」とは書かない。
/// </para>
/// </summary>
/// <param name="Name">プレスの名前（ファイルを読む人のため。試合には響かない）。</param>
/// <param name="Center">板の中心 [m]（X, Y, Z。リングの面の中心から）。<b>上がりきった高さ</b>で書く。</param>
/// <param name="Half">板の半分の大きさ [m]（X, Y, Z）。</param>
/// <param name="Stroke">下りる距離 [m]（上がりきった高さから下死点まで）。下死点の板の下面の高さ = 上がりきった下面 − Stroke。</param>
/// <param name="Period">1 周期 [s]。</param>
/// <param name="Phase">最初の周期の始めを遅らせる [s]（0 ≤ Phase &lt; Period。複数のプレスをずらして動かす。待つ間は下りない）。</param>
/// <param name="Warn">予告の長さ [s]: 周期の始めからランプが点き、ブザーが鳴り、この秒数の後に下り始める。</param>
/// <param name="DownSpeed">下りる速さ [m/s]（油圧の流量で決まる。力の上限は <see cref="Pressure"/> × <see cref="PistonArea"/>）。</param>
/// <param name="UpSpeed">上がる速さ [m/s]。</param>
/// <param name="Dwell">下死点（または止められた所）で止まる時間 [s]。</param>
/// <param name="Pressure">油圧 [Pa]（実物の油圧プレスは 10〜30 MPa）。</param>
/// <param name="PistonArea">ピストンの断面積 [m²]。板の力の上限 = Pressure × PistonArea [N]。</param>
/// <param name="Color">板の色（R, G, B、0〜1）。無ければ黄色。描画だけ。</param>
public sealed record VenuePress(string Name, float[] Center, float[] Half, float Stroke, float Period, float Phase, float Warn, float DownSpeed, float UpSpeed,
    float Dwell, float Pressure, float PistonArea, float[]? Color = null)
{
    /// <summary>1 つの会場に置けるプレスの上限（壊れたファイル・記録で何十もの機械を作らない）。</summary>
    public const int MaxPresses = 16;

    /// <summary>板の力の上限 [N]（油圧 × ピストンの断面積）。</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public float MaxForce => Pressure * PistonArea;

    /// <summary>板の中心（上がりきった高さ。リングの面の中心から）。</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Vector3 CenterVector => new(Center[0], Center[1], Center[2]);

    /// <summary>板の半分の大きさ。</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Vector3 HalfVector => new(Half[0], Half[1], Half[2]);

    /// <summary>描画の色（不透明）。</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Vector4 ColorVector => Color is { } c ? new Vector4(c[0], c[1], c[2], 1f) : new Vector4(0.9f, 0.75f, 0.1f, 1f);

    /// <summary>押し止められずに 1 周期でかかる最長の時間 [s]（予告 + 下り + 止められて待つ + 底で止まる + 上がり）。<see cref="Period"/> はこれ以上。</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public float LongestCycle => Warn + (Stroke / DownSpeed) + (2f * Dwell) + (Stroke / UpSpeed);

    internal void Validate(string venue)
    {
        string Where() => $"会場 {venue} のプレス {Name}";
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 64 || Name.Any(char.IsControl))
        {
            throw new ArgumentException($"会場 {venue} のプレスの Name は 1〜64 文字の制御文字なしです。");
        }

        if (Center is not { Length: 3 } || !Center.All(float.IsFinite) || CenterVector.Length() > VenuePiece.MaxReach)
        {
            throw new ArgumentException($"{Where()}: Center は有限の数 3 つで、リングの面の中心から {VenuePiece.MaxReach} m 以内です。");
        }

        if (Half is not { Length: 3 } || !Half.All(h => float.IsFinite(h) && h >= VenuePiece.MinHalf && h <= VenuePiece.MaxHalf))
        {
            throw new ArgumentException($"{Where()}: Half は {VenuePiece.MinHalf}〜{VenuePiece.MaxHalf} m の数 3 つです。");
        }

        static bool Positive(float v) => float.IsFinite(v) && v > 0f;
        if (!Positive(Stroke) || Stroke > 50f || !Positive(DownSpeed) || DownSpeed > 20f || !Positive(UpSpeed) || UpSpeed > 20f
            || !Positive(Pressure) || !Positive(PistonArea) || !float.IsFinite(Dwell) || Dwell < 0f || !float.IsFinite(Warn) || Warn < 0f)
        {
            throw new ArgumentException($"{Where()}: Stroke・DownSpeed・UpSpeed・Pressure・PistonArea は正の有限、Dwell・Warn は 0 以上です（速さは 20 m/s まで、Stroke は 50 m まで）。");
        }

        if (!Positive(Period) || !float.IsFinite(Phase) || Phase < 0f || Phase >= Period || Period < LongestCycle)
        {
            throw new ArgumentException($"{Where()}: Period は正で、予告 + 下り + 待ち 2 回 + 上がり（{LongestCycle:0.##} s）以上、Phase は 0 以上 Period 未満です。");
        }

        if (Color is not null && (Color.Length != 3 || !Color.All(c => float.IsFinite(c) && c is >= 0f and <= 1f)))
        {
            throw new ArgumentException($"{Where()}: Color は 0〜1 の数 3 つです。");
        }
    }

    /// <summary>配列の中身まで値で比べる。</summary>
    public bool Equals(VenuePress? other) =>
        other is not null && Name == other.Name && Center.SequenceEqual(other.Center) && Half.SequenceEqual(other.Half)
        && Stroke.Equals(other.Stroke) && Period.Equals(other.Period) && Phase.Equals(other.Phase) && Warn.Equals(other.Warn)
        && DownSpeed.Equals(other.DownSpeed) && UpSpeed.Equals(other.UpSpeed) && Dwell.Equals(other.Dwell)
        && Pressure.Equals(other.Pressure) && PistonArea.Equals(other.PistonArea)
        && (Color is null ? other.Color is null : other.Color is not null && Color.SequenceEqual(other.Color));

    public override int GetHashCode() => HashCode.Combine(Name, Stroke, Period, Phase);
}

/// <summary>プレスの動きの段階。</summary>
public enum PressMode
{
    /// <summary>上がりきって待つ（予告のランプは周期の始めから <see cref="VenuePress.Warn"/> 秒の間点く）。</summary>
    Idle,

    /// <summary>板が下りている。</summary>
    Descending,

    /// <summary>下死点か、押し返されて止められた所で止まっている。</summary>
    Dwelling,

    /// <summary>板が上がっている。</summary>
    Rising,
}

/// <summary>
/// プレス 1 台の動きの状態（時計と段階。板の高さは物理のワールドの板の剛体が持つ）。固定の歩で進め、同じ入力なら同じ動き（時計は歩の和だけ）。
/// 板が押し止められたか（<see cref="Advance"/> の <c>stalled</c>）は、体との当たりが決める。
/// </summary>
public sealed class PressState
{
    private bool _fired;
    private bool _started;
    private double _clock;
    private float _dwell;
    private float _stall;

    public PressState(VenuePress press)
    {
        Press = press ?? throw new ArgumentNullException(nameof(press));
        _clock = press.Phase > 0f ? press.Period - press.Phase : 0d; // 位相 = 最初の周期の始めまでの待ち（待つ間は下りない）
        _fired = press.Phase > 0f;
    }

    /// <summary>このプレス。</summary>
    public VenuePress Press { get; }

    /// <summary>今の段階。</summary>
    public PressMode Mode { get; private set; } = PressMode.Idle;

    /// <summary>周期の中の時刻 [s]（0〜Period）。</summary>
    public float Clock => (float)_clock;

    /// <summary>予告のランプが点いているか（周期の始めから <see cref="VenuePress.Warn"/> 秒、板が上がりきっている間）。</summary>
    public bool Lamp => Mode == PressMode.Idle && !_fired && _clock < Press.Warn;

    /// <summary>この歩で予告が始まったか（ブザーを 1 回鳴らす印。1 周期に 1 回）。</summary>
    public bool WarnStarted { get; private set; }

    /// <summary>
    /// 1 歩進める。<paramref name="depth"/> は今の板の下りた深さ [m]（上がりきって 0）、<paramref name="stalled"/> は、板が押している体の材質の強さに
    /// 応力が届かず、前の歩で押し返されて進めなかったか。返す値は、板の剛体に与える下向きの速さ [m/s]（負が下がる。上がるときは正）。
    /// 1 歩で行き過ぎない速さに丸める（<paramref name="dt"/> の間に下死点・上がりきりを越えない）。
    /// </summary>
    public float Advance(float dt, float depth, bool stalled)
    {
        WarnStarted = !_started && Press.Phase <= 0f && Press.Warn > 0f; // 時計が 0 から始まる 1 歩目は周期の始め
        _started = true;
        _clock += dt;
        if (_clock >= Press.Period)
        {
            _clock -= Press.Period;
            _fired = false;
            WarnStarted = Press.Warn > 0f; // 時計が 0 を越えた歩 = 周期の始め: ブザー
        }

        switch (Mode)
        {
            case PressMode.Idle when !_fired && _clock >= Press.Warn:
                _fired = true;
                Mode = PressMode.Descending;
                _stall = 0f;
                goto case PressMode.Descending;
            case PressMode.Descending:
                _stall = stalled ? _stall + dt : 0f;
                if (depth >= Press.Stroke - 1e-5f || _stall >= Press.Dwell)
                {
                    Mode = PressMode.Dwelling;
                    _dwell = 0f;
                    return 0f;
                }

                return stalled ? 0f : -MathF.Min(Press.DownSpeed, (Press.Stroke - depth) / dt);
            case PressMode.Dwelling:
                _dwell += dt;
                if (_dwell >= Press.Dwell)
                {
                    Mode = PressMode.Rising;
                    goto case PressMode.Rising;
                }

                return 0f;
            case PressMode.Rising:
                if (depth <= 1e-5f)
                {
                    Mode = PressMode.Idle;
                    return 0f;
                }

                return MathF.Min(Press.UpSpeed, depth / dt);
            default:
                return 0f;
        }
    }
}
