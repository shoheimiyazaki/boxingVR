using System.Collections;
using Aigis.Render;

namespace MiniRing.Replay;

/// <summary>
/// 場面 1 枚の部品の並び: 前の場面と同じだった先頭（リング・会場の部品と飾り）は場面どうしで同じ配列を指し、残り（体・破片・動く物）だけを場面ごとに持つ。
/// 見せ方のある会場は飾りが千個近くあり、場面ごとに写すとリプレイの上限をすぐ使い切って、場面の間隔が粗くなる。
/// </summary>
public sealed class FrameInstances : IReadOnlyList<PrimitiveInstance>
{
    private readonly PrimitiveInstance[] _still;
    private readonly PrimitiveInstance[] _own;

    internal FrameInstances(PrimitiveInstance[] still, PrimitiveInstance[] own) => (_still, _own) = (still, own);

    public int Count => _still.Length + _own.Length;

    /// <summary>この場面だけが持つ数（残りは共有）。</summary>
    public int OwnCount => _own.Length;

    public PrimitiveInstance this[int index] => index < _still.Length ? _still[index] : _own[index - _still.Length];

    public IEnumerator<PrimitiveInstance> GetEnumerator() => _still.Concat(_own).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>場面の部品を写す。動かない先頭がどこまでかは、続く場面を比べて決める（何が動くかを知らなくてよい）。</summary>
internal sealed class FrameInstanceRecorder
{
    private PrimitiveInstance[] _still = [];
    private bool _started;

    public FrameInstances Capture(IReadOnlyList<PrimitiveInstance> instances)
    {
        ArgumentNullException.ThrowIfNull(instances);
        if (!_started)
        {
            (_still, _started) = ([.. instances], true);
            return new FrameInstances(_still, []);
        }

        var same = 0;
        while (same < _still.Length && same < instances.Count && _still[same].Equals(instances[same]))
        {
            same++;
        }

        if (same < _still.Length)
        {
            _still = _still[..same]; // 動く物が混じっていた: ここから先の場面は短い方を共有する
        }

        var own = new PrimitiveInstance[instances.Count - same];
        for (var i = 0; i < own.Length; i++)
        {
            own[i] = instances[same + i];
        }

        return new FrameInstances(_still, own);
    }
}
