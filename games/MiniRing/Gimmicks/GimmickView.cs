using System.Numerics;

namespace MiniRing.Gimmicks;

/// <summary>ギミックの段: 何も起きていない・前触れ・危ない動きの最中・終わった。</summary>
public enum GimmickPhase
{
    Idle,
    Warned,
    Active,
    Spent,
}

/// <summary>ギミックの部品 1 つの今の様子（物理の空間）: 名前・中心・向き・半分の大きさ。見えていない部品（しまってある電車）は並べない。</summary>
public readonly record struct GimmickPart(string Name, Vector3 Center, Quaternion Orientation, Vector3 Half)
{
    /// <summary>部品の広がりの割合 <paramref name="at"/>（−1〜1）から、部品の座標で <paramref name="offset"/> [m] ずれた点。</summary>
    public Vector3 Point(Vector3 at, Vector3 offset) => Center + Vector3.Transform((Half * at) + offset, Orientation);
}

/// <summary>
/// 全部の種類に共通の、今の様子（描画・灯り・カメラが読む。試合には響かない）。読む側は種類を知らず、パッケージの <c>look.json</c>（<see cref="GimmickLook"/>）が
/// 部品と信号を名前で使う。
/// </summary>
/// <param name="Name">置いた物の名前。</param>
/// <param name="Phase">段。</param>
/// <param name="Parts">部品。</param>
/// <param name="Signals">灯りなどの点き具合（名前 → 0..1）。無い名前は 0。</param>
public sealed record GimmickView(string Name, GimmickPhase Phase, IReadOnlyList<GimmickPart> Parts, IReadOnlyDictionary<string, float>? Signals = null)
{
    public GimmickPart? Part(string? name)
    {
        foreach (var part in Parts)
        {
            if (part.Name == name)
            {
                return part;
            }
        }

        return null;
    }

    public float Signal(string name) => Signals is not null && Signals.TryGetValue(name, out var value) ? value : 0f;
}
