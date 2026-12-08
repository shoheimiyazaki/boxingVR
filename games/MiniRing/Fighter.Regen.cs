namespace MiniRing;

/// <summary>
/// 休みの間の体の再生（V5、2026-12-08）。試合の規則（L6）は再生の速さと皮膚のあざの半減期を「環境の値」として渡すだけで、
/// 材料の更新（<c>Regenerate</c>・<c>FadeSkinBruises</c>）は体の側が行う。呼ぶ順・端数の持ち越しは以前の試合の側の実装と同じ（結果はビット同一）。
/// </summary>
public sealed partial class Fighter
{
    /// <summary>端数のぶんの再生の持ち越し [個]（毎歩 RegenVoxelsPerSecond × dt を足し、整数に達した分だけ <c>Regenerate</c> へ渡す）。</summary>
    private float _regenBudget;

    /// <summary>
    /// 休みの 1 歩ぶんの再生: 削れたセルを毎秒 <paramref name="voxelsPerSecond"/> 個の速さで戻し、皮膚のあざを半減期 <paramref name="bruiseHalfLifeSeconds"/> で引く（見た目だけ）。
    /// </summary>
    public void RegenerateDuringBreak(float voxelsPerSecond, float bruiseHalfLifeSeconds, float dt)
    {
        if (voxelsPerSecond > 0f)
        {
            var budget = _regenBudget + (voxelsPerSecond * dt);
            var whole = (int)budget;
            if (whole > 0)
            {
                Voxels?.Regenerate(whole);
            }

            _regenBudget = budget - whole;
        }

        Voxels?.FadeSkinBruises(dt, bruiseHalfLifeSeconds);
    }

}
