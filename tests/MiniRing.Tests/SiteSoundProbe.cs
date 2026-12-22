using MiniRing.Venues;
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

    /// <summary>同じ打撃と、2.5 m 先に落ちた同じ煉瓦の塊を、各会場の部屋で鳴らした物（<c>room-会場.pcm</c>、44.1 kHz・16-bit・左右交互）。聴き比べ用。</summary>
    [TestMethod]
    public void SameSounds_InEveryRoom()
    {
        if (Environment.GetEnvironmentVariable("SITE_SOUND_OUT") is not { Length: > 0 } folder)
        {
            Assert.Inconclusive("SITE_SOUND_OUT に書き出す場所を入れる。");
            return;
        }

        Directory.CreateDirectory(folder);
        var blow = HitSound.Synthesize(new HitTone(0.8f, 0.9f, HitTarget.Head), seed: 3);
        var fall = SiteSound.Synthesize(new StructureSound(StructureSoundKind.Impact, 1, Vector3.Zero, BoxerAnatomy.Brick, 60f, 0.6f, 0.2f, 800f), 3);
        foreach (var venue in StagingCatalog.Venues)
        {
            var room = StagingCatalog.For(venue)!.Acoustics;
            SoundPlace At(float x) => new(new Vector3(x, 1.2f, 0f), new Vector3(0f, 1.2f, 0f), 0f, room);
            var mix = new float[2 * HitSound.SampleRate * 5];
            void Add(byte[] pcm, int channels, float at)
            {
                var start = (int)(at * HitSound.SampleRate) * 2;
                for (var i = 0; i < pcm.Length / 2 && start + (i * 2 / channels) + 1 < mix.Length; i++)
                {
                    var v = BitConverter.ToInt16(pcm, 2 * i) / 32768f;
                    if (channels == 2) { mix[start + i] += v; }
                    else { mix[start + (2 * i)] += v; mix[start + (2 * i) + 1] += v; }
                }
            }

            Add(blow, 1, 0.2f);
            if (SceneAcoustics.Answer(blow, At(0.6f)) is { } answer) { Add(answer, 2, 0.2f); }
            Add(SceneAcoustics.Render(fall, At(2.5f)), 2, 2.4f);
            File.WriteAllBytes(Path.Combine(folder, $"room-{venue}.pcm"), [.. mix.SelectMany(v => BitConverter.GetBytes((short)(MathF.Tanh(v) * 32000f)))]);
        }
    }
}
