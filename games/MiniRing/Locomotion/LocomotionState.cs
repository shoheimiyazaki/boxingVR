using System.Numerics;

namespace MiniRing.Locomotion;

/// <summary>状態の測り（<see cref="LocomotionState.Measure"/>）の名目の定数。値と根拠は <c>FighterTuning</c> へ移すまで、ここに注釈で置く。</summary>
/// <param name="HeightTarget">重心の高さの目標（床から）[m]。測りは、これから着いている足裏の高さ（荷重で重みをつけた平均）を引いて名目の高さにする。null なら、いまの重心の高さ（床から）を使う。ω の名目の高さ z_0 の元（<see cref="LocomotionState.Omega"/>）。</param>
/// <param name="MinNominalHeight">名目の高さの下限 [m]（深くしゃがんだとき ω が大きくなりすぎない。脚の長さの割合で決める値を渡す）。</param>
/// <param name="GroundTolerance">足裏の点が着いていると数える床からの高さ [m]。接触の点の位置の不確かさ（足の箱の角の丸め・食い込み）から決める。</param>
/// <param name="CopMarginRatio">押せる範囲 = 支えの多角形を、この割合 × 足の箱の幅（半分）だけ内側へ縮めたもの。圧力中心を縁いっぱいに置くと足が転がるので、箱の角の丸めと接触の位置の不確かさだけ余裕を取る。</param>
public readonly record struct LocomotionParameters(float? HeightTarget, float MinNominalHeight, float GroundTolerance, float CopMarginRatio)
{
    /// <summary>
    /// 測りの既定（検査台用。体の寸法に比べる値は <see cref="LocomotionState.Measure"/> が足の箱から出す）。
    /// 着いている高さ 8 mm = 足の箱の角の食い込み（ソルバーの許容 + 接触の予測の余裕）の数倍、余裕は箱の半分の幅の 0.5 倍（足の箱の角の丸めの目安）。
    /// </summary>
    public static LocomotionParameters Default { get; } = new(null, 0.35f, 0.008f, 0.5f);
}

/// <summary>
/// 1 歩の体の状態の測り（読むだけ。試合の結果を変えない。docs/plans/LOCOMOTION_LAYER_PLAN.md §3.1）: 重心・速さ・全身の角運動量・足裏の点とその着いている印・
/// 支えの多角形と押せる範囲・ω・捕捉点。
/// </summary>
public sealed class LocomotionState
{
    /// <summary>質量 [kg]（切り落とされた部位を除く、いまの体）。</summary>
    public required float Mass { get; init; }

    public required Vector3 Com { get; init; }

    public required Vector3 ComVelocity { get; init; }

    /// <summary>重心まわりの全身の角運動量 [kg·m²/s]（部位の質量・速さ・慣性から）。</summary>
    public required Vector3 AngularMomentum { get; init; }

    /// <summary>床の高さ（重心の真下の静的な面）。</summary>
    public required float FloorY { get; init; }

    /// <summary>名目の高さ z_0 [m]（目標の高さと、着いている足裏の高さの、荷重で重みをつけた差。上げている足の高さで跳ねない）。</summary>
    public required float NominalHeight { get; init; }

    /// <summary>ω = √(g / z_0) [1/s]。</summary>
    public required float Omega { get; init; }

    /// <summary>捕捉点 ξ = c + ċ / ω（水平。XZ を (X, Y) で持つ）。</summary>
    public required Vector2 Capture { get; init; }

    /// <summary>足裏の点（足ごと 8 点、足の番号の順。足の番号は <see cref="Fighter.LegAt"/> と同じ）。</summary>
    public required IReadOnlyList<SolePoint> Points { get; init; }

    /// <summary>各点が着いているか（高さが <see cref="LocomotionParameters.GroundTolerance"/> 以内で、その体が床の接触を受けている）。</summary>
    public required IReadOnlyList<bool> Grounded
    {
        get => _grounded;
        init => _grounded = value;
    }

    private IReadOnlyList<bool> _grounded = [];

    /// <summary>
    /// 足 <paramref name="foot"/> の点を「着いていない」ことにした写し（床の力を配る側が、その足へ配らないようにする）。浮かせる足（踏み出す足、着地のあと揃える足）は
    /// 脚の関節の道が運ぶだけで床の力を出さないので、まだ床に触れている間に配りの中へ入れると、力がその足へ配られて消える（体重を受ける足が 0 になって落ちる）。
    /// </summary>
    internal LocomotionState WithoutFoot(int foot)
    {
        var copy = (LocomotionState)MemberwiseClone();
        var masked = new bool[Grounded.Count];
        for (var i = 0; i < masked.Length; i++)
        {
            masked[i] = Grounded[i] && Points[i].Foot != foot;
        }

        copy._grounded = masked;
        return copy;
    }

    /// <summary>体（剛体）ごとの、直前の物理の歩で床から受けた垂直抗力の<b>力積</b> [N·s]（ソルバーの 1 歩ぶん。力は ÷ 刻み。下位ステップ 1 の前提: 下位ステップが 2 以上だと 1 歩の最後の下位ステップの値）。</summary>
    public required IReadOnlyDictionary<int, float> BodyLoad { get; init; }

    /// <summary>足ごとの床からの垂直抗力の力積 [N·s]（<see cref="BodyLoad"/> と同じ。0 = 前足。長さは足の数）。</summary>
    public required float[] FootLoad { get; init; }

    /// <summary>支えの多角形（着いている点の凸包。XZ、反時計回り）。</summary>
    public required Vector2[] Support { get; init; }

    /// <summary>押せる範囲（支えの多角形を余裕だけ縮めたもの）。</summary>
    public required Vector2[] Pushable { get; init; }

    public int GroundedCount { get; init; }

    /// <summary>重心の水平の位置 (X, Z)。</summary>
    public Vector2 ComXZ => new(Com.X, Com.Z);

    /// <summary>
    /// <paramref name="fighter"/> のいまの状態を測る（人型の二足の体だけ: 足裏の点はつま先が尖らない足の箱から作る。四足は対象外）。<paramref name="floorY"/> は床（静的な面）の高さ。
    /// 着いている印は、各点の床からの高さ ≤ 許容 かつ、その剛体が直前の歩で床から垂直抗力を受けた、の両方（浮いた角へ力を配ると足が転がるだけ）。
    /// </summary>
    internal static LocomotionState Measure(Fighter fighter, float floorY, in LocomotionParameters parameters)
    {
        var world = fighter.World;
        var gravity = MathF.Abs(world.Gravity.Y);
        var mass = 0f;
        var com = Vector3.Zero;
        var momentum = Vector3.Zero;
        foreach (var id in fighter.AllParts)
        {
            if (!fighter.Owns(id))
            {
                continue;
            }

            var m = world.GetMass(id);
            var s = world.GetState(id);
            mass += m;
            com += s.Position * m;
            momentum += s.LinearVelocity * m;
        }

        mass = MathF.Max(1e-6f, mass);
        com /= mass;
        var velocity = momentum / mass;
        var spin = Vector3.Zero;
        foreach (var id in fighter.AllParts)
        {
            if (!fighter.Owns(id))
            {
                continue;
            }

            var m = world.GetMass(id);
            var s = world.GetState(id);
            spin += world.GetAngularMomentum(id) + Vector3.Cross(s.Position - com, s.LinearVelocity * m);
        }

        // 足裏の点（足ごと 8 点）。
        var half = fighter.HalfExtents.Foot;
        var points = new List<SolePoint>(16);
        var bodies = new List<int>(4);
        var legCount = fighter.LegCount;
        for (var foot = 0; foot < legCount; foot++)
        {
            var heel = fighter.HeelId(foot);
            var toe = fighter.ToeId(foot);
            var h = world.GetState(heel);
            var t = world.GetState(toe);
            points.AddRange(SoleGeometry.FootPoints(foot, heel, h.Position, h.Orientation, half, toe, t.Position, t.Orientation, fighter.Build.FourLegged));
            bodies.Add(heel);
            bodies.Add(toe);
        }

        // 各剛体が、直前の物理の歩で床（静的で上を向いた面）から受けた垂直抗力。
        var load = new Dictionary<int, float>();
        foreach (var contact in world.ContactForcesOn(bodies))
        {
            if (!contact.StaticB || contact.Normal.Y < 0.5f || !bodies.Contains(contact.A))
            {
                continue;
            }

            var n = MathF.Max(0f, Vector3.Dot(contact.Impulse, contact.Normal));
            load[contact.A] = (load.TryGetValue(contact.A, out var sum) ? sum : 0f) + n;
        }

        var footLoad = new float[legCount];
        for (var foot = 0; foot < legCount; foot++)
        {
            footLoad[foot] = (load.TryGetValue(fighter.HeelId(foot), out var a) ? a : 0f) + (load.TryGetValue(fighter.ToeId(foot), out var b) ? b : 0f);
        }

        var grounded = new List<bool>(points.Count);
        var groundedXZ = new List<Vector2>(points.Count);
        var weightedHeight = 0f;
        var weightSum = 0f;
        foreach (var p in points)
        {
            var height = p.Position.Y - floorY;
            var on = height <= parameters.GroundTolerance && load.TryGetValue(p.Body, out var l) && l > 0f;
            grounded.Add(on);
            if (on)
            {
                groundedXZ.Add(new Vector2(p.Position.X, p.Position.Z));
                weightedHeight += height * load[p.Body];
                weightSum += load[p.Body];
            }
        }

        // 名目の高さ: 目標の高さ（無ければ、いまの重心の床からの高さ）と、荷重で重みをつけた着いている足裏の高さの差。
        var soleHeight = weightSum > 0f ? weightedHeight / weightSum : 0f;
        var target = parameters.HeightTarget ?? (com.Y - floorY);
        var nominal = MathF.Max(parameters.MinNominalHeight, target - soleHeight);
        var omega = Dcm.Omega(nominal, gravity);
        var support = groundedXZ.Count == 0 ? [] : SoleGeometry.ConvexHull(groundedXZ.ToArray());
        var margin = parameters.CopMarginRatio * MathF.Min(half.X, half.Z);
        var pushable = support.Length == 0 ? [] : SoleGeometry.Inset(support, margin);
        return new LocomotionState
        {
            Mass = mass,
            Com = com,
            ComVelocity = velocity,
            AngularMomentum = spin,
            FloorY = floorY,
            NominalHeight = nominal,
            Omega = omega,
            Capture = Dcm.Capture(new Vector2(com.X, com.Z), new Vector2(velocity.X, velocity.Z), omega),
            Points = points,
            Grounded = grounded,
            BodyLoad = load,
            FootLoad = footLoad,
            Support = support,
            Pushable = pushable,
            GroundedCount = groundedXZ.Count,
        };
    }
}
