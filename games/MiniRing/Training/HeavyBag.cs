using System.Numerics;
using Aigis.Physics;

namespace MiniRing.Training;

/// <summary>
/// サンドバッグの寸法と吊り方（実物大の物理の空間。docs/plans/BOXER_TRAINING_PLAN.md §1.2）。練習の場面（<see cref="TrainingScene"/>）だけに置く物で、
/// 試合・記録の世界には入らない。値はどれも実物のヘビーバッグから取った量で、倍率ではない。
/// </summary>
/// <param name="Mass">袋の質量 [kg]。45 kg は重量級の選手が打つ 100 lb のヘビーバッグ。35 kg（70 lb）では、ストレートの力積（約 30〜60 N·s）で袋が 40° 近く振れ、
/// 袋の後ろで見守るトレーナーに当たった（trainlab の動画、2026-12-11）。</param>
/// <param name="AnchorFrequency">袋の下の端を床へつなぐ留め紐（ジムの「バッグアンカー」: ゴムの紐で袋の下を床へ引く）の固さ [Hz]（Bepu の質量で割った振動数）。0 なら留めない。
/// 1.2 Hz は、袋の下の端を静止の位置へ引く紐で、打たれた袋が 1 往復ほどで戻る（揺れた袋を追いかけて拳の当たる所が毎回変わると、同じ技の 1 発ごとのばらつきが大きくなる）。
/// 紐を下の端の静止の位置へ引くばねとして扱う（床までの紐の長さ・ゴムの張りは持たない: 近道、docs/DEBT.md「サンドバッグの鎖と留め紐」）。</param>
/// <param name="AnchorDamping">留め紐の減衰比（ゴムの紐の内部の摩擦）。</param>
/// <param name="Radius">袋の半径 [m]。直径 35 cm（14 インチの袋）。人の胴の奥行きの半分（約 12 cm）より少し太い。</param>
/// <param name="Length">袋の長さ [m]。1.1 m（4 フィートの袋の詰め物の部分）。ひざの上から頭の上までを覆い、頭・胴のどちらへの拳も当たる。</param>
/// <param name="Bottom">袋の下の端の、リングの面からの高さ [m]。0.75 m で下の端は腰の少し下、上の端（1.85 m）は 175 cm の人の頭の上。</param>
/// <param name="Chain">袋の上の端から吊りの点までの鎖の長さ [m]。0.45 m。剛い棒の玉継ぎ手として扱う（鎖のたるみは無い: 近道、docs/DEBT.md「サンドバッグの鎖」）。</param>
/// <param name="Forward">リングの中心から袋を置く所までの、+Z への距離 [m]。0 = リングの真ん中。</param>
/// <param name="AngularDamping">袋の回りの減衰 [1/s]。詰め物の中の摩擦で、打たれて回った袋が数秒で止まる程度（実物の袋は回り続けない）。</param>
/// <param name="LinearDamping">袋の揺れの減衰 [1/s]。吊りの点の摩擦と空気。打たれて揺れた袋が 10 秒ほどかけて止まる（実物の袋を見た目で合わせた値）。</param>
public sealed record HeavyBagSpec(
    float Mass = 45f,
    float Radius = 0.175f,
    float Length = 1.1f,
    float Bottom = 0.75f,
    float Chain = 0.45f,
    float Forward = 0f,
    float AngularDamping = 0.6f,
    float LinearDamping = 0.15f,
    float AnchorFrequency = 1.2f,
    float AnchorDamping = 0.4f)
{
    /// <summary>ふつうのヘビーバッグ。</summary>
    public static HeavyBagSpec Standard { get; } = new();

    /// <summary>範囲を確かめた値（壊れた値で世界を作らない）。</summary>
    public HeavyBagSpec Validated()
    {
        static bool Positive(float v) => float.IsFinite(v) && v > 0f;
        if (!Positive(Mass) || !Positive(Radius) || !Positive(Length) || !Positive(Chain) || !float.IsFinite(Bottom) || Bottom < 0f
            || !float.IsFinite(Forward) || !float.IsFinite(AngularDamping) || AngularDamping < 0f || !float.IsFinite(LinearDamping) || LinearDamping < 0f
            || !float.IsFinite(AnchorFrequency) || AnchorFrequency < 0f || !float.IsFinite(AnchorDamping) || AnchorDamping < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(HeavyBagSpec), "サンドバッグの質量・寸法・高さは正の有限値、減衰は 0 以上にしてください。");
        }

        return this;
    }
}

/// <summary>
/// 練習の場面（<see cref="BoxingCorners.Training"/>）。null（既定）なら練習の物は何も置かない（試合の世界はそのまま）。
/// </summary>
/// <param name="Bag">吊るすサンドバッグ。null なら置かない。</param>
public sealed record TrainingScene(HeavyBagSpec? Bag = null)
{
    /// <summary>サンドバッグを 1 つ、リングの真ん中に吊るした場面。</summary>
    public static TrainingScene HeavyBag { get; } = new(HeavyBagSpec.Standard);
}

/// <summary>
/// 吊られたサンドバッグの見え方（<see cref="FighterSense.Bag"/>。練習の場面だけ）: 袋の軸の中心・軸の向き（上向きの単位）・半径・半分の長さ・中心の速度。
/// 練習の入力元（<see cref="BagWorkControl"/>）が、袋を「打つ相手」として見るために読む。
/// </summary>
public readonly record struct BagSense(Vector3 Center, Vector3 Axis, float Radius, float HalfLength, Vector3 Velocity)
{
    /// <summary>袋の軸の上で、高さ <paramref name="y"/>（ワールド）に最も近い点（袋の端で止める）。</summary>
    public Vector3 AxisPointAt(float y)
    {
        var along = Math.Clamp(Axis.Y > 1e-3f ? (y - Center.Y) / Axis.Y : 0f, -HalfLength * 0.9f, HalfLength * 0.9f);
        return Center + (Axis * along);
    }

    /// <summary>高さ <paramref name="y"/> で、<paramref name="from"/> の側を向いた袋の表面の点。</summary>
    public Vector3 SurfacePointAt(float y, Vector3 from)
    {
        var axis = AxisPointAt(y);
        var toward = (from - axis) with { Y = 0f };
        return toward.LengthSquared() > 1e-8f ? axis + (Vector3.Normalize(toward) * Radius) : axis;
    }
}

/// <summary>
/// 吊られたサンドバッグ（剛体の円柱 1 つ ＋ 吊りの点の玉継ぎ手）。世界ごと作り直される（ラウンドの作り直しで消える）。
/// 拳との接触は Bepu の接触だけ（打撃の判定・ダメージは無い）。袋に入った力積は <see cref="BagMeter"/> が接触の力積から読む。
/// </summary>
public sealed class HeavyBag
{
    private readonly PhysicsWorld _world;

    private HeavyBag(PhysicsWorld world, HeavyBagSpec spec, int body, int anchor, Vector3 pivot)
    {
        _world = world;
        Spec = spec;
        BodyId = body;
        AnchorId = anchor;
        Pivot = pivot;
    }

    public HeavyBagSpec Spec { get; }

    /// <summary>袋の剛体。</summary>
    public int BodyId { get; }

    /// <summary>吊りの点（当たりを持たない動かない玉）。</summary>
    public int AnchorId { get; }

    /// <summary>吊りの点（ワールド）。</summary>
    public Vector3 Pivot { get; }

    /// <summary>
    /// 袋を <paramref name="world"/> に吊る。<paramref name="surface"/> はリングの面の中心。袋は軸を鉛直に、吊りの点の真下に静止して始まる。
    /// </summary>
    public static HeavyBag Build(PhysicsWorld world, HeavyBagSpec spec, Vector3 surface)
    {
        ArgumentNullException.ThrowIfNull(world);
        spec = (spec ?? throw new ArgumentNullException(nameof(spec))).Validated();
        var center = surface + new Vector3(0f, spec.Bottom + (spec.Length * 0.5f), spec.Forward);
        var pivot = center + new Vector3(0f, (spec.Length * 0.5f) + spec.Chain, 0f);
        var body = world.AddDynamicCylinder(center, Quaternion.Identity, spec.Radius, spec.Length, spec.Mass);
        world.SetDamping(body, spec.LinearDamping, spec.AngularDamping);
        world.SetSleepThreshold(body, -1f); // 眠らせない（打たれる前に眠った袋が、起きる歩で 1 歩遅れないように）
        var anchor = world.AddKinematicSphere(pivot, 0.02f);
        world.SetCollisionEnabled(anchor, false);
        // 鎖: 吊りの点（錨の中心）と袋の上の端から鎖の長さだけ上の点を結ぶ玉継ぎ手（剛い棒の振り子）。30 Hz は袋の揺れ（約 0.6 Hz）よりずっと固く、鎖が伸びて見えない。
        world.AddBallSocket(anchor, body, Vector3.Zero, new Vector3(0f, (spec.Length * 0.5f) + spec.Chain, 0f), frequency: 30f, dampingRatio: 1f);
        if (spec.AnchorFrequency > 0f)
        {
            // 留め紐: 下の端の静止の位置（当たりを持たない動かない玉）へ、袋の下の端を柔らかいばねで引く。
            var bottom = center - new Vector3(0f, spec.Length * 0.5f, 0f);
            var strap = world.AddKinematicSphere(bottom, 0.02f);
            world.SetCollisionEnabled(strap, false);
            world.AddBallSocket(strap, body, Vector3.Zero, new Vector3(0f, -spec.Length * 0.5f, 0f), frequency: spec.AnchorFrequency, dampingRatio: spec.AnchorDamping);
        }

        return new HeavyBag(world, spec, body, anchor, pivot);
    }

    public BodyState State => _world.GetState(BodyId);

    /// <summary>袋の軸の向き（上向きの単位ベクトル）。</summary>
    public Vector3 Axis => Vector3.Normalize(Vector3.Transform(Vector3.UnitY, State.Orientation));

    /// <summary>袋の上の端の中心（鎖の付く所）。</summary>
    public Vector3 Top => State.Position + (Axis * (Spec.Length * 0.5f));

    /// <summary>今の見え方。</summary>
    public BagSense Sense()
    {
        var s = State;
        return new BagSense(s.Position, Axis, Spec.Radius, Spec.Length * 0.5f, s.LinearVelocity);
    }

    /// <summary>袋の運動エネルギー（並進 ＋ 回転）[J]。揺れの大きさを見るため。</summary>
    public float KineticEnergy
    {
        get
        {
            var s = State;
            var linear = 0.5f * Spec.Mass * s.LinearVelocity.LengthSquared();
            var spin = _world.GetAngularMomentum(BodyId);
            var rotational = 0.5f * Vector3.Dot(spin, s.AngularVelocity);
            return linear + rotational;
        }
    }
}
