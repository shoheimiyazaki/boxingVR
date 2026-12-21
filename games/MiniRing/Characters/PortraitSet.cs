namespace MiniRing.Characters;

/// <summary>
/// 名簿の全員の肖像（<see cref="CharacterPortrait"/>）。作るのは重い（体の格子を人数分作る）ので、背景のスレッドで 1 人ずつ作り、
/// できた人から <see cref="TryGet"/> で取れる（メニューはできるまで空の枠を描く）。1 スレッドで順に作るのでメモリの山は 1 人分。
/// 作成画面で保存した人は <see cref="Add"/> で後ろへ足せる（名簿は後ろへ増えるだけ。添字は変わらない）。
/// </summary>
public sealed class PortraitSet : IDisposable
{
    private readonly object _gate = new();
    private readonly List<FighterCharacter> _roster;
    private readonly List<CharacterPortrait?> _ready;
    private readonly CancellationTokenSource _cancel = new();
    private Task? _task;
    private int _next;
    private bool _started;
    private bool _working; // 作る流れが動いている（_gate の中で読み書きする: 終わる瞬間に Add が来ても取りこぼさない）

    public PortraitSet(IReadOnlyList<FighterCharacter> roster)
    {
        ArgumentNullException.ThrowIfNull(roster);
        _roster = [.. roster];
        _ready = [.. roster.Select(_ => (CharacterPortrait?)null)];
    }

    /// <summary>作るのを背景で始める（2 度目以降は何もしない）。</summary>
    public PortraitSet Start()
    {
        lock (_gate)
        {
            if (_started) { return this; }
            _started = true;
            _working = true;
        }

        _task = Task.Run(Work);
        return this;
    }

    // 順に作る。作っている間に Add された人も、同じ流れで最後まで作る。
    private void Work()
    {
        while (!_cancel.IsCancellationRequested)
        {
            FighterCharacter character;
            int index;
            lock (_gate)
            {
                if (_next >= _roster.Count) { _working = false; return; }
                index = _next++;
                character = _roster[index];
            }

            try
            {
                var portrait = CharacterPortraits.Build(character);
                lock (_gate) { _ready[index] = portrait; }
            }
            catch (Exception ex)
            {
                // 1 人の失敗（どんな例外でも）で残りの人を止めない。その人は空の枠のまま、理由は標準エラーへ。
                Console.Error.WriteLine($"肖像を作れません（{character.Id}）: {ex}");
            }
        }
    }

    /// <summary>名簿の後ろへ 1 人足す（作成画面で保存した人）。始めていれば背景で作り足す。</summary>
    public void Add(FighterCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        bool restart;
        lock (_gate)
        {
            _roster.Add(character);
            _ready.Add(null);
            restart = _started && !_working;
            _working |= restart;
        }

        if (restart)
        {
            _task = Task.Run(Work);
        }
    }

    /// <summary>全員を同じスレッドで作り終えるまで待つ（テスト・画面の撮影用）。</summary>
    public PortraitSet Complete()
    {
        Start();
        _task!.GetAwaiter().GetResult();
        return this;
    }

    /// <summary>できていれば肖像、まだなら null。</summary>
    public CharacterPortrait? TryGet(int index)
    {
        lock (_gate) { return index >= 0 && index < _ready.Count ? _ready[index] : null; }
    }

    public int ReadyCount
    {
        get
        {
            lock (_gate) { return _ready.Count(p => p is not null); }
        }
    }

    public void Dispose()
    {
        _cancel.Cancel();
        try
        {
            _task?.GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"肖像の作成が異常終了しました: {ex}"); // 終了処理では投げない
        }
        finally
        {
            _cancel.Dispose();
        }
    }
}
