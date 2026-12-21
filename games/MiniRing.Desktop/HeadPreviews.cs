using MiniRing.Characters;

namespace MiniRing.Desktop;

/// <summary>
/// 作成画面の頭の絵（正面と斜め）。顔のスライダーを動かすたびに作り直す（<see cref="CharacterPortraits.BuildHeadViews"/>: 体は作らず頭のボクセルだけ）。
/// 背景で作り、作っている間に新しい依頼が来たら途中の物は捨てて最新の物だけを作る（最新優先）。できるまでは前の絵を出す。描画の時計だけで動き、試合の計算には入らない。
/// </summary>
internal sealed class HeadPreviews(bool enabled) : IDisposable
{
    /// <summary>頭を向ける角度 [度]（0 = 正面、25 = 斜め）。</summary>
    public static readonly IReadOnlyList<float> Yaws = [0f, 25f];

    private readonly object _gate = new();
    private IReadOnlyList<PortraitImage>? _images;
    private int _imagesRevision = -1;
    private int _wantedRevision = -1;
    private Func<FighterCharacter>? _wantedMake;
    private bool _working;
    private Task? _task;

    /// <summary>その場で作り終えるまで待つ（画面の撮影・テスト用）。</summary>
    public bool Synchronous { get; set; }

    /// <summary>今の絵（<paramref name="revision"/> のものが出来ていなければ、前の絵。まだ 1 枚も無ければ null）。無ければ作り始める。</summary>
    public IReadOnlyList<PortraitImage>? Get(int revision, Func<FighterCharacter> make)
    {
        ArgumentNullException.ThrowIfNull(make);
        if (!enabled) { return null; }
        if (Synchronous)
        {
            lock (_gate)
            {
                if (_imagesRevision == revision) { return _images; }
            }

            Store(revision, Build(make));
            lock (_gate) { return _images; }
        }

        lock (_gate)
        {
            if (_imagesRevision != revision && _wantedRevision != revision)
            {
                (_wantedRevision, _wantedMake) = (revision, make);
                if (!_working)
                {
                    _working = true;
                    _task = Task.Run(Work);
                }
            }

            return _images;
        }
    }

    private void Work()
    {
        while (true)
        {
            int revision;
            Func<FighterCharacter> make;
            lock (_gate)
            {
                if (_wantedMake is null || _wantedRevision == _imagesRevision) { _working = false; return; }
                (revision, make) = (_wantedRevision, _wantedMake);
            }

            Store(revision, Build(make));
        }
    }

    private static IReadOnlyList<PortraitImage>? Build(Func<FighterCharacter> make)
    {
        try
        {
            return CharacterPortraits.BuildHeadViews(make(), Yaws);
        }
        catch (Exception ex)
        {
            // 1 回の失敗で画面を止めない（前の絵のまま。理由は標準エラーへ）。
            Console.Error.WriteLine($"頭の絵を作れません: {ex}");
            return null;
        }
    }

    private void Store(int revision, IReadOnlyList<PortraitImage>? images)
    {
        lock (_gate)
        {
            if (images is not null) { _images = images; }
            _imagesRevision = revision; // 失敗した版も「済み」にする（同じ版を作り直し続けない）
        }
    }

    public void Dispose()
    {
        try
        {
            _task?.GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"頭の絵の作成が異常終了しました: {ex}");
        }
    }
}
