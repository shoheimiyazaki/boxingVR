using System.Numerics;
using static MiniRing.Motion.FlowForms;

namespace MiniRing.Motion;

public static partial class SwordForms
{
    // ── 刀以外の武器の流れる型（ロングソード・片手剣と盾・こん棒・バット）。出どころ: ラボ RagdollBalanceVGV 14ebe57
    //    games/MiniRing/Locomotion/Walker/Boxing/BoxingMoves.Weapons.cs（技の表の使い回し・構え）・BoxingMoves.Katana.cs の BladePlans（Stretch・Follow・Drive・つなぎの間 × Tempo）・
    //    BoxingMoves.ClubTwoHand.cs（バットの振り）・Weapons.cs の WeaponSpec（Tempo・FollowThrough・BodyDrive）。
    // ラボでは、ロングソード・剣と盾・こん棒・両手のこん棒は刀の技の表（KatanaFlowCuts）を武器ごとの倍率で回す。本体も同じ鍵の表を同じ倍率で回し、武器ごとの値（データ）だけを持つ。
    // 武器の寸法・質量は本体の物（Weapon.cs）のまま。ラボの武器（刀 1.05 m・ロングソード 1.25 m・片手剣 0.95 m・こん棒 0.85 m）と本体の武器は長さが違う（届きの測りは docs/arena/labweapons/）。

    /// <summary>
    /// 刀の技の表を回す武器ごとの値（ラボ <c>WeaponSpec</c>）。
    /// </summary>
    /// <param name="Tempo">技の時間の倍率（刀 = 1。全部の鍵の時刻とつなぎの間を伸ばす: ラボ <c>Stretch(…, 0, Tempo)</c>・<c>gap × Tempo</c>）。</param>
    /// <param name="FollowThrough">最後の斬りの振り抜きの割合（刀 = 1。ラボ <c>Follow</c>）。</param>
    /// <param name="BodyDrive">胴・腰・脚の動きの倍率（刀 = 1。ラボ <c>Drive</c>）。</param>
    /// <param name="Kirikaeshi">切り返し（左右の斜めの 3 連）を持つか（ラボ <c>Supports</c>: 刀だけ。重い・片手の武器は 1 つ目が的に届かなかった）。</param>
    /// <param name="SingleEdge">片刃か（ラボ 4b90eaa <c>WeaponSpec.SingleEdge</c>: 刀だけ。つなぐときに手を返して刃を返す: <see cref="FlowForms.Build"/>）。</param>
    internal sealed record LabBladeSpec(float Tempo, float FollowThrough, float BodyDrive, bool Kirikaeshi, bool SingleEdge = false);

    /// <summary>刀（ラボ <c>WeaponSpec.Katana</c>: 倍率は全部 1、切り返しあり、片刃）。</summary>
    internal static LabBladeSpec KatanaLab { get; } = new(1f, 1f, 1f, true, SingleEdge: true);

    /// <summary>ロングソード（ラボ <c>WeaponSpec.Longsword</c>: Tempo 1.45・FollowThrough 0.6。柄頭の重りで重心が手に近く、振り抜きが短い）。</summary>
    internal static LabBladeSpec LongswordLab { get; } = new(1.45f, 0.6f, 1f, false);

    /// <summary>
    /// 片手の刀（ラボ 2026-12-10 の片手持ち <c>KatateKatana</c>: Tempo 1.35。片手の剣と盾 1.3・片手のこん棒 1.5 の間の重さ。切り返しは両手の刀だけ。刃は片刃）。
    /// 走査で、Tempo 1.2〜1.6 は全部の斬りが両足で的に届いた。
    /// </summary>
    internal static LabBladeSpec KatanaOneHandLab { get; } = new(1.35f, 1f, 1f, false, SingleEdge: true);

    /// <summary>片手のロングソード（ラボ <c>KatateLongsword</c>: Tempo 2.0・振り抜き 0.6。柄頭の重りのぶん慣性が大きい。根拠: 刀に対する比 1.45 × 片手 1.35 ≒ 2.0）。</summary>
    internal static LabBladeSpec LongswordOneHandLab { get; } = new(2.0f, 0.6f, 1f, false);

    /// <summary>
    /// 持たない手（左）を腰の脇へ引いた位置（ラボ <c>FreeHandHip</c> (+0.24, −0.22, −0.02) m。構えの枠）。木刀の片手打ち・片手突きの「持たない手は腰へ引く」使い方で、
    /// 振る腕と反対側の釣り合いを取る。構えから斬りの終わりまで動かさない（ラボは振りかぶりまでに引き、残心の間に戻す。本体は終始腰）。向きの指令は出さない。
    /// </summary>
    internal static LeadGuard HipLead { get; } = new(new Vector3(0.24f, -0.22f, -0.02f), Vector3.Zero);

    /// <summary>片手の刀・ロングソードの構え（持つ手は刀の中段、持たない手は腰 <see cref="HipLead"/>）。</summary>
    public static MotionFrame OneHandFlowGuard { get; } = LabGuardFrame(0f, HipLead);

    /// <summary>二刀流の構え（右手の刀は中段、左手の短い刀は前へ出し、切っ先を相手の喉へ。刃は下）。選手の構え（<see cref="Bots.GuardStance"/>）はここから寄せる。</summary>
    public static MotionFrame TwoSwordGuard { get; } = OneHandFlowGuard with
    {
        Left = new Vector3(0.22f, -0.12f, 0.62f),
        LeftFacing = Direction(-0.25f, 0.45f),
        LeftEdge = EdgeFor(Direction(-0.25f, 0.45f), 0f),
    };

    /// <summary>片手の刀の流れる型: 刀の斬り 8（切り返しを除く）+ つないだ 8 を Tempo 1.35 で、右手だけで。近間の型（<see cref="KatanaCloseFlow"/>）は両手の刀だけ。</summary>
    public static IReadOnlyList<SwordMotion> KatanaOneHandFlow() => BladeFlow(KatanaOneHandLab, OneHandFlowGuard, 0f, HipLead);

    /// <summary>片手のロングソードの流れる型: 刀の斬り 8 + つないだ 8 を Tempo 2.0・振り抜き 0.6 で、右手だけで。リヒテナウアーの型は両手の剣だけ。</summary>
    public static IReadOnlyList<SwordMotion> LongswordOneHandFlow() => BladeFlow(LongswordOneHandLab, OneHandFlowGuard, 0f, HipLead);

    /// <summary>片手剣と盾（ラボ <c>WeaponSpec.SwordAndShield</c>: Tempo 1.3）。</summary>
    internal static LabBladeSpec SwordShieldLab { get; } = new(1.3f, 1f, 1f, false);

    /// <summary>片手のこん棒（ラボ <c>WeaponSpec.Club</c>: Tempo 1.5）。</summary>
    internal static LabBladeSpec ClubLab { get; } = new(1.5f, 1f, 1f, false);

    /// <summary>両手のこん棒 = 本体のバット（ラボ <c>WeaponSpec.ClubTwoHand</c>: Tempo 1.25・BodyDrive 1.3。体の回りで武器の慣性を使う）。</summary>
    internal static LabBladeSpec BatLab { get; } = new(1.25f, 1f, 1.3f, false);

    /// <summary>
    /// ラボの刀の中段の、持つ手（右）の握り [m]・軸・刃の向き（ラボの枠。ラボ <c>KatanaGuard</c>）。刀・ロングソード・剣と盾・こん棒・両手のこん棒も同じ。
    /// 呼ぶたびに新しい配列（書き換えられない）。式の本体にしてあるのは、別のファイルの静的な初期化（<see cref="KatanaFlowGuard"/>）から先に呼ばれても値があるため。
    /// </summary>
    private static float[] LabGuardHand => [-0.03f, -0.18f, 0.44f, 0f, 0.45f, 1f, 0f, -1f, 0f];

    /// <summary>剣と盾の前の手（盾）の構え（ラボ <c>ShieldGuard</c>: 拳は顔の前 (0.12, 0.05, 0.28) m、盾の軸は上・表は前 = 盾の X × Y）。</summary>
    internal static LeadGuard ShieldLead { get; } = new(new Vector3(0.12f, 0.05f, 0.28f), Vector3.UnitZ);

    /// <summary>こん棒の前の手（グローブの拳）の構え（ラボ <c>ClubGuard</c>: 腹の高さ・体の前 (0.14, −0.10, 0.18) m。盾が無いので向きの指令は出さない）。</summary>
    internal static LeadGuard ClubLead { get; } = new(new Vector3(0.14f, -0.10f, 0.18f), Vector3.Zero);

    /// <summary>ラボの中段の 1 フレーム（両手持ちは握りの間隔 <paramref name="spacing"/>、片手は前の手の構え <paramref name="lead"/>）。</summary>
    private static MotionFrame LabGuardFrame(float spacing, LeadGuard? lead = null) =>
        FlowForms.ToFrame(LabGuardHand, LabGuardLean, LabGuardTwist, 0f, 0f, 0f, spacing, true,
            lead is { } l ? [l.Fist.X, l.Fist.Y, l.Fist.Z, l.Facing.X, l.Facing.Y, l.Facing.Z] : null);

    /// <summary>
    /// 刀の技の表を武器の値 <paramref name="spec"/> で回した流れる型（ラボ <c>BladePlans</c>）: 斬りごとに振り抜き（最後の斬りだけ）→ 体の倍率 → 時間の倍率、つなぎの間 × Tempo。
    /// 名前は刀と同じ（<c>flow-men</c>…。型は武器ごとの一覧なので重ならない）。
    /// </summary>
    private static List<SwordMotion> BladeFlow(LabBladeSpec spec, MotionFrame guard, float spacing, LeadGuard? lead = null)
    {
        var b = KatanaFlowCuts;
        SwordMotion One(string name, params Cut[] cuts) => Combo(name, DefaultGap, cuts);
        SwordMotion Combo(string name, float gap, params Cut[] cuts) =>
            FlowForms.Build(FlowPrefix + name, guard,
                [.. cuts.Select((c, i) => Stretch(Drive(i == cuts.Length - 1 ? Follow(c, spec.FollowThrough) : c, spec.BodyDrive), 0f, spec.Tempo))],
                [.. cuts.Skip(1).Select(_ => gap * spec.Tempo)], spacing, lead: lead, singleEdge: spec.SingleEdge);
        var forms = new List<SwordMotion>
        {
            One("men", b.Men), One("kesa", b.Kesa), One("gyaku-kesa", b.GyakuKesa), One("do", b.Do), One("gyaku-do", b.GyakuDo),
            One("kote", b.Kote), One("tsuki", b.Tsuki), One("tsubame", b.Tsubame),
        };
        if (spec.Kirikaeshi)
        {
            forms.Add(One("kirikaeshi", b.Kirikaeshi));
        }

        forms.AddRange(
        [
            One("men-tsuki", b.Men, b.Tsuki),
            One("kesa-gyaku-kesa", b.Kesa, b.GyakuKesa),
            One("men-do", b.Men, b.Do),
            Combo("kote-men", 0.20f, b.Kote, b.Men),
            One("do-gyaku-do", b.Do, b.GyakuDo),
            Combo("men-do-tsuki", 0.25f, b.Men, b.Do, b.Tsuki),
            Combo("kesa-gyaku-kesa-men", 0.18f, b.Kesa, b.GyakuKesa, b.Men),
            One("tsuki-gyaku-kesa", b.Tsuki, b.GyakuKesa),
        ]);
        return forms;
    }

    /// <summary>ロングソードの構え（ラボの長剣の構えは刀の中段と同じ。握りの間隔は本体のロングソード）。</summary>
    public static MotionFrame LongswordFlowGuard { get; } = LabGuardFrame(LongswordSpacing);

    /// <summary>
    /// ロングソードの流れる型: 刀の斬り 8（切り返しを除く）+ つないだ 8 を、Tempo 1.45・振り抜き 0.6 で（ラボ <c>Longsword*</c>）、その後ろにリヒテナウアーの打ち 10
    /// （<c>flow-oberhau</c>…: SwordForms.LongswordLichtenauer.cs、ラボ 47ea1aa）。
    /// </summary>
    public static IReadOnlyList<SwordMotion> LongswordFlow() => [.. BladeFlow(LongswordLab, LongswordFlowGuard, LongswordSpacing), .. LongswordLichtenauerFlow()];

    /// <summary>片手剣と盾の構え（ラボ <c>ShieldGuard</c>: 剣は刀の中段、盾は顔の前で表を前へ）。</summary>
    public static MotionFrame SwordShieldFlowGuard { get; } = LabGuardFrame(0f, ShieldLead);

    /// <summary>
    /// 片手剣と盾の流れる型: 刀の斬り 8 + つないだ 8 を Tempo 1.3 で、右手だけで（ラボ <c>Sword*</c>）。盾（前の手）は構えのまま。
    /// ラボの盾の技（盾を上げる・盾で押し出す）と盾からのつなぎは入れていない（docs/plans/LAB_WEAPON_MOTIONS_PLAN.md §5）。
    /// </summary>
    public static IReadOnlyList<SwordMotion> SwordShieldFlow() => BladeFlow(SwordShieldLab, SwordShieldFlowGuard, 0f, ShieldLead);

    /// <summary>こん棒の構え（ラボ <c>ClubGuard</c>: こん棒は刀の中段、前の手（グローブ）は腹の高さ・体の前）。</summary>
    public static MotionFrame ClubFlowGuard { get; } = LabGuardFrame(0f, ClubLead);

    /// <summary>こん棒の流れる型: 刀の斬り 8 + つないだ 8 を Tempo 1.5 で、右手だけで（ラボ <c>Club*</c>）。</summary>
    public static IReadOnlyList<SwordMotion> ClubFlow() => BladeFlow(ClubLab, ClubFlowGuard, 0f, ClubLead);

    /// <summary>バットの構え（ラボの両手のこん棒の構え = 刀の中段。握りの間隔は本体のバット）。</summary>
    public static MotionFrame BatFlowGuard { get; } = LabGuardFrame(BatForms.Spacing);

    /// <summary>
    /// バットの流れる型（ラボの両手のこん棒 <c>ClubTwo*</c>）: 刀の斬り 8 + つないだ 8 を Tempo 1.25・体の倍率 1.3 で、と、野球のバットの振り 3
    /// （<c>flow-bat-swing</c> 胴の高さ・<c>flow-bat-swing-high</c> 高め・<c>flow-bat-swing-combo</c> 高め → 胴、間 0.30 × Tempo。ラボ <c>ClubBatSwing*</c>）。
    /// </summary>
    public static IReadOnlyList<SwordMotion> BatFlow()
    {
        var spec = BatLab;
        var guard = BatFlowGuard;
        var forms = BladeFlow(spec, guard, BatForms.Spacing);
        var (level, high) = BatSwingCuts();
        Cut Prep(Cut c) => Stretch(Drive(c, spec.BodyDrive), 0f, spec.Tempo);
        forms.Add(FlowForms.Build(FlowPrefix + "bat-swing", guard, [Prep(level)], [], BatForms.Spacing));
        forms.Add(FlowForms.Build(FlowPrefix + "bat-swing-high", guard, [Prep(high)], [], BatForms.Spacing));
        forms.Add(FlowForms.Build(FlowPrefix + "bat-swing-combo", guard, [Prep(high), Prep(level)], [0.30f * spec.Tempo], BatForms.Spacing));
        return forms;
    }

    /// <summary>
    /// バットの振りの斬り（ラボ 14ebe57 <c>BoxingMoves.ClubTwoHand.cs</c> の <c>BuildBatBook</c>、鍵の値はラボのまま）: 構え → 右肩の後ろへバットを立てて（0.26 秒）体を右へひねり（トップ 0.34 秒）、
    /// 腰 → 胸 → 手の順に回してバットを水平に右後ろ → 前（的 0.54 秒）→ 左後ろへ。高めは手を 0.14 m 上げ、軸を 0.30 上へ。
    /// </summary>
    private static (Cut Level, Cut High) BatSwingCuts()
    {
        Cut Bat(float height, float tilt) => new(
            Planar(3, 5, K(0.14f, -0.12f, 0.02f + height, 0.30f, -0.2f, 0.8f, 0.5f), K(0.26f, -0.22f, 0.12f + height, 0.14f, -0.45f, 0.85f, -0.2f), K(0.34f, -0.26f, 0.06f + height, 0.08f, -0.7f, 0.5f, -0.5f),
                K(0.42f, -0.26f, 0.0f + height, 0.12f, -0.95f, 0.05f, -0.30f), K(0.48f, -0.20f, 0.0f + height, 0.24f, -0.80f, 0.0f + (tilt * 0.5f), 0.60f), K(0.54f, -0.06f, 0.0f + height, 0.40f, 0f, 0.0f + tilt, 1f),
                K(0.60f, 0.10f, 0.0f + height, 0.36f, 0.8f, 0.0f + (tilt * 0.5f), 0.6f), K(0.72f, 0.20f, 0.06f + height, 0.20f, 0.95f, 0.15f, -0.2f)),
            [T(0.34f, 0.05f, -0.80f), T(0.54f, 0.12f, 0.35f), T(0.72f, 0.12f, 0.35f)],
            [H(0.34f, -0.40f), H(0.54f, 0.50f), H(0.72f, 0.50f)],
            [L(0.34f, 0.02f, -0.05f), L(0.54f, 0.06f, 0.14f), L(0.72f, 0.06f, 0.14f)], [0.54f]);
        return (Bat(0f, 0f), Bat(0.14f, 0.30f));
    }
}
