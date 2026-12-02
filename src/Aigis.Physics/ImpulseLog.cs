using System.Diagnostics;
using System.Numerics;

namespace Aigis.Physics;

/// <summary>
/// A debugging record of every momentum change the world was told to make from OUTSIDE the solver: applied linear and
/// angular impulses, velocity overwrites (as the impulse they amount to) and the per-step drag. Attach one with
/// <c>PhysicsWorld.ImpulseLog</c>; detached (the default) costs one null check per call.
/// <para><b>Read-only.</b> Recording never feeds back into the simulation, so a world with a log attached stays bit-identical.</para>
/// <para><b>Who asked.</b> With <see cref="CaptureSources"/> each entry is labelled with the first caller outside this
/// assembly that is not one of the <see cref="Helpers"/> (pass-through helpers such as a game's own "apply impulse to my
/// part" wrapper), as "Type.Method". That reads a stack trace per call (tens of µs), which is fine for a tool and is why it is opt-in.</para>
/// </summary>
public sealed class ImpulseLog
{
    /// <summary>One recorded momentum change. Linear acts at the body's centre of mass.</summary>
    /// <param name="Body">The body whose momentum changed.</param>
    /// <param name="Linear">Linear impulse (N·s), acting at the body's centre of mass.</param>
    /// <param name="Angular">Angular impulse (N·m·s, world axes).</param>
    /// <param name="Source">Who asked: "Type.Method" of the caller (see the class comment), or the kind of call.</param>
    /// <param name="Step">The world's <see cref="PhysicsWorld.StepCount"/> when it was applied: entries applied after a step and
    /// before the next carry the new count, so a caller can tell "before the solver ran" from "after it" within one game tick.</param>
    public readonly record struct Entry(int Body, Vector3 Linear, Vector3 Angular, string Source, int Step);

    /// <summary>Source label of the per-step linear/angular drag (<see cref="PhysicsWorld.SetDamping"/>).</summary>
    public const string DampingSource = "damping";

    private readonly List<Entry> _entries = [];

    public ImpulseLog(bool captureSources = true, IEnumerable<string>? helpers = null)
    {
        CaptureSources = captureSources;
        Helpers = new HashSet<string>(helpers ?? [], StringComparer.Ordinal);
    }

    /// <summary>Label entries with their caller (costly; see the class comment). Otherwise every entry is labelled by kind.</summary>
    public bool CaptureSources { get; }

    /// <summary>Method names skipped when looking for the caller (pass-through helpers).</summary>
    public IReadOnlySet<string> Helpers { get; }

    public IReadOnlyList<Entry> Entries => _entries;

    /// <summary>Only bodies this accepts are recorded (null = all). Checked before the costly caller lookup.</summary>
    public Func<int, bool>? BodyFilter { get; set; }

    public void Clear() => _entries.Clear();

    internal void Add(int body, Vector3 linear, Vector3 angular, string kind, int step)
    {
        if ((linear == Vector3.Zero && angular == Vector3.Zero) || (BodyFilter is { } filter && !filter(body)))
        {
            return;
        }

        _entries.Add(new Entry(body, linear, angular, CaptureSources && kind != DampingSource ? Caller() ?? kind : kind, step));
    }

    private string? Caller()
    {
        var frames = new StackTrace(2, false).GetFrames();
        var own = typeof(ImpulseLog).Assembly;
        foreach (var frame in frames)
        {
            var method = frame.GetMethod();
            if (method is null || method.DeclaringType?.Assembly == own)
            {
                continue;
            }

            var name = CleanName(method.Name);
            if (Helpers.Contains(name))
            {
                continue;
            }

            var type = method.DeclaringType;
            while (type is { DeclaringType: not null } && (type.Name.StartsWith('<') || type.IsNested && type.Name.Contains("DisplayClass", StringComparison.Ordinal)))
            {
                type = type.DeclaringType;
            }

            return type is null ? name : type.Name + "." + name;
        }

        return null;
    }

    /// <summary>"&lt;ApplyLegs&gt;g__Pull|12_0" (a local function) → "ApplyLegs.Pull"; plain names pass through.</summary>
    public static string CleanName(string name)
    {
        if (name.Length == 0 || name[0] != '<')
        {
            return name;
        }

        var close = name.IndexOf('>', StringComparison.Ordinal);
        if (close < 0)
        {
            return name;
        }

        var outer = name[1..close];
        var local = name.IndexOf("g__", close, StringComparison.Ordinal);
        if (local < 0)
        {
            return outer;
        }

        var end = name.IndexOf('|', local);
        return outer + "." + (end < 0 ? name[(local + 3)..] : name[(local + 3)..end]);
    }
}
