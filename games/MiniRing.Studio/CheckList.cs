using System.Numerics;
using System.Text.Json.Nodes;

namespace MiniRing.Studio;

internal enum CheckColor { Green, Yellow, Red, Gray }
internal sealed record CheckRow(string Name, CheckColor Color, string Detail, JsonObject? Scene);

/// <summary>表示順、状態色、矩形とクリック判定を描画から独立させる。</summary>
internal static class CheckList
{
    private static readonly string[] Names = ["bout", "techniques", "self-weapon", "determinism", "drill-attack", "drill-guard"];
    public static IReadOnlyList<CheckRow> Rows(JsonArray steps) => Names.Select(name =>
    {
        var step = steps.OfType<JsonObject>().FirstOrDefault(s => (string?)s["name"] == name);
        var scene = step?["scene"] as JsonObject;
        var color = (string?)step?["status"] switch { "ok" => CheckColor.Green, "warn" => CheckColor.Yellow, "fail" => CheckColor.Red, _ => CheckColor.Gray };
        var detail = (string?)step?["detail"] ?? "結果がありません";
        try { if (scene is null) { throw new ArgumentException("再生する場面がありません"); } _ = CheckPlayback.Parse(scene); }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or FormatException) { color = CheckColor.Gray; detail = e.Message; scene = null; }
        return new CheckRow(name, color, detail, scene?.DeepClone().AsObject());
    }).ToArray();
    public static (Vector2 Center, Vector2 Size) Layout(Vector2 screen, int index)
        => (new Vector2(300, (screen.Y / 2) - 20 + (index * 48)), new Vector2(520, 40)); // 左側（体は中央・体質カードは右）。上の活動の流れの下
    public static int HitTest(Vector2 point, Vector2 screen)
    {
        for (var i = 0; i < Names.Length; i++)
        {
            var (center, size) = Layout(screen, i);
            if (MathF.Abs(point.X - center.X) <= size.X / 2 && MathF.Abs(point.Y - center.Y) <= size.Y / 2) { return i; }
        }
        return -1;
    }
}
