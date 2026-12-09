#pragma warning disable
using System.Numerics;
using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>P9-1（調査用）: 握った棍棒の、握りの目標・体の握り・棍棒の先の速さを並べる（棍棒のボットが相手に近づいて打つ試合）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class WeaponSpeedProbe
{
    private sealed class Rec(IFighterControl inner) : IFighterControl
    {
        public FighterCommand Last;
        public FighterCommand Read(in FighterSense sense, float dt) { Last = inner.Read(sense, dt); return Last; }
    }

    private static float Peak(List<Vector3> p, float dt, int k)
    {
        float best = 0f;
        for (var i = k; i < p.Count - k; i++) { best = MathF.Max(best, ((p[i + k] - p[i - k]) / (2 * k * dt)).Length()); }
        return best;
    }

    [TestMethod]
    public void Club()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("| 種 | 握りの目標 m/s（山） | 体の握り m/s（山） | 棍棒の先 m/s（山） | 当たった時の先 m/s（平均） | 当たり数 |");
        sb.AppendLine("|---|---|---|---|---|---|");
        foreach (var seed in new[] { 1, 2, 3, 4 })
        {
            Rec? rec = null;
            using var game = new BoxingGame(seed: seed, corners: new BoxingCorners("stand", _ => new StandGuard(), s => rec = new Rec(ClubBot.Basic(s)), PlayerWeapon: WeaponKind.WoodenClub));
            var goal = new List<Vector3>(); var hand = new List<Vector3>(); var tip = new List<Vector3>();
            var hitSpeeds = new List<float>();
            const float dt = 1f / 60f;
            for (var f = 0; f < 60 * 14; f++)
            {
                game.Step(default, dt);
                var a = game.Player;
                if (rec is null) { continue; }
                var cmd = rec.Last.Right;
                goal.Add(a.Frame.LocalToWorld(cmd.TargetLocal));
                hand.Add(a.GloveCenter(BoxingGame.WeaponHand));
                if (game.WeaponOf(a) is { } w)
                {
                    var s = game.World.GetState(w.Body.BodyId);
                    var best = Vector3.Zero; var fast = -1f; var pos = Vector3.Zero;
                    foreach (var x in Weapon.StrikeEndsX(w.Kind))
                    {
                        var end = s.Position + Vector3.Transform(Weapon.TipOf(w.Kind) with { X = x }, s.Orientation);
                        var v = s.LinearVelocity + Vector3.Cross(s.AngularVelocity, end - s.Position);
                        if (v.Length() > fast) { fast = v.Length(); pos = end; }
                    }
                    tip.Add(new Vector3(fast, 0, 0));
                }
                hitSpeeds.AddRange(game.WeaponHits.Where(h => h.Attacker == a).Select(h => h.Speed));
            }
            var tipPeak = tip.Count > 0 ? tip.Max(v => v.X) : 0f;
            sb.AppendLine($"| {seed} | {Peak(goal, dt, 2):F1} | {Peak(hand, dt, 2):F1} | {tipPeak:F1} | {(hitSpeeds.Count > 0 ? hitSpeeds.Average() : 0):F1} | {hitSpeeds.Count} |");
        }
        File.WriteAllText(Environment.GetEnvironmentVariable("WSPEED_OUT") ?? "wspeed.md", sb.ToString());
    }
}
