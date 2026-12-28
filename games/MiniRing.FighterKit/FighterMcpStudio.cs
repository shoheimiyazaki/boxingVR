using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using MiniRing.Studio;
using MiniRing.Training;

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
            if (text is null) { why = "窓が答えずに閉じました / the studio closed without answering"; return null; }
            return JsonSerializer.Deserialize<StudioReply>(text);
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

    [McpServerTool(Name = "studio_edit_move"), Description("拳の経路の値を検証して保存 / Validate and save punch path values.")]
    public static CallToolResult EditMove(string id, string move, JsonElement values, string? root = null)
    {
        try
        {
            var folder = Kit.Root(KitArgs.Parse(root is null ? [] : ["--root", root]));
            var before = MeasureBag(folder, id, move);
            var result = StudioMoveEditor.Edit(folder, id, move, values);
            var after = MeasureBag(folder, id, move);
            StudioClient.Narrate($"{id}: {move} の経路を保存しました" + (before is { } b && after is { } a ? $"（J {b.Impulse:0.0} → {a.Impulse:0.0}）" : ""));
            return Json(new { ok = true, move = result, measure = Compare(before, after) });
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            return Json(new { ok = false, error = e.Message }, true);
        }
    }

    private readonly record struct BagMean(double Impulse, double Energy, double Speed, double Mass, int Landed);

    /// <summary>同じ種・同じ体で袋を 8 秒打たせた平均（play と同じ BagSession）。測れない技・武器持ちは null。</summary>
    private static BagMean? MeasureBag(string root, string id, string move)
    {
        if (!FighterMcpTools.PlayCombos.TryGetValue(move, out var combo)) { return null; }
        var fighter = FighterMcpData.Resolve(root, id).Character;
        if (fighter.Weapon is not null) { return null; }
        var run = BagSession.Run(fighter.Style, fighter.Build, [new BagRound(combo, 8f)], 1);
        if (run.Punches.Count == 0) { return new BagMean(0, 0, 0, 0, 0); }
        return new BagMean(run.Punches.Average(p => p.Impulse), run.Punches.Average(p => p.Energy), run.Punches.Average(p => p.Speed), run.Punches.Average(p => p.ImpactMass), run.Punches.Count);
    }

    private static object? Compare(BagMean? before, BagMean? after)
        => before is { } b && after is { } a
            ? new
            {
                seed = 1, seconds = 8,
                before = new { impulseNs = Math.Round(b.Impulse, 3), energyJ = Math.Round(b.Energy, 3), approachSpeedMs = Math.Round(b.Speed, 3), impactMassKg = Math.Round(b.Mass, 3), landed = b.Landed },
                after = new { impulseNs = Math.Round(a.Impulse, 3), energyJ = Math.Round(a.Energy, 3), approachSpeedMs = Math.Round(a.Speed, 3), impactMassKg = Math.Round(a.Mass, 3), landed = a.Landed },
                deltaImpulseNs = Math.Round(a.Impulse - b.Impulse, 3),
            }
            : null;

    [McpServerTool(Name = "studio_undo_move"), Description("直前の拳の経路の保存を取り消す（履歴は窓・MCPで共有、20 件）/ Undo the last saved punch path edit.")]
    public static CallToolResult UndoMove(string id, string move, string? root = null)
    {
        try
        {
            var folder = Kit.Root(KitArgs.Parse(root is null ? [] : ["--root", root]));
            if (!StudioMoveEditor.Undo(folder, id, move)) { return Json(new { ok = false, error = "元に戻す履歴がありません" }, true); }
            StudioClient.Narrate($"{id}: {move} の経路を元に戻しました");
            return Json(new { ok = true });
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            return Json(new { ok = false, error = e.Message }, true);
        }
    }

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

    [McpServerTool(Name = "show"), Description("窓に体を表示 / Show a fighter in the studio (scene: stand|bag|dummy|checks|move|pose|swing; camera: front|side|top; dummy: still|guard|evade; move: 技の名前。swing なら木刀の型 flow-men など、または保存した my-…).")]
    public static CallToolResult Show(string id, string scene = "stand", string? camera = null, string? dummy = null, string? move = null)
    {
        var reply = StudioClient.Send(t => new StudioRequest(t, "show", id, scene, camera, Dummy: dummy, Move: move), TimeSpan.FromSeconds(10), out var why);
        return Reply(reply, why);
    }

    [McpServerTool(Name = "studio_play_scene"), Description("check の scene をスタジオの窓で再生 / Play a check scene in the studio window.")]
    public static CallToolResult PlayScene(JsonElement scene)
    {
        if (StudioClient.Mode == StudioMode.Never) { return Json(new { ok = false, error = "窓を使わない設定です / studio disabled" }, true); }
        if (scene.ValueKind != JsonValueKind.Object) { return Json(new { ok = false, error = "scene はオブジェクトです / scene must be an object" }, true); }
        var reply = StudioClient.Send(t => new StudioRequest(t, "play_scene", Text: scene.GetRawText()), TimeSpan.FromSeconds(5), out var why);
        return Reply(reply, why);
    }
    [McpServerTool(Name = "ask_user"), Description("窓に質問と選択肢のボタン（最大 4 つ）を出し、押された答えを返す。窓が無ければ {unavailable:true}（チャットで聞く）/ Ask the user in the studio window with up to 4 option buttons; returns {choice, choiceIndex} or {unavailable:true} (ask in chat instead).")]
    public static CallToolResult AskUser(string question, string[] options, int timeoutSeconds = 120)
    {
        if (string.IsNullOrWhiteSpace(question) || options is null || options.Length == 0 || options.Length > 4 || options.Any(string.IsNullOrWhiteSpace))
        {
            return Json(new { ok = false, error = "質問と、1〜4 個の選択肢が要ります / a question and 1-4 non-empty options are required" }, true);
        }
        var seconds = Math.Clamp(timeoutSeconds, 5, 600);
        if (StudioClient.Mode == StudioMode.Never) { return Json(new { ok = true, unavailable = true, reason = "窓を使わない設定です / studio disabled" }); }
        var reply = StudioClient.Send(t => new StudioRequest(t, "ask", Text: question, Options: options, TimeoutSeconds: seconds), TimeSpan.FromSeconds(3), out var why);
        if (reply is null) { return Json(new { ok = true, unavailable = true, reason = why }); }
        if (!reply.Ok) { return Json(new { ok = true, unavailable = true, reason = reply.Error ?? "窓が質問を受けられません / the window could not take the question" }); }
        return reply.TimedOut == true
            ? Json(new { ok = true, answered = false, timedOut = true })
            : Json(new { ok = true, answered = true, choice = reply.Choice, choiceIndex = reply.ChoiceIndex });
    }

    [McpServerTool(Name = "compare_versions"), Description("窓で、履歴の版（fighter_history の hash）の体を今の体に半透明で重ねる。hash を省くか off で消す / Overlay a history version (hash from fighter_history) on the shown fighter as a translucent ghost; omit hash or pass 'off' to clear.")]
    public static CallToolResult CompareVersions(string? hash = null)
    {
        var reply = StudioClient.Send(t => new StudioRequest(t, "ghost", Text: hash ?? "off"), TimeSpan.FromSeconds(5), out var why);
        return Reply(reply, why);
    }

    [McpServerTool(Name = "ct"), Description("窓に CT の断面（骨・臓器・血管・損傷）を出す: axis = axial|coronal|sagittal、slice = 0〜119（頭側が小さい）。axis を off で消す / Show a CT section in the window (axis axial|coronal|sagittal, slice 0-119); axis 'off' hides it.")]
    public static CallToolResult Ct(string axis = "axial", int? slice = null)
    {
        var reply = StudioClient.Send(t => new StudioRequest(t, "ct", Text: axis, Camera: slice?.ToString(System.Globalization.CultureInfo.InvariantCulture)), TimeSpan.FromSeconds(5), out var why);
        return Reply(reply, why);
    }

    [McpServerTool(Name = "get_feedback"), Description("ユーザーが窓で P キー（か中ボタン）で指した点（部位・位置・速さ・時刻）を返して空にする。言葉はチャットで受ける / Pins the user placed in the studio window with the P key or middle click (part, position, speed, time); drains the queue.")]
    public static CallToolResult GetFeedback()
    {
        var reply = StudioClient.Send(t => new StudioRequest(t, "feedback"), TimeSpan.FromSeconds(3), out var why);
        if (reply is null) { return Json(new { ok = true, unavailable = true, reason = why, pins = Array.Empty<object>() }); }
        var pins = reply.Pins is null ? new JsonArray() : JsonNode.Parse(reply.Pins)!.AsArray();
        return Json(new { ok = true, count = pins.Count, pins });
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
