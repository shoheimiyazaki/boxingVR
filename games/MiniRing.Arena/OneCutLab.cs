using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Motion;
using MiniRing.Training;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Arena;

/// <summary>
/// 一太刀の課題（onecut、docs/ONE_CUT.md、2026-12-22）: 剣士が、腕を下げて立つだけの無抵抗の相手（<see cref="GuardPosture.Defenseless"/>）へ型を 1 回だけ出し、
/// 首が落ちたか・腕が落ちたか・死んだかと、刃がどの部位にどの順で・どんな速さと刃筋で入り、どこで止まったかを数える。
/// 振りは <see cref="SwordPractice.Swing"/> そのまま（ボット → <see cref="FighterCommand"/> → 体）で、変えられるのは型の値と狙い（入力の側）だけ。
/// <c>--geom</c> で刃の軌道の記録（<see cref="SwingGeometryLedger"/>）を書くと、tools/swinggeom の目で 1 本ずつ読める。どれも読むだけ。
/// </summary>
internal static class OneCutLab
{
    public static readonly string[] OptionNames =
        ["gap", "char", "forms", "tune", "tune-set", "aim", "victims", "seed", "seeds", "jobs", "parallel", "out", "geom", "video", "slow", "width", "height", "fps", "bridges"];

    /// <summary>始めに相手を立たせる距離 [m]（刀の間合い 1.0〜1.3 m の外。ここから試合のボットと同じ踏み込みで詰める）。</summary>
    private const float DefaultGap = 2.4f;

    /// <summary>1 回の振りの条件。<paramref name="Style"/> は教育を重ねた武器の値（狙い・構え・踏み込み）、<paramref name="AimAt"/> は狙う部位（null なら型の通り道のまま）、
    /// <paramref name="Move"/> は型の経路そのものの差し替え（キャラのフォルダの技ファイルと同じ <see cref="MoveFile"/>。null なら教科書の経路）。</summary>
    internal sealed record Job(string Label, string Form, FormTune Tune, WeaponStyle Style, BodyPartKind? AimAt, string Victim, int Seed, float Gap = 0f, MoveFile? Move = null);

    /// <summary>刃が触れた部位 1 つ: 初めて触れた時刻、その点の刃の速さ（相手の部位に対して）、刃筋のずれ、触れた所（握り 0 → 切っ先 1）、削れたセル、接触した時間。</summary>
    internal sealed record PartTouch(string Part, float Time, float Speed, float EdgeDegrees, float Along)
    {
        public int Cells { get; set; }
        public float Last { get; set; } = Time;
        public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Part}@{Time:0.000} v{Speed:0.0} e{EdgeDegrees:0} x{Along:0.00} c{Cells} {(Last - Time) * 1000f:0}ms");
    }

    /// <summary>
    /// 刃が首（脊髄の真ん中）にいちばん近づいた瞬間: 時刻・距離 [m]・ずれ（首から見て上・打ち手の右・打ち手の前へ [m]）・そこの刃の速さ・刃筋のずれ・刃の上の所。
    /// 当たらなかった振りで、どちらへどれだけ直せばよいかを読む（振っていない刃 = 速さ <see cref="NeckSwingSpeed"/> 未満は数えない）。
    /// </summary>
    internal sealed record NeckMiss(float Time, float Distance, Vector3 Offset, float Speed, float EdgeDegrees, float Along)
    {
        public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"d{Distance:0.00} u{Offset.Y:+0.00;-0.00} r{Offset.X:+0.00;-0.00} f{Offset.Z:+0.00;-0.00} v{Speed:0.0} e{EdgeDegrees:0} x{Along:0.00} @{Time:0.000}");
    }

    /// <summary>
    /// 相手に触れる直前の刃が、そのまま進んだら首をどう通るか。<paramref name="Height"/> = 刃の掃く面が首の真ん中（脊髄の重心）より上を通る高さ [m]（正なら頭蓋・顎、負なら肩・胸に先に当たる）、
    /// <paramref name="Tilt"/> = その面の、首の軸に直角な面からの傾き [度]、速さ・刃筋・刃の上の所・首までの残り、<paramref name="Behind"/> = 刃の後ろで斬るエネルギーに入る腕と体の質量 [kg]（<c>BoxingGame.CarriedBehind</c> と同じ式）。いちばん近づいた距離（<see cref="NeckMiss"/>）は、頭蓋で跳ねてから首へずり落ちた刃も命中に見せる。
    /// </summary>
    internal sealed record NeckPass(float Height, float Tilt, float Speed, float EdgeDegrees, float Along, float Distance, float Time, float Behind)
    {
        public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"h{Height:0.000} p{Tilt:0} v{Speed:0.0} e{EdgeDegrees:0} x{Along:0.00} d{Distance:0.00} @{Time:0.000} m{Behind:0.00}");
    }

    private static NeckPass? Pass(BoxingGame game, Weapon sword, Fighter foe, Vector3 neckLocal, NeckMiss near)
    {
        var h = game.World.GetState(foe.Parts.Head);
        var s = game.World.GetState(sword.Body.BodyId);
        var (grip, tip) = (Weapon.GripOf(sword.Kind).X, Weapon.TipOf(sword.Kind).X);
        var point = s.Position + Vector3.Transform(new Vector3(grip + (near.Along * (tip - grip)), 0f, 0f), s.Orientation);
        var velocity = s.LinearVelocity + Vector3.Cross(s.AngularVelocity, point - s.Position);
        var normal = Vector3.Cross(Vector3.Transform(Vector3.UnitX, s.Orientation), velocity);
        if (normal.LengthSquared() < 1e-6f)
        {
            return null; // 刃の長さの向きへ突いている: 掃く面が無い
        }

        var axis = Vector3.Transform(Vector3.UnitY, h.Orientation);
        normal = Vector3.Normalize(normal) * (Vector3.Dot(normal, axis) < 0f ? -1f : 1f);
        var height = Vector3.Dot(point - h.Position - Vector3.Transform(neckLocal, h.Orientation), normal);
        return new NeckPass(height, MathF.Acos(Math.Clamp(Vector3.Dot(normal, axis), -1f, 1f)) * 180f / MathF.PI, near.Speed, near.EdgeDegrees, near.Along, near.Distance, near.Time,
            game.Player.MassBehindHeld(sword.Body.BodyId, point, velocity / velocity.Length(), velocity.Length()));
    }

    /// <summary>刃が振られていると数える、首のそばの点の速さ [m/s]（計測台で肉が切れ始める 4〜6 m/s、docs/BLADE_CUT_STUDY.md）。</summary>
    private const float NeckSwingSpeed = 5f;

    /// <summary>首の手前と数える、首の真ん中からの距離 [m]（首と肩の皮の外。首の太さの半分 6 cm + 1 歩で進む 15 cm の半分ほど）。</summary>
    private const float NeckEntry = 0.12f;

    /// <summary>首の真ん中（頭の部位の中の脊髄のセルの重心、頭のローカル）。</summary>
    private static Vector3? NeckLocal(Fighter foe)
    {
        if (foe.Voxels?.PartOf(foe.Parts.Head) is not { } head)
        {
            return null;
        }

        var grid = head.Body.Grid;
        var (sum, n) = (Vector3.Zero, 0);
        for (var i = 0; i < grid.CellCount; i++)
        {
            if (grid.AtIndex(i) == BoxerAnatomy.Cord)
            {
                var c = grid.Coordinates(i);
                sum += grid.CellCenter(c.X, c.Y, c.Z);
                n++;
            }
        }

        return n > 0 ? sum / n : null;
    }

    private static NeckMiss Near(BoxingGame game, Weapon sword, Fighter foe, Vector3 neckLocal, float at)
    {
        var h = game.World.GetState(foe.Parts.Head);
        var neck = h.Position + Vector3.Transform(neckLocal, h.Orientation);
        var s = game.World.GetState(sword.Body.BodyId);
        var (grip, tip) = (Weapon.GripOf(sword.Kind).X, Weapon.TipOf(sword.Kind).X);
        var along = Math.Clamp((Vector3.Transform(neck - s.Position, Quaternion.Conjugate(s.Orientation)).X - grip) / (tip - grip), 0f, 1f);
        var point = s.Position + Vector3.Transform(new Vector3(grip + (along * (tip - grip)), 0f, 0f), s.Orientation);
        var v = s.LinearVelocity + Vector3.Cross(s.AngularVelocity, point - s.Position);
        var forward = Vector3.Normalize((foe.ChestPosition - game.Player.ChestPosition) with { Y = 0f });
        var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
        var d = point - neck;
        return new NeckMiss(at, d.Length(), new Vector3(Vector3.Dot(d, right), d.Y, Vector3.Dot(d, forward)), v.Length(), MotionTools.MotionMetrics.EdgeOffPlaneDegrees(v, s.Orientation), along);
    }

    /// <summary>結末。<paramref name="FormRange"/> は型の形の間合い [m]（<see cref="MotionTechnique.KindRange"/>。教科書の下限 <see cref="FormSwordsman.MinReach"/> より短い技は、試合のボットが歩いて詰めて出す候補に入らない）。<paramref name="NeckLeft"/> は首の脊髄の残り（0 = 断ち切った）。時刻は振りの始まりから、無ければ NaN。</summary>
    internal sealed record Result(SwordPractice.Outcome Swing, bool HeadOff, bool ArmOff, IReadOnlyList<string> Detached, IReadOnlyList<string> Broken, string? DeathCause, float DeathAt, float NeckLeft, float HeadAt,
        IReadOnlyList<PartTouch> Touches, int EarlyCells, float StartGap, NeckMiss? Neck, float ArmAt, NeckPass? Pass, float ChestLeft, string Shoulders, float FormRange)
    {
        public bool Fatal => Swing.Dead;
    }

    /// <summary>
    /// 頭が胴から離れたか。首の付け根（胸の上端）で断つと、体は「頭と胸の切れ端」を残し、胴・両腕・両脚の方を落ちた側にする（<see cref="Fighter.IsDetachedPart"/> が頭でなく骨盤と両腕に立つ）。
    /// 腰で断った（両腕は頭の側に残る）のは含めない。
    /// </summary>
    internal static bool Beheaded(Fighter f, Func<int, bool> gone)
    {
        var p = f.Parts;
        return gone(p.Head) || (gone(p.Pelvis) && gone(p.LeftUpperArm) && gone(p.RightUpperArm));
    }

    /// <summary>腕が胴から離れたか。胴ごと頭から離れた腕（<see cref="Beheaded"/>）は、胴につながったままなので数えない。</summary>
    internal static bool ArmSevered(Fighter f, Func<int, bool> gone) =>
        !gone(f.Parts.Pelvis) && f.AllParts.Any(id => gone(id) && f.KindOf(id) is BodyPartKind.UpperArm or BodyPartKind.Forearm);

    /// <summary>肩をつなぐセルの組（<see cref="Voxels.BoxerBody.JointHeld"/>）の 残り/全部（胸の側・腕の側で失った組）。残りが 0 になると腕が落ちる。</summary>
    private static string Shoulder(Voxels.BoxerBody body, int chest, int arm)
    {
        var (total, held, parentGone, childGone, holding, _) = body.JointPairs(chest, arm);
        return string.Create(CultureInfo.InvariantCulture, $"{held}/{total}(胸{parentGone} 腕{childGone} 残る腕のセル {string.Join('+', holding.GroupBy(m => m.Material).Select(g => $"材{g.Key}x{g.Count()}(丈夫さ{g.Average(c => c.Health):0.00})"))} {body.JointHold(chest, arm):0}N)");
    }

    private static string NameOf(Fighter f, int id)
    {
        var p = f.Parts;
        var kind = f.KindOf(id).ToString();
        // Aigis の Left 部位は -X 側 = 本人の右（SwingGeometryLedger と同じ）。
        if (id == p.LeftUpperArm || id == p.LeftForearm || id == p.LeftThigh || id == p.LeftShin || id == p.LeftFoot)
        {
            return kind + "R";
        }

        return id == p.RightUpperArm || id == p.RightForearm || id == p.RightThigh || id == p.RightShin || id == p.RightFoot ? kind + "L" : kind;
    }

    internal static Result Run(FighterCharacter who, Job job, Action<BoxingGame, float, bool>? watch = null)
    {
        var style = job.Style;
        // Gap > 0: 相手を間合いの外 Gap [m] に立たせ、試合のボットと同じ踏み込みで詰めて打つ。0 なら今までのドリル（間合いに立って始める）。
        var far = job.Gap > 0f ? new SwordPractice.SwingScene(range => MathF.Max(range, job.Gap), (bot, _, _) => bot, (_, _, _) => { }) : null;
        var touches = new List<PartTouch>();
        var broken = new List<string>();
        var (began, deathAt, headAt) = (float.NaN, float.NaN, float.NaN);
        var (early, startGap, armAt) = (0, float.NaN, float.NaN);
        var technique = Technique(who, job);
        var swing = technique.Motion.Duration; // 1 振りの長さ（構えへ戻る所まで）。その後の跳ね返りや倒れ込みは、首への近さに数えない
        var (near, entry, neckLocal) = ((NeckMiss?)null, (NeckMiss?)null, (Vector3?)null);
        NeckPass? pass = null;
        var (chestLeft, chestSolid) = (1f, (int?)null);
        var shoulders = "-";
        List<string> detached = [];
        var (neckLeft, armOff, cause) = (1f, false, (string?)null);
        var outcome = SwordPractice.Swing(who, style, technique, job.Seed, SwordPractice.Victim(job.Victim), (game, t, active) =>
        {
            watch?.Invoke(game, t, active);
            var foe = game.Cpu;
            if (float.IsNaN(began))
            {
                if (!active)
                {
                    early += game.WeaponHits.Where(h => h.Victim == foe).Sum(h => h.Cells);
                    return;
                }

                began = t;
                startGap = Vector3.Distance(game.Player.ChestPosition with { Y = 0f }, foe.ChestPosition with { Y = 0f });
            }

            var at = t - began;
            if (game.WeaponOf(game.Player) is { } sword)
            {
                Touch(game, sword, foe, at, touches);
                neckLocal ??= NeckLocal(foe);
                if (at <= swing && neckLocal is { } neck && !foe.IsDetachedPart(foe.Parts.Head) && Near(game, sword, foe, neck, at) is var n)
                {
                    if (touches.Count == 0 && n.Speed >= NeckSwingSpeed && !(pass?.Distance <= n.Distance))
                    {
                        pass = Pass(game, sword, foe, neck, n);
                    }

                    // 肉に入った刃は止められていくので、速さと刃筋は首の手前へ入った瞬間の値で残す（いちばん近い瞬間の値では、深く入った振りほど遅く見える）。
                    entry = n.Distance >= NeckEntry ? null : entry ?? n;
                    if (!(near?.Distance <= n.Distance) && n.Speed >= NeckSwingSpeed || (entry == n && !(near?.Distance < NeckEntry)))
                    {
                        near = entry is { } e ? n with { Speed = e.Speed, EdgeDegrees = e.EdgeDegrees } : n;
                    }
                }
            }

            broken.AddRange(game.BrokenBones.Where(b => b.Victim == foe).Select(b => b.Part.ToString()));
            if (foe.IsDead && float.IsNaN(deathAt))
            {
                deathAt = at;
            }

            detached = [.. foe.AllParts.Where(foe.IsDetachedPart).Select(id => NameOf(foe, id))];
            armOff |= ArmSevered(foe, foe.IsDetachedPart);
            armAt = float.IsNaN(armAt) && armOff ? at : armAt;
            if (Beheaded(foe, foe.IsDetachedPart) && float.IsNaN(headAt))
            {
                headAt = at;
            }

            if (foe.Voxels?.PartOf(foe.Parts.Chest) is { } chest)
            {
                chestLeft = (float)chest.Body.Grid.FilledCount / Math.Max(1, chestSolid ??= chest.Body.Grid.FilledCount);
            }

            if (foe.Voxels?.PartOf(foe.Parts.Head) is { } head)
            {
                var grid = head.Body.Grid;
                neckLeft = grid.Initial(BoxerAnatomy.Cord) is > 0 and var n ? (float)grid.Remaining(BoxerAnatomy.Cord) / n : 0f;
            }

            if (!armOff && foe.Voxels is { } body)
            {
                shoulders = $"L {Shoulder(body, foe.Parts.Chest, foe.Parts.RightUpperArm)} R {Shoulder(body, foe.Parts.Chest, foe.Parts.LeftUpperArm)}"; // Aigis の Right = 本人の左（NameOf）
            }

            cause = foe.DeathCause;
        }, scene: far, aim: job.AimAt, asInMatch: far is not null);
        return new Result(outcome, !float.IsNaN(headAt), armOff, detached, broken, cause, deathAt, neckLeft, headAt, touches, early, startGap, near, armAt, pass, chestLeft, shoulders, technique.KindRange);
    }

    /// <summary>試合のボットと同じ組み立て（<see cref="FormSwordsman.Techniques(WeaponKind, float, float, IReadOnlyDictionary{string, FormTune}?, bool, IReadOnlyDictionary{string, MoveFile}?, MotionFrame?)"/>）で、技ファイルの経路と型の値を重ねる。</summary>
    private static MotionTechnique Technique(FighterCharacter who, Job job)
    {
        var flows = new Dictionary<string, MoveFile>(job.Style.FlowMoves ?? new Dictionary<string, MoveFile>());
        if (job.Move is { } move)
        {
            flows[job.Form] = move;
        }

        return FormSwordsman.Techniques(who.Weapon!.Value, SwordPractice.ArmReachOf(who), float.NegativeInfinity, new Dictionary<string, FormTune> { [job.Form] = job.Tune }, flows: flows).First(t => t.Name == job.Form);
    }

    private static void Touch(BoxingGame game, Weapon sword, Fighter foe, float at, List<PartTouch> touches)
    {
        foreach (var c in game.RecentCuts)
        {
            if (!c.Touched || (c.A != sword.Body && c.B != sword.Body))
            {
                continue;
            }

            var other = c.A == sword.Body ? c.B : c.A;
            if (foe.Voxels?.PartOf(other.BodyId) is not { } part)
            {
                continue;
            }

            var id = part.Body.BodyId;
            var name = foe.Owns(id) ? NameOf(foe, id) : part.Kind + "*";
            var removed = c.RemovedFor(other).Count;
            if (touches.Find(x => x.Part == name) is { } known)
            {
                known.Cells += removed;
                known.Last = at;
                continue;
            }

            var s = game.World.GetState(sword.Body.BodyId);
            var o = game.World.GetState(other.BodyId);
            var v = s.LinearVelocity + Vector3.Cross(s.AngularVelocity, c.Point - s.Position) - o.LinearVelocity - Vector3.Cross(o.AngularVelocity, c.Point - o.Position);
            var grip = Weapon.GripOf(sword.Kind).X;
            var along = (Vector3.Transform(c.Point - s.Position, Quaternion.Conjugate(s.Orientation)).X - grip) / (Weapon.TipOf(sword.Kind).X - grip);
            touches.Add(new PartTouch(name, at, v.Length(), MotionTools.MotionMetrics.EdgeOffPlaneDegrees(v, s.Orientation), along) { Cells = removed });
        }
    }

    /// <summary>「名前=数」の列を型の値（<see cref="FormTune"/>）・狙いの付け方（<see cref="AimTuning"/>: gain・lead・maxshift・forward・extend・inset）・構え（<see cref="GuardStance"/>: raise・tilt・turn・yaw）へ分ける。どれも教育の値（入力の側）。</summary>
    private static (FormTune Tune, WeaponStyle Style) Values(FormTune tune, WeaponStyle style, string? set)
    {
        var forms = new List<string>();
        var aim = style.Aim;
        var guard = style.Stance;
        foreach (var pair in (set ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var kv = pair.Split('=', 2, StringSplitOptions.TrimEntries);
            var name = kv[0].ToLowerInvariant();
            if (kv.Length == 2 && name is "raise" or "tilt" or "turn" or "yaw")
            {
                var g = guard ?? new GuardStance();
                var x = float.Parse(kv[1], CultureInfo.InvariantCulture);
                guard = name switch { "raise" => g with { Raise = x }, "tilt" => g with { Tilt = x }, "turn" => g with { Turn = x }, _ => g with { Yaw = x } };
                continue;
            }

            if (kv.Length == 2 && name is "overrun" or "approach")
            {
                var x = float.Parse(kv[1], CultureInfo.InvariantCulture);
                style = name == "overrun" ? style with { Overrun = x > 0f ? x : null } : style with { Lunge = (style.Lunge ?? new SwordLunge()) with { Approach = x } };
                continue;
            }

            if (kv.Length != 2 || name is not ("gain" or "lead" or "maxshift" or "forward" or "extend" or "inset"))
            {
                forms.Add(pair);
                continue;
            }

            var v = float.Parse(kv[1], CultureInfo.InvariantCulture);
            aim = name switch
            {
                "gain" => aim with { Gain = v },
                "lead" => aim with { Lead = v },
                "maxshift" => aim with { MaxShift = v },
                "forward" => aim with { ForwardGain = v },
                "inset" => aim with { Inset = v },
                _ => aim with { Extend = v },
            };
        }

        return (TameshigiriLab.Overridden(tune, string.Join(',', forms)), style with { Aim = aim.Validated(), Stance = guard?.Validated() });
    }

    private static BodyPartKind? AimOf(string? name) => string.IsNullOrWhiteSpace(name) || name is "none" or "-" ? null : Enum.Parse<BodyPartKind>(name, ignoreCase: true);

    /// <summary>
    /// 条件の列: <c>--jobs</c> のファイル（行 = 名前|型|値|狙い|相手|種[|技ファイルの中身（1 行の JSON）か場所]、# は飛ばす）か、<c>--forms</c> × <c>--victims</c> × 種。
    /// </summary>
    private static List<Job> JobsFrom(Options o, FighterCharacter who)
    {
        var style = who.WeaponStyle ?? throw new ArgumentException($"{who.Id} は武器のボットを持ちません。");
        FormTune Start(string form) => o.Get("tune") == "textbook" ? FormTune.Identity : style.Forms?.GetValueOrDefault(form) ?? FormTune.Identity;
        var gap = o.Float("gap", DefaultGap, min: 0f);
        Job Make(string label, string form, string? set, string? aim, string victim, int seed, MoveFile? move = null)
        {
            var (tune, taught) = Values(Start(form), style, set);
            return new Job(label, form, tune, taught, AimOf(aim), victim, seed, gap, move);
        }

        if (o.Get("jobs") is { } path)
        {
            var moves = new Dictionary<string, MoveFile>(); // 同じ経路の行（相手だけ違う）は 1 度だけ読む
            MoveFile? Moved(string[] f) => f.Length < 7 || f[6].Trim() is not { Length: > 0 } json ? null
                : moves.TryGetValue(json, out var known) ? known : moves[json] = json.StartsWith('{') ? MoveFile.Parse(json, f[0]) : MoveFile.Load(json);
            // 相手の欄は「体」か「体:始めの距離 [m]」（条件ごとに距離を変えて、1 つの距離への合わせ込みを避ける）。
            Job Standing(Job job) => job.Victim.Split(':') is [var body, var from] ? job with { Victim = body, Gap = float.Parse(from, CultureInfo.InvariantCulture) } : job;
            return [.. File.ReadAllLines(path).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#')).Select(l => l.Split('|')).Select(f =>
                f.Length is 6 or 7 ? Standing(Make(f[0].Trim(), f[1].Trim(), f[2], f[3].Trim(), f[4].Trim(), int.Parse(f[5], CultureInfo.InvariantCulture), Moved(f)))
                    : throw new ArgumentException($"--jobs の行は 名前|型|値|狙い|相手|種[|技ファイルの中身か場所] です（'{string.Join('|', f)}'）。"))];
        }

        var forms = o.List("forms", [.. FormSwordsman.Forms(who.Weapon!.Value).Select(f => f.Name)]);
        var seeds = Enumerable.Range(o.Int("seed", 1), o.Int("seeds", 1, min: 1)).ToList();
        return [.. forms.SelectMany(f => o.List("victims", ["standard"]).SelectMany(v => seeds.Select(s => Make(f, f, o.Get("tune-set"), o.Get("aim"), v, s))))];
    }

    private const string Header = "label,form,tempo,twist,lift,lean,reach,follow,pitch,extend,gain,inset,aim,victim,seed,swung,headOff,armOff,dead,cause,deathAt,headAt,armAt,neckLeft,chestLeft,detached,broken,tipPeak,edgeDeg,conEnd,cells,self,selfDown,early,startGap,formRange,stance,neckMiss,neckPass,shoulders,touches";

    private static string Row(Job j, Result r) => string.Create(CultureInfo.InvariantCulture,
        $"\"{j.Label}\",{j.Form},{j.Tune.Tempo:0.###},{j.Tune.Twist:0.###},{j.Tune.Lift:0.###},{j.Tune.Lean:0.###},{j.Tune.Reach:0.###},{j.Tune.Follow:0.###},{j.Tune.Tilt:0.###},{j.Style.Aim.Extend:0.###},{j.Style.Aim.Gain:0.###},{j.Style.Aim.Inset:0.###},{j.AimAt?.ToString() ?? "-"},{j.Victim},{j.Seed},"
        + $"{(r.Swing.Swung ? 1 : 0)},{(r.HeadOff ? 1 : 0)},{(r.ArmOff ? 1 : 0)},{(r.Fatal ? 1 : 0)},{r.DeathCause ?? "-"},{r.DeathAt:0.00},{r.HeadAt:0.00},{r.ArmAt:0.00},{r.NeckLeft:0.00},{r.ChestLeft:0.00},{string.Join(' ', r.Detached)},{string.Join(' ', r.Broken)},"
        + $"{r.Swing.TipPeak:0.0},{r.Swing.EdgeDeg:0},{r.Swing.ConsciousnessEnd:0.00},{r.Swing.Cells},{r.Swing.SelfCells},{(r.Swing.SelfDown ? 1 : 0)},{r.EarlyCells},{r.StartGap:0.00},{r.FormRange:0.000},{(j.Style.Stance is { } g ? string.Create(CultureInfo.InvariantCulture, $"raise{g.Raise:0.##}/tilt{g.Tilt:0.##}/turn{g.Turn:0.##}/yaw{g.Yaw:0.##}") : "-")},{r.Neck?.ToString() ?? "-"},{r.Pass?.ToString() ?? "-"},{r.Shoulders},\"{string.Join("; ", r.Touches)}\"");

    public static int Command(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        var who = CharacterRoster.Get(o.Get("char") ?? "jin");
        if (o.Get("bridges") is { } bridges)
        {
            // 関節のつなぎ（部位の継ぎ目の隙間にも当たりを置く。試合は既定で切: 重い）を入れて比べる。
            BoxingGame.DefaultJointBridges = bridges != "off";
        }

        var jobs = JobsFrom(o, who);
        if (o.Get("video") is { } video)
        {
            return Video(o, who, jobs, video);
        }

        var results = new Result[jobs.Count];
        var done = 0;
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = o.Int("parallel", Math.Max(1, Environment.ProcessorCount / 2), min: 1) }, i =>
        {
            results[i] = o.Get("geom") is { } dir ? Recorded(who, jobs[i], dir, i) : Run(who, jobs[i]);
            if (Interlocked.Increment(ref done) is var n && (n % 50 == 0 || n == jobs.Count))
            {
                Console.Error.WriteLine($"{n}/{jobs.Count}");
            }
        });

        var text = new StringBuilder($"# onecut {who.Id} {PhysicsVersions.Label}\n{Header}\n");
        for (var i = 0; i < jobs.Count; i++)
        {
            text.Append(Row(jobs[i], results[i])).Append('\n');
        }

        if (o.Get("out") is { } outPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
            File.WriteAllText(outPath, text.ToString());
            Console.WriteLine($"書いた: {outPath}（{jobs.Count} 振り）");
        }
        else
        {
            Console.Write(text.ToString());
        }

        Console.WriteLine($"首 {results.Count(r => r.HeadOff)}・腕 {results.Count(r => r.ArmOff)}・死 {results.Count(r => r.Fatal)} / {jobs.Count}");
        return 0;
    }

    /// <summary>1 振りを刃の軌道の記録つきで。名前の種の所は条件の番号（同じ種の違う条件がぶつからないように）。</summary>
    private static Result Recorded(FighterCharacter who, Job job, string dir, int index)
    {
        Directory.CreateDirectory(dir);
        using var file = new StreamWriter(Path.Combine(dir, SwingGeometryLedger.FileName(who.Id, job.Victim, index)), false, new UTF8Encoding(false));
        SwingGeometryLedger? ledger = null;
        return Run(who, job, (game, t, active) =>
        {
            if (ledger is null)
            {
                ledger = new SwingGeometryLedger(game, file);
                ledger.WriteHeader(new Dictionary<string, string>
                {
                    ["command"] = $"onecut {job.Label} {job.Form} {SwordPractice.Describe(job.Tune)} aim {job.AimAt?.ToString() ?? "-"}", ["red"] = who.Id, ["blue"] = job.Victim,
                    ["seed"] = index.ToString(CultureInfo.InvariantCulture), ["versions"] = DefenseLedgerMeta.Versions,
                });
            }

            ledger.Observe(t);
        });
    }

    private static int Video(Options o, FighterCharacter who, List<Job> jobs, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var maker = new SwingVideo(o.Int("width", 1280, min: 64), o.Int("height", 720, min: 64), o.Int("fps", 30, min: 1), o.Float("slow", 6f, min: 1f))
        {
            Camera = game =>
            {
                var facing = game.Cpu.ChestPosition - game.Player.ChestPosition;
                facing.Y = 0f;
                facing = facing.LengthSquared() > 1e-6f ? Vector3.Normalize(facing) : Vector3.UnitZ;
                var lateral = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, facing));
                var mid = (game.Player.ChestPosition + game.Cpu.ChestPosition) * 0.5f;
                mid.Y = game.Ring.SurfaceHeight + 1.2f;
                return (mid - (facing * 0.7f) - (lateral * 2.4f) + new Vector3(0f, 0.55f, 0f), mid);
            },
            StatusLine = (game, _) => Status(game.Cpu),
        };
        maker.Make([.. jobs.Select(j => new SwingVideo.Shot($"一太刀（{who.Name}・刀、相手 {j.Victim}）", j.Label, $"{j.Form}  {SwordPractice.Describe(j.Tune)}", step => Row(j, Run(who, j, step))))], path, Console.Out);
        Console.WriteLine($"動画: {path}");
        return 0;
    }

    private static string Status(Fighter foe)
    {
        var off = foe.AllParts.Where(foe.IsDetachedPart).Select(id => foe.KindOf(id)).Distinct().ToList();
        return $"相手: {(foe.IsDead ? $"死（{foe.DeathCause}）" : $"生きている（意識 {foe.Consciousness.ToString("0.00", CultureInfo.InvariantCulture)}）")}・落ちた部位 {(off.Count == 0 ? "なし" : string.Join(' ', off))}";
    }
}
