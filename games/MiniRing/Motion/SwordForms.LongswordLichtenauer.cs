using static MiniRing.Motion.FlowForms;

namespace MiniRing.Motion;

public static partial class SwordForms
{
    // ── ロングソードのリヒテナウアーの打ちの流れる型 10（上からの打ち・怒りの打ち・頭頂打ち・横の打ち 左右・下からの打ち・突き・低い突き・曲がった打ち・睨み打ち）。
    //    出どころ: ラボ RagdollBalanceVGV 47ea1aa games/MiniRing/Locomotion/Walker/Boxing/BoxingMoves.LongswordForms.cs の LongswordFormPlans（鍵の表、ラボの値のまま）。
    //    記録はラボの docs/notes/2026-12-11-longsword-forms.md。2026-12-11 ユーザーの判断「ラボのロングソードなど新しい動きは全てオッケーです。キャラに導入して。」
    // 刀の技の表を倍率で回す形（BladeFlow）では出ない、構え（屋根 Vom Tag・雄牛 Ochs・鋤 Pflug）から出る打ちと、手首を返して裏の刃（短い刃）で打つ形。
    // 鍵の時刻は刀の速さで書き、ロングソードの倍率（LongswordLab: 振り抜き 0.6 → 体の倍率 1 → 時間 1.45）で伸ばす（ラボと同じ Stretch(Drive(Follow(...)), 0, Tempo)）。
    // ロングソードは両刃（Weapon.cs: 菱形の断面）なので、裏の刃で打つ技は刃の向きを斬る面の向きと逆にする（ラボ ShortEdge）: どちらの縁でも斬れる。
    // ラボとの違い: 突きの的の寄せ（ラボ CloseAimOf −0.30 m）はラボのドリルの的の置き方で、本体の間合いは型の動きの物打ちの届き（StrikeDrill.ReachOf）で決まるので写さない。

    /// <summary>屋根（Vom Tag、ラボ <c>VomTag</c>）: 両手を右肩の前に上げ、剣を立てて少し後ろへ倒す（打ちの最初の鍵）。</summary>
    private static HandKey VomTag(float t) => K(t, -0.16f, 0.20f, 0.16f, -0.35f, 1f, -0.20f);

    /// <summary>手首を返して裏の刃で打つ（ラボ <c>ShortEdge</c>）: 刃の向きを逆にする（両刃の剣なので、裏の刃が先に立つ）。</summary>
    private static HandKey[] ShortEdge(HandKey[] keys) => [.. keys.Select(k => k with { Side = -k.Side })];

    /// <summary>ロングソードのリヒテナウアーの打ちの型の名前（<see cref="LongswordFlow"/> の後ろ 10）。</summary>
    public static IReadOnlyList<string> LongswordLichtenauerNames { get; } =
    [
        FlowPrefix + "oberhau", FlowPrefix + "zornhau", FlowPrefix + "scheitelhau", FlowPrefix + "zwerchhau", FlowPrefix + "zwerchhau-left",
        FlowPrefix + "unterhau", FlowPrefix + "stich", FlowPrefix + "stich-low", FlowPrefix + "krumphau", FlowPrefix + "schielhau",
    ];

    /// <summary>リヒテナウアーの打ちの流れる型 10（ロングソードの構え <see cref="LongswordFlowGuard"/> から出て戻る）。</summary>
    private static IReadOnlyList<SwordMotion> LongswordLichtenauerFlow()
    {
        var spec = LongswordLab;
        SwordMotion One(string name, Cut cut) =>
            FlowForms.Build(FlowPrefix + name, LongswordFlowGuard, [Stretch(Drive(Follow(cut, spec.FollowThrough), spec.BodyDrive), 0f, spec.Tempo)], [], LongswordSpacing);

        // ---- 上からの打ち（Oberhau）: 屋根から剣を右肩の後ろへ倒し（0.28 秒）、頭の上を通して真上から斬り下ろし、腕を伸ばして切先を相手へ向けたまま止める（長い構え）。 ----
        var oberhau = new Cut(
            Planar(2, 4, VomTag(0.14f), K(0.28f, -0.06f, 0.42f, 0.12f, -0.05f, 0.8f, -0.6f), K(0.38f, -0.04f, 0.40f, 0.26f, 0f, 1f, 0.2f),
                K(0.44f, -0.04f, 0.26f, 0.44f, 0f, 0.2f, 1f), K(0.50f, -0.04f, 0.10f, 0.52f, 0f, -0.1f, 1f), K(0.70f, -0.04f, 0.04f, 0.52f, 0f, 0f, 1f)),
            [T(0.14f, -0.10f, -0.10f), T(0.28f, -0.25f, -0.05f), T(0.46f, 0.40f, 0f), T(0.70f, 0.35f, 0f)], NoHip(0.70f),
            [L(0.28f, 0f, -0.05f), L(0.46f, 0.12f, 0.15f), L(0.70f, 0.10f, 0.15f)], [0.48f]);

        // ---- 怒りの打ち（Zornhau）: 屋根から剣を右肩の後ろへ深く引き（0.30 秒）、右上から左下へ斜めに強く打ち下ろす。切先は相手の左の肩・首を通り、相手へ向いて止まる。 ----
        var zornhau = new Cut(
            Planar(2, 4, VomTag(0.14f), K(0.30f, -0.28f, 0.36f, 0.08f, -0.6f, 0.7f, -0.4f), K(0.40f, -0.16f, 0.28f, 0.24f, -0.4f, 0.85f, 0.3f),
                K(0.46f, 0.06f, 0.16f, 0.48f, 0.70f, 0.25f, 1f), K(0.52f, 0.10f, 0.06f, 0.52f, 0.75f, 0f, 0.8f), K(0.70f, 0.06f, 0.02f, 0.52f, 0.2f, -0.05f, 1f)),
            [T(0.30f, -0.20f, -0.55f), T(0.50f, 0.38f, 0.10f), T(0.70f, 0.35f, 0.05f)],
            [H(0.30f, -0.25f), H(0.50f, 0.35f), H(0.70f, 0.30f)],
            [L(0.30f, 0f, -0.03f), L(0.50f, 0.10f, 0.22f), L(0.70f, 0.10f, 0.20f)], [0.48f]);

        // ---- 頭頂打ち（Scheitelhau）: 屋根から両手を頭の上へ上げて剣を後ろへ倒し（0.28 秒）、両手を高く前へ伸ばしながら、手を高く保ったまま切先を相手の頭頂へ落とす。 ----
        var scheitelhau = new Cut(
            Planar(2, 4, VomTag(0.14f), K(0.28f, -0.06f, 0.44f, 0.12f, 0f, 0.75f, -0.65f), K(0.38f, -0.04f, 0.42f, 0.28f, 0f, 1f, 0.25f),
                K(0.44f, -0.04f, 0.34f, 0.44f, 0f, 0.3f, 1f), K(0.50f, -0.04f, 0.28f, 0.48f, 0f, -0.4f, 0.9f), K(0.70f, -0.04f, 0.26f, 0.48f, 0f, -0.45f, 0.88f)),
            [T(0.14f, -0.10f, -0.10f), T(0.28f, -0.25f, -0.05f), T(0.46f, 0.30f, 0f), T(0.70f, 0.28f, 0f)], NoHip(0.70f),
            [L(0.28f, 0f, -0.05f), L(0.46f, 0.04f, 0.18f), L(0.70f, 0.04f, 0.16f)], [0.48f]);

        // ---- 横の打ち（Zwerchhau、右から）: 屋根から両手を頭の上へ上げて剣を右へ水平に寝かせ（0.28 秒）、手を頭の高さに保ったまま、裏の刃で右から左へ水平に打つ。 ----
        var zwerchhau = new Cut(
            ShortEdge(Planar(2, 4, VomTag(0.14f), K(0.28f, -0.10f, 0.44f, 0.24f, -0.95f, 0.15f, 0.1f), K(0.36f, -0.06f, 0.38f, 0.30f, -0.8f, 0.05f, 0.6f),
                K(0.42f, 0f, 0.38f, 0.42f, -0.1f, 0.25f, 1f), K(0.48f, 0.08f, 0.36f, 0.42f, 0.6f, 0.2f, 0.8f), K(0.66f, 0.10f, 0.30f, 0.34f, 0.85f, 0.1f, 0.45f))),
            [T(0.28f, -0.05f, -0.50f), T(0.44f, 0.20f, 0.15f), T(0.66f, 0.18f, 0.15f)],
            [H(0.28f, -0.25f), H(0.44f, 0.30f), H(0.66f, 0.30f)],
            [L(0.28f, 0f, -0.03f), L(0.44f, 0.06f, 0.22f), L(0.66f, 0.06f, 0.20f)], [0.43f]);

        // ---- 横の打ち（左から）: 両手を左の屋根から頭の上へ上げて剣を左へ水平に寝かせ（0.30 秒）、表の刃で左から右へ水平に打つ。
        //      左右で鍵の高さ・軸の上下が違うのはラボの測りの結果（両手の握りの形が左右で違い、同じ値だと的の上を通った）。 ----
        var zwerchhauLeft = new Cut(
            Planar(2, 4, K(0.14f, 0.16f, 0.20f, 0.20f, 0.35f, 1f, -0.20f), K(0.30f, 0.08f, 0.44f, 0.24f, 0.95f, 0.15f, 0.1f), K(0.38f, 0.02f, 0.38f, 0.30f, 0.8f, 0.05f, 0.6f),
                K(0.44f, -0.04f, 0.26f, 0.44f, 0.1f, -0.25f, 1f), K(0.50f, -0.12f, 0.24f, 0.44f, -0.6f, -0.2f, 0.8f), K(0.68f, -0.16f, 0.22f, 0.36f, -0.85f, -0.1f, 0.45f)),
            [T(0.30f, -0.05f, 0.25f), T(0.46f, 0.20f, -0.50f), T(0.68f, 0.18f, -0.50f)],
            [H(0.30f, 0.30f), H(0.46f, -0.25f), H(0.68f, -0.25f)],
            [L(0.30f, 0f, -0.03f), L(0.46f, 0.06f, 0.22f), L(0.68f, 0.06f, 0.20f)], [0.45f]);

        // ---- 下からの打ち（Unterhau）: 刃を右の腰の下へ大きく引き（0.33 秒）、右下から左上へ斜めに斬り上げる（逆袈裟の左右を返した形。腰と胸を右から左へ回す）。 ----
        var unterhau = new Cut(
            Planar(3, 5, K(0.12f, -0.10f, -0.06f, 0.24f, -0.45f, -0.3f, 0.8f), K(0.26f, -0.22f, -0.15f, 0.08f, -0.7f, -0.6f, -0.2f), K(0.33f, -0.24f, -0.17f, 0.05f, -0.75f, -0.55f, -0.35f),
                K(0.41f, -0.08f, -0.10f, 0.34f, -0.35f, -0.2f, 0.9f), K(0.48f, 0.12f, 0.10f, 0.48f, 0.3f, 0.35f, 0.95f), K(0.55f, 0.18f, 0.28f, 0.40f, 0.6f, 0.75f, 0.4f),
                K(0.72f, 0.16f, 0.30f, 0.32f, 0.65f, 0.8f, 0.2f)),
            [T(0.33f, 0.15f, -0.55f), T(0.53f, 0.10f, 0.15f), T(0.72f, 0.10f, 0.15f)],
            [H(0.33f, -0.30f), H(0.53f, 0.30f), H(0.72f, 0.30f)],
            [L(0.33f, 0.10f, 0f), L(0.53f, 0f, 0.10f), L(0.72f, 0f, 0.10f)], [0.50f]);

        // ---- 突き（Stich）: 雄牛（両手を顔の右前へ上げ、切先を相手の顔の少し上へ向ける、0.26 秒）から、切先を顔の高さへ下ろし（0.04 秒）、体を前へ入れて腕を伸ばして突く（0.06 秒）。刃は下向き。
        //      ラボの測り: 両手を頭の右の高い所（本体の退避した型の雄牛）へ上げると切先が上・右へ逃げ、腰を回すと突きが右へ流れた（腰・胸は回さない）。 ----
        var stich = new Cut(
            [.. new[]
            {
                K(0.14f, -0.06f, 0.04f, 0.34f, 0.12f, 0.20f, 1f), K(0.26f, -0.08f, 0.12f, 0.26f, 0.16f, 0.14f, 1f), K(0.31f, -0.08f, 0.12f, 0.28f, 0.16f, 0.14f, 1f),
                K(0.35f, -0.07f, 0.14f, 0.30f, 0.14f, 0.04f, 1f), K(0.41f, -0.04f, 0.16f, 0.52f, 0.10f, 0f, 1f), K(0.50f, -0.04f, 0.16f, 0.54f, 0.10f, 0f, 1f),
                K(0.60f, -0.04f, 0.16f, 0.54f, 0.10f, 0f, 1f),
            }.Select(k => k with { Side = DownEdgeLab })],
            [T(0.31f, -0.08f, -0.25f), T(0.41f, 0.40f, -0.25f), T(0.60f, 0.40f, -0.25f)], NoHip(0.60f),
            [L(0.31f, 0f, -0.06f), L(0.41f, 0.06f, 0.15f), L(0.60f, 0.06f, 0.15f)], [0.40f]);

        // ---- 低い突き: 鋤（両手を腰の前に下げ、切先を相手の顔へ斜め上、0.26 秒）から、体を沈めて前へ入り、切先を下げて鳩尾へ突く（0.10 秒）。刃は下向き。 ----
        var stichLow = new Cut(
            [.. new[]
            {
                K(0.14f, -0.04f, -0.18f, 0.36f, 0.12f, 0.35f, 1f), K(0.26f, -0.05f, -0.24f, 0.28f, 0.12f, 0.55f, 1f), K(0.31f, -0.05f, -0.22f, 0.30f, 0.12f, 0.55f, 1f),
                K(0.37f, -0.04f, -0.12f, 0.52f, 0.05f, 0.22f, 1f), K(0.48f, -0.03f, -0.10f, 0.56f, 0.04f, 0.20f, 1f), K(0.60f, -0.03f, -0.10f, 0.56f, 0.04f, 0.20f, 1f),
            }.Select(k => k with { Side = DownEdgeLab })],
            [T(0.26f, -0.10f, -0.25f), T(0.37f, 0.45f, -0.25f), T(0.60f, 0.45f, -0.25f)], NoHip(0.60f),
            [L(0.26f, 0.04f, -0.06f), L(0.37f, 0.10f, 0.22f), L(0.60f, 0.10f, 0.22f)], [0.37f]);

        // ---- 曲がった打ち（Krumphau）: 屋根から剣を立てたまま両手を右へ運び（0.28 秒）、腕を交差させて、手首を返した裏の刃で体の右の外から相手の手・腕へ斜めに打ち下ろす。 ----
        var krumphau = new Cut(
            ShortEdge(Planar(2, 4, VomTag(0.14f), K(0.28f, -0.32f, 0.30f, 0.28f, -0.35f, 1f, 0.15f), K(0.36f, -0.26f, 0.22f, 0.30f, 0.05f, 0.75f, 0.65f),
                K(0.42f, -0.30f, 0.06f, 0.44f, 0.4f, 0.1f, 0.9f), K(0.48f, -0.30f, -0.04f, 0.46f, 0.5f, -0.3f, 0.8f), K(0.66f, -0.28f, -0.08f, 0.42f, 0.5f, -0.4f, 0.75f))),
            [T(0.28f, -0.10f, -0.30f), T(0.46f, 0.30f, -0.45f), T(0.66f, 0.28f, -0.45f)],
            [H(0.28f, -0.15f), H(0.46f, -0.30f), H(0.66f, -0.30f)],
            [L(0.28f, 0f, -0.03f), L(0.46f, 0.10f, 0.12f), L(0.66f, 0.10f, 0.12f)], [0.45f]);

        // ---- 睨み打ち（Schielhau）: 屋根から剣を右肩の後ろへ倒し（0.28 秒）、腕を前へ長く伸ばしながら、手首を返した裏の刃で上から相手の右の肩・頭へ打ち下ろす。手は高く右に残る。 ----
        var schielhau = new Cut(
            ShortEdge(Planar(2, 4, VomTag(0.14f), K(0.28f, -0.22f, 0.40f, 0.14f, -0.3f, 0.9f, -0.3f), K(0.38f, -0.18f, 0.32f, 0.28f, -0.05f, 1f, 0.4f),
                K(0.44f, -0.14f, 0.28f, 0.46f, 0.40f, 0.35f, 0.95f), K(0.50f, -0.12f, 0.24f, 0.50f, 0.45f, -0.12f, 0.9f), K(0.68f, -0.10f, 0.20f, 0.50f, 0.4f, -0.15f, 0.9f))),
            [T(0.28f, -0.20f, -0.30f), T(0.46f, 0.35f, -0.10f), T(0.68f, 0.32f, -0.10f)],
            [H(0.28f, -0.15f), H(0.46f, 0.10f), H(0.68f, 0.10f)],
            [L(0.28f, 0f, -0.04f), L(0.46f, 0.08f, 0.22f), L(0.68f, 0.08f, 0.20f)], [0.47f]);

        return
        [
            One("oberhau", oberhau), One("zornhau", zornhau), One("scheitelhau", scheitelhau), One("zwerchhau", zwerchhau), One("zwerchhau-left", zwerchhauLeft),
            One("unterhau", unterhau), One("stich", stich), One("stich-low", stichLow), One("krumphau", krumphau), One("schielhau", schielhau),
        ];
    }
}
