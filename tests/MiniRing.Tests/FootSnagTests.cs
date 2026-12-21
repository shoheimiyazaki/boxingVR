namespace MiniRing.Tests;

/// <summary>
/// 移動の出だしの引っかかり（2026-11-26、docs/arena/foot_snag.md）: 意図操作で、直す前に足が出ずに止まった・進まなかった足と重心の状態から方向キーを入れても、
/// 体が止まらず進み、足が空回り（下ろしては同じ所へ踏み出す）しない。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class FootSnagTests
{
    public TestContext TestContext { get; set; } = null!;

    /// <summary>
    /// 直す前の値（FootSnagProbe、5 種の最悪）: ステップの後に前へ 0.37 秒止まった・後ろ足の前蹴りの後に左後ろへ進みが歩く速さの 38 %。
    /// 直した後は全 96 組で止まりが 0.15 秒以下・進みが 46 % 以上。1.2 秒に踏む歩数は 4〜6 歩（足の空回りが無い）。
    /// ステップの後に後ろへは、踏み込みで前へ流れた体を脚のバネの着地の減速で止める時間なので（直す前も今も進み 47 %）ここでは見ない。
    /// 右ストレートの後に後ろへも同じ理由で進みの下限を下げる（体の版 157、仮）: 足が計画どおりに付いていくようになって、踏み込んだ前足が 10 cm 先（z 4.90 → 5.00）に着き、
    /// 体は足に止められずに前へ 1.58 → 1.75 m/s で流れる（前は遅れた前足が体を引き止めていた: 直したのはこの遅れ）。体を運ぶ力は両方とも上限（約 7.9 m/s²）で止めていて、
    /// 体を受け止める 1 歩目で後ろ足を前へ運ぶ脚の質量（速く運ぶほど骨盤を前へ連れる）の分だけ、後ろへ向くのが 0.1 秒遅れる（進み 0.45 → 0.38、止まりは 0.10 秒）。
    /// 前の体（サーボ 5.958 rad/s・宙の足も 150 N）では 0.45。宙の足を股の筋の力で引いたまま脚のサーボの速さを 5.958〜17.87 と変えても 0.32〜0.38 で、効いているのは宙の足を引く力（FootSnagTraceProbe の掃引、2026-12-22）。
    /// 前の体の 0.45 の出どころ（2026-12-22、足の跡）: 体を受け止める後ろ足が計画の着地点（z 4.57）より 16 cm 手前（4.41）で着き、支えの中心が体の後ろに残ったので、
    /// 体を支えの中心へ寄せる力が体を後ろへ引いていた（遅れの効き）。今は足が計画どおり 4.57〜4.59 に着き、寄せる力は前の足の方へ向く（0.35）。
    /// 体を運ぶ側で直す案は 2 つ試して外した: (1) 宙の足の反作用を床が受ける（HoldSwingReaction）→ 移動の指令の無い体が 1 m/s で歩き続けた。
    /// (2) 寄せる点を骨盤から捕捉点（骨盤 ＋ 速さ ÷ ω）へ → 歩く間は支えの中心が捕捉点より後ろにあるので歩きを止める向きに効き、ステップの後に前へ 0.83 → 0.66・
    /// 前蹴りの後に後ろへ 0.63 → 0.41 と全部が遅くなり、右ストレートの後に後ろへも 0.35 → 0.30。この組の進みの下限は 0.34 にする。
    /// </summary>
    [TestMethod]
    public void AfterSteppingKickingOrPunching_TheFirstMoveDoesNotStall()
    {
        var cases = new (FootSnagDrill.Setup Setup, string Direction, float Progress)[]
        {
            (FootSnagDrill.Setup.Step, "F", 0.42f), (FootSnagDrill.Setup.KickRear, "BL", 0.42f),
            (FootSnagDrill.Setup.KickRear, "B", 0.42f), (FootSnagDrill.Setup.Reverse, "F", 0.42f), (FootSnagDrill.Setup.Straight, "B", 0.34f),
        };
        foreach (var (setup, name, progress) in cases)
        {
            var direction = FootSnagDrill.Directions.First(d => d.Name == name).Direction;
            var r = FootSnagDrill.Run(setup, name, direction);
            TestContext.WriteLine(FootSnagDrill.Row(r));
            Assert.IsTrue(r.Standing, $"{setup} {name}: stays on its feet");
            Assert.IsLessThan(0.25f, r.LongestStall, $"{setup} {name}: the body stood still for {r.LongestStall:0.00} s");
            Assert.IsGreaterThan(progress, r.Progress, $"{setup} {name}: pelvis speed along the command / walking speed {r.Progress:0.00}");
            Assert.IsLessThanOrEqualTo(10, r.Steps, $"{setup} {name}: {r.Steps} steps in {FootSnagDrill.MeasureSeconds} s (stepping in place)");
        }
    }
}
