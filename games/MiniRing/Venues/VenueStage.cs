using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Numerics;
using Aigis.Render;
using Aigis.Render.Cinematic;

namespace MiniRing.Venues;

/// <summary>
/// 会場の見せ方（<see cref="VenueStaging"/>）を、描く部品・灯り・空気に組み立てる（描画だけ。試合に響かない）。
/// 動かない部品は会場と基準点ごとに 1 度だけ作って使い回す。部品は物理の空間（m）、<see cref="Environment"/> は表示の空間。
/// </summary>
public static class VenueStage
{
    private static readonly ConcurrentDictionary<(VenueStaging, Venue, Vector3), PrimitiveInstance[]> Sets = new();
    private static readonly SurfaceFinish PlainFinish = new(0.72f, 0f);

    /// <summary>会場の部品（<paramref name="pieces"/>、<see cref="Venue.Pieces"/> と同じ並び）に見た目を着せ、飾りを足す。</summary>
    public static IReadOnlyList<PrimitiveInstance> Dress(Venue venue, VenueStaging staging, IReadOnlyList<PrimitiveInstance> pieces, Vector3 surface)
    {
        ArgumentNullException.ThrowIfNull(venue);
        ArgumentNullException.ThrowIfNull(staging);
        ArgumentNullException.ThrowIfNull(pieces);
        if (pieces.Count != venue.Pieces.Count)
        {
            throw new ArgumentException($"会場 {venue.Id} の部品の見た目が {pieces.Count} 個で、部品の {venue.Pieces.Count} 個と合いません。", nameof(pieces));
        }

        return Sets.GetOrAdd((staging, venue, surface), _ => Build(venue, staging, pieces, surface));
    }

    private static PrimitiveInstance[] Build(Venue venue, VenueStaging staging, IReadOnlyList<PrimitiveInstance> pieces, Vector3 surface)
    {
        var set = new List<PrimitiveInstance>();
        for (var i = 0; i < pieces.Count; i++)
        {
            var piece = venue.Pieces[i];
            var look = SurfaceOf(staging, piece.Name).Over(new StageSurface { Look = piece.SurfaceLook, Tile = piece.Tile });
            if (look.Hide != true)
            {
                set.Add(Clothe(pieces[i], look));
            }
        }

        if (staging.Scenery)
        {
            AddScenery(venue, surface, set);
        }

        foreach (var box in staging.Boxes)
        {
            foreach (var at in Repeated(box.Repeat))
            {
                set.Add(Clothe(Shape(box, surface + V(box.Center) + at), box));
            }
        }

        foreach (var model in staging.Models)
        {
            AddModel(model, surface, set);
        }

        foreach (var city in staging.Cities)
        {
            AddCity(city, surface, set);
        }

        foreach (var scatter in staging.Scatters)
        {
            AddScatter(scatter, surface, set);
        }

        return [.. set];
    }

    private static readonly ConcurrentDictionary<StageMover, PrimitiveInstance[]> MoverSets = new(ReferenceEqualityComparer.Instance);

    /// <summary>動く物の見た目を、その物の今の位置と向き（物理の空間）で足す。見た目が無ければ偽。</summary>
    public static bool Move(VenueStaging? staging, string name, Vector3 center, Quaternion orientation, List<PrimitiveInstance> into)
    {
        ArgumentNullException.ThrowIfNull(into);
        if (staging is null || !staging.Movers.TryGetValue(name, out var mover))
        {
            return false;
        }

        var pose = Matrix4x4.CreateFromQuaternion(orientation) * Matrix4x4.CreateTranslation(center);
        foreach (var part in MoverSets.GetOrAdd(mover, Assemble))
        {
            into.Add(part with { Model = part.Model * pose });
        }

        return true;
    }

    private static PrimitiveInstance[] Assemble(StageMover mover)
    {
        var set = new List<PrimitiveInstance>();
        foreach (var box in mover.Boxes)
        {
            foreach (var at in Repeated(box.Repeat))
            {
                set.Add(Clothe(Shape(box, V(box.Center) + at), box));
            }
        }

        foreach (var model in mover.Models)
        {
            AddModel(model, Vector3.Zero, set);
        }

        return [.. set];
    }

    /// <summary>部品の名前に当たる見た目（<c>*</c> は前方一致）を上から重ねる。</summary>
    internal static StageSurface SurfaceOf(VenueStaging staging, string piece)
    {
        var look = new StageSurface();
        foreach (var (name, surface) in staging.Surfaces)
        {
            if (name.EndsWith('*') ? piece.StartsWith(name[..^1], StringComparison.Ordinal) : piece == name)
            {
                look = surface.Over(look);
            }
        }

        return look;
    }

    /// <summary>1 つの部品に面の見た目を着せる。</summary>
    internal static PrimitiveInstance Clothe(PrimitiveInstance instance, StageSurface look)
    {
        var dressed = instance;
        if (look.Color is { } c)
        {
            dressed = dressed with { Color = new Vector4(c[0], c[1], c[2], dressed.Color.W) };
        }

        if (look.Look is { } picture && picture != VenuePiece.NoLook)
        {
            dressed = RoomAssets.Instance.Surface(picture).Over(dressed, look.Tile ?? 2f);
        }

        var finish = dressed.Finish ?? PlainFinish;
        var emission = look.Emission ?? 0f;
        return dressed with
        {
            Finish = new SurfaceFinish(look.Rough ?? finish.Roughness, look.Metal ?? finish.Metallic),
            // 光る形は影を落とさない（中の灯りを塞がないように）。灯った窓の壁・窓は落とす。
            Material = emission > 0f && (look.Pattern ?? SurfacePattern.None) is not (SurfacePattern.Facade or SurfacePattern.Panes) ? MaterialKind.Emissive : dressed.Material,
            Cinematic = new CinematicSurface(
                look.Voxel is { } v ? v * DisplaySpace.WorldScale : -1f, emission, look.Pattern ?? SurfacePattern.None,
                look.Pattern == SurfacePattern.Facade ? look.Amount ?? 0.3f : (look.Amount ?? 0.1f) * DisplaySpace.WorldScale, look.Wet ?? 1f, look.Turned ?? false),
        };
    }

    private static PrimitiveInstance Shape(StageBox box, Vector3 at)
    {
        var half = V(box.Half);
        var turn = Turn(box.Pitch, box.Roll, box.Yaw) * Matrix4x4.CreateTranslation(at);
        return box.Shape switch
        {
            StageShape.Sphere => new PrimitiveInstance(PrimitiveKind.Sphere, Matrix4x4.CreateTranslation(at), new Vector3(half.X, 0f, 0f), Vector4.One),
            StageShape.Cylinder => new PrimitiveInstance(PrimitiveKind.Cylinder, Matrix4x4.CreateScale(half * 2f) * turn, Vector3.Zero, Vector4.One),
            _ => new PrimitiveInstance(PrimitiveKind.Cube, Matrix4x4.CreateScale(half * 2f) * turn, Vector3.Zero, Vector4.One),
        };
    }

    private static void AddScenery(Venue venue, Vector3 surface, List<PrimitiveInstance> into)
    {
        foreach (var item in venue.Scenery ?? [])
        {
            var model = RoomAssets.Instance.Scenery(item.Model);
            var (min, max) = model.Bounds;
            var pivot = new Vector3((min.X + max.X) * 0.5f, min.Y, (min.Z + max.Z) * 0.5f);
            var transform = Matrix4x4.CreateTranslation(-pivot) * Matrix4x4.CreateScale(item.Height / (max.Y - min.Y))
                * Matrix4x4.CreateRotationY(Radians(item.YawDegrees)) * Matrix4x4.CreateTranslation(surface + item.PositionVector);
            foreach (var part in model.Parts)
            {
                into.Add(new PrimitiveInstance(PrimitiveKind.Cube, transform, Vector3.Zero, part.Color, Mesh: part.Mesh));
            }
        }
    }

    private static void AddModel(StageModel item, Vector3 surface, List<PrimitiveInstance> into)
    {
        var model = StageAssets.Model(item.Model);
        var tint = item.Tint is { } t ? V(t) : Vector3.One;
        foreach (var at in Repeated(item.Repeat))
        {
            var transform = Matrix4x4.CreateScale(item.Scale) * Turn(item.Pitch, item.Roll, item.Yaw) * Matrix4x4.CreateTranslation(surface + V(item.Position) + at);
            foreach (var part in model.Parts)
            {
                var glows = part.Kind == StageModelKind.Glow && item.Glow > 0f;
                into.Add(new PrimitiveInstance(PrimitiveKind.Cube, transform, Vector3.Zero, new Vector4(Vector3.Min(part.Color * tint, Vector3.One), 1f),
                    glows ? MaterialKind.Emissive : MaterialKind.Standard, Mesh: part.Mesh)
                {
                    Finish = part.Kind == StageModelKind.Metal ? new SurfaceFinish(0.42f, 0.8f) : PlainFinish,
                    Cinematic = new CinematicSurface(model.Cell * item.Scale * DisplaySpace.WorldScale, glows ? item.Glow : 0f, Wet: item.Wet),
                });
            }
        }
    }

    private static void AddCity(StageCity city, Vector3 surface, List<PrimitiveInstance> into)
    {
        var random = new Random(city.Seed);
        float Between(float a, float b) => a + ((b - a) * random.NextSingle());
        for (var i = 0; i < city.Count; i++)
        {
            // 向きは等しく割って揺らし、近いほど低くする（奥の高いビルが見える）。
            var angle = Radians(city.From + ((city.To - city.From) * (i + random.NextSingle()) / city.Count));
            var depth = random.NextSingle();
            var distance = city.Near + ((city.Far - city.Near) * depth);
            var height = Between(city.Height[0], city.Height[1]) * (0.55f + (0.45f * depth));
            var (w, d) = (Between(city.Width[0], city.Width[1]), Between(city.Width[0], city.Width[1]));
            var yaw = angle + Radians(90f * random.Next(4)) + Between(-0.12f, 0.12f);
            var at = surface + new Vector3(MathF.Sin(angle) * distance, city.Base, MathF.Cos(angle) * distance);
            var color = city.Colors[random.Next(city.Colors.Length)];
            var look = new StageSurface { Color = color, Pattern = SurfacePattern.Facade, Amount = city.Lit * Between(0.4f, 1.5f), Emission = city.Emission, Voxel = 0.5f, Rough = 0.85f, Wet = 0.4f };
            void Block(float bw, float bh, float bd, float bottom, StageSurface surfaceLook) => into.Add(Clothe(new PrimitiveInstance(PrimitiveKind.Cube,
                Matrix4x4.CreateScale(bw, bh, bd) * Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateTranslation(at + new Vector3(0f, bottom + (bh * 0.5f), 0f)), Vector3.Zero, Vector4.One), surfaceLook));

            Block(w, height, d, 0f, look);
            var plain = look with { Pattern = SurfacePattern.None, Emission = 0f };
            Block(w + 0.6f, 0.9f, d + 0.6f, height, plain); // 屋上の縁
            Block(w * Between(0.2f, 0.5f), Between(2f, 5f), d * Between(0.2f, 0.5f), height, plain); // 塔屋
            if (random.NextSingle() < 0.35f)
            {
                Block(w * 0.65f, height * 0.25f, d * 0.65f, height, look); // 引っ込んだ上の階
            }

            if (height > city.Height[1] * 0.7f)
            {
                var top = height * 1.25f + 6f;
                Block(0.3f, top - height, 0.3f, height, plain);
                Block(0.9f, 0.9f, 0.9f, top, new StageSurface { Color = [1f, 0.12f, 0.06f], Emission = 6f, Voxel = 0f }); // 航空障害灯
            }
        }
    }

    private static void AddScatter(StageScatter scatter, Vector3 surface, List<PrimitiveInstance> into)
    {
        // 1 色を 1 つのメッシュにまとめる: 場面の部品はリプレイと窓が毎コマ写すので、破片を 1 個ずつ部品にすると写す量が何倍にもなる。
        var random = new Random(scatter.Seed);
        var half = V(scatter.Half);
        var center = surface + V(scatter.Center);
        var chips = new Dictionary<(int Colour, int Shade), List<float>>();
        for (var i = 0; i < scatter.Count; i++)
        {
            var x = (2f * random.NextSingle()) - 1f;
            var z = (2f * random.NextSingle()) - 1f;
            var y = (2f * random.NextSingle()) - 1f;
            if (scatter.Heap > 0f && (x * x) + (z * z) > 1f)
            {
                (x, z) = (x * 0.7f, z * 0.7f);
            }

            var size = scatter.Size[0] * MathF.Pow(scatter.Size[1] / scatter.Size[0], random.NextSingle() * random.NextSingle()); // 小さい物ほど多い
            var heap = scatter.Heap * MathF.Max(0f, 1f - MathF.Sqrt((x * x) + (z * z))) * random.NextSingle();
            var at = new Vector3(x * half.X, (y * half.Y) + heap + (size * scatter.Flat * 0.4f), z * half.Z);
            var dimensions = new Vector3(size * (0.6f + (0.8f * random.NextSingle())), size * scatter.Flat, size * (0.6f + (0.8f * random.NextSingle())));
            var tilt = scatter.Heap > 0f ? 50f : 14f;
            var turn = Turn(((2f * random.NextSingle()) - 1f) * tilt, ((2f * random.NextSingle()) - 1f) * tilt, random.NextSingle() * 360f);
            var key = (random.Next(scatter.Colors.Length), i % ChipShades.Length);
            if (!chips.TryGetValue(key, out var vertices))
            {
                chips.Add(key, vertices = []);
            }

            AddChip(vertices, dimensions, turn, at);
        }

        foreach (var ((colour, shade), vertices) in chips.OrderBy(c => c.Key))
        {
            float[] tone = [.. (scatter.Color ?? scatter.Colors[colour]).Select(c => MathF.Min(1f, c * ChipShades[shade]))];
            var mesh = new MeshData([.. vertices], "scatter");
            into.Add(Clothe(new PrimitiveInstance(PrimitiveKind.Cube, Matrix4x4.CreateTranslation(center), Vector3.Zero, Vector4.One) { Mesh = mesh }, scatter with { Color = tone, Voxel = 0f }));
        }
    }

    /// <summary>同じ色の破片の明るさのばらつき（割れた面の向きや汚れで、同じ材料でもそろわない）。</summary>
    private static readonly float[] ChipShades = [0.82f, 1f, 1.16f];

    private static readonly float[] ChipShape = PrimitiveMeshes.BuildCubeVertices();

    private static void AddChip(List<float> into, Vector3 dimensions, in Matrix4x4 turn, Vector3 at)
    {
        for (var v = 0; v < ChipShape.Length; v += MeshData.FloatsPerVertex)
        {
            var point = Vector3.Transform(new Vector3(ChipShape[v], ChipShape[v + 1], ChipShape[v + 2]) * dimensions, turn) + at;
            var normal = Vector3.TransformNormal(new Vector3(ChipShape[v + 3], ChipShape[v + 4], ChipShape[v + 5]), turn); // 箱の面は拡大しても向きが変わらない
            into.AddRange([point.X, point.Y, point.Z, normal.X, normal.Y, normal.Z]);
        }
    }

    /// <summary>この時刻の空・灯り・空気（表示の空間）。<paramref name="moving"/> は動く物の灯り（電車の前照灯など。物理の空間）。</summary>
    public static SceneEnvironment Environment(VenueStaging staging, Vector3 surface, float time, IEnumerable<EnvironmentLight>? moving = null, float supersample = 1f)
    {
        ArgumentNullException.ThrowIfNull(staging);
        var display = DisplaySpace.Standard;
        var lights = ImmutableArray.CreateBuilder<EnvironmentLight>();
        var index = 0;
        foreach (var light in staging.Lights)
        {
            foreach (var at in Repeated(light.Repeat))
            {
                var glow = light.Intensity * Alive(light, time, index++);
                if (glow > 0f)
                {
                    lights.Add(new EnvironmentLight(surface + V(light.Position) + at, Linear(light.Color), glow, light.Range,
                        light.Direction is { } d ? Vector3.Normalize(V(d)) : default,
                        MathF.Cos(Radians(light.Cone * 0.5f * 0.6f)), MathF.Cos(Radians(light.Cone * 0.5f)), light.Shadow, light.Radius, light.Scatter));
                }
            }
        }

        lights.AddRange(moving ?? []);
        for (var i = 0; i < lights.Count; i++)
        {
            var l = lights[i];
            lights[i] = l with { Position = display.Point(l.Position), Range = display.Length(l.Range), Radius = display.Length(l.Radius) };
        }

        // 灯りの上限を超えたら、後から足した（遠い・小さい）物から落とす。
        while (lights.Count > SceneEnvironment.MaxLights)
        {
            lights.RemoveAt(lights.Count - 1);
        }

        var sun = staging.Sun;
        var (azimuth, elevation) = (Radians(sun.Azimuth), Radians(sun.Elevation));
        var reach = display.Length(sun.ShadowReach);
        var centre = display.Point(surface);
        var grade = staging.Grade;
        var fog = staging.Fog;
        return new SceneEnvironment
        {
            WorldScale = DisplaySpace.WorldScale,
            BodiesCastShadows = true, // ボクセルの体と武器が自分で影を落とす
            Time = time,
            SunDirection = new Vector3(MathF.Sin(azimuth) * MathF.Cos(elevation), MathF.Sin(elevation), MathF.Cos(azimuth) * MathF.Cos(elevation)),
            SunColor = Linear(sun.Color),
            SunIntensity = sun.Intensity,
            SunSoftness = sun.Softness,
            ShadowMin = centre - new Vector3(reach, display.Length(5f), reach),
            ShadowMax = centre + new Vector3(reach, display.Length(6f), reach),
            ShadowCasterReach = display.Length(sun.CasterReach),
            Sky = staging.Sky is { } sky ? StageAssets.Sky(sky, staging.SkySaturation, staging.SkyContrast, V(staging.SkyTint)) : SolidSky(staging),
            SkyRotation = Radians(staging.SkyTurn),
            SkyIntensity = staging.SkyIntensity,
            SkyCellDegrees = staging.SkyCell,
            SkyAmbient = staging.SkyAmbient,
            SkyReflection = staging.SkyReflection,
            Ambient = V(staging.Ambient),
            Fog = new FogSettings
            {
                Density = fog.Density,
                HeightFalloff = fog.HeightFalloff,
                BaseHeight = centre.Y + display.Length(fog.BaseHeight),
                MaxOpacity = fog.MaxOpacity,
                Tint = V(fog.Tint),
                SunScatter = fog.SunScatter,
                LightScatter = fog.LightScatter,
                Anisotropy = fog.Anisotropy,
                MaxDistance = fog.MaxDistance,
            },
            Weather = staging.Weather,
            Grade = new GradeSettings
            {
                Exposure = grade.Exposure,
                Contrast = grade.Contrast,
                Saturation = grade.Saturation,
                Temperature = grade.Temperature,
                Shadows = V(grade.Shadows),
                Highlights = V(grade.Highlights),
                Bloom = grade.Bloom,
            },
            Lights = lights.ToImmutable(),
            DefaultVoxel = display.Length(staging.Voxel),
            Supersample = supersample,
        };
    }

    private static readonly ConcurrentDictionary<Vector3, SkyPanorama> SolidSkies = new();

    private static SkyPanorama SolidSky(VenueStaging staging) => SolidSkies.GetOrAdd(Linear(staging.SkyColor), SkyPanorama.Solid);

    /// <summary>空中の粒（物理の空間）。どの粒も時刻と番号だけで決まる。</summary>
    public static void WriteParticles(VenueStaging staging, Vector3 surface, float time, ICollection<ParticleInstance> into)
    {
        ArgumentNullException.ThrowIfNull(staging);
        ArgumentNullException.ThrowIfNull(into);
        var salt = 0;
        foreach (var e in staging.Emitters)
        {
            salt += 1000;
            for (var i = 0; i < e.Count; i++)
            {
                // 粒は寿命ごとに生まれ直す。周期があれば、周期の始めにまとめて生まれて 1 度だけ生きる。
                var birth = Hash(i, salt);
                var clock = e.Burst > 0f ? (time / e.Burst) + Hash(0, salt + 7) : (time / e.Life) + birth;
                var turn = (int)MathF.Floor(clock);
                var age = e.Burst > 0f ? ((clock - turn) * e.Burst) - (birth * 0.15f * e.Life) : (clock - turn) * e.Life;
                if (age < 0f || age >= e.Life)
                {
                    continue;
                }

                var seed = (turn * 131) + i;
                Vector3 Random3(int k) => new((2f * Hash(seed, salt + k)) - 1f, (2f * Hash(seed, salt + k + 1)) - 1f, (2f * Hash(seed, salt + k + 2)) - 1f);
                var velocity = V(e.Velocity) + (Random3(10) * e.Spread);
                var at = surface + V(e.Position) + (Random3(20) * V(e.Box)) + (velocity * age) - new Vector3(0f, 0.5f * e.Gravity * age * age, 0f);
                var u = age / e.Life;
                var fade = e.Opacity * MathF.Min(1f, u * 6f) * (1f - u);
                into.Add(new ParticleInstance(at, e.Size[0] + ((e.Size[1] - e.Size[0]) * u), new Vector4(V(e.Color), fade),
                    Hash(seed, salt + 30) * 6.283f, e.Additive ? ParticleBlend.Additive : ParticleBlend.Alpha));
            }
        }
    }

    private static float Alive(StageLight light, float time, int index)
    {
        var on = 1f;
        if (light.Blink > 0f)
        {
            on = ((time / light.Blink) + (index * 0.5f)) % 1f < 0.5f ? 1f : 0f;
        }

        if (light.Flicker > 0f)
        {
            var p = index * 2.4f;
            var wave = (0.5f * MathF.Sin((time * 9.1f) + p)) + (0.3f * MathF.Sin((time * 23.7f) + (2f * p))) + (0.2f * MathF.Sin((time * 41.3f) + (3f * p)));
            on *= 1f - (light.Flicker * (0.5f + (0.5f * wave)));
        }

        return on;
    }

    private static IEnumerable<Vector3> Repeated(float[][]? repeat)
    {
        IEnumerable<Vector3> all = [Vector3.Zero];
        foreach (var r in repeat ?? [])
        {
            all = all.SelectMany(at => Enumerable.Range(0, (int)r[0]).Select(k => at + (k * new Vector3(r[1], r[2], r[3]))));
        }

        return all;
    }

    private static Matrix4x4 Turn(float pitch, float roll, float yaw) =>
        Matrix4x4.CreateRotationX(Radians(pitch)) * Matrix4x4.CreateRotationZ(Radians(roll)) * Matrix4x4.CreateRotationY(Radians(yaw));

    private static float Radians(float degrees) => degrees * (MathF.PI / 180f);

    private static Vector3 V(float[] v) => new(v[0], v[1], v[2]);

    private static Vector3 Linear(float[] c)
    {
        static float One(float v) => v <= 0.04045f ? v / 12.92f : MathF.Pow((v + 0.055f) / 1.055f, 2.4f);
        return new Vector3(One(c[0]), One(c[1]), One(c[2]));
    }

    private static float Hash(int i, int salt)
    {
        var h = (uint)((i * 374761393) + (salt * 668265263));
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return (h & 0xFFFFFF) / (float)0x1000000;
    }
}
