using MiniRing.Characters;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// 顔の形の決まり（2026-12-25、ユーザーの指摘の再発防止）: あごと首の輪郭に瘤が無い・目は顔の前の面に収まる・後頭部に地肌が抜けない・どの組み合わせでも
/// ひとつながり。名簿の全員・種から作った顔・部品と値の端の組み合わせで見る（1 人の顔に合わせて通さない）。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class FaceShapeTests
{
    private const int Nx = 33;
    private const int Ny = 48;
    private const int Nz = 42;

    private static float Cm(int cell, int count, float half) => ((cell + 0.5f) * 2f * half / count) - half;

    private static int Row(float cm) => Math.Clamp((int)((cm + FaceDesign.HalfHeight) / (2f * FaceDesign.HalfHeight) * Ny), 0, Ny - 1);

    private static readonly Lazy<IReadOnlyList<(string Name, FaceDesign Design, FaceVolume Volume)>> Faces = new(() =>
        [.. Specs().Select(s => (s.Name, new FaceDesign(s.Spec), FaceComposer.Compose(s.Spec, Nx, Ny, Nz)))]);

    private static IEnumerable<(string Name, FaceSpec Spec)> Specs()
    {
        foreach (var c in CharacterRoster.All)
        {
            yield return (c.Id, c.Face);
        }

        for (ulong seed = 1; seed <= 40; seed++)
        {
            yield return ($"seed {seed}", CharacterGenerator.Generate(seed, GenerateScope.Face).Face.ToSpec());
        }

        // 部品 1 つずつ（ほかは名前から決めた顔）と、値を幅の端いっぱいまで振った顔。
        var basis = FaceSpec.For("shape");
        foreach (var category in FacePartLibrary.Default.AllCategories)
        {
            foreach (var part in FacePartLibrary.Default.Parts(category))
            {
                var parts = basis.Parts.ToDictionary(p => p.Key, p => p.Value);
                parts[category] = new Dictionary<string, float> { [part.Id] = 1f };
                yield return (part.Id, basis with { Parts = parts, Values = FaceParts.Default });
            }
        }

        var random = new Random(20261225);
        for (var k = 0; k < 40; k++)
        {
            var values = FaceParts.Fields.Aggregate(FaceParts.Default, (v, f) => f.With(v, random.Next(2) == 0 ? f.Min : f.Max));
            yield return ($"extreme {k}", CharacterGenerator.Generate((ulong)(100 + k), GenerateScope.Face).Face.ToSpec() with { Values = values });
        }
    }

    [TestMethod]
    public void TheJawAndNeck_HaveNoBumps()
    {
        foreach (var (name, _, v) in Faces.Value)
        {
            // 口から首の下の端まで、段ごとの皮膚の左右の端。1 段だけ外へ出る（上下の段より 1 セルを超えて広い）所 = 瘤。
            var width = Enumerable.Range(0, Row(FaceDesign.MouthRow) + 1).Select(y => Extent(v, y)).ToArray();
            for (var y = 1; y < width.Length - 1; y++)
            {
                Assert.IsLessThanOrEqualTo(Math.Max(width[y - 1], width[y + 1]) + 1, width[y], $"{name}: 段 {y} だけ左右へ出ている（{width[y - 1]}, {width[y]}, {width[y + 1]}）");
            }
        }
    }

    /// <summary>段 y の皮膚の、真ん中からいちばん遠いセルまでの数。</summary>
    private static int Extent(FaceVolume v, int y)
    {
        var far = 0;
        for (var z = 0; z < Nz; z++)
        {
            for (var x = 0; x < Nx; x++)
            {
                if (v.At(x, y, z) is not FaceMaterial.Empty && !IsHair(v.At(x, y, z)))
                {
                    far = Math.Max(far, Math.Abs(x - (Nx / 2)));
                }
            }
        }

        return far;
    }

    [TestMethod]
    public void TheEyes_StayOnTheFrontOfTheFace()
    {
        foreach (var (name, d, v) in Faces.Value)
        {
            var cells = 0;
            for (var z = 0; z < Nz; z++)
            {
                for (var y = 0; y < Ny; y++)
                {
                    for (var x = 0; x < Nx; x++)
                    {
                        if (v.At(x, y, z) is not (FaceMaterial.White or FaceMaterial.Iris or FaceMaterial.Pupil))
                        {
                            continue;
                        }

                        cells++;
                        var side = MathF.Abs(Cm(x, Nx, FaceDesign.HalfWidth));
                        Assert.IsLessThanOrEqualTo((FaceDesign.EyeOuterLimit * d.Cheek) + FaceDesign.HalfWidth / Nx, side, $"{name}: 目のセルが顔の横（{side:F1} cm / 頬 {d.Cheek:F1} cm）");
                    }
                }
            }

            Assert.IsGreaterThan(8, cells, $"{name}: 目がある");
        }
    }

    [TestMethod]
    public void TheBackOfTheHead_IsCoveredByTheHair()
    {
        foreach (var (name, d, v) in Faces.Value)
        {
            // 髪が頭全体にある髪型（坊主でなく、真ん中の帯だけでもない）だけ: 頭頂から耳の下の端まで、後ろから見える所はすべて毛。
            if (d.Hair("density") < 0.3f || d.Hair("strip") < FaceDesign.HalfWidth)
            {
                continue;
            }

            var (hair, skin) = (0, 0);
            for (var y = Row(MathF.Max(d.Hair("nape"), d.EarY - d.EarHeight) + 1f); y < Ny; y++)
            {
                for (var x = 0; x < Nx; x++)
                {
                    var z = 0;
                    while (z < Nz / 2 && v.At(x, y, z) == FaceMaterial.Empty)
                    {
                        z++;
                    }

                    // 頭の後ろの面だけ（向き 145 度より前は、襟足の線が耳の後ろへ上がっていく所）。
                    if (z < Nz / 2 && HairShape.Angle(Cm(x, Nx, FaceDesign.HalfWidth), Cm(z, Nz, FaceDesign.HalfDepth)) >= 145f)
                    {
                        _ = IsHair(v.At(x, y, z)) ? hair++ : skin++;
                    }
                }
            }

            Assert.AreEqual(0, skin, $"{name}: 後頭部に地肌が {skin} セル（毛 {hair}）");
        }
    }

    [TestMethod]
    public void EveryFace_IsOnePiece()
    {
        foreach (var (name, _, v) in Faces.Value)
        {
            var filled = v.Cells.Count(c => c != FaceMaterial.Empty);
            var seen = new bool[v.Cells.Length];
            var queue = new Queue<int>();
            var start = Array.FindIndex(v.Cells, c => c != FaceMaterial.Empty);
            seen[start] = true;
            queue.Enqueue(start);
            var reached = 0;
            while (queue.TryDequeue(out var i))
            {
                reached++;
                var (x, y, z) = (i % Nx, i / Nx % Ny, i / (Nx * Ny));
                foreach (var (dx, dy, dz) in new[] { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1) })
                {
                    var (ax, ay, az) = (x + dx, y + dy, z + dz);
                    if (ax < 0 || ay < 0 || az < 0 || ax >= Nx || ay >= Ny || az >= Nz)
                    {
                        continue;
                    }

                    var j = ax + (Nx * (ay + (Ny * az)));
                    if (!seen[j] && v.Cells[j] != FaceMaterial.Empty)
                    {
                        seen[j] = true;
                        queue.Enqueue(j);
                    }
                }
            }

            Assert.AreEqual(filled, reached, $"{name}: 離れたセルが {filled - reached}");
        }
    }

    private static bool IsHair(FaceMaterial m) => m is FaceMaterial.Hair or FaceMaterial.HairDark or FaceMaterial.HairLight or FaceMaterial.Clipped or FaceMaterial.Stubble;
}
