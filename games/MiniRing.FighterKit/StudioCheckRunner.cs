using System.Text.Json.Nodes;

namespace MiniRing.FighterKit;

/// <summary>窓から既存の check を実行する入口。</summary>
public static class StudioCheckRunner
{
    public static JsonObject Run(string root, string id, Action<string> progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        using var writer = new StringWriter();
        CheckCommand.Progress.Value = progress;
        try
        {
            Kit.Run(["check", id, "--root", root, "--json"], writer);
            return JsonNode.Parse(writer.ToString())!.AsObject();
        }
        finally { CheckCommand.Progress.Value = null; }
    }
}
