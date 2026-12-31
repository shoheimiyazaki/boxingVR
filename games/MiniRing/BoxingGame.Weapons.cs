using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics;
using Aigis.Physics.Voxels;
using Aigis.Render.Voxels;
using MiniRing.Audio;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>
/// 試合の世界に置いたボクセルの武器（<see cref="Weapon"/>）。武器は体・他の武器とボクセル同士で当たり（<see cref="VoxelContact"/>）、
/// 壊れるかどうかは触れた形と材質の強さだけで決まる。切られた体は、拳で削られたときと同じく破片を散らし、骨が断たれれば落ち、
/// 臓器が壊れれば死ぬ。物理の箱の当たり判定は、リングとだけぶつかる。
/// </summary>
public sealed partial class BoxingGame
{
    private readonly List<Weapon> _weapons = [];
    private readonly Dictionary<int, BodyState> _beforeStep = [];
    private readonly List<VoxelContactResult> _recentCuts = [];
    private readonly List<ContactSoundEvent> _recentContacts = [];

    /// <summary>この速さ [m/s] で近づいてぶつかったとき、当たった音がいちばん強い（拳の速い所）。</summary>
    private const float ContactFullSpeed = 6.714f;

    /// <summary>これより遅く近づいた触れ合い [m/s] は鳴らさない（押し当てているだけ・構えた拳が触れ合っているだけ）。</summary>
    private const float ContactSoundMinSpeed = 0.8392f;
    private readonly Dictionary<Weapon, Fighter> _wielders = [];
    private readonly Dictionary<Weapon, Hand> _wieldHand = [];
    private readonly Dictionary<Weapon, float> _weaponCooldown = [];
    private readonly Dictionary<Weapon, float> _selfCooldown = [];

    /// <summary>体の重さを運ぶ打撃と数える、当たる所の速さの下限 [m/s]（押し当てているだけの接触は数えない）。</summary>
    private const float MinimumBlowSpeed = 1.343f;

    /// <summary>
    /// 1 本の武器が体の部位に触れて押し戻され、別の部位の中へ入ったとき、同じ物理の 1 歩のうちに掃き直す回数の上限。
    /// 肩・腰など部位が接する所で、押し戻された刃が隣の部位に入っても、2〜3 回で落ち着く（調べた: <c>docs/arena/tunnel_*.md</c>）。
    /// </summary>
    public int MaxContactPasses { get; set; } = DefaultMaxContactPasses;

    /// <summary>
    /// 関節のつなぎ（<see cref="JointBridge"/>）を刃の接触に使うか。既定は使う。比べものの調べ（necklab・テスト）のために切れる（切っても体の運動は変わらない）。
    /// </summary>
    public bool JointBridges { get; set; } = DefaultJointBridges;

    /// <summary><see cref="JointBridges"/> の既定（true。簡素化の測定で切れる。非同期の流れごと: <see cref="DefaultSubstepRate"/> と同じ）。</summary>
    public static bool DefaultJointBridges
    {
        get => _defaultJointBridges.Value ?? false; // 2026-11-25 に切った（6 人戦で物理の 18%。首が落ちる幅は 4 段 → 3 段: docs/PERFORMANCE.md §7）
        set => _defaultJointBridges.Value = value;
    }

    private static readonly System.Threading.AsyncLocal<bool?> _defaultJointBridges = new();

    /// <summary><see cref="MaxContactPasses"/> の既定（3。比べものの調べ（掃き直し 1 回 = 以前）のために変えられる）。
    /// 非同期の流れごとに持つ（<see cref="DefaultSubstepRate"/> と同じ）。</summary>
    public static int DefaultMaxContactPasses
    {
        get => _defaultMaxContactPasses.Value ?? 2; // 2026-11-25 に 3 から（刀の試合でビット単位で同じだった 2 回。docs/PERFORMANCE.md §7）
        set => _defaultMaxContactPasses.Value = value;
    }

    private static readonly System.Threading.AsyncLocal<int?> _defaultMaxContactPasses = new();

    /// <summary>
    /// 2026-12-01（近道、docs/DEBT.md「自分の体との当たりの刻み」・docs/plans/WEAPON_FRAME_BUDGET_PLAN.md 案 3）: 握った武器が持ち主の体に当たるかを、何歩に 1 度調べるか
    /// （1 = 毎歩 = 今まで通り）。N 歩に 1 度、N 歩分の動き（区間の始めの姿勢から今の姿勢まで）を続けて掃くので、すり抜けはしないが、自分の刃が自分の体に当たる時刻は
    /// 最大 (N−1)/240 秒遅れる。相手の体・武器どうしは毎歩のまま。
    /// </summary>
    public int SelfContactEvery
    {
        get => _selfContactEvery;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            // 区間の刻みが変わったら、区間を始めからやり直す（古い刻みの区間の始めの姿勢で掃かない）。
            _selfContactEvery = value;
            RestartContactIntervals();
        }
    }

    private int _selfContactEvery = DefaultSelfContactEvery;

    /// <summary>
    /// 2026-12-01（近道、docs/DEBT.md「武器の当たりの刻み」・docs/plans/WEAPON_FRAME_BUDGET_PLAN.md 案 4）: 武器の当たり（相手の体・武器どうし・関節のつなぎ・掃き直し）を、何歩に 1 度調べるか
    /// （1 = 毎歩 = 今まで通り）。N 歩に 1 度、区間の始めの姿勢から今の姿勢まで続けて掃くので、すり抜けはしないが、当たる時刻は最大 (N−1)/240 秒遅れる。
    /// 自分の体との当たり（<see cref="SelfContactEvery"/>）は、この値の倍数に切り上げる（調べる歩は、必ずこの区間の最後の歩）。
    /// </summary>
    public int WeaponContactEvery
    {
        get => _weaponContactEvery;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _weaponContactEvery = value;
            RestartContactIntervals();
        }
    }

    private int _weaponContactEvery = DefaultWeaponContactEvery;

    /// <summary><see cref="WeaponContactEvery"/> の既定（非同期の流れごと）。</summary>
    public static int DefaultWeaponContactEvery
    {
        get => _defaultWeaponContactEvery.Value ?? 2; // 2026-12-01 に 1 から（手に持つ武器だけ。はめる物は毎歩。docs/PERFORMANCE.md §12.8。全部を 2 にすると全テスト 5 件が崩れた: §12.2）
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _defaultWeaponContactEvery.Value = value;
        }
    }

    private static readonly System.Threading.AsyncLocal<int?> _defaultWeaponContactEvery = new();

    /// <summary>自分の体との当たりの実際の区間の長さ: <see cref="SelfContactEvery"/> を <see cref="WeaponContactEvery"/> の倍数に切り上げた値。</summary>
    private int EffectiveSelfEvery => (_selfContactEvery + _weaponContactEvery - 1) / _weaponContactEvery * _weaponContactEvery;

    /// <summary>
    /// 握った武器が持ち主の体に当たるとき、握った腕の押す力（<c>drive</c>）と腕の後ろの質量（<c>massBehind</c>）を数えるか（既定 true = 今まで通り）。
    /// false なら、自分の体との当たりは武器そのものの勢いだけで斬り・潰す（相手の体との当たりは今まで通り腕の押す力が効く）。
    /// 自分に押し付けて斬ることが無くなる近道（docs/DEBT.md、docs/PERFORMANCE.md §12.7）。
    /// </summary>
    public bool HolderPushOnSelf
    {
        get => _holderPushOnSelf;
        set => _holderPushOnSelf = value;
    }

    private bool _holderPushOnSelf = DefaultHolderPushOnSelf;

    /// <summary><see cref="HolderPushOnSelf"/> の既定（非同期の流れごと）。</summary>
    public static bool DefaultHolderPushOnSelf
    {
        get => _defaultHolderPushOnSelf.Value ?? true;
        set => _defaultHolderPushOnSelf.Value = value;
    }

    private static readonly System.Threading.AsyncLocal<bool?> _defaultHolderPushOnSelf = new();

    /// <summary>区間の刻みが変わったら、区間を始めからやり直す（古い刻みの区間の始めの姿勢で掃かない）。</summary>
    private void RestartContactIntervals()
    {
        _beforeSelf.Clear();
        _beforeContact.Clear();
        _selfGraceInInterval.Clear();
        (_substepIndex, _selfSweepDue, _contactSweepDue) = (0, true, true);
    }

    /// <summary>
    /// 区間の途中で、物理の外から姿勢が書き換わった剛体（床から前へ浮かせた武器・握った武器）の、区間の始めの姿勢を捨てる（その区間は調べない）。
    /// 捨てないと、区間の最後の歩に、古い姿勢から新しい姿勢までを瞬間移動の掃きとして調べてしまい、通り道の体に偽の当たりが出る。
    /// </summary>
    private void ForgetContactPose(int bodyId)
    {
        _beforeContact.Remove(bodyId);
        _beforeSelf.Remove(bodyId);
    }

    /// <summary>
    /// 武器の当たり（<see cref="WeaponContactEvery"/> &gt; 1）の区間の始めの姿勢（<see cref="_beforeStep"/> の写し。区間の始めの歩で取り直す）。
    /// 区間の途中で生まれた物（破片・新しい武器）は無く、次の区間まで調べない。1 のときは使わず、<see cref="_beforeStep"/> を使う。
    /// </summary>
    private readonly Dictionary<int, BodyState> _beforeContact = [];

    /// <summary>武器の当たりを掃くときの、始めの姿勢の置き場（区間が 1 歩なら歩の前の姿勢、そうでなければ区間の始めの姿勢）。</summary>
    private Dictionary<int, BodyState> ContactPoses => _weaponContactEvery > 1 ? _beforeContact : _beforeStep;

    /// <summary>この歩が、武器の当たりを掃く歩か（区間の最後の歩。<see cref="WeaponContactEvery"/> が 1 なら毎歩）。</summary>
    private bool _contactSweepDue = true;

    /// <summary>直近の物理の歩が、手に持つ武器の当たりを掃いた歩か（区間の最後の歩。<see cref="WeaponContactEvery"/> が 1 なら毎歩）。テストが「掃かない歩の体の中の刃」を数えないために読む。</summary>
    internal bool HeldContactSweptThisStep => _contactSweepDue;

    /// <summary>
    /// <see cref="SelfContactEvery"/> の既定（非同期の流れごと: <see cref="DefaultMaxContactPasses"/> と同じ）。
    /// </summary>
    public static int DefaultSelfContactEvery
    {
        get => _defaultSelfContactEvery.Value ?? 4; // 2026-12-01 に 1 から（4 歩 = 60 Hz。最大 12.5 ms 遅れ。vfc2 の物理 −22%・katana −26%。docs/PERFORMANCE.md §12.1）
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _defaultSelfContactEvery.Value = value;
        }
    }

    private static readonly System.Threading.AsyncLocal<int?> _defaultSelfContactEvery = new();

    /// <summary>
    /// 握った刃が持ち主の体に当たる掃きだけ、標本の間隔を何倍にするか（既定 1 = 倍にしない。2 = 1 セル。大きいほど標本が減って速いが、
    /// 薄い所をすり抜けて深く食い込み、自傷の削れが増える: 種 20 で 2 倍が +71 %・8 倍が 3 倍。採らなかった: docs/PERFORMANCE.md §12.14・§12.15）。非同期の流れごと。
    /// </summary>
    public static float DefaultSelfSampleFactor
    {
        get => _defaultSelfSampleFactor.Value ?? 1f;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1f);
            _defaultSelfSampleFactor.Value = value;
        }
    }

    private static readonly System.Threading.AsyncLocal<float?> _defaultSelfSampleFactor = new();

    /// <summary>この試合の <see cref="DefaultSelfSampleFactor"/>（作った時点の値）。</summary>
    public float SelfSampleFactor { get; set; } = DefaultSelfSampleFactor;

    /// <summary>
    /// 握った刃が相手の体に当たる掃き（掃き直しを含む）の、標本の間隔の倍率（調べもの。1 = 今まで通り。docs/PERFORMANCE.md §12.15）。
    /// 刃の切れ味に直に響く。非同期の流れごと。
    /// </summary>
    public static float DefaultOtherSampleFactor
    {
        get => _defaultOtherSampleFactor.Value ?? 1f;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1f);
            _defaultOtherSampleFactor.Value = value;
        }
    }

    private static readonly System.Threading.AsyncLocal<float?> _defaultOtherSampleFactor = new();

    /// <summary>この試合の <see cref="DefaultOtherSampleFactor"/>（作った時点の値）。</summary>
    public float OtherSampleFactor { get; set; } = DefaultOtherSampleFactor;

    /// <summary>
    /// 自分の体との当たり（<see cref="SelfContactEvery"/> &gt; 1）の区間の始めの姿勢（<see cref="_beforeStep"/> の写し。区間の始めの歩で取り直す）。
    /// 区間の途中で生まれた物（破片・新しい武器）は無く、次の区間まで自分の体との当たりを調べない。
    /// </summary>
    private readonly Dictionary<int, BodyState> _beforeSelf = [];

    /// <summary>物理の歩の通し番号（試合の始め・ラウンドの始めから数える。時計は使わない: 決定的）。</summary>
    private long _substepIndex;

    /// <summary>この歩が、自分の体との当たりを掃く歩か（区間の最後の歩。<see cref="SelfContactEvery"/> が 1 なら毎歩）。</summary>
    private bool _selfSweepDue = true;

    /// <summary>
    /// この区間のあいだに、生成から構えへ移る猶予（<see cref="_spawnGrace"/>）にいた武器。その武器の自分の体との当たりは、区間の最後の歩に掃かない（猶予の間の姿勢は
    /// 重なっていることがあり、そこから掃くと、猶予が終わった歩に生成時の重なりを打撃として数える。毎歩のときは猶予の最後の歩の次から調べるので起きない）。
    /// 武器ごとの印（誰かの武器が猶予中でも、ほかの人の武器の自傷の判定は止めない）。
    /// </summary>
    private readonly HashSet<Weapon> _selfGraceInInterval = [];

    /// <summary>武器の打撃の、次の打撃までの間を数える（物理の 1 歩ごと）。</summary>
    private void CoolWeapons(float dt)
    {
        foreach (var weapon in _weaponCooldown.Keys.ToList())
        {
            _weaponCooldown[weapon] = MathF.Max(0f, _weaponCooldown[weapon] - dt);
        }

        foreach (var weapon in _selfCooldown.Keys.ToList())
        {
            _selfCooldown[weapon] = MathF.Max(0f, _selfCooldown[weapon] - dt);
        }

        if (_spawnGrace.Count > 0)
        {
            foreach (var weapon in _spawnGrace.Keys.ToList())
            {
                var left = _spawnGrace[weapon] - dt;
                if (left > 0f)
                {
                    _spawnGrace[weapon] = left;
                    continue;
                }

                // 構えに追いついた: まだ体に重なっている（近い）組だけを、一度離れるまで当てない。
                _spawnGrace.Remove(weapon);
                if (HolderOf(weapon) is { } holder)
                {
                    _ = MarkSpawnOverlaps(weapon, holder);
                }
            }
        }
    }

    /// <summary>武器を握る手（利き手）。</summary>
    public const Hand WeaponHand = Hand.Right;

    /// <summary><paramref name="weapon"/> を持っている（はめている）選手（誰も持っていなければ null）。描画が手の肌の色を持ち主から引くのに使う。</summary>
    public Fighter? WielderOf(Weapon weapon) => _wielders.TryGetValue(weapon, out var holder) ? holder : null;

    /// <summary><paramref name="fighter"/> が握っている武器（無ければ null）。二刀流なら右手（<see cref="WeaponHand"/>）の武器（左手の武器は <see cref="OffWeaponOf"/>）。</summary>
    public Weapon? WeaponOf(Fighter fighter)
    {
        // 毎歩何度も呼ばれるので、LINQ（クロージャと列挙子の割り当て）を使わず、辞書の順に最初の 1 つを返す（FirstOrDefault と同じ答え）。
        var second = OffWeaponOf(fighter);
        foreach (var (weapon, holder) in _wielders)
        {
            if (holder == fighter && !Weapon.IsWorn(weapon.Kind) && weapon != second)
            {
                return weapon;
            }
        }

        return null;
    }

    /// <summary>左手に支給された 2 本目の武器（二刀流: <see cref="BoxingCorners.CpuOffWeapon"/>。選手 → 武器）。落としても、次の支給までこの選手の物。</summary>
    private readonly Dictionary<Fighter, Weapon> _offWeapons = [];

    /// <summary><paramref name="fighter"/> の左手の 2 本目の武器（二刀流でなければ null）。</summary>
    public Weapon? OffWeaponOf(Fighter fighter) => _offWeapons.Count > 0 && _offWeapons.TryGetValue(fighter, out var weapon) ? weapon : null;

    /// <summary>選手の席に決めた、左手の 2 本目の武器の種類（無ければ null）。</summary>
    private WeaponKind? OffKindOf(Fighter fighter) =>
        fighter == Player ? _corners.PlayerOffWeapon
        : fighter == Cpu ? _corners.CpuOffWeapon
        : Array.IndexOf(_others, fighter) is >= 0 and var k ? _corners.Others![k].OffWeapon : null;

    /// <summary>二刀流の席の選手の左手へ 2 本目を持たせる（試合の始め・支給）。手が使えない・空いていなければ何もしない。</summary>
    private void ArmOffHand(Fighter fighter)
    {
        // 主の武器に添えている左手（Wields だが、はめても自分の物を握ってもいない）には渡さない。
        if (OffKindOf(fighter) is not { } kind || _leftHanded.Contains(fighter) || fighter.IsDead || fighter.ArmSevered(SupportHand)
            || fighter.Wields(SupportHand) && !fighter.WearsGlove(SupportHand) || !BareHandFree(fighter, SupportHand))
        {
            return;
        }

        if (!_weaponMass.TryGetValue(kind, out var mass))
        {
            mass = Weapon.MassOf(kind);
            _weaponMass[kind] = mass;
        }

        if (!fighter.CanHoldWeapon(SupportHand, mass))
        {
            return;
        }

        TakeOffBareFist(fighter, SupportHand);
        if (OffWeaponOf(fighter) is { } old && _wielders.GetValueOrDefault(old) == fighter)
        {
            _wielders.Remove(old); // 床に落ちた古い 2 本目は、もうこの選手の物ではない
            _wieldHand.Remove(old);
        }

        _offWeapons[fighter] = ArmHand(fighter, kind, SupportHand);
    }

    /// <summary>
    /// <paramref name="fighter"/> が手 <paramref name="hand"/> にはめている物（グローブ・素手の拳・メリケンサック・カタール・籠手。
    /// <see cref="Weapon.IsWorn"/>。はめていなければ null）。
    /// </summary>
    public Weapon? GloveOf(Fighter fighter, Hand hand)
    {
        // 生きた手は、今その手の剛体が握っている物（腕が切れる前の手・生え直す前の古い手にはめた物が、同じ手の名前で床に残っている）。
        if (WornNow(fighter, hand) is { } held)
        {
            return held;
        }

        foreach (var (weapon, holder) in _wielders)
        {
            if (holder == fighter && Weapon.IsWorn(weapon.Kind) && _wieldHand[weapon] == hand)
            {
                return weapon;
            }
        }

        return null;
    }

    /// <summary>
    /// <paramref name="fighter"/> の、武器を握っていない手に、<paramref name="wear"/>（既定はボクセルのグローブ。革はコーナーの色）をはめる。
    /// 拳の打撃は、はめた物と相手の体のボクセル同士の接触（圧力のモデル）で起きる。どれも同じ道を通り、違いはボクセルの形と材質だけ。
    /// </summary>
    public void Wear(Fighter fighter, HandWear wear = HandWear.Glove)
    {
        ArgumentNullException.ThrowIfNull(fighter);
        foreach (var hand in Hands)
        {
            if (fighter.ArmSevered(hand) || fighter.Wields(hand) || fighter.WearsGlove(hand))
            {
                continue;
            }

            _ = WearOn(fighter, wear.Kind(), hand);
        }
    }

    /// <summary>空いている手 <paramref name="hand"/> に <paramref name="kind"/>（はめる物）をはめ、はめた物を返す（<see cref="Wear"/> の 1 つの手）。</summary>
    private Weapon WearOn(Fighter fighter, WeaponKind kind, Hand hand)
    {
        var (worn, mirrored) = CreateHandWorn(fighter, kind, hand);
        PutOn(fighter, worn, hand, mirrored);
        _wielders[worn] = fighter;
        _wieldHand[worn] = hand;
        return worn;
    }

    /// <summary>はめる物 <paramref name="worn"/> を手 <paramref name="hand"/> につなぎ、その形の打つ所を手に覚えさせる。</summary>
    private static void PutOn(Fighter fighter, Weapon worn, Hand hand, bool mirrored)
    {
        var kind = worn.Kind;
        fighter.Wield(hand, worn.Body.BodyId, Weapon.GripOf(kind, mirrored), glove: true, clench: Weapon.ClenchesWrist(kind), closesFist: Weapon.ClosesFist(kind));
        fighter.SetStrikeReach(hand, worn.StrikeReach);
        fighter.SetFistOffset(hand, worn.FistOffset);
        fighter.SetBladeChord(hand, kind == WeaponKind.SickleClaw ? SickleClawShape.Edge(hand) : null);
        if (kind == WeaponKind.SickleClaw)
        {
            worn.Body.Holds = [SickleClawShape.Mount];
        }
    }

    /// <summary>手 <paramref name="hand"/> の所に、はめる物を作る（革はコーナーの色、手の傷は台帳のまま）。つなぐのは呼ぶ側。</summary>
    private (Weapon Worn, bool Mirrored) CreateHandWorn(Fighter fighter, WeaponKind kind, Hand hand)
    {
        var leather = _corners.RedKit(SeatOf(fighter)) ? BoxerAnatomy.RedGlove : BoxerAnatomy.BlueGlove; // 赤・青（追加の席は席かチームの偶奇）
        var mirrored = Weapon.MirroredOn(kind, hand);
        var worn = Weapon.CreateWorn(_world, kind, leather, fighter.GloveCenter(hand), Quaternion.Identity, mirrored);
        if (_handLedgers.TryGetValue((fighter, hand), out var ledger))
        {
            worn.RestoreHand(ledger); // 武器を握っていた手の傷のまま（素手の拳だけ）
        }

        Track(worn);
        return (worn, mirrored);
    }

    /// <summary>
    /// 手 <paramref name="hand"/> の組織が、まだ手に持つ物の上の握る拳（<see cref="GripHand"/>）にある: 放したばかりで、拳の格子が台帳へ戻るのは
    /// その歩の終わり（<see cref="SyncGripHands"/>）。戻る前に素手の拳を作ると、手が 2 つになり、傷も移らない。
    /// </summary>
    private bool HandTissueOnItem(Fighter fighter, Hand hand)
    {
        foreach (var weapon in _weapons)
        {
            if (!Weapon.IsWorn(weapon.Kind) && weapon.GripHandFor(fighter, hand, create: false) is { Occupied: true })
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 切れた・折れた腕の、力の抜けた空の手 <paramref name="hand"/>（武器を握っていた手が、腕が切れた後に武器を放した）に、素手と同じボクセルの拳を
    /// その手の傷のままはめる（<see cref="Fighter.WearOnDeadHand"/>: 腕が切れる前からはめていた拳と同じく、破片の先にぶら下がる）。
    /// 手の組織は持ち主の手なので、斬られ・潰れる材料のまま残る（描画の球で代えない）。台帳はこの拳へ移す（手と一緒に去る）。
    /// </summary>
    private Weapon BareDeadHand(Fighter fighter, Hand hand)
    {
        var (worn, mirrored) = CreateHandWorn(fighter, WeaponKind.Fist, hand);
        _handLedgers.Remove((fighter, hand)); // 傷は拳へ移った（手と一緒に去る）
        fighter.WearOnDeadHand(hand, worn.Body.BodyId, Weapon.GripOf(WeaponKind.Fist, mirrored));
        _wielders[worn] = fighter;
        _wieldHand[worn] = hand;
        return worn;
    }

    /// <summary>
    /// 選手と手ごとの、手の組織の台帳（傷）。素手の拳を外したとき・握る拳が物を放したときに読み直し、次にはめる拳・次に握る拳へ移す:
    /// 手は持ち主の手のままなので、武器を握り替えても傷は残る（<see cref="GripHand"/>）。
    /// </summary>
    private readonly Dictionary<(Fighter Fighter, Hand Hand), BareHandState> _handLedgers = [];

    /// <summary>腕が切れた・折れた（駆動しない）手。生え直したら、古い手の台帳を捨てる（<see cref="SyncGripHands"/>）。</summary>
    private readonly HashSet<(Fighter Fighter, Hand Hand)> _deadHands = [];

    /// <summary>
    /// <paramref name="fighter"/> の手が手に持つ物（剣・刀・棒など）を包んでいる所に、握る拳の格子（<see cref="GripHand"/>: 素手と同じボクセルの手）を置き、
    /// 放した手の拳は物から外す（台帳は <see cref="_handLedgers"/> へ）。握りを滑らせた手は拳を柄に沿って動かす。毎歩、指令を体へ渡した後に呼ぶ。
    /// 拳の位置は握りの関節（<see cref="Fighter.HandGripOn"/>）から決まり、物理の拘束は変えない。
    /// </summary>
    private void SyncGripHands(Fighter fighter)
    {
        Span<(int Body, float X)?> on = [fighter.HandGripOn(Hand.Left), fighter.HandGripOn(Hand.Right)];
        Span<float> grips = stackalloc float[2];
        Span<float> wrists = stackalloc float[2];
        Span<int> slot = stackalloc int[2];
        foreach (var weapon in _weapons)
        {
            if (Weapon.IsWorn(weapon.Kind))
            {
                continue;
            }

            var body = weapon.Body.BodyId;
            var count = 0;
            foreach (var hand in Hands)
            {
                slot[(int)hand] = -1;
                if (on[(int)hand] is { } grip && grip.Body == body)
                {
                    slot[(int)hand] = count;
                    grips[count++] = grip.X;
                }
            }

            if (count == 0 && weapon.GripHandFor(fighter, Hand.Left, create: false) is null && weapon.GripHandFor(fighter, Hand.Right, create: false) is null)
            {
                continue; // この人の手が触れたことの無い物（毎歩、全ての物を見るので早く抜ける）
            }

            if (weapon.Firearm is { } gun)
            {
                SyncGunHands(fighter, weapon, gun, slot);
                NoteHolds(weapon);
                continue;
            }

            var along = !Weapon.HeldFromAbove(weapon.Kind); // 上から添える握りでない物は前の握りの手（AlongGripHand）
            if (count > 0)
            {
                PlaceHands(weapon.Kind, grips[..count], wrists[..count]);
            }

            foreach (var hand in Hands)
            {
                var index = slot[(int)hand];
                var gripHand = weapon.GripHandFor(fighter, hand, create: index >= 0);
                if (gripHand is null)
                {
                    continue;
                }

                if (index < 0)
                {
                    if (gripHand.Occupied)
                    {
                        _handLedgers[(fighter, hand)] = gripHand.Empty();
                    }

                    continue;
                }

                var center = HandCenterAt(weapon.Kind, wrists[index]);
                gripHand.GripLocal = Weapon.HandleAxisOf(weapon.Kind) with { X = grips[index] };
                if (!gripHand.Occupied)
                {
                    gripHand.Cavity = CavityOf(weapon, hand, gunSupport: false);
                    var ledger = _handLedgers.GetValueOrDefault((fighter, hand)) ?? new BareHandState();
                    var radius = Weapon.HandleRadiusAt(weapon.Kind, grips[index]);
                    if (along)
                    {
                        gripHand.Fill(ledger, AlongGripHand.Pose, AlongGripHand.Held(radius), center);
                    }
                    else
                    {
                        gripHand.Fill(ledger, GripHand.Pose, GripHand.Held(radius), center, GripHand.Placement(hand, Weapon.HandleObliqueOf(weapon.Kind)));
                    }
                }
                else
                {
                    gripHand.MoveTo(center);
                }
            }

            NoteHolds(weapon);
        }

        // 握る手の組織の質量は前腕へ（手首の腕側。物の質量には足さない）。握っていない・手が無ければ 0。
        if (fighter.Voxels is { } voxels)
        {
            foreach (var hand in Hands)
            {
                var mass = 0f;
                var at = Vector3.Zero;
                foreach (var weapon in _weapons)
                {
                    if (!Weapon.IsWorn(weapon.Kind) && weapon.GripHandFor(fighter, hand, create: false) is { Occupied: true } gripHand)
                    {
                        mass = Weapon.MassOf(gripHand.Body.Grid);
                        at = gripHand.Body.GridToWorld().Translation;
                        break;
                    }
                }

                voxels.SetHandMass(fighter.ForearmId(hand), mass, at);
                fighter.KeepWristStiffness(hand, voxels.HandInertiaRatio(fighter.ForearmId(hand)));
            }
        }

        // 切り落とされた腕の手の傷は、その手と一緒に去る: 力の抜けた手が物を放したら、台帳は次の歩にその手へはめる素手の拳へ移る（BareDeadHand）。
        // 手が削り取られた・腕が生え直した（新しい手）なら、古い手の台帳は捨てる。力の抜けた手がまだ握っている拳は、上で物に残っている。
        foreach (var hand in Hands)
        {
            var key = (fighter, hand);
            if (fighter.ArmSevered(hand))
            {
                _deadHands.Add(key);
                if (fighter.HandLost(hand))
                {
                    _handLedgers.Remove(key);
                }
            }
            else if (_deadHands.Remove(key))
            {
                _handLedgers.Remove(key);
            }
        }
    }

    /// <summary>はめていた素手の拳 <paramref name="worn"/> の手の傷を、選手 <paramref name="fighter"/> の手 <paramref name="hand"/> の台帳へ読み直す。</summary>
    private void KeepHandLedger(Fighter fighter, Hand hand, Weapon worn)
    {
        if (worn.Kind == WeaponKind.Fist && worn.HandState is { } state)
        {
            _handLedgers[(fighter, hand)] = state.Capture(worn.Body.Grid);
        }
    }

    /// <summary>両手持ちで、利き手に添えて下を握る手。</summary>
    public const Hand SupportHand = Hand.Left;

    /// <summary>直近の <see cref="Step"/> で、休みに武器を支給された選手と武器の種類（中継の記録 <c>weapon_supplied</c>）。</summary>
    public List<WeaponSupplyEvent> RecentSupplies { get; } = [];

    /// <summary>選手ごとの、最後に武器を支給した休み（その休みの前のラウンドの番号）。1 回の休みに 1 本まで。</summary>
    private readonly Dictionary<Fighter, int> _suppliedAfterRound = [];

    /// <summary>選手ごとの、この試合で武器を支給した回数（<see cref="FighterSense.SelfSupplies"/>）。</summary>
    private readonly Dictionary<Fighter, int> _supplies = [];

    /// <summary>武器の種類ごとの質量 [kg]（支給する前に、手が保持できるかを見るため。作る物と同じ格子・同じ式）。</summary>
    private readonly Dictionary<WeaponKind, float> _weaponMass = [];

    /// <summary>手から外した素手の拳を置いておく所（リング・部屋から遠い下。動かない物にして、何にも触れない）。</summary>
    private static readonly Vector3 RetiredAt = new(0f, -100f, 0f);

    /// <summary>
    /// 休みの間の武器の支給（<see cref="MatchRules.ResupplyWeapons"/>）: 試合の始めに武器を持っていた選手が、今その武器を握っていない（落とした・
    /// 折れて捨てた・手を失った）とき、その手が武器を保持できれば（<see cref="Fighter.CanHoldWeapon"/>: 力の抜けていく手が武器を落とすのと同じ式）、
    /// 同じ種類の新しい武器を、試合の始めと同じ手順（<see cref="Arm"/>）で手に持たせる。休みの間は何度でも調べ、1 回の休みに 1 本まで。
    /// 床の古い武器・折れた武器はそのまま残す（握っていた人の物ではなくなる）。
    /// </summary>
    private void ResupplyWeapons()
    {
        Resupply(Player, _corners.PlayerWeapon, _corners.PlayerTwoHanded);
        Resupply(Cpu, _corners.CpuWeapon, _corners.CpuTwoHanded);
        for (var k = 0; k < _others.Length; k++)
        {
            Resupply(_others[k], _corners.Others![k].Weapon, _corners.Others[k].TwoHanded);
        }

        foreach (var fighter in _fighters)
        {
            // 二刀流の左手: 主の武器と同じく、握っていなければ新しい物を 1 回の休みに 1 本まで。
            if (OffKindOf(fighter) is not null && !HoldsOffWeapon(fighter) && _offSuppliedAfterRound.GetValueOrDefault(fighter, -1) != MatchRound)
            {
                ArmOffHand(fighter);
                if (HoldsOffWeapon(fighter))
                {
                    _offSuppliedAfterRound[fighter] = MatchRound;
                }
            }
        }
    }

    private readonly Dictionary<Fighter, int> _offSuppliedAfterRound = [];

    /// <summary>左手に 2 本目の武器を今握っているか。</summary>
    private bool HoldsOffWeapon(Fighter fighter) => OffWeaponOf(fighter) is { } weapon && HolderOf(weapon) == fighter;

    private void Resupply(Fighter fighter, WeaponKind? kind, bool twoHanded)
    {
        if (kind is not { } weaponKind || fighter.IsDead || fighter.Wields(WeaponHand) || HasFloatingHomeWeapon(fighter)
            || (_suppliedAfterRound.TryGetValue(fighter, out var round) && round == MatchRound))
        {
            return;
        }

        if (!_weaponMass.TryGetValue(weaponKind, out var mass))
        {
            mass = Weapon.MassOf(weaponKind);
            _weaponMass[weaponKind] = mass;
        }

        if (!fighter.CanHoldWeapon(WeaponHand, mass) || !BareHandFree(fighter, WeaponHand))
        {
            return;
        }

        // 添える手だけに残った古い武器（主の手の握る所が削れて無くなった）は放す: 1 人が 2 本を持たない。
        if (fighter.WieldedBody(SupportHand) is not null && !fighter.WearsGlove(SupportHand) && !HoldsOffWeapon(fighter))
        {
            LetGo(fighter, SupportHand, otherLetsGoToo: true);
            SyncGripHands(fighter);
        }

        // 両手持ちの武器は、主の手が保持できれば支給する。添える手は、使えて空いていれば今までどおり添えに行く。
        var both = twoHanded && !fighter.ArmSevered(SupportHand) && !fighter.Wields(SupportHand) && BareHandFree(fighter, SupportHand);
        TakeOffBareFist(fighter, WeaponHand);
        if (both)
        {
            TakeOffBareFist(fighter, SupportHand);
        }

        // 床に落ちた古い武器は、もうこの選手の物ではない（WeaponOf が古い武器を返さない）。
        foreach (var old in _wielders.Where(w => w.Value == fighter && !Weapon.IsWorn(w.Key.Kind) && w.Key != OffWeaponOf(fighter)).Select(w => w.Key).ToList())
        {
            _wielders.Remove(old);
            _wieldHand.Remove(old);
        }

        if (FloatsFor(fighter, weaponKind))
        {
            FloatWeapon(fighter, weaponKind);
        }
        else
        {
            Arm(fighter, weaponKind, both);
        }

        _suppliedAfterRound[fighter] = MatchRound;
        _supplies[fighter] = _supplies.GetValueOrDefault(fighter) + 1;
        RecentSupplies.Add(new WeaponSupplyEvent(fighter, weaponKind));
    }

    /// <summary>手 <paramref name="hand"/> が、何もはめていないか、素手の拳（<see cref="WeaponKind.Fist"/>）だけをはめている（外して武器を握れる）。</summary>
    private bool BareHandFree(Fighter fighter, Hand hand) => !fighter.WearsGlove(hand) || WornNow(fighter, hand)?.Kind == WeaponKind.Fist;

    /// <summary>
    /// 手 <paramref name="hand"/> が今はめている物（手の剛体が握っている物）。腕が切れる前にはめていた物は、力の抜けた古い手に付いたまま
    /// 同じ手の名前で残っているので、<see cref="GloveOf"/> の最初の 1 つではなく、今握っている剛体で選ぶ。
    /// </summary>
    private Weapon? WornNow(Fighter fighter, Hand hand)
    {
        var held = fighter.WieldedBody(hand);
        foreach (var (weapon, holder) in _wielders)
        {
            if (holder == fighter && Weapon.IsWorn(weapon.Kind) && weapon.Body.BodyId == held)
            {
                return weapon;
            }
        }

        return null;
    }

    /// <summary>
    /// 手にはめた素手の拳を外す（武器を握る前）。素手の拳はボクセルの手の形で、手から外れたら体の一部ではないので、世界から片付ける:
    /// 剛体を消す口が無いので、動かない物にして遠い下へ置き、武器の一覧から外す（近道: docs/DEBT.md「VFC の再生と武器の支給」）。
    /// </summary>
    private void TakeOffBareFist(Fighter fighter, Hand hand)
    {
        if (!fighter.WearsGlove(hand) || WornNow(fighter, hand) is not { } worn || fighter.DeadHandOn(worn.Body.BodyId) is not null)
        {
            return;
        }

        KeepHandLedger(fighter, hand, worn);
        fighter.Unwield(hand);
        Retire(worn);
    }

    /// <summary>手から外れた素手の拳を世界から片付ける（剛体を消す口が無いので、動かない物にして遠い下へ置き、武器の一覧から外す）。</summary>
    private void Retire(Weapon worn)
    {
        _weapons.Remove(worn);
        _wielders.Remove(worn);
        _wieldHand.Remove(worn);
        _reach.Remove(worn);
        _weaponCooldown.Remove(worn);
        _selfCooldown.Remove(worn);
        _world.MakeKinematic(worn.Body.BodyId);
        _world.SetKinematicPose(worn.Body.BodyId, RetiredAt);
    }

    /// <summary>
    /// 力の抜けた手にはめていた物が、手から外れた（折れた骨がつながったか添え木を当てて、力の抜けた手の握りを放した: <c>Fighter.RejoinPiece</c>）なら、手に戻す。
    /// グローブなどのはめる物は、紐で留めたまま同じ手にあるので、同じ物をその手にはめ直す。素手の拳は、
    /// その傷を台帳へ読み直して拳を片付ける: 手はまだその腕の先にあるので、拳は次にはめる拳（生きた手・まだ力の抜けた手）が同じ傷のまま引き継ぐ
    /// （外れた拳を床に残すと、手が 2 つになり傷も移らない）。手そのものが削り取られた（<see cref="Fighter.HandLost"/>）・生え直す前の古い手
    /// （床の破片に付いたまま: <see cref="Fighter.DeadHandOn"/>）は、そのまま残す。
    /// </summary>
    private void TakeBackLooseWear(Fighter fighter)
    {
        List<(Weapon Worn, Hand Hand)>? loose = null;
        foreach (var (worn, holder) in _wielders)
        {
            if (holder == fighter && Weapon.IsWorn(worn.Kind) && _wieldHand.TryGetValue(worn, out var hand) && !fighter.HandLost(hand)
                && fighter.WieldedBody(hand) != worn.Body.BodyId && fighter.DeadHandOn(worn.Body.BodyId) is null)
            {
                (loose ??= []).Add((worn, hand));
            }
        }

        if (loose is null)
        {
            return;
        }

        foreach (var (worn, hand) in loose)
        {
            if (worn.Kind != WeaponKind.Fist)
            {
                if (fighter.TakeLooseWear(worn.Body.BodyId) && !fighter.ArmSevered(hand) && fighter.WieldedBody(hand) is null)
                {
                    PutOn(fighter, worn, hand, Weapon.MirroredOn(worn.Kind, hand));
                }

                continue;
            }

            KeepHandLedger(fighter, hand, worn);
            Retire(worn);
        }
    }

    /// <summary>
    /// 片手で握ったこん棒に、持たない手（<see cref="SupportHand"/>）を添えて両手持ちにする（<paramref name="twoHanded"/> = true）／添えた手を放して片手に戻す
    /// （試合の途中の持ち替え、2026-12-13、ラボの片手 ↔ 両手のこん棒 W6）。持つ手は握りの端のまま、添える手はその少し上（頭の側、<c>HandSpacing</c>）を握りに行き、
    /// 拳が <see cref="FighterTuning.SupportGripReach"/> まで近づいたら玉継手でつながる（<see cref="Fighter.Support"/>）。放すと持つ手の手首のバネは片手の割合に戻る。
    /// すでにその持ち方なら何もしない。持ち替えを<b>いつ</b>するかはこの口を呼ぶ側（ボット・台本）が決める（今のボットは呼ばない: 判断は未決）。
    /// </summary>
    public void Regrip(Fighter fighter, bool twoHanded)
    {
        ArgumentNullException.ThrowIfNull(fighter);
        if (_wielders.FirstOrDefault(p => p.Value == fighter && Weapon.HandlingOf(p.Key.Kind) == WeaponKind.WoodenClub && _wieldHand[p.Key] == WeaponHand).Key is not { } club)
        {
            throw new InvalidOperationException("片手で握ったこん棒がありません。");
        }

        var supporting = fighter.BladeSupportGripOf(WeaponHand) is not null; // 握りに向かっている間も「添えている」
        if (twoHanded == supporting)
        {
            return;
        }

        if (twoHanded)
        {
            if (fighter.ArmSevered(SupportHand) || fighter.Wields(SupportHand) || !BareHandFree(fighter, SupportHand))
            {
                throw new InvalidOperationException("添える手が切り落とされているか、もう何かを握っているか、グローブ以外をはめています。");
            }

            TakeOffBareFist(fighter, SupportHand); // 添える手は素手の拳（グローブ）を外して握りに行く（Arm の両手持ちと同じ）
            fighter.Support(SupportHand, WeaponHand, Weapon.TwoHandGripsOf(club.Kind).Top);
            SyncGripHands(fighter);
        }
        else
        {
            fighter.LetGoSupport(SupportHand);
        }
    }

    /// <summary>
    /// <paramref name="fighter"/> の右手のグローブを外し、<paramref name="kind"/> の武器を握らせる（<see cref="Fighter.Wield"/>）。
    /// <paramref name="twoHanded"/> なら左手のグローブも外し、右手の下（握りの端の側）に添えさせる（<see cref="Fighter.Support"/>。
    /// 左手は握りに届いたときに握る）。握った本人の体とは、ボクセルでも当たらない。
    /// </summary>
    public Weapon Arm(Fighter fighter, WeaponKind kind, bool twoHanded = false)
    {
        ArgumentNullException.ThrowIfNull(fighter);
        if (fighter.ArmSevered(WeaponHand) || fighter.Wields(WeaponHand) || (twoHanded && (fighter.ArmSevered(SupportHand) || fighter.Wields(SupportHand))))
        {
            throw new InvalidOperationException("武器を握る手が切り落とされているか、もう何かを握っています。");
        }

        if (twoHanded && !Weapon.CanTwoHand(kind))
        {
            throw new ArgumentException($"{Weapon.NameOf(kind)} は両手で握れません（握りは片手ぶんの長さ）。", nameof(kind));
        }

        var weapon = AddWeapon(kind, fighter.GloveCenter(WeaponHand), Quaternion.Identity);
        if (twoHanded)
        {
            var (top, bottom) = Weapon.TwoHandGripsOf(kind);
            var home = (Main: top.X, Support: bottom.X);
            if (Weapon.SlideSpanOf(kind) is { } span)
            {
                // 握る所が端に寄った長柄は、重心（武器のローカルの原点）をはさんで持ち上げ、両手で握れてから端へ滑らせる: 端だけを片手で持つと、
                // 重い物（偃月刀 6 kg・鉄棒 7 kg）は先が落ちて、左手が一度も柄に届かない。
                var (low, high) = (MathF.Min(top.X, bottom.X), MathF.Max(top.X, bottom.X));
                var shift = new Vector3(Math.Clamp(-0.5f * (low + high), span.Min - low, span.Max - high), 0f, 0f);
                (top, bottom) = (top + shift, bottom + shift);
            }

            fighter.Wield(WeaponHand, weapon.Body.BodyId, top, slideSpan: Weapon.SlideSpanOf(kind), fromAbove: Weapon.HeldFromAbove(kind), oblique: Weapon.HandleObliqueOf(kind), gripRadius: Weapon.HandleRadiusAt(kind, top.X));
            fighter.Support(SupportHand, WeaponHand, bottom, Weapon.SupportTurnOf(kind));
            if (top.X != home.Main)
            {
                fighter.SlideGripsTo(WeaponHand, home.Main, home.Support);
            }
        }
        else
        {
            fighter.Wield(WeaponHand, weapon.Body.BodyId, Weapon.GripOf(kind), slideSpan: Weapon.SlideSpanOf(kind), clench: true, fromAbove: Weapon.HeldFromAbove(kind), oblique: Weapon.HandleObliqueOf(kind), gripRadius: Weapon.IsWorn(kind) ? 0f : Weapon.HandleRadiusAt(kind, Weapon.GripOf(kind).X)); // はめる物は柄を握らないので 0。片手で握る柄（片手剣・片手のこんぼう）は握り込んだ手首
        }

        return Hold(fighter, weapon, WeaponHand);
    }

    /// <summary><paramref name="hand"/> の手だけに <paramref name="kind"/> を片手で握らせる（両手に 1 本ずつ持つ主審の旗）。</summary>
    private Weapon ArmHand(Fighter fighter, WeaponKind kind, Hand hand)
    {
        var weapon = AddWeapon(kind, fighter.GloveCenter(hand), Quaternion.Identity);
        fighter.Wield(hand, weapon.Body.BodyId, Weapon.GripOf(kind), clench: true, gripRadius: Weapon.HandleRadiusAt(kind, Weapon.GripOf(kind).X));
        return Hold(fighter, weapon, hand);
    }

    /// <summary>生成した武器を <paramref name="hand"/> が握ったことにし、構えへ追いつくまで本人に当てない。</summary>
    private Weapon Hold(Fighter fighter, Weapon weapon, Hand hand)
    {
        _wielders[weapon] = fighter;
        _wieldHand[weapon] = hand;
        SyncGripHands(fighter); // 握った手の拳（素手と同じボクセルの手）を柄の上へ
        if (MarkSpawnOverlaps(weapon, fighter) > 0)
        {
            // 体に重ねて置いた武器だけ: 構えへ追いつくまで本人に当てない（重ならずに置いた片手の棍棒・剣は今まで通り）。組は時間が来たら数え直す。
            _spawnOverlaps.RemoveWhere(pair => pair.Weapon == weapon);
            _spawnGrace[weapon] = _tuning.SpawnWeaponSettleSeconds;
        }

        return weapon;
    }

    /// <summary>
    /// 生成した武器の、握った本人の体に当たらない残りの時間 [s]（<see cref="FighterTuning.SpawnWeaponSettleSeconds"/> から数える）。
    /// 武器は生成で T 字の腕の先に前腕の向きで置かれ（両手で握る六尺棒は両手の握りの間が胸・首・上腕を横切る）、腕が構えへ下りる間に
    /// 刃・棒が自分の胸を掃く。この重なりと掃きは生成の書き込みが作ったもので、近づいて打った打撃ではない。最初の歩で自分の胸と頭を削り、
    /// 首を折って開始 0 秒で死ぬことがあった（2026-11-20）。時間が来たら、まだ重なっている組だけを <see cref="_spawnOverlaps"/> へ移す。
    /// </summary>
    private readonly Dictionary<Weapon, float> _spawnGrace = [];

    /// <summary>
    /// 構えに追いついた時点で、まだ握った本人の部位に重なっている（近い）（武器 × 部位の格子）の組。一度離れるまで当たらない（<see cref="SpawnHeld"/>）。
    /// 離れた後は今まで通り自分の体にも当たる。
    /// </summary>
    private readonly HashSet<(Weapon Weapon, VoxelBody Part)> _spawnOverlaps = [];

    /// <summary>生成の免除がまだ残っている数（構えへ移る途中の武器 ＋ まだ離れていない組。テスト用: 構えに入って離れれば 0 になり、自分の体にも当たるようになる）。</summary>
    internal int SpawnOverlapCount => _spawnGrace.Count + _spawnOverlaps.Count;

    /// <summary>生成した武器 <paramref name="weapon"/> と、握った本人 <paramref name="holder"/> の部位のうち、格子を囲む箱が重なっている組を覚える。覚えた組の数を返す。</summary>
    private int MarkSpawnOverlaps(Weapon weapon, Fighter holder)
    {
        var marked = 0;
        var parts = new List<VoxelPart>();
        holder.Voxels?.AddContactParts(parts);
        foreach (var part in parts)
        {
            if (!IsGripping(holder, part.Body.BodyId) && GridBoxesOverlap(weapon, part.Body) && _spawnOverlaps.Add((weapon, part.Body)))
            {
                marked++;
            }
        }

        return marked;
    }

    /// <summary>
    /// 武器 <paramref name="weapon"/> と、生成で重ねて置かれた部位 <paramref name="part"/> の組がまだ当たらない組か（この歩は当てない）。
    /// <paramref name="separated"/> は、もう離れたので組を忘れてよいか（離れた歩も当てない: 接触は歩の前から後へ掃くので、歩の前の重なった
    /// 姿勢から掃くと重なりを打撃に数える。次の歩から当たる）。忘れるのは呼ぶ側が、その部位まで解き終えたとき（何も書き換えない問い合わせ）。
    /// </summary>
    private bool SpawnHeld(Weapon weapon, VoxelBody part, out bool separated)
    {
        var held = _spawnOverlaps.Contains((weapon, part));
        separated = held && !GridBoxesOverlap(weapon, part);
        return held;
    }

    /// <summary>
    /// 武器のどれかの格子を囲む箱と、部位の格子を囲む箱が、今の姿勢で重なっているか、<see cref="FighterTuning.SpawnWeaponClearance"/> より近いか
    /// （部位の箱をその分だけ広げて <see cref="OrientedBox"/> で調べる）。
    /// </summary>
    private bool GridBoxesOverlap(Weapon weapon, VoxelBody part)
    {
        var p = _world.GetState(part.BodyId);
        var partCenter = p.Position + Vector3.Transform(part.GridCenterLocal, p.Orientation);
        var partHalf = part.Grid.HalfExtents + new Vector3(_tuning.SpawnWeaponClearance);
        for (var i = 0; i < weapon.Grids.Count; i++)
        {
            if (weapon.IsHandGrid(i))
            {
                continue; // 握る拳は持ち主の体を打たない（構えた拳はいつも体の近く: 数えると刃が本人に当たらない時間が延びる）
            }

            var grid = weapon.Grids[i];
            var w = _world.GetState(grid.BodyId);
            var gridCenter = w.Position + Vector3.Transform(grid.GridCenterLocal, w.Orientation);
            if (OrientedBox.Overlaps(gridCenter, w.Orientation, grid.Grid.HalfExtents, partCenter, p.Orientation, partHalf))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 握っていない手 <paramref name="hand"/> が <see cref="HandCommand.Grip"/> を押しているとき、手が柄の近く（<see cref="FighterTuning.WeaponGraspReach"/>）に
    /// あれば握る（グリップで持つ。VR の手。ボットと従来の操作は Grip を出さないので、ここへ来ない）:
    /// <list type="bullet">
    /// <item>自分がもう一方の手で握っている武器があれば、その武器に添える（両手持ち）。握る所は、先に握っている手から柄頭の側へ
    /// 両手の通常の間隔（<see cref="Bots.FormSwordsman.Spacing"/> × 腕の長さ。柄の端まで）。</item>
    /// <item>なければ、床に落ちている（誰も握っていない）武器を、鍔に近い握り（<see cref="Weapon.GripOf"/>）で拾う。左手だけでも持てる。</item>
    /// </list>
    /// 握る前に手にはめていた素手の拳は外す（<see cref="RetireWorn"/>）。
    /// </summary>
    private void TryGraspWeapon(Fighter self, Hand hand)
    {
        // 素手の拳（放した後の空いた手）は外して握れる。グローブ・はめ物（拳の試合）をはめた手は握れない。
        if (_weapons.Count == 0 || self.Wields(hand) || self.ArmSevered(hand) || self.IsHolding(hand)
            || (GloveOf(self, hand) is { } worn && worn.Kind != WeaponKind.Fist))
        {
            return;
        }

        var fist = self.GloveCenter(hand);
        var reach = _tuning.WeaponGraspReach;
        Weapon? own = null;
        foreach (var (weapon, holder) in _wielders)
        {
            if (holder == self && !Weapon.IsWorn(weapon.Kind) && HolderOf(weapon) == self)
            {
                own = weapon;
                break;
            }
        }

        if (own is not null)
        {
            TryAddSupport(self, hand, own, fist, reach);
            return;
        }

        Weapon? best = null;
        var bestDistance = _tuning.FloorGraspReach; // 床の物は遠めから握れる（握った関節のバネが物を手へ引き寄せる。DEBT「拾える物」(12)）
        var bestGrip = Vector3.Zero;
        foreach (var weapon in _weapons)
        {
            if (Weapon.IsWorn(weapon.Kind) || Weapon.IsFixture(weapon.Kind) || weapon.IsPiece || OwnerOf(weapon) is not null || !MayPickUp(self, weapon.Kind))
            {
                continue; // はめ物・会場の備え付け（鉄球・壁とその破片）・折れた先（握る所の座標が当てはまらない）・誰かが（切れた手でも）握っている物は拾えない
            }

            var (grip, distance) = GraspPoint(weapon, fist);
            if (distance <= bestDistance && HasCellsToHold(weapon, hand, grip))
            {
                best = weapon;
                bestDistance = distance;
                bestGrip = grip;
            }
        }

        if (best is null)
        {
            return;
        }

        GraspLoose(self, hand, best, bestGrip);
    }

    /// <summary>誰も握っていない武器 <paramref name="best"/> を、空いた手 <paramref name="hand"/> が <paramref name="bestGrip"/> で今の向きのまま握る（床から拾う・投げられた物を受ける）。</summary>
    private void GraspLoose(Fighter self, Hand hand, Weapon best, Vector3 bestGrip)
    {
        RetireWorn(self, hand);
        Unfloat(best);
        var kind = best.Kind;
        self.Grasp(hand, best.Body.BodyId, bestGrip, Weapon.CanTwoHand(kind), SlideSpanLeft(best), Weapon.HeldFromAbove(kind), Weapon.HandleObliqueOf(kind), Weapon.HandleRadiusAt(kind, bestGrip.X));
        _wielders[best] = self;
        _wieldHand[best] = hand;
        SyncGripHands(self);
    }

    /// <summary>
    /// 銃を握る手の格子を置く: 引き金の手は握り、添える手は添える点（先台と一緒に動く）。添える手は柄の向きが違うので、手形ごと回して置く。
    /// </summary>
    private void SyncGunHands(Fighter fighter, Weapon weapon, Firearm gun, ReadOnlySpan<int> slot)
    {
        foreach (var hand in Hands)
        {
            var on = slot[(int)hand] >= 0;
            if (weapon.GripHandFor(fighter, hand, create: on) is not { } gripHand)
            {
                continue;
            }

            if (!on)
            {
                if (gripHand.Occupied)
                {
                    _handLedgers[(fighter, hand)] = gripHand.Empty();
                }

                continue;
            }

            // 力の抜けた手は、継手のある所（握りか、添える点か）に置く。
            var main = fighter.DeadGripPoint(hand, weapon.Body.BodyId) is { } dead
                ? Vector3.DistanceSquared(dead, gun.Spec.Grip) < Vector3.DistanceSquared(dead, gun.Spec.Support)
                : hand == HandOf(weapon) && AtGrip(fighter, hand, gun.Spec);
            var center = GunHandCenter(gun, main);
            gripHand.Cavity = CavityOf(weapon, hand, gunSupport: !main);
            gripHand.GripLocal = center;
            if (gripHand.Occupied)
            {
                gripHand.MoveTo(center);
                continue;
            }

            var ledger = _handLedgers.GetValueOrDefault((fighter, hand)) ?? new BareHandState();
            var place = GripHand.Placement(hand, 0f);
            var turn = gun.Spec.SupportTurn;
            gripHand.Fill(ledger, GripHand.Pose, main ? GripHand.Held(gun.Spec.HandleRadius) : _ => false, center, main ? place : p => Vector3.Transform(place(p), turn));
        }
    }

    /// <summary>自分が握っている武器 <paramref name="weapon"/> に、空いた手 <paramref name="hand"/> を添える（<see cref="TryGraspWeapon"/>）。</summary>
    private void TryAddSupport(Fighter self, Hand hand, Weapon weapon, Vector3 fist, float reach)
    {
        var kind = weapon.Kind;
        var main = HandOf(weapon);
        if (hand == main || !Weapon.CanTwoHand(kind) || self.WieldedGrip(main) is not { } mainGrip)
        {
            return;
        }

        if (weapon.Firearm is { } gun)
        {
            // 銃: 添える点は 1 つ（拳銃の握った手の前・先台・被筒）で、柄の軸の上には無い。
            var at = GunHandCenter(gun, main: false);
            var toWorld = weapon.Body.GridToWorld();
            if (!AtGrip(self, main, gun.Spec))
            {
                if (Vector3.Distance(fist, Vector3.Transform(gun.Spec.Grip, toWorld)) <= reach && HasCellsToHold(weapon, hand, gun.Spec.Grip))
                {
                    TakeGrip(self, hand, main, weapon, gun.Spec, at);
                }

                return;
            }

            if (Vector3.Distance(fist, Vector3.Transform(at, toWorld)) <= reach && HasCellsToHold(weapon, hand, at))
            {
                RetireWorn(self, hand);
                self.Support(hand, main, at, gun.Spec.SupportTurn);
            }

            return;
        }

        var (top, bottom) = Weapon.TwoHandGripsOf(kind);
        var low = MathF.Min(top.X, bottom.X);
        var high = MathF.Max(top.X, bottom.X);
        var spacing = Bots.FormSwordsman.Handles(kind) ? Bots.FormSwordsman.Spacing(kind) * self.ArmReach : Weapon.HandSpacing;
        var toPommel = MathF.Sign(bottom.X - top.X);
        var x = Math.Clamp(mainGrip.X + (toPommel * spacing), low, high);
        if (MathF.Abs(x - mainGrip.X) < 1e-3f)
        {
            x = Math.Clamp(mainGrip.X - (toPommel * spacing), low, high); // 先に握った手が柄頭の端にある（棍棒の片手の握り）: 反対の側へ添える
        }

        // 手が柄（握れる区間）のどこかの近くにあるか。
        var s = _world.GetState(weapon.Body.BodyId);
        var axis = Vector3.Transform(Vector3.UnitX, s.Orientation);
        var offAxis = Weapon.HandleAxisOf(kind); // 柄の芯の Y・Z（椅子の柱だけが軸からずれている）
        var origin = s.Position + Vector3.Transform(offAxis, s.Orientation);
        var along = Math.Clamp(Vector3.Dot(fist - origin, axis), low, high);
        if (Vector3.Distance(fist, origin + (axis * along)) > reach || !HasCellsToHold(weapon, hand, new Vector3(x, 0f, 0f), mainGrip.X))
        {
            return;
        }

        RetireWorn(self, hand);
        self.Support(hand, main, offAxis + new Vector3(x, 0f, 0f));
    }

    /// <summary>
    /// 手 <paramref name="hand"/> にはめている素手の拳（<see cref="BareFreeHands"/> がはめた物）を外す。物理の世界から剛体は消せないので、
    /// 関節を外し、手の管理（武器の一覧・握っている手の表）から外して、遠く（床の下）に動かない物として置く。
    /// </summary>
    private void RetireWorn(Fighter self, Hand hand)
    {
        if (GloveOf(self, hand) is not { } worn)
        {
            return;
        }

        KeepHandLedger(self, hand, worn);
        self.Unwield(hand);
        self.SetStrikeReach(hand, null);
        self.SetFistOffset(hand, null);
        var id = worn.Body.BodyId;
        _world.MakeKinematic(id);
        _world.SetKinematicPose(id, new Vector3(0f, -RetiredWornDepth, 0f), Quaternion.Identity);
        _wielders.Remove(worn);
        _wieldHand.Remove(worn);
        _weapons.Remove(worn);
        _fullReach.Remove(worn);
        _weaponCooldown.Remove(worn);
        _selfCooldown.Remove(worn);
    }

    /// <summary>武器を握る手から外した素手の拳を置く深さ [m]（床の下。物理の世界から剛体を消せないので、遠くへ動かない物として置く）。</summary>
    private const float RetiredWornDepth = 1000f;

    /// <summary>
    /// <see cref="Sense"/> に、握った武器の見え方を足したもの: 自分が武器を握っているか、相手の武器の握り・先・先の速度。
    /// </summary>
    private FighterSense ArmedSense(Fighter self, Fighter opponent)
        => self.Sight != VisionState.Healthy && _perceived.TryGetValue(self, out var sense) ? sense : RawArmedSense(self, opponent); // 両目が無事なら遅れもぶれも無い: 今の状態をそのまま渡す（見えが傷んだときだけ、1 歩ごとに更新した遅れ・ぶれの写しを使う）

    private readonly Dictionary<Fighter, VisionPerception> _perception = [];
    private readonly Dictionary<Fighter, FighterSense> _perceived = [];

    private void UpdatePerception(float dt)
    {
        foreach (var self in _fighters)
        {
            if (!_perception.TryGetValue(self, out var filter))
            {
                filter = new VisionPerception(_seed ^ (_round * 397) ^ (0x1357 + (SeatOf(self) * 0x1111))); // 赤 0x1357・青 0x2468・追加の席はその先
                _perception.Add(self, filter);
            }
            var raw = RawArmedSense(self, TargetOf(self));
            _perceived[self] = filter.Update(raw, self.Sight, dt);
        }
    }

    /// <summary>
    /// <paramref name="self"/> の手に取れる物の見え方（<see cref="Grab.PropSense"/>）: 自分が握っている手に持つ物、無ければ胸からいちばん近い誰も握っていない物。
    /// はめる物・折れた破片は数えない。物が無ければ null。<paramref name="oneHanded"/> なら、片手で扱う物（両手の握りを持たない: 皿・コップ・瓶）だけから探す（会場の NPC）。
    /// </summary>
    private Grab.PropSense? PropSenseOf(Fighter self, bool oneHanded = false)
    {
        if (_weapons.Count == 0)
        {
            return null;
        }

        Weapon? best = null;
        var bestDistance = float.PositiveInfinity;
        var held = false;
        foreach (var weapon in _weapons)
        {
            if (Weapon.IsWorn(weapon.Kind) || weapon.IsPiece || Weapon.IsFixture(weapon.Kind) || (oneHanded && (!Weapon.IsProp(weapon.Kind) || Weapon.CanTwoHand(weapon.Kind))))
            {
                continue;
            }

            var owner = OwnerOf(weapon);
            if (owner == self && HolderOf(weapon) == self)
            {
                best = weapon;
                held = true;
                break;
            }

            if (owner is not null)
            {
                continue;
            }

            if (HoldPoint(weapon) is not { } point)
            {
                continue;
            }

            var s = _world.GetState(weapon.Body.BodyId);
            var distance = Vector3.Distance(self.ChestPosition, s.Position + Vector3.Transform(point, s.Orientation));
            if (distance < bestDistance)
            {
                best = weapon;
                bestDistance = distance;
            }
        }

        if (best is null)
        {
            return null;
        }

        var state = _world.GetState(best.Body.BodyId);
        return new Grab.PropSense(best.Kind, state.Position + Vector3.Transform(held ? Weapon.GripOf(best.Kind) : HoldPoint(best) ?? Weapon.GripOf(best.Kind), state.Orientation), state.Position, state.LinearVelocity,
            GraspPoint(best, self.GloveCenter(Hand.Left)).Distance - _tuning.FloorGraspReach, GraspPoint(best, self.GloveCenter(Hand.Right)).Distance - _tuning.FloorGraspReach, held);
    }

    private FighterSense RawArmedSense(Fighter self, Fighter opponent)
    {
        var sense = Sense(self, opponent) with { Ring = Layout, MayStrikeDowned = !Refereed, Match = MatchSenseOf(self, opponent), Bag = Bag?.Sense(), Terrain = HasRing ? null : Terrain, Prop = PropSenseOf(self), Hazards = HasRing ? null : HazardsNow(), SelfFloor = self.FloorY };
        if (_wielders.Count == 0)
        {
            return sense;
        }

        var blade = WeaponOf(opponent) is { } first ? BladeSenseOf(first, opponent) : default;
        var held = WeaponOf(self) is { } mine && HolderOf(mine) == self ? mine : null;
        var own = held is null ? default : OwnWeaponSense(held, self);
        if (_offWeapons.Count > 0)
        {
            sense = sense with
            {
                OpponentOffBlade = OffWeaponOf(opponent) is { } second ? BladeSenseOf(second, opponent) : default,
                SelfOffWeapon = OffWeaponOf(self) is { } left && HolderOf(left) == self ? OwnWeaponSense(left, self) with { OffHand = true } : default,
            };
        }

        if (HasFirearms)
        {
            sense = sense with { SelfFirearm = FirearmSenseOf(self) };
        }

        sense = sense with { OpponentBlade = blade, SelfArmed = held is not null, SelfWeapon = own, SelfSupplies = _supplies.GetValueOrDefault(self), SelfLeftHanded = held is not null && _leftHanded.Contains(self) };
        if (held is not null && Motion.BladeCutGeometry.Supports(held.Kind))
        {
            return WithBladeGrip(sense, self, held, own);
        }

        if (self.Build.FourLegged)
        {
            foreach (var hand in Hands)
            {
                if (GloveOf(self, hand) is { Kind: WeaponKind.SickleClaw } claw && self.WieldedBody(hand) == claw.Body.BodyId)
                {
                    sense = WithBladeGrip(sense, self, claw, OwnWeaponSense(claw, self));
                }
            }
        }
        return sense;

        BladeSense BladeSenseOf(Weapon weapon, Fighter opponent)
        {
            if (HolderOf(weapon) != opponent)
            {
                return default;
            }

            var s = _world.GetState(weapon.Body.BodyId);
            // 打つ端が 2 つある武器（棒の両端、刀・ロングソード・バットの切っ先と柄頭）は、いま速く動いている端を相手の「切っ先」と読む（相手の見える動きから。種類での分岐ではない）。
            var tip = Vector3.Zero;
            var tipVelocity = Vector3.Zero;
            var fastest = -1f;
            var hilt = opponent.GloveCenter(HandOf(weapon));
            var point = s.Position + Vector3.Transform(Weapon.TipOf(weapon.Kind), s.Orientation);
            var pointVelocity = s.LinearVelocity + Vector3.Cross(s.AngularVelocity, point - s.Position);
            foreach (var endX in Weapon.StrikeEndsX(weapon.Kind))
            {
                var end = s.Position + Vector3.Transform(Weapon.TipOf(weapon.Kind) with { X = endX }, s.Orientation);
                var velocity = s.LinearVelocity + Vector3.Cross(s.AngularVelocity, end - s.Position);
                if (velocity.LengthSquared() > fastest)
                {
                    (tip, tipVelocity, fastest) = (end, velocity, velocity.LengthSquared());
                }
            }

            return new BladeSense(true, hilt, tip, tipVelocity, point, pointVelocity, weapon.Kind);
        }
    }

    private FighterSense WithBladeGrip(FighterSense sense, Fighter holder, Weapon weapon, WeaponSense own)
    {
        var hand = HandOf(weapon);
        var support = holder.BladeSupportGripOf(hand);
        var gripLocal = holder.WieldedGrip(hand) ?? Weapon.GripOf(weapon.Kind, Weapon.MirroredOn(weapon.Kind, hand));
        var orientation = _world.GetState(weapon.Body.BodyId).Orientation;
        var grip = new Motion.BladeGripSense(weapon.Kind,
            new Motion.BladeKeyPose(sense.Self.WorldToLocal(own.Grip),
                Quaternion.Concatenate(orientation, Quaternion.Conjugate(sense.Self.Rotation))),
            own.FullReach > 0f ? Math.Clamp(own.Reach / own.FullReach, 0f, 1f) : 0f, support?.Hand, gripLocal, support?.Offset);
        var arm = Motion.BladeArm.From(holder, hand);
        if (hand == Hand.Left)
        {
            return sense with { SelfBladeGripLeft = grip, SelfBladeArmLeft = arm,
                SelfBladeArmRight = support.HasValue ? Motion.BladeArm.From(holder, Hand.Right) : sense.SelfBladeArmRight };
        }
        return sense with { SelfBladeGripRight = grip, SelfBladeArmRight = arm,
            SelfBladeArmLeft = support.HasValue ? Motion.BladeArm.From(holder, Hand.Left) : sense.SelfBladeArmLeft };
    }

    /// <summary>握っている武器の見え方: 長さと、今実際にある握りの位置・向き（手に感じる剣）。</summary>
    private WeaponSense OwnWeaponSense(Weapon held, Fighter holder)
    {
        var state = _world.GetState(held.Body.BodyId);
        var grip = (holder.WieldedGrip(HandOf(held)) ?? Weapon.GripOf(held.Kind));
        return new WeaponSense(true, ReachOf(held, holder), FullReachOf(held, holder),
            state.Position + Vector3.Transform(grip, state.Orientation), Vector3.Transform(Vector3.UnitX, state.Orientation), OffHand: HandOf(held) != WeaponHand);
    }

    /// <summary>武器ごとの、いちばん先のセルの端（武器のローカル X。格子の版が変わったときだけ数え直す）。</summary>
    private readonly Dictionary<Weapon, (int Version, float Reach)> _reach = [];

    /// <summary>武器ごとの、作ったときのいちばん先のセルの端（武器のローカル X）。尖った先の細る所はセルにならないので、形の先ではなくセルで測る。</summary>
    private readonly Dictionary<Weapon, float> _fullReach = [];

    /// <summary><paramref name="holder"/> が握っている武器の、作ったときの握る所から先の端までの長さ [m]（<see cref="Track"/> で測った）。</summary>
    private float FullReachOf(Weapon weapon, Fighter holder) =>
        // 既定値の FarEdge は格子の全セルを歩くので、無いときだけ求める（引数に書くと毎回歩く）。
        MathF.Max(0f, (_fullReach.TryGetValue(weapon, out var full) ? full : FarEdge(weapon)) - (holder.WieldedGrip(HandOf(weapon)) ?? Weapon.GripOf(weapon.Kind)).X);

    /// <summary>武器の今のいちばん先のセルの端（武器のローカル X）。出ているプラズマの刃は、柄の格子の外でも届く物（刃の先）として数える。</summary>
    private static float FarEdge(Weapon weapon)
    {
        if (weapon.Plasma is { Lit: true })
        {
            return PlasmaBlade.Tip;
        }

        var grid = weapon.Body.Grid;
        // 端の値はセルの x だけで決まり（x が大きいほど小さくならない）、いちばん大きい x の埋まったスライスの値が最大になる: 先のスライスから見て、
        // 最初に埋まったセルがあるスライスで止める（全セルを割り算で座標に戻して歩くのと同じビット列の答え）。
        var (nx, ny, nz) = grid.Dimensions;
        for (var x = nx - 1; x >= 0; x--)
        {
            for (var z = 0; z < nz; z++)
            {
                for (var y = 0; y < ny; y++)
                {
                    if (grid.At(x, y, z) != 0)
                    {
                        return weapon.Body.GridCenterLocal.X + grid.CellCenter(x, y, z).X + (0.5f * grid.CellSize.X);
                    }
                }
            }
        }

        return float.MinValue;
    }

    /// <summary>
    /// <paramref name="holder"/> が握っている武器 <paramref name="weapon"/> の、握る所から先の端（武器のローカル +X: 打つ側の先）までの今の長さ [m]。
    /// 折れて先が飛んだ武器は、残ったセルのうちいちばん先のものまで。
    /// </summary>
    private float ReachOf(Weapon weapon, Fighter holder)
    {
        var grid = weapon.Body.Grid;
        var grip = (holder.WieldedGrip(HandOf(weapon)) ?? Weapon.GripOf(weapon.Kind)).X;
        if (!_reach.TryGetValue(weapon, out var known) || known.Version != grid.Version)
        {
            known = (grid.Version, FarEdge(weapon));
            _reach[weapon] = known;
        }

        return MathF.Max(0f, known.Reach - grip);
    }

    /// <summary>その物が付いているファイター: 握っている人か、力の抜けた手（<see cref="Fighter.DeadHandOn"/>）がまだ持っている人（無ければ null）。</summary>
    private Fighter? OwnerOf(Weapon weapon) => HolderOf(weapon) ?? (_wielders.TryGetValue(weapon, out var f) && f.DeadHandOn(weapon.Body.BodyId) is not null ? f : null);

    /// <summary>今その武器を手に握っているファイター（腕ごと落ちた・放した武器なら null）。</summary>
    internal Fighter? HolderOf(Weapon weapon) =>
        _wielders.TryGetValue(weapon, out var holder) && holder.WieldedBody(HandOf(weapon)) == weapon.Body.BodyId ? holder : null;

    /// <summary>その武器を握る（グローブをはめる）手。</summary>
    private Hand HandOf(Weapon weapon) => _wieldHand.TryGetValue(weapon, out var hand) ? hand : WeaponHand;

    /// <summary>
    /// 握った武器が相手の体を打つとき、握った腕と体の連なった有効質量を、斬るエネルギーの質量に入れるか（既定 true。体の版 152）。false なら刃そのものの質量だけ
    /// （調べもので前後を比べるための切り替え。試合の既定は true）。握った手の押す力（<see cref="Drive(Weapon)"/>）はどちらでも今まで通り足す。
    /// </summary>
    public bool ArmCarriesBlade { get; set; } = true;

    /// <summary>この武器の打撃に、腕と体の連なった質量を入れるか（握られた、はめない、硬い面の武器で、関節で連なった体）。</summary>
    private bool CarriesArm(Weapon weapon) =>
        ArmCarriesBlade && !Weapon.IsWorn(weapon.Kind) && Weapon.HasRigidFace(weapon.Kind)
        && (HolderOf(weapon) is { UsesArticulatedImpact: true } || (HolderOf(weapon) is null && FreeBehind is not null));

    /// <summary>
    /// 計測台（<c>miniring-arena bladecut</c>）だけが使う入口: 誰も握っていない武器に、握った腕の代わりに刃の後ろで動く質量 [kg] を与える
    /// （<see cref="FreeDrive"/> の質量版。当たる点によらず一定）。null（既定）なら握られていない武器は何も足さない（試合はこれを使わない）。
    /// </summary>
    public Func<Weapon, float>? FreeBehind { get; set; }

    /// <summary>
    /// 握った武器が打たれる部位に当たるとき、刃の後ろで一緒に動いて斬るエネルギーに入る質量 [kg]（<see cref="VoxelContact.Resolve"/> の blowBehindA。体の版 152）:
    /// 握った腕と体が、当たる点にその向きの撃力を受けたときの有効質量（<see cref="Fighter.ArticulatedMass"/>。拳の有効質量と同じ式）から、武器が自分だけでその点に見せる有効質量（<see cref="Fighter.PointMass"/>）を除いた分。
    /// 接触は刃の側の質量を「武器だけの有効質量 ＋ この値」とするので、足すと鎖の有効質量になる。体の版 159 までは武器の全質量を引いていて、物打ちでは 0 になり、
    /// 手首が固い前提のため握りの近くでは重すぎた（docs/BLADE_CUT_STUDY.md §11）。
    /// 当たる点は、武器の打つ端の間の軸（刃・棒の長さ方向）の上で、打たれる部位の中心にいちばん近い点、向きは武器のその点が打たれた点に近づく向き（どちらも歩の前）。
    /// 刃の先では手首が折れて、腕の質量はほとんど乗らない。打たれる側の軽さ（頭は有効 1.9 kg）は接触の直列（BlowMass）で上限になる。
    /// 握った本人の体に当たるときは足さない（腕と当たる体が同じ連なりで、その有効質量は意味を持たない）。握りの押す力 <c>drive</c> は別に足したまま（DEBT「刃先の幅と刃の後ろの腕の質量」）。
    /// </summary>
    private float CarriedBehind(Weapon weapon, BodyState weaponBefore, int struckBody, BodyState struckBefore)
    {
        if (HolderOf(weapon) is not { } holder)
        {
            return FreeBehind?.Invoke(weapon) ?? 0f;
        }

        var ends = Weapon.StrikeEndsX(weapon.Kind);
        var (low, high) = (ends.Min(), ends.Max());
        var local = Vector3.Transform(struckBefore.Position - weaponBefore.Position, Quaternion.Conjugate(weaponBefore.Orientation));
        var point = weaponBefore.Position + Vector3.Transform(new Vector3(Math.Clamp(local.X, low, high), 0f, 0f), weaponBefore.Orientation);
        var relative = weaponBefore.LinearVelocity + Vector3.Cross(weaponBefore.AngularVelocity, point - weaponBefore.Position) - PreStepVelocityAt(struckBody, point);
        var speed = relative.Length();
        if (speed < MinimumBlowSpeed)
        {
            return 0f; // 打撃でない（構え・触れるだけ）: 腕の質量を足さない
        }

        return MathF.Min(holder.MassBehindHeld(weapon.Body.BodyId, point, relative / speed, speed), WeaponDesign.MassThroughFlex(weapon.Kind));
    }

    /// <summary>
    /// 手の支え（体の版 154、<see cref="HeldSupport"/>）: 握られた武器が打たれるとき、握りの点につながった腕と体の有効質量（関節でつながった体が、その点に打たれる向きの撃力を
    /// 受けたときの質量 <see cref="Fighter.ArticulatedMass"/> から、武器そのものを除いた分）。折れの判定が、物が自由に飛んでいる前提でなく、握りが腕の質量で押さえられた梁として
    /// 曲げを数える（<see cref="VoxelBending"/> の BeamHold）。打たれる向きは、相手の中心から武器の中心への向きのうち武器の軸に直角な分（打撃の前の姿勢から）。
    /// 握られていない・はめる物・握りが無い物は null。両手持ちの添え手の腕は数えない（DEBT）。
    /// </summary>
    private VoxelContact.Grip? GripOf(Weapon weapon, BodyState weaponBefore, Vector3 otherCenter)
    {
        if (!HeldSupport || Weapon.IsWorn(weapon.Kind) || HolderOf(weapon) is not { } holder || holder.WieldedGrip(HandOf(weapon)) is not { } gripLocal)
        {
            return null;
        }

        var axis = Vector3.Transform(Vector3.UnitX, weaponBefore.Orientation);
        var push = weaponBefore.Position - otherCenter;
        push -= axis * Vector3.Dot(push, axis);
        if (push.LengthSquared() < 1e-10f)
        {
            return null;
        }

        var point = weaponBefore.Position + Vector3.Transform(gripLocal, weaponBefore.Orientation);
        var mass = holder.MassBehindHeld(weapon.Body.BodyId, point, Vector3.Normalize(push));
        return mass > 0f ? new VoxelContact.Grip(point, mass) : null;
    }

    /// <summary>
    /// 握られた武器の折れを、握りの手の支えを入れた梁（腕と体の有効質量を握りの点につなぐ。しなりも同じモーメントの分布から出る）で調べるか。
    /// 既定は false（物が自由に飛んでいる前提。体の版 153 までと同じ）: 入れると折れる回数が増えた（VFC 3 組 × 種 8 × 2 ラウンドで武器の折れ 15 → 24、
    /// しなりを平均の断面から出していた頃（材料の版 7 まで）の測り。材料の版 8 の式では測り直していない。種 101〜108 でも同じ向き。docs/VOXEL_WEAPONS.md §3.3）。比べものの調べと将来の再検討用に残している。
    /// </summary>
    public bool HeldSupport { get; set; }

    /// <summary>
    /// 握った手が武器を押し込む力 [N]（ワールド。握られていなければ 0）: この歩で腕が拳を目標へ押した力（両手なら 2 本の腕の和）。
    /// 武器の当たりは、武器そのものの運動エネルギーに加えて、この力のうち当たる向きの分が押し込む仕事でも斬り進む
    /// （<see cref="VoxelContact.Resolve"/> の drive）。引いている手・力の抜けた手は押し込まない。
    /// </summary>
    private Vector3 Drive(Weapon weapon)
    {
        // 打つ面が柔らかい物（グローブの革・素手の皮膚）は押し込まない: 腕が押し付ける力は詰め物や肉が広い面で受けて散らす（圧力のモデルは
        // 表の面だけを見るので、その下で押す腕の力を数えると、構えた拳を押し付けているだけで肌が削れてしまう）。硬い面（鉄・木）は伝える。
        if (!Weapon.HasRigidFace(weapon.Kind))
        {
            return Vector3.Zero;
        }

        if (HolderOf(weapon) is not { } holder)
        {
            return FreeDrive?.Invoke(weapon) ?? Vector3.Zero;
        }

        var hand = HandOf(weapon);
        var force = holder.HandPush(hand);
        return holder.SupportOf(hand) is { } support ? force + holder.HandPush(support) : force;
    }

    /// <summary>
    /// 計測台（<c>miniring-arena bladecut</c>）だけが使う入口: 誰も握っていない武器に、握った手の代わりに押し込む力 [N]（ワールド）を与える。
    /// null（既定）なら握られていない武器は押し込まない（試合はこれを使わない）。
    /// </summary>
    public Func<Weapon, Vector3>? FreeDrive { get; set; }

    private static bool UseLegacyWornImpact(Fighter fighter, WeaponKind kind)
        => !fighter.UsesJointDrive || (kind == WeaponKind.Glove && fighter.UsesLegacyGloveImpact);

    /// <summary>
    /// 手にはめた物の後ろで一緒に打ち込む質量 [kg]（<see cref="VoxelContact.Resolve"/> の massBehind）: 拳の有効質量
    /// （<see cref="Fighter.ImpactMass(Hand, Vector3)"/>: 腕と、拳の向きに乗る体の分）。ボクセルの接触は関節を見ないので、渡さないと
    /// 45 g のグローブそのものの運動エネルギー（2 m/s で 0.1 J、押す力は数 N）でしか打たない（測った: グローブの拳は 1〜7 N で、何も壊さなかった）。
    /// 握る武器は渡さない（腕は押し込む力 <see cref="Drive(Weapon)"/> で効いている。武器の調整はそれで合わせてある。CLAUDE.md §8）。
    /// </summary>
    private float MassBehind(Weapon weapon)
    {
        if (!Weapon.IsWorn(weapon.Kind))
        {
            return 0f;
        }

        // 体の姿勢・速度・つながりだけで決まり、接触が何かを動かす（_contactStamp が進む）まで変わらない: 同じ拳と複数の物の組で、関節の木を畳み直さない。
        if (!SkipsPeopleOutOfReach || !_massBehind.TryGetValue(weapon, out var known) || known.Stamp != _contactStamp)
        {
            known = (_contactStamp, SolveMassBehind(weapon));
            _massBehind[weapon] = known;
        }

        return known.Mass;
    }

    /// <summary><see cref="MassBehind"/> の答えと、出したときの <see cref="_contactStamp"/>。</summary>
    private readonly Dictionary<Weapon, (int Stamp, float Mass)> _massBehind = [];

    private float SolveMassBehind(Weapon weapon)
    {
        if (HolderOf(weapon) is not { } holder || !UseLegacyWornImpact(holder, weapon.Kind))
        {
            return 0f;
        }

        var hand = HandOf(weapon);
        if (!_preStepGloveVelocity.TryGetValue((holder, hand), out var velocity))
        {
            return 0f;
        }

        if (holder.UsesArticulatedImpact)
        {
            // 関節で連なった体の、拳の向きの有効質量から、はめた物そのものを除いた分（打たれる点はまだ決まっていないので拳の中心で）。
            return MathF.Max(0f, holder.ArticulatedMass(weapon.Body.BodyId, holder.GloveCenter(hand), velocity, velocity.Length()) - _world.GetMass(weapon.Body.BodyId));
        }

        // 体の質量は、拳の打撃と同じく当たりへ運べる分だけ（BodyFactor）。打たれる部位はまだ決まっていないので、相手の体の重心の速度で見る。
        var factor = BodyFactor(holder, velocity, holder.GloveCenter(hand), holder.ShoulderPosition(hand), holder.Parts.Chest, PreStepBodyVelocity(OpponentOf(holder)), velocity);
        return holder.ImpactMass(hand, velocity, out _, factor);
    }

    /// <summary>打たれる人がまだ決まっていない見積もりに使う相手: 今狙っている相手（2 人の試合ではもう一人。3 人以上では近道: docs/DEBT.md）。</summary>
    private Fighter OpponentOf(Fighter fighter) => TargetOf(fighter);

    /// <summary>部位 <paramref name="bodyId"/> が、<paramref name="fighter"/> の武器を握っている（添えに行っている）手の前腕か。</summary>
    private static bool IsGripping(Fighter fighter, int bodyId) =>
        Hands.Any(h => (fighter.Wields(h) || fighter.WearsGlove(h)) && fighter.ForearmId(h) == bodyId);

    /// <summary>直近の <see cref="Step"/> で、握った武器が自分の体を打った打撃（得点にはならない。<see cref="WeaponHits"/> には入れない）。</summary>
    public List<WeaponHitEvent> SelfWeaponHits { get; } = [];

    /// <summary>握った武器が握った本人の体にも当たるか（既定 true。調べもので切って、自分の体が剣の道を塞いでいるかを見る）。</summary>
    public bool WeaponsHitHolder { get; set; } = true;

    /// <summary>直近の <see cref="Step"/> で、握った武器が握った本人の体の部位に触れた接触の全て（調べもの用。打撃の速さの下限・間の取り方に関わらず、削れたセルの数を添える）。</summary>
    public List<SelfTouchEvent> SelfTouches { get; } = [];

    /// <summary>直近の <see cref="Step"/> で、握られた武器が相手の体を壊した打撃。</summary>
    public List<WeaponHitEvent> WeaponHits { get; } = [];

    /// <summary>世界に置いた武器（折れて飛んだ破片も 1 本として加わる）。</summary>
    public IReadOnlyList<Weapon> Weapons => _weapons;

    /// <summary>直近の <see cref="Step"/> で武器が触れた接触（切った・潰した・弾いた）。</summary>
    public IReadOnlyList<VoxelContactResult> RecentCuts => _recentCuts;

    /// <summary>直近の <see cref="Step"/> で、ボクセルの物どうしが何も壊さずにぶつかった瞬間（当たった音。物の組ごとに 1 つ、いちばん強いもの）。</summary>
    public IReadOnlyList<ContactSoundEvent> RecentContacts => _recentContacts;

    /// <summary>
    /// 接触を、当たった音として残す（物の組の材質から音の種類、近づく速さから強さ）。同じ 2 つの物の音は 1 回の
    /// <see cref="Step"/> に 1 つ（細かい歩ごとに触れ直しても重ねない）。体を壊した接触は砕ける音・斬る音が鳴るので、ここでは鳴らさない。
    /// 硬い物どうし（<see cref="ContactPairs.Rings"/>）は、刃が欠けても物そのものが鳴り、鳴ったばかりでも前よりずっと強ければもう一度鳴る。
    /// </summary>
    private void NoteContact(VoxelContactResult hit)
    {
        if (!hit.Touched || hit.ApproachSpeed < ContactSoundMinSpeed || ContactPairs.Of(hit.FaceA, hit.FaceB) is not { } pair)
        {
            return;
        }

        var bodies = (hit.A.BodyId, hit.B.BodyId);
        var strength = Math.Clamp(hit.ApproachSpeed / ContactFullSpeed, 0f, 1f);
        var ringOnly = !hit.BrokeNothing || _contactQuiet.ContainsKey(bodies); // 同じ 2 つの物が、鳴ったばかり（押し当てたまま・跳ね返って当たり直す）
        if (ringOnly && !(ContactPairs.Rings(pair) && strength > RingAgain * _contactRang.GetValueOrDefault(bodies).Strength))
        {
            return;
        }

        if (!ringOnly)
        {
            _contactQuiet[bodies] = ContactQuietSeconds;
        }

        var at = _recentContactBodies.IndexOf(bodies);
        if (at < 0)
        {
            _recentContacts.Add(ContactAudioOf(hit, pair, strength) with { RingOnly = ringOnly });
            _recentContactBodies.Add(bodies);
        }
        else
        {
            var old = _recentContacts[at];
            _recentContacts[at] = (strength > old.Strength ? ContactAudioOf(hit, pair, strength) : old) with { RingOnly = ringOnly && old.RingOnly };
        }

        _contactRang[bodies] = (MathF.Max(strength, _recentContacts[_recentContactBodies.IndexOf(bodies)].Strength), ContactQuietSeconds);
    }

    private ContactSoundEvent ContactAudioOf(VoxelContactResult hit, ContactPair pair, float strength) =>
        new(hit.Point, pair, strength, ResonanceOf(hit), 0.5f * MathF.Abs(Vector3.Dot(hit.ImpulseOnB, hit.Normal)) * hit.ApproachSpeed);

    // 音のメタデータだけを読む。剛体・材質・乱数・チェックサムへの書き込みはない。
    private ContactResonance ResonanceOf(VoxelContactResult hit)
    {
        ContactResonance Shape(VoxelBody body)
        {
            var half = body.Grid.OccupiedBounds()?.HalfExtents ?? body.Grid.HalfExtents;
            var dimensions = new[] { half.X * 2, half.Y * 2, half.Z * 2 }.OrderDescending().ToArray();
            var supported = _wielders.Keys.Any(w => w.Carries(body) && OwnerOf(w) is not null);
            return ContactResonance.Of(dimensions[0], dimensions[1], dimensions[2], MathF.Max(1e-6f, _world.GetMass(body.BodyId)), supported);
        }
        return new ContactResonance(MathF.Max(Shape(hit.A).DecayScale, Shape(hit.B).DecayScale));
    }

    /// <summary>同じ 2 つの物の当たった音を、続けては鳴らさない間 [s]（1 回の当たりの中で跳ね返って触れ直す時間より長く、続けて打つ間より短く）。</summary>
    private const float ContactQuietSeconds = 0.2518f;

    /// <summary>鳴ったばかりの硬い物どうしは、前の当たりの強さのこの倍より強くぶつかったときだけ、もう一度鳴る（軽い触れ合いの直後の本気の一振りを、無音にしない）。</summary>
    private const float RingAgain = 1.5f;

    /// <summary>物の組ごとの、鳴ったばかりの音の強さと、その音が続いているとみなす残りの時間 [s]（音のためだけに読む）。</summary>
    private readonly Dictionary<(int, int), (float Strength, float Left)> _contactRang = [];

    /// <summary>物の組（剛体 id の組）ごとの、当たった音を鳴らさない残りの時間 [s]。</summary>
    private readonly Dictionary<(int, int), float> _contactQuiet = [];

    /// <summary>当たった音を鳴らさない時間を <paramref name="dt"/> だけ進める（<see cref="Step"/> の初めに 1 度）。</summary>
    private void QuietContacts(float dt)
    {
        foreach (var key in _contactQuiet.Keys.ToList())
        {
            var left = _contactQuiet[key] - dt;
            if (left > 0f)
            {
                _contactQuiet[key] = left;
            }
            else
            {
                _contactQuiet.Remove(key);
            }
        }

        foreach (var (key, (strength, left)) in _contactRang.ToList())
        {
            if (left > dt)
            {
                _contactRang[key] = (strength, left - dt);
            }
            else
            {
                _contactRang.Remove(key);
            }
        }
    }

    /// <summary><see cref="_recentContacts"/> と同じ並びの、ぶつかった 2 つの物の剛体 id。</summary>
    private readonly List<(int, int)> _recentContactBodies = [];

    /// <summary>
    /// 武器を置く（<paramref name="position"/> に、<paramref name="orientation"/> の向きで、止まった状態で）。
    /// 動かすには <see cref="PhysicsWorld.SetLinearVelocity"/> などで速度を与える。ラウンドが変わると世界ごと消える。
    /// </summary>
    public Weapon AddWeapon(WeaponKind kind, Vector3 position, Quaternion orientation)
    {
        var weapon = Weapon.Create(_world, kind, position, orientation);
        Track(weapon);
        if (!Weapon.IsWorn(kind))
        {
            foreach (var fighter in Fighters)
            {
                fighter.RegisterBladeTip(weapon.Body.BodyId, Weapon.TipOf(kind)); // 切っ先の目標・揺れを抑える力（Fighter.DriveBladeTip）
            }
        }

        return weapon;
    }

    /// <summary><see cref="AddWeapon(WeaponKind, Vector3, Quaternion)"/> の、形（格子）を指定する版（試し斬りの竹の的: 太さ・高さが設定値）。</summary>
    internal Weapon AddWeapon(WeaponKind kind, VoxelGrid grid, Vector3 position, Quaternion orientation)
    {
        var weapon = Weapon.CreateShaped(_world, kind, grid, position, orientation);
        Track(weapon);
        foreach (var fighter in Fighters)
        {
            fighter.RegisterBladeTip(weapon.Body.BodyId, Weapon.TipOf(kind));
        }

        return weapon;
    }

    /// <summary>武器を数える。<paramref name="prime"/> なら、最初の接触で作る表（距離場・梁の表など）を先に作る（途中で折れた破片は、折れた歩を重くしないよう先に作らない）。</summary>
    private void Track(Weapon weapon, bool prime = true)
    {
        if (prime)
        {
            foreach (var grid in weapon.Grids)
            {
                VoxelContact.PrimeCaches(grid.Grid);
            }
        }

        var id = weapon.Body.BodyId;
        if (!Weapon.IsWorn(weapon.Kind))
        {
            _fullReach[weapon] = FarEdge(weapon); // 作ったときの長さ（折れた分を測る物差し）
        }

        foreach (var other in _weapons)
        {
            _world.SetPairCollisionEnabled(id, other.Body.BodyId, false);
        }

        foreach (var part in VoxelPartsOf(Fighters))
        {
            _world.SetPairCollisionEnabled(id, part.Body.BodyId, false);
        }

        foreach (var fighter in Fighters)
        {
            foreach (var part in fighter.AllParts)
            {
                _world.SetPairCollisionEnabled(id, part, false);
            }
        }

        _weapons.Add(weapon);
    }

    /// <summary>切り落とされた体の破片も、武器とは箱ではなくボクセルで当たるようにする。</summary>
    private void UntouchedByWeaponBoxes(int bodyId)
    {
        foreach (var weapon in _weapons)
        {
            _world.SetPairCollisionEnabled(weapon.Body.BodyId, bodyId, false);
        }
    }

    /// <summary>
    /// 2 つのボクセルの体が、この歩の間に近づけるか（格子を囲む球同士の、歩の前と後の近い方の距離から、動いた分を引いて）。遠ければ接触を
    /// 調べない（<see cref="VoxelContact.Resolve"/> の手前の安い振り分け。結果は変わらない: 球が離れていれば格子は触れない）。
    /// </summary>
    private static bool MayTouch(VoxelBody a, BodyState aBefore, VoxelBody b, BodyState bBefore) => VoxelContact.MayTouch(a, aBefore, b, bBefore, MayTouchSlack);

    /// <summary>MayTouch に足す余裕 [m]（前からの値。球の外れの判定だけで、結果は変わらない: 球が離れていれば格子は触れない）。</summary>
    private const float MayTouchSlack = 0.02817f;

    /// <summary>接触を調べる全ての格子（部位と、その剛体に重ねた層 = 顔の層、と破片）。</summary>
    private static IEnumerable<VoxelPart> VoxelPartsOf(IEnumerable<Fighter> fighters) =>
        fighters.SelectMany(f => f.Voxels is { } body ? body.Layers.Concat(body.Fragments) : []);

    /// <summary>物理の 1 歩の前: 武器と体の部位の姿勢を覚える（接触は歩の前後の動きを掃いて調べる）。</summary>
    private void RememberBeforeStep()
    {
        var profileStart = StepProfile.Begin();
        RememberBeforeStepCore();
        RememberSelfInterval();
        StepProfile.End(StepProfile.Slot.Remember, profileStart);
    }

    /// <summary>
    /// 武器の当たり（<see cref="WeaponContactEvery"/> 歩）と、自分の体との当たり（<see cref="SelfContactEvery"/> 歩）の区間を進める: 区間の始めの歩で姿勢を取り直し、
    /// 最後の歩で掃く印（<see cref="_contactSweepDue"/>・<see cref="_selfSweepDue"/>）を立てる。毎歩（1）のときは何も写さない（<see cref="_beforeStep"/> をそのまま使う）。
    /// </summary>
    private void RememberSelfInterval()
    {
        var contactEvery = _weaponContactEvery;
        if (contactEvery > 1)
        {
            if (_substepIndex % contactEvery == 0)
            {
                _beforeContact.Clear();
                foreach (var (body, state) in _beforeStep)
                {
                    _beforeContact[body] = state;
                }
            }

            _contactSweepDue = (_substepIndex + 1) % contactEvery == 0;
        }
        else
        {
            _contactSweepDue = true;
        }

        var every = EffectiveSelfEvery;
        if (every <= 1)
        {
            _selfSweepDue = true;
            _substepIndex++;
            return;
        }

        if (_substepIndex % every == 0)
        {
            _beforeSelf.Clear();
            foreach (var (body, state) in _beforeStep)
            {
                _beforeSelf[body] = state;
            }

            _selfGraceInInterval.Clear();
        }

        foreach (var graced in _spawnGrace.Keys)
        {
            _selfGraceInInterval.Add(graced);
        }

        _selfSweepDue = (_substepIndex + 1) % every == 0;
        _substepIndex++;
    }

    private void RememberBeforeStepCore()
    {
        _beforeStep.Clear();
        if (_weapons.Count == 0 && !AnyoneKicking() && !AnyoneElbowing())
        {
            return;
        }

        foreach (var weapon in _weapons)
        {
            _beforeStep[weapon.Body.BodyId] = _world.GetState(weapon.Body.BodyId);
        }

        foreach (var fighter in Fighters)
        {
            if (fighter.Voxels is not { } body)
            {
                continue;
            }

            foreach (var part in body.Parts)
            {
                _beforeStep[part.Body.BodyId] = _world.GetState(part.Body.BodyId);
            }

            foreach (var part in body.Fragments)
            {
                _beforeStep[part.Body.BodyId] = _world.GetState(part.Body.BodyId);
            }
        }
    }

    /// <summary>誰かが脚を上げて蹴っているか（毎歩の問い合わせなので、LINQ を使わない）。</summary>
    private bool AnyoneKicking()
    {
        foreach (var fighter in Fighters)
        {
            foreach (var hand in Hands)
            {
                if (fighter.IsKicking(hand))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>誰かが肘を打ちに出しているか（毎歩の問い合わせなので、LINQ を使わない）。</summary>
    private bool AnyoneElbowing()
    {
        foreach (var fighter in Fighters)
        {
            foreach (var hand in Hands)
            {
                if (fighter.IsElbowing(hand))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>毎歩の掃きで使い回す一時置き場（武器の一覧・体の部位の一覧・触れた部位。掃きは再入しない）。</summary>
    private readonly List<Weapon> _weaponScratch = [];
    private readonly List<VoxelPart> _partScratch = [];
    private readonly HashSet<VoxelPart> _touchedScratch = [];

    /// <summary>VoxelContact.ResolveFirst に渡す組の列と、各組の添字（武器どうし: 格子 A・格子 B、体: 部位・格子）、解き終えたら消す生成時の重なりの印。</summary>
    private readonly List<VoxelContact.Pair> _pairScratch = [];
    private readonly List<(int A, int B)> _pairAtScratch = [];
    private readonly List<(int Part, VoxelBody Body)> _spawnClearedScratch = [];
    /// <summary>物理の 1 歩の後: 武器 × 武器、武器 × 体の部位の接触を解く。</summary>
    private void ResolveWeapons()
    {
        var profileStart = StepProfile.Begin();
        ResolveWeaponsCore();
        StepProfile.End(StepProfile.Slot.Weapons, profileStart);
    }

    private void ResolveWeaponsCore()
    {
        if (_weapons.Count == 0)
        {
            return;
        }

        // 手に持つ武器（刃・棍棒。Weapon.IsWorn でない物）の当たりは WeaponContactEvery 歩に 1 度（区間の最後の歩）、区間の始めの姿勢から掃く。手にはめた物（グローブなど）は
        // 毎歩（拳の手触りは毎歩の掃きで確かめてある。WeaponContactEvery が 1 なら全部が毎歩で、今まで通り）。種類で分ける近道（docs/DEBT.md「武器の当たりの刻み」）。
        var stepPoses = _beforeStep;
        var heldPoses = ContactPoses;
        var heldDue = _contactSweepDue;
        // 接触で折れた破片は、この歩の後で加わる（今の歩の前の姿勢を持たない）。
        _contactStamp++;
        var weapons = _weaponScratch;
        weapons.Clear();
        weapons.AddRange(_weapons);
        for (var i = 0; i < weapons.Count; i++)
        {
            var weapon = weapons[i];
            // 鉄球は毎歩: 重い鉄球が区間の分だけ壁に食い込むと、押し戻し（VoxelContact の Separate）が吊り具の継手から外れるほど球を動かし、
            // 継手が次の歩で 20 m/s を超える速さで引き戻した（段 S1c）。壁と崩れた塊は手に持つ物と同じ刻み。
            var weaponHeld = !Weapon.IsWorn(weapon.Kind) && !Weapon.IsSuspended(weapon.Kind);
            var weaponPoses = weaponHeld ? heldPoses : stepPoses;
            if (_floating.ContainsKey(weapon))
            {
                continue; // 浮いている武器は誰にも当たらない
            }

            var hasBefore = weaponPoses.TryGetValue(weapon.Body.BodyId, out var before);

            for (var j = i + 1; j < weapons.Count; j++)
            {
                var other = weapons[j];
                if (_floating.ContainsKey(other))
                {
                    continue;
                }

                // 同じ人の両手にはめた物は打ち合わない（構えでいつも触れ合っている）。はめたばかりの素手の拳と、それに重なって始まった持ち主の物も、
                // 離れるまで打ち合わない（BareFreeHands）。
                if ((Weapon.IsWorn(weapon.Kind) && Weapon.IsWorn(other.Kind) && OwnerOf(weapon) is { } h && OwnerOf(other) == h)
                    || WorksOwnGun(weapon, other)
                    || (_untilApart.Count > 0 && KeptApart(weapon, other)))
                {
                    continue;
                }

                // 手に持つ物どうしは区間の最後の歩だけ（区間の始めの姿勢から）、はめた物が絡む組は毎歩（歩の前の姿勢から）。
                var pairHeld = weaponHeld && !Weapon.IsWorn(other.Kind) && !Weapon.IsSuspended(other.Kind);
                var pairPoses = pairHeld ? heldPoses : stepPoses;
                if ((!pairHeld || heldDue) && pairPoses.TryGetValue(weapon.Body.BodyId, out var clashBefore) && pairPoses.TryGetValue(other.Body.BodyId, out var otherBefore))
                {
                    if (BothAsleep(weapon, clashBefore, other, otherBefore) || !MayReach(weapon, clashBefore, other, otherBefore))
                    {
                        continue;
                    }

                    var clashStart = StepProfile.Begin();
                    // 剛体に乗った全ての格子（物 → 手の固定の順）の組を調べる。腕の押す力は、最初に触れた組だけが受ける（格子の数だけ払わない）。
                    // 同じ人の物どうしでは、握っている拳の格子は打ち合わない（自分の手で自分の盾・もう一方の手を打つことになる）。刃が自分の盾を打つのは今まで通り。
                    var sameOwner = OwnerOf(weapon) is { } owner && OwnerOf(other) == owner;
                    var pushed = false;
                    // 組の列を作って、最初に触れた組まで一度に解く（VoxelContact.ResolveFirst。触れない組は何も変えない）。触れた組の後始末をしてから、
                    // 続きの組を今の状態で作り直す（押す力・姿勢は触れた後に変わる）。触れた組の格子 A は、続きでも同じ物を使う（前の入れ子の回し方と同じ）。
                    var (fromA, fromB, resumeA) = (0, 0, (VoxelBody?)null);
                    var pairs = _pairScratch;
                    var pairAt = _pairAtScratch;
                    while (true)
                    {
                        pairs.Clear();
                        pairAt.Clear();
                        // （IReadOnlyList を foreach すると毎歩、列挙子が箱に入って割り当てが出るので、添字で回す。）
                        for (var ia = fromA; ia < weapon.Grids.Count || (ia == fromA && resumeA is not null); ia++)
                        {
                            var gridA = ia == fromA && resumeA is not null ? resumeA : weapon.Grids[ia];
                            for (var ib = ia == fromA ? fromB : 0; ib < other.Grids.Count; ib++)
                            {
                                var gridB = other.Grids[ib];
                                if (sameOwner && (weapon.IsHandGrid(ia) || other.IsHandGrid(ib)))
                                {
                                    continue;
                                }

                                if (!MayTouch(gridA, clashBefore, gridB, otherBefore))
                                {
                                    continue;
                                }

                                // 物どうし（武器・はめる物）は面の下を押さない: どちらが「場」になるかは格子の粗さだけで決まり、詰め物や刃の内側は固い物として扱う。
                                var pushStart = StepProfile.Begin();
                                var driveA = pushed || weapon.IsHandGrid(ia) ? default : Drive(weapon);
                                var driveB = pushed || other.IsHandGrid(ib) ? default : Drive(other);
                                var behindA = pushed ? 0f : MassBehind(weapon);
                                var behindB = pushed ? 0f : MassBehind(other);
                                StepProfile.End(StepProfile.Slot.ClashPush, pushStart);
                                pairs.Add(new VoxelContact.Pair(gridA, clashBefore, gridB, otherBefore, driveA, driveB, behindA, behindB, PressBeneath: false,
                                    GripA: GripOf(weapon, clashBefore, otherBefore.Position), GripB: GripOf(other, otherBefore, clashBefore.Position)));
                                pairAt.Add((ia, ib));
                            }
                        }

                        if (pairs.Count == 0)
                        {
                            break;
                        }

                        var (touchedAt, clash) = ResolveFirstProfiled(pairs, ContactKind.Clash);
                        if (clash is null)
                        {
                            break;
                        }

                        var pair = pairs[touchedAt];
                        var clashAfterStart = StepProfile.Begin();
                        Clash(weapon, other, pair.A, pair.B, clash);
                        _contactStamp++;
                        StepProfile.End(StepProfile.Slot.ClashAfter, clashAfterStart);
                        pushed = true;
                        (fromA, fromB, resumeA) = (pairAt[touchedAt].A, pairAt[touchedAt].B + 1, pair.A);
                    }

                    StepProfile.End(StepProfile.Slot.WeaponClash, clashStart);
                }
            }

            if (!hasBefore || (weaponHeld && !heldDue))
            {
                continue; // 相手の体との当たり: 手に持つ武器は区間の最後の歩だけ
            }

            var carry = CarriesArm(weapon);
            var drive = Drive(weapon);
            // 部位は 1 つずつ解くので、ある部位の接触が刃を押し戻すと、その先で別の部位（すでに解いた部位）の中へ入ることがある（肩の上腕と胸のつなぎ目など、
            // 部位が接している所）。そのまま歩を終えると、刃が体の中にあるのに何も起きない 1 歩になる。刃が動いたら、まだ触れていない相手の部位だけを、
            // 握りの押す力（drive・massBehind）を数えずに掃き直す（同じ部位を 2 度打たない・腕の力を 2 度払わない。<see cref="MaxContactPasses"/> まで。握った本人の体は 1 回だけ）。
            // 手にはめた物（グローブなど）は 1 回だけ（拳はいつも相手の体に押し当てて動くので、掃き直すと拳の打撃の手触りまで変わる。調べたのは刃・棍棒）。
            var passes = UsesBladeSweep(weapon.Kind) ? MaxContactPasses : 1;
            var touched = _touchedScratch;
            touched.Clear();
            _touchedBridgeScratch.Clear();
            for (var pass = 0; pass < passes; pass++)
            {
                var poseBefore = _world.GetState(weapon.Body.BodyId);
                ResolveBodies(weapon, before, pass == 0 ? drive : default, behind: pass == 0 ? null : 0f, pass == 0 && carry, includeHolder: pass == 0, touched, weaponPoses);
                var poseNow = _world.GetState(weapon.Body.BodyId);
                if (poseNow.Position == poseBefore.Position && poseNow.Orientation == poseBefore.Orientation)
                {
                    break;
                }
            }
        }
    }

    /// <summary>
    /// 武器 <paramref name="weapon"/> を、全ての体の部位に対して歩の前の姿勢から今の姿勢まで掃く（1 回）。<paramref name="behind"/> は後ろの質量で、
    /// null なら <see cref="MassBehind"/> を最初の組ができたときに 1 度だけ出す（組ができるまで何も動かないので、掃きの始めに出すのと同じ値。相手に届かない拳では出さない）。
    /// </summary>
    private void ResolveBodies(Weapon weapon, BodyState before, Vector3 drive, float? behind, bool carry, bool includeHolder, HashSet<VoxelPart> touched, Dictionary<int, BodyState> poses)
    {
        foreach (var fighter in Fighters)
        {
            // 握った本人の体にも当たる（振りかぶった棍棒が自分の頭を打つことも）。握っている手の前腕だけは除く: 拳と武器は
            // 玉継手でつながっていて、握りはいつも前腕の先に触れている。
            var holds = HolderOf(weapon) == fighter;
            if (holds && !includeHolder)
            {
                continue; // 掃き直しは相手の体だけ（握った本人の体は、握りに近く、毎歩どこかが触れて押し戻すので、掃き直すと握った刃が自分の体に押し返され続ける）
            }

            // 力の抜けた手（腕が切れた・折れた）がまだ握っている・はめている物も、その人の手に付いている。
            var deadHand = fighter.DeadHandOn(weapon.Body.BodyId);
            // 手にはめた物は自分の体を打たない（構えた拳はいつも自分の顔に触れている。自分を殴る力は乗らない）。
            if ((holds || deadHand is not null) && (!WeaponsHitHolder || Weapon.IsWorn(weapon.Kind)))
            {
                continue;
            }

            // 自分の体との当たりは SelfContactEvery 歩に 1 度（区間の最後の歩）、区間の始めの姿勢（武器も部位も同じ時刻の）から今の姿勢まで掃く。
            // それ以外の歩は飛ばす。区間の始めに無かった物（途中で生まれた武器・破片）は、次の区間まで当たらない。
            var weaponBefore = before;
            var partsBefore = poses;
            if ((holds || deadHand is not null) && EffectiveSelfEvery > 1)
            {
                if (!_selfSweepDue || _selfGraceInInterval.Contains(weapon) || !_beforeSelf.TryGetValue(weapon.Body.BodyId, out weaponBefore))
                {
                    continue;
                }

                partsBefore = _beforeSelf;
            }

            // 部位の一覧の写し（接触で破片が増えても、この歩の分だけを回す）。持ち主でない人から遠い物は、部位を 1 つも調べない（空の一覧。関節のつなぎは下で別に見る）。
            var reachable = holds || deadHand is not null || MayReach(weapon, weaponBefore, fighter, partsBefore);
            var parts = _partScratch;
            parts.Clear();
            if (reachable)
            {
                fighter.Voxels?.AddContactParts(parts); // 顔の層は頭の格子の直前（同じ剛体: 外の層から先に当たる）
            }

            // 組（格子 × 部位）の列を作って、最初に触れた組まで一度に解く（VoxelContact.ResolveFirst。触れない組は何も変えない）。触れた組の後始末
            // （Cut）をしてから、続きの組を今の状態で作り直す。触れた部位の残りの格子は、その部位を見始めたときの判断（振り分け・歩の前の姿勢）のまま
            // 続ける（前の入れ子の回し方と同じ）。生成時の重なりの印を消すのは、その部位まで解き終えたときだけ（触れた組より後の部位は作り直しで見直す）。
            // 部位の一覧に同じ体は 2 度出ない（AddContactParts は層と破片を足すだけ）: 出るなら、1 度目で消えた印を 2 度目が見ない違いが出る。
            var pushedBody = -1;
            var (fromPart, fromGrid, resumeBefore, resuming) = (0, 0, default(BodyState), false);
            var pairs = _pairScratch;
            var pairAt = _pairAtScratch;
            var spawnCleared = _spawnClearedScratch;

            // 外の層を斬り抜けた当たりの後始末は、下の層を解いた後にする（2026-12-24、体 171）: 後始末は武器の後ろの腕と体の運動量を相手へ渡す（Cut → CarryBody）。
            // 層を抜けただけの刃はまだ止まっていないのに、頭皮に触れた所で渡すと、頭が刃から逃げて（19 → 9 m/s）、同じ歩に頭蓋骨へ届く刃が遅くなっていた。
            (VoxelBody Grid, VoxelPart Part, VoxelContactResult Hit)? through = null;
            while (true)
            {
                pairs.Clear();
                pairAt.Clear();
                spawnCleared.Clear();
                for (var pi = fromPart; pi < parts.Count; pi++)
                {
                    var part = parts[pi];
                    var resume = resuming && pi == fromPart;
                    BodyState partBefore;
                    bool pushed;
                    if (resume)
                    {
                        (partBefore, pushed) = (resumeBefore, true);
                    }
                    else
                    {
                        if ((holds && IsGripping(fighter, part.Body.BodyId)) || deadHand?.Hand == part.Body.BodyId || (!includeHolder && touched.Contains(part)))
                        {
                            continue; // 握りはいつも手の剛体に触れている
                        }

                        if (holds && _spawnGrace.ContainsKey(weapon))
                        {
                            continue; // 生成から構えへ移る間は当たらない
                        }

                        if (holds && SpawnHeld(weapon, part.Body, out var separated))
                        {
                            // 生成のとき重なっていた所は、一度離れるまで当たらない（離れた印は、この部位まで解き終えたら消す）
                            if (separated)
                            {
                                spawnCleared.Add((pi, part.Body));
                            }

                            continue;
                        }

                        if (!partsBefore.TryGetValue(part.Body.BodyId, out partBefore))
                        {
                            continue;
                        }

                        // 剛体に乗った全ての格子（物 → 手の固定の順）で、同じ部位を調べる。腕の押す力は、最初に触れた格子だけが受ける
                        // （部位の側も同じ: 同じ剛体の顔の層に触れたら、その下の頭蓋骨には払わない）。
                        pushed = part.Body.BodyId == pushedBody;
                    }

                    for (var gi = resume ? fromGrid : 0; gi < weapon.Grids.Count; gi++)
                    {
                        var grid = weapon.Grids[gi];
                        if ((holds || deadHand is not null) && weapon.IsHandGrid(gi))
                        {
                            continue; // 握っている拳は持ち主の手: 素手の拳と同じく、自分の体は打たない（構えた拳はいつも自分の体に触れている）
                        }

                        if (!MayTouch(grid, weaponBefore, part.Body, partBefore))
                        {
                            continue;
                        }

                        var selfPair = holds || deadHand is not null;
                        var noPush = pushed || weapon.IsHandGrid(gi) || (selfPair && (!_holderPushOnSelf || carry)); // 腕の質量を足す武器は、握った本人の体へ押す力も無し（腕が自分の体を押す力は内力。深く斬れるようになった分、振り抜きの自傷が 107 → 533 セルに増えた）
                        var carried = carry && !noPush && !selfPair ? CarriedBehind(weapon, weaponBefore, part.Body.BodyId, partBefore) : 0f; // 握った本人の体に当たるときは足さない（腕と当たる体が同じ連なり: その有効質量は意味を持たない）
                        behind ??= MassBehind(weapon);
                        pairs.Add(new VoxelContact.Pair(grid, weaponBefore, part.Body, partBefore, noPush ? default : drive, MassBehindA: pushed || (selfPair && !_holderPushOnSelf) ? 0f : behind.Value, SpacingFactor: selfPair ? SelfSampleFactor : OtherSampleFactor, BlowBehindA: carried, WholeCellEdge: selfPair, GripA: selfPair ? null : GripOf(weapon, weaponBefore, partBefore.Position))); // 自分の体への当たりは刃先の楔を使わない（DEBT「刃先の幅と刃の後ろの腕の質量」(8)）
                        pairAt.Add((pi, gi));
                    }
                }

                var (touchedAt, hit) = pairs.Count == 0 ? (-1, null) : ResolveFirstProfiled(pairs, holds || deadHand is not null ? ContactKind.Self : includeHolder ? ContactKind.Other : ContactKind.Repass);
                var solvedThrough = hit is null ? int.MaxValue : pairAt[touchedAt].A;
                foreach (var (pi, body) in spawnCleared)
                {
                    if (pi <= solvedThrough)
                    {
                        _spawnOverlaps.Remove((weapon, body));
                    }
                }

                if (through is { } passed)
                {
                    Cut(weapon, passed.Grid, fighter, passed.Part, passed.Hit);
                    _contactStamp++; // 後始末は、触れた印（NoteBodyTouch）より後に体を動かす
                    through = null;
                }

                if (hit is null)
                {
                    break;
                }

                var (touchedPart, touchedGrid) = pairAt[touchedAt];
                var struck = parts[touchedPart];
                touched.Add(struck);
                pushedBody = hit.Stopped ? struck.Body.BodyId : pushedBody; // 顔の層で止まらず潰し抜けた打撃は、下の頭蓋骨にも腕の押す力を運ぶ
                if (!hit.Stopped && touchedPart + 1 < parts.Count && parts[touchedPart + 1].Body.BodyId == struck.Body.BodyId)
                {
                    through = (pairs[touchedAt].A, struck, hit);
                }
                else
                {
                    Cut(weapon, pairs[touchedAt].A, fighter, struck, hit);
                }

                NoteBodyTouch(weapon);
                (fromPart, fromGrid, resumeBefore, resuming) = (touchedPart, touchedGrid + 1, pairs[touchedAt].BBefore, true);
            }

            // 関節のつなぎ: 部位の間の隙間を通る刃も、関節の肉・骨に当たる。握った本人の体のつなぎは数えない（自分の体の中で押し合うだけ）。
            if (JointBridges && !holds && deadHand is null && UsesBladeSweep(weapon.Kind))
            {
                var bridgesStart = StepProfile.Begin();
                behind ??= MassBehind(weapon);
                ResolveBridges(weapon, before, drive, behind.Value, carry, fighter, includeHolder, poses);
                StepProfile.End(StepProfile.Slot.Bridges, bridgesStart);
            }
        }
    }

    /// <summary>計測のための、組の列の種類（握った本人の体・相手の体の最初の掃き・掃き直し・武器どうし）。結果には響かない。</summary>
    private enum ContactKind { Self, Other, Repass, Clash }

    /// <summary>
    /// 2026-12-01（性能の調べ。結果を変えない）: <see cref="VoxelContact.ResolveFirst"/> を、組の種類ごとに時間・呼び出し・近い掃きを数えて呼ぶ。
    /// 計測を切っていれば、ただの <c>ResolveFirst</c>（docs/plans/WEAPON_FRAME_BUDGET_PLAN.md 案 0）。
    /// </summary>
    private static (int Index, VoxelContactResult? Result) ResolveFirstProfiled(List<VoxelContact.Pair> pairs, ContactKind kind)
    {
        if (!StepProfile.Enabled)
        {
            return VoxelContact.ResolveFirst(pairs, 0);
        }

        var near = StepProfile.CountOf(StepProfile.Counter.NearSweeps);
        var start = StepProfile.Begin();
        var result = VoxelContact.ResolveFirst(pairs, 0);
        var (slot, nearCounter, callCounter) = kind switch
        {
            ContactKind.Self => (StepProfile.Slot.ContactSelf, StepProfile.Counter.NearSweepsSelf, StepProfile.Counter.CallsSelf),
            ContactKind.Other => (StepProfile.Slot.ContactOther, StepProfile.Counter.NearSweepsOther, StepProfile.Counter.CallsOther),
            ContactKind.Repass => (StepProfile.Slot.ContactRepass, StepProfile.Counter.NearSweepsRepass, StepProfile.Counter.CallsRepass),
            _ => (StepProfile.Slot.ContactClash, StepProfile.Counter.NearSweepsClash, StepProfile.Counter.CallsClash),
        };
        StepProfile.End(slot, start);
        StepProfile.Count(nearCounter, StepProfile.CountOf(StepProfile.Counter.NearSweeps) - near);
        StepProfile.Count(callCounter, 1);
        return result;
    }

    private static bool UsesBladeSweep(WeaponKind kind) => !Weapon.IsWorn(kind) || kind == WeaponKind.SickleClaw;

    private readonly HashSet<JointBridge> _touchedBridgeScratch = [];

    /// <summary>
    /// 武器 <paramref name="weapon"/> × 相手の関節のつなぎ（<see cref="JointBridge"/>）。つながった 2 つの部位の隙間にある組織を、部位と同じ接触（圧力と材質）で
    /// 解き、断たれたら、そのつなぎがつないでいた両側の部位のセルを壊す（骨が断たれたら落ちる、は部位の接触と同じ後始末）。
    /// 掃き直し（<paramref name="firstPass"/> でない）では、まだ触れていないつなぎだけ。
    /// </summary>
    private void ResolveBridges(Weapon weapon, BodyState before, Vector3 drive, float behind, bool carry, Fighter victim, bool firstPass, Dictionary<int, BodyState> poses)
    {
        if (victim.Voxels is not { } body)
        {
            return;
        }

        foreach (var bridge in body.Bridges)
        {
            if (!firstPass && _touchedBridgeScratch.Contains(bridge))
            {
                continue;
            }

            var (parent, child) = (bridge.Parent.Body.BodyId, bridge.Child.Body.BodyId);
            if (!victim.JointIntact(parent, child) || !poses.TryGetValue(parent, out var parentBefore) || !MayTouch(weapon.Body, before, bridge.Body, parentBefore))
            {
                continue;
            }

            var refreshStart = StepProfile.Begin();
            var near = bridge.RefreshNear(weapon.Body, before);
            StepProfile.End(StepProfile.Slot.BridgeRefresh, refreshStart);
            if (!near)
            {
                continue;
            }

            var carried = carry ? CarriedBehind(weapon, before, parent, parentBefore) : 0f;
            var hit = VoxelContact.Resolve(weapon.Body, before, bridge.Body, parentBefore, drive, massBehindA: behind, pressBeneath: false, blowBehindA: carried, gripA: GripOf(weapon, before, parentBefore.Position));
            CutBridge(weapon, victim, bridge, hit);
            if (hit.Touched)
            {
                _touchedBridgeScratch.Add(bridge);
                NoteBodyTouch(weapon);
            }
        }
    }

    /// <summary>
    /// 武器 × 関節のつなぎの接触の後始末: つなぎのセルが断たれたら、その両側の部位のセルを壊し（<see cref="JointBridge.Sever"/>）、部位ごとに
    /// 普通の接触と同じ後始末（<see cref="Wound(Weapon, VoxelBody, Fighter, VoxelPart, VoxelContactResult)"/>: 骨が断たれたら落とし、臓器が壊れたら死なせ、散らす）をする。
    /// 何も断たなかった接触は、親の部位への当たりとして残す（刃を止めた・かすめた）。
    /// </summary>
    private void CutBridge(Weapon weapon, Fighter victim, JointBridge bridge, VoxelContactResult hit)
    {
        if (!hit.Touched)
        {
            return;
        }

        Snapped(weapon, hit.SnappedA);
        var severed = hit.RemovedB.Count > 0 ? bridge.Sever(hit) : [];
        if (severed.Count == 0)
        {
            var bump = hit with { B = bridge.Parent.Body };
            _recentCuts.Add(bump);
            NoteContact(bump);
            return;
        }

        var first = true;
        foreach (var (part, cells) in severed)
        {
            var partHit = hit with { B = part.Body, RemovedA = first ? hit.RemovedA : [], RemovedB = cells, CrushedA = null, CrushedB = null, BentA = null, BentB = null };
            first = false;
            part.Body.UpdateMass(); // 部位のセルが減ったぶん、質量と剛体の形を合わせる（普通の接触は VoxelContact が呼ぶ）
            _recentCuts.Add(partHit);
            Wound(weapon, weapon.Body, victim, part, partHit);
        }
    }

    /// <summary>武器同士: 壊れた側の破片を散らし、折れた先を新しい武器の破片にする。</summary>
    private void Clash(Weapon a, Weapon b, VoxelBody gridA, VoxelBody gridB, VoxelContactResult hit)
    {
        if (!hit.Touched)
        {
            return;
        }

        _recentCuts.Add(hit);
        NoteContact(hit);
        NoteRestTouch(a, b);
        Shatter(hit, gridA, -hit.Normal, gridB, hit.Normal, fatal: false);
        // 金属と金属がぶつかった所: 火花（ぶつかった所の両方の材質が鉄のとき、近づく速さとともに）。
        if (BoxerAnatomy.IsMetal(MaterialNear(gridA, hit.Point)) && BoxerAnatomy.IsMetal(MaterialNear(gridB, hit.Point)))
        {
            var sa = _world.GetState(gridA.BodyId);
            var sb = _world.GetState(gridB.BodyId);
            var relative = (sa.LinearVelocity + Vector3.Cross(sa.AngularVelocity, hit.Point - sa.Position))
                - (sb.LinearVelocity + Vector3.Cross(sb.AngularVelocity, hit.Point - sb.Position));
            var speed = MathF.Max(MathF.Abs(Vector3.Dot(relative, hit.Normal)), relative.Length() * 0.5f);
            var along = relative.LengthSquared() > 1e-8f ? Vector3.Normalize(relative) : Vector3.Zero;
            MetalSparks(hit.Point, hit.Normal, along, speed);
        }

        Snapped(a, hit.SnappedA);
        Snapped(b, hit.SnappedB);
    }

    /// <summary><paramref name="body"/> の、ワールドの点 <paramref name="point"/> のいちばん近くの（1.5 セル以内の）埋まったセルの材質（無ければ 0）。</summary>
    private static byte MaterialNear(VoxelBody body, Vector3 point)
    {
        var grid = body.Grid;
        var local = body.WorldToGrid(point);
        var step = grid.CellSize;
        byte found = 0;
        var best = float.MaxValue;
        for (var x = -1; x <= 1; x++)
        {
            for (var y = -1; y <= 1; y++)
            {
                for (var z = -1; z <= 1; z++)
                {
                    var offset = new Vector3(x, y, z) * step;
                    if (grid.FilledCellAt(local + offset) is var i and >= 0 && offset.LengthSquared() < best)
                    {
                        best = offset.LengthSquared();
                        found = grid.MaterialAt(i);
                    }
                }
            }
        }

        return found;
    }

    /// <summary>武器 × 体の部位: 切られた肉と骨を散らし、骨が断たれたら落とし、臓器が壊れたら死なせる。</summary>
    private void Cut(Weapon weapon, VoxelBody grid, Fighter victim, VoxelPart part, VoxelContactResult hit)
    {
        var profileStart = StepProfile.Begin();
        CutCore(weapon, grid, victim, part, hit);
        StepProfile.End(StepProfile.Slot.Cut, profileStart);
    }

    private void CutCore(Weapon weapon, VoxelBody grid, Fighter victim, VoxelPart part, VoxelContactResult hit)
    {
        if (!hit.Touched)
        {
            return;
        }

        _recentCuts.Add(hit);
        Snapped(weapon, hit.SnappedA);
        NoteSiteHit(weapon, victim, part, hit);
        if (HolderOf(weapon) == victim && part.FragmentOf is null)
        {
            SelfTouches.Add(new SelfTouchEvent(victim, weapon, part.Kind, hit.RemovedB.Count, hit.Point));
        }

        // 物理の接触が頭を回した分（棍棒そのものの運動量）。
        var contactTwist = ContactBlow(part, hit, weapon.Body.BodyId);

        // 手にはめた物の打撃は拳の打撃（パンチ）: 拳と同じ物差しで数え、体の重さを運ぶ。壊れるのはボクセル同士の接触が壊した分だけ
        // （カタールの刃が斬った所も、メリケンサックの突起が潰した所も、同じ接触が壊した分）。
        if (Weapon.IsWorn(weapon.Kind))
        {
            var pointVelocity = weapon.Kind == WeaponKind.SickleClaw ? PreStepVelocityAt(weapon.Body.BodyId, hit.Point) : (Vector3?)null;
            if (!(part.FragmentOf is null && HolderOf(weapon) is { } puncher && puncher != victim
                && Punch(puncher, HandOf(weapon), victim, part, hit, contactTwist, UseLegacyWornImpact(puncher, weapon.Kind), pointVelocity)))
            {
                if (!contactTwist.IsZero && MayStrike(victim))
                {
                    victim.TwistHead(contactTwist);
                }

                NoteContact(hit); // 拳の打撃として数えた当たりは打撃音が鳴る。数えない触れ合い（軽い当たり）だけ当たった音
            }

            Wound(weapon, grid, victim, part, hit);
            return;
        }

        // 握った武器の打撃は、拳・肘・蹴りと同じく、連なった体どうしの衝突として運動量を渡す（HeldBlow）。1 振りに 1 度。
        var carried = false;
        if (!RoundOver && !Holding && part.FragmentOf is null && HolderOf(weapon) is { } swinger && swinger != victim && MayStrike(victim)
            && _weaponCooldown.GetValueOrDefault(weapon) <= 0f && _beforeStep.TryGetValue(weapon.Body.BodyId, out var weaponBefore))
        {
            // 当たる速さは、打たれた点に対する相対速度（拳・蹴り・肘と同じ。PunchMechanics.ClosingSpeed）。
            var struckVelocity = PreStepVelocityAt(part.Body.BodyId, hit.Point);
            var contactVelocity = weaponBefore.LinearVelocity + Vector3.Cross(weaponBefore.AngularVelocity, hit.Point - weaponBefore.Position);
            var contactSpeed = PunchMechanics.ClosingSpeed(contactVelocity, struckVelocity, hit.Direction);
            var swingHand = HandOf(weapon);
            if (contactSpeed >= MinimumBlowSpeed)
            {
                var delivered = HeldBlow(weapon, swinger, swingHand, victim, part, hit, contactTwist, contactVelocity, struckVelocity, contactSpeed);
                _weaponCooldown[weapon] = RehitCooldown;
                carried = true;

                // 得点も拳と同じ物差し: 運んだ運動量と当たる速さの鋭さ、急所の倍率から。
                var (kind, normalized, armHand) = victim.Locate(part.Body.BodyId, hit.Point);
                var zone = HitZones.Classify(kind, normalized, armHand.LocalSide());
                var strength = PunchMechanics.Damage(delivered) * PunchMechanics.Sharpness(contactSpeed);
                var damage = strength * ZoneDamage.Multiplier(zone);
                victim.Condition.ApplyHit(zone, damage);
                NoteHit(swinger, victim, zone, damage);

                // 体が壊れるのは、刃があってもなくても、ボクセル同士の接触（材質の圧力と骨の曲げ）が壊した分だけ（下の Wound）。
                // 皮膚の上からの圧力が体の中へ届くのは、拳・肘・蹴りと同じ（HeldPressure）。
                if (HeldPressure(part, hit, delivered, contactVelocity - struckVelocity, contactSpeed) is { } pressing)
                {
                    victim.TakePressure(pressing);
                }
                if (hit.RemovedA.Count + hit.RemovedB.Count == 0)
                {
                    ImpactFlash(hit.Point, hit.Direction, HitStrength(strength), swinger); // 何も削れなかった重い打撃も、当たったことを光で伝える（削れた当たりの光は Shatter）
                }

                WeaponHits.Add(new WeaponHitEvent(swinger, victim, part.Kind, zone, hit.Point, hit.RemovedB.Count, contactSpeed,
                    delivered, part.Kind == BodyPartKind.Head ? victim.LastHeadTwist : 0f, damage, hit.FaceA,
                    ContactPairs.Of(hit.FaceA, hit.FaceB) is { } pair ? ContactAudioOf(hit, pair, Math.Clamp(contactSpeed / ContactFullSpeed, 0f, 1f)) : null, contactVelocity, CutCellsOf(weapon, hit))
                {
                    Weapon = weapon,
                    WeaponPosition = weaponBefore.Position,
                    WeaponOrientation = weaponBefore.Orientation,
                });
            }
        }

        WeaponHitEvent? selfHit = null;
        // 自分の体を打った: 体の重さは乗らない（自分の体の中で押し合うだけ）。壊れるのは、相手を打つときと同じく接触が壊した分だけ。
        if (!RoundOver && !Holding && part.FragmentOf is null && HolderOf(weapon) == victim && !InReset && _selfCooldown.GetValueOrDefault(weapon) <= 0f
            && _beforeStep.TryGetValue(weapon.Body.BodyId, out var selfBefore))
        {
            var contactVelocity = selfBefore.LinearVelocity + Vector3.Cross(selfBefore.AngularVelocity, hit.Point - selfBefore.Position)
                - _world.GetState(part.Body.BodyId).LinearVelocity;
            var contactSpeed = MathF.Max(0f, Vector3.Dot(contactVelocity, hit.Direction));
            var delivered = hit.ImpulseOnB.Length();
            if (contactSpeed >= MinimumBlowSpeed && delivered > 0f)
            {
                _selfCooldown[weapon] = RehitCooldown; // 相手への 1 打の間（_weaponCooldown）とは別に数える
                var (kind, normalized, armHand) = victim.Locate(part.Body.BodyId, hit.Point);
                var zone = HitZones.Classify(kind, normalized, armHand.LocalSide());
                var strength = PunchMechanics.Damage(delivered) * PunchMechanics.Sharpness(contactSpeed);
                var damage = strength * ZoneDamage.Multiplier(zone);
                victim.Condition.ApplyHit(zone, damage);
                selfHit = new WeaponHitEvent(victim, victim, part.Kind, zone, hit.Point, hit.RemovedB.Count, contactSpeed, delivered, 0f, damage, hit.FaceA,
                    ContactPairs.Of(hit.FaceA, hit.FaceB) is { } pair ? ContactAudioOf(hit, pair, Math.Clamp(contactSpeed / ContactFullSpeed, 0f, 1f)) : null, CutCells: CutCellsOf(weapon, hit));
            }
        }

        if (!carried && selfHit is null)
        {
            NoteContact(hit); // 握った武器が体に当たって何も壊さなかった（刃の腹・止められた棍棒）
        }

        if (!carried && !contactTwist.IsZero)
        {
            victim.TwistHead(contactTwist); // 頭を打たれたら、拳と同じく、頭がねじられた速さで意識が飛ぶ（自分の棍棒でも）
        }

        if (selfHit is { } own)
        {
            SelfWeaponHits.Add(own with { HeadTwist = part.Kind == BodyPartKind.Head ? victim.LastHeadTwist : 0f });
        }

        Wound(weapon, grid, victim, part, hit);
    }

    /// <summary>
    /// 骨が断たれた・折れた（<see cref="BoneBreak"/>）: 体の関節を付け替え（<see cref="Fighter.Break"/>）、落ちた先は武器と箱で当たらないようにし、
    /// 知らせる。肉がまだつないでいれば「折れた」、断たれていれば「落ちた」。
    /// </summary>
    internal void BreakBone(Fighter victim, BoneBreak broken, float strength, string source = "")
    {
        victim.Break(broken);
        var arm = broken.Part.Kind is BodyPartKind.UpperArm or BodyPartKind.Forearm;
        if (broken.Fragment is { } fragment)
        {
            UntouchedByWeaponBoxes(fragment.Body.BodyId);
        }

        if (broken.Hangs)
        {
            BrokenBones.Add(new BoneBreakEvent(victim, broken.Part.Kind, broken.Point, broken.Bent, broken.Part.Body.BodyId, source));
            ShowMessage(arm ? "ARM BROKEN!" : broken.Part.Kind == BodyPartKind.Head ? "NECK BROKEN!" : "LEG BROKEN!", 1.2f);
            return;
        }

        _recentSevers.Add(new SeverEvent(broken.Point, strength, victim, broken.Part.Body.BodyId));
        ShowMessage(arm ? "ARM OFF!" : broken.Part.Kind == BodyPartKind.Head ? "HEAD OFF!" : "LEG OFF!", 1.2f);
    }

    /// <summary>
    /// 刃のある武器の接触が断った肉・皮膚のセルの数（音の斬る層の量。<see cref="WeaponHitEvent.CutCells"/>）。骨・臓器は傷の層が別に数えるので入れない。
    /// 刃の無い武器（打撲）が取ったセルは潰したもので、断ってはいない（Wound と同じ区別）。
    /// </summary>
    private static int CutCellsOf(Weapon weapon, VoxelContactResult hit) =>
        Weapon.IsBlunt(weapon.Kind) ? 0 : hit.RemovedB.Count(v => Audio.ImpactAudio.IsCutFlesh(v.Material));

    /// <summary>直近の <see cref="Step"/> で骨が折れて、肉だけでつながった所（切り落とされたものは <see cref="RecentSevers"/>）。</summary>
    public List<BoneBreakEvent> BrokenBones { get; } = [];

    /// <summary>
    /// 接触が体を壊した後: 骨が断たれたらその先を落とし、臓器が壊れたら死なせ、壊れたセルを散らす（刃のある物は振り抜けた向きへ、
    /// 刃の無い物は拳と同じ散り方）。握った武器も手にはめた物も同じ。
    /// </summary>
    private void Wound(Weapon weapon, VoxelBody grid, Fighter victim, VoxelPart part, VoxelContactResult hit)
    {
        if (hit.RemovedB.Count > 0 && OwnerOf(weapon) is { } holder)
        {
            NoteCut(holder, victim); // バトルロイヤルのとどめの記録（2 人の試合では何もしない）
        }

        Wound(grid, Weapon.IsBlunt(weapon.Kind) ? null : weapon, victim, part, hit);
    }

    /// <summary>
    /// 打った物（武器・蹴った脚の骨）<paramref name="striker"/> が相手の部位を壊した後始末。<paramref name="blade"/> は刃のある武器のとき
    /// （斬った体の破片を振り抜けた向きへ飛ばす）。蹴りと刃の無い武器は拳と同じ散り方なので null。
    /// </summary>
    private void Wound(VoxelBody striker, Weapon? blade, Fighter victim, VoxelPart part, VoxelContactResult hit)
    {
        var fatal = false;
        // 打撃の曲げで骨が折れた（肉は断たれていないので、ふつうはぶら下がる）。削られて断たれたのと同じ道を通る。
        if (part.FragmentOf is null && hit.BentFor(part.Body) is { } bend && victim.Voxels is { } bentBody && bentBody.BreakBent(part.Body.BodyId, bend) is { } bent)
        {
            BreakBone(victim, bent, 1f, "victim-bent");
        }

        if ((hit.RemovedB.Count > 0 || hit.CrushedFor(part.Body).Count > 0) && victim.Voxels is { } body) // 皮膚の下で潰れた分も（臓器が潰れれば死ぬことがある）
        {
            if (part.FragmentOf is null && body.BreakIfSevered(part.Body.BodyId) is { } broken)
            {
                BreakBone(victim, broken, 1f, "victim-severed");
            }

            fatal = DiesOfOrgans(victim, hit.Point, hit.Direction);
        }

        // 刃で斬った肉と骨は、刃が振り抜けた向きへ、刃に沿って扇に広がって飛ぶ（血しぶきのように）。刃の無い武器は拳と同じ散り方。
        Shatter(hit, striker, -hit.Normal, part.Body, hit.Normal, fatal, blade);
    }

    /// <summary>
    /// 蹴り: 蹴っている脚の骨（すね・足・つま先、膝蹴りなら腿）のボクセルが、相手の部位のボクセルと拳と同じ接触
    /// （<see cref="VoxelContact.Resolve"/>）で当たる。蹴り用の式・倍率は無い。脚の後ろの体の質量（<see cref="Fighter.KickImpactMass"/>）が
    /// 面の下へ伝わる力に効く（拳の <see cref="MassBehind"/> と同じ役割）。打った側の脚の骨も曲げられ、折れることがある。
    /// </summary>
    private void ResolveKicks()
    {
        var profileStart = StepProfile.Begin();
        ResolveKicksCore();
        StepProfile.End(StepProfile.Slot.Kicks, profileStart);
    }

    private void ResolveKicksCore()
    {
        // （箱どうしの衝突は FilterKickPairs が歩の前に切ってある。）
        foreach (var attacker in Fighters)
        {
            if (attacker.Voxels is not { } own)
            {
                continue;
            }

            foreach (var side in Hands)
            {
                if (!attacker.IsKicking(side))
                {
                    continue;
                }

                foreach (var kicker in own.Parts.Where(p => attacker.IsKickingBody(side, p.Body.BodyId)).ToList())
                {
                    if (!_beforeStep.TryGetValue(kicker.Body.BodyId, out var kickerBefore))
                    {
                        continue;
                    }

                    var behind = KickMassBehind(attacker, side, kicker, kickerBefore);
                    foreach (var victim in Fighters)
                    {
                        if (victim == attacker)
                        {
                            continue; // 自分以外の全員（2 人なら相手 1 人）
                        }

                        var pushedBody = -1;
                        foreach (var part in VoxelPartsOf([victim]).ToList())
                        {
                            if (_beforeStep.TryGetValue(part.Body.BodyId, out var partBefore) && MayTouch(kicker.Body, kickerBefore, part.Body, partBefore))
                            {
                                // 脚の後ろの体の質量は、同じ剛体の格子のうち打撃を止めた層（顔の層 → 頭蓋骨）までが受ける（顔の肉を潰し抜けた打撃は頭蓋骨にも運ぶ）。
                                var drive = attacker.DistalKickDrive(side, kicker.Body.BodyId);
                                var hit = VoxelContact.Resolve(kicker.Body, kickerBefore, part.Body, partBefore,
                                    driveA: drive, massBehindA: part.Body.BodyId == pushedBody ? 0f : behind);
                                pushedBody = hit.Touched && hit.Stopped ? part.Body.BodyId : pushedBody;
                                Kick(attacker, side, victim, kicker, part, hit);
                            }
                        }
                    }
                }
            }
        }
    }

    /// <summary>いま剛体の箱の衝突を切っている（蹴る脚の骨, 相手の部位）の組。</summary>
    private readonly HashSet<(int Kicker, int Part)> _kickFiltered = [];

    /// <summary>
    /// 物理の 1 歩の前: 蹴っている脚の骨と相手の部位は、箱どうしでは当たらないようにする（武器・はめる物と同じ。箱は格子を囲む
    /// 四角で、ボクセルの丸みより大きい。箱が先に止めると、ボクセルが重ならず接触（圧力のモデル）が起きない）。脚が蹴り終えたら戻す。
    /// 当たった力は <see cref="VoxelContact.Resolve"/> の力積と <see cref="ApplyHit"/> の運動量の受け渡しが運ぶ。
    /// </summary>
    private void FilterKickPairs()
    {
        if (_kickFiltered.Count == 0 && !Fighters.Any(f => Hands.Any(f.IsKicking)))
        {
            return; // 蹴っている脚が無く、切った組も無い（毎歩の割り当てを避ける）
        }

        var wanted = new HashSet<(int, int)>();
        foreach (var attacker in Fighters)
        {
            if (attacker.Voxels is not { } own)
            {
                continue;
            }

            foreach (var side in Hands.Where(attacker.IsKicking))
            {
                foreach (var kicker in own.Parts.Where(p => attacker.IsKickingBody(side, p.Body.BodyId)))
                {
                    foreach (var part in VoxelPartsOf(Fighters.Where(f => f != attacker)))
                    {
                        wanted.Add((kicker.Body.BodyId, part.Body.BodyId));
                    }
                }
            }
        }

        foreach (var pair in _kickFiltered.Where(p => !wanted.Contains(p)).ToList())
        {
            _world.SetPairCollisionEnabled(pair.Kicker, pair.Part, true);
            _kickFiltered.Remove(pair);
        }

        foreach (var pair in wanted)
        {
            if (_kickFiltered.Add(pair))
            {
                _world.SetPairCollisionEnabled(pair.Item1, pair.Item2, false);
            }
        }
    }

    /// <summary>蹴る骨の後ろで一緒に打ち込む質量 [kg]: 脚と体の有効質量（歩の前の速さの向きで）から、その骨自身を除いたもの。</summary>
    private float KickMassBehind(Fighter attacker, Hand side, VoxelPart kicker, BodyState before)
    {
        var speed = before.LinearVelocity.Length();
        if (speed < 1e-3f)
        {
            return 0f;
        }

        if (attacker.UsesArticulatedImpact)
        {
            return MathF.Max(0f, attacker.ArticulatedMass(kicker.Body.BodyId, before.Position, before.LinearVelocity / speed, speed) - _world.GetMass(kicker.Body.BodyId));
        }

        var factor = BodyFactor(attacker, before.LinearVelocity, before.Position, attacker.HipPosition(side), attacker.Parts.Pelvis, PreStepBodyVelocity(OpponentOf(attacker)), before.LinearVelocity);
        var total = attacker.KickImpactMass(side, before.Position, before.LinearVelocity / speed, out _, factor);
        return MathF.Max(0f, total - _world.GetMass(kicker.Body.BodyId));
    }

    private void Kick(Fighter attacker, Hand side, Fighter victim, VoxelPart kicker, VoxelPart part, VoxelContactResult hit)
    {
        if (!hit.Touched)
        {
            return;
        }

        _recentCuts.Add(hit);
        var contactTwist = ContactBlow(part, hit, kicker.Body.BodyId);

        if (!(part.FragmentOf is null && ScoreKick(attacker, side, victim, kicker, part, hit, contactTwist)))
        {
            if (!contactTwist.IsZero && MayStrike(victim))
            {
                victim.TwistHead(contactTwist);
            }

            NoteContact(hit);
        }

        Wound(kicker.Body, null, victim, part, hit);
        // 蹴った脚の骨も、相手の硬い所に当たれば曲げられる・削られる（折れた脚は蹴れなくなる）。
        if (attacker.Voxels is { } own)
        {
            if (hit.BentFor(kicker.Body) is { } bend && own.BreakBent(kicker.Body.BodyId, bend) is { } bent)
            {
                // 蹴った脚の骨が曲げられた接触の内訳（調べもの）: 相手の部位・曲げた断面が体から遠い端（足首側）のどこか・接触の力と速さ
                var dim = kicker.Body.Grid.Dimensions;
                var n = bend.Axis == 0 ? dim.X : bend.Axis == 1 ? dim.Y : dim.Z;
                var along = n > 1 ? bend.Slice / (float)(n - 1) : 0f;
                var distal = kicker.DistalHigh ? along : 1f - along;
                BreakBone(attacker, bent, 1f, $"kicker-bent other={part.Kind} distal={distal:0.00} ratio={bend.Ratio:0.0} force={hit.Force:0} approach={hit.ApproachSpeed:0.0}");
            }

            if (hit.RemovedA.Count > 0 && own.BreakIfSevered(kicker.Body.BodyId) is { } severed)
            {
                BreakBone(attacker, severed, 1f, "kicker-severed");
            }
        }
    }

    /// <summary>蹴りを打撃（<see cref="HitEvent"/>）として数える: 拳と同じ物差し（速さ・有効質量・部位の倍率）。数えたら true。</summary>
    private bool ScoreKick(Fighter attacker, Hand side, Fighter victim, VoxelPart kicker, VoxelPart part, VoxelContactResult hit, HeadBlow contactTwist)
    {
        if (RoundOver || Holding || !MayStrike(victim) || _kickCooldown.GetValueOrDefault((attacker, side)) > 0f
            || !_beforeStep.TryGetValue(kicker.Body.BodyId, out var before))
        {
            return false;
        }

        // 当たる速さは打つ点と打たれた点の相対速度（歩の前。PunchMechanics.ClosingSpeed）。向き（velocity）は打つ側の速度のまま。
        var velocity = before.LinearVelocity + Vector3.Cross(before.AngularVelocity, hit.Point - before.Position);
        var struck = PreStepVelocityAt(part.Body.BodyId, hit.Point);
        var speed = PunchMechanics.ClosingSpeed(velocity, struck, hit.Direction);
        if (speed <= 0f)
        {
            return false;
        }

        if (attacker.UsesArticulatedImpact)
        {
            // 脚が突っ張りになる当たり（腰から当たる点への線が当たる向きに揃い、体自身がその向きへ近づいている）では、体の質量が足へ乗る。関節の有効質量は足首・膝の筋のたわみで頭打ちになるので、
            // 突っ張りの式（連結度 × 体の有効質量 × 体自身の近づく速さの割合。運動量は体の動き以上に湧かない）を下限に足す（DEBT「踏みつけ・蹴りの体重」）。
            var strut = attacker.KickImpactMass(side, hit.Point, hit.Direction, out _,
                BodyFactor(attacker, velocity, hit.Point, attacker.HipPosition(side), attacker.Parts.Pelvis, struck, hit.Direction));
            return ArticulatedStrike(attacker, side, victim, part, hit, contactTwist, velocity, speed, kicker.Body.BodyId, attacker.KickingMass(side), _kickCooldown,
                kick: true, kickerPart: attacker.KickPartOf(side, kicker.Body.BodyId), strutMass: _tuning.KickStrutShare * PunchMechanics.Sharpness(speed) * strut);
        }

        var drive = BodyFactor(attacker, velocity, hit.Point, attacker.HipPosition(side), attacker.Parts.Pelvis, struck, hit.Direction);
        var impactMass = attacker.KickImpactMass(side, hit.Point, hit.Direction, out var bodyShare, drive);
        var (kind, normalized, armHand) = victim.Locate(part.Body.BodyId, hit.Point);
        var zone = HitZones.Classify(kind, normalized, armHand.LocalSide());
        var damage = PunchMechanics.Damage(impactMass * speed) * PunchMechanics.Sharpness(speed) * ZoneDamage.Multiplier(zone);
        if (damage < MinimumDamage)
        {
            return false;
        }

        _kickCooldown[(attacker, side)] = RehitCooldown;
        var face = hit.A == part.Body ? hit.FaceB : hit.FaceA;
        ApplyHit(new HitEvent(attacker, side, victim, zone, hit.Point, speed, impactMass, bodyShare, damage, face, Kick: true, KickerPart: attacker.KickPartOf(side, kicker.Body.BodyId)), part.Body.BodyId, velocity, carve: false, alsoTwist: contactTwist);
        return true;
    }

    /// <summary>
    /// 肘打ち: 肘を出している腕の上腕・前腕の骨のセルが、相手の部位のセルと拳・蹴りと同じ接触（<see cref="VoxelContact.Resolve"/>）で当たる。
    /// 肘用の式・倍率は無い。肩・体の質量（<see cref="Fighter.ElbowImpactMass"/>）が面の下へ伝わる力に効き、肘の先の狭い面（骨・肘頭の小さな接触面積）に
    /// 力が集まる（圧力）ぶん、同じ速さの拳（グローブの広い面）より深く削れる。
    /// </summary>
    private void ResolveElbows()
    {
        foreach (var attacker in Fighters)
        {
            if (attacker.Voxels is not { } own)
            {
                continue;
            }

            foreach (var side in Hands)
            {
                if (!attacker.IsElbowing(side))
                {
                    continue;
                }

                foreach (var striker in own.Parts.Where(p => attacker.IsElbowingBody(side, p.Body.BodyId)).ToList())
                {
                    if (!_beforeStep.TryGetValue(striker.Body.BodyId, out var strikerBefore))
                    {
                        continue;
                    }

                    var behind = ElbowMassBehind(attacker, side, striker, strikerBefore);
                    foreach (var victim in Fighters)
                    {
                        if (victim == attacker)
                        {
                            continue; // 自分以外の全員（2 人なら相手 1 人）
                        }

                        var pushedBody = -1;
                        foreach (var part in VoxelPartsOf([victim]).ToList())
                        {
                            if (_beforeStep.TryGetValue(part.Body.BodyId, out var partBefore) && MayTouch(striker.Body, strikerBefore, part.Body, partBefore))
                            {
                                // 腕の後ろの体の質量は、同じ剛体の格子のうち打撃を止めた層（顔の層 → 頭蓋骨）までが受ける（顔の肉を潰し抜けた打撃は頭蓋骨にも運ぶ）。
                                var hit = VoxelContact.Resolve(striker.Body, strikerBefore, part.Body, partBefore, massBehindA: part.Body.BodyId == pushedBody ? 0f : behind);
                                pushedBody = hit.Touched && hit.Stopped ? part.Body.BodyId : pushedBody;
                                Elbow(attacker, side, victim, striker, part, hit);
                            }
                        }
                    }
                }
            }
        }
    }

    /// <summary>いま剛体の箱の衝突を切っている（肘を出している腕の骨, 相手の部位）の組。</summary>
    private readonly HashSet<(int Striker, int Part)> _elbowFiltered = [];

    /// <summary>物理の 1 歩の前: 肘を出している腕の骨と相手の部位は、箱どうしでは当たらないようにする（蹴りと同じ理由: 箱が先に止めるとボクセルの接触が起きない）。</summary>
    private void FilterElbowPairs()
    {
        if (_elbowFiltered.Count == 0 && !AnyoneElbowing())
        {
            return;
        }

        var wanted = new HashSet<(int, int)>();
        foreach (var attacker in Fighters)
        {
            if (attacker.Voxels is not { } own)
            {
                continue;
            }

            foreach (var side in Hands.Where(attacker.IsElbowing))
            {
                foreach (var striker in own.Parts.Where(p => attacker.IsElbowingBody(side, p.Body.BodyId)))
                {
                    foreach (var part in VoxelPartsOf(Fighters.Where(f => f != attacker)))
                    {
                        wanted.Add((striker.Body.BodyId, part.Body.BodyId));
                    }
                }
            }
        }

        foreach (var pair in _elbowFiltered.Where(p => !wanted.Contains(p)).ToList())
        {
            _world.SetPairCollisionEnabled(pair.Striker, pair.Part, true);
            _elbowFiltered.Remove(pair);
        }

        foreach (var pair in wanted)
        {
            if (_elbowFiltered.Add(pair))
            {
                _world.SetPairCollisionEnabled(pair.Item1, pair.Item2, false);
            }
        }
    }

    /// <summary>肘の骨の後ろで一緒に打ち込む質量 [kg]: 腕と体の有効質量（歩の前の速さの向きで）から、その骨自身を除いたもの。</summary>
    private float ElbowMassBehind(Fighter attacker, Hand side, VoxelPart striker, BodyState before)
    {
        var speed = before.LinearVelocity.Length();
        if (speed < 1e-3f)
        {
            return 0f;
        }

        if (attacker.UsesArticulatedImpact)
        {
            return MathF.Max(0f, attacker.ArticulatedMass(striker.Body.BodyId, before.Position, before.LinearVelocity / speed, speed) - _world.GetMass(striker.Body.BodyId));
        }

        var factor = BodyFactor(attacker, before.LinearVelocity, before.Position, attacker.ShoulderPosition(side), attacker.Parts.Chest, PreStepBodyVelocity(OpponentOf(attacker)), before.LinearVelocity);
        var total = attacker.ElbowImpactMass(side, before.Position, before.LinearVelocity / speed, out _, factor);
        return MathF.Max(0f, total - _world.GetMass(striker.Body.BodyId));
    }

    private void Elbow(Fighter attacker, Hand side, Fighter victim, VoxelPart striker, VoxelPart part, VoxelContactResult hit)
    {
        if (!hit.Touched)
        {
            return;
        }

        _recentCuts.Add(hit);
        var contactTwist = ContactBlow(part, hit, striker.Body.BodyId);

        if (!(part.FragmentOf is null && ScoreElbow(attacker, side, victim, striker, part, hit, contactTwist)))
        {
            if (!contactTwist.IsZero && MayStrike(victim))
            {
                victim.TwistHead(contactTwist);
            }

            NoteContact(hit);
        }

        Wound(striker.Body, null, victim, part, hit);
        // 打った側の腕の骨も、相手の硬い所に当たれば曲げられる・削られる（折れた腕は肘を出せない）。
        if (attacker.Voxels is { } own)
        {
            if (hit.BentFor(striker.Body) is { } bend && own.BreakBent(striker.Body.BodyId, bend) is { } bent)
            {
                BreakBone(attacker, bent, 1f, "striker-bent");
            }

            if (hit.RemovedA.Count > 0 && own.BreakIfSevered(striker.Body.BodyId) is { } severed)
            {
                BreakBone(attacker, severed, 1f, "striker-severed");
            }
        }
    }

    /// <summary>肘打ちを打撃（<see cref="HitEvent"/>）として数える: 拳・蹴りと同じ物差し（速さ・有効質量・部位の倍率）。数えたら true。</summary>
    private bool ScoreElbow(Fighter attacker, Hand side, Fighter victim, VoxelPart striker, VoxelPart part, VoxelContactResult hit, HeadBlow contactTwist)
    {
        if (RoundOver || Holding || !MayStrike(victim) || _elbowCooldown.GetValueOrDefault((attacker, side)) > 0f
            || !_beforeStep.TryGetValue(striker.Body.BodyId, out var before))
        {
            return false;
        }

        // 当たる速さは打つ点と打たれた点の相対速度（歩の前。PunchMechanics.ClosingSpeed）。向き（velocity）は打つ側の速度のまま。
        var velocity = before.LinearVelocity + Vector3.Cross(before.AngularVelocity, hit.Point - before.Position);
        var struck = PreStepVelocityAt(part.Body.BodyId, hit.Point);
        var speed = PunchMechanics.ClosingSpeed(velocity, struck, hit.Direction);
        if (speed <= 0f)
        {
            return false;
        }

        if (attacker.UsesArticulatedImpact)
        {
            return ArticulatedStrike(attacker, side, victim, part, hit, contactTwist, velocity, speed, striker.Body.BodyId, attacker.ArmMass(side), _elbowCooldown, elbow: true);
        }

        var drive = BodyFactor(attacker, velocity, hit.Point, attacker.ShoulderPosition(side), attacker.Parts.Chest, struck, hit.Direction);
        var impactMass = attacker.ElbowImpactMass(side, hit.Point, hit.Direction, out var bodyShare, drive);
        var (kind, normalized, armHand) = victim.Locate(part.Body.BodyId, hit.Point);
        var zone = HitZones.Classify(kind, normalized, armHand.LocalSide());
        var damage = PunchMechanics.Damage(impactMass * speed) * PunchMechanics.Sharpness(speed) * ZoneDamage.Multiplier(zone);
        if (damage < MinimumDamage)
        {
            return false;
        }

        _elbowCooldown[(attacker, side)] = RehitCooldown;
        var face = hit.A == part.Body ? hit.FaceB : hit.FaceA;
        ApplyHit(new HitEvent(attacker, side, victim, zone, hit.Point, speed, impactMass, bodyShare, damage, face, Elbow: true), part.Body.BodyId, velocity, carve: false, alsoTwist: contactTwist);
        return true;
    }

    /// <summary>
    /// 物理の接触（ボクセルの接触の力積）が頭に掛けた撃力。打たれた部位が付いた頭でなければ無し。当たる速さは打つ剛体 <paramref name="strikerBody"/> と
    /// 打たれた点の相対速度（歩の前。<see cref="PunchMechanics.ClosingSpeed"/>）。
    /// </summary>
    private HeadBlow ContactBlow(VoxelPart part, VoxelContactResult hit, int strikerBody)
    {
        if (part.Kind != BodyPartKind.Head || part.FragmentOf is not null || hit.ImpulseOnB.LengthSquared() <= 0f)
        {
            return default;
        }

        var head = _world.GetState(part.Body.BodyId);
        var speed = MathF.Max(0f, PunchMechanics.ClosingSpeed(PreStepVelocityAt(strikerBody, hit.Point), PreStepVelocityAt(part.Body.BodyId, hit.Point), hit.Direction));
        return HeadBlow.At(head.Position, hit.Point, hit.ImpulseOnB, speed);
    }

    /// <summary>
    /// グローブが相手の体に当たった: 拳の打撃（<see cref="HitEvent"/>）として数える。拳の速さ（歩の前）の、当たる向きの分が打撃の速さ、
    /// 乗る質量は拳の有効質量（<see cref="Fighter.ImpactMass(Hand, Vector3)"/>）。ダメージが小さすぎる触れ合い・押し合いは数えない（拳の打撃と同じ）。
    /// 体を削るのはボクセル同士の接触が壊した分だけ（エネルギーで掘る近道は使わない）。数えたら true。
    /// </summary>
    private bool Punch(Fighter attacker, Hand hand, Fighter victim, VoxelPart part, VoxelContactResult hit, HeadBlow contactTwist, bool legacyImpact, Vector3? pointVelocity = null)
    {
        if (RoundOver || Holding || !MayStrike(victim) || _hitCooldown[(attacker, hand)] > 0f)
        {
            return false; // ダウンから立ち直った直後の一呼吸も、拳の打撃は数えない
        }

        // 当たる速さは拳と打たれた点の相対速度（歩の前。PunchMechanics.ClosingSpeed）: 下がる相手に付いたまま押す拳は打撃にならない。
        // 向き（velocity: へこみ・押し込み・体の有効質量の向き）は拳の速度のまま。
        var velocity = pointVelocity ?? _preStepGloveVelocity[(attacker, hand)];
        var struck = PreStepVelocityAt(part.Body.BodyId, hit.Point);
        var speed = PunchMechanics.ClosingSpeed(velocity, struck, hit.Direction);
        if (speed <= 0f)
        {
            return false;
        }

        if (attacker.UsesArticulatedImpact)
        {
            return ArticulatedPunch(attacker, hand, victim, part, hit, contactTwist, velocity, speed);
        }

        float impactMass;
        var bodyShare = 0f;
        if (!legacyImpact)
        {
            // 接触ソルバーが実際に渡した法線方向の力積だけを得点の運動量に使う。
            impactMass = MathF.Abs(Vector3.Dot(hit.ImpulseOnB, hit.Normal)) / speed;
        }
        else
        {
            var drive = BodyFactor(attacker, velocity, hit.Point, attacker.ShoulderPosition(hand), attacker.Parts.Chest, struck, hit.Direction);
            impactMass = attacker.ImpactMass(hand, velocity, out bodyShare, drive);
        }
        var (kind, normalized, armHand) = victim.Locate(part.Body.BodyId, hit.Point);
        var zone = HitZones.Classify(kind, normalized, armHand.LocalSide());
        var damage = PunchMechanics.Damage(impactMass * speed) * PunchMechanics.Sharpness(speed) * ZoneDamage.Multiplier(zone);
        if (damage < MinimumDamage)
        {
            return false;
        }

        _hitCooldown[(attacker, hand)] = RehitCooldown;
        if (!legacyImpact && !contactTwist.IsZero)
        {
            victim.TwistHead(contactTwist);
        }

        // 打った面の材質（はめた物の側）: 打撃音を、グローブ・素手・鉄で変える。
        var face = hit.A == part.Body ? hit.FaceB : hit.FaceA;
        ApplyHit(new HitEvent(attacker, hand, victim, zone, hit.Point, speed, impactMass, bodyShare, damage, face),
            part.Body.BodyId, velocity, carve: false, alsoTwist: legacyImpact ? contactTwist : default, legacyWornImpact: legacyImpact); // 接触の回しは上で数えた（二重に数えない）
        return true;
    }

    /// <summary>
    /// グローブの打撃を、関節で連なった両者の体の衝突として解く（関節駆動でない体は全部）。
    /// 力積 J = (1 + 反発) × 近づく速さ × 換算質量（1/m打つ側 + 1/m打たれる側 の逆数）。m は当たった点・当たる向きの <see cref="Fighter.ArticulatedMass"/>。
    /// ボクセルの接触が 2 つの剛体（グローブと打たれた部位）だけで渡した法線の力積との差を、当たった点に作用・反作用で加える（体への伝わりは関節の拘束が解く）。
    /// 頭なら、点のずれが回した分を接触の回しに足して脳しんとう。得点の運動量は J（乗った質量は J ÷ 速さ）。
    /// </summary>
    private bool ArticulatedPunch(Fighter attacker, Hand hand, Fighter victim, VoxelPart part, VoxelContactResult hit, HeadBlow contactTwist, Vector3 velocity, float speed)
    {
        var glove = hit.A == part.Body ? hit.B : hit.A;
        return ArticulatedStrike(attacker, hand, victim, part, hit, contactTwist, velocity, speed, glove.BodyId, attacker.ArmMass(hand), _hitCooldown);
    }

    /// <summary>
    /// 拳・肘・蹴りの打撃を、関節で連なった両者の体の衝突として解く（拳の <see cref="ArticulatedPunch"/> を一般にしたもの。同じ現象に式は 1 つ）。
    /// <paramref name="strikerBody"/> は打った側の剛体（グローブ・肘の骨・蹴る骨）、<paramref name="ownMass"/> はその道具そのものの質量（腕・脚。体の分の見積もりの引き算）、
    /// <paramref name="cooldown"/> は同じ道具の連続した当たりを数えない間隔の表。
    /// </summary>
    private bool ArticulatedStrike(Fighter attacker, Hand hand, Fighter victim, VoxelPart part, VoxelContactResult hit, HeadBlow contactTwist, Vector3 velocity, float speed,
        int strikerBody, float ownMass, Dictionary<(Fighter, Hand), float> cooldown, bool elbow = false, bool kick = false, KickPart kickerPart = KickPart.None, float strutMass = 0f)
    {
        var direction = hit.Direction.LengthSquared() > 1e-12f ? Vector3.Normalize(hit.Direction) : Vector3.Normalize(velocity);
        var striker = MathF.Max(attacker.ArticulatedMass(strikerBody, hit.Point, direction, speed), strutMass);
        var struckMass = victim.ArticulatedMass(part.Body.BodyId, hit.Point, direction, speed);
        // 倒れた相手を真上から蹴る・踏む: 床が相手を支えているので、当たる部位は 10 kg ほどでなく床ごと止まる（近道: FloorSupportShare）。
        var floorSupport = kick && victim.State != FighterState.Standing ? Math.Clamp(-direction.Y, 0f, 1f) * _tuning.FloorSupportShare : 0f;
        var floorBacked = struckMass / MathF.Max(1e-3f, 1f - floorSupport);
        var reduced = 1f / ((1f / MathF.Max(1e-3f, striker)) + (1f / MathF.Max(1e-3f, floorBacked)));
        var impulse = (1f + VoxelContact.Restitution) * speed * reduced;
        var impactMass = impulse / speed;
        var (kind, normalized, armHand) = victim.Locate(part.Body.BodyId, hit.Point);
        var zone = HitZones.Classify(kind, normalized, armHand.LocalSide());
        var damage = PunchMechanics.Damage(impulse) * PunchMechanics.Sharpness(speed) * ZoneDamage.Multiplier(zone);
        if (damage < MinimumDamage)
        {
            return false;
        }

        cooldown[(attacker, hand)] = RehitCooldown;
        // 接触が 2 つの剛体だけで渡した分との差を、当たった点に作用・反作用で加える。
        var given = MathF.Abs(Vector3.Dot(hit.ImpulseOnB, hit.Normal));
        var extra = direction * MathF.Max(0f, impulse - given) * (1f - floorSupport); // 床が受けた分は相手の体を動かさない
        var struckState = _world.GetState(part.Body.BodyId);
        var extraBlow = HeadBlow.At(struckState.Position, hit.Point, extra, speed);
        victim.SpreadImpulse(part.Body.BodyId, hit.Point, extra, struckMass); // 当たった部位は質量 × J / M_eff、残りは連なった体の木へ（軽い部位 1 つへ集めない: P9-3）
        attacker.SpreadImpulse(strikerBody, hit.Point, -(extra / MathF.Max(1e-3f, 1f - floorSupport)), striker);
        if (part.Body.BodyId == victim.Parts.Head)
        {
            victim.TwistHead(contactTwist + extraBlow); // 頭がねじられた分だけ脳しんとう（接触の回しと、足した力積の回し）
        }

        var bodyShare = striker > 1e-3f ? Math.Clamp((striker - ownMass) / striker, 0f, 1f) : 0f;
        var face = hit.A == part.Body ? hit.FaceB : hit.FaceA;
        ApplyHit(new HitEvent(attacker, hand, victim, zone, hit.Point, speed, impactMass, bodyShare, damage, face, Kick: kick, KickerPart: kickerPart, Elbow: elbow),
            part.Body.BodyId, velocity, carve: false, alsoTwist: contactTwist, carryBody: false);
        return true;
    }

    /// <summary>
    /// 刃が振り抜けた所の、斬った側の動き:当たった所の刃の速さ（打たれた部位に対して、歩の前の姿勢から）と、刃の向き（ワールド）。
    /// </summary>
    private (Vector3 Swing, Vector3 Blade) SwingAt(Weapon weapon, VoxelBody struck, Vector3 point)
    {
        var w = _beforeStep.TryGetValue(weapon.Body.BodyId, out var before) ? before : _world.GetState(weapon.Body.BodyId);
        var p = _world.GetState(struck.BodyId);
        var swing = (w.LinearVelocity + Vector3.Cross(w.AngularVelocity, point - w.Position)) - (p.LinearVelocity + Vector3.Cross(p.AngularVelocity, point - p.Position));
        return (swing, Vector3.Transform(Vector3.UnitX, w.Orientation));
    }

    /// <summary>武器ごとの、つながりと握る所を最後に調べたときの、格子の形の版と握られていた所（どちらも変わっていなければ調べ直さない）。</summary>
    private readonly Dictionary<Weapon, (int Version, IReadOnlyList<VoxelHold> Holds)> _connectedAt = [];
    private readonly List<Weapon> _disconnectScratch = [];

    /// <summary>
    /// 削れて途中のセルが無くなり、つながっていない部分が出た武器を分ける（物理: つながっていない物は別の物）。握っている拳の中に残った部分
    /// （<see cref="VoxelBody.Holds"/>。どの拳の中にも無ければ、握る所に近い部分、握られていなければ最も大きい部分）が元の剛体に残り、ほかの部分は
    /// 折れて分かれたとき（<see cref="Snapped"/>）と同じ道で、元と同じ材料の別の剛体として落ちる。その後、拳の中にセルが残っていない手は武器を放す
    /// （<see cref="DropLostGrips"/>）。格子が削れた・手が柄の上を動いた歩だけ調べる。手にはめる物は握り方が別（手に付く）なので対象外（CLAUDE.md §8）。
    /// </summary>
    private void SplitDisconnectedWeapons()
    {
        if (_weapons.Count == 0)
        {
            return;
        }

        var profileStart = StepProfile.Begin();
        _disconnectScratch.Clear();
        foreach (var weapon in _weapons)
        {
            if ((!Weapon.IsWorn(weapon.Kind) || weapon.Kind == WeaponKind.SickleClaw)
                && (!_connectedAt.TryGetValue(weapon, out var known) || known.Version != weapon.Body.Grid.GeometryVersion || !ReferenceEquals(known.Holds, weapon.Body.Holds)))
            {
                _disconnectScratch.Add(weapon);
            }
        }

        foreach (var weapon in _disconnectScratch)
        {
            var body = weapon.Body;
            if (!_connectedAt.TryGetValue(weapon, out var known) || known.Version != body.Grid.GeometryVersion)
            {
                Vector3? keepNear = HolderOf(weapon) is { } holder
                    ? (holder.WieldedGrip(HandOf(weapon)) ?? Weapon.GripOf(weapon.Kind)) - body.GridCenterLocal
                    : FootingOf(weapon); // 床に立てた壁は、足元（床に載っている所）につながった側が残る
                foreach (var piece in body.SeverDisconnected(keepNear))
                {
                    Snapped(weapon, piece);
                }

                KeepSlidesOnCells(weapon);
            }

            DropLostGrips(weapon);
            _connectedAt[weapon] = (body.Grid.GeometryVersion, body.Holds);
        }

        StepProfile.End(StepProfile.Slot.Disconnect, profileStart);
    }

    private void Snapped(Weapon from, VoxelBody? piece)
    {
        if (piece is null)
        {
            return;
        }

        Track(Weapon.PieceOf(from.Kind, piece), prime: false);
        if (!Weapon.IsFixture(from.Kind))
        {
            NoteBreak(from.Body, piece);
            ShowMessage("SNAP!", 1f); // 壁の崩れは塊ごとに出さない（解体現場で表示があふれる）
        }
    }

    /// <summary>
    /// 折れた音を残す（音だけ。試合の値・乱数には触らない）。折れた所の材質は、離れた片のうち残った側の重心にいちばん近いセル
    /// （柄が木・頭が鉄の斧でも、割れた所の材質で鳴る）。
    /// </summary>
    private void NoteBreak(VoxelBody rest, VoxelBody piece)
    {
        var restCenter = _world.GetState(rest.BodyId).Position;
        var grid = piece.Grid;
        var toWorld = piece.GridToWorld();
        var nearest = -1;
        var best = float.MaxValue;
        for (var i = 0; i < grid.CellCount; i++)
        {
            if (grid.MaterialAt(i) == 0)
            {
                continue;
            }

            var (x, y, z) = grid.Coordinates(i);
            var distance = Vector3.DistanceSquared(Vector3.Transform(grid.CellCenter(x, y, z), toWorld), restCenter);
            if (distance < best)
            {
                (nearest, best) = (i, distance);
            }
        }

        if (nearest < 0 || !WeaponBreakSound.Breaks(grid.MaterialAt(nearest)))
        {
            return;
        }

        var at = grid.Coordinates(nearest);
        var point = Vector3.Transform(grid.CellCenter(at.X, at.Y, at.Z), toWorld);
        _recentShatters.Add(new ShatterEvent(point, [], Fatal: false, Break: new WeaponBreak(grid.MaterialAt(nearest), HalfOf(grid), HalfOf(rest.Grid))));
    }

    private static BrokenHalf HalfOf(VoxelGrid grid)
    {
        var size = (grid.OccupiedBounds()?.HalfExtents ?? Vector3.Zero) * 2f;
        float[] sorted = [size.X, size.Y, size.Z];
        Array.Sort(sorted);
        return new BrokenHalf(sorted[2], sorted[1], sorted[0], grid.FilledCount * grid.CellVolume);
    }

    /// <summary>
    /// 接触で壊れたセルを、その材質の色の破片にして飛ばす（体の削れと同じ <see cref="SpawnDebris"/>）。破片は壊れた側の面から外へ、
    /// 切る向きに流れて飛ぶ。砕ける音の粒も 1 セル 1 粒。
    /// 刃のある武器（<c>blade</c>）が体を斬ったときは、体の破片を振り抜けた向きへ飛ばす（<see cref="SliceOff"/>）。
    /// </summary>
    private void Shatter(VoxelContactResult hit, VoxelBody a, Vector3 outOfA, VoxelBody b, Vector3 outOfB, bool fatal, Weapon? blade = null)
    {
        var profileStart = StepProfile.Begin();
        ShatterCore(hit, a, outOfA, b, outOfB, fatal, blade);
        StepProfile.End(StepProfile.Slot.Debris, profileStart);
    }

    private void ShatterCore(VoxelContactResult hit, VoxelBody a, Vector3 outOfA, VoxelBody b, Vector3 outOfB, bool fatal, Weapon? blade = null)
    {
        var removed = hit.RemovedA.Count + hit.RemovedB.Count;
        if (removed == 0 && !fatal)
        {
            return;
        }

        var strength = Math.Clamp(removed / 80f, 0.15f, 1f);
        var chipSpeed = _tuning.ChipSpeed * (0.5f + (1.3f * strength));
        _chips.Clear();
        _chunks.Clear();
        AddChips(a, hit.RemovedA, outOfA, hit.Direction, chipSpeed);
        var materials = new List<byte>();
        if (blade is not null)
        {
            // 刃で斬った体: つながって剥がれた所は塊で、振り抜けた向きへ（SliceOff）。武器の側の欠片だけ、ふつうに散らす。
            var (swing, axis) = SwingAt(blade, b, hit.Point);
            SliceOff(b, hit.RemovedB, swing, axis, outOfB, chipSpeed);
            materials.AddRange(hit.RemovedB.Select(v => v.Material));
            if (_chips.Count > 0)
            {
                SpawnDebris(_chips, hit.Point, hit.Direction, strength, attacker: null, recoil: Vector3.Zero, from: b);
            }
        }
        else
        {
            AddChips(b, hit.RemovedB, outOfB, hit.Direction, chipSpeed);
            SpawnDebris(_chips, hit.Point, hit.Direction, strength, attacker: null, recoil: Vector3.Zero, from: b);
        }

        SpawnChunks(_chunks, Vector3.Zero, b);
        NoteCrumble(hit.Point, a, hit.RemovedA);
        NoteCrumble(hit.Point, b, hit.RemovedB);
        materials.AddRange(_chips.Select(c => c.Material));
        materials.AddRange(_chunks.SelectMany(c => c.Cells.Select(cell => cell.Material)));
        var grains = new ShatterGrain[materials.Count];
        for (var i = 0; i < grains.Length; i++)
        {
            grains[i] = new ShatterGrain(materials[i], MathF.Min(0.3f, (i * 0.0035f) + (0.002f * (1f + Jitter()))));
        }

        _recentShatters.Add(new ShatterEvent(hit.Point, grains, fatal, Cut: blade is not null)); // 刃のある武器の接触が取ったセルは断った（音の斬る層）。打撲の武器・蹴り・刃どうしは潰した・欠けた
    }

    /// <summary>
    /// 刃のひと太刀で剥がれたボクセル: 格子の上で面でつながっている同じ組織のもの（<see cref="VoxelClumps"/>）は 1 つの塊になって剥がれ、刃が振り抜けた向き（<paramref name="swing"/>）へ、
    /// 刃の速さの一部をもらって飛ぶ（向きのばらつきは小さく: 刃の面に沿って ±10°、面の外へは ±4°）。塊は刃の進む向きへ前転するように回る。
    /// 1 つだけで剥がれたボクセルと、塊の縁から少しだけ欠ける細かい欠片は、同じ向きへ、少し速く。血は塊から振り抜けた向きへ垂れる。
    /// 拳の削れのような放射状の散り方・当たった所の光の輪はない。
    /// </summary>
    private void SliceOff(VoxelBody body, IReadOnlyList<RemovedVoxel> removed, Vector3 swing, Vector3 blade, Vector3 outward, float chipSpeed)
    {
        if (removed.Count == 0)
        {
            return;
        }

        var speed = swing.Length();
        var dir = speed > 0.3357f ? swing / speed : -outward;
        var across = blade - (Vector3.Dot(blade, dir) * dir);
        across = across.LengthSquared() > 1e-6f ? Vector3.Normalize(across) : Vector3.Normalize(Vector3.Cross(dir, outward) + new Vector3(1e-4f));
        var side = Vector3.Cross(dir, across);
        var s = _world.GetState(body.BodyId);
        var toWorld = body.GridToWorld(s);
        var cell = body.Grid.CellSize;
        var fling = MathF.Max(chipSpeed, speed * SprayShare);
        Vector3 Heading(float spreadAcross, float spreadSide) => Vector3.Normalize(dir + (across * (spreadAcross * Jitter())) + (side * (spreadSide * Jitter())));
        Vector3 PointVelocity(Vector3 p) => s.LinearVelocity + Vector3.Cross(s.AngularVelocity, p - s.Position);

        var palette = body.Grid.Palette; // 体ごとの材質の表（ガルヴァの外骨格は BoxerAnatomy に無い材質）
        foreach (var members in VoxelClumps.Of(body.Grid, removed))
        {
            var center = members.Aggregate(Vector3.Zero, (sum, i) => sum + removed[i].LocalCenter) / members.Count;
            var position = Vector3.Transform(center, toWorld);
            var velocity = PointVelocity(position) + (Heading(0.18f, 0.07f) * fling * (0.8f + (0.3f * Jitter())));
            if (members.Count == 1)
            {
                Single(removed[members[0]], position, velocity, 1f);
                continue;
            }

            var cells = members.Select(i =>
            {
                var v = removed[i];
                var material = palette[v.Material];
                return new DebrisCell(v.LocalCenter - center, v.WasSurface ? material.SurfaceColor : material.Color, 0);
            }).ToArray();
            // 刃の進む向きへ前転する（刃は塊の、刃に近い側を押し出す）。
            var spin = Vector3.Cross(outward, dir) * (speed * 8.875f); // [rad/s per m/s] = 1/m
            _debris.SpawnChunk(position, velocity, s.Orientation, cell, cells, spin, tag: removed[members[0]].Material);
            // 塊の縁から欠ける細かい欠片（塊 4 つに 1 つ、多くて 3 つ）と、肉からの血。
            for (var k = 0; k < Math.Min(3, members.Count / 4); k++)
            {
                Single(removed[members[k * members.Count / 3 % members.Count]], position, PointVelocity(position) + (Heading(0.25f, 0.1f) * fling * 1.15f), 0.5f);
            }

            var flesh = members.Count(i => palette[removed[i].Material].Tissue is VoxelTissue.Flesh or VoxelTissue.Organ);
            for (var k = 0; k < Math.Min(4, flesh / 3); k++)
            {
                _debris.Spawn(position, PointVelocity(position) + (Heading(0.2f, 0.1f) * fling * (0.9f + (0.2f * Jitter()))), s.Orientation, cell * 0.35f,
                    new Vector3(Jitter(), Jitter(), Jitter()) * 23.83f, BloodColor, life: 3.692f, tag: VoxelBreakSound.BloodTag, trail: 0f, hidden: true);
            }
        }

        void Single(RemovedVoxel v, Vector3 at, Vector3 velocity, float size)
        {
            var material = palette[v.Material];
            var color = material.Tissue == VoxelTissue.Organ ? OrganSpark : v.WasSurface ? material.SurfaceColor : material.Color;
            var trail = material.Tissue == VoxelTissue.Bone ? BoneTrail : ChipTrail;
            _debris.Spawn(at, velocity, s.Orientation, cell * (0.9f * size), new Vector3(Jitter(), Jitter(), Jitter()) * 17.87f, color, glow: material.Tissue == VoxelTissue.Organ,
                tag: v.Material, heat: ChipHeat, trail: trail, ownColor: true);
        }
    }

    /// <summary>刃で斬られた欠片が、刃の速さのどれだけをもらって飛ぶか（欠片の飛ぶ速さは、描くときにさらに 1.5〜2 倍される）。</summary>
    private const float SprayShare = 0.35f;

    private void AddChips(VoxelBody body, IReadOnlyList<RemovedVoxel> removed, Vector3 outward, Vector3 along, float chipSpeed, float shatter = 0f)
    {
        if (removed.Count == 0)
        {
            return;
        }

        var s = _world.GetState(body.BodyId);
        var toWorld = body.GridToWorld(s);
        var grid = body.Grid;
        var groups = VoxelClumps.Of(grid, removed);
        groups = shatter > 0f ? Shattered(grid, removed, groups, shatter) : groups;
        var clumpAt = VoxelClumps.CellsOf(grid, removed, groups);

        for (var g = 0; g < groups.Count; g++)
        {
            var members = groups[g];
            var center = members.Count == 1 ? removed[members[0]].LocalCenter : members.Aggregate(Vector3.Zero, (sum, i) => sum + removed[i].LocalCenter) / members.Count;
            var position = Vector3.Transform(center, toWorld);
            var scatter = new Vector3(Jitter(), Jitter(), Jitter());
            var heading = (outward * 0.6f) + (along * 0.5f) + (scatter * 0.35f);
            var velocity = s.LinearVelocity + Vector3.Cross(s.AngularVelocity, position - s.Position)
                + (Vector3.Normalize(heading + new Vector3(1e-4f)) * chipSpeed * (1f + (0.25f * Jitter())));
            if (members.Count == 1)
            {
                var v = removed[members[0]];
                _chips.Add(new VoxelChip(position, velocity, s.Orientation, grid.CellSize, v.Material, v.WasSurface));
                continue;
            }

            // 塊: 1 つの剛体の見た目として回りながら飛び、剥がれた断面（体に残ったセル・別の塊に面していた面）だけが一瞬光る。
            var cells = new VoxelChunkCell[members.Count];
            for (var k = 0; k < members.Count; k++)
            {
                var v = removed[members[k]];
                cells[k] = new VoxelChunkCell(v.LocalCenter - center, v.Material, v.WasSurface, VoxelClumps.TornFaces(grid, v.LocalCenter, clumpAt, g));
            }

            _chunks.Add(new VoxelChunk(position, velocity, s.Orientation, s.AngularVelocity, grid.CellSize, cells));
        }
    }
}

/// <summary>握られた武器が相手に当てた 1 打（押し当てているだけの接触は含まない。得点・研究用）。</summary>
/// <param name="Attacker">振った側。</param>
/// <param name="Victim">打たれた側。</param>
/// <param name="Part">打たれた部位。</param>
/// <param name="Zone">急所の分類（ガードの上か、あご・こめかみか、など）。</param>
/// <param name="Point">当たった所。</param>
/// <param name="Cells">壊したセルの数。</param>
/// <param name="Speed">当たった所の武器の速さ [m/s]（打つ向き）。</param>
/// <param name="Momentum">相手へ運んだ運動量 [N·s]（体の重さの分 + 武器そのものの分）。</param>
/// <param name="HeadTwist">頭を打ったなら、頭がねじられた速さ [rad/s]（意識の飛び方。拳と同じ）。</param>
/// <param name="Damage">得点（拳と同じ物差し）。</param>
/// <param name="Face">打面の材質。表示・音専用。</param>
/// <param name="Sound">形状・支持・接触力積から読む音専用メタデータ。</param>
/// <param name="Swing">当たった点の武器の速度 [m/s]（向きつき。表示専用: 刃から飛ぶ血の向き・速さ）。</param>
/// <param name="CutCells">接触そのもの（圧力の集中）が断ったセルの数（<paramref name="Cells"/> のうち、打撲で潰したものを除いた分）。音専用: 斬る音の量。</param>
public readonly record struct WeaponHitEvent(Fighter Attacker, Fighter Victim, BodyPartKind Part, HitZone Zone, Vector3 Point, int Cells, float Speed, float Momentum, float HeadTwist, float Damage,
    byte Face = 0, ContactSoundEvent? Sound = null, Vector3 Swing = default, int CutCells = 0)
{
    /// <summary>当たった武器（二刀流では右手と左手のどちらか）。弾の当たりは null。</summary>
    public Weapon? Weapon { get; init; }

    /// <summary>当たる直前の武器の重心と向き（有効打突の刃筋・打突部を読む: <see cref="BoxingGame.ReadStrike"/>）。</summary>
    public Vector3 WeaponPosition { get; init; }

    /// <inheritdoc cref="WeaponPosition"/>
    public Quaternion WeaponOrientation { get; init; } = Quaternion.Identity;
}

/// <summary>握った武器が握った本人の体に触れた 1 回（<see cref="BoxingGame.SelfTouches"/>）。<paramref name="Removed"/> は削れたセルの数。</summary>
public readonly record struct SelfTouchEvent(Fighter Fighter, Weapon Weapon, BodyPartKind Part, int Removed, Vector3 Point);
