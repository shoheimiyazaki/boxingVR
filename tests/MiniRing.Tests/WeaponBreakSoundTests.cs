using System.Numerics;
using MiniRing.Audio;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>武器の折れる音（<see cref="WeaponBreakSound"/>）: 折れた所の材質と形から鳴り、試合の折れから 1 回だけ届く。</summary>
[TestClass]
public sealed class WeaponBreakSoundTests
{
    private static readonly byte[] Hard = [BoxerAnatomy.Wood, BoxerAnatomy.Iron, BoxerAnatomy.GunSteel, BoxerAnatomy.Brass, BoxerAnatomy.Polymer];

    /// <summary>真ん中で折れた長さ 1 m・3 cm 角の棒（<paramref name="cut"/> は離れた側の長さ [m]）。</summary>
    private static WeaponBreak Rod(byte material, float cut = 0.5f)
    {
        BrokenHalf Half(float length) => new(length, 0.03f, 0.03f, length * 0.03f * 0.03f);
        return new WeaponBreak(material, Half(cut), Half(1f - cut));
    }

    private static float[] Sound(WeaponBreak broken, int seed = 5) => SoundAnalysis.ToFloats(WeaponBreakSound.Synthesize(broken, seed));

    /// <summary>頭の 50 ms に対する、200〜300 ms に残る音の大きさ（木の裂ける音は 0.14 秒まで続くので、その後を見る）。</summary>
    private static double Tail(float[] s)
    {
        double Energy(double from, double to) => s.Skip((int)(from * WeaponBreakSound.SampleRate)).Take((int)((to - from) * WeaponBreakSound.SampleRate)).Sum(x => (double)x * x);
        return Math.Sqrt(Energy(0.2, 0.3) / Energy(0, 0.05));
    }

    [TestMethod]
    public void EachMaterialBreaksWithItsOwnSound_AndOnlySteelRingsOn()
    {
        var sounds = Hard.ToDictionary(m => m, m => Sound(Rod(m)));
        foreach (var (material, sound) in sounds)
        {
            Assert.IsTrue(sound.All(float.IsFinite));
            CollectionAssert.AreEqual(sound, Sound(Rod(material)), "同じ値・同じ種なら同じ音");
            Assert.AreEqual(WeaponBreakSound.Loudness(Rod(material)), sound.Max(MathF.Abs), 0.02f);
        }

        Assert.AreEqual(Hard.Length, sounds.Values.Select(s => string.Join(",", s.Take(400))).Distinct().Count());
        float Centroid(byte m) => SoundAnalysis.SpectralCentroid(sounds[m], WeaponBreakSound.SampleRate);
        Assert.IsGreaterThan(1.4f * Centroid(BoxerAnatomy.Wood), Centroid(BoxerAnatomy.Iron), "鋼は木より明るい");
        foreach (var other in Hard.Where(m => m != BoxerAnatomy.Iron))
        {
            Assert.IsGreaterThan(2d * Tail(sounds[other]), Tail(sounds[BoxerAnatomy.Iron]), $"{other}: 鳴って残るのは鋼だけ");
        }
    }

    [TestMethod]
    public void ABiggerPieceBreaksLouder_AndFleshOrLeatherHasNoBreak()
    {
        var chip = WeaponBreakSound.Loudness(Rod(BoxerAnatomy.Wood, 0.01f));
        var tip = WeaponBreakSound.Loudness(Rod(BoxerAnatomy.Wood, 0.1f));
        var middle = WeaponBreakSound.Loudness(Rod(BoxerAnatomy.Wood));
        Assert.IsGreaterThan(chip, tip);
        Assert.IsGreaterThan(tip, middle);
        Assert.AreEqual(tip, WeaponBreakSound.Loudness(Rod(BoxerAnatomy.Wood, 0.9f)), 1e-3f, "どちら側が離れても同じ折れ");
        Assert.IsFalse(WeaponBreakSound.Breaks(BoxerAnatomy.Skin));
        Assert.IsFalse(WeaponBreakSound.Breaks(BoxerAnatomy.RedGlove));
        Assert.IsEmpty(WeaponBreakSound.Synthesize(Rod(BoxerAnatomy.Skin), 1));
    }

    [TestMethod]
    [DataRow(WeaponKind.WoodenClub, BoxerAnatomy.Wood)]
    [DataRow(WeaponKind.Katana, BoxerAnatomy.Iron)]
    public void AWeaponThatComesApartInTheGame_IsHeardOnce(WeaponKind kind, byte material)
    {
        using var game = new BoxingGame(seed: 1);
        var weapon = game.AddWeapon(kind, new Vector3(4f, 3f, 8f), Quaternion.Identity);
        game.Step(default, 1f / 240f);
        Assert.IsFalse(game.RecentShatters.Any(s => s.Break is not null));

        // いちばん長い向きの、先から 3 割の断面を丸ごと消す。
        var grid = weapon.Body.Grid;
        int[] dims = [grid.Dimensions.X, grid.Dimensions.Y, grid.Dimensions.Z];
        Assert.AreEqual(dims.Max(), dims[0], "武器の長い向きは X");
        var removed = new List<Aigis.Foundation.Voxels.RemovedVoxel>();
        for (var i = 0; i < grid.CellCount; i++)
        {
            if (grid.MaterialAt(i) != 0 && grid.Coordinates(i).X == dims[0] * 7 / 10)
            {
                grid.Break(i, removed);
            }
        }

        weapon.Body.UpdateMass();
        game.Step(default, 1f / 240f);
        var broken = game.RecentShatters.Where(s => s.Break is not null).ToArray();
        Assert.HasCount(1, broken);
        Assert.AreEqual(material, broken[0].Break!.Material);
        var voice = new ImpactAudio().Push(0, ImpactAudio.Gather([], [], broken)).Single();
        Assert.IsTrue(voice.Cue.IsPrimary);
        Assert.IsGreaterThan(0.4f, SoundAnalysis.PeakOf(voice.Pcm), "折れは試合の主な音");

        game.Step(default, 1f / 240f);
        Assert.IsFalse(game.RecentShatters.Any(s => s.Break is not null), "折れた後の歩で鳴り直さない");
    }

    [TestMethod]
    public void ChippedWeaponsNoLongerSoundLikeBone()
    {
        Assert.AreEqual(GrainKind.Wood, VoxelBreakSound.KindOf(BoxerAnatomy.Wood));
        Assert.AreEqual(GrainKind.Metal, VoxelBreakSound.KindOf(BoxerAnatomy.Iron));
        Assert.AreEqual(GrainKind.Resin, VoxelBreakSound.KindOf(BoxerAnatomy.Polymer));
        Assert.AreEqual(GrainKind.Bone, VoxelBreakSound.KindOf(BoxerAnatomy.Bone));
    }
}

/// <summary>調べもの: 折れる音を材質ごとに WAV へ並べる（耳で確かめる用。置き場は SOUND_DEMO）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class WeaponBreakSoundDemoProbe
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void WriteBreaks()
    {
        var dir = Directory.CreateDirectory(Environment.GetEnvironmentVariable("SOUND_DEMO") ?? Path.Combine(Path.GetTempPath(), "weapon_breaks")).FullName;
        BrokenHalf Bar(float length, float width, float thickness) => new(length, width, thickness, length * width * thickness);
        (string Name, WeaponBreak Break)[] all =
        [
            ("wood", new(BoxerAnatomy.Wood, Bar(0.45f, 0.03f, 0.026f), Bar(0.55f, 0.03f, 0.026f))),
            ("steel", new(BoxerAnatomy.Iron, Bar(0.35f, 0.03f, 0.007f), Bar(0.65f, 0.03f, 0.007f))),
            ("gunsteel", new(BoxerAnatomy.GunSteel, Bar(0.1f, 0.03f, 0.025f), Bar(0.1f, 0.03f, 0.025f))),
            ("brass", new(BoxerAnatomy.Brass, Bar(0.1f, 0.03f, 0.012f), Bar(0.1f, 0.03f, 0.012f))),
            ("polymer", new(BoxerAnatomy.Polymer, Bar(0.12f, 0.04f, 0.02f), Bar(0.12f, 0.04f, 0.02f))),
        ];
        foreach (var (name, broken) in all)
        {
            for (var seed = 1; seed <= 3; seed++)
            {
                var pcm = WeaponBreakSound.Synthesize(broken, seed);
                using var file = new BinaryWriter(File.Create(Path.Combine(dir, $"{name}{seed}.wav")));
                file.Write("RIFF"u8); file.Write(36 + pcm.Length); file.Write("WAVEfmt "u8); file.Write(16); file.Write((short)1); file.Write((short)1);
                file.Write(WeaponBreakSound.SampleRate); file.Write(WeaponBreakSound.SampleRate * 2); file.Write((short)2); file.Write((short)16); file.Write("data"u8); file.Write(pcm.Length); file.Write(pcm);
            }

            TestContext.WriteLine($"{name} {WeaponBreakSound.ReleasedEnergy(broken):0.0} J {WeaponBreakSound.Loudness(broken):0.00}");
        }
    }
}
