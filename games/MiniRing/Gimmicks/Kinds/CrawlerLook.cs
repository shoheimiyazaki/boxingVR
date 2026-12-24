using System.Numerics;
using Aigis.Render;
using MiniRing.Venues;

namespace MiniRing.Gimmicks.Kinds;

/// <summary>
/// 這う生き物の見た目（描画だけ）: 濡れた半透明の皮から腹の中身が透ける節、先に爪のある指のような脚、開いて閉じる丸い口と内向きの歯、まばたきのそろわない目。
/// ゲームのほかの体と同じく、小さな立方体で組む。
/// </summary>
internal static class CrawlerLook
{
    private static readonly SurfaceFinish Wet = new(0.12f, 0f);
    private static readonly SurfaceFinish Damp = new(0.35f, 0f);
    private static readonly Vector3 Skin = new(0.60f, 0.36f, 0.33f);
    private static readonly Vector3 Vein = new(0.27f, 0.14f, 0.30f);
    private static readonly Vector3 Belly = new(0.66f, 0.55f, 0.36f);
    private static readonly Vector3 Meal = new(0.42f, 0.02f, 0.03f);
    private static readonly Vector3 Gum = new(0.62f, 0.10f, 0.14f);
    private static readonly Vector3 Tooth = new(0.93f, 0.88f, 0.70f);
    private static readonly Vector3 Nail = new(0.36f, 0.22f, 0.12f);
    private static readonly Vector3 Corpse = new(0.45f, 0.42f, 0.36f);

    /// <summary>卵 <paramref name="i"/> の、巣の底からの位置。</summary>
    public static Vector3 Egg(int seed, int i)
    {
        var ring = i == 0 ? 0f : 0.045f + (0.055f * ((i - 1) / 6));
        var angle = (i * 2.399963f) + SeededUnit.At(seed, 9000 + i);
        return new Vector3(MathF.Sin(angle) * ring, 0.035f + (0.03f * MathF.Max(0f, 1f - (ring * 9f))), MathF.Cos(angle) * ring);
    }

    /// <summary>卵塊: 粘液の膜の上に、脈打つ半分透けた卵。中で折り畳まれた影が動き、出る前に激しく波打つ。出た後はしぼんだ殻。</summary>
    public static void WriteNest(int seed, Vector3 nest, float time, IReadOnlyList<Crawler> animals, List<PrimitiveInstance> into)
    {
        for (var k = 0; k < 26; k++)
        {
            var angle = SeededUnit.At(seed, 9100 + (k * 3)) * MathF.Tau;
            var r = 0.17f * MathF.Sqrt(SeededUnit.At(seed, 9101 + (k * 3)));
            var w = 0.02f + (0.035f * SeededUnit.At(seed, 9102 + (k * 3)));
            Cube(into, nest + new Vector3(MathF.Sin(angle) * r, 0.004f, MathF.Cos(angle) * r), Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle), new Vector3(w, 0.004f, w * 0.8f),
                Vector3.Lerp(new Vector3(0.45f, 0.40f, 0.20f), Vein, 0.5f * SeededUnit.At(seed, 9103 + k)), Wet);
        }

        for (var i = 0; i < animals.Count; i++)
        {
            var animal = animals[i];
            if (animal.First != 0 || animal.Hatch <= 0f)
            {
                continue; // 切れて分かれた後ろ半分は卵を持たない
            }

            var center = nest + Egg(seed, i);
            var left = animal.Hatch - time;
            var open = left <= 0f;
            var urge = Math.Clamp(1f - (left / 1.2f), 0f, 1f);
            var pulse = open ? 0.55f : 1f + (0.05f * MathF.Sin((time * 4f) + i)) + (0.12f * urge * MathF.Sin(time * 37f));
            const int cells = 40;
            for (var c = 0; c < cells; c++)
            {
                var y = 1f - (2f * (c + 0.5f) / cells);
                var around = c * 2.399963f;
                var flat = MathF.Sqrt(1f - (y * y));
                var way = new Vector3(MathF.Cos(around) * flat, y, MathF.Sin(around) * flat);
                if (open && y > 0.2f)
                {
                    continue;
                }

                var shadow = 0.5f + (0.5f * MathF.Sin((way.X * 5f) + (time * (2f + (6f * urge))) + (way.Y * 7f))); // 中で丸まった体の影
                Cube(into, center + (way * 0.034f * pulse), Quaternion.CreateFromAxisAngle(Vector3.UnitY, around), new Vector3(0.0125f),
                    Vector3.Lerp(new Vector3(0.86f, 0.72f, 0.48f), Vein * 0.6f, shadow * 0.75f), Wet);
            }
        }
    }

    public static void Write(Crawler animal, List<PrimitiveInstance> into)
    {
        var fade = animal.Mood == CrawlMood.Dead ? Math.Clamp(animal.InMood / 8f, 0f, 0.7f) : 0f;
        for (var i = animal.First; i <= animal.Last; i++)
        {
            Ring(animal, i, fade, into);
            if (i > animal.First && i < Crawler.Nodes - 2 && i % 2 == 1)
            {
                Legs(animal, i, fade, into);
            }
        }

        if (animal.First == 0)
        {
            Head(animal, fade, into);
        }

        if (animal.Last == Crawler.Nodes - 1)
        {
            Tail(animal, fade, into);
        }
    }

    private static (Vector3 Forward, Vector3 Up, Vector3 Side) Axes(Crawler animal, int i)
    {
        var forward = animal.At[Math.Max(i - 1, animal.First)] - animal.At[Math.Min(i + 1, animal.Last)];
        forward = forward.LengthSquared() > 1e-10f ? Vector3.Normalize(forward) : Vector3.UnitZ;
        var up = animal.Up[i] - (forward * Vector3.Dot(animal.Up[i], forward));
        up = up.LengthSquared() > 1e-6f ? Vector3.Normalize(up) : Vector3.Normalize(Vector3.Cross(forward, MathF.Abs(forward.X) < 0.9f ? Vector3.UnitX : Vector3.UnitZ));
        return (forward, up, Vector3.Cross(up, forward));
    }

    private static Quaternion Facing(Vector3 forward, Vector3 up, Vector3 side) =>
        Quaternion.CreateFromRotationMatrix(new Matrix4x4(side.X, side.Y, side.Z, 0f, up.X, up.Y, up.Z, 0f, forward.X, forward.Y, forward.Z, 0f, 0f, 0f, 0f, 1f));

    /// <summary>節 1 つ: 皮の立方体の輪を前後に 2 列（後ろの列が太く、節の段が出る）。背に血管、腹に食べた物の色が透ける。</summary>
    private static void Ring(Crawler animal, int i, float fade, List<PrimitiveInstance> into)
    {
        var (forward, up, side) = Axes(animal, i);
        var turn = Facing(forward, up, side);
        var u = i / (float)(Crawler.Nodes - 1);
        var gut = animal.Blood * MathF.Exp(-(u - 0.6f) * (u - 0.6f) / 0.16f);
        for (var row = 0; row < 2; row++)
        {
            var radius = animal.RadiusAt(i) * (row == 0 ? 0.88f : 1.04f);
            var center = animal.At[i] + (forward * animal.Spacing * (row == 0 ? 0.25f : -0.25f));
            const int cells = 10;
            var size = MathF.Max(0.006f, radius * MathF.Tau / cells * 1.08f);
            for (var c = 0; c < cells; c++)
            {
                var angle = (c + (0.5f * row)) * MathF.Tau / cells;
                var (s, k) = MathF.SinCos(angle);
                var out_ = (up * k) + (side * s);
                var under = Math.Clamp(-k, 0f, 1f);
                var vein = MathF.Sin((i * 1.9f) + (c * 2.7f)) > 0.72f ? 0.75f : 0f;
                var color = Vector3.Lerp(Vector3.Lerp(Skin, Vein, vein), Belly, under * 0.7f);
                // 透けた中身が、うねりに合わせて前後に動く。
                var slosh = 0.7f + (0.3f * MathF.Sin((animal.Time * 6f) - (i * 0.8f) + (c * 0.4f)));
                color = Vector3.Lerp(color, Meal, Math.Clamp(gut * slosh * 0.95f, 0f, 0.92f));
                color = Vector3.Lerp(color * (row == 0 ? 0.72f : 1f), Corpse, fade);
                Cube(into, center + (out_ * (radius - (size * 0.35f))), Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -angle), turn),
                    new Vector3(size, size * 0.8f, animal.Spacing * 0.56f), color, Wet);
            }
        }

        // 節ごとにまばらな、濡れた毛。
        if (i % 3 == 1)
        {
            for (var b = -1; b <= 1; b += 2)
            {
                var root = animal.At[i] + (up * animal.RadiusAt(i));
                var sway = side * ((b * 0.7f) + (0.25f * MathF.Sin((animal.Time * 11f) + i)));
                Stick(into, root, root + (Vector3.Normalize(up + sway - (forward * 0.6f)) * 0.016f), 0.0012f, Nail * 0.6f, Damp);
            }
        }
    }

    /// <summary>
    /// 1 対の脚: 指のような 3 節で、先に割れた爪。着いている足は、道の上のその場に残り、体が通り過ぎると持ち上がって前へ出る。波は後ろから前へ。
    /// 宙では、つかむ所を探して開いたり握ったりする。
    /// </summary>
    private static void Legs(Crawler animal, int i, float fade, List<PrimitiveInstance> into)
    {
        var (forward, up, side) = Axes(animal, i);
        var pinned = i < animal.Pinned && animal.Mood is not (CrawlMood.Loose or CrawlMood.Dead);
        var radius = animal.RadiusAt(i);
        for (var s = -1; s <= 1; s += 2)
        {
            var phase = (animal.Travelled / 0.055f) + (i * 0.17f) + (s > 0 ? 0.5f : 0f);
            phase -= MathF.Floor(phase);
            float reach, lift, spread;
            if (pinned)
            {
                const float swing = 0.35f;
                var stance = phase < 1f - swing;
                var v = stance ? phase / (1f - swing) : (phase - (1f - swing)) / swing;
                reach = stance ? 0.018f - (0.036f * v) : -0.018f + (0.036f * v);
                lift = stance ? 0f : 0.014f * MathF.Sin(v * MathF.PI);
                spread = 0.026f;
                // 止まっている間も、1 本ずつ勝手に足場を叩く。
                if (!animal.Moving && MathF.Sin((animal.Time * 9f) + (i * 2.3f) + s) > 0.86f)
                {
                    lift += 0.007f;
                }
            }
            else
            {
                var grasp = animal.Mood == CrawlMood.Dead && animal.InMood > 5f ? 1f : 0.5f + (0.5f * MathF.Sin((animal.Time * 15f) + (i * 1.1f) + (s * 0.9f)));
                (reach, lift, spread) = (0.01f * MathF.Sin((animal.Time * 11f) + i), -0.012f - (0.012f * grasp), 0.03f - (0.02f * grasp));
            }

            var hip = animal.At[i] + (side * s * radius * 0.8f) - (up * radius * 0.35f);
            var foot = animal.At[i] + (side * s * (radius + spread)) + (forward * reach) - (up * ((radius * 0.9f) + 0.004f)) + (up * lift);
            var knee = ((hip + foot) * 0.5f) + (up * (0.017f + (0.4f * MathF.Max(0f, lift)))) + (side * s * 0.004f);
            var ankle = Vector3.Lerp(knee, foot, 0.62f) + (up * 0.003f) + (side * s * 0.002f);
            var flesh = Vector3.Lerp(Vector3.Lerp(Skin, Gum, 0.18f), Corpse, fade);
            Stick(into, hip, knee, 0.0062f, flesh * 0.9f, Wet);
            Stick(into, knee, ankle, 0.0052f, flesh, Wet);
            Cube(into, knee, Facing(forward, up, side), new Vector3(0.0072f), Vector3.Lerp(flesh, Gum, 0.35f), Wet); // 赤い関節
            Stick(into, ankle, foot, 0.0034f, Vector3.Lerp(Nail, Corpse, fade * 0.5f), Damp);
        }
    }

    /// <summary>頭: 歯の輪が開いて閉じる丸い口、まばらな黒い目、口もとの触手。</summary>
    private static void Head(Crawler animal, float fade, List<PrimitiveInstance> into)
    {
        var (forward, up, side) = Axes(animal, 0);
        var at = animal.At[0] + (forward * 0.008f);
        var t = animal.Time;
        var gape = animal.Mood switch
        {
            CrawlMood.Feed => 0.45f + (0.55f * MathF.Abs(MathF.Sin(t * 13f))),
            CrawlMood.Coil => 1f,
            CrawlMood.Loose => 0.9f + (0.1f * MathF.Sin(t * 40f)),
            CrawlMood.Purge => 0.8f + (0.2f * MathF.Sin(t * 16f)),
            CrawlMood.Dead => 0.7f,
            _ => 0.3f + (0.2f * MathF.Max(0f, MathF.Sin(t * 5f))),
        };
        var radius = 0.0145f * (0.8f + (0.45f * gape));
        Cube(into, at + (forward * 0.002f), Facing(forward, up, side), new Vector3(radius * 1.3f, radius * 1.3f, 0.006f), new Vector3(0.12f, 0.005f, 0.015f), Wet); // のどの奥
        const int lips = 12;
        for (var k = 0; k < lips; k++)
        {
            var angle = k * MathF.Tau / lips;
            var (s, c) = MathF.SinCos(angle);
            var out_ = (up * c) + (side * s);
            var turn = Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -angle), Facing(forward, up, side));
            Cube(into, at + (out_ * radius) + (forward * 0.004f), turn, new Vector3(0.0085f, 0.0065f, 0.013f), Vector3.Lerp(Gum, Corpse, fade), Wet);
            // 内向きの歯が 2 列。外の列は口が開くと外へ反る。
            var outer = at + (out_ * radius * 0.95f) + (forward * 0.010f);
            Stick(into, outer, outer - (out_ * radius * (0.75f - (0.6f * gape))) + (forward * (0.006f + (0.008f * gape))), 0.0028f, Tooth, Wet);
            if (k % 2 == 0)
            {
                var inner = at + (out_ * radius * 0.62f) + (forward * 0.004f);
                Stick(into, inner, inner - (out_ * radius * 0.35f) + (forward * 0.005f), 0.0022f, Tooth * 0.85f, Wet);
            }
        }

        // 目: 左右で数も大きさもそろわず、ばらばらに閉じる。
        for (var e = 0; e < 7; e++)
        {
            var angle = -1.35f + (e * 0.43f) + (0.12f * MathF.Sin(e * 5.1f));
            var (s, c) = MathF.SinCos(angle);
            var out_ = (up * c) + (side * s);
            var size = 0.0032f + (0.0028f * MathF.Abs(MathF.Sin(e * 2.3f)));
            var blink = MathF.Sin((t * 1.7f) + (e * 2.1f)) > 0.93f || animal.Mood == CrawlMood.Dead;
            into.Add(new PrimitiveInstance(PrimitiveKind.Sphere, Matrix4x4.CreateTranslation(at + (out_ * 0.0175f) - (forward * (0.004f + (0.004f * (e % 3))))), new Vector3(size, 0f, 0f),
                new Vector4(blink ? Skin * 0.7f : new Vector3(0.015f, 0.01f, 0.02f), 1f), Finish: Wet));
        }

        // 触手: 味を探して、それぞれ勝手に動く。
        for (var f = 0; f < 6; f++)
        {
            var angle = f * MathF.Tau / 6f + 0.4f;
            var (s, c) = MathF.SinCos(angle);
            var out_ = (up * c) + (side * s);
            var from = at + (out_ * radius * 1.15f) + (forward * 0.004f);
            for (var j = 0; j < 4; j++)
            {
                var curl = MathF.Sin((t * (8f + f)) - (j * 1.1f) + (f * 1.7f));
                var twist = MathF.Cos((t * (6f + (f * 0.7f))) - (j * 0.9f) + f);
                var to = from + (Vector3.Normalize((forward * 0.9f) + (out_ * (0.6f + (0.7f * curl))) + (Vector3.Cross(forward, out_) * twist * 0.8f)) * 0.0085f);
                Stick(into, from, to, 0.0030f - (0.0005f * j), Vector3.Lerp(Gum, Skin, 0.25f * j), Wet);
                from = to;
            }
        }
    }

    /// <summary>尻: 2 本のふるえる産卵管。</summary>
    private static void Tail(Crawler animal, float fade, List<PrimitiveInstance> into)
    {
        var last = Crawler.Nodes - 1;
        var (forward, up, side) = Axes(animal, last);
        for (var s = -1; s <= 1; s += 2)
        {
            var from = animal.At[last] + (side * s * 0.003f);
            for (var j = 0; j < 3; j++)
            {
                var to = from + (Vector3.Normalize(-forward + (side * s * 0.35f) + (up * 0.5f * MathF.Sin((animal.Time * 14f) - j + s))) * 0.012f);
                Stick(into, from, to, 0.0036f - (0.0009f * j), Vector3.Lerp(Vein, Corpse, fade), Wet);
                from = to;
            }
        }
    }

    private static void Cube(List<PrimitiveInstance> into, Vector3 center, Quaternion turn, Vector3 size, Vector3 color, SurfaceFinish finish) =>
        into.Add(new PrimitiveInstance(PrimitiveKind.Cube, Matrix4x4.CreateScale(size) * Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation(center), Vector3.Zero, new Vector4(color, 1f), Finish: finish));

    /// <summary>2 点を結ぶ角棒。</summary>
    private static void Stick(List<PrimitiveInstance> into, Vector3 from, Vector3 to, float thick, Vector3 color, SurfaceFinish finish)
    {
        var span = to - from;
        var length = span.Length();
        if (length < 1e-5f)
        {
            return;
        }

        var forward = span / length;
        var side = Vector3.Normalize(Vector3.Cross(MathF.Abs(forward.Y) < 0.95f ? Vector3.UnitY : Vector3.UnitX, forward));
        Cube(into, (from + to) * 0.5f, Facing(forward, Vector3.Cross(forward, side), side), new Vector3(thick, thick, length + (thick * 0.5f)), color, finish);
    }
}
