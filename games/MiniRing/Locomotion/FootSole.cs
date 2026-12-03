using System.Numerics;
using Aigis.Physics;

namespace MiniRing.Locomotion;

/// <summary>
/// 圧力中心を、足の前・後ろ・右・左へそれぞれ縁まで動かせる距離 × 荷重 = その向きへ足首のモーメントを足せる余裕 [N·m]。
/// 人が足裏の圧力の位置を「あとどれだけ傾けても耐えられるか」の感覚として使うものに当たる。0 なら、その向きへ傾けると足が縁を軸に転がる。
/// 向きは足の向き（かかとの箱の前向きを水平へ落とした向き）で決め、左は 上 × 前（この体の左 = ローカル +X 側、<see cref="FootSole.FootFrame"/>。コードベースの左右の呼び方に合わせる）。
/// </summary>
public readonly record struct SoleMargins(float Forward, float Backward, float Left, float Right)
{
    public static SoleMargins None { get; } = new(0f, 0f, 0f, 0f);
}

/// <summary>
/// 足 1 本の足裏の測り（<see cref="FootSole.Read"/>。読むだけで試合を変えない）。力は床から足へ [N]、位置は世界 [m]（水平は XZ を (X, Y) で持つ）。
/// 荷重のある接触が無ければ <see cref="Cop"/> は null、<see cref="Patch"/> は空。
/// </summary>
public sealed class SoleReading
{
    /// <summary>床から足（かかと + つま先）が受けた力の合計 [N]。</summary>
    public Vector3 Force { get; init; }

    /// <summary>垂直抗力の合計 [N]。</summary>
    public float Load { get; init; }

    /// <summary>圧力中心（荷重で重みをつけた接触点の平均、水平）。荷重が閾値未満なら null。</summary>
    public Vector2? Cop { get; init; }

    /// <summary>荷重のある接触点の凸包（支えの多角形、反時計回り、水平）。1 点・線分のこともある。</summary>
    public Vector2[] Patch { get; init; } = [];

    /// <summary>荷重のある接触点の数（重なった点を含む。接触の面が足の箱の辺・面に当たると 1 つの辺に複数点が並ぶ）。</summary>
    public int LoadedContacts { get; init; }

    /// <summary>水平の力 / 垂直抗力（摩擦の使用率の目安。摩擦係数に近づくと滑る）。荷重が無ければ 0。</summary>
    public float TangentialRatio { get; init; }

    /// <summary>縁までの余裕（<see cref="SoleMargins"/>）。</summary>
    public SoleMargins Margins { get; init; } = SoleMargins.None;

    /// <summary>足裏の最も低い点が床より下にある深さ [m]（接触のばねの沈み。浮いていれば 0）。</summary>
    public float Sink { get; init; }

    /// <summary>足裏の最も低い点の床からの高さ [m]（浮いていれば正、食い込んでいれば負）。</summary>
    public float LowestHeight { get; init; }

    /// <summary>かかとの箱の傾き: 箱の上向きが鉛直から外れる角度 [rad]。0 = 平ら。</summary>
    public float HeelTilt { get; init; }

    /// <summary>つま先の、かかとに対する折れ角（蝶番のまわり、つま先が上へ折れる向きが正）[rad]。</summary>
    public float ToeFold { get; init; }
}

/// <summary>
/// 足裏の部品の測り（docs/plans/LOWER_BODY_COMPONENTS_PLAN.md の F1）。足裏が床へかける力・その位置・縁までの余裕を、物理の接触（エンジンが解いた接触の点と力積）から読む。
/// 足の箱の角ではなく<b>実際の接触点</b>を使うので、足が転がって縁だけで立てば、支えの多角形は縁の線になり、余裕が 0 になる。
/// 上位の部品は、足の形・どの角が着いているかを知らずに、この測りだけで「足裏が持ちこたえられるか」を読める。
/// </summary>
public static class FootSole
{
    /// <summary>荷重の閾値（体重に対する割合）。これ未満の合計荷重では圧力中心を出さない（ほぼ浮いている足の圧力中心は意味がない）。</summary>
    public const float MinLoadShare = 0.002f;

    /// <summary>垂直抗力が有るとみなす接触の法線の向き（鉛直から約 60° 以内の面のみ。足の側面・壁の接触を除く）。</summary>
    private const float MinNormalY = 0.5f;

    /// <summary>
    /// 足の向き（かかとの箱の前向きを水平へ落とした単位ベクトル）と、左（上 × 前。コードベースでは Cross(UnitY, 前) を体の左と呼ぶ）。前向きが鉛直（足が立った）なら前 = +Z を返す（退化の保険）。
    /// </summary>
    public static (Vector3 Forward, Vector3 Left) FootFrame(Quaternion heelOrientation)
    {
        var forward = Vector3.Transform(Vector3.UnitZ, heelOrientation);
        forward = new Vector3(forward.X, 0f, forward.Z);
        forward = forward.LengthSquared() < 1e-8f ? Vector3.UnitZ : Vector3.Normalize(forward);
        return (forward, Vector3.Cross(Vector3.UnitY, forward));
    }

    /// <summary>
    /// 足 <paramref name="foot"/>（0 = 前足）の足裏を読む。<paramref name="dt"/> は直前の物理の歩（力積 → 力）、<paramref name="floorY"/> は床の高さ、
    /// <paramref name="weight"/> は体の重さ [N]（荷重の閾値の尺度）。
    /// </summary>
    internal static SoleReading Read(Fighter fighter, int foot, float dt, float floorY, float weight)
    {
        var world = fighter.World;
        var heel = fighter.HeelId(foot);
        var toe = fighter.ToeId(foot);
        var heelState = world.GetState(heel);
        var toeState = world.GetState(toe);
        var (forward, left) = FootFrame(heelState.Orientation);

        var contacts = world.ContactForcesOn([heel, toe]);
        var reading = Summarize(contacts, [heel, toe], dt, weight, forward, left);

        // 足裏の最も低い点（箱の角）の高さ。
        var points = SoleGeometry.FootPoints(foot, heel, heelState.Position, heelState.Orientation, fighter.HalfExtents.Foot, toe, toeState.Position, toeState.Orientation, fighter.Build.FourLegged);
        var lowest = float.MaxValue;
        foreach (var p in points)
        {
            lowest = MathF.Min(lowest, p.Position.Y - floorY);
        }

        // かかとの傾き = 上向きと鉛直の角。つま先の折れ = つま先の前向きをかかとの座標で見た、蝶番（かかとの X 軸）まわりの角。
        var up = Vector3.Transform(Vector3.UnitY, heelState.Orientation);
        var tilt = MathF.Acos(Math.Clamp(up.Y, -1f, 1f));
        var toeForward = Vector3.Transform(Vector3.Transform(Vector3.UnitZ, toeState.Orientation), Quaternion.Conjugate(heelState.Orientation));
        var fold = MathF.Atan2(toeForward.Y, toeForward.Z);

        return new SoleReading
        {
            Force = reading.Force,
            Load = reading.Load,
            Cop = reading.Cop,
            Patch = reading.Patch,
            LoadedContacts = reading.LoadedContacts,
            TangentialRatio = reading.TangentialRatio,
            Margins = reading.Margins,
            Sink = MathF.Max(0f, -lowest),
            LowestHeight = lowest,
            HeelTilt = tilt,
            ToeFold = fold,
        };
    }

    /// <summary>
    /// 接触の一覧（エンジンが解いた接触点・法線・力積）から、力・荷重・圧力中心・支えの多角形・縁までの余裕を出す純粋な関数（試験台なしで試せる）。
    /// <paramref name="bodies"/> は足の体（かかと・つま先）。<paramref name="forward"/>・<paramref name="left"/> は足の向き（水平、単位）。
    /// </summary>
    internal static SoleReading Summarize(IReadOnlyList<ContactForce> contacts, ReadOnlySpan<int> bodies, float dt, float weight, Vector3 forward, Vector3 left)
    {
        if (!(dt > 0f) || !float.IsFinite(dt))
        {
            throw new ArgumentOutOfRangeException(nameof(dt), dt, "刻みは正の有限の値。");
        }

        var force = Vector3.Zero;
        var load = 0f;
        var copSum = Vector2.Zero;
        var loaded = new List<Vector2>(contacts.Count);
        // 世界の座標は数 m まで大きく、float の刻み（2.6 m で 2.4e-7）が縁の判定の許容より粗くなる。最初の荷重のある接触点を原点に、相対で幾何を解き、最後に戻す。
        Vector2? origin = null;
        foreach (var contact in contacts)
        {
            if (!contact.StaticB || contact.Normal.Y < MinNormalY || !bodies.Contains(contact.A))
            {
                continue;
            }

            var impulse = contact.Impulse;
            var normalImpulse = MathF.Max(0f, Vector3.Dot(impulse, contact.Normal));
            if (normalImpulse <= 0f)
            {
                continue;
            }

            force += impulse / dt;
            var n = normalImpulse / dt;
            load += n;
            var point = new Vector2(contact.Point.X, contact.Point.Z);
            origin ??= point;
            var relative = point - origin.Value;
            copSum += n * relative;
            loaded.Add(relative);
        }

        var tangent = new Vector2(force.X, force.Z).Length();
        var ratio = load > 1e-6f ? tangent / load : 0f;
        if (loaded.Count == 0 || load < MinLoadShare * weight)
        {
            return new SoleReading { Force = force, Load = load, TangentialRatio = ratio, LoadedContacts = loaded.Count };
        }

        var patch = SoleGeometry.ConvexHull([.. loaded]);
        var cop = copSum / load;
        var shift = origin!.Value;
        var worldPatch = new Vector2[patch.Length];
        for (var i = 0; i < patch.Length; i++)
        {
            worldPatch[i] = patch[i] + shift;
        }

        return new SoleReading
        {
            Force = force,
            Load = load,
            Cop = cop + shift,
            Patch = worldPatch,
            LoadedContacts = loaded.Count,
            TangentialRatio = ratio,
            Margins = new SoleMargins(
                load * ReachToEdge(cop, new Vector2(forward.X, forward.Z), patch),
                load * ReachToEdge(cop, new Vector2(-forward.X, -forward.Z), patch),
                load * ReachToEdge(cop, new Vector2(left.X, left.Z), patch),
                load * ReachToEdge(cop, new Vector2(-left.X, -left.Z), patch)),
        };
    }

    /// <summary>
    /// 点 <paramref name="from"/> から向き <paramref name="direction"/>（単位）へ、凸多角形 <paramref name="patch"/>（1 点・線分を含む）の縁まで進める距離 [m]。
    /// 多角形の外・縁の上なら 0。線分は、その線上を進むときだけ（線の端まで）、点は常に 0。
    /// </summary>
    internal static float ReachToEdge(Vector2 from, Vector2 direction, ReadOnlySpan<Vector2> patch)
    {
        const float Eps = 1e-9f;
        if (patch.Length == 0)
        {
            return 0f;
        }

        if (patch.Length == 1)
        {
            return 0f;
        }

        if (patch.Length == 2 || SoleGeometry.Area(patch) < 1e-12f)
        {
            // 線分: 線分の上にあり、向きが線分に沿うときだけ、その端までの距離。
            var a = patch[0];
            var b = patch[^1];
            var edge = b - a;
            var length = edge.Length();
            if (length < Eps)
            {
                return 0f;
            }

            var u = edge / length;
            var offLine = MathF.Abs(((from.X - a.X) * u.Y) - ((from.Y - a.Y) * u.X));
            var along = MathF.Abs((direction.X * u.Y) - (direction.Y * u.X));
            if (offLine > 1e-6f || along > 1e-4f)
            {
                return 0f;
            }

            var s = Vector2.Dot(from - a, u);
            var toward = Vector2.Dot(direction, u) > 0f ? length - s : s;
            return MathF.Max(0f, toward);
        }

        // 凸多角形（反時計回り）: 各辺の内側の半平面 dot(p − a, n) ≥ 0 に対して、from + t d が出る最小の t。
        var reach = float.MaxValue;
        for (var i = 0; i < patch.Length; i++)
        {
            var a = patch[i];
            var b = patch[(i + 1) % patch.Length];
            var edge = b - a;
            var length = edge.Length();
            if (length < Eps)
            {
                continue;
            }

            var n = new Vector2(-edge.Y, edge.X) / length;
            var distance = Vector2.Dot(from - a, n);
            var rate = Vector2.Dot(direction, n);
            if (distance < -1e-7f)
            {
                return 0f;
            }

            if (rate < -Eps)
            {
                reach = MathF.Min(reach, distance / -rate);
            }
        }

        return reach == float.MaxValue ? 0f : MathF.Max(0f, reach);
    }
}
