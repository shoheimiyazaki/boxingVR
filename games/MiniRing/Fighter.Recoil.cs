using System.Numerics;

namespace MiniRing;

/// <summary>
/// 撃った反動で押される体（docs/FIREARMS.md §2、2026-12-23）: 銃から受けた運動量は、足がその場では消せない。踏み直しながら <see cref="GiveSeconds"/> をかけて受け止めるので、体は
/// 運動量 ÷ 体の質量 × <see cref="GiveSeconds"/> だけ下がる。銃の種類の分岐は無い（拳銃はわずか、対物ライフルは大きく下がる）。撃たなければ 0 のままで、足の運びは変わらない。
/// </summary>
public sealed partial class Fighter
{
    /// <summary>押された勢いを足が受け止める時間 [s]（1〜2 歩踏み直すのにかかる時間ほど）。</summary>
    private const float GiveSeconds = 0.95f;

    /// <summary>残りの距離を下がりきる速さの時定数 [s]。</summary>
    private const float GiveWaySeconds = 0.35f;

    /// <summary>下がれないとき（ロープ・壁）に、押された勢いが消える時定数 [s]。</summary>
    private const float GiveUpSeconds = 2.5f;

    /// <summary>これより短い押されは、足を踏み直すほどではない [m]（足首と膝が吸う）。</summary>
    private const float PushedStill = 0.08f;

    /// <summary>まだ下がりきっていない分 [m]（水平）。</summary>
    private Vector3 _pushed;

    /// <summary>銃から受けた運動量 <paramref name="momentum"/> [N·s] の水平の分を、足が受け止める分に足す（銃へ渡した力積そのものは、腕と肩を通って体へ届く）。</summary>
    internal void PushedBy(Vector3 momentum) => _pushed += (momentum with { Y = 0f }) * (GiveSeconds / MathF.Max(1f, TotalMass));

    /// <summary>押されて下がる速さ [m/s]。</summary>
    private Vector3 PushedVelocity => _pushed / GiveWaySeconds;

    /// <summary>1 歩ぶん下がった分を引く。<paramref name="drift"/> は、歩こうとしている速さを除いた、今の体の速さ。</summary>
    private void GiveWay(Vector3 drift, float dt)
    {
        var left = _pushed.Length();
        if (left < 1e-3f)
        {
            _pushed = Vector3.Zero;
            return;
        }

        var gone = MathF.Max(0f, Vector3.Dot(drift, _pushed) / left) * dt;
        _pushed *= MathF.Max(0f, 1f - (gone / left)) * MathF.Exp(-dt / GiveUpSeconds);
    }
}
