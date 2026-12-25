using System.Collections.Concurrent;
using System.Diagnostics.Tracing;
using System.Globalization;

namespace MiniRing.Arena;

/// <summary>
/// 実行中に JIT が組み立てたメソッドの名前と時刻を集める（<c>perf --jit 1</c>）。計測なしの 1 周目で重いフレームが「初めて通るコード」の組み立てなら、
/// どの道が <see cref="GameWarmup"/> で通っていないかを名前で見る。集めるあいだは少し遅くなるので、合否の測定には付けない。
/// </summary>
internal sealed class JitNames : EventListener
{
    private const string RuntimeEvents = "Microsoft-Windows-DotNETRuntime";

    /// <summary>JIT の事象のキーワード（.NET の実行時の事象の定義）。</summary>
    private const EventKeywords Jit = (EventKeywords)0x10;

    // MethodFlags の 7〜9 ビット目が最適化の段。4 = 裏のスレッドが後から差し替える最適化済みのコードで、試合を待たせない。
    private const int TierShift = 7;
    private const uint TierMask = 7;
    private const uint BackgroundTier = 4;

    private readonly ConcurrentQueue<Entry> _entries = new();

    private readonly record struct Entry(DateTime Utc, string Name);

    /// <summary><paramref name="from"/>〜<paramref name="to"/>（UTC）に、呼んだスレッドを待たせて組み立てたメソッド（裏のスレッドの再最適化は入れない）。</summary>
    public IReadOnlyList<string> Between(DateTime from, DateTime to) =>
        [.. _entries.Where(e => e.Utc >= from && e.Utc <= to).Select(e => e.Name)];

    protected override void OnEventSourceCreated(EventSource eventSource)
    {
        if (eventSource.Name == RuntimeEvents)
        {
            EnableEvents(eventSource, EventLevel.Verbose, Jit);
        }
    }

    protected override void OnEventWritten(EventWrittenEventArgs eventData)
    {
        if (eventData.EventName?.StartsWith("MethodLoadVerbose", StringComparison.Ordinal) != true || eventData.PayloadNames is not { } names || eventData.Payload is not { } values)
        {
            return;
        }

        object? Value(string key) => names.IndexOf(key) is >= 0 and var i ? values[i] : null;
        var tier = (Convert.ToUInt32(Value("MethodFlags"), CultureInfo.InvariantCulture) >> TierShift) & TierMask;
        if (tier != BackgroundTier)
        {
            _entries.Enqueue(new Entry(eventData.TimeStamp.ToUniversalTime(), $"{Value("MethodNamespace")}.{Value("MethodName")}"));
        }
    }
}
