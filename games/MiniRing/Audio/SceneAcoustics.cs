using System.Numerics;

namespace MiniRing.Audio;

/// <summary>
/// 会場の響き（音だけ。<c>Venues/Looks/&lt;id&gt;.json</c> の <c>Acoustics</c>）: 音の返る空間を 1 つの箱とみなした、真ん中 <see cref="Center"/> と大きさ <see cref="Size"/> [m]（基準点から、Y は上）、
/// 面の平均の吸音率 <see cref="Absorption"/>（開いた面は 1。四方の抜けた床なら 0.8〜0.9、コンクリートの部屋で 0.05〜0.2）。
/// </summary>
public sealed record StageAcoustics
{
    public float[] Center { get; init; } = [0f, 2f, 0f];
    public float[] Size { get; init; } = [10f, 4f, 10f];
    public float Absorption { get; init; } = 0.85f;

    internal bool IsValid => Center is { Length: 3 } && Size is { Length: 3 } && Center.All(float.IsFinite) && Size.All(s => s is >= 1f and <= 200f) && Absorption is >= 0.02f and <= 1f;

    private float Volume => Size[0] * Size[1] * Size[2];
    private float Surface => 2f * ((Size[0] * Size[1]) + (Size[1] * Size[2]) + (Size[2] * Size[0]));

    /// <summary>残響の長さ [s]（60 dB 落ちるまで。Sabine の式 0.161 V / (S α)）。</summary>
    public float ReverbSeconds => 0.161f * Volume / (Surface * Absorption);

    /// <summary>残響の圧の、1 m の直接の音に対する比: √(16π / R)、R = S α / (1 − α)（部屋の定数）。</summary>
    public float ReverbLevel => MathF.Sqrt(16f * MathF.PI * (1f - Absorption) / (Surface * Absorption));
}

/// <summary>
/// 音の置き場所: 音源と耳（どちらも会場の基準点から [m]）、左右 −1〜1（右が正）、会場の響き（null = 返る面が無い）、画面の真ん中と見なす点（2 人の真ん中）。
/// </summary>
public readonly record struct SoundPlace(Vector3 Source, Vector3 Ear, float Pan, StageAcoustics? Room, Vector3 Middle = default)
{
    /// <summary>真ん中から横へこれだけ [m] 離れた音で、いちばん端（<see cref="MaxPan"/>。片耳だけにはしない）。</summary>
    private const float PanWidth = 5f;

    private const float MaxPan = 0.75f;

    /// <summary>見ているカメラ（VR は頭）の右の向き <paramref name="right"/> から左右を決める（ゼロなら真ん中）。</summary>
    public SoundPlace Seen(Vector3 right) => this with { Pan = Math.Clamp(Vector3.Dot(Source - Middle, right) / PanWidth, -1f, 1f) * MaxPan };

    public float Distance => Vector3.Distance(Source, Ear);

    /// <summary>直接の音の大きさ（<see cref="SceneAcoustics.Near"/> より内で 1、外は距離に反比例）。</summary>
    public float Gain => SceneAcoustics.Near / MathF.Max(SceneAcoustics.Near, Distance);
}

/// <summary>
/// 音を聞く側（試合の 1 歩ごと。値だけなので、音の仕事の糸へ渡せる）: 会場の基準点と 2 人の胸（ワールド [m]）、会場の響き、見ているカメラ（VR は頭）の右の向き。
/// </summary>
public readonly record struct SoundListener(Vector3 Origin, Vector3 Red, Vector3 Blue, StageAcoustics? Room, Vector3 Right)
{
    public static SoundListener Of(BoxingGame game, Vector3 right = default)
    {
        ArgumentNullException.ThrowIfNull(game);
        var room = game.Venue is { } venue ? Venues.StagingCatalog.For(venue.Id)?.Acoustics : null;
        return new(game.Ring.SurfaceCenter, game.Player.ChestPosition, game.Cpu.ChestPosition, room, right);
    }

    /// <summary>ワールドの <paramref name="point"/> で鳴った音の置き場所。耳は近いほうの選手（危ない目にあう側）の胸。</summary>
    public SoundPlace Place(Vector3 point)
    {
        var ear = Vector3.DistanceSquared(point, Red) <= Vector3.DistanceSquared(point, Blue) ? Red : Blue;
        return new SoundPlace(point - Origin, ear - Origin, 0f, Room, ((Red + Blue) / 2f) - Origin).Seen(Right);
    }
}

/// <summary>
/// 背景の音（会場の物）を場所に置く。戦いの音は耳元で鳴る主役のまま（部屋の返り <see cref="Answer"/> だけを背景の側に足す）、背景は距離で小さく・部屋の返りを付けて奥へ置くので、2 つが 1 つに混ざらない。
/// <list type="bullet">
/// <item><b>直接の音</b>: 耳 = 近いほうの選手の胸。球面に広がる音の圧は距離に反比例する。離れた所の小さい瓦礫は、危なくないうえに小さく鳴る。</item>
/// <item><b>初めの返り</b>: 箱の 6 面に映した音源（鏡像法、1 回の反射）。</item>
/// <item><b>残響</b>: 長さは Sabine の式、大きさは部屋の定数から。</item>
/// </list>
/// 遠さを高域の削りで作らない（空気が 10 m で吸うのは 4 kHz で 0.5 dB に満たない。こもるだけで遠くならない）。
/// </summary>
public static class SceneAcoustics
{
    /// <summary>この距離 [m] より内の音は弱めない（腕の届く所 = 当たる所）。</summary>
    public const float Near = 1.5f;

    /// <summary>背景の音の全体の大きさ（戦いの音 1 に対して）。</summary>
    public const float Level = 0.6f;

    private const float SpeedOfSound = 343f;

    /// <summary>カメラの右の向き（行の側に点を置く行列: 画面の横の座標が増える向き）。</summary>
    public static Vector3 RightOf(Matrix4x4 viewProjection)
    {
        var right = new Vector3(viewProjection.M11, viewProjection.M21, viewProjection.M31);
        return right.LengthSquared() > 1e-12f ? Vector3.Normalize(right) : Vector3.Zero;
    }

    /// <summary>部屋の返りに入れる低い側の端 [Hz]。これより低い響きは、次の打撃の芯（100 Hz 前後）に重なって濁るので返さない。</summary>
    private const float AnswerFloor = 200f;

    /// <summary>直接の音とこれより近い返り [s] は分けて鳴らさない（同じ面の上の音源。足すと櫛の歯の色が付くだけ）。</summary>
    private const float Fused = 0.003f;

    /// <summary>残響の始まり [s]。</summary>
    private const float LateStart = 0.02f;

    /// <summary>残響の 1 回り（20〜47 ms）で高い所を削る平らしの係数: 4 kHz より上だけが目に見えて早く消える（空気と面の吸音）。小さすぎると 1 kHz まで早く消え、残響が式の長さより短くなる。</summary>
    private const float Air = 0.8f;

    /// <summary>残響の遅れの線の長さ [標本]（互いに素。長さが揃うと音程が聞こえる）。</summary>
    private static readonly int[] Lines = [887, 1051, 1201, 1361, 1511, 1693, 1877, 2053];

    /// <summary>モノラルの 16-bit PCM を <paramref name="place"/> に置いた、左右交互の 16-bit PCM。<paramref name="level"/> は全体の大きさ。</summary>
    public static byte[] Render(byte[] mono, in SoundPlace place, float level = Level) => Render(mono, place, level, level);

    /// <summary>耳元で鳴る打撃への部屋の返りだけ（直接の音は別に鳴らす）。大きさは部屋の式どおり（打撃の間は <see cref="BackgroundDuck"/> が下げる）。返る面の無い所では null。</summary>
    public static byte[]? Answer(byte[] mono, in SoundPlace place) => place.Room is null ? null : Render(mono, place, 0f, 1f);

    private static byte[] Render(byte[] mono, in SoundPlace place, float direct, float level)
    {
        ArgumentNullException.ThrowIfNull(mono);
        const int Rate = HitSound.SampleRate;
        var room = place.Room;
        var tail = room is null ? 0f : MathF.Min(2f, room.ReverbSeconds) + LateStart;
        var input = new float[mono.Length / 2];
        for (var i = 0; i < input.Length; i++)
        {
            input[i] = BitConverter.ToInt16(mono, 2 * i) / 32768f;
        }

        var frames = input.Length + (int)((tail + 0.05f) * Rate);
        var (left, right) = (new float[frames], new float[frames]);
        if (direct > 0f)
        {
            Add(input, left, right, 0, direct * place.Gain, place.Pan, 1f);
        }

        if (room is not null)
        {
            var (low, floor) = (0f, 1f - MathF.Exp(-2f * MathF.PI * AnswerFloor / Rate));
            for (var i = 0; i < input.Length; i++)
            {
                low += floor * (input[i] - low);
                input[i] -= low;
            }

            var bounce = MathF.Sqrt(1f - room.Absorption);
            for (var face = 0; face < 6; face++)
            {
                var image = place.Source;
                var (axis, side) = (face / 2, face % 2 == 0 ? -0.5f : 0.5f);
                image[axis] = (2f * (room.Center[axis] + (side * room.Size[axis]))) - image[axis];
                var way = Vector3.Distance(image, place.Ear);
                var late = (way - place.Distance) / SpeedOfSound;
                if (late > Fused && late < 0.2f)
                {
                    // 返りの向き: 横の壁は左右に開き、床・天井は音源と同じ。粗い面なので高い所が散る。
                    Add(input, left, right, (int)(late * Rate), level * bounce * Near / MathF.Max(Near, way), axis == 1 ? place.Pan : Math.Clamp(place.Pan + (side * 0.8f), -1f, 1f), 0.4f);
                }
            }

            // 離れるほど残響も減る（Barron の式: 残響のうち、直接の音より先に消えた分）。
            var fade = MathF.Exp(-6.91f * place.Distance / (SpeedOfSound * room.ReverbSeconds));
            AddReverb(input, left, right, (int)(LateStart * Rate), room.ReverbSeconds, level * Near * room.ReverbLevel * fade);
        }

        var pcm = new byte[frames * 4];
        for (var i = 0; i < frames; i++)
        {
            BitConverter.TryWriteBytes(pcm.AsSpan(4 * i, 2), (short)(MathF.Tanh(left[i]) * 32767f));
            BitConverter.TryWriteBytes(pcm.AsSpan((4 * i) + 2, 2), (short)(MathF.Tanh(right[i]) * 32767f));
        }

        return pcm;
    }

    /// <summary>左右へ、力の和が一定になるように分けて足す（真ん中は左右とも 1 倍）。<paramref name="open"/> は高域の通り（1 = そのまま）。</summary>
    private static void Add(float[] input, float[] left, float[] right, int delay, float gain, float pan, float open)
    {
        var angle = (Math.Clamp(pan, -1f, 1f) + 1f) * MathF.PI / 4f;
        var (l, r) = (gain * MathF.Sqrt(2f) * MathF.Cos(angle), gain * MathF.Sqrt(2f) * MathF.Sin(angle));
        var held = 0f;
        for (var i = 0; i < input.Length && i + delay < left.Length; i++)
        {
            held += open * (input[i] - held);
            left[i + delay] += l * held;
            right[i + delay] += r * held;
        }
    }

    /// <summary>
    /// 残響: 遅れの線 8 本を互いに混ぜて回す（Householder の行列。エネルギーを増やさない）。1 回りの減りは残響の長さから。左右は別の線から取るので広がる。
    /// <paramref name="level"/> は、返りのエネルギーの合計の平方根。
    /// </summary>
    private static void AddReverb(float[] input, float[] left, float[] right, int delay, float seconds, float level)
    {
        var count = Lines.Length;
        var lines = new float[count][];
        var keep = new float[count];
        var (at, damp) = (new int[count], new float[count]);
        var energy = 0f;
        for (var k = 0; k < count; k++)
        {
            lines[k] = new float[Lines[k]];
            keep[k] = MathF.Pow(10f, -3f * Lines[k] / (HitSound.SampleRate * MathF.Max(0.05f, seconds)));
            energy += 1f / (1f - (keep[k] * keep[k])) / count;
        }

        var gain = level / MathF.Sqrt(0.5f * energy); // 左右それぞれ 4 本ずつ
        var scale = 1f / MathF.Sqrt(count);
        Span<float> outs = stackalloc float[8];
        for (var n = 0; n + delay < left.Length; n++)
        {
            var sum = 0f;
            for (var k = 0; k < count; k++)
            {
                outs[k] = lines[k][at[k]];
                sum += outs[k];
            }

            left[n + delay] += gain * scale * (outs[0] - outs[2] + outs[4] - outs[6]);
            right[n + delay] += gain * scale * (outs[1] - outs[3] + outs[5] - outs[7]);
            var fed = n < input.Length ? input[n] * scale : 0f;
            for (var k = 0; k < count; k++)
            {
                damp[k] += Air * ((keep[k] * (outs[k] - (2f / count * sum))) - damp[k]); // 高い所ほど早く消える
                lines[k][at[k]] = damp[k] + fed;
                at[k] = (at[k] + 1) % lines[k].Length;
            }
        }
    }
}

/// <summary>
/// 主役を立てる: 戦いの音が鳴った瞬間に背景の音を下げ、鳴り終わると戻す（ダッキング）。同じ帯域で重なっても、打撃が背景に埋もれない。音だけの状態。
/// </summary>
public sealed class BackgroundDuck
{
    /// <summary>いちばん強い打撃で背景を下げる割合（0.6 = −8 dB）。</summary>
    public const float Depth = 0.6f;

    /// <summary>下げたままにする長さ [s]（打撃音の芯）と、戻りの速さ [s]。</summary>
    private const float Hold = 0.08f;

    private const float Release = 0.22f;

    private float _amount;
    private float _held;

    /// <summary>今の背景の倍率。</summary>
    public float Gain => 1f - (Depth * _amount);

    /// <summary>戦いの音が鳴った（<paramref name="loudness"/> 0〜1）。</summary>
    public void Strike(float loudness)
    {
        loudness = Math.Clamp(loudness, 0f, 1f);
        if (loudness >= _amount)
        {
            (_amount, _held) = (loudness, Hold);
        }
    }

    public void Step(float dt)
    {
        var rest = MathF.Max(0f, dt - _held);
        _held = MathF.Max(0f, _held - dt);
        _amount *= MathF.Exp(-rest / Release);
    }
}
