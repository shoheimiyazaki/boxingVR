using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics;
using MiniRing.Characters;
using MiniRing.LowPoly;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>2026-12-20: あご（エラ）の左右の凸凹。首の段の皮膚のセル（14 mm）が顔（あご）より左右へ出て、包む皮膚と合わせて 3 セルずつ張り出していた。</summary>
[TestClass]
public sealed class FaceJawTests
{
    [TestMethod]
    public void NeckSkinKeptInTheCoarseGrid_NeverSticksOutBesideTheJawAtTheJawHeight()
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
            for (var y = 0; y < ny; y++)
            {
                // 14 mm の 1 段（細かい 2 行）の顔の左右の端。
                int lo = int.MaxValue, hi = -1;
                for (var fy = y / FaceLayer.Subdivision * FaceLayer.Subdivision; fy < (y / FaceLayer.Subdivision * FaceLayer.Subdivision) + FaceLayer.Subdivision; fy++)
                {
                    for (var z = 0; z < nz; z++)
                    {
                        for (var x = 0; x < nx; x++)
                        {
                            if (composed.At(x, fy, z) is not (FaceMaterial.Empty or FaceMaterial.Nostril))
                            {
                                (lo, hi) = (Math.Min(lo, x), Math.Max(hi, x));
                            }
                        }
                    }
                }

                if (hi < 0) { continue; } // その高さに顔が無い（あごより下の首）
                for (var z = 0; z < nz; z++)
                {
                    for (var x = 0; x < nx; x++)
                    {
                        if (inner.At(x / FaceLayer.Subdivision, y / FaceLayer.Subdivision, z / FaceLayer.Subdivision) == BoxerAnatomy.Skin)
                        {
                            Assert.IsTrue((x / FaceLayer.Subdivision * FaceLayer.Subdivision) + 1 >= lo && x / FaceLayer.Subdivision * FaceLayer.Subdivision <= hi, $"seed {seed} row {y}: a coarse skin cell at fine x {x} lies outside the face's {lo}..{hi}");
                        }
                    }
                }
            }
        }
    }
}
