using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>
/// 脳の働きと釣り合い（<c>Fighter.BrainBalance.cs</c>）を、素手のボクサー以外で比べる調査用: 武器・蹴り・組み技・檻（ダウンを数えない）・人の操作（意図操作）。
/// 倒れた数と、倒れて過ごした時間・効いて立っていた時間を、つなぎなし ↔ 既定の同じ種で並べる。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class BrainWideProbe
{
    private const float Dt = 1f / 60f;
    private const float Seconds = 45f;

    private readonly record struct Row(string Group, bool Linked, int Out, int Unsteady, int Clear, float DownSeconds, float DazedSeconds, float DazedLean, int RedFalls, int BlueFalls, bool Ended);

    private static readonly (string Name, string Red, string Blue, MatchRules? Rules)[] Groups =
    [
        ("武器（刀 対 長剣）", "jin", "konrad", null),
        ("武器（剣と盾 対 刀）", "edgar", "jin", null),
        ("蹴り（テコンドー 対 空手）", "taeyun", "akira", null),
        ("ムエタイ 対 柔術", "narong", "ren", null),
        ("檻（VFC、素手）", "joao", "narong", MatchRules.Vfc),
        ("人の操作（強を打ち続ける）対 ボクサー", "", "champion", null),
    ];

    private static readonly bool[] OffOn = [false, true];

    [TestMethod]
    public void Bouts()
    {
        var apart = FighterTuning.Default with { BrainSway = 0f, BrainBalanceLag = 0f, BrainStanceShare = 1f, BrainRecoveryLoss = 0f, BrainSightLoss = 0f, BrainRighting = 0f, BrainBrace = 0f, BrainSteadySag = 1f };
        var work = Groups.SelectMany(g => OffOn.SelectMany(l => Enumerable.Range(401, 24).Select(seed => (g, l, seed)))).ToList();
        var rows = new ConcurrentBag<Row>();
        Parallel.ForEach(work, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount * 5 / 8) }, w => rows.Add(Run(w.g, w.l, w.l ? FighterTuning.Default : apart, w.seed)));
        Console.WriteLine("| 組 | つなぎ | 切れて倒れた | 意識はあるのに倒れた | はっきりして倒れた | 倒れて過ごした 秒 | 効いて立つ 秒 | 傾き ° | 倒れた 赤:青 | 45 秒で決着 |");
        foreach (var g in Groups)
        {
            foreach (var linked in OffOn)
            {
                var r = rows.Where(x => x.Group == g.Name && x.Linked == linked).ToList();
                var dazed = r.Where(x => x.DazedSeconds > 0f).ToList();
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"| {g.Name} | {(linked ? "既定" : "なし")} | {r.Average(x => x.Out):0.00} | {r.Average(x => x.Unsteady):0.00} | {r.Average(x => x.Clear):0.00} | {r.Average(x => x.DownSeconds):0.0} | {r.Average(x => x.DazedSeconds):0.0} | {(dazed.Count > 0 ? dazed.Average(x => x.DazedLean) : 0f):0.0} | {r.Sum(x => x.RedFalls)}:{r.Sum(x => x.BlueFalls)} | {r.Count(x => x.Ended)}/{r.Count} |"));
            }
        }
    }

    private static Row Run((string Name, string Red, string Blue, MatchRules? Rules) g, bool linked, FighterTuning tuning, int seed)
    {
        var human = g.Red.Length == 0 ? new IntentControl() : null;
        var corners = human is null
            ? CharacterBout.For(CharacterRoster.Get(g.Red), CharacterRoster.Get(g.Blue), seed, referee: g.Rules is null)
            : new BoxingCorners(g.Blue, s => new BoxerBot(BotCatalog.Boxer, s));
        using var game = new BoxingGame(tuning, seed, corners, g.Rules);
        var (red, blue) = (game.Player, game.Cpu);
        var fell = new int[3];
        var side = new int[2];
        var before = new[] { FighterState.Standing, FighterState.Standing };
        var (down, dazed, lean, n, ended) = (0f, 0f, 0f, 0, false);
        for (var i = 0; i < (int)(Seconds / Dt); i++)
        {
            var input = default(BoxingInput);
            if (human is not null)
            {
                var gap = Vector3.Distance(red.HeadPosition with { Y = 0f }, blue.HeadPosition with { Y = 0f });
                var near = gap < 1.25f * red.ArmReach;
                human.Input = new FighterIntent(near ? Vector2.Zero : Vector2.UnitY, Light: false, Heavy: near && i % 60 < 12);
                input = new BoxingInput(human.Read(game.PlayerSense, Dt));
            }

            game.Step(input, Dt);
            if (game.Player != red || game.RoundOver || red.IsDead || blue.IsDead)
            {
                ended = true;
                break;
            }

            for (var k = 0; k < 2; k++)
            {
                var f = k == 0 ? red : blue;
                if (before[k] == FighterState.Standing && f.State != FighterState.Standing)
                {
                    fell[f.Consciousness < tuning.KnockoutConsciousness ? 0 : f.Consciousness < 0.9f ? 1 : 2]++;
                    side[k]++;
                }

                before[k] = f.State;
                if (f.State != FighterState.Standing)
                {
                    down += Dt;
                }
                else if (f.Consciousness is > 0.3f and < 0.75f)
                {
                    dazed += Dt;
                    lean += MathF.Acos(Math.Clamp(Vector3.Transform(Vector3.UnitY, f.TorsoOrientation).Y, -1f, 1f)) * 180f / MathF.PI;
                    n++;
                }
            }
        }

        return new Row(g.Name, linked, fell[0], fell[1], fell[2], down, dazed, n > 0 ? lean / n : 0f, side[0], side[1], ended);
    }
}
