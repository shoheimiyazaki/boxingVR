using System.Numerics;
using MiniRing.Bots;
using MiniRing.Diagnostics;

namespace MiniRing.Tests;

/// <summary>
/// 釣り合いの帳簿（<see cref="BalanceLedger"/>、docs/BALANCE_LEDGER.md）が物理の帳簿として閉じること: 体全体の運動量の変化が、重力・接触・外から足した力・減衰の
/// 合計と合う（数え漏れが無い）。付けても試合は変わらない（読むだけ）。押しは「乱れ」として、立たせる近道（外から足す力）と分かれる。
/// 値そのもの（外の力が体重の何割か）は固定しない: 体の力学を変える作業がこの道具で測る量なので。
/// </summary>
[TestClass]
[TestCategory("L2")]
[TestCategory("slow")]
public sealed class BalanceLedgerTests
{
    private const float Dt = 1f / 240f;

    private static BoxingGame Standing(int seed = 1)
    {
        var style = BotCatalog.Style("champion");
        return new BoxingGame(seed: seed, corners: new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard(), PlayerBody: style.Build, PlayerFace: style.Face));
    }

    [TestMethod]
    public void AStandingFighterDoesNotSinkIntoTheFloor_AndFloorAndWallsDoNotCancel()
    {
        using var game = Standing();
        using var ledger = new BalanceLedger(game, g => g.Player);
        var frames = new List<BalanceFrame>();
        for (var i = 0; i < 480; i++)
        {
            game.Step(default, Dt);
            if (ledger.Record((i + 1) * Dt, Dt) is { } f)
            {
                frames.Add(f);
            }
        }

        Assert.IsGreaterThan(470, frames.Count);
        var still = frames.Where(f => f.Time > 0.75f).ToList();
        var deepest = still.MaxBy(f => f.MaxPenetration)!;
        Assert.IsLessThan(0.01f, deepest.MaxPenetration, $"{deepest.MaxPenetrationBody} sank {1000f * deepest.MaxPenetration:0.0} mm at {deepest.Time:0.000} s");
        Assert.IsFalse(still.Any(f => f.FloorWallCancel), "standing on the floor, nothing pulls down through the walls");
    }

    [TestMethod]
    public void TheBooksClose_WhileStandingAndWhenPushed()
    {
        using var game = Standing();
        using var ledger = new BalanceLedger(game, g => g.Player);
        var frames = new List<BalanceFrame>();
        for (var i = 0; i < 480; i++)
        {
            game.Step(default, Dt);
            if (i == 300)
            {
                game.Player.Push(-game.Player.Frame.Forward * 0.6f); // 当たりの処理と同じく、物理の歩の後に
            }

            if (ledger.Record((i + 1) * Dt, Dt) is { } f)
            {
                frames.Add(f);
            }
        }

        Assert.IsGreaterThan(470, frames.Count);
        var worst = frames.MaxBy(f => f.ResidualForce.Length() / f.Weight)!;
        Assert.IsLessThan(0.02f, worst.ResidualForce.Length() / worst.Weight, $"force left over at {worst.Time:0.000} s: {worst.ResidualForce}");
        var worstSpin = frames.MaxBy(f => f.ResidualMoment.Length() / f.Weight)!;
        Assert.IsLessThan(0.02f, worstSpin.ResidualMoment.Length() / worstSpin.Weight, $"moment left over at {worstSpin.Time:0.000} s: {worstSpin.ResidualMoment}");

        // 立っている間（押す前の 0.5 秒）は、重心がほとんど加速しないので、床と外の力の上向きの合計が体重になる（ニュートン）。
        var still = frames.Where(f => f.Time is > 0.75f and < 1.25f).ToList();
        var lift = still.Average(f => (f.Ground.Y + f.Walls.Y + f.Objects.Y + f.Opponent.Y
            + f.Disturbance.Y + f.DampingForce.Y + f.GhostForce.Y) / f.Weight);
        Assert.AreEqual(1f, lift, 0.05f, "all external forces together carry the weight");

        // 押しは乱れとして分かれ、立たせる近道には入らない。
        var push = frames.First(f => f.Time > 300.5f * Dt);
        Assert.IsGreaterThan(0.5f, push.Disturbance.Length() / push.Weight, "the push is recorded as a disturbance");
        Assert.IsTrue(push.Sources.Any(s => s.Kind == SourceKind.Disturbance && s.Force.Length() > 0.5f * push.Weight),
            "the push is a disturbance: " + string.Join(", ", push.Sources.Select(s => $"{s.Source} {s.Kind}")));
        Assert.IsLessThan(0.5f, new Vector2(push.GhostForce.X, push.GhostForce.Z).Length() / push.Weight, "the push is not counted as a support shortcut");
    }

    [TestMethod]
    public void TheLedger_IsReadOnly()
    {
        // ボット同士の打ち合い（当たり・削れ・グローブの関節を通る）で、位置も速さも同じ。
        static Vector3[] Run(bool withLedger)
        {
            using var game = new BoxingGame(seed: 3, corners: BotCatalog.Corners("swarmer"));
            using var ledger = withLedger ? new BalanceLedger(game, g => g.Cpu) : null;
            for (var i = 0; i < 960; i++)
            {
                game.Step(default, Dt);
                ledger?.Record((i + 1) * Dt, Dt);
            }

            return [.. game.Player.AllParts.Concat(game.Cpu.AllParts).SelectMany(id => new[] { game.World.GetState(id).Position, game.World.GetState(id).LinearVelocity })];
        }

        CollectionAssert.AreEqual(Run(false), Run(true), "attaching the ledger changed the match");
    }

    [TestMethod]
    public void TheLegJoints_PassTheFootLoadUp()
    {
        using var game = Standing();
        using var ledger = new BalanceLedger(game, g => g.Player);
        BalanceFrame? last = null;
        for (var i = 0; i < 300; i++)
        {
            game.Step(default, Dt);
            last = ledger.Record((i + 1) * Dt, Dt) ?? last;
        }

        Assert.IsNotNull(last);
        for (var leg = 0; leg < 2; leg++)
        {
            var joints = last.Legs[leg];
            Assert.HasCount(3, joints);
            // 止まって立っている間、股が脚へ上向きに伝える力は、足首が足へ伝える力より、すねと腿の重さだけ大きい（その 2 つを吊る・支える分）。
            // 関節が伝えた力と、脚へ直接足した力（筋の対の片側・近道）を合わせて比べる。
            var hand = (Hand)leg;
            var between = (game.World.GetMass(game.Player.ShinBody(hand)) + game.World.GetMass(game.Player.ThighBody(hand))) * -game.World.Gravity.Y;
            var hip = joints[2].Force.Y + joints[2].AppliedForce.Y;
            var ankle = joints[0].Force.Y + joints[0].AppliedForce.Y;
            Assert.AreEqual(between, hip - ankle, 0.3f * between, $"leg {hand}: hip {hip:0.0} N, ankle {ankle:0.0} N");
        }

        var summary = BalanceSummary.Format([last], title: "t");
        StringAssert.Contains(summary, "帳簿の閉じ");
        StringAssert.Contains(summary, "要る作用点");
    }
}
