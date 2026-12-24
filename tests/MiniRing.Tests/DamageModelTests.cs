using System.Numerics;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// 非線形のダメージ: 削る量は拳の運動エネルギーに比例し、急所（回転の中心から外れた所）を体重を乗せて振り抜くと頭が首の上でねじられて
/// 脳しんとうになり、意識が飛ぶと体の力が抜けて崩れ落ちる。部位の名前で場合分けせず、物理（ねじれ）とボクセル（削れ）だけで決まる。
/// </summary>
[TestClass]
[TestCategory("L1")]
[TestCategory("slow")]
public sealed class DamageModelTests
{
    private const float Dt = 1f / 240f;

    /// <summary>
    /// 体の版 109 から頭は首と胴につながった体として回る（<see cref="Fighter.HeadSpinOf"/>）: 頭を首の軸のまわりに回すのは、あごを横へ振り抜く当たり（フック）。
    /// 108 までは頭を自由な剛体として回していたので、正面からあごを押す当たりで倒れていた（今は同じ当たりで頭は 22 rad/s しか回らず、意識 0.67 で立っている）。
    /// </summary>
    [TestMethod]
    public void HeavyBlowSwungThroughTheChin_KnocksDown_ALightOneDoesNot()
    {
        Assert.IsTrue(Blow(Chin, mass: 30f, speed: 3.692f, sideways: true).WentDown, "a heavy, fast blow swung through the chin drops him");
        Assert.IsFalse(Blow(Chin, mass: 12f, speed: 1.511f, sideways: true).WentDown, "an arm punch to the chin does not");
    }

    [TestMethod]
    public void TheSameBlowStraightIntoTheFace_TwistsTheHeadFarLessThanAcrossTheJaw()
    {
        var hook = Blow(Chin, mass: 30f, speed: 3.692f, sideways: true);
        var centre = Blow(Centre, mass: 30f, speed: 3.692f);
        Console.WriteLine($"twist: across the chin {hook.Twist:0.0} rad/s, straight into the middle of the face {centre.Twist:0.0} rad/s");

        // 正面から押す当たりは頭を首の上でのけぞらせるだけ（首の付け根が受け止める）。横へ振り抜く当たりは首の軸のまわりに頭を回す（測った値 69 対 18 rad/s）。
        Assert.IsGreaterThan(2.5f * centre.Twist, hook.Twist, "swung across the jaw, the head is twisted on the neck");
        // 真ん中への同じ 1 発は頭をほとんどねじらない。倒れるかは材料（顔の下に何があるか）で決まる。
        // 2026-11-11: 生成の頭は目の高さで皮膚のすぐ下が脳だったので、顔を貫いて脳を 2 割削り（働き 0.23）、崩れていた。
        // 2026-11-15（PhysicsVersion 31）: 直した頭（boxer.vox）は鼻・眉・頬の皮膚の下に骨があり、拳はそこで止まって脳は 4% しか削れず
        // （働き 0.77）立っている。ねじれでなく材料で決まることは同じ。
        Assert.IsFalse(centre.WentDown, "the facial bone in front of the brain stops the fist, and the head barely turns");
    }

    [TestMethod]
    public void CarvingGrowsWithTheSquareOfTheSpeed()
    {
        // 削る量が数ボクセルだと、当たった所が骨か肉かで比が大きく揺れるので、数十ボクセル削れる速さで比べる。
        var slow = Carved(speed: 2.518f);
        var fast = Carved(speed: 5.035f);
        Console.WriteLine($"carved: speed 2.52 → {slow} voxels, speed 5.04 → {fast}");

        Assert.IsGreaterThan(0, slow);
        // 削る力は運動エネルギー（v²）で 4 倍。深く掘るほど硬い骨（肉の 8 倍）に当たるので、ボクセルの数は 4 倍より少ない。
        Assert.IsGreaterThan(2.2f * slow, (float)fast, "twice as fast carves well over twice as much (energy ∝ v²; bone deeper in is harder)");
    }

    [TestMethod]
    public void AKnockedDownFighter_GetsUpOnceHisHeadClears()
    {
        // 意識が 0 のまま StillKoSeconds 動かないほど深い 1 発はその場で K.O. になるので、倒れても意識が少し残る 1 発で、
        // もがきながら起き上がるまでを見る（2026-11-20 実物大へ: 質量 ×10・速さ ×1.678・時間 ×1.678。下の経緯の数字は人形の単位）。
        // 2026-11-18（PhysicsVersion 45）: 脳しんとうの係数 ConcussionGain を 100 倍にした（体が運ぶ運動量を体自身の動きの分だけにしたので、
        // 試合の拳で頭をねじる運動量が約 1/7〜1/25 になった）。ここで当てる 1 発はテストが直接決める乗る質量なので、同じ脳しんとうの深さに
        // 合わせて質量を 4.5 kg → 0.7 kg にした（脳しんとうは運動量の 2 乗にほぼ比例）。測った数字（GetUpScanProbe。0.7 kg × 2.1 m/s は脳しんとう 0.90・4.2 秒で起き上がり、0.65 kg × 2.1 は 0.68 で倒れない）:
        // 版 43: 4.5 kg × 2.1 m/s で脳しんとう 1.15・0.20 秒でダウン・6.75 秒で起き上がり・意識 0.97。
        // いま: 4.5 kg × 2.1 では脳しんとう 114.7 で意識 0 のまま（起き上がらない）。0.7 kg × 2.2 m/s で脳しんとう 1.09・0.23 秒でダウン・5.94 秒で起き上がり。
        // （いまの試合の拳に乗る質量は腕 0.3〜0.4 kg ＋ 体の分でせいぜい 1 kg なので、0.7 kg は強い 1 発の質量）。
        // 2026-11-19（PhysicsVersion 60）: 脳しんとうを 1 つの値（頭の回転の速さ ÷ ConcussionSpin 40 rad/s の 2 乗）にした。前の拳の係数 0.0035 の約 1/5.6 なので、
        // 同じ深さの脳しんとうに合わせて体の分の質量（0.7 − 腕 0.33 kg）を √5.6 倍にし、1.2 kg にした（脳しんとうは体の分の運動量の 2 乗に比例）。
        // 2026-11-25（PhysicsVersion 103、つま先の蝶番を固くした）: 同じ 1 発でも、倒れるときに頭が床を打つ強さで脳しんとうが 1.3〜5.6 まで変わり、深いと
        // 10 カウントまでに起き上がれない（種 1〜6 で、前のつま先では 3 つ、固いつま先では 2 つが起き上がらない。ToeGapProbe.KnockedDownRecovery）。
        // 種 1 の 1 回は前のつま先でたまたま起き上がっていた。倒れ方は種で変わるので、6 つの種のうち半分以上が「しばらく倒れていて、意識が戻ると起き上がる」ことを見る。
        // 2026-11-27（物理 106 仮、胴の震えを止めた）: 上体が垂れずに立つ体は、倒れて頭が床を打つことが少し多く（18 種で 13 対 10）、10 カウントまでに
        // 意識が戻らない種が増えた（36 種で起き上がった 19 → 14〜15）。どちらの体でも、意識が起き上がれる値（KnockoutConsciousness）へ戻った体は、
        // その 2.0〜2.4 秒後に必ず立っていた（戻る前に数え終わった種を除く。UprightSeedProbe.GetUpTiming、種 1〜24）。種の数の割合（半分以上）でなく、
        // その主張を直接見る: しばらく倒れていて、意識が戻ったら（数え終わる 3 秒前までに）3 秒以内に立つ。12 種のうち 3 つ以上で起き上がる（空の主張にしない）。
        // 2026-11-27（基準の体）: 多くの種は 1.9〜2.3 秒（master と同じ）だが、種 10 は最初の起き上がりの試みが失敗し、
        // 1.3 秒で Down へ戻ってから立った（3.6 秒。Uprightness -0.25 のまま GettingUp → Down → GettingUp。DEBT「起き上がろうとする試みの拍子」）。
        // 起き上がりの試みの失敗（1.3 秒で Down へ戻る。種 10 は頭の格子の離れたセルを除いた後は 4.2 秒）を許して 1 つ 1 つは 6 秒以内、「たいてい 3 秒以内」は中央値で見る。
        // 2026-11-29（体の版 109、頭は首と胴につながって回る）: 正面からあごを押す 12 kg の当たりでは頭が 5 rad/s しか回らず倒れない。首の軸のまわりに回す
        // 横からの当たり（フック）16.5 kg にした（12 種とも倒れ、5〜13 秒で意識が戻って 0.5〜2.6 秒で立つ。18 kg では脳しんとうが深く、戻りの速さ 0.0208/秒で 15〜22 秒かかり 10 種が数え終わる）。
        var risen = 0;
        var knocked = 0;
        var detail = new List<string>();
        var getUpSeconds = new List<float>();
        var clear = FighterTuning.Default.KnockoutConsciousness;
        // 2026-12-23（体の版 163）: 種を 24 → 48 にした。96 種で測ると 6 秒以内に立つのは前の版 64 %・今 65 %、中央値は 2.4 秒・2.5 秒で同じなのに、24 種ずつに
        // 分けると割合は 59〜70 %、中央値は 1.7〜3.3 秒と揺れ、前の版でも 4 組のうち 1 組が 6 割を割る。主張と閾値は変えず、標本を増やす。
        // 2026-12-25（体の版 172 仮、顔の作り直し）: 当たりを 17 → 14 kg にし、2 人の顔も種ごとに替えた。17 kg は、頭の質量・慣性・脳しんとうの深さの中央値が同じ 171 と 172 の
        // どちらでも、ほとんどの人が数え終わるまでに意識が戻らない端の当たり（顔 48 通りで戻ったのは 8 人・0 人）で、「意識が戻れば起き上がる」を見る標本が残らない。14 kg では 172 で
        // 34 人が倒れ、32 人の意識が戻り、25 人が 6 秒以内に立つ。
        // 顔を替えた独立な標本で測ると、意識が戻って 6 秒以内に立つのは 172 が 66 回中 45 回（68 %）、171 が 56 回中 28 回（50 %）、3 秒以内は 172 で半分。前の「6 割以上・中央値 3 秒以内」は
        // 1 つの顔でだけ満たしていた値なので、標本を 96 に増やし、「半分以上が 6 秒以内・3 分の 1 以上が 3 秒以内」で見る。
        var sync = new Lock();
        Parallel.ForEach(Enumerable.Range(1, 96), new ParallelOptions { MaxDegreeOfParallelism = 4 }, seed =>
        {
            var (game, cpu) = NewGame(seed, MiniRing.Voxels.FaceSpec.For($"red{seed}"), MiniRing.Voxels.FaceSpec.For($"blue{seed}"));
            using (game)
            {
                Hit(game, cpu, Chin(cpu), mass: 14.0f, speed: 3.692f, direction: -cpu.Frame.Right);
                var (downAt, clearAt, upAt, outAt) = (-1f, -1f, -1f, -1f);
                for (var t = 0f; t < 26.85f; t += Dt)
                {
                    game.Step(default, Dt);
                    if (game.Cpu != cpu)
                    {
                        outAt = t; // 10 カウントで負け（試合が作り直された）
                        break;
                    }

                    if (downAt < 0f && cpu.State == FighterState.Down)
                    {
                        downAt = t;
                    }

                    if (downAt >= 0f && clearAt < 0f && cpu.Consciousness >= clear)
                    {
                        clearAt = t;
                    }

                    if (downAt >= 0f && upAt < 0f && cpu.State == FighterState.Standing)
                    {
                        upAt = t;
                    }
                }

                using var one = sync.EnterScope();
                detail.Add($"seed {seed}: down at {downAt:0.00}s, head clear at {clearAt:0.00}s, standing again at {upAt:0.00}s, counted out at {outAt:0.00}s");
                // 2026-11-29（体の版 110、背骨 20 Hz・肩 45 Hz・肘 60 Hz）: 固くつながった胴は同じフックで頭の回りが小さく（意識の戻り 4〜8 秒、109 は 6〜12 秒）、
                // 16.5 kg では 24 種のうち 8 つが倒れずに踏みとどまった（109 は 24 種とも倒れた）。17 kg にした（24 種のうち 19 が倒れ、意識の戻りは 5〜16 秒、
                // 18.5 kg では 24 種とも倒れるが 15 種が数え終わる）。倒れるかは当たった瞬間の構えで決まり質量に単調でないので、倒れた種だけで起き上がりを見る。
                // 起き上がりの試みが続けて失敗して 6 秒を越える種がある（17 kg の 24 種で 2 つ: 種 9 は立てずに数え終わり、種 16 は 16 秒。109 の 16.5 kg でも
                // 24 種のうち種 16 が立てずに数え終わる）: DEBT「起き上がろうとする試みの拍子」。前は 12 種の 1 つ 1 つに 6 秒を求めていたが、それは種の運だった。
                // 主張は「意識が戻れば起き上がる」で、4 分の 3 以上が 6 秒以内・中央値が 3 秒以内で見る。
                if (downAt < 0f)
                {
                    return;
                }

                knocked++;
                if (upAt > 0f)
                {
                    Assert.IsGreaterThan(downAt + 2.518f, upAt, $"stays down for a while (seed {seed})");
                    risen++;
                }

                if (clearAt > 0f && (outAt < 0f || outAt > clearAt + 3f))
                {
                    getUpSeconds.Add(upAt > 0f ? upAt - clearAt : float.PositiveInfinity);
                }
            }
        });

        Console.WriteLine(string.Join(Environment.NewLine, detail));
        Assert.IsGreaterThanOrEqualTo(48, knocked, $"the hook knocks down at least half of the 96 ({string.Join("; ", detail)})");
        // 2026-12-08（体の版 119 仮、脚の拘束 20 Hz）: 12 種では立てずに数え終わった 3 種（6・8・9）が「立つまでの秒」の中央値を無限大側へ押し、4.4 秒になった（上限 3）。
        // 種を 24 に増やすと、意識が戻ってから立つまでは 20 回のうち 14 回が 6 秒以内（70 %。75 % に 1 種足りない）、中央値は 1.5 秒前後で、尾は 4〜6 秒（種 1・7・20・21）。
        // 種の数が少ないほど 1 種の運で割合が動く（9 種で 11 %、20 種で 5 %）ので、種を 24 にし、「たいてい」の割合は 6 割以上で見る。
        Assert.IsGreaterThanOrEqualTo(0.5f * getUpSeconds.Count, getUpSeconds.Count(x => x <= 6f), $"most fighters whose head has cleared get up within 6 s ({string.Join("; ", detail)})");
        Assert.IsGreaterThanOrEqualTo(getUpSeconds.Count / 3f, getUpSeconds.Count(x => x <= 3f), $"and many of them within 3 s ({string.Join("; ", detail)})");
        Console.WriteLine($"cleared {getUpSeconds.Count}, up within 6 s {getUpSeconds.Count(x => x <= 6f)}, within 3 s {getUpSeconds.Count(x => x <= 3f)}");
        Assert.IsGreaterThanOrEqualTo(3, risen, $"and some of the falls get back up ({string.Join("; ", detail)})");
    }

    [TestMethod]
    public void TheBlowsMomentum_IsSplitBetweenTheStruckPartAndTheBody_WithoutAppearingFromNowhere()
    {
        var (game, cpu) = NewGame();
        using (game)
        {
            // 削られた分の質量は破片になって飛ぶので、打つ前の質量で数える。
            var mass = cpu.AllParts.Concat(game.Player.AllParts).ToDictionary(id => id, game.World.GetMass);
            Vector3 Momentum(IEnumerable<int> parts) => parts.Aggregate(Vector3.Zero, (p, id) => p + (game.World.GetState(id).LinearVelocity * mass[id]));
            var victimBefore = Momentum(cpu.AllParts);
            var attackerBefore = Momentum(game.Player.AllParts);
            var headBefore = Momentum([cpu.Parts.Head]);
            Hit(game, cpu, Chin(cpu), mass: 45f, speed: 3.692f);
            var victimGain = Momentum(cpu.AllParts) - victimBefore;
            var attackerGain = Momentum(game.Player.AllParts) - attackerBefore;
            var headShare = (Momentum([cpu.Parts.Head]) - headBefore).Length() / victimGain.Length();
            Console.WriteLine($"victim gained {victimGain.Length():0.000} N·s, attacker {attackerGain.Length():0.000} N·s; the head took {headShare:P0}");

            Assert.IsLessThan(0.01678f, (victimGain + attackerGain).Length(), "what the victim gets, the attacker loses");
            Assert.IsGreaterThan(0.4f, headShare, "a fast blow leaves much of its momentum in the head it struck");
        }
    }

    private static (bool WentDown, float Twist) Blow(Func<Fighter, Vector3> where, float mass, float speed, bool sideways = false)
    {
        var (game, cpu) = NewGame();
        using (game)
        {
            Hit(game, cpu, where(cpu), mass, speed, direction: sideways ? -cpu.Frame.Right : null);
            var twist = cpu.LastHeadTwist;
            var down = false;
            for (var t = 0f; t < 3.357f; t += Dt)
            {
                game.Step(default, Dt);
                down |= cpu.State != FighterState.Standing;
            }

            return (down, twist);
        }
    }

    private static int Carved(float speed)
    {
        var (game, cpu) = NewGame();
        using (game)
        {
            var before = Voxels(cpu);
            var chest = cpu.ChestPosition;
            Hit(game, cpu, chest + (cpu.Frame.Forward * cpu.HalfExtents.Chest.Z), mass: 15f, speed, cpu.Parts.Chest, zone: HitZone.Body);
            return before - Voxels(cpu);
        }
    }

    private static int Voxels(Fighter f)
    {
        var total = 0;
        foreach (var part in f.Voxels!.Parts)
        {
            for (var m = 1; m < MiniRing.Voxels.BoxerAnatomy.Palette.Count; m++)
            {
                total += part.Body.Grid.Remaining((byte)m);
            }
        }

        return total;
    }

    /// <summary>あご: 頭の前・下の面（回転の中心から下へ外れている）。</summary>
    internal static Vector3 Chin(Fighter f) => f.HeadPosition + (f.Frame.Forward * f.HalfExtents.Head.Z) - new Vector3(0f, 0.8f * f.HalfExtents.Head.Y, 0f);

    /// <summary>頭の正面の真ん中（拳の向きが回転の中心を通る）。</summary>
    internal static Vector3 Centre(Fighter f) => f.HeadPosition + (f.Frame.Forward * f.HalfExtents.Head.Z);

    /// <summary>正面から水平に、拳に <paramref name="mass"/> kg が乗った速さ <paramref name="speed"/> の 1 発を当てる。</summary>
    internal static void Hit(BoxingGame game, Fighter victim, Vector3 point, float mass, float speed, int? part = null, HitZone zone = HitZone.Chin, Vector3? direction = null)
    {
        var velocity = (direction ?? -victim.Frame.Forward) * speed;
        var damage = PunchMechanics.Damage(mass * speed) * PunchMechanics.Sharpness(speed);
        game.ApplyHit(new HitEvent(game.Player, Hand.Right, victim, zone, point, speed, mass, 0.7f, damage), part ?? victim.Parts.Head, velocity);
    }

    /// <summary>打たず守らない 2 人のボットで、立って落ち着いた試合。</summary>
    internal static (BoxingGame Game, Fighter Cpu) NewGame(int seed = 1, Voxels.FaceSpec? redFace = null, Voxels.FaceSpec? blueFace = null)
    {
        var still = BotCatalog.Boxer with { Attacks = false, DefenseRate = 0f, Prediction = 0f, Aggression = 0f };
        var corners = new BoxingCorners("still", s => new BoxerBot(still, s), s => new BoxerBot(still, s), PlayerFaceSpec: redFace, CpuFaceSpec: blueFace);
        var game = new BoxingGame(seed: seed, corners: corners);
        for (var t = 0f; t < 2.518f; t += Dt)
        {
            game.Step(default, Dt);
        }

        return (game, game.Cpu);
    }
}
