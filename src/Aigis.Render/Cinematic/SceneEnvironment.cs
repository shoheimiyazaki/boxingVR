using System.Collections.Immutable;
using System.Numerics;

namespace Aigis.Render.Cinematic;

/// <summary>
/// Everything the cinematic path (<see cref="CinematicPipeline"/>) needs to know about a place: sky, sun, fog, rain, wetness, lights and grade.
/// Set it on <see cref="SceneLighting.Environment"/> and the opaque scene is drawn by the deferred HDR path instead of the
/// ordinary forward one; leave it <see langword="null"/> (the default) and not one pixel of an existing scene changes.
/// <para>
/// Positions and lengths are in the space the scene is drawn in. <see cref="WorldScale"/> says how many of those units are one
/// metre: light falloff and fog are physical (inverse square, extinction per metre), so a doll-sized picture of a full-sized
/// place needs it to keep the full-sized place's look.
/// </para>
/// </summary>
public sealed record SceneEnvironment
{
    /// <summary>Most lights one frame may name (the uniform block's array).</summary>
    public const int MaxLights = 128;

    /// <summary>Most spot lights that may cast a shadow (the rest light without one).</summary>
    public const int MaxShadowedSpots = 3;

    /// <summary>Drawn units per metre.</summary>
    public float WorldScale { get; init; } = 1f;

    /// <summary>Seconds; drives rain, ripples and drifting haze. Nothing else reads a clock.</summary>
    public float Time { get; init; }

    /// <summary>Surface toward the sun (or moon).</summary>
    public Vector3 SunDirection { get; init; } = Vector3.UnitY;

    /// <summary>Linear colour of the sun.</summary>
    public Vector3 SunColor { get; init; } = Vector3.One;

    /// <summary>Radiance of a white surface facing the sun.</summary>
    public float SunIntensity { get; init; } = 1f;

    /// <summary>Width of the sun shadow's soft edge in shadow texels.</summary>
    public float SunSoftness { get; init; } = 1.5f;

    /// <summary>The box the sun's (and the rain's) shadow map covers.</summary>
    public Vector3 ShadowMin { get; init; } = new(-10f);

    /// <inheritdoc cref="ShadowMin"/>
    public Vector3 ShadowMax { get; init; } = new(10f);

    /// <summary>
    /// How far beyond that box, toward the light, things still cast into it (world units): a roof high above the picture shuts out the
    /// sun and the rain without the map having to grow, and lose its grain, to hold it.
    /// </summary>
    public float ShadowCasterReach { get; init; }

    /// <summary>
    /// The voxel bodies cast their own shadows here, so the unseen boxes that stand in for them on the ordinary path
    /// (<see cref="MaterialKind.ShadowCastOnly"/>) are passed over.
    /// </summary>
    public bool BodiesCastShadows { get; init; }

    /// <summary>The sky picture; also the ambient light and the reflections.</summary>
    public SkyPanorama? Sky { get; init; }

    /// <summary>Radians the sky is turned about the vertical.</summary>
    public float SkyRotation { get; init; }

    /// <summary>Brightness of the sky itself.</summary>
    public float SkyIntensity { get; init; } = 1f;

    /// <summary>Size of the sky's square cells in degrees (0 = smooth), so a world built of cubes stands under a sky of the same kind.</summary>
    public float SkyCellDegrees { get; init; }

    /// <summary>How much of the sky's light reaches surfaces as ambient (low indoors).</summary>
    public float SkyAmbient { get; init; } = 1f;

    /// <summary>How much of the sky shows in reflections that leave the screen (low indoors).</summary>
    public float SkyReflection { get; init; } = 1f;

    /// <summary>Linear ambient light added everywhere, whatever the sky (the light a room bounces around).</summary>
    public Vector3 Ambient { get; init; }

    /// <summary>Air.</summary>
    public FogSettings Fog { get; init; } = new();

    /// <summary>Water.</summary>
    public WeatherSettings Weather { get; init; } = new();

    /// <summary>The picture's exposure and colour.</summary>
    public GradeSettings Grade { get; init; } = new();

    /// <summary>Lamps, at most <see cref="MaxLights"/>.</summary>
    public ImmutableArray<EnvironmentLight> Lights { get; init; } = [];

    /// <summary>Cube size (drawn units) given to plain boxes that do not name their own; 0 leaves them smooth.</summary>
    public float DefaultVoxel { get; init; }

    /// <summary>Internal resolution over the output's, 1 to 2: 2 is four samples a pixel (for video, where time is free).</summary>
    public float Supersample { get; init; } = 1f;

    /// <summary>Throws when a value would put NaN or an over-long light list on the GPU.</summary>
    public void Validate()
    {
        if (Lights.IsDefault || Lights.Length > MaxLights)
        {
            throw new ArgumentException($"A scene environment holds at most {MaxLights} lights; got {(Lights.IsDefault ? "an uninitialised array" : Lights.Length)}.");
        }

        ReadOnlySpan<float> values =
        [
            WorldScale, Time, SunIntensity, SunSoftness, SkyRotation, SkyIntensity, SkyCellDegrees, SkyAmbient, SkyReflection, DefaultVoxel, Supersample,
            SunDirection.X, SunDirection.Y, SunDirection.Z, SunColor.X, SunColor.Y, SunColor.Z, Ambient.X, Ambient.Y, Ambient.Z,
            Fog.Density, Fog.HeightFalloff, Fog.BaseHeight, Fog.MaxOpacity, Fog.SunScatter, Fog.LightScatter, Fog.Anisotropy, Fog.MaxDistance,
            Weather.Wetness, Weather.Puddles, Weather.Ripples, Weather.Rain, Weather.Wind,
            Grade.Exposure, Grade.Contrast, Grade.Saturation, Grade.Temperature, Grade.Bloom,
        ];
        foreach (var value in values)
        {
            if (!float.IsFinite(value))
            {
                throw new ArgumentException("A scene environment value is not finite.");
            }
        }

        if (WorldScale <= 0f || SunDirection.LengthSquared() < 1e-8f || Supersample is < 0.25f or > 2f)
        {
            throw new ArgumentException("A scene environment needs a positive world scale, a sun direction and a supersample of 0.25 to 2.");
        }

        foreach (var light in Lights)
        {
            if (!float.IsFinite(light.Intensity) || !float.IsFinite(light.Position.LengthSquared()) || !float.IsFinite(light.Color.LengthSquared()) || !(light.Range > 0f))
            {
                throw new ArgumentException("An environment light needs finite values and a positive range.");
            }
        }
    }
}

/// <summary>The air: extinction per metre, thinning with height, and how strongly it catches light.</summary>
public sealed record FogSettings
{
    /// <summary>Extinction per metre at <see cref="BaseHeight"/>.</summary>
    public float Density { get; init; }

    /// <summary>How fast it thins with height, per metre (0 = the same everywhere).</summary>
    public float HeightFalloff { get; init; }

    /// <summary>Height (drawn units) where <see cref="Density"/> holds.</summary>
    public float BaseHeight { get; init; }

    /// <summary>The most it may hide (below 1 keeps far shapes readable).</summary>
    public float MaxOpacity { get; init; } = 1f;

    /// <summary>Multiplies the fog's colour, which is the blurred sky behind it.</summary>
    public Vector3 Tint { get; init; } = Vector3.One;

    /// <summary>Strength of the sun's shafts.</summary>
    public float SunScatter { get; init; } = 1f;

    /// <summary>Strength of the haze round lamps and in their cones.</summary>
    public float LightScatter { get; init; } = 1f;

    /// <summary>Forward scattering, 0 (even) to 0.9.</summary>
    public float Anisotropy { get; init; } = 0.6f;

    /// <summary>Metres the shafts are marched for.</summary>
    public float MaxDistance { get; init; } = 40f;
}

/// <summary>Rain and the water it leaves.</summary>
public sealed record WeatherSettings
{
    /// <summary>0 dry to 1 soaked: darker, glossier upward faces.</summary>
    public float Wetness { get; init; }

    /// <summary>Share of level ground under standing water, 0 to 1.</summary>
    public float Puddles { get; init; }

    /// <summary>Strength of the rings drops make on wet ground.</summary>
    public float Ripples { get; init; }

    /// <summary>Falling rain, 0 (none) to 1 (heavy). Kept out from under roofs by its own shadow map.</summary>
    public float Rain { get; init; }

    /// <summary>Sideways drift over fall.</summary>
    public float Wind { get; init; }
}

/// <summary>Exposure and colour grade, applied in linear light before the display curve.</summary>
public sealed record GradeSettings
{
    public float Exposure { get; init; } = 1f;

    public float Contrast { get; init; } = 1f;

    public float Saturation { get; init; } = 1f;

    /// <summary>Above 0 warmer, below 0 cooler.</summary>
    public float Temperature { get; init; }

    /// <summary>Colour multiplied into the dark end.</summary>
    public Vector3 Shadows { get; init; } = Vector3.One;

    /// <summary>Colour multiplied into the bright end.</summary>
    public Vector3 Highlights { get; init; } = Vector3.One;

    /// <summary>Share of the picture replaced by its glow.</summary>
    public float Bloom { get; init; } = 0.08f;
}

/// <summary>
/// A lamp. <paramref name="Intensity"/> is the radiance of a white surface facing it one metre away; it falls with the square of the distance
/// and is brought to zero at <paramref name="Range"/> (drawn units). With a <paramref name="Direction"/> it is a spot.
/// </summary>
/// <param name="Position">Where it hangs.</param>
/// <param name="Color">Linear colour.</param>
/// <param name="Intensity">Radiance at one metre.</param>
/// <param name="Range">Where it ends.</param>
/// <param name="Direction">The way a spot shines (zero: a point light).</param>
/// <param name="InnerCosine">Cosine of the half angle inside which a spot is full.</param>
/// <param name="OuterCosine">Cosine of the half angle where it ends.</param>
/// <param name="CastsShadow">Asks for one of the <see cref="SceneEnvironment.MaxShadowedSpots"/> spot shadow maps.</param>
/// <param name="Radius">Size of the lamp (drawn units): softens the near field and its highlight.</param>
/// <param name="Scatter">How visible its light is in the air.</param>
public readonly record struct EnvironmentLight(
    Vector3 Position,
    Vector3 Color,
    float Intensity,
    float Range,
    Vector3 Direction = default,
    float InnerCosine = 0.9f,
    float OuterCosine = 0.7f,
    bool CastsShadow = false,
    float Radius = 0.02f,
    float Scatter = 1f)
{
    /// <summary>Whether it is a spot.</summary>
    public bool IsSpot => Direction.LengthSquared() > 1e-8f;
}

/// <summary>What a surface's pattern is, for <see cref="CinematicSurface"/>. The last ones cut holes, so one box stands for open steelwork.</summary>
public enum SurfacePattern
{
    /// <summary>Plain.</summary>
    None = 0,

    /// <summary>A building front: rows of windows, some lit (<see cref="CinematicSurface.Amount"/> = the lit share).</summary>
    Facade = 1,

    /// <summary>Diagonal yellow and black warning stripes.</summary>
    Hazard = 2,

    /// <summary>Open truss: chords along the edges and crossed braces, holes between.</summary>
    Lattice = 3,

    /// <summary>Open square mesh (nets, fences); <see cref="CinematicSurface.Amount"/> = the mesh size in drawn units.</summary>
    Mesh = 4,

    /// <summary>Window panes: a grid of bars with dark glass between.</summary>
    Panes = 5,

    /// <summary>Corrugated sheet.</summary>
    Corrugated = 6,

    /// <summary>Brick courses.</summary>
    Brick = 7,

    /// <summary>Herringbone wood blocks.</summary>
    Herringbone = 8,
}

/// <summary>
/// How the cinematic path draws one instance (<see cref="PrimitiveInstance.Cinematic"/>). The ordinary path ignores it.
/// </summary>
/// <param name="Voxel">Cube size (drawn units); 0 = smooth, negative = the environment's default.</param>
/// <param name="Emission">Radiance of a self-lit surface (<see cref="MaterialKind.Emissive"/>); 0 uses the default.</param>
/// <param name="Pattern">What is drawn on it.</param>
/// <param name="Amount">The pattern's number (see <see cref="SurfacePattern"/>).</param>
/// <param name="Wet">Share of the weather's wetness it takes (0 under a roof).</param>
/// <param name="Turned">Turns its texture a quarter.</param>
public readonly record struct CinematicSurface(
    float Voxel = -1f,
    float Emission = 0f,
    SurfacePattern Pattern = SurfacePattern.None,
    float Amount = 0f,
    float Wet = 1f,
    bool Turned = false);
