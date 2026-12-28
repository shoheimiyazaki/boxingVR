using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Arena.Shows.Wvc;
using MiniRing.Audio;
using MiniRing.Bots;
using MiniRing.Gimmicks;

namespace MiniRing.Arena;

/// <summary>
/// 意図操作の動画で赤を動かす物。<c>Read</c> は台本の意図・見えている物・時間の刻みを受け取り、実際に使った意図（画面に出すキー）と指令を返す。
/// <c>Caption</c> は今出している技の名前。
/// </summary>
public sealed record IntentPlayer(Func<FighterIntent, FighterSense, float, (FighterIntent Used, FighterCommand Command)> Read, Func<string> Caption);

/// <summary>
/// ボット同士の試合を mp4 にする（GPU のヘッドレス描画 → ffmpeg）。
/// 構成: タイトル → 試合（技・守り・クリーンヒットの字幕、打撃音つき）→ 結果。
/// 試合は種で決まるので、同じ引数なら同じ動画になる。
/// </summary>
/// <param name="width">映像の幅 [px]。</param>
/// <param name="height">映像の高さ [px]。</param>
/// <param name="fps">毎秒のコマ数。</param>
/// <param name="breakStyle">ボクセルが砕ける音の方式。</param>
/// <param name="hitSounds">パンチが当たる音を入れるか。</param>
/// <param name="speed">試合の速さ（<see cref="GameSpeed"/>。標準 0.75 倍）。試合そのものを遅く進めて撮るので、映像は滑らかなまま遅くなる
/// （出来た動画を引き伸ばすのと違い、コマが重複しない）。音は映像の時刻に置き、音そのものの速さ・高さは変えない。</param>
/// <param name="tv">テレビ中継風（<see cref="MatchRules.Tv"/> の 30 秒 × 5 ラウンド、得点表と時計、会場の歓声、実況用の出来事の記録 *.events.json）。</param>
/// <param name="faceCam">試合中、画面の両脇に両コーナーの顔の窓を出す（<see cref="FaceCam"/>）。null なら出さない。</param>
/// <param name="cameraScale">試合中のカメラの引き具合の倍率（練習試合の全景。1 が標準、小さいほど寄る）。</param>
/// <param name="focusRed">練習試合の全景で、赤だけを写す（相手が遠くても寄れる。疲れ方を近くで見る用）。</param>
/// <param name="tvRounds">テレビ中継のラウンドの数（1 ラウンドは <see cref="MatchRules.Tv"/> の 30 秒のまま）。</param>
/// <param name="tvEvent">テレビ中継の冒頭に出す大会名。</param>
/// <param name="tvBout">テレビ中継の冒頭に出す「第 1 試合」などの札（空なら出さない）。</param>
/// <param name="tvBreak">テレビ中継のラウンドの間の休み [s]（休みの間に治る量は休みの長さ × 団体の治る速さ）。</param>
/// <param name="ring">場（<c>--ring</c>）。null なら団体と武器から決まる既定の場（<see cref="TvShowRules.Stage"/>）。</param>
/// <param name="tvNotes">台本の資料に足すこの試合の行（計量・王座とランキングの席。<see cref="OrgBouts.Billing"/>）。</param>
/// <param name="rules">中継でない動画（<paramref name="tv"/> が偽）の試合の決まり（ドリルの動画で VFC の決まりにする。既定は無し）。中継の札や場面は作らない。</param>
/// <param name="render">
/// false なら描かない下回し: <see cref="HeadlessRenderer"/>・ffmpeg・音を作らず、試合と演出（<see cref="TvDirector"/>・リプレイの影の試合・<see cref="Broadcast"/>）だけを同じに回して
/// *.events.json だけを書く（コマは数えるだけ。物理の速さで終わる）。mp4・wav・タイムラインは書かない。
/// </param>
/// <param name="tvProgram">大会のプログラム。あればテレビ中継の冒頭のタイトルの前に「本日のプログラム」の表を出し、記録（*.events.json）にも書く。</param>
/// <param name="org">主催団体（団体のファイル。null なら WVC＝今の中継）。紋章・画面の色と名前・ラウンドの合図の音・歓声の大きさ・台本の資料の決まりを選ぶ。試合の決まり・場の形・照明は選ばない（別の仕組み）。</param>
/// <param name="belt">王座のベルトが懸かった試合か（勝敗の画面が勝者の名前の上にベルトを出す番組の型だけが使う。引き分けでは出さない）。</param>
/// <param name="live">
/// 生配信（<see cref="LiveOutput"/>）: mp4 の代わりに実時間で描いて URL へ流す。音は置いたそばから書き出す。events.json は書く（下回しと比べるため）。
/// <paramref name="render"/> が false とは一緒に使えない。
/// </param>
internal sealed class VideoMaker(int width, int height, int fps, BreakStyle breakStyle = VoxelBreakSound.DefaultStyle, bool hitSounds = true, FaceCam? faceCam = null, float speed = GameSpeed.Standard, bool tv = false,
    int tvRounds = 5, string tvEvent = "ファイトナイト", string tvBout = "", float tvBreak = 16.78f, bool render = true, LiveOptions? live = null, TvProgram? tvProgram = null, Organization? org = null, bool belt = false, float cameraScale = 1f, bool focusRed = false,
    IReadOnlyList<string>? tvNotes = null, RingLayout? ring = null, MatchRules? rules = null)
{
    private readonly Organization _org = org ?? Organization.Default;

    /// <summary>倒れた選手がいても俯瞰へ上げず、横の低い角度のまま見る（足の上げ下げを横から見るドリルの動画）。</summary>
    public bool SideView { get; init; }

    /// <summary>
    /// 見る AI（tools/vlm の Qwen）向けの絵: 試合の間は字・帯・印を一切描かず、カメラは回り込まない横から（<see cref="SideView"/> と同じ高さ）。
    /// 始めと終わりの札は残るので、試合だけを読ませるときは切り出す（tools/vlm/README.md）。描くだけで試合には触れない。
    /// </summary>
    public bool Bare { get; init; }

    /// <summary>見る AI 向けの絵の背景（部屋を描かない所の色。体の赤・青・傷の黄と離れた暗い灰）。</summary>
    private const float BarePad = 0.75f; // 体の点（頭・胸・腰・手）の外に要る余り [m]: 足・剣の先

    private static readonly Vector4 BareBackground = new(0.12f, 0.12f, 0.12f, 1f);

    /// <summary>
    /// 釣り合いの撮影の舞台（<c>--stage balance</c>）で撮るか。真なら試合の絵のカメラは <see cref="BalanceStageCamera"/>（被写体の全身を真横から水平に。
    /// 被写体は青、<c>--camera-focus red</c> なら赤）。場は <c>--ring</c> の代わりに <see cref="RingLayout.BalanceStage"/> を渡す（<see cref="BalanceStage.Layout"/>）。
    /// </summary>
    public bool BalanceView { get; init; }

    private BalanceStageCamera? _balanceCamera;

    /// <summary>会場の見せ方（docs/STAGE_LOOK.md）を描く細かさ: 出力の画素のこの倍（縦横）で描いて縮める。動画は実時間でないので細かく描く。</summary>
    private const float StageSupersample = 1.5f;

    /// <summary>会場（<c>--venue</c>、<see cref="VenueOption"/>）。null なら会場なし（部品の無い今までの部屋とリング）。</summary>
    public Venues.Venue? Venue { get; init; }

    /// <summary>
    /// 試合の時計の前の助走の秒（null なら <see cref="TvShowRules.SettleSeconds"/>）。0 にすると殿堂・リーグの試合（<see cref="RosterLeague.RunBout"/>、助走なし）と
    /// 同じ種で同じ試合になる（殿堂の判定どおりの試合を見せるとき: <c>video --settle 0</c>）。
    /// </summary>
    public float? Settle { get; init; }

    /// <summary>体の調整値の差し替え（<c>--tune 名前=値,…</c>、<see cref="TuningOverride"/>。実験の見た目を既定と並べる）。null なら既定の体。</summary>
    public FighterTuning? Tuning { get; init; }

    /// <summary>両コーナーを団体の場に重ねる。<c>--ring</c> で場を決めたなら、団体の既定の場の代わりにそれを使う（コーナーから始めるのは同じ）。<c>--venue</c> の会場を置く。</summary>
    private BoxingCorners Staged(BoxingCorners corners)
    {
        var staged = TvShowRules.Stage(ring is null ? corners : corners with { Ring = ring.IsOpenFloor ? ring : ring with { FromCorners = corners.Ring?.FromCorners ?? false } }, _org); // 釣り合いの撮影の床は中央から（コーナーに合わせない）
        staged = Settle is { } settle ? staged with { SettleSeconds = settle } : staged;
        return Venue is null ? staged : staged with { Venue = Venue };
    }

    private readonly bool _off = live is not null && !render
        ? throw new ArgumentException("--live と --render off は一緒に使えません（生配信は描かないと流せません）。")
        : !render;

    /// <summary>
    /// テレビ中継の決まり（団体の決まりを重ねる）。休みの間に治る量は休みの長さ × 団体の治る速さ（2026-11-24 から。休みを長くすれば多く治る）。
    /// </summary>
    private readonly MatchRules? _rules = tv ? TvShowRules.Rules(tvRounds, tvBreak, org ?? Organization.Default) : null;

    /// <summary>
    /// 顔の窓。テレビ中継では番組の型（<see cref="ITvShow.Arrange"/>）が置き場を決める（WVC は左下・右下で、窓の下に名札とスタミナのメーター）。
    /// それ以外は渡されたまま（両脇の中ほど）。
    /// </summary>
    private readonly FaceCam? _faceCam = faceCam is not null ? ShowFormats.Create(width, height, org ?? Organization.Default).Arrange(faceCam, width, height) : faceCam;

    /// <summary>試合を 1 歩進める時間の上限 [s]（ホストの 1 歩と同じ）。速さを落とすと 1 歩はこれより短くなる。</summary>
    private const float MaxStepDt = 1f / 60f;
    private float TitleSeconds => tv ? _scenes.Sum(s => s.Seconds) : 3.5f;

    /// <summary>試合の前の番組の場面の並び（団体の番組の型が決める。テレビ中継だけ。Make の始めに決める）。</summary>
    private IReadOnlyList<ShowScene> _scenes = [];

    /// <summary>決着の画面の長さ [s]（番組の型が決める。Make の始めに決める）。</summary>
    private float _resultSeconds = 9f;

    /// <summary>字幕（コンビネーション・守り）を置く高さ [px]（番組の型が決める。Make の始めに決める）。</summary>
    private float _captionY;

    /// <summary>画面の左下に焼き込む「何を撮ったか」（<see cref="ShotLabel"/>）。</summary>
    private string _shot = "";

    private float ResultSeconds => tv ? _resultSeconds : 5f;

    /// <summary>テストの動画（中継でも顔の窓でもない）か。画面は <see cref="TestVideoHud"/>。</summary>
    private bool Plain => TestHud && !tv && _faceCam is null;

    /// <summary>テストの動画に新しい画面（<see cref="TestVideoHud"/>）を使うか（既定 真）。偽なら前の画面（HUD が試合を変えないことを比べるテストのため）。</summary>
    internal bool TestHud { get; init; } = true;

    /// <summary>K.O. の後、結果へ進むまでに撮る長さ [試合の s]。ゲームが次のラウンドを始める（5.87 s）より短く。</summary>
    private const float AftermathSeconds = 5.035f;

    /// <summary>字幕に出す「重い一撃」のダメージ（1 発でクリーンヒットと言える程度）。</summary>
    private const float BigHitDamage = 15f;

    /// <summary>選手の服の場（--attire。<see cref="MiniRing.Attire.Wardrobe"/>）。null なら会場・団体の決まり、"none" なら今までのトランクス。</summary>
    internal string? Attire { get; init; }

    /// <summary>上着とズボンの作り（--cloth。<see cref="PbdCloth"/>）。</summary>
    internal bool AllCloth { get; init; } = true;

    /// <summary>
    /// 上着とズボンの作り: "pbd" = 布（撮影の既定）、"voxel" = 体に沿うボクセルの殻（遊ぶときと同じ）。生配信は 1 コマの時間が決まっているので、書かなければ殻。
    /// </summary>
    internal static bool PbdCloth(string? kind, bool live = false) => kind switch
    {
        null => !live,
        "pbd" => true,
        "voxel" => false,
        _ => throw new ArgumentException($"服の作り '{kind}' はありません（pbd か voxel）。"),
    };

    /// <summary>服を着せる（描画だけ）: <paramref name="attire"/> → 会場の見せ方 → 団体 の順に場を決める。</summary>
    internal static void Dress(BoxingGame game, string? attire, Organization org, bool allCloth)
    {
        game.AllCloth = allCloth;
        game.Occasion = attire is "none" ? null : attire ?? game.Occasion ?? org.Match.Attire;
        game.Dressed = attire is not "none" && !game.FlatBodies;
    }

    private static readonly Vector4 White = new(1f, 1f, 1f, 1f);
    private static readonly Vector4 Red = new(1f, 0.45f, 0.4f, 1f);
    private static readonly Vector4 Blue = new(0.5f, 0.68f, 1f, 1f);

    /// <summary>出来事の一覧（映像の秒・試合の秒・種類・主役・強さ・中身）。</summary>
    private static string EventsText(IEnumerable<MiniRing.Highlights.Highlight> events, float titleSeconds, float speed)
    {
        var sb = new System.Text.StringBuilder("# 映像の秒  試合の秒  種類  主役（赤/青）  強さ  中身\n");
        foreach (var e in events.OrderBy(e => e.Time))
        {
            sb.Append(System.Globalization.CultureInfo.InvariantCulture, $"{titleSeconds + (e.Time / speed),7:0.00}  {e.Time,6:0.00}  {e.Kind,-10} {(e.Red ? "赤" : "青")}  {e.Intensity:0.00}  {e.Note}\n");
        }

        return sb.ToString();
    }

    /// <summary>見どころの一覧（映像の秒・試合の秒・種類・主役・強さ・中身）とまとめ。</summary>
    private static string HighlightsText(MiniRing.Highlights.MatchHighlights highlights, float titleSeconds, float speed)
    {
        var sb = new System.Text.StringBuilder("# 映像の秒  試合の秒  種類  主役（赤/青）  強さ  中身\n");
        foreach (var e in highlights.Events.OrderBy(e => e.Time))
        {
            sb.Append(System.Globalization.CultureInfo.InvariantCulture, $"{titleSeconds + (e.Time / speed),7:0.00}  {e.Time,6:0.00}  {e.Kind,-10} {(e.Red ? "赤" : "青")}  {e.Intensity:0.00}  {e.Note}\n");
        }

        return sb.Append(highlights.Summarize().Line()).Append('\n').ToString();
    }

    private static readonly Vector4 Gold = new(1f, 0.85f, 0.3f, 1f);
    private static readonly Vector4 Grey = new(0.75f, 0.78f, 0.85f, 1f);

    /// <param name="red">赤コーナー（プレイヤー側）。</param>
    /// <param name="blue">青コーナー（CPU 側）。</param>
    /// <param name="seed">試合の種。</param>
    /// <param name="seconds">試合の長さ [s]。</param>
    /// <param name="outPath">書き出す mp4 のパス。</param>
    /// <param name="log">進み具合の書き出し先。</param>
    /// <param name="afterStep">試合を 1 歩進めるたびに呼ぶ（時刻 [s]）。ドリルの合図などに使う。</param>
    /// <param name="untilKo">
    /// K.O.（臓器が壊れる・10 カウント・リングアウト）で試合を終える。<paramref name="seconds"/> は打ち切りの上限になり、
    /// 上の数字は残り時間でなく経過時間、K.O. の後 <see cref="AftermathSeconds"/> 秒の倒れた様子まで撮って結果へ進む。
    /// </param>
    /// <param name="redWear">赤コーナーが手にはめる物（既定 グローブ）。</param>
    /// <param name="blueWear">青コーナーが手にはめる物（既定 グローブ）。</param>
    /// <param name="intentScript">赤の操作台本。指定時は指令を記録し、ボットの代わりに意図操作を使う。</param>
    /// <param name="intentControl">台本の意図を指令へ解釈する物を、ラウンドごとに作る（武器・蹴りも出すデスクトップの操作など）。null なら素の <see cref="IntentControl"/>。</param>
    /// <param name="setup">試合を作った直後に呼ぶ（目を潰しておくなど）。</param>
    /// <param name="redWeapon">赤コーナーが握る武器（刀・ロングソードはゲームと同じ武器の型のボット）。</param>
    /// <param name="blueWeapon">青コーナーが握る武器。</param>
    /// <param name="redCharacter">赤が名簿のキャラクターなら、その体格・顔・表示名（ボットのスタイルは <paramref name="red"/>）。</param>
    /// <param name="referee">レフェリーがいるか（false ならカウント中も攻撃でき、倒れた相手へ打ち下ろす）。</param>
    /// <param name="blueCharacter">青が名簿のキャラクターなら、その体格・顔・表示名。</param>
    /// <param name="editCorners">両コーナーを最後に差し替える（ドリルの動画で檻の中央から始めるなど）。null なら何もしない。</param>
    public void Make(Contender red, Contender blue, int seed, float seconds, string outPath, TextWriter log, Action<float>? afterStep = null, bool untilKo = false,
        MiniRing.Weapons.HandWear redWear = MiniRing.Weapons.HandWear.Glove, MiniRing.Weapons.HandWear blueWear = MiniRing.Weapons.HandWear.Glove,
        IntentScript? intentScript = null, Action<BoxingGame>? setup = null, MiniRing.Weapons.WeaponKind? redWeapon = null, MiniRing.Weapons.WeaponKind? blueWeapon = null,
        MiniRing.Characters.FighterCharacter? redCharacter = null, MiniRing.Characters.FighterCharacter? blueCharacter = null, bool referee = true,
        Func<BoxingCorners, BoxingCorners>? editCorners = null, Func<IntentPlayer>? intentControl = null)
    {
        _shot = ShotLabel.Text(seed);
        var redBots = new List<IFighterControl>();
        var blueBots = new List<IFighterControl>();
        var corners = Corners(red, blue, seed, redWear, blueWear, redWeapon, blueWeapon,
            s => Keep(blueBots, blue.Create(s)), intentScript is null ? s => Keep(redBots, red.Create(s)) : null, referee);
        // 画面と実況ではリングネームで呼ぶ（ドリルで生まれた個体にもそれぞれの名前がある）。
        // 名簿のキャラクター（--red-char / --blue-char）は、体格・顔・表示名をそのキャラクターの値にする（ボットの性格はスタイル）。
        corners = Staged(WithCharacters(corners, redCharacter, blueCharacter));
        corners = editCorners?.Invoke(corners) ?? corners; // ドリルの動画: 檻の中央から始めるなど
        (redCharacter, blueCharacter) = MiniRing.Characters.FighterCharacter.Told(redCharacter, blueCharacter);
        var redRing = redCharacter?.HudName ?? BotNames.RingNameOf(red.Name);
        var blueRing = blueCharacter?.HudName ?? BotNames.RingNameOf(blue.Name);
        using var game = new BoxingGame(Tuning, seed: seed, corners: corners, rules: _rules ?? rules, mood: _org.ArenaMood);
        game.StageSupersample = StageSupersample;
        game.FlatBodies = Bare; // 見る AI 向け: 単色の体・傷だけ黄・部屋なし（描くだけ）
        Dress(game, Attire, _org, AllCloth);
        setup?.Invoke(game);
        // テストの動画の画面（中継・顔の窓でない動画。docs/plans/TEST_VIDEO_HUD_DESIGN.md）: 描くだけで試合には触れない。
        var testHud = Plain ? new TestVideoHud(width, height) : null;
        var testLedger = new TestHudLedger(BigHitDamage, redRing, blueRing);
        var testInfo = Plain ? BoutInfo(red, blue, redCharacter, blueCharacter, redWear, blueWear, redWeapon, blueWeapon, game.Rules, seed, seconds, untilKo, referee) : null;
        intentControl ??= () =>
        {
            var plain = new IntentControl();
            return new IntentPlayer((wanted, sense, dt) =>
            {
                plain.Input = wanted;
                return (wanted, plain.Read(sense, dt));
            }, () => $"{plain.CurrentDefense} {plain.CurrentTechnique}");
        };
        var intent = intentScript is null ? null : intentControl();
        var intentKeys = default(FighterIntent);
        var intentRound = game.Round;
        using var recordingFile = intentScript is null ? null : File.Create(Path.ChangeExtension(outPath, ".mrrep"));
        using var recording = recordingFile is null ? null : new MiniRing.Replay.ReplayRecorder(recordingFile, game, "intentvideo");
        if (tv)
        {
            seconds = MathF.Max(seconds, _rules!.TotalSeconds + MathF.Max(AftermathSeconds, _rules!.EndSeconds) + 1f); // テレビ中継は試合の終わりまで撮る（--seconds が短くても）
        }

        var card = _rules is null ? null : new TvCard(tvEvent, tvBout,
            redCharacter is null ? TvCorner.Of(redRing, red.Name, redWear, redWeapon) : TvCorner.Of(redCharacter) with { Seat = SeatOf(redCharacter) },
            blueCharacter is null ? TvCorner.Of(blueRing, blue.Name, blueWear, blueWeapon) : TvCorner.Of(blueCharacter) with { Seat = SeatOf(blueCharacter) }, _rules, belt);
        // 試合の前の場面の生の絵のための影の試合（生成直後の T ポーズを映さない。本番の試合は進めない）。同じ種・両コーナー・決まり・雰囲気。
        var stage = card is null ? null : new BoxingGame(seed: seed,
            corners: Staged(WithCharacters(Corners(red, blue, seed, redWear, blueWear, redWeapon, blueWeapon, s => blue.Create(s), s => red.Create(s), referee), redCharacter, blueCharacter)),
            rules: _rules, mood: _org.ArenaMood);
        if (stage is not null)
        {
            stage.StageSupersample = StageSupersample;
            Dress(stage, Attire, _org, AllCloth);
            setup?.Invoke(stage);
        }

        var show = ShowFormats.Create(width, height, _org);
        var practiceGraphics = new TvShowGraphics(width, height, _org);
        _scenes = card is null ? [] : ShowFormats.PreFight(show, _org, card, tvProgram, redCharacter?.Profile is not null && blueCharacter?.Profile is not null);
        _resultSeconds = show.ResultSeconds;
        _captionY = show.CaptionY(height);
        var broadcast = card is null ? null : new Broadcast(redRing, blueRing, red.Name, blue.Name)
        {
            OrgId = _org.Id,
            RulesSheet = [.. _org.RulesSheet, .. tvNotes ?? []], // 団体の決まりに、この試合の計量と席（IVF の階級・王座）を足す
            ReactionGain = _org.Crowd.ReactionGain,
            AmbienceGain = _org.Crowd.AmbienceGain,
            PointWords = _org.Text.PointWords,
            RedGear = GearName(redWeapon),
            BlueGear = GearName(blueWeapon),
            RedDiscipline = card.Red.Discipline,
            BlueDiscipline = card.Blue.Discipline,
            RedProfile = Profile(card.Red),
            BlueProfile = Profile(card.Blue),
            Event = tvEvent,
            Bout = tvBout,
            Program = tvProgram,
            ProgramBriefing = tvProgram?.Briefing(),
            RedDossier = redCharacter?.Profile?.Briefing(redCharacter.Name, redCharacter.HudName, redCharacter.Tagline),
            BlueDossier = blueCharacter?.Profile?.Briefing(blueCharacter.Name, blueCharacter.HudName, blueCharacter.Tagline),
        };
        // 実況・解説の LLM に渡す生の記録（姿勢・当たりの中身・削れた場所。*.telemetry.json）。読むだけで試合には触れない。
        var telemetry = broadcast is null ? null : new MiniRing.Commentary.CommentaryTelemetry(redRing, blueRing, redCharacter?.Profile?.HeightCm ?? 0, blueCharacter?.Profile?.HeightCm ?? 0);
        // 見どころ（MiniRing.Highlights。読むだけ）: 映像の秒で <out>.highlights.txt に書く。目で確かめる時刻の表（docs/EXCITEMENT.md）。
        var excitement = new MiniRing.Highlights.MatchHighlights(matchSeconds: seconds);
        // 武器の見どころ（受け・返し・踏み込み…、weaponexcitement と同じ。読むだけ）は <out>.weapon.txt へ。
        var weaponMoments = new MiniRing.Highlights.WeaponHighlights();
        // 台本の資料: 試合の前の場面（番組の型が決める並び。記録には prefight の印を付けて残す）。
        var sceneStart = 0f;
        foreach (var scene in _scenes)
        {
            broadcast?.NoteScene(sceneStart, scene.EventType, scene.Who, scene.Description);
            sceneStart += scene.Seconds;
        }

        // 体の図の読み手（折れた・切れた部位は中継の記録が覚えている）。
        var bodies = broadcast is null ? ShowBodies.None : new ShowBodies(broadcast.LimbOf);
        // 判定の得点（与えたダメージ = 相手の体の TotalDamage）の、各ラウンドの始まりの値。勝敗の画面の採点表に。
        var redRoundStart = new List<float>();
        var blueRoundStart = new List<float>();
        // ラウンドごとに当てた打撃の数（拳・蹴り・肘・握った武器。採点の札へ）と、休みの頭に締めた集計。
        var redHitsByRound = new List<int>();
        var blueHitsByRound = new List<int>();
        IReadOnlyList<WvcRoundTally> breakTallies = [];
        var finishRound = 1;
        var finishRoundTime = 0f;
        using var renderer = _off ? null : new HeadlessRenderer((uint)width, (uint)height);
        var screen = new Vector2(width, height);
        var panel = _faceCam?.Panel(screen, FaceSide.Left) ?? default; // 左右の窓は同じ大きさ
        // フェイスオフの場面（番組の型にあれば）は、窓が画面いっぱいなので別の置き場・別の大きさで描く。
        var faceOffCam = tv && faceCam is not null && _scenes.Any(s => s.Backdrop == ShowBackdrop.FaceOff) ? show.ArrangeFaceOff(faceCam, width, height) : null;
        var faceOffPanel = faceOffCam?.Panel(screen, FaceSide.Left) ?? default;
        using var faceOffRenderer = _off || faceOffCam is null ? null : new HeadlessRenderer((uint)faceOffPanel.WidthPx, (uint)faceOffPanel.HeightPx);
        // 顔の窓は窓の大きさで別に描いて書き写す（ヘッドレスの描画は 1 つのカメラで 1 枚。ホストでは重ねる窓として描く）。
        using var paneRenderer = _off || _faceCam is null ? null : new HeadlessRenderer((uint)panel.WidthPx, (uint)panel.HeightPx);
        // 下回し（描かない）は音も作らない（events.json に音は要らない）。
        var audioOn = !_off;
        var audio = new float[audioOn ? (int)((TitleSeconds + (seconds / speed) + ResultSeconds + 1f) * HitSound.SampleRate) : 0];
        // 生配信の音の混ぜ: 地の歓声は始めに混ぜ（会場の音の長さは audio 全体）、声は前もって声の線に置く。反応は増えた分だけ書き出す前に混ぜる。
        LiveAudioMixer? liveMixer = null;
        var cuesMixed = 0;
        if (live is not null)
        {
            if (broadcast is not null)
            {
                Broadcast.MixAmbience(audio, HitSound.SampleRate, seed, _org.Crowd.AmbienceGain);
            }

            liveMixer = new LiveAudioMixer(HitSound.SampleRate, audio.Length);
            if (live.VoicesManifest is { } manifest)
            {
                liveMixer.LoadManifest(manifest);
                log.WriteLine($"実況の声: {liveMixer.VoiceCount} 台詞（{manifest}）");
            }
        }

        var impactAudio = new ImpactAudio();
        var plasmaAudio = new PlasmaAudio();
        var siteAudio = new SiteAudio();
        var siteStem = new SiteStem(audio, live is not null);
        var earRight = System.Numerics.Vector3.Zero; // 直前に映したカメラの右の向き
        var audioTimeline = new ImpactTimeline();
        var videoPath = Path.ChangeExtension(outPath, ".video.mp4");
        var wavPath = Path.ChangeExtension(outPath, ".wav");
        var instances = new List<PrimitiveInstance>();
        var lines = new List<DebugLine>();
        var redCaption = new Caption();
        var blueCaption = new Caption();
        var flashes = new List<(string Text, Vector4 Color, float Until)>();
        var redCombos = new Dictionary<string, int>();
        var blueCombos = new Dictionary<string, int>();
        float redDamage = 0f, blueDamage = 0f;
        var frame = 0;
        string? finish = null;
        int? koWinner = null;
        var watch = Stopwatch.StartNew();
        long renderTicks = 0, writeTicks = 0; // 生配信の診断（環境変数 LIVE_TIMING=1 で最後に内訳を出す）: 描画・書き込み（歩調の待ちを含む）に使った時間

        // 途中で失敗しても、作りかけの映像・音声ファイルと ffmpeg を残さない。
        try
        {
            // 書き出しの道は 3 つ: ファイル（ffmpeg → mp4）、生配信（LiveOutput）、下回し（描かない。コマを数えるだけ）。
            using var liveOutput = live is null ? null : new LiveOutput(live, width, height, fps, HitSound.SampleRate, audio, liveMixer!, log);
            using (var ffmpeg = _off || live is not null ? null : StartFfmpeg(videoPath))
            {
                try
                {
                    var stdin = ffmpeg?.StandardInput.BaseStream;
                    void Emit(Matrix4x4 viewProjection, Vector3 eye, IReadOnlyList<ScreenTextDraw> text, IReadOnlyList<UiShapeDraw> shapes, bool withFace = false, BoxingGame? scene = null, FaceCam? faceOverride = null)
                    {
                        earRight = SceneAcoustics.RightOf(viewProjection);
                        if (_off)
                        {
                            frame++;
                            return;
                        }

                        // scene: 描く試合（リプレイは影の試合）。顔の窓は本番の試合だけ。
                        var g = scene ?? game;
                        var face = withFace && (scene is null || ReferenceEquals(scene, stage)) ? faceOverride ?? _faceCam : null;
                        var facePaneRenderer = faceOverride is not null && ReferenceEquals(faceOverride, faceOffCam) ? faceOffRenderer : paneRenderer;
                        var renderStart = Stopwatch.GetTimestamp();
                        var rgba = Bare
                            ? renderer!.RenderPrimitiveScene(BareBackground, viewProjection, instances, [], text, particles: [], decals: [], lighting: g.BuildLighting() with { SpotLights = [], PointLights = [] },
                                shadow: g.BuildShadow(), cameraPosition: eye, shapes: shapes, postProcess: null, voxels: g.BuildVoxelVolumes())
                            : renderer!.RenderPrimitiveScene(ArenaLook.BackgroundOf(g), viewProjection, instances, lines, text, particles: g.BuildParticles(), decals: g.BuildDecals(), lighting: g.BuildLighting(),
                                shadow: g.BuildShadow(), cameraPosition: eye, shapes: face is null ? shapes : [.. shapes, .. face.Frames(g, screen)], postProcess: g.BuildPostProcess(), voxels: g.BuildVoxelVolumes());
                        if (face is not null && facePaneRenderer is not null)
                        {
                            foreach (var facePane in face.Panes(g, screen))
                            {
                                var at = facePane.Panel;
                                var (faceViewProjection, faceEye) = face.Camera(g, facePane.Fighter, at.AspectRatio);
                                var pane = facePaneRenderer.RenderPrimitiveScene(ArenaLook.BackgroundOf(g), faceViewProjection, instances, lines, [], particles: g.BuildParticles(), decals: g.BuildDecals(), lighting: g.BuildLighting(),
                                    shadow: g.BuildShadow(), cameraPosition: faceEye, postProcess: g.BuildPostProcess(), voxels: g.BuildVoxelVolumes());
                                for (var row = 0; row < at.HeightPx; row++)
                                {
                                    Array.Copy(pane, row * at.WidthPx * 4, rgba, (((at.YPx + row) * width) + at.XPx) * 4, at.WidthPx * 4);
                                }
                            }
                        }

                        if (liveOutput is not null)
                        {
                            // 生配信: 増えた歓声の反応を混ぜてから、そのコマまでの音とともに実時間の歩調で流す。
                            renderTicks += Stopwatch.GetTimestamp() - renderStart;
                            var writeStart = Stopwatch.GetTimestamp();
                            cuesMixed = broadcast?.MixCues(audio, HitSound.SampleRate, cuesMixed) ?? cuesMixed;
                            liveOutput.WriteFrame(rgba, audio, liveMixer!);
                            writeTicks += Stopwatch.GetTimestamp() - writeStart;
                        }
                        else
                        {
                            stdin!.Write(rgba);
                        }

                        frame++;
                    }

                    // タイトル: 試合前の構えを背景に。テレビ中継は番組の型の場面の並び（団体ごとに別の番組）。
                    if (stage is not null)
                    {
                        // 影の試合を構えて立つ指令で 2.5 秒（試合の時間）進めてから映し始める（腕を真横に広げた生成直後の姿勢を映さない）。
                        for (var warm = 0; warm < (int)MathF.Ceiling(2.518f * fps); warm++)
                        {
                            stage.StepStage(1f / fps, StagePose.Center);
                        }
                    }

                    BoxingRenderer.Fill(stage ?? game, showTargetGhosts: false, instances, lines);
                    var titleDirector = card is null ? null : new TvDirector(width, height, fps, MaxStepDt, redRing, blueRing, GearName(redWeapon), GearName(blueWeapon));
                    var stung = new HashSet<string>();
                    for (var t = 0f; t < TitleSeconds; t += 1f / fps)
                    {
                        if (card is null)
                        {
                            var (plainView, plainEye) = CameraAt(game, t * 0.15f, frame);
                            if (testHud is not null)
                            {
                                var (titleText, titleShapes) = testHud.Title(testInfo!, MathF.Min(1f, t / 0.4f));
                                Emit(plainView, plainEye, [.. titleText, ShotLabel.Draw(_shot, height)], [.. titleShapes, ShotLabel.Backing(_shot, height)]);
                            }
                            else
                            {
                                Emit(plainView, plainEye, Title(redRing, blueRing, MathF.Min(1f, t / 0.6f)), Dim(0.6f));
                            }

                            continue;
                        }

                        var sceneIndex = 0;
                        var sceneFrom = 0f;
                        var cursor = 0f;
                        for (var k = 0; k < _scenes.Count; k++)
                        {
                            if (t >= cursor)
                            {
                                sceneIndex = k;
                                sceneFrom = cursor;
                            }

                            cursor += _scenes[k].Seconds;
                        }

                        var current = _scenes[sceneIndex];
                        var local = t - sceneFrom;
                        var (sceneText, sceneShapes) = show.Scene(current, card, tvProgram, local);
                        var set = stage!; // 試合の前の場面は影の試合を映す（card が無ければここへ来ない）
                        set.StepStage(1f / fps, current.Stage);
                        BoxingRenderer.Fill(set, showTargetGhosts: false, instances, lines);
                        var (vp, eye) = current.Backdrop switch
                        {
                            ShowBackdrop.CageOrbit => CageOrbitCamera(set, local),
                            ShowBackdrop.RedLow => titleDirector!.Ringside(set, set.Player, local),
                            ShowBackdrop.BlueLow => titleDirector!.Ringside(set, set.Cpu, local),
                            _ => WideCameraAt(set, t),
                        };
                        if (audioOn && current.StingAt is { } sting && local >= sting && stung.Add(current.Id) && BellSound.Synthesize(_org.Bell, RoundBell.Start) is { } horn)
                        {
                            Mix(audio, horn, t, 1f);
                        }

                        var faceOff = current.Backdrop == ShowBackdrop.FaceOff;
                        Emit(vp, eye, sceneText, sceneShapes, withFace: faceOff, faceOverride: faceOff ? faceOffCam : null, scene: set);
                    }

                    // 試合の前の場面は終わり。影の試合は捨てる（メモリを返す）。
                    stage?.Dispose();
                    stage = null;

                    // 試合。
                    // 1 コマで進める試合の時間（速さ / fps）を、MaxStepDt 以下の等しい歩に分ける（30 fps なら 0.75 倍で 1/80 s × 2 歩）。
                    var frameDt = speed / fps;
                    var stepsPerFrame = Math.Max(1, (int)MathF.Ceiling((frameDt / MaxStepDt) - 1e-3f));
                    var stepDt = frameDt / stepsPerFrame;
                    // テレビ中継の演出: カメラの切り替え・休みのカット割り・リプレイ（同じ試合をもう一度回した影の試合）。
                    var director = new TvDirector(width, height, fps, stepDt, redRing, blueRing, GearName(redWeapon), GearName(blueWeapon));
                    BoxingGame? replayGame = null;
                    var replayDone = 0; // 影の試合が進んだ歩の数
                    TvHighlight? replaying = null;
                    var replayFrames = 0; // いまのリプレイで映したコマの数（1 歩を TvDirector.ReplayFramesPerStep コマ映す）
                    var replayDeviation = 0f; // 影の試合と本番の胸の位置の差の最大 [m]（決定的なら 0）
                    var mainTrack = new List<(Vector3 Red, Vector3 Blue)>();
                    var breakDoing = new Dictionary<Fighter, string?>(); // 休みの動作の、いま中継に伝えてある名前（選手ごと）
                    IReadOnlyList<TvSegment>? breakPlan = null;
                    var breakStartAt = 0f;
                    var lastShot = (TvShot.Main, (Fighter?)null);
                    var shotStartAt = 0f;
                    var replayBefore = (int)(TvDirector.ReplayBefore / stepDt);
                    var replayAfter = (int)(TvDirector.ReplayAfter / stepDt);
                    void StepReplay()
                    {
                        replayGame!.Step(default, stepDt);
                        var (r, b) = mainTrack[replayDone];
                        replayDeviation = MathF.Max(replayDeviation, MathF.Max(Vector3.Distance(r, replayGame.Player.ChestPosition), Vector3.Distance(b, replayGame.Cpu.ChestPosition)));
                        replayDone++;
                    }

                    void EnsureReplay()
                    {
                        if (replayGame is null)
                        {
                            var replayCorners = Staged(WithCharacters(Corners(red, blue, seed, redWear, blueWear, redWeapon, blueWeapon, s => blue.Create(s), s => red.Create(s), referee), redCharacter, blueCharacter));
                            replayGame = new BoxingGame(Tuning, seed: seed, corners: replayCorners, rules: _rules, mood: _org.ArenaMood);
                            replayGame.StageSupersample = StageSupersample;
                            Dress(replayGame, Attire, _org, AllCloth);
                            setup?.Invoke(replayGame);
                        }
                    }

                    // カット割り（休み・試合の始め・終わり）を、中継の出来事（台本の資料）にする。始まりの映像の時刻 from からの秒。
                    void NoteCuts(IReadOnlyList<TvSegment> plan, float from)
                    {
                        foreach (var segment in plan)
                        {
                            var who = segment.Red ? redRing : blueRing;
                            var what = segment.Shot switch
                            {
                                TvShot.Replay => $"リプレイ（第{segment.Highlight!.Round}ラウンド、スロー）: {segment.Highlight.Text}",
                                TvShot.Corner => $"リングの中のカメラ: {who} のコーナー",
                                TvShot.Ringside => $"リング脇のカメラマン: {who} を低い所から",
                                TvShot.Ceiling => $"天井のカメラ: {who} を真上から",
                                TvShot.Wound when segment.Wound!.Healing => $"手持ちカメラが {who} の{segment.Wound.Name}の傷にズームで寄る（アップ。治りかけ: 休みの間に削れた所が戻っていく）",
                                TvShot.Wound => $"手持ちカメラが {who} の{segment.Wound!.Name}の傷にズームで寄る（アップ）",
                                TvShot.Handheld => $"リングの中のカメラマンの手持ち: {who} を斜め前から（胸から上）",
                                TvShot.Wide => "リング全体のカメラ（高い所から、リングの 2 人を引きで）",
                                _ => "中継カメラ",
                            };
                            var type = segment.Shot switch { TvShot.Replay => "replay", TvShot.Wound => "wound_cam", _ => "cut" };
                            broadcast?.Note(from + segment.Start, type, segment.Shot == TvShot.Wound ? who : "", what);
                        }
                    }

                    var time = 0f;
                    float? endAt = null;
                    for (var step = 0; time < seconds && (endAt is null || time < endAt); step++)
                    {
                        if (intentScript is not null)
                        {
                            if (intentRound != game.Round)
                            {
                                intent = intentControl();
                                intentRound = game.Round;
                            }

                            (intentKeys, var command) = intent!.Read(intentScript.At(time), game.PlayerSense, stepDt);
                            var input = new BoxingInput(command);
                            recording!.Step(game, input, stepDt);
                        }
                        else
                        {
                            game.Step(default, stepDt);
                        }
                        time += stepDt;
                        var at = TitleSeconds + (time / speed); // 映像の時刻（音を置く所）
                        broadcast?.Observe(game, at, step);
                        excitement.Observe(game, time, stepDt);
                        if (testHud is not null)
                        {
                            testLedger.Observe(game, time);
                        }
                        weaponMoments.Observe(game, time, stepDt);
                        director.Observe(game, step);
                        if (redHitsByRound.Count > 0)
                        {
                            // 当てた打撃の数（採点の札）。数えるのは今のラウンド（記録の hit・weapon_hit と同じ打撃: 閾値を設けず全部）。
                            foreach (var attacker in game.RecentHits.Where(h => game.BetweenFighters(h.Attacker, h.Victim)).Select(h => h.Attacker)
                                .Concat(game.WeaponHits.Where(h => game.BetweenFighters(h.Attacker, h.Victim)).Select(h => h.Attacker)))
                            {
                                (attacker == game.Player ? redHitsByRound : blueHitsByRound)[^1]++;
                            }
                        }
                        if (tv && game.EmoteScene is { } emoteScene)
                        {
                            // 動作（休み・試合の始め・終わりのエモート）が始まったら、中継の出来事にする（実況・解説が、選手がいま何をしているかを知る）。
                            // 型は場面が分かる名前: break_action（休み）・start_action（試合の始め）・end_action（試合の終わり）。
                            // リプレイを流している間は、選手の今の動作は画面に映らない: 知らせず、リプレイが明けてもまだ続いていればその時に知らせる
                            // （休みのリプレイの最中に「深呼吸をしている」と実況していた。2026-11-19、ユーザー: 実況が見ているものと視聴者の見ているものが違う）。
                            var replayOnScreen = breakPlan?.Any(s => s.Shot == TvShot.Replay && at - breakStartAt >= s.Start && at - breakStartAt < s.End) ?? false;
                            foreach (var (fighter, name) in new[] { (game.Player, redRing), (game.Cpu, blueRing) })
                            {
                                if (replayOnScreen)
                                {
                                    continue;
                                }

                                var doing = game.BreakSourceOf(fighter)?.CurrentName;
                                if (doing != breakDoing.GetValueOrDefault(fighter))
                                {
                                    breakDoing[fighter] = doing;
                                    if (doing is not null)
                                    {
                                        var (type, when) = emoteScene switch
                                        {
                                            MiniRing.Break.BreakScene.Start => ("start_action", "入場してゴングを待つ間に"),
                                            MiniRing.Break.BreakScene.End => ("end_action", game.EndMood(fighter) > 0f ? "勝利の後に" : game.EndMood(fighter) < 0f ? "敗れた後に" : "試合の後に"),
                                            _ => ("break_action", "休みの間に"),
                                        };
                                        broadcast?.Note(at, type, name, $"{name}が{when}{BreakActionWords(doing)}");
                                    }
                                }
                            }
                        }
                        mainTrack.Add((game.Player.ChestPosition, game.Cpu.ChestPosition));
                        // リプレイは同じ試合を回し直すので、ボット同士の試合だけ（操作の台本で動かす赤は回し直せない）。
                        if (tv && intentScript is null && game.EmoteScene == MiniRing.Break.BreakScene.Break && breakPlan is null)
                        {
                            // 休みに入った: そのラウンドの見どころを選び、カット割りを決める（先に映すのは多く打たれた側のコーナー）。
                            var highlights = director.Highlights(game.MatchRound, 2, replayDone); // 休みのリプレイは 1〜2 本（重い順。PlanBreak が休みの長さで絞る）
                            var redTook = game.ScoredAgainst(game.Player) - (blueRoundStart.Count > 0 ? blueRoundStart[^1] : 0f);
                            var blueTook = game.ScoredAgainst(game.Cpu) - (redRoundStart.Count > 0 ? redRoundStart[^1] : 0f);
                            breakStartAt = at;
                            breakPlan = director.PlanBreak(_rules!.BreakSeconds / speed, highlights, redTook >= blueTook, director.Wounds());
                            NoteCuts(breakPlan, at);

                            breakTallies = Tallies(redRoundStart, blueRoundStart, redHitsByRound, blueHitsByRound, game.ScoredAgainst(game.Cpu), game.ScoredAgainst(game.Player));
                            if (show.IntervalBoardSeconds > 0f)
                            {
                                broadcast?.Note(at, "board", "", show.IntervalNote(game, redRing, blueRing, bodies, breakTallies));
                            }
                        }
                        else if (tv && game.EmoteScene == MiniRing.Break.BreakScene.Start && breakPlan is null)
                        {
                            // 試合の始め（入場からゴングまで）: 引き → 赤 → 青 → 引き。決まった秒数の場面なので番組の予定に載せる。
                            breakStartAt = at;
                            breakPlan = TvDirector.PlanIntro(_rules!.IntroSeconds / speed);
                            broadcast?.Note(at, "intro_scene", "", $"試合の始め（約 {_rules.IntroSeconds / speed:0} 秒）: 両選手が入場して最初のゴングを待つ間にエモートをする。カットは引き → {redRing} → {blueRing} → 引き");
                            NoteCuts(breakPlan, at);
                        }
                        else if (game.EmoteScene is null)
                        {
                            breakPlan = null;
                        }

                        while (redRoundStart.Count < game.MatchRound)
                        {
                            redRoundStart.Add(game.ScoredAgainst(game.Cpu));
                            blueRoundStart.Add(game.ScoredAgainst(game.Player));
                            redHitsByRound.Add(0);
                            blueHitsByRound.Add(0);
                        }

                        if (tv && endAt is null && game.MatchOver)
                        {
                            finishRound = game.MatchRound;
                            finishRoundTime = game.RoundElapsed;
                            // テレビ中継: K.O. か最終ラウンドの判定で試合が終わる。少し余韻を撮って結果へ。
                            finish = game.Decision ?? game.Message;
                            koWinner = game.PlayerWins > game.CpuWins ? 1 : game.CpuWins > game.PlayerWins ? -1 : 0;
                            endAt = time + (game.EmoteScene == MiniRing.Break.BreakScene.End ? _rules!.EndSeconds : AftermathSeconds);
                            if (game.EmoteScene == MiniRing.Break.BreakScene.End)
                            {
                                // 決着の後（勝敗の画面の前）: 勝者のアップ → 敗者 → 引き。この間、立っている選手は終わりのエモートをする（倒れている敗者は倒れたまま）。
                                var winnerRed = koWinner > 0 ? true : koWinner < 0 ? false : (bool?)null;
                                var loser = koWinner > 0 ? game.Cpu : game.Player;
                                breakStartAt = at;
                                breakPlan = TvDirector.PlanEnd(_rules!.EndSeconds / speed, winnerRed, loser.State != FighterState.Standing);
                                var winnerName = winnerRed is null ? null : winnerRed.Value ? redRing : blueRing;
                                var loserName = winnerRed is null ? null : winnerRed.Value ? blueRing : redRing;
                                broadcast?.Note(at, "end_scene", "", winnerName is null
                                    ? $"決着の後（約 {_rules!.EndSeconds / speed:0} 秒）: 引き分け。{redRing}と{blueRing}がそれぞれエモートをする。カットは {redRing} → {blueRing} → 引き"
                                    : $"決着の後（約 {_rules!.EndSeconds / speed:0} 秒）: 勝者 {winnerName} のアップ → 敗者 {loserName}{(loser.State != FighterState.Standing ? "（倒れたまま）" : "")} → 引き。選手は終わりのエモートをする");
                                NoteCuts(breakPlan, at);
                            }
                        }

                        if (audioOn && BellSound.Synthesize(_org.Bell, game.RecentBell) is { } gong)
                        {
                            Mix(audio, gong, at, 1f);
                        }

                        foreach (var word in OfficialWhistle.Gather(game))
                        {
                            if (audioOn && OfficialWhistle.Synthesize(word) is { } whistle)
                            {
                                Mix(audio, whistle, at, 1f);
                            }

                            log.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"official at {time:0.00} s (video {at:0.00} s): {word}"));
                        }

                        var listener = SoundListener.Of(game, earRight);
                        foreach (var voice in audioOn ? impactAudio.Push(time, ImpactAudio.Gather(game.RecentHits, game.RecentContacts, game.RecentShatters, hitSounds, [.. game.WeaponHits, .. game.SelfWeaponHits]), breakStyle) : [])
                        {
                            if (voice.Cue.IsPrimary)
                            {
                                siteStem.Strike(voice.Cue.Weight);
                            }

                            // 部屋の響きのある会場: 打撃はそのまま鳴らして返りだけを背景へ、小さい当たり・破片は丸ごと背景へ。
                            var voiceAt = TitleSeconds + ((float)voice.OccurredAt / speed);
                            if (listener.Room is null || voice.Cue.IsPrimary)
                            {
                                Mix(audio, voice.Pcm, voiceAt, 1f);
                            }

                            if (listener.Room is not null)
                            {
                                var place = listener.Place(voice.Cue.Position);
                                siteStem.Add(voice.Cue.IsPrimary ? SceneAcoustics.Answer(voice.Pcm, place)! : SceneAcoustics.Render(voice.Pcm, place, 1f), voiceAt);
                            }


                            audioTimeline.Add(voice, TitleSeconds + voice.OccurredAt / speed, frame / (double)fps);
                        }

                        foreach (var sever in audioOn ? game.RecentSevers : [])
                        {
                            Mix(audio, SeverSound.Synthesize(sever.Strength, step), at, 1f);
                        }

                        foreach (var pcm in audioOn ? plasmaAudio.Step(game, stepDt, step) : [])
                        {
                            Mix(audio, pcm, at, 1f);
                        }

                        foreach (var cue in audioOn ? siteAudio.Gather(game, stepDt, earRight) : [])
                        {
                            siteStem.Add(cue.Render(), at);
                            log.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                                $"site sound at {time:0.00} s (video {at:0.00} s): {cue.Sound.Kind} {MiniRing.Voxels.BoxerAnatomy.Palette[cue.Sound.Material].Name} {cue.Sound.Mass:0.0} kg {cue.Sound.Energy:0} J loudness {cue.Loudness:0.00} heard {cue.Heard:0.00} at {cue.Place?.Distance ?? 0f:0.0} m pan {cue.Place?.Pan ?? 0f:0.00}"));
                        }

                        foreach (var cue in audioOn ? GunAudio.Gather(game) : [])
                        {
                            Mix(audio, cue.Synthesize(step), at, 1f);
                        }

                        // 骨が折れた（肉でぶら下がる）: 画面に出し、記録に残す（どの打撃で・どこが折れたか、動画のどこを見ればよいか）。
                        foreach (var broken in game.BrokenBones)
                        {
                            flashes.Add(("BROKEN!", Gold, time + (1.2f * speed)));
                            log.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                                $"bone broken at {time:0.0} s (video {at:0.0} s): {(broken.Victim == game.Player ? "red" : "blue")} {broken.Part}"));
                        }

                        // ライトセーバーの刃どうしが触れ合った（新しく触れた瞬間だけ）: 動画のどこを見ればよいか。
                        foreach (var clash in game.PlasmaClashes)
                        {
                            if (clash.Fresh)
                            {
                                log.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                                    $"plasma clash at {time:0.00} s (video {at:0.0} s): approach {clash.ApproachSpeed:0.0} m/s"));
                            }
                        }

                        if (untilKo && endAt is null && game.RoundOver)
                        {
                            // ラウンドが終わった理由（K.O. の種類と勝者）。ゲームは RoundResetDelay の後に次のラウンドを始めるので、その前に止める。
                            finish = game.Message;
                            koWinner = game.PlayerWins > game.CpuWins ? 1 : -1;
                            endAt = time + AftermathSeconds;
                            flashes.Add(("K.O.", Gold, endAt.Value));
                            testLedger.Note(time, koWinner > 0, "K.O.");
                        }

                        if (!tv && endAt is null && game.IpponResult is { } ippon)
                        {
                            // 一本勝負（--rules ippon）: 一本・相打ち・時間切れで試合が終わる。余韻を撮って結果へ。
                            finish = game.Decision;
                            koWinner = game.PlayerWins > game.CpuWins ? 1 : game.CpuWins > game.PlayerWins ? -1 : 0;
                            endAt = time + AftermathSeconds;
                            flashes.Add((ippon, Gold, endAt.Value));
                        }

                        if (audioOn && VoxelBreakSound.Landings(game.RecentLandings, step, breakStyle) is { } landingPcm && impactAudio.LimitBackground(time, landingPcm) is { } landed)
                        {
                            if (listener.Room is null)
                            {
                                Mix(audio, landed, at, 1f);
                            }
                            else
                            {
                                siteStem.Add(SceneAcoustics.Render(landed, listener.Place(game.RecentLandings[0].Position), 1f), at);
                            }
                        }

                        siteStem.Advance(at, stepDt / speed);

                        foreach (var swing in audioOn ? game.RecentSwings : [])
                        {
                            if (SwingSound.Synthesize(swing.Speed, step) is { } whoosh)
                            {
                                Mix(audio, whoosh, at, 1f);
                            }
                        }

                        foreach (var shatter in game.RecentShatters)
                        {
                            if (shatter.Fatal)
                            {
                                if (audioOn)
                                {
                                    Mix(audio, VoxelBreakSound.Fatal(seed: 7, breakStyle), at, 1f);
                                }

                                flashes.Add(("FATAL", Gold, time + (1.2f * speed))); // 表示の長さは映像の秒で
                            }
                        }

                        afterStep?.Invoke(time);
                        foreach (var hit in game.RecentHits.Where(h => game.BetweenFighters(h.Attacker, h.Victim)))
                        {
                            var redHit = hit.Attacker == game.Player;
                            if (redHit)
                            {
                                redDamage += hit.Damage;
                            }
                            else
                            {
                                blueDamage += hit.Damage;
                            }

                            if (hit.Damage >= BigHitDamage)
                            {
                                flashes.Add(($"{HitZones.Label(hit.Zone)}  {hit.Damage:0}", redHit ? Red : game.SecondTint(Blue), time + 0.7f));
                            }
                        }

                        UpdateCaption(redCaption, redBots, redCombos, time);
                        UpdateCaption(blueCaption, blueBots, blueCombos, time);
                        static string? LastMove(string? combo) => combo?.Split("  ")[^1];
                        telemetry?.Observe(game, time, at, (LastMove(redCaption.Combo), redCaption.Defense), (LastMove(blueCaption.Combo), blueCaption.Defense));
                        if (broadcast is not null)
                        {
                            // 技・守りの名前（ボットの頭の中から）を、実況の資料に足す。
                            foreach (var (caption, ring) in new[] { (redCaption, redRing), (blueCaption, blueRing) })
                            {
                                if (caption.ComboTime == time && caption.Combo is { } combo)
                                {
                                    broadcast.Note(at, "technique", ring, $"{ring}の狙い: {combo.Split("  ")[^1]}");
                                }

                                if (caption.DefenseTime == time && caption.Defense is { } defense && defense != caption.LastNotedDefense)
                                {
                                    broadcast.Note(at, "defense", ring, $"{ring}が{defense}でかわす");
                                }

                                caption.LastNotedDefense = caption.DefenseTime == time ? caption.Defense : null;
                            }
                        }
                        flashes.RemoveAll(f => f.Until < time);
                        if (step % stepsPerFrame != 0)
                        {
                            continue;
                        }

                        // カメラを決める: 休みはカット割りどおり、ラウンド中・決着の後はダウンで天井とリング脇を交互に。
                        var shot = TvShot.Main;
                        Fighter? subject = null;
                        TvSegment? cut = null;
                        var breakAt = at - breakStartAt;
                        // ダウンの経過はいつも見ておく（休みの間に忘れさせる。休みの後に古い時計で切り替えない）。
                        var live = tv ? director.Live(game, at) : (TvShot.Main, (Fighter?)null);
                        if (tv && breakPlan is not null)
                        {
                            cut = breakPlan.FirstOrDefault(s => breakAt >= s.Start && breakAt < s.End);
                            if (cut.Value.End <= cut.Value.Start)
                            {
                                cut = breakPlan[^1];
                            }

                            shot = cut.Value.Shot;
                            subject = cut.Value.Red ? game.Player : game.Cpu;
                        }
                        else if (tv)
                        {
                            (shot, subject) = live;
                        }

                        if ((shot, subject) != lastShot)
                        {
                            lastShot = (shot, subject);
                            shotStartAt = at;
                            if (shot is TvShot.Ceiling or TvShot.Ringside)
                            {
                                broadcast?.Note(at, "camera", subject == game.Player ? redRing : blueRing,
                                    shot == TvShot.Ceiling ? (game.InBreak ? "天井のカメラ（コーナーの選手を真上から）" : "天井のカメラ（倒れた選手を真上から）")
                                    : game.InBreak ? "リング脇のカメラマン（コーナーの選手を低い所から）" : "リング脇のカメラマン（床の高さから）");
                            }
                        }

                        var shotTime = at - shotStartAt;
                        // リプレイへ入る・出るときのワイプ（境目の前後 0.25 秒）。
                        var wipe = new List<UiShapeDraw>();
                        if (breakPlan is not null)
                        {
                            foreach (var s in breakPlan.Where(s => s.Shot == TvShot.Replay))
                            {
                                foreach (var edge in new[] { s.Start, s.End })
                                {
                                    if (MathF.Abs(breakAt - edge) < 0.25f)
                                    {
                                        wipe.AddRange(show.Wipe((breakAt - edge + 0.25f) / 0.5f));
                                    }
                                }
                            }
                        }

                        if (shot == TvShot.Replay && cut?.Highlight is { } highlight)
                        {
                            // リプレイ: 影の試合（同じ種・同じ歩）を場面の少し前まで描かずに進め、そこから 1 歩 1 コマで描く（スロー）。
                            EnsureReplay();
                            var first = highlight.Step - replayBefore;
                            var last = highlight.Step + replayAfter;
                            if (replaying != highlight)
                            {
                                replaying = highlight;
                                replayFrames = 0;
                                while (replayDone < first + 1)
                                {
                                    StepReplay();
                                }
                            }
                            else if (++replayFrames % TvDirector.ReplayFramesPerStep == 0 && replayDone < last + 1 && replayDone < mainTrack.Count)
                            {
                                StepReplay();
                            }

                            BoxingRenderer.Fill(replayGame!, showTargetGhosts: false, instances, lines);
                            var (rvp, reye) = director.Replay(replayGame!, highlight, Math.Clamp(replayFrames / (float)((last - first) * TvDirector.ReplayFramesPerStep), 0f, 1f));
                            var (replayText, replayShapes) = show.ReplayOverlay(highlight.Round, TvLocale.ReplayCaption(highlight.Text), at);
                            Emit(rvp, reye, replayText, [.. replayShapes, .. wipe], scene: replayGame);
                            continue;
                        }

                        BoxingRenderer.Fill(game, showTargetGhosts: false, instances, lines);
                        if (intent is not null)
                        {
                            var keys = intentKeys;
                            redCaption.Defense = $"KEYS ({keys.Direction.X:0.#},{keys.Direction.Y:0.#}) {(keys.Light ? "J" : "")} {(keys.Heavy ? "K" : "")} {(keys.Evade ? "SPACE" : "")}  {intent.Caption()}";
                            redCaption.DefenseTime = time;
                        }

                        var (vp, eye) = shot switch
                        {
                            TvShot.Ceiling => director.Ceiling(game, subject!, shotTime),
                            TvShot.Ringside => director.Ringside(game, subject!, shotTime),
                            TvShot.Corner => director.Corner(game, subject!, shotTime, at),
                            TvShot.Wound => director.Wound(game, subject!, cut!.Value.Wound!, shotTime, at),
                            TvShot.Handheld => director.Handheld(game, subject!, shotTime, at),
                            TvShot.Wide => director.Wide(game, shotTime),
                            _ => CameraAt(game, (TitleSeconds * 0.15f) + (time / speed * 0.15f), frame),
                        };
                        var overlay = MatchOverlay(redRing, blueRing, redCaption, blueCaption, flashes, redDamage, blueDamage, time, untilKo || tv ? null : seconds, game, vp);
                        IEnumerable<UiShapeDraw> hudShapes = tv ? TvHud.Shapes(game, screen) : StaminaBars(game);
                        if (testHud is not null)
                        {
                            // テストの動画: 上の名前・ダメージ・時計・スタミナの代わりに、選手の札・時計・出来事・当たりの印（重い一撃の字は出来事の帯へ）。
                            var (roundLabel, clock) = ClockOf(game, time, untilKo ? null : seconds);
                            var (testText, testShapes) = testHud.Match(game, testLedger, redRing, blueRing, GearName(redWeapon), GearName(blueWeapon), time, roundLabel, clock, vp);
                            overlay.InsertRange(0, testText);
                            overlay.Add(ShotLabel.Draw(_shot, height));
                            hudShapes = [.. testShapes, ShotLabel.Backing(_shot, height)];
                        }
                        else if (!tv && _faceCam is not null)
                        {
                            // 練習試合: WVC の中継と同じ配置（顔の窓は左下・右下、窓の下に名札とスタミナ、窓の内側に酸素の体の図）。
                            var (cornerText, cornerShapes) = practiceGraphics.MatchHud(game, _faceCam.Panel(screen, FaceSide.Left), _faceCam.Panel(screen, FaceSide.Right), redRing, blueRing, practiceClock: time);
                            overlay.InsertRange(0, cornerText);
                            hudShapes = cornerShapes;
                        }
                        else if (tv && _faceCam is not null)
                        {
                            // 顔の窓を左下・右下に: 上の得点表の代わりに、時計と、窓の下の名札・スタミナ。
                            var (cornerText, cornerShapes) = show.MatchHud(game, _faceCam.Panel(screen, FaceSide.Left), _faceCam.Panel(screen, FaceSide.Right), redRing, blueRing, bodies);
                            overlay.InsertRange(0, cornerText);
                            hudShapes = cornerShapes;
                        }

                        if (tv && show.IntervalBoardSeconds > 0f && game.InBreak && breakPlan is not null)
                        {
                            // 休みの看板（番組の型にあれば。休みの最初だけ出る）。
                            var board = show.Interval(game, redRing, blueRing, bodies, breakAt, breakTallies);
                            overlay.AddRange(board.Text);
                            hudShapes = [.. hudShapes, .. board.Shapes];
                        }

                        if (Bare)
                        {
                            Emit(vp, eye, [], [], withFace: false); // 見る AI 向け: 字も帯も描かない（tools/vlm）
                        }
                        else
                        {
                            Emit(vp, eye, overlay, [.. Bars(), .. hudShapes, .. DownCountHud.Shapes(game, vp, screen), .. wipe], withFace: true);
                        }

                        if (frame % (fps * 5) == 0)
                        {
                            log.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  {time:0}s / {seconds:0}s ({watch.Elapsed.TotalSeconds:0}s elapsed)"));
                        }
                    }

                    // K.O. で決着したら、結果の前に決着の瞬間をリプレイで（最終ラウンドで一番重い場面。K.O. の一撃に上乗せしてある）。
                    if (tv && intentScript is null && game.Decision is null && finish is not null && director.Finale(0) is { } finale)
                    {
                        var first = finale.Step - replayBefore;
                        if (first + 1 < replayDone)
                        {
                            // 休みのリプレイで影の試合がもう通り過ぎていた（倒した一撃をすでに休みで流した）: 影の試合を初めから回し直す。
                            replayGame?.Dispose();
                            replayGame = null;
                            replayDone = 0;
                        }

                        EnsureReplay();
                        var last = Math.Min(finale.Step + replayAfter, mainTrack.Count - 1);
                        while (replayDone < first + 1)
                        {
                            StepReplay();
                        }

                        var startAt = frame / (float)fps;
                        var length = (((last - first) * TvDirector.ReplayFramesPerStep) + TvDirector.ReplayFramesPerStep - 1) / (float)fps; // 最後のコマの時刻（コマの数 − 1。抜けのワイプが最後のコマで真ん中に来る）
                        var finaleFrames = 0;
                        broadcast?.Note(startAt, "replay", "", $"決着のリプレイ（スロー）: {finale.Text}");
                        while (true)
                        {
                            var rel = (frame / (float)fps) - startAt;
                            var wipe = rel < 0.25f ? show.Wipe(0.5f + (rel / 0.5f)) : rel > length - 0.25f ? show.Wipe((rel - length + 0.25f) / 0.5f) : [];
                            BoxingRenderer.Fill(replayGame!, showTargetGhosts: false, instances, lines);
                            var (rvp, reye) = director.Replay(replayGame!, finale, Math.Clamp(finaleFrames / (float)((last - first) * TvDirector.ReplayFramesPerStep), 0f, 1f));
                            var (replayText, replayShapes) = show.ReplayOverlay(finale.Round, TvLocale.ReplayCaption(finale.Text), frame / (float)fps);
                            Emit(rvp, reye, replayText, [.. replayShapes, .. wipe], scene: replayGame);
                            if (++finaleFrames % TvDirector.ReplayFramesPerStep != 0)
                            {
                                continue;
                            }

                            if (replayDone >= last + 1)
                            {
                                break;
                            }

                            StepReplay();
                        }
                    }

                    if (replayGame is not null)
                    {
                        log.WriteLine(string.Create(CultureInfo.InvariantCulture, $"replay: {replayDone} steps re-run, max chest deviation from the live match {replayDeviation * 1000f:0.000} mm"));
                        replayGame.Dispose();
                    }

                    // 結果。台本の資料に、勝敗の画面が始まる時刻と動画の終わりを書く。
                    broadcast?.Note(frame / (float)fps, "result", "", $"勝敗の画面（{ResultSeconds:0} 秒）");
                    broadcast?.Note((frame / (float)fps) + ResultSeconds, "end", "", "動画の終わり");
                    var winner = koWinner ?? (MathF.Abs(redDamage - blueDamage) <= MathF.Max(1f, 0.05f * (redDamage + blueDamage) / 2f) ? 0 : MathF.Sign(redDamage - blueDamage));
                    if (broadcast is not null && card is not null)
                    {
                        var outcome = new TvResult(winner, finish, finishRound, finishRoundTime, [], []) { Score = TvResult.ScoreOf(game) };
                        // 勝ち上がりを決める道具が読む。lead は引き分けのときに勝ち上がる側（与えたダメージの多い側）。
                        var outcomeFields = new Dictionary<string, object>
                        {
                            ["winner"] = winner > 0 ? "red" : winner < 0 ? "blue" : "draw",
                            ["lead"] = redDamage >= blueDamage ? "red" : "blue",
                            ["method"] = outcome.Method,
                            ["cause"] = outcome.Cause,
                            ["round"] = finishRound,
                            ["roundTime"] = MathF.Round(finishRoundTime, 1),
                        };
                        if (outcome.Score is { } score)
                        {
                            outcomeFields["score"] = score.ToString();
                        }

                        if (outcome.DeathPhrase.Length > 0)
                        {
                            outcomeFields["deathPhrase"] = outcome.DeathPhrase; // 死で決着した試合の言葉（プログラムの表の済んだ試合の行が使う）
                        }

                        broadcast.Outcome = outcomeFields;
                    }
                    BoxingRenderer.Fill(game, showTargetGhosts: false, instances, lines);
                    // テストの動画の結果: 勝敗は判定と同じ量（与えたダメージ = 相手の体の TotalDamage。拳・蹴り・武器のすべて）で決め、終わりのチェックサムを出す。
                    var testResult = testHud is null ? default : TestResult(game, testLedger, redRing, blueRing, koWinner);
                    log.WriteLine(string.Create(CultureInfo.InvariantCulture, $"final checksum {game.StateChecksum():x16} at {time:0.000} s"));

                    for (var t = 0f; t < ResultSeconds; t += 1f / fps)
                    {
                        var (vp, eye) = CameraAt(game, ((TitleSeconds + (time / speed)) * 0.15f) + (t * 0.15f), frame);
                        if (card is not null)
                        {
                            var result = new TvResult(winner, finish, finishRound, finishRoundTime,
                                RoundScores(redRoundStart, game.ScoredAgainst(game.Cpu)), RoundScores(blueRoundStart, game.ScoredAgainst(game.Player))) { Score = TvResult.ScoreOf(game) };
                            var (resultText, resultShapes) = show.Result(card, result, t, game, bodies);
                            Emit(vp, eye, resultText, resultShapes);
                        }
                        else if (testHud is not null)
                        {
                            var (resultText, resultShapes) = testHud.Result(testResult.Winner, finish, time, testResult.Red, testResult.Blue, testResult.Checksum, seed, MathF.Min(1f, t / 0.4f));
                            Emit(vp, eye, [.. resultText, ShotLabel.Draw(_shot, height)], [.. resultShapes, ShotLabel.Backing(_shot, height)]);
                        }
                        else
                        {
                            Emit(vp, eye, Result(redRing, blueRing, redDamage, blueDamage, winner, MathF.Min(1f, t / 0.6f), finish), Dim(0.6f * MathF.Min(1f, t / 0.6f)));
                        }
                    }

                    if (liveOutput is not null)
                    {
                        // 生配信の終わり: 残りの音（保留の打撃・反応）を混ぜ、動画の長さまで書き切る。
                        foreach (var voice in impactAudio.Flush(breakStyle))
                        {
                            Mix(audio, voice.Pcm, TitleSeconds + ((float)voice.OccurredAt / speed), 1f);
                        }

                        cuesMixed = broadcast?.MixCues(audio, HitSound.SampleRate, cuesMixed) ?? cuesMixed;
                        liveOutput.Finish(audio, liveMixer!);
                        if (Environment.GetEnvironmentVariable("LIVE_TIMING") == "1")
                        {
                            var total = watch.Elapsed.TotalSeconds;
                            var toSeconds = 1.0 / Stopwatch.Frequency;
                            log.WriteLine(string.Create(CultureInfo.InvariantCulture,
                                $"live timing: total {total:0.0}s = render {renderTicks * toSeconds:0.0}s + write(frame hand-off) {writeTicks * toSeconds:0.0}s [encoder stdin blocked {liveOutput.SendSeconds:0.0}s] + physics/other {total - ((renderTicks + writeTicks) * toSeconds):0.0}s"));
                        }
                    }
                    else if (ffmpeg is not null)
                    {
                        stdin!.Close();
                        ffmpeg.WaitForExit();
                        if (ffmpeg.ExitCode != 0)
                        {
                            throw new IOException($"ffmpeg (video) failed with exit code {ffmpeg.ExitCode}.");
                        }
                    }
                }
                catch
                {
                    if (ffmpeg is not null && !ffmpeg.HasExited)
                    {
                        ffmpeg.Kill();
                        ffmpeg.WaitForExit();
                    }

                    throw;
                }
            }

            excitement.Finish();
            weaponMoments.Finish();
            File.WriteAllText(Path.ChangeExtension(outPath, ".highlights.txt"), HighlightsText(excitement, TitleSeconds, speed));
            if (weaponMoments.Events.Count > 0)
            {
                File.WriteAllText(Path.ChangeExtension(outPath, ".weapon.txt"), EventsText(weaponMoments.Events, TitleSeconds, speed));
            }

            if (_off || live is not null)
            {
                // 下回しと生配信は、ファイル（wav・mp4）を書かない。出来事の記録だけ書く（下回しと本番の events.json が同じことを比べられるように）。
                broadcast?.WriteEvents(Path.ChangeExtension(outPath, ".events.json"));
                telemetry?.Write(Path.ChangeExtension(outPath, ".telemetry.json"));
            }
            else
            {
                foreach (var voice in impactAudio.Flush(breakStyle))
                {
                    Mix(audio, voice.Pcm, TitleSeconds + ((float)voice.OccurredAt / speed), 1f);
                }

                if (broadcast is not null)
                {
                    broadcast.MixInto(audio, HitSound.SampleRate, seed);
                    broadcast.WriteEvents(Path.ChangeExtension(outPath, ".events.json"));
                    telemetry?.Write(Path.ChangeExtension(outPath, ".telemetry.json"));
                }

                siteStem.Finish();
                WriteWav(wavPath, audio, (float)frame / fps, siteStem.Side);
                if (siteStem.Side is not null && Environment.GetEnvironmentVariable("SITE_STEM") == "1")
                {
                    WriteWav(Path.ChangeExtension(outPath, ".site.wav"), siteStem.Middle, (float)frame / fps, siteStem.Side); // 背景だけの音（釣り合いを測る）
                }

                audioTimeline.Write(outPath);
                Run("ffmpeg", $"-y -loglevel error -i \"{videoPath}\" -i \"{wavPath}\" -c:v copy -c:a aac -b:a 160k -shortest \"{outPath}\"");
            }
        }
        finally
        {
            stage?.Dispose(); // 試合の前の場面の途中で例外になっても、影の試合の物理のワールドを返す
            File.Delete(videoPath);
            File.Delete(wavPath);
        }

        var mode = _off ? " [events only, not rendered]" : live is not null ? " [live]" : "";
        log.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{outPath}{mode}: {frame} frames ({(float)frame / fps:0.0}s) in {watch.Elapsed.TotalSeconds:0}s"));
    }

    /// <summary>
    /// 動画の試合の両コーナー。<paramref name="redControl"/> が null なら赤は外の入力（意図操作の台本）で動かす。
    /// 組み立ては <see cref="MiniRing.Characters.CharacterBout.Corners"/> の 1 か所（ファイターキット <c>vgv-fighter</c> と同じ）。
    /// </summary>
    internal static BoxingCorners Corners(Contender red, Contender blue, int seed, MiniRing.Weapons.HandWear redWear, MiniRing.Weapons.HandWear blueWear,
        MiniRing.Weapons.WeaponKind? redWeapon, MiniRing.Weapons.WeaponKind? blueWeapon, ControlFactory blueControl, ControlFactory? redControl, bool referee = true)
        => MiniRing.Characters.CharacterBout.Corners(red, blue, seed, redWear, blueWear, redWeapon, blueWeapon, blueControl, redControl, referee);

    /// <summary>名簿のキャラクターの体格・顔・表示名（<see cref="MiniRing.Characters.CharacterBout.WithCharacters"/>）。</summary>
    internal static BoxingCorners WithCharacters(BoxingCorners corners, MiniRing.Characters.FighterCharacter? red, MiniRing.Characters.FighterCharacter? blue)
        => MiniRing.Characters.CharacterBout.WithCharacters(corners, red, blue);

    /// <summary>紹介の板の中身を 1 行に（台本の資料）。</summary>
    private static string Profile(TvCorner corner) => $"{corner.Name}（{(corner.FullName.Length > 0 ? corner.FullName + "・" : "")}{corner.Discipline}・{corner.Detail}）";

    /// <summary>休みの動作の中継の言葉（<see cref="MiniRing.Break.BreakBook"/> の名前から）。</summary>
    private static string BreakActionWords(string name) => name switch
    {
        MiniRing.Break.BreakBook.DeepBreath => "深呼吸をしている",
        MiniRing.Break.BreakBook.Drink => "ボトルの水を飲んでいる",
        MiniRing.Break.BreakBook.Wipe => "タオルで顔と首の汗を拭いている",
        MiniRing.Break.BreakBook.Phone => "スマホの画面を見ている",
        MiniRing.Break.BreakBook.Call => "スマホを耳に当てて電話をしている",
        MiniRing.Break.BreakBook.ShoulderRoll => "肩を回している",
        MiniRing.Break.BreakBook.NeckRoll => "首を回している",
        MiniRing.Break.BreakBook.SlapFace => "グローブで自分の顔を叩いて気合を入れている",
        MiniRing.Break.BreakBook.Ropes => "コーナーのロープに腕を掛けてもたれている",
        MiniRing.Break.BreakBook.Glare => "相手のコーナーをにらんでいる",
        MiniRing.Break.BreakBook.ShakeArms => "腕をぶらぶらと振ってほぐしている",
        MiniRing.Break.BreakEmotes.Wave => "観客に手を振っている",
        MiniRing.Break.BreakEmotes.WaveTwo => "両手を大きく振って観客に応えている",
        MiniRing.Break.BreakEmotes.RaiseArms => "両手を高く挙げて観客に応えている",
        MiniRing.Break.BreakEmotes.FistPump => "拳を高く突き上げている",
        MiniRing.Break.BreakEmotes.BlowKiss => "観客席へ投げキスをしている",
        MiniRing.Break.BreakEmotes.PointCrowd => "観客席を順に指さしている",
        MiniRing.Break.BreakEmotes.Bow => "観客と相手に向かって深くお辞儀をしている",
        MiniRing.Break.BreakEmotes.ChestBeat => "拳で自分の胸を叩いている",
        MiniRing.Break.BreakEmotes.HypeCrowd => "耳に手を当てて歓声をあおっている",
        MiniRing.Break.BreakEmotes.GutsPose => "拳を引きつけてガッツポーズをしている",
        MiniRing.Break.BreakEmotes.RopePerch => "ロープに腕を掛けて体を預けている",
        MiniRing.Break.BreakEmotes.Roar => "両腕を広げて雄叫びをあげている",
        MiniRing.Break.BreakEmotes.Flex => "腕を曲げて力こぶを見せている",
        MiniRing.Break.BreakEmotes.PointUp => "片腕を天へ突き上げて指さしている",
        MiniRing.Break.BreakEmotes.LookCrowd => "客席をゆっくり見渡している",
        MiniRing.Break.BreakEmotes.ShadowBox => "シャドーボクシングをしている",
        MiniRing.Break.BreakEmotes.Bounce => "膝を使って軽く弾んでいる",
        MiniRing.Break.BreakEmotes.NeckCrack => "首を左右に倒してほぐしている",
        MiniRing.Break.BreakEmotes.GloveClap => "グローブを打ち合わせている",
        MiniRing.Break.BreakEmotes.MouthGuard => "マウスピースを口に入れている",
        MiniRing.Break.BreakEmotes.StretchArms => "両腕を頭の上へ伸ばして背伸びをしている",
        MiniRing.Break.BreakEmotes.SideStretch => "片腕を頭の上へ伸ばして体の側面を伸ばしている",
        MiniRing.Break.BreakEmotes.ForwardBend => "腰から体を折って前屈をしている",
        MiniRing.Break.BreakEmotes.FixGloves => "グローブを締め直している",
        MiniRing.Break.BreakEmotes.WipeNose => "グローブの甲で鼻をこすっている",
        MiniRing.Break.BreakEmotes.Yawn => "大きなあくびをしている",
        MiniRing.Break.BreakEmotes.Dance => "体を揺らして踊っている",
        MiniRing.Break.BreakEmotes.Selfie => "スマホで自撮りをしている",
        MiniRing.Break.BreakEmotes.Mirror => "スマホのカメラで自分の顔を確かめている",
        MiniRing.Break.BreakEmotes.Prayer => "両手を合わせて祈っている",
        MiniRing.Break.BreakEmotes.CrossSelf => "胸の前で十字を切っている",
        MiniRing.Break.BreakEmotes.Salute => "額の横に手を当てて敬礼をしている",
        MiniRing.Break.BreakEmotes.Applause => "拍手をしている",
        MiniRing.Break.BreakEmotes.Handshake => "相手の方へ歩いて手を差し出している",
        MiniRing.Break.BreakEmotes.LookSky => "天を仰いでいる",
        MiniRing.Break.BreakEmotes.HeadInHands => "頭を抱えてうなだれている",
        MiniRing.Break.BreakEmotes.HandsOnKnees => "膝に手をついて息をついている",
        MiniRing.Break.BreakEmotes.SitDown => "腰を落として座り込もうとしている",
        MiniRing.Break.BreakEmotes.WipeTears => "グローブで目元をぬぐっている",
        MiniRing.Break.BreakEmotes.ShakeHead => "腰に手を当てて首を振っている",
        MiniRing.Break.BreakEmotes.SlamFist => "悔しさに拳を何度も振り下ろしている",
        MiniRing.Break.BreakEmotes.TowelHead => "タオルを頭からかぶってうつむいている",
        MiniRing.Break.BreakEmotes.SportsDrink => "スポーツドリンクを飲んでいる",
        MiniRing.Break.BreakEmotes.Coffee => "紙コップのコーヒーをすすっている",
        MiniRing.Break.BreakEmotes.EnergyDrink => "エナジードリンクの缶をあおっている",
        MiniRing.Break.BreakEmotes.Milk => "牛乳パックから牛乳を飲んでいる",
        MiniRing.Break.BreakEmotes.StrawDrink => "ストローで紙パックのジュースを飲んでいる",
        MiniRing.Break.BreakEmotes.Jelly => "ゼリー飲料を吸っている",
        MiniRing.Break.BreakEmotes.SpitWater => "口に含んだ水を吐き出している",
        MiniRing.Break.BreakEmotes.Banana => "バナナを食べている",
        MiniRing.Break.BreakEmotes.Onigiri => "おにぎりを頬張っている",
        MiniRing.Break.BreakEmotes.Sandwich => "サンドイッチをかじっている",
        MiniRing.Break.BreakEmotes.Chocolate => "チョコバーをかじっている",
        MiniRing.Break.BreakEmotes.Apple => "りんごをかじっている",
        MiniRing.Break.BreakEmotes.Donut => "ドーナツを食べている",
        MiniRing.Break.BreakEmotes.Cigarette => "たばこを吸って煙を吐いている",
        MiniRing.Break.BreakEmotes.Gum => "ガムを噛んでいる",
        MiniRing.Break.BreakEmotes.Headphones => "ヘッドホンで音楽を聴いて首でリズムを取っている",
        MiniRing.Break.BreakEmotes.Earbud => "イヤホンを耳に入れて聴き入っている",
        MiniRing.Break.BreakEmotes.Hum => "口ずさみながら体を揺らしている",
        _ => name,
    };

    /// <summary>
    /// 団体の中の階級と席（「ミドル級 王者」「ヘビー級 2位」）。階級制でなく席も無ければ null（比べる表に行を出さない）。
    /// 階級制なら席が無くても階級だけ出す（計量の結果）。
    /// </summary>
    private string? SeatOf(MiniRing.Characters.FighterCharacter character)
    {
        var seat = OrgStandings.Of(_org).SeatOf(character.Id);
        if (!_org.HasDivisions)
        {
            return seat is null ? null : $"{_org.LogoText} {SeatLabel(seat)}";
        }

        var division = (OrgBouts.DivisionOf(_org, character) ?? _org.DivisionOf(OrgBouts.WeightOf(character))).Name;
        return seat is null ? division : $"{division} {SeatLabel(seat)}";
    }

    /// <summary>席（記録の「王者」「2位」）を画面の言葉に（英語は「Champion」「#2」）。</summary>
    private static string SeatLabel(string seat) => !TvLocale.IsEnglish ? seat : seat == "王者" ? "Champion" : seat.EndsWith('位') ? $"#{seat[..^1]}" : seat;

    /// <summary>握る武器の呼び名（中継の言葉）。拳なら null。</summary>
    private static string? GearName(MiniRing.Weapons.WeaponKind? weapon) => weapon switch
    {
        MiniRing.Weapons.WeaponKind.Katana => "刀",
        MiniRing.Weapons.WeaponKind.Longsword => "ロングソード",
        MiniRing.Weapons.WeaponKind.WoodenClub => "こんぼう",
        MiniRing.Weapons.WeaponKind.Staff => "棒",
        MiniRing.Weapons.WeaponKind.Jo => "杖",
        MiniRing.Weapons.WeaponKind.Bat => "バット",
        MiniRing.Weapons.WeaponKind.IronSword => "剣",
        MiniRing.Weapons.WeaponKind.Lightsaber => "ライトセーバー",
        { } k when MiniRing.Weapons.FirearmCatalog.Find(k) is { } gun => gun.Name,
        _ => null,
    };

    /// <summary>各ラウンドの始まりの累計と今の累計から、ラウンドごとの得点。</summary>
    /// <summary>終わったラウンドごとの集計（与えたダメージ = 判定と同じ量の差分と、当てた打撃の数）。<paramref name="redNow"/> は赤が与えた総ダメージ（青の体の TotalDamage）。</summary>
    private static List<WvcRoundTally> Tallies(List<float> redStart, List<float> blueStart, List<int> redHits, List<int> blueHits, float redNow, float blueNow)
    {
        var red = RoundScores(redStart, redNow);
        var blue = RoundScores(blueStart, blueNow);
        return [.. red.Select((damage, i) => new WvcRoundTally(damage, blue[i], redHits[i], blueHits[i]))];
    }

    private static float[] RoundScores(List<float> roundStart, float now)
        => [.. roundStart.Select((start, i) => (i + 1 < roundStart.Count ? roundStart[i + 1] : now) - start)];

    /// <summary>テストの動画の結果の中身（勝者 +1 赤 / −1 青 / 0 引き分け、左右の列、終わりのチェックサム）。</summary>
    private readonly record struct TestOutcome(int Winner, TestVideoHud.ResultColumn Red, TestVideoHud.ResultColumn Blue, ulong Checksum);

    /// <summary>
    /// テストの動画の結果を試合から読む。K.O. ならその勝者、そうでなければ判定と同じ量（与えたダメージ = 相手の TotalDamage）の差が
    /// 決まりの引き分けの幅（<see cref="MatchRules.DrawShare"/>・<see cref="MatchRules.DrawMinimum"/>、決まりが無ければ既定の値）より大きい側。
    /// </summary>
    private static TestOutcome TestResult(BoxingGame game, TestHudLedger ledger, string red, string blue, int? koWinner)
    {
        var redDealt = ledger.Dealt.Red(game.ScoredAgainst(game.Cpu));
        var blueDealt = ledger.Dealt.Blue(game.ScoredAgainst(game.Player));
        var rules = game.Rules ?? new MatchRules();
        // K.O. の後は世界ごと作り直す（選手も新しい体で TotalDamage は 0 から）: 長さを決めた動画が K.O. を越えて続いたら、取った K.O. の数で決める。
        koWinner ??= game.PlayerWins != game.CpuWins ? Math.Sign(game.PlayerWins - game.CpuWins) : null;
        var winner = koWinner ?? (MathF.Abs(redDealt - blueDealt) <= MathF.Max(rules.DrawMinimum, rules.DrawShare * (redDealt + blueDealt) / 2f) ? 0 : MathF.Sign(redDealt - blueDealt));
        TestVideoHud.ResultColumn Column(Fighter f, string name, float dealt, int hits, int downs) =>
            new(name, dealt, hits, downs, f.Consciousness, FighterVitals.BloodLoss(f), ledger.Bodies.Of(f).Wounds(), f.IsDead);
        return new TestOutcome(winner, Column(game.Player, red, redDealt, ledger.RedHits, ledger.RedDowns), Column(game.Cpu, blue, blueDealt, ledger.BlueHits, ledger.BlueDowns), game.StateChecksum());
    }

    /// <summary>テストの動画の時計: 決まりがあればラウンドと残り（休みは BREAK）、長さを決めた試合は残り、K.O. までなら経過。</summary>
    private static (string Label, string Clock) ClockOf(BoxingGame game, float time, float? seconds)
    {
        static string Minutes(float s)
        {
            var whole = (int)MathF.Ceiling(MathF.Max(0f, s));
            return string.Create(CultureInfo.InvariantCulture, $"{whole / 60}:{whole % 60:00}");
        }

        if (game.Rules is { } rules)
        {
            return game.MatchOver ? ("FINAL", game.FinalLabel)
                : game.InBreak ? ("BREAK", Minutes(game.BreakLeft))
                : (game.PeriodLabel, Minutes(game.RoundLeft));
        }

        return seconds is { } limit ? ("TEST", Minutes(limit - time)) : ("UNTIL K.O.", string.Create(CultureInfo.InvariantCulture, $"{(int)time / 60}:{(int)time % 60:00}"));
    }

    /// <summary>テストの動画のタイトルの札の中身（コーナーの名前・国・教科書・持つ物・身長、決まり・種・速さ）。</summary>
    private TestBoutInfo BoutInfo(Contender red, Contender blue, MiniRing.Characters.FighterCharacter? redCharacter, MiniRing.Characters.FighterCharacter? blueCharacter,
        MiniRing.Weapons.HandWear redWear, MiniRing.Weapons.HandWear blueWear, MiniRing.Weapons.WeaponKind? redWeapon, MiniRing.Weapons.WeaponKind? blueWeapon,
        MatchRules? matchRules, int seed, float seconds, bool untilKo, bool referee)
    {
        static TestCorner Corner(Contender who, MiniRing.Characters.FighterCharacter? character, MiniRing.Weapons.HandWear wear, MiniRing.Weapons.WeaponKind? weapon) => new(
            character?.HudName ?? BotNames.RingNameOf(who.Name),
            character?.Country.Name ?? "",
            character?.StyleName ?? who.Name,
            weapon is { } kind ? MiniRing.Characters.FighterCharacter.WeaponLabel(kind) : MiniRing.Characters.FighterCharacter.WearLabel(wear, character?.StyleName ?? who.Name),
            character?.Profile?.HeightCm ?? 0);

        var length = matchRules is { } r
            ? string.Create(CultureInfo.InvariantCulture, $"{r.Rounds} R × {r.RoundSeconds:0.#} s{(r.CountsDowns ? "" : "  ·  ダウンなし")}")
            : untilKo ? string.Create(CultureInfo.InvariantCulture, $"K.O. まで（上限 {seconds:0} s）") : string.Create(CultureInfo.InvariantCulture, $"{seconds:0} s");
        // 銃は団体の試合には出ない（docs/FIREARMS.md §7）: 団体を指定していなければ、既定の団体の名前を付けない。
        var firearm = new[] { redWeapon, blueWeapon }.Any(w => w is { } kind && MiniRing.Weapons.Weapon.IsFirearm(kind));
        var rulesText = $"{(org is null && firearm ? "自由対戦" : _org.Name)}  ·  {length}  ·  {(referee ? "レフェリーあり" : "レフェリーなし")}";
        var tool = Environment.GetCommandLineArgs().Skip(1).FirstOrDefault(a => !a.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) ?? "video";
        return new TestBoutInfo(tool, Corner(red, redCharacter, redWear, redWeapon), Corner(blue, blueCharacter, blueWear, blueWeapon), rulesText, seed, speed);
    }

    /// <summary>名前とダメージの下のスタミナのメーター（左右）。</summary>
    private IEnumerable<UiShapeDraw> StaminaBars(BoxingGame game)
        => [.. TvHud.StaminaBar(new Vector2(28f, 92f), 140f, 8f, game.Player), .. TvHud.StaminaBar(new Vector2(width - 28f - 140f, 92f), 140f, 8f, game.Cpu)];

    /// <summary>タイトル・結果の文字を読めるよう、画面全体を暗くする。</summary>
    private UiShapeDraw[] Dim(float alpha) => [new(new Vector2(width * 0.5f, height * 0.5f), new Vector2(width, height), new Vector4(0f, 0f, 0f, alpha))];

    /// <summary>試合中の上下の帯（名前・ダメージと、技・守りの字幕の下地）。</summary>
    private UiShapeDraw[] Bars() =>
    [
        new(new Vector2(width * 0.5f, 45f), new Vector2(width, 90f), new Vector4(0f, 0f, 0f, 0.55f), FillColorEnd: new Vector4(0f, 0f, 0f, 0f), GradientAxis: Vector2.UnitY),
        new(new Vector2(width * 0.5f, height - 70f), new Vector2(width, 140f), new Vector4(0f, 0f, 0f, 0f), FillColorEnd: new Vector4(0f, 0f, 0f, 0.6f), GradientAxis: Vector2.UnitY),
    ];

    /// <summary>
    /// 2 人の中点を、リングの横から少し見下ろす。<paramref name="orbit"/> [rad] でゆっくり回り込む（横 ±35°）。
    /// 2026-11-24（ユーザー: 激しく位置を入れ替えるとカメラが動きすぎて気持ち悪い。もう少しふんわり回る・完全に追わなくてよい）から、
    /// 狙う目と見る点を毎コマ置き直さず、ゆるいバネで追う（<see cref="MainFollow"/>）。横の側は「赤が左」を好むが、2 人が入れ替わって
    /// 反対の側の方が近くなったら（<see cref="MainKeepSide"/> より離れたら）、反対の側から撮り続ける（半周まわらない）。
    /// <paramref name="frame"/> が前の呼び出しの次のコマでなければ（カットの直後）、追わずにその場へ置く。見た目だけ。
    /// </summary>
    private (Matrix4x4 ViewProjection, Vector3 Eye) CameraAt(BoxingGame game, float orbit, int frame)
    {
        if (Bare)
        {
            return BareCamera(game, frame);
        }

        if (BalanceView)
        {
            // 釣り合いの舞台: 被写体の全身を真横から水平に（ロープの無い床）。コマが続いていなければその場へ置く。
            _balanceCamera = frame == _mainFrame + 1 ? _balanceCamera : null;
            _mainFrame = frame;
            return (_balanceCamera ??= new BalanceStageCamera((float)width / height)).View(focusRed ? game.Player : game.Cpu, game.Ring.SurfaceHeight, 1f / fps);
        }

        if (game.Venue?.ViewDirection is { } stageView)
        {
            return SideStageCamera(game, stageView, frame);
        }

        var axis = game.Cpu.ChestPosition - game.Player.ChestPosition;
        axis.Y = 0f;
        // 赤（プレイヤー側）が画面の左、青が右に映る側から見る（字幕の左右と合わせる）。
        var side = axis.LengthSquared() > 1e-6f ? Vector3.Normalize(Vector3.Cross(axis, Vector3.UnitY)) : -Vector3.UnitX;
        // 両者の全身（頭と腰）が入るよう、4 点の真ん中を見て、4 点の水平の広がりに比例して引く（45° の画角の横幅は距離の 1.47 倍）。
        // 以前は胸と胸の間だけで決めていたので、倒れた相手に覆いかぶさると 0.9 m（人形の単位）まで寄り、体の一部しか映らなかった（2026-11-19、ユーザー）。打ち合う間合いでは今までの 2.54 m。
        Vector3[] points = focusRed ? [game.Player.HeadPosition, game.Player.PelvisPosition] : [game.Player.HeadPosition, game.Player.PelvisPosition, game.Cpu.HeadPosition, game.Cpu.PelvisPosition];
        var min = points.Aggregate(Vector3.Min);
        var max = points.Aggregate(Vector3.Max);
        var mid = (min + max) * 0.5f;
        var spread = MathF.Max(focusRed ? 0f : axis.Length(), MathF.Max(max.X - min.X, max.Z - min.Z));
        var reach = MathF.Max(2.535f, (spread + 1.408f) / 1.4f) * cameraScale; // cameraScale < 1 で寄る（--camera-scale。既定 1）
        var lying = SideView || Bare ? 0f : MathF.Max(TvDirector.Lying(game.Player), TvDirector.Lying(game.Cpu));
        var sideYaw = MathF.Atan2(side.X, side.Z);
        var continuing = frame == _mainFrame + 1;
        _mainFrame = frame;
        if (!continuing)
        {
            _mainMid = mid;
            _mainReach = reach;
            _mainLying = lying;
            _mainYaw = sideYaw;
        }
        else
        {
            // 入れ替わって反対の側の方が近いなら、その側を狙う（赤が左に戻るのは、2 人がまた回って赤の側が近くなったとき）。
            if (MathF.Abs(MathF.IEEERemainder(sideYaw - _mainYaw, 2f * MathF.PI)) > MainKeepSide)
            {
                sideYaw += MathF.PI;
            }

            var dt = 1f / fps;
            _mainYaw = CameraFollow.DampYaw(_mainYaw, sideYaw, MainTurn, dt);
            _mainMid = CameraFollow.DampTarget(_mainMid, mid, MainFollow, dt);
            // 引くのは早めに（2 人が画面の外へ出ないよう）、寄るのはゆっくり。
            _mainReach += (reach - _mainReach) * CameraFollow.Blend(reach > _mainReach ? MainPullOut : MainPushIn, dt);
            _mainLying += (lying - _mainLying) * CameraFollow.Blend(MainFollow, dt);
        }

        var smoothSide = new Vector3(MathF.Sin(_mainYaw), 0f, MathF.Cos(_mainYaw));
        // 離れている間は回り込みを小さくする（斜めから見ると手前の 1 人が画面の外へ出る）。
        var angle = Bare ? 0f : 0.6f * MathF.Sin(orbit) * (2.535f / _mainReach);
        var direction = Vector3.Transform(smoothSide, Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle));
        // 見下ろす高さ: 立ち合いは手前のロープ越し（1.070 / 2.535 ≈ 23°）、倒れた選手がいるほど高く俯瞰する（最大で約 48°）。横たわった体は低い角度では重なって見えない。
        var horizontal = _mainReach * (1f - (0.3f * _mainLying));
        var eye = TvDirector.InsideCage(game.Layout, _mainMid + (direction * horizontal) + new Vector3(0f, (1.070f / 2.535f + (0.7f * _mainLying)) * _mainReach, 0f)); // 檻なら金網の内側から（手前の金網で隠れない）
        var target = _mainMid - new Vector3(0f, 0.169f, 0f);
        return DisplaySpace.Standard.Camera(eye, target, Vector3.UnitY, 45f * MathF.PI / 180f, (float)width / height, 0.02f, 30f, TvDirector.CameraMargin); // 物理の空間で決めた目 → 表示の空間（部屋の内側へ寄せる）
    }

    /// <summary>
    /// 横から映す 2.5D のカメラ（docs/plans/STAGES_PLAN.md §1.1、会場の <see cref="Venues.Venue.View"/>）: 会場の見る側から、2 人の真ん中を低い角度（約 12°）で横に追う。
    /// 向きは 2 人を結ぶ線に直角な向きへ最大 30° まで（<see cref="CameraFollow.SideStageDirection"/>）、ゆっくり回る。回り込み（orbit）はしない。
    /// 足場から落ちた体は、足場の 4 m 下より下を追わない（下の足場・ネットまでは映し、地上まで落ちた体を追って画面が空になるのを避ける。残った体に留まる）。
    /// 部屋が無いので、目を部屋の内側へ寄せない。見た目だけ。
    /// </summary>
    private (Matrix4x4 ViewProjection, Vector3 Eye) SideStageCamera(BoxingGame game, Vector3 stageView, int frame)
    {
        var (mid, reach, sideYaw) = SideStageAim(game, stageView, cameraScale);
        var continuing = frame == _mainFrame + 1;
        _mainFrame = frame;
        if (!continuing)
        {
            (_mainMid, _mainReach, _mainYaw) = (mid, reach, sideYaw);
        }
        else
        {
            var dt = 1f / fps;
            _mainYaw = CameraFollow.DampYaw(_mainYaw, sideYaw, MainTurn, dt);
            _mainMid = CameraFollow.DampTarget(_mainMid, mid, MainFollow, dt);
            _mainReach += (reach - _mainReach) * CameraFollow.Blend(reach > _mainReach ? MainPullOut : MainPushIn, dt);
        }

        // 見る点を 2 人の真ん中より 0.9 m 下げ、目は少しだけ上から（約 8°）: 画面の下半分に足場の縁とその下の落ちる先が映る（高さの脅威を見せる、§1.7）。
        var (eye, target) = SideStageEye(game, _mainMid, _mainReach, _mainYaw);
        // 手前の柱・梁・壁が 2 人を隠すなら、隠れなくなるまで目を上げる（見た目だけ。急に跳ばないよう時定数で追う）。
        var need = CameraFollow.OcclusionLift(eye, [game.Player.ChestPosition, game.Cpu.ChestPosition, _mainMid], OccludersOf(game), 0.25f, 0.6f * _mainReach);
        _occlusionLift = continuing ? _occlusionLift + ((need - _occlusionLift) * CameraFollow.Blend(need > _occlusionLift ? 4f : 0.8f, 1f / fps)) : need;
        eye += new Vector3(0f, _occlusionLift, 0f);
        return DisplaySpace.Standard.Camera(eye, target, Vector3.UnitY, 45f * MathF.PI / 180f, (float)width / height, 0.05f, 160f); // 遠景のビル（〜400 m 先）まで映す
    }

    /// <summary>横のカメラが、2 人の真ん中から会場の仕掛けへ向けて枠を広げる長さの上限 [m]。描画だけ。</summary>
    private const float GimmickInFrame = 4f;

    /// <summary>横のカメラの見る点を、2 人の真ん中から下げる長さ [m]（足場の縁とその下を映す）。描画だけ。</summary>
    private const float AimDrop = 0.9f;

    /// <summary>横のカメラで、頭の点の上に残す余り [m]（頭の半分と少し）。描画だけ。</summary>
    private const float HeadMargin = 0.25f;

    /// <summary>横のカメラの狙い: 見る点・引き・向き（なめらかにする前の値）。</summary>
    internal static (Vector3 Middle, float Reach, float Yaw) SideStageAim(BoxingGame game, Vector3 stageView, float scale)
    {
        var floor = game.Ring.SurfaceHeight - 4f;
        Vector3 Kept(Vector3 p) => p with { Y = MathF.Max(p.Y, floor) };
        Vector3[] points = [Kept(game.Player.HeadPosition), Kept(game.Player.PelvisPosition), Kept(game.Cpu.HeadPosition), Kept(game.Cpu.PelvisPosition)];
        var min = points.Aggregate(Vector3.Min);
        var max = points.Aggregate(Vector3.Max);
        // 会場の仕掛けも枠に入れる（look.json の Frame）: いつも見せる物（運ばれていく先のプレス）はいちばん近い縁まで（遠いときは GimmickInFrame まで）、
        // それ以外は前触れの間と危ない動きの間だけ。何が起きるかを、当たる前に見せる（§1.7）。遠い物は追わない。
        var pair = (min + max) * 0.5f;
        var top = max.Y + HeadMargin;
        foreach (var (view, look) in game.GimmickViews)
        {
            if (look.Frame is not { } frame || view.Part(frame.On) is not { } part)
            {
                continue;
            }

            if (frame.Always)
            {
                var toEdge = (Vector3.Clamp(pair, part.Center - part.Half, part.Center + part.Half) with { Y = pair.Y }) - pair;
                var length = toEdge.Length();
                var seen = pair + (length > GimmickInFrame ? toEdge * (GimmickInFrame / length) : toEdge);
                (min, max) = (Vector3.Min(min, seen), Vector3.Max(max, seen));
            }
            else if (view.Phase is GimmickPhase.Warned or GimmickPhase.Active && new Vector2(part.Center.X - pair.X, part.Center.Z - pair.Z).Length() < GimmickInFrame)
            {
                (min, max) = (Vector3.Min(min, part.Center), Vector3.Max(max, part.Center));
                top = MathF.Max(top, part.Center.Y + frame.Headroom);
            }
        }

        var spread = MathF.Max(max.X - min.X, MathF.Max(max.Z - min.Z, (max.Y - min.Y) * 1.6f));
        var direction = CameraFollow.SideStageDirection(stageView, game.Cpu.ChestPosition - game.Player.ChestPosition, 0.52f);
        // 足場の広がり（端・下の足場）まで入る引き
        var middle = (min + max) * 0.5f;
        // 上端が枠に入る引き: 見る点（真ん中の AimDrop 下）から上端までの高さを、縦の画角の半分（22.5°）で割り、いちばん手前の点が目に近い分を足す。
        var near = points.Max(p => Vector3.Dot(p - middle, direction with { Y = 0f }));
        var tall = ((top - middle.Y + AimDrop) / MathF.Tan(22.5f * MathF.PI / 180f)) + MathF.Max(0f, near);
        return (middle, MathF.Max(MathF.Max(4.5f, tall), (spread + 2.4f) / 1.1f) * scale, MathF.Atan2(direction.X, direction.Z));
    }

    /// <summary>横のカメラの目と見る点。見る点は 2 人の真ん中より 0.9 m 下、目は少しだけ上から（約 8°）: 画面の下半分に足場の縁とその下の落ちる先が映る（高さの脅威を見せる、§1.7）。</summary>
    internal static (Vector3 Eye, Vector3 Target) SideStageEye(BoxingGame game, Vector3 middle, float reach, float yaw)
    {
        var target = middle - new Vector3(0f, AimDrop, 0f);
        return (target + (new Vector3(MathF.Sin(yaw), 0f, MathF.Cos(yaw)) * reach) + new Vector3(0f, (0.14f * reach) + (game.Venue?.ViewLift ?? 0f), 0f), target);
    }

    /// <summary>
    /// 見る AI 向けのカメラ: 真上から少し傾けた俯瞰（向きはリングに固定して回さない）で、両者の全身（頭・胸・腰・手・足と握った武器の先）が
    /// ちょうど収まる距離に。寄り引きは急がないよう時定数で追う（コマが続かなければその場へ）。
    /// </summary>
    private (Matrix4x4 ViewProjection, Vector3 Eye) BareCamera(BoxingGame game, int frame)
    {
        var points = new List<Vector3>();
        foreach (var f in new[] { game.Player, game.Cpu })
        {
            points.AddRange([f.HeadPosition, f.ChestPosition, f.PelvisPosition, f.GloveCenter(Hand.Left), f.GloveCenter(Hand.Right)]);
        }

        var min = points.Aggregate(Vector3.Min);
        var max = points.Aggregate(Vector3.Max);
        var mid = (min + max) * 0.5f;
        mid.Y = game.Ring.SurfaceHeight + 0.5f;
        // 要る広がり: 体の点の広がりの半分 + 手足・武器の余り。画面の縦（奥行き Z）は 45° の画角、横（X）は横の画角で収める。
        var half = MathF.Tan(22.5f * MathF.PI / 180f);
        var distance = MathF.Max(((max.Z - min.Z) * 0.5f) + BarePad, (((max.X - min.X) * 0.5f) + BarePad) / ((float)width / height)) / half;
        var continuing = frame == _mainFrame + 1;
        _mainFrame = frame;
        if (!continuing)
        {
            _mainMid = mid;
            _mainReach = distance;
        }
        else
        {
            var dt = 1f / fps;
            _mainMid = CameraFollow.DampTarget(_mainMid, mid, MainFollow, dt);
            _mainReach += (distance - _mainReach) * CameraFollow.Blend(distance > _mainReach ? MainPullOut : MainPushIn, dt);
        }

        // 真上から 25° 傾けた向き（リングの手前の辺の側から。真上だけでは立った体の高さが読めない）。
        var tilt = 25f * MathF.PI / 180f;
        var eye = _mainMid + new Vector3(0f, MathF.Cos(tilt), MathF.Sin(tilt)) * _mainReach;
        return DisplaySpace.Standard.Camera(eye, _mainMid, -Vector3.UnitZ, 45f * MathF.PI / 180f, (float)width / height, 0.02f, 60f); // 部屋が無いので内側へ寄せない
    }

    /// <summary>いつものカメラが横へ回る速さ [1/s]（時定数 2.5 秒。2 人が回り込んでも、ゆっくり付いていく。見て決めた値）。</summary>
    private const float MainTurn = 0.4f;

    /// <summary>いつものカメラの見る点が 2 人の真ん中を追う速さ [1/s]（時定数 0.8 秒）。</summary>
    private const float MainFollow = 1.25f;

    /// <summary>2 人が離れたときに引く速さ [1/s]（時定数 0.5 秒。画面の外へ出ないよう早め）。</summary>
    private const float MainPullOut = 2f;

    /// <summary>2 人が近づいたときに寄る速さ [1/s]（時定数 2 秒）。</summary>
    private const float MainPushIn = 0.5f;

    /// <summary>
    /// 「赤が左」の側がいまの向きからこれ [rad] より離れたら、反対の側から撮る（100°。90° を少し超えて、側の行き来を繰り返さない）。
    /// </summary>
    private const float MainKeepSide = 1.745f;

    private int _mainFrame = int.MinValue;
    private float _occlusionLift;

    /// <summary>会場の部品・壁のうち、目と 2 人の間に入って隠しうる物の箱（ワールド）。</summary>
    internal static List<(Vector3 Center, Vector3 Half, Quaternion Inverse)> OccludersOf(BoxingGame game)
    {
        var boxes = new List<(Vector3, Vector3, Quaternion)>();
        var surface = game.Ring.SurfaceCenter;
        foreach (var piece in game.Venue?.Pieces ?? [])
        {
            boxes.Add((surface + piece.CenterVector, piece.HalfVector, Quaternion.Conjugate(piece.Orientation)));
        }

        foreach (var (view, look) in game.GimmickViews)
        {
            if (view.Part(look.Occludes) is { } part)
            {
                boxes.Add((part.Center, part.Half, Quaternion.Conjugate(part.Orientation)));
            }
        }

        return boxes;
    }
    private Vector3 _mainMid;
    private float _mainReach;
    private float _mainLying;
    private float _mainYaw;

    /// <summary>
    /// テレビ中継の冒頭: 部屋ごとリングを引きで見下ろし、ゆっくり回り込む（生成直後の構える前の姿勢が小さくしか映らない）。
    /// </summary>
    private (Matrix4x4 ViewProjection, Vector3 Eye) WideCameraAt(BoxingGame game, float seconds)
    {
        var mid = (game.Player.ChestPosition + game.Cpu.ChestPosition) * 0.5f;
        var axis = game.Cpu.ChestPosition - game.Player.ChestPosition;
        axis.Y = 0f;
        var side = axis.LengthSquared() > 1e-6f ? Vector3.Normalize(Vector3.Cross(axis, Vector3.UnitY)) : -Vector3.UnitX;
        var direction = Vector3.Transform(side, Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.5f - (0.08f * seconds)));
        var eye = mid + (direction * 3.803f) + new Vector3(0f, 2.113f, 0f); // 部屋の壁・天井に入らない距離
        return DisplaySpace.Standard.Camera(eye, mid - new Vector3(0f, 0.282f, 0f), Vector3.UnitY, 45f * MathF.PI / 180f, (float)width / height, 0.02f, 30f, TvDirector.CameraMargin); // 物理の空間で決めた目 → 表示の空間（部屋の内側へ寄せる）
    }

    /// <summary>
    /// 檻（リング）の外をゆっくり回るカメラ（番組の型の冒頭の場面）: 檻の中心を、少し高い所から、リングの大きさに比例した距離で見る。見た目だけ。
    /// </summary>
    private (Matrix4x4 ViewProjection, Vector3 Eye) CageOrbitCamera(BoxingGame game, float seconds)
    {
        var center = game.Layout.Center;
        var size = game.Layout.Size;
        var level = (game.Player.ChestPosition.Y + game.Cpu.ChestPosition.Y) * 0.5f;
        var azimuth = 0.4f + (0.32f * seconds);
        var eye = new Vector3(center.X + (MathF.Sin(azimuth) * size * 1.05f), level + (size * 0.4f), center.Z - (MathF.Cos(azimuth) * size * 1.05f));
        var target = new Vector3(center.X, level - (size * 0.04f), center.Z);
        return DisplaySpace.Standard.Camera(eye, target, Vector3.UnitY, 48f * MathF.PI / 180f, (float)width / height, 0.02f, 30f, TvDirector.CameraMargin); // 物理の空間で決めた目 → 表示の空間（部屋の内側へ寄せる）
    }

    private IReadOnlyList<ScreenTextDraw> Title(string red, string blue, float fade)
    {
        var w = width;
        var h = height;
        return
        [
            new("MINI RING", new Vector2(w * 0.5f, h * 0.24f), 84f, Fade(White, fade), TextAnchor.Center),
            new("ボット対ボット", new Vector2(w * 0.5f, h * 0.38f), 40f, Fade(Grey, fade), TextAnchor.Center),
            new($"{red}  (赤)", new Vector2(w * 0.5f - 40f, h * 0.62f), 48f, Fade(Red, fade), TextAnchor.Right),
            new("vs", new Vector2(w * 0.5f, h * 0.62f), 36f, Fade(Grey, fade), TextAnchor.Center),
            new($"(青)  {blue}", new Vector2(w * 0.5f + 40f, h * 0.62f), 48f, Fade(Blue, fade), TextAnchor.Left),
            new("技・守り・打撃音はすべてボットと物理が決めたもの", new Vector2(w * 0.5f, h * 0.84f), 30f, Fade(Grey, fade), TextAnchor.Center),
        ];
    }

    private List<ScreenTextDraw> MatchOverlay(string red, string blue, Caption redCaption, Caption blueCaption,
        List<(string Text, Vector4 Color, float Until)> flashes, float redDamage, float blueDamage, float time, float? seconds, BoxingGame game, Matrix4x4 viewProjection)
    {
        var w = width;
        var h = height;
        var list = new List<ScreenTextDraw>
        {
            new(red, new Vector2(28f, 22f), 30f, Red),
            new(blue, new Vector2(w - 28f, 22f), 30f, game.SecondTint(Blue), TextAnchor.Right),
            new(string.Create(CultureInfo.InvariantCulture, $"DAMAGE {redDamage:0}"), new Vector2(28f, 60f), 22f, Red),
            new(string.Create(CultureInfo.InvariantCulture, $"DAMAGE {blueDamage:0}"), new Vector2(w - 28f, 60f), 22f, game.SecondTint(Blue), TextAnchor.Right),
            new(seconds is { } limit ? string.Create(CultureInfo.InvariantCulture, $"{MathF.Max(0f, limit - time):0}") : string.Create(CultureInfo.InvariantCulture, $"{(int)time / 60}:{(int)time % 60:00}"), new Vector2(w * 0.5f, 22f), 34f, White, TextAnchor.Center),
        };
        list.AddRange(DownCountHud.Text(game, viewProjection, new Vector2(w, h), f => f == game.Player ? red : blue, f => f == game.Player ? Red : game.SecondTint(Blue)));
        list.AddRange(PointCallHud.Text(game, new Vector2(w, h), f => f == game.Player ? red : blue, f => f == game.Player ? Red : game.SecondTint(Blue), _org.Text.PointWords));
        if (Plain)
        {
            list.RemoveRange(0, 5); // テストの動画: 上の名前・ダメージ・時計は TestVideoHud の札（撮った物の 1 行も呼ぶ側が下地と一緒に足す）
        }
        else if (game.Rules is not null)
        {
            // テレビ中継: 上の名前・ダメージ・時間の代わりに、得点表と時計。
            list.RemoveRange(0, 5);
            if (_faceCam is null)
            {
                list.InsertRange(0, TvHud.Text(game, new Vector2(w, h), red, blue));
            }
        }
        else if (_faceCam is not null)
        {
            list.RemoveRange(0, 5); // 練習試合の顔の窓つき: 上の名前・ダメージの代わりに、窓の下の名札と時計（TvShowGraphics.MatchHud）
        }

        // 顔の窓を左下・右下に置くときは、字幕を窓の内側へずらす。
        var captionInset = _faceCam is not null
            ? _faceCam.Panel(new Vector2(w, h), FaceSide.Left).WidthPx + 48f + (tv ? 0f : TvShowGraphics.StaminaFigureWidth(_faceCam.Panel(new Vector2(w, h), FaceSide.Left).HeightPx) + 14f)
            : 28f;
        var captionY = tv || _faceCam is not null ? _captionY : h - 96f;
        AddCaption(list, redCaption, new Vector2(captionInset, captionY), TextAnchor.Left, Red, time);
        AddCaption(list, blueCaption, new Vector2(w - captionInset, captionY), TextAnchor.Right, Blue, time);
        for (var i = 0; i < (Plain ? 0 : flashes.Count); i++) // テストの動画の重い一撃・骨折・K.O. は出来事の帯（TestVideoHud）
        {
            var (text, color, until) = flashes[i];
            var age = 0.7f - (until - time);
            list.Add(new ScreenTextDraw(text, new Vector2(w * 0.5f, (h * 0.22f) + (i * 44f) - (age * 30f)), 40f, Fade(color, MathF.Min(1f, (until - time) / 0.3f)), TextAnchor.Center));
        }

        return list;
    }

    private IReadOnlyList<ScreenTextDraw> Result(string red, string blue, float redDamage, float blueDamage, int winner, float fade, string? finish = null)
    {
        var w = width;
        var h = height;
        var verdict = winner == 0 ? "DRAW" : $"{(winner > 0 ? red : blue)} WINS";
        return
        [
            // K.O. の種類（"K.O. — BRAIN DESTROYED" / "10 COUNT K.O." / "RING OUT"。勝者の部分は上の大きな文字が言うので落とす）。
            .. finish is { Length: > 0 }
                ? new ScreenTextDraw[] { new(finish.Split("  ")[0], new Vector2(w * 0.5f, h * 0.14f), 40f, Fade(Gold, fade), TextAnchor.Center) }
                : [],
            new(verdict, new Vector2(w * 0.5f, h * 0.26f), 72f, Fade(winner > 0 ? Red : winner < 0 ? Blue : Gold, fade), TextAnchor.Center),
            new(string.Create(CultureInfo.InvariantCulture, $"{red}  {redDamage:0}"), new Vector2(w * 0.5f - 30f, h * 0.45f), 40f, Fade(Red, fade), TextAnchor.Right),
            new(string.Create(CultureInfo.InvariantCulture, $"{blueDamage:0}  {blue}"), new Vector2(w * 0.5f + 30f, h * 0.45f), 40f, Fade(Blue, fade), TextAnchor.Left),
            new("与えたダメージ", new Vector2(w * 0.5f, h * 0.55f), 30f, Fade(Grey, fade), TextAnchor.Center),
            new("ボット同士を戦わせて PDCA で改善", new Vector2(w * 0.5f, h * 0.82f), 30f, Fade(Grey, fade), TextAnchor.Center),
        ];
    }

    /// <summary>コーナーの字幕: 新しく始めたコンビネーション（カウンターを含む）と、いま出している守り。</summary>
    private static void UpdateCaption(Caption caption, List<IFighterControl> bots, Dictionary<string, int> seen, float time)
    {
        if (bots.Count == 0 || bots[^1] is not BoxerBot bot)
        {
            return;
        }

        foreach (var (name, count) in bot.Stats.Combos)
        {
            var key = $"{bots.Count}:{name}";
            if (seen.GetValueOrDefault(key) < count)
            {
                seen[key] = count;
                caption.Combo = ComboLabel(name, english: false);
                caption.ComboShown = ComboLabel(name, TvLocale.IsEnglish);
                caption.ComboTime = time;
            }
        }

        if (bot.CurrentDefense != Defense.None)
        {
            caption.Defense = DefenseLabel(bot.CurrentDefense, english: false);
            caption.DefenseShown = DefenseLabel(bot.CurrentDefense, TvLocale.IsEnglish);
            caption.DefenseTime = time;
        }
    }

    private static void AddCaption(List<ScreenTextDraw> list, Caption caption, Vector2 at, TextAnchor anchor, Vector4 color, float time)
    {
        if ((caption.ComboShown ?? caption.Combo) is { } combo && time - caption.ComboTime < 1.1f)
        {
            list.Add(new ScreenTextDraw(combo, at, 34f, Fade(color, 1f - MathF.Max(0f, (time - caption.ComboTime - 0.8f) / 0.3f)), anchor));
        }

        if ((caption.DefenseShown ?? caption.Defense) is { } defense && time - caption.DefenseTime < 0.6f)
        {
            list.Add(new ScreenTextDraw(defense, at + new Vector2(0f, 46f), 30f, Fade(Gold, 1f - MathF.Max(0f, (time - caption.DefenseTime - 0.3f) / 0.3f)), anchor));
        }
    }

    private static string ComboLabel(string name, bool english) => english ? ComboLabelEn(name) : name switch
    {
        "slip-counter" => "スリップからカウンター",
        "duck-counter" => "ダッキングからカウンター",
        "pull-counter" => "スウェーからプルカウンター",
        "block-counter" => "ブロックからカウンター",
        "weave-counter" => "ウィービングからカウンター",
        "angle-counter" => "サイドステップからカウンター",
        "step-counter" => "バックステップからカウンター",
        "stop-jab" => "ストップジャブ",
        "claw-sweep" => "鎌の斬り払い",
        // 名簿の型なら技を並べる。知らない名前（ボットが後から足した型）は名前のまま出す。
        _ => Combo.All.FirstOrDefault(c => c.Name == name) is { } combo
            ? $"{name}  " + string.Join(" → ", combo.Steps.Select(t => TechniqueLabel(t, english: false)))
            : name,
    };

    private static string ComboLabelEn(string name) => name switch
    {
        "slip-counter" => "Slip → Counter",
        "duck-counter" => "Duck → Counter",
        "pull-counter" => "Sway → Pull Counter",
        "block-counter" => "Block → Counter",
        "weave-counter" => "Weave → Counter",
        "angle-counter" => "Side Step → Counter",
        "step-counter" => "Back Step → Counter",
        "stop-jab" => "Stop Jab",
        _ => Combo.All.FirstOrDefault(c => c.Name == name) is { } combo
            ? $"{name}  " + string.Join(" → ", combo.Steps.Select(t => TechniqueLabel(t, english: true)))
            : name,
    };

    private static string TechniqueLabel(Technique t, bool english) => english ? TechniqueLabelEn(t) : t switch
    {
        Technique.Jab => "ジャブ",
        Technique.Cross => "ストレート",
        Technique.LeadHook => "左フック",
        Technique.RearHook => "右フック",
        Technique.LeadUppercut => "左アッパー",
        Technique.RearUppercut => "右アッパー",
        Technique.BodyJab => "ボディジャブ",
        Technique.BodyCross => "ボディストレート",
        Technique.LeadBodyHook => "左ボディフック",
        Technique.RearBodyHook => "右ボディフック",
        Technique.Overhand => "オーバーハンド",
        Technique.Feint => "フェイント",
        _ => t.ToString(),
    };

    private static string TechniqueLabelEn(Technique t) => t switch
    {
        Technique.Jab => "Jab",
        Technique.Cross => "Cross",
        Technique.LeadHook => "Lead Hook",
        Technique.RearHook => "Rear Hook",
        Technique.LeadUppercut => "Lead Uppercut",
        Technique.RearUppercut => "Rear Uppercut",
        Technique.BodyJab => "Body Jab",
        Technique.BodyCross => "Body Cross",
        Technique.LeadBodyHook => "Lead Body Hook",
        Technique.RearBodyHook => "Rear Body Hook",
        Technique.Overhand => "Overhand",
        Technique.Feint => "Feint",
        _ => t.ToString(),
    };

    private static string DefenseLabel(Defense d, bool english) => english ? DefenseLabelEn(d) : DefenseLabelJa(d);

    private static string DefenseLabelEn(Defense d) => d switch
    {
        Defense.Block => "Block",
        Defense.Duck => "Duck",
        Defense.Slip => "Slip",
        Defense.Sway => "Sway",
        Defense.StepBack => "Back Step",
        Defense.Weave => "Weave",
        Defense.SideStep => "Side Step",
        _ => "",
    };

    private static string DefenseLabelJa(Defense d) => d switch
    {
        Defense.Block => "ブロック",
        Defense.Duck => "ダッキング",
        Defense.Slip => "スリップ",
        Defense.Sway => "スウェー",
        Defense.StepBack => "バックステップ",
        Defense.Weave => "ウィービング",
        Defense.SideStep => "サイドステップ",
        _ => "",
    };

    private static Vector4 Fade(Vector4 color, float alpha) => color with { W = Math.Clamp(alpha, 0f, 1f) };

    /// <summary>16-bit モノラル PCM を <paramref name="at"/> 秒の位置に足し込む。</summary>
    internal static void Mix(float[] audio, byte[] pcm, float at, float gain)
    {
        var start = (int)(at * HitSound.SampleRate);
        for (var i = 0; i + 1 < pcm.Length && start + (i / 2) < audio.Length; i += 2)
        {
            audio[start + (i / 2)] += BitConverter.ToInt16(pcm, i) / 32768f * gain;
        }
    }

    /// <summary>16-bit の WAV。<paramref name="side"/>（左 − 右の半分）があれば左右 2 つ、無ければモノラル。</summary>
    internal static void WriteWav(string path, float[] audio, float seconds, float[]? side = null)
    {
        var channels = side is null ? 1 : 2;
        var count = Math.Min(audio.Length, (int)(seconds * HitSound.SampleRate));
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write("RIFF"u8);
        writer.Write(36 + (count * 2 * channels));
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)channels);
        writer.Write(HitSound.SampleRate);
        writer.Write(HitSound.SampleRate * 2 * channels);
        writer.Write((short)(2 * channels));
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(count * 2 * channels);
        for (var i = 0; i < count; i++)
        {
            writer.Write((short)(MathF.Tanh(audio[i] + (side?[i] ?? 0f)) * 32000f)); // 重なった打撃音は柔らかくクリップ
            if (side is not null)
            {
                writer.Write((short)(MathF.Tanh(audio[i] - side[i]) * 32000f));
            }
        }
    }

    private Process StartFfmpeg(string videoPath)
    {
        var info = new ProcessStartInfo("ffmpeg",
            $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {width}x{height} -r {fps} -i - -c:v libx264 -pix_fmt yuv420p -crf 18 -preset medium \"{videoPath}\"")
        {
            RedirectStandardInput = true,
            UseShellExecute = false,
        };
        return Process.Start(info) ?? throw new IOException("ffmpeg を起動できません（PATH にありますか）。");
    }

    private static void Run(string file, string arguments)
    {
        using var process = Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = false })
            ?? throw new IOException($"{file} を起動できません。");
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new IOException($"{file} failed with exit code {process.ExitCode}.");
        }
    }

    private static IFighterControl Keep(List<IFighterControl> list, IFighterControl control)
    {
        list.Add(control);
        return control;
    }

    private sealed class Caption
    {
        public string? Combo { get; set; }
        public float ComboTime { get; set; }
        public string? Defense { get; set; }
        public float DefenseTime { get; set; }

        /// <summary>画面に出す字幕（<see cref="Combo"/>・<see cref="Defense"/> は出来事の記録の言葉で日本語のまま。これは表示の言語）。</summary>
        public string? ComboShown { get; set; }

        /// <summary>画面に出す守りの字幕。</summary>
        public string? DefenseShown { get; set; }

        /// <summary>最後に実況の資料へ書いた守り（続いている間は 1 回だけ書く）。</summary>
        public string? LastNotedDefense { get; set; }
    }
}
