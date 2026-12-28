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

    /// <summary>
    /// 注視点を相手の側へ寄せる割合: 近い間は <see cref="OpponentShare"/>、離れるほど真ん中へ寄せて、横に <paramref name="halfWidth"/> [m] ずつ見える画面に 2 人とも入れる。
    /// 真ん中でも入らないほど寄った画面（ユーザーのズーム）では、プレイヤーが画面に残る側へ戻す。
    /// </summary>
    public static float ShareToSeeBoth(float gap, float halfWidth)
    {
        if (gap < 1e-4f) { return OpponentShare; }
        var half = MathF.Max(0f, halfWidth) / gap;
        return MathF.Min(half, MathF.Max(OpponentShare, 1f - half));
    }

    /// <summary>プレイヤーの真後ろ（相手から見てプレイヤーの向こう側）にカメラを置く向き [rad]。二人が重なるときは <paramref name="fallback"/>。</summary>
    public static float BehindYaw(Vector3 player, Vector3 opponent, float fallback)
    {
        var away = new Vector2(player.X - opponent.X, player.Z - opponent.Z);
        return away.LengthSquared() < 1e-6f ? fallback : MathF.Atan2(away.X, away.Y);
    }

    /// <summary>
    /// 肩越しの視点（物理の空間）: 選手の胸の中心 <paramref name="player"/> の後ろ（<paramref name="yaw"/> は目のある向き、<see cref="BehindYaw"/>）の右肩の上。
    /// 注視点は選手の少し前・肩の右。相手が遠いほど先を見る。<paramref name="zoom"/> は目までの距離の倍率。
    /// </summary>
    public static (Vector3 Eye, Vector3 Target) ShoulderView(Vector3 player, float yaw, float gap, float zoom = 1f)
    {
        var back = new Vector3(MathF.Sin(yaw), 0f, MathF.Cos(yaw));
        var right = new Vector3(MathF.Cos(yaw), 0f, -MathF.Sin(yaw));
        var target = player + (right * 0.32f) - (back * Math.Clamp(gap * 0.5f, 0.4f, 1.2f)) + new Vector3(0f, 0.1f, 0f);
        var eye = player + (((back * 1.9f) + (right * 0.2f) + new Vector3(0f, 0.6f, 0f)) * zoom) + (right * 0.32f);
        return (eye, target);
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

    /// <summary>
    /// 手前の物に隠れないための、目を上げる高さ [m]（0 以上、見た目だけ）: 目 <paramref name="eye"/> から見たい点 <paramref name="targets"/> のどれかへの線が、
    /// 会場の部品（<paramref name="boxes"/>: 中心・半分の大きさ・向きの逆）に遮られなくなるまで、<paramref name="step"/> ずつ <paramref name="maxLift"/> まで上げる。
    /// 部品は少しだけ縮めて見る（足場の面に接して立つ体を、その足場が遮るとは数えない）。
    /// </summary>
    public static float OcclusionLift(Vector3 eye, IReadOnlyList<Vector3> targets, IReadOnlyList<(Vector3 Center, Vector3 Half, Quaternion Inverse)> boxes, float step, float maxLift)
    {
        for (var lift = 0f; lift <= maxLift; lift += step)
        {
            var from = eye + new Vector3(0f, lift, 0f);
            var clear = true;
            foreach (var target in targets)
            {
                foreach (var box in boxes)
                {
                    if (SegmentHits(from, target, box.Center, box.Half - new Vector3(0.05f), box.Inverse))
                    {
                        clear = false;
                        break;
                    }
                }

                if (!clear)
                {
                    break;
                }
            }

            if (clear)
            {
                return lift;
            }
        }

        return maxLift;
    }

    /// <summary>線分 a→b が、向き付きの箱（中心・半分の大きさ・向きの逆）と交わるか（スラブ法）。</summary>
    public static bool SegmentHits(Vector3 a, Vector3 b, Vector3 center, Vector3 half, Quaternion inverse)
    {
        if (half.X <= 0f || half.Y <= 0f || half.Z <= 0f)
        {
            return false;
        }

        var p = Vector3.Transform(a - center, inverse);
        var d = Vector3.Transform(b - center, inverse) - p;
        var (t0, t1) = (0f, 1f);
        for (var axis = 0; axis < 3; axis++)
        {
            var (pa, da, ha) = axis switch { 0 => (p.X, d.X, half.X), 1 => (p.Y, d.Y, half.Y), _ => (p.Z, d.Z, half.Z) };
            if (MathF.Abs(da) < 1e-6f)
            {
                if (MathF.Abs(pa) > ha)
                {
                    return false;
                }

                continue;
            }

            var (u0, u1) = ((-ha - pa) / da, (ha - pa) / da);
            if (u0 > u1)
            {
                (u0, u1) = (u1, u0);
            }

            t0 = MathF.Max(t0, u0);
            t1 = MathF.Min(t1, u1);
            if (t0 > t1)
            {
                return false;
            }
        }

        return true;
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
    public static Vector3 Focus(Vector3 player, Vector3 opponent, float height, float share = OpponentShare)
    {
        var p = Vector3.Lerp(player, opponent, share);
        return new Vector3(p.X, height, p.Z);
    }
}
