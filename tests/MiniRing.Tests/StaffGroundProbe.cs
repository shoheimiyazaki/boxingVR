using System.Collections.Concurrent;
using MiniRing.Characters;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>調査: 倒れた相手への攻めで攻め手が倒れる割合を、六尺棒（左手前・端の握り）と杖（前の握り）で比べる。棒を持って倒れている側・棒で攻める側の両方。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class StaffGroundProbe
{
    private static readonly (string Attacker, WeaponKind? AttackerWeapon, string Victim, WeaponKind? VictimWeapon, string Move)[] Scenes =
    [
        ("konrad", null, "daichi", WeaponKind.Staff, "cut"),
        ("konrad", null, "daichi", WeaponKind.Jo, "cut"),
        ("jin", null, "daichi", WeaponKind.Staff, "cut"),
        ("jin", null, "daichi", WeaponKind.Jo, "cut"),
        ("daichi", WeaponKind.Staff, "jin", null, "thrust"),
        ("daichi", WeaponKind.Jo, "jin", null, "thrust"),
        ("daichi", WeaponKind.Staff, "jin", null, "cut"),
        ("daichi", WeaponKind.Jo, "jin", null, "cut"),
    ];

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void FallsPerSwing()
    {
        var rows = new ConcurrentBag<(int Scene, int Seed, GroundSwingMeter.Swing? Swing)>();
        var jobs = Enumerable.Range(0, Scenes.Length).SelectMany(s => Enumerable.Range(1, 48).Select(seed => (Scene: s, Seed: seed)));
        Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = 6 }, j =>
        {
            var s = Scenes[j.Scene];
            static FighterCharacter With(string id, WeaponKind? w) => CharacterRoster.Get(id) is var c && w is { } k ? c with { Weapon = k } : c;
            rows.Add((j.Scene, j.Seed, GroundSwingMeter.Measure(With(s.Attacker, s.AttackerWeapon), With(s.Victim, s.VictimWeapon), s.Move, j.Seed)));
        });
        foreach (var g in rows.GroupBy(r => r.Scene).OrderBy(g => g.Key))
        {
            var s = Scenes[g.Key];
            var swings = g.Where(r => r.Swing is not null).Select(r => r.Swing!).ToList();
            TestContext.WriteLine($"ROW {s.Attacker}({s.AttackerWeapon}) -> {s.Victim}({s.VictimWeapon}) {s.Move}: swings {swings.Count}/48, fell {swings.Count(x => x.Fell)} [{string.Join(' ', swings.Where(x => x.Fell).Select(x => x.Seed))}], victim cells {(swings.Count > 0 ? swings.Average(x => x.VictimCells) : 0):0}, own cells {(swings.Count > 0 ? swings.Average(x => x.SelfCells) : 0):0}");
        }
    }
}
