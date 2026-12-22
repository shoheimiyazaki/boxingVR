using System.Numerics;
using MiniRing.Audio;
using MiniRing.Bots;
using MiniRing.Venues;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>会場の物が壊れる・落ちる音（<see cref="SiteSound"/>・<see cref="SiteAudio"/>）: 量と音の順の関係と、選び方。音色の良し悪しは耳で見る（ここでは固定しない）。</summary>
[TestClass]
public sealed class SiteSoundTests
{
    private const float Dt = 1f / 240f;

    private static StructureSound Fall(byte material, float mass, float energy, float length = 1.1f, float thickness = 0.15f, int body = 1) =>
        new(StructureSoundKind.Impact, body, Vector3.Zero, material, mass, length, thickness, energy);

    private static float[] Samples(byte[] pcm) => [.. Enumerable.Range(0, pcm.Length / 2).Select(i => BitConverter.ToInt16(pcm, 2 * i) / 32768f)];

    private static float Energy(float[] s, float fromSeconds, float toSeconds) =>
        s.Skip((int)(fromSeconds * SiteSound.SampleRate)).Take((int)((toSeconds - fromSeconds) * SiteSound.SampleRate)).Sum(v => v * v);

    [TestMethod]
    public void HarderFall_IsLouder_AndHeavierThing_IsLower()
    {
        float Peak(float energy) => Samples(SiteSound.Synthesize(Fall(BoxerAnatomy.Concrete, 200f, energy), 3)).Max(MathF.Abs);
        Assert.IsLessThan(Peak(600f), Peak(30f));
        Assert.IsLessThan(Peak(12000f), Peak(600f));
        Assert.IsLessThan(SiteSound.ThudHz(5f), SiteSound.ThudHz(200f));
        Assert.IsLessThan(SiteSound.ThudHz(200f), SiteSound.ThudHz(1500f));
    }

    /// <summary>同じ重さ・同じエネルギーなら、鋼の梁はコンクリートの版より長く響く（減衰の小さい材質）。</summary>
    [TestMethod]
    public void SteelGirder_RingsOn_WhereConcreteStops()
    {
        float Tail(byte material, float length, float thickness)
        {
            var s = Samples(SiteSound.Synthesize(Fall(material, 200f, 6000f, length, thickness), 5));
            return Energy(s, 0.9f, 1.4f) / Energy(s, 0f, 0.3f);
        }

        Assert.IsGreaterThan(3f * Tail(BoxerAnatomy.Concrete, 1.1f, 0.15f), Tail(BoxerAnatomy.Iron, 1.8f, 0.12f));
    }

    /// <summary>崩れかけの音は、離れる瞬間へ向かって激しくなる（避ける手がかり）。初めにも鳴る（見ていなくても気づく）。</summary>
    [TestMethod]
    public void CollapseWarning_BuildsTowardTheBreak()
    {
        for (var seed = 1; seed <= 5; seed++)
        {
            var s = Samples(SiteSound.Synthesize(Fall(BoxerAnatomy.Concrete, 436f, 1000f) with { Kind = StructureSoundKind.Strain, Seconds = 1.6f }, seed));
            Assert.IsGreaterThan(1.5f * Energy(s, 0.3f, 0.7f), Energy(s, 1.2f, 1.6f), $"種 {seed}");
            Assert.IsGreaterThan(0.2f, s.Take(SiteSound.SampleRate / 10).Max(MathF.Abs), $"種 {seed}");
        }
    }

    [TestMethod]
    public void SameSoundAndSeed_IsTheSamePcm_AndNoKindIsSilent()
    {
        foreach (var kind in Enum.GetValues<StructureSoundKind>())
        {
            var sound = Fall(BoxerAnatomy.Brick, 20f, 300f) with { Kind = kind, Seconds = 1f };
            var pcm = SiteSound.Synthesize(sound, 7);
            CollectionAssert.AreEqual(pcm, SiteSound.Synthesize(sound, 7), $"{kind}");
            Assert.IsGreaterThan(0.05f, Samples(pcm).Max(MathF.Abs), $"{kind}");
        }
    }

    /// <summary>何歩にも分かれて届いた 1 回の衝突は 1 つの音（エネルギーは和）になり、瓦礫がいちどに落ちても鳴り始めは上限まで（大きい順）。</summary>
    [TestMethod]
    public void OneCollision_IsOneSound_AndACrowdOfRubble_IsLimited()
    {
        var audio = new SiteAudio();
        var cues = new List<SiteCue>();
        for (var i = 0; i < 60; i++)
        {
            cues.AddRange(audio.Gather(i < 4 ? [Fall(BoxerAnatomy.Concrete, 200f, 1000f)] : [], Dt));
        }

        Assert.HasCount(1, cues);
        Assert.AreEqual(4000f, cues[0].Sound.Energy, 1f);

        var crowd = new SiteAudio();
        var many = Enumerable.Range(0, 30).Select(b => Fall(BoxerAnatomy.Brick, 5f, 100f + (20f * b), body: b)).ToArray();
        var heard = new List<SiteCue>();
        for (var i = 0; i < 20; i++)
        {
            heard.AddRange(crowd.Gather(i == 0 ? many : [], Dt));
        }

        Assert.HasCount(SiteAudio.MaxStarts, heard);
        Assert.AreEqual(680f, heard[0].Sound.Energy, 1f, "いちばん大きい衝突から");
    }

    /// <summary>壁・床の版の砕けは、体の砕ける音・斬る音には混ざらない（肉の音で鳴らない）。</summary>
    [TestMethod]
    public void MasonryGrains_AreNotHeardAsFlesh()
    {
        ShatterEvent Broken(params byte[] materials) => new(Vector3.Zero, [.. materials.Select(m => new ShatterGrain(m, 0f))], false, Cut: true);
        Assert.IsEmpty(ImpactAudio.Gather([], [], [Broken(BoxerAnatomy.Concrete, BoxerAnatomy.Brick, BoxerAnatomy.Mortar)]));
        var mixed = ImpactAudio.Gather([], [], [Broken(BoxerAnatomy.Concrete, BoxerAnatomy.Bone)]);
        Assert.HasCount(1, mixed);
        Assert.AreEqual(1, mixed[0].Wound.BoneCells);
        Assert.AreEqual(0, mixed[0].Wound.CutCells);
    }

    /// <summary>始まりは静か: 会場の備え付けどうしが重なって置かれていない（重なっていれば、始めの数歩で押し合い、削れて鳴る）。止まって支えられている壁も鳴らない。</summary>
    [TestMethod]
    [TestCategory("slow")]
    public void DemolitionSite_StartsQuiet()
    {
        var venue = VenueCatalog.Get("demolition") with { Swings = [] };
        var corners = new BoxingCorners("bout", s => new StationaryControl(BotCatalog.Create("swarmer", s)), s => new StationaryControl(BotCatalog.Create("champion", s)), VoxelGloves: true) with { Venue = venue };
        using var game = new BoxingGame(seed: 2, corners: corners);
        var audio = new SiteAudio();
        var heard = new List<string>();
        for (var i = 0; i < (int)(3f / Dt); i++)
        {
            game.Step(default, Dt);
            heard.AddRange(audio.Gather(game, Dt).Select(c => $"{i * Dt:0.00} s {c.Sound}"));
        }

        Assert.IsEmpty(heard, string.Join('\n', heard));
    }

    /// <summary>解体現場の版 1 枚: 前触れの間は崩れかけの音が 1 本、離れるときに支えが外れる音、落ちて初めて重い衝突の音、の順に鳴る。離れる前に重い衝突は鳴らない。</summary>
    [TestMethod]
    [TestCategory("slow")]
    public void FallingSlab_CracksThenBreaksThenThuds()
    {
        var venue = VenueCatalog.Get("demolition");
        var load = venue.Collapse!.Loads.First(l => l.Name == "ceiling-2");
        var corners = new BoxingCorners("bout", s => new StationaryControl(BotCatalog.Create("swarmer", s)), s => new StationaryControl(BotCatalog.Create("champion", s)), VoxelGloves: true) with
        {
            Venue = venue with
            {
                Swings = [],
                Walls = [],
                Props = [],
                Collapse = venue.Collapse with { Loads = [load], FirstAt = 1f, Jitter = 0f, Warn = [1f, 1f] },
                Starts = [[load.Center[0] + 1.6f, 0f, load.Center[2]], [2.5f, 0f, 0f]],
            },
        };
        using var game = new BoxingGame(seed: 1, corners: corners);
        var audio = new SiteAudio();
        var heard = new List<(float At, SiteCue Cue)>();
        for (var i = 0; i < (int)(4f / Dt); i++)
        {
            game.Step(default, Dt);
            heard.AddRange(audio.Gather(game, Dt).Select(c => (i * Dt, c)));
        }

        float First(StructureSoundKind kind, float energy = 0f) => heard.First(h => h.Cue.Sound.Kind == kind && h.Cue.Sound.Energy >= energy).At;
        var mass = game.Loads[0].Mass;
        var fall = mass * 9.81f * 1f; // 1 m 落ちたエネルギー: 版は 3 m より高くから落ちる
        var warning = heard.Single(h => h.Cue.Sound.Kind == StructureSoundKind.Strain);
        Assert.AreEqual(First(StructureSoundKind.Release), warning.At + warning.Cue.Sound.Seconds, 0.05f, "崩れかけの音は、離れる瞬間に合わせて終わる");
        Assert.IsLessThan(First(StructureSoundKind.Release), First(StructureSoundKind.Strain));
        Assert.IsLessThan(First(StructureSoundKind.Impact, fall), First(StructureSoundKind.Release));
        Assert.IsFalse(heard.Any(h => h.Cue.Sound.Kind == StructureSoundKind.Impact && h.At < First(StructureSoundKind.Release) && h.Cue.Loudness > 0.2f), "支えに付いている間は衝突の音は鳴らない");
    }
}
