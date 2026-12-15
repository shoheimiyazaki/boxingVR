using System.Numerics;
using System.Text.Json.Serialization;

namespace MiniRing.Studio;

/// <summary>ユーザーが窓で指した 1 点（指摘のピン）。言葉はチャットで受けるので、ここは「いつ・どの部位・そのときの値」だけを持つ。</summary>
public sealed record FeedbackPin(
    [property: JsonPropertyName("n")] int Number,
    [property: JsonPropertyName("t")] double Seconds,
    [property: JsonPropertyName("fighter")] string Fighter,
    [property: JsonPropertyName("scene")] string Scene,
    [property: JsonPropertyName("part")] string Part,
    [property: JsonPropertyName("position")] float[] Position,
    [property: JsonPropertyName("speed")] float Speed,
    [property: JsonPropertyName("distanceFromRay")] float DistanceFromRay);

/// <summary>
/// 画面の点から指された部位を選ぶ（画面の光線に最も近い部位の中心。半径 <see cref="PickRadiusMeters"/> の内だけ）。
/// 溜まったピンは <see cref="Drain"/> で一度に取り出して空にする（MCP の <c>get_feedback</c>）。
/// </summary>
public sealed class FeedbackPins
{
    /// <summary>光線と部位の中心の距離の上限（物理の m。体の部位の太さの目安で、これより遠い点は指していない）。</summary>
    public const float PickRadiusMeters = 0.16f;
    public const int MaxPins = 50;

    private readonly object _gate = new();
    private readonly List<FeedbackPin> _pins = [];
    private int _next = 1;

    public int Count { get { lock (_gate) { return _pins.Count; } } }

    /// <summary>光線（物理の座標）に最も近い部位。<paramref name="parts"/> は (名前, 中心, 速さ)。範囲内に無ければ null。</summary>
    public static (string Part, Vector3 Center, float Speed, float Distance)? Pick(Vector3 origin, Vector3 direction, IEnumerable<(string Name, Vector3 Center, float Speed)> parts)
    {
        var dir = Vector3.Normalize(direction);
        (string, Vector3, float, float)? best = null;
        foreach (var (name, center, speed) in parts)
        {
            var along = Math.Max(0f, Vector3.Dot(center - origin, dir)); // 後ろは指していない
            var distance = Vector3.Distance(center, origin + (dir * along));
            if (distance <= PickRadiusMeters && (best is null || distance < best.Value.Item4)) { best = (name, center, speed, distance); }
        }
        return best;
    }

    public FeedbackPin Add(double seconds, string fighter, string scene, string part, Vector3 position, float speed, float distance)
    {
        lock (_gate)
        {
            var pin = new FeedbackPin(_next++, seconds, fighter, scene, part, [position.X, position.Y, position.Z], speed, distance);
            _pins.Add(pin);
            if (_pins.Count > MaxPins) { _pins.RemoveAt(0); }
            return pin;
        }
    }

    /// <summary>溜まったピンを取り出して空にする。</summary>
    public IReadOnlyList<FeedbackPin> Drain()
    {
        lock (_gate)
        {
            var all = _pins.ToArray();
            _pins.Clear();
            return all;
        }
    }
}
