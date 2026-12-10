using System.Numerics;
using static MiniRing.Motion.FlowForms;

namespace MiniRing.Motion;

public static partial class SwordForms
{
    // ── 刀の流れる型（斬り 9 + つないだ 8）。出どころ: ラボ RagdollBalanceVGV 14ebe57
    //    games/MiniRing/Locomotion/Walker/Boxing/BoxingMoves.Katana.cs の BuildKatanaBook（鍵の表）と BoxingMoves.* の Join（つなぎ）・Stretch。
    // 鍵の値はラボのまま（ラボの構えの枠、単位 m、時刻は斬りの中の秒）。本体の体フレームへの写しは FlowForms.ToFrame（フレームごと）。
    // 手の鍵 K(時刻, 握り x y z, 軸 x y z) は後ろの手（右）。T = 胴（前傾 rad・ねじれ rad）、H = 腰の回り、L = 脚（沈み m・寄せ）。

    private static HandKey K(float t, float x, float y, float z, float ax, float ay, float az) => new(t, new Vector3(x, y, z), new Vector3(ax, ay, az), default);

    private static TorsoKey T(float t, float lean, float twist) => new(t, lean, twist);

    private static HipKey H(float t, float hip) => new(t, hip);

    private static LegKey L(float t, float drop, float shift) => new(t, drop, shift);

    private static HipKey[] NoHip(float t) => [new(t, 0f)];

    /// <summary>刃を下へ向ける（ラボ <c>DownEdge</c>。突きの刃の向き）。</summary>
    private static readonly Vector3 DownEdgeLab = new(0f, -1f, 0f);

    /// <summary>流れる型の斬りの材料の一式（ラボ <c>KatanaBook</c>）。</summary>
    internal sealed record KatanaFlowBook(Cut Men, Cut Kesa, Cut GyakuKesa, Cut Do, Cut GyakuDo, Cut Kote, Cut Tsuki, Cut Tsubame, Cut Kirikaeshi);

    private static readonly Lazy<KatanaFlowBook> FlowBook = new(BuildKatanaFlowBook);

    internal static KatanaFlowBook KatanaFlowCuts => FlowBook.Value;

    private static KatanaFlowBook BuildKatanaFlowBook()
    {
        // ---- 正面斬り（面）: 両手を顔の前から頭の上へ、刀を後ろへ倒すまで大きく振りかぶり（0.32 秒）、そこから一続きに加速して振り下ろす（0.2 秒）。 ----
        var men = new Cut(
            Planar(3, 5, K(0.12f, -0.05f, 0.22f, 0.28f, 0f, 0.9f, 0.5f), K(0.24f, -0.05f, 0.42f, 0.12f, 0f, 1f, -0.35f), K(0.32f, -0.05f, 0.40f, 0.04f, 0f, 0.6f, -0.9f),
                K(0.40f, -0.04f, 0.38f, 0.26f, 0f, 1f, 0.2f), K(0.46f, -0.04f, 0.29f, 0.46f, 0f, 0.2f, 1f), K(0.52f, -0.04f, 0.08f, 0.52f, 0f, -0.1f, 1f),
                K(0.70f, -0.04f, -0.16f, 0.50f, 0f, -0.45f, 1f)),
            [T(0.12f, -0.15f, 0f), T(0.28f, -0.30f, 0f), T(0.46f, 0.45f, 0f), T(0.70f, 0.45f, 0f)], NoHip(0.70f),
            [L(0.24f, 0f, -0.05f), L(0.46f, 0.12f, 0.15f), L(0.70f, 0.12f, 0.15f)], [0.5f]);

        // ---- 袈裟斬り: 右肩の上へ大きく振りかぶり（0.31 秒）、右上から左下へ斜めに斬り下ろす。腰と胸を右から左へ大きく回す。 ----
        var kesa = new Cut(
            Planar(3, 5, K(0.12f, -0.14f, 0.24f, 0.22f, -0.15f, 0.9f, 0.35f), K(0.24f, -0.26f, 0.40f, 0.05f, -0.55f, 0.85f, -0.25f), K(0.31f, -0.28f, 0.40f, 0.00f, -0.8f, 0.45f, -0.55f),
                K(0.40f, -0.16f, 0.30f, 0.22f, -0.40f, 0.85f, 0.25f), K(0.46f, 0.02f, 0.08f, 0.48f, 0.25f, 0.30f, 1f), K(0.52f, 0.14f, -0.12f, 0.50f, 0.6f, -0.40f, 0.8f),
                K(0.70f, 0.16f, -0.16f, 0.46f, 0.6f, -0.55f, 0.65f)),
            [T(0.31f, -0.20f, -0.55f), T(0.50f, 0.38f, 0.10f), T(0.70f, 0.38f, 0.10f)],
            [H(0.31f, -0.25f), H(0.50f, 0.35f), H(0.70f, 0.35f)],
            [L(0.31f, 0f, -0.03f), L(0.50f, 0.10f, 0.12f), L(0.70f, 0.10f, 0.12f)], [0.5f]);

        // ---- 逆袈裟（切り上げ）: 刀を左の腰の下へ大きく引き（0.33 秒）、左下から右上へ斜めに斬り上げる。 ----
        var gyakuKesa = new Cut(
            Planar(3, 5, K(0.12f, 0.02f, -0.12f, 0.24f, 0.3f, -0.5f, 0.8f), K(0.26f, 0.14f, -0.26f, 0.08f, 0.6f, -0.75f, -0.15f), K(0.33f, 0.16f, -0.28f, 0.06f, 0.7f, -0.7f, -0.3f),
                K(0.41f, 0.02f, -0.10f, 0.34f, 0.35f, -0.2f, 0.9f), K(0.48f, -0.24f, 0.12f, 0.50f, -0.3f, 0.35f, 0.95f), K(0.55f, -0.32f, 0.32f, 0.40f, -0.6f, 0.75f, 0.4f),
                K(0.72f, -0.28f, 0.34f, 0.32f, -0.65f, 0.8f, 0.2f)),
            [T(0.33f, 0.15f, 0.15f), T(0.53f, 0.10f, -0.55f), T(0.72f, 0.10f, -0.55f)],
            [H(0.33f, 0.30f), H(0.53f, -0.30f), H(0.72f, -0.30f)],
            [L(0.33f, 0.10f, 0f), L(0.53f, 0f, 0.10f), L(0.72f, 0f, 0.10f)], [0.52f]);

        // ---- 胴（右胴）: 刀を右へ大きく引いて（0.30 秒）、水平に左へ薙ぐ（0.12 秒）。腰と胸を右から左へ回す。 ----
        var @do = new Cut(
            Planar(3, 5, K(0.12f, -0.16f, -0.01f, 0.24f, -0.5f, 0.05f, 0.85f), K(0.24f, -0.30f, 0.02f, 0.06f, -0.95f, 0f, 0.3f), K(0.30f, -0.32f, 0.02f, 0.04f, -1f, 0f, 0.1f),
                K(0.37f, -0.20f, 0f, 0.26f, -0.7f, 0f, 0.75f), K(0.43f, 0f, 0f, 0.44f, 0f, 0f, 1f), K(0.49f, 0.16f, 0f, 0.40f, 0.8f, 0f, 0.6f),
                K(0.65f, 0.20f, 0f, 0.32f, 0.95f, 0f, 0.3f)),
            [T(0.30f, 0.04f, -0.60f), T(0.46f, 0.14f, 0.20f), T(0.65f, 0.14f, 0.20f)],
            [H(0.30f, -0.25f), H(0.46f, 0.35f), H(0.65f, 0.35f)],
            [L(0.30f, 0.02f, -0.02f), L(0.46f, 0.08f, 0.10f), L(0.65f, 0.08f, 0.10f)], [0.46f]);

        // ---- 逆胴: 刀を左へ引いて（0.30 秒）、右へ水平に薙ぎ返す。 ----
        var gyakuDo = new Cut(
            Planar(3, 5, K(0.12f, 0.06f, 0f, 0.26f, 0.4f, 0f, 0.9f), K(0.26f, 0.18f, 0f, 0.14f, 0.9f, 0f, 0.35f), K(0.32f, 0.20f, 0f, 0.10f, 1f, 0f, 0.2f),
                K(0.40f, 0.10f, 0f, 0.28f, 0.7f, 0f, 0.7f), K(0.46f, -0.06f, 0f, 0.44f, 0f, 0f, 1f), K(0.52f, -0.20f, 0f, 0.38f, -0.85f, 0f, 0.55f),
                K(0.70f, -0.26f, 0f, 0.30f, -1f, 0f, 0.2f)),
            [T(0.30f, 0.04f, 0.25f), T(0.50f, 0.12f, -0.60f), T(0.70f, 0.12f, -0.60f)],
            [H(0.30f, 0.35f), H(0.50f, -0.30f), H(0.70f, -0.30f)],
            [L(0.30f, 0.02f, -0.02f), L(0.50f, 0.08f, 0.10f), L(0.70f, 0.08f, 0.10f)], [0.49f]);

        // ---- 小手: 短く速い斬り下ろし。刀を目の高さへ上げ（0.20 秒）、相手の手首の高さへ前へ斬り込む。 ----
        var kote = new Cut(
            Planar(2, 4, K(0.10f, -0.05f, 0.14f, 0.28f, 0f, 0.55f, 0.85f), K(0.19f, -0.05f, 0.30f, 0.22f, 0f, 1f, 0.25f), K(0.24f, -0.05f, 0.30f, 0.20f, 0f, 1f, 0.05f),
                K(0.30f, -0.04f, 0.16f, 0.42f, 0f, 0.4f, 0.95f), K(0.35f, -0.04f, -0.06f, 0.54f, 0f, -0.3f, 0.95f), K(0.50f, -0.04f, -0.08f, 0.52f, 0f, -0.35f, 0.95f)),
            [T(0.22f, -0.12f, 0f), T(0.35f, 0.32f, 0f), T(0.50f, 0.32f, 0f)], NoHip(0.50f),
            [L(0.22f, 0f, -0.03f), L(0.35f, 0.10f, 0.12f), L(0.50f, 0.10f, 0.12f)], [0.34f]);

        // ---- 突き: 両手を右腰へ大きく引いて切先を相手の喉へ向け（0.26 秒）、体を前へ入れて一気に突き出す（0.10 秒）。刃は下向き。 ----
        var tsuki = new Cut(
            [.. new[] { K(0.14f, -0.06f, -0.20f, 0.38f, 0.05f, 0.35f, 1f), K(0.26f, -0.08f, -0.26f, 0.30f, 0.10f, 0.28f, 1f), K(0.31f, -0.07f, -0.22f, 0.36f, 0.07f, 0.28f, 1f),
                K(0.37f, -0.04f, -0.12f, 0.52f, 0.03f, 0.28f, 1f), K(0.44f, -0.03f, -0.09f, 0.56f, 0.02f, 0.25f, 1f), K(0.55f, -0.03f, -0.09f, 0.56f, 0.02f, 0.25f, 1f) }.Select(k => k with { Side = DownEdgeLab })],
            [T(0.26f, -0.12f, -0.30f), T(0.37f, 0.45f, 0f), T(0.55f, 0.45f, 0f)],
            [H(0.26f, -0.20f), H(0.37f, 0.20f), H(0.55f, 0.20f)],
            [L(0.26f, 0.04f, -0.06f), L(0.37f, 0.10f, 0.15f), L(0.55f, 0.10f, 0.15f)], [0.37f]);

        // ---- 燕返し: 振り下ろした刀を、止めずに同じ弧を切り返して斬り上げる（下りの切先が低い点で向きを返す）。 ----
        var tsubame = new Cut(
            Planar(3, 5, K(0.12f, -0.05f, 0.22f, 0.28f, 0f, 0.9f, 0.5f), K(0.24f, -0.05f, 0.42f, 0.12f, 0f, 1f, -0.35f), K(0.32f, -0.05f, 0.40f, 0.04f, 0f, 0.6f, -0.9f),
                K(0.40f, -0.04f, 0.38f, 0.26f, 0f, 1f, 0.2f), K(0.46f, -0.04f, 0.29f, 0.46f, 0f, 0.2f, 1f), K(0.52f, -0.05f, 0.0f, 0.50f, 0f, -0.3f, 1f),
                K(0.58f, -0.04f, -0.22f, 0.46f, 0f, -0.6f, 0.8f), K(0.66f, -0.03f, -0.14f, 0.44f, 0.1f, -0.2f, 1f), K(0.73f, -0.03f, 0.08f, 0.38f, 0.05f, 0.4f, 0.9f),
                K(0.82f, -0.05f, 0.28f, 0.22f, -0.05f, 1f, 0.2f), K(1.00f, -0.05f, 0.26f, 0.20f, -0.05f, 1f, 0.1f)),
            [T(0.24f, -0.30f, 0f), T(0.50f, 0.42f, 0f), T(0.80f, 0.05f, 0f), T(1.00f, 0.05f, 0f)], NoHip(1.00f),
            [L(0.24f, 0f, -0.05f), L(0.50f, 0.12f, 0.15f), L(0.80f, 0.02f, 0.10f), L(1.00f, 0.02f, 0.10f)], [0.5f, 0.78f]);

        // ---- 切り返し: 左右の斜めの斬りを 3 つ、振り戻しの勢いを次の斬りへ使って続ける（切先は 8 の字）。2 つ目以降は鍵の間隔を 1.3 倍（Stretch: サーボの遅れより短い間隔を伸ばす）。 ----
        var kirikaeshi = new Cut(
            LocalPlanar(K(0.12f, -0.14f, 0.24f, 0.22f, -0.15f, 0.9f, 0.35f), K(0.24f, -0.26f, 0.40f, 0.05f, -0.6f, 0.8f, -0.2f),
                K(0.34f, -0.12f, 0.20f, 0.36f, -0.2f, 0.4f, 0.9f), K(0.41f, 0.10f, -0.08f, 0.50f, 0.5f, -0.45f, 0.78f),
                K(0.50f, 0.18f, 0.20f, 0.30f, 0.6f, 0.75f, 0.2f), K(0.57f, 0.16f, 0.36f, 0.16f, 0.5f, 0.85f, -0.1f),
                K(0.66f, 0.04f, 0.18f, 0.38f, 0.1f, 0.35f, 0.95f), K(0.73f, -0.18f, -0.10f, 0.38f, -0.55f, -0.35f, 0.8f),
                K(0.82f, -0.22f, 0.22f, 0.30f, -0.6f, 0.75f, 0.2f), K(0.89f, -0.24f, 0.36f, 0.14f, -0.55f, 0.85f, -0.1f),
                K(0.98f, -0.10f, 0.18f, 0.40f, -0.1f, 0.3f, 0.95f), K(1.05f, 0.10f, -0.12f, 0.46f, 0.5f, -0.45f, 0.78f), K(1.25f, 0.12f, -0.14f, 0.44f, 0.55f, -0.5f, 0.7f)),
            [T(0.24f, -0.15f, -0.5f), T(0.41f, 0.30f, 0.05f), T(0.57f, 0.05f, -0.3f), T(0.73f, 0.30f, -0.40f), T(0.89f, 0.05f, 0f), T(1.05f, 0.30f, 0.05f), T(1.25f, 0.30f, 0.05f)],
            [H(0.24f, -0.25f), H(0.41f, 0.30f), H(0.57f, -0.10f), H(0.73f, -0.30f), H(0.89f, 0.10f), H(1.05f, 0.30f), H(1.25f, 0.30f)],
            [L(0.24f, 0f, -0.03f), L(0.41f, 0.08f, 0.08f), L(0.73f, 0.08f, 0.10f), L(1.05f, 0.08f, 0.12f), L(1.25f, 0.08f, 0.12f)], [0.41f, 0.73f, 1.05f]);
        kirikaeshi = Stretch(kirikaeshi, 0.41f, 1.3f);

        return new KatanaFlowBook(men, kesa, gyakuKesa, @do, gyakuDo, kote, tsuki, tsubame, kirikaeshi);
    }

    /// <summary>
    /// 刀の構え（中段）: ラボの <c>KatanaGuard</c>（拳は臍の下: 肩の中心から (−0.03, −0.25, 0.44) m、刃の軸 (0, 0.45, 1)、刃は下向き。ラボ BoxingMoves.Weapons.cs）を、本体の体フレームへ写した 1 フレーム。
    /// 流れる型はここから出て、ここへ戻る。腰の回り・前傾・ねじれは 0（構えが基準）。
    /// </summary>
    public static MotionFrame KatanaFlowGuard { get; } = FlowForms.ToFrame([-0.03f, -0.18f, 0.44f, 0f, 0.45f, 1f, 0f, -1f, 0f], FlowForms.LabGuardLean, FlowForms.LabGuardTwist, 0f, 0f, 0f, KatanaSpacing);

    /// <summary>流れる型の名前の頭（今の型と重ならない: <c>flow-men</c>・<c>flow-kesa-gyaku-kesa</c>…）。</summary>
    public const string FlowPrefix = "flow-";

    /// <summary>
    /// 刀の流れる型: 斬り 9（面・袈裟・逆袈裟・胴・逆胴・小手・突き・燕返し・切り返し）と、止まらずにつないだ 8（面 → 突き、袈裟 → 逆袈裟 → 面…。
    /// ラボ <c>KatanaCombos</c>。つなぎの間は <see cref="FlowForms.DefaultGap"/> 秒、小手 → 面 0.20・面 → 胴 → 突き 0.25・袈裟 → 逆袈裟 → 面 0.18）。
    /// どれも本体の中段（<see cref="Chudan"/>）から出て中段へ戻る。
    /// </summary>
    public static IReadOnlyList<SwordMotion> KatanaFlow()
    {
        var b = KatanaFlowCuts;
        var guard = KatanaFlowGuard;
        SwordMotion One(string name, params Cut[] cuts) => Combo(name, DefaultGap, cuts);
        SwordMotion Combo(string name, float gap, params Cut[] cuts) =>
            FlowForms.Build(FlowPrefix + name, guard, cuts, [.. cuts.Skip(1).Select(_ => gap)], KatanaSpacing);
        return
        [
            One("men", b.Men), One("kesa", b.Kesa), One("gyaku-kesa", b.GyakuKesa), One("do", b.Do), One("gyaku-do", b.GyakuDo),
            One("kote", b.Kote), One("tsuki", b.Tsuki), One("tsubame", b.Tsubame), One("kirikaeshi", b.Kirikaeshi),
            One("men-tsuki", b.Men, b.Tsuki),
            One("kesa-gyaku-kesa", b.Kesa, b.GyakuKesa),
            One("men-do", b.Men, b.Do),
            Combo("kote-men", 0.20f, b.Kote, b.Men),
            One("do-gyaku-do", b.Do, b.GyakuDo),
            Combo("men-do-tsuki", 0.25f, b.Men, b.Do, b.Tsuki),
            Combo("kesa-gyaku-kesa-men", 0.18f, b.Kesa, b.GyakuKesa, b.Men),
            One("tsuki-gyaku-kesa", b.Tsuki, b.GyakuKesa),
        ];
    }
}
