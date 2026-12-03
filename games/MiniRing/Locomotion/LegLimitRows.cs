using System.Numerics;

namespace MiniRing.Locomotion;

/// <summary>
/// 脚 1 本の関節のトルクの上限の行（<see cref="JointLimit"/>）を、体の今の姿勢と強さから作る（<see cref="WrenchDistribution"/> の上限の行）。
/// 行は股（世界の 3 軸）・膝（腿の横軸）・足首（すねの横軸）・足首の内返し（かかとの前後軸）。上限は <see cref="Fighter.GetLegTorqueLimits"/>（体格 × 筋肉の残り × 張り × 活力）、
/// 定数項 <see cref="JointLimit.Bias"/> はその関節から先の部位の重さのモーメント。対の道の足ごとの配りと、関節の道の立脚の配り（<see cref="StanceSplit"/>）が同じ行を使う
/// （同じ現象は同じモデル: 足の点の力が脚の関節に作るトルクは、体の強さを超えられない）。
/// </summary>
internal static class LegLimitRows
{
    /// <summary>脚 <paramref name="foot"/> の行を <paramref name="into"/> へ足す。<paramref name="group"/> は点の <see cref="ContactPoint.Group"/> と合わせる（その点の力だけが入る）。</summary>
    internal static void Append(Fighter f, int foot, float gravity, List<JointLimit> into, int group)
    {
        var down = new Vector3(0f, -gravity, 0f);
        var c = f.GetLegChain(foot);
        var tau = f.GetLegTorqueLimits(foot);
        var thigh = f.World.GetState(c.Thigh).Orientation;
        var shin = f.World.GetState(c.Shin).Orientation;
        var heel = f.World.GetState(c.Heel).Orientation;
        Vector3 Weight(Vector3 center, ReadOnlySpan<int> subtree)
        {
            var sum = Vector3.Zero;
            foreach (var body in subtree)
            {
                sum += Vector3.Cross(f.World.GetState(body).Position - center, down * f.World.GetMass(body));
            }

            return sum;
        }

        var hipLoad = Weight(c.Hip, [c.Thigh, c.Shin, c.Heel, c.Toe]);
        var kneeLoad = Weight(c.Knee, [c.Shin, c.Heel, c.Toe]);
        var ankleLoad = Weight(c.Ankle, [c.Heel, c.Toe]);
        void Row(Vector3 at, Vector3 axis, float max, Vector3 load) => into.Add(new JointLimit(at, axis, max, Vector3.Dot(Vector3.Normalize(axis), load), group));
        Row(c.Hip, Vector3.UnitX, tau.Hip, hipLoad);
        Row(c.Hip, Vector3.UnitY, tau.Hip, hipLoad);
        Row(c.Hip, Vector3.UnitZ, tau.Hip, hipLoad);
        Row(c.Knee, Vector3.Transform(Vector3.UnitX, thigh), tau.Knee, kneeLoad);
        Row(c.Ankle, Vector3.Transform(Vector3.UnitX, shin), tau.Ankle, ankleLoad);
        Row(c.Ankle, Vector3.Transform(Vector3.UnitZ, heel), tau.AnkleRoll, ankleLoad);
    }
}
