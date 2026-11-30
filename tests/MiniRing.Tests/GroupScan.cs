using System.Runtime.CompilerServices;

namespace MiniRing.Tests;

/// <summary>
/// <c>IKGroup.ExclusiveSum</c> for the tests' groups of real threads (one <see cref="Barrier"/> per group): each thread posts its value, waits, and sums
/// the posted values before it and in all; waits again before the slots can be reused.
/// </summary>
internal static class GroupScan
{
    private static readonly ConditionalWeakTable<Barrier, int[]> Slots = new();

    /// <summary><c>IKGroup.AtomicMin</c> for threads of the tests' groups: the least of all the values, whatever the order they arrive in.</summary>
    public static void AtomicMin(ref int target, int value)
    {
        int seen;
        do
        {
            seen = Volatile.Read(ref target);
            if (value >= seen)
            {
                return;
            }
        }
        while (Interlocked.CompareExchange(ref target, value, seen) != seen);
    }

    public static int ExclusiveSum(Barrier? barrier, int id, int size, int value, out int total, Action wait)
    {
        if (barrier is null || size == 1)
        {
            total = value;
            return 0;
        }

        var slots = Slots.GetValue(barrier, b => new int[b.ParticipantCount]);
        slots[id] = value;
        wait();
        var before = 0;
        total = 0;
        for (var t = 0; t < size; t++)
        {
            before += t < id ? slots[t] : 0;
            total += slots[t];
        }

        wait();
        return before;
    }
}
