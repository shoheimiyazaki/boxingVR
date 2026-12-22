using System.Numerics;

namespace Aigis.Render.Cinematic;

/// <summary>
/// A sky picture in linear light: equirectangular, from the zenith (row 0) down to <see cref="LowestElevation"/>. Also holds its own
/// light as nine spherical harmonics, computed once here, so the ambient light of a scene is the light of the sky it shows.
/// Pass the same instance every frame: the GPU copy is kept by reference.
/// </summary>
public sealed class SkyPanorama
{
    /// <summary>Share of the light at the horizon the ground below it is taken to send back up.</summary>
    private const float GroundAlbedo = 0.22f;

    /// <summary>Light left alone by the contrast of <see cref="Graded"/>.</summary>
    private const float GradePivot = 0.6f;

    private SkyPanorama(int width, int height, Vector3[] texels, float lowestElevation)
    {
        Width = width;
        Height = height;
        Texels = texels;
        LowestElevation = lowestElevation;
        Harmonics = Project(width, height, texels, lowestElevation);
    }

    /// <summary>Texels round the horizon.</summary>
    public int Width { get; }

    /// <summary>Texels from the zenith down.</summary>
    public int Height { get; }

    /// <summary>Elevation of the bottom row in radians (negative = below the horizon).</summary>
    public float LowestElevation { get; }

    /// <summary>Linear RGB, row 0 at the zenith.</summary>
    public IReadOnlyList<Vector3> Texels { get; }

    /// <summary>Irradiance over pi as nine spherical-harmonic coefficients (already convolved with the cosine lobe).</summary>
    public IReadOnlyList<Vector3> Harmonics { get; }

    /// <summary>
    /// Reads a picture whose channels hold <c>(x / (1 + x)) ^ (1 / 2.2)</c> of the linear light x: eight bits then span the dark
    /// clouds and the lit rim of a dusk sky. The row spacing equals the column spacing, so the height alone says how far down it goes.
    /// </summary>
    public static SkyPanorama FromEncoded(TextureData image)
    {
        ArgumentNullException.ThrowIfNull(image);
        var decode = new float[256];
        for (var i = 0; i < 256; i++)
        {
            var y = MathF.Pow(MathF.Min(i, 254) / 255f, 2.2f);
            decode[i] = y / (1f - y);
        }

        var texels = new Vector3[image.Width * image.Height];
        var rgba = image.Rgba;
        for (var i = 0; i < texels.Length; i++)
        {
            texels[i] = new Vector3(decode[rgba[i * 4]], decode[rgba[(i * 4) + 1]], decode[rgba[(i * 4) + 2]]);
        }

        return new SkyPanorama(image.Width, image.Height, texels, (MathF.PI * 0.5f) - (image.Height * 2f * MathF.PI / image.Width));
    }

    /// <summary>
    /// The same sky regraded: <paramref name="saturation"/> spreads each texel from its own grey, <paramref name="contrast"/> is a power
    /// about middle light (<see cref="GradePivot"/>), <paramref name="tint"/> multiplies. Its harmonics follow, so the light on things does too.
    /// </summary>
    public SkyPanorama Graded(float saturation, float contrast, Vector3 tint)
    {
        var texels = new Vector3[Width * Height];
        for (var i = 0; i < texels.Length; i++)
        {
            var c = Texels[i];
            var grey = Vector3.Dot(c, new Vector3(0.2126f, 0.7152f, 0.0722f));
            var spread = Vector3.Max(new Vector3(grey) + ((c - new Vector3(grey)) * saturation), Vector3.Zero);
            texels[i] = spread * tint * MathF.Pow(MathF.Max(grey, 1e-4f) / GradePivot, contrast - 1f);
        }

        return new SkyPanorama(Width, Height, texels, LowestElevation);
    }

    /// <summary>One colour everywhere (tests, and places with no sky).</summary>
    public static SkyPanorama Solid(Vector3 linear)
    {
        var texels = new Vector3[16 * 8];
        Array.Fill(texels, linear);
        return new SkyPanorama(16, 8, texels, -MathF.PI * 0.5f);
    }

    private static Vector3[] Project(int width, int height, Vector3[] texels, float lowest)
    {
        var sh = new Vector3[9];
        var step = Math.Max(1, width / 256);
        var horizonRow = Math.Clamp((int)(height * (MathF.PI * 0.5f) / ((MathF.PI * 0.5f) - lowest)) - 1, 0, height - 1);
        var ground = Vector3.Zero;
        for (var x = 0; x < width; x++)
        {
            ground += texels[(horizonRow * width) + x];
        }

        ground *= GroundAlbedo / width;
        var cell = 2f * MathF.PI * step / width;
        for (var elevation = (MathF.PI * 0.5f) - (cell * 0.5f); elevation > -MathF.PI * 0.5f; elevation -= cell)
        {
            var row = (int)(((MathF.PI * 0.5f) - elevation) / (2f * MathF.PI) * width);
            var solid = cell * cell * MathF.Cos(elevation);
            for (var x = 0; x < width; x += step)
            {
                var azimuth = (x + (step * 0.5f)) / width * 2f * MathF.PI;
                var d = Direction(azimuth, elevation);
                var light = row < height && elevation > 0f ? texels[(row * width) + x] : ground;
                light = Vector3.Min(light, new Vector3(20f)); // a sun disc belongs to the sun light, not to the ambient
                var basis = (ReadOnlySpan<float>)
                [
                    0.282095f, 0.488603f * d.Y, 0.488603f * d.Z, 0.488603f * d.X, 1.092548f * d.X * d.Y, 1.092548f * d.Y * d.Z,
                    0.315392f * ((3f * d.Z * d.Z) - 1f), 1.092548f * d.X * d.Z, 0.546274f * ((d.X * d.X) - (d.Y * d.Y)),
                ];
                for (var i = 0; i < 9; i++)
                {
                    sh[i] += light * (basis[i] * solid);
                }
            }
        }

        // Cosine lobe over pi: 1, 2/3, 1/4 by band.
        for (var i = 0; i < 9; i++)
        {
            sh[i] *= i == 0 ? 1f : i < 4 ? 2f / 3f : 0.25f;
        }

        return sh;
    }

    /// <summary>The direction a texel looks in; the shader's inverse is <c>SkyUv</c>.</summary>
    internal static Vector3 Direction(float azimuth, float elevation) =>
        new(MathF.Sin(azimuth) * MathF.Cos(elevation), MathF.Sin(elevation), -MathF.Cos(azimuth) * MathF.Cos(elevation));
}
