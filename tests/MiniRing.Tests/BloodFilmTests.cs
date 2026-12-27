using System.Numerics;
using Aigis.Render;

namespace MiniRing.Tests;

/// <summary>床の血の液膜（<see cref="BloodFilm"/>）: 体積が保たれ、近い滴が 1 つの血だまりになり、足し続ければ広がって厚くなり、縁が不規則で、厚さから見た目が出る。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class BloodFilmTests
{
    private const int Cells = 256;
    private const float Span = 2f; // 1 セル 7.8 mm
    private static readonly Vector2 Center = new(5f, 5f);
    private static readonly BloodLook Look = BloodLook.Default;

    [TestMethod]
    public void TheFilm_KeepsTheVolumeItWasGiven_WhileItSpreads()
    {
        var film = NewFilm();
        film.Deposit(Center, 3e-6f, 0f, Vector2.Zero, 2f, Look);
        var area0 = film.WetArea();
        var volume0 = film.Volume();
        Assert.AreEqual(3e-6f, volume0, 3e-6f * 0.01f, "足した体積がそのまま膜になる");
        Run(film, 0f, 4f);
        Assert.AreEqual(volume0, film.Volume(), volume0 * 0.01f, "広がっても体積は保たれる（流れは対称）");
        Assert.IsTrue(film.WetArea() > area0, "粘い液体は時間とともに広がる");
    }

    /// <summary>まとめて計算する道（SIMD）は、1 セルずつの参照の道と同じ答えを出す（滴・足で取った跡・乾きかけの混ざる床。格子の端も含む）。</summary>
    [TestMethod]
    public void TheVectorFlow_MatchesTheCellByCellReference()
    {
        BloodFilm[] films = [new BloodFilm(Cells), new BloodFilm(Cells, scalar: true)];
        foreach (var film in films)
        {
            film.Place(Center, Span);
        }

        var rng = new Random(3);
        var now = 0f;
        for (var i = 0; i < 40; i++)
        {
            var at = Center + new Vector2(((float)rng.NextDouble() - 0.5f) * Span, ((float)rng.NextDouble() - 0.5f) * Span);
            var volume = 1e-6f + ((float)rng.NextDouble() * 2e-5f);
            foreach (var film in films)
            {
                film.Deposit(at, volume, now, Vector2.Zero, 2f, Look);
                film.Take(at, 0.05f, 0.3f, now);
                Run(film, now, 0.4f);
            }

            now += 0.4f;
        }

        var different = 0;
        for (var i = 0; i < Cells * Cells; i++)
        {
            var at = Center - new Vector2(Span * 0.5f) + ((new Vector2(i % Cells, i / Cells) + new Vector2(0.5f)) * films[0].CellSize);
            different += films[0].ThicknessAt(at) == films[1].ThicknessAt(at) ? 0 : 1;
        }

        Assert.AreEqual(0, different, "厚さの違うセルの数");
    }

    [TestMethod]
    public void NearbyDrops_BecomeOneConnectedPuddle_NotSeparateSpots()
    {
        var film = NewFilm();
        for (var i = 0; i < 6; i++)
        {
            film.Deposit(Center + new Vector2(0.025f * i, 0f), 2e-7f, 0f, Vector2.Zero, 2f, Look);
        }

        Run(film, 0f, 3f);
        Assert.AreEqual(1, film.WetRegions(), "近い滴は混ざって連続した 1 つの血だまりになる");
    }

    [TestMethod]
    public void ASmallDrop_IsPulledIntoANearbyWetFilm()
    {
        var film = NewFilm();
        film.Deposit(Center, 4e-6f, 0f, Vector2.Zero, 2f, Look);
        Run(film, 0f, 1f);
        film.Deposit(Center + new Vector2(0.10f, 0f), 6e-8f, 1f, Vector2.Zero, 2f, Look);
        Run(film, 1f, 3f);
        Assert.AreEqual(1, film.WetRegions(), "縁の近くに落ちた小さな滴は膜へ引き込まれて混ざる（離れた点にならない）");
    }

    /// <summary>血だまりの近くに落ちた 1 滴（0.7 ml）は、離れた丸でなく、落ちた所から血だまりまでの細長い跡になる。量は変わらない。</summary>
    [TestMethod]
    public void ALoneDropNearAPuddle_ReachesItAsATongue()
    {
        var film = NewFilm();
        film.Deposit(Center, 6e-6f, 0f, Vector2.Zero, 2f, Look);
        var before = film.Volume();
        var at = Center + new Vector2(0.11f, 0f);
        film.Deposit(at, 7e-7f, 0f, Vector2.Zero, 2f, Look);
        Assert.AreEqual(1, film.WetRegions(), "血だまりとつながる");
        Assert.IsTrue(film.ThicknessAt(at - new Vector2(0.015f, 0f)) > 0f, "落ちた所にも跡が残る（血だまりへ瞬間に移らない）");
        Assert.AreEqual(before + 7e-7f, film.Volume(), 1e-9f, "量は変わらない");
    }

    [TestMethod]
    public void KeepingOnFeeding_GrowsBothTheAreaAndTheDepth()
    {
        var fed = NewFilm();
        var once = NewFilm();
        once.Deposit(Center, 1e-6f, 0f, Vector2.Zero, 2f, Look);
        for (var t = 0f; t < 6f; t += 0.1f)
        {
            fed.Deposit(Center, 1e-6f, t, Vector2.Zero, 2f, Look);
            Run(fed, t, 0.1f);
            Run(once, t, 0.1f);
        }

        Assert.IsTrue(fed.WetArea() > 2f * once.WetArea(), "同じ所へ供給し続ければ面積が増える");
        Assert.IsTrue(fed.MaxThickness() > once.MaxThickness(), "同じ所へ供給し続ければ厚みも増える");
    }

    [TestMethod]
    public void ThePuddleEdge_IsIrregular_NotACircle()
    {
        var film = NewFilm();
        film.Deposit(Center, 1.2e-5f, 0f, Vector2.Zero, 2f, Look);
        Run(film, 0f, 6f);
        var radii = new List<float>();
        for (var k = 0; k < 48; k++)
        {
            var angle = k * MathF.Tau / 48f;
            var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            var r = 0f;
            while (r < 0.9f && film.ThicknessAt(Center + (dir * r)) >= BloodFilm.MinWet)
            {
                r += 0.004f;
            }

            radii.Add(r);
        }

        var mean = radii.Average();
        var deviation = MathF.Sqrt(radii.Sum(r => (r - mean) * (r - mean)) / radii.Count);
        Assert.IsTrue(mean > 0.05f, "血だまりができている");
        Assert.IsTrue(deviation / mean > 0.04f, $"縁は完全な円ではない（半径のばらつき {deviation / mean:0.000}）");
    }

    [TestMethod]
    public void TheShading_ComesFromTheThickness_AndFreshBloodShines()
    {
        var film = NewFilm();
        var sheet = new DynamicTexture(Cells, Cells);
        film.Deposit(Center, 8e-6f, 0f, Vector2.Zero, 2f, Look);
        Run(film, 0f, 1f);
        film.Render(1f, Look, sheet);
        var (cx, cy) = (Cells / 2, Cells / 2);
        byte Alpha(int x, int y) => sheet.Rgba[(((y * Cells) + x) * 4) + 3];
        Assert.IsTrue(Alpha(cx, cy) > 200, "厚い所はほぼ不透明");
        var thin = 0;
        var maxLuma = 0;
        var minLuma = 255;
        for (var y = 0; y < Cells; y++)
        {
            for (var x = 0; x < Cells; x++)
            {
                var a = Alpha(x, y);
                if (a is > 20 and < 200)
                {
                    thin++;
                }

                if (a > 100)
                {
                    var i = ((y * Cells) + x) * 4;
                    var luma = (sheet.Rgba[i] + sheet.Rgba[i + 1] + sheet.Rgba[i + 2]) / 3;
                    maxLuma = Math.Max(maxLuma, luma);
                    minLuma = Math.Min(minLuma, luma);
                }
            }
        }

        Assert.IsTrue(thin > 0, "薄い縁は半透明（下の床が透ける）");
        Assert.IsTrue(maxLuma - minLuma > 40, "新鮮な血は縁と凹凸に光沢の明るい所があり、厚い所は暗い");

        // 乾くと光沢が消え、赤褐色の同じ形になる
        film.Render(BloodFilm.DryDelay + Look.DryingSeconds + 20f, Look, sheet);
        var drymax = 0;
        for (var i = 0; i < sheet.Rgba.Length; i += 4)
        {
            if (sheet.Rgba[i + 3] > 100)
            {
                drymax = Math.Max(drymax, (sheet.Rgba[i] + sheet.Rgba[i + 1] + sheet.Rgba[i + 2]) / 3);
            }
        }

        Assert.IsTrue(drymax < maxLuma, "乾いた血は光らない");
        Assert.IsTrue(Alpha(cx, cy) > 150, "乾いても跡は残る");
    }

    [TestMethod]
    public void TheDrySpot_StopsFlowing_AndStaysWhereItDried()
    {
        var film = NewFilm();
        film.Deposit(Center, 3e-6f, 0f, Vector2.Zero, 2f, Look);
        var dried = BloodFilm.DryDelay + Look.DryingSeconds + 5f;
        Run(film, 0f, dried);
        var area = film.WetArea();
        Run(film, dried, 5f);
        Assert.AreEqual(area, film.WetArea(), area * 0.001f, "乾いた血は広がらない");
    }

    private static BloodFilm NewFilm()
    {
        var film = new BloodFilm(Cells);
        film.Place(Center, Span);
        return film;
    }

    private static void Run(BloodFilm film, float from, float seconds)
    {
        const float dt = 1f / 60f;
        for (var t = 0f; t < seconds; t += dt)
        {
            film.Step(from + t, dt, Look);
        }
    }
}
