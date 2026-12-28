using System.Numerics;
using MiniRing.Bots;

namespace MiniRing;

/// <summary>
/// マウスの座標から上半身（頭のずれ）の目標を作る（2026-12-28、ユーザーの指定: コマンド入力と座標入力の中間）。
/// 座標は自由に動くが、線形ではない:
/// <list type="number">
/// <item>向きは、体が動ける 8 方向（横・斜め下・真下・後ろ…）へなめらかに吸い寄せる（<see cref="Funnel"/>）。</item>
/// <item>頭の行き先は守りの表（<see cref="DefenseBook"/>）のスリップ・ダッキング・スウェーの頭の経路を通る面（<see cref="Head"/>）。中心の近くほど少しの動きで大きく動く。</item>
/// <item>来る拳の線の近くを通ろうとすると、動かしている量に応じて線の外へ押し出す（<see cref="Guide"/>）。動かしていなければ何もしない（勝手には避けない）。</item>
/// </list>
/// どれも目標を作るだけで、体はいつもどおりバネで追う（CLAUDE.md §1.1）。
/// </summary>
public static class LeanAssist
{
    /// <summary>座標が中心へ戻る時定数 [s]。深い姿勢は体が保てないので、動かし続けなければ構えへ戻る。</summary>
    public const float ReturnSeconds = 1.0f;

    /// <summary>8 方向への吸い寄せの強さ（0 = 線形、1 に近いほど方向キーに近い）。1 未満なら向きの順は入れ替わらない。</summary>
    public const float FunnelGain = 0.6f;

    /// <summary>拳の線から頭の中心を離したい距離 [腕の長さ]（頭と拳の半径 + 少しの余り）。</summary>
    public const float SafeRadius = 0.42f;

    /// <summary>拳の線を読む先の長さ [s] と、拳とみなす速さ [腕の長さ/s]。</summary>
    public const float Horizon = 0.5f;
    public const float FistSpeed = 1.5f;

    /// <summary>これより傾けていれば、打つ技を姿勢から選ぶ（沈めばボディ、横ならフック）。</summary>
    public const float PostureShare = 0.4f;

    /// <summary>マウスの動き（<paramref name="move"/>: 右・上が正、1 で端）を足して、中心へ戻した座標（長さ 1 以下）。</summary>
    public static Vector2 Advance(Vector2 lean, Vector2 move, float dt)
    {
        var next = lean + move;
        var length = next.Length();
        next = length > 1f ? next / length : next;
        return next * MathF.Exp(-MathF.Max(0f, dt) / ReturnSeconds);
    }

    /// <summary>向きを 45° ごとの方向へなめらかに寄せる（長さは変えない）。</summary>
    public static Vector2 Funnel(Vector2 lean)
    {
        var length = lean.Length();
        if (length < 1e-4f) { return Vector2.Zero; }
        var angle = MathF.Atan2(lean.Y, lean.X);
        angle -= FunnelGain * MathF.Sin(8f * angle) / 8f;
        return new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * length;
    }

    /// <summary>
    /// 沈む・反る・横の量（それぞれ 0〜1、横は右が正）。マウスを下 = 沈む、上 = 反る。後ろへ歩きながら（<paramref name="retreat"/> 0〜1）の下は、その割合だけ反る方へ移る。
    /// </summary>
    public static (float Side, float Down, float Back) Shares(Vector2 lean, float retreat)
    {
        var v = Funnel(lean);
        static float Ease(float x) => 1f - ((1f - x) * (1f - x));
        var down = Ease(MathF.Min(1f, MathF.Max(0f, -v.Y)));
        var back = Ease(MathF.Min(1f, MathF.Max(0f, v.Y)));
        var turned = down * Math.Clamp(retreat, 0f, 1f);
        return (MathF.Sign(v.X) * Ease(MathF.Min(1f, MathF.Abs(v.X))), down - turned, MathF.Min(1f, back + turned));
    }

    /// <summary>頭のずれ（体フレーム、腕の長さ = 1。+X は左）。深さと横は操作の倍率（<see cref="IntentTuning.DropDepth"/>・<see cref="IntentTuning.SlipReach"/>）と守りの表から。</summary>
    public static Vector3 Head(Vector2 lean, float retreat, DefenseBook book, IntentTuning tuning)
    {
        ArgumentNullException.ThrowIfNull(book);
        ArgumentNullException.ThrowIfNull(tuning);
        var (side, down, back) = Shares(lean, retreat);
        var (slip, duck, sway) = (book.Of(Defense.Slip), book.Of(Defense.Duck), book.Of(Defense.Sway));
        var across = MathF.Abs(side);
        var drop = MathF.Min(MathF.Min(slip.HeadY * across, duck.HeadY * down), sway.HeadY * back);
        var forward = ((slip.HeadZ * across) + (duck.HeadZ * down)) / MathF.Max(1f, across + down);
        return new Vector3(-side * slip.HeadX * tuning.SlipReach, drop * tuning.DropDepth, (forward * (1f - back)) + (sway.HeadZ * back));
    }

    /// <summary>
    /// 来る拳の線から頭を外へ導く: 頭の行き先が線の <see cref="SafeRadius"/> の内なら、線に直角な向き（もう外れている側と、動かしている向きの混ぜ）へ、足りない分だけ押す。
    /// 押す量は動かしている量 <paramref name="effort"/> と、拳の近さに比例する。
    /// </summary>
    /// <param name="offset">頭のずれ（体フレーム、腕の長さ = 1）。</param>
    /// <param name="effort">動かしている量（座標の長さ 0〜1）。</param>
    /// <param name="sense">自分の見え方。</param>
    public static Vector3 Guide(Vector3 offset, float effort, in FighterSense sense)
    {
        var reach = sense.ArmReach;
        if (effort <= 0f || reach <= 0f || sense.SelfHead == default || !sense.OpponentAlive) { return offset; }
        // 頭の今の位置でなく、構えの頭からの行き先で見る（今の頭はもう動いた後のことがある）。
        var home = new Vector3(0f, sense.Self.WorldToLocal(sense.SelfHead).Y / reach, 0f);
        home.Y = MathF.Max(home.Y, 0.3f);
        var wanted = offset;
        foreach (var fist in new[] { sense.OpponentLeft, sense.OpponentRight })
        {
            var velocity = sense.Self.InverseRotate(fist.Velocity - sense.OpponentVelocity) / reach;
            var speed = velocity.Length();
            if (fist.Position == default || speed < FistSpeed) { continue; }
            var along = velocity / speed;
            var from = sense.Self.WorldToLocal(fist.Position) / reach;
            var to = home + wanted - from;
            var time = Vector3.Dot(to, along) / speed;
            if (time <= 0f || time >= Horizon) { continue; }
            var off = to - (along * Vector3.Dot(to, along));
            var gap = off.Length();
            if (gap >= SafeRadius) { continue; }
            var pull = offset - (along * Vector3.Dot(offset, along));
            var direction = (gap > 1e-4f ? off / SafeRadius : Vector3.Zero) + (pull.LengthSquared() > 1e-6f ? Vector3.Normalize(pull) * (1f - (gap / SafeRadius)) : Vector3.Zero);
            direction.Y = MathF.Min(direction.Y, 0f); // 上へは伸び上がれない
            if (direction.LengthSquared() < 1e-6f) { continue; }
            var near = 1f - (time / Horizon);
            wanted += Vector3.Normalize(direction) * ((SafeRadius - gap) * MathF.Min(1f, effort) * MathF.Min(1f, 2f * near));
        }

        return wanted;
    }
}
