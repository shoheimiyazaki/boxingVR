using System.Numerics;

namespace MiniRing.Motion;

/// <summary>
/// 両手で剣を振る動きの 1 フレーム（体フレーム: 肩の中心が原点、向きのヨーだけ回した座標。+Z が前、+X が左、+Y が上）。長さはすべて
/// 腕の長さ（肩から手首）を 1 とした値なので、どの大きさの体にも当てはめられる。
/// </summary>
/// <param name="Right">右手（上の手、鍔の側）の位置。</param>
/// <param name="Left">左手（下の手、柄頭の側）の位置。</param>
/// <param name="Blade">剣の向き（柄頭から切っ先への単位ベクトル）。</param>
/// <param name="Edge">刃の向き（<see cref="Blade"/> に垂直な単位ベクトル。日本刀は片刃でこちらが刃、両刃の剣は片方の刃）。</param>
/// <param name="Head">頭の、中立の構えからのずれ（前へ出せば前傾、下げれば沈む）。</param>
/// <param name="Twist">胴のひねり [rad]（胸の向き − 腰の向き。正で右肩が前）。</param>
/// <param name="Velocity">腰の水平の速さ（体フレーム、腕の長さ / s。録った速さのまま）。</param>
/// <param name="LeftFacing">左手が持つ盾の向き（盾の表が向く単位ベクトル。体フレーム）。0（既定）なら向きの指令を出さず、盾は前腕に沿ったまま（両手持ち・盾の無い型）。</param>
public readonly record struct MotionFrame(Vector3 Right, Vector3 Left, Vector3 Blade, Vector3 Edge, Vector3 Head, float Twist, Vector3 Velocity, Vector3 LeftFacing = default)
{
    /// <summary>剣の向き（武器のローカル → 体フレーム）: ローカル X が <see cref="Blade"/>、ローカル −Y が <see cref="Edge"/>。</summary>
    public Quaternion Orientation
    {
        get
        {
            var x = Blade;
            var y = -Edge;
            var z = Vector3.Cross(x, y);
            return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(new Matrix4x4(x.X, x.Y, x.Z, 0f, y.X, y.Y, y.Z, 0f, z.X, z.Y, z.Z, 0f, 0f, 0f, 0f, 1f)));
        }
    }

    /// <summary>
    /// 左手の物（盾）の向きの指令 <see cref="LeftFacing"/> を、手首のサーボの向き（武器のローカル → 体フレームの回転）にする。物のローカル X が表の向き、
    /// ローカル Y は上（真上を向く表の向きのときは前）に合わせる。向きの指令が無ければ null（前腕に沿ったまま）。
    /// </summary>
    public Quaternion? LeftOrientation
    {
        get
        {
            if (LeftFacing.LengthSquared() < 1e-8f)
            {
                return null;
            }

            var x = Vector3.Normalize(LeftFacing);
            var up = MathF.Abs(x.Y) > 0.95f ? Vector3.UnitZ : Vector3.UnitY;
            var z = Vector3.Normalize(Vector3.Cross(x, up));
            var y = Vector3.Cross(z, x);
            return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(new Matrix4x4(x.X, x.Y, x.Z, 0f, y.X, y.Y, y.Z, 0f, z.X, z.Y, z.Z, 0f, 0f, 0f, 0f, 1f)));
        }
    }

    private static Vector3 LerpFacing(Vector3 a, Vector3 b, float t)
    {
        if (a.LengthSquared() < 1e-8f || b.LengthSquared() < 1e-8f)
        {
            return a.LengthSquared() < 1e-8f ? b : a;
        }

        return Vector3.Normalize(Vector3.Lerp(Vector3.Normalize(a), Vector3.Normalize(b), t));
    }

    /// <summary>2 つのフレームの間（向きは正規化し直す）。</summary>
    public static MotionFrame Lerp(MotionFrame a, MotionFrame b, float t)
    {
        var blade = Vector3.Normalize(Vector3.Lerp(a.Blade, b.Blade, t));
        var edge = Vector3.Lerp(a.Edge, b.Edge, t);
        edge = Vector3.Normalize(edge - (Vector3.Dot(edge, blade) * blade) + new Vector3(1e-6f));
        return new MotionFrame(Vector3.Lerp(a.Right, b.Right, t), Vector3.Lerp(a.Left, b.Left, t), blade, edge,
            Vector3.Lerp(a.Head, b.Head, t), a.Twist + ((b.Twist - a.Twist) * t), Vector3.Lerp(a.Velocity, b.Velocity, t), LerpFacing(a.LeftFacing, b.LeftFacing, t));
    }
}

/// <summary>両手で剣を振る動き 1 本（等間隔のフレームの列）。モーションキャプチャから（<see cref="MotionRetarget"/>）か、型の手作りのキー（<see cref="SwordForms"/>）から作る。</summary>
/// <param name="Name">名前。</param>
/// <param name="FrameTime">フレームの間隔 [s]（録った速さ）。</param>
/// <param name="Frames">フレーム。</param>
public sealed record SwordMotion(string Name, float FrameTime, IReadOnlyList<MotionFrame> Frames)
{
    /// <summary>両手の型と同時に出す脚の経路。null なら脚は既存の歩行だけ（力・材質は変えない）。</summary>
    public MiniRing.Bots.KickSpec? Kick { get; init; }

    /// <summary>打ち終わりの時刻 [型の秒]。長い戻しが打点の測定へ混じらないよう、キーで決める。null は全区間。</summary>
    public float? StrikeUntil { get; init; }

    /// <summary>的を通る時刻 [型の秒]（流れる型の鍵の表の当たりの時刻。<see cref="FlowForms.Build"/> が入れる）。手作りの型・記録の型は null。</summary>
    public IReadOnlyList<float>? Strikes { get; init; }

    /// <summary>長さ [s]（録った速さ）。</summary>
    public float Duration => (Frames.Count - 1) * FrameTime;

    /// <summary>
    /// 時刻 <paramref name="time"/> のフレームで、剣の向き（<see cref="MotionFrame.Blade"/>・<see cref="MotionFrame.Edge"/>）だけ <paramref name="lead"/> 秒先の値にしたもの。
    /// 手首のサーボは向きの目標を遅れて追うので、向きの目標を先へ送って、刃が当たる瞬間に刃筋が斬る向きに揃うようにする（位置・胴・足は時刻のまま）。
    /// </summary>
    public MotionFrame SampleLeading(float time, float lead)
    {
        var now = Sample(time);
        if (lead <= 0f)
        {
            return now;
        }

        var ahead = Sample(time + lead);
        return now with { Edge = Perpendicular(ahead.Edge, now.Blade) };
    }

    /// <summary>時刻 <paramref name="time"/> [s]（録った速さ）のフレーム（前後のフレームの間を補う。範囲の外は端）。</summary>
    public MotionFrame Sample(float time)
    {
        var x = Math.Clamp(time / FrameTime, 0f, Frames.Count - 1);
        var i = Math.Min((int)x, Frames.Count - 2);
        return Frames.Count == 1 ? Frames[0] : MotionFrame.Lerp(Frames[i], Frames[i + 1], x - i);
    }

    /// <summary>
    /// 刃筋: 剣の先の動き（剣に垂直な分）が速い間は、刃の向きをその動きの面へ回す。向きは前のフレームから 180° は返さない
    /// （振りかぶりでは峰が先、斬り下ろしでは刃が先になる）。動きが遅い間は前の向きを保つ。<paramref name="edges"/> を書き換える。
    /// </summary>
    /// <param name="blades">剣の向き（フレームごと）。</param>
    /// <param name="tipVelocities">剣の先の速さ（フレームごと、任意の単位）。</param>
    /// <param name="edges">刃の向き（最初の値が始まりの向き。ほかは上書き）。</param>
    /// <param name="moving">これより速い先の動きで、刃筋を動きの面へ合わせる。</param>
    /// <param name="follow">1 フレームで合わせる割合（0..1）。</param>
    public static void FollowCut(IReadOnlyList<Vector3> blades, IReadOnlyList<Vector3> tipVelocities, Vector3[] edges, float moving, float follow)
    {
        ArgumentNullException.ThrowIfNull(blades);
        ArgumentNullException.ThrowIfNull(tipVelocities);
        ArgumentNullException.ThrowIfNull(edges);
        var edge = Perpendicular(edges[0], blades[0]);
        for (var i = 0; i < blades.Count; i++)
        {
            var blade = blades[i];
            edge = Perpendicular(edge, blade);
            var v = tipVelocities[i];
            var across = v - (Vector3.Dot(v, blade) * blade);
            if (across.Length() > moving)
            {
                var want = Vector3.Normalize(across);
                if (Vector3.Dot(want, edge) < 0f)
                {
                    want = -want; // 刃筋の面に合わせるだけで、裏返さない
                }

                edge = Perpendicular(Vector3.Lerp(edge, want, follow), blade);
            }

            edges[i] = edge;
        }
    }

    /// <summary><paramref name="v"/> の、<paramref name="axis"/> に垂直な向き（単位ベクトル。垂直な分が無ければ、下向きか前向きから作る）。</summary>
    public static Vector3 Perpendicular(Vector3 v, Vector3 axis)
    {
        var p = v - (Vector3.Dot(v, axis) * axis);
        if (p.LengthSquared() > 1e-8f)
        {
            return Vector3.Normalize(p);
        }

        var down = -Vector3.UnitY - (Vector3.Dot(-Vector3.UnitY, axis) * axis);
        return down.LengthSquared() > 1e-8f ? Vector3.Normalize(down) : Vector3.UnitZ;
    }
}
