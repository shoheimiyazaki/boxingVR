using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Motion;
using MiniRing.Training;
using MiniRing.Weapons;

namespace MiniRing.Arena;

/// <summary>
/// 試し斬り（tameshigiri、docs/TAMESHIGIRI.md、2026-12-19）: 名簿のキャラ（刀の使い手）が、横に並べた竹を型で一太刀斬り、何本を・どの高さで断てたか・どれが止まったかを数える。
/// 竹は材料でできたボクセルの台付きの的（<see cref="BambooRow"/>）で、刃との接触・削れ・断ち切りは武器どうしの接触と同じ式（竹だけ別の式は無い）。
/// 振りはボットがそのまま出す（<see cref="SwordPractice.Swing"/> と同じ <see cref="SwordsmanBot"/>）。ボットには「相手が型の間合いの所にいる」ように見せ（<see cref="OpponentShifted"/>）、
/// そこに竹を立てる。本物の相手（無防備）は、その後ろの遠くに立つ。
/// <para>
/// 点（<see cref="TameshigiriResult.Score"/>）= 断った本数 + 断てなかった竹の削れ具合。教育（<see cref="FormTune"/>）を磨く目的関数に使える（学ぶのは試合の間だけ: CLAUDE.md §1.8）。
/// </para>
/// </summary>
internal static class TameshigiriLab
{
    /// <summary>本物の相手を、型の間合いよりどれだけ遠くへ置くか [m]（振り抜いた刃・倒れた竹が届かない）。</summary>
    private const float OpponentBehind = 1.6f;

    /// <summary>振り終えてから竹の様子を見続ける時間 [s]（斬られた竹の先が落ちて、削れが止まるまで）。</summary>
    private const float AfterSwing = 0.75f;

    public static readonly string[] OptionNames =
        ["probe", "speeds", "tilts", "char", "form", "forms", "tune", "tune-set", "jobs", "parallel", "count", "spacing", "diameter", "height", "base", "node", "angle", "distance", "weld", "seed", "seeds", "out", "label", "video", "slow", "width", "height-px", "fps"];

    /// <summary>
    /// 相手の見え方を、本物の相手の位置から <paramref name="shift"/> だけ手前へずらして渡す操作元（本物の相手は遠く、ボットには間合いの所に見える）。
    /// ボットが相手として読む位置（頭・胸・両拳・両肩と腰）だけを動かす。相手の形（<see cref="FighterSense.OpponentTargets"/>）は渡さない（狙いを付けない）。
    /// </summary>
    internal sealed class OpponentShifted(IFighterControl inner, Func<FighterSense, Vector3> shift) : IFighterControl
    {
        public FighterCommand Read(in FighterSense sense, float dt)
        {
            var d = shift(sense);
            static GloveSense Moved(GloveSense g, Vector3 d) => g with { Position = g.Position + d };
            var body = sense.OpponentBody;
            var moved = sense with
            {
                OpponentHead = sense.OpponentHead + d,
                OpponentChest = sense.OpponentChest + d,
                OpponentLeft = Moved(sense.OpponentLeft, d),
                OpponentRight = Moved(sense.OpponentRight, d),
                OpponentBody = new BodySense(body.LeftShoulder + d, body.RightShoulder + d, body.Pelvis + d),
                OpponentTargets = null,
            };
            return inner.Read(moved, dt);
        }

        public void OnPunchLanded(Hand hand, float damage) => inner.OnPunchLanded(hand, damage);

        public void OnPunchTaken(in HitEvent hit) => inner.OnPunchTaken(hit);

        public void CarryOver(IFighterControl previous) => inner.CarryOver(previous);
    }

    /// <summary>竹 <paramref name="Index"/> に刃が初めて触れた瞬間（セルが削れた歩）の、触れた所の刃の速さ [m/s] と刃筋のずれ [deg]（その点の速さが刃の面から外れた角）と、その点の高さ [m]（リングの面から）・握りから刃に沿った距離 [m]（Along）・竹の軸からの水平の距離 [m]（Gap）・速さの水平の成分 [m/s]（Across: 竹の軸を横切る速さ。縦の成分は竹の軸に沿って滑る）。</summary>
    internal sealed record Contact(int Index, float Time, float Speed, float EdgeDegrees, bool Swinging = false, float Height = float.NaN, float Along = float.NaN, float Gap = float.NaN, float Across = float.NaN);

    /// <summary>竹の軸（鉛直）にいちばん近い刃の点（握りから切っ先まで）の、速さと刃筋のずれ。</summary>
    private static Contact ContactOf(BoxingGame game, Weapon stalk, int index, float time)
    {
        var sword = game.WeaponOf(game.Player)!;
        var s = game.World.GetState(sword.Body.BodyId);
        var axis = game.World.GetState(stalk.Body.BodyId).Position;
        var grip = Weapon.GripOf(sword.Kind).X;
        var tip = Weapon.TipOf(sword.Kind).X;
        var best = (Distance: float.MaxValue, Velocity: Vector3.Zero, Y: 0f, Along: 0f);
        for (var k = 0; k <= 40; k++)
        {
            var local = new Vector3(grip + ((tip - grip) * k / 40f), 0f, 0f);
            var p = s.Position + Vector3.Transform(local, s.Orientation);
            var d = new Vector2(p.X - axis.X, p.Z - axis.Z).Length();
            if (d < best.Distance)
            {
                best = (d, s.LinearVelocity + Vector3.Cross(s.AngularVelocity, p - s.Position), p.Y, (tip - grip) * k / 40f);
            }
        }

        return new Contact(index, time, best.Velocity.Length(), MotionTools.MotionMetrics.EdgeOffPlaneDegrees(best.Velocity, s.Orientation), Height: best.Y - game.Ring.SurfaceHeight, Along: best.Along, Gap: best.Distance, Across: new Vector2(best.Velocity.X, best.Velocity.Z).Length());
    }

    /// <summary>最後に竹を立てた歩の、本物の相手の頭と胸の中心の高さ [m]（リングの面から。首の高さの的を置く物差し）。</summary>
    internal static (float Head, float Chest) LastTargetHeights { get; private set; }

    /// <summary>
    /// <c>--tune-set "Tempo=1.4,Lift=0.1"</c>: 型の値（教育の差分 <see cref="FormTune"/>）の一部を、名簿の値の上に置き換える（1 撃ずつ型を手で直すため）。
    /// 変えられるのは型の経路・時計だけ（§1.8）。範囲は <see cref="FormTune.Validated"/> が見る。
    /// </summary>
    internal static FormTune Overridden(FormTune tune, string? set)
    {
        if (string.IsNullOrWhiteSpace(set))
        {
            return tune;
        }

        foreach (var pair in set.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var kv = pair.Split('=', 2, StringSplitOptions.TrimEntries);
            if (kv.Length != 2 || !float.TryParse(kv[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var v) || !float.IsFinite(v))
            {
                throw new ArgumentException($"--tune-set は 名前=数 をカンマで区切ります（'{pair}'）。");
            }

            tune = kv[0].ToLowerInvariant() switch
            {
                "tempo" => tune with { Tempo = v },
                "twist" => tune with { Twist = v },
                "lift" => tune with { Lift = v },
                "lean" => tune with { Lean = v },
                "reach" => tune with { Reach = v },
                "follow" => tune with { Follow = v },
                "pitch" => tune with { Tilt = v }, // 刃の傾き（構えの tilt と名前を分ける）
                _ => throw new ArgumentException($"--tune-set の名前は Tempo・Twist・Lift・Lean・Reach・Follow・Pitch（刃の傾き）です（'{kv[0]}'）。"),
            };
        }

        return tune.Validated("tune-set");
    }

    /// <summary>1 回の試し斬り。<paramref name="watch"/> は物理の 1 歩ごとに、竹の様子（<see cref="BambooRow"/>）を添えて呼ぶ（動画・測りのため）。</summary>
    internal static (TameshigiriResult Result, float SwordMass, IReadOnlyList<Contact> Contacts) Run(FighterCharacter who, string form, FormTune tune, TameshigiriSpec spec, int seed,
        Action<BoxingGame, float, bool, IReadOnlyList<StalkState>>? watch = null)
    {
        var style = who.WeaponStyle ?? throw new ArgumentException($"{who.Id} は武器のボットを持ちません。");
        BambooRow? row = null;
        Func<BambooRow>? build = null; // 竹はボットが振り始める歩に立てる（それまでの、剣が構えへ動く最中に刃が竹へ触れて根元で折らないため）
        var scene = new SwordPractice.SwingScene(
            range => range + OpponentBehind,
            (bot, gap, range) => new OpponentShifted(bot, sense =>
            {
                // 相手の足から胸まで、間合いと同じ分だけ手前（斬る人の側）へ。向きは今の相手の胸への水平の向き。
                var toward = sense.OpponentChest - sense.Self.Origin;
                toward.Y = 0f;
                return toward.LengthSquared() > 1e-8f ? -Vector3.Normalize(toward) * (gap - range) : Vector3.Zero;
            }),
            (game, gap, range) =>
            {
                var facing = game.Cpu.ChestPosition - game.Player.ChestPosition;
                facing.Y = 0f;
                facing = Vector3.Normalize(facing);
                // 並びの中心: 振り始める歩の斬る人の胸から、型の間合いだけ正面へ（斬る人の足は、ボットが相手との間合いを取り終えた所にある）。
                build = () =>
                {
                    // 首の高さの物差し（読むだけ）: 立った相手（本物の相手、標準の体）の頭と胸の中心の、リングの面からの高さ。
                    LastTargetHeights = (game.Cpu.HeadPosition.Y - game.Ring.SurfaceHeight, game.Cpu.ChestPosition.Y - game.Ring.SurfaceHeight);
                    return row = BambooRow.Build(game, spec, game.Player.ChestPosition + (facing * (range + spec.Distance)), facing);
                };
            });
        float swordMass = 0f;
        IReadOnlyList<StalkState> last = [];
        var contacts = new List<Contact>();
        var swingEnd = float.MaxValue; // 最後に技が動いていた時刻（振り終わりの判定）
        var outcome = SwordPractice.Swing(who, style, SwordPractice.Technique(who, form, tune), seed, SwordPractice.Victim("standard"), (game, t, active) =>
        {
            swordMass = Weapon.MassOf(game.WeaponOf(game.Player)?.Kind ?? WeaponKind.Katana);
            if (row is null && active)
            {
                build!(); // 振り始める歩に立てる（構えへ動く最中の刃が竹に触れない）
            }

            if (row is null)
            {
                return;
            }

            if (swingEnd < float.MaxValue && t > swingEnd + AfterSwing)
            {
                return; // 振り終えた後（体が竹の並びへ戻る・倒れる）は数えない
            }

            var now = row.Observe(t);
            if (last.Count == now.Count)
            {
                for (var i = 0; i < now.Count; i++)
                {
                    if (last[i].CellsLost == 0 && now[i].CellsLost > 0)
                    {
                        contacts.Add(ContactOf(game, row.Stalks[i], i, t) with { Swinging = active });
                    }
                }
            }

            last = now;
            if (active)
            {
                swingEnd = t;
            }
            watch?.Invoke(game, t, active, last);
        }, scene: scene);
        return (new TameshigiriResult(last, outcome.Swung, outcome.TipPeak, outcome.EdgeDeg), swordMass, contacts);
    }

    public static int Command(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        if (o.Get("probe") is { } probe)
        {
            return Probe(o, probe);
        }

        if (o.Get("jobs") is { } jobs)
        {
            return Batch(o, jobs);
        }

        var who = CharacterRoster.Get(o.Get("char") ?? "jin");
        var forms = o.List("forms", o.List("form", ["flow-kesa"]));
        var seeds = o.Int("seeds", 1, min: 1);
        var seed0 = o.Int("seed", 1);
        var spec = SpecFrom(o, TameshigiriSpec.Standard);
        var tuneName = o.Get("tune") ?? "trained";
        var c = CultureInfo.InvariantCulture;
        var csv = new StringBuilder("char,form,tune,seed,count,spacing,diameter,cut,cutMidway,stopped,score,tipPeakMps,tipEnergyJ,edgeDeg,cutHeights,cutTimes,contactSpeeds,contactEdgeDeg\n");
        var summary = new StringBuilder();
        summary.AppendLine(string.Create(c, $"# tameshigiri {who.Id} physics {Fighter.PhysicsVersion} logic {BoxerBot.LogicVersion} materials {MiniRing.Materials.MaterialTable.Version} tune {tuneName} {o.Get("label") ?? ""}"));
        summary.AppendLine(string.Create(c, $"# 竹 {spec.Count} 本・間隔 {spec.Spacing * 100f:0} cm・径 {spec.Diameter * 1000f:0} mm・台の高さ {spec.BaseHeight:0.00} m・竹の高さ {spec.Height:0.00} m・並びの向き {spec.RowAngle:0}°"));
        summary.AppendLine("form\t平均の断った本数\t最大\t止まった(平均)\t刃先の最速 m/s\t刃先のエネルギー J\t刃筋のずれ deg\t断面の高さ m(平均)");
        var cellsPerStalk = 1f;
        var shots = new List<SwingVideo.Shot>();
        IReadOnlyList<StalkState>? hud = null; // 動画の隅の表示（今の竹の様子）
        foreach (var form in forms)
        {
            var tune = Overridden(tuneName == "textbook" ? FormTune.Identity : who.WeaponStyle?.Forms?.GetValueOrDefault(form) ?? FormTune.Identity, o.Get("tune-set"));
            Console.WriteLine(string.Create(c, $"{form} の型の値: Tempo {tune.Tempo:0.###} Twist {tune.Twist:0.###} Lift {tune.Lift:0.###} Lean {tune.Lean:0.###} Reach {tune.Reach:0.###} Follow {tune.Follow:0.###}"));
            var results = new List<TameshigiriResult>();
            for (var k = 0; k < seeds; k++)
            {
                var (result, mass, contacts) = Run(who, form, tune, spec, seed0 + k);
                results.Add(result);
                cellsPerStalk = BambooCells(spec);
                var energy = 0.5f * mass * result.TipPeak * result.TipPeak;
                var tipLength = Weapon.TipOf(who.Weapon!.Value).X - Weapon.GripOf(who.Weapon!.Value).X;
                Console.WriteLine(string.Create(c, $"相手の頭の中心 {LastTargetHeights.Head:0.000} m・胸の中心 {LastTargetHeights.Chest:0.000} m（リングの面から）"));
                csv.AppendLine(string.Create(c,
                    $"{who.Id},{form},{tuneName},{seed0 + k},{spec.Count},{spec.Spacing:0.###},{spec.Diameter:0.###},{result.Cut},{result.CutMidway},{result.Stopped},{result.Score(cellsPerStalk):0.00},{result.TipPeak:0.00},{energy:0.0},{result.EdgeDegrees:0.0},"
                    + $"\"{string.Join(' ', result.Stalks.Select(s => s.Cut ? s.Top.ToString("0.00", c) : "-"))}\",\"{string.Join(' ', result.Stalks.Select(s => s.Cut ? s.CutAt.ToString("0.000", c) : "-"))}\",\"{string.Join(' ', Enumerable.Range(0, spec.Count).Select(i => contacts.FirstOrDefault(x => x.Index == i)?.Speed.ToString("0.0", c) ?? "-"))}\",\"{string.Join(' ', Enumerable.Range(0, spec.Count).Select(i => contacts.FirstOrDefault(x => x.Index == i)?.EdgeDegrees.ToString("0", c) ?? "-"))}\""));
                Console.WriteLine(string.Create(c, $"{form} seed {seed0 + k}: 断った {result.Cut}/{spec.Count}（途中 {result.CutMidway}）・止まった {result.Stopped}・刃先 {result.TipPeak:0.0} m/s（{energy:0} J）・刃筋 {result.EdgeDegrees:0}° ・高さ {string.Join(' ', result.Stalks.Select(s => s.Cut ? s.Top.ToString("0.00", c) : "-"))}・触れた所の刃の速さ {string.Join(' ', contacts.Select(x => $"{x.Index}:{x.Speed:0.0}@{x.Time:0.00}{(x.Swinging ? "" : "(技の外)")}"))} m/s・刃筋 {string.Join(' ', contacts.Select(x => $"{x.Index}:{x.EdgeDegrees:0}°"))}・触れた高さ {string.Join(' ', contacts.Select(x => $"{x.Index}:{x.Height:0.00}"))} m・握りから {string.Join(' ', contacts.Select(x => $"{x.Index}:{x.Along:0.00}/{tipLength:0.00}"))} m（軸から {string.Join(' ', contacts.Select(x => $"{x.Index}:{x.Gap * 100f:0}"))} cm）・横切る速さ {string.Join(' ', contacts.Select(x => $"{x.Index}:{x.Across:0.0}"))} m/s・削れたセル {string.Join(' ', result.Stalks.Select(t => t.CellsLost))}"));
            }

            var heights = results.SelectMany(r => r.CutHeights).ToList();
            var mass0 = Weapon.MassOf(who.Weapon!.Value);
            summary.AppendLine(string.Create(c,
                $"{form}\t{results.Average(r => r.Cut):0.00}\t{results.Max(r => r.Cut)}\t{results.Average(r => r.Stopped):0.00}\t{results.Average(r => r.TipPeak):0.0}\t{results.Average(r => 0.5f * mass0 * r.TipPeak * r.TipPeak):0}\t{results.Average(r => r.EdgeDegrees):0}\t{(heights.Count == 0 ? "-" : heights.Average().ToString("0.00", c))}"));
            shots.Add(new SwingVideo.Shot("試し斬り", $"{who.Name}・{form}", string.Create(c, $"竹 {spec.Count} 本・間隔 {spec.Spacing * 100f:0} cm・径 {spec.Diameter * 1000f:0} mm"), afterStep =>
            {
                var (r, _, _) = Run(who, form, tune, spec, seed0, (game, t, active, states) =>
                {
                    hud = states;
                    afterStep(game, t, active);
                });
                return string.Create(c, $"cut {r.Cut}/{spec.Count} stopped {r.Stopped} tip {r.TipPeak:0.0}");
            }));
        }

        Console.Write(summary.ToString());
        if (o.Get("out") is { } outPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
            File.WriteAllText(outPath, csv.ToString());
            File.WriteAllText(Path.ChangeExtension(outPath, ".md"), summary.ToString());
            Console.WriteLine($"書いた: {outPath}");
        }

        if (o.Get("video") is { } video)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(video))!);
            var maker = new SwingVideo(o.Int("width", 1280, min: 64), o.Int("height-px", 720, min: 64), o.Int("fps", 30, min: 1), o.Float("slow", 6f, min: 1f))
            {
                Camera = game =>
                {
                    var facing = game.Cpu.ChestPosition - game.Player.ChestPosition;
                    facing.Y = 0f;
                    facing = Vector3.Normalize(facing);
                    var lateral = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, facing));
                    var mid = game.Player.ChestPosition + (facing * 1.0f);
                    // 斬る人の斜め後ろ・右上から、竹の並びと刃の通り道が見えるように（真横から見ると竹が重なる）。
                    return (mid - (facing * 0.9f) - (lateral * 2.6f) + new Vector3(0f, 0.5f, 0f), mid - new Vector3(0f, 0.1f, 0f));
                },
                StatusLine = (_, _) => $"竹を断った本数: {hud?.Count(s => s.Cut) ?? 0} / {spec.Count}",
            };
            maker.Make(shots, video, Console.Out);
            Console.WriteLine($"動画: {video}");
        }

        return 0;
    }

    /// <summary>
    /// 一括（<c>--jobs file --parallel N --out csv</c>）: 1 回の起動で多数の振りを並列に回す（型の値を広く探すため。決定的: 1 つの振りの結果は並べ方に依らない）。
    /// 行: <c>名前|型|tune-set|的の差分</c>（的の差分は <c>diameter=0.12,distance=0.05,base=1.03,count=2</c> のように、<c>--count</c> などと同じ名前。無い値は引数の的）。# で始まる行は飛ばす。
    /// </summary>
    private static int Batch(Options o, string jobsPath)
    {
        var who = CharacterRoster.Get(o.Get("char") ?? "jin");
        var baseSpec = SpecFrom(o, TameshigiriSpec.Standard);
        var tuneName = o.Get("tune") ?? "trained";
        var c = CultureInfo.InvariantCulture;
        var lines = File.ReadAllLines(jobsPath).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#')).ToArray();
        var jobs = lines.Select(line =>
        {
            var f = line.Split('|');
            if (f.Length < 2)
            {
                throw new ArgumentException($"--jobs の行は 名前|型|tune-set|的の差分 です（'{line}'）。");
            }

            var form = f[1].Trim();
            var start = tuneName == "textbook" ? FormTune.Identity : who.WeaponStyle?.Forms?.GetValueOrDefault(form) ?? FormTune.Identity;
            var tune = Overridden(start, f.Length > 2 ? f[2] : null);
            var spec = baseSpec;
            foreach (var kv in (f.Length > 3 ? f[3] : "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(x => x.Split('=', 2, StringSplitOptions.TrimEntries)))
            {
                var v = float.Parse(kv[1], c);
                spec = kv[0] switch
                {
                    "count" => spec with { Count = (int)v },
                    "spacing" => spec with { Spacing = v },
                    "diameter" => spec with { Diameter = v },
                    "height" => spec with { Height = v },
                    "base" => spec with { BaseHeight = v },
                    "node" => spec with { NodeSpacing = v },
                    "angle" => spec with { RowAngle = v },
                    "distance" => spec with { Distance = v },
                    _ => throw new ArgumentException($"的の差分の名前が違います（'{kv[0]}'）。"),
                };
            }

            return (Label: f[0].Trim(), Form: form, Tune: tune, Spec: spec.Validated());
        }).ToArray();
        var rows = new string[jobs.Length];
        var done = 0;
        var tipLength = Weapon.TipOf(who.Weapon!.Value).X - Weapon.GripOf(who.Weapon!.Value).X;
        Parallel.For(0, jobs.Length, new ParallelOptions { MaxDegreeOfParallelism = o.Int("parallel", Environment.ProcessorCount, min: 1) }, i =>
        {
            var j = jobs[i];
            var (r, _, contacts) = Run(who, j.Form, j.Tune, j.Spec, o.Int("seed", 1));
            string Each(Func<Contact, string> f) => string.Join(' ', Enumerable.Range(0, j.Spec.Count).Select(k => contacts.FirstOrDefault(x => x.Index == k) is { } x ? f(x) : "-"));
            rows[i] = string.Create(c,
                $"\"{j.Label}\",{j.Form},{j.Tune.Tempo:0.###},{j.Tune.Twist:0.###},{j.Tune.Lift:0.###},{j.Tune.Lean:0.###},{j.Tune.Reach:0.###},{j.Tune.Follow:0.###},{j.Spec.Count},{j.Spec.Diameter:0.###},{j.Spec.Distance:0.###},{j.Spec.BaseHeight:0.###},"
                + $"{r.Cut},{r.CutMidway},{r.Stopped},{r.TipPeak:0.0},{r.EdgeDegrees:0},\"{string.Join(' ', r.Stalks.Select(s => s.Cut ? s.Top.ToString("0.00", c) : "-"))}\",\"{Each(x => x.Height.ToString("0.00", c))}\",\"{Each(x => x.Speed.ToString("0.0", c))}\","
                + $"\"{Each(x => x.Across.ToString("0.0", c))}\",\"{Each(x => (x.Along / tipLength).ToString("0.00", c))}\",\"{Each(x => x.EdgeDegrees.ToString("0", c))}\",\"{string.Join(' ', r.Stalks.Select(s => s.CellsLost))}\"");
            var n = Interlocked.Increment(ref done);
            if (n % 20 == 0 || n == jobs.Length)
            {
                Console.Error.WriteLine($"{n}/{jobs.Length}");
            }
        });
        var outPath = o.Get("out") ?? throw new ArgumentException("--jobs には --out が要ります。");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
        File.WriteAllText(outPath, "label,form,tempo,twist,lift,lean,reach,follow,count,diameter,distance,base,cut,cutMidway,stopped,tipPeakMps,edgeDeg,cutHeights,contactHeights,contactSpeeds,acrossSpeeds,alongFrac,contactEdgeDeg,cellsLost\n" + string.Join('\n', rows) + "\n");
        Console.WriteLine($"書いた: {outPath}（{jobs.Length} 振り）");
        return 0;
    }

    /// <summary>コマンドの引数から的の設定を作る（無ければ <paramref name="defaults"/>）。</summary>
    private static TameshigiriSpec SpecFrom(Options o, TameshigiriSpec defaults) => new TameshigiriSpec(
        o.Int("count", defaults.Count, min: 1), o.Float("spacing", defaults.Spacing, min: 0.01f), o.Float("diameter", defaults.Diameter, min: 0.005f), o.Float("height", defaults.Height, min: 0.1f),
        o.Float("base", defaults.BaseHeight, min: 0f), o.Float("node", defaults.NodeSpacing, min: 0f), o.Float("angle", defaults.RowAngle), o.Float("distance", defaults.Distance),
        o.Float("weld", defaults.WeldFrequency, min: 0.1f)).Validated();

    /// <summary>
    /// 物差し（<c>--probe free</c>）: 腕の無い刀を、速さ × 刃筋の傾きの格子で一直線に飛ばし、断った本数の表を出す（<see cref="TameshigiriProbe.FreeSlash"/>）。
    /// 刃先の運動エネルギーと刃筋が、斬れる本数をどう決めるか。
    /// </summary>
    private static int Probe(Options o, string probe)
    {
        if (probe != "free")
        {
            Console.Error.WriteLine($"--probe は free です（'{probe}'）。");
            return 2;
        }

        var speeds = o.List("speeds", ["4", "8", "12", "16", "22"]).Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        var tilts = o.List("tilts", ["0", "15", "30", "45", "60", "90"]).Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        var spec = SpecFrom(o, TameshigiriSpec.Standard with { Count = 3 });
        var c = CultureInfo.InvariantCulture;
        var mass = TameshigiriProbe.SwordMass;
        var jobs = speeds.SelectMany(s => tilts.Select(t => (Speed: s, Tilt: t))).ToArray();
        var results = new TameshigiriResult[jobs.Length];
        Parallel.For(0, jobs.Length, new ParallelOptions { MaxDegreeOfParallelism = 2 }, i => results[i] = TameshigiriProbe.FreeSlash(jobs[i].Speed, true, jobs[i].Tilt, spec));
        var md = new StringBuilder();
        md.AppendLine(string.Create(c, $"# tameshigiri probe free physics {Fighter.PhysicsVersion} materials {MiniRing.Materials.MaterialTable.Version}（刀 {mass:0.00} kg・竹 {spec.Count} 本・径 {spec.Diameter * 1000f:0} mm・間隔 {spec.Spacing * 100f:0} cm）"));
        md.AppendLine("竹の途中で断った本数（+根 = 根元で外れた本数、止 = 触れて削れたが断てなかった本数）。刃を先にして飛ばす。行 = 速さ [m/s]（エネルギー J）、列 = 刃筋の傾き [度]");
        md.AppendLine("| 速さ (J) | " + string.Join(" | ", tilts.Select(t => t.ToString("0", c) + "°")) + " |");
        md.AppendLine("|---|" + string.Concat(tilts.Select(_ => "---|")));
        foreach (var s in speeds)
        {
            md.AppendLine(string.Create(c, $"| {s:0} ({0.5f * mass * s * s:0}) | ")
                + string.Join(" | ", tilts.Select(t =>
                {
                    var r = results[Array.FindIndex(jobs, j => j.Speed == s && j.Tilt == t)];
                    return $"{r.CutMidway}" + (r.Cut > r.CutMidway ? $"+根{r.Cut - r.CutMidway}" : "") + (r.Stopped > 0 ? $"（止{r.Stopped}）" : "");
                })) + " |");
        }

        Console.Write(md.ToString());
        if (o.Get("out") is { } outPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
            File.WriteAllText(outPath, md.ToString());
            Console.WriteLine($"書いた: {outPath}");
        }

        return 0;
    }

    /// <summary>竹 1 本（台を除く）のセルの数（削れた割合を出す物差し）。</summary>
    private static float BambooCells(TameshigiriSpec spec) => BambooRow.BambooGrid(spec).Initial(MiniRing.Voxels.BoxerAnatomy.Bamboo);
}
