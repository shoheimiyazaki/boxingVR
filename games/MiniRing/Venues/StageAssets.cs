using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;
using Aigis.Render;
using Aigis.Render.Cinematic;
using MiniRing.Voxels;

namespace MiniRing.Venues;

/// <summary>マスの立体の 1 色ぶん。</summary>
/// <param name="Mesh">面（m、底の真ん中が原点）。</param>
/// <param name="Color">色。</param>
/// <param name="Kind">つや消し・金属・光る。</param>
public readonly record struct StageModelPart(MeshData Mesh, Vector3 Color, StageModelKind Kind);

public enum StageModelKind
{
    Matte,
    Metal,
    Glow,
}

/// <summary>飾りの立体（.vox から）。</summary>
/// <param name="Parts">色ごとの面。</param>
/// <param name="Cell">マスの大きさ [m]。</param>
/// <param name="Size">大きさ [m]。</param>
public sealed record StageModelMesh(IReadOnlyList<StageModelPart> Parts, float Cell, Vector3 Size)
{
    /// <summary>色番号がここから金属、<see cref="FirstGlow"/> から光る色（tools/stage-assets/voxelize.py と同じ）。</summary>
    public const int FirstMetal = 128;

    public const int FirstGlow = 224;

    /// <summary>.vox（Z が上、1 モデル、名前は <c>名前@マスの大きさ</c>）を、色ごとの面にする。同じ色の隣り合う面は 1 枚にまとめる。</summary>
    public static StageModelMesh From(VoxScene scene, string name)
    {
        ArgumentNullException.ThrowIfNull(scene);
        if (scene.Models.Count != 1 || scene.Models[0].Name.Split('@') is not [_, var cellText]
            || !float.TryParse(cellText, NumberStyles.Float, CultureInfo.InvariantCulture, out var cell) || cell <= 0f)
        {
            throw new InvalidDataException($"会場のモデル {name}.vox は、名前が「名前@マスの大きさ」のモデル 1 つにしてください。");
        }

        var model = scene.Models[0];
        // 絵の空間（Y が上）: x = vox の x、y = vox の z、z = −vox の y。
        var size = (X: model.Size.X, Y: model.Size.Z, Z: model.Size.Y);
        byte At(int x, int y, int z) => x < 0 || y < 0 || z < 0 || x >= size.X || y >= size.Y || z >= size.Z ? (byte)0 : model.At(x, size.Z - 1 - z, y);
        var origin = new Vector3(-(size.X / 2), 0f, -(size.Z / 2)); // マスの継ぎ目が原点を通る（シェーダーのマス目と合う）
        var vertices = new Dictionary<byte, List<float>>();
        int[] extent = [size.X, size.Y, size.Z];
        var p = new int[3];
        for (var axis = 0; axis < 3; axis++)
        {
            var (u, v) = ((axis + 1) % 3, (axis + 2) % 3);
            var mask = new byte[extent[u] * extent[v]];
            foreach (var side in (ReadOnlySpan<int>)[-1, 1])
            {
                for (var layer = 0; layer < extent[axis]; layer++)
                {
                    for (var j = 0; j < extent[v]; j++)
                    {
                        for (var i = 0; i < extent[u]; i++)
                        {
                            (p[axis], p[u], p[v]) = (layer, i, j);
                            var here = At(p[0], p[1], p[2]);
                            p[axis] += side;
                            mask[(j * extent[u]) + i] = At(p[0], p[1], p[2]) == 0 ? here : (byte)0;
                        }
                    }

                    Merge(mask, extent[u], extent[v], (color, i, j, w, h) =>
                    {
                        if (!vertices.TryGetValue(color, out var list))
                        {
                            vertices.Add(color, list = []);
                        }

                        Vector3 Corner(int a, int b)
                        {
                            Span<float> q = stackalloc float[3];
                            (q[axis], q[u], q[v]) = (layer + (side > 0 ? 1 : 0), i + (a * w), j + (b * h));
                            return (new Vector3(q[0], q[1], q[2]) + origin) * cell;
                        }

                        var normal = axis switch { 0 => Vector3.UnitX, 1 => Vector3.UnitY, _ => Vector3.UnitZ } * side;
                        foreach (var (a, b) in side > 0 ? [(0, 0), (1, 0), (1, 1), (0, 0), (1, 1), (0, 1)] : (ReadOnlySpan<(int, int)>)[(0, 0), (1, 1), (1, 0), (0, 0), (0, 1), (1, 1)])
                        {
                            var at = Corner(a, b);
                            list.AddRange([at.X, at.Y, at.Z, normal.X, normal.Y, normal.Z]);
                        }
                    });
                }
            }
        }

        return new StageModelMesh(
            [.. vertices.OrderBy(p => p.Key).Select(p => new StageModelPart(
                new MeshData([.. p.Value], $"{name}:{p.Key}"), Rgb(scene.Palette[p.Key]),
                p.Key >= FirstGlow ? StageModelKind.Glow : p.Key >= FirstMetal ? StageModelKind.Metal : StageModelKind.Matte))],
            cell, new Vector3(size.X, size.Y, size.Z) * cell);
    }

    private static void Merge(byte[] mask, int width, int height, Action<byte, int, int, int, int> emit)
    {
        for (var j = 0; j < height; j++)
        {
            for (var i = 0; i < width;)
            {
                var color = mask[(j * width) + i];
                if (color == 0)
                {
                    i++;
                    continue;
                }

                var w = 1;
                while (i + w < width && mask[(j * width) + i + w] == color)
                {
                    w++;
                }

                var h = 1;
                while (j + h < height && mask.AsSpan(((j + h) * width) + i, w).IndexOfAnyExcept(color) < 0)
                {
                    h++;
                }

                for (var k = 0; k < h; k++)
                {
                    mask.AsSpan(((j + k) * width) + i, w).Clear();
                }

                emit(color, i, j, w, h);
                i += w;
            }
        }
    }

    private static Vector3 Rgb(uint rgba) => new Vector3(rgba & 0xFF, (rgba >> 8) & 0xFF, (rgba >> 16) & 0xFF) / 255f;
}

/// <summary>会場の見せ方の素材: 空の絵（<c>Assets/Sky/*.png</c>）とマスの立体（<c>Assets/StageVox/*.vox</c>）。使うときに読む。出典は Assets/CREDITS.md。</summary>
public static class StageAssets
{
    private const string SkyPrefix = "MiniRing.Assets.Sky.";
    private const string ModelPrefix = "MiniRing.Assets.StageVox.";

    private static readonly ConcurrentDictionary<string, Lazy<SkyPanorama>> Skies = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<(string Name, float Saturation, float Contrast, Vector3 Tint), Lazy<SkyPanorama>> Graded = new();
    private static readonly ConcurrentDictionary<string, Lazy<StageModelMesh>> Models = new(StringComparer.Ordinal);

    public static IReadOnlyList<string> SkyNames => Names(SkyPrefix, ".png");

    public static IReadOnlyList<string> ModelNames => Names(ModelPrefix, ".vox");

    /// <summary>空の絵。</summary>
    public static SkyPanorama Sky(string name) => Skies.GetOrAdd(name, n => new Lazy<SkyPanorama>(() =>
    {
        using var stream = Open($"{SkyPrefix}{n}.png", "空", n, SkyNames);
        return SkyPanorama.FromEncoded(TextureData.FromPng(stream));
    })).Value;

    /// <summary>彩度・締まり・色味を変えた空（同じ値なら同じ物を返す: GPU の写しは参照で引く）。</summary>
    public static SkyPanorama Sky(string name, float saturation, float contrast, Vector3 tint) => saturation == 1f && contrast == 1f && tint == Vector3.One
        ? Sky(name)
        : Graded.GetOrAdd((name, saturation, contrast, tint), k => new Lazy<SkyPanorama>(() => Sky(k.Name).Graded(k.Saturation, k.Contrast, k.Tint))).Value;

    /// <summary>マスの立体。</summary>
    public static StageModelMesh Model(string name) => Models.GetOrAdd(name, n => new Lazy<StageModelMesh>(() =>
    {
        using var stream = Open($"{ModelPrefix}{n}.vox", "モデル", n, ModelNames);
        return StageModelMesh.From(MagicaVox.Read(stream), n);
    })).Value;

    private static IReadOnlyList<string> Names(string prefix, string suffix) =>
        [.. typeof(StageAssets).Assembly.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal) && n.EndsWith(suffix, StringComparison.Ordinal))
            .Select(n => n[prefix.Length..^suffix.Length]).Order(StringComparer.Ordinal)];

    private static Stream Open(string resource, string what, string name, IReadOnlyList<string> names) =>
        typeof(StageAssets).Assembly.GetManifestResourceStream(resource)
            ?? throw new ArgumentException($"会場の{what} '{name}' はありません（{string.Join(", ", names)}）。", nameof(name));
}

/// <summary>会場の見せ方の目録（埋め込みの <c>Venues/Looks/*.json</c>）。会場の id で引く。無い会場は今までの絵のまま。</summary>
public static class StagingCatalog
{
    private const string Prefix = "MiniRing.Stage.Looks.";
    private static readonly Lazy<Dictionary<string, VenueStaging>> BuiltIn = new(Load);

    private static Dictionary<string, VenueStaging>? _trial;

    /// <summary>見せ方の付いている会場。</summary>
    public static IReadOnlyCollection<string> Venues => (_trial ?? BuiltIn.Value).Keys;

    /// <summary>会場の見せ方（無ければ null）。</summary>
    public static VenueStaging? For(string venue)
    {
        ArgumentNullException.ThrowIfNull(venue);
        return (_trial ?? BuiltIn.Value).GetValueOrDefault(venue);
    }

    /// <summary>道具（stageshot）のため: 組み直さずに、フォルダの *.json を埋め込みの代わりに使う。</summary>
    public static void Try(string directory)
    {
        var all = new Dictionary<string, VenueStaging>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(directory, "*.json").Order(StringComparer.Ordinal))
        {
            Add(all, File.ReadAllText(path), Path.GetFileNameWithoutExtension(path));
        }

        _trial = all;
    }

    private static Dictionary<string, VenueStaging> Load()
    {
        var all = new Dictionary<string, VenueStaging>(StringComparer.Ordinal);
        var assembly = typeof(StagingCatalog).Assembly;
        foreach (var resource in assembly.GetManifestResourceNames().Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            using var reader = new StreamReader(assembly.GetManifestResourceStream(resource)!);
            Add(all, reader.ReadToEnd(), resource[Prefix.Length..]);
        }

        return all;
    }

    private static void Add(Dictionary<string, VenueStaging> all, string json, string name)
    {
        var staging = VenueStaging.FromJson(json, name);
        foreach (var venue in staging.Venues)
        {
            if (!all.TryAdd(venue, staging))
            {
                throw new ArgumentException($"会場 {venue} の見せ方が 2 つあります（{name}）。");
            }
        }
    }
}
