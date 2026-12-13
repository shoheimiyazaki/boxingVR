using System.Numerics;
using MiniRing.Arena;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>
/// 倒れた相手への武器の攻めの測定器（取り込みの検証。docs/plans/LAB_INGEST_PLAN.md）。1 回の攻めの間、刃先の目標と実際、頭の高さ、受け手と自分の削れ、転倒を記録する。
/// 同じ場面（受け手は気絶して倒れたまま）を <see cref="GroundLab.ForceMove"/> で作るので、groundlab と同じ試合。観測だけで試合は変えない。
/// </summary>
internal static class GroundSwingMeter
{
    internal sealed record Swing(string Attacker, string Move, int Seed, float Seconds, float TipSpeed, float GoalSpeed, float TipPath, float GoalPath, float OverHead, float PelvisRange, int VictimCells, int SelfCells, bool Fell)
    {
        /// <summary>実際の刃先の最高速 ÷ 目標の最高速（体の追従の良さ）。</summary>
        public float Follow => GoalSpeed > 0f ? TipSpeed / GoalSpeed : 0f;
    }

    private static int Cells(Fighter f) => f.Voxels is { } v ? v.Parts.Sum(p => p.Body.Grid.FilledCount) : 0;

    private static float PathLength(List<Vector3> p)
    {
        var l = 0f;
        for (var i = 1; i < p.Count; i++)
        {
            l += Vector3.Distance(p[i - 1], p[i]);
        }

        return l;
    }

    private static float MaxSpeed(List<Vector3> p, float dt)
    {
        var m = 0f;
        for (var i = 1; i < p.Count; i++)
        {
            m = MathF.Max(m, Vector3.Distance(p[i], p[i - 1]) / dt);
        }

        return m;
    }

    /// <summary>攻め手 <paramref name="attacker"/> が倒れた <paramref name="victim"/> へ <paramref name="move"/> を最初に出す 1 回を測る（出さなければ null）。<paramref name="edit"/> で試合の組を書き換えられる（比べるため）。</summary>
    internal static Swing? Measure(FighterCharacter attacker, FighterCharacter victim, string move, int seed, Func<BoxingCorners, BoxingCorners>? edit = null)
    {
        var corners = GroundLab.ForceMove(CharacterBout.For(victim, attacker, seed, referee: false), attacker, move);
        corners = edit?.Invoke(corners) ?? corners;
        using var game = new BoxingGame(seed: seed, corners: corners);
        const float dt = 1f / 60f;
        var wasStriking = false;
        List<Vector3> tips = [], goals = [];
        List<float> over = [];
        float start = 0f, pelvisMin = float.MaxValue, pelvisMax = float.MinValue;
        int victimBefore = 0, selfBefore = 0;
        var fell = false;
        for (var t = 0f; t < 14f; t += dt)
        {
            if (t > 2.518f)
            {
                game.Player.Concussion = 0.97f;
            }

            game.Step(default, dt);
            var striking = (game.CpuControl as GroundStriker)?.Ground.Striking == true;
            if (striking && !wasStriking)
            {
                tips.Clear();
                goals.Clear();
                over.Clear();
                start = t;
                pelvisMin = float.MaxValue;
                pelvisMax = float.MinValue;
                victimBefore = Cells(game.Player);
                selfBefore = Cells(game.Cpu);
                fell = false;
            }

            if (striking)
            {
                foreach (var h in new[] { Hand.Right, Hand.Left })
                {
                    if (game.Cpu.BladeTipWorld(h) is { } tip)
                    {
                        tips.Add(tip);
                        over.Add(tip.Y - game.Cpu.HeadPosition.Y);
                        if (game.Cpu.BladeTipTargetWorld(h) is { } goal)
                        {
                            goals.Add(goal);
                        }

                        break;
                    }
                }

                fell |= game.Cpu.State != FighterState.Standing;
                pelvisMin = MathF.Min(pelvisMin, game.Cpu.PelvisPosition.Y);
                pelvisMax = MathF.Max(pelvisMax, game.Cpu.PelvisPosition.Y);
            }
            else if (wasStriking && tips.Count > 10)
            {
                return new Swing(attacker.Id, move, seed, t - start, MaxSpeed(tips, dt), MaxSpeed(goals, dt), PathLength(tips), PathLength(goals), over.Max(),
                    pelvisMax - pelvisMin, Math.Max(0, victimBefore - Cells(game.Player)), Math.Max(0, selfBefore - Cells(game.Cpu)), fell);
            }

            wasStriking = striking;
        }

        return null;
    }
}
