using System.Text.Json;

namespace MiniRing.Commentary;

/// <summary>
/// 中継の出来事 1 つ（<c>MiniRing.Audio.Broadcast</c> の記録、<c>*.events.json</c> の <c>events</c> の 1 行と同じ）。
/// </summary>
/// <param name="T">映像の秒。</param>
/// <param name="For">伝える相手: <c>実況</c>（画面で見えること）か <c>解説</c>（体の中・狙い）。</param>
/// <param name="Type">種類（<c>hit</c>・<c>knockdown</c>・<c>round_start</c>…）。</param>
/// <param name="Who">誰の出来事か（呼び名。無ければ空）。</param>
/// <param name="Text">記録の文。</param>
/// <param name="Prefight">試合の前の番組の場面。</param>
public sealed record BroadcastEvent(float T, string For, string Type, string Who, string Text, bool Prefight);

/// <summary>
/// 実況の状態を作る元: 両者の呼び名・出来事・生の記録。実行時は <c>Broadcast</c> と <see cref="CommentaryTelemetry"/> から、
/// 学習のデータは書き出したファイル（<c>bN.events.json</c>・<c>bN.telemetry.json</c>）から作る。どちらも同じ <see cref="CommentaryState.At"/> を通る
/// （実行時に作れない情報で学習しない: docs/plans/OFFLINE_COMMENTARY_PLAN.md §3.1）。
/// </summary>
public sealed record CommentarySource(string Red, string Blue, IReadOnlyList<BroadcastEvent> Events, TelemetryLog Telemetry)
{
    /// <summary>書き出した出来事（<c>*.events.json</c>）と生の記録（<c>*.telemetry.json</c>）から読む。</summary>
    public static CommentarySource Read(string eventsPath, string telemetryPath)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(eventsPath));
        var root = doc.RootElement;
        var events = root.GetProperty("events").EnumerateArray().Select(e => new BroadcastEvent(
            e.GetProperty("t").GetSingle(),
            e.GetProperty("for").GetString() ?? "",
            e.GetProperty("type").GetString() ?? "",
            e.TryGetProperty("who", out var who) ? who.GetString() ?? "" : "",
            e.TryGetProperty("text", out var text) ? text.GetString() ?? "" : "",
            e.TryGetProperty("prefight", out var pre) && pre.ValueKind == JsonValueKind.True)).ToList();
        return new CommentarySource(root.GetProperty("red").GetString() ?? "", root.GetProperty("blue").GetString() ?? "", events, CommentaryTelemetry.Read(telemetryPath));
    }

    /// <summary>呼び名からコーナー（<c>red</c>・<c>blue</c>。どちらでもなければ空）。</summary>
    public string CornerOf(string name) => name == Red ? "red" : name == Blue ? "blue" : "";
}

/// <summary>席（実況・解説）に見えた出来事。選手は呼び名でなくコーナーで持つ（名前は空欄にして学ぶ）。当たりの文は持たない（中身は <see cref="StateHit"/>）。</summary>
public sealed record StateEvent(float T, string Type, string Corner, string For, string? Text, bool Prefight);

/// <summary>席に見えた当たり 1 つ。実況には外から見えること（速さ・削れた外側）だけで、運動量・エネルギー・打たれた側のスタミナと意識・臓器は解説だけ（null。スタミナは姿勢で両方の席に見える）。</summary>
public sealed record StateHit(
    float T, string Attacker, string? Technique, string Limb, string Victim, string Region, string Zone, float Speed, float? Momentum, float? Energy,
    IReadOnlyDictionary<string, int> Carved, float? VictimStamina, float? VictimConsciousness, IReadOnlyDictionary<string, float>? Bruise);

/// <summary>席に見えた骨折・切断。</summary>
public sealed record StateBreak(float T, string Kind, string Corner, string Part);

/// <summary>1 人の今の様子: 今の姿勢と 1 秒前の姿勢（動きは 2 つの差）、これまでに失った所。実況には意識を見せない（Now・SecondAgo の Consciousness は <see cref="CommentaryState.HiddenConsciousness"/>）。</summary>
public sealed record StateFighter(TelemetryPose? Now, TelemetryPose? SecondAgo, IReadOnlyDictionary<string, int> Lost);

/// <summary>
/// ある瞬間に、ある席（実況 <c>announcer</c>・解説 <c>commentator</c>）に見えている試合の様子（事実だけ。文にしない: docs/LLM_CONTENT.md §2）。
/// 実行時の実況の入力で、LLM の中継の呼び出しと組にして学習のデータにする。LLM の中継（tools/tvshow/prospective/run.js、画像なし <c>--vision state</c>）が
/// 席に渡す情報と同じ範囲: 前に聞いてから今までの出来事・当たり・骨折と切断、試合の段階、倒れている選手、直近 3 秒の打撃の数、直近 1 秒の動き、失った所。
/// </summary>
/// <param name="T">映像の秒。</param>
/// <param name="Seat">席。</param>
/// <param name="Since">前にこの席に聞いた時刻（この時刻より後の出来事が新しい）。初めては −1。</param>
/// <param name="Phase"><c>prefight</c>・<c>round</c>・<c>break</c>・<c>after</c>。</param>
/// <param name="Round">いまのラウンド（試合の前は 0）。</param>
/// <param name="Down">倒れている選手のコーナー。</param>
/// <param name="HitsLast3s">直近 3 秒の打撃の数（実況の出来事に上がったもの）。</param>
/// <param name="Events">前に聞いてから今までに席に見えた出来事。</param>
/// <param name="Hits">前に聞いてから今までの当たり。</param>
/// <param name="Breaks">前に聞いてから今までの骨折・切断。</param>
/// <param name="Red">赤コーナーの今の様子。</param>
/// <param name="Blue">青コーナーの今の様子。</param>
public sealed partial record CommentaryState(
    float T, string Seat, float Since, string Phase, int Round, IReadOnlyList<string> Down, int HitsLast3s,
    IReadOnlyList<StateEvent> Events, IReadOnlyList<StateHit> Hits, IReadOnlyList<StateBreak> Breaks, StateFighter Red, StateFighter Blue)
{
    /// <summary>実況の席。</summary>
    public const string Announcer = "announcer";

    /// <summary>解説の席。</summary>
    public const string Commentator = "commentator";

    private const float Eps = 1e-6f;

    /// <summary>直近の打撃を数える窓 [s]（LLM の中継の「直近 3 秒の打撃」と同じ）。</summary>
    private const float RecentHitsSeconds = 3f;

    /// <summary>動きを見る窓 [s]（LLM の中継の「直近 1 秒の動き」と同じ）。</summary>
    private const float MotionSeconds = 1f;

    /// <summary>実況には見せない体の中の材質（外から見えない）。</summary>
    private static readonly string[] Organs = ["脳", "心臓", "肺", "肝臓", "腸"];

    /// <summary>
    /// 体の中を一文で言い切った解釈（効いている・膝が落ちやすい）。生の記録（意識・スタミナ・臓器）があるので渡さない（docs/LLM_CONTENT.md §2。
    /// LLM の中継 run.js の <c>interpreted</c> と同じ）。解説のダウンの文（倒れた理由の解釈）も同じ。
    /// </summary>
    private static readonly string[] InterpretedTypes = ["condition", "body_hurt", "effect", "knockdown"];

    private static bool Interpreted(BroadcastEvent e) => e.For == MiniRing.Audio.Broadcast.Analyst && InterpretedTypes.Contains(e.Type);

    /// <summary>出来事の文の強さの形容（決まり文句の形。言葉にするのは話し手に任せる。run.js の <c>STRENGTH</c> と同じ）。</summary>
    [System.Text.RegularExpressions.GeneratedRegex("(強烈な|重い|いい)(?=左|右|蹴り|肘|ひじ|膝|一撃|拳)")]
    private static partial System.Text.RegularExpressions.Regex StrengthWords();

    private static readonly string[] PhaseEvents = ["round_start", "round_end", "ko", "decision", "result"];

    private static readonly string[] Corners = ["red", "blue"];

    /// <summary>
    /// 時刻 <paramref name="t"/> に席 <paramref name="seat"/> に見えている様子。<paramref name="since"/> より後の出来事を新しい出来事として持つ。
    /// 未来（<paramref name="t"/> より後）は入れない。
    /// </summary>
    public static CommentaryState At(CommentarySource source, float t, float since, string seat)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (seat is not (Announcer or Commentator))
        {
            throw new ArgumentException($"席は {Announcer} か {Commentator}: {seat}", nameof(seat));
        }

        var analyst = seat == Commentator;
        bool Sees(BroadcastEvent e) => analyst || e.For == MiniRing.Audio.Broadcast.Announcer;
        var past = source.Events.Where(e => e.T <= t + Eps).ToList();
        var shown = past.Where(e => e.For == MiniRing.Audio.Broadcast.Announcer).ToList(); // 段階・倒れた選手は画面で見えること（両方の席で同じ）

        var phaseEvent = shown.LastOrDefault(e => PhaseEvents.Contains(e.Type));
        var phase = phaseEvent is null ? "prefight" : phaseEvent.Type switch { "round_start" => "round", "round_end" => "break", _ => "after" };
        var round = shown.Count(e => e.Type == "round_start");
        var down = Corners.Where(corner =>
            shown.LastOrDefault(e => e.Type is "knockdown" or "get_up" && source.CornerOf(e.Who) == corner)?.Type == "knockdown").ToList();
        var hits3 = shown.Count(e => e.Type is "hit" or "weapon_hit" && e.T > t - RecentHitsSeconds);

        var events = past.Where(e => e.T > since + Eps && Sees(e) && !Interpreted(e))
            .Select(e => new StateEvent(e.T, e.Type, source.CornerOf(e.Who), e.For, e.Type is "hit" or "weapon_hit" ? null : StrengthWords().Replace(e.Text, ""), e.Prefight)).ToList();
        var tele = source.Telemetry;
        var hits = tele.Hits.Where(h => h.T > since + Eps && h.T <= t + Eps).Select(h => View(source, h, analyst)).ToList();
        var breaks = tele.Breaks.Where(b => b.T > since + Eps && b.T <= t + Eps).Select(b => new StateBreak(b.T, b.Kind, source.CornerOf(b.Who), b.Part)).ToList();
        var window = tele.Samples.Where(s => s.T >= t - MotionSeconds - Eps && s.T <= t + Eps).ToList();

        StateFighter Fighter(string corner)
        {
            TelemetryPose? Pick(TelemetrySample? s) => s is null ? null : Hide(corner == "red" ? s.Red : s.Blue, analyst);
            var lastHit = tele.Hits.LastOrDefault(h => h.T <= t + Eps && source.CornerOf(h.Victim) == corner && h.VictimAfter.LostTotal is { Count: > 0 });
            var lost = lastHit?.VictimAfter.LostTotal?.Where(p => analyst || Outside(p.Key)).ToDictionary(p => p.Key, p => p.Value) ?? [];
            return new StateFighter(Pick(window.LastOrDefault()), Pick(window.FirstOrDefault()), lost);
        }

        return new CommentaryState(t, seat, since, phase, round, down, hits3, events, hits, breaks, Fighter("red"), Fighter("blue"));
    }

    private static StateHit View(CommentarySource source, TelemetryHit h, bool analyst)
    {
        var carved = (h.Carved ?? new Dictionary<string, int>()).Where(p => analyst || Outside(p.Key)).ToDictionary(p => p.Key, p => p.Value);
        return new StateHit(
            h.T, source.CornerOf(h.Attacker), h.Technique, h.Limb, source.CornerOf(h.Victim), h.Region, h.Zone, h.Speed,
            analyst ? h.Momentum : null, analyst ? h.Energy : null, carved, analyst ? h.VictimAfter.Stamina : null,
            analyst ? h.VictimAfter.Consciousness : null, analyst ? h.VictimAfter.Bruise : null);
    }

    /// <summary>外から見える損傷か（「〇〇の脳」のような体の中の材質でない）。</summary>
    private static bool Outside(string key) => !Organs.Any(o => key.EndsWith($"の{o}", StringComparison.Ordinal));

    private static TelemetryPose Hide(TelemetryPose pose, bool analyst) => analyst ? pose : pose with { Consciousness = HiddenConsciousness };

    /// <summary>実況の席に見せない意識の値（意識 0 % と見分けるため −1）。</summary>
    public const float HiddenConsciousness = -1f;
}
