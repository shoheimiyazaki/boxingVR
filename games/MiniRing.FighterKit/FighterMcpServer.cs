using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using MiniRing.Characters;
using MiniRing.Motion;
using MiniRing.Diagnostics;
using MiniRing.Training;
using MiniRing.Studio;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace MiniRing.FighterKit;

internal static class FighterMcpServer
{
    public static async Task RunAsync()
    {
        var tools = new McpServerPrimitiveCollection<McpServerTool>();
        foreach (var method in typeof(FighterMcpTools).GetMethods(BindingFlags.Public | BindingFlags.Static)
                     .Concat(typeof(FighterMcpStudioTools).GetMethods(BindingFlags.Public | BindingFlags.Static))
                     .Where(m => m.GetCustomAttribute<McpServerToolAttribute>() is not null))
        {
            tools.Add(McpServerTool.Create(method));
        }
        if (StudioClient.Mode == StudioMode.Always)
        {
            _ = Task.Run(() => StudioClient.Open(null, Kit.Root(KitArgs.Parse([])), out _));
        }
        var options = new McpServerOptions { ServerInfo = new Implementation { Name = "vgv-fighter", Version = Kit.KitVersion }, ToolCollection = tools };
        await using var server = McpServer.Create(new StdioServerTransport(options), options);
        await server.RunAsync().ConfigureAwait(false);
    }
}

internal static class FighterMcpTools
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly JsonSerializerOptions MeasurementJson = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Converters = { new JsonStringEnumConverter() } };

    private static async Task<CallToolResult> Command(string command, string? positional, (string Key, object? Value)[] options,
        IProgress<ProgressNotificationValue>? progress = null, CancellationToken cancellationToken = default)
    {
        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                McpExecution.Current.Value = new McpExecution(cancellationToken, progress);
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    McpExecution.Report("開始 / Starting");
                    StudioClient.Narrate($"fighter_{command}{(positional is null ? "" : " " + positional)}");
                    var args = new List<string> { command };
                    if (positional is not null) { args.Add(positional); }
                    foreach (var (key, value) in options)
                    {
                        if (value is null || value is false) { continue; }
                        args.Add("--" + key);
                        if (value is not bool) { args.Add(Convert.ToString(value, CultureInfo.InvariantCulture)!); }
                    }
                    args.Add("--json");
                    try { FighterMcpGuard.Validate(command, positional, options, cancellationToken); }
                    catch (KitException e) { return Error(command, e.ExitCode, e.Code, e.Message, e.MessageEn, e.File, e.Field); }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
                    {
                        return Error(command, ExitCodes.CheckFailed, "io", "書き込み先を確認できません: " + e.Message, "Could not validate write location: " + e.Message);
                    }                    using var output = new StringWriter(CultureInfo.InvariantCulture);
                    var code = Kit.Run(args, output);
                    return new CallToolResult { Content = [new TextContentBlock { Text = output.ToString() }], IsError = code != 0 };
                }
                finally { McpExecution.Current.Value = null; }
            }, CancellationToken.None).ConfigureAwait(false);
        }
        finally { Gate.Release(); }
    }

    [McpServerTool(Name = "fighter_moves"), Description("List a fighter's move files.")]
    public static CallToolResult Moves(string id, string? root = null) => Data("moves", () =>
    {
        var directory = MoveDirectory(id, root);
        var names = directory is null || !Directory.Exists(directory) ? [] : Directory.GetFiles(directory, "*.move.json").Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray();
        return new JsonObject { ["files"] = new JsonArray(names.Select(n => (JsonNode?)JsonValue.Create(n)).ToArray()) };
    });

    [McpServerTool(Name = "fighter_move_validate"), Description("Validate a fighter's move file.")]
    public static CallToolResult MoveValidate(string id, string file, string? root = null) => Data("move_validate", () =>
    {
        var directory = MoveDirectory(id, root) ?? throw new InvalidDataException("No move directory.");
        if (Path.GetFileName(file) != file || !file.EndsWith(".move.json", StringComparison.Ordinal))
        {
            throw new InvalidDataException("file: expected a move filename.");
        }
        var move = MoveFile.Load(Path.Combine(directory, file));
        var parsed = move.Kind == "combo" ? null : FighterPackage.ReadMoveSet([("moves/" + file, File.ReadAllBytes(Path.Combine(directory, file)))]);
        var diff = new JsonObject();
        var added = move.Kind switch
        {
            "combo" => true,
            "flow" => MoveExport.KatanaFlows().All(m => m.Id != move.Id),
            _ => parsed!.Punches.Count == 0,
        };
        if (move.Kind == "punch" && !added)
        {
            var fighter = CharacterRoster.LoadFile(Path.GetDirectoryName(directory)!, Kit.UserIds(Root(root)));
            var technique = parsed!.Punches.Keys.Single();
            var before = (fighter with { Moves = FighterMoves.None }).Style.Punches.MoveOf(technique);
            var after = fighter.Style.Punches.MoveOf(technique);
            foreach (var property in typeof(MiniRing.Bots.PunchMove).GetProperties())
            {
                var oldValue = property.GetValue(before);
                var newValue = property.GetValue(after);
                if (!Equals(oldValue, newValue))
                {
                    diff[property.Name] = new JsonObject
                    {
                        ["before"] = JsonSerializer.SerializeToNode(oldValue),
                        ["after"] = JsonSerializer.SerializeToNode(newValue),
                    };
                }
            }
        }
        if (move.Kind == "flow" && !added)
        {
            var original = MoveExport.KatanaFlows().Single(m => m.Id == move.Id);
            var options = new JsonSerializerOptions { IncludeFields = true };
            foreach (var property in new[] { nameof(MoveFile.Cuts), nameof(MoveFile.Gaps) })
            {
                var info = typeof(MoveFile).GetProperty(property)!;
                var before = JsonSerializer.SerializeToNode(info.GetValue(original), options);
                var after = JsonSerializer.SerializeToNode(info.GetValue(move), options);
                if (!JsonNode.DeepEquals(before, after))
                {
                    diff[property] = new JsonObject { ["before"] = before, ["after"] = after };
                }
            }
        }
        return new JsonObject { ["id"] = move.Id, ["kind"] = move.Kind, ["file"] = file, ["new"] = added, ["diff"] = diff };
    });

    private static string? MoveDirectory(string id, string? root)
    {
        if (!FighterPackage.IsValidId(id))
        {
            throw new InvalidDataException("id: invalid fighter id");
        }
        var folder = Root(root);
        if (Kit.UserIds(folder).Contains(id))
        {
            return Path.Combine(FighterPackage.DirectoryOf(folder, id), "moves");
        }
        if (CharacterRoster.Find(id) is not null)
        {
            return null;
        }
        throw new InvalidDataException($"Unknown fighter: {id}");
    }
    [McpServerTool(Name = "fighter_list"), Description("名簿を一覧 / List fighters.")]
    public static Task<CallToolResult> List(string? root = null) => Command("list", null, [("root", root)]);
    [McpServerTool(Name = "kit_version"), Description("版を表示 / Show versions.")]
    public static Task<CallToolResult> Version() => Command("version", null, []);
    [McpServerTool(Name = "fighter_schema"), Description("目録のスキーマ / Manifest schema.")]
    public static Task<CallToolResult> Schema(string? output = null, string? root = null) => Command("schema", null, [("out", output), ("root", root)]);
    [McpServerTool(Name = "fighter_new"), Description("ファイターを作る / Create a fighter.")]
    public static Task<CallToolResult> New(string id, string from, string? textbook = null, string? name = null, bool force = false, string? root = null)
        => Command("new", id, [("from", from), ("textbook", textbook), ("name", name), ("force", force), ("root", root)]);
    [McpServerTool(Name = "fighter_fit_profile"), Description("紹介を体に合わせる / Fit profile to body.")]
    public static Task<CallToolResult> FitProfile(string id, string? root = null) => Command("fit-profile", id, [("root", root)]);
    [McpServerTool(Name = "fighter_pack"), Description("パッケージを出力 / Pack a fighter.")]
    public static Task<CallToolResult> Pack(string id, string? output = null, string? root = null) => WithOutput("pack", root, output, _ => (FighterPackage.IsValidId(id) ? id : "fighter") + ".zip", path => Command("pack", id, [("out", path), ("root", root)]));
    [McpServerTool(Name = "fighter_import"), Description("パッケージを取り込む / Import a fighter.")]
    public static Task<CallToolResult> Import(string path, bool force = false, string? root = null) => Command("import", path, [("force", force), ("root", root)]);
    [McpServerTool(Name = "fighter_replay"), Description("記録を再生 / Replay a recording.")]
    public static Task<CallToolResult> Replay(string path, string? root = null) => Command("replay", path, [("root", root)]);
    [McpServerTool(Name = "fighter_debug"), Description("試合を調べる / Inspect a bout (bottrace or hitlog).")]
    public static Task<CallToolResult> Debug(string kind, string red, string blue, string? who = null, int? seed = null, float? seconds = null, float? from = null, float? to = null, string? kinds = null, string? output = null, string? root = null)
        => WithOutput("debug", root, output, folder => kind is "hitlog" or "bottrace" ? $"{Kit.Find(folder, red).Character.Id}_vs_{Kit.Find(folder, blue).Character.Id}_{kind}" : "debug", path => Command("debug", kind, [("red", red), ("blue", blue), ("who", who), ("seed", seed), ("seconds", seconds), ("from", from), ("to", to), ("kinds", kinds), ("out", path), ("root", root)]));
    [McpServerTool(Name = "fighter_check"), Description("ファイターを検証 / Check a fighter.")]
    public static Task<CallToolResult> Check(string id, IProgress<ProgressNotificationValue> progress, CancellationToken cancellationToken, bool quick = false, string? vs = null, float? seconds = null, int? seed = null, float? standSeconds = null, string? report = null, string? root = null, bool scenes = false)
        => Command("check", id, [("quick", quick), ("vs", vs), ("seconds", seconds), ("seed", seed), ("stand-seconds", standSeconds), ("report", report), ("root", root)], progress, cancellationToken);
    [McpServerTool(Name = "fighter_bout"), Description("試合を実行 / Run a bout.")]
    public static Task<CallToolResult> Bout(string red, string blue, IProgress<ProgressNotificationValue> progress, CancellationToken cancellationToken, float? seconds = null, int? seed = null, string? output = null, string? replay = null, string? video = null, string? root = null)
        => Command("bout", null, [("red", red), ("blue", blue), ("seconds", seconds), ("seed", seed), ("out", output), ("replay", replay), ("video", video), ("root", root)], progress, cancellationToken);
    [McpServerTool(Name = "fighter_train"), Description("練習で教育を育てる / Train a fighter.")]
    public static async Task<CallToolResult> Train(string id, string drill, IProgress<ProgressNotificationValue> progress, CancellationToken cancellationToken, int? steps = null, int? evals = null, int? heldout = null, float? seconds = null, int? seed = null, bool dryRun = false, string? root = null)
    {
        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            try { return await FighterMcpTrain.Run(id, drill, root, steps, evals, heldout, seconds, seed, dryRun, progress, cancellationToken).ConfigureAwait(false); }
            catch (KitException e) { return Error("train", e.ExitCode, e.Code, e.Message, e.MessageEn, e.File, e.Field); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException or InvalidOperationException)
            {
                return Error("train", ExitCodes.CheckFailed, "invalid", "練習に失敗しました: " + e.Message, "Training failed: " + e.Message);
            }
        }
        finally { Gate.Release(); }
    }

    private static CallToolResult Data(string command, Func<JsonObject> action)
    {
        Gate.Wait();
        try
        {
        var report = new KitReport(command);
        var code = ExitCodes.Ok;
        try
        {
            foreach (var item in action()) { report.Result[item.Key] = item.Value?.DeepClone(); }
        }
        catch (KitException e) { report.Error(e.Code, e.Message, e.MessageEn, e.File, e.Field); code = e.ExitCode; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException or InvalidOperationException)
        {
            report.Error("invalid", e.Message, e.Message);
            code = ExitCodes.CheckFailed;
        }
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        report.Write(output, true, code);
        return new CallToolResult { Content = [new TextContentBlock { Text = output.ToString() }], IsError = code != 0 };
        }
        finally { Gate.Release(); }
    }

    private static CallToolResult Error(string command, int exitCode, string code, string message, string messageEn, string? file = null, string? field = null)
    {
        var report = new KitReport(command);
        report.Error(code, message, messageEn, file, field);
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        report.Write(output, true, exitCode);
        return new CallToolResult { Content = [new TextContentBlock { Text = output.ToString() }], IsError = true };
    }
    private static Task<CallToolResult> WithOutput(string command, string? root, string? output, Func<string, string> name, Func<string, Task<CallToolResult>> action)
    {
        try
        {
            if (output is not null) { return action(output); }
            var folder = Root(root);
            return action(Path.Combine(folder, name(folder)));
        }
        catch (KitException e) { return Task.FromResult(Error(command, e.ExitCode, e.Code, e.Message, e.MessageEn, e.File, e.Field)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            return Task.FromResult(Error(command, ExitCodes.CheckFailed, "invalid", "出力先が不正です: " + e.Message, "Invalid output path: " + e.Message));
        }
    }
    private static string Root(string? root) => Kit.Root(KitArgs.Parse(root is null ? [] : ["--root", root]));

    [McpServerTool(Name = "fighter_read"), Description("目録と解決済みスタイル / Read manifest and resolved style.")]
    public static CallToolResult Read(string id, string? root = null) => Data("read", () => FighterMcpData.Read(Root(root), id));

    /// <summary>play の技の名前 → 袋打ちの型（<c>Combo.All</c> の名前。手から技が 1 つに決まる単発）。</summary>
    internal static readonly Dictionary<string, string> PlayCombos = new(StringComparer.Ordinal)
    {
        ["jab"] = "1", ["cross"] = "2", ["lead-hook"] = "3", ["rear-hook"] = "4", ["lead-uppercut"] = "5", ["rear-uppercut"] = "6", ["one-two"] = "1-2",
    };

    [McpServerTool(Name = "play"), Description("袋打ち: 1 つの技を打たせて、1 発ごとの力積 J・袋に渡したエネルギー・近づく速さを返す（練習の測定器 BagMeter の値そのまま）。技: jab|cross|lead-hook|rear-hook|lead-uppercut|rear-uppercut|one-two。同じ seed なら同じ値 / Bag drill: throw one technique and return each punch's impulse (J), energy and approach speed, read from the BagMeter. Deterministic per seed.")]
    public static CallToolResult Play(string id, string technique = "jab", double seconds = 8, int seed = 1, string? root = null) => Data("play", () =>
    {
        if (!PlayCombos.TryGetValue(technique, out var combo))
        {
            throw KitException.Usage($"technique は {string.Join(" / ", PlayCombos.Keys)} です。", $"technique must be one of: {string.Join(", ", PlayCombos.Keys)}.");
        }
        if (!double.IsFinite(seconds) || seconds is < 2 or > 60)
        {
            throw KitException.Usage("seconds は 2〜60 です。", "seconds must be 2 to 60.");
        }
        var fighter = FighterMcpData.Resolve(Root(root), id).Character;
        if (fighter.Weapon is { } weapon)
        {
            throw KitException.Usage($"'{id}' は武器（{CharacterFile.WeaponName(weapon)}）を握ります。袋は拳の練習です。", $"'{id}' holds a weapon ({CharacterFile.WeaponName(weapon)}); the bag is for fists.");
        }
        var result = BagSession.Run(fighter.Style, fighter.Build, [new BagRound(combo, (float)seconds)], seed);
        if (StudioClient.Mode != StudioMode.Never)
        {
            var reply = StudioClient.Send(t => new StudioRequest(t, "play", Id: id, Text: combo, Seconds: seconds, Seed: seed, Root: Root(root)), TimeSpan.FromSeconds(3), out var why);
            if (reply is null || !reply.Ok) { Console.Error.WriteLine("窓の再生: " + (reply?.Error ?? why)); }
        }
        var punches = new JsonArray();
        foreach (var punch in result.Punches)
        {
            punches.Add(new JsonObject
            {
                ["time"] = Math.Round(punch.Time, 3),
                ["hand"] = punch.Hand.ToString(),
                ["technique"] = punch.Technique?.ToString(),
                ["impulseNs"] = Math.Round(punch.Impulse, 3),
                ["energyJ"] = Math.Round(punch.Energy, 3),
                ["approachSpeedMs"] = Math.Round(punch.Speed, 3),
                ["impactMassKg"] = Math.Round(punch.ImpactMass, 3),
            });
        }
        var thrown = result.Thrown.Values.Sum();
        return new JsonObject
        {
            ["id"] = fighter.Id,
            ["technique"] = technique,
            ["seconds"] = seconds,
            ["seed"] = seed,
            ["thrown"] = thrown,
            ["landed"] = result.Punches.Count,
            ["meanImpulseNs"] = result.Punches.Count == 0 ? 0 : Math.Round(result.Punches.Average(p => p.Impulse), 3),
            ["meanEnergyJ"] = result.Punches.Count == 0 ? 0 : Math.Round(result.Punches.Average(p => p.Energy), 3),
            ["punches"] = punches,
        };
    });

    [McpServerTool(Name = "measure"), Description("体・循環・材質を測る / Measure body, circulation or materials.")]
    public static CallToolResult Measure(string id, string kind = "body", string? root = null) => Data("measure", () =>
    {
        if (kind is not ("body" or "circulation" or "materials"))
        {
            throw KitException.Usage("kind は body / circulation / materials です。", "kind must be body, circulation or materials.");
        }
        var fighter = FighterMcpData.Resolve(Root(root), id).Character;
        var opponent = CharacterRoster.All.First(c => c.Id != fighter.Id);
        using var game = new BoxingGame(seed: 1, corners: CharacterBout.For(fighter, opponent, 1, referee: false));
        var sheet = BodySheet.Read(game.Player);
        object value = kind switch { "body" => sheet.Body, "circulation" => sheet.Circulation, _ => sheet.Materials };
        return new JsonObject { ["id"] = fighter.Id, ["kind"] = kind, ["measurement"] = JsonSerializer.SerializeToNode(value, MeasurementJson) };
    });

    [McpServerTool(Name = "spar"), Description("窓なしで試合し結果を返す / Run a headless spar and return the result. blue defaults to dummy; dummy: still, guard, evade (a plain body with a scripted input).")]
    public static CallToolResult Spar(string red, string blue = "dummy", double seconds = 30, int seed = 1, string? dummy = null, string? root = null) => Data("spar", () =>
    {
        if (!double.IsFinite(seconds) || seconds <= 0 || (float)seconds == 0f || seconds > 300)
        {
            throw KitException.Usage("seconds は 0 より大きく 300 以下です。", "seconds must be greater than 0 and at most 300.");
        }
        DummyMode? mode = dummy switch
        {
            null => blue == "dummy" ? DummyMode.Still : null, "still" => DummyMode.Still, "guard" => DummyMode.Guard, "evade" => DummyMode.Evade,
            _ => throw KitException.Usage("dummy は still / guard / evade です。", "dummy must be still, guard or evade."),
        };
        var folder = Root(root);
        var redFighter = FighterMcpData.Resolve(folder, red).Character;
        var blueFighter = blue == "dummy" && mode is not null
            ? CharacterRoster.All.First(c => c.Weapon is null)
            : FighterMcpData.Resolve(folder, blue).Character;
        return KitBout.Spar(redFighter, blueFighter, seed, (float)seconds, mode).ToJson();
    });

    [McpServerTool(Name = "drill_scene"), Description("check の攻撃・守りドリルを窓なしで再生 / Replay a check drill headlessly. type: drill-attack or drill-guard.")]
    public static CallToolResult DrillSceneReplay(string type, string fighter, int seed, float seconds, string? root = null)
        => Data("drill_scene", () => DrillScene.Run(Root(root), type, fighter, seed, seconds));

    [McpServerTool(Name = "fighter_render"), Description("体の PNG / Render a fighter as PNG (front, side, oblique).")]
    public static CallToolResult Render(string id, string view = "front", int size = 512, string? root = null)
    {
        Gate.Wait();
        try
        {
            try
            {
                var image = FighterMcpRender.Render(Root(root), id, view, size);
                return new CallToolResult { Content = [ImageContentBlock.FromBytes(image, "image/png")] };
            }
            catch (KitException e) { return Error("render", e.ExitCode, e.Code, e.Message, e.MessageEn, e.File, e.Field); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException or InvalidOperationException)
            {
                return Error("render", ExitCodes.CheckFailed, "render", "画像を作れません: " + e.Message, "Could not render image: " + e.Message);
            }
        }
        finally { Gate.Release(); }
    }
    [McpServerTool(Name = "fighter_history"), Description("版の履歴（新しい順）/ List saved versions of a fighter (card/history, max 50).")]
    public static CallToolResult History(string id, string? root = null) => Data("history", () => FighterMcpHistory.List(Root(root), id));

    [McpServerTool(Name = "fighter_restore"), Description("履歴の版へ戻す（戻すのも 1 つの版）/ Restore a saved version (the restore itself is kept as a version).")]
    public static CallToolResult Restore(string id, string hash, string? root = null)
    {
        var result = Data("restore", () => FighterMcpHistory.Restore(Root(root), id, hash));
        StudioClient.Narrate($"fighter_restore {id}: {hash[..Math.Min(hash.Length, 19)]}…" + (result.IsError == true ? "（失敗）" : ""));
        return result;
    }

    [McpServerTool(Name = "fighter_brain"), Description("脳の Luau スクリプトと使える欄を読む / Read the fighter's Luau brain script and the sense/raw fields.")]
    public static CallToolResult Brain(string id, string? root = null) => Data("brain", () => FighterMcpBrain.Read(Root(root), id));

    [McpServerTool(Name = "fighter_brain_write"), Description("脳の Luau スクリプトを組んで確かめてから mind/brain.luau に書く（空なら脳を外す）。失敗したら元のまま / Compile-check then write mind/brain.luau (empty removes the brain); unchanged on failure.")]
    public static CallToolResult BrainWrite(string id, string script, string? root = null)
    {
        var result = Data("brain_write", () => FighterMcpBrain.Write(Root(root), id, script));
        StudioClient.Narrate($"fighter_brain_write {id}: " + (string.IsNullOrWhiteSpace(script) ? "脳を外した" : $"{script.Length} 文字") + (result.IsError == true ? "（失敗）" : ""));
        return result;
    }

    [McpServerTool(Name = "fighter_edit"), Description("検証して編集 / Validate and edit fields (dot paths).")]
    public static CallToolResult Edit(string id, McpEdit[] edits, string? root = null)
    {
        var result = Data("edit", () => FighterMcpData.Edit(Root(root), id, JsonSerializer.SerializeToNode(edits)!.AsArray()));
        StudioClient.Narrate($"fighter_edit {id}: " + string.Join(", ", edits.Select(e => $"{e.Path} = {e.Value}")) + (result.IsError == true ? "（失敗）" : ""));
        return result;
    }
}

internal sealed record McpEdit([property: JsonPropertyName("path")] string Path, [property: JsonPropertyName("value")] JsonElement Value);

internal sealed class McpExecution(CancellationToken token, IProgress<ProgressNotificationValue>? progress)
{
    private int _step;
    public CancellationToken Token { get; } = token;
    public IProgress<ProgressNotificationValue>? Progress { get; } = progress;
    public static AsyncLocal<McpExecution?> Current { get; } = new();
    public static void Check() => Current.Value?.Token.ThrowIfCancellationRequested();
    public static void Report(string message)
    {
        Check();
        if (Current.Value is { } current)
        {
            current.Progress?.Report(new ProgressNotificationValue { Progress = Interlocked.Increment(ref current._step), Message = message });
            StudioClient.Narrate("進捗: " + message, force: false);
        }
    }
}

