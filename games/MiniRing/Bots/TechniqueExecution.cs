using System.Numerics;

namespace MiniRing.Bots;

/// <summary>選択済みの技を目標経路へ変換する。乱数・入力機器・物理状態の書き込みを持たない。</summary>
internal static class TechniqueExecution
{
    internal const float FullLoad = BotStyle.MaxTelegraph;
    // 既存ボットの値をそのまま移す。角度 [rad]、沈み・拳の引きは腕の長さ倍。
    // 標準の右ストレートは最大溜めから腰と胸の実測回転角の合計が約 70° になるように設定。
    private const float TwistReleaseSeconds = 0.015f;
    private const float LoadTwistRadians = 12f * MathF.PI / 180f;
    private const float ForwardTwistShare = 0.40f;
    private const float LoadDip = 0.08f;
    private static readonly Vector3 LoadCockRear = new(0f, -0.03f, -0.1f);
    private static readonly Vector3 LoadCockLead = new(0f, -0.01f, -0.05f);

    // tiredDrop: 疲れて構えを下げる量 [腕の長さ]（入力元の判断: 酸素を節約するため。体の強さではない。BotStyle.TiredGuardDrop × 酸素の負債）。
    /// <summary>構えを下げ始めるスタミナ（<see cref="FighterTuning.TiredKnee"/> と同じ 0.45: 体の動きが鈍り始める所）。</summary>
    internal const float TiredGuardKnee = 0.45f;

    /// <summary>疲れの度合い（0 = 元気 … 1 = 空）: 鈍り始め <see cref="TiredGuardKnee"/> から線形。元気な間は 0 で、構えは変わらない。</summary>
    internal static float Tiredness(float stamina) => Math.Clamp(1f - (stamina / TiredGuardKnee), 0f, 1f);

    internal static Vector3 Guard(Hand hand, Hand leadHand, float reach, Vector3 headLocal, float height, float width, float extension, float faintness, float tiredDrop = 0f)
    {
        var lead = hand == leadHand;
        var chin = headLocal.Y - (0.15f * reach);
        var low = -0.12f * reach;
        var y = low + ((chin - low) * height * (lead ? 0.85f : 1f)) - (0.35f * faintness * reach) - (tiredDrop * reach);
        return new Vector3(hand.LocalSide() * (lead ? 0.17f : 0.13f) * width * reach, y, (lead ? 0.52f : 0.36f) * extension * reach);
    }

    internal static Vector3 Punch(in PunchAction action, Hand hand, Hand lead, Vector3 guard, Vector3 aim, float reach)
    {
        var target = action.Spec.Evaluate(hand, action.Time, action.Duration, guard, aim, reach);
        if (action.Time < 0f && action.Loaded)
        {
            target += (hand == lead ? LoadCockLead : LoadCockRear) * (reach * Wound(action));
        }

        return target;
    }

    /// <summary>
    /// 肘の締め（<see cref="HandCommand.Tuck"/>）: 拳を出している手は 0（肘を逃がして腕を伸ばす）。構えの手はスタイルの締め（<see cref="BotStyle.ElbowTuck"/>）、
    /// 胴へ来る拳を守っている間は 1（脇を締めて肘と前腕で脇腹を覆う）。ボットと意図操作が共有する。
    /// </summary>
    internal static float Tuck(in PunchAction action, float guardTuck, bool guardingBody)
        => action.Active ? 0f : guardingBody ? 1f : Math.Clamp(guardTuck, 0f, 1f);

    /// <summary>肘打ちの片手の指令（経路は <see cref="ElbowSpec"/>。拳の技とは別の手の使い方で、ボットと意図操作が共有する）。</summary>
    internal static HandCommand Elbow(in ElbowSpec spec, Hand hand, float time, float duration, Vector3 guardHand, Vector3 aim, float reach)
        => spec.Command(hand, time, duration, guardHand, PunchPath.Strikable(aim, reach), reach); // 肘も背中側の点は打てない（拳と同じ寄せ方）

    internal static float Spring(in PunchAction action)
        => action.Active && action.Spec.Extend >= 1f && action.Time >= 0f && action.Time < action.Duration * PunchSpec.OutboundShare ? 1f : 0f;

    internal static float Envelope(in PunchAction action)
    {
        if (action.Time < 0f)
        {
            return 0f;
        }

        var u = Math.Clamp(action.Time / action.Duration, 0f, 1f);
        return action.Loaded ? MathF.Max(MathF.Sin(MathF.PI * u), u < 0.5f ? 0.5f : 0f) : MathF.Sin(MathF.PI * u);
    }

    internal static float Wound(in PunchAction action)
        => action.Loaded && action.Time < 0f ? Math.Clamp((action.Time + action.Load) / FullLoad, 0f, 1f) : 0f;

    internal static Vector3 HeadShift(in PunchAction action, Hand lead, float reach)
        => AttackShift(action, lead.LocalSide(), reach) + LoadShift(action, lead.LocalSide(), reach);

    internal static Vector3 AttackShift(in PunchAction action, float lead, float reach)
        => new Vector3(action.Spec.HeadShift.X * lead, action.Spec.HeadShift.Y, action.Spec.HeadShift.Z) * (reach * Envelope(action));

    internal static Vector3 LoadShift(in PunchAction action, float lead, float reach)
        => new Vector3(-0.5f * action.Spec.HeadShift.X * lead, -LoadDip, -0.5f * action.Spec.HeadShift.Z) * (reach * Wound(action));

    // 最大溜めの単独計測で、肩の前進と拳速を順に比較した値。
    internal const float PunchHandAdvanceSeconds = 0.020f;
    internal const float PunchGroundDrive = 1f;

    internal static PunchAction HandPhase(in PunchAction action) => Shift(action, PunchHandAdvanceSeconds);

    /// <summary>
    /// 拳の時計（体を先に動かす版、2026-12-08、ラボの見本 <c>docs/plans/LAB_BOXER_MOVES_PLAN.md</c>）。人のボクサーは、溜めの無い拳（連打の 2 発目以降・回避からの返し）でも
    /// 後ろ足の蹴り → 腰 → 胴 → 拳の順にピークが遅れる。拳の目標を <paramref name="bodyLead"/> 秒だけ遅らせて構えに置いたまま、その間に体の目標
    /// （踏み込みの蹴り <see cref="GroundDrive"/>・引き手 <see cref="HikiteShare"/>・頭のずれ）を先に動かす。拳の経路はその分を詰めた残りの時間で同じ形に走り、技の時間（次の拳までの間）は変えない。
    /// 溜めた拳は溜めの間に体が先に巻いてあるので、遅らせる量は溜めの割合だけ減る（全部溜めれば 0: 今までの拳の時計 <see cref="HandPhase(in PunchAction)"/> と同じ）。
    /// <paramref name="bodyLead"/> が 0 なら今までと同じ値（ビット単位）。
    /// </summary>
    internal static PunchAction HandPhase(in PunchAction action, float bodyLead) => BodyFirst(HandPhase(action), BodyLead(action, bodyLead));

    /// <summary>
    /// 拳の時計を <paramref name="lead"/> 秒遅らせ、残りの時間に経路を詰める（技の時間は同じ）。溜めの間（時刻が負）と 0 秒はそのまま。
    /// 遅らせている間は放つ直前（時刻 −0）に留める: 溜めた拳は引いたまま、溜めない拳は構えのまま待つ（負の時刻をそのまま渡すと、溜めた拳が溜めを巻き戻してから引き直した。レビュー指摘）。
    /// </summary>
    internal static PunchAction BodyFirst(in PunchAction handAction, float lead)
    {
        if (lead <= 0f || handAction.Time < 0f)
        {
            return handAction;
        }

        var remaining = MathF.Max(1e-3f, handAction.Duration - lead);
        var time = (handAction.Time - lead) * (handAction.Duration / remaining);
        return handAction with { Time = time < 0f ? -HoldBeforeRelease : time };
    }

    /// <summary>体を先に動かす間、拳の時計を留める放つ直前の時刻 [s]（溜めの引きの量は (時刻 + 溜め) で決まるので、溜めた量はほぼそのまま）。</summary>
    private const float HoldBeforeRelease = 1e-4f;

    /// <summary>体が拳より先に動く時間 [s]: スタイルの値 × 溜めていない割合（溜めた分は溜めの間に体が先に動いている）。</summary>
    internal static float BodyLead(in PunchAction action, float bodyLead)
        => MathF.Max(0f, bodyLead) * (1f - Math.Clamp(action.Load / FullLoad, 0f, 1f));

    /// <summary>
    /// 引き手の割合（0..1）: 拳を出す間、出していない方の手を、あごを守る構え（<see cref="ChinGuard"/>）へ引き寄せる度合い。体を先に動かす間と拳が着くまでに満ち、
    /// 打ち抜いて構えへ戻る間に抜ける。引き手は手の目標の前後の差を大きくして胴を打つ手の側へ先にひねる（<c>PunchMechanics.TorsoTwist</c>: 体が手の目標の差から回る）。
    /// 打ち抜かない拳（フェイント）は引かない。
    /// </summary>
    internal static float HikiteShare(in PunchAction action, float bodyLead)
    {
        if (!action.Active || action.Time < 0f || action.Spec.Extend < 1f)
        {
            return 0f;
        }

        var lead = BodyLead(action, bodyLead);
        var rise = lead + ((action.Duration - lead) * PunchSpec.ArrivalShare);
        var outbound = lead + ((action.Duration - lead) * PunchSpec.OutboundShare); // 拳の経路は lead の後の残りに詰めてあるので、戻り始めもそれに合わせる
        var up = PunchPath.MinimumJerk(action.Time / MathF.Max(1e-3f, rise));
        var down = PunchPath.MinimumJerk((action.Time - outbound) / MathF.Max(1e-3f, action.Duration - outbound));
        return up * (1f - down);
    }

    /// <summary>
    /// あごを守る構え: 後ろの手の構えの位置（あごの前）を、その手の側へ写した点。引き手の行き先（ラボの見本の「あごへ戻す手」）。後ろの手ではもとの構えそのもの。
    /// </summary>
    internal static Vector3 ChinGuard(Hand hand, Hand leadHand, float reach, Vector3 headLocal, float height, float width, float extension, float faintness, float tiredDrop = 0f)
    {
        var rear = leadHand == Hand.Left ? Hand.Right : Hand.Left;
        var g = Guard(rear, leadHand, reach, headLocal, height, width, extension, faintness, tiredDrop);
        return g with { X = hand.LocalSide() * MathF.Abs(g.X) };
    }

    /// <summary>引き手を掛けた、出していない手の目標（<paramref name="share"/> = スタイルの引き手 × <see cref="HikiteShare"/>）。0 なら構えのまま。</summary>
    internal static Vector3 Hikite(Vector3 guard, Vector3 chinGuard, float share)
        => share > 0f ? Vector3.Lerp(guard, chinGuard, Math.Clamp(share, 0f, 1f)) : guard;

    /// <summary>飛び込み・コントローラのステップで、脚のバネを放つ指令を出し続ける長さ [s]（<see cref="IntentTuning.StepPulseSeconds"/> の既定と同じ。体はバネを
    /// <see cref="FootworkTuning.StepPushTime"/> の時定数で放つので、これより長く出しても進みは変わらない）。</summary>
    public const float LungePulseSeconds = 0.1343f;

    /// <summary>
    /// 飛び込みで放つ脚のバネの割合（0..1、<see cref="FighterCommand.Step"/> の長さ）: 届く間合い <paramref name="distance"/> が拳の届く所 <paramref name="inside"/> から外へ出ている分を、
    /// 飛び込む幅 <paramref name="span"/> で割る。幅いっぱいなら全部を放ち、少し外なら少しだけ放つ（詰めすぎて胸がぶつからない）。どれだけ進むかは体のバネが決める。
    /// </summary>
    internal static float LungeShare(float distance, float inside, float span)
        => span > 1e-6f ? Math.Clamp((distance - inside) / span, 0f, 1f) : 0f;


    /// <summary>
    /// 構えのリズム（2026-12-08、ラボの見本 rhythm の場面）: 頭のずれ（体フレーム [m]）を、位相 <paramref name="phase"/> [rad] で
    /// 横へ <c>side·sin φ</c>・前後へ <c>frontBack·sin(φ − 2π·lag)</c> 揺らし、横・前後のずれが大きい所（重心が片足に乗る所）で
    /// <c>bob·n</c> だけ沈む（n = (x² + z²) / (side² + frontBack²)、0..1。片方の向きだけなら sin²: ラボの骨盤の沈み）。どれも腕の長さ単位で、
    /// <paramref name="scale"/>（危険度で大きくする倍率）を掛けて <see cref="BotStyle.MaxRhythm"/> で切る。横と前後を同じ大きさで楕円（lag 0.25）にすると n は一定（沈みは上下しない、円を描くだけ）。<paramref name="side"/>・<paramref name="frontBack"/>・<paramref name="bob"/> が 0 なら 0
    /// （頭のずれは体の軸の向きの目標: 体が追う。姿勢は書かない）。
    /// </summary>
    internal static Vector3 RhythmHead(float phase, float side, float frontBack, float bob, float lag, float reach, float scale = 1f)
    {
        // 危険度で大きくしても、振れ幅は上限（BotStyle.MaxRhythm: 頭が体の軸の外へ出て構えが崩れない範囲）まで。
        side = MathF.Min(side * scale, BotStyle.MaxRhythm);
        frontBack = MathF.Min(frontBack * scale, BotStyle.MaxRhythm);
        bob = MathF.Min(bob * scale, BotStyle.MaxRhythm);
        var amplitude2 = (side * side) + (frontBack * frontBack);
        if (amplitude2 <= 0f && bob <= 0f)
        {
            return Vector3.Zero;
        }

        var x = side * MathF.Sin(phase);
        var z = frontBack * MathF.Sin(phase - (2f * MathF.PI * lag));
        var n = amplitude2 > 0f ? ((x * x) + (z * z)) / amplitude2 : MathF.Sin(phase) * MathF.Sin(phase);
        return new Vector3(x, -bob * n, z) * reach;
    }

    /// <summary>リズムの位相を 1 ステップ進める（<paramref name="hz"/> × <paramref name="rate"/> [往復/s]。<paramref name="rate"/> は危険度で速める倍率）。2π で折り返す。</summary>
    internal static float RhythmAdvance(float phase, float hz, float rate, float dt)
    {
        var next = phase + (2f * MathF.PI * hz * rate * dt);
        return next >= 2f * MathF.PI ? next - (2f * MathF.PI) : next;
    }

    internal static PunchAction Shift(in PunchAction action, float seconds)
    {
        var loadShare = Math.Clamp(action.Load / FullLoad, 0f, 1f);
        var time = action.Time + (seconds * loadShare * (action.Time < 0f ? Wound(action) : 1f));
        return action with { Time = time };
    }

    /// <summary>
    /// 拳の打ち出しに合わせて脚のバネを前へ放つ指令（<see cref="FighterCommand.Step"/>、後ろ足の蹴り）: 打ち出しから 80 ms の山。強さは溜めの割合か、
    /// 溜めの無い拳の蹴りの割合 <paramref name="drive"/>（スタイルの値 <see cref="BotStyle.PunchDrive"/>、2026-12-08）の大きい方。蹴りで出せる量は
    /// 脚のバネの残り（体が決める）までで、続けて打てば弱くなる。打ち抜かない拳（フェイント）は溜めた分だけ蹴る。<paramref name="drive"/> が 0 なら今までと同じ。
    /// </summary>
    internal static Vector3 GroundDrive(in PunchAction action, Vector3 forward, float lead, float strength, float drive = 0f)
    {
        var share = MathF.Max(Math.Clamp(action.Load / FullLoad, 0f, 1f), action.Spec.Extend >= 1f ? Math.Clamp(drive, 0f, 1f) : 0f);
        if (!action.Active || share <= 0f)
        {
            return Vector3.Zero;
        }

        const float pushSeconds = 0.080f;
        var time = Shift(action, lead).Time;
        var phase = Math.Clamp(time / pushSeconds, 0f, 1f);
        return forward * (strength * share * 4f * phase * (1f - phase));
    }

    internal static float Twist(in PunchAction action, Hand hand)
    {
        if (!action.Active || !action.Loaded)
        {
            return 0f;
        }

        var load = MathF.Min(1f, action.Load / FullLoad);
        var release = Math.Clamp(action.Time / TwistReleaseSeconds, 0f, 1f);
        var blend = release * release * (3f - (2f * release));
        var forward = ForwardTwistShare * (1f - Math.Clamp((action.Time - TwistReleaseSeconds) / (action.Duration * 0.5f), 0f, 1f));
        var share = action.Time < 0f ? -Wound(action) : load * (-1f + ((1f + forward) * blend));
        return (hand == Hand.Right ? 1f : -1f) * LoadTwistRadians * share;
    }

    internal static Vector3 DefenseHead(DefenseMove m, float side, float progress)
    {
        if (!m.Sweep)
        {
            return new Vector3(side * m.HeadX, m.HeadY, m.HeadZ);
        }

        var t = Math.Clamp(progress, 0f, 1f);
        var x = side * (m.HeadX + ((m.EndX - m.HeadX) * t));
        return new Vector3(x, m.HeadY * MathF.Sin(MathF.PI * t), m.HeadZ);
    }

    /// <summary>パリーで手が外へ払う横の距離（腕の長さ倍）と、払い終える速さ（守りの進み具合の何倍で 1 になるか）。karatelab のパリーの表で調整する（拳は 8 m/s 前後で来るので（人形の単位で 5 m/s）、払う手が遅いと拳の軌道は曲がらない）。</summary>
    internal const float ParrySweepReach = 1.2f;
    internal const float ParrySweepRate = 4f;
    /// <summary>手を当てる所: 来る拳から相手の肩へ向けて腕のどこか（0 = 拳、1 = 肩）。拳の少し手前の前腕を横へ押すと、梃子で拳が大きく外へ動く。</summary>
    internal const float ParryArmFraction = 0.45f;

    /// <summary>拳の内側へ手を差し入れて外へ払う。相手への力は接触物理だけで伝える。</summary>
    internal static Vector3 ParryGlove(DefenseMove move, in FighterSense sense, float side, float progress)
    {
        var incoming = sense.Opponent(side > 0f ? Hand.Right : Hand.Left);
        var local = sense.Self.WorldToLocal(incoming.Position);
        var shoulder = sense.Self.WorldToLocal(side > 0f ? sense.OpponentBody.RightShoulder : sense.OpponentBody.LeftShoulder);
        var contact = sense.OpponentBody == default ? local : Vector3.Lerp(local, shoulder, ParryArmFraction);
        var sweep = Math.Clamp(progress * ParrySweepRate, 0f, 1f);
        return contact + new Vector3(side * ParrySweepReach * sense.ArmReach * (sweep - 0.25f), 0f, 0f);
    }

    internal static Vector3 DefenseGlove(DefenseMove m, PunchKind kind, float defenseSide, Hand hand, Vector3 headLocal, float stanceY, float reach, Vector3 current)
    {
        var anchor = headLocal with { Y = headLocal.Y + ((stanceY - headLocal.Y) * m.GloveAnchor) };
        var side = hand.LocalSide();
        var cover = kind == PunchKind.Body
            ? headLocal + (new Vector3(side * (m.GloveWidth + 0.07f), m.GloveHeight - m.BodyDrop, m.GloveForward * 0.8f) * reach)
            : kind == PunchKind.Hook && side == -defenseSide
                ? anchor + (new Vector3(side * m.TempleWidth, m.GloveHeight + 0.05f, m.GloveForward * 0.55f) * reach)
                : anchor + (new Vector3(side * m.GloveWidth, m.GloveHeight, m.GloveForward) * reach);
        return Vector3.Lerp(current, cover, m.HandsUp);
    }
}

/// <summary>片手の技の状態。進行・判断は操作元が持ち、経路評価は共有する。</summary>
internal readonly record struct PunchAction(Technique? Technique, PunchSpec Spec, float Time, float Duration, bool Counter,
    Vector3 AimOffset = default, Vector3 AimWorld = default, float Load = 0f, AimGoal Goal = AimGoal.Center)
{
    public bool Active => Duration > 0f && Time < Duration;
    public bool Loaded => Load > 0f;
}
