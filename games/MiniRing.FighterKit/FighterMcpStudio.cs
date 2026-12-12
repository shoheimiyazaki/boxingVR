using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using MiniRing.Studio;

namespace MiniRing.FighterKit;

/// <summary>窓（vgv-studio）を開く方針: <c>vgv-fighter mcp --studio auto|always|never</c>。</summary>
internal enum StudioMode { Auto, Always, Never }

/// <summary>MCP の口から窓へのつなぎ（名前付きパイプ。<see cref="StudioSession"/> の合言葉つき）。窓が無いときは何もしない（頭なしでも全部動く）。</summary>
internal static class StudioClient
{
    public static StudioMode Mode { get; set; } = StudioMode.Auto;

    private static long _lastNarrate;

    /// <summary>窓へ 1 つ要求する。窓が無い・答えない・拒まれたら null（理由は <paramref name="why"/>）。</summary>
    public static StudioReply? Send(Func<string, StudioRequest> make, TimeSpan timeout, out string why)
    {
        why = "";
        var session = StudioSession.Read();
        if (session is null) { why = "スタジオの窓が開いていません / studio window is not open"; return null; }
        try
        {
            using var pipe = new NamedPipeClientStream(".", session.Pipe, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
            pipe.Connect((int)timeout.TotalMilliseconds);
            var line = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(make(session.Token)) + "\n");
            pipe.Write(line);
            pipe.Flush();
            using var reader = new StreamReader(pipe, new UTF8Encoding(false));
            var text = reader.ReadLine();
            return text is null ? null : JsonSerializer.Deserialize<StudioReply>(text);
        }
        catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException or JsonException)
        {
            why = "スタジオの窓につながりません: " + e.Message;
            return null;
        }
    }

    /// <summary>窓の活動の流れへ 1 行（失敗は黙って無視。道具の邪魔をしない）。1 秒に 1 回までに間引く。</summary>
    public static void Narrate(string text, bool force = true)
    {
        if (Mode == StudioMode.Never || string.IsNullOrWhiteSpace(text)) { return; }
        var now = Stopwatch.GetTimestamp();
        if (!force && (now - Interlocked.Read(ref _lastNarrate)) < Stopwatch.Frequency) { return; }
        Interlocked.Exchange(ref _lastNarrate, now);
        _ = Task.Run(() => Send(t => new StudioRequest(t, "narrate", Text: text), TimeSpan.FromMilliseconds(500), out _));
    }

    /// <summary>窓を探して起動する（同じフォルダの vgv-studio、環境変数 VGV_STUDIO_EXE でも指せる）。</summary>
    public static string? FindExecutable()
    {
        if (Environment.GetEnvironmentVariable("VGV_STUDIO_EXE") is { Length: > 0 } fromEnv && File.Exists(fromEnv)) { return fromEnv; }
        var name = OperatingSystem.IsWindows() ? "vgv-studio.exe" : "vgv-studio";
        var path = Path.Combine(AppContext.BaseDirectory, name);
        return File.Exists(path) ? path : null;
    }

    public static StudioReply? Open(string? id, string root, out string why)
    {
        why = "";
        if (Mode == StudioMode.Never) { why = "--studio never で起動されています / started with --studio never"; return null; }
        if (StudioSession.Read() is null)
        {
            var exe = FindExecutable();
            if (exe is null) { why = "vgv-studio が見つかりません（vgv-fighter と同じフォルダに置くか VGV_STUDIO_EXE で指定） / vgv-studio not found"; return null; }
            var start = new ProcessStartInfo(exe) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = false, WorkingDirectory = Path.GetDirectoryName(exe)! };
            start.ArgumentList.Add("--root");
            start.ArgumentList.Add(root);
            if (id is not null) { start.ArgumentList.Add("--fighter"); start.ArgumentList.Add(id); }
            try
            {
                var process = Process.Start(start);
                if (process is null) { why = "vgv-studio を起動できません / could not start vgv-studio"; return null; }
                // 標準出力・標準エラーは捨てる（MCP の標準出力に混ざらないように）。
                process.OutputDataReceived += (_, _) => { };
                process.ErrorDataReceived += (_, _) => { };
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
            {
                why = "vgv-studio を起動できません: " + e.Message;
                return null;
            }
            var deadline = Stopwatch.StartNew();
            while (deadline.Elapsed < TimeSpan.FromSeconds(30))
            {
                if (StudioSession.Read() is not null) { break; }
                Thread.Sleep(200);
            }
            if (StudioSession.Read() is null) { why = "30 秒待ってもスタジオの窓がつながりません / studio did not come up in 30 s"; return null; }
        }
        return Send(t => new StudioRequest(t, "status"), TimeSpan.FromSeconds(5), out why);
    }
}

internal static class FighterMcpStudioTools
{
    private static CallToolResult Json(object value, bool error = false)
        => new() { Content = [new TextContentBlock { Text = JsonSerializer.Serialize(value) }], IsError = error };

    private static CallToolResult Reply(StudioReply? reply, string why)
        => reply is null ? Json(new { ok = false, error = why }, true) : Json(reply, !reply.Ok);

    [McpServerTool(Name = "studio_open"), Description("スタジオの窓を開く（開いていればつなぐ）/ Open the studio window (or attach).")]
    public static CallToolResult Open(string? id = null, string? root = null)
    {
        var reply = StudioClient.Open(id, Kit.Root(KitArgs.Parse(root is null ? [] : ["--root", root])), out var why);
        return Reply(reply, why);
    }

    [McpServerTool(Name = "studio_status"), Description("窓の状態 / Studio window status.")]
    public static CallToolResult Status()
    {
        var reply = StudioClient.Send(t => new StudioRequest(t, "status"), TimeSpan.FromSeconds(3), out var why);
        return reply is null ? Json(new { ok = true, open = false, message = why }) : Json(new { ok = true, open = true, fighter = reply.Fighter, scene = reply.Scene, camera = reply.Camera });
    }

    [McpServerTool(Name = "show"), Description("窓に体を表示 / Show a fighter in the studio (scene: stand|bag|dummy; camera: front|side|top).")]
    public static CallToolResult Show(string id, string scene = "stand", string? camera = null)
    {
        var reply = StudioClient.Send(t => new StudioRequest(t, "show", id, scene, camera), TimeSpan.FromSeconds(10), out var why);
        return Reply(reply, why);
    }

    [McpServerTool(Name = "narrate"), Description("窓の活動の流れに 1 行出す（窓が無ければ何もしない）/ Add a line to the studio activity stream.")]
    public static CallToolResult Narrate(string text)
    {
        var reply = StudioClient.Send(t => new StudioRequest(t, "narrate", Text: text), TimeSpan.FromSeconds(3), out _);
        return Json(new { ok = true, delivered = reply?.Ok == true });
    }

    [McpServerTool(Name = "capture"), Description("体の絵を PNG で返す（窓が表示中のファイターを画面外で描く。窓が無ければ id を使う）/ Capture a picture of the shown fighter (rendered off-screen).")]
    public static CallToolResult Capture(string? id = null, string view = "oblique", int width = 512, string? root = null)
    {
        var shown = StudioClient.Send(t => new StudioRequest(t, "status"), TimeSpan.FromSeconds(2), out _)?.Fighter;
        var target = id ?? shown;
        if (target is null) { return Json(new { ok = false, error = "id がなく、窓にも表示中のファイターがありません / no id and nothing shown" }, true); }
        try
        {
            var image = FighterMcpRender.Render(Kit.Root(KitArgs.Parse(root is null ? [] : ["--root", root])), target, view, width);
            return new CallToolResult { Content = [ImageContentBlock.FromBytes(image, "image/png")] };
        }
        catch (KitException e) { return Json(new { ok = false, error = e.Message, errorEn = e.MessageEn }, true); }
    }
}
