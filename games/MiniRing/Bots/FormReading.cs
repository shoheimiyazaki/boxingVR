using System.Numerics;
using MiniRing.Motion;

namespace MiniRing.Bots;

/// <summary>相手がどの型の、どの時刻にいるか（型の時計 [s] と、時計の進む速さ [型の秒 / 秒]）。</summary>
/// <param name="Motion">型の目標の経路。</param>
/// <param name="Time">型の時計の今の時刻 [s]。</param>
/// <param name="Rate">型の時計が 1 秒に進む量。</param>
public readonly record struct FormCue(SwordMotion Motion, float Time, float Rate);

/// <summary>
/// 型の続きから読む来る刃: 相手の体（肩の中心・向き）に型の目標の経路を当て、先の時刻の握りと先の位置を出す。体は目標をバネで追うので、
/// 今の実際の刃と型の今の目標のずれは、<see cref="Settle"/> の時定数で縮むと見る（§1.1 の体の追い方と同じ見方。相手の内部の状態は使わない）。
/// </summary>
/// <param name="Cue">型と時刻。</param>
/// <param name="Origin">相手の肩の中心（今）。</param>
/// <param name="Forward">相手の向き（水平の単位ベクトル）。</param>
/// <param name="Reach">相手の腕の長さ [m]。</param>
/// <param name="Length">刃の握りから先までの長さ [m]。</param>
/// <param name="HiltError">今の握り − 型の今の握り。</param>
/// <param name="TipError">今の先 − 型の今の先。</param>
/// <param name="Drift">相手の胴の速度 [m/s]。</param>
public readonly record struct FormForecast(FormCue Cue, Vector3 Origin, Vector3 Forward, float Reach, float Length, Vector3 HiltError, Vector3 TipError, Vector3 Drift)
{
    /// <summary>目標が実際の刃に出るまでの遅れ [s]。<see cref="Settle"/> と合わせて、試合の記録（konrad・edgar の技の 8 千歩）から当てはめた: 0.4 s 先の刃先の誤差の中央値 0.14 m（今の速度のまま延ばすと 1.15 m）。</summary>
    public const float Lag = 0.033f;

    /// <summary>残りのずれが縮む時定数 [s]。</summary>
    public const float Settle = 0.12f;

    /// <summary>相手の両肩の中心（型の座標の原点。見えなければ胸）。</summary>
    public static Vector3 OriginOf(in FighterSense sense) =>
        sense.OpponentBody.Pelvis == default ? sense.OpponentChest : (sense.OpponentBody.LeftShoulder + sense.OpponentBody.RightShoulder) * 0.5f;

    /// <summary>今の見えている刃から、型 <paramref name="cue"/> の続きの読みを作る。</summary>
    public static FormForecast From(FormCue cue, in WeaponLine line, Vector3 origin, Vector3 forward, float reach)
    {
        var bare = new FormForecast(cue, origin, forward, reach, line.Length, default, default, line.BodyVelocity);
        return bare with { HiltError = line.Hilt - bare.Target(0f, 0f), TipError = line.Tip - bare.Target(1f, 0f) };
    }

    /// <summary>線の上の点（0 = 握り、1 = 先）の <paramref name="tau"/> 秒後の位置。</summary>
    public Vector3 At(float s, float tau) => Target(s, tau) + (Vector3.Lerp(HiltError, TipError, s) * MathF.Exp(-tau / Settle));

    /// <summary>線の上の点の <paramref name="tau"/> 秒後の速度（位置の差から）。</summary>
    public Vector3 VelocityAt(float s, float tau)
    {
        const float h = 1f / 120f;
        return (At(s, tau + h) - At(s, tau)) / h;
    }

    private Vector3 Target(float s, float tau)
    {
        var frame = Cue.Motion.Sample(MathF.Max(0f, Cue.Time + (Cue.Rate * (tau - Lag))));
        var blade = frame.Blade.LengthSquared() > 1e-10f ? Vector3.Normalize(frame.Blade) : Vector3.UnitZ;
        var local = (frame.Right * Reach) + (blade * (Length * s));
        var left = Vector3.Cross(Vector3.UnitY, Forward);
        return Origin + (Drift * tau) + (left * local.X) + (Vector3.UnitY * local.Y) + (Forward * local.Z);
    }
}
