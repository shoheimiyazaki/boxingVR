using System.Globalization;
using System.Numerics;
using System.Text;

namespace MiniRing.Diagnostics;

/// <summary>
/// 釣り合いの帳簿（<see cref="BalanceFrame"/> の列）を、少ない数で読める要約にする（docs/BALANCE_LEDGER.md「読み方」）。
/// 力は体重 W に対する割合、モーメントは W で割った長さ（「重心を何 cm ずらしたのと同じだけ回すか」）で書くので、体格が違っても比べられる。
/// 判断（良い・悪い）は書かない。数と、その数が大きい時刻だけ。
/// </summary>
public static class BalanceSummary
{
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    /// <summary>1 歩の、要約に使う数（名前 → 値）。CSV の列もこれ。</summary>
    public static IReadOnlyList<(string Name, Func<BalanceFrame, float> Value)> Columns { get; } =
    [
        ("ground", f => f.Ground.Y / f.Weight),
        ("footL", f => f.FootForce[0].Y / f.Weight),
        ("footR", f => f.FootForce[1].Y / f.Weight),
        ("otherGround", f => f.OtherGround.Y / f.Weight),
        ("ghostLift", f => f.GhostForce.Y / f.Weight),
        ("ghostPush", f => Horizontal(f.GhostForce) / f.Weight),
        ("ghostTipCm", f => 100f * TipLength(f, f.GhostMoment)),
        ("disturbance", f => f.Disturbance.Length() / f.Weight),
        ("dampingPush", f => f.DampingForce.Length() / f.Weight),
        ("legsCarry", f => f.LegsToTrunk.Y / (f.TrunkMass * -f.Gravity.Y)),
        ("trunkGhost", f => f.GhostOnTrunk.Y / (f.TrunkMass * -f.Gravity.Y)),
        ("neededOutsideCm", f => 100f * f.NeededOutside),
        ("neededFriction", f => f.NeededFriction),
        ("captureOutsideCm", f => 100f * f.CaptureOutside),
        ("copCmpCm", f => f.Cop is { } p && f.Cmp is { } q ? 100f * Vector2.Distance(new(p.X, p.Z), new(q.X, q.Z)) : float.NaN),
        ("accelFwd", f => f.Local(f.ComAccel).X),
        ("accelLeft", f => f.Local(f.ComAccel).Y),
        ("accelUp", f => f.ComAccel.Y),
        ("heightCm", f => 100f * f.Height),
        ("residual", f => f.ResidualForce.Length() / f.Weight),
        ("residualCm", f => 100f * f.ResidualMoment.Length() / f.Weight),
        ("wallsLift", f => (f.Walls.Y + f.Objects.Y) / f.Weight),
        ("penetrationCm", f => 100f * f.MaxPenetration),
        ("floorWallCancel", f => f.FloorWallCancel ? 1f : 0f),
        .. Joints(),
    ];

    private static IEnumerable<(string, Func<BalanceFrame, float>)> Joints()
    {
        string[] names = ["ankle", "knee", "hip"];
        for (var leg = 0; leg < 2; leg++)
        {
            for (var j = 0; j < names.Length; j++)
            {
                var (l, k) = (leg, j);
                var side = leg == 0 ? "L" : "R";
                // 関節のモーメントを W で割った長さ [cm]: 前へ倒す向き（左の軸まわり）と右へ倒す向き（前の軸まわり）。
                yield return ($"{names[j]}{side}PitchCm", f => f.Legs[l].Count > k ? 100f * f.Tip(f.Legs[l][k].Moment).X / f.Weight : float.NaN);
                yield return ($"{names[j]}{side}RollCm", f => f.Legs[l].Count > k ? 100f * f.Tip(f.Legs[l][k].Moment).Y / f.Weight : float.NaN);
                yield return ($"{names[j]}{side}AppliedPitchCm", f => f.Legs[l].Count > k ? 100f * f.Tip(f.Legs[l][k].AppliedMoment).X / f.Weight : float.NaN);
            }
        }
    }

    private static float Horizontal(Vector3 v) => new Vector2(v.X, v.Z).Length();

    /// <summary>重心まわりのモーメントの、倒す向き（水平の軸まわり）の大きさ / 体重 [m]。</summary>
    private static float TipLength(BalanceFrame f, Vector3 moment)
    {
        var t = f.Tip(moment);
        return new Vector2(t.X, t.Y).Length() / f.Weight;
    }

    /// <summary>区間 [<paramref name="from"/>, <paramref name="to"/>] の要約（人とエージェントが読む文）。</summary>
    public static string Format(IReadOnlyList<BalanceFrame> all, float from = 0f, float to = float.PositiveInfinity, string? title = null)
    {
        ArgumentNullException.ThrowIfNull(all);
        var frames = all.Where(f => f.Time >= from && f.Time <= to).ToList();
        var sb = new StringBuilder();
        if (title is not null)
        {
            sb.AppendLine(title);
        }

        if (frames.Count == 0)
        {
            sb.AppendLine("（区間に歩がありません）");
            return sb.ToString();
        }

        var first = frames[0];
        sb.AppendLine(string.Create(C, $"区間 {frames[0].Time:0.00}–{frames[^1].Time:0.00} s（{frames.Count} 歩）、質量 {first.Mass:0.0} kg（体重 W = {first.Weight:0} N）、重心の高さ {Stat(frames, f => 100f * f.Height)} cm"));
        sb.AppendLine();
        sb.AppendLine("■ 帳簿の閉じ（数え漏れ。0 に近いほど、下の内訳で全部）");
        sb.AppendLine(C, $"  力の残り {Pct(frames, f => f.ResidualForce.Length() / f.Weight)} W、回りの残り {Stat(frames, f => 100f * f.ResidualMoment.Length() / f.Weight)} cm");
        sb.AppendLine();
        sb.AppendLine("■ 誰が体を支え、運んでいるか（上向き・水平、体重 W に対して）");
        sb.AppendLine(C, $"  床（足と足以外）        上 {Pct(frames, f => f.Ground.Y / f.Weight)}  水平 {Pct(frames, f => Horizontal(f.Ground) / f.Weight)}");
        sb.AppendLine(C, $"    左足 {Pct(frames, f => f.FootForce[0].Y / f.Weight)}  右足 {Pct(frames, f => f.FootForce[1].Y / f.Weight)}  足以外 {Pct(frames, f => f.OtherGround.Y / f.Weight)}");
        var others = frames.SelectMany(f => f.OtherGroundBy.Select(kv => (kv.Key, Share: kv.Value / f.Weight)))
            .GroupBy(x => x.Key)
            .Select(g => (Name: g.Key, Mean: g.Sum(x => x.Share) / frames.Count))
            .Where(x => x.Mean >= 0.005f)
            .OrderByDescending(x => x.Mean)
            .Take(5)
            .ToList();
        if (others.Count > 0)
        {
            sb.AppendLine(C, $"    足以外の内訳（上向きの平均）: {string.Join("、", others.Select(x => string.Create(C, $"{x.Name} {100f * x.Mean:0}%")))}");
        }
        sb.AppendLine(C, $"  外から足す力（床を通らない）上 {Pct(frames, f => f.GhostForce.Y / f.Weight)}  水平 {Pct(frames, f => Horizontal(f.GhostForce) / f.Weight)}  倒す回り {Stat(frames, f => 100f * TipLength(f, f.GhostMoment))} cm");
        sb.AppendLine(C, $"  減衰                     {Pct(frames, f => f.DampingForce.Length() / f.Weight)}  倒す回り {Stat(frames, f => 100f * TipLength(f, f.DampingMoment))} cm");
        sb.AppendLine(C, $"  相手の当たり・押しの代わりに足した力 {Pct(frames, f => f.Disturbance.Length() / f.Weight)}");
        sb.AppendLine(C, $"  相手 {Pct(frames, f => f.Opponent.Length() / f.Weight)}  ロープ・壁 {Pct(frames, f => f.Walls.Length() / f.Weight)}  物 {Pct(frames, f => f.Objects.Length() / f.Weight)}");
        sb.AppendLine(C, $"  壁・物の上向き {Pct(frames, f => (f.Walls.Y + f.Objects.Y) / f.Weight)}");
        var cancelled = frames.Where(f => f.FloorWallCancel).ToList();
        sb.AppendLine(C, $"  床と壁・物の打ち消し（壁・物が下へ引き、床が体重より多く支える。合計が 1 W に見えても中身が歪んでいる）: {cancelled.Count} / {frames.Count} 歩{(cancelled.Count > 0 ? $"、最初 {cancelled[0].Time:0.000} s" : "")}");
        var deepest = frames.Where(f => float.IsFinite(f.MaxPenetration)).MaxBy(f => f.MaxPenetration);
        sb.AppendLine(deepest is null
            ? "  床への沈み込み: （床の無い歩だけ）"
            : string.Create(C, $"  床への沈み込み（当たり形の角が床の面より下）: 最大 {1000f * deepest.MaxPenetration:0.0} mm @ {deepest.Time:0.000} s {deepest.MaxPenetrationBody}"));
        sb.AppendLine(C, $"  上体の重さのうち、脚（股の関節）が支えた分 {Pct(frames, f => f.LegsToTrunk.Y / (f.TrunkMass * -f.Gravity.Y))}、上体へ直接足した外の力 {Pct(frames, f => f.GhostOnTrunk.Y / (f.TrunkMass * -f.Gravity.Y))}");
        sb.AppendLine();
        sb.AppendLine("■ 外から足した力の出どころ（平均。[当たり] = 物理の歩の後に足した相手の当たり・押しの代わり、[減衰]、ほか = 体の制御が足した近道。上 / 水平は W に対して、回りは W で割った長さ、対は部位ごとの大きさの合計 = 体の中の筋の代わり）");
        var sources = frames.SelectMany(f => f.Sources.Select(s => (f, s))).GroupBy(x => (x.s.Source, x.s.Kind))
            .Select(g => (Name: (g.Key.Kind == SourceKind.Disturbance ? "[当たり] " : g.Key.Kind == SourceKind.Damping ? "[減衰] " : "") + g.Key.Source,
                Up: g.Sum(x => x.s.Force.Y / x.f.Weight) / frames.Count,
                Side: g.Sum(x => Horizontal(x.s.Force) / x.f.Weight) / frames.Count,
                Tip: g.Sum(x => TipLength(x.f, x.s.Moment)) / frames.Count,
                Gross: g.Sum(x => x.s.Gross / x.f.Weight) / frames.Count))
            .OrderByDescending(s => MathF.Abs(s.Up) + s.Side + (s.Tip / (float.IsFinite(first.Height) ? MathF.Max(0.1f, first.Height) : 1f)))
            .ToList();
        foreach (var s in sources.Take(12))
        {
            sb.AppendLine(string.Create(C, $"  {s.Name,-36} 上 {100f * s.Up,6:0.0}%  水平 {100f * s.Side,5:0.0}%  回り {100f * s.Tip,5:0.0} cm  対 {100f * s.Gross,6:0}%"));
        }

        sb.AppendLine();
        sb.AppendLine("■ 床だけで今の動きを出せるか（外の力が無いとして、要る床の力と作用点）");
        sb.AppendLine(C, $"  要る作用点の、支えの凸包からのはみ出し {Stat(frames, f => 100f * f.NeededOutside)} cm（負 = 中で余裕）、はみ出した時間 {Share(frames, f => f.NeededOutside > 0f)}");
        sb.AppendLine(C, $"  上向きが要らない（床を引かないと出せない）時間 {Share(frames, f => f.NeededPoint is null && float.IsFinite(f.Floor))}");
        sb.AppendLine(C, $"  要る摩擦係数 {Stat(frames, f => f.NeededFriction)}（床に掛かっている摩擦 {Stat(frames, f => f.Ground.Y > 1e-3f ? Horizontal(f.Ground) / f.Ground.Y : float.NaN)}）");
        sb.AppendLine(C, $"  圧力中心と CMP のずれ {Stat(frames, f => f.Cop is { } p && f.Cmp is { } q ? 100f * Vector2.Distance(new(p.X, p.Z), new(q.X, q.Z)) : float.NaN)} cm（床の力が重心を外れて体を回す腕の長さ）");
        sb.AppendLine(C, $"  捕捉点の、支えの凸包からのはみ出し {Stat(frames, f => 100f * f.CaptureOutside)} cm");
        sb.AppendLine(C, $"  重心の加速度 前 {Signed(frames, f => f.Local(f.ComAccel).X)}  左 {Signed(frames, f => f.Local(f.ComAccel).Y)}  上 {Signed(frames, f => f.ComAccel.Y)} m/s²");
        sb.AppendLine();
        sb.AppendLine("■ 脚の関節（拘束・サーボ）が足の側へ伝えたモーメント（W で割った長さ cm。前へ倒す + / 右へ倒す +。平均と、大きさの p95・最大。足の側へ直接足した力の分は CSV の *Applied*）");
        string[] jointNames = ["足首", "膝", "股"];
        for (var leg = 0; leg < 2; leg++)
        {
            var parts = new List<string>();
            for (var j = 0; j < 3; j++)
            {
                var (l, k) = (leg, j);
                if (frames.All(f => f.Legs[l].Count <= k))
                {
                    continue;
                }

                parts.Add($"{jointNames[j]} 前 {Signed(frames, f => f.Legs[l].Count > k ? 100f * f.Tip(f.Legs[l][k].Moment).X / f.Weight : float.NaN)} 右 {Signed(frames, f => f.Legs[l].Count > k ? 100f * f.Tip(f.Legs[l][k].Moment).Y / f.Weight : float.NaN)}");
            }

            sb.AppendLine((leg == 0 ? "  左脚: " : "  右脚: ") + (parts.Count == 0 ? "（無し）" : string.Join(" ｜ ", parts)));
        }

        sb.AppendLine();
        sb.AppendLine("■ 目立つ時刻");
        Worst(sb, frames, "要る作用点のはみ出し", f => f.NeededOutside, 100f, "cm");
        Worst(sb, frames, "外から足す上向き", f => f.GhostForce.Y / f.Weight, 100f, "% W");
        Worst(sb, frames, "外から足す倒す回り", f => TipLength(f, f.GhostMoment), 100f, "cm");
        Worst(sb, frames, "捕捉点のはみ出し", f => f.CaptureOutside, 100f, "cm");
        Worst(sb, frames, "帳簿の残り", f => f.ResidualForce.Length() / f.Weight, 100f, "% W");
        return sb.ToString();
    }

    private static void Worst(StringBuilder sb, List<BalanceFrame> frames, string label, Func<BalanceFrame, float> value, float scale, string unit)
    {
        var finite = frames.Where(f => float.IsFinite(value(f))).ToList();
        if (finite.Count == 0)
        {
            return;
        }

        var worst = finite.MaxBy(value)!;
        sb.AppendLine(string.Create(C, $"  {label,-14} 最大 {scale * value(worst):0.0} {unit} @ {worst.Time:0.000} s"));
    }

    /// <summary>平均 / p95 / 最大（有限の値だけ）。</summary>
    private static string Stat(List<BalanceFrame> frames, Func<BalanceFrame, float> value)
    {
        var v = frames.Select(value).Where(float.IsFinite).OrderBy(x => x).ToList();
        if (v.Count == 0)
        {
            return "—";
        }

        var p95 = v[Math.Min(v.Count - 1, (int)MathF.Floor(0.95f * v.Count))];
        return string.Create(C, $"{v.Average():0.0} (p95 {p95:0.0}, 最大 {v[^1]:0.0})");
    }

    /// <summary>向きのある量: 平均（符号つき）と、大きさの p95・最大。</summary>
    private static string Signed(List<BalanceFrame> frames, Func<BalanceFrame, float> value)
    {
        var v = frames.Select(value).Where(float.IsFinite).ToList();
        if (v.Count == 0)
        {
            return "—";
        }

        var a = v.Select(MathF.Abs).OrderBy(x => x).ToList();
        var p95 = a[Math.Min(a.Count - 1, (int)MathF.Floor(0.95f * a.Count))];
        return string.Create(C, $"{v.Average():0.0} (|p95| {p95:0.0}, |最大| {a[^1]:0.0})");
    }

    private static string Pct(List<BalanceFrame> frames, Func<BalanceFrame, float> value)
    {
        var v = frames.Select(value).Where(float.IsFinite).OrderBy(x => x).ToList();
        if (v.Count == 0)
        {
            return "—";
        }

        var p95 = v[Math.Min(v.Count - 1, (int)MathF.Floor(0.95f * v.Count))];
        return string.Create(C, $"{100f * v.Average():0}% (p95 {100f * p95:0}%)");
    }

    private static string Share(List<BalanceFrame> frames, Func<BalanceFrame, bool> test) =>
        string.Create(C, $"{100f * frames.Count(test) / frames.Count:0}%");
}
