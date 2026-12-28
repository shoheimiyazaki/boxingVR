using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MiniRing.Studio;

/// <summary>
/// 窓の側のつなぎ: 名前付きパイプ（この PC の・このユーザーだけ）を開き、合言葉の合う要求だけを handler へ渡す。
/// 1 接続 = 1 行の要求 + 1 行の答え。起動ごとの合言葉・パイプ名は <see cref="StudioSession"/>。
/// </summary>
public sealed class StudioLink : IDisposable
{
    private readonly StudioSession _session;
    private readonly Func<StudioRequest, StudioReply> _handler;
    private readonly CancellationTokenSource _stop = new();
    private Task? _loop;
    private readonly SemaphoreSlim _busy = new(16); // 同時に処理する接続の数（質問の待ちで塞がり続けない程度）

    public StudioLink(StudioSession session, Func<StudioRequest, StudioReply> handler)
    {
        _session = session;
        _handler = handler;
    }

    public void Start() => _loop = Task.Run(Loop);

    private async Task Loop()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                await _busy.WaitAsync(_stop.Token).ConfigureAwait(false);
                var pipe = new NamedPipeServerStream(_session.Pipe, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                try { await pipe.WaitForConnectionAsync(_stop.Token).ConfigureAwait(false); }
                catch { pipe.Dispose(); _busy.Release(); throw; }
                // 1 接続ごとに別の仕事で処理する（質問の答えを待つ間も、ほかの要求を受ける）。パイプは仕事の中で閉じる。
                var served = pipe;
                _ = Task.Run(async () =>
                {
                    try { await Serve(served, _stop.Token).ConfigureAwait(false); }
                    catch (Exception e) when (e is IOException or ObjectDisposedException or OperationCanceledException) { } // 相手が切った・閉じるとき
                    catch (Exception e) { Console.Error.WriteLine("つなぎの処理でエラー / link serve error: " + e); }
                    finally { await served.DisposeAsync().ConfigureAwait(false); _busy.Release(); }
                });
            }
            catch (OperationCanceledException) { return; }
            catch (Exception e) when (e is IOException or ObjectDisposedException or UnauthorizedAccessException or JsonException)
            {
                Console.Error.WriteLine("つなぎの接続でエラー / link connection error: " + e.Message);
                try { await Task.Delay(200, _stop.Token).ConfigureAwait(false); } catch (OperationCanceledException) { return; } // 失敗が続いても空回りしない
            }
        }
    }

    private async Task Serve(Stream pipe, CancellationToken token)
    {
        using var readTimeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        readTimeout.CancelAfter(TimeSpan.FromSeconds(30));
        using var reader = new StreamReader(pipe, new UTF8Encoding(false), false, 4096, leaveOpen: true);
        var line = await reader.ReadLineAsync(readTimeout.Token).ConfigureAwait(false);
        var reply = await Task.Run(() => Dispatch(line, _session.Token, _handler), token).ConfigureAwait(false); // 質問は答えが出るまで待つので、書きの期限は答えの後から数える
        using var writeTimeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        writeTimeout.CancelAfter(TimeSpan.FromSeconds(30));
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(reply) + "\n");
        await pipe.WriteAsync(bytes, writeTimeout.Token).ConfigureAwait(false);
        await pipe.FlushAsync(writeTimeout.Token).ConfigureAwait(false);
    }

    /// <summary>1 行の要求を合言葉で確かめて処理する（窓を出さないで試せる）。合言葉が違う・壊れた JSON は拒む。</summary>
    internal static StudioReply Dispatch(string? line, string token, Func<StudioRequest, StudioReply> handler)
    {
        StudioRequest? request;
        try { request = string.IsNullOrWhiteSpace(line) ? null : JsonSerializer.Deserialize<StudioRequest>(line); }
        catch (JsonException) { return new StudioReply(false, Error: "壊れた要求です / malformed request"); }
        if (request is null) { return new StudioReply(false, Error: "空の要求です / empty request"); }
        if (!TokenMatches(request.Token, token)) { return new StudioReply(false, Error: "合言葉が違います / bad token"); }
        try { return handler(request); }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or IOException or InvalidDataException or TimeoutException) { return new StudioReply(false, Error: e.Message); }
        catch (Exception e)
        {
            Console.Error.WriteLine("窓の処理でエラー / studio handler error: " + e);
            return new StudioReply(false, Error: "窓の内部エラー / internal error in the studio: " + e.GetType().Name);
        }
    }

    internal static bool TokenMatches(string? given, string expected)
        => given is not null && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(expected));

    public void Dispose()
    {
        _stop.Cancel();
        try { _loop?.Wait(TimeSpan.FromSeconds(2)); }
        catch (AggregateException) { }
        _stop.Dispose();
    }
}
