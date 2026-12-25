using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Voxels;

#pragma warning disable CA1861 // 調査用: 条件の並びを読みやすくその場に書く

namespace MiniRing.Tests;

/// <summary>
/// 調査用（2026-12-25、ユーザーの指摘「ボディ打ちが頭より大幅に弱い・目に見える効果が無い」）: 頭と胴への打撃が、当たり 1 発・試合・打ち続けのそれぞれで
/// 体の張り（<see cref="Fighter.Tone"/>）・腰の高さ・酸素・ダウンへどれだけ効くかを同じ単位で比べる。
/// 調整値は BODY_TUNE="ReflexFadeSeconds=4,…"。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class BodyBlowProbe
{
    private const float Dt = 1f / 240f;

    private static readonly byte[] Organs = [BoxerAnatomy.Liver, BoxerAnatomy.Gut, BoxerAnatomy.Heart, BoxerAnatomy.Lung];

    private static readonly (string Red, string Blue, int Seed)[] Pairs =
        [("marcus", "ramon", 1), ("yoandry", "dmitri", 5), ("marcus", "dmitri", 6), ("ramon", "joao", 2), ("dmitri", "gaston", 3), ("yoandry", "marcus", 4),
         ("joao", "albert", 7), ("vikram", "ramon", 8), ("gaston", "yoandry", 9), ("albert", "vikram", 10), ("joao", "marcus", 11), ("ramon", "gaston", 12)];

    private static FighterTuning Tuning(string? spec = null)
    {
        var tuning = FighterTuning.Default with { };
        foreach (var pair in (spec ?? Environment.GetEnvironmentVariable("BODY_TUNE") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = pair.Split('=');
            typeof(FighterTuning).GetProperty(kv[0].Trim())!.SetValue(tuning, float.Parse(kv[1], CultureInfo.InvariantCulture));
        }

        return tuning;
    }

    private static string F(FormattableString s) => FormattableString.Invariant(s);

    private static string Group(HitZone zone) => zone switch
    {
        HitZone.Chin or HitZone.Temple or HitZone.Head or HitZone.Neck => "head",
        HitZone.Body or HitZone.Liver or HitZone.SolarPlexus or HitZone.Heart => "body",
        _ => "guard",
    };

    private sealed record Blow(string Group, HitZone Zone, float Energy, float Speed, float Mass, float Concussion, float[] Bruise, float Wind, float Damage);

    private sealed record Down(float Concussion, float Core, float ConsciousTone, float CoreTone, float HeadEnergy, float BodyEnergy);

    private static float Q(IEnumerable<float> values, double q)
    {
        var v = values.Order().ToArray();
        return v.Length == 0 ? 0f : v[(int)Math.Min(v.Length - 1, q * v.Length)];
    }

    private static float[] Bruises(Fighter f) => [.. Organs.Select(o => f.Voxels!.BruiseOf(o))];

    /// <summary>名簿の拳の試合: 当たり 1 発ごとの量と、張りの低下を意識の分と腹の分に分けた時間の積分、ダウンの時の状態。</summary>
    private static void Bouts(string label, FighterTuning tuning, AimWeights? redAim = null, int seeds = 0)
    {
        var blows = new ConcurrentBag<Blow>();
        var downs = new ConcurrentBag<Down>();
        var sums = new ConcurrentBag<(double N, double HeadLoss, double CoreLoss, double Core90, double Core70, double Head90, double Head70, double Oxygen, double Concussion, float CoreMin)>();
        var worn = new ConcurrentBag<string>();
        var blood = new ConcurrentBag<(float Loss, bool Dead)>();
        var results = new ConcurrentBag<(int Red, int Blue)>();
        Parallel.ForEach(Pairs, new ParallelOptions { MaxDegreeOfParallelism = 8 }, pair =>
        {
            var red = CharacterRoster.Get(pair.Red);
            var blue = CharacterRoster.Get(pair.Blue);
            var redStyle = red.Resolve(blue.Id);
            if (redAim is not null)
            {
                redStyle = redStyle with { Aim = redAim };
            }

            var blueStyle = blue.Resolve(red.Id);
            var corners = new BoxingCorners(blueStyle.Name, s => new BoxerBot(blueStyle, s), s => new BoxerBot(redStyle, s),
                PlayerWear: red.Wear, CpuWear: blue.Wear, PlayerBody: red.Build, CpuBody: blue.Build);
            using var game = new BoxingGame(tuning, seed: pair.Seed + seeds, corners: corners, rules: new MatchRules(50.35f, 2, 16.78f));
            double n = 0, headLoss = 0, coreLoss = 0, core90 = 0, core70 = 0, head90 = 0, head70 = 0, oxygen = 0, concussion = 0;
            var coreMin = 1f;
            var recent = new List<(float T, Fighter Victim, string Group, float Energy)>();
            var standing = new[] { true, true };
            var oldWind = new float[2];
            for (var step = 0; step < (int)(125f / Dt) && !game.MatchOver; step++)
            {
                var both = new[] { game.Player, game.Cpu };
                var before = both.Select(Bruises).ToArray();
                for (var c = 0; c < 2; c++)
                {
                    oldWind[c] = both[c].Voxels!.DiaphragmSpasm;
                }

                game.Step(default, Dt);
                if (game.Player != both[0] || game.Cpu != both[1])
                {
                    standing = [true, true];
                    recent.Clear();
                    continue;
                }

                var hits = game.RecentHits.ToArray();
                for (var c = 0; c < 2; c++)
                {
                    var f = both[c];
                    var mine = hits.Where(h => h.Victim == f).ToArray();
                    if (mine.Length > 0)
                    {
                        var after = Bruises(f);
                        var h = mine.MaxBy(x => x.Energy);
                        blows.Add(new Blow(Group(h.Zone), h.Zone, h.Energy, h.Speed, h.ImpactMass, f.StepConcussion,
                            [.. after.Zip(before[c], (a, b) => MathF.Max(0f, a - b))], MathF.Max(0f, f.Voxels!.DiaphragmSpasm - oldWind[c]), h.Damage));
                        recent.Add((step * Dt, f, Group(h.Zone), h.Energy));
                    }

                    var up = f.State == FighterState.Standing;
                    var conscious = f.Tone / MathF.Max(1e-3f, f.CoreTone);
                    if (standing[c] && !up)
                    {
                        var last = recent.Where(r => r.Victim == f && r.T > (step * Dt) - 3f).ToArray();
                        downs.Add(new Down(f.Concussion, f.Core, conscious, f.CoreTone, last.Where(r => r.Group == "head").Sum(r => r.Energy), last.Where(r => r.Group == "body").Sum(r => r.Energy)));
                    }

                    standing[c] = up;
                    if (up && !game.InBreak)
                    {
                        n++;
                        headLoss += 1f - conscious;
                        coreLoss += 1f - f.CoreTone;
                        core90 += f.CoreTone < 0.9f ? 1 : 0;
                        core70 += f.CoreTone < 0.7f ? 1 : 0;
                        head90 += conscious < 0.9f ? 1 : 0;
                        head70 += conscious < 0.7f ? 1 : 0;
                        oxygen += f.BloodOxygen;
                        concussion += f.Concussion;
                        coreMin = MathF.Min(coreMin, f.Core);
                    }
                }
            }

            sums.Add((n, headLoss, coreLoss, core90, core70, head90, head70, oxygen, concussion, coreMin));
            foreach (var f in new[] { game.Player, game.Cpu })
            {
                var (v, q) = (f.Voxels!, f.Parts);
                string M(int body) => F($"{v.Muscle(body):0.00}({v.MuscleVigorOf(body):0.00})");
                worn.Add(F($"{M(q.LeftUpperArm)} {M(q.LeftForearm)} {M(q.RightUpperArm)} {M(q.RightForearm)} chest {M(q.Chest)} thigh {M(q.LeftThigh)} liver {v.OrganVigor(BoxerAnatomy.Liver):0.00} gut {v.OrganVigor(BoxerAnatomy.Gut):0.00}"));
            }

            results.Add((game.PlayerWins, game.CpuWins));
            foreach (var f in new[] { game.Player, game.Cpu })
            {
                blood.Add((f.BloodLoss, f.IsDead));
            }

        });

        var total = sums.Sum(s => s.N);
        Console.WriteLine($"==== {label}");
        Console.WriteLine(F($"  blood lost at the end: mean {blood.Average(b => b.Loss):P1}, max {blood.Max(b => b.Loss):P1}, over 1 % {blood.Count(b => b.Loss > 0.01f)} of {blood.Count}; dead {blood.Count(b => b.Dead)}"));
        Console.WriteLine("  left at the end, strength(vigor) of arms upper/fore L, R:\n    " + string.Join("\n    ", worn));
        Console.WriteLine(F($"  standing time share: CoreTone<0.9 {sums.Sum(s => s.Core90) / total:P1}, <0.7 {sums.Sum(s => s.Core70) / total:P1} | conscious tone<0.9 {sums.Sum(s => s.Head90) / total:P1}, <0.7 {sums.Sum(s => s.Head70) / total:P1}"));
        Console.WriteLine(F($"  mean tone lost: by core {sums.Sum(s => s.CoreLoss) / total:0.0000}, by consciousness {sums.Sum(s => s.HeadLoss) / total:0.0000}; mean concussion {sums.Sum(s => s.Concussion) / total:0.000}; blood oxygen {sums.Sum(s => s.Oxygen) / total:0.000}; Core min per bout {string.Join(" ", sums.Select(s => s.CoreMin.ToString("0.00", CultureInfo.InvariantCulture)))}"));
        foreach (var g in blows.GroupBy(b => b.Group).OrderByDescending(g => g.Count()))
        {
            Console.WriteLine(F($"  {g.Key,-6} n {g.Count(),4}  energy p50 {Q(g.Select(b => b.Energy), 0.5):0.0} p90 {Q(g.Select(b => b.Energy), 0.9):0.0} max {g.Max(b => b.Energy):0.0} J  mass p50 {Q(g.Select(b => b.Mass), 0.5):0.0} kg speed p50 {Q(g.Select(b => b.Speed), 0.5):0.0}  damage mean {g.Average(b => b.Damage):0.00}  concussion mean {g.Average(b => b.Concussion):0.0000} p90 {Q(g.Select(b => b.Concussion), 0.9):0.000}  belly bruise mean {g.Average(b => MathF.Max(b.Bruise[0], b.Bruise[1])):0.0000} p50 {Q(g.Select(b => MathF.Max(b.Bruise[0], b.Bruise[1])), 0.5):0.000} p90 {Q(g.Select(b => MathF.Max(b.Bruise[0], b.Bruise[1])), 0.9):0.000} max {g.Max(b => MathF.Max(b.Bruise[0], b.Bruise[1])):0.000}  diaphragm spasm mean {g.Average(b => b.Wind):0.000} max {g.Max(b => b.Wind):0.000}"));
        }

        foreach (var g in blows.Where(b => b.Group == "body").GroupBy(b => b.Zone).OrderByDescending(g => g.Count()))
        {
            Console.WriteLine(F($"    {g.Key,-12} n {g.Count(),4} energy p50 {Q(g.Select(b => b.Energy), 0.5):0.0} p90 {Q(g.Select(b => b.Energy), 0.9):0.0}  bruise mean liver {g.Average(b => b.Bruise[0]):0.000} gut {g.Average(b => b.Bruise[1]):0.000} heart {g.Average(b => b.Bruise[2]):0.000} lung {g.Average(b => b.Bruise[3]):0.000}"));
        }

        Console.WriteLine(F($"  downs {downs.Count}: core-led (1-CoreTone > 1-consciousTone) {downs.Count(d => 1f - d.CoreTone > 1f - d.ConsciousTone)}; mean at down: concussion {(downs.IsEmpty ? 0 : downs.Average(d => d.Concussion)):0.00} CoreTone {(downs.IsEmpty ? 1 : downs.Average(d => d.CoreTone)):0.00} consciousTone {(downs.IsEmpty ? 1 : downs.Average(d => d.ConsciousTone)):0.00}; last 3 s energy head {(downs.IsEmpty ? 0 : downs.Average(d => d.HeadEnergy)):0} body {(downs.IsEmpty ? 0 : downs.Average(d => d.BodyEnergy)):0} J; round wins red {results.Sum(r => r.Red)} blue {results.Sum(r => r.Blue)}"));
    }

    /// <summary>調整に使っていない種の試合（変更の前後の比べ用）。</summary>
    [TestMethod]
    [DataRow(200)]
    [DataRow(400)]
    [DataRow(600)]
    public void UnseenSeeds(int seeds) => Bouts($"unseen seeds +{seeds}", Tuning(), seeds: seeds);

    [TestMethod]
    public void MatchBlows() => Bouts("base " + Environment.GetEnvironmentVariable("BODY_TUNE"), Tuning());

    /// <summary>同じ赤のボットが、頭だけ・胴だけを狙ったときの試合の差。</summary>
    [TestMethod]
    public void AimHeadOrBody()
    {
        Bouts("red aims head", Tuning(), new AimWeights(Chin: 30f, Temple: 30f));
        Bouts("red aims body", Tuning(), new AimWeights(Liver: 30f, SolarPlexus: 30f));
    }

    private static readonly (string Name, Func<Fighter, Vector3, (Vector3 Point, int Part, HitZone Zone, Vector3 Direction)> At)[] Spots =
    [
        ("chin-hook", (f, _) => (DamageModelTests.Chin(f), f.Parts.Head, HitZone.Chin, -f.Frame.Right)),
        ("face", (f, _) => (DamageModelTests.Centre(f), f.Parts.Head, HitZone.Head, -f.Frame.Forward)),
        ("liver", (f, from) => (f.AsTarget.Point(AimGoal.Liver, from)!.Value, f.Parts.Abdomen ?? f.Parts.Chest, HitZone.Liver, -f.Frame.Forward)),
        ("solar", (f, from) => (f.AsTarget.Point(AimGoal.SolarPlexus, from)!.Value, f.Parts.Chest, HitZone.SolarPlexus, -f.Frame.Forward)),
    ];

    private static void Strike(BoxingGame game, Fighter victim, int spot, float mass, float energy)
    {
        var speed = MathF.Sqrt(2f * energy / mass);
        for (var i = 0; i < 6; i++) // 鋭さ（Sharpness）の分を逆に解く
        {
            speed = MathF.Sqrt(2f * energy / (mass * MathF.Max(1e-3f, PunchMechanics.Sharpness(speed))));
        }

        var (point, part, zone, direction) = Spots[spot].At(victim, game.Player.HeadPosition);
        var damage = PunchMechanics.Damage(mass * speed) * PunchMechanics.Sharpness(speed) * ZoneDamage.Multiplier(zone);
        game.ApplyHit(new HitEvent(game.Player, Hand.Right, victim, zone, point, speed, mass, 0.7f, damage), part, direction * speed, carve: false);
    }

    /// <summary>打たず守らない相手へ、同じエネルギーの 1 発: 効きの深さと続く時間。</summary>
    [TestMethod]
    public void OneBlow()
    {
        var lines = new ConcurrentDictionary<int, string>();
        var jobs = (from e in new[] { 40f, 80f, 150f, 280f } from s in Enumerable.Range(0, Spots.Length) select (e, s)).ToArray();
        Parallel.For(0, jobs.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
        {
            var (energy, spot) = jobs[i];
            var (game, cpu) = DamageModelTests.NewGame();
            using (game)
            {
                Strike(game, cpu, spot, 12f, energy);
                var (tone, reach, oxygen) = (cpu.Tone, cpu.StandReach, cpu.BloodOxygen);
                var (minTone, minReach, weak, oxygenLow) = (tone, reach, 0f, 0f);
                var (spasm, winded) = (cpu.Voxels!.DiaphragmSpasm, 0f);
                var concussion = cpu.Concussion;
                var (core, lungs) = (cpu.Core, cpu.LungFunction);
                var down = false;
                for (var t = 0f; t < 40f && game.Cpu == cpu; t += Dt)
                {
                    game.Step(default, Dt);
                    minTone = MathF.Min(minTone, cpu.Tone);
                    minReach = MathF.Min(minReach, cpu.StandReach);
                    winded = MathF.Max(winded, cpu.Winded);
                    weak += cpu.Tone < 0.95f ? Dt : 0f;
                    oxygenLow += cpu.BloodOxygen < 0.95f ? Dt : 0f;
                    down |= cpu.State != FighterState.Standing;
                }

                lines[i] = F($"  {energy,4:0} J {Spots[spot].Name,-10} concussion {concussion:0.00} Core {core:0.00} tone {tone:0.00} standReach {reach:0.00} (min {minTone:0.00}/{minReach:0.00}) weak {weak:0.0} s | spasm {spasm:0.00} lungs {lungs:0.00} winded max {winded:0.00} | blood O2 {oxygen:0.00}, below 95% for {oxygenLow:0.00} s | down {down}");
            }
        });
        Console.WriteLine("==== one blow, 12 kg behind it");
        foreach (var line in lines.OrderBy(l => l.Key))
        {
            Console.WriteLine(line.Value);
        }
    }

    /// <summary>同じ所へ 2 秒に 1 発を 60 秒打ち続ける: じわじわ効くか。</summary>
    [TestMethod]
    public void SteadyWork()
    {
        var lines = new ConcurrentDictionary<int, string>();
        var jobs = (from e in new[] { 20f, 40f, 80f } from s in Enumerable.Range(0, Spots.Length) from gap in new[] { 2f, 5f } select (e, s, gap)).ToArray();
        Parallel.For(0, jobs.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
        {
            var (energy, spot, gap) = jobs[i];
            var (game, cpu) = DamageModelTests.NewGame();
            using (game)
            {
                var trace = new List<string>();
                var (next, sample, downAt, blows) = (0f, 10f, -1f, 0);
                for (var t = 0f; t < 60f && game.Cpu == cpu && downAt < 0f; t += Dt)
                {
                    if (t >= next)
                    {
                        Strike(game, cpu, spot, 12f, energy);
                        next += gap;
                        blows++;
                    }

                    game.Step(default, Dt);
                    if (t >= sample)
                    {
                        trace.Add(F($"{cpu.Tone:0.00}"));
                        sample += 10f;
                    }

                    if (cpu.State != FighterState.Standing)
                    {
                        downAt = t;
                    }
                }

                lines[i] = F($"  {energy,3:0} J every {gap:0} s {Spots[spot].Name,-10} blows {blows,2} tone@10s.. {string.Join(" ", trace),-32} Core {cpu.Core:0.00} concussion {cpu.Concussion:0.00} stamina {cpu.Stamina:0.00} endurance {cpu.Endurance:0.00} down {(downAt < 0f ? "no" : F($"{downAt:0.0} s"))}");
            }
        });
        Console.WriteLine("==== steady work");
        foreach (var line in lines.OrderBy(l => l.Key))
        {
            Console.WriteLine(line.Value);
        }
    }


    /// <summary>打たれた体の見える動き: 同じ種の打たれない体（ビット単位で同じ試合）との差の最大（打ってから 3 秒）。</summary>
    [TestMethod]
    public void VisibleReaction()
    {
        var lines = new ConcurrentDictionary<int, string>();
        var jobs = (from e in new[] { 15f, 48f, 100f } from s in Enumerable.Range(0, Spots.Length) select (e, s)).ToArray();
        Parallel.For(0, jobs.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
        {
            var (energy, spot) = jobs[i];
            float head = 0f, chest = 0f, waist = 0f, hands = 0f;
            const int Seeds = 4;
            for (var seed = 1; seed <= Seeds; seed++)
            {
                var (game, cpu) = DamageModelTests.NewGame(seed);
                var (calm, twin) = DamageModelTests.NewGame(seed);
                using (game)
                using (calm)
                {
                    Strike(game, cpu, spot, 12f, energy);
                    float h = 0f, c = 0f, w = 0f, a = 0f;
                    for (var t = 0f; t < 3f; t += Dt)
                    {
                        game.Step(default, Dt);
                        calm.Step(default, Dt);
                        h = MathF.Max(h, Vector3.Distance(cpu.HeadPosition - cpu.ChestPosition, twin.HeadPosition - twin.ChestPosition));
                        c = MathF.Max(c, Vector3.Distance(cpu.ChestPosition, twin.ChestPosition));
                        w = MathF.Max(w, twin.PelvisPosition.Y - cpu.PelvisPosition.Y);
                        a = MathF.Max(a, MathF.Max(twin.GloveCenter(Hand.Left).Y - cpu.GloveCenter(Hand.Left).Y, twin.GloveCenter(Hand.Right).Y - cpu.GloveCenter(Hand.Right).Y));
                    }

                    head += h / Seeds;
                    chest += c / Seeds;
                    waist += w / Seeds;
                    hands += a / Seeds;
                }
            }

            lines[i] = F($"  {energy,3:0} J {Spots[spot].Name,-10} head against chest {head * 100f,5:0.0} cm, chest moved {chest * 100f,5:0.0} cm, hips dropped {waist * 100f,5:0.0} cm, a hand dropped {hands * 100f,5:0.0} cm");
        });
        Console.WriteLine("==== visible reaction against the unhit twin (max over 3 s, mean of 4 seeds)");
        foreach (var line in lines.OrderBy(l => l.Key))
        {
            Console.WriteLine(line.Value);
        }
    }
    /// <summary>どの値が効きを消しているか（診断のための感度。採否ではない）。</summary>
    [TestMethod]
    public void Sensitivity()
    {
        foreach (var spec in new[] { "ReflexPressureShare=0.25", "ReflexPressureShare=0.5", "ReflexFadeSeconds=4", "ReflexFadeSeconds=16" })
        {
            Bouts(spec, Tuning(spec));
        }
    }
}
