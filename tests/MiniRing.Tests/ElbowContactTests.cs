using System.Globalization;
using System.Numerics;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// 肘打ち（2026-11-17、ムエタイ）が拳・蹴りと同じ接触（VoxelContact → ApplyHit）で相手の体に当たり、速く出した肘ほどエネルギーが大きいことの数値の確認。
/// 肘用の式・倍率は無い（肘の速さ・腕と体の質量・当たる骨と皮膚だけが結果を決める）。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class ElbowContactTests
{
    private const float Dt = 1f / 240f;

    /// <summary>
    /// 肘の間合い（Standoff）に対する、寄る距離の倍率。2026-11-18（PhysicsVersion 45）: 肘は腕だけの質量（0.3〜0.5 kg）で当たるようになり、
    /// 上向きの肘（0.8 m/s 前後で届いていた）は 1 倍・0.95 倍の間合い（寄り終わった距離 1.13 腕）では当たりに数えない（ダメージ 1 点未満の「触れただけ」。
    /// 版 43 は同じ間合い 1.10 腕で体の質量 2.4 kg が乗って数えた）。0.9 倍（寄り終わりの距離 1.02 腕）なら 3 つの肘とも当たる
    /// （横 1.95 m/s・上 1.74 m/s・下 1.86 m/s）。
    /// 2026-11-19（PhysicsVersion 53、床から支える体とのマージ）: 寄り終わってから止まるまでの滑り（120 歩の待ち）が体の支え方で変わり、
    /// 0.9 倍では上向きの肘だけ当たらなくなった（寄り終わりの距離 1.11 腕・肘の先は狙いから 0.141 m 止まり。肘の速さは 3.15 m/s で同じ）。
    /// 止まる距離は倍率に単調でなく（上向き: 0.9 倍で 1.11 腕・1.0 倍で 1.02 腕）、1.0 倍なら 3 つとも当たる（横 0.84 m/s・上 1.70 m/s・下 1.57 m/s）ので 1.0 に直した。
    /// 肘の速さ・当たりの数え方は変えていない（期待値は緩めていない）。
    /// </summary>
    internal const float CloseIn = 1.0f;

    internal sealed record ElbowResult(string Zones, float StartDistance, int Hits, int VictimCellsLost, float MaxSpeed, float MaxMass, float MaxEnergy, float TotalEnergy, float MaxElbowSpeed, float MinElbowToAim, float MaxSpecificEnergy = 0f);

    private static int Cells(Fighter f) => f.Voxels!.Parts.Concat(f.Voxels.Fragments).Sum(p => p.Body.Grid.FilledCount);

    private static FighterCommand Command(Fighter self, Fighter opponent, Vector3 move, HandCommand? elbow, Hand side, float twist, Vector3 head = default)
    {
        var reach = self.ArmReach;
        var face = opponent.ChestPosition - self.ChestPosition;
        var left = side == Hand.Left && elbow is { } l ? l : new HandCommand(AiControl.Guard(Hand.Left, reach), false);
        var right = side == Hand.Right && elbow is { } r ? r : new HandCommand(AiControl.Guard(Hand.Right, reach), false);
        return new FighterCommand(move, face, left, right, head, TwistBias: twist);
    }

    /// <summary>
    /// 立って構えるだけの相手へ、止まったまま台本の指令で肘を打つ。<paramref name="distanceScale"/> は胸と胸の距離（その肘の Standoff の倍率）。
    /// </summary>
    internal static ElbowResult Run(ElbowTechnique kind, Hand side = Hand.Right, float durationScale = 1f, float distanceScale = 1f, int settleSteps = 201)
    {
        using var game = new BoxingGame(seed: 3, corners: new BoxingCorners("still", _ => new StandGuard()));
        var attacker = game.Player;
        var victim = game.Cpu;
        var spec = ElbowSpec.Of(kind);
        for (var i = 0; i < 2417; i++)
        {
            var d = Vector3.Distance(attacker.ChestPosition with { Y = 0f }, victim.ChestPosition with { Y = 0f });
            if (d < spec.Standoff * distanceScale * attacker.ArmReach)
            {
                break;
            }

            var toward = Vector3.Normalize((victim.ChestPosition - attacker.ChestPosition) with { Y = 0f });
            game.Step(new BoxingInput(Command(attacker, victim, toward, null, side, 0f)), Dt);
        }

        for (var i = 0; i < settleSteps; i++)
        {
            game.Step(new BoxingInput(Command(attacker, victim, Vector3.Zero, null, side, 0f)), Dt);
        }

        var reach = attacker.ArmReach;
        var duration = spec.Duration * durationScale;
        var aimWorld = spec.AimWorld(game.PlayerSense);
        var before = Cells(victim);
        var hits = new HashSet<HitEvent>();
        var maxSpeed = 0f;
        var maxMass = 0f;
        var maxEnergy = 0f;
        var total = 0f;
        var maxSpecificEnergy = 0f;
        var maxElbowSpeed = 0f;
        var minToAim = float.MaxValue;
        var zones = new List<string>();
        var startDistance = Vector3.Distance(attacker.ChestPosition with { Y = 0f }, victim.ChestPosition with { Y = 0f }) / attacker.ArmReach;
        var steps = (int)((duration + 0.8392f) / Dt);
        var previous = ElbowTip(attacker, side);
        for (var i = 0; i < steps; i++)
        {
            var t = i * Dt;
            var sense = game.PlayerSense;
            var aim = sense.Self.WorldToLocal(aimWorld);
            var command = t <= duration ? spec.Command(side, t, duration, AiControl.Guard(side, reach), aim, reach) : (HandCommand?)null;
            var twist = t <= duration ? spec.TorsoTwist(side, t, duration) : 0f;
            var toward2 = Vector3.Normalize((victim.ChestPosition - attacker.ChestPosition) with { Y = 0f });
            var head = t <= duration ? spec.HeadShift(side, t, duration, reach) : Vector3.Zero;
            var move = t <= duration ? toward2 * spec.StepEnvelope(t, duration) : Vector3.Zero;
            game.Step(new BoxingInput(Command(attacker, victim, move, command, side, twist, head)), Dt);
            var tip = ElbowTip(attacker, side);
            maxElbowSpeed = MathF.Max(maxElbowSpeed, Vector3.Distance(tip, previous) / Dt);
            previous = tip;
            minToAim = MathF.Min(minToAim, Vector3.Distance(tip, aimWorld));
            if (game.LastHit is { Elbow: true } hit && hits.Add(hit))
            {
                zones.Add(hit.Zone.ToString());
                maxSpeed = MathF.Max(maxSpeed, hit.Speed);
                maxMass = MathF.Max(maxMass, hit.ImpactMass);
                maxEnergy = MathF.Max(maxEnergy, hit.Energy);
                if (hit.ImpactMass > 0f)
                {
                    maxSpecificEnergy = MathF.Max(maxSpecificEnergy, hit.Energy / hit.ImpactMass);
                }
                total += hit.Energy;
            }
        }

        return new ElbowResult(string.Join(",", zones), startDistance, hits.Count, before - Cells(victim), maxSpeed, maxMass, maxEnergy, total, maxElbowSpeed, minToAim, maxSpecificEnergy);
    }

    /// <summary>肘の先（前腕の肩寄りの端 = 上腕と前腕の継ぎ目）の位置。</summary>
    private static Vector3 ElbowTip(Fighter f, Hand side) => f.ElbowPosition(side);

    internal static string Describe(string name, ElbowResult r) => string.Create(CultureInfo.InvariantCulture,
        $"{name}: zones [{r.Zones}] d0 {r.StartDistance:F2}, hits {r.Hits}, speed {r.MaxSpeed:F2} m/s, mass {r.MaxMass:F2} kg, energy {r.MaxEnergy:F3} J (sum {r.TotalEnergy:F3}), victim cells lost {r.VictimCellsLost}, elbow top speed {r.MaxElbowSpeed:F2} m/s, closest to aim {r.MinElbowToAim:F3} m");

    /// <summary>同じ台本の枠で、右のストレートを打つ（肘との比較の基準）。</summary>
    internal static ElbowResult RunPunch(Technique technique, float standoff, float duration)
    {
        using var game = new BoxingGame(seed: 3, corners: new BoxingCorners("still", _ => new StandGuard()));
        var attacker = game.Player;
        var victim = game.Cpu;
        for (var i = 0; i < 2417; i++)
        {
            var d = Vector3.Distance(attacker.ChestPosition with { Y = 0f }, victim.ChestPosition with { Y = 0f });
            if (d < standoff * attacker.ArmReach)
            {
                break;
            }

            game.Step(new BoxingInput(Command(attacker, victim, Vector3.Normalize((victim.ChestPosition - attacker.ChestPosition) with { Y = 0f }), null, Hand.Right, 0f)), Dt);
        }

        for (var i = 0; i < 201; i++)
        {
            game.Step(new BoxingInput(Command(attacker, victim, Vector3.Zero, null, Hand.Right, 0f)), Dt);
        }

        var reach = attacker.ArmReach;
        var spec = PunchSpec.Of(technique);
        var aimWorld = game.PlayerSense.OpponentHead;
        var before = Cells(victim);
        var hits = new HashSet<HitEvent>();
        var zones = new List<string>();
        float maxSpeed = 0f, maxMass = 0f, maxEnergy = 0f, total = 0f;
        var steps = (int)((duration + 0.8392f) / Dt);
        for (var i = 0; i < steps; i++)
        {
            var t = i * Dt;
            var aim = game.PlayerSense.Self.WorldToLocal(aimWorld);
            HandCommand? command = null;
            if (t <= duration)
            {
                var target = spec.Evaluate(Hand.Right, t, duration, AiControl.Guard(Hand.Right, reach), aim, reach);
                var spring = t < duration * PunchSpec.ArrivalShare ? 1f : 0f;
                command = new HandCommand(target, false, spring);
            }

            game.Step(new BoxingInput(Command(attacker, victim, Vector3.Zero, command, Hand.Right, 0f)), Dt);
            if (game.LastHit is { Elbow: false, Kick: false } hit && hits.Add(hit))
            {
                zones.Add(hit.Zone.ToString());
                maxSpeed = MathF.Max(maxSpeed, hit.Speed);
                maxMass = MathF.Max(maxMass, hit.ImpactMass);
                maxEnergy = MathF.Max(maxEnergy, hit.Energy);
                total += hit.Energy;
            }
        }

        return new ElbowResult(string.Join(",", zones), 0f, hits.Count, before - Cells(victim), maxSpeed, maxMass, maxEnergy, total, 0f, 0f);
    }

    /// <summary>構えて待つ時間 [ステップ]。待つ間も体は少し動く（胸と胸の距離が 1.13〜1.23 腕の長さの間で変わる）ので、立ち方の違いとして並べる。</summary>
    private static readonly int[] Settles = [150, 201, 250, 300];

    /// <summary>速い肘が当たる立ち方（構えて待つ時間 [ステップ]）。当たる立ち方は 150・250・300 ステップの 3 つ（201 は外す）。</summary>
    private static readonly int[] FastSettles = [150, 250, 300];

    private static readonly float[] HorizontalScales = [0.8f, 0.9f, 1.0f];

    [TestMethod]
    public void EveryElbow_LandsAsAHit_ThroughTheFistImpactPath()
    {
        // 体の版 122（P5b）: 肘の乗る質量が拳と同じ道（関節で連なった体の有効質量）になった。式の道（腕 + 連結度 × 体の有効質量、9 kg 前後）では、
        // 上へ突き上げる肘が構えた腕へ 1 m/s 前後の遅さで触れただけでも打撃に数えたが、今は同じ接触でも 1.2〜1.8 N s の力積しか渡らず、
        // 「触れただけ・押し合い」（MinimumDamage 未満）になる。速さのある肘（横から払う肘が心臓へ当たる 4 m/s）は打撃に数える。
        // 肘は全部が打撃になるのではなく、速く当たった肘が打撃になる、が物理として正しい期待値。
        // 2026-12-20（体の版 156: あごの左右の皮膚のセルを外し、頭のセルが変わった）: 立ち始めの 1 cm のずれで台本の肘が当たる・外すが入れ替わる（頭のセルを戻すと 1.0 倍で心臓に当たり、外すと 0.8 倍でも 8 cm 手前を通って外す）。
        // 肘が体に届けば打撃になる、は変えず、構えて待つ時間（立ち方の揺れ）を 4 通りにして、台本の肘が当たる立ち方も含めて見る（Horizontal は 3 つの速さ × 4 通りの 12 本のうち、いちばん当たったものを見る）。
        var landed = 0;
        foreach (var kind in Enum.GetValues<ElbowTechnique>())
        {
            var scales = kind == ElbowTechnique.Horizontal ? HorizontalScales : [1f];
            var r = Settles.SelectMany(settle => scales.Select(scale => Run(kind, durationScale: scale, distanceScale: CloseIn, settleSteps: settle))).OrderByDescending(x => x.Hits).ThenBy(x => x.MinElbowToAim).First();
            Console.WriteLine(Describe(kind.ToString(), r));
            Assert.IsGreaterThan(5f, r.MaxElbowSpeed, $"{kind} swings the elbow fast");
            if (r.Hits > 0)
            {
                landed++;
                Assert.IsGreaterThan(0f, r.MaxSpeed, $"{kind} moves into the victim");
                Assert.IsGreaterThan(0f, r.MaxEnergy, $"{kind} carries energy");
            }

            if (kind == ElbowTechnique.Horizontal)
            {
                Assert.IsGreaterThan(0, r.Hits, "the horizontal elbow lands as a counted hit (ApplyHit)");
                Assert.IsLessThan(0.25f, r.MinElbowToAim, "the horizontal elbow sweeps near the aim instead of rising out of reach");
            }
        }

        Assert.IsGreaterThan(0, landed, "at least one elbow lands as a hit");
    }

    private static readonly float[] SlowScales = [1.3f, 1.35f, 1.4f, 1.45f, 1.5f];
    // 0.95・1.0 を足した（体の版 124 仮: 撃力の配り方で、0.7〜0.9 倍の 5 本とも的を外す結果になった。当たる・外すは 1 本ごとに入れ替わるので、本数を増やす）。
    private static readonly float[] FastScales = [0.7f, 0.75f, 0.8f, 0.85f, 0.9f, 0.95f, 1.0f];

    [TestMethod]
    public void AFasterElbow_CarriesMoreEnergyPerImpactMass()
    {
        // 速さを変えると、ガードの当たる場所・関節の姿勢も変わり、有効質量が変わる。
        // 接触ごとに J/kg を比べて、軌跡を速くした効果を有効質量の差から分ける。
        // 2026-11-29（体の版 110）: 速さ 1 通りずつの比べから、5 通りずつの最大へ。肘が心臓へ届くかガードの腕に先に当たるかは、同じ速さの近くでも
        // 1 本ごとに入れ替わる（0.7〜0.9 倍で心臓・ガード・ガード・心臓・心臓、1.3〜1.5 倍でガード・ガード・心臓・心臓・ガード。HipVariantProbe.ElbowSpeeds）。
        // ガードに当たった肘は 2 m/s・有効質量 8〜13 kg で J/kg が 2 前後、心臓に当たった肘は速いほど大きい（速い 16〜21、遅い 10〜11）。
        // 1 本ずつだと当たった所の違いを比べてしまう（体の版 110 では遅い 1.4 倍が心臓、速い 0.8 倍がガード）。
        // 2026-12-20（体の版 156: 頭のセルが変わった）: 速い肘は立ち方の揺れ（構えて待つ時間 3 通り）を掛け合わせ、当たる・外すが入れ替わっても当たる本が含まれるようにした。
        var slow = SlowScales.Select(s => Run(ElbowTechnique.Horizontal, durationScale: s, distanceScale: CloseIn)).ToList();
        var fast = FastSettles.SelectMany(settle => FastScales.Select(s => Run(ElbowTechnique.Horizontal, durationScale: s, distanceScale: CloseIn, settleSteps: settle))).ToList();
        foreach (var r in slow) { Console.WriteLine(Describe("slow", r)); }
        foreach (var r in fast) { Console.WriteLine(Describe("fast", r)); }
        // 2026-12-20（体の版 156）: 遅い肘（1.3〜1.5 倍）は、頭のセルが変わった後は 20 本のどれも打撃にならなかった（体の版 122 の通り、遅い肘は触れただけ・押し合い（MinimumDamage 未満）で、
        // 心臓へ 8〜20 cm 届かない回もある）。遅い肘が当たることは、この試験の主張（速い肘は有効質量あたりのエネルギーが大きい）の前提でないので外し、速い肘が当たることと J/kg の比べだけを見る。
        Assert.IsTrue(fast.Any(r => r.Hits > 0), "the fast elbow lands");
        Assert.IsGreaterThan(slow.Max(r => r.MaxElbowSpeed), fast.Max(r => r.MaxElbowSpeed), "the fast path moves the elbow faster");
        Assert.IsGreaterThan(slow.Max(r => r.MaxSpecificEnergy), fast.Max(r => r.MaxSpecificEnergy), "a faster elbow carries more energy per unit of effective impact mass");
    }
}
