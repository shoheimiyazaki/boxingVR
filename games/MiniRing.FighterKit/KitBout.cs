using System.Text.Json.Nodes;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Diagnostics;

namespace MiniRing.FighterKit;

/// <summary>片方のコーナーの数え（1 試合）。技ごとの数はボットが数えた物（<see cref="BotStats"/>。武器のボットは数えないので空）。</summary>
internal sealed class CornerTally
{
    public string Id { get; init; } = "";

    public int RoundsWon { get; set; }

    public int Hits { get; set; }

    public float Damage { get; set; }

    public int Knockdowns { get; set; }

    public int BonesBroken { get; set; }

    public int Severs { get; set; }

    /// <summary>自分の握った武器が自分の体を打った回数と、そのとき削れた自分のセルの数（<see cref="BoxingGame.SelfWeaponHits"/>）。</summary>
    public int SelfHits { get; set; }

    public int SelfCells { get; set; }

    public float SelfDamage { get; set; }

    /// <summary>倒れていた時間 [s]（立っていない間）。</summary>
    public float DownSeconds { get; set; }

    public bool Dead { get; set; }

    public SortedDictionary<string, float> DamageByZone { get; } = new(StringComparer.Ordinal);

    public SortedDictionary<string, TechniqueCount> Techniques { get; } = new(StringComparer.Ordinal);

    public JsonObject ToJson()
    {
        var techniques = new JsonObject();
        var zones = new JsonObject();
        foreach (var (zone, damage) in DamageByZone) { zones[zone] = Round(damage); }
        foreach (var (name, c) in Techniques)
        {
            techniques[name] = new JsonObject { ["thrown"] = c.Thrown, ["landed"] = c.Landed, ["damage"] = Round(c.Damage) };
        }

        return new JsonObject
        {
            ["id"] = Id,
            ["roundsWon"] = RoundsWon,
            ["hits"] = Hits,
            ["damage"] = Round(Damage),
            ["knockdowns"] = Knockdowns,
            ["bonesBroken"] = BonesBroken,
            ["severs"] = Severs,
            ["selfWeaponHits"] = SelfHits,
            ["selfWeaponCells"] = SelfCells,
            ["selfWeaponDamage"] = Round(SelfDamage),
            ["downSeconds"] = Round(DownSeconds),
            ["dead"] = Dead,
            ["damageTakenByZone"] = zones,
            ["techniques"] = techniques,
        };
    }

    internal static double Round(float v) => Math.Round(v, 3);
}

/// <summary>1 試合の結果（同じ種・同じパッケージ・同じ版なら同じ: <see cref="Checksum"/> と <see cref="Trail"/> で確かめる）。</summary>
internal sealed record BoutSummary(CornerTally Red, CornerTally Blue, int Seed, float Seconds, int Winner, ulong Checksum, string Trail)
{
    public string WinnerId => Winner > 0 ? Red.Id : Winner < 0 ? Blue.Id : "draw";

    public JsonObject ToJson() => new()
    {
        ["red"] = Red.ToJson(),
        ["blue"] = Blue.ToJson(),
        ["seed"] = Seed,
        ["seconds"] = Seconds,
        ["winner"] = WinnerId,
        ["checksum"] = Checksum.ToString("x16", System.Globalization.CultureInfo.InvariantCulture),
        ["trail"] = Trail,
    };
}

/// <summary>
/// ファイターキットの試合: 名簿のリーグと同じ組み立て（<see cref="CharacterBout.For"/>）で、描かずに回して数える。試合は変えない（読むだけ）。
/// 刻みは名簿のリーグと同じ 1/60 s（物理は中で 240 Hz の固定ステップ）。
/// </summary>
internal static class KitBout
{
    public const float StepDt = 1f / 60f;

    /// <summary>チェックサムを道筋（<see cref="BoutSummary.Trail"/>）に入れる間隔 [歩]（記録と同じ 60 歩 = 1 秒）。</summary>
    private const int TrailInterval = 60;

    /// <summary>
    /// 試合を 1 本回す。調べ道具の口（どれも読むだけにすること）: <paramref name="onStart"/> は作った直後に 1 回、<paramref name="beforeStep"/> は毎歩の前、
    /// <paramref name="observe"/> は毎歩の終わりに試合の時刻つきで呼ぶ。
    /// 記録の口: <paramref name="replay"/> があれば試合を記録（.mrrep）として書く。記録は解決済みの値（体・顔・スタイル）を持つので、パッケージが無くても再生できる。
    /// </summary>
    public static BoutSummary Run(FighterCharacter red, FighterCharacter blue, int seed, float seconds,
        Action<BoxingGame, float>? observe = null, Action<BoxingGame, float>? beforeStep = null, Action<BoxingGame>? onStart = null, Stream? replay = null)
    {
        var corners = CharacterBout.For(red, blue, seed);
        using var game = new BoxingGame(seed: seed, corners: corners);
        using var recorder = replay is null ? null : new Replay.ReplayRecorder(replay, game, "vgv-fighter");
        onStart?.Invoke(game);
        return Count(game, red.Id, blue.Id, seed, seconds, observe, beforeStep, recorder);
    }

    /// <summary>立つドリル: 両者とも抵抗しない入力元（<see cref="PassiveControl"/>: 立って相手を向き、腕を下ろす）で、体と握る物はそのまま。</summary>
    public static BoutSummary Stand(FighterCharacter fighter, FighterCharacter opponent, int seed, float seconds)
    {
        var corners = CharacterBout.For(fighter, opponent, seed) with
        {
            Player = _ => new PassiveControl(),
            Cpu = _ => new PassiveControl(),
            RedBotStyle = null,
            RedControlStyle = null,
            CpuControlStyle = null,
            UseWeaponBots = false,
            PlayerScript = null, // 入力元を差し替えたので、キャラの脳（mind/*.luau）も使わない
            CpuScript = null,
        };
        using var game = new BoxingGame(seed: seed, corners: corners);
        return Count(game, fighter.Id, opponent.Id, seed, seconds, null, null);
    }

    public static BoutSummary Spar(FighterCharacter red, FighterCharacter blue, int seed, float seconds, DummyMode? dummy)
    {
        var corners = CharacterBout.For(red, blue, seed);
        if (dummy is { } mode)
        {
            // 青の武器を外し、赤の操作元は通常のキャラ解決を維持する。
            corners = corners with { Cpu = _ => new DummyControl(mode), CpuWeapon = null,
                CpuControlStyle = null, CpuScript = null };
        }
        using var game = new BoxingGame(seed: seed, corners: corners);
        return Count(game, red.Id, dummy is null ? blue.Id : $"dummy:{dummy.Value.ToString().ToLowerInvariant()}", seed, seconds, null, null);
    }

    private static BoutSummary Count(BoxingGame game, string redId, string blueId, int seed, float seconds, Action<BoxingGame, float>? observe, Action<BoxingGame, float>? beforeStep,
        Replay.ReplayRecorder? recorder = null)
    {
        var red = new CornerTally { Id = redId };
        var blue = new CornerTally { Id = blueId };
        var controls = new List<(bool Red, IFighterControl Control)>();
        var trail = new System.Text.StringBuilder();
        var redDown = false;
        var blueDown = false;
        var round = game.Round;
        var steps = (int)MathF.Ceiling(seconds / StepDt);
        for (var i = 0; i < steps; i++)
        {
            McpExecution.Check();
            if (i % 60 == 0) { McpExecution.Report($"試合 {i / 60}/{seconds:0} 秒 / Bout"); }
            beforeStep?.Invoke(game, (i + 1) * StepDt);
            if (recorder is null) { game.Step(default, StepDt); } else { recorder.Step(game, default, StepDt); }
            observe?.Invoke(game, (i + 1) * StepDt);
            Remember(controls, true, game.PlayerControl);
            Remember(controls, false, game.CpuControl);
            foreach (var hit in game.RecentHits.Where(h => game.BetweenFighters(h.Attacker, h.Victim)))
            {
                Add(hit.Attacker == game.Player ? red : blue, hit.Damage);
                AddZone(hit.Victim == game.Player ? red : blue, hit.Zone, hit.Damage);
            }

            foreach (var hit in game.WeaponHits.Where(h => game.BetweenFighters(h.Attacker, h.Victim)))
            {
                Add(hit.Attacker == game.Player ? red : blue, hit.Damage);
                AddZone(hit.Victim == game.Player ? red : blue, hit.Zone, hit.Damage);
            }

            foreach (var own in game.SelfWeaponHits)
            {
                var side = own.Attacker == game.Player ? red : blue;
                side.SelfHits++;
                side.SelfCells += own.Cells;
                side.SelfDamage += own.Damage;
            }

            foreach (var broken in game.BrokenBones)
            {
                (broken.Victim == game.Player ? blue : red).BonesBroken++;
            }

            foreach (var sever in game.RecentSevers)
            {
                if (sever.Victim is not null)
                {
                    (sever.Victim == game.Player ? blue : red).Severs++;
                }
            }

            if (game.Round != round)
            {
                round = game.Round;
                redDown = blueDown = false;
            }

            var redNow = game.Player.IsKnockedDown;
            var blueNow = game.Cpu.IsKnockedDown;
            red.Knockdowns += !blueDown && blueNow ? 1 : 0;
            blue.Knockdowns += !redDown && redNow ? 1 : 0;
            redDown = redNow;
            blueDown = blueNow;
            red.DownSeconds += game.Player.State == FighterState.Standing ? 0f : StepDt;
            blue.DownSeconds += game.Cpu.State == FighterState.Standing ? 0f : StepDt;
            red.Dead |= game.Player.IsDead;
            blue.Dead |= game.Cpu.IsDead;
            if ((i + 1) % TrailInterval == 0)
            {
                trail.Append(game.StateChecksum().ToString("x16", System.Globalization.CultureInfo.InvariantCulture)[..4]);
            }
        }

        red.RoundsWon = game.PlayerWins;
        blue.RoundsWon = game.CpuWins;
        foreach (var (isRed, control) in controls)
        {
            if (BotTraceReport.BotOf(control) is { } bot)
            {
                Merge(isRed ? red : blue, bot.Stats, bot.Style.Punches);
            }
        }

        var spec = new BoutSpec(Contender.Named(BotCatalog.Legacy), Contender.Named(BotCatalog.Legacy), seed, seconds);
        var result = new BoutResult(spec, new CornerResult(red.RoundsWon, red.Damage, red.Hits, 0, red.Knockdowns, new BotStats()),
            new CornerResult(blue.RoundsWon, blue.Damage, blue.Hits, 0, blue.Knockdowns, new BotStats()));
        return new BoutSummary(red, blue, seed, steps * StepDt, result.Winner, game.StateChecksum(), trail.ToString());
    }

    private static void Remember(List<(bool Red, IFighterControl Control)> controls, bool red, IFighterControl? control)
    {
        if (control is not null && !controls.Any(c => ReferenceEquals(c.Control, control)))
        {
            controls.Add((red, control));
        }
    }

    private static void Add(CornerTally attacker, float damage)
    {
        attacker.Hits++;
        attacker.Damage += damage;
    }

    private static void AddZone(CornerTally victim, HitZone zone, float damage)
    {
        var key = zone.ToString();
        victim.DamageByZone[key] = victim.DamageByZone.GetValueOrDefault(key) + damage;
    }

    private static void Merge(CornerTally tally, BotStats stats, PunchBook punches)
    {
        foreach (var (technique, c) in stats.Techniques)
        {
            var name = punches.NameOf(technique);
            var before = tally.Techniques.GetValueOrDefault(name);
            tally.Techniques[name] = new TechniqueCount(before.Thrown + c.Thrown, before.Landed + c.Landed, before.Damage + c.Damage);
        }
    }
}
