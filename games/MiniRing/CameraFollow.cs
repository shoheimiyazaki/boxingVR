using System.Numerics;

namespace MiniRing;

/// <summary>
/// 追従カメラの純粋な計算（描画の側だけで使う。試合の計算には入らないので、決定性・記録には響かない）。
/// カメラはプレイヤーの後ろ（相手とプレイヤーを結ぶ線の外側）から、位置・向きとも減衰するバネでゆっくり追う。
/// </summary>
public static class CameraFollow
{
    /// <summary>追従の速さ [1/s]。大きいほど素早く追う（時定数 1/rate 秒）。ゆるく追う値。</summary>
    public const float DefaultRate = 3.2f;

    /// <summary>注視点を相手の側へ寄せる割合（0 = プレイヤー、1 = 相手）。二人が画面に入る。</summary>
    public const float OpponentShare = 0.3f;

    /// <summary>
    /// カメラ基準のキー（X = カメラの右、Y = カメラの奥）を、ワールドの水平面の方向（X = ワールド X、Y = ワールド Z）へ直す。
    /// <paramref name="yawRadians"/> は <c>OrbitCamera.YawRadians</c>（目から注視点への向きが +Z から回る角）。長さは 1 以下に保つ。
    /// </summary>
    public static Vector2 ToWorld(Vector2 keys, float yawRadians)
    {
        // カメラの奥（視線の水平成分）= −(sin yaw, cos yaw)。右 = 奥 × 上 = (cos yaw, −sin yaw)。
        var forward = new Vector2(-MathF.Sin(yawRadians), -MathF.Cos(yawRadians));
        var right = new Vector2(MathF.Cos(yawRadians), -MathF.Sin(yawRadians));
        var world = (right * keys.X) + (forward * keys.Y);
        return world.LengthSquared() > 1f ? Vector2.Normalize(world) : world;
    }

    /// <summary>プレイヤーの真後ろ（相手から見てプレイヤーの向こう側）にカメラを置く向き [rad]。二人が重なるときは <paramref name="fallback"/>。</summary>
    public static float BehindYaw(Vector3 player, Vector3 opponent, float fallback)
    {
        var away = new Vector2(player.X - opponent.X, player.Z - opponent.Z);
        return away.LengthSquared() < 1e-6f ? fallback : MathF.Atan2(away.X, away.Y);
    }

    /// <summary>
    /// 動画と同じ赤が左の横位置。開始時は二人の胸の中点を少し上から見る。位置・距離は物理の空間（<paramref name="ringScale"/> はドリルの場に対するリングの比で、
    /// 大きさは持たない）: 注視点は胸の 17 cm 下、目はそこから横へ 2.5 m・上へ 1.4 m（× 比）。
    /// </summary>
    public static (Vector3 Eye, Vector3 Target) MatchOpeningView(Vector3 redChest, Vector3 blueChest, float ringScale)
    {
        var mid = (redChest + blueChest) * 0.5f;
        var axis = (blueChest - redChest) with { Y = 0f };
        var side = axis.LengthSquared() > 1e-6f ? Vector3.Normalize(Vector3.Cross(axis, Vector3.UnitY)) : -Vector3.UnitX;
        var target = mid - new Vector3(0f, 0.169f, 0f);
        return (target + (side * 2.535f * ringScale) + (Vector3.UnitY * 1.408f * ringScale), target);
    }

    /// <summary>
    /// 横から映す 2.5D のカメラ（docs/plans/STAGES_PLAN.md §1.1、描画だけ）の向き: 会場の見る側 <paramref name="view"/>（会場から目への水平の向き）を基準に、
    /// 2 人を結ぶ線 <paramref name="axis"/> に直角な向きへ、最大 <paramref name="maxTurn"/> [rad] まで回した向き（2 人が奥へ回り込んでも横顔が映る。
    /// 回りすぎて会場の横長の見え方を崩さない）。目へ向かう水平の単位ベクトルを返す。
    /// </summary>
    public static Vector3 SideStageDirection(Vector3 view, Vector3 axis, float maxTurn)
    {
        var flat = new Vector3(view.X, 0f, view.Z);
        flat = flat.LengthSquared() > 1e-8f ? Vector3.Normalize(flat) : -Vector3.UnitZ;
        axis.Y = 0f;
        if (axis.LengthSquared() < 1e-6f)
        {
            return flat;
        }

        var side = Vector3.Normalize(Vector3.Cross(axis, Vector3.UnitY));
        side = Vector3.Dot(side, flat) < 0f ? -side : side; // 会場の見る側に近い方の直角
        var baseYaw = MathF.Atan2(flat.X, flat.Z);
        var turn = Math.Clamp(MathF.IEEERemainder(MathF.Atan2(side.X, side.Z) - baseYaw, 2f * MathF.PI), -maxTurn, maxTurn);
        return new Vector3(MathF.Sin(baseYaw + turn), 0f, MathF.Cos(baseYaw + turn));
    }

    /// <summary>減衰のバネ（指数的に近づく。フレーム間隔に依らず同じ軌跡）。</summary>
    public static float Blend(float rate, float dt) => 1f - MathF.Exp(-MathF.Max(0f, rate) * MathF.Max(0f, dt));

    /// <summary>向きを最短で寄せる。</summary>
    public static float DampYaw(float current, float desired, float rate, float dt)
    {
        var delta = MathF.IEEERemainder(desired - current, 2f * MathF.PI);
        return current + (delta * Blend(rate, dt));
    }

    public static Vector3 DampTarget(Vector3 current, Vector3 desired, float rate, float dt)
        => Vector3.Lerp(current, desired, Blend(rate, dt));

    /// <summary>注視点: プレイヤーから相手の側へ少し寄せた点（高さは固定）。</summary>
    public static Vector3 Focus(Vector3 player, Vector3 opponent, float height)
    {
        var p = Vector3.Lerp(player, opponent, OpponentShare);
        return new Vector3(p.X, height, p.Z);
    }
}
