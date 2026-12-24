using System.Runtime;

namespace MiniRing.Presentation;

/// <summary>
/// 試合中に、起動の暖機（<see cref="GameWarmup"/>）と前のラウンドのごみを集めさせない（docs/PERFORMANCE.md §16）。集める量が多いと、全スレッドが
/// 30 ms 止まるフレームが試合の途中に出る。止まっても見えない所（試合を始める前・ラウンドの作り直しの暗転）で先に集めておく。
/// 試合の計算には響かない。1 試合を遊ぶホストと、それと同じ条件で測る <c>perf</c> が呼ぶ（試合を並べて回す Arena の総当たりは呼ばない: 全部の試合が止まる）。
/// </summary>
public static class MatchMemory
{
    /// <summary>試合を始める直前（まだ 1 歩も進めていない）に呼ぶ。全部を集め終わるまで待つ。</summary>
    public static void BeforeMatch()
    {
        // 試合中に世代 2 を集めることになっても、全部を止めずに裏で集める方を選ばせる。
        GCSettings.LatencyMode = GCLatencyMode.SustainedLowLatency;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true);
    }

    /// <summary>ラウンドを作り直した直後（画面は暗転）に呼ぶ。前のラウンドの体と世界を裏で集める（描画のスレッドを長く止めない）。</summary>
    public static void AfterRebuild() => GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: false);
}
