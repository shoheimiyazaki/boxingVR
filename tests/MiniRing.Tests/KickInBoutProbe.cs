#pragma warning disable
using System.Numerics;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>P9（調査用）: 試合の蹴りの当たりを 1 発ずつ: 当たりの足の速さ・その蹴りの足首の山・当たった時刻（蹴り始めからの秒と、山までの割合）・蹴り始めと当たりの間合い・相手の胸の速さ。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class KickInBoutProbe
{
    [TestMethod]
    public void Hits()
    {
        var sb = new System.Text.StringBuilder(); var ends = new System.Text.StringBuilder(); var trigs = new System.Text.StringBuilder(); var hitKeys = new HashSet<(int, Hand)>(); var trig = new Dictionary<int, float>(); var wasKick = new bool[2];
        sb.AppendLine("| 組 | 種 | 蹴る側 | 脚 | 当たった部位 | 当たりの足の速さ m/s | その蹴りの足首の山 m/s | 比 | 蹴り始めから s | 山の時刻 s | 蹴り始めの間合い（腕比） | 当たりの間合い（腕比） | 相手の胸の速さ m/s | 当たりのエネルギー J | 技 | 目標の山 m/s |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        const float dt = 1f / 60f;
        foreach (var (red, blue) in new[] { ("taekwondo", "muaythai"), ("taekwondo", "taekwondo"), ("muaythai", "muaythai") })
        {
            for (var seed = 1; seed <= (Environment.GetEnvironmentVariable("KB_SEEDS") is { } n ? int.Parse(n) : 12); seed++)
            {
                IFighterControl? c0 = null, c1 = null;
                var nofat = Environment.GetEnvironmentVariable("KB_NOFATIGUE") == "1";
                using var game = new BoxingGame(nofat ? FighterTuning.Default with { StaminaFatigue = false } : FighterTuning.Default, seed: seed, corners: new BoxingCorners("cpu", s => c0 = BotCatalog.Create(red, s), s => c1 = BotCatalog.Create(blue, s)));
                Fighter[] fighters = [game.Player, game.Cpu];
                // 脚ごとの進行中の蹴り: 始めの時刻・始めの間合い・足首の山・山の時刻
                var live = new Dictionary<(int, Hand), (float Start, float Dist, float Peak, float PeakAt)>();
                var goalPrev = new Dictionary<(int, Hand), Vector3>(); var goalPeak = new Dictionary<(int, Hand), float>();
                var prev = new Dictionary<(int, Hand), Vector3>();
                for (var f = 0; f < 60 * 60; f++)
                {
                    game.Step(default, dt); if (fighters[0] != game.Player) { fighters = [game.Player, game.Cpu]; live.Clear(); prev.Clear(); }
                    var t = f * dt;
                    for (var i = 0; i < 2; i++)
                    {
                        var a = fighters[i]; var o = fighters[1 - i];
                        foreach (var side in new[] { Hand.Left, Hand.Right })
                        {
                            var key = (i, side);
                            var kicking = (side == Hand.Left ? a.LastCommand.LeftLeg : a.LastCommand.RightLeg) is not null;
                            var ankle = a.AnklePosition(side);
                            if (kicking)
                            {
                                if (!live.TryGetValue(key, out var st))
                                {
                                    var d = Vector3.Distance(a.ChestPosition with { Y = 0 }, o.ChestPosition with { Y = 0 }) / a.ArmReach;
                                    st = (t, d, 0f, t);
                                }
                                var lc = side == Hand.Left ? a.LastCommand.LeftLeg : a.LastCommand.RightLeg;
                                var goalW = a.Frame.LocalToWorld(lc!.Value.KneeLocal ?? lc.Value.TargetLocal);
                                if (goalPrev.TryGetValue(key, out var gp)) { goalPeak[key] = MathF.Max(goalPeak.GetValueOrDefault(key), (goalW - gp).Length() / dt); }
                                goalPrev[key] = goalW;
                                if (prev.TryGetValue(key, out var pa))
                                {
                                    var v = (ankle - pa).Length() / dt;
                                    if (v > st.Peak) { st.Peak = v; st.PeakAt = t; }
                                }
                                live[key] = st;
                            }
                            else { if (live.TryGetValue(key, out var fin)) { ends.AppendLine($"{red}:{blue}|{seed}|{t - fin.Start:F2}|{fin.Peak:F1}|{goalPeak.GetValueOrDefault(key):F1}|{(hitKeys.Remove(key) ? 1 : 0)}"); } live.Remove(key); goalPrev.Remove(key); goalPeak.Remove(key); }
                            prev[key] = ankle;
                        }
                    }
                    for (var q = 0; q < 2; q++)
                    {
                        var now = ((q == 0 ? c0 : c1) as BoxerBot)?.CurrentKick is not null;
                        if (now && !wasKick[q]) { trigs.AppendLine($"{red}:{blue}|{seed}|{q}|{((q == 0 ? c0 : c1) as BoxerBot)?.CurrentKick}|{Vector3.Distance(fighters[q].ChestPosition with { Y = 0 }, fighters[1 - q].ChestPosition with { Y = 0 }) / fighters[q].ArmReach:F2}|{t:F2}"); trig[q] = Vector3.Distance(fighters[q].ChestPosition with { Y = 0 }, fighters[1 - q].ChestPosition with { Y = 0 }) / fighters[q].ArmReach; }
                        wasKick[q] = now;
                    }
                    foreach (var h in game.RecentHits.Where(h => h.Kick))
                    {
                        var i = h.Attacker == game.Player ? 0 : 1;
                        var key = (i, h.Hand);
                        if (!live.TryGetValue(key, out var st)) { continue; }
                        hitKeys.Add(key);
                        var a = h.Attacker; var o = h.Victim;
                        var dist = Vector3.Distance(a.ChestPosition with { Y = 0 }, o.ChestPosition with { Y = 0 }) / a.ArmReach;
                        sb.AppendLine($"| {red}:{blue} | {seed} | {(i == 0 ? "赤" : "青")} | {h.Hand} | {h.KickerPart} | {h.Speed:F1} | {st.Peak:F1} | {(st.Peak > 0 ? h.Speed / st.Peak : 0):F2} | {t - st.Start:F2} | {st.PeakAt - st.Start:F2} | {st.Dist:F2} | {dist:F2} | {o.ChestVelocity.Length():F1} | {h.Damage:F1} | {((i == 0 ? c0 : c1) as BoxerBot)?.CurrentKick} | {goalPeak.GetValueOrDefault(key):F1} | {trig.GetValueOrDefault(i):F2} |");
                    }
                }
            }
        }
        File.WriteAllText(Environment.GetEnvironmentVariable("KB_OUT") ?? "kb.md", sb.ToString());
        File.WriteAllText((Environment.GetEnvironmentVariable("KB_OUT") ?? "kb.md") + ".ends.txt", ends.ToString());
        File.WriteAllText((Environment.GetEnvironmentVariable("KB_OUT") ?? "kb.md") + ".trig.txt", trigs.ToString());
    }
}
