using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Characters;
using MiniRing.Desktop;

namespace MiniRing.Tests;

/// <summary>
/// キーボード（意図操作）で出る技の種類と偏り・押してから始まるまで・当たる率と打たれる率（docs/INTENT_CONTROL.md「技の種類」）。
/// 種ごとに決まった同じキーの並び（<see cref="Keys"/>）を、名簿の選手の試合へ流す。並びは試合の状態を見ないので、版どうしを同じ入力で比べられる
/// （歩きだけは、狙いの間合いを保つように相手を見て決める）。
/// 環境変数: KV_SEEDS（種の数、既定 8）・KV_FIRST（最初の種、既定 1）・KV_SECONDS（1 試合の秒、既定 40）・KV_ONLY（場面の名前をカンマで）・KV_THREADS・KV_OUT（表を書くファイル）。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class KeyboardVarietyProbe
{
    private const float Dt = 1f / 60f;

    /// <summary>場面: 自分の選手・相手・歩いて保つ胸と胸の間合い [腕の長さ] の下と上。</summary>
    private static readonly (string Name, string Self, string Foe, float Near, float Far)[] Scenes =
    [
        ("boxer", "marcus", "dmitri", 1.0f, 1.6f),
        ("karate", "akira", "marcus", 1.0f, 1.7f),
        ("taekwondo", "taeyun", "marcus", 1.0f, 1.7f),
        ("muaythai", "narong", "marcus", 0.95f, 1.6f),
        ("katana", "jin", "konrad", 1.7f, 2.7f),
        ("longsword", "konrad", "jin", 1.7f, 2.7f),
        ("shield", "edgar", "jin", 1.5f, 2.5f),
        ("club", "sean", "jin", 1.5f, 2.6f),
        ("staff", "daichi", "jin", 1.9f, 3.0f),
    ];

    /// <summary>1 つの操作: 始まり・方向（相手基準）・押すキー・押している長さ。</summary>
    private readonly record struct Act(float At, Vector2 Way, char Key, float Hold, bool Step);

    private static List<Act> Keys(int seed, float seconds)
    {
        var random = new Random(seed * 7919);
        var acts = new List<Act>();
        for (var t = 1.2f; t < seconds;)
        {
            var d = random.NextSingle();
            var way = d < 0.4f ? Vector2.Zero : d < 0.6f ? Vector2.UnitY : d < 0.75f ? -Vector2.UnitY : d < 0.875f ? Vector2.UnitX : -Vector2.UnitX;
            var k = random.NextSingle();
            var key = k < 0.38f ? 'J' : k < 0.72f ? 'K' : 'S';
            var hold = key == 'S' ? 0.35f : random.NextSingle() < 0.7f ? 0.06f : 0.25f;
            var step = key != 'S' && random.NextSingle() < 0.1f;
            acts.Add(new Act(t, step ? Vector2.UnitY : way, key, hold, step));
            // 半分は続けて押す（連打・回避からの返し）、半分は一呼吸おく。
            t += hold + (random.NextSingle() < 0.5f ? 0.12f : 0.3f + (0.7f * random.NextSingle()));
        }

        return acts;
    }

    private sealed class Tally
    {
        public readonly Dictionary<string, int> Moves = [];
        public readonly Dictionary<string, int> Defenses = [];
        public readonly Dictionary<(string Press, string Move), int> ByPress = [];
        public readonly Dictionary<string, int> Hits = []; // 技ごとの当たり（当たった時に最後に出していた技）
        public readonly Dictionary<string, int> Leaks = []; // 守りごとの、守り中に打たれた数
        public readonly List<float> Delays = [];
        public int Presses, Lost, Landed, Taken, TakenDefending, Downs, Downed;
        public float Dealt, Received, Seconds;

        public void Add(Tally o)
        {
            foreach (var (k, v) in o.Moves) { Moves[k] = Moves.GetValueOrDefault(k) + v; }
            foreach (var (k, v) in o.Defenses) { Defenses[k] = Defenses.GetValueOrDefault(k) + v; }
            foreach (var (k, v) in o.ByPress) { ByPress[k] = ByPress.GetValueOrDefault(k) + v; }
            foreach (var (k, v) in o.Hits) { Hits[k] = Hits.GetValueOrDefault(k) + v; }
            foreach (var (k, v) in o.Leaks) { Leaks[k] = Leaks.GetValueOrDefault(k) + v; }
            Delays.AddRange(o.Delays);
            Presses += o.Presses; Lost += o.Lost; Landed += o.Landed; Taken += o.Taken; TakenDefending += o.TakenDefending;
            Downs += o.Downs; Downed += o.Downed; Dealt += o.Dealt; Received += o.Received; Seconds += o.Seconds;
        }
    }

    /// <summary>決まったキーの並びと、狙いの間合いを保つ歩き。</summary>
    private sealed class Driver((string Name, string Self, string Foe, float Near, float Far) scene, int seed, float seconds)
    {
        private readonly List<Act> _acts = Keys(seed, seconds);
        private readonly Random _walk = new(seed * 104729);
        private int _next;
        private float _want = scene.Near, _until, _gap;

        public string RangeName => _gap < scene.Near + ((scene.Far - scene.Near) / 3f) ? "近" : _gap < scene.Far - ((scene.Far - scene.Near) / 3f) ? "中" : "遠";

        public FighterIntent At(float t, in FighterSense sense, out Act? acting)
        {
            if (t >= _until)
            {
                _want = float.Lerp(scene.Near, scene.Far, _walk.NextSingle());
                _until = t + 1f + _walk.NextSingle();
            }

            while (_next < _acts.Count && t > _acts[_next].At + _acts[_next].Hold) { _next++; }
            _gap = Vector3.Distance(sense.OpponentChest with { Y = 0f }, sense.Self.Origin with { Y = 0f }) / sense.ArmReach;
            acting = _next < _acts.Count && t >= _acts[_next].At ? _acts[_next] : null;
            return acting is { } act
                ? new FighterIntent(act.Way, act.Key == 'J', act.Key == 'K', act.Key == 'S', Step: act.Step)
                : new FighterIntent(new Vector2(0f, Math.Clamp((_gap - _want) * 4f, -1f, 1f)));
        }
    }

    private static string WayName(Vector2 way) => way.Y > 0f ? "前" : way.Y < 0f ? "後" : way.X > 0f ? "右" : way.X < 0f ? "左" : "無";

    private static Tally Play((string Name, string Self, string Foe, float Near, float Far) scene, int seed, float seconds)
    {
        var corners = new MatchSelection(MatchMode.Single, CharacterRoster.Get(scene.Self), CharacterRoster.Get(scene.Foe)).Corners;
        using var game = new BoxingGame(seed: seed, corners: corners);
        var control = LocalVersusControl.RedControl(corners);
        var driver = new Driver(scene, seed, seconds);
        var tally = new Tally();
        var pending = new List<(float At, string Press)>();
        var (moves, guards, round) = (0, 0, game.Round);
        var lastLanded = -1f;
        var lastTaken = -1f;
        var defendUntil = -1f;
        var held = false;
        for (var i = 0; i * Dt < seconds && !game.MatchOver; i++)
        {
            var t = i * Dt;
            if (game.Round != round)
            {
                round = game.Round;
                control = LocalVersusControl.RedControl(corners);
                (moves, guards) = (0, 0);
                pending.Clear();
            }

            var sense = game.PlayerSense;
            var intent = driver.At(t, sense, out var acting);
            if (acting is { } act && !held && act.Key != 'S' && sense.OpponentAlive && !MiniRing.Bots.GroundStrike.Applies(sense)) // 倒れた相手への攻めは数えない
            {
                tally.Presses++;
                pending.Add((t, $"{act.Key}{(act.Step ? "+L" : "")} {WayName(act.Way)} {driver.RangeName}"));
            }

            held = acting is not null;
            game.Step(new BoxingInput(control.Read(intent, sense, Dt)), Dt);
            tally.Seconds += Dt;
            for (; moves < control.StartedMoves.Count; moves++)
            {
                var name = control.StartedMoves[moves];
                tally.Moves[name] = tally.Moves.GetValueOrDefault(name) + 1;
                if (pending.Count > 0)
                {
                    tally.Delays.Add(t - pending[0].At);
                    var key = (pending[0].Press, name);
                    tally.ByPress[key] = tally.ByPress.GetValueOrDefault(key) + 1;
                    pending.RemoveAt(0);
                }
            }

            for (; guards < control.StartedDefenses.Count; guards++)
            {
                var name = control.StartedDefenses[guards].ToString();
                tally.Defenses[name] = tally.Defenses.GetValueOrDefault(name) + 1;
                var key = ($"S {WayName((acting?.Way ?? Vector2.Zero))}", name);
                tally.ByPress[key] = tally.ByPress.GetValueOrDefault(key) + 1;
                defendUntil = t + 0.7f;
            }

            tally.Lost += pending.RemoveAll(p => t - p.At > 1.2f);

            // 当たり: 0.25 秒の内の続きは 1 打と数える（刃は 1 振りで何度も触れる）。
            var given = 0f;
            var got = 0f;
            foreach (var h in game.RecentHits)
            {
                if (h.Attacker == game.Player && h.Victim == game.Cpu) { given += h.Damage; }
                else if (h.Victim == game.Player) { got += h.Damage; }
            }

            foreach (var h in game.WeaponHits)
            {
                if (h.Attacker == game.Player && h.Victim == game.Cpu) { given += h.Damage; }
                else if (h.Victim == game.Player && h.Attacker == game.Cpu) { got += h.Damage; }
            }

            tally.Dealt += given;
            tally.Received += got;
            if (given > 0.5f)
            {
                if (t - lastLanded > 0.25f)
                {
                    tally.Landed++;
                    if (moves > 0) { tally.Hits[control.StartedMoves[moves - 1]] = tally.Hits.GetValueOrDefault(control.StartedMoves[moves - 1]) + 1; }
                }

                lastLanded = t;
            }

            if (got > 0.5f)
            {
                if (t - lastTaken > 0.25f)
                {
                    tally.Taken++;
                    if (t < defendUntil)
                    {
                        tally.TakenDefending++;
                        var guard = control.StartedDefenses[guards - 1].ToString();
                        tally.Leaks[guard] = tally.Leaks.GetValueOrDefault(guard) + 1;
                    }

                }

                lastTaken = t;
            }
        }

        return tally;
    }

    private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), CultureInfo.InvariantCulture, out var v) ? v : fallback;

    private static (int Kinds, float Effective, float Top) Spread(Dictionary<string, int> counts)
    {
        var total = (float)counts.Values.Sum();
        if (total <= 0f) { return (0, 0f, 0f); }
        var entropy = -counts.Values.Sum(c => c / total * MathF.Log(c / total));
        return (counts.Count(p => p.Value / total >= 0.02f), MathF.Exp(entropy), counts.Values.Max() / total);
    }

    /// <summary>KV_VIDEO（出力のフォルダ）を渡したときだけ、同じ入力の並びの試合を撮る（KV_ONLY の場面・種 KV_FIRST・KV_SECONDS 秒）。出した技の時刻は同じ名前の .txt に書く。</summary>
    [TestMethod]
    [DoNotParallelize]
    public void Film()
    {
        if (Environment.GetEnvironmentVariable("KV_VIDEO") is not { Length: > 0 } folder)
        {
            return;
        }

        Directory.CreateDirectory(folder);
        var only = Environment.GetEnvironmentVariable("KV_ONLY")?.Split(',');
        var seed = Env("KV_FIRST", 1);
        var seconds = (float)Env("KV_SECONDS", 20);
        foreach (var scene in Scenes.Where(s => only is null || only.Contains(s.Name)))
        {
            var corners = new MatchSelection(MatchMode.Single, CharacterRoster.Get(scene.Self), CharacterRoster.Get(scene.Foe)).Corners;
            var standing = Env("KV_STAND", 0) != 0; // 相手は構えて立つだけ（技の形を隠さずに見る）
            if (standing) { corners = corners with { Cpu = _ => new StandGuard() }; }
            var driver = new Driver(scene, seed, seconds);
            var lines = new List<string>();
            var time = 0f;
            var output = Path.Combine(folder, $"{scene.Name}-{seed}{(standing ? "-stand" : "")}.mp4");
            new MiniRing.Arena.VideoMaker(960, 540, 30, faceCam: FaceCam.Default, speed: 1f, cameraScale: 0.8f, focusRed: standing).Make(
                MiniRing.Bots.Contender.Named("champion"), MiniRing.Bots.Contender.Named("champion"), seed, seconds, output, Console.Out, intentScript: new IntentScript([]),
                redCharacter: CharacterRoster.Get(scene.Self), blueCharacter: CharacterRoster.Get(scene.Foe),
                editCorners: _ => corners, intentControl: () =>
                {
                    var control = LocalVersusControl.RedControl(corners);
                    var (moves, guards) = (0, 0);
                    var shown = "";
                    return new MiniRing.Arena.IntentPlayer((_, sense, dt) =>
                    {
                        var used = driver.At(time, sense, out var _);
                        var command = control.Read(used, sense, dt);
                        if (moves < control.StartedMoves.Count) { shown = control.StartedMoves[^1]; }
                        if (guards < control.StartedDefenses.Count) { shown = control.StartedDefenses[^1].ToString(); }
                        for (; moves < control.StartedMoves.Count; moves++) { lines.Add(string.Create(CultureInfo.InvariantCulture, $"{time:0.00} {control.StartedMoves[moves]}")); }
                        for (; guards < control.StartedDefenses.Count; guards++) { lines.Add(string.Create(CultureInfo.InvariantCulture, $"{time:0.00} [{control.StartedDefenses[guards]}]")); }
                        time += dt;
                        return (used, command);
                    }, () => shown);
                });
            File.WriteAllLines(Path.ChangeExtension(output, ".txt"), lines);
        }
    }

    [TestMethod]
    public void Count()
    {
        var only = Environment.GetEnvironmentVariable("KV_ONLY")?.Split(',');
        var scenes = Scenes.Where(s => only is null || only.Contains(s.Name)).ToArray();
        var first = Env("KV_FIRST", 1);
        var seeds = Enumerable.Range(first, Env("KV_SEEDS", 8)).ToArray();
        var seconds = (float)Env("KV_SECONDS", 40);
        var results = new ConcurrentDictionary<(string, int), Tally>();
        Parallel.ForEach(scenes.SelectMany(s => seeds.Select(seed => (Scene: s, Seed: seed))),
            new ParallelOptions { MaxDegreeOfParallelism = Env("KV_THREADS", Environment.ProcessorCount) },
            job => results[(job.Scene.Name, job.Seed)] = Play(job.Scene, job.Seed, seconds));

        var text = new StringBuilder().Append(CultureInfo.InvariantCulture, $"# 種 {first}..{first + seeds.Length - 1}、{seconds:0} 秒ずつ\n\n");
        text.Append("| 場面 | 攻めの数 | 種類（2 % 以上） | 実効の種類 | 最多の割合 | 守りの数 | 種類 | 実効の種類 | 始まるまで 中央/p90 [s] | 消えた押し | 当たり/攻め | 与えた/分 | 打たれた/分 | 受けた/分 | 守り中に打たれた/守り |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|\n");
        var detail = new StringBuilder();
        foreach (var scene in scenes)
        {
            var sum = new Tally();
            foreach (var seed in seeds) { sum.Add(results[(scene.Name, seed)]); }
            var attacks = sum.Moves.Values.Sum();
            var guards = sum.Defenses.Values.Sum();
            var (kinds, effective, top) = Spread(sum.Moves);
            var (guardKinds, guardEffective, _) = Spread(sum.Defenses);
            sum.Delays.Sort();
            float Delay(float share) => sum.Delays.Count == 0 ? 0f : sum.Delays[(int)(share * (sum.Delays.Count - 1))];
            var minutes = sum.Seconds / 60f;
            text.Append(CultureInfo.InvariantCulture, $"| {scene.Name} | {attacks} | {kinds} | {effective:0.0} | {top:P0} | {guards} | {guardKinds} | {guardEffective:0.0} | {Delay(0.5f):0.00}/{Delay(0.9f):0.00} | {sum.Lost / (float)Math.Max(1, sum.Presses):P0} | {sum.Landed / (float)Math.Max(1, attacks):0.00} | {sum.Dealt / minutes:0} | {sum.Taken / minutes:0.0} | {sum.Received / minutes:0} | {sum.TakenDefending / (float)Math.Max(1, guards):0.00} |\n");
            detail.Append(CultureInfo.InvariantCulture, $"\n## {scene.Name}（{scene.Self} 対 {scene.Foe}）\n\n攻め（当たった割合）: {List(sum.Moves, sum.Hits)}\n\n守り（打たれた割合）: {List(sum.Defenses, sum.Leaks)}\n\n| 押したキー 方向 間合い | 出た技 |\n|---|---|\n");
            foreach (var group in sum.ByPress.GroupBy(p => p.Key.Press).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                detail.Append(CultureInfo.InvariantCulture, $"| {group.Key} | {string.Join("、", group.OrderByDescending(p => p.Value).ThenBy(p => p.Key.Move, StringComparer.Ordinal).Select(p => $"{p.Key.Move} {p.Value}"))} |\n");
            }
        }

        text.Append(detail);
        Console.WriteLine(text);
        if (Environment.GetEnvironmentVariable("KV_OUT") is { Length: > 0 } path)
        {
            File.WriteAllText(path, text.ToString());
        }
    }

    private static string List(Dictionary<string, int> counts, Dictionary<string, int> of) =>
        string.Join("、", counts.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key} {p.Value}（{of.GetValueOrDefault(p.Key) / (float)p.Value:P0}）"));
}
