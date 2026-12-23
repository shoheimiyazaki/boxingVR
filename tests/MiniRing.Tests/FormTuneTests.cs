using System.Text.Json.Nodes;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 型の経路の差分（<see cref="FormTune"/>・<see cref="WeaponStyle.Forms"/>、教育の側）。差分が無ければ教科書の型そのもの、
/// 時計の速さは同じ道を短い時間でなぞる、知らない型の名前・範囲の外は断る。
/// </summary>
[TestClass]
public sealed class FormTuneTests
{
    [TestMethod]
    public void NoTune_LeavesTheTextbookFormsAsTheyAre()
    {
        var kesa = FormSwordsman.Forms(WeaponKind.Katana).First(f => f.Name == "flow-kesa");
        Assert.AreSame(kesa, FormTune.Identity.Apply(kesa));
        var plain = FormSwordsman.Techniques(WeaponKind.Katana, 0.6f, 0f);
        var empty = FormSwordsman.Techniques(WeaponKind.Katana, 0.6f, 0f, new Dictionary<string, FormTune>());
        CollectionAssert.AreEqual(plain.Select(t => (t.Name, t.Range)).ToList(), empty.Select(t => (t.Name, t.Range)).ToList());
    }

    [TestMethod]
    public void Tempo_TracesTheSamePathInLessTime_AndStepsAsFar()
    {
        var kesa = FormSwordsman.Forms(WeaponKind.Katana).First(f => f.Name == "flow-kesa");
        var fast = new FormTune(Tempo: 2f).Apply(kesa);
        Assert.AreEqual(kesa.Duration / 2f, fast.Duration, 1e-5f);
        foreach (var t in new[] { 0.1f, 0.4f, 0.9f })
        {
            Assert.AreEqual(0f, Vector3Distance(kesa.Sample(t).Right, fast.Sample(t / 2f).Right), 1e-5f, "same hand path");
        }

        // 腰の歩く速さ × 時間 = 踏み込む距離は同じ。
        var stepSlow = kesa.Frames.Aggregate(System.Numerics.Vector3.Zero, (s, f) => s + (f.Velocity * kesa.FrameTime));
        var stepFast = fast.Frames.Aggregate(System.Numerics.Vector3.Zero, (s, f) => s + (f.Velocity * fast.FrameTime));
        Assert.AreEqual(0f, Vector3Distance(stepSlow, stepFast), 1e-4f);
    }

    [TestMethod]
    public void Tilt_RaisesTheBladeAroundTheRightHand_WithBothHandsStillOnTheHilt()
    {
        var kesa = FormSwordsman.Forms(WeaponKind.Katana).First(f => f.Name == "flow-kesa");
        const float Angle = 0.3f;
        var raised = new FormTune(Tilt: Angle).Apply(kesa);
        for (var i = 0; i < kesa.Frames.Count; i++)
        {
            var (a, b) = (kesa.Frames[i], raised.Frames[i]);
            Assert.AreEqual(a.Right, b.Right, "the blade turns around the right hand");
            Assert.AreEqual(0f, System.Numerics.Vector3.Dot(b.Blade, b.Edge), 1e-4f, "the edge stays square to the blade");
            Assert.AreEqual(Vector3Distance(a.Right, a.Left), Vector3Distance(b.Right, b.Left), 1e-4f, "the hands stay as far apart on the hilt");
            // 起きる角は、刃の水平の成分に比例する（水平な刃で Angle、真上・真下の刃で 0 へ連続に）。
            var level = MathF.Sqrt(1f - (a.Blade.Y * a.Blade.Y));
            Assert.AreEqual(MathF.Asin(Math.Clamp(a.Blade.Y, -1f, 1f)) + (Angle * level) is var up && up > MathF.PI / 2f ? MathF.PI - up : up, MathF.Asin(Math.Clamp(b.Blade.Y, -1f, 1f)), 2e-3f, $"frame {i}");
        }
    }

    [TestMethod]
    public void Yaw_TurnsTheWholePathAroundTheBody_KeepingItsShape()
    {
        var men = FormSwordsman.Forms(WeaponKind.Katana).First(f => f.Name == "flow-men");
        const float Angle = 0.3f;
        var turned = new FormTune(Yaw: Angle).Apply(men);
        for (var i = 0; i < men.Frames.Count; i++)
        {
            var (a, b) = (men.Frames[i], turned.Frames[i]);
            Assert.AreEqual(a.Right.Y, b.Right.Y, 1e-5f, "the heights do not change");
            Assert.AreEqual(a.Blade.Y, b.Blade.Y, 1e-5f, "the blade keeps its pitch");
            Assert.AreEqual(Vector3Distance(a.Right, a.Left), Vector3Distance(b.Right, b.Left), 1e-4f, "the hands stay as far apart on the hilt");
            Assert.AreEqual(0f, System.Numerics.Vector3.Dot(b.Blade, b.Edge), 1e-4f, "the edge stays square to the blade");
            Assert.AreEqual((a.Head, a.Twist, a.Velocity), (b.Head, b.Twist, b.Velocity), "the body and the feet stay");
        }

        // 正の角は、前を向いた刃を左（+X）へ回す。
        var forward = men.Frames.First(f => f.Blade.Z > 0.9f);
        Assert.IsTrue(new FormTune(Yaw: Angle).Apply(men).Frames[men.Frames.ToList().IndexOf(forward)].Blade.X > forward.Blade.X);
    }

    [TestMethod]
    public void Tempo_KeepsEachStrikeOnTheSameFrame()
    {
        // 的を通る時刻（Strikes）も時計と一緒に縮む: 速くした型でも、打ちは同じフレーム（同じ手の位置）にある。
        var joined = FormSwordsman.Forms(WeaponKind.Katana).First(f => f.Name == "flow-kesa-gyaku-kesa");
        Assert.IsNotNull(joined.Strikes);
        foreach (var tempo in new[] { 0.7f, 1.3f, 2f })
        {
            var tuned = new FormTune(Tempo: tempo).Apply(joined);
            Assert.IsNotNull(tuned.Strikes);
            Assert.HasCount(joined.Strikes.Count, tuned.Strikes);
            foreach (var (a, b) in joined.Strikes.Zip(tuned.Strikes))
            {
                Assert.AreEqual(MathF.Round(a / joined.FrameTime), MathF.Round(b / tuned.FrameTime), $"tempo {tempo}: strike frame index");
                Assert.AreEqual(0f, Vector3Distance(joined.Sample(a).Right, tuned.Sample(b).Right), 1e-4f, $"tempo {tempo}: same hand at the strike");
            }
        }
    }

    [TestMethod]
    public void Reach_ShiftsTheRangeOfThatFormOnly()
    {
        var plain = FormSwordsman.Techniques(WeaponKind.Katana, 0.6f, 0f);
        var tuned = FormSwordsman.Techniques(WeaponKind.Katana, 0.6f, 0f, new Dictionary<string, FormTune> { ["flow-kesa"] = new(Reach: -0.1f) });
        foreach (var (a, b) in plain.Zip(tuned))
        {
            Assert.AreEqual(a.Range + (a.Name == "flow-kesa" ? -0.1f : 0f), b.Range, 1e-5f, a.Name);
        }
    }

    [TestMethod]
    public void Education_CarriesFormTunes_AndRefusesUnknownFormsOrOutOfRangeValues()
    {
        var educated = WeaponEducation.Resolve(WeaponKind.Katana, JsonNode.Parse("{ \"Forms\": { \"flow-kesa\": { \"Tempo\": 1.3, \"Lift\": 0.1 } } }")!.AsObject())!;
        Assert.AreEqual(1.3f, educated.Forms!["flow-kesa"].Tempo);
        Assert.AreEqual(1f, educated.Forms["flow-kesa"].Twist, "values not written stay the identity");
        Assert.ThrowsExactly<InvalidDataException>(() => WeaponEducation.Resolve(WeaponKind.Katana, JsonNode.Parse("{ \"Forms\": { \"flow-kesa\": { \"Tempo\": 9 } } }")!.AsObject()));
        var typo = educated with { Forms = new Dictionary<string, FormTune> { ["kessa"] = new(Tempo: 1.2f) } };
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => FormSwordsman.Bot(WeaponKind.Katana, 1, 0.6f, FighterTuning.Default, typo));
    }

    [TestMethod]
    public void Follow_RaisesTheHandsByTheShareOfTheHeadHeightGap_AndIsCarriedByTheTechnique()
    {
        Assert.AreEqual(0f, FormTune.FollowLift(0f, 2f, 1.6f, 0.6f), "no follow, no shift");
        Assert.AreEqual(0.5f * 0.12f / 0.6f, FormTune.FollowLift(0.5f, 1.72f, 1.6f, 0.6f), 1e-6f, "a taller opponent lifts the path by the share of the gap, in arm lengths");
        Assert.IsLessThan(0f, FormTune.FollowLift(1f, 1.5f, 1.6f, 0.6f), "a shorter opponent lowers it");
        Assert.AreEqual(0.5f, FormTune.FollowLift(1.5f, 3f, 1.6f, 0.6f), "kept within the width that keeps the form's shape");

        var kesa = FormSwordsman.Forms(WeaponKind.Katana).First(f => f.Name == "flow-kesa");
        Assert.AreSame(kesa, FormTune.Raised(kesa, 0f));
        var raised = FormTune.Raised(kesa, 0.1f);
        foreach (var (a, b) in kesa.Frames.Zip(raised.Frames))
        {
            Assert.AreEqual(0.1f, b.Right.Y - a.Right.Y, 1e-6f);
            Assert.AreEqual(0.1f, b.Left.Y - a.Left.Y, 1e-6f);
            Assert.AreEqual(a.Blade, b.Blade, "the blade's direction is unchanged");
        }

        var tuned = FormSwordsman.Techniques(WeaponKind.Katana, 0.6f, 0f, new Dictionary<string, FormTune> { ["flow-kesa"] = new(Follow: 0.8f) });
        Assert.AreEqual(0.8f, tuned.First(t => t.Name == "flow-kesa").HeadFollow);
        Assert.IsTrue(tuned.Where(t => t.Name != "flow-kesa").All(t => t.HeadFollow == 0f));
        Assert.ThrowsExactly<InvalidDataException>(() => WeaponEducation.Resolve(WeaponKind.Katana, JsonNode.Parse("{ \"Forms\": { \"flow-kesa\": { \"Follow\": 3 } } }")!.AsObject()));
    }

    private static float Vector3Distance(System.Numerics.Vector3 a, System.Numerics.Vector3 b) => System.Numerics.Vector3.Distance(a, b);
}
