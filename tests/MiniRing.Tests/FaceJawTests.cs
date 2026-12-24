using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics;
using MiniRing.Characters;
using MiniRing.LowPoly;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>あご・首のまわりの凸凹（2026-12-20・12-25）: 粗い頭の格子に残したセルが細かい顔の外へ出て、それを包む皮膚が段になっていた。</summary>
[TestClass]
public sealed class FaceJawTests
{
    [TestMethod]
    public void CellsKeptInTheCoarseGrid_NeverStickOutOfTheFace()
    {
        var taken = CharacterRoster.All.Select(c => c.Id).ToList();
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var draft = CharacterGenerator.Generate(seed, GenerateScope.All, takenIds: taken);
            var character = CharacterMaker.ToFile(draft with { Id = "jaw" + seed }, []).Character;
            var tuning = FighterTuning.Default with { Build = character.Build };
            var model = BoxerModel.Build((FighterTuning.Default with { Build = BodyBuild.Standard }).HalfExtents, tuning.ModelSubdivisions);
            using var world = new PhysicsWorld(Vector3.Zero);
            var fighter = Fighter.Spawn(world, tuning, "jaw", Vector3.Zero, 0f);
            var id = fighter.Parts.Head;
            VoxelPalette? palette = null;
            var grid = BoxerBody.BuildPartGrid(fighter.KindOf(id), fighter.HalfExtentsOf(id), tuning, model, model, Outfit.RedCorner, BoxerVoxelOverrides.Shipped,
                FaceLayer.LookWith(character.Look, character.Face), ref palette, mirrorX: fighter.OnPlusXSide(id));
            var (inner, face) = FaceLayer.Split(grid, character.Face);
            var (nx, ny, nz) = face.Dimensions;
            var composed = FaceComposer.Compose(character.Face, nx, ny, nz);
            // 粗い格子に残るセル（脳・脊髄を除く）は、組み立てた顔の中にすっかり入っている: 外の形は細かい顔の層だけが決める。
            for (var z = 0; z < nz; z++)
            {
                for (var y = 0; y < ny; y++)
                {
                    for (var x = 0; x < nx; x++)
                    {
                        if (inner.At(x / FaceLayer.Subdivision, y / FaceLayer.Subdivision, z / FaceLayer.Subdivision) is not (0 or BoxerAnatomy.Brain or BoxerAnatomy.Cord))
                        {
                            Assert.AreNotEqual(FaceMaterial.Empty, composed.At(x, y, z), $"seed {seed}: a coarse cell at fine ({x}, {y}, {z}) sticks out of the face");
                        }
                    }
                }
            }
        }
    }
}
