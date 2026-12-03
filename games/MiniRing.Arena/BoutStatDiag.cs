using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Diagnostics;

namespace MiniRing.Arena;

/// <summary>
/// <c>boutstat --diag 出力先</c>: 打たれずに倒れた時、倒れる前の記録（帳簿つき）から型に分け、倒れる前 1.5 秒を TSV で書く（調査用。試合は変えない）。
/// 型 1 = 止まって（移動の指令 0 が 0.5 秒以上）から踏み出して崩れた。型 2 = 指令のある（歩く）間の踏み出しで崩れた。型 3 = 直前 3 秒に踏み出し（Swing）が無いまま崩れた。
/// </summary>
internal static partial class BoutStat
{
    /// <summary>出力先の directory（null = 診断なし）。</summary>
    private static string? _diagDir;

    private const int RingSize = 1024;

    private readonly record struct Sample(float T, Vector2 Cmd, int Phase, int Swing, int Grounded, Vector2 CapErr, float Share0, float Share1, float Fy0, float Fy1, Vector2 Cop, bool HasCop,
        float CaptureOutside, float Ghost, float Opponent, Vector2 ComV, float Heel0, float Heel1, float ChestTilt, float PelvisHeight, Vector2 GroundH, Vector2 CmpRel, Vector2 CaptureRel, Vector2 TrunkH, float TrunkV, float W, float Proj0, float Proj1, float CapDist);

    /// <summary>打たれずに倒れた 1 件の特徴と型。</summary>
    private sealed record FallDiag(string Who, float Time, string Type, string Detail, string File);

    private static Sample TakeSample(float t, Fighter f, BalanceFrame? fr)
    {
        var c = f.LocomotionLayer?.Components;
        var mv = f.LastCommand.ClampedMove;
        var cv = f.CenterOfMassVelocity;
        float Heel(int k) => f.World.GetState(f.GetLegChain(k).Heel).Position.Y - BoxingGame.RingSurfaceHeight;
        var up = Vector3.Transform(Vector3.UnitY, f.World.GetState(f.Parts.Chest).Orientation);
        var tilt = MathF.Acos(Math.Clamp(up.Y, -1f, 1f)) * 180f / MathF.PI;
        var cop = Vector2.Zero;
        var hasCop = false;
        var outside = 0f;
        var ghost = 0f;
        var opp = 0f;
        float fy0 = 0f, fy1 = 0f;
        Vector2 groundH = Vector2.Zero, cmpRel = Vector2.Zero, capRel = Vector2.Zero, trunkH = Vector2.Zero;
        var trunkV = 0f;
        float proj0 = 0f, proj1 = 0f, capDist = 0f;
        if (fr is not null)
        {
            if (fr.CapturePoint is { } capW)
            {
                // 重心から捕捉点へ向かう向きに測った、足首の位置（正 = 捕捉点の側）。
                var com = fr.Com;
                var dir = new Vector2(capW.X - com.X, capW.Z - com.Z);
                capDist = dir.Length();
                if (capDist > 1e-4f)
                {
                    dir /= capDist;
                    var a0 = f.GetLegChain(0).Ankle;
                    var a1 = f.GetLegChain(1).Ankle;
                    proj0 = Vector2.Dot(new Vector2(a0.X - com.X, a0.Z - com.Z), dir);
                    proj1 = Vector2.Dot(new Vector2(a1.X - com.X, a1.Z - com.Z), dir);
                }
            }

            var w = MathF.Max(1f, fr.Weight);
            var g = fr.Local(fr.Ground);
            groundH = new Vector2(g.X, g.Y) / w;
            var lt = fr.Local(fr.LegsToTrunk);
            trunkH = new Vector2(lt.X, lt.Y) / w;
            trunkV = lt.Z / w;
            if (fr.Cmp is { } cmp)
            {
                var l = fr.Local(cmp - fr.Com);
                cmpRel = new Vector2(l.X, l.Y);
            }

            if (fr.CapturePoint is { } cp)
            {
                var l = fr.Local(cp - fr.Com);
                capRel = new Vector2(l.X, l.Y);
            }

            if (fr.Cop is { } p)
            {
                var l = fr.Local(p - fr.Com);
                cop = new Vector2(l.X, l.Y);
                hasCop = true;
            }

            outside = fr.CaptureOutside;
            ghost = fr.GhostForce.Length();
            opp = fr.Opponent.Length();
            fy0 = fr.FootForce.Length > 0 ? fr.FootForce[0].Y : 0f;
            fy1 = fr.FootForce.Length > 1 ? fr.FootForce[1].Y : 0f;
        }

        return new Sample(t, new Vector2(mv.X, mv.Z), c is null ? 0 : (int)c.StepPhase, c?.SwingFoot ?? -1, c?.Grounded ?? 0, c is null ? Vector2.Zero : c.CaptureError,
            c is null ? 0f : c.Share[0], c is null ? 0f : c.Share[1], fy0, fy1, cop, hasCop, outside, ghost, opp, new Vector2(cv.X, cv.Z), Heel(0), Heel(1), tilt, f.PelvisPosition.Y - BoxingGame.RingSurfaceHeight, groundH, cmpRel, capRel, trunkH, trunkV, fr?.Weight ?? 0f, proj0, proj1, capDist);
    }

    /// <summary>踏み出し 1 歩の記録（Transfer の始めから Swing の終わりまで）。倒れたか = その Swing の始めから 1.2 秒以内に、その選手が倒れた。</summary>
    private sealed class StepRec
    {
        public int Who;
        public float TTransfer;
        public float CapPre;      // Transfer に入る直前の捕捉誤差の大きさ [m]
        public float CapT;        // Transfer の始めの捕捉誤差
        public float TSwing = float.NaN;
        public float CapS;        // Swing の始めの捕捉誤差
        public float CmdS;        // Swing の始めの指令の大きさ
        public float ComVS;       // Swing の始めの重心の速さ
        public float CopDistS = float.NaN; // Swing の始めの圧力中心の、重心からの水平の距離
        public float MinFyFrac = 9f;       // Swing の間の、床の合力の縦（足 2 つの和）÷ 体重 の最小
        public int MinGrounded = 99;
        public float MaxCap;
        public int SwingFoot = -1;
        public float ProjSwingT, ProjStanceT;   // Transfer の始め: 遊脚・立脚の足首の、重心から捕捉点の向きへの位置（正 = 捕捉点の側）
        public float ProjSwingS, ProjStanceS;   // Swing の始め
        public float CapDistT;                  // Transfer の始めの、重心から捕捉点までの距離
        public float SwingEnd = float.NaN;
        public bool HitRecent;
        public bool Fell;
    }

    /// <summary>1 人の踏み出しの区切りを読む（位相 Stand/Land → Transfer → Swing → Land）。</summary>
    private sealed class StepTracker(int who)
    {
        private int _lastPhase = (int)Locomotion.StepPhase.Stand;
        private float _lastCap;
        private StepRec? _open;

        public List<StepRec> Done { get; } = [];

        public void Update(in Sample s, float lastHitAt)
        {
            var phase = s.Phase;
            var transfer = (int)Locomotion.StepPhase.Transfer;
            var swing = (int)Locomotion.StepPhase.Swing;
            var cap = s.CapErr.Length();
            if (phase == transfer && _lastPhase != transfer && _lastPhase != swing)
            {
                _open = new StepRec { Who = who, TTransfer = s.T, CapPre = _lastCap, CapT = cap, SwingFoot = s.Swing, CapDistT = s.CapDist };
                _open.ProjSwingT = s.Swing == 0 ? s.Proj0 : s.Proj1;
                _open.ProjStanceT = s.Swing == 0 ? s.Proj1 : s.Proj0;
            }
            else if (phase == swing && _lastPhase != swing && _open is not null)
            {
                _open.TSwing = s.T;
                _open.ProjSwingS = s.Swing == 0 ? s.Proj0 : s.Proj1;
                _open.ProjStanceS = s.Swing == 0 ? s.Proj1 : s.Proj0;
                _open.CapS = cap;
                _open.CmdS = s.Cmd.Length();
                _open.ComVS = s.ComV.Length();
                _open.CopDistS = s.HasCop ? s.Cop.Length() : float.NaN;
                _open.HitRecent = s.T - lastHitAt < 3f;
            }

            if (_open is { } o && float.IsNaN(o.SwingEnd) && !float.IsNaN(o.TSwing) && phase == swing)
            {
                o.MaxCap = MathF.Max(o.MaxCap, cap);
                o.MinGrounded = Math.Min(o.MinGrounded, s.Grounded);
                if (s.W > 1f)
                {
                    o.MinFyFrac = MathF.Min(o.MinFyFrac, (s.Fy0 + s.Fy1) / s.W);
                }
            }

            if (_open is { } o2 && phase != swing && !float.IsNaN(o2.TSwing))
            {
                o2.SwingEnd = s.T;
                Done.Add(o2);
                _open = null;
            }
            else if (_open is not null && float.IsNaN(_open.TSwing) && phase != transfer)
            {
                _open = null; // Transfer だけで止めた（踏み出さなかった）
            }

            _lastPhase = phase;
            _lastCap = cap;
        }
    }

    private static void AppendStepStats(StringBuilder sb, IReadOnlyList<StepRec> steps)
    {
        var inv = CultureInfo.InvariantCulture;
        var usable = steps.Where(x => !x.HitRecent).ToList();
        sb.AppendLine();
        sb.AppendLine(inv, $"### 踏み出しの記録（Transfer → Swing。当たりの 3 秒以内は除く。{usable.Count} 歩、倒れた = Swing の始めから 1.2 秒以内に倒れた {usable.Count(x => x.Fell)} 歩）");
        sb.AppendLine();
        void Table(string title, Func<StepRec, float> key, float[] edges)
        {
            sb.AppendLine(inv, $"**{title}ごとの、倒れた割合**");
            sb.AppendLine();
            sb.AppendLine("| 区間 | 歩数 | 倒れた | 割合 | Swing の間の床の縦の力の最小 ÷ 体重（平均） | Swing の間の最少の接地（平均） |");
            sb.AppendLine("|---|---|---|---|---|---|");
            for (var i = 0; i <= edges.Length; i++)
            {
                var lo = i == 0 ? float.NegativeInfinity : edges[i - 1];
                var hi = i == edges.Length ? float.PositiveInfinity : edges[i];
                var group = usable.Where(x => key(x) >= lo && key(x) < hi).ToList();
                if (group.Count == 0)
                {
                    continue;
                }

                var label = i == 0 ? $"< {hi:0.00}" : i == edges.Length ? $"≥ {lo:0.00}" : $"{lo:0.00}〜{hi:0.00}";
                var fy = group.Where(x => x.MinFyFrac < 9f).Select(x => x.MinFyFrac).DefaultIfEmpty(float.NaN).Average();
                sb.AppendLine(inv, $"| {label} | {group.Count} | {group.Count(x => x.Fell)} | {100f * group.Count(x => x.Fell) / group.Count:0}% | {fy:0.00} | {group.Average(x => x.MinGrounded):0.0} |");
            }

            sb.AppendLine();
        }

        Table("Transfer 直前の捕捉誤差 [m]", x => x.CapPre, [0.05f, 0.1f, 0.15f, 0.2f]);
        Table("Transfer の始めの捕捉誤差 [m]", x => x.CapT, [0.1f, 0.2f, 0.3f, 0.4f, 0.5f]);
        Table("Swing の始めの捕捉誤差 [m]", x => x.CapS, [0.1f, 0.2f, 0.3f, 0.4f, 0.5f]);
        Table("Swing の始めの指令の大きさ", x => x.CmdS, [0.05f, 0.3f, 0.6f, 0.9f]);
        Table("Swing の始めの重心の速さ [m/s]", x => x.ComVS, [0.05f, 0.1f, 0.2f, 0.3f]);
        Table("Swing の始めの圧力中心と重心の水平の距離 [m]", x => float.IsNaN(x.CopDistS) ? 0f : x.CopDistS, [0.05f, 0.1f, 0.2f, 0.3f]);
        Table("Swing の長さ [s]", x => x.SwingEnd - x.TSwing, [0.2f, 0.3f, 0.5f, 1f]);
        Table("Transfer の始めの立つ足の位置（重心から捕捉点の向き、正 = 捕捉点の側）[m]", x => x.ProjStanceT, [-0.3f, -0.2f, -0.1f, 0f]);
        Table("Transfer の始めの遊ぶ足の位置（同じ向き）[m]", x => x.ProjSwingT, [-0.2f, -0.1f, 0f, 0.1f]);
        Table("Swing の始めの立つ足の位置（同じ向き）[m]", x => x.ProjStanceS, [-0.3f, -0.2f, -0.1f, 0f]);
        Table("Transfer の始めの重心から捕捉点までの距離 [m]", x => x.CapDistT, [0.05f, 0.1f, 0.15f, 0.2f]);
        Table("Transfer での捕捉誤差の跳び（始め − 直前）[m]", x => x.CapT - x.CapPre, [0f, 0.05f, 0.1f, 0.2f, 0.3f]);
        if (_diagDir is { } dir)
        {
            Directory.CreateDirectory(dir);
            var tsv = new StringBuilder("who\ttTransfer\tswingFoot\tcapPre\tcapT\tcapS\tcapDistT\tprojSwingT\tprojStanceT\tprojSwingS\tprojStanceS\tcmdS\tcomVS\tcopDistS\tminFyFrac\tminGrounded\tswingLen\thitRecent\tfell\n");
            foreach (var x in steps)
            {
                tsv.AppendLine(string.Join('\t', x.Who, Fmt(x.TTransfer, "0.00"), x.SwingFoot, Fmt(x.CapPre), Fmt(x.CapT), Fmt(x.CapS), Fmt(x.CapDistT), Fmt(x.ProjSwingT), Fmt(x.ProjStanceT), Fmt(x.ProjSwingS), Fmt(x.ProjStanceS),
                    Fmt(x.CmdS, "0.00"), Fmt(x.ComVS, "0.00"), Fmt(x.CopDistS), Fmt(x.MinFyFrac, "0.00"), x.MinGrounded, Fmt(x.SwingEnd - x.TSwing, "0.00"), x.HitRecent ? 1 : 0, x.Fell ? 1 : 0));
            }

            File.WriteAllText(dir.TrimEnd((char)47, (char)92) + "_steps.tsv", tsv.ToString());
        }
    }

    private static string Fmt(float v, string f = "0.000") => v.ToString(f, CultureInfo.InvariantCulture);

    private static FallDiag Classify(string who, float t, Sample[] ring, int count, string body, string pair, int seed)
    {
        Sample At(int back) => ring[(count - 1 - back) % RingSize];
        var window = Math.Min(count, 720); // 3 秒
        var swingStart = -1;
        for (var back = 0; back < window - 1; back++)
        {
            if (At(back).Phase == (int)Locomotion.StepPhase.Swing && At(back + 1).Phase != (int)Locomotion.StepPhase.Swing)
            {
                swingStart = back; // 倒れる直前の踏み出し
                break;
            }
        }

        string type;
        string detail;
        if (swingStart < 0)
        {
            (type, detail) = ("型 3", "直前 3 秒に踏み出し（Swing）なし");
        }
        else
        {
            var s0 = At(swingStart);
            var cmdBefore = 0f;
            var n = 0;
            for (var back = swingStart; back < Math.Min(window, swingStart + 60); back++, n++)
            {
                cmdBefore += At(back).Cmd.Length();
            }

            cmdBefore /= Math.Max(1, n);
            var stoppedFor = 0f;
            for (var back = swingStart; back < window; back++)
            {
                if (At(back).Cmd.Length() > 0.05f)
                {
                    break;
                }

                stoppedFor = (back - swingStart) * Dt;
            }

            var errBefore = At(Math.Min(window - 1, swingStart + 240)).CapErr.Length();
            var minGrounded = 99;
            var maxStanceHeel = 0f;
            for (var back = 0; back <= swingStart; back++)
            {
                var s = At(back);
                minGrounded = Math.Min(minGrounded, s.Grounded);
                maxStanceHeel = MathF.Max(maxStanceHeel, s.Swing == 0 ? s.Heel1 : s.Heel0);
            }

            type = stoppedFor >= 0.5f ? "型 1" : "型 2";
            detail = $"踏み出し開始 {Fmt(t - (swingStart * Dt), "0.00")}s（倒れる {Fmt(swingStart * Dt, "0.00")}s 前）遊脚 {s0.Swing} 止まってから {(stoppedFor >= 2.9f ? ">3" : Fmt(stoppedFor, "0.00"))}s 開始前の指令 {Fmt(cmdBefore, "0.00")} 開始時の捕捉誤差 {Fmt(s0.CapErr.Length(), "0.00")} m（1 秒前 {Fmt(errBefore, "0.00")}）荷重 {Fmt(s0.Share0, "0.00")}/{Fmt(s0.Share1, "0.00")} 重心の速さ {Fmt(s0.ComV.Length(), "0.00")} 最少の接地 {minGrounded} 支える足の最大高 {Fmt(maxStanceHeel, "0.00")} m";
        }

        var file = "";
        if (_diagDir is { } dir)
        {
            Directory.CreateDirectory(dir);
            file = Path.Combine(dir, $"{body}_{pair.Replace(':', '-')}_s{seed}_{who}_{t.ToString("0.0", CultureInfo.InvariantCulture)}s_{type.Replace(' ', '_')}.tsv");
            var sb = new StringBuilder();
            sb.AppendLine("t\tcmdX\tcmdZ\tphase\tswing\tgrounded\tcapErrX\tcapErrY\tshare0\tshare1\tFy0\tFy1\tcopFwd\tcopLeft\tcaptureOutside\tghostN\topponentN\tcomVx\tcomVz\theel0\theel1\tchestTilt\tpelvisH\tgroundF\tgroundL\tcmpF\tcmpL\tcapF\tcapL\ttrunkF\ttrunkL\ttrunkV");
            for (var back = Math.Min(count - 1, 720); back >= 0; back -= 5)
            {
                var s = At(back);
                sb.AppendLine(string.Join('\t', Fmt(s.T), Fmt(s.Cmd.X, "0.00"), Fmt(s.Cmd.Y, "0.00"), ((Locomotion.StepPhase)s.Phase).ToString(), s.Swing.ToString(CultureInfo.InvariantCulture),
                    s.Grounded.ToString(CultureInfo.InvariantCulture), Fmt(s.CapErr.X), Fmt(s.CapErr.Y), Fmt(s.Share0, "0.00"), Fmt(s.Share1, "0.00"), Fmt(s.Fy0, "0"), Fmt(s.Fy1, "0"),
                    s.HasCop ? Fmt(s.Cop.X) : "-", s.HasCop ? Fmt(s.Cop.Y) : "-", Fmt(s.CaptureOutside), Fmt(s.Ghost, "0.0"), Fmt(s.Opponent, "0.0"), Fmt(s.ComV.X, "0.00"), Fmt(s.ComV.Y, "0.00"),
                    Fmt(s.Heel0, "0.00"), Fmt(s.Heel1, "0.00"), Fmt(s.ChestTilt, "0.0"), Fmt(s.PelvisHeight, "0.00"), Fmt(s.GroundH.X, "0.00"), Fmt(s.GroundH.Y, "0.00"), Fmt(s.CmpRel.X), Fmt(s.CmpRel.Y), Fmt(s.CaptureRel.X), Fmt(s.CaptureRel.Y), Fmt(s.TrunkH.X, "0.00"), Fmt(s.TrunkH.Y, "0.00"), Fmt(s.TrunkV, "0.00")));
            }

            File.WriteAllText(file, sb.ToString());
        }

        return new FallDiag(who, t, type, detail, file);
    }

    private static void AppendDiags(StringBuilder sb, IReadOnlyList<Row> rows)
    {
        AppendStepStats(sb, [.. rows.SelectMany(r => r.Steps)]);
        var all = rows.SelectMany(r => r.Diags.Select(d => (Row: r, Diag: d))).ToList();
        if (all.Count == 0)
        {
            return;
        }

        sb.AppendLine();
        sb.AppendLine("### 打たれずに倒れた件の型");
        sb.AppendLine();
        foreach (var g in all.GroupBy(x => x.Diag.Type).OrderBy(g => g.Key))
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"- {g.Key}: {g.Count()} 件");
        }

        sb.AppendLine();
        foreach (var (r, d) in all)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"- {r.Body} {r.Pair} 種 {r.Seed} {d.Who} @{d.Time:0.0}s **{d.Type}** {d.Detail} {(d.File.Length > 0 ? $"`{Path.GetFileName(d.File)}`" : "")}");
        }
    }
}
