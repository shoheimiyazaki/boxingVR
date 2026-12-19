using System.Numerics;
using Aigis.Physics;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 踏み込み（docs/plans/SWORD_LUNGE_PLAN.md）: 脚のバネの踏み込みの速さが人の踏み込み（フェンシングのランジの重心の最高速 1.9〜2.4 m/s）の帯にあり、
/// 倒れずに前足で止まること。刀の剣士が右足を前に構え、剣先の触れる間合いの際で待ち、そこから詰めて脚のバネを放って打つこと。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class SwordLungeTests
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    public void FullLungeReachesHumanSpeedAndStops()
    {
        using var world = new PhysicsWorld();
        world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
        var f = Fighter.Spawn(world, FighterTuning.Default, "f", Vector3.Zero, 0f);
        Run(world, f, Idle(f), 2.5f);
        var forward = f.Frame.Forward;
        var start = f.CenterOfMass;
        var peak = 0f;
        for (var t = 0f; t < 1.5f; t += Dt)
        {
            var command = Idle(f);
            if (t < TechniqueExecution.LungePulseSeconds)
            {
                command = command with { Step = forward };
            }

            f.ApplyControl(command, Dt);
            world.Step(Dt);
            peak = MathF.Max(peak, Vector3.Dot(f.CenterOfMassVelocity, forward));
        }

        var covered = Vector3.Dot(f.CenterOfMass - start, forward);
        // 人の帯（文献 1.88 ± 0.16・前進からのランジ 2.41 ± 0.20 m/s）。上は走り抜けない（止まれる）こと。
        Assert.IsTrue(peak is > 1.8f and < 2.6f, $"重心の最高速 {peak:0.00} m/s が人の踏み込みの帯の外");
        Assert.IsTrue(covered is > 0.6f and < 1.2f, $"詰めた距離 {covered:0.00} m（1 歩の踏み込みで止まる帯の外）");
        Assert.AreEqual(FighterState.Standing, f.State);
        Assert.IsTrue(Vector3.Dot(f.CenterOfMassVelocity, forward) < 0.3f, "1.5 秒後も前へ流れ続けている");
    }

    /// <summary>
    /// 足が体に付いていく（体の版 153、docs/BOXING.md §1-5）: 全力の踏み込みで、宙を運ぶ足は運び終える時刻までに計画した着地点へ届く
    /// （着く直前の残りが脚の長さの 1 割未満）。脚のサーボの速さが 5.958 rad/s・宙の足を引く力が 150 N のときは、脚の 0.15 倍が残って体の後ろに着いた。
    /// </summary>
    [TestMethod]
    public void FullLungeSwingFeetReachTheirLandings()
    {
        using var world = new PhysicsWorld();
        world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
        var f = Fighter.Spawn(world, FighterTuning.Default, "f", Vector3.Zero, 0f);
        Run(world, f, Idle(f), 2.5f);
        var forward = f.Frame.Forward;
        var swinging = -1;
        var remaining = 0f;
        var worst = 0f;
        var landings = 0;
        for (var t = 0f; t < 1.5f; t += Dt)
        {
            var command = Idle(f);
            if (t < TechniqueExecution.LungePulseSeconds)
            {
                command = command with { Step = forward };
            }

            f.ApplyControl(command, Dt);
            world.Step(Dt);
            var now = f.DiagSwingingFoot;
            if (swinging >= 0 && now != swinging)
            {
                worst = MathF.Max(worst, remaining);
                landings++;
            }

            remaining = now >= 0 && f.Footwork.Landing is { } landing ? Vector2.Distance(f.DiagBall(now), landing.Ball) / f.LegLength : 0f;
            swinging = now;
        }

        Assert.IsTrue(landings >= 2, $"踏み込みの後に足を運んだ歩が {landings}（前足が着き、後ろ足が寄るはず）");
        Assert.IsTrue(worst < 0.1f, $"宙の足が着く直前に着地点まで脚の {worst:0.000} 倍が残った（足が体に付いていかない）");
    }

    [TestMethod]
    public void KatanaWaitsAtTipTouchAndLungesIntoRange()
    {
        var techniques = FormSwordsman.Techniques(WeaponKind.Katana, 0.58f);
        var technique = techniques.First(t => t.Name == "flow-men");
        var lunge = WeaponCatalog.Textbook(WeaponKind.Katana).Lunge;
        Assert.IsNotNull(lunge, "刀の教科書に踏み込みが無い");
        var feet = WeaponCatalog.Textbook(WeaponKind.Katana).Feet;
        var bot = new SwordsmanBot([technique], FormSwordsman.Guard(WeaponKind.Katana), 1, SwordStance.Rate, rest: 1000f) { Lunge = lunge, StartRest = 2f, Feet = feet };
        var target = new SwordsmanBot([technique], FormSwordsman.Guard(WeaponKind.Katana), 1, SwordStance.Rate) { Passive = true, Feet = feet };
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("stand", _ => target, _ => bot, CpuWeapon: WeaponKind.Katana, PlayerWeapon: WeaponKind.Katana,
            CpuTwoHanded: true, PlayerTwoHanded: true));
        var before = game.Cpu.Voxels!.Parts.Sum(p => p.Body.Grid.FilledCount);
        float? waitGap = null;
        float? rightAhead = null;
        var peak = 0f;
        var started = -1f;
        var lunged = -1f;
        for (var t = 0f; t < 8f; t += Dt)
        {
            game.Step(default, Dt);
            var toOpponent = game.Cpu.ChestPosition - game.Player.ChestPosition;
            toOpponent.Y = 0f;
            if (t is > 1.9f and < 1.9f + Dt)
            {
                // 休みの終わり: 自分の剣先と相手の剣先が、胸から相手の向きへ出た長さの和（剣先の触れる距離）と比べる。
                var face = Vector3.Normalize(toOpponent);
                waitGap = toOpponent.Length() - (TipOut(game, game.Player, face) + TipOut(game, game.Cpu, -face));
                // 刀の構えは右足が前（教科書の Feet）。足の運びの [Lead] は本人の左足、[Rear] は右足。
                var footwork = game.Player.Footwork;
                rightAhead = Vector3.Dot(footwork.Pose(Footwork.Rear).Ball - footwork.Pose(Footwork.Lead).Ball, face);
            }

            if (bot.Current is not null && started < 0f)
            {
                started = t;
            }

            if (bot.IsLunging && lunged < 0f)
            {
                lunged = t;
            }

            // 踏み込みの重心の最高速は、脚のバネを放ち始めてから 0.8 秒で見る（振りかぶりながら歩いて詰める間は歩く速さ）。
            if (lunged >= 0f && t - lunged < 0.8f)
            {
                peak = MathF.Max(peak, Vector3.Dot(game.Player.CenterOfMassVelocity, Vector3.Normalize(toOpponent)));
            }
        }

        Assert.IsNotNull(waitGap);
        Assert.IsTrue(MathF.Abs(waitGap.Value) < 0.25f, $"休む間の距離が剣先の触れる距離から {waitGap:+0.00;-0.00} m ずれている");
        Assert.IsTrue(rightAhead > 0.15f, $"刀の構えで右足が左足より前に無い（{rightAhead:0.00} m）");
        Assert.IsTrue(started >= 0f, "技を出さなかった");
        Assert.IsTrue(bot.UsedLunge[0] > 0.5f, $"踏み込まずに打った（割合 {bot.UsedLunge[0]:0.00}）");
        Assert.IsTrue(bot.UsedAt[0] - bot.UsedRange[0] > 0.3f, "技の間合いより十分外から打ち出していない");
        // 振りかぶりながら詰める（SwordLunge.Approach）: 1 歩の踏み込みで届く所より外（剣先の触れる距離の近く）で型を始め、止まらずに詰めてから放つ。
        Assert.IsTrue(bot.UsedAt[0] - bot.UsedRange[0] > (lunge!.Reach * 0.58f) + 0.1f,
            $"踏み込みで届く所まで構えて詰めてから型を始めた（技の間合いの外 {bot.UsedAt[0] - bot.UsedRange[0]:0.00} m）");
        Assert.IsTrue(lunged > started, "脚のバネを放たなかった");
        Assert.IsTrue(peak > 1.5f, $"踏み込みの重心の最高速 {peak:0.00} m/s（脚のバネを放てていない）");
        Assert.IsTrue(before - game.Cpu.Voxels.Parts.Sum(p => p.Body.Grid.FilledCount) > 0, "踏み込みの打ちが届いていない");
    }

    /// <summary>刀の構えは右足が前（教科書の Feet）。名簿の刀の選手（jin）の教育を通っても残り、刀以外の教科書はボクサーと同じ構え（null）のまま。</summary>
    [TestMethod]
    public void KatanaStance_PutsTheRightFootForward_ForTheRosterToo()
    {
        Assert.IsTrue(WeaponCatalog.Textbook(WeaponKind.Katana).Feet is { Length: < 0f }, "刀の教科書の構えが右足前でない");
        Assert.IsTrue(MiniRing.Characters.CharacterRoster.Get("jin").WeaponStyle?.Feet is { Length: < 0f }, "jin の教育を通った構えが右足前でない");
        Assert.IsNull(WeaponCatalog.Textbook(WeaponKind.Longsword).Feet, "ロングソードの構えは変えていない");
    }

    private static float TipOut(BoxingGame game, Fighter fighter, Vector3 face)
    {
        var weapon = game.WeaponOf(fighter)!;
        var s = game.World.GetState(weapon.Body.BodyId);
        var tip = s.Position + Vector3.Transform(Weapon.TipOf(weapon.Kind), s.Orientation);
        return Vector3.Dot(tip - fighter.ChestPosition, face);
    }

    private static FighterCommand Idle(Fighter f) => new(Vector3.Zero, f.Frame.Forward,
        new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false),
        new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false));

    private static void Run(PhysicsWorld world, Fighter fighter, FighterCommand command, float seconds)
    {
        for (var i = 0; i < (int)MathF.Round(seconds / Dt); i++)
        {
            fighter.ApplyControl(command, Dt);
            world.Step(Dt);
        }
    }
}
