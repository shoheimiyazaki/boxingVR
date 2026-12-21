using System.Globalization;
using System.Numerics;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Training;

/// <summary>
/// 打ち手の姿勢 1 つ（握りの目標の 6 自由度）: 右手の位置（体フレーム、腕の長さ = 1、+X が左・+Y が上・+Z が前）と、刀の向き（方位角: 正 = 左、
/// 仰角: 正 = 上、刀の軸まわりの回り [rad]）。左手が <see cref="Left"/> なければ、右手から刃の逆向きへ柄の間隔だけ。Studio の「構えを作る」と同じ値の書き方
/// （<c>x,y,z,方位角,仰角,回り[;左=x,y,z]</c>）。
/// </summary>
public readonly record struct StrikePose(Vector3 Hand, float Azimuth, float Elevation, float Roll, Vector3? Left = null)
{
    /// <summary>目標のフレーム（<paramref name="spacing"/> は両手の柄の間隔 [腕の長さ]）。</summary>
    public MotionFrame Frame(float spacing)
    {
        var blade = SwordForms.Direction(Azimuth, Elevation);
        var frame = SwordForms.Block(Hand, blade, SwordForms.EdgeFor(blade, Roll), spacing);
        return Left is { } left ? frame with { Left = left } : frame;
    }

    /// <summary>書いた行から。読めなければ <see cref="FormatException"/>。</summary>
    public static StrikePose Parse(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var parts = line.Trim().Split(";左=");
        var v = Numbers(parts[0], 6);
        Vector3? left = null;
        if (parts.Length == 2)
        {
            var l = Numbers(parts[1], 3);
            left = new Vector3(l[0], l[1], l[2]);
        }

        return new StrikePose(new Vector3(v[0], v[1], v[2]), v[3], v[4], v[5], left);
    }

    private static float[] Numbers(string text, int count)
    {
        var items = text.Split(',');
        return items.Length == count && items.All(x => float.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
            ? [.. items.Select(x => float.Parse(x, CultureInfo.InvariantCulture))]
            : throw new FormatException($"姿勢の値は {count} 個の数: '{text}'");
    }
}

/// <summary>打ち手の 3 つの姿勢（構え・振りかぶり・切りつけ）。</summary>
public sealed record StrikePoseSet(StrikePose Guard, StrikePose Windup, StrikePose Strike)
{
    /// <summary>
    /// 取り込んだ姿勢（2026-12-20、ユーザーが Studio の「打ち手の姿勢を編集」で作った値）。構えは刃を前へ立てて右手を低く、振りかぶりは刃を後ろへ倒して右手を高く、
    /// 切りつけは右手を低く前へ出して刃を前へ向ける（頭の上から振り下ろして低く振り抜く経路）。
    /// </summary>
    public static StrikePoseSet Default { get; } = new(
        StrikePose.Parse("0.02,-0.02,0.85,0.47,1.24,-0.61"),
        StrikePose.Parse("-0.04,0.90,0.41,3.12,0.98,2.62"),
        StrikePose.Parse("-0.02,-0.61,0.81,0.03,0.63,0.08"));
}

/// <summary>
/// 3 つの姿勢を順に渡す時間の流れ（目標の経路）: 構え → 振りかぶり <see cref="WindupSeconds"/> → 止め <see cref="WindupHoldSeconds"/> → 切りつけ（振りの時間は呼ぶ側が決める）→
/// 止め <see cref="AfterStrikeSeconds"/> → 構えへ戻る <see cref="ReturnSeconds"/>。体はバネでこれを追う（姿勢を書き込まない）。
/// </summary>
public static class StrikeTimeline
{
    /// <summary>構えから振りかぶりへ上げる時間 [s]。</summary>
    public const float WindupSeconds = 0.45f;

    /// <summary>振りかぶりで止める時間 [s]。</summary>
    public const float WindupHoldSeconds = 0.15f;

    /// <summary>切りつけた後、そのまま止める時間 [s]（刃が当たって止まる・振り抜く余韻を測る）。</summary>
    public const float AfterStrikeSeconds = 0.35f;

    /// <summary>構えへ戻る時間 [s]。</summary>
    public const float ReturnSeconds = 0.7f;

    /// <summary>切りつけの振りの時間の既定 [s]。</summary>
    public const float DefaultStrikeSeconds = 0.15f;

    /// <summary>切りつけの始まりの時刻 [s]。</summary>
    public static float StrikeStart => WindupSeconds + WindupHoldSeconds;

    /// <summary>切りつけの測りの終わり（切りつけ終わりの後の余韻まで）の時刻 [s]。</summary>
    public static float MeasureEnd(float strikeSeconds) => StrikeStart + strikeSeconds + AfterStrikeSeconds;

    /// <summary>全部が終わる時刻 [s]。</summary>
    public static float Total(float strikeSeconds) => MeasureEnd(strikeSeconds) + ReturnSeconds;

    private static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - (2f * x));
    }

    /// <summary>時刻 <paramref name="t"/> の目標。</summary>
    public static MotionFrame Frame(StrikePoseSet poses, float strikeSeconds, float t, float spacing)
    {
        ArgumentNullException.ThrowIfNull(poses);
        var guard = poses.Guard.Frame(spacing);
        var windup = poses.Windup.Frame(spacing);
        var strike = poses.Strike.Frame(spacing);
        var strikeEnd = StrikeStart + strikeSeconds;
        if (t < WindupSeconds) { return MotionFrame.Lerp(guard, windup, Smooth(t / WindupSeconds)); }
        if (t < StrikeStart) { return windup; }
        if (t < strikeEnd) { return MotionFrame.Lerp(windup, strike, Smooth((t - StrikeStart) / strikeSeconds)); }
        if (t < MeasureEnd(strikeSeconds)) { return strike; }
        return MotionFrame.Lerp(strike, guard, Smooth((t - MeasureEnd(strikeSeconds)) / ReturnSeconds));
    }
}

/// <summary>
/// 3 つの姿勢（<see cref="StrikePoseSet"/>）で切りつける打ち手（Studio の打ち込み・stancelab）。立つ間合いへ歩いて止まり、<see cref="Fire"/> の合図で
/// 構え → 振りかぶり → 切りつけ → 構えへ戻る、を <see cref="StrikeTimeline"/> の経路で出す。体はバネで目標を追う。
/// </summary>
public sealed class PoseStrikeControl(WeaponKind weapon, StrikePoseSet poses) : IStrikeAttacker
{
    private readonly StrikeMeter _meter = new(weapon);
    private float _t = -1f;
    private bool _finished;
    private int _fireRequests;
    private float _settled;

    /// <summary>立つ間合いの近く（この幅 [m] の内）に居続けた時間がこれだけ [s] たまれば、止まったとして合図を受ける。</summary>
    private const float SettleSeconds = 0.6f;

    private const float SettleBand = 0.2f;

    /// <summary>立つ間合いからのずれがこの幅 [m] の内なら歩かない（足の置き直しで前後に行き来しない）。</summary>
    private const float WalkDeadZone = 0.1f;

    /// <summary>相手の胸までの水平の距離の既定 [m]（<see cref="Standoff"/> はここからの差）。</summary>
    public const float DefaultStandDistance = 1.2f;

    /// <summary>切りつけの振りの時間 [s]。</summary>
    public float StrikeSeconds { get; set; } = StrikeTimeline.DefaultStrikeSeconds;

    /// <inheritdoc />
    public StrikeMeter Meter => _meter;

    /// <inheritdoc />
    public bool Idle => _t < 0f && Volatile.Read(ref _fireRequests) == 0 && _settled >= SettleSeconds;

    /// <inheritdoc />
    public float TargetTipSpeed { get; set; }

    /// <inheritdoc />
    public float Standoff { get; set; }

    /// <inheritdoc />
    public bool SupportsStandoff => true;

    /// <inheritdoc />
    public void Bind(BoxingGame game, Fighter self, Fighter victim) => _meter.Bind(game, self, victim);

    /// <inheritdoc />
    public void Fire() => Interlocked.Increment(ref _fireRequests);

    /// <inheritdoc />
    public FighterCommand Read(in FighterSense sense, float dt)
    {
        if (_t < 0f && _settled >= SettleSeconds && Volatile.Read(ref _fireRequests) > 0)
        {
            Interlocked.Decrement(ref _fireRequests);
            _t = 0f;
            _settled = 0f;
            _finished = false;
        }

        var toward = sense.OpponentChest - sense.Self.Origin;
        toward.Y = 0f;
        var face = toward.LengthSquared() > 1e-6f ? Vector3.Normalize(toward) : sense.Self.Forward;
        MotionFrame frame;
        var move = Vector3.Zero;
        if (_t >= 0f)
        {
            _t += dt;
            frame = StrikeTimeline.Frame(poses, StrikeSeconds, _t, SwordForms.KatanaSpacing);
            if (!_finished && _t >= StrikeTimeline.MeasureEnd(StrikeSeconds))
            {
                _finished = true;
                _meter.Finish();
            }

            if (_t >= StrikeTimeline.Total(StrikeSeconds)) { _t = -1f; }
        }
        else
        {
            frame = poses.Guard.Frame(SwordForms.KatanaSpacing);
            var gap = MathF.Sqrt(toward.LengthSquared()) - (DefaultStandDistance + Standoff);
            move = MathF.Abs(gap) < WalkDeadZone ? Vector3.Zero : face * Math.Clamp(gap * 3f, -1f, 1f); // 立つ間合いへ歩いて止まる
            _settled = MathF.Abs(gap) < SettleBand ? _settled + dt : 0f;
        }

        return MotionImitation.ToCommand(frame, sense, face, 0f, 1f, 0.5f, move) with { Stance = SwordForms.KatanaFeet };
    }

    /// <inheritdoc />
    public void Observe()
    {
        _meter.Watch();
        if (_t >= StrikeTimeline.StrikeStart && _t <= StrikeTimeline.MeasureEnd(StrikeSeconds)) { _meter.Sample(); }
    }
}
