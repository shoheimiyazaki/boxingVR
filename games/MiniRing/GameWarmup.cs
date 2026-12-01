using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>
/// 初回の JIT の山を、ロードの間へ移す暖機（docs/PERFORMANCE.md §12.6）。段階 JIT は、初めて通るコードを最適化前のまま走らせるので、試合の最初の斬り合い・
/// 武器どうしの打ち合い・ボットの目（Perception）などで 1 フレーム 10〜30 ms の山が出る。ホストの起動のとき、背景のスレッドで別の <see cref="BoxingGame"/>
/// （刀の試合と素手の試合）を数秒回しておけば、本番の試合が始まる前にそれらのコードが最適化される。
/// <para>本番の試合とは別のインスタンスなので、試合の結果（決定性）には響かない。使うのは試合を作るのと同じ静的な置き場（部屋・モデルの置き場など）だけで、
/// ボクセルの試合は Arena が並列に回す（スレッドごとの状態）作りになっている。</para>
/// </summary>
public static class GameWarmup
{
    /// <summary>刀の試合を回すフレーム数（60 Hz で 16 秒ぶん。種 1 は 1.8 秒の最初の斬り・12 秒ごろの打ち合い、種 2 は 5 秒ごろのダウンまで通る）。</summary>
    private const int KatanaFrames = 960;

    /// <summary>暖機に使う刀の試合の種（本番の試合の種とは関係ない。別のインスタンス）。</summary>
    private static readonly int[] KatanaSeeds = [1, 2];

    /// <summary>素手の試合を回すフレーム数（60 Hz で 10 秒ぶん）。</summary>
    private const int FistFrames = 600;

    private const float Dt = 1f / 60f;

    private static int _started;

    /// <summary>暖機が終わったか（<see cref="Start"/> の後）。</summary>
    public static bool Done => _done;

    private static volatile bool _done;

    /// <summary>背景のスレッドで暖機を始める（2 回目以降は何もしない）。環境変数 <c>MINIRING_NO_WARMUP=1</c> なら始めない。</summary>
    public static void Start()
    {
        if (Environment.GetEnvironmentVariable("MINIRING_NO_WARMUP") == "1" || Interlocked.Exchange(ref _started, 1) != 0)
        {
            return;
        }

        var thread = new Thread(Run) { IsBackground = true, Name = "miniring-warmup", Priority = ThreadPriority.BelowNormal };
        thread.Start();
    }

    /// <summary>暖機を今のスレッドで回す（テスト・計測用。<see cref="Start"/> の本体）。</summary>
    public static void Run()
    {
        try
        {
            // 刀の試合は種を替えて 2 回（斬る・打ち合う・倒れる・ラウンドの切り替えなど、種ごとに通る道が違う）、素手の試合は 1 回。
            foreach (var seed in KatanaSeeds)
            {
                using var katana = new BoxingGame(seed: seed, corners: BoxingCorners.Default with
                {
                    Player = SwordBot.Basic, Cpu = SwordBot.Basic,
                    PlayerWeapon = WeaponKind.Katana, CpuWeapon = WeaponKind.Katana,
                    PlayerTwoHanded = true, CpuTwoHanded = true,
                });
                Play(katana, KatanaFrames);
            }

            using (var fist = new BoxingGame(seed: 100))
            {
                Play(fist, FistFrames);
            }
        }
        catch (Exception exception)
        {
            // 暖機の失敗は本番の試合に響かない（暖機が無いだけ）。黙って捨てず、標準エラーに残す。
            Console.Error.WriteLine($"miniring warm-up stopped: {exception}");
        }
        finally
        {
            _done = true;
        }
    }

    private static void Play(BoxingGame game, int frames)
    {
        for (var i = 0; i < frames && !game.MatchOver; i++)
        {
            game.Step(default, Dt);
        }
    }
}
