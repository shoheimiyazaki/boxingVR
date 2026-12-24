using System.Numerics;
using Aigis.Foundation.Voxels;
using MiniRing.Audio;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// ボクサーの身なり: トランクス（腰と太ももの上）とブーツ（足とすねの下）。外側の皮膚の層を布と革に替えるだけで、
/// 中身と強さ（削れにくさ・肉の量）は変わらない。
/// </summary>
[TestClass]
public sealed class OutfitTests
{
    private static readonly FighterTuning Tuning = FighterTuning.Default;
    private static readonly LowPoly.BoxerModel Model = LowPoly.BoxerModel.Build(Tuning.HalfExtents, Tuning.ModelSubdivisions);

    private static VoxelGrid Build(BodyPartKind kind, Outfit? outfit) =>
        BoxerAnatomy.Build(kind, LowPoly.BoxerModel.HalfExtentsOf(Tuning.HalfExtents, kind), Tuning.VoxelSize, Model.Mesh(kind), outfit);

    /// <summary>元の表面のセルの材質を、高さ（格子の Y、0 = 下）ごとに。</summary>
    private static List<(int Y, byte Material)> Surface(VoxelGrid grid)
    {
        var cells = new List<(int, byte)>();
        for (var i = 0; i < grid.CellCount; i++)
        {
            var (x, y, z) = grid.Coordinates(i);
            if (grid.IsOriginalSurface(x, y, z))
            {
                cells.Add((y, grid.At(x, y, z)));
            }
        }

        return cells;
    }

    [TestMethod]
    public void TheOutfit_OnlyReplacesTheSkin_SoTheInsideAndTheStrengthStayTheSame()
    {
        foreach (var kind in new[] { BodyPartKind.Pelvis, BodyPartKind.Thigh, BodyPartKind.Shin, BodyPartKind.Foot, BodyPartKind.Toe })
        {
            var bare = Build(kind, null);
            var dressed = Build(kind, Outfit.BlueCorner);
            var clothes = new[] { BoxerAnatomy.BlueTrunks, BoxerAnatomy.Waistband, BoxerAnatomy.Boot };

            Assert.AreEqual(bare.Initial(BoxerAnatomy.Skin), dressed.Initial(BoxerAnatomy.Skin) + clothes.Sum(m => dressed.Initial(m)), kind.ToString());
            for (var m = BoxerAnatomy.Muscle; m <= BoxerAnatomy.Eye; m++)
            {
                Assert.AreEqual(bare.Initial(m), dressed.Initial(m), $"{kind}: {BoxerAnatomy.Palette[m].Name}");
            }
        }

        var skin = BoxerAnatomy.Palette[BoxerAnatomy.Skin];
        foreach (var m in new[] { BoxerAnatomy.RedTrunks, BoxerAnatomy.BlueTrunks, BoxerAnatomy.Waistband, BoxerAnatomy.Boot })
        {
            var cloth = BoxerAnatomy.Palette[m];
            Assert.AreEqual(VoxelTissue.Flesh, cloth.Tissue, $"{cloth.Name} counts toward the part's strength like the skin it covers");
            Assert.AreEqual(skin.Toughness, cloth.Toughness, $"{cloth.Name} breaks like skin");
            Assert.IsFalse(cloth.Vital);
            Assert.AreEqual(GrainKind.Skin, VoxelBreakSound.KindOf(m), $"{cloth.Name} sounds like the outer layer");
        }
    }

    /// <summary>会場の NPC の服（シャツとズボン）も、外側の皮膚の層を布に替えるだけ: 中身は裸と同じで、胴は シャツ・脚はズボン。</summary>
    [TestMethod]
    public void ShirtAndTrousers_OnlyReplaceTheSkin()
    {
        foreach (var (kind, cloth) in new[] { (BodyPartKind.Chest, BoxerAnatomy.WhiteShirt), (BodyPartKind.UpperArm, BoxerAnatomy.WhiteShirt), (BodyPartKind.Pelvis, BoxerAnatomy.DarkTrousers), (BodyPartKind.Thigh, BoxerAnatomy.DarkTrousers) })
        {
            var bare = Build(kind, null);
            var dressed = Build(kind, Outfit.Waiter);
            Assert.IsGreaterThan(0, dressed.Initial(cloth), $"{kind} wears {BoxerAnatomy.Palette[cloth].Name}");
            Assert.AreEqual(bare.Initial(BoxerAnatomy.Skin), dressed.Initial(BoxerAnatomy.Skin) + dressed.Initial(cloth) + dressed.Initial(BoxerAnatomy.Boot), kind.ToString());
            for (var m = BoxerAnatomy.Muscle; m <= BoxerAnatomy.Eye; m++)
            {
                Assert.AreEqual(bare.Initial(m), dressed.Initial(m), $"{kind}: {BoxerAnatomy.Palette[m].Name}");
            }
        }
    }

    [TestMethod]
    public void ACutInTheClothes_ShowsInAnotherColor()
    {
        var palette = BoxerAnatomy.Palette;
        Vector3 Rgb(byte m) => new(palette[m].Color.X, palette[m].Color.Y, palette[m].Color.Z);
        var clothes = Enumerable.Range(0, palette.Count).Select(m => (byte)m).Where(BoxerAnatomy.IsClothing).ToList();

        CollectionAssert.AreEquivalent(new[] { BoxerAnatomy.RedTrunks, BoxerAnatomy.BlueTrunks, BoxerAnatomy.Waistband, BoxerAnatomy.Boot, BoxerAnatomy.WhiteShirt, BoxerAnatomy.DarkTrousers, BoxerAnatomy.GreenShirt,
            BoxerAnatomy.Keikogi, BoxerAnatomy.ArmorPad, BoxerAnatomy.MenPad, BoxerAnatomy.MenGrill, BoxerAnatomy.ArmorShell, BoxerAnatomy.ArmorShellRed }, clothes);
        foreach (var cloth in clothes)
        {
            Assert.IsGreaterThan(0.2f, Vector3.Distance(Rgb(cloth), Rgb(BoxerAnatomy.Muscle)), $"{palette[cloth].Name} vs the muscle under it");
            Assert.IsGreaterThan(0.2f, Vector3.Distance(Rgb(cloth), Rgb(BoxerAnatomy.Skin)), $"{palette[cloth].Name} vs bare skin");
        }
    }

    [TestMethod]
    public void WithoutAnOutfit_TheBodyIsBare()
    {
        foreach (var kind in Enum.GetValues<BodyPartKind>())
        {
            Assert.IsTrue(Surface(Build(kind, null)).All(c => c.Material is BoxerAnatomy.Skin or BoxerAnatomy.Eye or BoxerAnatomy.Pupil or BoxerAnatomy.Hair), kind.ToString()); // 顔の目と、頭の髪は身なりと別
        }
    }

    [TestMethod]
    public void InTheRing_ThePlayerWearsRed_AndTheCpuWearsBlue()
    {
        using var game = new BoxingGame(seed: 1);

        Assert.IsGreaterThan(0, game.Player.Voxels!.PartOf(game.Player.Parts.Pelvis)!.Body.Grid.Initial(BoxerAnatomy.RedTrunks));
        Assert.AreEqual(0, game.Player.Voxels!.PartOf(game.Player.Parts.Pelvis)!.Body.Grid.Initial(BoxerAnatomy.BlueTrunks));
        Assert.IsGreaterThan(0, game.Cpu.Voxels!.PartOf(game.Cpu.Parts.Pelvis)!.Body.Grid.Initial(BoxerAnatomy.BlueTrunks));
        Assert.IsGreaterThan(0, game.Cpu.Voxels!.PartOf(game.Cpu.Parts.LeftFoot)!.Body.Grid.Initial(BoxerAnatomy.Boot));
    }
}
