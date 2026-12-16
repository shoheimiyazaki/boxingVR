namespace MiniRing.Studio;

/// <summary>
/// 表示しているパッケージのファイルの見張り。変わったら（書き途中を避けるため <see cref="Debounce"/> 待ってから）onChanged を呼ぶ。
/// 呼ぶのは別スレッド。読み込みの成否は呼ばれた側が決める（通れば表示を替え、通らなければ前の体のまま赤で知らせる）。
/// </summary>
public sealed class FighterWatcher : IDisposable
{
    public static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(200);

    private readonly Action _onChanged;
    private readonly object _gate = new();
    private FileSystemWatcher? _watcher;
    private Timer? _timer;

    public FighterWatcher(Action onChanged) => _onChanged = onChanged;

    public void Watch(string directory)
    {
        lock (_gate)
        {
            _watcher?.Dispose();
            _watcher = null;
            if (!Directory.Exists(directory)) { return; }
            var watcher = new FileSystemWatcher(directory) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size };
            FileSystemEventHandler handler = (_, _) => Schedule();
            watcher.Changed += handler;
            watcher.Created += handler;
            watcher.Deleted += handler;
            watcher.Renamed += (_, _) => Schedule();
            watcher.EnableRaisingEvents = true;
            _watcher = watcher;
        }
    }

    private void Schedule()
    {
        lock (_gate)
        {
            _timer ??= new Timer(_ => Fire(), null, Timeout.Infinite, Timeout.Infinite);
            _timer.Change(Debounce, Timeout.InfiniteTimeSpan);
        }
    }

    private void Fire()
    {
        try { _onChanged(); }
        catch (Exception e) { Console.Error.WriteLine("見張りの処理に失敗 / watcher callback failed: " + e.Message); }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _watcher?.Dispose();
            _timer?.Dispose();
            _watcher = null;
            _timer = null;
        }
    }
}
