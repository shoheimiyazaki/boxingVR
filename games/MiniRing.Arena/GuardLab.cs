using System.Globalization;
using System.Text;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;
using MiniRing.Training;
using static MiniRing.Training.GuardTrial;

namespace MiniRing.Arena;

/// <summary>
/// 守りのドリル（guardlab）: 日本刀の受け手（その場で構えて守るだけ: <see cref="SwordsmanBot.Passive"/>）へ、いろいろな武器の打ち手が 1 本ずつ打ち込み、
/// 受け手が失ったもの（ボクセル・切り落とし・死・脳しんとう）と、武器同士が触れたか（受けたか）を数える。守り方（<see cref="SwordDefense"/>）ごとに比べる。
/// <para>打ち手は「練習に使う組」（日本刀の技で頭・胸を狙う、棍棒の 3 つの振り）と、「確かめの組」（ロングソードの技、バット、拳）に分ける。
/// 守りを選ぶのは練習の組だけで、確かめの組は選んだ守りが知らない武器にも効くか（武器を選ばない守りか）を見るためのもの。</para>
/// </summary>
internal static class GuardLab
{
    /// <summary>守り方 1 つ: 名前・守り・間合いの取り合い（null ならその場で構えて動かない。あれば遠間を保って回る。打ちには出ない）。</summary>
    internal sealed record Variant(string Name, SwordDefense Defense, HitAndAway? Away = null, bool CounterAttack = false, GuardStance? Stance = null);

    /// <summary>比べる守り方。</summary>
    public static IReadOnlyList<Variant> Variants { get; } =
    [
        new("守らない", SwordDefense.None),
        new("はじめの守り（乱数で受け・外し）", new SwordDefense(Counter: false)),
        new("はじめの受けだけ", new SwordDefense(BlockShare: 1f, Counter: false)),
        new("はじめの外しだけ", new SwordDefense(BlockShare: 0f, Counter: false)),
        new("受け流し 0°（正面で止める）", new SwordDefense(Counter: false, Mode: DefenseMode.Parry, Deflect: 0f)),
        new("受け流し 30°", new SwordDefense(Counter: false, Mode: DefenseMode.Parry, Deflect: 0.52f)),
        new("受け流し 55°", new SwordDefense(Counter: false, Mode: DefenseMode.Parry, Deflect: 0.96f)),
        new("足と頭で外す", new SwordDefense(Counter: false, Mode: DefenseMode.Step)),
        new("受け流し 30° ＋ 足と頭", new SwordDefense(Counter: false, Mode: DefenseMode.ParryAndStep, Deflect: 0.52f)),
        new("受け流し（握りの側で払う）＋ 足と頭", SwordDefense.Parrying with { Counter = false }),
        new("間合いを保つ（遠間で回る）", new SwordDefense(Counter: false, Mode: DefenseMode.Step), new HitAndAway()),
        new("間合いを保つ ＋ 受け流し（握りの側）＋ 足と頭", SwordDefense.Parrying with { Counter = false }, new HitAndAway()),
    ];

    /// <summary>方向別の比較: 現行の Step、固定角の Parrying、連続の守り（返しも含む）。従来の番号は変えない。</summary>
    public static IReadOnlyList<Variant> Comparison { get; } =
    [
        new("現行 Step", SwordDefense.Adopted, CounterAttack: true),
        new("固定角 Parrying", SwordDefense.Parrying, CounterAttack: true),
        new("連続の守り", SwordDefense.Continuous, CounterAttack: true),
    ];

    /// <summary>
    /// 2 周目（間に合う受け）の比べる守り（<c>--compare cycle2</c>。<c>--variants</c> はこの番号）。
    /// 0 現行 Step、1 1 周目の連続、2〜4 手の速さの掃引（H1: 届く受けだけ）、5 H1 + 構えが線を覆う（H2）、6 H1 + H2 + 弧の読み（H3）、
    /// 7 H4（1 周目の連続の傾き・流しを H1〜H3 の上に重ねる）。
    /// </summary>
    public static IReadOnlyList<Variant> Cycle2 { get; } =
    [
        new("現行 Step", SwordDefense.Adopted, CounterAttack: true),
        new("連続（1 周目）", SwordDefense.Continuous, CounterAttack: true),
        new("H1 届く受け（手 1.79 腕/s）", SwordDefense.Parrying with { Reach = true, HandSpeed = 1.79f }, CounterAttack: true),
        new("H1 届く受け（手 3.57 腕/s）", SwordDefense.Parrying with { Reach = true, HandSpeed = 3.57f }, CounterAttack: true),
        new("H1 届く受け（手 7.15 腕/s）", SwordDefense.Parrying with { Reach = true, HandSpeed = 7.15f }, CounterAttack: true),
        new("H1 + H2 構えが線を覆う", SwordDefense.Parrying with { Reach = true, Economy = 0.5f }, CounterAttack: true),
        new("H1 + H2 + H3 弧の読み", SwordDefense.Parrying with { Reach = true, Economy = 0.5f, Arc = true, Horizon = 0.587f }, CounterAttack: true),
        new("H4 連続の傾き + H1〜H3", SwordDefense.Continuous with { Reach = true, Economy = 0.5f, Arc = true, Horizon = 0.587f }, CounterAttack: true),
        new("H1 + H2 動きの重み 1.5", SwordDefense.Parrying with { Reach = true, Economy = 1.5f }, CounterAttack: true),
        new("H1 + H2 手 1.79 腕/s", SwordDefense.Parrying with { Reach = true, Economy = 0.5f, HandSpeed = 1.79f }, CounterAttack: true),
        new("H1 + H2 手 7.15 腕/s", SwordDefense.Parrying with { Reach = true, Economy = 0.5f, HandSpeed = 7.15f }, CounterAttack: true),
        new("H1 + H2 + 弧のみ（Horizon 0.42）", SwordDefense.Parrying with { Reach = true, Economy = 0.5f, Arc = true }, CounterAttack: true),
        new("H1 + H2 + Horizon 0.587（弧なし）", SwordDefense.Parrying with { Reach = true, Economy = 0.5f, Horizon = 0.587f }, CounterAttack: true),
        new("H4' 連続の傾き + H1 + H2（弧なし）", SwordDefense.Continuous with { Reach = true, Economy = 0.5f }, CounterAttack: true),
    ];

    /// <summary>
    /// 3 周目（頭と足で外す・構え。<c>--compare cycle3</c>）の比べる守り。0 旧の既定（ThreatSpeed 3.575。教科書は 92 から 1.5）と、脅威と見る速さ・読む時間・遅れの掃引。
    /// </summary>
    public static IReadOnlyList<Variant> Cycle3 { get; } =
    [
        new("旧 ThreatSpeed 3.575", SwordDefense.Adopted, CounterAttack: true),
        new("ThreatSpeed 1.8", SwordDefense.Adopted with { ThreatSpeed = 1.8f }, CounterAttack: true),
        new("ThreatSpeed 0.9", SwordDefense.Adopted with { ThreatSpeed = 0.9f }, CounterAttack: true),
        new("Horizon 0.6", SwordDefense.Adopted with { Horizon = 0.6f }, CounterAttack: true),
        new("StepDelay 0", SwordDefense.Adopted with { StepDelay = 0f }, CounterAttack: true),
        new("HeadTime 0.1", SwordDefense.Adopted with { HeadTime = 0.1f }, CounterAttack: true),
        new("早い読み(0.9)+Horizon0.6+遅れ0+頭0.1", SwordDefense.Adopted with { ThreatSpeed = 0.9f, Horizon = 0.6f, StepDelay = 0f, HeadTime = 0.1f }, CounterAttack: true),
        new("ThreatSpeed 1.2", SwordDefense.Adopted with { ThreatSpeed = 1.2f }, CounterAttack: true),
        new("ThreatSpeed 1.5", SwordDefense.Adopted with { ThreatSpeed = 1.5f }, CounterAttack: true),
        new("ThreatSpeed 2.2", SwordDefense.Adopted with { ThreatSpeed = 2.2f }, CounterAttack: true),
        new("ThreatSpeed 2.7", SwordDefense.Adopted with { ThreatSpeed = 2.7f }, CounterAttack: true),
        new("ThreatSpeed 1.5 Horizon 0.5", SwordDefense.Adopted with { ThreatSpeed = 1.5f, Horizon = 0.5f }, CounterAttack: true),
        new("ThreatSpeed 1.8 Horizon 0.5", SwordDefense.Adopted with { ThreatSpeed = 1.8f, Horizon = 0.5f }, CounterAttack: true),
        new("ThreatSpeed 1.8 Horizon 0.3", SwordDefense.Adopted with { ThreatSpeed = 1.8f, Horizon = 0.3f }, CounterAttack: true),
    ];

    /// <summary>
    /// 4 周目（構えを防御力の高いものにする。<c>--compare cycle4</c>）の比べる構え。0 は基の構え（現行の教科書の守り）、あとは <see cref="GuardStance"/> の 1 つの値ずつと、距離で寄せる重み。
    /// 守りの判断（Adopted）は全部同じで、構えだけが違う。
    /// </summary>
    public static IReadOnlyList<Variant> Cycle4 { get; } =
    [
        new("基の構え", SwordDefense.Adopted, CounterAttack: true),
        new("手を上げる +0.15", SwordDefense.Adopted, CounterAttack: true, Stance: new GuardStance(Raise: 0.15f)),
        new("手を下げる -0.15", SwordDefense.Adopted, CounterAttack: true, Stance: new GuardStance(Raise: -0.15f)),
        new("剣先を上げる +0.5", SwordDefense.Adopted, CounterAttack: true, Stance: new GuardStance(Tilt: 0.5f)),
        new("剣先を下げる -0.4（下段寄り）", SwordDefense.Adopted, CounterAttack: true, Stance: new GuardStance(Tilt: -0.4f)),
        new("手を前へ +0.15", SwordDefense.Adopted, CounterAttack: true, Stance: new GuardStance(Forward: 0.15f)),
        new("手を引く -0.15", SwordDefense.Adopted, CounterAttack: true, Stance: new GuardStance(Forward: -0.15f)),
        new("手を中心へ 0.15", SwordDefense.Adopted, CounterAttack: true, Stance: new GuardStance(Inward: 0.15f)),
        new("腰を沈める 0.1", SwordDefense.Adopted, CounterAttack: true, Stance: new GuardStance(Sink: 0.1f)),
        new("半身 +0.4", SwordDefense.Adopted, CounterAttack: true, Stance: new GuardStance(Turn: 0.4f)),
        new("半身 -0.4", SwordDefense.Adopted, CounterAttack: true, Stance: new GuardStance(Turn: -0.4f)),
        new("上げ+沈め+剣先 距離で寄せる(1.2〜2.4 m)", SwordDefense.Adopted, CounterAttack: true, Stance: new GuardStance(Raise: 0.1f, Tilt: 0.3f, Sink: 0.08f, Near: 1.2f, Far: 2.4f)),
        new("剣先 -0.4 距離で寄せる", SwordDefense.Adopted, CounterAttack: true, Stance: new GuardStance(Tilt: -0.4f, Near: 1.2f, Far: 2.4f)),
        new("剣先 -0.4 + 沈め 0.08 距離で寄せる", SwordDefense.Adopted, CounterAttack: true, Stance: new GuardStance(Tilt: -0.4f, Sink: 0.08f, Near: 1.2f, Far: 2.4f)),
        new("剣先 -0.7", SwordDefense.Adopted, CounterAttack: true, Stance: new GuardStance(Tilt: -0.7f)),
        new("剣先 -0.2", SwordDefense.Adopted, CounterAttack: true, Stance: new GuardStance(Tilt: -0.2f)),
        new("沈め 0.08 のみ 距離で寄せる", SwordDefense.Adopted, CounterAttack: true, Stance: new GuardStance(Sink: 0.08f, Near: 1.2f, Far: 2.4f)),
        new("上げ 0.1 + 剣先 +0.3 距離で寄せる", SwordDefense.Adopted, CounterAttack: true, Stance: new GuardStance(Raise: 0.1f, Tilt: 0.3f, Near: 1.2f, Far: 2.4f)),
        new("剣先 -0.4 + 沈め 0.05 距離で寄せる", SwordDefense.Adopted, CounterAttack: true, Stance: new GuardStance(Tilt: -0.4f, Sink: 0.05f, Near: 1.2f, Far: 2.4f)),
        new("剣先 -0.4 + 沈め 0.08 近くだけ(0.8〜1.6 m)", SwordDefense.Adopted, CounterAttack: true, Stance: new GuardStance(Tilt: -0.4f, Sink: 0.08f, Near: 0.8f, Far: 1.6f)),
        new("剣先 -0.4 + 沈め 0.08 遠くから(1.6〜3.0 m)", SwordDefense.Adopted, CounterAttack: true, Stance: new GuardStance(Tilt: -0.4f, Sink: 0.08f, Near: 1.6f, Far: 3.0f)),
        new("剣先 -0.25 + 沈め 0.08 距離で寄せる", SwordDefense.Adopted, CounterAttack: true, Stance: new GuardStance(Tilt: -0.25f, Sink: 0.08f, Near: 1.2f, Far: 2.4f)),
    ];

    /// <summary>
    /// 5 周目（武器で受ける守りを、足と頭で外す教科書に並ぶまで。<c>--compare cycle5</c>、2026-12-15）。土台は刀の教科書の守り（ThreatSpeed 1.5・構え）。
    /// 受けは間に合う受け（Reach）と足と頭（ParryAndStep）を 1 つの式で: 受けが間に合えば受け、遮れなければ足と頭だけ。受けの形の式の値（ParryShape）の掃引。
    /// 1 回目（docs/arena/parry_block_2026-12-15.md）: MinCross・FaceCost・摩擦の円錐はどれも教科書の Step に届かず（失ったものが約 2 倍）、
    /// 刃を出すと外せた打ちを迎えて間合いが詰まるのが主因と見て、足と頭で届く範囲の外へ出られないときだけ刃を出す（BlockWhenExposed）を足した。
    /// </summary>
    public static IReadOnlyList<Variant> Cycle5 { get; } = BuildCycle5();

    private static Variant[] BuildCycle5()
    {
        var textbook = WeaponCatalog.Textbook(WeaponKind.Katana);
        var step = textbook.Defense;
        var block = step with { Mode = DefenseMode.ParryAndStep, Deflect = 0.52f, Lead = 0.2f, Drive = 0.3f, Bind = 0.3f, Reach = true, Economy = 0.5f };
        var exposed = block with { BlockWhenExposed = true };
        var stance = textbook.Stance;
        Variant V(string name, SwordDefense d) => new(name, d, CounterAttack: true, Stance: stance);
        return
        [
            V("教科書 Step", step),
            V("届く時だけ受け", exposed),
            V("届く時だけ受け 手を陰に 1", exposed with { Shape = ParryShape.Default with { HandGuard = 1f } }),
            V("届く時だけ受け 手を陰に 3", exposed with { Shape = ParryShape.Default with { HandGuard = 3f } }),
            V("届く時だけ受け 手を陰に 1 摩擦 0.5", exposed with { Shape = ParryShape.Default with { HandGuard = 1f, Friction = 0.5f } }),
            V("届く時だけ受け 手を陰に 1 MinCross 0.9", exposed with { Shape = ParryShape.Default with { HandGuard = 1f, MinCross = 0.9f } }),
            V("届く時だけ受け 手を陰に 1 手 7.15", exposed with { HandSpeed = 7.15f, Shape = ParryShape.Default with { HandGuard = 1f } }),
            V("届く時だけ受け 手を陰に 1 Clearance 0.8", exposed with { Clearance = 0.8f, Shape = ParryShape.Default with { HandGuard = 1f } }),
        ];
    }

    /// <summary>
    /// 6 周目（予備動作を読む。<c>--compare cycle6</c>、2026-12-18）。土台は刀の教科書の守り（届く時だけ受け・足と頭・構え）。
    /// 体から離れていく武器（振りかぶり・引き）を、止まって返ってくる打ちとして読む（<see cref="SwingForecast"/>）。打ちの速さの読み（StrikeSpeed）と読む時間の掃引。
    /// </summary>
    public static IReadOnlyList<Variant> Cycle6 { get; } = BuildCycle6();

    private static Variant[] BuildCycle6()
    {
        var textbook = WeaponCatalog.Textbook(WeaponKind.Katana);
        var basis = textbook.Defense;
        var stance = textbook.Stance;
        Variant V(string name, SwordDefense d) => new(name, d, CounterAttack: true, Stance: stance);
        return
        [
            V("教科書", basis),
            V("予備動作 V6", basis with { Forecast = true, StrikeSpeed = 6f }),
            V("予備動作 V10", basis with { Forecast = true, StrikeSpeed = 10f }),
            V("予備動作 V15", basis with { Forecast = true, StrikeSpeed = 15f }),
            V("予備動作 V10 読み 0.6 s", basis with { Forecast = true, StrikeSpeed = 10f, Horizon = 0.6f }),
            V("足と頭だけ", basis with { Mode = DefenseMode.Step }),
            V("足と頭だけ 予備動作 V10", basis with { Mode = DefenseMode.Step, Forecast = true, StrikeSpeed = 10f }),
        ];
    }

    /// <summary>
    /// 4 周目（間合いを切る退き。<c>--compare cycle4margin</c>）。土台は ThreatSpeed 1.5（3 周目で採った教科書の値）。0 土台、Margin（外れ方の余裕）と Follow（相手の体の動きに肩がついてくる）の掃引。
    /// </summary>
    public static IReadOnlyList<Variant> Cycle4Margin { get; } =
    [
        new("土台 TS1.5", SwordDefense.Adopted with { ThreatSpeed = 1.5f }, CounterAttack: true),
        new("Margin 0.25", SwordDefense.Adopted with { ThreatSpeed = 1.5f, Margin = 0.25f }, CounterAttack: true),
        new("Margin 0.7", SwordDefense.Adopted with { ThreatSpeed = 1.5f, Margin = 0.7f }, CounterAttack: true),
        new("Margin 0.95", SwordDefense.Adopted with { ThreatSpeed = 1.5f, Margin = 0.95f }, CounterAttack: true),
        new("Follow 0.5", SwordDefense.Adopted with { ThreatSpeed = 1.5f, Follow = 0.5f }, CounterAttack: true),
        new("Follow 1", SwordDefense.Adopted with { ThreatSpeed = 1.5f, Follow = 1f }, CounterAttack: true),
        new("Follow 1 Margin 0.7", SwordDefense.Adopted with { ThreatSpeed = 1.5f, Follow = 1f, Margin = 0.7f }, CounterAttack: true),
        new("Follow 1 Horizon 0.6", SwordDefense.Adopted with { ThreatSpeed = 1.5f, Follow = 1f, Horizon = 0.6f }, CounterAttack: true),
    ];

    /// <summary>
    /// 型の技を名前で選べる打ち手。方向の分類は報告の見出しだけに使い、守りの判断には渡さない。
    /// 型に技が増えたら、この列挙へ自動的に入り、--techniques でその名前を指定できる。
    /// </summary>
    public static IReadOnlyList<Attack> DirectionalAttacks(IReadOnlyList<(WeaponSwing Swing, float Range)> club)
    {
        var list = new List<Attack>();
        foreach (var weapon in new[] { WeaponKind.Katana, WeaponKind.Longsword })
        {
            var forms = weapon == WeaponKind.Katana ? SwordForms.Katana() : SwordForms.Longsword().Skip(1);
            foreach (var motion in forms)
            {
                var technique = new MotionTechnique(motion.Name, weapon, motion, 0f);
                technique = technique with { Range = StrikeDrill.ReachOf(technique, SwordLibraryLab.ArmReachValue) };
                var direction = motion.Name switch
                {
                    "kesa" or "gyaku-kesa" or "oberhau" or "zornhau" or "harai-men" or "hiki-men" => "上",
                    "nuki-do" or "zwerchhau" => "横",
                    "kiriage" or "unterhau" => "下",
                    "tsuki" or "stich" => "突き",
                    _ => "追加",
                };
                foreach (var target in new[] { BodyPartKind.Head, BodyPartKind.Chest })
                {
                    if (weapon == WeaponKind.Katana)
                    {
                        list.Add(GuardTrial.KatanaAttack(motion.Name, target, AimDefaults.Tuning) with { Direction = direction });
                        continue;
                    }
                    list.Add(new Attack($"{weapon} {motion.Name} → {(target == BodyPartKind.Head ? "頭" : "胸")}", weapon != WeaponKind.Katana, weapon, true,
                        seed => new SwordsmanBot([technique], motion.Frames[0], seed, SwordStance.Rate, rest: 1000f, exact: true,
                            tuning: SwordStance.Tuning, aim: AimDefaults.Tuning) { Aim = target }, direction, motion.Name));
                }
            }
        }

        foreach (var (swing, range) in club)
        {
            list.Add(new Attack($"棍棒 {swing.Family}", false, WeaponKind.WoodenClub, false,
                seed => new ClubBot([swing], seed, range, rest: 1000f, exact: true), "棍棒", swing.Family.ToString()));
        }

        return list.OrderBy(a => a.Direction, StringComparer.Ordinal).ThenBy(a => a.Name, StringComparer.Ordinal).ToList();
    }

    /// <summary>打ち手の一覧。</summary>
    public static IReadOnlyList<Attack> Attacks(SwordLibraryLab.Library library, IReadOnlyList<(WeaponSwing Swing, float Range)> club, IReadOnlyList<(WeaponSwing Swing, float Range)> bat)
    {
        var aim = AimDefaults.Tuning;
        var list = new List<Attack>();
        foreach (var technique in library.Techniques)
        {
            var guard = library.Guards[technique.Weapon];
            foreach (var target in new[] { BodyPartKind.Head, BodyPartKind.Chest })
            {
                list.Add(new Attack($"{technique.Weapon} {technique.Name} → {(target == BodyPartKind.Head ? "頭" : "胸")}", technique.Weapon != WeaponKind.Katana, technique.Weapon, true,
                    s => new SwordsmanBot([technique], guard, s, SwordStance.Rate, rest: 1000f, exact: true, tuning: SwordStance.Tuning, aim: aim) { Aim = target }));
            }
        }

        foreach (var (swing, range) in club)
        {
            list.Add(new Attack($"棍棒 {swing.Family}", false, WeaponKind.WoodenClub, false, s => new ClubBot([swing], s, range, rest: 1000f, exact: true)));
        }

        foreach (var (swing, range) in bat)
        {
            list.Add(new Attack($"バット {swing.Family}", true, WeaponKind.WoodenClub, true, s => new ClubBot([swing], s, range, rest: 1000f, exact: true)));
        }

        var fists = Contender.Named("champion");
        list.Add(new Attack("拳（champion）", true, fists.Weapon, fists.TwoHanded, fists.Create));
        return list;
    }

    /// <summary>受け手を、右手に片手剣・左手に盾（<c>--defender swordshield</c>）にするか。false なら日本刀。</summary>
    public static bool Shielded { get; set; }

    /// <summary>受け手の武器（既定は日本刀。<c>--defender longsword</c>）と、片手持ちか（<c>--defender katana-onehand</c>・<c>longsword-onehand</c>。左手を空けて腰の後ろ）。</summary>
    public static WeaponKind DefenderWeapon { get; set; } = WeaponKind.Katana;

    /// <summary>受け手が刀・ロングソードを片手で持つ型（OneHandForms）か。</summary>
    public static bool DefenderOneHand { get; set; }

    private static bool PlainKatana => DefenderWeapon == WeaponKind.Katana && !DefenderOneHand;

    /// <summary>剣と盾の受け手の守り方（<see cref="Variants"/> の代わり。盾の覆う守り <see cref="SwordDefense.Cover"/> の有無と、剣の受け流しの有無を比べる）。</summary>
    public static IReadOnlyList<Variant> ShieldVariants { get; } =
    [
        new("守らない", SwordDefense.None),
        new("足と頭で外す（盾は構えのまま）", new SwordDefense(Counter: false, Mode: DefenseMode.Step)),
        new("足と頭で外す ＋ 盾で覆う", new SwordDefense(Counter: false, Mode: DefenseMode.Step, Cover: true)),
        new("剣で受け流し 30° ＋ 足と頭（盾は構えのまま）", new SwordDefense(Counter: false, Mode: DefenseMode.ParryAndStep, Deflect: 0.52f)),
        new("剣で受け流し 30° ＋ 足と頭 ＋ 盾で覆う", new SwordDefense(Counter: false, Mode: DefenseMode.ParryAndStep, Deflect: 0.52f, Cover: true)),
        new("間合いを保つ ＋ 足と頭 ＋ 盾で覆う", new SwordDefense(Counter: false, Mode: DefenseMode.Step, Cover: true), new HitAndAway()),
    ];

    /// <summary>日本刀（または剣と盾）の受け手（打たず、その場で守るだけ）。</summary>
    private static SwordsmanBot Defender(SwordLibraryLab.Library library, Variant variant, int seed) =>
        Shielded
        ? new([.. FormSwordsman.Techniques(WeaponKind.IronSword, SwordLibraryLab.ArmReachValue)], SwordShieldForms.Guard(), seed, SwordStance.Rate,
            tuning: SwordStance.Tuning, defense: variant.Defense, bladeLength: SwordLibraryLab.BladeLength(WeaponKind.IronSword), spacing: 0f, opponentReach: 3f,
            hitAndAway: variant.Away)
        {
            Passive = !variant.CounterAttack,
            CounterOnly = variant.CounterAttack,
            OffhandRadius = Weapon.CoverRadiusOf(WeaponKind.Shield) / SwordLibraryLab.ArmReachValue,
            Stance = variant.Stance,
        }
        : PlainKatana
        ? new([.. library.Techniques.Where(t => t.Weapon == WeaponKind.Katana)], library.Guards[WeaponKind.Katana], seed, SwordStance.Rate,
            tuning: SwordStance.Tuning, defense: variant.Defense, bladeLength: SwordLibraryLab.BladeLength(WeaponKind.Katana), spacing: SwordForms.KatanaSpacing, opponentReach: 3f,
            hitAndAway: variant.Away)
        {
            Passive = !variant.CounterAttack,
            CounterOnly = variant.CounterAttack,
            Stance = variant.Stance,
        }
        : new([.. FormSwordsman.Techniques(DefenderWeapon, SwordLibraryLab.ArmReachValue, FormSwordsman.MinReach, null, DefenderOneHand)], FormSwordsman.Guard(DefenderWeapon, DefenderOneHand), seed, SwordStance.Rate,
            tuning: SwordStance.Tuning, defense: variant.Defense, bladeLength: SwordLibraryLab.BladeLength(DefenderWeapon), spacing: FormSwordsman.Spacing(DefenderWeapon, DefenderOneHand), opponentReach: 3f,
            hitAndAway: variant.Away)
        {
            Passive = !variant.CounterAttack,
            CounterOnly = variant.CounterAttack,
            Stance = variant.Stance,
        };

    /// <summary>守りの台帳を書くフォルダ（<c>--ledger dir</c>。打ち 1 本ごとに <c>guardlab-守り方-打ち手-種.defense.jsonl</c>、weaponexcitement と同じ形式）。</summary>
    public static string? LedgerDir { get; set; }

    public static Trial Run(Attack attack, SwordLibraryLab.Library library, Variant variant, int seed, float seconds, Action<BoxingGame, float, SwordsmanBot>? afterStep = null)
    {
        if (LedgerDir is not { } dir)
        {
            return GuardTrial.Run(attack, Defender(library, variant, seed), Shielded, variant.CounterAttack, VersusLab.Tuning, seed, seconds, afterStep, DefenderWeapon, DefenderOneHand);
        }

        // 台帳は読むだけ（試合を変えない）。打ち手（赤）・受け手（青）の両方を写し、受け手の側の打ちを見る。
        MiniRing.Training.DefenseLedger? ledger = null;
        var trial = GuardTrial.Run(attack, Defender(library, variant, seed), Shielded, variant.CounterAttack, VersusLab.Tuning, seed, seconds, (game, t, bot) =>
        {
            ledger ??= new MiniRing.Training.DefenseLedger(game);
            ledger.Observe(t + GuardTrial.StepSeconds); // afterStep の t は歩の始め、台帳は歩の終わりの時刻
            afterStep?.Invoke(game, t, bot);
        }, DefenderWeapon, DefenderOneHand);
        if (ledger is not null)
        {
            Directory.CreateDirectory(dir);
            static string Safe(string s) => string.Concat(s.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_'));
            var meta = new Dictionary<string, string>
            {
                ["command"] = WeaponExcitementLab.CommandLine,
                ["attack"] = attack.Name,
                ["variant"] = variant.Name,
                ["seed"] = seed.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["versions"] = MiniRing.Training.DefenseLedgerMeta.Versions,
            };
            using var file = new StreamWriter(Path.Combine(dir, $"guardlab-{Safe(variant.Name)}-{Safe(attack.Name)}-{seed}.defense.jsonl"), false, new System.Text.UTF8Encoding(false));
            ledger.Write(file, meta, [attack.Name, "受け手"]);
        }

        return trial;
    }

    /// <summary>守り方ごとに全ての打ち手を回し、Markdown の表を返す。<paramref name="pick"/> は選んだ守り方の名前（練習の組で失ったものがいちばん少ない）。</summary>
    public static string Run(SwordLibraryLab.Library library, IReadOnlyList<Attack> attacks, IReadOnlyList<Variant> variants, int seeds, float seconds,
        TextWriter log, out string pick, int firstSeed = 1, int parallel = 2)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var jobs = (from v in variants from a in attacks from s in Enumerable.Range(firstSeed, seeds) select (v, a, s)).ToList();
        var results = new Trial[jobs.Count];
        var done = 0;
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = parallel }, i =>
        {
            var (v, a, s) = jobs[i];
            results[i] = Run(a, library, v, s, seconds);
            var n = Interlocked.Increment(ref done);
            if (n % 20 == 0)
            {
                lock (log)
                {
                    log.WriteLine($"guardlab: {n}/{jobs.Count} ({watch.Elapsed.TotalMinutes:0.0} min)");
                }
            }
        });

        var byVariant = variants.Select((v, i) => (v.Name, Trials: results.Where((_, k) => jobs[k].v.Name == v.Name).ToList())).ToList();
        var text = new StringBuilder();
        text.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"打ち手 {attacks.Count}（練習の組 {attacks.Count(a => !a.Holdout)}・確かめの組 {attacks.Count(a => a.Holdout)}）× 種 {firstSeed}..{firstSeed + seeds - 1}（{seeds} 種）× {seconds:0.#} 秒。受け手は{(Shielded ? "片手剣と盾（右手に剣・左手に盾。その場で構えて守るだけ）" : "日本刀（自分から打たず、比較では返しだけを許す）")}。"));
        text.AppendLine(CultureInfo.InvariantCulture, $"LogicVersion {BoxerBot.LogicVersion}。比較の受け手は返しだけを許し、開始間隔を種付きで ±{MotionTechnique.Window * 100f:0} cm 変える（守りごとに同じ条件）。");
        text.AppendLine("失ったもの = ボクセル / 60 + 切り落とし × 2 + 死 × 3 + 脳しんとう。打たれた = ボクセル 6 以上・脳しんとう 0.05 以上・切り落とし・死のどれか。受けた = 刀と相手の武器が触れた本数。");
        text.AppendLine();
        text.AppendLine("| 守り方 | 練習: 失ったもの（1 本あたり） | 練習: 打たれた | 確かめ: 失ったもの | 確かめ: 打たれた | 刀で受けた本数 | 自分の刀で斬った（1 本あたり） | 刀が欠けた（1 本あたり） | 相手の武器が欠けた | 刀: 削れた・折れた | 死 |");
        text.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
        foreach (var (name, trials) in byVariant)
        {
            var train = trials.Where(t => !t.Attack.Holdout).ToList();
            var hold = trials.Where(t => t.Attack.Holdout).ToList();
            text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"| {name} | {Mean(train):0.00} | {train.Count(t => t.Struck)}/{train.Count} | {Mean(hold):0.00} | {hold.Count(t => t.Struck)}/{hold.Count} | {trials.Count(t => t.ClashSteps > 0)}/{trials.Count} | {trials.Average(t => t.SelfCells):0} | {trials.Average(t => t.BladeLost):0} | {trials.Average(t => t.TheirLost):0} | {trials.Average(t => t.BladeCarved):0}・{trials.Sum(t => t.BladeSnaps)} | {trials.Count(t => t.Killed)} |"));
        }

        pick = byVariant.MinBy(x => Mean([.. x.Trials.Where(t => !t.Attack.Holdout)])).Name;
        if (Shielded)
        {
            text.AppendLine();
            text.AppendLine("盾の働き（受け手が盾を持つとき）: 盾で受けた本数 = 盾と相手の武器が触れた本数、盾が欠けた = 盾が失ったセル（1 本あたり）。");
            text.AppendLine();
            text.AppendLine("| 守り方 | 盾で受けた本数 | 盾が欠けた（1 本あたり） | 剣で受けた本数 |");
            text.AppendLine("|---|---:|---:|---:|");
            foreach (var (name, trials) in byVariant)
            {
                text.AppendLine(string.Create(CultureInfo.InvariantCulture, $"| {name} | {trials.Count(t => t.ShieldClashSteps > 0)}/{trials.Count} | {trials.Average(t => t.ShieldLost):0} | {trials.Count(t => t.ClashSteps > 0)}/{trials.Count} |"));
            }
        }

        text.AppendLine();
        text.AppendLine("返しの出だし（受け手が返しの技を出した本数 / 出してから最初に相手へ当たるまでの平均 [s] と当てた本数。構えが次の動き出しを遅らせていないかを見る）。");
        text.AppendLine();
        text.AppendLine("| 守り方 | 返しを出した本 | 当てた本 | 出してから当たるまで [s] | 出すまでの平均時刻 [s] |");
        text.AppendLine("|---|---:|---:|---:|---:|");
        foreach (var (name, trials) in byVariant)
        {
            var started = trials.Where(t => t.CounterStart >= 0f).ToList();
            var landed = started.Where(t => t.CounterHit >= 0f).ToList();
            text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"| {name} | {started.Count}/{trials.Count} | {landed.Count} | {(landed.Count == 0 ? "-" : landed.Average(t => t.CounterHit - t.CounterStart).ToString("0.00", CultureInfo.InvariantCulture))} | {(started.Count == 0 ? "-" : started.Average(t => t.CounterStart).ToString("0.00", CultureInfo.InvariantCulture))} |"));
        }

        text.AppendLine();
        text.AppendLine("方向別（セル・接触・返しは全試行の合計。頭・胴（胸＋腰）・腕は失ったセル、自傷もその内数。受け/流しは武器同士の連続した接触を 1 回と数える。返し当たりは返しの技の最中の武器打撃の回数。相手武器は削れたセル/折れ回数）。");
        text.AppendLine();
        text.AppendLine("| 方向 | 守り | 本 | 打たれた本 | 被打撃 | 失ったセル | 頭 | 胴 | 腕 | 自傷 | 受け/流し | 返し当たり | 受けを試みた本 | 遮った本（遮り率） | 相手武器: 削れ/折れ |");
        text.AppendLine("|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|");
        foreach (var (name, trials) in byVariant)
        {
            foreach (var group in trials.GroupBy(t => t.Attack.Direction).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                text.AppendLine(CultureInfo.InvariantCulture,
                    $"| {group.Key} | {name} | {group.Count()} | {group.Count(t => t.Struck)} | {group.Sum(t => t.Hits)} | {group.Sum(t => t.Cells)} | {group.Sum(t => t.HeadCells)} | {group.Sum(t => t.TorsoCells)} | {group.Sum(t => t.ArmCells)} | {group.Sum(t => t.SelfCells)} | {group.Sum(t => t.ClashEpisodes)} | {group.Sum(t => t.CounterHits)} | {group.Sum(t => t.Attempted)} | {group.Sum(t => t.Intercepted)}（{(group.Sum(t => t.Attempted) == 0 ? "-" : (100f * group.Sum(t => t.Intercepted) / group.Sum(t => t.Attempted)).ToString("0", CultureInfo.InvariantCulture) + "%")}） | {group.Sum(t => t.TheirCarved)}/{group.Sum(t => t.TheirSnaps)} |");
            }
        }

        text.AppendLine();
        text.AppendLine(CultureInfo.InvariantCulture, $"練習の組で失ったものがいちばん少ない守り方: **{pick}**");
        text.AppendLine();
        text.AppendLine("打ち手ごとの失ったもの（種の平均）:");
        text.AppendLine();
        text.AppendLine(CultureInfo.InvariantCulture, $"| 打ち手 | 組 | {string.Join(" | ", variants.Select(v => v.Name))} |");
        text.AppendLine(CultureInfo.InvariantCulture, $"|---|---|{string.Concat(variants.Select(_ => "---:|"))}");
        foreach (var attack in attacks)
        {
            var cells = byVariant.Select(x => Mean([.. x.Trials.Where(t => t.Attack == attack)]));
            text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"| {attack.Name} | {(attack.Holdout ? "確かめ" : "練習")} | {string.Join(" | ", cells.Select(c => c.ToString("0.00", CultureInfo.InvariantCulture)))} |"));
        }

        text.AppendLine();
        text.AppendLine(string.Create(CultureInfo.InvariantCulture, $"（{watch.Elapsed.TotalMinutes:0.0} 分）"));
        return text.ToString();
    }

    private static float Mean(List<Trial> trials) => trials.Count == 0 ? 0f : trials.Average(t => t.Harm);
}
