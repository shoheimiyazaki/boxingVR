using System.Globalization;
using System.Numerics;

namespace MiniRing.Training;

/// <summary>
/// 頭から見た位置（体の枠を頭へ移したもの）: 右・上・前の順、腕の長さ = 1。体の枠（<see cref="BodyFrame"/>）のローカルは +X が<b>左</b>
/// （<see cref="BodyFrame.Right"/> はヨー 0 で −X）なので、ここで右を正へ直して名前で持つ。速さに使うときは [m/s]（<see cref="FromWorldVelocity"/>）。
/// 2026-12-21 までの記録（weaponexcitement の「頭から見た刃」・holdpose・WEAPON_DEFENSE §29・§30）は体のローカルの X をそのまま「右」と書いていた（左右が逆）。
/// </summary>
public readonly record struct HeadVec(float Right, float Up, float Forward)
{
    /// <summary>ワールドの点を、<paramref name="frame"/> の向きで頭 <paramref name="head"/> から見た位置 [腕の長さ] にする。</summary>
    public static HeadVec FromWorld(in BodyFrame frame, Vector3 head, Vector3 world, float reach)
    {
        var local = frame.InverseRotate(world - head) / MathF.Max(1e-4f, reach);
        return new HeadVec(-local.X, local.Y, local.Z);
    }

    /// <summary>体の枠のローカル（+X が左、腕の長さ）の点を、頭のローカル <paramref name="headLocal"/> から見た位置にする。</summary>
    public static HeadVec FromLocal(Vector3 local, Vector3 headLocal) => new(-(local.X - headLocal.X), local.Y - headLocal.Y, local.Z - headLocal.Z);

    /// <summary>ワールドの速度を体の枠の向きで [m/s] にする（右・上・前）。</summary>
    public static HeadVec FromWorldVelocity(in BodyFrame frame, Vector3 velocity)
    {
        var local = frame.InverseRotate(velocity);
        return new HeadVec(-local.X, local.Y, local.Z);
    }

    public Vector3 Vector => new(Right, Up, Forward);

    public float Length => Vector.Length();

    /// <summary>上下の軸（頭の真上の線）からの水平の離れ。</summary>
    public float Horizontal => MathF.Sqrt((Right * Right) + (Forward * Forward));

    public static HeadVec operator +(HeadVec a, HeadVec b) => new(a.Right + b.Right, a.Up + b.Up, a.Forward + b.Forward);

    public static HeadVec operator -(HeadVec a, HeadVec b) => new(a.Right - b.Right, a.Up - b.Up, a.Forward - b.Forward);

    public static HeadVec operator *(HeadVec a, float s) => new(a.Right * s, a.Up * s, a.Forward * s);

    public float DistanceTo(HeadVec other) => (this - other).Length;

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"(右 {Right:0.00}, 上 {Up:0.00}, 前 {Forward:0.00})");
}

/// <summary>
/// 守りの判定の許容値（1 か所だけに置く。全部の道具がここを引く）。位置は頭から見た [腕の長さ]、時間は [s]。
/// どれも閾値で結果を作る試合の計算ではなく、読むだけの数え方の線引き。報告には値と、変えたときの件数の変化（<see cref="DefenseJudge.Sweep"/>）を添える。
/// 既定の値の出どころは docs/WEAPON_DEFENSE.md §31（静止の構えのぶれと、試合の受けの分布を測った）。
/// </summary>
public sealed record DefenseTolerances(
    float GripTolerance = 0.20f,
    float TipTolerance = 0.30f,
    float CoverHeight = 0.15f,
    float CoverRadius = 0.25f,
    float ReadLead = 0.15f,
    float StrikeTail = 0.10f,
    float ThreatSpeed = 2.0f)
{
    public static DefenseTolerances Default { get; } = new();

    /// <summary>許容値を 1 つだけ <paramref name="scale"/> 倍にしたもの（<paramref name="name"/> は欄の名前）。</summary>
    public DefenseTolerances Scaled(string name, float scale) => name switch
    {
        nameof(GripTolerance) => this with { GripTolerance = GripTolerance * scale },
        nameof(TipTolerance) => this with { TipTolerance = TipTolerance * scale },
        nameof(CoverHeight) => this with { CoverHeight = CoverHeight * scale },
        nameof(CoverRadius) => this with { CoverRadius = CoverRadius * scale },
        nameof(ReadLead) => this with { ReadLead = ReadLead * scale },
        nameof(StrikeTail) => this with { StrikeTail = StrikeTail * scale },
        nameof(ThreatSpeed) => this with { ThreatSpeed = ThreatSpeed * scale },
        _ => throw new ArgumentException($"許容値の欄を知りません: {name}", nameof(name)),
    };

    public static IReadOnlyList<string> Names { get; } = [nameof(GripTolerance), nameof(TipTolerance), nameof(CoverHeight), nameof(CoverRadius), nameof(ReadLead), nameof(StrikeTail), nameof(ThreatSpeed)];

    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"握り {GripTolerance:0.00}・切っ先 {TipTolerance:0.00} 腕、覆う高さ {CoverHeight:0.00}・半径 {CoverRadius:0.00} 腕、読みの先 {ReadLead:0.00} s、打ちの後の窓 {StrikeTail:0.00} s、迫る刃 {ThreatSpeed:0.0} m/s");
}

/// <summary>
/// 守りの言葉の定義（1 か所）。「発動」（脳の重み = 代理の量）と「できている」（体の位置 = 実測の量）を名前で分ける。
/// <list type="bullet">
/// <item><see cref="Tracking"/> 目標に付いている: 実際の握り・切っ先が、その歩に体へ送った命令（技・受けの枠・構えのどれでも）の握り・切っ先から許容値の内。</item>
/// <item><see cref="StanceFormed"/> 構えができている: 実際の握り・切っ先が、脳の構えの目標（<c>GuardTarget</c>、上段の構えの重みを重ねた後）から許容値の内。
///   技の最中・受けの枠の最中は構えが命令に使われないので、重みが 1 でもできていないことがある（2026-12-21 の取り違え 1）。</item>
/// <item><see cref="HeadCovered"/> 頭の上を覆えている: 自分の刃の線のうち頭の高さ + <see cref="DefenseTolerances.CoverHeight"/> より上の部分が、頭の真上の線から
///   <see cref="DefenseTolerances.CoverRadius"/> の内を通る。</item>
/// <item><see cref="ReadInTime"/> 読めていた: 確かな読み（予備動作の読みを含む）が、当たる（触れる）<see cref="DefenseTolerances.ReadLead"/> 秒より前に始まっていた。</item>
/// <item><see cref="DefenseStrike.Outcome"/> 受けられた: 打ちの窓（技の始めから終わり + <see cref="DefenseTolerances.StrikeTail"/>）の中で刃どうしが触れ、それより前に体へ入っていない。</item>
/// </list>
/// </summary>
public static class DefenseJudge
{
    /// <summary>許容値を何倍にして件数の変化を見るか。</summary>
    public static IReadOnlyList<float> SweepScales { get; } = [0.5f, 0.75f, 1f, 1.5f, 2f];

    /// <summary>実際の握り・切っ先と、その歩の命令の握り・切っ先の差 [腕の長さ]（命令に武器の向きが無ければ NaN）。</summary>
    public static (float Grip, float Tip) TrackingError(DefenseSample s) =>
        s.CommandGrip is { } g && s.CommandTip is { } t ? (s.Grip.DistanceTo(g), s.Tip.DistanceTo(t)) : (float.NaN, float.NaN);

    /// <summary>実際の握り・切っ先と、脳の構えの目標の差 [腕の長さ]（構えの目標が無ければ NaN）。</summary>
    public static (float Grip, float Tip) StanceError(DefenseSample s) =>
        s.GuardGrip is { } g && s.GuardTip is { } t ? (s.Grip.DistanceTo(g), s.Tip.DistanceTo(t)) : (float.NaN, float.NaN);

    /// <summary>目標に付いている（命令の握り・切っ先から許容値の内）。</summary>
    public static bool Tracking(DefenseSample s, DefenseTolerances tol)
    {
        var (grip, tip) = TrackingError(s);
        return grip <= tol.GripTolerance && tip <= tol.TipTolerance;
    }

    /// <summary>構えができている（脳の構えの目標から許容値の内）。</summary>
    public static bool StanceFormed(DefenseSample s, DefenseTolerances tol)
    {
        var (grip, tip) = StanceError(s);
        return grip <= tol.GripTolerance && tip <= tol.TipTolerance;
    }

    /// <summary>上段の構えの完成形（重み 1 を重ねた目標）との差（握り・切っ先）。設定が無ければ NaN。</summary>
    public static (float Grip, float Tip) RaisedError(DefenseSample s) =>
        s.RaisedGrip is { } g && s.RaisedTip is { } t ? (s.Grip.DistanceTo(g), s.Tip.DistanceTo(t)) : (float.NaN, float.NaN);

    /// <summary>
    /// 上段の構えが完成している（体の握り・切っ先が完成形の内）。<see cref="StanceFormed"/> は重みで混ざった今の目標と比べるので、重みが小さい間は
    /// 低い構えのまま「できている」になる（2026-12-21、ユーザーの目: 9116 の上段の構えの完成は 9.1 s。混ざった目標では 8.6 s からできている）。
    /// </summary>
    public static bool RaisedFormed(DefenseSample s, DefenseTolerances tol)
    {
        var (grip, tip) = RaisedError(s);
        return grip <= tol.GripTolerance && tip <= tol.TipTolerance;
    }

    /// <summary>
    /// 刃で止めた: 刃どうしが触れて体へ入らず（<see cref="DefenseStrike.Blocked"/>）、触れる直前の相手の切っ先が受け手の頭か胸へ
    /// <see cref="DefenseTolerances.ThreatSpeed"/> 以上で迫っていた。迫っていない刃に触れただけ（9015 の 22.58 s: 意識 0.4 で頭が 0.3 m 下がり、
    /// 相手の刃は頭の後ろ上を 3 m/s で離れていく所に触れた）は止めたと数えない（2026-12-21、ユーザーの目）。
    /// </summary>
    public static bool Stopped(DefenseStrike strike, DefenseTolerances tol) =>
        strike.Outcome == DefenseStrike.Blocked && strike.AtContact is { } a && a.OpponentClosing >= tol.ThreatSpeed;

    /// <summary>決まった姿勢（静止で測った握り・切っ先）に対して構えができている。</summary>
    public static bool Matches(DefenseSample s, HeadVec grip, HeadVec tip, DefenseTolerances tol) =>
        s.Grip.DistanceTo(grip) <= tol.GripTolerance && s.Tip.DistanceTo(tip) <= tol.TipTolerance;

    /// <summary>
    /// 頭の上の覆い: 自分の刃（握り → 切っ先）のうち、頭から <paramref name="height"/> より上の部分が、頭の真上の線にいちばん近づく水平の離れ [腕の長さ]。
    /// 刃がその高さより上に無ければ +∞。
    /// </summary>
    public static float CoverDistance(HeadVec grip, HeadVec tip, float height)
    {
        var (a, b) = (grip, tip);
        if (a.Up < height && b.Up < height)
        {
            return float.PositiveInfinity;
        }

        // 高さより上の部分へ切り詰める
        if (a.Up < height || b.Up < height)
        {
            var low = a.Up < b.Up ? a : b;
            var high = a.Up < b.Up ? b : a;
            var u = (height - low.Up) / MathF.Max(1e-6f, high.Up - low.Up);
            (a, b) = (low + ((high - low) * u), high);
        }

        // 水平面の線分と原点の距離
        var ax = new Vector2(a.Right, a.Forward);
        var bx = new Vector2(b.Right, b.Forward);
        var ab = bx - ax;
        var k = ab.LengthSquared() > 1e-10f ? Math.Clamp(-Vector2.Dot(ax, ab) / ab.LengthSquared(), 0f, 1f) : 0f;
        return (ax + (ab * k)).Length();
    }

    /// <summary>頭の上を覆えている。</summary>
    public static bool HeadCovered(DefenseSample s, DefenseTolerances tol) => CoverDistance(s.Grip, s.Tip, tol.CoverHeight) <= tol.CoverRadius;

    /// <summary>自分の刃と相手の刃（どちらも握り → 切っ先の線分）のいちばん近い離れ [腕の長さ]。相手の武器が無ければ NaN。</summary>
    public static float BladeGap(DefenseSample s) => s.OpponentGrip is { } og && s.OpponentTip is { } ot ? SegmentDistance(s.Grip.Vector, s.Tip.Vector, og.Vector, ot.Vector) : float.NaN;

    /// <summary>読めていた（打ちの当たる・触れる時刻から見て、確かな読みが許容値より前に始まっていた）。</summary>
    public static bool ReadInTime(DefenseStrike strike, DefenseTolerances tol) => strike.ReadLead is { } lead && lead >= tol.ReadLead;

    /// <summary>線分どうしのいちばん近い離れ。</summary>
    public static float SegmentDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
    {
        var d1 = q1 - p1;
        var d2 = q2 - p2;
        var r = p1 - p2;
        var a = Vector3.Dot(d1, d1);
        var e = Vector3.Dot(d2, d2);
        var f = Vector3.Dot(d2, r);
        float s, t;
        if (a <= 1e-10f && e <= 1e-10f)
        {
            return r.Length();
        }

        if (a <= 1e-10f)
        {
            (s, t) = (0f, Math.Clamp(f / e, 0f, 1f));
        }
        else
        {
            var c = Vector3.Dot(d1, r);
            if (e <= 1e-10f)
            {
                (s, t) = (Math.Clamp(-c / a, 0f, 1f), 0f);
            }
            else
            {
                var b = Vector3.Dot(d1, d2);
                var denom = (a * e) - (b * b);
                s = denom > 1e-10f ? Math.Clamp(((b * f) - (c * e)) / denom, 0f, 1f) : 0f;
                t = ((b * s) + f) / e;
                if (t < 0f)
                {
                    (t, s) = (0f, Math.Clamp(-c / a, 0f, 1f));
                }
                else if (t > 1f)
                {
                    (t, s) = (1f, Math.Clamp((b - c) / a, 0f, 1f));
                }
            }
        }

        return ((p1 + (d1 * s)) - (p2 + (d2 * t))).Length();
    }

    /// <summary>
    /// 件数の感度: 許容値の欄ごとに <see cref="SweepScales"/> 倍へ変えたとき、<paramref name="count"/> が数える件数。
    /// 行 = 欄、列 = 倍率（1 倍が今の値）。数えた結果が許容値の置き方に寄っているかを報告に添えるため。
    /// </summary>
    public static IReadOnlyList<(string Name, float Base, int[] Counts)> Sweep(DefenseTolerances tol, Func<DefenseTolerances, int> count, IEnumerable<string>? names = null) =>
        [.. (names ?? DefenseTolerances.Names).Select(n => (n, BaseOf(tol, n), SweepScales.Select(k => count(tol.Scaled(n, k))).ToArray()))];

    private static float BaseOf(DefenseTolerances tol, string name) => name switch
    {
        nameof(DefenseTolerances.GripTolerance) => tol.GripTolerance,
        nameof(DefenseTolerances.TipTolerance) => tol.TipTolerance,
        nameof(DefenseTolerances.CoverHeight) => tol.CoverHeight,
        nameof(DefenseTolerances.CoverRadius) => tol.CoverRadius,
        nameof(DefenseTolerances.ReadLead) => tol.ReadLead,
        nameof(DefenseTolerances.ThreatSpeed) => tol.ThreatSpeed,
        _ => tol.StrikeTail,
    };

    /// <summary>感度の表（Markdown）。</summary>
    public static string SweepTable(string title, IReadOnlyList<(string Name, float Base, int[] Counts)> rows)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"| {title}: 許容値 | 今の値 | ").Append(string.Join(" | ", SweepScales.Select(k => string.Create(CultureInfo.InvariantCulture, $"×{k:0.##}")))).Append(" |\n|---|---:|")
            .Append(string.Concat(SweepScales.Select(_ => "---:|"))).Append('\n');
        foreach (var (name, value, counts) in rows)
        {
            sb.Append(CultureInfo.InvariantCulture, $"| {name} | {value:0.00} | ").Append(string.Join(" | ", counts)).Append(" |\n");
        }

        return sb.ToString();
    }
}
