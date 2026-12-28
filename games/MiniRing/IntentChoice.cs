using System.Numerics;
using MiniRing.Bots;

namespace MiniRing;

/// <summary>
/// 最近出した技の覚え（意図操作の選択の段、docs/INTENT_CONTROL.md「技の選び方」）。同じ技を続けて出すほど「新しさ」が下がり、時間で戻る。
/// 乱数は使わない: 同じ入力の並びなら同じ技が出る（CLAUDE.md §1.6）。
/// </summary>
internal sealed class ChoiceMemory
{
    /// <summary>
    /// 覚えが薄れる時定数 [s]。武器の型（1 本 1〜2.5 s）を間合いを取り直しながら（1 呼吸 = 4〜5 s おき）出しても、前の 1〜2 本がまだ残る長さ。
    /// 4 s では、数秒おきに押すたびに覚えが消えて同じ型ばかり出た（IntentVarietyTests）。20 s ほど離れれば元の好みへ戻る。
    /// </summary>
    public const float FadeSeconds = 8f;

    private readonly Dictionary<string, float> _used = new(StringComparer.Ordinal);

    public void Advance(float dt)
    {
        if (dt <= 0f || _used.Count == 0) { return; }
        var keep = MathF.Exp(-dt / FadeSeconds);
        foreach (var name in _used.Keys.ToArray()) { _used[name] *= keep; }
    }

    /// <summary>新しさ (0, 1]: 最近 n 回出した技は 1 / (1 + n)。</summary>
    public float Fresh(string name) => 1f / (1f + _used.GetValueOrDefault(name));

    public void Note(string name) => _used[name] = _used.GetValueOrDefault(name) + 1f;
}

/// <summary>
/// 意図 → 技の選択の段の、合い方の式。どの候補も同じ式で点を付け、いちばん高い技を出す（技の種類では分けない、CLAUDE.md §1.3）。
/// 点 = 押した意図への近さ × 前の技からのつながり × 新しさ（<see cref="ChoiceMemory"/>）。威力・体の強さには触れない。
/// </summary>
internal static class IntentChoice
{
    /// <summary>拳の形（横の振り・上下の振り・ボディか）。教科書の <see cref="PunchSpec"/> の経路の値そのもの（ボディは 0.5 = 頭と胸の高さの差 [腕の長さ]）。</summary>
    internal static Vector3 ShapeOf(in PunchSpec spec) => new(spec.Lateral, spec.Low, spec.ToBody ? BodyDepth : 0f);

    private const float BodyDepth = 0.5f;

    /// <summary>意図から離れた技を許す幅 [腕の長さ]（拳の形の差）。ジャブとボディジャブの差（0.58）で点が 6 割ほどになる。</summary>
    private const float ShapeWidth = 0.6f;

    /// <summary>名前のある連打（<see cref="Combo.All"/>）の続きになる技へ足す点の割合（つながった 1 発ごと）。</summary>
    private const float ComboBonus = 0.4f;

    /// <summary>離れた所から近い所（<see cref="IntentTuning.CloseRange"/>）へ移る幅 [腕の長さ]。</summary>
    private const float CloseBlend = 0.1f;

    /// <summary>
    /// 押した方向と間合いが指す拳の形: 方向なし = まっすぐ、横 = 横の振り、後ろ = 突き上げ、前 = 少し振り下ろし気味のまっすぐ。近いほどボディへ。
    /// </summary>
    internal static Vector3 WantedPunch(Vector2 way, float gap, float closeRange)
    {
        var close = Math.Clamp(0.5f + ((closeRange - gap) / CloseBlend), 0f, 1f) * BodyDepth;
        return MathF.Abs(way.X) > MathF.Abs(way.Y) ? new Vector3(0.85f, float.Lerp(-0.3f, 0.35f, close / BodyDepth), close)
            : way.Y < 0f ? new Vector3(0.15f, 0.95f, 0f)
            : way.Y > 0f ? new Vector3(0.12f, -0.1f, close)
            : new Vector3(0f, 0f, close);
    }

    internal static float Near(Vector3 shape, Vector3 wanted) => MathF.Exp(-Vector3.DistanceSquared(shape, wanted) / (2f * ShapeWidth * ShapeWidth));

    /// <summary>候補 <paramref name="next"/> が、直前までの連打の続きとして名前のある型に何発つながるか。</summary>
    internal static float Linked(IReadOnlyList<Technique> chain, Technique next)
    {
        for (var take = Math.Min(chain.Count, 3); take >= 1; take--)
        {
            foreach (var combo in Combo.All)
            {
                if (combo.Steps.Count <= take || combo.Steps[take] != next) { continue; }
                var same = true;
                for (var i = 0; i < take && same; i++) { same = combo.Steps[i] == chain[chain.Count - take + i]; }
                if (same) { return 1f + (ComboBonus * take); }
            }
        }

        return 1f;
    }

    /// <summary>
    /// 押した方向と守りの合い方。組に入れていない守りは 0（出さない）。実際に選ぶ点は、これに来る拳への効き目と新しさを掛けた値。
    /// </summary>
    // 方向なしはガードだけ: パリーは手で払う経路（TechniqueExecution.ParryGlove）が要り、押し続けて保つガードにならない。
    internal static float DefenseFit(Defense defense, Vector2 way)
    {
        if (way == Vector2.Zero)
        {
            return defense == Defense.Block ? 1f : 0f;
        }

        if (MathF.Abs(way.X) > MathF.Abs(way.Y))
        {
            return defense switch { Defense.SideStep => 1f, Defense.Roll => 0.9f, Defense.Slip => 0.6f, _ => 0f };
        }

        return way.Y < 0f
            ? defense switch { Defense.Sway => 1f, Defense.StepBack => 0.9f, _ => 0f }
            : defense switch { Defense.Slip => 1f, Defense.Weave => 1f, Defense.Duck => 0.95f, Defense.SlipIn => 0.9f, _ => 0f };
    }

    /// <summary>効き目 0 の守りにも残す点（どの守りも効かない拳でも、何かは出る）。</summary>
    internal const float LeastEffect = 0.05f;
}
