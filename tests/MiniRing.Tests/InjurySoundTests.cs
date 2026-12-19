using System.Numerics;
using MiniRing.Audio;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// 傷の層（<see cref="InjurySound"/>）: 試合の流れを変える傷（意識が飛ぶ・骨が砕ける・臓器が潰れる）が、普通の当たりと聞き分けられる形で、
/// 傷の量に連続に効くこと。形の目安はお手本（生成 AI の音）を測った値（docs/SOUND.md）。
/// </summary>
[TestClass]
public sealed class InjurySoundTests
{
    private const int Rate = HitSound.SampleRate;

    private static readonly HitTone Head = new(0.5f, 0.7f, HitTarget.Head, HitSurface.Glove);

    private static readonly HitTone Body = new(0.5f, 0.7f, HitTarget.Body, HitSurface.Glove);

    private static float[] Render(HitTone tone) => SoundAnalysis.ToFloats(HitSound.Synthesize(tone, 7, immediate: true));

    /// <summary>ピークから −20 dB を最後に超える時刻 [s]（お手本の「実効の長さ」と同じ測り方を 5 ms の RMS で）。</summary>
    private static float EffectiveSeconds(float[] x)
    {
        var hop = Rate / 200;
        var rms = Enumerable.Range(0, x.Length / hop).Select(f => MathF.Sqrt(x.Skip(f * hop).Take(hop).Sum(s => s * s) / hop)).ToArray();
        var limit = rms.Max() * 0.1f;
        return (Array.FindLastIndex(rms, r => r > limit) + 1) * hop / (float)Rate;
    }

    [TestMethod]
    public void NoInjuryLeavesTheHitAsBefore()
    {
        var core = new float[] { 0.1f, -0.2f };
        Assert.AreSame(core, InjurySound.Layer(core, default, 1));
        CollectionAssert.AreEqual(HitSound.Synthesize(Body, 7, true), HitSound.Synthesize(Body with { Injury = new Injury() }, 7, true));
    }

    [TestMethod]
    public void KnockedOutConsciousnessAddsALongLowRumble()
    {
        var plain = Render(Head);
        var ko = Render(Head with { Injury = new Injury(Concussion: 0.6f) });
        // お手本: 0.5 s 前後・250 Hz より下が 8 割。普通の当たり（グローブの 78 Hz の「ドォン」）は 0.2 s 足らずで、低い帯は 6〜7 割。
        Assert.IsGreaterThan(EffectiveSeconds(plain) + 0.1f, EffectiveSeconds(ko));
        Assert.IsGreaterThan(SoundAnalysis.BandShare(plain, Rate, 0, 150, 0, 250) + 0.25f, SoundAnalysis.BandShare(ko, Rate, 0, 150, 0, 250));
    }

    [TestMethod]
    public void MoreConcussionIsLowerAndLongerWithoutAStep()
    {
        var levels = new[] { 0.02f, 0.05f, 0.2f, 0.6f, 1.5f };
        var low = levels.Select(c => SoundAnalysis.BandShare(Render(Head with { Injury = new Injury(Concussion: c) }), Rate, 0, 150, 0, 250)).ToArray();
        for (var i = 1; i < low.Length; i++)
        {
            Assert.IsGreaterThan(low[i - 1], low[i], $"concussion {levels[i]}");
        }

        // 半分の点より十分小さい量では層はわずか（傷の量の小さい当たりは、ほぼ普通の当たり）。
        var plain = SoundAnalysis.BandShare(Render(Head), Rate, 0, 150, 0, 250);
        Assert.IsLessThan(plain + 0.15f, low[0]);
    }

    /// <summary>周期のある低い「ブーン」は声に聞こえた（2026-12-18 のユーザーの判断）。低い響きは雑音で作り、声の高さ（80〜400 Hz）で繰り返さない。</summary>
    [TestMethod]
    public void ConcussionRumbleHasNoVoicePitch()
    {
        var boom = InjurySound.Boom(1f, new Random(3));
        Assert.IsLessThan(0.1f, VoicedFraction(boom));
    }

    [TestMethod]
    public void BrokenBoneAddsATrainOfHighCracks()
    {
        var plain = Render(Body);
        var bone = Render(Body with { Injury = new Injury(BoneCells: 12) });
        // お手本: 0.3〜0.45 s に 2 kHz より上が多い割れが 3〜4 個。打った後（60〜300 ms）の高い帯の大きさで見る。
        Assert.IsGreaterThan(4f * BandEnergy(plain, 60, 300, 2000, 20000), BandEnergy(bone, 60, 300, 2000, 20000));
        Assert.IsGreaterThan(EffectiveSeconds(plain) + 0.05f, EffectiveSeconds(bone));
        var more = BandEnergy(Render(Body with { Injury = new Injury(BoneCells: 4) }), 60, 300, 2000, 20000);
        Assert.IsGreaterThan(more, BandEnergy(bone, 60, 300, 2000, 20000) + 1e-6f);
    }

    [TestMethod]
    public void CrushedOrganAddsAWetMidLowTail()
    {
        var plain = Render(Body);
        var organ = Render(Body with { Injury = new Injury(OrganCells: 16) });
        // お手本: 0.37〜0.56 s・重心 300〜600 Hz。打った後の 150〜800 Hz が長く残る。
        Assert.IsGreaterThan(EffectiveSeconds(plain) + 0.08f, EffectiveSeconds(organ));
        Assert.IsGreaterThan(4f * BandEnergy(plain, 150, 400, 150, 800), BandEnergy(organ, 150, 400, 150, 800));
        Assert.IsLessThan(0.6f, EffectiveSeconds(organ), "臓器の音は長すぎない（ユーザーの判断: 前のお手本は長すぎた）");
    }

    [TestMethod]
    public void GatherGivesCellsToTheNearestHitAndConcussionToTheHeadHit()
    {
        using var game = new BoxingGame(seed: 613);
        var victim = game.Cpu;
        var head = victim.HeadPosition;
        var belly = head - new Vector3(0f, 0.6f, 0f);
        var headHit = new HitEvent(game.Player, Hand.Left, victim, HitZone.Head, head, 8f, 2f, 0.5f, 10f);
        var bodyHit = new HitEvent(game.Player, Hand.Right, victim, HitZone.Body, belly, 8f, 2f, 0.5f, 10f);
        ShatterGrain[] grains = [new(BoxerAnatomy.Bone, 0f), new(BoxerAnatomy.Bone, 0f), new(BoxerAnatomy.Bone, 0f), new(BoxerAnatomy.Liver, 0f), new(BoxerAnatomy.Muscle, 0f)];
        var nearBelly = new ShatterEvent(belly + new Vector3(0.05f, 0f, 0f), grains, false);
        var faraway = new ShatterEvent(belly + new Vector3(3f, 0f, 0f), grains, false);
        victim.TwistHead(HeadBlow.At(head, head + new Vector3(0.08f, 0f, 0f), new Vector3(0f, 0f, 4f), 8f));
        Assert.IsGreaterThan(0f, victim.StepConcussion);

        var cues = ImpactAudio.Gather([headHit, bodyHit], [], [nearBelly, faraway]).Where(c => c.Hit is not null).ToArray();

        var onHead = cues.Single(c => c.Position == head).Hit!.Value.Injury;
        var onBody = cues.Single(c => c.Position == belly).Hit!.Value.Injury;
        Assert.AreEqual(new Injury(victim.StepConcussion, 0, 0), onHead);
        Assert.AreEqual(new Injury(0f, 3, 1), onBody);
    }

    /// <summary>刃が通り抜けた歩のように打撃が確定しなくても、骨・臓器が砕ければ同じ傷の層が主音として鳴る（背景の小さな粒に埋もれない）。</summary>
    [TestMethod]
    public void BoneBrokenWithoutAConfirmedHitStillSoundsAsAWound()
    {
        ShatterGrain[] grains = [new(BoxerAnatomy.Bone, 0f), new(BoxerAnatomy.Bone, 0f), new(BoxerAnatomy.Bone, 0f), new(BoxerAnatomy.Bone, 0f), new(BoxerAnatomy.Muscle, 0f)];
        ShatterGrain[] flesh = [new(BoxerAnatomy.Muscle, 0f), new(BoxerAnatomy.Skin, 0f), new(BoxerAnatomy.Muscle, 0f), new(BoxerAnatomy.Skin, 0f), new(BoxerAnatomy.Muscle, 0f), new(BoxerAnatomy.Skin, 0f)]; // 6 セル: 断った量の 2 乗で音量が伸びるので、数セルのかすりは背景のまま
        ShatterGrain[] chips = [new(BoxerAnatomy.Wood, 0f), new(BoxerAnatomy.Iron, 0f)];
        var cut = new ShatterEvent(Vector3.Zero, grains, false);
        var graze = new ShatterEvent(new Vector3(2f, 0f, 0f), flesh, false, Cut: true);
        var crushed = new ShatterEvent(new Vector3(0f, 2f, 0f), flesh, false, Cut: false);
        var splinters = new ShatterEvent(new Vector3(-2f, 0f, 0f), chips, false, Cut: true);
        var cues = ImpactAudio.Gather([], [], [cut, graze, crushed, splinters]);
        // 骨は骨の層。接触の圧力が断った肉・皮膚は斬る量。潰して掘った肉（床に倒れた・打撲）と武器の木・鉄のかけらは傷ではない。
        Assert.AreEqual(new Injury(0f, 4, 0), cues.Single(c => c.Shatter == cut).Wound);
        Assert.AreEqual(new Injury(CutCells: 6), cues.Single(c => c.Shatter == graze).Wound);
        Assert.IsTrue(cues.Single(c => c.Shatter == crushed).Wound.IsNone);
        Assert.IsTrue(cues.Single(c => c.Shatter == splinters).Wound.IsNone);

        var voices = new ImpactAudio().Push(0, cues);
        var wound = voices.Single(v => v.Cue.Shatter == cut);
        Assert.IsGreaterThan(ImpactAudio.BackgroundPeakBudget, SoundAnalysis.PeakOf(wound.Pcm), "主音: 背景の予算より大きい");
        Assert.IsLessThan(0.061f, SoundAnalysis.PeakOf(voices.Single(v => v.Cue.Shatter == splinters).Pcm), "武器のかけらは今まで通り背景");
    }

    /// <summary>
    /// 刃が肉を断つ音: 断った量が多いほど打撃の低い「ゴッ」が引き、肉の厚み（250 Hz〜1 kHz の濡れた胴）が増える（ユーザー 2026-12-19「軽い・薄い」）。
    /// 断ち量 0（峰・刃の無い当たり）は打撃のまま、かすり（2 セル）はほぼ打撃のままで、深い断ちとはっきり違う（連続）。
    /// </summary>
    [TestMethod]
    public void CuttingFleshSoundsLikeASliceWithWeight()
    {
        var blow = new HitTone(0.6f, 0.7f, HitTarget.Body, HitSurface.Metal);
        var plain = Render(blow);
        var shallow = Render(blow with { Injury = new Injury(CutCells: 2) });
        var mid = Render(blow with { Injury = new Injury(CutCells: 8) });
        var deep = Render(blow with { Injury = new Injury(CutCells: 30) });
        float Low(float[] x) => SoundAnalysis.BandShare(x, Rate, 0, 100, 0, 250);
        float Body(float[] x) => SoundAnalysis.BandShare(x, Rate, 0, 150, 250, 1000);
        Assert.IsGreaterThan(Low(deep), Low(plain), "打撃の低い「ゴッ」は断つほど引く");
        Assert.IsLessThan(0.3f, Low(deep));
        Assert.IsGreaterThan(Body(plain) + 0.1f, Body(mid), "断つと肉の厚みが出る");
        Assert.IsGreaterThan(Body(mid) + 0.15f, Body(deep), "深いほど厚い");
        Assert.IsGreaterThan(Body(shallow) + 0.3f, Body(deep), "かすりと深い断ちは別の音");
        Assert.IsLessThan(Body(plain) + 0.05f, Body(shallow), "かすり（2 セル）は打撃のまま近い");
        Assert.IsGreaterThan(EffectiveSeconds(plain) + 0.1f, EffectiveSeconds(deep));
        Assert.IsLessThan(0.5f, EffectiveSeconds(deep));
    }

    /// <summary>有効打と軽い当たりの差: 同じ打撃の大きさで、深く断った音量はかすりの 2 倍以上。断ち量 0（峰）は打撃の音量のまま。</summary>
    [TestMethod]
    public void DeepCutsAreMuchLouderThanGrazes()
    {
        const float strike = 0.3f;
        Assert.AreEqual(strike, InjurySound.CutLoudness(strike, new Injury()), 1e-6f, "峰は打撃のまま");
        var graze = InjurySound.CutLoudness(strike, new Injury(CutCells: 1));
        var deep = InjurySound.CutLoudness(strike, new Injury(CutCells: 30));
        Assert.IsGreaterThan(graze * 2f, deep);
        Assert.IsLessThan(strike + 0.05f, graze, "かすりは打撃より大きくならない");
        var previous = 0f;
        foreach (var cells in new[] { 8, 16, 30, 60 })
        {
            var loud = InjurySound.CutLoudness(0f, new Injury(CutCells: cells));
            Assert.IsGreaterThan(previous, loud, "打撃の大きさが無くても、断った量で音量が単調に増える");
            previous = loud;
        }
    }

    [TestMethod]
    public void MutedHitsAlsoMuteTheWoundLayer()
    {
        ShatterGrain[] grains = [new(BoxerAnatomy.Bone, 0f), new(BoxerAnatomy.Heart, 0f)];
        var cues = ImpactAudio.Gather([], [], [new ShatterEvent(Vector3.Zero, grains, false)], playHits: false);
        Assert.IsTrue(cues.All(c => !c.IsPrimary));
    }

    /// <summary>刃が何歩もかけて断つと砕けが続けて届く。同じ所の傷は、同じ歩なら 1 つの声にまとめ、鳴っている間に届いた次の歩の砕けは背景に回す（声が積み重ならない）。</summary>
    [TestMethod]
    public void ACutThroughManyStepsIsOneWoundVoiceAtATime()
    {
        ShatterGrain[] grains = [new(BoxerAnatomy.Bone, 0f), new(BoxerAnatomy.Liver, 0f)];
        ShatterEvent At(float x) => new(new Vector3(x, 0f, 0f), grains, false);
        var audio = new ImpactAudio();
        var first = audio.Push(0, ImpactAudio.Gather([], [], [At(0f), At(0.1f), At(0.2f)]));
        Assert.AreEqual(1, first.Count(v => !v.Cue.Wound.IsNone));
        Assert.AreEqual(new Injury(0f, 3, 3), first.Single(v => !v.Cue.Wound.IsNone).Cue.Wound);
        var next = audio.Push(1d / 240d, ImpactAudio.Gather([], [], [At(0.05f)]));
        Assert.IsTrue(next.All(v => v.Cue.Wound.IsNone));
        Assert.IsTrue(next.All(v => SoundAnalysis.PeakOf(v.Pcm) <= 0.061f));
        var later = audio.Push(2d, ImpactAudio.Gather([], [], [At(0.05f)]));
        Assert.AreEqual(1, later.Count(v => !v.Cue.Wound.IsNone), "前の傷の声が終われば、また鳴る");
    }

    /// <summary>刃がかすっただけの打撃（浅い断ち）は、そのあと同じ所で砕けた骨・臓器の傷の声を抑えない。深く断った打撃は抑える（同じ傷を 2 度鳴らさない）。</summary>
    [TestMethod]
    public void AGrazingCutDoesNotSilenceTheBoneWoundThatFollows()
    {
        ShatterGrain[] bone = [new(BoxerAnatomy.Bone, 0f), new(BoxerAnatomy.Bone, 0f)];
        ImpactCue Blow(int cut) => new(Vector3.Zero, 0, new HitTone(0.6f, 0.7f, HitTarget.Body, HitSurface.Metal, Injury: new Injury(CutCells: cut)));
        ImpactCue[] Later() => ImpactAudio.Gather([], [], [new ShatterEvent(new Vector3(0.05f, 0f, 0f), bone, false, Cut: true)]).ToArray();

        var grazed = new ImpactAudio();
        grazed.Push(0, [Blow(1)]);
        Assert.AreEqual(1, grazed.Push(0.05d, Later()).Count(v => !v.Cue.Wound.IsNone), "かすった刃の後の骨は、傷の声として鳴る");

        var deep = new ImpactAudio();
        deep.Push(0, [Blow(30)]);
        Assert.IsTrue(deep.Push(0.05d, Later()).All(v => v.Cue.Wound.IsNone), "深く断った打撃の声が鳴っている間は背景");
    }

    [TestMethod]
    public void NonFiniteInjuryIsRejectedAtTheBoundary()
    {
        Assert.IsTrue(new Injury(float.NaN).IsNone);
        Assert.AreEqual(0, InjurySound.Layer([0.5f], new Injury(float.NaN), 1).Length - 1);
        var cue = new ImpactCue(Vector3.Zero, 0, new HitTone(0.5f, 0.5f, HitTarget.Head, Injury: new Injury(float.PositiveInfinity)));
        Assert.ThrowsExactly<ArgumentException>(() => new ImpactAudio().Push(0, [cue]));
    }

    [TestMethod]
    public void StepConcussionIsWhatThisStepKnockedOut()
    {
        using var game = new BoxingGame(seed: 613);
        var victim = game.Cpu;
        var head = victim.HeadPosition;
        var before = victim.Concussion;
        victim.TwistHead(HeadBlow.At(head, head + new Vector3(0.08f, 0f, 0f), new Vector3(0f, 0f, 4f), 8f));
        Assert.AreEqual(victim.Concussion - before, victim.StepConcussion, 1e-6f);
        game.Step(default, 1f / 240f);
        Assert.AreEqual(0f, victim.StepConcussion);
    }

    private static float BandEnergy(float[] x, float fromMs, float toMs, float lowHz, float highHz)
    {
        var from = (int)(fromMs * Rate / 1000f);
        var to = Math.Min(x.Length, (int)(toMs * Rate / 1000f));
        if (to <= from)
        {
            return 0f;
        }

        var share = SoundAnalysis.BandShare(x, Rate, fromMs, toMs, lowHz, highHz);
        var energy = 0f;
        for (var n = from; n < to; n++)
        {
            energy += x[n] * x[n];
        }

        return share * energy;
    }

    /// <summary>お手本の物差し（features.py の voiced）と同じ: 40 ms の枠のうち、80〜400 Hz の周期の正規化した自己相関が 0.6 以上の割合。</summary>
    private static float VoicedFraction(float[] x)
    {
        var frame = (int)(0.04f * Rate);
        var hop = (int)(0.01f * Rate);
        var (lo, hi) = (Rate / 400, Rate / 80);
        int voiced = 0, total = 0;
        for (var s = 0; s + frame <= x.Length; s += hop)
        {
            var f = x.AsSpan(s, frame).ToArray();
            var mean = f.Average();
            for (var i = 0; i < f.Length; i++)
            {
                f[i] -= mean;
            }

            var energy = f.Sum(v => v * v);
            if (energy < 1e-8f)
            {
                continue;
            }

            var best = 0f;
            for (var lag = lo; lag <= hi; lag++)
            {
                var ac = 0f;
                for (var i = 0; i + lag < f.Length; i++)
                {
                    ac += f[i] * f[i + lag];
                }

                best = MathF.Max(best, ac / energy);
            }

            total++;
            voiced += best >= 0.6f ? 1 : 0;
        }

        return total == 0 ? 0f : voiced / (float)total;
    }
}
