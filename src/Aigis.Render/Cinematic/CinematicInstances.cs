using System.Numerics;
using System.Runtime.InteropServices;

namespace Aigis.Render.Cinematic;

/// <summary>One instance as the cinematic shaders read it. Mirrors <c>CinematicShaders.InstanceVertex</c>'s attributes 2 to 8.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct CinematicInstance
{
    public Vector4 Row0;
    public Vector4 Row1;
    public Vector4 Row2;
    public Vector4 Color;
    public Vector4 Surface;
    public Vector4 Extra;
    public Vector4 Shape;
}

/// <summary>Instances sharing one mesh, in the order: seen but casting nothing, seen and casting, casting from out of view.</summary>
internal readonly record struct CinematicBatch(PrimitiveKind Kind, MeshData? Mesh, int First, int SeenOnly, int SeenAndCasting, int CastingOnly)
{
    /// <summary>How many the picture draws, from <see cref="First"/>.</summary>
    public int Seen => SeenOnly + SeenAndCasting;

    /// <summary>First of those the shadow maps draw.</summary>
    public int FirstCaster => First + SeenOnly;

    /// <summary>How many the shadow maps draw.</summary>
    public int Casters => SeenAndCasting + CastingOnly;
}

/// <summary>Sorts a frame's instances into batches for the cinematic path. No Vulkan here, so it can be tested alone.</summary>
internal sealed class CinematicInstances
{
    /// <summary>Radiance of a self-lit surface that names none.</summary>
    public const float DefaultEmission = 3f;

    private const float DefaultRoughness = 0.72f;
    private const int KindCount = 4;
    private const int MeshFlag = 32;
    private const int TurnedFlag = 16;

    private enum Role : byte
    {
        Skipped,
        SeenOnly,
        SeenAndCasting,
        CastingOnly,
    }

    private readonly Dictionary<MeshData, int> _meshGroup = new(ReferenceEqualityComparer.Instance);
    private readonly List<(PrimitiveKind Kind, MeshData? Mesh)> _groups = [];
    private readonly List<CinematicBatch> _batches = [];
    private int[] _counts = [];
    private int[] _cursors = [];
    private Role[] _roles = [];
    private int[] _groupOf = [];
    private CinematicInstance[] _data = [];

    /// <summary>The batches of the last <see cref="Pack"/>.</summary>
    public IReadOnlyList<CinematicBatch> Batches => _batches;

    /// <summary>The packed instances.</summary>
    public ReadOnlySpan<CinematicInstance> Data => _data.AsSpan(0, Count);

    /// <summary>How many were packed.</summary>
    public int Count { get; private set; }

    /// <summary>Whether a material belongs to the opaque scene this path draws. The rest (glows, outlines, x-rays) stay with the ordinary pipelines.</summary>
    public static bool IsScene(MaterialKind material) => material is MaterialKind.Standard or MaterialKind.Emissive or MaterialKind.ShadowReceiveOnly;

    /// <summary>Packs a frame. Instances out of the camera's view stay as shadow casters.</summary>
    public void Pack(IReadOnlyList<PrimitiveInstance> instances, Matrix4x4 viewProjection, SceneEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(instances);
        ArgumentNullException.ThrowIfNull(environment);
        _meshGroup.Clear();
        _groups.Clear();
        _batches.Clear();
        for (var k = 0; k < KindCount; k++)
        {
            _groups.Add(((PrimitiveKind)k, null));
        }

        if (_roles.Length < instances.Count)
        {
            _roles = new Role[instances.Count * 2];
            _groupOf = new int[instances.Count * 2];
        }

        for (var i = 0; i < instances.Count; i++)
        {
            var instance = instances[i];
            _roles[i] = RoleOf(instance, viewProjection, environment.BodiesCastShadows);
            if (instance.Mesh is not { } mesh)
            {
                _groupOf[i] = (int)instance.Kind;
                continue;
            }

            if (!_meshGroup.TryGetValue(mesh, out var group))
            {
                group = _groups.Count;
                _groups.Add((instance.Kind, mesh));
                _meshGroup.Add(mesh, group);
            }

            _groupOf[i] = group;
        }

        var slots = _groups.Count * 3;
        if (_counts.Length < slots)
        {
            _counts = new int[slots * 2];
            _cursors = new int[slots * 2];
        }

        Array.Clear(_counts);
        for (var i = 0; i < instances.Count; i++)
        {
            if (_roles[i] != Role.Skipped)
            {
                _counts[(_groupOf[i] * 3) + (int)_roles[i] - 1]++;
            }
        }

        Count = 0;
        for (var g = 0; g < _groups.Count; g++)
        {
            var batch = new CinematicBatch(_groups[g].Kind, _groups[g].Mesh, Count, _counts[g * 3], _counts[(g * 3) + 1], _counts[(g * 3) + 2]);
            for (var s = 0; s < 3; s++)
            {
                _cursors[(g * 3) + s] = Count;
                Count += _counts[(g * 3) + s];
            }

            if (Count > batch.First)
            {
                _batches.Add(batch);
            }
        }

        if (_data.Length < Count)
        {
            _data = new CinematicInstance[Count * 2];
        }

        for (var i = 0; i < instances.Count; i++)
        {
            if (_roles[i] != Role.Skipped)
            {
                _data[_cursors[(_groupOf[i] * 3) + (int)_roles[i] - 1]++] = ToGpu(instances[i], environment);
            }
        }
    }

    private static Role RoleOf(in PrimitiveInstance instance, in Matrix4x4 viewProjection, bool bodiesCast)
    {
        if (instance.Material == MaterialKind.ShadowCastOnly)
        {
            return bodiesCast ? Role.Skipped : Role.CastingOnly;
        }

        if (!IsScene(instance.Material) || instance.Color.W <= 0f)
        {
            return Role.Skipped;
        }

        // A lamp sits inside its own glowing shape: were that shape to cast, the lamp would light nothing.
        var casts = instance.Material == MaterialKind.Standard;
        var (min, max) = instance.WorldBounds();
        return IsOutside(min, max, viewProjection)
            ? casts ? Role.CastingOnly : Role.Skipped
            : casts ? Role.SeenAndCasting : Role.SeenOnly;
    }

    /// <summary>Whether a box lies wholly beyond one of the view's planes.</summary>
    internal static bool IsOutside(Vector3 min, Vector3 max, in Matrix4x4 m)
    {
        var centre = 0.5f * (min + max);
        var half = 0.5f * (max - min);
        var x = new Vector4(m.M11, m.M21, m.M31, m.M41);
        var y = new Vector4(m.M12, m.M22, m.M32, m.M42);
        var z = new Vector4(m.M13, m.M23, m.M33, m.M43);
        var w = new Vector4(m.M14, m.M24, m.M34, m.M44);
        return Beyond(w + x, centre, half) || Beyond(w - x, centre, half) || Beyond(w + y, centre, half) || Beyond(w - y, centre, half)
            || Beyond(z, centre, half) || Beyond(w - z, centre, half);
    }

    private static bool Beyond(Vector4 plane, Vector3 centre, Vector3 half) =>
        (plane.X * centre.X) + (plane.Y * centre.Y) + (plane.Z * centre.Z) + plane.W
        + (MathF.Abs(plane.X) * half.X) + (MathF.Abs(plane.Y) * half.Y) + (MathF.Abs(plane.Z) * half.Z) < 0f;

    private static CinematicInstance ToGpu(in PrimitiveInstance instance, SceneEnvironment environment)
    {
        var m = instance.Model;
        var look = instance.Cinematic ?? new CinematicSurface();
        var plainBox = instance.Mesh is null && instance.Kind == PrimitiveKind.Cube;
        var voxel = look.Voxel >= 0f ? look.Voxel : plainBox ? environment.DefaultVoxel : 0f;
        var emission = instance.Material == MaterialKind.Emissive && look.Emission <= 0f && look.Pattern == SurfacePattern.None ? DefaultEmission : look.Emission;
        var finish = instance.Finish ?? new SurfaceFinish(DefaultRoughness, 0f);
        var layer = instance.TextureLayer < 0 ? 0f : instance.TextureInColour ? instance.TextureLayer + 1f : -(instance.TextureLayer + 1f);
        var flags = (int)look.Pattern + (look.Turned ? TurnedFlag : 0) + (instance.Mesh is null ? 0 : MeshFlag);
        var kind = instance.Mesh is not null ? 0f : instance.Kind switch { PrimitiveKind.Sphere => 1f, PrimitiveKind.Capsule => 2f, _ => 0f };
        return new CinematicInstance
        {
            Row0 = new Vector4(m.M11, m.M21, m.M31, m.M41),
            Row1 = new Vector4(m.M12, m.M22, m.M32, m.M42),
            Row2 = new Vector4(m.M13, m.M23, m.M33, m.M43),
            Color = instance.Color,
            Surface = new Vector4(finish.Roughness, finish.Metallic, layer, instance.TextureTileMetres > 0f ? instance.TextureTileMetres : 2f * environment.WorldScale),
            Extra = new Vector4(voxel, emission, flags, look.Amount),
            Shape = new Vector4(instance.Dimensions.X, instance.Dimensions.Y, kind, look.Wet),
        };
    }
}
