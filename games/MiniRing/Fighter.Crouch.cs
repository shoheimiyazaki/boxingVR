using System.Numerics;

namespace MiniRing;

public sealed partial class Fighter
{
    /// <summary>
    /// 生成の直後に、全部の脚の膝を <paramref name="kneeFlex"/> [rad] 曲げ（腿を −flex/2・すねを +flex/2、骨盤の X 軸まわり）、体を足が床にある高さまで下げる
    /// （足首の高さの差だけ全部の剛体を下へ）。関節トルクで立つ層（<see cref="Locomotion.LocomotionTuning.StandKneeFlexDegrees"/>）は、伸び切った脚では床の力を関節トルクで出せない
    /// （膝のてこが 0: 骨が体重を支え、揺れるとすぐ曲がり込む）ので、膝を曲げた姿勢から始める。速度は 0 のまま（生成直後）。<paramref name="kneeFlex"/> が 0 以下なら何もしない。
    /// </summary>
    internal void CrouchLegs(float kneeFlex)
    {
        if (kneeFlex <= 0f)
        {
            return;
        }

        var pelvis = _world.GetState(Parts.Pelvis);
        var axis = Vector3.Transform(Vector3.UnitX, pelvis.Orientation);
        var qt = Quaternion.CreateFromAxisAngle(axis, -0.5f * kneeFlex);
        var qs = Quaternion.CreateFromAxisAngle(axis, 0.5f * kneeFlex);
        float? drop = null;
        for (var foot = 0; foot < LegCount; foot++)
        {
            var c = GetLegChain(foot);
            var thigh = _world.GetState(c.Thigh);
            var shin = _world.GetState(c.Shin);
            var heel = _world.GetState(c.Heel);
            var toe = _world.GetState(c.Toe);
            var knee = c.Hip + Vector3.Transform(c.Knee - c.Hip, qt);
            var ankle = knee + Vector3.Transform(c.Ankle - c.Knee, qs);
            _world.SetDynamicPose(c.Thigh, c.Hip + Vector3.Transform(thigh.Position - c.Hip, qt), Quaternion.Concatenate(thigh.Orientation, qt));
            _world.SetDynamicPose(c.Shin, knee + Vector3.Transform(shin.Position - c.Knee, qs), Quaternion.Concatenate(shin.Orientation, qs));
            _world.SetDynamicPose(c.Heel, ankle + (heel.Position - c.Ankle), heel.Orientation);
            _world.SetDynamicPose(c.Toe, ankle + (toe.Position - c.Ankle), toe.Orientation);
            drop ??= ankle.Y - c.Ankle.Y;
        }

        // 足首の上がった分（最初の脚。全部の脚は同じ寸法・同じ曲げ）だけ体を下げ、そのうえで一番低い足裏の点が床へ軽く触れる（<see cref="CrouchTouchMargin"/>）高さに合わせる
        // （生成の高さは体によってまちまちで、浮いたまま始めると着地の速さを止められず、膝を曲げた脚が潰れる。床の上に 2 mm あると、荷重の測りで接地を決める層は最初の歩の接地が揃わず、荷重のある足だけが配りの対象になって崩れた: GAIT_SPIKE §13.2）。
        ShiftBody(new Vector3(0f, -(drop ?? 0f), 0f));
        var lowest = float.MaxValue;
        for (var foot = 0; foot < LegCount; foot++)
        {
            var heel = _world.GetState(HeelId(foot));
            var toe = _world.GetState(ToeId(foot));
            foreach (var p in Locomotion.SoleGeometry.FootPoints(foot, HeelId(foot), heel.Position, heel.Orientation, HalfExtents.Foot, ToeId(foot), toe.Position, toe.Orientation, Build.FourLegged))
            {
                lowest = MathF.Min(lowest, p.Position.Y);
            }
        }

        ShiftBody(new Vector3(0f, BoxingGame.RingSurfaceHeight + CrouchTouchMargin - lowest, 0f));
    }

    /// <summary>生成の直後の一番低い足裏の点の床からの高さ [m]。負 = 軽く食い込む（0.5 mm: 全部の足に初手から荷重が出る。正だと、触れた足だけに荷重が集まる）。</summary>
    private const float CrouchTouchMargin = -0.0005f;

    private void ShiftBody(Vector3 shift)
    {
        foreach (var id in _all)
        {
            var s = _world.GetState(id);
            _world.SetDynamicPose(id, s.Position + shift, s.Orientation);
        }
    }
}
