using System.Globalization;
using System.Numerics;
using System.Text.Json;
using MiniRing.Locomotion.Walker;

namespace MiniRing.Arena.MotionTools;

/// <summary>
/// walker（docs/plans/WALKING_CONTROLLER_PLAN.md）: 簡略の二足（下半身だけ）を場面（<see cref="WalkerScenes"/>）で回し、剛体の箱の姿勢と歩行の記録を
/// <c>&lt;out&gt;.walker.json</c> に書く（tools/walkcard.py が 3 面の動画と 1 枚の絵にする）。試合・ファイターは使わない（体は独自の物理の世界）。
/// </summary>
internal static class WalkerCommand
{
    public static readonly string[] OptionNames = ["scene", "seconds", "every", "out", "push", "push-dir", "push-at", "sweep", "tune"];

    /// <summary>押しの掃き（<c>--sweep</c>）の強さ [m/s]: 肩を押される程度から、勢いのある蹴りより強い所まで。</summary>
    private static readonly float[] SweepLevels = [0.3f, 0.6f, 1.0f, 1.5f, 2.0f];

    public static int Run(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        if (o.Get("sweep") is not null)
        {
            return Sweep(o);
        }

        var scene = o.Get("scene") ?? "walk";
        var (seconds, forward) = scene == "push" ? WalkerScenes.Push(PushOf(o), o.Float("push-at", 1.5f, min: 0.1f)) : WalkerScenes.Get(scene);
        seconds = o.Float("seconds", seconds, min: 0.1f);
        var every = o.Int("every", 8, min: 1); // 240 Hz の 8 歩ごと = 30 コマ / 秒
        var outBase = Path.GetFullPath(o.Get("out") ?? $"media_tmp/walker/{scene}");
        Directory.CreateDirectory(Path.GetDirectoryName(outBase)!);

        using var sim = new WalkerSim(TuningOf(o));
        var body = sim.Body;
        var world = sim.World;
        var bodies = body.AllBodies.Select(id => new
        {
            id,
            name = world.TryGetName(id) ?? id.ToString(CultureInfo.InvariantCulture),
            center = Arr(body.BoxOf(id).Center),
            half = Arr(body.BoxOf(id).Half),
        }).ToList();
        var frames = new List<object>();
        var events = new List<object>();
        var index = 0;
        sim.Run(seconds, forward, f =>
        {
            if (f.Event is not null)
            {
                events.Add(new { t = f.Time, text = f.Event });
            }

            if (index++ % every != 0)
            {
                return;
            }

            frames.Add(new
            {
                t = f.Time,
                state = f.State.ToString(),
                forward = f.Forward,
                next = f.NextSwing,
                steps = sim.Controller.Steps,
                poses = body.AllBodies.Select(id =>
                {
                    var s = world.GetState(id);
                    return new[] { s.Position.X, s.Position.Y, s.Position.Z, s.Orientation.X, s.Orientation.Y, s.Orientation.Z, s.Orientation.W };
                }).ToArray(),
                com = Arr(f.Com),
                dcm = new[] { f.Dcm.X, f.Dcm.Y },
                cop = new[] { f.CopCommand.X, f.CopCommand.Y },
                anchors = new[] { Arr(f.LeftAnchor), Arr(f.RightAnchor) },
                targets = new[] { Arr(f.LeftTarget), Arr(f.RightTarget) },
                roles = new[] { f.LeftRole.ToString(), f.RightRole.ToString() },
                loads = new[] { f.LeftLoad / body.Weight, f.RightLoad / body.Weight },
                tilt = f.PelvisTilt,
                saturated = f.Saturated,
                tangential = new[] { sim.Support.Report.Tangential[0], sim.Support.Report.Tangential[1] },
                force = new[] { Arr(sim.LastRun!.FootForce[0]), Arr(sim.LastRun!.FootForce[1]) },
                hip = new[] { Arr(sim.LastRun!.HipTorque[0]), Arr(sim.LastRun!.HipTorque[1]) },
                ankle = new[] { Arr(sim.LastRun!.AnkleTorque[0]), Arr(sim.LastRun!.AnkleTorque[1]) },
                upper = new { torque = Arr(sim.LastRun!.Upper.Torque), rate = Arr(sim.LastRun!.Upper.MomentumRate), granted = Arr(sim.LastRun!.Upper.Granted), asked = Arr(sim.LastRun!.UpperAsked) },
                speed = f.ForwardSpeedCommand,
                height = sim.LastCommand.PelvisHeight,
                lift = sim.LastCommand.LiftAcceleration,
                landing = sim.Controller.State == WalkState.Swing ? Arr(sim.Controller.Landing) : null,
            });
        });

        var path = outBase + ".walker.json";
        var document = new { scene, seconds, dt = WalkerSim.Dt * every, command = "walker " + string.Join(' ', Environment.GetCommandLineArgs().Skip(2)), bodies, frames, events, steps = sim.Controller.Steps, state = sim.Controller.State.ToString() };
        File.WriteAllText(path, JsonSerializer.Serialize(document));
        var last = sim.Frames[^1];
        Console.WriteLine($"{scene}: {seconds:0.0} 秒、着地 {sim.Controller.Steps} 歩、終わりの状態 {sim.Controller.State}、重心 ({last.Com.X:0.000}, {last.Com.Y:0.000}, {last.Com.Z:0.000})");
        Console.WriteLine($"  体: 全質量 {body.TotalMass:0.0} kg、骨盤 {world.GetMass(body.Pelvis):0.0} kg、上半身の質点 {body.UpperMass:0.0} kg（腰から {body.UpperArm:0.000} m、腰のまわりの慣性 {sim.Upper.PivotInertia:0.00} kg·m²、腰のトルクの上限 {body.UpperTorque:0} N·m）");
        Console.WriteLine($"  止まった {Stops(sim.Frames)} 回、同じ足を続けて振り出した {Repeats(sim.Frames)} 回、振り出しの間の支えの足のずれの最大 {WorstStanceSlip(sim.Frames):0.000} m");
        foreach (var e in sim.Frames.Where(f => f.Event is not null))
        {
            Console.WriteLine($"  t={e.Time:0.000} {e.State} {e.Event}");
        }

        Console.WriteLine(path);
        Console.WriteLine($"次に見る: py -3 tools/walkcard.py {Path.GetRelativePath(Environment.CurrentDirectory, path)}");
        return 0;
    }

    private static float[] Arr(Vector3 v) => [v.X, v.Y, v.Z];

    /// <summary>停止（Stopped）に入った回数。</summary>
    private static int Stops(IReadOnlyList<WalkFrame> frames) =>
        Enumerable.Range(1, frames.Count - 1).Count(i => frames[i].State == WalkState.Stopped && frames[i - 1].State != WalkState.Stopped);

    /// <summary>振り出しの始まりで、前の振り出しと同じ足だった回数（交互でない）。</summary>
    private static int Repeats(IReadOnlyList<WalkFrame> frames)
    {
        var swings = Enumerable.Range(1, frames.Count - 1)
            .Where(i => frames[i].State == WalkState.Swing && frames[i - 1].State != WalkState.Swing)
            .Select(i => frames[i].NextSwing).ToList();
        return Enumerable.Range(1, Math.Max(0, swings.Count - 1)).Count(i => swings[i] == swings[i - 1]);
    }

    /// <summary>振り出しの間に、支えの足（足裏の中心）がアンカーから水平にずれた最大 [m]（滑り・転がり）。</summary>
    private static float WorstStanceSlip(IReadOnlyList<WalkFrame> frames) => frames
        .Where(f => f.State == WalkState.Swing)
        .Select(f =>
        {
            var stance = 1 - f.NextSwing;
            var sole = stance == 0 ? f.LeftSole : f.RightSole;
            var anchor = stance == 0 ? f.LeftAnchor : f.RightAnchor;
            return Vector2.Distance(new Vector2(sole.X, sole.Z), new Vector2(anchor.X, anchor.Z));
        })
        .DefaultIfEmpty(0f).Max();

    /// <summary>
    /// 調整値（<c>--tune 名前=値,名前=値</c>: <see cref="WalkerTuning"/> の float・bool の値を差し替えて比べる。調べるための道具で、採る値は WalkerTuning の既定へ書く）。
    /// </summary>
    private static WalkerTuning TuningOf(Options o)
    {
        var tuning = new WalkerTuning();
        if (o.Get("tune") is not { } list)
        {
            return tuning;
        }

        foreach (var pair in list.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=');
            var property = parts.Length == 2 ? typeof(WalkerTuning).GetProperty(parts[0].Trim()) : null;
            if (property is null || (property.PropertyType != typeof(float) && property.PropertyType != typeof(float?) && property.PropertyType != typeof(bool)))
            {
                throw new ArgumentException($"--tune は WalkerTuning の float か bool の値を 名前=値 で: {pair}");
            }

            property.SetValue(tuning, property.PropertyType == typeof(bool) ? bool.Parse(parts[1]) : float.Parse(parts[1], CultureInfo.InvariantCulture));
        }

        return tuning;
    }

    private static Vector3 PushOf(Options o)
    {
        var name = o.Get("push-dir") ?? "back";
        if (!WalkerScenes.PushDirections.TryGetValue(name, out var direction))
        {
            throw new ArgumentException($"--push-dir は {string.Join(" / ", WalkerScenes.PushDirections.Keys)} のどれか: {name}");
        }

        return direction * o.Float("push", 0.6f, min: 0f);
    }

    /// <summary>
    /// 押しの掃き: 向き 4 つ × 強さ（<see cref="SweepLevels"/>）× 押す時刻（<c>--push-at</c> の並び、既定 1.5 秒）を回し、耐えたか（終わりに両足で止まっていて
    /// 倒れていない）を表にする。押す時刻を変えて数えるのは、立ち姿の小さな揺れの位相で成否が変わる（ぎりぎりの所にある）ため。1 本ずつは独立の世界なので
    /// 並べて回す（どの 1 本も単スレッドで、結果は回す順に依らない）。
    /// </summary>
    private static int Sweep(Options o)
    {
        var levels = o.Get("push") is { } list
            ? list.Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray()
            : SweepLevels;
        var directions = o.Get("push-dir") is { } d ? d.Split(',') : [.. WalkerScenes.PushDirections.Keys];
        var times = (o.Get("push-at") ?? "1.5").Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();
        var tuning = TuningOf(o);
        var runs = (from name in directions from level in levels from at in times select (name, level, at)).ToArray();
        var results = new (bool Ok, int Steps, float Tilt)[runs.Length];
        Parallel.For(0, runs.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, i =>
        {
            var (name, level, at) = runs[i];
            var (seconds, forward) = WalkerScenes.Push(WalkerScenes.PushDirections[name] * level, at);
            using var sim = new WalkerSim(tuning);
            var start = sim.Support.Report.Com;
            var fell = false;
            var tilt = 0f;
            sim.Run(seconds, forward, f =>
            {
                fell |= f.Com.Y < 0.8f * start.Y || f.PelvisTilt > MathF.PI / 4f;
                tilt = MathF.Max(tilt, f.PelvisTilt);
            });
            results[i] = (!fell && sim.Controller.State == WalkState.Stopped, sim.Controller.Steps, tilt);
        });

        Console.WriteLine($"押しの掃き（重心の速さの変化 [m/s]、押す時刻 {string.Join("/", times)} 秒、押して 4 秒見る）。k/n = n 本のうち両足で止まった本数。( ) は着地の歩数の平均・骨盤の傾きの最大の平均");
        Console.WriteLine("向き/強さ  " + string.Join("  ", levels.Select(l => $"{l,14:0.0}")));
        var total = 0;
        var best = new List<string>();
        foreach (var name in directions)
        {
            var cells = new List<string>();
            var held = 0f;
            var broken = false;
            foreach (var level in levels)
            {
                var cell = runs.Select((r, i) => (r, i)).Where(x => x.r.name == name && x.r.level == level).Select(x => results[x.i]).ToArray();
                var ok = cell.Count(c => c.Ok);
                total += ok;
                // 弱い方から続けて全部耐えた所まで（途中で 1 本でも倒れたら、それより強い所で耐えても数えない: 耐えられる強さは押しの強さに単調のはず）。
                broken |= ok < cell.Length;
                if (!broken)
                {
                    held = level;
                }

                cells.Add($"{ok}/{cell.Length}({cell.Average(c => c.Steps):0.0},{cell.Average(c => c.Tilt) * 180f / MathF.PI:0}°)");
            }

            best.Add($"{name} {held:0.0}");
            Console.WriteLine($"{name,-10} " + string.Join("  ", cells.Select(c => $"{c,14}")));
        }

        Console.WriteLine($"弱い方から続けて全部耐えた最大: {string.Join("、", best)}。止まった本数の合計 {total}/{runs.Length}");
        return 0;
    }
}
