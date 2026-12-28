using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using MiniRing.Bots;

namespace MiniRing.Arena;

/// <summary>
/// 技 1 回ごとの収支（<c>rosterleague --techs file.tsv</c>）: 剣士が技を始めてから、次の自分の技を始めるか <see cref="Window"/> 秒たつまでに、与えた点と受けた点
/// （<see cref="RosterLeague.Tally"/> と同じ重み: ダメージ ＋ 骨折 ＋ 切断。ダウンは別の欄）を 1 行ずつ書く。技は教育の重みで引かれるので、技どうしの比べは無作為の割り付けに近い
/// （間合いで選ぶ所だけは条件つき。距離の欄で分けて読む）。読むだけで、試合は変えない。
/// </summary>
internal sealed class TechLedger
{
    /// <summary>1 つの技に数える時間の上限 [s]（踏み込み・3 連の振り・戻しが収まる長さ）。</summary>
    private const float Window = 2.5f;

    public const string Header = "seed\tme\topp\tside\tt\ttech\tdist\trange\tlunge\tlead\tfoe\tdealt\ttaken\thead\tdown\tdowned\tsecs";

    private readonly ConcurrentBag<string> _rows = [];

    /// <summary>1 試合の観察役（試合ごとに 1 つ作る。<see cref="RosterLeague.RunBout"/> の observe に渡す）。</summary>
    public Action<BoxingGame, int> Watch(string red, string blue, int seed, int steps, float dt)
    {
        var sides = new[] { new Side(red, blue, seed, "red"), new Side(blue, red, seed, "blue") };
        return (game, step) =>
        {
            var now = step * dt;
            var fighters = new[] { game.Player, game.Cpu };
            for (var i = 0; i < 2; i++)
            {
                var (me, foe, own) = (fighters[i], fighters[1 - i], sides[i]);
                var bot = BotOf(i == 0 ? game.PlayerControl : game.CpuControl);
                // 先に、この歩の打ちを今の技へ数える（新しい技がこの歩で始まっても、この歩の当たりは前の技の物）。
                own.Dealt += Points(game, me, foe, out var head);
                own.Head += head;
                own.Taken += Points(game, foe, me, out _);
                own.Down += foe.IsKnockedDown && !own.FoeDown ? 1 : 0;
                own.Downed += me.IsKnockedDown && !own.MeDown ? 1 : 0;
                (own.FoeDown, own.MeDown) = (foe.IsKnockedDown, me.IsKnockedDown);
                var started = bot is not null && ReferenceEquals(bot, own.Bot) && bot.Used.Count > own.Seen;
                if (own.Tech is not null && (started || now - own.Start >= Window || step == steps - 1))
                {
                    _rows.Add(own.Row(now));
                    own.Tech = null;
                }

                if (started)
                {
                    own.Begin(bot!, now, PhaseOf(BotOf(i == 0 ? game.CpuControl : game.PlayerControl)));
                }

                (own.Bot, own.Seen) = (bot, bot?.Used.Count ?? 0);
            }
        };
    }

    public string ToTsv() => new StringBuilder(Header).Append('\n').AppendJoin('\n', _rows.Order(StringComparer.Ordinal)).Append('\n').ToString();

    /// <summary>剣士のボット（倒れた相手を攻める層・武器を落とした時の層の中にいる）。</summary>
    internal static SwordsmanBot? BotOf(IFighterControl? control) => control switch
    {
        GroundStriker ground => BotOf(ground.Inner),
        DisarmedFallback fallback => BotOf(fallback.Armed),
        _ => control as SwordsmanBot,
    };

    /// <summary>技を始めた瞬間の相手: 型を出していなければ構え、出していれば最初の 0.5 秒か、その後か。</summary>
    private static string PhaseOf(SwordsmanBot? foe) => foe is null ? "-" : foe.CueNow is not { } cue ? "idle" : cue.Time < 0.5f ? "early" : "late";

    private static float Points(BoxingGame game, Fighter attacker, Fighter victim, out float head)
    {
        var sum = 0f;
        head = 0f;
        foreach (var hit in game.RecentHits)
        {
            sum += hit.Attacker == attacker ? hit.Damage : 0f;
        }

        foreach (var hit in game.WeaponHits)
        {
            sum += hit.Attacker == attacker ? hit.Damage : 0f;
            head += hit.Attacker == attacker && hit.Part == BodyPartKind.Head ? hit.Damage : 0f;
        }

        sum += RosterLeague.BreakPoints * game.BrokenBones.Count(b => b.Victim == victim);
        return sum + (RosterLeague.SeverPoints * game.RecentSevers.Count(s => s.Victim == victim));
    }

    private sealed class Side(string me, string opponent, int seed, string color)
    {
        private float _distance, _range, _lead;
        private string _foe = "-";
        private int _index;

        public SwordsmanBot? Bot { get; set; }
        public int Seen { get; set; }
        public string? Tech { get; set; }
        public float Start { get; private set; }
        public float Dealt { get; set; }
        public float Taken { get; set; }
        public float Head { get; set; }
        public int Down { get; set; }
        public int Downed { get; set; }
        public bool FoeDown { get; set; }
        public bool MeDown { get; set; }

        public void Begin(SwordsmanBot bot, float now, string foe)
        {
            (Tech, Start, _distance, _range, _lead, _foe) = (bot.Used[^1], now, bot.UsedAt[^1], bot.UsedRange[^1], bot.UsedLead[^1], foe);
            _index = bot.Used.Count - 1;
            (Dealt, Taken, Head, Down, Downed) = (0f, 0f, 0f, 0, 0);
        }

        public string Row(float now) => string.Create(CultureInfo.InvariantCulture,
            $"{seed}\t{me}\t{opponent}\t{color}\t{Start:0.00}\t{Tech}\t{_distance:0.00}\t{_range:0.00}\t{(Bot is { } b && b.UsedLunge.Count > _index ? b.UsedLunge[_index] : 0f):0.00}\t{(float.IsFinite(_lead) ? _lead : 99f):0.00}\t{_foe}\t{Dealt:0.0}\t{Taken:0.0}\t{Head:0.0}\t{Down}\t{Downed}\t{now - Start:0.00}");
    }
}
