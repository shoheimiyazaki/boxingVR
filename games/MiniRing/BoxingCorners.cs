using MiniRing.Voxels;

namespace MiniRing;

/// <summary>
/// 両コーナーの操作元。<paramref name="Cpu"/> は CPU 側（<see cref="Bots.BotCatalog"/> の名前やスタイルからも作れる）。
/// <paramref name="Player"/> を渡すとプレイヤー側もボットになり、<see cref="BoxingInput.Player"/> は無視される
/// （ボット同士の対戦。どちらもサブステップごとに読むので条件は対等）。
/// <paramref name="CpuStyleJson"/> は CPU のスタイルそのもの（リプレイに書き、後で <c>champion</c> が変わっても同じ相手で再生するため）。
/// </summary>
/// <para><paramref name="CpuWeapon"/> / <paramref name="PlayerWeapon"/> を渡すと、その側はラウンドの初めから右手のグローブを外し、
/// その武器を握って立つ（<see cref="Fighter.Wield"/>）。</para>
/// <para><paramref name="PlayerWear"/>（赤コーナー）/ <paramref name="CpuWear"/>（青コーナー）は、武器を握っていない手にはめる物
/// （<see cref="Weapons.HandWear"/>: グローブ・素手・メリケンサック・カタール・籠手。既定はグローブ）。<paramref name="VoxelGloves"/> が false なら
/// どちらの手にも何もはめず、これまでの拳（前腕の箱の当たりと、運動エネルギーで掘る近道。§8）で打つ（比べもの用）。</para>
/// <para><paramref name="Ring"/> はリングの大きさと始めの立ち位置。null なら、ドリル・調べものの場（両方が武器を握る試合は <see cref="RingLayout.DrillWeapons"/>、
/// それ以外は <see cref="RingLayout.DrillBoxing"/>。中央から）。試合のホストは <see cref="StartingAtCorners"/> で標準のリング（人の大きさで 7.3 m）・コーナーからにする。</para>
/// <para><paramref name="PlayerLook"/> / <paramref name="CpuLook"/> は名簿のキャラクター（<see cref="Characters.FighterCharacter"/>）の顔そのもの（肌・髪・瞳・髪型・眉・ひげ・顔の部位）。
/// null なら従来どおり名前（<see cref="PlayerName"/> / <see cref="CpuName"/>）から決めた顔。<paramref name="PlayerLabel"/> / <paramref name="CpuLabel"/> は
/// 画面（得点・状態・実況）に出す名前（null なら YOU / CPU や RED / BLUE）。</para>
/// <para><paramref name="PlayerStyle"/> は赤（プレイヤー側）のスタイル（名簿のキャラクターなら教育を重ねた解決済みの全体。<see cref="Characters.FighterCharacter.Resolve(string)"/>）。
/// 人が操る赤の意図の解釈（技の選び方・倒れた相手への攻めの好み）に渡す。赤がボットなら <paramref name="RedBotStyle"/> が同じ物を持つ。null ならスタイルを持たない赤（既定の拳か空手）。
/// 名前（<paramref name="PlayerName"/> / <paramref name="CpuName"/>）で <see cref="Bots.BotCatalog"/> を引き直さない: 解決したスタイルをこの値・<paramref name="CpuStyleJson"/> で通す。</para>
/// <para><paramref name="BreakActions"/>（既定 true）は、ラウンドの間の休みに選手が動作（水を飲む・汗を拭く・電話・深呼吸…、<see cref="Break.BreakRoutine"/>）をするか。false なら休みはコーナーで構えを下げて立つだけ。
/// <paramref name="BreakSource"/> は休みの入力元の差し替え（種と選手から作る。null なら <see cref="Break.BreakRoutine"/>。null を返すとその選手は動作をしない）。
/// 試合の始め・終わりの動作（<see cref="MatchRules.IntroSeconds"/>・<see cref="MatchRules.EndSeconds"/>）も同じ <see cref="BreakActions"/> で切り替わるが、<paramref name="BreakSource"/> は休みの間だけに使う。始めと終わりは <paramref name="EmoteSource"/>（場面も渡す。null なら既定の <see cref="Break.BreakRoutine"/>。調べもの・テスト用）で差し替える。
/// <paramref name="SettleSeconds"/>（既定 0）は、世界を作った直後に両者を構えさせて回す助走の長さ [s]（映像の始めで T 字の姿勢を映さないため。試合の時計は進めない）。</para>
/// <para><paramref name="Teams"/> は席ごとのチームの番号（赤・青・追加の席の順。null なら全員が敵）。味方は狙わず、最後に残ったチームの勝ち（当たりは味方にも同じ物理で当たる）。</para>
/// <para><paramref name="Others"/> はバトルロイヤルの追加の席（3 人目から。<see cref="RoyaleEntrant"/>。どれもボット）。null か空なら 2 人の試合（docs/plans/VFC_ROYALE_PLAN.md）。</para>
/// <para><paramref name="Referee"/> はレフェリーがいるか（既定はいる）。いないときもダウンは数える（10 カウントで K.O.）が、数えている間の攻撃も打撃に数え、立ち直った後の一呼吸も無い（ゲームの決まり。2026-11-16、ユーザーの指定）。</para>
/// <para><paramref name="Training"/> は練習の場面（サンドバッグ。docs/plans/BOXER_TRAINING_PLAN.md）。null（既定）なら練習の物は置かず、試合の世界はそのまま。</para>
/// <para><paramref name="Venue"/> は会場（リングの後に置く静的な部品。docs/plans/STAGES_PLAN.md）。null（既定）なら部品の無い今までの部屋とリング（<see cref="Venues.Venue.DefaultId"/> と同じ試合）。</para>
public sealed record BoxingCorners(string CpuName, ControlFactory Cpu, ControlFactory? Player = null, string? CpuStyleJson = null,
    Weapons.WeaponKind? CpuWeapon = null, Weapons.WeaponKind? PlayerWeapon = null, bool CpuTwoHanded = false, bool PlayerTwoHanded = false, bool VoxelGloves = true,
    Weapons.HandWear PlayerWear = Weapons.HandWear.Glove, Weapons.HandWear CpuWear = Weapons.HandWear.Glove,
    string? PlayerName = null, RingLayout? Ring = null, BodyBuild? PlayerBody = null, BodyBuild? CpuBody = null,
    FaceParts? PlayerFace = null, FaceParts? CpuFace = null, bool ExternalBlue = false, Bots.BotStyle? RedBotStyle = null, bool UseWeaponBots = false,
    bool Referee = true, Voxels.FaceLook? PlayerLook = null, Voxels.FaceLook? CpuLook = null, string? PlayerLabel = null, string? CpuLabel = null,
    Bots.BotStyle? PlayerStyle = null, Bots.WeaponStyle? PlayerWeaponStyle = null, Bots.WeaponStyle? CpuWeaponStyle = null,
    bool BreakActions = true, Func<int, Fighter, Break.IBreakSource?>? BreakSource = null, float SettleSeconds = 0f,
    Voxels.FaceSpec? PlayerFaceSpec = null, Voxels.FaceSpec? CpuFaceSpec = null, bool PlayerWeaponFloats = false,
    IReadOnlyList<RoyaleEntrant>? Others = null, IReadOnlyList<int>? Teams = null, Training.TrainingScene? Training = null,
    Func<IFighterControl, bool, IFighterControl>? Mind = null, string? PlayerScript = null, string? CpuScript = null,
    IReadOnlyDictionary<string, double>? PlayerMindParams = null, IReadOnlyDictionary<string, double>? CpuMindParams = null,
    Venues.Venue? Venue = null, Func<int, Fighter, Break.BreakScene, Break.IBreakSource?>? EmoteSource = null)
{
    /// <summary>席の数（赤・青 ＋ バトルロイヤルの追加の席 <see cref="Others"/>）。</summary>
    public int Seats => 2 + (Others?.Count ?? 0);

    /// <summary>
    /// 席ごとのファイターのパッケージの印（名簿のキャラから組んだ試合。リプレイの見出しに残す: <see cref="Characters.FighterPackageRef"/>）。
    /// 試合の計算は読まない（印だけ）。キャラから組んでいない試合は null。
    /// </summary>
    public IReadOnlyList<Characters.FighterPackageRef>? Packages { get; init; }

    /// <summary>
    /// 赤の操作元 <see cref="Player"/> が <see cref="Bots.BotCatalog.Bot"/>（このスタイル）で作るボットのとき、そのスタイル（解決済みの全体）。
    /// 試合の計算は読まない（記録だけが読む: <see cref="RedBotStyle"/> を持たないボット同士の試合 = 名簿のリーグ・ファイターキットを、記録から同じ操作元で作り直すため）。
    /// </summary>
    public Bots.BotStyle? RedControlStyle { get; init; }

    /// <summary>
    /// 青の操作元 <see cref="Cpu"/> が <see cref="Bots.BotCatalog.Bot"/>（このスタイル）で作るボットで、<see cref="CpuStyleJson"/> を持たないときのそのスタイル。
    /// 試合の計算は読まない（<see cref="CpuStyleJson"/> は休みの動作・倒れた相手への攻めの好みに効くので、持たせると試合が変わる。記録だけのために別に持つ）。
    /// </summary>
    public Bots.BotStyle? CpuControlStyle { get; init; }

    /// <summary>赤が左手に持つ 2 本目の武器（二刀流。<see cref="PlayerWeapon"/> を右手だけで握る席だけ）。無ければ null。</summary>
    public Weapons.WeaponKind? PlayerOffWeapon { get; init; }

    /// <summary>青が左手に持つ 2 本目の武器。</summary>
    public Weapons.WeaponKind? CpuOffWeapon { get; init; }

    /// <summary>両者が着ける防具（剣道: docs/KENDO.md）。体の外側の層の材質を替えるので、試合の形。既定は無し（トランクスと靴）。</summary>
    public Voxels.ArmorKind Armor { get; init; }

    /// <summary>前の試合から持ち越す赤の欠損（勝ち抜きの大会。<see cref="Voxels.BodyWounds"/>）。無ければ無傷の体。試合の記録（.mrrep）はまだ持てない。</summary>
    public Voxels.BodyWounds? PlayerWounds { get; init; }

    /// <summary>前の試合から持ち越す青の欠損。</summary>
    public Voxels.BodyWounds? CpuWounds { get; init; }

    /// <summary>席 <paramref name="seat"/> のチーム（<see cref="Teams"/> が無ければ席ごとに別のチーム = 全員が敵）。</summary>
    public int TeamOf(int seat) => Teams is { } teams && seat >= 0 && seat < teams.Count ? teams[seat] : seat;

    /// <summary>席 <paramref name="seat"/> の服とグローブを赤にするか（チームの番号の偶奇。チームが無ければ席の偶奇: 赤 0・青 1）。</summary>
    public bool RedKit(int seat) => TeamOf(seat) % 2 == 0;

    /// <summary>CPU 側のスタイル（<see cref="CpuStyleJson"/> を読んだもの。解決済みの全体）。スタイルを持たない CPU（legacy・外の入力）は null。</summary>
    public Bots.BotStyle? CpuStyle => CpuStyleJson is { } json ? Bots.BotStyle.FromJson(json) : null;

    /// <summary>ゲームの既定の CPU。</summary>
    public static BoxingCorners Default => Bots.BotCatalog.Corners(Bots.BotCatalog.DefaultCpu);

    /// <summary>
    /// 同じ試合を、両者のコーナーから始める形（2026-11-18、ユーザーの指定「試合の開始はコーナーから」）。試合のホスト（デスクトップ・VR・動画・テレビ中継）が使う。
    /// リングを <see cref="Ring"/> に書くので、記録（<see cref="Replay.ReplayMatchSettings"/>）にも残り、再生は同じ所から始まる。
    /// </summary>
    public BoxingCorners StartingAtCorners() => Ring is { Court: not null } ? this /* 白線の試合場はコーナーが無く、開始線から */ : this with { Ring = (Ring ?? (BothArmed ? RingLayout.Weapons : RingLayout.Boxing)).AtCorners() };

    private bool BothArmed => CpuWeapon is not null && PlayerWeapon is not null;

    /// <summary>この試合のリング。</summary>
    public RingLayout Layout => (Ring ?? (BothArmed ? RingLayout.DrillWeapons : RingLayout.DrillBoxing)).Validated();
}
