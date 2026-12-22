namespace MiniRing.Gimmicks;

/// <summary>ギミックの見た目（<c>look.json</c>）。描画と音だけで、試合にも記録にも入らない。</summary>
/// <param name="Color">色（R, G, B、0〜1）。</param>
/// <param name="Model">車体などのモデルの見た目の名前。</param>
/// <param name="Gap">そばの足場の縁までのすき間 [m]（警報灯を縁の上へ置く）。</param>
public sealed record GimmickLook(float[]? Color = null, string? Model = null, float? Gap = null)
{
    internal static GimmickLook FromJson(string? json, string id) =>
        json is null ? new GimmickLook() : GimmickValues.Read<GimmickLook>(GimmickValues.ParseObject(json, $"ギミック {id} の見た目"), $"ギミック {id} の見た目");
}
