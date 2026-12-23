using System.Numerics;
using MiniRing.Motion;

namespace MiniRing.Bots;

/// <summary>倒れた相手を攻める手足。</summary>
public enum GroundLimb
{
    Hand,
    Foot,

    /// <summary>かかと（かかとの制御で踏み下ろしを連打する: <see cref="HeelBarrage"/>）。</summary>
    Heel,
}

/// <summary>
/// 倒れた相手への攻めに使う道具（手に持った物の寸法）。<paramref name="Length"/> は握りから先の端まで（腕の長さ = 1）。素手・グローブ・
/// 手にはめた物は 0（拳そのものが先）。<paramref name="TwoHanded"/> なら左手は握りの下（<paramref name="Spacing"/>、腕の長さ = 1）。
/// </summary>
public readonly record struct GroundTool(float Length, bool TwoHanded = false, float Spacing = 0f)
{
    /// <summary>素手・グローブ・手にはめた物（拳が先）。</summary>
    public static GroundTool Fist => new(0f);

    public bool Armed => Length > 0f;
}

/// <summary>
/// 倒れた相手への攻め 1 つの経路の寸法（長さは腕の長さ = 1）。ほかの技（<see cref="PunchSpec"/>・<see cref="KickSpec"/>）と同じく、
/// 威力の倍率を持たない目標の経路: 構え → 振りかぶり（<see cref="Rise"/>・<see cref="Pull"/>）→ 相手の頭・胴の少し奥（<see cref="Overshoot"/>）→ 構え。
/// 威力は、打ち下ろす先（拳・武器・足）の速さと、後ろに乗る体の質量、体のバネ（<see cref="Dip"/> で沈む・<see cref="Spring"/>）から物理で出る。
/// </summary>
/// <param name="Name">名前（観戦・記録用）。</param>
/// <param name="Limb">使う手足。</param>
/// <param name="Duration">振りかぶって打って戻るまでの時間 [s]。</param>
/// <param name="Stand">倒れた相手の頭・胴の脇に立つ水平の距離。</param>
/// <param name="Reach">打つ先に手（足）が届く、肩（腰）から相手までの距離の上限。これより遠いと体を沈めて近づける。</param>
/// <param name="Rise">振りかぶりの手を、打つ手の位置より上へ上げる量。</param>
/// <param name="Pull">振りかぶりの手を、打つ手の位置より体の側へ引く量。</param>
/// <param name="WindElevation">振りかぶりの武器の向きの仰角 [rad]（π/2 を越えると後ろ上へ寝かせる）。</param>
/// <param name="StrikeElevation">打つときの武器の向きの仰角 [rad]（負が下）。</param>
/// <param name="Overshoot">相手の点より下へ突き抜ける量。</param>
/// <param name="Dip">振りかぶる間に体を持ち上げる量（沈みに対する割合。打つ間にそこから落とす: 体重を落として乗せる）。</param>
/// <param name="Lean">打つ間、頭を前（相手の側）へ出す量。</param>
/// <param name="Spring">打ち下ろす間に体の動き・バネを手へ移す割合（<see cref="HandCommand.Spring"/>）。</param>
/// <param name="MaxSink">この技で体を沈める上限 [腕の長さ]（null なら <see cref="GroundTuning.MaxSink"/>）。立ったまま打つ技は浅く: 倒れた相手の上へ崩れ落ちない。</param>
/// <param name="StanceLean">足の技で、頭を軸足（打たない側の足）の上へ寄せる量 [腕の長さ]。片脚を上げる前に体重を軸足へ移す（蹴りの <see cref="BotStyle.KickLeanSide"/> と同じ考え）。</param>
/// <param name="Through">相手の点より前（自分の向き）へ抜ける量 [腕の長さ]。0 なら真下へだけ抜ける（踏みつけ・打ち下ろし）。正なら後ろから前へ振り抜く（倒れた相手を蹴る）。</param>
/// <param name="AimFrom">狙う範囲の始め: 倒れた体の軸の上の位置（0 = 腰、1 = 両肩の真ん中、2 = 頭。間は直線）。範囲の中で水平にいちばん近い点を狙う。</param>
/// <param name="AimTo">狙う範囲の終わり（<paramref name="AimFrom"/> と同じ物差し）。首は 1.5 あたり（両肩の真ん中と頭の真ん中）。</param>
/// <param name="WindSide">振りかぶりの手を、打つ手の位置より横（体フレームの +X = 左）へずらす量 [腕の長さ]。負なら右（袈裟の振りかぶり・低い薙ぎの引き）。0 なら真上・真後ろから落とす。</param>
/// <param name="ThroughSide">打つ手の終わりを、相手の点より横へ抜ける量 [腕の長さ]。正なら左（右から左へ斜めに・水平に通り抜ける）。</param>
/// <param name="WindAzimuth">振りかぶりの武器の向きの方位角 [rad]（+ = 左）。</param>
/// <param name="StrikeAzimuth">打つときの武器の向きの方位角 [rad]。</param>
/// <param name="EdgeTravel">刃の向き（刃を向ける側）を、前（0）から手の進む向き（1）へ寄せる割合。横へ薙ぐ技は 1（刃を進む向きへ）、真下へ落とす技は 0。</param>
/// <param name="Then">この技の打ち終わりに、構えへ戻らず続けて出す技（つないだ技）。振りかぶりは前の技の終わりの手の位置から始める。</param>
/// <param name="Drop">踏みつけ（足の技）で、踏み下ろす間に軸足を折って腰（頭の目標）を落とす量 [腕の長さ]。落ちる体の運動量が踏む足を通って当たる（体の分。姿勢は書かない: 目標を下げ、体が重力と脚のバネで落ちる）。踏み下ろしの始まりから u² で落とし、踏み終えたら戻す。0 で落とさない。</param>
/// <param name="Form">ラボの鍵の表から取り込んだ流れる型の名前（<see cref="SwordForms.GroundFormNames"/>）。あれば経路は寸法（<see cref="Rise"/>・<see cref="Pull"/>…）でなく、この型の時間の関数（手・刃の向き・胴・腰の沈みの全部）をそのまま指令へ流す。寸法は立つ位置・沈みの目安・型が無い道具の代わりにだけ使う。</param>
public sealed record GroundMove(string Name, GroundLimb Limb, float Duration, float Stand, float Reach, float Rise, float Pull,
    float WindElevation, float StrikeElevation, float Overshoot, float Dip, float Lean, float Spring, float? MaxSink = null, float StanceLean = 0f,
    float Through = 0f, float AimFrom = 0f, float AimTo = 2f, float WindSide = 0f, float ThroughSide = 0f, float WindAzimuth = 0f, float StrikeAzimuth = 0f,
    float EdgeTravel = 0f, GroundMove? Then = null, string? Form = null, float Drop = 0f)
{
    /// <summary>この道具で出せる攻めの 2 系統: 振り下ろす系（<see cref="GroundTuning.Hammer"/> / <see cref="GroundTuning.Cut"/>）と突き下ろす系（<see cref="GroundTuning.PunchDown"/> / <see cref="GroundTuning.Thrust"/>）。棍棒は振り下ろす系だけ。</summary>
    public static (GroundMove Swing, GroundMove? Thrust) For(GroundTool tool, GroundTuning tuning, bool club = false)
        => !tool.Armed ? (tuning.Hammer, tuning.PunchDown) : club ? (tuning.Cut, null) : (tuning.Cut, tuning.Thrust);

    /// <summary>教科書（JSON）から来た経路を、動かせる範囲へ丸める（数でない値は既定へ。長さ 0 の技・負の沈みの上限で止まらない）。</summary>
    public GroundMove Validated(GroundMove fallback)
    {
        static float R(float v, float min, float max, float f) => Math.Clamp(float.IsFinite(v) ? v : f, min, max);
        return this with
        {
            Duration = R(Duration, 0.1678f, 5.035f, fallback.Duration),
            Stand = R(Stand, 0f, 2f, fallback.Stand),
            Reach = R(Reach, 0.3f, 2f, fallback.Reach),
            Rise = R(Rise, -1f, 2f, fallback.Rise),
            Pull = R(Pull, -1f, 1f, fallback.Pull),
            WindElevation = R(WindElevation, -MathF.PI, MathF.PI, fallback.WindElevation),
            StrikeElevation = R(StrikeElevation, -MathF.PI, MathF.PI, fallback.StrikeElevation),
            Overshoot = R(Overshoot, 0f, 1f, fallback.Overshoot),
            Dip = R(Dip, 0f, 1f, fallback.Dip),
            Lean = R(Lean, -1f, 1f, fallback.Lean),
            Spring = R(Spring, 0f, 1f, fallback.Spring),
            MaxSink = MaxSink is { } sink ? R(sink, 0f, 3f, fallback.MaxSink ?? 0f) : null,
            StanceLean = R(StanceLean, 0f, 1f, fallback.StanceLean),
            Through = R(Through, -0.5f, 1f, fallback.Through),
            AimFrom = R(MathF.Min(AimFrom, AimTo), 0f, 2f, fallback.AimFrom),
            AimTo = R(MathF.Max(AimFrom, AimTo), 0f, 2f, fallback.AimTo),
            WindSide = R(WindSide, -2f, 2f, fallback.WindSide),
            ThroughSide = R(ThroughSide, -1f, 1f, fallback.ThroughSide),
            WindAzimuth = R(WindAzimuth, -MathF.PI, MathF.PI, fallback.WindAzimuth),
            StrikeAzimuth = R(StrikeAzimuth, -MathF.PI, MathF.PI, fallback.StrikeAzimuth),
            EdgeTravel = R(EdgeTravel, 0f, 1f, fallback.EdgeTravel),
            Drop = R(Drop, 0f, 0.8f, fallback.Drop),
            Then = Then?.Validated(fallback),
        };
    }
}

/// <summary>
/// 倒れた相手への攻め（<see cref="GroundStrike"/>）の、体と経路の寸法（長さは腕の長さ = 1）。手で決めた値で、物理から導いた値ではない（CLAUDE.md §8）。
/// スタイルごとの好み（攻める気・溜め・振り下ろす系の割合・踏みつけ・合間）は <see cref="BotStyle"/> の <c>Ground*</c>。
/// </summary>
public sealed record GroundTuning
{
    public static GroundTuning Default { get; } = new();

    /// <summary>教科書（<see cref="BotStyle.Ground"/>）から来た値を丸める（技の経路は <see cref="GroundMove.Validated"/>、無い技は既定）。</summary>
    public GroundTuning Validated()
    {
        var d = Default;
        return this with
        {
            Hammer = (Hammer ?? d.Hammer).Validated(d.Hammer),
            PunchDown = (PunchDown ?? d.PunchDown).Validated(d.PunchDown),
            Stomp = (Stomp ?? d.Stomp).Validated(d.Stomp),
            Kick = (Kick ?? d.Kick).Validated(d.Kick),
            HeelStomp = (HeelStomp ?? d.HeelStomp).Validated(d.HeelStomp) with { Limb = GroundLimb.Heel },
            HeelBarrage = (HeelBarrage ?? d.HeelBarrage).Validated(),
            Cut = (Cut ?? d.Cut).Validated(d.Cut),
            Thrust = (Thrust ?? d.Thrust).Validated(d.Thrust),
            Kesa = (Kesa ?? d.Kesa).Validated(d.Kesa),
            GyakuKesa = (GyakuKesa ?? d.GyakuKesa).Validated(d.GyakuKesa),
            Sweep = (Sweep ?? d.Sweep).Validated(d.Sweep),
            Variety = Variety?.Where(kv => float.IsFinite(kv.Value) && kv.Value > 0f && VarietyNames.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value),
            VarietyShare = float.IsFinite(VarietyShare) ? Math.Clamp(VarietyShare, 0f, 1f) : 0f,
        };
    }

    /// <summary>ラボの流れる型（<see cref="GroundMove.Form"/>）の時間の倍率（ラボ <c>WeaponSpec.Tempo</c>: 刀 1・ロングソード 1.45・片手剣と盾 1.3・こん棒 1.5）。武器の重さに応じた体の追いつける速さで、大きいほどゆっくり。</summary>
    public float FormTempo { get; init; } = 1f;

    /// <summary>ラボの流れる型（<see cref="GroundMove.Form"/>）を使うか（false なら寸法の経路。比べるための切り替え）。</summary>
    public bool UseForms { get; init; } = true;

    /// <summary>ラボの型を流すとき、体が付いてくるのを待つ時計（<see cref="SwingPacing"/>）を使うか。刃先の速さが半分になる（斬り下ろし 27→14 m/s）ので既定は使わない。</summary>
    public bool FormPacing { get; init; }

    /// <summary>ラボの型を流すとき、刃の線を自分の頭・胴・脚から外へ傾ける通り道（<see cref="SelfClearance"/>）を使うか。ラボの体は自分に当たらないので、本番の体へ入れるには要る。</summary>
    public bool FormClearance { get; init; } = true;

    /// <summary>ラボの型を流すとき、攻めの沈み（<see cref="SinkRate"/> で床へ届くまで頭を下げる量）を足す割合。型の腰の沈み（鍵の <c>Drop</c>）と二重にならないよう、試して決める。</summary>
    public float FormSink { get; init; } = 1f;

    /// <summary>ラボの型の胴のひねりを指令にするときの可動域 [rad]（<see cref="FighterTuning.MaxTorsoTwistRadians"/> と同じ）。</summary>
    public float FormMaxTwist { get; init; } = 35f * MathF.PI / 180f;

    /// <summary>1 回の攻めの時間のうち、振りかぶりが占める割合（0..この値で構えから振りかぶりへ）。</summary>
    public float WindShare { get; init; } = 0.40f;

    /// <summary>踏みつけの軸足を折り始める時刻の、振りかぶりが終わる時刻（<see cref="WindShare"/>）より前の幅（1 回の攻めの時間の割合）。体は目標を下げてから落ち始めるまで遅れる（腰を支える力を抜いて重力と股・腹で落ちる）ので、足が当たるときに体が落ちている速さになるよう、足を上げきる前から折り始める。手で決めた値（CLAUDE.md §8）。</summary>
    public float DropLead { get; init; } = 0.15f;

    /// <summary>つないだ技（<see cref="GroundMove.Then"/>）へ移る時刻（1 回の攻めの時間の割合）。打つ区間の終わり（<see cref="StrikeShare"/>）の直後だと、打った刃を止めて振り上げ直すので、振り抜いて戻り始めた所で移る。</summary>
    public float ChainAt { get; init; } = 0.78f;

    /// <summary>振りかぶりの後、打つ（落とす）区間の終わり（この値まで。以降は構えへ戻す）。</summary>
    public float StrikeShare { get; init; } = 0.62f;

    /// <summary>沈みを動かす速さ [腕の長さ / s]（目標が届く所から外れた量に比例。手で決めた値。実物大の相似で 4 → 2.38）。</summary>
    public float SinkRate { get; init; } = 2.383f;

    /// <summary>沈みの上限 [腕の長さ]。これ以上は上体が倒れて腕が使えない（試して決めた）。</summary>
    public float MaxSink { get; init; } = 1.5f;

    /// <summary>1 歩あたりの沈みの更新に使う、届く所からの外れ [腕の長さ] の下限（戻す側）と上限（沈める側）。急に動かさないため。</summary>
    public float SinkStepDown { get; init; } = 0.5f;

    public float SinkStepUp { get; init; } = 0.6f;

    /// <summary>届く所から外れた量がこれ以下になったら、打ち始めてよい [腕の長さ]。</summary>
    public float ReadyGap { get; init; } = 0.15f;

    /// <summary>立つ所からの水平のずれがこれ以下なら、着いたとみなす [腕の長さ]。</summary>
    public float ReadyDistance { get; init; } = 0.50f;

    /// <summary>立つ所までのずれがこれ以下なら歩くのをやめる [腕の長さ]。</summary>
    public float ArriveTolerance { get; init; } = 0.08f;

    /// <summary>立つ所までの距離がこれより遠い間は全速で歩く [腕の長さ]（近づくほど遅く）。</summary>
    public float SlowDistance { get; init; } = 0.6f;

    /// <summary>立つ所へ近づくにつれて沈み始める幅 [腕の長さ]（<see cref="ReadyDistance"/> からこの幅で 0 → 1。遠い間は立ったまま歩く。深くしゃがんだままでは歩けない）。</summary>
    public float CrouchSpan { get; init; } = 0.35f;

    /// <summary>沈むとき頭を相手の側へ出す量（沈みの大きさ 1 のとき、腕の長さ倍）。上体を前へ傾けて、肩を倒れた相手の上へ運ぶ。</summary>
    public float ApproachLean { get; init; } = 0.2f;

    /// <summary>着いたのに沈みきれないとき、打つのを待つ上限 [s]。</summary>
    public float MaxWait { get; init; } = 1.343f;

    /// <summary>立つ所へ着いても届かないとき、届くまで待つ上限 [s]（過ぎたら、届く所まで寄って打ちに行く）。</summary>
    public float GiveUpSeconds { get; init; } = 1.678f;

    /// <summary>あきらめて寄って打ちに行く距離の上限 [腕の長さ]。</summary>
    public float GiveUpRange { get; init; } = 1.2f;

    /// <summary>打たないと決めたあと、次を決めるまでの間 [s]。</summary>
    public float RetryDelay { get; init; } = 0.4196f;

    /// <summary>手の目標を、肩から腕の長さのこの倍までに丸める（腕は伸びきっても越えられない）。</summary>
    public float ReachLimit { get; init; } = 0.98f;

    /// <summary>構えの武器の向き（方位角・仰角 [rad]）。剣の中段の構え（<see cref="MiniRing.Weapons.WeaponSwing.SwordGuard"/>）に合わせた値。</summary>
    public float GuardBladeAzimuth { get; init; } = 0.1f;

    public float GuardBladeElevation { get; init; } = 0.4f;

    /// <summary>踏み下ろしの、足を置く構えの位置（肩から横へ・下へ。歩く足の構えと同じ値）。</summary>
    public float FootRestSide { get; init; } = 0.2f;

    public float FootRestDrop { get; init; } = 1.4f;

    /// <summary>踏み下ろしの膝の向き（足を上げた位置から上へ・前へ）。蹴りの膝の向き（<see cref="KickSpec"/>）と同じ値。</summary>
    public float KneeUp { get; init; } = 0.2f;

    public float KneeForward { get; init; } = 0.15f;

    /// <summary>素手・グローブ・手にはめた物: 鉄槌（拳を高く上げて縦に打ち下ろす）。</summary>
    public GroundMove Hammer { get; init; } = new("hammer", GroundLimb.Hand, 0.8392f, 0.30f, 1.00f, 0.65f, 0.15f, 0f, 0f, 0.15f, 0.30f, 0.10f, 1f);

    /// <summary>
    /// 素手・グローブ・手にはめた物: 真下へ撃ち抜く突き（2026-11-17、ユーザーの指定）。立ったまま倒れた相手の脇に寄り、拳を狙いの真上へ上げ（引かない）、
    /// 体を持ち上げてから落としながら、狙いの奥まで真っすぐ突き抜ける。沈みは腕の 0.79 倍まで（倒れた相手の上へ崩れない）。値は groundlab の練習（40 候補、使わなかった種で 4 本の当たり 1→20・渡したエネルギー 2→67 J・攻め手の転倒 0。docs/arena/groundlab_practice.md）。
    /// </summary>
    public GroundMove PunchDown { get; init; } = new("punch-down", GroundLimb.Hand, 0.6546f, 0.07f, 0.88f, 0.52f, 0.21f, 0f, 0f, 0.60f, 0.27f, 0.41f, 1f, MaxSink: 0.79f);

    /// <summary>
    /// 踏みつけ（足裏で踏み下ろす、2026-11-17 に立ったまま踏む形へ）: 体重を軸足へ寄せながら膝を高く上げ、足裏を下へ向けたまま（足首の向きは立つときと同じ）
    /// 狙いの真上から真下へ踏み抜く。沈みはほとんど無し（立ったまま）。値は groundlab の練習（40 候補、使わなかった種で 4 本の渡したエネルギー 56→192 J・攻め手の転倒 0。docs/arena/groundlab_practice.md）。
    /// </summary>
    public GroundMove Stomp { get; init; } = new("stomp", GroundLimb.Foot, 1.208f, 0.23f, 1.70f, 1.15f, 0f, 0f, 0f, 0.06f, 0.09f, 0.43f, 1f, MaxSink: 0.03f, StanceLean: 0.17f, AimFrom: 1.5f, Drop: 0.8f);

    /// <summary>
    /// 倒れた相手を蹴る（2026-11-24、ユーザーの指定「蹴りや踏みつけを連続で」）: 体重を軸足へ寄せ、蹴る足を後ろへ引いてから（<see cref="GroundMove.Pull"/>）、
    /// 床に近い高さを前へ振り抜く（<see cref="GroundMove.Through"/>）。狙いは頭から首（踏みつけと同じ範囲）。始めの値は踏みつけの値から手で決め、練習で磨く。
    /// </summary>
    public GroundMove Kick { get; init; } = new("kick", GroundLimb.Foot, 0.80f, 0.45f, 1.70f, 0.20f, 0.70f, 0f, 0f, 0.02f, 0.05f, 0.10f, 1f, MaxSink: 0.03f, StanceLean: 0.17f,
        Through: 0.35f, AimFrom: 1.5f);

    /// <summary>
    /// かかとの踏み下ろしの連打（2026-11-24、ユーザーの指定）: 体重を軸足へ寄せ、かかとを狙い（頭・首）の真上へ上げて（<see cref="GroundMove.Rise"/>。
    /// 基準の体格で約 36 cm）、つま先を起こした足のかかとで踏み下ろすのを速く繰り返す。<see cref="GroundMove.Duration"/> は 1 回の時間、
    /// 回数・足の向きは <see cref="HeelBarrage"/>。値は 1 撃の威力を点にした練習（groundlab --moves heel --practice yes、40 候補。使わなかった種 301〜で
    /// 1 撃 132 → 564 J（最大の 1 発を除く平均）・当たり 27 → 26・攻め手の転倒 0。docs/arena/groundlab_heel_practice.md）。
    /// </summary>
    public GroundMove HeelStomp { get; init; } = new("heel-stomp", GroundLimb.Heel, 0.373f, 0.072f, 1.70f, 0.577f, 0f, 0f, 0f, 0.054f, 0f, 0.067f, 1f, MaxSink: 0.03f, StanceLean: 0.188f, AimFrom: 1.5f);

    /// <summary>かかとの踏み下ろしの連打の回数・足の向きなど（<see cref="HeelStomp"/> が 1 回の寸法）。</summary>
    public HeelBarrage HeelBarrage { get; init; } = HeelBarrage.Default;

    /// <summary>片手・両手で握った武器: 上段から振りかぶって斬り下ろす（刀・ロングソード・棍棒。握りの先が頭の後ろへ寝るまで振りかぶる）。</summary>
    public GroundMove Cut { get; init; } = new("cut", GroundLimb.Hand, 1.091f, 1.30f, 0.95f, 1.50f, 0f, 2.3f, -0.75f, 0.10f, 0.30f, 0.10f, 1f, Form: "uchi");

    /// <summary>
    /// 袈裟の打ち下ろし（2026-12-13、ラボ <c>BoxingMoves.KatanaGround</c> の <c>KesaOroshi</c>）: 右肩の上へ振りかぶり、右上から左下の床へ斜めに両断する。
    /// 斬り下ろし（<see cref="Cut"/>）の経路に、振りかぶりの横ずれ（<see cref="GroundMove.WindSide"/>）と抜け（<see cref="GroundMove.ThroughSide"/>）・刃の方位を足しただけ。
    /// 狙いの点が横へずれても、斜めの線が体を横切る（的の置き方に強い）。値は手で決めた始めの値。
    /// </summary>
    public GroundMove Kesa { get; init; } = new("kesa", GroundLimb.Hand, 1.091f, 1.30f, 0.95f, 1.00f, 0f, 1.5f, -0.75f, 0.12f, 0.15f, 0.05f, 1f,
        WindSide: -0.30f, ThroughSide: 0.12f, WindAzimuth: -0.25f, StrikeAzimuth: 0.25f, EdgeTravel: 0.4f, Form: "kesa");

    /// <summary>逆の袈裟（<see cref="Kesa"/> の鏡写し: 左肩の上から右下へ）。十字斬りの 2 つ目。</summary>
    public GroundMove GyakuKesa { get; init; } = new("gyaku-kesa", GroundLimb.Hand, 0.9f, 1.30f, 0.95f, 1.00f, 0f, 1.5f, -0.75f, 0.12f, 0.15f, 0.05f, 1f,
        WindSide: 0.30f, ThroughSide: -0.12f, WindAzimuth: 0.25f, StrikeAzimuth: -0.25f, EdgeTravel: 0.4f, Form: "gyaku-kesa");

    /// <summary>
    /// 低い薙ぎ払い（ラボの <c>Nagiharai</c>）: 武器を右の低い所へ引き、床すれすれを左へ水平に払う。倒れた体の長い向きを横切るので、前後のずれに強い。
    /// 振りかぶりは低く（<see cref="GroundMove.Rise"/> が小さい）、横へ大きく通る（<see cref="GroundMove.WindSide"/>・<see cref="GroundMove.ThroughSide"/>）。
    /// </summary>
    public GroundMove Sweep { get; init; } = new("sweep", GroundLimb.Hand, 0.85f, 1.30f, 0.95f, 0.30f, 0f, -0.2f, -0.6f, 0.25f, 0.30f, 0.25f, 1f,
        WindSide: -1.2f, ThroughSide: 0.45f, WindAzimuth: -0.5f, StrikeAzimuth: 0.5f, EdgeTravel: 1f);

    /// <summary>武器を握るときの、斬り下ろし・突き下ろしのほかの攻めの選ばれやすさ（名前 → 重み。<see cref="VarietyNames"/>）。null なら今まで通り斬り下ろしと突き下ろしだけ。</summary>
    public IReadOnlyDictionary<string, float>? Variety { get; init; }

    /// <summary>斬り下ろし・突き下ろしを選んだあと、<see cref="Variety"/> の中から選び直す割合（0 なら使わない）。</summary>
    public float VarietyShare { get; init; }

    /// <summary>選べる名前: 袈裟・薙ぎ・十字（袈裟 → 逆袈裟）・薙ぎ → 打ち下ろし。</summary>
    public static IReadOnlySet<string> VarietyNames { get; } = new HashSet<string> { "kesa", "sweep", "juji", "sweep-cut" };

    /// <summary>名前で引く（つないだ技はここで組む）。</summary>
    public GroundMove? Named(string name) => name switch
    {
        "kesa" => Kesa,
        "sweep" => Sweep,
        "juji" => Kesa with { Name = "juji", Then = GyakuKesa, Form = "juji" },
        "sweep-cut" => Sweep with { Name = "sweep-cut", Then = Cut },
        _ => null,
    };

    /// <summary>刀・ロングソード: 切っ先を相手へ向けて高く構え、真上から突き下ろす（とどめ）。</summary>
    public GroundMove Thrust { get; init; } = new("thrust-down", GroundLimb.Hand, 1.007f, 1.10f, 0.95f, 1.00f, 0f, -0.55f, -1.15f, 0.12f, 0.30f, 0.15f, 1f);
}

/// <summary>入力元から倒れた相手への攻めへの呼びかけ。</summary>
public enum GroundCall
{
    /// <summary>ボットが決める（立つ位置へ歩き、沈み、間合いに入ったら好みに応じて打つ）。</summary>
    Auto,

    /// <summary>打たない（プレイヤーの移動中）。</summary>
    Hold,

    /// <summary>振り下ろす系を今打つ（弱）。</summary>
    Swing,

    /// <summary>突き下ろす系を今打つ（強）。</summary>
    Thrust,

    /// <summary>踏み下ろしを今打つ（素手の強）。</summary>
    Stomp,
}

/// <summary>
/// 倒れた相手（<see cref="FighterSense.OpponentDowned"/>）を攻める技の実行（レフェリーなしの試合。<see cref="FighterSense.MayStrikeDowned"/>）。
/// 入力元の指令（<c>basis</c>）の上に重ねる: 相手の頭か胴の脇（<see cref="GroundMove.Stand"/>）へ歩き、目標が肩の届く所へ来るまで頭を沈めて前傾し
/// （<see cref="FighterCommand.HeadOffset"/>。腰を落とす・腰から前へ折るのは体の力学）、手（足）の目標を上から下へ打ち下ろす経路で動かす。
/// 姿勢は書き込まない。倍率・急所の分岐も無い。種類ごとの違いは <see cref="GroundMove"/> の寸法と道具の長さだけ。
/// </summary>
public sealed class GroundStrike
{
    private readonly GroundTuning _t;
    private readonly BotStyle _style;
    private readonly GroundTool _tool;
    private readonly bool _club;
    private readonly Random _random;
    private float _clock;
    private float _nextAt;
    private float _sink;
    private float _waited;
    private GroundMove? _plan;
    private GroundMove? _move;
    private float _time;
    private Hand _hand;
    private Hand _nextHand;
    private bool _armed;

    /// <summary>つないだ技の 2 つ目の振りかぶりの始め（前の技の終わりに指令した手の位置・刃の向き）。null なら構えから。</summary>
    private Vector3? _chainPos;
    private Vector3? _chainBlade;
    private Vector3 _lastPos;
    private Vector3 _lastBlade = Vector3.UnitZ;

    /// <summary>踏みつけの足（打ち始めた歩で決め、踏み終えるまで変えない。毎歩選び直すと左右がちらついて両足が床から離れた）。</summary>
    private Hand _foot;

    /// <summary>かかとの連打の、まだ踏む回数（0 = 連打の外。踏み替えると、残りを新しい足で上げ直して踏む）と、直前の歩の何回目か。</summary>
    private int _heelLeft;
    private int _heelStroke = -1;

    /// <summary>踏み替えの残り（0 = 踏み替えない）: 今の足を構えへ下ろし終えたら、反対の足でこの回数を踏む。</summary>
    private int _switchLeft;

    /// <summary>かかとの連打で足を踏み替えた回数（観戦・テスト用）。</summary>
    public int FootSwitches { get; private set; }

    /// <summary>今（直近に）踏んでいる足（足の技のとき）。</summary>
    public Hand CurrentFoot => _foot;

    public GroundStrike(BotStyle style, GroundTool tool, int seed, bool club = false, GroundTuning? tuning = null)
    {
        _t = tuning ?? GroundTuning.Default;
        _style = style ?? throw new ArgumentNullException(nameof(style));
        _tool = tool;
        _club = club;
        _random = new Random(seed);
        _nextHand = style.Lead == Hand.Left ? Hand.Right : Hand.Left;
    }

    /// <summary>
    /// この入力元が倒れた相手を攻める場面か（相手は倒れていて、レフェリーはいない）。自分も倒れている間は攻めない（倒れたまま打ち続けると、
    /// 沈める頭の指令で起き上がれず、床で両者がもつれた。2026-11-18 に見つけ、2026-11-24 に入れた）。
    /// </summary>
    public static bool Applies(in FighterSense sense) => !sense.OpponentAlive && sense.OpponentDowned && sense.MayStrikeDowned && !sense.SelfDowned;

    /// <summary>今打ち下ろしている最中か。</summary>
    public bool Striking => _move is not null;

    /// <summary>打ち始めた回数（観戦・テスト用）。</summary>
    public int Started { get; private set; }

    /// <summary>立つ所までの水平の距離（腕の長さ = 1）・打つ先が届く距離からの外れ・沈み（観戦・テスト用）。</summary>
    public float Distance { get; private set; }

    public float Gap { get; private set; }

    /// <summary>今（直近）打っている手（足の技のときは使わない）。</summary>
    public Hand CurrentHand => _hand;

    public float Sink { get; private set; }

    /// <summary>今の（直近の）攻めの名前。</summary>
    public string? CurrentName => (_move ?? _plan)?.Name;

    /// <summary>倒れた相手への攻めをやめる（相手が立ち直った。次に始めるときは構えから）。</summary>
    public void Cancel()
    {
        _move = null;
        _plan = null;
        _chainPos = null;
        _chainBlade = null;
        _heelLeft = 0;
        _switchLeft = 0;
        _sink = 0f;
        _waited = 0f;
    }

    /// <summary>
    /// <paramref name="basis"/>（入力元がいつもの技を考えて出した指令）に、倒れた相手への攻めを重ねる。<paramref name="steer"/> が true なら立つ位置へ歩く
    /// （ボット）、false なら移動は <paramref name="basis"/> のまま（プレイヤー）。<paramref name="load"/> は呼びかけで始めるときの溜め [s]。
    /// </summary>
    public FighterCommand Read(in FighterSense sense, in FighterCommand basis, float dt, GroundCall call = GroundCall.Auto, float load = 0f, bool steer = true)
    {
        _clock += dt;
        var reach = sense.ArmReach;
        var self = sense.Self;
        var tool = ToolOf(sense);
        if (_armed != tool.Armed)
        {
            Cancel();
            _armed = tool.Armed;
        }

        var catalog = GroundMove.For(tool, _t, _club);

        // 動いていなければ、どの攻めにするかを決める。
        if (_move is null)
        {
            _plan = call switch
            {
                GroundCall.Swing => catalog.Swing,
                GroundCall.Thrust => catalog.Thrust ?? catalog.Swing,
                GroundCall.Stomp => tool.Armed ? catalog.Thrust ?? catalog.Swing : _t.Stomp,
                GroundCall.Hold => null,
                _ => _plan ?? Choose(catalog, tool.Armed),
            };
        }

        var plan = _move ?? _plan;
        var aimW = Aim(sense, self.Origin, plan);
        var toAim = Flat(aimW - self.Origin);
        var face = toAim.LengthSquared() > 1e-8f ? Vector3.Normalize(toAim) : self.Forward;

        // 立つ所: 倒れた相手の体の軸の横（今いる側）。軸が決まらなければ今の向きの手前。
        var move = basis.MoveWorld;
        var distance = 0f;
        if (plan is not null)
        {
            var axis = Flat(sense.OpponentHead - sense.OpponentChest);
            var fromAim = -toAim;
            var side = axis.LengthSquared() > 1e-6f ? new Vector3(-axis.Z, 0f, axis.X) : fromAim;
            side = Vector3.Dot(side, fromAim) < 0f ? -side : side;
            side = side.LengthSquared() > 1e-8f ? Vector3.Normalize(side) : -face;
            var stand = Flat(aimW) + (side * (plan.Stand * reach));
            var delta = stand - Flat(self.Origin);
            distance = delta.Length();
            if (steer)
            {
                move = distance > _t.ArriveTolerance * reach ? delta / distance * Math.Clamp(distance / (_t.SlowDistance * reach), 0f, 1f) : Vector3.Zero;
            }
        }

        // 沈み: 立つ所に着いたとして、打つ手が肩から届く高さまで頭を下げる（肩が打つ点より高すぎる分。届いていれば戻す）。
        // 水平の距離は立つ所での値で見る（まだ歩いている間に深く沈みすぎないように）。
        var aimLocal = self.WorldToLocal(aimW);
        var gap = 0f;
        if (plan is not null)
        {
            var (_, bladeStrike, handStrike) = Strike(plan, tool, aimLocal, reach);
            gap = (handStrike.Length() / reach) - plan.Reach;
            var horizontalAtStand = MathF.Abs((plan.Stand * reach) - (bladeStrike.Z * tool.Length * reach));
            var vertical = MathF.Sqrt(MathF.Max(0f, MathF.Pow(plan.Reach * reach, 2f) - (horizontalAtStand * horizontalAtStand)));
            var sinkGap = (-handStrike.Y - vertical) / reach;
            // 立つ所へ近づくほど沈む（遠い間は立ったまま歩く。深くしゃがんだままでは歩けない）。戻すときはすぐ。
            var near = Math.Clamp(1f - (((distance / reach) - _t.ReadyDistance) / _t.CrouchSpan), 0f, 1f);
            _sink = Math.Clamp(_sink + (Math.Clamp(sinkGap, -_t.SinkStepDown, _t.SinkStepUp) * _t.SinkRate * dt * (sinkGap < 0f ? 1f : near)), 0f, MathF.Min(_t.MaxSink, plan.MaxSink ?? _t.MaxSink));
        }
        else
        {
            _sink = MathF.Max(0f, _sink - (_t.SinkRate * dt));
        }

        // 打ち始め: 着いて（水平）、沈みも届いたら、好みに応じて打つ。呼びかけは、押した時に始める（沈みきるまで振りかぶりで待つ）。
        Distance = distance / reach;
        Gap = gap;
        Sink = _sink;
        // 届きにくい（体を沈めきれない・足が倒れた体にさえぎられる）ときは、しばらく試したあと、近くにいれば届く所まで寄って打つ。
        var ready = plan is not null && ((distance <= _t.ReadyDistance * reach || !steer) && gap <= _t.ReadyGap
            || (_waited > _t.GiveUpSeconds && distance <= _t.GiveUpRange * reach));
        _waited = _move is null ? plan is not null && !ready ? _waited + dt : 0f : _waited;
        if (_move is null && plan is not null)
        {
            var called = call is GroundCall.Swing or GroundCall.Thrust or GroundCall.Stomp;
            var go = called || (ready && _clock >= _nextAt && call == GroundCall.Auto && _random.NextDouble() < _style.GroundDrive);
            if (go)
            {
                _move = plan;
                _time = -(called ? load : _style.GroundLoad);
                _hand = _nextHand;
                _nextHand = _hand == Hand.Left ? Hand.Right : Hand.Left;
                _foot = aimLocal.X >= 0f ? Hand.Left : Hand.Right; // 狙いに近い側の足で踏む
                Started++;
            }
            else if (call == GroundCall.Auto && ready && _clock >= _nextAt)
            {
                _nextAt = _clock + _t.RetryDelay; // 打たなかった: 少し待ってまた決める
            }
        }

        var result = basis with { MoveWorld = move, FaceDirection = face };
        if (_move is not { } m)
        {
            return result with { HeadOffset = basis.HeadOffset + new Vector3(0f, -_sink * reach, _t.ApproachLean * MathF.Min(_sink, 1f) * reach) };
        }

        if (m.Limb == GroundLimb.Heel)
        {
            return Heel(sense, m, result, basis, aimLocal, reach, dt);
        }

        if (_t.UseForms && m.Form is { } formName && tool.Armed && FormOf(formName, tool) is { } motion)
        {
            return FormStep(sense, m, motion, result, basis, tool, face, dt, reach);
        }

        // 打ち下ろしの途中: 打つ位置まで届かない間は、打ち始めの手前（振りかぶり）で待つ。
        var hold = _time >= m.Duration * _t.WindShare && gap > _t.ReadyGap && _waited < _t.MaxWait;
        if (hold)
        {
            _waited += dt;
        }
        else
        {
            _time += dt;
        }

        if (_time < m.Duration * _t.WindShare)
        {
            _waited = 0f; // 振りかぶりの間は待ちを数え直す（打つ位置の手前で待つ上限は、打ち始めの手前だけ）
        }

        if (m.Then is { } next && _time >= m.Duration * _t.ChainAt)
        {
            // つないだ技: 構えへ戻さず、今の手の位置・刃から次の技の振りかぶりへ。
            _chainPos = _lastPos;
            _chainBlade = _lastBlade;
            _move = next;
            _plan = next;
            _time = 0f;
            Started++;
            return result with { HeadOffset = basis.HeadOffset + new Vector3(0f, -_sink * reach, _t.ApproachLean * MathF.Min(_sink, 1f) * reach) };
        }

        if (_time >= m.Duration)
        {
            _chainPos = null;
            _chainBlade = null;
            _move = null;
            _plan = null;
            _nextAt = _clock + _style.GroundRest;
            _time = 0f;
            return result with { HeadOffset = basis.HeadOffset + new Vector3(0f, -_sink * reach, _t.ApproachLean * MathF.Min(_sink, 1f) * reach) };
        }

        var t = _time / m.Duration;
        var envelope = t < _t.WindShare ? Smooth(MathF.Max(0f, t) / _t.WindShare) : t < _t.StrikeShare ? 1f : 1f - Smooth((t - _t.StrikeShare) / (1f - _t.StrikeShare));
        // 体の上げ下げ: 振りかぶる間は沈みの一部（Dip）を戻して体を持ち上げ、打つ間にそこから落とす（体重が落ちる分が手に乗る。上げた分は体のバネに貯まる）。
        var lift = t < _t.WindShare ? Smooth(MathF.Max(0f, t) / _t.WindShare) : t < _t.StrikeShare ? 1f - Smooth((t - _t.WindShare) / (_t.StrikeShare - _t.WindShare)) : 0f;
        var lean = (m.Lean * envelope) + (_t.ApproachLean * MathF.Min(_sink, 1f));
        var head = basis.HeadOffset + new Vector3(0f, -_sink * (1f - (m.Dip * lift)) * reach, lean * reach);
        var spring = t >= _t.WindShare && t < _t.StrikeShare ? m.Spring : 0f;
        result = result with { HeadOffset = head };

        if (m.Limb == GroundLimb.Foot)
        {
            var side = _foot;
            var leg = Foot(m, side, t, aimLocal, reach);
            // 軸足を折って腰を落とす: 踏み下ろしの間は目標を下げたまま、踏み終えたら戻す。
            var fall = t < _t.WindShare ? Smooth(Math.Clamp((t - (_t.WindShare - _t.DropLead)) / MathF.Max(1e-3f, _t.DropLead), 0f, 1f))
                : t < _t.StrikeShare ? 1f // 足を振り下ろし始める所で腰の目標を下げ、体は重力と股・腹で落ちる（目標へ近づくほどブレーキが戻る）
                : 1f - Smooth((t - _t.StrikeShare) / (1f - _t.StrikeShare));
            result = result with { HeadOffset = result.HeadOffset + new Vector3(0f, -m.Drop * fall * reach, 0f) };
            // 体重を軸足（踏まない側）の上へ寄せる: 振りかぶる間に満ち、踏み終えて戻すときに抜ける。
            result = result with { HeadOffset = result.HeadOffset + new Vector3(-side.LocalSide() * m.StanceLean * envelope * reach, 0f, 0f) };
            return side == Hand.Left ? result with { LeftLeg = leg } : result with { RightLeg = leg };
        }

        var right = HandPath(m, tool, basis, t, aimLocal, reach);
        _lastPos = right.Position;
        _lastBlade = right.Blade;
        if (tool.Armed)
        {
            var hand = tool.TwoHanded ? Hand.Right : BoxingGame.WeaponHand;
            var held = new HandCommand(right.Position, false, spring, right.Orientation);
            if (tool.TwoHanded)
            {
                var left = new HandCommand(right.Position - (right.Blade * (tool.Spacing * reach)), false, spring);
                return hand == Hand.Right ? result with { Left = left, Right = held } : result with { Left = held, Right = left };
            }

            return hand == Hand.Right ? result with { Right = held } : result with { Left = held };
        }

        var fist = new HandCommand(right.Position, false, spring, Shape: basis.For(_hand).Shape);
        return _hand == Hand.Left ? result with { Left = fist } : result with { Right = fist };
    }

    private readonly Dictionary<(string Name, float Spacing, bool TwoHanded), SwordMotion?> _forms = [];

    /// <summary>ラボの鍵の表から作った流れる型（道具の握りの間隔・両手か片手かごとに 1 回だけ作る）。</summary>
    private SwordMotion? FormOf(string name, GroundTool tool)
    {
        var key = (name, tool.Spacing, tool.TwoHanded);
        if (!_forms.TryGetValue(key, out var motion))
        {
            var guard = SwordForms.GroundGuard(tool.Spacing, tool.TwoHanded);
            motion = SwordForms.GroundForm(name, guard, tool.Spacing, _t.FormTempo, 1f, tool.TwoHanded ? null : SwordForms.ClubLead);
            _forms[key] = motion;
        }

        return motion;
    }

    /// <summary>
    /// ラボの鍵の表（<see cref="SwordForms.GroundForm"/>）をそのまま指令へ流す 1 歩: 時刻 <c>_time</c> のフレームの手・刃の向き・頭（前傾と腰の沈み）・胴のひねりを
    /// <see cref="MotionImitation.ToCommand"/> で指令にする（FormSwordsman と同じ変換）。歩く速さの指令は立つ位置への歩きに任せる。
    /// 寸法の経路（<see cref="HandPath"/>）と違い、振りかぶりの高さ・胴・腰の時間変化は表の値のまま。
    /// </summary>
    private FighterCommand FormStep(in FighterSense sense, GroundMove m, SwordMotion motion, FighterCommand result, in FighterCommand basis, GroundTool tool, Vector3 face, float dt, float reach)
    {
        // 体が目標に付いてくるのを待つ（時計の進む割合。立っている相手への型と同じ SwingPacing: 遅れた刃が目標から外れて自分を通るのを避ける）。
        _time += dt * (_t.FormPacing && sense.SelfWeapon.Held && reach > 0f ? FormGate(sense, motion.Sample(MathF.Max(0f, _time)), reach) : 1f);
        var sinkHead = new Vector3(0f, -_sink * reach * _t.FormSink, 0f);
        if (_time >= motion.Duration)
        {
            _chainPos = null;
            _chainBlade = null;
            _move = null;
            _plan = null;
            _nextAt = _clock + _style.GroundRest;
            _time = 0f;
            return result with { HeadOffset = basis.HeadOffset + sinkHead };
        }

        var frame = motion.Sample(MathF.Max(0f, _time));
        if (_t.FormClearance)
        {
            // 刃の線が自分の頭・胴・脚から離れるよう、握りの回りで外へ傾ける（立っている相手への型と同じ SelfClearance。経路・手の位置は変えない）。
            frame = SelfClearance.Adopted.Keep(frame, tool.Length);
        }

        var cmd = MotionImitation.ToCommand(frame, sense, face, FlowForms.Rate, 1e6f, _t.FormMaxTwist);
        var spring = 0f;
        foreach (var strike in motion.Strikes ?? [])
        {
            if (_time >= strike - 0.25f && _time < strike + 0.05f)
            {
                spring = m.Spring;
            }
        }

        var main = cmd.Right with { Spring = spring };
        result = result with { HeadOffset = basis.HeadOffset + cmd.HeadOffset + sinkHead, TwistBias = cmd.TwistBias };
        if (tool.TwoHanded)
        {
            var other = cmd.Left with { Spring = spring };
            return result with { Left = other, Right = main };
        }

        return BoxingGame.WeaponHand == Hand.Right ? result with { Right = main } : result with { Left = main };
    }

    private static readonly SwingPacing FormPacing = new();

    private static float FormGate(in FighterSense sense, MotionFrame target, float reach)
    {
        var grip = sense.Self.WorldToLocal(sense.SelfWeapon.Grip) / reach;
        var blade = sense.Self.InverseRotate(sense.SelfWeapon.Blade);
        var angle = MathF.Acos(Math.Clamp(Vector3.Dot(blade, target.Blade), -1f, 1f));
        return FormPacing.Gate(Vector3.Distance(grip, target.Right), angle);
    }

    private GroundTool ToolOf(in FighterSense sense)
    {
        // 握った武器が折れて短くなっていれば、その長さで（武器を落としていれば拳で）。
        if (_tool.Armed && sense.SelfArmed == true && sense.SelfWeapon.Held && sense.ArmReach > 0f)
        {
            return _tool with { Length = sense.SelfWeapon.Reach / sense.ArmReach };
        }

        return sense.SelfArmed == true || !_tool.Armed ? _tool : GroundTool.Fist;
    }

    private GroundMove Choose((GroundMove Swing, GroundMove? Thrust) catalog, bool armed)
    {
        // 足の技（踏みつけ・蹴り）を好むスタイルは、好みの割合で足を使う（続けて踏んでよい: 2026-11-24 に「直前に踏んだら手の技を挟む」をやめた）。
        // 足の技のうち蹴りを選ぶ割合は GroundKick。
        if (!armed && _random.NextDouble() < _style.GroundStomp)
        {
            // 足の技のうち GroundKick の割合で蹴り、残りは GroundHeel の割合でかかとの踏み下ろしの連打、残りは足裏の踏みつけ。
            return _random.NextDouble() < _style.GroundKick ? _t.Kick : _random.NextDouble() < _style.GroundHeel ? _t.HeelStomp : _t.Stomp;
        }

        var basic = catalog.Thrust is null || _random.NextDouble() < _style.GroundCut ? catalog.Swing : catalog.Thrust;
        if (armed && _t.Variety is { Count: > 0 } variety && _random.NextDouble() < _t.VarietyShare)
        {
            // 重みで選ぶ（名前順に並べて、決定的に）。
            var total = variety.Values.Sum();
            var pick = _random.NextDouble() * total;
            foreach (var kv in variety.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            {
                pick -= kv.Value;
                if (pick <= 0f && _t.Named(kv.Key) is { } chosen)
                {
                    return chosen;
                }
            }
        }

        return basic;
    }

    /// <summary>
    /// 狙う点は、倒れた相手の体の軸（腰 → 両肩の真ん中 → 頭の折れ線）のうち、技の狙う範囲（<see cref="GroundMove.AimFrom"/>〜<see cref="GroundMove.AimTo"/>）で
    /// 水平にいちばん近い点。範囲は技の値（教科書・教育）で、急所がどこにあるかの狙い。技の種類では分けない。
    /// </summary>
    private static Vector3 Aim(in FighterSense sense, Vector3 from, GroundMove? move)
    {
        var head = sense.OpponentHead;
        var body = sense.OpponentBody;
        var pelvis = body == default ? sense.OpponentChest - (head - sense.OpponentChest) : body.Pelvis;
        var shoulders = body == default ? sense.OpponentChest : (body.LeftShoulder + body.RightShoulder) * 0.5f;
        var lower = AxisPoint(pelvis, shoulders, head, move?.AimFrom ?? 0f);
        var upper = AxisPoint(pelvis, shoulders, head, move?.AimTo ?? 2f);
        // 範囲が腰と肩、肩と頭をまたぐときは、両方の線分で近い方（折れ線の上の最寄りの点）。
        var mid = (move?.AimFrom ?? 0f) < 1f && (move?.AimTo ?? 2f) > 1f ? shoulders : (Vector3?)null;
        if (mid is { } m)
        {
            var a = Nearest(lower, m, from);
            var b = Nearest(m, upper, from);
            return Flat(a - from).LengthSquared() <= Flat(b - from).LengthSquared() ? a : b;
        }

        return Nearest(lower, upper, from);
    }

    /// <summary>折れ線（腰 = 0、両肩の真ん中 = 1、頭 = 2）の上の点。</summary>
    private static Vector3 AxisPoint(Vector3 pelvis, Vector3 shoulders, Vector3 head, float s)
        => s <= 1f ? Vector3.Lerp(pelvis, shoulders, Math.Clamp(s, 0f, 1f)) : Vector3.Lerp(shoulders, head, Math.Clamp(s - 1f, 0f, 1f));

    /// <summary>線分 a–b のうち、<paramref name="from"/> に水平でいちばん近い点。</summary>
    private static Vector3 Nearest(Vector3 a, Vector3 b, Vector3 from)
    {
        var axis = Flat(b - a);
        var length2 = axis.LengthSquared();
        var t = length2 > 1e-8f ? Math.Clamp(Vector3.Dot(Flat(from - a), axis) / length2, 0f, 1f) : 1f;
        return Vector3.Lerp(a, b, t);
    }

    private static Vector3 Flat(Vector3 v) => new(v.X, 0f, v.Z);

    private static float Smooth(float t) => t * t * (3f - (2f * t));

    /// <summary>打つ瞬間: 先が相手の点の少し奥（下）へ届く、手の位置と武器の向き。手の位置は先の位置から武器の長さだけ戻した所（届かなければ <c>handStrike</c> が肩から遠い）。</summary>
    private static (Vector3 Tip, Vector3 Blade, Vector3 Hand) Strike(GroundMove m, GroundTool tool, Vector3 aimLocal, float reach)
    {
        var tip = aimLocal + (new Vector3(m.ThroughSide, -m.Overshoot, m.Through) * reach);
        var blade = tool.Armed ? SwordForms.Direction(m.StrikeAzimuth, m.StrikeElevation) : Vector3.UnitZ;
        var hand = tool.Armed ? tip - (blade * (tool.Length * reach)) : tip;
        return (tip, blade, hand);
    }

    private (Vector3 Position, Quaternion? Orientation, Vector3 Blade) HandPath(GroundMove m, GroundTool tool, in FighterCommand basis, float t, Vector3 aimLocal, float reach)
    {
        var (_, bladeStrike, handStrike) = Strike(m, tool, aimLocal, reach);
        var handWind = handStrike + (new Vector3(m.WindSide, m.Rise, -m.Pull) * reach);
        var bladeWind = tool.Armed ? SwordForms.Direction(m.WindAzimuth, m.WindElevation) : Vector3.UnitZ;
        var guardPos = basis.For(tool.TwoHanded ? Hand.Right : tool.Armed ? BoxingGame.WeaponHand : Hand.Right).TargetLocal;
        var guardBlade = tool.Armed ? SwordForms.Direction(_t.GuardBladeAzimuth, _t.GuardBladeElevation) : Vector3.UnitZ;
        // つないだ技の 2 つ目は、前の技の終わりの手・刃から振りかぶる（構えへ戻らない）。
        var startPos = _chainPos ?? guardPos;
        var startBlade = _chainBlade ?? guardBlade;
        Vector3 pos;
        Vector3 blade;
        if (t < _t.WindShare)
        {
            var u = Smooth(MathF.Max(0f, t) / _t.WindShare);
            pos = Vector3.Lerp(startPos, handWind, u);
            blade = SwordForms.Slerp(startBlade, bladeWind, u);
        }
        else if (t < _t.StrikeShare)
        {
            var u = (t - _t.WindShare) / (_t.StrikeShare - _t.WindShare);
            var s = u * u; // 初めはゆっくり、最後に速く（振りかぶった先を落とす）
            pos = Vector3.Lerp(handWind, handStrike, s);
            blade = SwordForms.Slerp(bladeWind, bladeStrike, Smooth(u));
        }
        else
        {
            var u = Smooth((t - _t.StrikeShare) / (1f - _t.StrikeShare));
            pos = Vector3.Lerp(handStrike, guardPos, u);
            blade = SwordForms.Slerp(bladeStrike, guardBlade, u);
        }

        // 肩から腕の長さを越える所へは手が行かない: 届く内側へ丸める（体を沈めて前傾して近づける）。
        var limit = _t.ReachLimit * reach;
        if (pos.Length() > limit)
        {
            pos = Vector3.Normalize(pos) * limit;
        }

        Quaternion? orientation = null;
        if (tool.Armed)
        {
            // 刃を向ける側: 前（真下へ落とす技）から手の進む向き（横へ薙ぐ技）へ、EdgeTravel の割合で寄せる。
            var travel = handStrike - handWind;
            var reference = m.EdgeTravel > 0f && travel.LengthSquared() > 1e-8f ? Vector3.Normalize(Vector3.Lerp(Vector3.UnitZ, Vector3.Normalize(travel), m.EdgeTravel)) : Vector3.UnitZ;
            var edge = SwordMotion.Perpendicular(reference, blade);
            orientation = new MotionFrame(Vector3.Zero, Vector3.Zero, blade, edge, Vector3.Zero, 0f, Vector3.Zero).Orientation;
        }

        return (pos, orientation, blade);
    }

    /// <summary>
    /// かかとの踏み下ろしの連打（<see cref="HeelBarrage"/>）の 1 歩: 踏み続ける間は待たずに経路を進める（届く所までは寄ってから始める）。
    /// 体重を軸足（踏まない側）の上へ寄せ、頭を少し前（相手の側）へ出す。
    /// </summary>
    private FighterCommand Heel(in FighterSense sense, GroundMove m, FighterCommand result, in FighterCommand basis, Vector3 aimLocal, float reach, float dt)
    {
        if (_heelLeft <= 0)
        {
            // 連打の始め: 踏む足は狙いに近い側。ただし、その脚がもう片方より蓄えが十分減っていれば、元気な方で踏む。
            _heelLeft = _t.HeelBarrage.Count;
            _heelStroke = -1;
            _foot = _t.HeelBarrage.Fresher(sense, _foot);
        }

        var barrage = _t.HeelBarrage with { Count = _heelLeft };
        _time += dt;
        var stroke = barrage.Stroke(m, _time);
        if (stroke > 0 && stroke != _heelStroke && _switchLeft == 0 && barrage.Fresher(sense, _foot) != _foot)
        {
            // 踏む脚が疲れた（もう片方より蓄えが十分減った）: 足を上げきった所で踏むのをやめて構えへ下ろし（連打の終わりと同じく、下ろす間に
            // 軸足への寄せも戻す）、下ろし終えたら、残りを反対の足で上げ直して踏む（上げたまま反対の足を上げると、両足が床から離れて倒れた）。
            _switchLeft = _heelLeft - stroke;
            _heelLeft = stroke;
            barrage = barrage with { Count = _heelLeft };
            stroke = -1;
        }

        _heelStroke = stroke;
        var head = basis.HeadOffset + new Vector3(0f, -_sink * reach, _t.ApproachLean * MathF.Min(_sink, 1f) * reach);
        if (_time >= barrage.Length(m) && _switchLeft > 0)
        {
            _foot = _foot == Hand.Left ? Hand.Right : Hand.Left;
            FootSwitches++;
            _heelLeft = _switchLeft;
            _switchLeft = 0;
            _heelStroke = -1;
            barrage = barrage with { Count = _heelLeft };
            _time = 0f;
        }

        if (_time >= barrage.Length(m))
        {
            _move = null;
            _plan = null;
            _heelLeft = 0;
            _nextAt = _clock + _style.GroundRest;
            _time = 0f;
            return result with { HeadOffset = head };
        }

        var weight = barrage.Weight(m, _time);
        // 体重を軸足へ寄せ（StanceLean）、頭を前へ（Lean）。踏み下ろす間は腰を落として体重を乗せ、上げる間に戻す（Drop）。
        head += new Vector3(-_foot.LocalSide() * m.StanceLean * weight * reach, -barrage.Drop * barrage.DropAt(m, _time) * reach, m.Lean * weight * reach);
        var rest = new Vector3(_foot.LocalSide() * _t.FootRestSide * reach, -_t.FootRestDrop * reach, 0f);
        var leg = barrage.Leg(m, _time, aimLocal, rest, new Vector3(0f, _t.KneeUp, _t.KneeForward) * reach, reach);
        result = result with { HeadOffset = head };
        return _foot == Hand.Left ? result with { LeftLeg = leg } : result with { RightLeg = leg };
    }

    /// <summary>踏み下ろし: 足を相手の上へ上げ（振りかぶり）、真下へ踏み下ろし、引き戻す。足首の目標は体フレーム。</summary>
    private LegCommand Foot(GroundMove m, Hand side, float t, Vector3 aimLocal, float reach)
    {
        var rest = new Vector3(side.LocalSide() * _t.FootRestSide * reach, -_t.FootRestDrop * reach, 0f);
        var contact = aimLocal + (new Vector3(0f, -m.Overshoot, m.Through) * reach);
        var chamber = contact + (new Vector3(0f, m.Rise, -m.Pull) * reach);
        Vector3 target;
        if (t < _t.WindShare)
        {
            target = Vector3.Lerp(rest, chamber, Smooth(MathF.Max(0f, t) / _t.WindShare));
        }
        else if (t < _t.StrikeShare)
        {
            var u = (t - _t.WindShare) / (_t.StrikeShare - _t.WindShare);
            target = Vector3.Lerp(chamber, contact, u * u);
        }
        else
        {
            target = Vector3.Lerp(contact, rest, Smooth((t - _t.StrikeShare) / (1f - _t.StrikeShare)));
        }

        var knee = chamber + new Vector3(0f, _t.KneeUp * reach, _t.KneeForward * reach);
        return new LegCommand(target, knee, Quaternion.Identity);
    }
}

/// <summary>
/// 人が操るとき、弱・強ボタンを倒れた相手への攻めの呼びかけ（<see cref="GroundCall"/>）にする: 押している間は溜め、離して打つ。
/// 倒れた相手を攻める場面に入った時に押していたボタンは、いったん離すまで数えない（押し続けたまま入って、満タンの溜めで即打たないため）。
/// 攻める場面でない間は、溜めも押した状態の記憶も捨てる。
/// </summary>
public sealed class GroundTrigger
{
    private bool _lightArmed;
    private bool _heavyArmed;
    private bool _lightPrev;
    private bool _heavyPrev;
    private float _lightHeld;
    private float _heavyHeld;

    /// <summary>溜めの上限 [s]。</summary>
    public float FullLoadSeconds { get; init; } = BotStyle.MaxTelegraph;

    /// <summary>
    /// 意図操作へ渡す入力: 倒れた相手を攻める場面では弱・強を渡さない（意図操作が普通の技を始めて、その状態だけ進み、
    /// 相手が立ち上がった時に突然続きが出るのを防ぐ）。移動・回避はそのまま。
    /// </summary>
    public static FighterIntent ForIntent(FighterIntent input, bool ground) => ground ? input with { Light = false, Heavy = false } : input;

    /// <summary>1 歩ぶんの更新。<paramref name="heavyCall"/> は強を離したときの技（武器なら突き下ろし、素手なら踏み下ろし）。</summary>
    public GroundCall Update(bool ground, bool light, bool heavy, float dt, GroundCall heavyCall, out float load)
    {
        load = 0f;
        if (!ground)
        {
            (_lightArmed, _heavyArmed, _lightPrev, _heavyPrev, _lightHeld, _heavyHeld) = (false, false, false, false, 0f, 0f);
            return GroundCall.Hold;
        }

        // 離している間に、次の押下を数えられる状態になる。
        _lightArmed |= !light;
        _heavyArmed |= !heavy;
        var lightDown = light && _lightArmed;
        var heavyDown = heavy && _heavyArmed;
        _lightHeld = lightDown ? MathF.Min(FullLoadSeconds, _lightHeld + dt) : _lightHeld;
        _heavyHeld = heavyDown ? MathF.Min(FullLoadSeconds, _heavyHeld + dt) : _heavyHeld;
        var call = GroundCall.Hold;
        if (_heavyPrev && !heavyDown)
        {
            call = heavyCall;
            load = _heavyHeld;
        }
        else if (_lightPrev && !lightDown)
        {
            call = GroundCall.Swing;
            load = _lightHeld;
        }

        _lightPrev = lightDown;
        _heavyPrev = heavyDown;
        if (!lightDown)
        {
            _lightHeld = 0f;
        }

        if (!heavyDown)
        {
            _heavyHeld = 0f;
        }

        return call;
    }
}

/// <summary>
/// 倒れた相手を攻められる試合（レフェリーなし）で、いつものボットに、倒れた相手への攻め（<see cref="GroundStrike"/>）を足す入力元。
/// 相手が立っている・レフェリーがいる間は、中のボットの指令をそのまま返す（レフェリーありの試合の振る舞いは変わらない）。
/// </summary>
public sealed class GroundStriker : IFighterControl
{
    private readonly GroundStrike _ground;

    /// <param name="inner">いつものボット。倒れた相手を攻める間も毎歩読む（中の状態を進めるため）。</param>
    /// <param name="style">倒れた相手への好み（<see cref="BotStyle.GroundDrive"/> など）を持つスタイル。</param>
    /// <param name="tool">武器を握っているときの道具（握っていなければ <see cref="GroundTool.Fist"/>）。</param>
    /// <param name="seed">打つかどうか・どの技かを決める乱数の種。</param>
    /// <param name="club">道具が棍棒か（振り下ろす系だけを使う）。</param>
    public GroundStriker(IFighterControl inner, BotStyle style, GroundTool tool, int seed, bool club = false)
    {
        Inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _ground = new GroundStrike(style, tool, seed, club, style.Ground);
    }

    public IFighterControl Inner { get; }

    public GroundStrike Ground => _ground;

    /// <summary>直近に返した指令（観戦・テスト用）。</summary>
    public FighterCommand Last { get; private set; }

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        var basis = Inner.Read(sense, dt);
        if (!GroundStrike.Applies(sense) || Inner is BoxerBot { } bot && bot.ClawsGround(sense))
        {
            _ground.Cancel();
            return Last = basis;
        }

        return Last = _ground.Read(sense, basis, dt);
    }

    public void OnPunchLanded(Hand hand, float damage) => Inner.OnPunchLanded(hand, damage);

    public void CarryOver(IFighterControl previous) => Inner.CarryOver(previous is GroundStriker g ? g.Inner : previous);

    public void OnPunchTaken(in HitEvent hit) => Inner.OnPunchTaken(hit);
}
