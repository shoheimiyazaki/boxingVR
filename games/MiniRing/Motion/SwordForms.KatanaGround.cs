using static MiniRing.Motion.FlowForms;

namespace MiniRing.Motion;

public static partial class SwordForms
{
    // ── 倒れた相手への流れる型（打ち下ろし・袈裟・薙ぎ・突き下ろし・逆袈裟）。出どころ: ラボ RagdollBalanceVGV 14ebe57
    //    games/MiniRing/Locomotion/Walker/Boxing/BoxingMoves.KatanaGround.cs の BuildGround（鍵の表）と GroundPlans（Stretch・Follow・つなぎ）。
    // 2026-12-13（ユーザーの指摘「ラボの動きと本番がかなり違う。ラボは大きく振りかぶるのに本番はこじんまり」）: それまで本番は、この鍵の表を
    // 寸法（GroundMove の Rise・Pull…）へ潰して 1 本の弧にしていたので、振りかぶりの高さ・胴のひねり・腰の沈みの時間変化が失われていた。
    // ここは鍵の表を損失なく（値はラボのまま）流れる型（SwordMotion）にして、GroundStrike がそのまま FighterCommand へ流す。
    // 鍵の値はラボの枠（単位 m、時刻は斬りの中の秒）。的の置き方（床の相手の腰の線が胸の前 GroundDistanceMeters）はラボと同じになるよう、GroundStrike が立つ位置で合わせる。

    /// <summary>床の相手の腰の線までの前後の距離 [m]（ラボ <c>GroundDistance</c> = 0.52 + 0.28 × 握りから切先までの割合。刀・ロングソードの割合 ≒ 1 で 0.8 m）。</summary>
    public const float GroundDistanceMeters = 0.80f;

    private static readonly Lazy<GroundCuts> GroundBook = new(BuildGroundCuts);

    /// <summary>床の相手への斬りの材料（ラボ <c>GroundBook</c>）。</summary>
    internal sealed record GroundCuts(Cut Uchi, Cut Kesa, Cut Nagi, Cut Tsuki, Cut GyakuKesa);

    private static GroundCuts BuildGroundCuts()
    {
        // ---- 打ち下ろし（唐竹割り）: 両手を頭の上へ大きく掲げて刀を後ろへ倒し（0.36 秒）、体を沈めて前へ倒しながら、床の相手へ真っ向に振り下ろす。 ----
        // 刀の握り 35°・右足前（LogicVersion 110）: 振りかぶりの手（0.26・0.36・0.44 秒）を 10 cm 前へ、振り下ろしの終わり（0.58〜0.84 秒）を 25 cm 前へ・刃を浅く
        // （−0.95 → −0.8）。手を頭の真上の後ろまで引くと、振り下ろしの初めに手首で刃を返し、刃が後ろ下を回って前の右の腿・脛を断った（種 3: 腿 −904）。
        // 前傾（0.80）で肩が前へ出るので、ラボのままの終わりの手は肩の真下（右足前の腿の前）に来ていた。jin・cut 種 1〜8: 自分の刃で削った 704 → 8 セル、相手 211 → 672（GroundSelfCutProbe）。
        // 振り下ろしの初めの手を高く（LogicVersion 118、刀の技の時計の枝）: 振りかぶりの頂き（0.36 秒）の手を 4 cm、振り下ろしの初め（0.44・0.51 秒）を 12・10 cm 上へ。
        // 体は振りかぶりの目標に届かず、実際の刃先の高さは刃が頭の上を越える振り下ろしの初めで決まっていた（そこで手が頭の 6 cm 上まで下がっていた）。
        // jin・cut 種 1〜16（同じ始めの体勢の対）: 振りかぶり 0.75 → 0.84 m（寸法 0.81）、刃先の最速 21.3 → 23.5 m/s、相手を削る 75 → 356 セル、自分 706 → 653。konrad は 1.14 → 1.15 m。
        var uchi = new Cut(
            Planar(3, 5, K(0.12f, -0.05f, 0.26f, 0.26f, 0f, 0.9f, 0.45f), K(0.26f, -0.05f, 0.52f, 0.20f, 0f, 1f, -0.3f), K(0.36f, -0.05f, 0.60f, 0.12f, 0f, 0.55f, -0.9f),
                K(0.44f, -0.04f, 0.58f, 0.30f, 0f, 1f, 0.2f), K(0.51f, -0.04f, 0.32f, 0.46f, 0f, 0.25f, 1f), K(0.58f, -0.04f, -0.12f, 0.77f, 0f, -0.6f, 0.8f),
                K(0.66f, -0.04f, -0.28f, 0.71f, 0f, -0.8f, 0.6f), K(0.84f, -0.04f, -0.30f, 0.69f, 0f, -0.8f, 0.6f)),
            [T(0.12f, -0.15f, 0f), T(0.32f, -0.35f, 0f), T(0.58f, 0.80f, 0f), T(0.84f, 0.80f, 0f)], NoHip(0.84f),
            [L(0.26f, 0f, -0.05f), L(0.58f, 0.22f, 0.20f), L(0.84f, 0.22f, 0.20f)], [0.58f]);

        // ---- 袈裟の打ち下ろし: 右肩の上へ大きく振りかぶり、右上から左下の床へ斜めに両断する。腰と胸を右から左へ大きく回す。 ----
        // 体の版 137（LogicVersion 116）: 振り下ろしの終わり（0.54〜0.80 秒）を 25 cm 前へ・刃を浅く（−0.8 → −0.65）。打ち下ろし（LogicVersion 110）と同じく、
        // 終わりの手が前の右の腿の前に来て、振り抜いた刃が自分の腿を断った（jin・kesa 種 3: 自分を 2085 セル、刃で 146）。jin・kesa 種 1〜8: 自分 2345 → 225・
        // 刃で 152 → 0 セル、相手 71 → 332（GroundSelfCutProbe、GSC_MOVE=kesa）。
        var kesa = new Cut(
            Planar(3, 5, K(0.12f, -0.14f, 0.26f, 0.22f, -0.15f, 0.9f, 0.35f), K(0.24f, -0.28f, 0.46f, 0.04f, -0.55f, 0.85f, -0.25f), K(0.32f, -0.30f, 0.48f, 0f, -0.8f, 0.45f, -0.55f),
                K(0.40f, -0.16f, 0.34f, 0.22f, -0.4f, 0.85f, 0.25f), K(0.47f, 0f, 0.05f, 0.46f, 0.25f, 0.3f, 1f), K(0.54f, 0.14f, -0.22f, 0.71f, 0.6f, -0.5f, 0.7f),
                K(0.62f, 0.18f, -0.34f, 0.67f, 0.6f, -0.65f, 0.5f), K(0.80f, 0.18f, -0.34f, 0.65f, 0.6f, -0.65f, 0.5f)),
            [T(0.32f, -0.20f, -0.55f), T(0.54f, 0.70f, 0.10f), T(0.80f, 0.70f, 0.10f)],
            [H(0.32f, -0.25f), H(0.54f, 0.35f), H(0.80f, 0.35f)],
            [L(0.32f, 0f, -0.03f), L(0.54f, 0.20f, 0.18f), L(0.80f, 0.20f, 0.18f)], [0.54f]);

        // ---- 薙ぎ払い: 刀を右の低い所へ大きく引き（0.32 秒）、床すれすれを左へ水平に払い斬る。相手の長い向きを横切る。 ----
        var nagi = new Cut(
            Planar(3, 5, K(0.12f, -0.16f, -0.01f, 0.24f, -0.5f, 0.05f, 0.85f), K(0.26f, -0.30f, -0.10f, 0.08f, -0.95f, -0.2f, 0.3f), K(0.32f, -0.32f, -0.12f, 0.04f, -1f, -0.3f, 0.1f),
                K(0.39f, -0.20f, -0.16f, 0.26f, -0.7f, -0.45f, 0.75f), K(0.45f, 0f, -0.28f, 0.44f, 0f, -0.75f, 1f), K(0.51f, 0.16f, -0.28f, 0.40f, 0.8f, -0.6f, 0.6f),
                K(0.67f, 0.20f, -0.26f, 0.32f, 0.95f, -0.45f, 0.3f)),
            [T(0.32f, 0.10f, -0.60f), T(0.48f, 0.65f, 0.20f), T(0.67f, 0.65f, 0.20f)],
            [H(0.32f, -0.25f), H(0.48f, 0.35f), H(0.67f, 0.35f)],
            [L(0.32f, 0.04f, -0.02f), L(0.48f, 0.26f, 0.16f), L(0.67f, 0.26f, 0.16f)], [0.48f]);

        // ---- 突き下ろし: 両手を頭の上へ上げて切先を下へ向け（0.30 秒）、体ごと沈んで床の相手へ突き刺す（刃は下向き）。 ----
        HandKey[] tsukiKeys =
        [
            K(0.14f, -0.05f, 0.30f, 0.24f, 0f, 0.2f, 1f), K(0.28f, -0.05f, 0.50f, 0.18f, 0f, -0.7f, 0.7f), K(0.34f, -0.05f, 0.52f, 0.20f, 0f, -0.9f, 0.45f),
            K(0.44f, -0.05f, 0.20f, 0.42f, 0f, -0.95f, 0.3f), K(0.52f, -0.05f, -0.20f, 0.48f, 0f, -0.97f, 0.25f), K(0.66f, -0.05f, -0.22f, 0.48f, 0f, -0.97f, 0.25f),
        ];
        var tsuki = new Cut([.. tsukiKeys.Select(k => k with { Side = DownEdgeLab })],
            [T(0.28f, -0.10f, 0f), T(0.52f, 0.85f, 0f), T(0.66f, 0.85f, 0f)], NoHip(0.66f),
            [L(0.28f, 0.04f, -0.04f), L(0.52f, 0.24f, 0.22f), L(0.66f, 0.24f, 0.22f)], [0.52f]);

        // ---- 逆の袈裟の打ち下ろし（十字斬りの 2 つ目。袈裟の鏡写し: 左肩の上から右下の床へ）。 ----
        static HandKey Km(float t, float x, float y, float z, float ax, float ay, float az) => K(t, -x, y, z, -ax, ay, az);
        var gyakuKesa = new Cut(
            Planar(3, 5, Km(0.12f, -0.14f, 0.26f, 0.22f, -0.15f, 0.9f, 0.35f), Km(0.24f, -0.28f, 0.46f, 0.04f, -0.55f, 0.85f, -0.25f), Km(0.32f, -0.30f, 0.48f, 0f, -0.8f, 0.45f, -0.55f),
                Km(0.40f, -0.16f, 0.34f, 0.22f, -0.4f, 0.85f, 0.25f), Km(0.47f, 0f, 0.05f, 0.46f, 0.25f, 0.3f, 1f), Km(0.54f, 0.14f, -0.22f, 0.46f, 0.6f, -0.6f, 0.7f),
                Km(0.62f, 0.18f, -0.34f, 0.42f, 0.6f, -0.8f, 0.5f), Km(0.80f, 0.18f, -0.34f, 0.40f, 0.6f, -0.8f, 0.5f)),
            [T(0.32f, -0.20f, 0.55f), T(0.54f, 0.70f, -0.10f), T(0.80f, 0.70f, -0.10f)],
            [H(0.32f, 0.25f), H(0.54f, -0.35f), H(0.80f, -0.35f)],
            [L(0.32f, 0f, -0.03f), L(0.54f, 0.20f, 0.18f), L(0.80f, 0.20f, 0.18f)], [0.54f]);

        return new GroundCuts(uchi, kesa, nagi, tsuki, gyakuKesa);
    }

    /// <summary>床の相手への型の名前（<see cref="GroundForm"/> の引数）。</summary>
    public static IReadOnlyList<string> GroundFormNames { get; } = ["uchi", "kesa", "gyaku-kesa", "nagi", "tsuki", "kesa-tsuki", "nagi-uchi", "juji"];

    /// <summary>
    /// 床の相手への流れる型 <paramref name="name"/>（ラボ <c>GroundPlans</c>: 最後の斬りだけ振り抜き <paramref name="follow"/>、時間の倍率 <paramref name="tempo"/>、つなぎの間 × tempo）。
    /// 構えは <paramref name="guard"/>、両手の間隔は <paramref name="spacing"/>。つなぎの間はラボと同じ（袈裟 → 突き 0.18・薙ぎ → 打ち下ろし 0.20・十字 0.16、単独は 0.12）。
    /// </summary>
    public static SwordMotion? GroundForm(string name, MotionFrame guard, float spacing, float tempo = 1f, float follow = 1f, LeadGuard? lead = null, bool singleEdge = true)
    {
        var b = GroundBook.Value;
        SwordMotion Make(float gap, params Cut[] cuts) =>
            FlowForms.Build("ground-" + name, guard,
                [.. cuts.Select((c, i) => Stretch(i == cuts.Length - 1 ? Follow(c, follow) : c, 0f, tempo))],
                [.. cuts.Skip(1).Select(_ => gap * tempo)], spacing, lead: lead, singleEdge: singleEdge);
        return name switch
        {
            "uchi" => Make(DefaultGap, b.Uchi),
            "kesa" => Make(DefaultGap, b.Kesa),
            "gyaku-kesa" => Make(DefaultGap, b.GyakuKesa),
            "nagi" => Make(DefaultGap, b.Nagi),
            "tsuki" => Make(DefaultGap, b.Tsuki),
            "kesa-tsuki" => Make(0.18f, b.Kesa, b.Tsuki),
            "nagi-uchi" => Make(0.20f, b.Nagi, b.Uchi),
            "juji" => Make(0.16f, b.Kesa, b.GyakuKesa),
            _ => null,
        };
    }

    /// <summary>刀の構え（両手持ち）で作る床の相手への型（既定の握りの間隔・Tempo 1）。測りと試験用。</summary>
    public static SwordMotion? KatanaGroundForm(string name) => GroundForm(name, KatanaFlowGuard, KatanaSpacing);

    /// <summary>床の相手への単独の斬りの鍵の表そのもの。取り込みの検証（流れる型の手の経路がラボの鍵の表と一致する）に使う。</summary>
    internal static Cut? GroundCut(string name) => name switch
    {
        "uchi" => GroundBook.Value.Uchi,
        "kesa" => GroundBook.Value.Kesa,
        "gyaku-kesa" => GroundBook.Value.GyakuKesa,
        "nagi" => GroundBook.Value.Nagi,
        "tsuki" => GroundBook.Value.Tsuki,
        _ => null,
    };

    /// <summary>
    /// 床の相手への型の構え: ラボの中段（<see cref="LabGuardFrame"/>）。両手持ちは握りの間隔 <paramref name="spacing"/>、片手は前の手の構え（グローブの拳）。
    /// </summary>
    public static MotionFrame GroundGuard(float spacing, bool twoHanded) => LabGuardFrame(spacing, twoHanded ? null : ClubLead);
}
