using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Replay;

namespace MiniRing.Presentation;

/// <summary>
/// リプレイに重ねる分析（<see cref="ReplayLayers"/> で 1 つずつ出し入れする）: 軌跡・速さ・当たった所・骨組み・手の目標・重心・間合い・足どり・向き・体の状態。
/// 体に隠れないよう、世界の点を今のカメラで画面へ写し、図形と文字で描く。見せる値はすべて走査が写した体の値（<see cref="ReplayMotionTrack"/>）で、
/// 再生の時刻から前へさかのぼって読む（止めても巻き戻しても同じ絵）。試合には触れない。
/// </summary>
public static class ReplayAnalysis
{
    /// <summary>軌跡の長さ・足どりの長さ・当たった印の残る時間 [試合の秒]。</summary>
    public const float TrailSeconds = 0.45f, FootpathSeconds = 6f, HitSeconds = 1.2f;

    /// <summary>速さの字を出す下限 [m/s]（構えの揺れや戻しでは出さない）と、最高の速さをさかのぼる時間 [s]。</summary>
    public const float LabelSpeed = 5f, SpeedWindow = 0.3f;

    /// <summary>軌跡がいちばん明るくなる速さ [m/s]。</summary>
    private const float BrightSpeed = 10f;

    /// <summary>つなぐ骨の長さの上限 [m]（千切れて離れた部位へ線を引かない）。</summary>
    private const float LongestBone = 0.75f;

    /// <summary>重心の真下が、両足を結ぶ線からこの距離 [m] までなら足の上に乗っていると見る（足の幅の半分ほど）。</summary>
    public const float OnFeet = 0.15f;

    private static readonly Vector4 White = new(1f, 1f, 1f, 1f);
    private static readonly Vector4 Gold = new(1f, 0.82f, 0.3f, 1f);
    private static readonly Vector4 Green = new(0.4f, 1f, 0.55f, 1f);
    private static readonly Vector4 Shade = new(0f, 0f, 0f, 0.6f);

    private static readonly Vector4[] SeatColors =
    [
        new(1f, 0.36f, 0.3f, 1f), new(0.35f, 0.62f, 1f, 1f), new(0.45f, 0.95f, 0.5f, 1f),
        new(1f, 0.85f, 0.35f, 1f), new(0.85f, 0.5f, 1f, 1f), new(0.4f, 0.95f, 0.95f, 1f),
    ];

    private static readonly (ReplayPoint A, ReplayPoint B)[] Bones =
    [
        (ReplayPoint.Head, ReplayPoint.Chest), (ReplayPoint.Chest, ReplayPoint.Pelvis),
        (ReplayPoint.LeftShoulder, ReplayPoint.RightShoulder), (ReplayPoint.LeftHip, ReplayPoint.RightHip),
        (ReplayPoint.LeftShoulder, ReplayPoint.LeftElbow), (ReplayPoint.LeftElbow, ReplayPoint.LeftHand), (ReplayPoint.LeftHand, ReplayPoint.LeftTip),
        (ReplayPoint.RightShoulder, ReplayPoint.RightElbow), (ReplayPoint.RightElbow, ReplayPoint.RightHand), (ReplayPoint.RightHand, ReplayPoint.RightTip),
        (ReplayPoint.LeftHip, ReplayPoint.LeftKnee), (ReplayPoint.LeftKnee, ReplayPoint.LeftAnkle),
        (ReplayPoint.RightHip, ReplayPoint.RightKnee), (ReplayPoint.RightKnee, ReplayPoint.RightAnkle),
    ];

    /// <summary>席の色（赤・青・追加）。</summary>
    public static Vector4 SeatColor(int seat) => SeatColors[(seat % SeatColors.Length + SeatColors.Length) % SeatColors.Length];

    /// <summary>描く物を <paramref name="shapes"/>・<paramref name="text"/> に足す。<paramref name="screen"/> は 3D の写る画面全体。</summary>
    public static void Draw(List<UiShapeDraw> shapes, List<ScreenTextDraw> text, ReplayLayers layers, ReplayMotionTrack track, float time,
        IReadOnlyList<string> names, Matrix4x4 viewProjection, Vector2 screen)
    {
        ArgumentNullException.ThrowIfNull(shapes);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(names);
        if ((layers & ReplayLayers.Analysis) == 0) { return; }
        var poses = track.At(time);
        if (poses.Count == 0) { return; }
        var pen = new Pen(shapes, text, viewProjection, screen);
        if (layers.HasFlag(ReplayLayers.Footpath)) { Footpath(pen, track, time, poses.Count); }
        if (layers.HasFlag(ReplayLayers.Range)) { Range(pen, poses); }
        if (layers.HasFlag(ReplayLayers.Balance)) { foreach (var pose in poses) { Balance(pen, pose); } }
        if (layers.HasFlag(ReplayLayers.Skeleton)) { for (var i = 0; i < poses.Count; i++) { Skeleton(pen, poses[i], SeatColor(i)); } }
        if (layers.HasFlag(ReplayLayers.Look)) { for (var i = 0; i < poses.Count; i++) { Look(pen, poses[i], SeatColor(i)); } }
        if (layers.HasFlag(ReplayLayers.Targets)) { foreach (var pose in poses) { Targets(pen, pose); } }
        if ((layers & (ReplayLayers.Trails | ReplayLayers.Speeds)) != 0) { Strikes(pen, track, time, poses.Count, layers); }
        if (layers.HasFlag(ReplayLayers.Hits)) { Hits(pen, track.Hits(time - HitSeconds, time), time); }
        if (layers.HasFlag(ReplayLayers.Actions)) { for (var i = 0; i < poses.Count; i++) { Action(pen, poses[i], SeatColor(i)); } }
        if (layers.HasFlag(ReplayLayers.Condition)) { Conditions(shapes, text, poses, names, screen); }
    }

    /// <summary>手（武器を握っていれば切っ先）の、時刻 <paramref name="time"/> までの <paramref name="window"/> 秒の最高の速さ [m/s] と、その場所。</summary>
    public static (float Speed, Vector3 At) PeakSpeed(IReadOnlyList<(float Time, ReplayPose[] Poses)> samples, int seat, ReplayPoint point, float time, float window)
    {
        ArgumentNullException.ThrowIfNull(samples);
        var best = (Speed: 0f, At: Vector3.Zero);
        for (var i = 1; i < samples.Count; i++)
        {
            if (samples[i].Time < time - window || Step(samples, i, seat, point) is not { } step) { continue; }
            if (step.Speed > best.Speed) { best = (step.Speed, step.To); }
        }

        return best;
    }

    /// <summary>重心の真下が両足を結ぶ線から離れた距離 [m]（水平）。</summary>
    public static float OffFeet(ReplayPose pose)
    {
        ArgumentNullException.ThrowIfNull(pose);
        static Vector2 Flat(Vector3 v) => new(v.X, v.Z);
        var (a, b, p) = (Flat(pose[ReplayPoint.LeftAnkle]), Flat(pose[ReplayPoint.RightAnkle]), Flat(pose[ReplayPoint.CenterOfMass]));
        var line = b - a;
        var t = line.LengthSquared() > 1e-6f ? Math.Clamp(Vector2.Dot(p - a, line) / line.LengthSquared(), 0f, 1f) : 0f;
        return Vector2.Distance(p, a + (line * t));
    }

    private static (Vector3 From, Vector3 To, float Speed)? Step(IReadOnlyList<(float Time, ReplayPose[] Poses)> samples, int i, int seat, ReplayPoint point)
    {
        var (t0, before) = samples[i - 1];
        var (t1, after) = samples[i];
        if (seat >= before.Length || seat >= after.Length || before[seat].Find(point) is not { } a || after[seat].Find(point) is not { } b) { return null; }
        var length = Vector3.Distance(a, b);
        return length > ReplayMotionTrack.JumpDistance ? null : (a, b, length / MathF.Max(1e-4f, t1 - t0));
    }

    private static void Strikes(Pen pen, ReplayMotionTrack track, float time, int seats, ReplayLayers layers)
    {
        var samples = track.Between(time - TrailSeconds, time);
        for (var seat = 0; seat < seats; seat++)
        {
            var color = SeatColor(seat);
            for (var side = 0; side < 2; side++)
            {
                var pose = samples.Count > 0 && seat < samples[^1].Poses.Length ? samples[^1].Poses[seat] : null;
                if (pose is null) { continue; }
                var hasTip = pose.Find(ReplayPoint.LeftTip + side) is not null;
                if (!hasTip && pose.WeaponTip is not null) { continue; } // 両手で 1 本を握る: 添えた手の道は切っ先の道に任せる
                var point = (hasTip ? ReplayPoint.LeftTip : ReplayPoint.LeftHand) + side;
                if (layers.HasFlag(ReplayLayers.Trails))
                {
                    for (var i = 1; i < samples.Count; i++)
                    {
                        if (Step(samples, i, seat, point) is not { } step) { continue; }
                        var fresh = 1f - ((time - samples[i].Time) / TrailSeconds);
                        var fast = Math.Clamp(step.Speed / BrightSpeed, 0f, 1f);
                        // 速いほど白く太い。遅い動き（構えの揺れ）はほとんど見えない。
                        pen.Line(step.From, step.To, Vector4.Lerp(color, White, 0.35f * fast) with { W = fresh * (0.1f + (0.85f * fast)) }, 2f + (9f * fast * fresh));
                    }
                }

                if (layers.HasFlag(ReplayLayers.Speeds) && PeakSpeed(samples, seat, point, time, SpeedWindow) is { Speed: >= LabelSpeed } peak)
                {
                    pen.Label(peak.At, $"{peak.Speed * 3.6f:0} km/h", 18f, White, new Vector2(0f, -26f));
                }
            }
        }
    }

    private static void Hits(Pen pen, IReadOnlyList<ReplayHit> hits, float time)
    {
        for (var i = 0; i < hits.Count; i++)
        {
            var hit = hits[i];
            var age = (time - hit.Time) / HitSeconds;
            var strength = Math.Clamp(MathF.Sqrt(MathF.Max(0f, hit.Energy)) / 14f, 0.15f, 1f); // 200 J で最大
            if (pen.At(hit.Point) is not { } p) { continue; }
            var size = 10f + (46f * strength * (0.45f + (0.55f * MathF.Min(1f, age * 5f)))); // 当たった瞬間に広がる輪
            pen.Shapes.Add(new UiShapeDraw(p, new Vector2(size), default, new Vector4(size * 0.5f), SeatColor(hit.Attacker) with { W = 1f - age }, 2f + (2f * strength)));
            // 刃は 1 回の振りで何度も触れるので、字は同じ打ちの中でいちばん強い所にだけ付ける。
            var strongest = true;
            for (var k = 0; k < hits.Count && strongest; k++)
            {
                strongest = k == i || hits[k].Attacker != hit.Attacker || MathF.Abs(hits[k].Time - hit.Time) > 0.2f
                    || hits[k].Energy < hit.Energy || (hits[k].Energy == hit.Energy && k > i);
            }

            if (strongest)
            {
                pen.Label(hit.Point, $"{Audio.Broadcast.ZoneName(hit.Zone)}  {hit.Energy:0} J", 17f, Gold with { W = 1f - (age * age) }, new Vector2(0f, -(size * 0.5f) - 22f - (14f * age)));
            }
        }
    }

    private static void Skeleton(Pen pen, ReplayPose pose, Vector4 color)
    {
        foreach (var (a, b) in Bones)
        {
            if (pose.Find(a) is not { } from || pose.Find(b) is not { } to) { continue; }
            var weapon = b is ReplayPoint.LeftTip or ReplayPoint.RightTip;
            if (!weapon && Vector3.Distance(from, to) > LongestBone) { continue; }
            pen.Line(from, to, (weapon ? White : Vector4.Lerp(color, White, 0.35f)) with { W = 0.9f }, 3f);
            pen.Dot(from, 7f, color);
            pen.Dot(to, weapon ? 5f : 7f, color);
        }
    }

    private static void Targets(Pen pen, ReplayPose pose)
    {
        if (pose.Down) { return; } // 倒れている間の手には、狙いが無い
        for (var side = 0; side < 2; side++)
        {
            if (pose.Find(ReplayPoint.LeftTarget + side) is not { } target || pose.Find(ReplayPoint.LeftHand + side) is not { } hand) { continue; }
            pen.Line(hand, target, Green with { W = 0.55f }, 2f);
            pen.Ring(target, 13f, Green, 2f);
        }
    }

    private static void Balance(Pen pen, ReplayPose pose)
    {
        var floor = pose.FloorHeight;
        var center = pose[ReplayPoint.CenterOfMass];
        var below = center with { Y = floor };
        var color = OffFeet(pose) <= OnFeet ? Green : new Vector4(1f, 0.55f, 0.2f, 1f);
        var (left, right) = (pose[ReplayPoint.LeftAnkle] with { Y = floor }, pose[ReplayPoint.RightAnkle] with { Y = floor });
        pen.Line(left, right, White with { W = 0.5f }, 2f);
        pen.Dot(left, 8f, White);
        pen.Dot(right, 8f, White);
        pen.Line(center, below, color with { W = 0.7f }, 2f);
        pen.Dot(center, 13f, color);
        pen.Ring(below, 15f, color, 2.5f);
    }

    private static void Range(Pen pen, IReadOnlyList<ReplayPose> poses)
    {
        for (var i = 0; i < poses.Count; i++)
        {
            if (poses[i].Down) { continue; }
            var center = poses[i][ReplayPoint.Pelvis] with { Y = poses[i].FloorHeight };
            var reach = poses[i].Reach;
            const int segments = 40;
            for (var k = 0; k < segments; k += 2) // 破線の円 = 届く距離
            {
                Vector3 On(int s) => center + (reach * new Vector3(MathF.Cos(MathF.Tau * s / segments), 0f, MathF.Sin(MathF.Tau * s / segments)));
                pen.Line(On(k), On(k + 1), SeatColor(i) with { W = 0.55f }, 2f);
            }
        }

        if (poses.Count != 2) { return; } // 3 人以上は組が決まらないので、距離の線は 1 対 1 だけ
        var floor = MathF.Min(poses[0].FloorHeight, poses[1].FloorHeight);
        var (a, b) = (poses[0][ReplayPoint.Pelvis] with { Y = floor }, poses[1][ReplayPoint.Pelvis] with { Y = floor });
        pen.Line(a, b, White with { W = 0.8f }, 2.5f);
        pen.Label((a + b) * 0.5f, $"{Vector3.Distance(a, b):0.0} m", 18f, White, new Vector2(0f, 6f));
    }

    private static void Footpath(Pen pen, ReplayMotionTrack track, float time, int seats)
    {
        var samples = track.Between(time - FootpathSeconds, time);
        const int stride = 6; // 60 枚/秒 → 0.1 秒ごとの点で足りる
        for (var seat = 0; seat < seats; seat++)
        {
            for (var i = stride; i < samples.Count; i += stride)
            {
                var (before, after) = (samples[i - stride].Poses, samples[i].Poses);
                if (seat >= before.Length || seat >= after.Length) { continue; }
                var a = before[seat][ReplayPoint.Pelvis] with { Y = before[seat].FloorHeight };
                var b = after[seat][ReplayPoint.Pelvis] with { Y = after[seat].FloorHeight };
                if (Vector3.Distance(a, b) > ReplayMotionTrack.JumpDistance) { continue; }
                pen.Line(a, b, SeatColor(seat) with { W = 0.75f * (1f - ((time - samples[i].Time) / FootpathSeconds)) }, 3f);
            }
        }
    }

    private static void Look(Pen pen, ReplayPose pose, Vector4 color)
    {
        var from = pose[ReplayPoint.Head] + (pose.Look * 0.12f);
        var to = from + (pose.Look * 0.5f);
        pen.Line(from, to, color with { W = 0.85f }, 2.5f);
        pen.Dot(to, 8f, color);
    }

    private static void Action(Pen pen, ReplayPose pose, Vector4 color)
    {
        if (pose.Action.Length > 0) { pen.Label(pose[ReplayPoint.Head] + new Vector3(0f, 0.2f, 0f), pose.Action, 20f, Vector4.Lerp(color, White, 0.45f), new Vector2(0f, -30f)); }
    }

    /// <summary>画面の左右の端の中ほどに、体の図（部位の残った力の色）と、出血・脈。</summary>
    private static void Conditions(List<UiShapeDraw> shapes, List<ScreenTextDraw> text, IReadOnlyList<ReplayPose> poses, IReadOnlyList<string> names, Vector2 screen)
    {
        const float width = 118f, height = 176f;
        for (var i = 0; i < poses.Count; i++)
        {
            var pose = poses[i];
            var left = i % 2 == 0;
            var center = new Vector2(left ? 14f + (width * 0.5f) : screen.X - 14f - (width * 0.5f), (screen.Y * 0.47f) + (i / 2 * (height + 10f)));
            shapes.Add(UiShapeDraw.Rounded(center, new Vector2(width, height), 8f, new Vector4(0.03f, 0.04f, 0.06f, 0.72f)));
            var top = center.Y - (height * 0.5f);
            var name = i < names.Count ? names[i] : "";
            text.Add(new ScreenTextDraw(name, new Vector2(center.X, top + 6f), MathF.Min(15f, 104f / MathF.Max(1f, ReplayHud.TextWidth(name, 1f))), SeatColor(i), TextAnchor.Center));
            // 正面から見た図: 本人の右は、見る人の左。
            void Part(ReplayBodyRegion region, float x, float y, float w, float h) =>
                shapes.Add(UiShapeDraw.Rounded(new Vector2(center.X + x, top + 28f + y), new Vector2(w, h), 3f, ConditionColor(pose.Condition[(int)region])));
            Part(ReplayBodyRegion.Head, 0f, 9f, 17f, 18f);
            Part(ReplayBodyRegion.Chest, 0f, 33f, 30f, 26f);
            Part(ReplayBodyRegion.Pelvis, 0f, 55f, 26f, 14f);
            Part(ReplayBodyRegion.RightArm, -23f, 40f, 10f, 40f);
            Part(ReplayBodyRegion.LeftArm, 23f, 40f, 10f, 40f);
            Part(ReplayBodyRegion.RightLeg, -8f, 85f, 12f, 42f);
            Part(ReplayBodyRegion.LeftLeg, 8f, 85f, 12f, 42f);
            text.Add(new ScreenTextDraw(string.Create(CultureInfo.InvariantCulture, $"出血 {100f * pose.BloodLoss:0}%  脈 {pose.HeartRate:0}"), new Vector2(center.X, top + height - 24f), 13f, White, TextAnchor.Center));
        }
    }

    /// <summary>残った力の色: 1 = 緑、半分 = 黄、0 = 赤。</summary>
    public static Vector4 ConditionColor(float value)
    {
        var v = Math.Clamp(value, 0f, 1f);
        var (red, yellow, green) = (new Vector4(0.9f, 0.16f, 0.12f, 0.95f), new Vector4(0.95f, 0.78f, 0.2f, 0.95f), new Vector4(0.3f, 0.75f, 0.4f, 0.95f));
        return v < 0.5f ? Vector4.Lerp(red, yellow, v * 2f) : Vector4.Lerp(yellow, green, (v - 0.5f) * 2f);
    }

    /// <summary>物理の空間の点を、今のカメラの画面へ描くペン。</summary>
    private sealed class Pen(List<UiShapeDraw> shapes, List<ScreenTextDraw> text, Matrix4x4 viewProjection, Vector2 screen)
    {
        private readonly List<(Vector2 Center, Vector2 Size)> _labels = [];

        public List<UiShapeDraw> Shapes => shapes;

        public Vector2? At(Vector3 physics)
        {
            if (!Camera.TryWorldToScreen(viewProjection, DisplaySpace.Standard.Point(physics), screen, out var p)) { return null; }
            const float margin = 200f;
            return p.X > -margin && p.Y > -margin && p.X < screen.X + margin && p.Y < screen.Y + margin ? p : null;
        }

        /// <summary>線（図形は回せないので、太さの間隔で並べた丸で描く）。</summary>
        public void Line(Vector3 from, Vector3 to, Vector4 color, float width)
        {
            if (color.W < 0.03f || At(from) is not { } a || At(to) is not { } b) { return; }
            var count = Math.Clamp((int)MathF.Ceiling(Vector2.Distance(a, b) / MathF.Max(1.5f, width * 0.6f)), 1, 160);
            for (var i = 0; i < count; i++)
            {
                shapes.Add(UiShapeDraw.Rounded(Vector2.Lerp(a, b, (i + 0.5f) / count), new Vector2(width), width * 0.5f, color));
            }
        }

        public void Dot(Vector3 at, float size, Vector4 color)
        {
            if (At(at) is { } p) { shapes.Add(UiShapeDraw.Rounded(p, new Vector2(size), size * 0.5f, color)); }
        }

        public void Ring(Vector3 at, float size, Vector4 color, float line)
        {
            if (At(at) is { } p) { shapes.Add(new UiShapeDraw(p, new Vector2(size), default, new Vector4(size * 0.5f), color, line)); }
        }

        /// <summary>読める下地を敷いた字（<paramref name="offset"/> は点から字の上端の中央まで [px]）。</summary>
        public void Label(Vector3 at, string label, float size, Vector4 color, Vector2 offset)
        {
            if (color.W < 0.3f || At(at) is not { } p) { return; } // 消えかけの字は、場所を取るだけなので出さない
            var place = p + offset;
            var box = new Vector2(ReplayHud.TextWidth(label, size) + 14f, size * 1.4f);
            // 先に置いた字と重なるなら、その上へ積む。
            for (var tries = 0; tries < 8; tries++)
            {
                var center = place + new Vector2(0f, size * 0.62f);
                var hit = _labels.FindIndex(l => MathF.Abs(l.Center.X - center.X) * 2f < l.Size.X + box.X && MathF.Abs(l.Center.Y - center.Y) * 2f < l.Size.Y + box.Y);
                if (hit < 0) { break; }
                place.Y = _labels[hit].Center.Y - ((_labels[hit].Size.Y + box.Y) * 0.5f) - 2f - (size * 0.62f);
            }

            _labels.Add((place + new Vector2(0f, size * 0.62f), box));
            shapes.Add(UiShapeDraw.Rounded(place + new Vector2(0f, size * 0.62f), box, 5f, Shade with { W = Shade.W * color.W }));
            text.Add(new ScreenTextDraw(label, place, size, color, TextAnchor.Center));
        }
    }
}
