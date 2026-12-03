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
    public static readonly string[] OptionNames = ["scene", "seconds", "every", "out"];

    public static int Run(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        var scene = o.Get("scene") ?? "walk";
        var (seconds, forward) = WalkerScenes.Get(scene);
        seconds = o.Float("seconds", seconds, min: 0.1f);
        var every = o.Int("every", 8, min: 1); // 240 Hz の 8 歩ごと = 30 コマ / 秒
        var outBase = Path.GetFullPath(o.Get("out") ?? $"media_tmp/walker/{scene}");
        Directory.CreateDirectory(Path.GetDirectoryName(outBase)!);

        using var sim = new WalkerSim();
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
                speed = f.ForwardSpeedCommand,
                landing = sim.Controller.State == WalkState.Swing ? Arr(sim.Controller.Landing) : null,
            });
        });

        var path = outBase + ".walker.json";
        var document = new { scene, seconds, dt = WalkerSim.Dt * every, command = "walker " + string.Join(' ', Environment.GetCommandLineArgs().Skip(2)), bodies, frames, events, steps = sim.Controller.Steps, state = sim.Controller.State.ToString() };
        File.WriteAllText(path, JsonSerializer.Serialize(document));
        var last = sim.Frames[^1];
        Console.WriteLine($"{scene}: {seconds:0.0} 秒、着地 {sim.Controller.Steps} 歩、終わりの状態 {sim.Controller.State}、重心 ({last.Com.X:0.000}, {last.Com.Y:0.000}, {last.Com.Z:0.000})");
        foreach (var e in sim.Frames.Where(f => f.Event is not null))
        {
            Console.WriteLine($"  t={e.Time:0.000} {e.State} {e.Event}");
        }

        Console.WriteLine(path);
        Console.WriteLine($"次に見る: py -3 tools/walkcard.py {Path.GetRelativePath(Environment.CurrentDirectory, path)}");
        return 0;
    }

    private static float[] Arr(Vector3 v) => [v.X, v.Y, v.Z];
}
