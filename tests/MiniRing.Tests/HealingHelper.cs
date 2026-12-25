using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>テスト用: 前線の再生を、戻す所が無くなるまで回す（時間を十分に与えた体）。</summary>
internal static class HealingHelper
{
    public static void HealFully(this BoxerBody body)
    {
        var random = new Random(1);
        for (var i = 0; i < 200 && body.Regrow(random, 0.014f, _ => true).Restored > 0; i++)
        {
        }
    }
}
