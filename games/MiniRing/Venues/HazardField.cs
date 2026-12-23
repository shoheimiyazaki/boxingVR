using System.Numerics;

namespace MiniRing.Venues;

/// <summary>
/// 迫る物の危なさ（docs/plans/STAGES_PLAN.md §1.2「迫る物」、段 S1c）: 振れている鉄球の、これから <see cref="Horizon"/> 秒の通り道を先読みし、
/// 立ち位置ごとの危なさ（0..1）を連続の値で出す。足場の危なさ（<see cref="Terrain.Cost"/>）と同じ形の値で、ボットは 2 つを独立の危なさとして
/// 1 − (1 − 足場)(1 − 迫る物) に合わせて、同じ足運びの曲げ（<c>Bots.TerrainRead</c>）に通す。「鉄球が来たら逃げる」と場合分けしない。
/// <para>
/// 先読みは、今の球の位置と速さから、吊り点のまわりの長さ L の振り子（重力だけ。クレーンの運転と空気は入れない）を刻み <see cref="ForecastStep"/> で進めたもの。
/// 見えている物（球の位置・速さ・大きさ）と、見える吊り具の長さだけから出る（入力の側の読み。体の物理には響かない）。
/// </para>
/// </summary>
public sealed class HazardField
{
    /// <summary>先読みする長さ [s]: 振り子の半周期（L = 5 m で 2.2 s）より短く、一歩の踏み出し（0.3 s）の数倍。来る球からよける一歩を間に合わせる長さ。</summary>
    public const float Horizon = 1.2f;

    /// <summary>先読みの刻み [s]（球が 4 m/s で 0.2 m 進む: 球の半径ほど）。</summary>
    public const float ForecastStep = 0.05f;

    /// <summary>
    /// 体が通り道から離れていたい距離の尺度 [m]: 体の柱（胴の半分の幅 0.2 m ＋ 打たれて流れる一歩の半分 ≈ 0.15 m）。球の表面からこの距離で危なさが e⁻¹ に落ちる。
    /// </summary>
    public const float Clearance = 0.35f;

    /// <summary>
    /// 当たったときに体が傷む見込みの尺度 [J]: 球の運動エネルギーがこれで 1 − e⁻¹。床に落ちた衝撃で、立てなくなり始める大きさ（数百 J、docs/arena/falllab.md）。
    /// </summary>
    public const float EnergyScale = 300f;

    /// <summary>先の危なさを割り引く時間 [s]: この時間先に通る所は、今通る所の e⁻¹ 倍（遠い先は、そのときまでに動ける）。</summary>
    public const float Discount = 0.8f;

    /// <summary>体の柱の高さ [m]: 立っている面から、すね（0.1 m）から頭の上（1.8 m）まで。</summary>
    private const float ColumnLow = 0.1f;

    private const float ColumnHigh = 1.8f;

    /// <summary>先読みした通り道の 1 点: 球の中心・半径・その時の運動エネルギーの危なさ（0..1）× 時間の割り引き。</summary>
    private readonly record struct Sample(Vector3 Center, float Radius, float Weight);

    /// <summary>先読みしたプレスの板の 1 点: 板の箱（中心・半分の大きさ）とその時の重み（時間の割り引き）。</summary>
    private readonly record struct PlateSample(Vector3 Center, Vector3 Half, float Weight);

    /// <summary>電車の先読みの長さ [s]: 接近の手がかり（ベル・ヘッドライト）が出る長さ（会場の <see cref="VenueTrain.Warn"/>）より少し長い。球・板より長いのは、電車は遠くから決まった道を来て、避けるのに歩数が要るから。</summary>
    public const float TrainHorizon = 8f;

    /// <summary>電車の先読みの刻み [s]（電車は箱の長さ 10〜20 m で、1 刻み 3.5 m 進んでも通り道は途切れない）。</summary>
    public const float TrainStep = 0.25f;

    /// <summary>電車の先の危なさを割り引く時間 [s]: この時間先に通る所は e⁻¹ 倍（鉄球より長い: 電車は遠くから来て、通り道を出るのに数秒かかる（歩いて 2〜3 m ≈ 1〜2 s、ステップの足場がなければもっと）ので、手がかりが出た時点から逃げ始められるよう、来るまでの 7 s を割り引きすぎない）。</summary>
    public const float TrainDiscount = 6f;

    /// <summary>先読みした電車の 1 点: 箱（中心・半分の大きさ・向き）とその時の重み（時間の割り引き × 運動エネルギーの危なさ）。</summary>
    private readonly record struct TrainSample(Vector3 Center, Vector3 Half, Quaternion Inverse, float Weight);

    /// <summary>先読みした崩れる物の 1 点: 箱（中心・半分の大きさ・向きの逆）とその時の重み（運動エネルギーの危なさ × 時間の割り引き）。</summary>
    private readonly record struct LoadSample(Vector3 Center, Vector3 Half, Quaternion Inverse, float Weight);

    private readonly LoadSample[] _loads;
    private readonly Sample[] _samples;
    private readonly PlateSample[] _plates;
    private readonly TrainSample[] _trains;

    private HazardField(Sample[] samples, PlateSample[] plates, TrainSample[] trains, LoadSample[] loads)
    {
        _loads = loads;
        _samples = samples;
        _plates = plates;
        _trains = trains;
    }

    /// <summary>先読みした点の数（試験用）。</summary>
    public int Count => _samples.Length + _plates.Length + _trains.Length + _loads.Length;

    /// <summary>
    /// 鉄球の今の様子 <paramref name="swings"/> から、通り道を先読みする（重力 <paramref name="gravity"/>）。
    /// </summary>
    public static HazardField Forecast(IReadOnlyList<SwingView> swings, Vector3 gravity, IReadOnlyList<PressView>? presses = null, IReadOnlyList<TrainView>? trains = null,
        IReadOnlyList<LoadView>? loads = null)
    {
        ArgumentNullException.ThrowIfNull(swings);
        var steps = (int)MathF.Round(Horizon / ForecastStep);
        var samples = new List<Sample>(swings.Count * (steps + 1));
        foreach (var s in swings)
        {
            var length = Vector3.Distance(s.Center, s.Pivot);
            var position = s.Center;
            var velocity = s.Velocity;
            var pivot = s.Pivot;
            for (var k = 0; k <= steps; k++)
            {
                var t = k * ForecastStep;
                var energy = 0.5f * s.Mass * velocity.LengthSquared();
                var weight = (1f - MathF.Exp(-energy / EnergyScale)) * MathF.Exp(-t / Discount);
                samples.Add(new Sample(position, s.Radius, weight));

                // 振り子を 1 刻み進める: 重力で速さを変え、吊り具の長さの球面へ戻し、速さは動いた分から（半陰的）。
                var next = position + ((velocity + (gravity * ForecastStep)) * ForecastStep);
                pivot += s.PivotVelocity * ForecastStep; // 旋回しているクレーンの吊り点（止まっていれば動かない）
                var arm = next - pivot;
                next = pivot + (arm * (length / MathF.Max(arm.Length(), 1e-6f)));
                velocity = (next - position) / ForecastStep;
                position = next;
            }
        }

        var plates = new List<PlateSample>();
        foreach (var press in presses ?? [])
        {
            var rest = press.Center.Y + press.Depth; // 上がりきった板の中心の高さ
            var depth = press.Depth;
            var mode = press.Mode;
            var wait = mode switch
            {
                PressMode.Idle => TimeToFire(press),
                PressMode.Dwelling => press.Press.Dwell, // 止まっていた長さは見えない: 全部これからとみなす（危ない側）
                _ => 0f,
            };
            for (var k = 0; k <= steps; k++)
            {
                var t = k * ForecastStep;
                var center = new Vector3(press.Center.X, rest - depth, press.Center.Z);
                plates.Add(new PlateSample(center, press.Half, MathF.Exp(-t / Discount)));
                (mode, depth, wait) = AdvancePlate(press.Press, mode, depth, wait, ForecastStep);
            }
        }

        // 電車: 見える手がかり（走っている・ベルとヘッドライトが出ている）がある電車だけを先読みする。走っていれば今の箱の位置と速さから、まだ来ていなければ
        // 「先頭が関所へ着くまでの時間」（ベルの時刻表の残り）から、箱の中心の道のりを出す。電車の運動エネルギーは数 MJ なので、当たったときの危なさは 1 に飽和する。
        var forecastTrains = new List<TrainSample>();
        foreach (var view in trains ?? [])
        {
            if (!view.Running && !view.Cue)
            {
                continue;
            }

            var direction = view.Train.Direction;
            var danger = 1f - MathF.Exp(-view.Train.KineticEnergy / EnergyScale);
            for (var t = 0f; t <= TrainHorizon + 1e-4f; t += TrainStep)
            {
                var center = view.Running
                    ? view.Center + (direction * (view.Train.Speed * t))
                    : view.Gate + (direction * ((view.Train.Speed * (t - view.TimeToFront)) - view.Half.X));
                forecastTrains.Add(new TrainSample(center, view.Half, Quaternion.Conjugate(view.Orientation), danger * MathF.Exp(-t / TrainDiscount)));
            }
        }

        var falls = new List<LoadSample>();
        foreach (var load in loads ?? [])
        {
            ForecastLoad(load, gravity, steps, falls);
        }

        return new HazardField([.. samples], [.. plates], [.. forecastTrains], [.. falls]);
    }

    /// <summary>
    /// 崩れる物の先読み: 前触れの見えている物（支えが下がり傾き、粉がこぼれている）と、離れて動いている物だけ。いつ離れるかは見えないので、前触れの間は「今離れる」とみなす（危ない側）。
    /// いちばん低い角が床に載っていれば、その角のまわりに倒れる棒（θ'' = (3/4) g/L · sin θ、L は角から中心まで）、載っていなければ自由に落ちる箱として進める。
    /// </summary>
    private static void ForecastLoad(LoadView load, Vector3 gravity, int steps, List<LoadSample> into)
    {
        var speed = load.Velocity.Length();
        if (load.Phase == LoadPhase.Held || (load.Phase == LoadPhase.Released && speed < LoadStill))
        {
            return;
        }

        var g = gravity.Length();
        var (center, orientation) = (load.StartCenter, load.StartOrientation);
        var velocity = load.Phase == LoadPhase.Released ? load.Velocity : Vector3.Zero;
        var pivot = load.Supported ? LoadView.LowestPoint(center, orientation, load.Half) : center;
        var arm = center - pivot;
        var length = arm.Length();
        var lean = new Vector3(arm.X, 0f, arm.Z);
        var topples = load.Supported && lean.Length() > 1e-4f;
        if (load.Supported && !topples)
        {
            return; // 床に平らに載っている
        }

        var axis = topples ? Vector3.Normalize(Vector3.Cross(Vector3.UnitY, lean)) : Vector3.UnitY;
        var rate = topples ? Vector3.Dot(Vector3.Cross(arm, velocity), axis) / (length * length) : 0f;
        for (var k = 0; k <= steps; k++)
        {
            var pace = topples ? rate * length : velocity.Length();
            var weight = (1f - MathF.Exp(-0.5f * load.Mass * pace * pace / EnergyScale)) * MathF.Exp(-k * ForecastStep / Discount);
            into.Add(new LoadSample(center, load.Half, Quaternion.Conjugate(orientation), weight));
            if (topples)
            {
                var angle = MathF.Atan2(new Vector2(arm.X, arm.Z).Length(), arm.Y);
                if (angle > 0.5f * MathF.PI)
                {
                    return; // 倒れきった
                }

                rate += 0.75f * g / length * MathF.Sin(angle) * ForecastStep;
                var turn = Quaternion.CreateFromAxisAngle(axis, rate * ForecastStep);
                arm = Vector3.Transform(arm, turn);
                (center, orientation) = (pivot + arm, Quaternion.Normalize(turn * orientation));
            }
            else
            {
                velocity += gravity * ForecastStep;
                center += velocity * ForecastStep;
            }
        }
    }

    /// <summary>離れた物が止まったと見る速さ [m/s]。</summary>
    private const float LoadStill = 0.3f;

    /// <summary>上がりきって待つ板が、次に下り始めるまでの時間 [s]（予告のランプが点いていればその残り、そうでなければ次の周期の予告の後）。</summary>
    private static float TimeToFire(PressView press) =>
        press.Lamp ? press.Press.Warn - press.Clock : press.Press.Period - press.Clock + press.Press.Warn;

    /// <summary>板の動きを 1 刻み進める（<see cref="PressState"/> と同じ周期: 待つ → 下りる → 底で止まる → 上がる。押し止められる動きは先読みしない）。</summary>
    private static (PressMode Mode, float Depth, float Wait) AdvancePlate(VenuePress p, PressMode mode, float depth, float wait, float dt)
    {
        switch (mode)
        {
            case PressMode.Idle:
                wait -= dt;
                return wait <= 0f ? (PressMode.Descending, depth, 0f) : (mode, depth, wait);
            case PressMode.Descending:
                depth += p.DownSpeed * dt;
                return depth >= p.Stroke ? (PressMode.Dwelling, p.Stroke, p.Dwell) : (mode, depth, wait);
            case PressMode.Dwelling:
                wait -= dt;
                return wait <= 0f ? (PressMode.Rising, depth, 0f) : (mode, depth, wait);
            default:
                depth -= p.UpSpeed * dt;
                return depth <= 0f ? (PressMode.Idle, 0f, p.Period) : (mode, depth, wait);
        }
    }

    /// <summary>
    /// 立ち位置 <paramref name="p"/>（水平の位置）、立っている面の高さ <paramref name="standY"/> の危なさ（0..1）: 先読みの各点で、球の表面から体の柱
    /// （面の上 <see cref="ColumnLow"/>〜<see cref="ColumnHigh"/>）までの距離 d の近さ e^(−(d/<see cref="Clearance"/>)²) × その点の重み、のいちばん大きい値。
    /// </summary>
    public float Cost(Vector3 p, float standY)
    {
        var worst = 0f;
        foreach (var s in _samples)
        {
            if (s.Weight <= worst)
            {
                continue; // 重みより大きくはならない（結果は変わらない: 安い振り分け）
            }

            var dx = s.Center.X - p.X;
            var dz = s.Center.Z - p.Z;
            var dy = s.Center.Y - Math.Clamp(s.Center.Y, standY + ColumnLow, standY + ColumnHigh);
            var d = MathF.Max(0f, MathF.Sqrt((dx * dx) + (dy * dy) + (dz * dz)) - s.Radius);
            var near = MathF.Exp(-(d * d) / (Clearance * Clearance)) * s.Weight;
            worst = MathF.Max(worst, near);
        }

        // プレスの板: 体の柱から板の箱までの距離 d（水平は板の広がりの外側から、上下は柱の高さの範囲との隙間）。球と同じ e^(−(d/Clearance)²) × 時間の割り引き。
        foreach (var plate in _plates)
        {
            if (plate.Weight <= worst)
            {
                continue;
            }

            var dx = MathF.Max(0f, MathF.Abs(plate.Center.X - p.X) - plate.Half.X);
            var dz = MathF.Max(0f, MathF.Abs(plate.Center.Z - p.Z) - plate.Half.Z);
            var dy = MathF.Max(0f, MathF.Max((plate.Center.Y - plate.Half.Y) - (standY + ColumnHigh), (standY + ColumnLow) - (plate.Center.Y + plate.Half.Y)));
            var d2 = (dx * dx) + (dy * dy) + (dz * dz);
            worst = MathF.Max(worst, MathF.Exp(-d2 / (Clearance * Clearance)) * plate.Weight);
        }

        // 電車の箱: 体の柱から箱（向きを回した）までの距離 d。球・板と同じ e^(−(d/Clearance)²) × 重み。
        foreach (var train in _trains)
        {
            if (train.Weight <= worst)
            {
                continue;
            }

            var local = Vector3.Transform(new Vector3(p.X, train.Center.Y, p.Z) - train.Center, train.Inverse);
            var dx = MathF.Max(0f, MathF.Abs(local.X) - train.Half.X);
            var dz = MathF.Max(0f, MathF.Abs(local.Z) - train.Half.Z);
            var dy = MathF.Max(0f, MathF.Max((train.Center.Y - train.Half.Y) - (standY + ColumnHigh), (standY + ColumnLow) - (train.Center.Y + train.Half.Y)));
            var d2 = (dx * dx) + (dy * dy) + (dz * dz);
            worst = MathF.Max(worst, MathF.Exp(-d2 / (Clearance * Clearance)) * train.Weight);
        }

        // 崩れる物の箱: 体の柱の点から、箱の中心までの、辺ごとに（半分の大きさ ＋ Clearance）で測った隔たり u。箱の表面からの距離で測ると、大きな板の下のどこでも同じ危なさになって
        // 逃げる向きが出ない: 中ほどほど出るのに時間が要る（危ない）ので、中心で 1・縁から Clearance の所で e⁻¹ になる e^(−u²) を使う。
        foreach (var load in _loads)
        {
            if (load.Weight <= worst)
            {
                continue;
            }

            for (var k = 0; k <= LoadColumnSteps; k++)
            {
                var point = new Vector3(p.X, standY + ColumnLow + ((ColumnHigh - ColumnLow) * k / LoadColumnSteps), p.Z);
                var u = Vector3.Transform(point - load.Center, load.Inverse) / (load.Half + new Vector3(Clearance));
                worst = MathF.Max(worst, MathF.Exp(-u.LengthSquared()) * load.Weight);
            }
        }

        return worst;
    }

    /// <summary>体の柱を見る点の数 − 1（すねから頭まで 0.43 m おき: 板の厚さ ＋ <see cref="Clearance"/> の幅より細かい）。</summary>
    private const int LoadColumnSteps = 4;
}
