using System.Numerics;

namespace MiniRing;

/// <summary>
/// テレビ中継の試合の決まり（2026-11-12。秒は試合の時間 = 実物大の物理の時間）: 1 ラウンド <paramref name="RoundSeconds"/> 秒 × <paramref name="Rounds"/> ラウンド、ラウンドの間
/// <paramref name="BreakSeconds"/> 秒。休みの間、傷は生きている所からゆっくり戻り（<see cref="RegrowthSpeed"/>。どの団体も同じ人の体なので同じ速さ）、応急処置（包帯・添え木）を受ける。
/// K.O. で試合が終わり、最終ラウンドの終わりは判定（与えたダメージ）。団体によってダウンを数えない（<see cref="CountsDowns"/>）・判定しない（<see cref="JudgesDecision"/>）決まりもある。
/// </summary>
/// <param name="RoundSeconds">1 ラウンドの長さ [s]。</param>
/// <param name="Rounds">ラウンドの数。</param>
/// <param name="BreakSeconds">ラウンドの間の休み [s]。</param>
public sealed record MatchRules(float RoundSeconds = 50.35f, int Rounds = 5, float BreakSeconds = 16.78f)
{
    /// <summary>意識を失う頭部角速度の倍率。1 は体の標準値。</summary>
    public float ConcussionSpinScale { get; init; } = 1f;

    /// <summary>腕・脚の骨の曲げ破断応力の倍率。1 は材質の標準値。</summary>
    public float LimbBendStrengthScale { get; init; } = 1f;

    /// <summary>試合の長さの合計 [s]（始めの待ち時間・全ラウンドと休み。決着の後の <see cref="EndSeconds"/> は含まない）。</summary>
    public float TotalSeconds => IntroSeconds + (RoundSeconds * Rounds) + (BreakSeconds * Math.Max(0, Rounds - 1)) + (PointRules?.MaxResetSeconds(Rounds) ?? 0f);

    /// <summary>判定で引き分けとする、与えたダメージの差の割合（両者の平均に対して）。</summary>
    public float DrawShare { get; init; } = 0.05f;

    /// <summary>判定で引き分けとする、与えたダメージの差の下限（どちらもほとんど当てていないとき）。</summary>
    public float DrawMinimum { get; init; } = 1f;

    /// <summary>コーナーに着いたとみなす距離 [m]（それより近ければ歩かない）。</summary>
    public float CornerArrive { get; init; } = 0.08451f;

    /// <summary>コーナーの手前で歩みを緩め始める距離 [m]。</summary>
    public float CornerSlowDown { get; init; } = 0.2817f;

    /// <summary>コーナーへ歩く速さ（移動指令の大きさ 0..1。疲れた足取り）。</summary>
    public float RestWalk { get; init; } = 0.6f;

    /// <summary>休むときに拳を構えから下げる量（腕の長さ単位: 下へ・前へ）。</summary>
    public Vector3 RestGuardDrop { get; init; } = new(0f, -0.12f, 0.15f);

    /// <summary>
    /// 休みの間に皮膚のあざが半分に引く時間 [s]（見た目だけのルール。生理ではない）: 体の治る速さ（<see cref="RegrowthSpeed"/>）と同じ割合で遅くした値（2026-12-25 まで 33.6 秒）。
    /// 0 以下ならあざは引かない。ラウンド中は引かない。臓器の打撲（別の物）には触れない。
    /// </summary>
    public float BruiseHalfLifeSeconds { get; init; } = 420f;

    /// <summary>
    /// ダウンを数えるか。false なら動かないままの K.O.（<see cref="BoxingGame.StillKoSeconds"/>）も 10 カウント K.O. も無い（死とリングアウトは今のまま決着する）。
    /// 倒れた体の状態（<c>DownTime</c> など）そのものは体の状態として残る（数えないだけ）。既定は数える（WVC）。
    /// </summary>
    public bool CountsDowns { get; init; } = true;

    /// <summary>
    /// 最終ラウンドの終わりに判定するか。false なら判定せず、両者生還の引き分け（<c>"DRAW — BOTH SURVIVE"</c>、勝ち数は増やさない）。既定は判定する（WVC）。
    /// </summary>
    public bool JudgesDecision { get; init; } = true;

    /// <summary>
    /// 試合の始め（入場してから最初のゴングまで）の長さ [s]。この間、選手はその場で始めのエモート（観客に手を振る・準備運動…）をし、ラウンドの時計・打撃は動かない。
    /// 0 なら試合は最初の歩からゴング（従来）。ゲームの決まりの値で、物理ではない。
    /// </summary>
    public float IntroSeconds { get; init; }

    /// <summary>
    /// 試合の終わり（決着の後）に、立っている選手が終わりのエモート（勝者は喜ぶ・敗者は悔しがる・相手を称える）をする長さ [s]（計画を立てる長さ。決着の後の撮影の長さと合わせる）。
    /// 0 なら決着の後は今までどおりコーナーへ歩くだけ。倒れている選手は倒れたまま。
    /// </summary>
    public float EndSeconds { get; init; }

    /// <summary>
    /// 傷の前線の再生の速さ [m/s]（<see cref="Voxels.BoxerBody.Regrow"/>: 生きているセルに接する壊れたセルが、確率で元に戻る。1 回の抽選の確率は
    /// 速さ × 間隔 / セルの大きさ = 1 列の前線が進む速さ。実際の前線は横からも届くので、測るとこの約 2.2 倍で進む: <see cref="Vfc"/>）。
    /// 0 なら前線の再生をしない。
    /// 2026-12-25（ユーザーの指定「全団体で治る速度はゆっくりめに」）: 団体ごとに違う 2 つのモデル（予算で内側から治す・前線の再生）を前線の再生 1 つにし、どの団体も 0.1 mm/s
    /// （前の VFC の約 1/12）。治った量の測定は docs/VFC.md「再生」。
    /// </summary>
    public float RegrowthSpeed { get; init; } = 0.0001f;

    /// <summary>
    /// 休みの応急処置で、1 か所に包帯を巻く時間 [s]（0 なら巻かない）: 実物の約 18 秒を、番組の休みの縮め方（60 秒 → 16.78 秒）で縮めた値。番組の値で、物理ではない。
    /// </summary>
    public float BandageSeconds { get; init; } = 5.03f;

    /// <summary>休みの応急処置で、1 本の骨折に添え木を当てる時間 [s]（0 なら当てない）: 実物の約 40 秒を同じ割合で縮めた値。標準の休みで包帯 1 つと添え木 1 本まで。</summary>
    public float SplintSeconds { get; init; } = 11.19f;

    /// <summary>前線の再生の抽選の間隔 [s]（1 回の抽選で前線は 速さ × 間隔 だけ進む。間隔が短いほど滑らかに見え、計算は増える）。</summary>
    public float RegrowthTickSeconds { get; init; } = 0.4196f;

    /// <summary>
    /// ラウンド中に両者が倒れたまま、どちらも意識だけでは立てない（<see cref="Fighter.BodyLetsStand"/> が偽）とき、前線の再生が倍の速さになる時間 [s]
    /// （倍率 2^(続いた時間 / これ)。どちらかが立てる体に戻れば 0 から）。0 ならラウンド中は再生しない。番組として止まった場面を短くする、ゲームの決まり。
    /// </summary>
    public float StuckDoublingSeconds { get; init; }

    /// <summary>
    /// 休みの間に、試合の始めに持っていた武器を失った選手へ、同じ種類の新しい武器を手に支給するか（手が武器を保持できるときだけ。1 回の休みに 1 本まで）。
    /// </summary>
    public bool ResupplyWeapons { get; init; }

    /// <summary>
    /// 1 ラウンドに取られたダウンがこの数に届いたら、その場で TKO（<c>"TKO — 3 KNOCKDOWNS"</c>）。0 なら無い（既定、WVC）。IVF は 3（3 ノックダウン制）。
    /// ダウンを数える団体（<see cref="CountsDowns"/>）でだけ効く。数は審判がダウンを取った回数（<see cref="Fighter.IsKnockedDown"/> になった回数）で、ラウンドの始まりに 0 へ戻る。
    /// </summary>
    public int KnockdownLimit { get; init; }

    /// <summary>
    /// 倒れて意識を失ったまま（意識 <see cref="Fighter.Consciousness"/> が体の「意識を失った線」<see cref="FighterTuning.KnockoutConsciousness"/> を下回ったまま。
    /// 体の側の <see cref="Fighter.FaintTime"/> と同じ線）この秒数続いた選手の負け（0 なら無い、既定）。ダウンを数えない団体
    /// （<see cref="CountsDowns"/> が false）の決着: レフェリーはおらず、数えている間も打てる（止めない）。立てば・意識が線へ戻れば数え直す。
    /// 2026-12-17: 初めは「意識がちょうど 0」で数えたが、意識を失った体は 0 と 1% の間を行き来して数え直しになり、30 秒伏したままでも決着しなかった（中継 b2）。
    /// 意識を失った線は体の側がすでに持つ物理量（立ち直れない・張りが抜ける線）なので、それを使う。
    /// 数えるのはラウンド中だけ（休みの間は止まる。数はラウンドをまたいで持ち越す）。死は数えず、その場で決着。ルールの値（物理量ではない）。
    /// </summary>
    public float UnconsciousCountSeconds { get; init; }

    /// <summary>テレビ中継の標準: 50.35 秒 × 5 ラウンド、休み 16.78 秒（人形の単位の 30 秒・10 秒を実物大の時間へ ×√L）。</summary>
    public static MatchRules Tv { get; } = new();

    /// <summary>
    /// VFC（何でもありの団体、ユーザーの指定 2026-11-18）: 50.35 秒 × 5 ラウンド、休み 41.96 秒（人形の単位の 30 秒・25 秒 × √L）。ダウンは数えず（<see cref="CountsDowns"/> false）、
    /// 判定もしない（<see cref="JudgesDecision"/> false）。決着は死だけで、5 ラウンドを終えて両者が生きていれば両者生還の引き分け。
    /// 傷は休みの間に前線の再生で少しずつ戻る（速さは全団体共通）。
    /// ラウンド中に両者が倒れて意識だけでは立てないときも再生し、続くほど速くなる。休みの間に、失った武器を同じ種類で支給する。
    /// スタミナ・意識・打撲は今の生理の速さで戻る。
    /// 再生の速さの経緯（2026-11-18 に 0.84 mm/s、11-24 に 1.26 mm/s、12-25 に全団体で 0.1 mm/s）は docs/VFC.md「再生」。両者ダウンの倍率は 5.03 s で倍。
    /// </summary>
    public static MatchRules Vfc { get; } = new(50.35f, 5, 41.96f)
    {
        CountsDowns = false,
        JudgesDecision = false,
        StuckDoublingSeconds = 5.035f,
        ResupplyWeapons = true,
        UnconsciousCountSeconds = BoxingGame.CountSeconds, // 2026-12-17、ユーザーの指定: 意識を失って倒れたまま 10 カウント（レフェリー無し・数える間も打てる）で負け
    };

    /// <summary>
    /// 一本勝負の有効打の得点（1 回の当たりの <see cref="HitEvent.Damage"/>・<see cref="WeaponHitEvent.Damage"/>。拳・蹴り・武器で同じ物差し）。0 なら一本勝負でない（既定）。
    /// 値は審判の判定の線（物理量ではない）。<see cref="Ippon"/> の根拠を見よ。
    /// </summary>
    public float IpponDamage { get; init; }

    /// <summary>有効打突で一本を取り合う決まり（剣道の三本勝負。<see cref="BoxingGame.PointCalls"/>）。null なら無い（既定）。1 ラウンド目が本戦、2 ラウンド目からは延長（休みは挟まない）。</summary>
    public PointRules? PointRules { get; init; }

    /// <summary>試合場に立つ主審（物理の体・赤白の旗・声。撲刀）。null ならいない（既定。レフェリーは画面の外の決まりだけ）。</summary>
    public OfficialSpec? Official { get; init; }

    /// <summary>
    /// 相打ちの間 [s]: 先に有効打を取られた側の有効打がこの間に返れば相打ち。既定は人の最も速い反応（<see cref="Bots.BotStyle.MinReactionTime"/>）:
    /// 斬られてからそれより早く届いた太刀は、斬られる前に出ていた（斬られたことに反応して止めようがなかった）ので、同時とみなす。
    /// </summary>
    public float AiuchiSeconds { get; init; } = Bots.BotStyle.MinReactionTime;

    /// <summary>
    /// 一本勝負（剣の練習用の決まり、2026-12-19 ユーザーの指定「自分は有効打を受けず相手への有効打を 1 本取れたら勝ち。同じ間に両方受けたら相打ち」）:
    /// <paramref name="seconds"/> 秒の 1 ラウンド。先に有効打を 1 本取り、相打ちの間に返されなければ一本勝ち。時間内に有効打が無ければ引き分け。
    /// ダウンは数えず（倒れても一本でなければ続く）、判定もしない。
    /// <para>有効打の線 3.0: 刀どうしの試合（jin-b6 対 jin-f1-t2、種 707003、体 146）の当たり 113 回の得点を見ると、刃の触れ・小手の受け・脚への押し当ては 0〜2、
    /// 胴・頭・肩を斬った当たりは 3〜13 に分かれた。その間に線を引いた。</para>
    /// </summary>
    public static MatchRules Ippon(float seconds) => new(seconds, 1, 0f)
    {
        CountsDowns = false,
        JudgesDecision = false,
        IpponDamage = 3f,
    };
}
