using System.Diagnostics;
using Aigis.Foundation.Fixed;
using Aigis.Physics.Voxels.Lite;
using MiniRing.Arena;
using MiniRing.Weapons;

namespace MiniRing.Tests;

[TestClass]
[TestCategory("Probe")]
public sealed class LiteProfileProbe
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void MeasureProfileLoad()
    {
        var slice = Fix.FromSingle(FighterTuning.Default.VoxelSize);
        var weapon = Weapon.Build(WeaponKind.Katana);
        using var game = PerfCommand.Create("fist", seed: 1);
        var body = game.Player.Voxels!.Parts;

        void BuildWeapon() => LiteProfile.Build(weapon, slice);
        void BuildBody()
        {
            foreach (var part in body)
            {
                LiteProfile.Build(part.Body.Grid, slice, part.SeverAxis, boneOnly: true);
            }
        }

        Measure("katana", BuildWeapon);
        Measure($"body ({body.Count} grids)", BuildBody);
    }

    private void Measure(string label, Action build)
    {
        const int repeats = 30;
        build();
        var timer = Stopwatch.StartNew();
        for (var i = 0; i < repeats; i++)
        {
            build();
        }

        timer.Stop();
        TestContext.WriteLine($"{label}: {timer.Elapsed.TotalMilliseconds / repeats:F3} ms/build ({repeats} iterations)");
    }
}
