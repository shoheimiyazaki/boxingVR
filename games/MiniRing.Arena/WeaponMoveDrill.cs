using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Weapons;

namespace MiniRing.Arena;

/// <summary>1 つの技の測り: 出した回数（その技が選ばれなければ 0 = 間合いが短くて教科書から除かれた）・当たった回数・最初の当たりの部位・始めた距離・技の最中にいちばん寄った距離・武器の先が胸にいちばん近づいた隙間・技の長さ（実際 / 型）・途中で捨てた回数・当たりの速さと運んだ運動量・壊したセル・自分を削ったセル・武器を失った回数。</summary>
internal sealed record MoveTrial(string Weapon, string Move, float Range, int Started, int Hits, string Zones, float Speed, float Momentum, float Cells, float Self, int Lost, float From = 0f, float Nearest = 0f, float Gap = 0f, float Seconds = 0f, float Plan = 0f, int Abandoned = 0, float TipSpeed = 0f, float AskedSpeed = 0f, float RollError = 0f, string Where = "");

/// <summary>
/// <c>weapons --moves</c>: 武器の種類ごとの技（<see cref="WeaponMovesets"/>）を 1 つずつ、試合と同じ剣士（その技だけを選ぶ重み）に、腕を下ろして立つ基準の相手へ出させ、
/// 届くか・どこに当たるか・自分を削らないかを測る。読むだけで、技も武器も変えない。
/// </summary>
internal static class WeaponMoveDrill
{
    private const float Dt = 1f / 240f, Limit = 10f, After = 0.3f;
    private const string BodyId = "jin", TargetId = "yoandry";

    /// <summary>
    /// 教科書を変えずに試す値（調べ物用）: <c>--lag</c>・<c>--lead</c>（<see cref="Motion.SwingPacing"/> の、経路の上の遅れを待たない時間と区間）と
    /// <c>--tempo</c>（型の時計の倍率、<see cref="Motion.FormTune.Tempo"/>）・<c>--reach</c>（間合いのずれ [m]、<see cref="Motion.FormTune.Reach"/>）。null は教科書のまま。
    /// </summary>
    private sealed record Trying(float? Lag, float? Lead, float? Tempo, float? Reach)
    {
        private static readonly string[] Names = ["lag", "lead", "tempo", "reach"];

        public static Trying From(Options o) => new(Value(o, "lag"), Value(o, "lead"), Value(o, "tempo"), Value(o, "reach"));

        private static float? Value(Options o, string name) => o.Get(name) is null ? null : o.Float(name, 0f);

        /// <summary>子のプロセスへ渡す引数。</summary>
        public static IEnumerable<string> Args(Options o) => Names.Where(n => o.Get(n) is not null).SelectMany(n => new[] { "--" + n, o.Get(n)! });

        public WeaponStyle On(WeaponStyle style, string move) => style with
        {
            Pacing = style.Pacing is { } p ? p with { Lag = Lag ?? p.Lag, Lead = Lead ?? p.Lead } : null,
            Forms = Tempo is not null || Reach is not null ? new Dictionary<string, Motion.FormTune> { [move] = Tuned(style.Forms?.GetValueOrDefault(move) ?? Motion.FormTune.Identity) } : style.Forms,
        };

        private Motion.FormTune Tuned(Motion.FormTune t) => t with { Tempo = Tempo ?? t.Tempo, Reach = Reach ?? t.Reach };
    }

    private static Trying _trying = new(null, null, null, null);

    /// <summary><paramref name="ids"/> の武器 × その種類の技を、子のプロセス <c>--workers</c> 本に分けて測る（<c>--shard</c> は子の側）。</summary>
    public static int Run(IReadOnlyList<string> ids, Options o)
    {
        WeaponMovesets.Folder = o.Get("dir"); // 経路の候補をビルドし直さずに測る（技の表・経路をこのフォルダから読む）
        var jobs = Jobs(ids, null);
        if (o.Get("move") is { } only)
        {
            jobs = [.. ids.SelectMany(id => only.Split(',').Select(move => (Weapon: id, Move: move)))]; // 種類の技のほか、組み込みの型も名前で測れる
        }
        _trying = Trying.From(o);

        var seeds = o.Int("bouts", 2, min: 1);
        if (o.Get("video") is { } video)
        {
            var shots = jobs.Select(j => new SwingVideo.Shot(Weapon.NameOf(KindOf(j.Weapon)), WeaponMovesets.Names.TryGetValue(j.Move, out var n) ? n.Ja : j.Move, j.Move, after =>
            {
                var r = One(j.Weapon, j.Move, 1, after);
                return $"{j.Weapon} {r.Zones} self {r.Self:0}";
            })).ToList();
            new SwingVideo(960, 540, 30, o.Float("slow", 2f, min: 1f)).Make(shots, video, Console.Out);
            return 0;
        }

        if (o.Get("trace") is { } trace)
        {
            File.WriteAllLines(trace, jobs.SelectMany(j => Trace(j.Weapon, j.Move)));
            return 0;
        }

        if (o.Get("shard") is not null)
        {
            var (shard, of) = (o.Int("shard", 0, min: 0), o.Int("of", 1, min: 1));
            File.WriteAllLines(o.Get("out") ?? throw new ArgumentException("--shard には --out が要ります。"),
                jobs.Where((_, i) => i % of == shard).Select(j => JsonSerializer.Serialize(Measure(j.Weapon, j.Move, seeds))));
            return 0;
        }

        var trials = Workers(ids, o, Math.Min(o.Int("workers", 1, min: 1), jobs.Count)).OrderBy(t => t.Weapon, StringComparer.Ordinal).ThenBy(t => t.Move, StringComparer.Ordinal).ToList();
        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"武器の種類ごとの技（{PhysicsVersions.Label}、種 1〜{seeds}、立つ相手へ 1 回ずつ）").AppendLine();
        sb.AppendLine("| 武器 | 技 | 名前 | 間合い [m] | 出した | 当たった | 部位 | 速さ [m/s] | 運動量 [N·s] | 壊したセル | 自分を削った | 武器を失った | 始めた距離 [m] | いちばん寄った [m] | 先と胸の隙間 [m] | 技の長さ [s] | 型の長さ [s] | 最初の当たりまでの先の最速 実際 / 目標 [m/s] | 当たる時の軸まわりのずれ [°] | 当たった所（握り 0・先 1）× 速さ × 刃筋の角 [°] @ 技を始めてからの秒 | 捨てた |");
        sb.AppendLine("|---|---|---|---:|---:|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|---:|");
        foreach (var t in trials)
        {
            sb.AppendLine(CultureInfo.InvariantCulture,
                $"| {t.Weapon} | {t.Move} | {(WeaponMovesets.Names.TryGetValue(t.Move, out var n) ? n.Ja : "（組み込みの型）")} | {t.Range:0.00} | {t.Started} | {t.Hits} | {t.Zones} | {t.Speed:0.0} | {t.Momentum:0} | {t.Cells:0} | {t.Self:0} | {t.Lost} | {t.From:0.00} | {t.Nearest:0.00} | {t.Gap:0.00} | {t.Seconds:0.00} | {t.Plan:0.00} | {t.TipSpeed:0.0} / {t.AskedSpeed:0.0} | {t.RollError:0} | {t.Where} | {t.Abandoned} |");
        }

        Console.Write(sb);
        if (o.Get("out") is { } path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, sb.ToString());
        }

        return 0;
    }

    /// <summary>武器 × その種類の技（<paramref name="only"/> は技の名前をカンマで並べたもの。null なら全部）。</summary>
    internal static List<(string Weapon, string Move)> Jobs(IReadOnlyList<string> ids, string? only) =>
        [.. ids.SelectMany(id => MovesOf(id).Select(move => (Weapon: id, Move: move))).Where(j => only is null || only.Split(',').Contains(j.Move))];

    private static IReadOnlyList<string> MovesOf(string id) => WeaponMovesets.FamilyOf(KindOf(id)) is { } f ? [.. f.Moves.Keys, .. f.Base.Keys]
        : FormSwordsman.HasForms(KindOf(id)) ? [.. FormSwordsman.Forms(KindOf(id)).Select(m => m.Name)] : [];

    /// <summary>武器カタログの id か、組み込みの武器の名前（<c>staff</c>・<c>club</c>…）。</summary>
    private static WeaponKind KindOf(string weapon) => WeaponLibrary.Ids.Contains(weapon) ? WeaponLibrary.Get(weapon).Kind : CharacterRoster.ParseWeaponName(weapon);

    private static List<MoveTrial> Workers(IReadOnlyList<string> ids, Options o, int workers)
    {
        var dir = Directory.CreateTempSubdirectory("moves-").FullName;
        try
        {
            var procs = Enumerable.Range(0, workers).Select(i =>
            {
                var output = Path.Combine(dir, $"{i}.jsonl");
                List<string> args = ["weapons", "--moves", "yes", "--only", string.Join(',', ids), "--bouts", o.Int("bouts", 2, min: 1).ToString(CultureInfo.InvariantCulture),
                    "--shard", i.ToString(CultureInfo.InvariantCulture), "--of", workers.ToString(CultureInfo.InvariantCulture), "--out", output];
                if (o.Get("move") is { } move)
                {
                    args.AddRange(["--move", move]);
                }

                if (o.Get("dir") is { } moves)
                {
                    args.AddRange(["--dir", moves]);
                }

                args.AddRange(Trying.Args(o));
                return (Process: Process.Start(Circuit.CircuitLeague.ChildProcess([.. args])) ?? throw new InvalidOperationException("子のプロセスを起こせません。"), Output: output);
            }).ToList();
            foreach (var (p, _) in procs)
            {
                p.WaitForExit();
            }

            return procs.Any(p => p.Process.ExitCode != 0) ? throw new InvalidOperationException("技の測りの子のプロセスが失敗しました。")
                : [.. procs.SelectMany(p => File.ReadAllLines(p.Output)).Select(l => JsonSerializer.Deserialize<MoveTrial>(l)!)];
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    /// <summary>
    /// 1 本の技の間、武器の先（握り → 先の 9 割）の実際の動きと指令を 1/60 秒ごとに書く（<c>--trace</c>）: 高さと方位、速さ、刃筋の角（刃と進む向きの、軸に直交する面の
    /// 中の角。0 = 刃から入る・90 = 平）を実際と指令の両方で。刃筋が立たないとき、指令の経路と体の遅れのどちらのせいかを分ける。
    /// </summary>
    private static List<string> Trace(string weapon, string move)
    {
        var rows = new List<string> { string.Create(CultureInfo.InvariantCulture, $"# {weapon} {move}: 秒 | 実際 高さ 方位 速さ 刃筋 | 指令 高さ 方位 速さ 刃筋 | 左手 | 胸の間 | 当たり") };
        var kind = KindOf(weapon);
        var (grip, tip) = (Weapon.GripOf(kind), Weapon.TipOf(kind));
        var at = new System.Numerics.Vector3(grip.X + (0.9f * (tip.X - grip.X)), 0f, 0f);
        System.Numerics.Vector3? was = null, wasAsked = null;
        var (began, n, weaponCells) = (-1f, 0, 0);
        One(weapon, move, 1, (game, t, running) =>
        {
            var me = game.Player;
            if (!running || game.WeaponOf(me) is not { } held || me.LastCommand.Right.Orientation is not { } q)
            {
                (was, wasAsked) = (null, null);
                return;
            }

            began = began < 0f ? t : began;
            var pose = game.World.GetState(held.Body.BodyId);
            var turn = System.Numerics.Quaternion.Concatenate(q, System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.UnitY, me.Frame.YawRadians));
            var p = pose.Position + System.Numerics.Vector3.Transform(at, pose.Orientation);
            var c = me.Frame.LocalToWorld(me.LastCommand.Right.TargetLocal) + System.Numerics.Vector3.Transform(at - grip, turn);
            var hit = string.Join(' ', game.WeaponHits.Where(h => h.Attacker == me).Select(h => string.Create(CultureInfo.InvariantCulture, $"{h.Part}:{h.Cells}")));
            // 武器と相手の接触を 1 歩ごとに（事件にならない、押し込みの続きも含む）: 部位・壊したセル・近づく速さ・使ったエネルギー [J]・武器の軸と動く向きの角（突きなら 0 に近い）。
            foreach (var c1 in game.RecentCuts.Where(h => h.Touched && (h.A.BodyId == held.Body.BodyId || h.B.BodyId == held.Body.BodyId)))
            {
                var struck = c1.A.BodyId == held.Body.BodyId ? c1.B : c1.A;
                if (game.Cpu.Voxels?.PartOf(struck.BodyId)?.Kind is { } part)
                {
                    var axis = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitX, pose.Orientation);
                    var push = pose.LinearVelocity + System.Numerics.Vector3.Cross(pose.AngularVelocity, c1.Point - pose.Position);
                    var off = MathF.Acos(Math.Clamp(System.Numerics.Vector3.Dot(axis, push) / MathF.Max(1e-5f, push.Length()), -1f, 1f)) * 180f / MathF.PI;
                    hit += string.Create(CultureInfo.InvariantCulture, $" [{part} {c1.RemovedFor(struck).Count} {push.Length():0.0}m/s {c1.EnergySpent:0.0}J 軸{off:0}°{(c1.Stopped ? "止" : "")}]");
                }
            }

            var cellsNow = held.Body.Grid.FilledCount;
            if (cellsNow < 0.98f * weaponCells)
            {
                hit += string.Create(CultureInfo.InvariantCulture, $" ［武器が欠けた・折れた {weaponCells} → {cellsNow} セル］");
            }

            weaponCells = cellsNow;
            if (was is { } w && wasAsked is { } a && (n++ % 4 == 0 || hit.Length > 0))
            {
                rows.Add(string.Create(CultureInfo.InvariantCulture, $"{t - began:0.00} | {Row(p, p - w, pose.Orientation)} | {Row(c, c - a, turn)} | {(me.GripsWeapon(Hand.Left) ? "握" : "－")} | {System.Numerics.Vector3.Distance(me.ChestPosition, game.Cpu.ChestPosition):0.00} | {hit}"));
            }

            (was, wasAsked) = (p, c);

            string Row(System.Numerics.Vector3 point, System.Numerics.Vector3 step, System.Numerics.Quaternion turned)
            {
                var from = me.Frame.WorldToLocal(point) * me.ArmReach;
                var v = System.Numerics.Vector3.Transform(step, System.Numerics.Quaternion.Conjugate(turned));
                return string.Create(CultureInfo.InvariantCulture, $"{from.Y,5:0.00} {MathF.Atan2(from.X, from.Z) * 180f / MathF.PI,4:0} {step.Length() / Dt,5:0.0} {MathF.Atan2(MathF.Abs(v.Z), -v.Y) * 180f / MathF.PI,4:0}");
            }
        });
        return rows;
    }

    private static MoveTrial Measure(string weapon, string move, int seeds)
    {
        var all = Enumerable.Range(1, seeds).Select(seed => One(weapon, move, seed)).ToList();
        var hit = all.Where(t => t.Hits > 0).ToList();
        return new MoveTrial(weapon, move, all[0].Range, all.Sum(t => t.Started), hit.Count, string.Join(' ', all.Select(t => t.Zones)), hit.Count > 0 ? hit.Average(t => t.Speed) : 0f,
            hit.Count > 0 ? hit.Average(t => t.Momentum) : 0f, all.Average(t => t.Cells), all.Average(t => t.Self), all.Sum(t => t.Lost), all.Average(t => t.From), all.Average(t => t.Nearest), all.Average(t => t.Gap), all.Average(t => t.Seconds), all[0].Plan, all.Sum(t => t.Abandoned), all.Average(t => t.TipSpeed), all.Average(t => t.AskedSpeed), all.Average(t => t.RollError), all[0].Where);
    }

    internal static MoveTrial One(string weapon, string move, int seed, Action<BoxingGame, float, bool>? afterStep = null, FighterTuning? tuning = null, Voxels.FaceSpec? strikerFace = null)
    {
        var kind = KindOf(weapon);
        var body = CharacterRoster.Get(BodyId).Build;
        var target = CharacterRoster.Get(TargetId).Build;
        var textbook = WeaponCatalog.Textbook(kind);
        if (!FormSwordsman.FormNames(kind, textbook.FlowMoves).Contains(move))
        {
            // その武器の技に無い名前は、技のファイル（種類の技か --dir の候補）から足して測る。
            textbook = textbook with { FlowMoves = new Dictionary<string, Motion.MoveFile>(textbook.FlowMoves ?? new Dictionary<string, Motion.MoveFile>()) { [move] = WeaponMovesets.Move(move) } };
        }

        var style = _trying.On(textbook, move) with
        {
            Defense = SwordDefense.None,
            // 動かない相手には、振りかぶりながら詰める歩き（SwordLunge.Approach）が止まる幅の手前で止まり、踏み込みを放たずに技を捨てる。詰めてから踏み込ませる。
            Lunge = textbook.Lunge is { } lunge ? lunge with { Approach = 0f } : null,
            TechniqueWeights = (textbook.TechniqueWeights?.Keys ?? []).Union(FormSwordsman.Forms(kind).Select(f => f.Name)).ToDictionary(name => name, name => name == move ? 1f : 0f),
        };
        var twoHanded = Weapon.CanTwoHand(kind) && Weapon.HandlingOf(kind) != WeaponKind.WoodenClub;
        SwordsmanBot? sword = null;
        using var game = new BoxingGame(tuning, seed: seed, corners: new BoxingCorners("stand", _ => new PassiveControl(),
            s => FormSwordsman.Bot(kind, s, BodyReach, FighterTuning.Default, style) is var bot && (sword = (SwordsmanBot)bot.Armed) is not null ? bot : throw new InvalidOperationException(),
            PlayerWeapon: kind, PlayerTwoHanded: twoHanded, PlayerWear: twoHanded ? HandWear.Glove : HandWear.Shield) { PlayerBody = body, CpuBody = target, PlayerFaceSpec = strikerFace }.StartingAtCorners());
        var (finished, self) = (float.MaxValue, 0);
        var whole = FilledCells(game.Cpu);
        var (nearest, gap) = (float.MaxValue, float.MaxValue);
        var (ran, plan) = (0f, 0f);
        var (tipSpeed, askedSpeed, rollError) = (0f, 0f, float.NaN);
        var (lastTips, lastAsked) = (new Dictionary<float, System.Numerics.Vector3>(), new Dictionary<float, System.Numerics.Vector3>());
        var where = new List<string>();
        var hits = new List<WeaponHitEvent>();
        for (var t = 0f; t < Limit && t < finished + After; t += Dt)
        {
            game.Step(default, Dt);
            afterStep?.Invoke(game, t, sword!.Current is not null);
            if (sword!.Current is not null)
            {
                hits.AddRange(game.WeaponHits.Where(h => h.Attacker == game.Player)); // 技の最中の当たりだけ（構えて寄る間に触れた分は技の測りでない）
                if (sword.Used.Count == 1 && game.WeaponOf(game.Player) is { } held)
                {
                    var flat = game.Cpu.ChestPosition - game.Player.ChestPosition;
                    ran += Dt;
                    plan = sword.Current.Motion.Duration;
                    nearest = MathF.Min(nearest, new System.Numerics.Vector2(flat.X, flat.Z).Length());
                    var pose = game.World.GetState(held.Body.BodyId);
                    var tip = pose.Position + System.Numerics.Vector3.Transform(Weapon.TipOf(held.Kind), pose.Orientation);
                    // 打つ端の速さ（両端で打つ棒は速い方の端）: 実際の武器の点と、手の位置・武器の向きの指令がそのまま叶ったときの点。どちらも体の歩きを含む。
                    var me = game.Player;
                    var command = me.LastCommand.Right;
                    foreach (var x in Weapon.StrikeEndsX(held.Kind))
                    {
                        var end = pose.Position + System.Numerics.Vector3.Transform(new System.Numerics.Vector3(x, 0f, 0f), pose.Orientation);
                        tipSpeed = hits.Count == 0 && lastTips.TryGetValue(x, out var was) ? MathF.Max(tipSpeed, (end - was).Length() / Dt) : tipSpeed;
                        lastTips[x] = end;
                        if (command.Orientation is { } q)
                        {
                            var asked = me.Frame.LocalToWorld(command.TargetLocal + System.Numerics.Vector3.Transform(new System.Numerics.Vector3(x, 0f, 0f) - Weapon.GripOf(held.Kind), q));
                            askedSpeed = hits.Count == 0 && lastAsked.TryGetValue(x, out var before) ? MathF.Max(askedSpeed, (asked - before).Length() / Dt) : askedSpeed;
                            lastAsked[x] = asked;
                            if (hits.Count > 0 && float.IsNaN(rollError))
                            {
                                var desired = System.Numerics.Quaternion.Concatenate(q, System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.UnitY, me.Frame.YawRadians));
                                rollError = MathF.Abs(MotionTools.GripRollCommand.Error(pose.Orientation, desired).Roll) * 180f / MathF.PI;
                            }
                        }
                    }

                    // 当たった所と刃筋: 武器の軸の上の位置（握り 0・先 1）と、刃（ローカル −Y）と当たった点の速度の、軸に直交する面の中の角（0 で刃筋が立つ）。
                    foreach (var h in game.WeaponHits.Where(h => h.Attacker == me))
                    {
                        var inverse = System.Numerics.Quaternion.Conjugate(pose.Orientation);
                        var at = System.Numerics.Vector3.Transform(h.Point - pose.Position, inverse).X;
                        var v = System.Numerics.Vector3.Transform(h.Swing, inverse);
                        var edge = MathF.Atan2(MathF.Abs(v.Z), -v.Y) * 180f / MathF.PI;
                        where.Add(string.Create(CultureInfo.InvariantCulture, $"{(at - Weapon.GripOf(held.Kind).X) / (Weapon.TipOf(held.Kind).X - Weapon.GripOf(held.Kind).X):0.00}×{h.Speed:0.0}×{edge:0}@{ran:0.00}"));
                    }

                    var to = tip - game.Cpu.ChestPosition;
                    gap = MathF.Min(gap, new System.Numerics.Vector2(to.X, to.Z).Length());
                }

                self += game.SelfTouches.Where(s => s.Fighter == game.Player).Sum(s => s.Removed);
            }

            if (finished == float.MaxValue && sword.Used.Count > 0 && sword.Current is null)
            {
                finished = t;
            }

            if (sword.Used.Count > 1)
            {
                break;
            }
        }

        // 相手の体（切り離された破片も含む）から失われたセル。当たりの事件のセルは触れた最初の 1 歩の分だけなので使わない: 突きは続く 0.05 秒ほどで刺さり、
        // 事件だけを足すと 0 に見えた（槍の待ち突きは事件 0・実際 72）。
        var cells = whole - FilledCells(game.Cpu);
        return new MoveTrial(weapon, move, sword!.UsedRange.FirstOrDefault(), sword.Used.FirstOrDefault() == move ? 1 : 0, hits.Count, hits.Count > 0 ? string.Join('+', hits.Select(h => h.Part)) : "—",
            hits.Count > 0 ? hits.Max(h => h.Speed) : 0f, hits.Sum(h => h.Momentum), cells, self, game.WeaponOf(game.Player) is null ? 1 : 0, sword.UsedAt.FirstOrDefault(), nearest, gap, ran, plan, sword.Abandoned, tipSpeed, askedSpeed, float.IsNaN(rollError) ? 0f : rollError, string.Join(' ', where));
    }

    private static int FilledCells(Fighter fighter) => fighter.Voxels is { } v ? v.Parts.Concat(v.Fragments).Sum(p => p.Body.Grid.FilledCount) : 0;

    /// <summary>技の間合いの表を作る腕の長さ [m]（基準の体）。</summary>
    private const float BodyReach = 0.581f;
}
