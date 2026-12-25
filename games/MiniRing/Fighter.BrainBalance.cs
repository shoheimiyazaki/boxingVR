using System.Numerics;

namespace MiniRing;

/// <summary>
/// 脳の働きと、釣り合いを保つ仕組み・見えのつながり（2026-12-23、体の版 163。<see cref="FighterTuning.BrainSway"/> などが 0 なら切）。
/// <list type="bullet">
/// <item>脳の働きの不足（<see cref="BrainDeficit"/> = 1 − 意識）が、体を支える力ではなく<b>自分の体の感じ方</b>を狂わせる: 感じる鉛直が
/// ゆっくりさまよい（<see cref="BodySense"/> の重心のずれ = 重心の高さ × tan 誤差）、重心の速さを遅れて感じる。</item>
/// <item>釣り合いの制御（傾きの目標・支えの上へ体を運ぶ・足の踏み出し）は、この<b>感じた</b>重心で働く。支えが出せる力（<c>BalanceOf</c>・<c>LimitToSupport</c>）は本当の重心のまま。
/// だから、正しいつもりで間違った向きへ体を運び、本当の捕捉点が足の外へ出て、踏み直す・間に合わなければ倒れる。よろける動きは書いていない。</item>
/// <item>重心のずれは高さに比例するので、腰を落とすほど小さい。ずれが足の裏に収まる高さ（<see cref="SteadyReach"/>）までしか腰を上げていられない。</item>
/// <item>ずれたまま流れるのではない: 足の裏は本当の荷重の位置を感じるので、本当の捕捉点が足の縁へ寄るほど（<see cref="FootAlarm"/>）、反応の遅れの後に
/// 感じ方のずれを直し（遅れているので戻しすぎる）、その間は体に力を入れ直す（<see cref="Striving"/> → <see cref="Tone"/>: 脚・胴・ガードが同じ張りから出る）。</item>
/// </list>
/// 決定的: 揺れは、働きが落ち始めた歩の頭の位置から決まる数列（種なしの乱数は使わない）。
/// </summary>
public sealed partial class Fighter
{
    private int _swaySalt;
    private int _swayIndex;
    private Vector2 _swayDrive;
    private Vector2 _sway; // 分散およそ 1 の、ゆっくりさまよう 2 軸の揺れ（ワールドの水平）
    private Vector2 _sensedComVelocity;
    private Vector2 _righted; // 足の裏の感覚で直した、感じる鉛直の誤差
    private readonly (Vector2 Error, float Alarm)[] _felt = new (Vector2, float)[NoticeSteps]; // 気づくまでの遅れの分の、感じた誤差と崩れかけの度合い（輪）
    private int _feltIndex;
    private bool _feltAny; // _felt に 0 でない値が入りうる（意識のはっきりした体で、空の輪を毎歩消さない）
    private const int NoticeSteps = 240;

    /// <summary>
    /// 足だけで釣り合いを取っている度合い（0 = 倒れている・手と膝を着いて起き上がる途中、1 = 立っている）。床に手と膝を着いた体は床が支えの向きを教えるので、
    /// 感じ方の狂い・腰落ち・立て直しの鈍りは掛からず、立ち上がってから <see cref="FighterTuning.BrainBraceSeconds"/> で戻ってくる。
    /// </summary>
    internal float OnFeet { get; private set; } = 1f;

    /// <summary>崩れかけに気づいて踏ん張っている度合い（0..1）。</summary>
    internal float Striving { get; private set; }

    /// <summary>脳の働きの不足（0 = はっきりしている、1 = 意識が無い）。</summary>
    public float BrainDeficit => 1f - Consciousness;

    /// <summary>感じる鉛直の、本当の鉛直からの傾き [rad]（水平のワールド XZ の向き。切・はっきりしているときは 0）。</summary>
    internal Vector2 VerticalError { get; private set; }

    private bool UsesBrainBalance => _tuning.BrainSway > 0f || _tuning.BrainBalanceLag > 0f;

    /// <summary>
    /// 本人の見える度合い（ボットの読みの遅れ・ぶれへ渡す。<see cref="VisionPerception"/>）: 目と脳の酸素で決まる <see cref="Vision"/> から、
    /// 脳しんとうの分（<see cref="FighterTuning.BrainSightLoss"/>）を引く。相手から見える目の傷（<see cref="Vision"/>）には混ぜない。
    /// </summary>
    public VisionState Sight
    {
        get
        {
            var eyes = Vision;
            if (_tuning.BrainSightLoss <= 0f || Concussion <= 0f)
            {
                return eyes;
            }

            var awake = Math.Clamp(1f - (_tuning.BrainSightLoss * Concussion), 0f, 1f);
            return new VisionState(eyes.Left * awake, eyes.Right * awake);
        }
    }

    /// <summary>
    /// 感じる鉛直の誤差のもとで立っていられる腰の高さ（立つ高さに対する割合）: 重心のずれ 2σ = 2 × 高さ × tan(揺れの大きさ) が、足の裏の長さの半分に収まる高さ。
    /// 収まる間は 1（まっすぐ立つ）。崩れかけていない間は <see cref="FighterTuning.BrainSteadySag"/> の分だけ腰を落とし、崩れかけるとこの高さまで沈む。
    /// </summary>
    internal float SteadyReach
    {
        get
        {
            var sigma = _tuning.BrainSway * BrainDeficit;
            if (sigma <= 0f)
            {
                return 1f;
            }

            var half = HalfExtents.Foot.Z + FootGeometry.ToeHalf(HalfExtents.Foot).Z;
            var low = Math.Clamp(half * _tuning.BrainStanceShare / (2f * _standHeight * MathF.Tan(MathF.Min(sigma, 1f))), 0f, 1f);
            return 1f - ((1f - low) * Lerp(_tuning.BrainSteadySag, 1f, Striving) * OnFeet);
        }
    }

    /// <summary>
    /// 支えの外へ出た捕捉点を取り戻せる距離（<see cref="FighterTuning.SupportRecovery"/>: 一歩・腰の使い方で取り戻す）に、脳の働きの不足で残る割合。
    /// とっさの立て直し（姿勢の反射）が鈍るほど、同じだけ体が流れても支えの近道が弱く、よろけが転倒になる。切・はっきりしているときは 1。
    /// </summary>
    internal float RecoveryShare => _tuning.BrainRecoveryLoss > 0f ? MathF.Max(0f, 1f - (_tuning.BrainRecoveryLoss * BrainDeficit * OnFeet)) : 1f;

    /// <summary>揺れと、遅れて感じる重心の速さを 1 歩進める（<see cref="TickCondition"/> から）。</summary>
    private void UpdateBrainBalance(float dt)
    {
        if (!UsesBrainBalance)
        {
            return;
        }

        OnFeet = State == FighterState.Standing ? OnFeet + ((1f - OnFeet) * MathF.Min(1f, dt / MathF.Max(0.01f, _tuning.BrainBraceSeconds))) : 0f;
        var deficit = BrainDeficit;
        var velocity = CenterOfMassVelocity;
        var actual = new Vector2(velocity.X, velocity.Z);
        if (deficit <= 0f || IsDead)
        {
            _swaySalt = 0;
            _swayDrive = _sway = _righted = VerticalError = Vector2.Zero;
            Striving = 0f;
            if (_feltAny)
            {
                Array.Clear(_felt);
                _feltAny = false;
            }

            _sensedComVelocity = actual;
            return;
        }

        if (_swaySalt == 0)
        {
            _swaySalt = (BitConverter.SingleToInt32Bits(HeadPosition.X) ^ (BitConverter.SingleToInt32Bits(HeadPosition.Z) * 31)) | 1;
            _swayIndex = 0;
        }

        // 平均へ戻る乱歩（オルンシュタイン・ウーレンベック）を、同じ時定数でもう一度ならす（分散が半分になるので √2 を掛ける）: 感じ方がゆっくりずれ、跳ねない。
        var tau = MathF.Max(0.01f, _tuning.BrainSwaySeconds);
        var kick = MathF.Sqrt(2f * dt / tau) * MathF.Sqrt(12f); // 一様乱数（分散 1/12）を分散 1 に
        var noise = new Vector2(Hash01(_swayIndex, _swaySalt) - 0.5f, Hash01(_swayIndex, _swaySalt ^ 0x5bd1e995) - 0.5f);
        _swayIndex++;
        _swayDrive += (-_swayDrive * (dt / tau)) + (noise * kick);
        _sway += (_swayDrive - _sway) * (dt / tau);
        var bias = _sway * (MathF.Sqrt(2f) * _tuning.BrainSway * deficit);
        NoticeAndRight(bias, deficit, dt);
        VerticalError = (bias - _righted) * OnFeet;

        var lag = _tuning.BrainBalanceLag * deficit * OnFeet;
        _sensedComVelocity = Vector2.Lerp(_sensedComVelocity, actual, dt / (lag + dt));
    }

    /// <summary>
    /// 崩れかけに気づいて直す: 反応の遅れだけ前に感じた誤差を、そのときの崩れかけの度合いに比例した速さで直す（遅れのある負帰還なので、強いほど戻しすぎる）。
    /// 落ち着けば直した分は感じる鉛直の揺れと同じ時定数で忘れ、また流れ始める。
    /// </summary>
    private void NoticeAndRight(Vector2 bias, float deficit, float dt)
    {
        if (_tuning.BrainRighting <= 0f && _tuning.BrainBrace <= 0f && _tuning.BrainSteadySag >= 1f)
        {
            return;
        }

        var steps = Math.Clamp((int)MathF.Round((_tuning.BrainReactionSeconds + (_tuning.BrainBalanceLag * deficit)) / dt), 1, NoticeSteps - 1);
        var noticed = _felt[(_feltIndex + NoticeSteps - steps) % NoticeSteps];
        _righted += ((noticed.Error * (_tuning.BrainRighting * noticed.Alarm)) - (_righted / MathF.Max(0.01f, _tuning.BrainSwaySeconds))) * dt;
        _felt[_feltIndex] = (bias - _righted, FootAlarm());
        _feltAny = true;
        _feltIndex = (_feltIndex + 1) % NoticeSteps;
        var tau = noticed.Alarm > Striving ? 0.05f : _tuning.BrainBraceSeconds;
        Striving += (noticed.Alarm - Striving) * MathF.Min(1f, dt / tau);
    }

    /// <summary>足の裏が感じる崩れかけ: 本当の捕捉点が、支えの縁から足の幅の半分より内なら 0、縁で 1 へ連続に上がる。立っていなければ 0。</summary>
    private float FootAlarm()
    {
        if (State != FighterState.Standing || !_regionFresh || _region.IsEmpty)
        {
            return 0f;
        }

        var com = CenterOfMass;
        var velocity = CenterOfMassVelocity;
        var omega = MathF.Sqrt(-_world.Gravity.Y / MathF.Max(0.141f, com.Y - (PelvisPosition.Y - _hoverHeight)));
        var capture = new Vector2(com.X + (velocity.X / omega), com.Z + (velocity.Z / omega));
        return Math.Clamp(1f + (_region.SignedDistance(capture) / MathF.Max(1e-3f, HalfExtents.Foot.X)), 0f, 1f);
    }

    /// <summary>踏ん張りで取り戻した張り: 意識がある（<see cref="FighterTuning.KnockoutConsciousness"/> より上の）分だけ、抜けた張りの一部を戻す。途切れた体は踏ん張れない。</summary>
    private float Rallied(float tone)
    {
        if (Striving <= 0f || _tuning.BrainBrace <= 0f || State != FighterState.Standing)
        {
            return tone;
        }

        var awake = Math.Clamp((Consciousness - _tuning.KnockoutConsciousness) / MathF.Max(1e-3f, _tuning.FullToneConsciousness - _tuning.KnockoutConsciousness) * 3f, 0f, 1f);
        return tone + ((1f - tone) * _tuning.BrainBrace * Striving * awake);
    }

    /// <summary>感じている重心の位置のずれ [m]（水平）: 床からの高さ <paramref name="height"/> × tan 鉛直の誤差。</summary>
    private Vector3 SensedShift(float height)
    {
        var limit = _tuning.MaxLeanRadians;
        return new Vector3(MathF.Tan(Math.Clamp(VerticalError.X, -limit, limit)), 0f, MathF.Tan(Math.Clamp(VerticalError.Y, -limit, limit))) * MathF.Max(0f, height);
    }

    /// <summary>釣り合いの制御が使う、感じている重心とその速さ。切なら本当の値そのもの。</summary>
    private (Vector3 Position, Vector3 Velocity) SensedCenter(float groundY)
    {
        var com = CenterOfMass;
        var velocity = CenterOfMassVelocity;
        return UsesBrainBalance && BrainDeficit > 0f && OnFeet > 0f // 床にいる間は、本当の値そのもの（感じ方は狂わない）
            ? (com + SensedShift(com.Y - groundY), new Vector3(_sensedComVelocity.X, velocity.Y, _sensedComVelocity.Y))
            : (com, velocity);
    }

    /// <summary>感じる鉛直に合わせて体の軸を立てたときの、本当の傾き（向きの座標系の前傾・横の傾き [rad]、<see cref="BalanceLean"/> と同じ向き）: 誤差の逆。</summary>
    private (float Pitch, float Roll) MisjudgedLean()
    {
        var local = Vector3.Transform(new Vector3(-VerticalError.X, 0f, -VerticalError.Y), Quaternion.CreateFromAxisAngle(Vector3.UnitY, -_facingYaw));
        return (local.Z, -local.X);
    }
}
