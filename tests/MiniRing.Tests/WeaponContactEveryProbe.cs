using System.Numerics;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 調査用（通常の実行から外す）: 手に持たない剣を前腕へ当てる試験（<see cref="WeaponDrills"/> の sword-edge・sword-flat）の、毎コマの速さと壊したセルを、
/// 武器の当たりの刻み（<see cref="BoxingGame.DefaultWeaponContactEvery"/>）を 1 と 2 にして並べる（docs/PERFORMANCE.md §12.8）。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class WeaponContactEveryProbe
{
    [TestMethod]
    public void EdgeAndFlat_SpeedPerFrame_ForEachInterval()
    {
        foreach (var every in new[] { 1, 2 })
        {
            var saved = BoxingGame.DefaultWeaponContactEvery;
            BoxingGame.DefaultWeaponContactEvery = every;
            try
            {
                foreach (var name in new[] { "sword-edge", "sword-flat" })
                {
                    var trial = WeaponDrills.Trials.Single(t => t.Name == name);
                    using var game = WeaponDrills.StillMatch();
                    var shot = trial.Setup(game);
                    var line = new List<string>();
                    for (var frame = 1; frame <= 10; frame++)
                    {
                        WeaponDrills.Run(trial, game, shot, 1, 1f / 60f);
                        var state = game.World.GetState(shot.Weapon.Body.BodyId);
                        line.Add($"{Vector3.Dot(state.LinearVelocity, shot.Heading):0.00}");
                    }

                    Console.WriteLine($"every {every} {name}: speed per frame [{string.Join(" ", line)}]");
                }
            }
            finally
            {
                BoxingGame.DefaultWeaponContactEvery = saved;
            }
        }
    }
}
