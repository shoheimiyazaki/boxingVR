using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.Arena;

/// <summary>
/// 剣士どうしが胸の付くほど近づく理由を測る（docs/plans/SWORD_LUNGE_PLAN.md §10。試合を変えない、読むだけ）。
/// 両方が立っている歩ごとに、胸と胸の水平距離 d・剣先が触れる距離（自分の切っ先の出 + 相手の切っ先の出）・両方の胸の相手への近づく速さ・
/// ボットの状態（待つ・詰める・打つ・踏み込んで打つ・守る・下がる・武器なし）を取り、
/// 間合いの内側（d が剣先の触れる距離より近い）・近間（d が <c>--close</c> より近い）にいた時間の割合と、近間へ入った時に距離を詰めたのはどちらのどの状態か
/// （入る前 1 秒の、それぞれの胸の近づいた道のり）を数える。<c>--series x.tsv</c> で時系列を書く（<c>py -3 tools/closeplot.py</c> で絵）。
/// </summary>
internal static class CloseLab
{
    private static readonly string[] States = ["待つ", "詰める", "打つ", "踏み込んで打つ", "守る", "下がる", "間合いを保つ", "武器なし"];

    private sealed class Tally
    {
        public float Standing { get; set; }

        /// <summary>そのうち、自分が武器を握っていなかった時間 [s]（失った・折れて捨てた・初めから素手）。</summary>
        public float Unarmed { get; set; }
        public float Inside { get; set; }
        public float Close { get; set; }
        public int Entries { get; set; }
        public Dictionary<string, float> InsideByState { get; } = [];
        public Dictionary<string, float> CloseByState { get; } = [];
        public Dictionary<string, float> ApproachByState { get; } = []; // 近間へ入る前 1 秒に、この選手の胸が相手へ近づいた道のり [m]（状態ごと）
        public float Approach { get; set; }

        /// <summary>相手が武器を失い自分は握っている間の時間 [s]・その間に間合いの内側にいた時間 [s]・自分の武器が相手を削ったセルと、その時の胸と胸の距離 [m]。</summary>
        public float Ahead { get; set; }

        public float AheadInside { get; set; }

        public float AheadClose { get; set; }

        /// <summary>そのうち、相手の拳が踏み込まずに届く距離（相手の腕の長さ × 肩から拳の届く比）より内にいた時間 [s]。</summary>
        public float AheadFist { get; set; }

        /// <summary>そのうち、背中側のロープまでが自分の腕の長さより近かった時間 [s]（ロープを背負った）。</summary>
        public float AheadRopes { get; set; }

        public int AheadCells { get; set; }

        public List<float> AheadCutDistance { get; } = [];

        /// <summary>そのうち、自分の武器が相手に触れた歩ごと（削れの無い当たりも）: 胸と胸の距離 [m]・削ったセル・当たりの速さ [m/s]・刃の上の位置（0 = 握り、1 = 先）。</summary>
        public List<(float D, int Cells, float Speed, float Along)> AheadContacts { get; } = [];

        /// <summary>自分の武器が自分の体を削ったセル（立っていない歩も。<see cref="BoxingGame.SelfTouches"/>）。</summary>
        public int SelfCells { get; set; }

        /// <summary>自傷のセルを、そのとき出していた技（技でなければ状態）ごとに。</summary>
        public Dictionary<string, int> SelfBy { get; } = [];

        /// <summary>出し終えた・捨てた技の、出してから終わるまでの時間 [s]（ダウンを数えている間は除く: その間ボットは読まれず、技は止まったまま残る）と、型の時間 ÷ 時計の速さ。</summary>
        public List<(float Took, float Form)> Durations { get; } = [];

        public (MiniRing.Motion.MotionTechnique? Technique, float Took) Running { get; set; }

        /// <summary>自傷のセルを、削られた部位ごとに。</summary>
        public Dictionary<string, int> SelfByPart { get; } = [];

        /// <summary>自傷のセルのうち、自分の武器が相手の体を打ってから <see cref="ReboundSeconds"/> 秒の内（打った跳ね返り・押し返し）。</summary>
        public int SelfAfterHit { get; set; }

        /// <summary>最後に自分の武器が相手の体を打った時刻 [s]（その試合の中。無ければ負の無限）。</summary>
        public float LastHitAt { get; set; } = float.NegativeInfinity;
    }

    /// <summary>自傷を「打った跳ね返り」と数える、相手の体を打ってからの時間 [s]（刃が相手に止められて返ってくる時間の目安）。</summary>
    private const float ReboundSeconds = 0.25f;

    public static int Run(Options o)
    {
        var chars = o.List("chars", ["jin", "konrad"]).Select(CharacterRoster.Get).ToList();
        if (chars.Count != 2)
        {
            throw new ArgumentException("--chars は 2 人（赤,青）。");
        }

        var bouts = o.Int("bouts", 4, min: 1);
        var seconds = o.Float("seconds", 60f, min: 1f);
        var seed = o.Int("seed", 1);
        var close = o.Float("close", 0.7f, min: 0.1f);
        var c = CultureInfo.InvariantCulture;
        var tallies = new Dictionary<string, Tally>();
        var lost = new List<string>();
        var series = o.Get("series") is { } seriesPath ? new StringBuilder("bout\tt\td\ttouch\tred_v\tblue_v\tred_state\tblue_state\tred_technique\tblue_technique\tred_hits\tblue_hits\tred_ropes\tblue_ropes\n") : null;
        foreach (var (red, blue) in new[] { (chars[0], chars[1]), (chars[1], chars[0]) })
        {
            for (var b = 0; b < bouts; b++)
            {
                var r = Get(tallies, red.Id);
                var bl = Get(tallies, blue.Id);
                r.LastHitAt = float.NegativeInfinity;
                bl.LastHitAt = float.NegativeInfinity;
                var window = new Queue<(float Dt, string RedState, float RedApproach, string BlueState, float BlueApproach)>();
                var wasClose = false;
                var unarmedRed = false;
                var unarmedBlue = false;
                var bout = $"{red.Id}-{blue.Id}-{seed + b}";
                MaaiLab.RunBout(red, blue, seed + b, seconds, referee: true, onStep: (game, now) =>
                {
                    var dt = MaaiLab.StepDt;
                    var counting = game.Player.IsKnockedDown || game.Cpu.IsKnockedDown;
                    foreach (var (control, tally) in new[] { (game.PlayerControl, r), (game.CpuControl, bl) })
                    {
                        var sword = SwordOf(control);
                        var now_ = sword?.Current;
                        if (!ReferenceEquals(now_, tally.Running.Technique))
                        {
                            if (tally.Running.Technique is { } ended)
                            {
                                tally.Durations.Add((tally.Running.Took, ended.Motion.Duration / (sword?.Rate ?? 1f)));
                            }

                            tally.Running = (now_, 0f);
                        }
                        else if (now_ is not null && !counting)
                        {
                            tally.Running = (now_, tally.Running.Took + dt);
                        }
                    }

                    foreach (var hit in game.WeaponHits)
                    {
                        (hit.Attacker == game.Player ? r : bl).LastHitAt = now;
                    }

                    foreach (var cut in game.SelfTouches)
                    {
                        var mine = cut.Fighter == game.Player ? r : bl;
                        mine.SelfCells += cut.Removed;
                        mine.SelfByPart[cut.Part.ToString()] = mine.SelfByPart.GetValueOrDefault(cut.Part.ToString()) + cut.Removed;
                        if (now - mine.LastHitAt <= ReboundSeconds)
                        {
                            mine.SelfAfterHit += cut.Removed;
                        }
                        var control = cut.Fighter == game.Player ? game.PlayerControl : game.CpuControl;
                        var other = cut.Fighter == game.Player ? game.Cpu : game.Player;
                        var doing = (cut.Fighter.State != FighterState.Standing ? "倒れている" : SwordOf(control)?.Current?.Name ?? StateOf(control))
                            + (other.State != FighterState.Standing ? "（相手が倒れている）" : "");
                        mine.SelfBy[doing] = mine.SelfBy.GetValueOrDefault(doing) + cut.Removed;
                    }

                    unarmedRed = NoteDisarm(lost, bout, red.Id, now, game.Player, game.PlayerControl, game.PlayerSense, unarmedRed);
                    unarmedBlue = NoteDisarm(lost, bout, blue.Id, now, game.Cpu, game.CpuControl, game.CpuSense, unarmedBlue);
                    if (game.Player.State != FighterState.Standing || game.Cpu.State != FighterState.Standing)
                    {
                        window.Clear();
                        wasClose = false;
                        return;
                    }

                    var toBlue = game.Cpu.ChestPosition - game.Player.ChestPosition;
                    toBlue.Y = 0f;
                    var d = toBlue.Length();
                    if (d < 1e-3f)
                    {
                        return;
                    }

                    var face = toBlue / d;
                    var touch = TipOut(game.PlayerSense, game.Player.ChestPosition, face) + TipOut(game.CpuSense, game.Cpu.ChestPosition, -face);
                    var redV = Vector3.Dot(Flat(game.Player.CenterOfMassVelocity), face);
                    var blueV = Vector3.Dot(Flat(game.Cpu.CenterOfMassVelocity), -face);
                    var redState = StateOf(game.PlayerControl);
                    var blueState = StateOf(game.CpuControl);
                    var inside = float.IsFinite(touch) && d < touch;
                    // 片方だけが武器を失った間: 握っている側が、自分の届く距離（自分の切っ先の出 + 相手の拳の出）より内へ入られた時間と、斬った量・距離。
                    var redUnarmed = game.PlayerSense.SelfArmed != true;
                    var blueUnarmed = game.CpuSense.SelfArmed != true;
                    foreach (var (t, self, selfUnarmed, otherUnarmed, mineOut, theirOut, theirArm, weapon, selfSense, toward) in new[]
                    {
                        (r, game.Player, redUnarmed, blueUnarmed, TipOut(game.PlayerSense, game.Player.ChestPosition, face), FistOut(game.PlayerSense, game.Cpu.ChestPosition, -face), game.CpuSense.ArmReach, game.PlayerSense.SelfWeapon, game.PlayerSense, face),
                        (bl, game.Cpu, blueUnarmed, redUnarmed, TipOut(game.CpuSense, game.Cpu.ChestPosition, -face), FistOut(game.CpuSense, game.Player.ChestPosition, face), game.PlayerSense.ArmReach, game.CpuSense.SelfWeapon, game.CpuSense, -face),
                    })
                    {
                        if (selfUnarmed || !otherUnarmed || !float.IsFinite(mineOut))
                        {
                            continue;
                        }

                        t.Ahead += dt;
                        t.AheadInside += d < mineOut + theirOut ? dt : 0f;
                        t.AheadClose += d < close ? dt : 0f;
                        t.AheadFist += d < theirArm * WeaponDefense.ShoulderReach ? dt : 0f;
                        // 背中側（相手と反対）のロープまでの残り（BoxerBot.RopeBehind: 2 腕で 0、0 で 1）が腕の長さより近い = Behind > 0.5。
                        t.AheadRopes += BoxerBot.RopeBehind(selfSense.Self.Origin, toward, Vector3.Cross(Vector3.UnitY, toward), selfSense.ArmReach, selfSense.Arena).Behind > 0.5f ? dt : 0f;
                        foreach (var hit in game.WeaponHits.Where(h => h.Attacker == self && h.Cells > 0))
                        {
                            t.AheadCells += hit.Cells;
                            t.AheadCutDistance.Add(d);
                        }

                        foreach (var hit in game.WeaponHits.Where(h => h.Attacker == self))
                        {
                            var along = weapon.Reach > 0f ? Vector3.Dot(hit.Point - weapon.Grip, weapon.Blade) / weapon.Reach : float.NaN;
                            t.AheadContacts.Add((d, hit.Cells, hit.Speed, along));
                        }
                    }

                    var isClose = d < close;
                    foreach (var (t, state, isInside) in new[] { (r, redState, inside), (bl, blueState, inside) })
                    {
                        t.Standing += dt;
                        t.Unarmed += state == "武器なし" ? dt : 0f;
                        if (isInside)
                        {
                            t.Inside += dt;
                            t.InsideByState[state] = t.InsideByState.GetValueOrDefault(state) + dt;
                        }

                        if (isClose)
                        {
                            t.Close += dt;
                            t.CloseByState[state] = t.CloseByState.GetValueOrDefault(state) + dt;
                        }
                    }

                    window.Enqueue((dt, redState, MathF.Max(0f, redV) * dt, blueState, MathF.Max(0f, blueV) * dt));
                    while (window.Count > (int)(1f / dt))
                    {
                        window.Dequeue();
                    }

                    if (isClose && !wasClose)
                    {
                        r.Entries++;
                        bl.Entries++;
                        foreach (var w in window)
                        {
                            r.Approach += w.RedApproach;
                            r.ApproachByState[w.RedState] = r.ApproachByState.GetValueOrDefault(w.RedState) + w.RedApproach;
                            bl.Approach += w.BlueApproach;
                            bl.ApproachByState[w.BlueState] = bl.ApproachByState.GetValueOrDefault(w.BlueState) + w.BlueApproach;
                        }
                    }

                    wasClose = isClose;
                    foreach (var (control, weapon) in new[] { (game.PlayerControl, game.PlayerSense.SelfWeapon), (game.CpuControl, game.CpuSense.SelfWeapon) })
                    {
                        if (control is not null && weapon.Held && weapon.Blade.LengthSquared() > 0.5f)
                        {
                            BladeSpin[control] = LastBlade.TryGetValue(control, out var before) ? MathF.Acos(Math.Clamp(Vector3.Dot(before, weapon.Blade), -1f, 1f)) / dt : 0f;
                            LastBlade[control] = weapon.Blade;
                            GripSpeed[control] = LastGrip.TryGetValue(control, out var was) ? Vector3.Distance(was, weapon.Grip) / dt : 0f;
                            LastGrip[control] = weapon.Grip;
                        }
                    }

                    series?.Append(string.Create(c, $"{bout}\t{now:0.000}\t{d:0.000}\t{touch:0.000}\t{redV:0.000}\t{blueV:0.000}\t{redState}\t{blueState}\t{Technique(game.PlayerControl)}\t{Technique(game.CpuControl)}\t{game.WeaponHits.Count(h => h.Attacker == game.Player)}\t{game.WeaponHits.Count(h => h.Attacker == game.Cpu)}\t{Pinned(game.PlayerControl, game.PlayerSense, face)}\t{Pinned(game.CpuControl, game.CpuSense, -face)}\n"));
                });
                Console.WriteLine($"[{bout}] done");
            }
        }

        var sb = new StringBuilder();
        sb.AppendLine(string.Create(c, $"# 剣士どうしの近さ（{chars[0].Id} 対 {chars[1].Id}、赤青を入れ替えて各 {bouts} 試合 × {seconds:0} 秒、種 {seed}〜、PhysicsVersion {Fighter.PhysicsVersion}・LogicVersion {BoxerBot.LogicVersion}）"));
        sb.AppendLine();
        sb.AppendLine(string.Create(c, $"両方が立っている歩だけ。間合いの内側 = 胸と胸の距離が、その歩の剣先が触れる距離（両方の切っ先の出の和）より近い。近間 = 胸と胸が {close:0.00} m より近い。"));
        sb.AppendLine("近づいた道のり = 近間へ入った各回の、入る前 1 秒にその選手の胸が相手の方へ動いた道のり（離れる向きは 0）の和。状態ごとの内訳つき。");
        sb.AppendLine();
        sb.AppendLine("| 選手 | 立っている [s] | 間合いの内側 | 近間 | 近間へ入った回 | 近づいた道のり [m] | 自傷のセル | 武器なし [s] |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|");
        foreach (var (id, t) in tallies)
        {
            sb.AppendLine(string.Create(c, $"| {id} | {t.Standing:0} | {Pct(t.Inside, t.Standing)} | {Pct(t.Close, t.Standing)} | {t.Entries} | {t.Approach:0.00} | {t.SelfCells} | {t.Unarmed:0} |"));
        }

        sb.AppendLine();
        sb.AppendLine("技を出してから終わる（打ち終える・捨てる）までの時間（剣士だけ）:");
        sb.AppendLine();
        sb.AppendLine("ダウンを数えている間は除く。延び = かかった時間 ÷ 型の時間（型の時間 ÷ 時計の速さ）。捨てた技も数える。");
        sb.AppendLine();
        sb.AppendLine("| 選手 | 技の数 | 中央 [s] | P90 [s] | 3 秒を越える | いちばん長い [s] | 延び 中央 | 延び P90 | 延び 2 倍を越える |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
        foreach (var (id, t) in tallies.Where(x => x.Value.Durations.Count > 0))
        {
            var d = t.Durations.Select(x => x.Took).Order().ToList();
            var s = t.Durations.Select(x => x.Took / MathF.Max(1e-3f, x.Form)).Order().ToList();
            sb.AppendLine(string.Create(c, $"| {id} | {d.Count} | {d[d.Count / 2]:0.00} | {d[9 * d.Count / 10]:0.00} | {d.Count(x => x > 3f)} | {d[^1]:0.00} | {s[s.Count / 2]:0.00} | {s[9 * s.Count / 10]:0.00} | {s.Count(x => x > 2f)} |"));
        }

        sb.AppendLine();
        sb.AppendLine("自傷のセルを、そのとき出していた技（技でなければ状態）ごとに（多い順に 8 つ）:");
        sb.AppendLine();
        foreach (var (id, t) in tallies.Where(x => x.Value.SelfCells > 0))
        {
            sb.AppendLine($"- {id}: " + string.Join("、", t.SelfBy.OrderByDescending(x => x.Value).Take(8).Select(x => $"{x.Key} {x.Value}")));
        }

        sb.AppendLine();
        sb.AppendLine("自傷のセルを部位ごとに・自分の武器が相手の体を打ってから 0.25 秒の内（跳ね返り）の分:");
        sb.AppendLine();
        foreach (var (id, t) in tallies.Where(x => x.Value.SelfCells > 0))
        {
            sb.AppendLine($"- {id}: 跳ね返り {t.SelfAfterHit} / {t.SelfCells}。" + string.Join("、", t.SelfByPart.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}")));
        }

        sb.AppendLine();
        sb.AppendLine("相手だけが武器を握っていない間（握っている側から。失った後・初めから素手）: 間合いの内側 = 胸と胸が、自分の切っ先の出 + 相手の拳の出より近い。拳の届く内 = 胸と胸が、相手の腕の長さ × 肩から拳の届く比（踏み込まずに拳が届く距離）より近い。ロープ際 = 背中側のロープまでが自分の腕の長さより近い。斬った距離 = 自分の武器が相手を削った歩の胸と胸の距離（削ったセルで数えず、当たりの歩ごと）。");
        sb.AppendLine();
        sb.AppendLine("| 選手 | 相手だけが武器なし [s] | 間合いの内側 | 拳の届く内 | 近間 | ロープ際 | 斬ったセル | 当たりの歩 | 斬った距離 中央 (P10〜P90) [m] |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
        foreach (var (id, t) in tallies)
        {
            var cuts = t.AheadCutDistance.Order().ToList();
            string Q(float q) => cuts.Count == 0 ? "-" : cuts[(int)MathF.Min(cuts.Count - 1, MathF.Floor(q * cuts.Count))].ToString("0.00", c);
            sb.AppendLine(string.Create(c, $"| {id} | {t.Ahead:0} | {Pct(t.AheadInside, t.Ahead)} | {Pct(t.AheadFist, t.Ahead)} | {Pct(t.AheadClose, t.Ahead)} | {Pct(t.AheadRopes, t.Ahead)} | {t.AheadCells} | {cuts.Count} | {Q(0.5f)} ({Q(0.1f)}〜{Q(0.9f)}) |"));
        }

        sb.AppendLine();
        sb.AppendLine("相手だけが武器を握っていない間の、自分の武器の当たり（削れの無い触れも数える）を胸と胸の距離で分けた: 当たりの歩・削れた歩の割合・1 歩の削ったセル・当たりの速さの中央・刃の上の位置の中央（0 = 握り、1 = 先）。");
        sb.AppendLine();
        sb.AppendLine("| 選手 | 距離 [m] | 当たりの歩 | 削れた | セル / 歩 | 速さ 中央 [m/s] | 刃の上の位置 中央 |");
        sb.AppendLine("|---|---|---|---|---|---|---|");
        foreach (var (id, t) in tallies)
        {
            foreach (var group in t.AheadContacts.GroupBy(x => MathF.Min(4f, MathF.Floor(x.D / 0.3f))).OrderBy(g => g.Key))
            {
                var list = group.ToList();
                float Median(IEnumerable<float> xs)
                {
                    var o = xs.Where(float.IsFinite).Order().ToList();
                    return o.Count == 0 ? float.NaN : o[o.Count / 2];
                }

                var band = group.Key >= 4f ? "1.2〜" : string.Create(c, $"{group.Key * 0.3f:0.0}〜{(group.Key + 1f) * 0.3f:0.0}");
                sb.AppendLine(string.Create(c, $"| {id} | {band} | {list.Count} | {Pct(list.Count(x => x.Cells > 0), list.Count)} | {(float)list.Sum(x => x.Cells) / list.Count:0.0} | {Median(list.Select(x => x.Speed)):0.0} | {Median(list.Select(x => x.Along)):0.00} |"));
            }
        }

        foreach (var (title, pick, total) in new (string, Func<Tally, Dictionary<string, float>>, Func<Tally, float>)[]
        {
            ("間合いの内側にいた時間の、自分の状態の内訳", t => t.InsideByState, t => t.Inside),
            ("近間にいた時間の、自分の状態の内訳", t => t.CloseByState, t => t.Close),
            ("近間へ入る前 1 秒に近づいた道のりの、自分の状態の内訳", t => t.ApproachByState, t => t.Approach),
        })
        {
            sb.AppendLine();
            sb.AppendLine(title + ":");
            sb.AppendLine();
            sb.AppendLine("| 選手 | " + string.Join(" | ", States) + " |");
            sb.AppendLine("|---|" + string.Concat(States.Select(_ => "---|")));
            foreach (var (id, t) in tallies)
            {
                sb.AppendLine($"| {id} | " + string.Join(" | ", States.Select(s => Pct(pick(t).GetValueOrDefault(s), total(t)))) + " |");
            }
        }

        sb.AppendLine();
        sb.AppendLine("武器を失った時（理由: 腕を断たれた・折れて短くなり捨てた・放した）:");
        sb.AppendLine();
        foreach (var line in lost)
        {
            sb.AppendLine("- " + line);
        }

        var text = sb.ToString();
        Console.WriteLine(text);
        if (o.Get("out") is { } path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, text, Encoding.UTF8);
        }

        if (series is not null)
        {
            var seriesFile = o.Get("series")!;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(seriesFile))!);
            File.WriteAllText(seriesFile, series.ToString(), Encoding.UTF8);
        }

        return 0;
    }

    /// <summary>武器を失った瞬間に、なぜ失ったか（腕を断たれた・折れて捨てた・放した）を 1 行残す。戻り値は今、武器を失っているか。</summary>
    private static bool NoteDisarm(List<string> lost, string bout, string id, float now, Fighter self, IFighterControl? control, in FighterSense sense, bool was)
    {
        var unarmed = control is DisarmedFallback { Disarmed: true };
        if (unarmed && !was)
        {
            var why = self.ArmSevered(Hand.Right) || self.ArmSevered(Hand.Left) ? "腕を断たれた"
                : control is DisarmedFallback { Discarded: true } ? "折れて短くなり捨てた"
                : "放した";
            lost.Add(string.Create(CultureInfo.InvariantCulture, $"{bout} {now:0.0} 秒 {id}: {why}（右腕 {(self.ArmSevered(Hand.Right) ? "断" : "有")}・左腕 {(self.ArmSevered(Hand.Left) ? "断" : "有")}・{self.State}）"));
        }

        return unarmed;
    }

    private static Tally Get(Dictionary<string, Tally> tallies, string id) => tallies.TryGetValue(id, out var t) ? t : tallies[id] = new Tally();

    private static string Pct(float part, float whole) => whole > 0f ? (100f * part / whole).ToString("0", CultureInfo.InvariantCulture) + " %" : "-";

    private static Vector3 Flat(Vector3 v) => new(v.X, 0f, v.Z);

    /// <summary>出している技の名前と型の進み（技を出していなければ空）。</summary>
    private static string Technique(IFighterControl? control)
    {
        var bot = control is DisarmedFallback { Disarmed: false } df ? df.Armed as SwordsmanBot : control as SwordsmanBot;
        return bot is null ? "" : string.Create(CultureInfo.InvariantCulture, $"{bot.Current?.Name}@{bot.TechniqueProgress:0.00} {bot.HoldMine:0.00}/{bot.HoldTheirs:0.00} seen {bot.SeenReach:0.00} gate {bot.Gate:0.00} grip {bot.GateGrip:0.00} angle {bot.GateAngle:0.00} prog {bot.Progress:0.00} spin {Spin(control):0.0} hand {(control is not null && GripSpeed.TryGetValue(control, out var hs) ? hs : 0f):0.00}");
    }

    /// <summary>
    /// 調べ物: 背中側のロープの近さ（<see cref="BoxerBot.RopeBehind"/> の Behind: 2 腕で 0、0 で 1）と、剣士の守りの足の外し方を相手の向き（前 +）と横に分けた値。
    /// </summary>
    private static string Pinned(IFighterControl? control, in FighterSense sense, Vector3 toward)
    {
        var side = Vector3.Cross(Vector3.UnitY, toward);
        var behind = BoxerBot.RopeBehind(sense.Self.Origin, toward, side, sense.ArmReach, sense.Arena).Behind;
        var bot = control is DisarmedFallback { Disarmed: false } df ? df.Armed as SwordsmanBot : control as SwordsmanBot;
        var evade = bot?.Evade ?? Vector3.Zero;
        return string.Create(CultureInfo.InvariantCulture, $"{behind:0.00} {Vector3.Dot(evade, toward):0.00} {Vector3.Dot(evade, side):0.00}");
    }

    private static readonly Dictionary<IFighterControl, Vector3> LastBlade = [];

    /// <summary>調べ物: 握った剣の向きが前の歩から回った角速度 [rad/s]（closelab の歩 1/60 秒）。</summary>
    private static float Spin(IFighterControl? control) => control is not null && BladeSpin.TryGetValue(control, out var blade) ? blade : 0f;

    /// <summary>調べ物: 剣の向きの角速度 [rad/s]（歩ごとに書く）。</summary>
    private static readonly Dictionary<IFighterControl, float> BladeSpin = [];

    private static readonly Dictionary<IFighterControl, Vector3> LastGrip = [];

    /// <summary>調べ物: 握りの点の速さ [m/s]（歩ごとに書く）。</summary>
    private static readonly Dictionary<IFighterControl, float> GripSpeed = [];

    private static SwordsmanBot? SwordOf(IFighterControl? control) => control is DisarmedFallback { Disarmed: false } df ? df.Armed as SwordsmanBot : control as SwordsmanBot;

    /// <summary>ボットの今の状態（剣士のボットでなければ「武器なし」）。踏み込んで打つ = 打っている技が脚のバネを放った技。</summary>
    private static string StateOf(IFighterControl? control)
    {
        var bot = control is DisarmedFallback { Disarmed: false } df ? df.Armed as SwordsmanBot : control as SwordsmanBot;
        return bot switch
        {
            null => "武器なし",
            { Striking: true } when bot.UsedLunge.Count > 0 && bot.UsedLunge[^1] > 0f => "踏み込んで打つ",
            { Striking: true } => "打つ",
            { Defending: true } => "守る",
            { Holding: true } => "間合いを保つ",
            { Retreating: true } => "下がる",
            { Attacking: true } => "詰める",
            _ => "待つ",
        };
    }

    /// <summary><paramref name="sense"/> の持ち主から見た相手の拳（前へ出ている方）が、相手の胸 <paramref name="chest"/> から向き <paramref name="face"/> へ出ている長さ [m]。</summary>
    private static float FistOut(in FighterSense sense, Vector3 chest, Vector3 face)
        => MathF.Max(Vector3.Dot(sense.Opponent(Hand.Left).Position - chest, face), Vector3.Dot(sense.Opponent(Hand.Right).Position - chest, face));

    /// <summary>握っている武器の切っ先が、胸 <paramref name="chest"/> から向き <paramref name="face"/> へ出ている長さ [m]（武器が無ければ NaN）。</summary>
    private static float TipOut(in FighterSense sense, Vector3 chest, Vector3 face)
    {
        var w = sense.SelfWeapon;
        return !w.Held || w.Blade.LengthSquared() < 1e-6f ? float.NaN : Vector3.Dot(w.Grip + (w.Blade * w.Reach) - chest, face);
    }
}
