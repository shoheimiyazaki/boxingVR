using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Bots;

namespace MiniRing.Arena;

/// <summary>
/// <c>boutstat --behav 1</c>: 打たれずに倒れる前の 1 秒に、体が何をしていたか（自分の拳・足の運びの相・指令の向きの変化・基準点と重心のずれ・指令 / 基準 / 重心の道の積分）を数え、
/// 同じ数え方を「倒れなかった 1 秒」にも当てて（基準の率）、倒れた側に偏りがあるかを見る（docs/plans/LOWER_BODY_COMPONENTS_PLAN.md §5.9 E）。
/// あわせて拳が減る理由を切り分ける: 間合いに入った回数・間合いにいた時間・間合いの中で出した拳（間合いは距離のしきい値ごと）。試合を変えない（読むだけ）。
/// </summary>
internal static partial class BoutStat
{
    private static bool _behav;

    /// <summary>構え（立ち姿の足の左右・前後の開き。生成時の足の置き場）の上書き（<c>--stance</c>・<c>--stancelen</c>。null = 体の既定）。</summary>
    private static float? _stanceWidth;

    private static float? _stanceLength;

    /// <summary>窓を、倒れた（検出した）時刻からこの刻み数だけ前へずらす（<c>--behav 秒</c>）。検出時には骨盤がもう 0.5 m を割っていて、直前の 0.3〜0.5 秒は倒れ込みそのものなので、原因の側を見るにはずらす。</summary>
    private static int _behavLag;

    /// <summary>1 秒 = 240 刻み。リングは 2 のべきにせず 256。</summary>
    private const int BehavRing = 512;

    private const int BehavWindow = 240;

    /// <summary>拳の間合いのしきい値（骨盤どうしの水平の距離 [m]）。</summary>
    private static readonly float[] RangeThresholds = [0.9f, 1.1f, 1.3f];

    private readonly record struct BSample(Vector2 Cmd, Vector2 Ref, Vector2 Com, Vector2 CapErr, int Phase, int Steps, int Active, Vector2 ArmP, float Reach, bool Armed, Vector2 RefShift, Vector2 RefOffset, Vector2 RefVel, float Margin, Vector2 EdgeN, Vector2 Fwd, float CmdMargin, float TermPos, float TermVel, float TermRef, float EffMargin, float TermTrunk);

    private sealed record WindowStats(
        string Who,
        float Time,
        float CmdNonzero,
        string CmdClass,
        float PunchActive,
        bool PunchStarted,
        string PunchAtEnd,
        bool HitDealt,
        float ArmReaction,
        float ArmReactionAlign,
        string PhaseAtEnd,
        int StepsStarted,
        float SinceStep,
        float RefComMax,
        float RefComEnd,
        float CapErrMax,
        float CmdNet,
        float RefNet,
        float ComNet,
        float RefPath,
        float ComPath,
        float PathShift,
        float PathOffset,
        float PathVel,
        float PathJump,
        float[] PathByPhase,
        float MarginMin,
        float EdgeFraction,
        float EdgeFront,
        float EdgeBack,
        float EdgeSide,
        float EdgeTowardFall,
        float CmdOutMax,
        float CmdOutMean,
        float TermPos,
        float TermVel,
        float TermRef,
        float EffOutMax,
        float EffOutMean,
        float TermTrunk);

    private sealed class BehavRec
    {
        public List<WindowStats> Falls { get; } = [];

        public List<WindowStats> Rest { get; } = [];

        /// <summary>間合いごとの数え（0 = 赤、1 = 青 を足す）: 入った回数・いた秒・間合いで出した拳・間合いで構えた（拳を出していない）秒。</summary>
        public double[] Entries { get; } = new double[RangeThresholds.Length];

        public double[] InRangeSeconds { get; } = new double[RangeThresholds.Length];

        public double[] PunchesInRange { get; } = new double[RangeThresholds.Length];

        public double[] IdleInRangeSeconds { get; } = new double[RangeThresholds.Length];

        public int PunchStarts { get; set; }

        public double StandingSeconds { get; set; }

        public List<float> StartDistances { get; } = [];

        public double CmdPath { get; set; }

        public double RefPath { get; set; }

        public double ComPath { get; set; }
    }

    /// <summary>1 人 1 試合のあいだ、刻みごとの記録をリングへ足し、倒れた時と 1 秒ごとの窓を数える側。</summary>
    private sealed class BehavTracker
    {
        private Fighter? _f;
        private readonly string _who;
        private readonly float _cmdMax;
        private readonly BSample[] _ring = new BSample[BehavRing];
        private int _count;
        private readonly bool[] _inside = new bool[RangeThresholds.Length];
        private readonly bool[] _wasActive = [false, false];
        private Vector2 _lastRef;
        private Vector2 _lastCom;
        private bool _haveLast;

        public BehavTracker(string who, float cmdMax)
        {
            _who = who;
            _cmdMax = cmdMax;
        }

        public void Update(float dt, Fighter f, BoxerBot? bot, Fighter opponent, bool standing, BehavRec rec)
        {
            if (!ReferenceEquals(f, _f))
            {
                // ラウンドのリセットで世界ごと作り直された: 古い記録は捨てる（窓は 1 秒分たまってから数える）。
                _f = f;
                _count = 0;
                _haveLast = false;
                _wasActive[0] = false;
                _wasActive[1] = false;
                Array.Clear(_inside);
            }

            var c = f.LocomotionLayer?.Components;
            var mv = f.LastCommand.ClampedMove;
            var cmd = new Vector2(mv.X, mv.Z) * _cmdMax;
            var com3 = f.CenterOfMass;
            var com = new Vector2(com3.X, com3.Z);
            var reference = c is { Armed: true } ? c.ReferenceNow : com;
            var active = 0;
            var armP = Vector2.Zero;
            var reach = 0f;
            for (var h = 0; h < 2; h++)
            {
                var hand = h == 0 ? Hand.Left : Hand.Right;
                var on = bot?.CurrentTechnique(hand) is not null;
                if (on)
                {
                    active++;
                }

                if (on && !_wasActive[h])
                {
                    rec.PunchStarts++;
                    var dstart = Distance(f, opponent);
                    rec.StartDistances.Add(dstart);
                    for (var r = 0; r < RangeThresholds.Length; r++)
                    {
                        if (dstart <= RangeThresholds[r])
                        {
                            rec.PunchesInRange[r]++;
                        }
                    }
                }

                _wasActive[h] = on;
                var v = f.GloveVelocity(hand);
                armP += new Vector2(v.X, v.Z) * f.ArmMass(hand);
                var rel = f.GloveCenter(hand) - f.ShoulderPosition(hand);
                reach = MathF.Max(reach, new Vector2(rel.X, rel.Z).Length());
            }

            _ring[_count % BehavRing] = new BSample(cmd, reference, com, c is null ? Vector2.Zero : c.CaptureError, c is null ? 0 : (int)c.StepPhase, c?.Steps ?? 0, active, armP, reach, c?.Armed ?? false, c?.ReferenceParts.Shift ?? Vector2.Zero, c?.ReferenceParts.Offset ?? Vector2.Zero, c?.ReferenceParts.Velocity ?? Vector2.Zero, c?.CmpMargin ?? float.NaN, c?.CmpEdgeNormal ?? Vector2.Zero, Toward(f, opponent), c?.CmdMargin ?? float.NaN, c?.CmpTerms.Position ?? 0f, c?.CmpTerms.Velocity ?? 0f, c?.CmpTerms.Reference ?? 0f, c?.EffMargin ?? float.NaN, c?.TrunkTerm ?? 0f);
            _count++;

            if (standing)
            {
                rec.StandingSeconds += dt;
                var d = Distance(f, opponent);
                for (var r = 0; r < RangeThresholds.Length; r++)
                {
                    var inside = d <= RangeThresholds[r];
                    if (inside)
                    {
                        rec.InRangeSeconds[r] += dt;
                        if (active == 0)
                        {
                            rec.IdleInRangeSeconds[r] += dt;
                        }
                    }

                    if (inside && !_inside[r] && d <= RangeThresholds[r] - 0.05f)
                    {
                        rec.Entries[r]++;
                        _inside[r] = true;
                    }
                    else if (!inside && d > RangeThresholds[r] + 0.05f)
                    {
                        _inside[r] = false;
                    }
                }

                rec.CmdPath += cmd.Length() * dt;
                if (_haveLast)
                {
                    rec.RefPath += (reference - _lastRef).Length();
                    rec.ComPath += (com - _lastCom).Length();
                }
            }

            _lastRef = reference;
            _lastCom = com;
            _haveLast = true;
        }

        /// <summary>体の前（水平の単位ベクトル。相手のほうへ。ボクサーは相手に向き合うので、体の向きの代わりに使う）。</summary>
        private static Vector2 Toward(Fighter a, Fighter b)
        {
            var d = new Vector2(b.PelvisPosition.X - a.PelvisPosition.X, b.PelvisPosition.Z - a.PelvisPosition.Z);
            return d.LengthSquared() > 1e-8f ? Vector2.Normalize(d) : Vector2.Zero;
        }

        private static float Distance(Fighter a, Fighter b) => new Vector2(a.PelvisPosition.X - b.PelvisPosition.X, a.PelvisPosition.Z - b.PelvisPosition.Z).Length();

        public WindowStats? Window(float t, float dt, bool hitDealt)
        {
            if (_count < BehavWindow + _behavLag)
            {
                return null;
            }

            BSample At(int back) => _ring[(_count - 1 - _behavLag - back + (BehavRing * 4)) % BehavRing];
            var nz = 0;
            var activeTicks = 0;
            var started = false;
            var refComMax = 0f;
            var capMax = 0f;
            var cmdNet = Vector2.Zero;
            var refPath = 0f;
            var comPath = 0f;
            float pathShift = 0f, pathOffset = 0f, pathVel = 0f, pathJump = 0f;
            var byPhase = new float[4];
            var marginMin = float.MaxValue;
            var edgeTicks = 0;
            var marginTicks = 0;
            int edgeFront = 0, edgeBack = 0, edgeSide = 0, edgeToward = 0;
            float cmdOutMax = 0f, cmdOutSum = 0f, termPos = 0f, termVel = 0f, termRef = 0f;
            var cmdTicks = 0;
            float effOutMax = 0f, effOutSum = 0f, termTrunk = 0f;
            var effTicks = 0;
            // 窓の終わりから検出の時刻までの重心の動き（倒れ込みの向き。基準の窓では「次の 0.5 秒の動き」で、ほぼ 0）。
            var after = _ring[(_count - 1) % BehavRing].Com - At(0).Com;
            var afterDir = after.Length() > 0.03f ? Vector2.Normalize(after) : Vector2.Zero;
            var maxReaction = 0f;
            var maxAlign = 0f;
            var comEnd = At(0).Com;
            var fallDir = comEnd - At(24).Com;
            fallDir = fallDir.LengthSquared() > 1e-8f ? Vector2.Normalize(fallDir) : Vector2.Zero;
            var prev = At(BehavWindow - 1);
            for (var back = BehavWindow - 2; back >= 0; back--)
            {
                var s = At(back);
                if (s.Cmd.LengthSquared() > 1e-6f)
                {
                    nz++;
                }

                if (s.Active > 0)
                {
                    activeTicks++;
                    if (prev.Active == 0)
                    {
                        started = true;
                    }
                }

                refComMax = MathF.Max(refComMax, (s.Ref - s.Com).Length());
                capMax = MathF.Max(capMax, s.CapErr.Length());
                cmdNet += s.Cmd * dt;
                if (!float.IsNaN(s.EffMargin))
                {
                    var effOutside = MathF.Max(0f, -s.EffMargin);
                    effOutMax = MathF.Max(effOutMax, effOutside);
                    effOutSum += effOutside;
                    termTrunk += s.TermTrunk;
                    effTicks++;
                }

                if (!float.IsNaN(s.CmdMargin))
                {
                    var outside = MathF.Max(0f, -s.CmdMargin);
                    cmdOutMax = MathF.Max(cmdOutMax, outside);
                    cmdOutSum += outside;
                    termPos += s.TermPos;
                    termVel += s.TermVel;
                    termRef += s.TermRef;
                    cmdTicks++;
                }

                if (!float.IsNaN(s.Margin))
                {
                    marginMin = MathF.Min(marginMin, s.Margin);
                    marginTicks++;
                    if (s.Margin < 0.003f)
                    {
                        edgeTicks++;
                        if (s.EdgeN != Vector2.Zero && s.Fwd != Vector2.Zero)
                        {
                            // 縁の外向きの法線を体の座標へ: 前後の成分と横の成分の大きいほう。
                            var along = Vector2.Dot(s.EdgeN, s.Fwd);
                            var across = (s.EdgeN.X * s.Fwd.Y) - (s.EdgeN.Y * s.Fwd.X);
                            if (MathF.Abs(along) >= MathF.Abs(across))
                            {
                                if (along > 0f)
                                {
                                    edgeFront++;
                                }
                                else
                                {
                                    edgeBack++;
                                }
                            }
                            else
                            {
                                edgeSide++;
                            }

                            if (afterDir != Vector2.Zero && Vector2.Dot(s.EdgeN, afterDir) > 0.5f)
                            {
                                edgeToward++;
                            }
                        }
                    }
                }

                var dRef = (s.Ref - prev.Ref).Length();
                refPath += dRef;
                pathShift += (s.RefShift - prev.RefShift).Length();
                pathOffset += (s.RefOffset - prev.RefOffset).Length();
                pathVel += (s.RefVel - prev.RefVel).Length();
                if (dRef > 0.02f)
                {
                    pathJump += dRef;
                }

                byPhase[Math.Clamp(s.Phase, 0, 3)] += dRef;
                comPath += (s.Com - prev.Com).Length();
                if (back + 24 < BehavWindow)
                {
                    // 腕の運動量の変化の割合（0.1 秒の差）の逆 = 体が腕から受ける水平の力 [N]。
                    var pastArm = At(back + 24).ArmP;
                    var force = -(s.ArmP - pastArm) / (24f * dt);
                    var mag = force.Length();
                    if (mag > maxReaction)
                    {
                        maxReaction = mag;
                        maxAlign = fallDir == Vector2.Zero || mag < 1e-3f ? 0f : Vector2.Dot(force / mag, fallDir);
                    }
                }

                prev = s;
            }

            var first = At(BehavWindow - 1);
            var last = At(0);

            // 指令の向きの変化: 0.25 秒おきの指令の向きの間の角度。反転 > 120°、横へ 45〜120°、始め（0 → 動く）、止め（動く → 0）。
            var cls = "指令なし";
            var rank = 0;
            for (var back = BehavWindow - 1; back >= 60; back--)
            {
                var a = At(back).Cmd;
                var b = At(back - 60).Cmd;
                var an = a.LengthSquared() > 1e-6f;
                var bn = b.LengthSquared() > 1e-6f;
                var (name, r) = (an, bn) switch
                {
                    (true, true) => Angle(a, b) switch { > 120f => ("反転", 4), > 45f => ("横へ", 3), _ => ("一定", 1) },
                    (false, true) => ("始め", 2),
                    (true, false) => ("止め", 2),
                    _ => ("指令なし", 0),
                };
                if (r > rank)
                {
                    (cls, rank) = (name, r);
                }
            }

            // 窓の終わりの拳: 出している手があるなら、手の伸びの変化（0.1 秒）で伸ばす・戻す。
            var punchEnd = last.Active == 0 ? (activeTicks > 0 ? "出し終え" : "なし") : (last.Reach - At(24).Reach > 0.03f ? "伸ばす" : last.Reach - At(24).Reach < -0.03f ? "戻す" : "止まり");

            var lastStart = -1;
            var steps0 = first.Steps;
            for (var back = BehavWindow - 2; back >= 0; back--)
            {
                if (At(back).Steps > At(back + 1).Steps)
                {
                    lastStart = back;
                }
            }

            var phaseName = last.Phase switch { 0 => "立ち", 1 => "移し", 2 => "遊び", 3 => "着地", _ => "?" };
            return new WindowStats(_who, t, nz / (float)BehavWindow, cls, activeTicks / (float)BehavWindow, started, punchEnd, hitDealt, maxReaction, maxAlign, phaseName, last.Steps - steps0,
                lastStart < 0 ? 9f : lastStart * dt, refComMax, (last.Ref - last.Com).Length(), capMax, cmdNet.Length(), (last.Ref - first.Ref).Length(), (last.Com - first.Com).Length(), refPath, comPath, pathShift, pathOffset, pathVel, pathJump, byPhase, marginMin == float.MaxValue ? float.NaN : marginMin, marginTicks == 0 ? float.NaN : edgeTicks / (float)marginTicks,
                edgeTicks == 0 ? float.NaN : edgeFront / (float)edgeTicks, edgeTicks == 0 ? float.NaN : edgeBack / (float)edgeTicks, edgeTicks == 0 ? float.NaN : edgeSide / (float)edgeTicks,
                edgeTicks == 0 || afterDir == Vector2.Zero ? float.NaN : edgeToward / (float)edgeTicks,
                cmdTicks == 0 ? float.NaN : cmdOutMax, cmdTicks == 0 ? float.NaN : cmdOutSum / cmdTicks,
                cmdTicks == 0 ? float.NaN : termPos / cmdTicks, cmdTicks == 0 ? float.NaN : termVel / cmdTicks, cmdTicks == 0 ? float.NaN : termRef / cmdTicks,
                effTicks == 0 ? float.NaN : effOutMax, effTicks == 0 ? float.NaN : effOutSum / effTicks, effTicks == 0 ? float.NaN : termTrunk / effTicks);
        }

        private static float Angle(Vector2 a, Vector2 b) => MathF.Acos(Math.Clamp(Vector2.Dot(Vector2.Normalize(a), Vector2.Normalize(b)), -1f, 1f)) * 180f / MathF.PI;
    }

    private static void AppendBehav(StringBuilder sb, IReadOnlyList<Row> rows)
    {
        var recs = rows.Where(r => r.Behav is not null).ToList();
        if (recs.Count == 0)
        {
            return;
        }

        var inv = CultureInfo.InvariantCulture;
        sb.AppendLine();
        sb.AppendLine(CultureInfo.InvariantCulture, $"### 倒れる前の 1 秒（打たれずに倒れた件 ／ 倒れなかった 1 秒の窓との比べ。窓の終わりは倒れを検出した {_behavLag / 240f:0.00} 秒前）");
        foreach (var g in recs.GroupBy(r => (r.Body, r.Pair)))
        {
            var falls = g.SelectMany(r => r.Behav!.Falls).ToList();
            var rest = g.SelectMany(r => r.Behav!.Rest).ToList();
            sb.AppendLine();
            sb.AppendLine(inv, $"#### {g.Key.Body} {g.Key.Pair}（倒れた {falls.Count} 件 ／ 基準の窓 {rest.Count} 件）");
            sb.AppendLine();
            sb.AppendLine("| 見る量 | 区分 | 倒れる前の 1 秒 | 割合 | 基準の窓 | 割合 | 倍率 |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            void Cat(string title, Func<WindowStats, string> key)
            {
                var names = falls.Select(key).Concat(rest.Select(key)).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
                foreach (var n in names)
                {
                    var a = falls.Count(w => key(w) == n);
                    var b = rest.Count(w => key(w) == n);
                    var pa = falls.Count == 0 ? 0 : a / (double)falls.Count;
                    var pb = rest.Count == 0 ? 0 : b / (double)rest.Count;
                    sb.AppendLine(inv, $"| {title} | {n} | {a} | {pa:P0} | {b} | {pb:P0} | {(pb > 0 ? (pa / pb).ToString("0.00", inv) : "-")} |");
                }
            }

            Cat("指令の向きの変化", w => w.CmdClass);
            Cat("足の運びの相（窓の終わり）", w => w.PhaseAtEnd);
            Cat("踏み出しの回数（窓の中）", w => w.StepsStarted >= 3 ? "3 以上" : w.StepsStarted.ToString(inv));
            Cat("最後の踏み出しから", w => w.SinceStep >= 9f ? "窓の中に無い" : w.SinceStep < 0.3f ? "0.3 秒内" : w.SinceStep < 0.6f ? "0.3〜0.6 秒" : "0.6 秒より前");
            Cat("自分の拳（窓の終わり）", w => w.PunchAtEnd);
            Cat("拳を出していた割合", w => w.PunchActive <= 0f ? "0" : w.PunchActive < 0.25f ? "〜25%" : w.PunchActive < 0.6f ? "25〜60%" : "60% 以上");
            Cat("窓の中で拳を出し始めた", w => w.PunchStarted ? "あり" : "なし");
            Cat("拳が当たっていた（窓の中）", w => w.HitDealt ? "当てていた" : "当てていない");
            Cat("腕の反力（最大）", w => w.ArmReaction < 100f ? "100N 未満" : w.ArmReaction < 300f ? "100〜300N" : w.ArmReaction < 600f ? "300〜600N" : "600N 以上");
            Cat("基準点と重心のずれ（最大）", w => w.RefComMax < 0.10f ? "10cm 未満" : w.RefComMax < 0.20f ? "10〜20cm" : w.RefComMax < 0.30f ? "20〜30cm" : "30cm 以上");
            Cat("圧力中心の余裕（窓の中の最小。CMP から着いた足裏の凸包の縁まで）", w => float.IsNaN(w.MarginMin) ? "不明" : w.MarginMin < 0f ? "外（負）" : w.MarginMin < 0.01f ? "0〜1cm" : w.MarginMin < 0.02f ? "1〜2cm" : w.MarginMin < 0.04f ? "2〜4cm" : "4cm 以上");
            Cat("捕捉誤差（最大）", w => w.CapErrMax < 0.10f ? "10cm 未満" : w.CapErrMax < 0.20f ? "10〜20cm" : w.CapErrMax < 0.30f ? "20〜30cm" : "30cm 以上");
            sb.AppendLine();
            static string MeanEdge(IEnumerable<WindowStats> ws)
            {
                var vs = ws.Where(w => !float.IsNaN(w.EdgeFraction)).Select(w => w.EdgeFraction).ToList();
                return vs.Count == 0 ? "-" : vs.Average().ToString("P1", CultureInfo.InvariantCulture);
            }

            static string MeanMargin(IEnumerable<WindowStats> ws)
            {
                var vs = ws.Where(w => !float.IsNaN(w.MarginMin)).Select(w => w.MarginMin * 100f).ToList();
                return vs.Count == 0 ? "-" : vs.Average().ToString("0.00", CultureInfo.InvariantCulture);
            }

            string Mean(IEnumerable<WindowStats> ws, Func<WindowStats, float> f) => ws.Any() ? ws.Average(f).ToString("0.000", inv) : "-";
            sb.AppendLine("| 窓の中の積分 [m] | 倒れる前 | 基準の窓 |");
            sb.AppendLine("|---|---|---|");
            sb.AppendLine(inv, $"| 指令の正味 \\|∫cmd dt\\| | {Mean(falls, w => w.CmdNet)} | {Mean(rest, w => w.CmdNet)} |");
            sb.AppendLine(inv, $"| 基準点の正味 \\|Δref\\| | {Mean(falls, w => w.RefNet)} | {Mean(rest, w => w.RefNet)} |");
            sb.AppendLine(inv, $"| 重心の正味 \\|ΔCoM\\| | {Mean(falls, w => w.ComNet)} | {Mean(rest, w => w.ComNet)} |");
            sb.AppendLine(inv, $"| 基準点の道のり | {Mean(falls, w => w.RefPath)} | {Mean(rest, w => w.RefPath)} |");
            sb.AppendLine(inv, $"| 圧力中心の余裕（窓の中の最小）の平均 [cm]、拳なしの窓 | {MeanMargin(falls.Where(w => w.PunchActive <= 0f))} | {MeanMargin(rest.Where(w => w.PunchActive <= 0f))} |");
            sb.AppendLine(inv, $"| 〃 拳ありの窓 | {MeanMargin(falls.Where(w => w.PunchActive > 0f))} | {MeanMargin(rest.Where(w => w.PunchActive > 0f))} |");
            sb.AppendLine(inv, $"| 圧力中心が縁（3 mm 以内）にあった刻みの割合、拳なしの窓 | {MeanEdge(falls.Where(w => w.PunchActive <= 0f))} | {MeanEdge(rest.Where(w => w.PunchActive <= 0f))} |");
            sb.AppendLine(inv, $"| 〃 拳ありの窓 | {MeanEdge(falls.Where(w => w.PunchActive > 0f))} | {MeanEdge(rest.Where(w => w.PunchActive > 0f))} |");
            // 縁に張り付いた刻みの内訳（縁の外向きの法線を相手のほうを前とする体の座標へ）。窓ごとの割合の平均。
            static string MeanOf(IEnumerable<WindowStats> ws, Func<WindowStats, float> f)
            {
                var vs = ws.Select(f).Where(x => !float.IsNaN(x)).ToList();
                return vs.Count == 0 ? "-" : vs.Average().ToString("P0", CultureInfo.InvariantCulture);
            }

            foreach (var (label, punch) in new[] { ("拳なしの窓", false), ("拳ありの窓", true) })
            {
                IEnumerable<WindowStats> Sel(List<WindowStats> ws) => ws.Where(w => (w.PunchActive > 0f) == punch);
                sb.AppendLine(inv, $"| 縁の向き（縁にいた刻みのうち）前の縁、{label} | {MeanOf(Sel(falls), w => w.EdgeFront)} | {MeanOf(Sel(rest), w => w.EdgeFront)} |");
                sb.AppendLine(inv, $"| 〃 後ろの縁、{label} | {MeanOf(Sel(falls), w => w.EdgeBack)} | {MeanOf(Sel(rest), w => w.EdgeBack)} |");
                sb.AppendLine(inv, $"| 〃 横の縁（左右）、{label} | {MeanOf(Sel(falls), w => w.EdgeSide)} | {MeanOf(Sel(rest), w => w.EdgeSide)} |");
                sb.AppendLine(inv, $"| 〃 倒れ込みの向きを向いた縁（法線と重心の動きの余弦 > 0.5。基準の窓は次の 0.5 秒の動きで、動きが小さい窓は数えない）、{label} | {MeanOf(Sel(falls), w => w.EdgeTowardFall)} | {MeanOf(Sel(rest), w => w.EdgeTowardFall)} |");
            }

            // 指令の CMP が着いた足裏の凸包の外へ出る距離と、指令の項ごとの大きさ（窓ごとの平均 / 最大の窓ごとの分布）。
            sb.AppendLine();
            sb.AppendLine("| 指令の CMP の凸包の外（窓の中。cm） | 倒れる前・拳なし | 倒れる前・拳あり | 基準・拳なし | 基準・拳あり |");
            sb.AppendLine("|---|---|---|---|---|");
            var groups = new[] { falls.Where(w => w.PunchActive <= 0f).ToList(), falls.Where(w => w.PunchActive > 0f).ToList(), rest.Where(w => w.PunchActive <= 0f).ToList(), rest.Where(w => w.PunchActive > 0f).ToList() };
            string Row(string title, Func<List<WindowStats>, string> f) => $"| {title} | {string.Join(" | ", groups.Select(f))} |";
            string Avg(List<WindowStats> ws, Func<WindowStats, float> f, float scale = 100f)
            {
                var vs = ws.Select(f).Where(x => !float.IsNaN(x)).ToList();
                return vs.Count == 0 ? "-" : (vs.Average() * scale).ToString("0.00", inv);
            }

            string Share(List<WindowStats> ws, Func<WindowStats, float> pick, Func<float, bool> test)
            {
                var vs = ws.Select(pick).Where(x => !float.IsNaN(x)).ToList();
                return vs.Count == 0 ? "-" : (vs.Count(test) / (double)vs.Count).ToString("P0", inv);
            }

            sb.AppendLine(Row("窓の数", ws => ws.Count.ToString(inv)));
            foreach (var (name, max, mean) in new (string, Func<WindowStats, float>, Func<WindowStats, float>)[] { ("CMP（捕捉点の戻しだけ）", w => w.CmdOutMax, w => w.CmdOutMean), ("合力の作用点（F4 の胴のモーメント込み）", w => w.EffOutMax, w => w.EffOutMean) })
            {
                sb.AppendLine(Row($"{name}: 窓の最大の外れ 平均", ws => Avg(ws, max)));
                sb.AppendLine(Row("〃 窓の平均の外れ 平均", ws => Avg(ws, mean)));
                sb.AppendLine(Row("〃 最大の外れが 0（内側）の窓の割合", ws => Share(ws, max, x => x <= 0f)));
                sb.AppendLine(Row("〃 0〜2 cm の窓", ws => Share(ws, max, x => x > 0f && x <= 0.02f)));
                sb.AppendLine(Row("〃 2〜5 cm の窓", ws => Share(ws, max, x => x > 0.02f && x <= 0.05f)));
                sb.AppendLine(Row("〃 5〜10 cm の窓", ws => Share(ws, max, x => x > 0.05f && x <= 0.10f)));
                sb.AppendLine(Row("〃 10〜20 cm の窓", ws => Share(ws, max, x => x > 0.10f && x <= 0.20f)));
                sb.AppendLine(Row("〃 20 cm 超の窓", ws => Share(ws, max, x => x > 0.20f)));
            }

            sb.AppendLine(Row("項: F4 の胴のモーメントが作用点をずらす大きさ 平均 [cm]", ws => Avg(ws, w => w.TermTrunk)));
            sb.AppendLine(Row("項: 重心の位置の誤差 (k/ω)(c − ξ_ref) の大きさ 平均 [cm]", ws => Avg(ws, w => w.TermPos)));
            sb.AppendLine(Row("項: 重心の速さ (1 + k/ω)(ξ − c) の大きさ 平均 [cm]", ws => Avg(ws, w => w.TermVel)));
            sb.AppendLine(Row("項: 参照の速さ ξ̇_ref/ω の大きさ 平均 [cm]", ws => Avg(ws, w => w.TermRef)));
            sb.AppendLine();
            sb.AppendLine("| 窓の中の積分 [m]（続き） | 倒れる前 | 基準の窓 |");
            sb.AppendLine("|---|---|---|");
            sb.AppendLine(inv, $"| 重心の道のり | {Mean(falls, w => w.ComPath)} | {Mean(rest, w => w.ComPath)} |");
            sb.AppendLine(inv, $"| 基準点の道のりの内訳: 置き場の項（足裏の中心の間 / 立つ基準）の動き | {Mean(falls, w => w.PathShift)} | {Mean(rest, w => w.PathShift)} |");
            sb.AppendLine(inv, $"| 〃 指令の積分（offset）の動き（着地の取り直しの跳びを含む） | {Mean(falls, w => w.PathOffset)} | {Mean(rest, w => w.PathOffset)} |");
            sb.AppendLine(inv, $"| 〃 速さの項（v/ω）の動き | {Mean(falls, w => w.PathVel)} | {Mean(rest, w => w.PathVel)} |");
            sb.AppendLine(inv, $"| 〃 1 刻みで 2 cm 超跳んだ分（相の切り替え・着地の取り直し） | {Mean(falls, w => w.PathJump)} | {Mean(rest, w => w.PathJump)} |");
            foreach (var (ph, name) in new[] { (0, "立ち"), (1, "移し"), (2, "遊び"), (3, "着地") })
            {
                sb.AppendLine(inv, $"| 〃 相「{name}」の間の動き | {Mean(falls, w => w.PathByPhase[ph])} | {Mean(rest, w => w.PathByPhase[ph])} |");
            }
            sb.AppendLine(inv, $"| 腕の反力が倒れる向きに揃う度合い（最大の反力の向きの余弦） | {Mean(falls, w => w.ArmReactionAlign)} | {Mean(rest, w => w.ArmReactionAlign)} |");
            sb.AppendLine(inv, $"| 基準点と重心のずれ（窓の終わり）[m] | {Mean(falls, w => w.RefComEnd)} | {Mean(rest, w => w.RefComEnd)} |");

            var all = g.Select(r => r.Behav!).ToList();
            var cmdPath = all.Sum(b => b.CmdPath);
            sb.AppendLine();
            sb.AppendLine(inv, $"試合全体（立っていた間）: 指令の道のり {cmdPath:0.0} m ／ 基準点の道のり {all.Sum(b => b.RefPath):0.0} m ／ 重心の道のり {all.Sum(b => b.ComPath):0.0} m（重心 / 指令 = {(cmdPath > 0 ? all.Sum(b => b.ComPath) / cmdPath : 0):0.00}）。");
            sb.AppendLine();
            sb.AppendLine("#### 拳が減る理由の切り分け（間合いごと。赤と青を足す）");
            sb.AppendLine();
            var starts = all.Sum(b => b.PunchStarts);
            var standing = all.Sum(b => b.StandingSeconds);
            sb.AppendLine(inv, $"出した拳（手ごとの打ち始め）{starts} ／ 立っていた秒 {standing:0} ／ 立っている 1 秒あたり {starts / Math.Max(1.0, standing):0.000} 発");
            var dist = all.SelectMany(b => b.StartDistances).OrderBy(x => x).ToList();
            if (dist.Count > 0)
            {
                sb.AppendLine(inv, $"打ち始めの相手との距離 [m]（骨盤どうし）: 25% {dist[dist.Count / 4]:0.00} ／ 中央 {dist[dist.Count / 2]:0.00} ／ 75% {dist[dist.Count * 3 / 4]:0.00}");
            }

            sb.AppendLine();
            sb.AppendLine("| 間合い [m] | 入った回数 | いた秒 | 1 回あたりいた秒 | 間合いで出した拳 | 入るたびの拳 | いた 1 秒あたりの拳 | 構えていた（拳を出していない）秒の割合 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            for (var r = 0; r < RangeThresholds.Length; r++)
            {
                var entries = all.Sum(b => b.Entries[r]);
                var secs = all.Sum(b => b.InRangeSeconds[r]);
                var pr = all.Sum(b => b.PunchesInRange[r]);
                var idle = all.Sum(b => b.IdleInRangeSeconds[r]);
                sb.AppendLine(inv, $"| ≤ {RangeThresholds[r]:0.0} | {entries:0} | {secs:0} | {secs / Math.Max(1.0, entries):0.00} | {pr:0} | {pr / Math.Max(1.0, entries):0.00} | {pr / Math.Max(1.0, secs):0.00} | {idle / Math.Max(1.0, secs):P0} |");
            }
        }
    }
}
