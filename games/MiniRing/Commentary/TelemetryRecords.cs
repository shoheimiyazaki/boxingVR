namespace MiniRing.Commentary;

// 中継の生の記録（*.telemetry.json）の形。書くのは CommentaryTelemetry、読むのは実況の状態（CommentaryState）と LLM の中継（tools/tvshow/prospective）。
// JSON の名前は小文字始まり（camelCase）。並びと名前を変えると LLM の中継の読み方（run.js）も変わる。

/// <summary>ある瞬間の 1 人の姿勢。長さは選手の身長に合わせた人の大きさの cm（自分の腰から、前 = 相手の方・左 = 本人の左・高さ = マットから）。</summary>
/// <param name="Head">頭の位置 [前, 左, 高さ]。</param>
/// <param name="LeftFist">左拳の位置。</param>
/// <param name="RightFist">右拳の位置。</param>
/// <param name="PelvisHeight">腰の高さ。</param>
/// <param name="LeanForward">前傾 [度]。</param>
/// <param name="LeanLeft">左への傾き [度]。</param>
/// <param name="Facing">胸の向きと相手の方向のずれ [度]（+ は左を向いている）。</param>
/// <param name="Distance">相手との距離（胸どうし、床の上）。</param>
/// <param name="Stamina">スタミナ [%]。</param>
/// <param name="Consciousness">意識 [%]。</param>
/// <param name="Down">審判がダウンを取っている。</param>
/// <param name="Technique">いまの技（ボットの狙い。無ければ null）。</param>
/// <param name="Defense">いまの守り。</param>
public sealed record TelemetryPose(
    float[] Head, float[] LeftFist, float[] RightFist, float PelvisHeight, float LeanForward, float LeanLeft, float Facing, float Distance,
    float Stamina, float Consciousness, bool Down, string? Technique, string? Defense);

/// <summary>0.168 秒（試合の時間）ごとの両者の姿勢。<paramref name="T"/> は映像の秒。</summary>
public sealed record TelemetrySample(float T, TelemetryPose Red, TelemetryPose Blue);

/// <summary>打たれた側の、当たりの直後の値。</summary>
/// <param name="Stamina">スタミナ [%]。</param>
/// <param name="Consciousness">意識 [%]。</param>
/// <param name="LostTotal">これまでに失ったセル（場所 × 材質 → 数、多い順に 8 つまで）。</param>
/// <param name="Bruise">臓器の打撲 [%]（5 % を超えたものだけ）。</param>
public sealed record TelemetryVictim(float Stamina, float Consciousness, IReadOnlyDictionary<string, int>? LostTotal, IReadOnlyDictionary<string, float>? Bruise);

/// <summary>当たり 1 つ。<paramref name="Carved"/> はその歩で削れたセル（場所 × 材質 → 数）。</summary>
public sealed record TelemetryHit(
    float T, string Attacker, string? Technique, string Limb, string Victim, string Region, string Zone, float Speed, float Momentum, float? Energy, float Damage,
    IReadOnlyDictionary<string, int>? Carved, TelemetryVictim VictimAfter);

/// <summary>骨折（<c>骨折</c>）・切断（<c>切断</c>）。</summary>
public sealed record TelemetryBreak(float T, string Kind, string Who, string Part);

/// <summary>1 試合の生の記録。</summary>
public sealed record TelemetryLog(
    string Units, string Red, string Blue, IReadOnlyList<TelemetrySample> Samples, IReadOnlyList<TelemetryHit> Hits, IReadOnlyList<TelemetryBreak> Breaks);
