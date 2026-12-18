using System.Globalization;
using System.Text;
using MiniRing.Audio;

namespace MiniRing.Tests;

/// <summary>
/// 調べもの: 傷の層（<see cref="InjurySound"/>）を重ねた主音を、1 つずつ WAV に書く（お手本の物差し features.py で測る・耳で確かめる用）。
/// INJURY_SOUND_DIR（無ければ一時フォルダの injury_sound）に、&lt;名前&gt;.wav と、名前・ファイルの index.csv を書く。
/// 並びは、普通の当たり（傷なし）と、同じ当たりに意識・骨・臓器の量を少しずつ足したもの。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class InjurySoundProbe
{
    private const int Rate = HitSound.SampleRate;

    [TestMethod]
    public void WriteInjuryClips()
    {
        var dir = Environment.GetEnvironmentVariable("INJURY_SOUND_DIR") ?? Path.Combine(Path.GetTempPath(), "injury_sound");
        Directory.CreateDirectory(dir);
        var index = new StringBuilder("name,index,prompt,file\n");
        void Write(string name, HitTone tone)
        {
            var pcm = HitSound.Synthesize(tone, 7, immediate: true);
            var path = Path.Combine(dir, name + ".wav");
            WriteWav(path, pcm);
            index.Append(CultureInfo.InvariantCulture, $"{name},0,{name},{path}\n");
            Console.WriteLine($"{name}: {pcm.Length / 2f / Rate:F3} s");
        }

        foreach (var surface in new[] { HitSurface.Glove, HitSurface.Bare })
        {
            var s = surface.ToString().ToLowerInvariant();
            var head = new HitTone(0.5f, 0.7f, HitTarget.Head, surface);
            var body = new HitTone(0.5f, 0.7f, HitTarget.Body, surface);
            Write($"{s}_head_plain", head);
            Write($"{s}_body_plain", body);
            foreach (var c in new[] { 0.05f, 0.2f, 0.6f })
            {
                Write($"{s}_head_ko{c:F2}", head with { Injury = new Injury(Concussion: c) });
            }

            foreach (var n in new[] { 1, 4, 12 })
            {
                Write($"{s}_body_bone{n}", body with { Injury = new Injury(BoneCells: n) });
            }

            foreach (var n in new[] { 2, 6, 16 })
            {
                Write($"{s}_body_organ{n}", body with { Injury = new Injury(OrganCells: n) });
            }
        }

        // 刃の当たり（打面は鉄）: 断ったセルの数を増やす。
        var blade = new HitTone(0.6f, 0.7f, HitTarget.Body, HitSurface.Metal);
        Write("metal_body_plain", blade);
        foreach (var n in new[] { 2, 8, 30 })
        {
            Write($"metal_body_cut{n}", blade with { Injury = new Injury(CutCells: n) });
        }

        Write("metal_body_cut30_bone6", blade with { Injury = new Injury(BoneCells: 6, CutCells: 30) });
        File.WriteAllText(Path.Combine(dir, "index.csv"), index.ToString());
        Console.WriteLine($"wrote {dir}");
    }

    private static void WriteWav(string path, byte[] pcm)
    {
        using var file = new BinaryWriter(File.Create(path), Encoding.ASCII);
        file.Write("RIFF"u8);
        file.Write(36 + pcm.Length);
        file.Write("WAVEfmt "u8);
        file.Write(16);
        file.Write((short)1);
        file.Write((short)1);
        file.Write(Rate);
        file.Write(Rate * 2);
        file.Write((short)2);
        file.Write((short)16);
        file.Write("data"u8);
        file.Write(pcm.Length);
        file.Write(pcm);
    }
}
