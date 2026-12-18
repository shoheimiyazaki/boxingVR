using static MiniRing.Motion.FlowForms;

namespace MiniRing.Motion;

public static partial class SwordForms
{
    // ── 刀の首斬り（flow-kubi-giri）。出どころ: ラボ RagdollBalanceVGV 31e924f
    //    games/MiniRing/Locomotion/Walker/Boxing/BoxingMoves.KatanaKubi.cs の KubiCut(NeckHeight)（鍵の表、ラボの値のまま）。記録はラボの docs/notes/2026-12-14-katana-kubi.md。
    // 胴（@do）の水平の薙ぎの拳を首の高さ（ラボの構えの枠で +0.20 m）へ上げ、脚の沈み・重心の前寄せを胴より大きくして踏み込む。刀を右へ大きく引いて（0.30 秒）、水平に左へ薙ぐ（0.12 秒）。
    // 写さなかったもの（docs/plans/LADDER_PLAN.md §5 L2.5）:
    // - ラボの狙いの印（CutAim.Head）: 本体の型は狙う部位を型の経路と命中割合（SwordFormSkills.json）から引く。この型の命中割合はまだ撮っていない（Skill は null）。
    // - 首受け（uke-kubi）と、受けからの返し 5 列（uke-kubi > kubi・hiki > kesa・hiki > kubi・uchiotoshi > kubi・uke-do > kubi）: 本体の守りは SwordDefense の 1 つのモデル
    //   （足と頭で外す・受け流す）なので、受けの形を型として足すと守りが 2 つのモデルになる（CLAUDE.md §1.5）。守りのモデルの設計から。
    // 刀の教科書（katana.json）では重み 0（出さない）。殿堂の練習（hall train）の遺伝子に入り、出すかは試合の関門で決める。

    /// <summary>首斬りの拳の高さ [m]（ラボの構えの枠、原点 = 上半身の質点。あごは +0.16、肩は +0.07、胴の斬りは 0）。ラボ <c>NeckHeight</c>。</summary>
    private const float KubiNeckHeight = 0.20f;

    /// <summary>刀の首斬り（<see cref="KatanaFlow"/> の後ろに並ぶ）。</summary>
    private static IReadOnlyList<SwordMotion> KatanaKubiFlow()
    {
        const float h = KubiNeckHeight;
        var kubi = new Cut(
            Planar(3, 5, K(0.12f, -0.16f, h - 0.04f, 0.24f, -0.5f, 0.05f, 0.85f), K(0.24f, -0.30f, h, 0.06f, -0.95f, 0f, 0.3f), K(0.30f, -0.32f, h, 0.04f, -1f, 0f, 0.1f),
                K(0.37f, -0.20f, h, 0.26f, -0.7f, 0f, 0.75f), K(0.43f, 0f, h, 0.46f, 0f, 0f, 1f), K(0.50f, 0.14f, h, 0.42f, 0.6f, 0f, 0.8f),
                K(0.65f, 0.20f, h - 0.02f, 0.32f, 0.95f, 0f, 0.3f)),
            [T(0.30f, 0.04f, -0.60f), T(0.46f, 0.14f, 0.20f), T(0.65f, 0.14f, 0.20f)],
            [H(0.30f, -0.25f), H(0.46f, 0.35f), H(0.65f, 0.35f)],
            [L(0.30f, 0.03f, -0.03f), L(0.46f, 0.10f, 0.16f), L(0.65f, 0.10f, 0.16f)], [0.46f]);
        return [FlowForms.Build(FlowPrefix + "kubi-giri", KatanaFlowGuard, [kubi], [], KatanaSpacing, singleEdge: true)];
    }
}
