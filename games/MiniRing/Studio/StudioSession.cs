using System.Text.Json;
using System.Text.Json.Serialization;
using MiniRing.Characters;

namespace MiniRing.Studio;

/// <summary>
/// スタジオの窓（vgv-studio）と MCP の口（vgv-fighter mcp）のつなぎの約束（docs/plans/FIGHTER_STUDIO_PLAN.md §2）。
/// 窓は起動すると名前付きパイプを開き、起動ごとの合言葉とともに <see cref="SessionPath"/> へ書く。口はそれを読んでつなぐ。やり取りは JSON の 1 行ずつ。
/// この PC の中だけ（名前付きパイプは外からは来ない）。合言葉が違う要求は拒む。
/// </summary>
public sealed record StudioSession(
    [property: JsonPropertyName("pipe")] string Pipe,
    [property: JsonPropertyName("token")] string Token,
    [property: JsonPropertyName("pid")] int Pid)
{
    /// <summary>つなぎのファイルを置くフォルダ: ユーザーのファイターのフォルダの隣の <c>studio</c>（既定は %LOCALAPPDATA%\MiniRing\studio）。</summary>
    public static string Directory => Path.Combine(Path.GetDirectoryName(UserFighters.Root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) ?? UserFighters.Root, "studio");

    public static string SessionPath => Path.Combine(Directory, "session.json");

    /// <summary>新しいつなぎ（パイプ名と合言葉はランダム）。</summary>
    public static StudioSession Create() => new(
        // determinism-ok: 窓の接続先の識別子であり、試合の計算には渡さない。
        "vgv-studio-" + Guid.NewGuid().ToString("N"),
        Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16)),
        Environment.ProcessId);

    public void Write()
    {
        System.IO.Directory.CreateDirectory(Directory);
        var temp = SessionPath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this));
        File.Move(temp, SessionPath, overwrite: true);
    }

    /// <summary>自分が書いたつなぎなら消す（終わるとき）。</summary>
    public void Delete()
    {
        try
        {
            if (Read() is { } current && current.Token == Token) { File.Delete(SessionPath); }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>今のつなぎ。無い・壊れている・プロセスが死んでいるなら null。</summary>
    public static StudioSession? Read()
    {
        try
        {
            if (!File.Exists(SessionPath)) { return null; }
            var session = JsonSerializer.Deserialize<StudioSession>(File.ReadAllText(SessionPath));
            if (session is null || string.IsNullOrEmpty(session.Pipe) || string.IsNullOrEmpty(session.Token)) { return null; }
            try { System.Diagnostics.Process.GetProcessById(session.Pid).Dispose(); }
            catch (ArgumentException) { return null; }
            return session;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }
}

/// <summary>窓への 1 つの要求（<c>cmd</c>: status / show / narrate / capture / ping）。</summary>
public sealed record StudioRequest(
    [property: JsonPropertyName("token")] string Token,
    [property: JsonPropertyName("cmd")] string Cmd,
    [property: JsonPropertyName("id")] string? Id = null,
    [property: JsonPropertyName("scene")] string? Scene = null,
    [property: JsonPropertyName("camera")] string? Camera = null,
    [property: JsonPropertyName("text")] string? Text = null,
    [property: JsonPropertyName("options")] string[]? Options = null,
    [property: JsonPropertyName("timeoutSeconds")] int? TimeoutSeconds = null,
    [property: JsonPropertyName("dummy")] string? Dummy = null,
    [property: JsonPropertyName("seconds")] double? Seconds = null,
    [property: JsonPropertyName("seed")] int? Seed = null,
    [property: JsonPropertyName("root")] string? Root = null,
    [property: JsonPropertyName("move")] string? Move = null,
    [property: JsonPropertyName("handle")] string? Handle = null,
    [property: JsonPropertyName("to")] float[]? To = null);

/// <summary>窓の答え。</summary>
public sealed record StudioReply(
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("message")] string Message = "",
    [property: JsonPropertyName("fighter")] string? Fighter = null,
    [property: JsonPropertyName("scene")] string? Scene = null,
    [property: JsonPropertyName("camera")] string? Camera = null,
    [property: JsonPropertyName("error")] string? Error = null,
    [property: JsonPropertyName("choice")] string? Choice = null,
    [property: JsonPropertyName("choiceIndex")] int? ChoiceIndex = null,
    [property: JsonPropertyName("timedOut")] bool? TimedOut = null,
    [property: JsonPropertyName("pins")] string? Pins = null);
