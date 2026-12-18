using System.Diagnostics;
using System.Numerics;
using Aigis.Render;

namespace MiniRing.Tests;

/// <summary>床の血の液膜の 1 フレームの費用（調査用。重い場面: 大きな血だまり 3 つに落ち続ける 60 Hz）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class BloodFilmCostProbe
{
    [TestMethod]
    public void StepAndRender_CostPerFrame()
    {
        var film = new BloodFilm(1024);
        film.Place(new Vector2(0f, 0f), 7.15f);
        var sheet = new DynamicTexture(1024, 1024);
        var look = BloodLook.Default;
        var rng = new Random(7);
        var spots = new[] { new Vector2(-1f, 0.5f), new Vector2(0.8f, -0.6f), new Vector2(0.2f, 1.2f) };
        var worst = 0.0;
        double deposit = 0, step = 0, render = 0, worstStep = 0, worstRender = 0, worstDeposit = 0;
        var total = 0.0;
        const int frames = 60 * 30;
        for (var f = 0; f < frames; f++)
        {
            var now = f / 60f;
            var watch = Stopwatch.StartNew();
            for (var k = 0; k < 4; k++)
            {
                var spot = spots[rng.Next(spots.Length)] + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.1f;
                film.Deposit(spot, 4e-7f * 3f, now, Vector2.Zero, 2f, look);
            }

            var tDeposit = watch.Elapsed.TotalMilliseconds;
            film.Step(now, 1f / 60f, look);
            var tStep = watch.Elapsed.TotalMilliseconds - tDeposit;
            film.Render(now, look, sheet);
            var ms = watch.Elapsed.TotalMilliseconds;
            var tRender = ms - tDeposit - tStep;
            deposit += tDeposit;
            step += tStep;
            render += tRender;
            worstStep = Math.Max(worstStep, tStep);
            worstRender = Math.Max(worstRender, tRender);
            worstDeposit = Math.Max(worstDeposit, tDeposit);
            total += ms;
            worst = Math.Max(worst, ms);
        }

        Console.WriteLine($"parts: deposit {deposit / frames:0.000} (worst {worstDeposit:0.0}), step {step / frames:0.000} (worst {worstStep:0.0}), render {render / frames:0.000} (worst {worstRender:0.0})");
        Console.WriteLine($"film: mean {total / frames:0.000} ms, worst {worst:0.00} ms, wet {film.WetArea():0.00} m2, volume {film.Volume() * 1e6f:0.0} mL");
    }
}
