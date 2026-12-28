using System.Text.Json;
using MiniRing.Presentation;

namespace MiniRing.Desktop;

/// <summary>リプレイの画面で最後に出していた表示を、次に開くときのために残す（<c>replay_view.json</c>）。壊れていれば既定に戻してログに出す。</summary>
internal sealed record ReplayViewSettings(ReplayLayers Layers, bool InvertY)
{
    public static ReplayViewSettings Default { get; } = new(ReplayLayers.Default, false);

    public static ReplayViewSettings Load(string path, Action<string> log)
    {
        ArgumentNullException.ThrowIfNull(log);
        try
        {
            if (!File.Exists(path)) { return Default; }
            var read = JsonSerializer.Deserialize<ReplayViewSettings>(File.ReadAllText(path)) ?? throw new JsonException("空の設定です。");
            const ReplayLayers known = ReplayLayers.Analysis | ReplayLayers.Default | ReplayLayers.Graphs;
            return (read.Layers & ~known) == 0 ? read : throw new JsonException($"知らない表示 {(int)read.Layers} です。");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            log($"リプレイの表示の設定 {path} を読めないため既定に戻します: {e.Message}");
            return Default;
        }
    }

    public void Save(string path, Action<string> log)
    {
        ArgumentNullException.ThrowIfNull(log);
        try { File.WriteAllText(path, JsonSerializer.Serialize(this)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { log($"リプレイの表示の設定 {path} を保存できません: {e.Message}"); }
    }
}
