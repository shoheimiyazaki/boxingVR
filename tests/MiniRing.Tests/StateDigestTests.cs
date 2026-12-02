using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// 試合の状態の読み出し（<see cref="BoxingGame.VisitState{TSink}"/>、statedump・statediff の元）が、チェックサムと同じ値を同じ順で渡すこと:
/// 分け直す前の式（全剛体 → 選手 → 顔 → 手 → 試合を 1 本の FNV-1a に）をここに写して、同じ試合の途中で一致を見る。
/// 写しは式の不変量（順と中身）を守るためのもので、値（チェックサムそのもの）は固定しない。
/// </summary>
[TestClass]
[TestCategory("L0")]
public sealed class StateDigestTests
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    public void TheChecksum_IsTheFlatHashOfTheVisitedState()
    {
        using var game = new BoxingGame(seed: 4, corners: BotCatalog.Corners("swarmer"));
        for (var i = 0; i < 360; i++)
        {
            game.Step(default, Dt);
            if (i % 60 == 59)
            {
                Assert.AreEqual(OldChecksum(game), game.StateChecksum(), $"step {i + 1}");
            }
        }
    }

    [TestMethod]
    public void EveryValue_HasAName()
    {
        using var game = new BoxingGame(seed: 4, corners: BotCatalog.Corners("swarmer"));
        game.Step(default, Dt);
        var sink = new Names();
        game.VisitState(ref sink);
        Assert.IsGreaterThan(30, sink.Count);
    }

    private struct Names : IStateSink
    {
        public int Count { get; private set; }

        public void Add(StateGroup group, int index, int field, float value)
        {
            Assert.IsFalse(string.IsNullOrEmpty(StateFields.Name(group, field)));
            Count++;
        }
    }

    /// <summary>分け直す前の <c>StateChecksum</c> の式（素手の試合: 武器の手の格子は無い）。</summary>
    private static ulong OldChecksum(BoxingGame game)
    {
        var hash = 14695981039346656037UL;
        void Add(float value)
        {
            var bits = (uint)BitConverter.SingleToInt32Bits(value);
            for (var i = 0; i < 4; i++)
            {
                hash = (hash ^ ((bits >> (8 * i)) & 0xFF)) * 1099511628211UL;
            }
        }

        foreach (var body in game.World.SnapshotDynamics())
        {
            Add(body.Position.X);
            Add(body.Position.Y);
            Add(body.Position.Z);
            Add(body.Orientation.X);
            Add(body.Orientation.Y);
            Add(body.Orientation.Z);
            Add(body.Orientation.W);
            Add(body.LinearVelocity.X);
            Add(body.LinearVelocity.Y);
            Add(body.LinearVelocity.Z);
        }

        Fighter[] fighters = [game.Player, game.Cpu];
        foreach (var fighter in fighters)
        {
            Add(fighter.Condition.TotalDamage);
            Add(fighter.Condition.CleanHitsTaken);
            Add(fighter.IsDead ? 1f : 0f);
            Add((float)fighter.State);
        }

        foreach (var fighter in fighters)
        {
            if (fighter.Voxels?.Face is { } face)
            {
                Add(face.Body.Grid.FilledCount);
                Add(face.Body.Grid.Version);
            }
        }

        Add(game.PlayerWins);
        Add(game.CpuWins);
        Add(game.Round);
        return hash;
    }
}
