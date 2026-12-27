using System.Diagnostics;
using Aigis.Render;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>空中の血の費用: 動脈を 3 つ断った体を 8 秒立たせ、描く物の数と、血の計算・描く物を並べる時間の平均を出す（前後の比べ用）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class BloodAirProbe
{
    [TestMethod]
    public void Cost()
    {
        using var game = WeaponDrills.StillMatch();
        BleedWound.OpenCarotid(game.Cpu, 0);
        BleedWound.CutArtery(game.Cpu, game.Cpu.Parts.LeftUpperArm, 1f);
        BleedWound.CutArtery(game.Player, game.Player.Parts.LeftUpperArm, 1f);
        var spill = new BloodSpill();
        spill.Place(game.Ring.SurfaceCenter, 5.3f, game.Ring.SurfaceCenter.Y);
        var into = new List<PrimitiveInstance>();
        var (frames, drawn, most, cubes) = (0, 0L, 0, 0L);
        var (write, step) = (new Stopwatch(), new Stopwatch());
        for (var t = 0f; t < 8f; t += 1f / 60f)
        {
            game.Step(default, 1f / 60f);
            step.Start();
            spill.Step(game.AllFighters, 1f / 60f);
            step.Stop();
            into.Clear();
            write.Start();
            spill.WriteInstances(into);
            write.Stop();
            var air = into.Count(i => i.Kind != PrimitiveKind.Cube);
            frames++;
            drawn += air;
            cubes += into.Count - air;
            most = Math.Max(most, air);
        }

        Console.WriteLine($"空中の描く物 平均 {drawn / (float)frames:F0}・最大 {most}、体の濡れたセル 平均 {cubes / (float)frames:F0}、並べる時間 {write.Elapsed.TotalMilliseconds / frames:F3} ms、血の計算 {step.Elapsed.TotalMilliseconds / frames:F3} ms");
    }
}
