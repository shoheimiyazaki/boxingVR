using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using MiniRing.Characters;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Bots;

/// <summary>
/// 武器のボット（刀・ロングソードの剣士 <see cref="SwordsmanBot"/>、こんぼうの <see cref="ClubBot"/>）の判断の値の全部（CLAUDE.md §1.8: 武器の教科書）。
/// <see cref="BotStyle"/> と同じく不変で、変えるときは <c>with</c>。JSON に読み書きでき（<see cref="ToJson"/>・<see cref="FromJson"/>）、
/// <see cref="Validated"/> が範囲を検査する。武器ごとの教科書は組み込みの JSON（<c>Bots/weapons/katana.json</c>・<c>longsword.json</c>・<c>club.json</c>、
/// <see cref="WeaponCatalog"/>）で、キャラクターの教育（<c>education.weaponBot</c>）が差分で重なる（<see cref="WeaponEducation"/>）。
/// <para>
/// ここにある値は、判断・技の経路・間合いの取り方だけ（入力の側）。筋力・質量・材料・威力の倍率は無い（強さは体から。§1.7）。
/// 武器の種類で判断を分けず（§1.3）、同じ値の組を 2 つのボットが読む: 剣士は <see cref="Defense"/> から <see cref="KeepReach"/> まで、
/// こんぼうは <c>Club*</c>。使わない側の値は無視される（武器の長さ・重さ・握りは、技の間合いなど見えている寸法から出る）。
/// </para>
/// </summary>
public sealed record WeaponStyle
{
    public string Name { get; init; } = "weapon";

    public IReadOnlyDictionary<string, MoveFile>? FlowMoves { get; init; }

    // ── 剣士（刀・ロングソード）──

    /// <summary>守り方（<see cref="SwordDefense"/>）。既定は練習試合で選んだ守り（足と頭で外す）。</summary>
    public SwordDefense Defense { get; init; } = SwordDefense.Adopted;

    /// <summary>間合いの取り合い（打って離れる）。null なら、遠間で構えて技を 1 つずつ狙って詰める（今の試合の既定）。</summary>
    public HitAndAway? HitAndAway { get; init; }

    /// <summary>守りの構えの寄せ方（<see cref="GuardStance"/>）。null なら武器の基の構えのまま。</summary>
    public GuardStance? Stance { get; init; }

    /// <summary>相手の武器が上へ構えられている間だけ、守りの構えへ重ねる寄せ方（<see cref="GuardStance.HeightFrom"/>・<see cref="GuardStance.HeightTo"/> で相手の刃の高さから連続に効く。docs/WEAPON_DEFENSE.md §23）。null なら重ねない。</summary>
    public GuardStance? RaisedStance { get; init; }

    /// <summary>間合いの際で待ち、脚のバネの踏み込みで技の間合いへ詰める（<see cref="SwordLunge"/>）。null なら歩いて詰める（今まで）。</summary>
    public SwordLunge? Lunge { get; init; }

    /// <summary>構えの足の置き方（<see cref="FootStance"/>、刀は右足が前）。null なら体の調整の構え（ボクサーと同じ左足が前）。</summary>
    public FootStance? Feet { get; init; }

    /// <summary>狙いの付け方（通り道のずらし方）。</summary>
    public AimTuning Aim { get; init; } = new();

    /// <summary>狙う部位を自分で選ぶか（相手の構えでいちばん空いている部位）。</summary>
    public bool AutoAim { get; init; }

    /// <summary>自分の体を避ける刃の通り道（<see cref="SelfClearance"/>）。null なら技のまま。</summary>
    public SelfClearance? Clearance { get; init; }

    /// <summary>技の時計の進め方（<see cref="SwingPacing"/>）。null なら録った速さのまま。</summary>
    public SwingPacing? Pacing { get; init; }

    /// <summary>技を出し終えてから次を狙うまでの間 [s]。</summary>
    public float Rest { get; init; } = 1.007f;

    /// <summary>
    /// 技の選ばれやすさ（型の名前 → 重み。書いていない技は 1、0 の技は出さない）。null なら全部の技を同じ割合で。型の名前は武器の型（刀: tsuki・kesa・gyaku-kesa・nuki-do・kiriage・harai-men・hiki-men、
    /// ロングソード: oberhau・zornhau・zwerchhau・unterhau・stich）。知らない名前は教育の解決で断る（<see cref="WeaponEducation"/>）。
    /// </summary>
    public IReadOnlyDictionary<string, float>? TechniqueWeights { get; init; }

    /// <summary>
    /// 型の目標の経路を VR の稽古の振りに差し替える（型の名前 → 組み込みの振りの名前、<see cref="VrMotionForms.Embedded"/>）。null なら武器の型のまま。
    /// 教育で変えるのは技の経路だけ（CLAUDE.md §1.8: 体の強さは変えない）。docs/VR_MOTION.md・docs/BOT_PDCA.md「VR の振りを刀の剣士の型にする」。
    /// </summary>
    public IReadOnlyDictionary<string, string>? VrForms { get; init; }

    /// <summary>
    /// 型の経路の差分（型の名前 → <see cref="FormTune"/>: 時計の速さ・ひねり・両手の高さ・頭の出し・間合い）。書いていない型は教科書のまま。
    /// キャラの教育（練習: Arena の <c>swordpractice</c>）が、自分の体と武器に合わせて型ごとに持つ（CLAUDE.md §1.8）。null なら全部の型が教科書のまま。
    /// </summary>
    public IReadOnlyDictionary<string, FormTune>? Forms { get; init; }

    /// <summary>
    /// 刃の通り道で切る（<see cref="BladeCutChooser"/>）。型は「振る面と狙う高さの好み」として読み、狙いと面を状況から選んで
    /// <see cref="Motion.BladeCutPlan"/> の円弧で振る。null なら型の経路のまま（今までと同じ）。
    /// </summary>
    public BladeCutStyle? BladeCut { get; init; }

    /// <summary>
    /// 自分の技（<c>moves</c>）を、武器の教科書の構えでなく自分の構え（<see cref="Stance"/> を重み 1 で寄せた形）から始めて自分の構えへ戻すか。
    /// false（既定）なら今までどおり教科書の構えから。上段・脇構えのように教科書の構えから遠い構えの選手が、打つたびに中段を通らないため。
    /// </summary>
    public bool MovesFromStance { get; init; }

    /// <summary>これより間合いが短い型は技に入れない [m]（打ち込まずその場で振る型は、剣士同士の間合いの技ではない）。</summary>
    public float MinReach { get; init; } = FormSwordsman.MinReach;

    /// <summary>
    /// 間合いの内側の技（柄頭打ち・前蹴り・押し斬りなど）の間合いの下限 [m]。null なら内側の技は技の集まりに入れない（<see cref="MinReach"/> より短い型を除く、今までの形）。
    /// 値があれば、これ以上の間合いの型を技の集まりに入れ、<see cref="MinReach"/> 未満の技は歩いて詰める計画の候補にはせず、
    /// 相手がすでに近いとき・相手が詰めてきて迎え撃つときだけ、今の距離に間合いが合う技として選ぶ（<see cref="SwordsmanBot.PlanMinReach"/>）。
    /// </summary>
    public float? InnerMinReach { get; init; }

    /// <summary>
    /// すでに近いとき（<see cref="InnerMinReach"/>）に、今の距離に合う技として数える間合いの幅 [m]（<see cref="SwordsmanBot.CloseWindow"/>）。
    /// 広いほど、近くても間合いの長い技を選んで下がってから出す。既定は今までの値（0.4225 m）。
    /// <para>
    /// 刀（katana.json）の 0.2254 m は測った量でなく比べで選んだ値: jin 同士の maailab（種 4・31・32 の 3 試合ずつ）で、0.4225（今まで）だと
    /// 近くても剣の間合いの技が窓に入って胸の付く近さで頭上へ振りかぶり、0.2254 だと近間の技が選ばれて胸と胸 &lt; 0.85 m で剣の間合いの技を振る時間が減った
    /// （docs/plans/LAB_WEAPON_MOTIONS_PLAN.md §5 第 4 段）。
    /// </para>
    /// </summary>
    public float CloseWindow { get; init; } = SwordsmanBot.LegacyCloseWindow;

    /// <summary>
    /// 出している技を捨てる届きの余り [m]（<see cref="SwordsmanBot.Overrun"/>: 次の打ちが物打ちで届く距離より、今の距離がこれ以上近いと、
    /// 振りかぶりをやめて今の距離に合う技を選び直す）。null なら技を最後まで出す（今まで）。
    /// <para>
    /// 刀（katana.json）の 0.2817 m も比べで選んだ値（刃の根元で当たる距離を測ったものではない。DEBT「剣士のボットの蹴りと内側の技の近道」(3)）:
    /// 同じ jin 同士の 9 試合で 0.169・0.2254・0.2817 を比べ、0.169 は近い所で柄当ての打ち合いが続き（近間の技 151 本・近さの時間 61 s）、
    /// 0.2254 は自傷 172 セル・技の間合いの内側での出し 14 本で悪く、0.2817 が自傷・近さの時間とも最も良かった（docs/plans/LAB_WEAPON_MOTIONS_PLAN.md §5 第 4 段）。
    /// 同じ値は内側の技に入る <see cref="InnerMinReach"/>（0.2817）と同じ桁。
    /// </para>
    /// </summary>
    public float? Overrun { get; init; }

    /// <summary>折れた武器を使い続ける、残った長さの下限 [腕の長さ]（<see cref="DisarmedFallback"/>）。</summary>
    public float KeepReach { get; init; } = DisarmedFallback.DefaultKeepReach;

    /// <summary>
    /// こん棒を試合中に持ち替える判断（<see cref="GripSwitch"/>）。null なら持ち替えない（今まで通り、始めの握りのまま）。素手の戦士だけが持ち替えられる
    /// （グローブをはめた手は握れない）。握りの物理は <see cref="BoxingGame.Regrip"/> と同じ（玉継手で添える・放す）で、ボットは入力の契約（左手の <c>Grip</c>・<c>LetGo</c>）で持ち替える。
    /// </summary>
    public GripSwitch? GripSwitch { get; init; }

    // ── こんぼう ──

    /// <summary>振り始める間合い [m]（胸と胸の水平の距離）。</summary>
    public float ClubRange { get; init; } = 1.014f;

    /// <summary>振り終えてから次を探すまでの間 [s]。</summary>
    public float ClubRest { get; init; } = 1.007f;

    /// <summary>打たない間に構えて待つ距離 [m]（相手の拳の届かない所）。</summary>
    public float ClubStandOff { get; init; } = 1.352f;

    /// <summary>振るのを間合いが <see cref="ClubRange"/> ± 8.5 cm に入ったときだけにするか。</summary>
    public bool ClubExact { get; init; }

    /// <summary>こんぼうの振りの選ばれやすさ（振りの型 Chop・Side・Thrust → 重み。書いていない型は 1）。null なら同じ割合で。</summary>
    public IReadOnlyDictionary<string, float>? ClubSwingWeights { get; init; }

    /// <summary>
    /// 倒れた相手へのとどめの経路（<see cref="GroundTuning"/> の斬り下ろし <c>Cut</c>・突き下ろし <c>Thrust</c> など。狙う範囲 <see cref="GroundMove.AimFrom"/> も）。
    /// 武器の長さ・重さ・握りで合う経路が違うので、武器の教科書に持つ。null ならキャラのスタイルの値（<see cref="BotStyle.Ground"/>）か既定。
    /// 使うときに <see cref="GroundTuning.Validated"/> で丸める。
    /// </summary>
    public GroundTuning? Ground { get; init; }

    // ── 銃 ──

    /// <summary>銃のボットの値（<see cref="GunBot"/>）。銃の教科書だけが持つ。</summary>
    public GunStyle? Gun { get; init; }

    // この record の既定値（コード側）は、教科書を JSON へ移した時点（LogicVersion 30）までの値のまま。今の教科書の値（Pacing を入れる・こんぼうの間合い 0.845 m など）は
    // Bots/weapons/*.json が持つ（WeaponCatalog.Textbook）。new WeaponStyle() は「何も鍛えていない昔の値」。

    /// <summary>範囲の検査をして、検査済みの自分を返す。範囲の外・有限でない数は <see cref="ArgumentOutOfRangeException"/>（どの値かを書く）。</summary>
    public WeaponStyle Validated()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            throw new ArgumentOutOfRangeException(nameof(Name), "名前が空です。");
        }

        if (Defense is null || Aim is null)
        {
            throw new ArgumentOutOfRangeException(nameof(Defense), "Defense・Aim は null にできません。");
        }

        foreach (var (id, move) in FlowMoves ?? new Dictionary<string, MoveFile>())
        {
            if (move is null || move.Id != id || move.Kind != "flow")
            {
                throw new InvalidDataException($"FlowMoves: invalid flow '{id}'");
            }
            move.Validate();
        }

        _ = Defense.Validated();
        _ = HitAndAway?.Validated();
        _ = Aim.Validated();
        _ = Stance?.Validated();
        _ = RaisedStance?.Validated();
        _ = Lunge?.Validated();
        _ = Feet?.Validated();
        _ = Gun?.Validated();
        if (Clearance is { } clearance)
        {
            Check(clearance);
        }

        if (Pacing is { } pacing)
        {
            Check(pacing);
        }

        InRange(Rest, 0f, 8.392f, nameof(Rest));
        InRange(MinReach, 0f, 4.225f, nameof(MinReach));
        if (InnerMinReach is { } inner)
        {
            InRange(inner, 0f, MinReach, nameof(InnerMinReach));
        }

        InRange(KeepReach, 0f, 3f, nameof(KeepReach));
        InRange(CloseWindow, 0f, 2f, nameof(CloseWindow));
        if (Overrun is { } overrun)
        {
            InRange(overrun, 0f, 2f, nameof(Overrun));
        }
        foreach (var (form, id) in VrForms ?? new Dictionary<string, string>())
        {
            if (!VrMotionForms.Embedded.Contains(id))
            {
                throw new ArgumentOutOfRangeException(nameof(VrForms), id, $"型 '{form}' の VR の振り '{id}' は組み込みにありません（{string.Join(", ", VrMotionForms.Embedded)}）。");
            }
        }
        InRange(ClubRange, 0.2817f, 3.380f, nameof(ClubRange));
        GripSwitch?.Validated();
        InRange(ClubRest, 0f, 8.392f, nameof(ClubRest));
        InRange(ClubStandOff, 0.2817f, 5.634f, nameof(ClubStandOff));
        CheckWeights(TechniqueWeights, nameof(TechniqueWeights), null);
        foreach (var (key, tune) in Forms ?? new Dictionary<string, FormTune>())
        {
            _ = (tune ?? throw new ArgumentOutOfRangeException(nameof(Forms), key, $"Forms.{key} が空です。")).Validated(key);
        }

        CheckWeights(ClubSwingWeights, nameof(ClubSwingWeights), [.. ClubBot.OneHanded.Select(f => f.ToString())]);
        return this;
    }

    /// <summary>重みの検査: 0〜100 の有限な数。<paramref name="names"/> があれば、キーはその中の名前だけ（書いた分の合計が全部 0 にならないことも）。</summary>
    private static void CheckWeights(IReadOnlyDictionary<string, float>? weights, string field, IReadOnlyList<string>? names)
    {
        if (weights is null)
        {
            return;
        }

        foreach (var (key, value) in weights)
        {
            if (names is not null && !names.Contains(key))
            {
                throw new ArgumentOutOfRangeException(field, key, $"{field} の鍵 '{key}' を知りません（{string.Join(", ", names)}）。");
            }

            InRange(value, 0f, 100f, $"{field}.{key}");
        }

        if (names is not null && names.Sum(n => weights.GetValueOrDefault(n, 1f)) <= 0f)
        {
            throw new ArgumentOutOfRangeException(field, "全部の重みが 0 では何も振れません。");
        }
    }

    private static void Check(SelfClearance c)
    {
        InRange(c.Margin, 0f, 0.5f, "Clearance.Margin");
        InRange(c.FromGrip, 0f, 1.5f, "Clearance.FromGrip");
        InRange(c.MaxTilt, 0f, 1.6f, "Clearance.MaxTilt");
    }

    internal static void Check(SwingPacing p)
    {
        InRange(p.GripSlack, 0.02f, 2f, "Pacing.GripSlack");
        InRange(p.AngleSlack, 0.05f, 3f, "Pacing.AngleSlack");
        InRange(p.Floor, 0.01f, 1f, "Pacing.Floor");
        InRange(p.Lag, 0f, 0.5f, "Pacing.Lag");
        InRange(p.Lead, 0f, 1f, "Pacing.Lead");
    }

    internal static void InRange(float value, float min, float max, string name)
    {
        if (!float.IsFinite(value) || value < min || value > max)
        {
            throw new ArgumentOutOfRangeException(name, value, $"{name} は {min}〜{max} の数にしてください。");
        }
    }

    public string ToJson() => JsonSerializer.Serialize(this, WriteOptions);

    /// <summary>JSON から読む。知らない鍵は <see cref="JsonException"/>、範囲の外は <see cref="ArgumentOutOfRangeException"/>。</summary>
    public static WeaponStyle FromJson(string json)
        => (JsonSerializer.Deserialize<WeaponStyle>(json, ReadOptions) ?? throw new JsonException("空の武器のスタイルです。")).Validated();

    internal static readonly JsonSerializerOptions ReadOptions = new() { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, Converters = { new Vector3JsonConverter() } };

    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true, Converters = { new Vector3JsonConverter() } };
}

/// <summary>
/// 武器ごとの教科書（組み込みの JSON を読んだ <see cref="WeaponStyle"/>）。ボットを使う武器だけ（刀・ロングソード・こんぼう・棒。鉄の剣・はめる物は無い）。
/// </summary>
public static class WeaponCatalog
{
    private static readonly Lazy<WeaponStyle> Katana = new(() => Load("katana"));
    private static readonly Lazy<WeaponStyle> Longsword = new(() => Load("longsword"));
    private static readonly Lazy<WeaponStyle> Club = new(() => Load("club"));
    private static readonly Lazy<WeaponStyle> Staff = new(() => Load("staff"));
    private static readonly Lazy<WeaponStyle> Jo = new(() => Load("jo"));
    private static readonly Lazy<WeaponStyle> SwordShield = new(() => Load("swordshield"));
    private static readonly Lazy<WeaponStyle> Bat = new(() => Load("bat"));
    private static readonly Dictionary<WeaponKind, Lazy<WeaponStyle>> Guns = FirearmCatalog.All.ToDictionary(e => e.Kind, e => new Lazy<WeaponStyle>(() => Load(e.Id)));

    /// <summary>この武器のボットを教科書の値で動かすか（<see cref="Textbook"/> がある武器）。</summary>
    public static bool HasBot(WeaponKind? weapon) => Weapon.HandlingOf(weapon) is WeaponKind.Katana or WeaponKind.Longsword or WeaponKind.WoodenClub or WeaponKind.Staff or WeaponKind.Jo or WeaponKind.IronSword or WeaponKind.Bat || (weapon is { } gun && Weapon.IsFirearm(gun));

    /// <summary>試合で両手で持って始める武器か（型の剣士の両手の武器と、銃）。</summary>
    public static bool TwoHanded(WeaponKind? weapon) => FormSwordsman.Handles(weapon) || (weapon is { } gun && Weapon.IsFirearm(gun));

    /// <summary>
    /// この武器の教科書（扱いの同じ武器は同じ教科書: <see cref="Weapon.HandlingOf(WeaponKind)"/>。武器カタログの武器は、その上に種類ごとの技: <see cref="WeaponMovesets"/>）。
    /// ボットの無い武器は <see cref="ArgumentOutOfRangeException"/>。
    /// </summary>
    public static WeaponStyle Textbook(WeaponKind weapon) => WeaponMovesets.Textbook(weapon, HandlingTextbook(weapon));

    private static WeaponStyle HandlingTextbook(WeaponKind weapon) => Weapon.HandlingOf(weapon) switch
    {
        WeaponKind.Katana => Katana.Value,
        WeaponKind.Longsword => Longsword.Value,
        WeaponKind.WoodenClub => Club.Value,
        WeaponKind.Staff => Staff.Value,
        WeaponKind.Jo => Jo.Value,
        WeaponKind.IronSword => SwordShield.Value,
        WeaponKind.Bat => Bat.Value,
        _ when Guns.TryGetValue(weapon, out var gun) => gun.Value,
        _ => throw new ArgumentOutOfRangeException(nameof(weapon), weapon, "刀・ロングソード・こんぼう・棒・片手剣（剣盾）だけに教科書があります。"),
    };

    private static WeaponStyle Load(string name)
    {
        var resource = $"MiniRing.Bots.weapons.{name}.json";
        using var stream = typeof(WeaponCatalog).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"組み込みの武器の教科書 {resource} が見つかりません（MiniRing.csproj の EmbeddedResource）。");
        using var reader = new StreamReader(stream);
        return WeaponStyle.FromJson(reader.ReadToEnd());
    }
}

/// <summary>
/// 武器の教育の解決（<see cref="EducationResolver"/> と同じ重ね方）: 武器の教科書の JSON に <c>education.weaponBot</c> を鍵ごとに（入れ子は再帰で）重ね、
/// <see cref="WeaponStyle"/> に読み直して検査する。名前（<c>Name</c>）は教育で変えられない。最上位の鍵が教科書に無ければ（綴りの誤り）止める。
/// 重なる層が無ければ教科書そのもの（同じ物）を返す。
/// </summary>
public static class WeaponEducation
{
    /// <summary>
    /// <paramref name="weapon"/> の教科書に <paramref name="education"/> を重ねた武器のスタイル。武器にボットが無ければ（拳・鉄の剣・はめる物）null。
    /// 壊れた教育は <see cref="InvalidDataException"/>（どの鍵かを書く）。
    /// </summary>
    /// <remarks><paramref name="flows"/> はキャラの技のファイル（武器の型）: 結果の <see cref="WeaponStyle.FlowMoves"/> に入り、教育は新しい名前の技にも重み・差分を書ける。</remarks>
    public static WeaponStyle? Resolve(WeaponKind? weapon, JsonObject? education, IReadOnlyDictionary<string, MoveFile>? flows = null)
    {
        flows = flows is { Count: > 0 } ? flows : null;
        if (!WeaponCatalog.HasBot(weapon))
        {
            if (education is { Count: > 0 })
            {
                throw new InvalidDataException("education.weaponBot は、刀・ロングソード・こんぼう・棒・片手剣を握るキャラだけが持てます。");
            }

            return null;
        }

        var textbook = WeaponCatalog.Textbook(weapon!.Value);
        if (education is not { Count: > 0 })
        {
            return flows is null ? textbook : textbook with { FlowMoves = WithTextbook(textbook, flows) };
        }

        var node = JsonNode.Parse(textbook.ToJson())!.AsObject();
        foreach (var key in education.Select(p => p.Key))
        {
            if (key == nameof(WeaponStyle.Name))
            {
                throw new InvalidDataException("education.weaponBot.Name は教育で変えられません。");
            }

            if (!node.ContainsKey(key))
            {
                throw new InvalidDataException($"education.weaponBot.{key}: 武器の教科書にこの鍵はありません（綴りの誤りかもしれません）。");
            }
        }

        EducationResolver.Merge(node, education);
        try
        {
            var parsed = JsonSerializer.Deserialize<WeaponStyle>(node.ToJsonString(), WeaponStyle.ReadOptions) ?? throw new InvalidDataException("空の武器のスタイルになりました。");
            var resolved = (parsed with { Name = textbook.Name, FlowMoves = flows is null ? parsed.FlowMoves : WithTextbook(parsed, flows) }).Validated();
            FormSwordsman.CheckTechniqueNames(weapon, resolved.TechniqueWeights, resolved.FlowMoves);
            FormSwordsman.CheckTechniqueNames(weapon, resolved.VrForms?.ToDictionary(p => p.Key, _ => 0f), resolved.FlowMoves);
            FormSwordsman.CheckFormNames(weapon, resolved.Forms, resolved.FlowMoves);
            return resolved;
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            throw new InvalidDataException($"education.weaponBot を武器の教科書 '{textbook.Name}' に重ねられません: {ex.Message}", ex);
        }
    }

    /// <summary>教科書の技（武器カタログの種類ごとの技）に、キャラの技を重ねる（同じ名前はキャラの物）。</summary>
    private static Dictionary<string, MoveFile> WithTextbook(WeaponStyle textbook, IReadOnlyDictionary<string, MoveFile> flows)
    {
        var all = new Dictionary<string, MoveFile>(textbook.FlowMoves ?? new Dictionary<string, MoveFile>(), StringComparer.Ordinal);
        foreach (var (id, move) in flows)
        {
            all[id] = move;
        }

        return all;
    }
}
