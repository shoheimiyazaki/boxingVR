using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Aigis.Foundation.Voxels;
using Aigis.Render;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>空中の血の費用: 動脈を 3 つ断った体を 8 秒立たせ、描く物の数と、血の計算・描く物を並べる時間の平均と、
/// 描いた物すべての指紋を出す（前後の比べ用。結果を変えない最適化なら指紋が同じ）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class BloodAirProbe
{
    private const int Warm = 120;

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
        using var print = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        for (var t = 0f; t < 8f; t += 1f / 60f)
        {
            game.Step(default, 1f / 60f);
            if (frames == Warm)
            {
                StepProfile.Reset(); // 始めは JIT が混ざるので、内訳には数えない
            }

            StepProfile.Enabled = true;
            step.Start();
            spill.Step(game.AllFighters, 1f / 60f);
            step.Stop();
            StepProfile.Enabled = false;
            into.Clear();
            write.Start();
            spill.WriteInstances(into);
            write.Stop();
            foreach (var i in into)
            {
                print.AppendData(MemoryMarshal.AsBytes<float>([i.Model.M11, i.Model.M12, i.Model.M13, i.Model.M21, i.Model.M22, i.Model.M23, i.Model.M31, i.Model.M32, i.Model.M33, i.Model.M41, i.Model.M42, i.Model.M43, i.Color.X, i.Color.Y, i.Color.Z, i.Color.W, i.Dimensions.X, i.Dimensions.Y, i.Dimensions.Z]));
            }

            var air = into.Count(i => i.Kind != PrimitiveKind.Cube);
            frames++;
            drawn += air;
            cubes += into.Count - air;
            most = Math.Max(most, air);
        }

        StepProfile.Slot[] slots = [StepProfile.Slot.BloodRead, StepProfile.Slot.BloodAir, StepProfile.Slot.BloodBody, StepProfile.Slot.BloodFlow];
        Console.WriteLine($"内訳 [ms/フレーム] {string.Join('・', slots.Select(s => $"{s} {StepProfile.Milliseconds(s) / (frames - Warm):F3}"))}");
        Console.WriteLine($"空中の描く物 平均 {drawn / (float)frames:F0}・最大 {most}、体の濡れたセル 平均 {cubes / (float)frames:F0}、並べる時間 {write.Elapsed.TotalMilliseconds / frames:F3} ms、血の計算 {step.Elapsed.TotalMilliseconds / frames:F3} ms、描いた物の指紋 {Convert.ToHexString(print.GetHashAndReset())[..16]}");
    }
}
