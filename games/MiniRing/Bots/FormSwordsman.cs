using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Bots;

/// <summary>
/// 刀・ロングソード・棒を、その武器の型（<see cref="SwordForms"/>・<see cref="StaffForms"/> の手で作った型）で動かす組み立て（試合のボットも、デスクトップのプレイヤーの意図操作も
/// ここから技を取る。<c>CLAUDE.md</c> §1.5: 一つの組み方）。外部の動き（モーションキャプチャ）には頼らない。
/// 構え・間合い（物打ちが届く距離 <see cref="StrikeDrill.ReachOf"/>）・刃の長さ・握りの間隔・剣士のボット（<see cref="SwordsmanBot"/>。
/// 武器を落としたら拳 <see cref="DisarmedFallback.WithFists"/>）は Arena の <c>SwordLibraryLab.Bot</c> と同じ組み方。
/// </summary>
public static class FormSwordsman
{
    /// <summary>型で動かす武器か（刀・ロングソード・棒・バット。どれも両手持ち）。</summary>
    public static bool Handles(WeaponKind? weapon) => Weapon.HandlingOf(weapon) is WeaponKind.Katana or WeaponKind.Longsword or WeaponKind.Staff or WeaponKind.Jo or WeaponKind.Bat;

    /// <summary>
    /// 型で動かす武器か（両手持ちの <see cref="Handles"/> に、片手の剣 <see cref="WeaponKind.IronSword"/> とこん棒 <see cref="WeaponKind.WoodenClub"/> を足したもの。
    /// 片手の武器の左手は、型の前の手の経路を描く（剣と盾は盾、こん棒はグローブの拳: <see cref="SwordForms.SwordShieldFlow"/>・<see cref="SwordForms.ClubFlow"/>）。
    /// </summary>
    public static bool HasForms(WeaponKind? weapon) => Handles(weapon) || Weapon.HandlingOf(weapon) is WeaponKind.IronSword or WeaponKind.WoodenClub;

    // 刀の既定の型はラボの流れる型（2026-12-10、ユーザーの指示「本体のモーションは退避してラボを優先」）。本体の手作りの型（SwordForms.Katana / KatanaAdditional）は
    // 試合の既定から外れ、LegacyKatanaForms として残る（退避）。
    private static readonly Lazy<IReadOnlyList<SwordMotion>> KatanaForms = new(SwordForms.KatanaFlow);
    private static readonly Lazy<IReadOnlyList<SwordMotion>> LegacyKatana = new(SwordForms.Katana);

    /// <summary>退避した、本体の手作りの刀の型（<see cref="SwordForms.Katana"/>。試合の既定では使わない。ドリル・テストが名前で参照する）。</summary>
    public static IReadOnlyList<SwordMotion> LegacyKatanaForms => LegacyKatana.Value;

    // ロングソード・片手剣と盾・こん棒・バットの既定の型もラボの流れる型（同日、同じ指示）。本体の手作りの型は Legacy… として残る（退避。こん棒の今までの動きは ClubBot）。
    private static readonly Lazy<IReadOnlyList<SwordMotion>> LongswordFlowForms = new(SwordForms.LongswordFlow);
    private static readonly Lazy<IReadOnlyList<SwordMotion>> SwordShieldFlowForms = new(SwordForms.SwordShieldFlow);
    private static readonly Lazy<IReadOnlyList<SwordMotion>> ClubFlowForms = new(SwordForms.ClubFlow);
    private static readonly Lazy<IReadOnlyList<SwordMotion>> BatFlowForms = new(SwordForms.BatFlow);
    private static readonly Lazy<IReadOnlyList<SwordMotion>> LongswordForms = new(SwordForms.Longsword);

    /// <summary>退避した、本体の手作りのロングソードの型（<see cref="SwordForms.Longsword"/> の最初の「構えの型」を除いた打ち。試合の既定では使わない）。</summary>
    public static IReadOnlyList<SwordMotion> LegacyLongswordForms => [.. LongswordForms.Value.Skip(1)];

    /// <summary>退避した、本体の手作りのロングソードの構え（Vom Tag。<see cref="LegacyLongswordForms"/> の始まり）。</summary>
    public static MotionFrame LegacyLongswordGuard => LongswordForms.Value[0].Frames[0];

    /// <summary>退避した、本体の手作りの片手剣と盾の型（<see cref="SwordShieldForms.Forms"/>。構えは <see cref="SwordShieldForms.Guard"/>）。</summary>
    public static IReadOnlyList<SwordMotion> LegacySwordShieldForms => SwordShieldForms.Forms();

    /// <summary>退避した、本体の手作りのバットの型（<see cref="BatForms.Forms"/>。構えは <see cref="BatForms.Guard"/>）。</summary>
    public static IReadOnlyList<SwordMotion> LegacyBatForms => BatForms.Forms();

    /// <summary>
    /// 打ちの型の一覧。刀は <see cref="SwordForms.KatanaFlow"/>（ラボの流れる型: 斬り 9 + つないだ 8。名前は <c>flow-men</c>・<c>flow-kesa</c>…）、
    /// ロングソード・片手剣と盾・こん棒・バットもラボの流れる型（刀の技の表を武器ごとの倍率で回したもの: <see cref="SwordForms.LongswordFlow"/>・<see cref="SwordForms.SwordShieldFlow"/>・
    /// <see cref="SwordForms.ClubFlow"/>・<see cref="SwordForms.BatFlow"/>。名前は刀と同じ <c>flow-…</c>、バットは振り <c>flow-bat-swing…</c> を足す）。
    /// </summary>
    public static IReadOnlyList<SwordMotion> Forms(WeaponKind weapon, bool oneHanded = false) => oneHanded ? OneHandForms(weapon) : Weapon.HandlingOf(weapon) switch
    {
        WeaponKind.Katana => KatanaForms.Value,
        WeaponKind.Longsword => LongswordFlowForms.Value,
        WeaponKind.Staff => StaffForms.BoForms(), // 六尺棒とファイルの長柄（薙刀・槍・鉄棒など）は左手前・右手が後ろの端
        WeaponKind.Jo => StaffForms.Forms(), // 杖は今は右手前の六尺棒の型（杖道の型は未作成。VR の記録から作る: docs/VR_MOTION.md）
        WeaponKind.IronSword => SwordShieldFlowForms.Value,
        WeaponKind.WoodenClub => ClubFlowForms.Value,
        WeaponKind.Bat => BatFlowForms.Value,
        _ => throw new ArgumentOutOfRangeException(nameof(weapon), weapon, "刀・ロングソード・棒・片手剣・こん棒・バットだけ。"),
    };

    /// <summary>
    /// 技の重み（<see cref="WeaponStyle.TechniqueWeights"/>）の鍵が、その武器の型の名前にあるか確かめる（綴りの誤りを黙って無視しない）。
    /// <paramref name="weights"/> が null か、武器が型で動かない（こんぼう）なら何もしない。
    /// </summary>
    public static void CheckTechniqueNames(WeaponKind? weapon, IReadOnlyDictionary<string, float>? weights, IReadOnlyDictionary<string, MoveFile>? flows = null)
    {
        if (weights is null || !HasForms(weapon))
        {
            return;
        }

        var names = FormNames(weapon!.Value, flows);
        foreach (var key in weights.Keys.Where(k => !names.Contains(k)))
        {
            throw new ArgumentOutOfRangeException(nameof(weights), key, $"技 '{key}' は {weapon} の型にありません（{string.Join(", ", names)}）。");
        }
    }

    private static readonly Lazy<IReadOnlyList<SwordMotion>> KatanaOneHand = new(SwordForms.KatanaOneHandFlow);
    private static readonly Lazy<IReadOnlyList<SwordMotion>> LongswordOneHand = new(SwordForms.LongswordOneHandFlow);

    /// <summary>刀・ロングソードを右手だけで握って振る型（持たない手は腰: <see cref="SwordForms.HipLead"/>。刀 Tempo 1.35・ロングソード 2.0）。</summary>
    public static bool CanOneHand(WeaponKind? weapon) => Weapon.HandlingOf(weapon) is WeaponKind.Katana or WeaponKind.Longsword;

    private static IReadOnlyList<SwordMotion> OneHandForms(WeaponKind weapon) => Weapon.HandlingOf(weapon) switch
    {
        WeaponKind.Katana => KatanaOneHand.Value,
        WeaponKind.Longsword => LongswordOneHand.Value,
        _ => throw new ArgumentOutOfRangeException(nameof(weapon), weapon, "片手で振る型は刀・ロングソードだけ。"),
    };

    /// <summary>構え（技を出していない間のフレーム）。ラボの流れる型の武器はラボの中段（速さ 0 の純粋な構え。型の最初のフレームは寄せの微分が付く）、棒は棒の型の構え。</summary>
    public static MotionFrame Guard(WeaponKind weapon, bool oneHanded = false) => oneHanded && CanOneHand(weapon) ? SwordForms.OneHandFlowGuard : Weapon.HandlingOf(weapon) switch
    {
        WeaponKind.Katana => SwordForms.KatanaFlowGuard,
        WeaponKind.Longsword => SwordForms.LongswordFlowGuard,
        WeaponKind.Staff => StaffForms.BoGuard(),
        WeaponKind.Jo => StaffForms.Guard(),
        WeaponKind.IronSword => SwordForms.SwordShieldFlowGuard,
        WeaponKind.WoodenClub => SwordForms.ClubFlowGuard,
        WeaponKind.Bat => SwordForms.BatFlowGuard,
        _ => throw new ArgumentOutOfRangeException(nameof(weapon), weapon, "刀・ロングソード・棒・片手剣・こん棒・バットだけ。"),
    };

    /// <summary>両手の間隔 [腕の長さ]。</summary>
    public static float Spacing(WeaponKind weapon, bool oneHanded = false) => oneHanded && CanOneHand(weapon) ? 0f : Weapon.HandlingOf(weapon) switch
    {
        WeaponKind.Longsword => SwordForms.LongswordSpacing,
        WeaponKind.Staff => StaffForms.BoSpacing, // 負: 左手が右手より前
        WeaponKind.Jo => StaffForms.Spacing,
        WeaponKind.Bat => BatForms.Spacing,
        WeaponKind.IronSword or WeaponKind.WoodenClub => 0f, // 片手: 左手は武器の握りでなく前の手の位置（型のキーの Left: 盾・グローブの拳）
        _ => SwordForms.KatanaSpacing,
    };

    /// <summary>剣の握り（右手）から先までの長さ [腕の長さ]（受けるとき、剣のどこで受けるか）。</summary>
    public static float BladeLength(WeaponKind weapon, float armReach) => (Weapon.TipOf(weapon).X - Weapon.GripOf(weapon).X) / armReach;

    /// <summary>右手から後ろの端までの長さ [腕の長さ]（両端を使う武器の受けで、体から離す線を後ろの端まで見る）。端が 1 つの武器は null。</summary>
    public static float? RearLength(WeaponKind weapon, float armReach) =>
        Weapon.IsRod(Weapon.HandlingOf(weapon)) && Weapon.StrikeEndsX(weapon) is { Count: > 1 } ends ? (Weapon.GripOf(weapon).X - ends.Min()) / armReach : null;

    /// <summary>これより間合いが短い型は残さない [m]（打ち込まずその場で振る型は、剣士同士の間合いの技ではない。Arena の <c>SwordLibraryLab.MinReach</c> と同じ）。</summary>
    public const float MinReach = 0.930f;

    /// <summary>
    /// 型から作った技: 間合いは、その型の動きの中で物打ちが届く距離（<see cref="StrikeDrill.ReachOf"/>）。<see cref="MinReach"/> より短い型は除く。
    /// </summary>
    public static IReadOnlyList<MotionTechnique> Techniques(WeaponKind weapon, float armReach) => Techniques(weapon, armReach, MinReach);

    /// <summary><see cref="Techniques(WeaponKind, float)"/> の、間合いの下限 <paramref name="minReach"/> [m] を選べる版（武器の教科書の <see cref="WeaponStyle.MinReach"/>）。</summary>
    public static IReadOnlyList<MotionTechnique> Techniques(WeaponKind weapon, float armReach, float minReach) => Techniques(weapon, armReach, minReach, null);

    /// <summary>
    /// <see cref="Techniques(WeaponKind, float, float)"/> に、型ごとの経路の差分 <paramref name="tunes"/>（<see cref="WeaponStyle.Forms"/>）を掛けた版。
    /// 間合いは差分を掛けた後の型の動きから出し（<see cref="StrikeDrill.ReachOf"/>）、<see cref="FormTune.Reach"/> を足す（体が実際に物打ちを届かせる距離へ寄せる）。
    /// <paramref name="minReach"/> で除くのは型の形の間合い（<see cref="MotionTechnique.FormRange"/>）が短い技。null か空なら教科書のまま。
    /// </summary>
    public static IReadOnlyList<MotionTechnique> Techniques(WeaponKind weapon, float armReach, float minReach, IReadOnlyDictionary<string, FormTune>? tunes, bool oneHanded = false, IReadOnlyDictionary<string, MoveFile>? flows = null, MotionFrame? stance = null) =>
    [
        .. ResolvedForms(weapon, flows, oneHanded, stance).Select(f => (Form: f, Tune: tunes?.GetValueOrDefault(f.Name) ?? FormTune.Identity))
            .Select(x => new MotionTechnique(x.Form.Name, weapon, x.Tune.Apply(x.Form), 1.408f, Skill: SwordFormSkills.For(weapon, x.Form.Name)))
            .Select(t =>
            {
                var reach = StrikeDrill.ReachOf(t, armReach);
                return t with { Range = reach + (tunes?.GetValueOrDefault(t.Name)?.Reach ?? 0f), FormRange = reach, HeadFollow = tunes?.GetValueOrDefault(t.Name)?.Follow ?? 0f, BladeSeek = tunes?.GetValueOrDefault(t.Name)?.Seek ?? 0f };
            })
            .Where(t => t.KindRange >= minReach), // 内側の技かは型の形で分ける（差分で寄せた間合いでは分けない）
    ];

    /// <summary>
    /// 武器の型に、キャラの技のファイル <paramref name="flows"/>（<see cref="WeaponStyle.FlowMoves"/>）を重ねた一覧: 同じ名前の型は差し替え、新しい名前は後ろに（名前の順で）足す。
    /// </summary>
    private static IReadOnlyList<SwordMotion> ResolvedForms(WeaponKind weapon, IReadOnlyDictionary<string, MoveFile>? flows, bool oneHanded = false, MotionFrame? stance = null)
    {
        var forms = Forms(weapon, oneHanded);
        if (stance is { } two && two.LeftEdge != default)
        {
            forms = [.. forms.Select(f => f with { Frames = [.. f.Frames.Select(x => x with { Left = two.Left, LeftFacing = two.LeftFacing, LeftEdge = two.LeftEdge })] })]; // 二刀流: 片手の型の間、左手の刀は構えのまま
        }

        if (flows is null || flows.Count == 0)
        {
            return forms;
        }

        return
        [
            .. forms.Select(form => flows.TryGetValue(form.Name, out var move) ? BuildFlow(weapon, move, oneHanded, stance) : form),
            .. flows.Where(p => forms.All(f => f.Name != p.Key)).OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => BuildFlow(weapon, p.Value, oneHanded, stance)),
        ];
    }

    /// <summary>
    /// 技のファイル（<c>kind: "flow"</c>）の鍵を、この武器の構え・両手の間隔・空いた手の構えで型にする（その武器の組み込みの流れる型と同じ組み立て: <see cref="FlowForms.Build"/>）。
    /// 鍵は作者の値のまま使う（武器ごとの倍率は掛けない）。
    /// <paramref name="stance"/> があれば、武器の教科書の構えでなくその構え（<see cref="StanceGuard"/>）から始めて戻す。
    /// </summary>
    public static SwordMotion BuildFlow(WeaponKind weapon, MoveFile move, bool oneHanded = false, MotionFrame? stance = null)
    {
        ArgumentNullException.ThrowIfNull(move);
        if (move.Cuts is not { } cuts || move.Gaps is not { } gaps)
        {
            throw new ArgumentException($"技 '{move.Id}' は武器の型（kind: flow）ではありません。", nameof(move));
        }

        oneHanded &= CanOneHand(weapon);
        var handling = Weapon.HandlingOf(weapon);
        FlowForms.LeadGuard? lead = oneHanded ? SwordForms.HipLead
            : handling == WeaponKind.IronSword ? SwordForms.ShieldLead
            : handling == WeaponKind.WoodenClub ? SwordForms.ClubLead
            : null;
        return FlowForms.Build(move.Id, stance ?? Guard(weapon, oneHanded), cuts, gaps, Spacing(weapon, oneHanded), lead: lead, singleEdge: (handling == WeaponKind.Katana && !oneHanded) || WeaponDesign.Find(weapon) is { Handling: WeaponKind.Staff, OneSided: true }, ownStance: stance is not null);
    }

    /// <summary>
    /// 選手の構えの形（<see cref="WeaponStyle.Stance"/> を重み 1 で寄せた枠）。二刀流（<paramref name="offWeapon"/>）は <see cref="SwordForms.TwoSwordGuard"/> から寄せる。
    /// 自分の構えから技を出さない（<see cref="WeaponStyle.MovesFromStance"/> が false）片手・両手の選手は null（武器の教科書の構えから）。
    /// </summary>
    public static MotionFrame? StanceGuard(WeaponKind weapon, WeaponStyle style, bool oneHanded, WeaponKind? offWeapon)
    {
        ArgumentNullException.ThrowIfNull(style);
        var two = oneHanded && offWeapon is not null;
        if (!two && !style.MovesFromStance)
        {
            return null;
        }

        var guard = two ? SwordForms.TwoSwordGuard : Guard(weapon, oneHanded);
        return style.Stance is { } stance ? stance.Apply(guard, 1f, Spacing(weapon, oneHanded)) : guard;
    }

    /// <summary>操作元 <paramref name="control"/> が自分の構えを持つ剣士なら、その構え（<see cref="SwordsmanBot.ReadyGuard"/>）。</summary>
    public static MotionFrame? ReadyGuardOf(IFighterControl? control)
    {
        while (control is not null)
        {
            switch (control)
            {
                case SwordsmanBot bot:
                    return bot.ReadyGuard;
                case DisarmedFallback fallback:
                    control = fallback.Armed;
                    break;
                case GroundStriker striker:
                    control = striker.Inner;
                    break;
                default:
                    return null;
            }
        }

        return null;
    }

    /// <summary>その武器で使える型の名前（組み込みの型 ＋ キャラの技のファイル）。</summary>
    public static IReadOnlyList<string> FormNames(WeaponKind weapon, IReadOnlyDictionary<string, MoveFile>? flows = null, bool oneHanded = false) =>
        [.. Forms(weapon, oneHanded).Select(f => f.Name).Concat(flows?.Keys.Order(StringComparer.Ordinal) ?? Enumerable.Empty<string>()).Distinct(StringComparer.Ordinal)];

    /// <summary>
    /// 振り方を借りている武器より短い（長い）分 [m]（オリジナルの武器だけ。組み込みの武器は 0）。間合いで技を分ける値（<see cref="WeaponStyle.MinReach"/>）は借りた武器の長さで決めた物なので、
    /// この分だけずらす: 足を踏み込む型かどうかは型の動きの話で、刃の長さで変わらない。
    /// </summary>
    internal static float LengthShortfall(WeaponKind weapon)
    {
        if (WeaponDesign.Find(weapon) is not { } made)
        {
            return 0f;
        }

        static float Length(WeaponKind kind) => Weapon.TipOf(kind).X - Weapon.GripOf(kind).X;
        return Length(made.Handling) - Length(weapon);
    }

    /// <summary>型の経路の差分の鍵が、その武器の型の名前にあるか確かめる（綴りの誤りを黙って無視しない）。</summary>
    public static void CheckFormNames(WeaponKind? weapon, IReadOnlyDictionary<string, FormTune>? tunes, IReadOnlyDictionary<string, MoveFile>? flows = null)
    {
        if (tunes is null || tunes.Count == 0)
        {
            return;
        }

        if (!HasForms(weapon))
        {
            throw new ArgumentOutOfRangeException(nameof(tunes), weapon, "型の経路の差分は、型で動かす武器だけが持てます。");
        }

        var names = FormNames(weapon!.Value, flows);
        foreach (var key in tunes.Keys.Where(k => !names.Contains(k)))
        {
            throw new ArgumentOutOfRangeException(nameof(tunes), key, $"型 '{key}' は {weapon} の型にありません（{string.Join(", ", names)}）。");
        }
    }

    /// <summary>
    /// 武器の型のうち <paramref name="vrForms"/>（型の名前 → 組み込みの VR の振りの名前）に書いた型の目標の経路を、VR の稽古の振りにした技の一覧
    /// （<see cref="VrMotionForms.ToSwordMotion"/>）。間合いは型と同じく、その動きで物打ちが届く距離で決め、<paramref name="minReach"/> より短い技は除く。
    /// </summary>
    public static IReadOnlyList<MotionTechnique> TechniquesWithVrForms(WeaponKind weapon, float armReach, float minReach, IReadOnlyDictionary<string, string> vrForms, FighterTuning tuning, IReadOnlyDictionary<string, MoveFile>? flows = null)
    {
        ArgumentNullException.ThrowIfNull(vrForms);
        ArgumentNullException.ThrowIfNull(tuning);
        var guard = Guard(weapon);
        return
        [
            .. ResolvedForms(weapon, flows)
                .Select(f => vrForms.TryGetValue(f.Name, out var id)
                    ? VrMotionForms.ToSwordMotion(VrMotionForms.Load(id), f.Name, guard, tuning.WalkSpeed, armReach, SwordStance.Rate, tuning.MaxTorsoTwistRadians)
                    : f)
                .Select(m => new MotionTechnique(m.Name, weapon, m, 1.408f, Skill: SwordFormSkills.For(weapon, m.Name)))
                .Select(t => t with { Range = StrikeDrill.ReachOf(t, armReach) })
                .Where(t => t.Range >= minReach),
        ];
    }

    /// <summary>
    /// プレイヤーの弱・強の型。流れる型の武器（刀・ロングソード・片手剣・こん棒）: 弱 = 突き（flow-tsuki）・強 = 袈裟（flow-kesa）、バットは強 = 水平の振り（flow-bat-swing）。
    /// 棒: 弱 = 突き（tsuki）・強 = 打ち下ろし（uchi-oroshi）。
    /// </summary>
    public static (SwordMotion Light, SwordMotion Heavy) PlayerForms(WeaponKind weapon)
    {
        var forms = Forms(weapon);
        var (light, heavy) = Weapon.HandlingOf(weapon) switch
        {
            WeaponKind.Staff or WeaponKind.Jo => ("tsuki", "uchi-oroshi"),
            WeaponKind.Bat => ("flow-tsuki", "flow-bat-swing"),
            _ => ("flow-tsuki", "flow-kesa"),
        };
        return (forms.First(f => f.Name == light), forms.First(f => f.Name == heavy));
    }

    /// <summary>型 <paramref name="motion"/> の時刻 <paramref name="time"/>（動きの中の秒）の指令（ボットと同じ <see cref="MotionImitation.ToCommand"/>）。</summary>
    public static FighterCommand Command(SwordMotion motion, float time, in FighterSense sense, System.Numerics.Vector3 face, float walkSpeed, float maxTwist,
        System.Numerics.Vector3 extraMove = default)
        => MotionImitation.Command(motion, time, sense, face, SwordStance.Rate, walkSpeed, maxTwist, extraMove);

    /// <summary>構えたままの指令（歩かない）。</summary>
    public static FighterCommand GuardCommand(WeaponKind weapon, in FighterSense sense, System.Numerics.Vector3 face, float walkSpeed, float maxTwist)
        => MotionImitation.ToCommand(Guard(weapon), sense, face, 0f, walkSpeed, maxTwist);

    /// <summary>
    /// 剣士のボット（試合用）。技の一覧 <paramref name="techniques"/> と構え <paramref name="guard"/> で戦い、武器を落としたら拳で戦う。
    /// </summary>
    public static DisarmedFallback Bot(WeaponKind weapon, IReadOnlyList<MotionTechnique> techniques, MotionFrame guard, int seed, float armReach, FighterTuning tuning,
        SwordDefense defense, HitAndAway? hitAndAway = null, AimTuning? aim = null, bool autoAim = false, SelfClearance? clearance = null, SwingPacing? pacing = null, float offhandRadius = 0f) =>
        DisarmedFallback.WithFists(new SwordsmanBot([.. techniques], guard, seed, SwordStance.Rate, tuning: tuning, defense: defense,
            bladeLength: BladeLength(weapon, armReach), spacing: Spacing(weapon), opponentReach: 3f, hitAndAway: hitAndAway, aim: aim)
        {
            AutoAim = autoAim,
            Clearance = clearance,
            Pacing = pacing,
            OffhandRadius = offhandRadius,
        }, seed);

    /// <summary>試合の既定の剣士: 型の技、型の構え、採った守り（<see cref="SwordDefense.Adopted"/>）。</summary>
    public static DisarmedFallback Bot(WeaponKind weapon, int seed, float armReach, FighterTuning tuning) =>
        Bot(weapon, seed, armReach, tuning, WeaponCatalog.Textbook(weapon));

    /// <summary>
    /// 武器の教科書（とキャラの教育を重ねた <see cref="WeaponStyle"/>）で動く試合の剣士。値は全部 <paramref name="style"/> から（コードに数字を埋めない）。
    /// 教科書が今までの既定と同じ値のとき、試合はビット単位で同じ。
    /// <paramref name="offhandRadius"/> は空いた手の物（盾・グローブ）が面を広げる半径 [腕の長さ]（<see cref="SwordsmanBot.OffhandRadius"/>）。
    /// <paramref name="techniques"/> は技の一覧の差し替え（VR の記録から作った型を試すとき: <see cref="VrMotionForms"/>、Arena の <c>vrforms</c>）。null なら武器の型。
    /// </summary>
    public static DisarmedFallback Bot(WeaponKind weapon, int seed, float armReach, FighterTuning tuning, WeaponStyle style, float offhandRadius = 0f,
        IReadOnlyList<MotionTechnique>? techniques = null, bool oneHanded = false, WeaponKind? offWeapon = null)
    {
        ArgumentNullException.ThrowIfNull(style);
        oneHanded &= CanOneHand(weapon);
        var two = oneHanded && offWeapon is not null;
        var stance = StanceGuard(weapon, style, oneHanded, offWeapon);
        if (oneHanded)
        {
            // 片手の型の一覧は両手の一覧の部分（切り返し・近間・リヒテナウアーの型は無い）。教科書の技の重み・型の差分のうち、片手の型にある名前だけ使う。
            var names = FormNames(weapon, style.FlowMoves, true).ToHashSet();
            style = style with
            {
                TechniqueWeights = style.TechniqueWeights?.Where(p => names.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value),
                // 間合いの差分（Reach）は両手の握りで測った値なので、片手の型には足さない（docs/DEBT.md「刀の技の間合いの表の差分」）。
                Forms = style.Forms?.Where(p => names.Contains(p.Key)).ToDictionary(p => p.Key, p => style.FlowMoves?.ContainsKey(p.Key) == true ? p.Value : p.Value with { Reach = 0f }), // 自分の技のファイルの差分は、自分の握りで決めた値
                VrForms = null,
            };
        }

        CheckTechniqueNames(weapon, oneHanded ? null : style.TechniqueWeights, style.FlowMoves);
        CheckTechniqueNames(weapon, style.VrForms?.ToDictionary(p => p.Key, _ => 0f), style.FlowMoves);
        CheckFormNames(weapon, oneHanded ? null : style.Forms, style.FlowMoves);
        var shortfall = LengthShortfall(weapon);
        var minReach = MathF.Max(0f, (style.InnerMinReach ?? style.MinReach) - shortfall);
        // VR の振り（VrForms）に差し替えた型は VR の経路のまま、ほかの型は教科書に型ごとの差分（Forms）を当てる。
        techniques ??= style.VrForms is { Count: > 0 } vrForms ? TechniquesWithVrForms(weapon, armReach, minReach, vrForms, tuning, style.FlowMoves) : Techniques(weapon, armReach, minReach, style.Forms, oneHanded, style.FlowMoves, stance);
        if (techniques.Count == 0)
        {
            throw new ArgumentException($"武器 {Weapon.NameOf(weapon)} で届く技がありません（どの型も間合いが {minReach:0.##} m より短い）。", nameof(weapon));
        }

        var bot = new SwordsmanBot([.. techniques], two ? SwordForms.TwoSwordGuard : Guard(weapon, oneHanded), seed, SwordStance.Rate, rest: style.Rest, tuning: tuning,
            defense: style.Defense, bladeLength: BladeLength(weapon, armReach), spacing: Spacing(weapon, oneHanded), opponentReach: 3f, hitAndAway: style.HitAndAway, aim: style.Aim)
        {
            AutoAim = style.AutoAim,
            Clearance = style.Clearance,
            Stance = style.Stance,
            ReadyGuard = stance,
            RaisedStance = style.RaisedStance,
            Lunge = style.Lunge,
            Feet = style.Feet,
            Pacing = style.Pacing,
            Weights = style.TechniqueWeights,
            PlanMinReach = style.InnerMinReach is null ? 0f : MathF.Max(0f, style.MinReach - shortfall),
            CloseWindow = style.CloseWindow,
            Overrun = style.Overrun,
            RearLength = RearLength(weapon, armReach),
            OffhandRadius = offhandRadius,
            BladeCut = style.BladeCut,
        };
        return new DisarmedFallback(bot, BotCatalog.Create(DisarmedFallback.FistStyle, seed), style.KeepReach);
    }
}
