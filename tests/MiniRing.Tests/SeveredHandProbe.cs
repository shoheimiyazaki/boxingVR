using MiniRing.Characters;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 調査用: 名簿の武器のキャラ同士の試合で、腕が切れた・折れた手が、何にも覆われない（描画が球を描く）時間を種ごとに数える
/// （2026-12-16、「切られた腕の先が古い球体の拳になる」の再現の種探し）。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class SeveredHandProbe
{
    [TestMethod]
    [DataRow("jin", "konrad")]
    public void SeveredHands_UncoveredTime(string redId, string blueId)
    {
        var red = CharacterRoster.Get(redId);
        var blue = CharacterRoster.Get(blueId);
        const float dt = 1f / 60f;
        for (var seed = 1; seed <= 8; seed++)
        {
            using var game = new BoxingGame(seed: seed, corners: CharacterBout.For(red, blue, seed));
            var firstSever = new Dictionary<(string, Hand), float>();
            var uncovered = new Dictionary<(string, Hand), float>();
            var fisted = new Dictionary<(string, Hand), float>();
            for (var t = 0f; t < 90f; t += dt)
            {
                game.Step(default, dt);
                foreach (var (name, f) in new[] { ("red", game.Player), ("blue", game.Cpu) })
                {
                    foreach (var hand in new[] { Hand.Left, Hand.Right })
                    {
                        if (!f.ArmSevered(hand))
                        {
                            continue;
                        }

                        var key = (name, hand);
                        firstSever.TryAdd(key, t);
                        if (!f.FistCovered(hand))
                        {
                            uncovered[key] = uncovered.GetValueOrDefault(key) + dt;
                        }

                        if (game.GloveOf(f, hand) is { Kind: WeaponKind.Fist })
                        {
                            fisted.TryAdd(key, t);
                        }
                    }
                }
            }

            foreach (var (key, at) in firstSever)
            {
                Console.WriteLine($"seed {seed} {key.Item1} {key.Item2}: severed at {at:F2}s, uncovered {uncovered.GetValueOrDefault(key):F2}s, fist at {(fisted.TryGetValue(key, out var x) ? x.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) : "-")}");
            }

            if (firstSever.Count == 0)
            {
                Console.WriteLine($"seed {seed}: no arm severed");
            }
        }
    }
}
