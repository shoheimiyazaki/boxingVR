using System.Diagnostics;
using System.Globalization;
using MiniRing.Brains;
using MiniRing.Characters;

namespace MiniRing.Arena;

/// <summary>
/// Luau の脳の試作の確かめ（docs/plans/LUAU_BRAIN_PLAN.md）: 同じ組・同じ種を、脳なしと「rules に任せる脳」（毎フレーム呼ぶ）で回し、
/// チェックサムが同じこと・脳の 1 回の時間・試合の時間の増えを出す。試合を変えない（読むだけ）。
/// </summary>
internal static class LuauProbe
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static FighterCharacter Load(string idOrPath) => CharacterRoster.Find(idOrPath) ?? CharacterRoster.LoadFile(idOrPath);

    public static int Run(Options o)
    {
        var red = Load(o.Get("red") ?? throw new ArgumentException("--red にキャラの id かファイルを。"));
        var blue = Load(o.Get("blue") ?? throw new ArgumentException("--blue にキャラの id かファイルを。"));
        var seeds = int.Parse(o.Get("seeds") ?? "3", Inv);
        var seconds = float.Parse(o.Get("seconds") ?? "20", Inv);
        var script = o.Get("script") is { } path ? File.ReadAllText(path) : "return function(sense) return rules(sense) end";
        var same = 0;
        double plainTime = 0, brainTime = 0;
        long calls = 0, ticks = 0;
        for (var seed = 1; seed <= seeds; seed++)
        {
            var w = Stopwatch.StartNew();
            var plain = RosterLeague.RunBout(red, blue, seed, seconds, referee: true);
            plainTime += w.Elapsed.TotalSeconds;
            var brains = new List<(LuauBrain Brain, BrainControl Control)>();
            w.Restart();
            var withBrain = RosterLeague.RunBout(red, blue, seed, seconds, referee: true, mind: (inner, _) =>
            {
                var brain = new LuauBrain(script, BrainControl.SenseFields);
                var control = new BrainControl(inner, brain);
                brains.Add((brain, control));
                return control;
            });
            brainTime += w.Elapsed.TotalSeconds;
            foreach (var (brain, control) in brains)
            {
                calls += control.Calls;
                ticks += control.Ticks;
                brain.Dispose();
            }

            var ok = plain.Checksum == withBrain.Checksum;
            same += ok ? 1 : 0;
            Console.WriteLine(string.Create(Inv, $"seed {seed}: plain {plain.Checksum:x16} brain {withBrain.Checksum:x16} {(ok ? "same" : "DIFFERENT")}"));
        }

        var perCall = calls > 0 ? ticks * 1e6 / Stopwatch.Frequency / calls : 0;
        Console.WriteLine(string.Create(Inv, $"same {same}/{seeds}; brain calls {calls}, {perCall:0.00} µs per call; bout time plain {plainTime:0.0} s, with brain {brainTime:0.0} s ({(brainTime / plainTime - 1) * 100:+0.0;-0.0}%)"));
        return same == seeds ? 0 : 1;
    }
}
