using System.Numerics;

namespace MiniRing.Bots;

/// <summary>
/// ボットの足場の会場での足運びの曲げ（docs/plans/STAGES_PLAN.md §1.2）の持ち主。ボットが決めた指令の歩く向き・ステップを、地形の読み（<see cref="TerrainRead.Steer"/>）で曲げる。
/// 拳のボット（<see cref="BoxerBot"/>）も武器のボット（<see cref="DisarmedFallback"/> の武器の側・<see cref="ClubBot"/>）も、同じこの 1 つを最後に通す
/// （CLAUDE.md §1.5: 一つの現象には一つのモデル。武器の型が地形を読まず、端から落ちていた）。入力の側の話で、体の物理は変えない。リングの試合（<see cref="FighterSense.Terrain"/> が null）では何もしない。
/// </summary>
internal sealed class TerrainFooting
{
    /// <summary>体の流れの見積もりをならす時間 [s]（拳を出す胴のひねりで肩の中点が揺れる 0.1 s 程度を均す）。</summary>
    private const float DriftSmoothing = 0.1f;

    /// <summary>体の流れの見積もり（胴の水平の速さ）と、その前の歩の胴の位置。足場の会場だけで進める。</summary>
    private Vector3 _drift;

    private Vector3? _lastOrigin;

    /// <summary>
    /// 指令 <paramref name="command"/>（歩く向き・ステップ）を、地形（と迫る物）の危なさで曲げて返す。足場の会場でなければ（<see cref="FighterSense.Terrain"/> が null）そのまま。
    /// </summary>
    public FighterCommand Apply(in FighterSense sense, FighterCommand command, float dt)
    {
        if (sense.Terrain is not { } terrain)
        {
            return command;
        }

        var origin = sense.Self.Origin;
        var step = command.Step;
        var steered = TerrainRead.Steer(terrain, origin, Drift(origin, dt), command.MoveWorld, ref step, sense.Hazards);
        return command with { MoveWorld = steered, Step = step };
    }

    /// <summary>胴の位置の歩ごとの変化から、体の流れ（水平の速さ）を見積もる。見え方に自分の速さが無いので、自分の位置の変化から読む（自分の体の感覚）。</summary>
    private Vector3 Drift(Vector3 origin, float dt)
    {
        var raw = _lastOrigin is { } last && dt > 0f ? (origin - last) / dt : Vector3.Zero;
        _lastOrigin = origin;
        _drift = Vector3.Lerp(_drift, raw with { Y = 0f }, 1f - MathF.Exp(-dt / DriftSmoothing));
        return _drift;
    }
}
