using System.Numerics;
using MiniRing.Bots;
using static MiniRing.Motion.FlowForms;

namespace MiniRing.Motion;

public static partial class SwordForms
{
    // ── 刀の近間の流れる型（柄当て・押し斬り・引き胴・前蹴り・片手突き）。出どころ: ラボ RagdollBalanceVGV 7fc752f
    //    games/MiniRing/Locomotion/Walker/Boxing/BoxingMoves.KatanaClose.cs の KatanaClosePlans（鍵の表、ラボの値のまま）。記録はラボの docs/notes/2026-12-11-katana-close.md。
    // 刀だけの技（ラボ ExtraActions: ほかの武器へ使い回さない）。胸が付く近さで大きく振りかぶる代わりに出す技で、物打ちの届きは短い（katana.json の InnerMinReach で内側の技に入る）。
    // ラボとの違い（本体の体・型の口に合わせた所。docs/DEBT.md「刀の流れる型」）:
    // - 前蹴り: 足の経路はラボの専用の鍵（KickPaths.Through）でなく、本体の前蹴り（KickSpec.Of(Front)、退避した型 mae-geri と同じ口）。腕と刀の経路だけラボの鍵で、
    //   蹴りの長さ（KickSpec.Duration × SwordStance.Rate）に合わせて時刻を伸ばす。
    // - 片手突き: ラボは前の手を放して腰へ引き、後で握り直す（OffHandFree）。本体の AI の握りは放した手を握り直せない（握り直しは滑る握りの武器だけ）ので、両手のまま同じ経路で突く。

    /// <summary>刃が相手の方を向いた向き（ラボ <c>ForwardEdge</c>: 刀を立てた柄当て・前蹴りの刃の向き）。</summary>
    private static readonly Vector3 ForwardEdgeLab = new(0f, 0f, 1f);

    /// <summary>押し斬りの刃の向き（ラボ <c>ForwardDownEdge</c>: 前と下の間。刃を上から相手の胴へ当て、そのまま前へ押す。どちらの動きでも刃が先）。</summary>
    private static readonly Vector3 ForwardDownEdgeLab = Vector3.Normalize(new Vector3(0f, -0.6f, 0.8f));

    private static Cut WithSide(Cut cut, Vector3 side) => cut with { Hand = [.. cut.Hand.Select(k => k with { Side = side })] };

    /// <summary>刀の近間の流れる型 5 つ（<see cref="KatanaFlow"/> の後ろに並ぶ）。</summary>
    private static IReadOnlyList<SwordMotion> KatanaCloseFlow()
    {
        var guard = KatanaFlowGuard;
        SwordMotion One(string name, Cut cut) => FlowForms.Build(FlowPrefix + name, guard, [cut], [], KatanaSpacing, singleEdge: true);

        // ---- 柄当て: 刀を立てて手元を胸の前へ寄せ（0.22 秒）、柄頭を前へ向けたまま両手で前へ突き出す（0.10 秒）。体を前へ入れる。 ----
        var tsukaAte = WithSide(new Cut(
            [K(0.10f, -0.04f, -0.10f, 0.32f, 0f, 0.9f, 0.45f), K(0.22f, -0.03f, -0.08f, 0.30f, 0f, 0.9f, -0.3f), K(0.32f, -0.03f, -0.06f, 0.52f, 0f, 0.85f, -0.4f),
                K(0.40f, -0.03f, -0.06f, 0.52f, 0f, 0.85f, -0.4f), K(0.60f, -0.03f, -0.10f, 0.38f, 0f, 0.8f, 0.4f)],
            [T(0.22f, -0.05f, 0f), T(0.32f, 0.25f, 0f), T(0.60f, 0.15f, 0f)], NoHip(0.60f),
            [L(0.22f, 0.02f, -0.03f), L(0.32f, 0.06f, 0.14f), L(0.60f, 0.04f, 0.08f)], [0.32f]), ForwardEdgeLab);

        // ---- 押し斬り: 刃を相手の胴の前へ斜め（約 37°）に横たえ（0.24 秒）、上から胴へ下ろしてそのまま体ごと前へ押し込む（0.12 秒）。 ----
        var oshiGiri = WithSide(new Cut(
            [K(0.12f, -0.10f, 0.10f, 0.22f, 0.6f, 0.05f, 0.8f), K(0.24f, -0.10f, -0.02f, 0.28f, 0.6f, 0.05f, 0.8f), K(0.36f, -0.08f, -0.06f, 0.46f, 0.6f, 0.05f, 0.8f),
                K(0.44f, -0.08f, -0.06f, 0.46f, 0.6f, 0.05f, 0.8f), K(0.62f, -0.05f, -0.10f, 0.36f, 0.3f, 0.2f, 0.95f)],
            [T(0.24f, 0f, 0f), T(0.36f, 0.25f, 0f), T(0.62f, 0.15f, 0f)], NoHip(0.62f),
            [L(0.24f, 0.02f, -0.02f), L(0.36f, 0.06f, 0.14f), L(0.62f, 0.04f, 0.08f)], [0.36f]), ForwardDownEdgeLab);

        // ---- 引き胴: 近い間合いで手元を右へ寄せ（0.18 秒）、刃を相手の胴へ水平に当てて、重心を後ろへ引きながら左へ引き斬る（0.22 秒）。 ----
        var hikiDo = new Cut(
            Planar(1, 3, K(0.10f, -0.08f, 0f, 0.28f, -0.3f, 0.3f, 0.9f), K(0.18f, -0.16f, 0.02f, 0.26f, -0.6f, 0.1f, 0.75f), K(0.30f, 0.04f, -0.04f, 0.32f, 0.3f, 0f, 0.95f),
                K(0.40f, 0.14f, -0.06f, 0.26f, 0.75f, 0f, 0.65f), K(0.58f, 0.12f, -0.10f, 0.26f, 0.75f, -0.1f, 0.6f)),
            [T(0.18f, 0f, -0.20f), T(0.30f, 0.10f, 0.10f), T(0.58f, 0f, 0.10f)],
            [H(0.18f, -0.15f), H(0.40f, 0.25f), H(0.58f, 0.25f)],
            [L(0.18f, 0.02f, 0.04f), L(0.40f, 0.04f, -0.12f), L(0.58f, 0.04f, -0.12f)], [0.30f]);

        // ---- 前蹴り: 刀を額の前に立てて蹴る脚の道から外し、本体の前蹴りで相手の腹を蹴る。腕の鍵の時刻は蹴りの長さに合わせて伸ばす（腕の時刻 0 = 足を上げる時刻）。 ----
        var kick = KickSpec.Of(KickTechnique.Front);
        var kickSeconds = kick.Duration * SwordStance.Rate; // 退避した型 mae-geri と同じ: 型の長さ = 蹴りの長さ（MotionImitation.WithKick が型の長さで蹴りを引く）
        var maeGeriArms = WithSide(new Cut(
            [K(0.12f, -0.03f, 0.12f, 0.26f, 0f, 0.9f, 0.4f), K(0.38f, -0.03f, 0.12f, 0.26f, 0f, 0.9f, 0.4f), K(0.70f, -0.03f, 0.12f, 0.26f, 0f, 0.9f, 0.4f)],
            [T(0.25f, -0.10f, 0f), T(0.38f, -0.10f, 0f), T(0.70f, 0f, 0f)], NoHip(0.70f), [L(0.70f, 0f, 0f)], []), ForwardEdgeLab);
        var maeGeri = One("mae-geri", Stretch(maeGeriArms, 0f, (kickSeconds - ReturnSeconds) / 0.70f)) with { Kick = kick };

        // ---- 片手突き: 右手を右腰へ引いて切先を相手の喉へ向け（0.26 秒）、体を開いて右肩を前へ出し、右腕を伸ばし切って突く（0.10 秒）。刃は下向き。両手のまま（上の注釈）。 ----
        var katateTsuki = WithSide(new Cut(
            [K(0.14f, -0.10f, -0.10f, 0.34f, 0.05f, 0.30f, 1f), K(0.26f, -0.14f, -0.06f, 0.26f, 0.08f, 0.22f, 1f), K(0.36f, -0.14f, 0.02f, 0.62f, 0.02f, 0.10f, 1f),
                K(0.44f, -0.14f, 0.02f, 0.62f, 0.02f, 0.10f, 1f), K(0.64f, -0.06f, -0.12f, 0.42f, 0f, 0.40f, 1f)],
            [T(0.26f, -0.05f, -0.15f), T(0.36f, 0.30f, 0.35f), T(0.64f, 0.10f, 0f)],
            [H(0.26f, -0.15f), H(0.36f, 0.30f), H(0.64f, 0.10f)],
            [L(0.26f, 0.03f, -0.05f), L(0.36f, 0.10f, 0.18f), L(0.64f, 0.06f, 0.08f)], [0.36f]), DownEdgeLab);

        return [One("tsuka-ate", tsukaAte), One("oshi-giri", oshiGiri), One("hiki-do", hikiDo), maeGeri, One("katate-tsuki", katateTsuki)];
    }
}
