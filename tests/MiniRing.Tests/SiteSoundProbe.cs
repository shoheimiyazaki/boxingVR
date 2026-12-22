using System.Numerics;
using MiniRing.Audio;
using MiniRing.Voxels;
namespace MiniRing.Tests;
[TestClass]
[TestCategory("Probe")]
public sealed class SiteSoundProbe
{
    /// <summary>代表の出来事の音を PCM（44.1 kHz・16-bit モノラル）で書き出す（耳とスペクトルで見る用。置き場所は環境変数 SITE_SOUND_OUT）。</summary>
    [TestMethod]
    public void WriteSamples()
    {
        var folder = Environment.GetEnvironmentVariable("SITE_SOUND_OUT") ?? Path.Combine(Path.GetTempPath(), "site-sound");
        Directory.CreateDirectory(folder);
        StructureSound S(StructureSoundKind kind, byte m, float mass, float l, float t, float e) => new(kind, 1, Vector3.Zero, m, mass, l, t, e);
        foreach (var (name, sound) in new[]
        {
            ("slab", S(StructureSoundKind.Impact, BoxerAnatomy.Concrete, 436f, 1.1f, 0.15f, 10500f)),
            ("girder", S(StructureSoundKind.Impact, BoxerAnatomy.Iron, 202f, 1.8f, 0.12f, 5000f)),
            ("wall", S(StructureSoundKind.Impact, BoxerAnatomy.Concrete, 1555f, 2.4f, 0.15f, 14000f)),
            ("chunk", S(StructureSoundKind.Impact, BoxerAnatomy.Brick, 8f, 0.3f, 0.1f, 120f)),
            ("ball", S(StructureSoundKind.Impact, BoxerAnatomy.Iron, 1412f, 0.7f, 0.7f, 12000f)),
            ("crumble", S(StructureSoundKind.Crumble, BoxerAnatomy.Brick, 17f, 0f, 0f, 0f)),
            ("ceiling-warning", S(StructureSoundKind.Strain, BoxerAnatomy.Concrete, 436f, 1.1f, 0.15f, 1000f) with { Seconds = 1.8f }),
            ("girder-warning", S(StructureSoundKind.Strain, BoxerAnatomy.Iron, 202f, 1.8f, 0.12f, 600f) with { Seconds = 1.8f }),
            ("wall-warning", S(StructureSoundKind.Strain, BoxerAnatomy.Concrete, 1555f, 2.4f, 0.15f, 3800f) with { Seconds = 1.8f }),
            ("release", S(StructureSoundKind.Release, BoxerAnatomy.Concrete, 436f, 1.1f, 0.15f, 1000f)),
        })
        {
            File.WriteAllBytes(Path.Combine(folder, name + ".pcm"), SiteSound.Synthesize(sound, 5));
        }
    }
}
