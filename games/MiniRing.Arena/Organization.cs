using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace MiniRing.Arena;

/// <summary>画面の色（RGBA、0〜1）。団体のファイルの <c>colors</c>。</summary>
/// <param name="Accent">題字・見出し・罫・縁の色（WVC は金、VFC はクリーム）。</param>
/// <param name="AccentLight">光る面の明るい側（ワイプの帯の端など）。</param>
/// <param name="AccentDeep">引き分けの帯の深い側。</param>
/// <param name="Text">本文の文字。</param>
/// <param name="Muted">控えめな文字（このあと・採点表の見出し）。</param>
/// <param name="Ink">帯・札の黒地。</param>
/// <param name="VoxelTop">罫の飾り（ボクセル）の面の上。</param>
/// <param name="VoxelBottom">罫の飾りの面の下。</param>
/// <param name="VoxelSide">罫の飾りの側面。</param>
internal sealed record OrgColors(Vector4 Accent, Vector4 AccentLight, Vector4 AccentDeep, Vector4 Text, Vector4 Muted, Vector4 Ink, Vector3 VoxelTop, Vector3 VoxelBottom, Vector3 VoxelSide)
{
    /// <summary>青コーナー（2 人目の席）の板の明るい側と濃い側。撲刀は白方。</summary>
    public Vector4 SecondCorner { get; init; } = new(0.2f, 0.42f, 0.95f, 0.94f);
    public Vector4 SecondCornerDeep { get; init; } = new(0.05f, 0.14f, 0.52f, 0.94f);
}

/// <summary>会場の歓声の大きさ（団体の違い。1 が WVC の今の音）。</summary>
/// <param name="ReactionGain">出来事への反応（歓声・どよめき・悲鳴）にかける倍率。</param>
/// <param name="AmbienceGain">地のざわめきにかける倍率。</param>
internal sealed record OrgCrowd(float ReactionGain, float AmbienceGain);

/// <summary>画面に出す団体の言葉（冒頭の決まりの帯・決まり手の言い方）。</summary>
/// <param name="OpeningRule">冒頭の決まりの帯。<c>{seconds}</c>・<c>{rounds}</c> を差し込む。</param>
/// <param name="FinishWord">K.O. にあたる決着の大きな文字（WVC「K.O.」、VFC「決着」）。</param>
/// <param name="DecisionLine">判定・引き分けで終わったときの下の行。<c>{rounds}</c> を差し込む。</param>
/// <param name="LiveTag">試合中の画面の隅の札の言葉（地上波は LIVE、深夜の有料配信は PPV）。番組の型が使う。</param>
/// <param name="Strapline">札の下の小さな 1 行（番組の性格。無ければ空）。</param>
/// <param name="IntervalSign">休みの看板の言葉（VFC「再生インターバル」。使わない番組の型は空）。</param>
/// <param name="PointWords">有効打突の審判の宣告の言葉（<c>MEN ARI</c> → 面あり。<see cref="MiniRing.PointCallHud"/>。無い言葉はそのまま出す）。</param>
/// <param name="ColdOpen">番組の冒頭に 1 行ずつ出す字幕（VFC「ノーレフェリー」…。使わない番組の型は空）。</param>
internal sealed record OrgText(string OpeningRule, string FinishWord, string DecisionLine, string LiveTag = "LIVE", string Strapline = "", string IntervalSign = "", IReadOnlyDictionary<string, string>? PointWords = null, IReadOnlyList<string>? ColdOpen = null)
{
    /// <summary>両コーナーの呼び名（赤・青の順。撲刀は赤方・白方）。null なら赤コーナー・青コーナー。</summary>
    public IReadOnlyList<string>? CornerNames { get; init; }

    /// <summary>コーナーの呼び名（日本語の画面。英語の画面は <paramref name="red"/> の色の英語）。</summary>
    public string CornerName(bool red) => CornerNames is { } names && !TvLocale.IsEnglish ? names[red ? 0 : 1] : red ? TvLocale.T("赤コーナー", "RED CORNER") : TvLocale.T("青コーナー", CornerNames is null ? "BLUE CORNER" : "WHITE CORNER");

    /// <summary>冒頭の字幕（無ければ空）。</summary>
    public IReadOnlyList<string> ColdOpenLines => ColdOpen ?? [];
}

/// <summary>台本の下書き（<see cref="TvDraft"/>）の団体ごとの言い回し。<c>{round}</c>・<c>{victim}</c>・<c>{winner}</c> を差し込む。</summary>
/// <param name="BellWord">ラウンドの合図の呼び方（「ゴング」「ホーン」）。</param>
/// <param name="FinishCall">決着のコール（K.O.・死）の頭。</param>
/// <param name="WinLine">勝者を告げる行。</param>
/// <param name="DrawLine">引き分けで終わった試合の終了の行（空なら、記録の文をそのまま言う）。</param>
/// <param name="FallenCall">倒れたときのコール（ダウンを数えない団体）。</param>
internal sealed record OrgDraft(string BellWord, string FinishCall, string WinLine, string DrawLine, string FallenCall);

/// <summary>
/// 下見の点（<see cref="TvShowRules.Drama"/>）の重み。点は次の和（WVC の値が元の式そのまま）:
/// 長く続く = <see cref="PerRound"/> × 経過ラウンド数、ダウン = <see cref="PerDown"/> × min(数, <see cref="DownCap"/>)、
/// 両者のダウン = <see cref="BothDowns"/>、K.O. = <see cref="Ko"/>（最終ラウンドなら + <see cref="KoLastRound"/>）、
/// 死 = <see cref="Death"/> + <see cref="DeathPerRound"/> × (決着ラウンド − 1)、削られていた側の逆転勝ち = <see cref="Comeback"/>、
/// 両者が深く傷む = <see cref="BothHurt"/> × min(1, 与えたダメージの小さい方 ÷ <see cref="BothHurtDamage"/>)、
/// 第 1 ラウンドの <see cref="QuickSeconds"/> より前の決着 = −<see cref="QuickPenalty"/>、引き分け = −<see cref="DrawPenalty"/>。
/// </summary>
internal sealed record DramaWeights(float PerRound, float PerDown, int DownCap, float BothDowns, float Ko, float KoLastRound, float Death, float DeathPerRound, float Comeback,
    float BothHurt, float BothHurtDamage, float QuickSeconds, float QuickPenalty, float DrawPenalty);

/// <summary>台本を書く LLM に渡す団体の紹介と語り口（プロンプトの <c>{{org}}</c>・<c>{{orgIntro}}</c>・<c>{{announcerTone}}</c>・<c>{{analystTone}}</c>）。</summary>
/// <param name="Intro">団体の紹介の行（作中の世界での団体の名前と競技）。</param>
/// <param name="AnnouncerTone">実況の語り口。</param>
/// <param name="AnalystTone">解説の語り口。</param>
/// <param name="CallThing">実況が 1 秒以内にコールする出来事の言い方（WVC「ダウン・決着」、VFC「倒れたこと・決着」。プロンプトの <c>{{callThing}}</c>）。</param>
/// <param name="CallExamples">コールの言葉の例（プロンプトの <c>{{callExamples}}</c>）。</param>
internal sealed record OrgCommentary(string Intro, string AnnouncerTone, string AnalystTone, string CallThing, string CallExamples);

/// <summary>放送席の声（<c>tools/commentary/Synthesize.ps1</c> の <c>speakers</c> の 1 話し手と同じ形）。</summary>
/// <param name="Voice">声の名前の断片（Windows の声の Id・表示名に含まれる文字。先に合った物を使う）。</param>
/// <param name="Rate">読む速さ（SSML の prosody。「+30%」）。</param>
/// <param name="Pitch">声の高さ（「+5%」）。</param>
/// <param name="Volume">音量（「+0%」）。</param>
/// <param name="Excited">声が高ぶったとき（台詞の <c>excited</c>）の速さ・高さ・音量。</param>
/// <param name="Engine">読み上げの道具（"edge" = Edge の声。空なら今までの Windows の声）。英語の放送席が使う。</param>
internal sealed record OrgVoice(IReadOnlyList<string> Voice, string Rate, string Pitch, string Volume, OrgVoiceProsody Excited, string Engine = "");

/// <summary>声の速さ・高さ・音量（高ぶったとき）。</summary>
internal sealed record OrgVoiceProsody(string Rate, string Pitch, string Volume);

/// <summary>放送席の 1 席（実況・解説）: 名前・人物の説明のファイル・席の役・声。</summary>
/// <param name="Name">呼び名（相方が呼ぶ名前。中継の字幕・声の名簿）。</param>
/// <param name="Persona">人物の説明のファイル（リポジトリの根から。経歴・役割・場だけを書く: <c>docs/LLM_CONTENT.md</c> §1）。</param>
/// <param name="Role">席の役を 1 文で（LLM への指示の頭に置く。口ぐせ・言い回しは書かない）。</param>
/// <param name="Voice">声。</param>
internal sealed record OrgSeat(string Name, string Persona, string Role, OrgVoice Voice);

/// <summary>団体の放送席（実況と解説）。台本を作る道具（<c>tools/tvshow</c>）が団体のファイルからこれを読む。</summary>
internal sealed record OrgCast(OrgSeat Announcer, OrgSeat Commentator);

/// <summary>
/// 団体の試合の決まり（ルールの値。体・物理は団体によらず同じ）: 最終ラウンドの終わりに判定するか（<see cref="MatchRules.JudgesDecision"/>）・
/// レフェリーがいるか（<see cref="BoxingCorners.Referee"/>）・場の形（<see cref="ArenaShape"/>）・
/// 傷の前線の再生（<see cref="Regrowth"/>。必ず書く: 書き忘れた団体が黙って治らなくならないように）・休みに失った武器を支給するか（<see cref="ResupplyWeapons"/>）。
/// ダウンを数えるかは <see cref="Organization.CountsDowns"/>（下書き・画面と共有）。倒れて意識を失ったまま続くと負けになる秒数は <see cref="UnconsciousCountSeconds"/>（VFC。0 なら無い）。
/// 1 ラウンドにこの数のダウンで TKO（<see cref="Organization"/> の <c>KnockdownLimit</c> = <see cref="MatchRules.KnockdownLimit"/>。0 なら無い、IVF は 3）。
/// </summary>
internal sealed record OrgMatch(bool JudgesDecision, [property: System.Text.Json.Serialization.JsonRequired] OrgRegrowth Regrowth, bool Referee, ArenaShape Arena, bool ResupplyWeapons = false,
    float ConcussionSpinScale = 1f, float LimbBendStrengthScale = 1f, int KnockdownLimit = 0, float UnconsciousCountSeconds = 0f)
{
    /// <summary>有効打突で一本を取り合う決まり（剣道の三本勝負）。null なら無い。</summary>
    public PointRules? Points { get; init; }

    /// <summary>試合場に立つ主審（撲刀。<see cref="MatchRules.Official"/>）。null ならいない。</summary>
    public OfficialSpec? Official { get; init; }

    /// <summary>場（リング）の大きさと始めの間。null なら中継の標準。</summary>
    public RingLayout? Ring { get; init; }

    /// <summary>試合で着ける防具（<see cref="BoxingCorners.Armor"/>）。</summary>
    public MiniRing.Voxels.ArmorKind Armor { get; init; }

    /// <summary>選手の服の場（<see cref="MiniRing.Attire.Wardrobe"/> の occasions。描画だけ）。null ならトランクス。</summary>
    public string? Attire { get; init; }

    /// <summary>1 ラウンドの長さ [s]。null なら中継の標準。</summary>
    public float? RoundSeconds { get; init; }

    /// <summary>ラウンドの数の決まり（剣道は本戦 + 延長）。null なら番組・リーグが選ぶ数。</summary>
    public int? Rounds { get; init; }
}

/// <summary>
/// 傷の前線の再生の値（団体のファイルの <c>match.regrowth</c>）: 前線の速さ [m/s]（<see cref="MatchRules.RegrowthSpeed"/>）・抽選の間隔 [s]
/// （<see cref="MatchRules.RegrowthTickSeconds"/>）・両者ダウンで立てない間に倍になる時間 [s]（<see cref="MatchRules.StuckDoublingSeconds"/>）。
/// </summary>
internal sealed record OrgRegrowth(float Speed, float TickSeconds, float StuckDoublingSeconds);

/// <summary>
/// 出場の条件（団体のファイルの <c>entry</c>）。条件は選手の見える物（はめる物・武器・教科書・国）だけで決め、強さの値は見ない（CLAUDE.md §1.7）。
/// </summary>
/// <param name="Gear">団体が着けさせるはめる物（IVF はグローブ）。null なら選手のはめる物のまま。</param>
/// <param name="Weapons">武器を握った選手が出られるか。</param>
/// <param name="Textbooks">出られる教科書（スタイル）の名前。null なら何でも。</param>
/// <param name="WeighIn">前日計量をするか。true なら、大会の階級の上限を計量の体重が超えた選手は失格（<c>CampaignLadder.Check</c>）。false なら体重は発表だけ。</param>
/// <param name="Wears">出られるはめる物の一覧（<paramref name="Gear"/> を着けさせない団体で、硬い物を断つとき）。null なら何でも。</param>
/// <param name="Issue">団体が全員に渡す武器（撲刀の木刀・真剣）。選手の武器は置いて来るので、武器の選手も素手の選手も出られる。null なら渡さない。</param>
/// <param name="Forms">使ってよい武器の型の名前（<paramref name="Issue"/> の武器の教科書の型。ほかの型は選ばない）。null なら教科書のまま。</param>
internal sealed record OrgEntry(MiniRing.Weapons.HandWear? Gear, bool Weapons, IReadOnlyList<string>? Textbooks, bool WeighIn = false,
    IReadOnlyList<MiniRing.Weapons.HandWear>? Wears = null, MiniRing.Weapons.WeaponKind? Issue = null, IReadOnlyList<string>? Forms = null)
{
    /// <summary>
    /// 渡す武器 <see cref="Issue"/> の教科書への差分（型の重み <c>TechniqueWeights</c>・狙いの補正 <c>Forms</c>。入力の側だけ）。同じ武器をほかの団体で握る選手には効かない。
    /// null なら武器の教科書のまま。
    /// </summary>
    public System.Text.Json.Nodes.JsonObject? WeaponBot { get; init; }

    /// <summary>二刀の選手（<see cref="MiniRing.Characters.FighterCharacter.OffWeapon"/>）の左手に渡す短い武器。null なら二刀を認めない（<see cref="Issue"/> の両手持ちになる）。</summary>
    public MiniRing.Weapons.WeaponKind? OffIssue { get; init; }

    /// <summary>出られる国の id（国の表 <c>countries.json</c>。全日本撲刀選手権大会は日本だけ）。null なら国を問わない。</summary>
    public IReadOnlyList<string>? Countries { get; init; }
}

/// <summary>階級か部門（団体のファイルの <c>divisions</c>。体重の階級は軽い順、部門は並びの先が本籍: <see cref="OrgBouts.DivisionOf"/>）。</summary>
/// <param name="Id">階級の id（王座の記録が引く）。</param>
/// <param name="Name">画面と実況の名前（「ミドル級」「無差別級」）。</param>
/// <param name="LimitKg">体重の上限 [kg]（その値ちょうどまで入る。実物の階級は 0.1 kg 刻み: ライト級 61.2 など）。null なら上限なし（最も重い階級・無差別級）。</param>
internal sealed record OrgDivision(string Id, string Name, float? LimitKg)
{
    /// <summary>この階級に入る最も重い整数の体重 [kg]（体重を kg で選ぶ画面の上限。作った体の計量の体重 <see cref="MiniRing.Characters.CharacterProfile.ScaleWeightOf"/> はちょうどその kg）。上限なしは null。</summary>
    public int? MaxWholeKg => LimitKg is { } limit ? (int)MathF.Floor(limit + 1e-4f) : null;

    /// <summary>画面の上限の書き方（61.2・73 のように、整数なら小数を付けない）。</summary>
    public static string KgText(float kg) => kg.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>王座と試合の呼び方（<c>{org}</c>・<c>{division}</c> を差し込む）。</summary>
/// <param name="Belt">王座の名前（「{org} {division}王座」）。</param>
/// <param name="TitleBout">王者が出る試合の見出し（「{division}タイトルマッチ」）。</param>
/// <param name="Bout">王者が出ない試合の見出し（「{division}」。空なら出さない）。</param>
internal sealed record OrgTitles(string Belt, string TitleBout, string Bout);

/// <summary>ランキングの付け方（団体のファイルの <c>ranking</c>）。</summary>
/// <param name="MembersOnly">true なら所属（キャラの <c>org</c>）の選手だけを順位に入れる。false なら出場の条件を満たす名簿の全員（計量で振り分ける）。</param>
/// <param name="Win">勝ちの点。</param>
/// <param name="Draw">引き分けの点。</param>
/// <param name="FinishBonus">判定でなく倒して勝ったときに足す点。</param>
internal sealed record OrgRanking(bool MembersOnly, float Win, float Draw, float FinishBonus);

/// <summary>
/// 中継の主催団体（<c>games/MiniRing.Arena/Orgs/&lt;id&gt;.json</c>、2026-11-18）。画面の色と名前・紋章・ラウンドの合図の音・会場の雰囲気・
/// 台本の資料と下書きの言い回し・下見の点数の重みを、コードの分岐ではなく値で切り替える（CLAUDE.md §1.3・§1.8 と同じ考え方）。
/// 体・物理・材料は団体によらず同じで、違うのは中継の見せ方（と、試合の決まり・場の形は別の仕組み）。
/// </summary>
internal sealed record Organization(string Id, string Name, string LogoText, string Sport, string Emblem, OrgColors Colors, ArenaMood ArenaMood, string Bell, OrgCrowd Crowd, bool CountsDowns,
    OrgText Text, IReadOnlyList<string> RulesSheet, OrgDraft Draft, IReadOnlyList<string> CallWords, DramaWeights Drama, OrgCommentary Commentary, OrgMatch Match, string Show, OrgCast Cast,
    OrgEntry Entry, IReadOnlyList<OrgDivision> Divisions, OrgTitles Titles, OrgRanking Ranking, IReadOnlyList<string>? ShowSkip = null)
{
    /// <summary>
    /// 番組の型の試合の前の場面のうち、この団体では流さないもの（場面の出来事の種類 <see cref="ShowScene.EventType"/>。団体のファイルの <c>showSkip</c>）。
    /// 同じ型を使う団体で、紹介の板の重なりを外す（IVF は紋章のタイトルの板だけを残す、2026-11-25 ユーザーの指定）。
    /// </summary>
    public IReadOnlyList<string> SkippedScenes => ShowSkip ?? [];

    /// <summary>体重の階級制か（上限のある階級がある）。階級制なら、違う階級の選手どうしの試合は組めない。</summary>
    public bool HasWeightClasses => Divisions.Any(d => d.LimitKg is not null);

    /// <summary>席の分かれる団体か（体重の階級か、決まりの違う部門が 2 つ以上）。王座とランキングは <see cref="Divisions"/> ごと。</summary>
    public bool HasDivisions => Divisions.Count > 1;

    /// <summary>
    /// 部門ごとに決まりの違う団体の、部門の決まりを重ねた団体（団体のファイルの <c>divisionRules</c>: 部門の id → 団体のファイルへ重ねる差分）。
    /// 決まりの分かれない団体は空。
    /// </summary>
    public IReadOnlyDictionary<string, Organization> Variants { get; init; } = new Dictionary<string, Organization>();

    /// <summary>この団体が部門の決まりを重ねた物なら、その部門（<see cref="In"/> の結果）。団体そのものなら null。</summary>
    public OrgDivision? Section { get; init; }

    /// <summary>画面の呼び名（「VFC」、部門の決まりを重ねた団体なら「WVC 総合格闘技部門」）。</summary>
    public string Title => Section is { } section ? $"{LogoText} {section.Name}" : LogoText;

    /// <summary>試合を選ぶ画面の並び: 決まりの違う部門があれば部門ごと、無ければこの団体 1 つ。</summary>
    public IReadOnlyList<Organization> Sections => Variants.Count > 0 && Section is null ? [.. Divisions.Select(In)] : [this];

    /// <summary>部門 <paramref name="division"/> の決まりを重ねた団体（出場の条件・試合の決まり・画面の言葉）。部門で変わらなければこの団体。</summary>
    public Organization In(OrgDivision division)
    {
        ArgumentNullException.ThrowIfNull(division);
        return Variants.GetValueOrDefault(division.Id) ?? this;
    }

    /// <summary>体重 <paramref name="weightKg"/> の入る階級（上限がその体重以上の、いちばん軽い階級）。選手の席は <see cref="OrgBouts.DivisionOf"/> で引く。</summary>
    public OrgDivision DivisionOf(float weightKg) => Divisions.First(d => d.LimitKg is not { } limit || weightKg <= limit);

    /// <summary>階級を id で引く。</summary>
    public OrgDivision Division(string id)
        => Divisions.FirstOrDefault(d => d.Id == id) ?? throw new ArgumentException($"{LogoText} に階級 '{id}' はありません（{string.Join(", ", Divisions.Select(d => d.Id))}）。", nameof(id));

    /// <summary>王座の名前（「IVF ミドル級王座」）。</summary>
    public string BeltName(OrgDivision division) => Fill(Titles.Belt, division);

    /// <summary>試合の見出し（王者が出るなら「ミドル級タイトルマッチ」、出ないなら「ミドル級」。空もある）。</summary>
    public string BoutName(OrgDivision division, bool titleBout) => Fill(titleBout ? Titles.TitleBout : Titles.Bout, division);

    private string Fill(string format, OrgDivision division)
    {
        ArgumentNullException.ThrowIfNull(division);
        return format.Replace("{org}", LogoText, StringComparison.Ordinal).Replace("{division}", division.Name, StringComparison.Ordinal).Trim();
    }

    /// <summary>既定の団体の id。</summary>
    public const string DefaultId = "wvc";

    /// <summary>既定の団体（WVC。今の中継と同じ見た目・出力）。</summary>
    public static Organization Default => Organizations.Get(DefaultId);

    /// <summary>引数・記録の id から団体を引く。null・空なら <see cref="Default"/>。</summary>
    public static Organization Of(string? id) => string.IsNullOrWhiteSpace(id) ? Default : Organizations.Get(id);
}

/// <summary>団体の一覧（組み込みの <c>Orgs/*.json</c>）と、ファイルの読み込み・検査。</summary>
internal static class Organizations
{
    private const string Prefix = "MiniRing.Arena.Orgs.";

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<IReadOnlyDictionary<string, Organization>>> LoadedByLanguage = new();

    private static IReadOnlyDictionary<string, Organization> LoadBuiltIn(string language)
    {
        var assembly = typeof(Organizations).Assembly;
        var files = new List<(string FileName, string Json)>();
        foreach (var resource in assembly.GetManifestResourceNames()
                     .Where(n => n.StartsWith(Prefix, StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal))
                     .Order(StringComparer.Ordinal))
        {
            using var stream = assembly.GetManifestResourceStream(resource)!;
            using var reader = new StreamReader(stream);
            files.Add((resource[Prefix.Length..], reader.ReadToEnd()));
        }

        return files.Count == 0
            ? throw new InvalidOperationException($"組み込みの団体のファイル {Prefix}*.json が 1 つもありません（MiniRing.Arena.csproj の EmbeddedResource）。")
            : FromFiles(files, language);
    }

    /// <summary>指定した言語の全団体（言語ごとに 1 回だけ読む。<c>locales.&lt;言語&gt;</c> が本体に重なる）。</summary>
    public static IReadOnlyDictionary<string, Organization> ForLanguage(string language)
        => LoadedByLanguage.GetOrAdd(MiniRing.DisplayLanguage.Validate(language), l => new Lazy<IReadOnlyDictionary<string, Organization>>(() => LoadBuiltIn(l))).Value;

    /// <summary>全団体（id → 団体。いまの表示言語 <see cref="MiniRing.DisplayLanguage.Current"/> で）。</summary>
    public static IReadOnlyDictionary<string, Organization> All => ForLanguage(MiniRing.DisplayLanguage.Current);

    /// <summary>id から探す。無ければ、ある id を書いた例外。</summary>
    public static Organization Get(string id)
        => All.TryGetValue(id, out var org) ? org : throw new ArgumentException($"団体 '{id}' はありません（{string.Join(", ", All.Keys.Order(StringComparer.Ordinal))}）。", nameof(id));

    /// <summary>紋章の id（<c>emblem</c>）の一覧。ファイルの検査に使う。</summary>
    public static IReadOnlyList<string> EmblemIds => Emblems.Ids;

    /// <summary>番組の型の id（<c>show</c>）の一覧。ファイルの検査に使う。</summary>
    public static IReadOnlyList<string> ShowIds => ShowFormats.Ids;

    /// <summary>ラウンドの合図の音の id（<c>bell</c>）の一覧。ファイルの検査に使う。</summary>
    public static readonly IReadOnlyList<string> BellIds = MiniRing.Audio.BellSound.Ids;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    /// <summary>団体のファイル（ファイル名と JSON の組）から読んで検査する。足りない欄・型違い・範囲外・id とファイル名の食い違いは、どのファイルのどの欄かを書いた例外で止める。</summary>
    public static IReadOnlyDictionary<string, Organization> FromFiles(IEnumerable<(string FileName, string Json)> files, string language = MiniRing.DisplayLanguage.Japanese)
    {
        ArgumentNullException.ThrowIfNull(files);
        var result = new Dictionary<string, Organization>(StringComparer.Ordinal);
        foreach (var (fileName, json) in files)
        {
            ArgumentNullException.ThrowIfNull(json);
            Organization org;
            try
            {
                org = Read(MiniRing.LocaleOverlay.Apply(json, language));
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException($"団体のファイル {fileName} が読めません: {ex.Message}", ex);
            }
            catch (InvalidDataException ex)
            {
                throw new InvalidDataException($"団体のファイル {fileName}: {ex.Message}", ex);
            }

            try
            {
                if (Path.GetFileNameWithoutExtension(fileName) != org.Id)
                {
                    throw new InvalidDataException($"ファイル名 {fileName} と id '{org.Id}' が違います（<id>.json にしてください）。");
                }

                if (!result.TryAdd(org.Id, org))
                {
                    throw new InvalidDataException($"id '{org.Id}' が重複しています。");
                }
            }
            catch (InvalidDataException ex)
            {
                throw new InvalidDataException($"団体のファイル {fileName}: {ex.Message}", ex);
            }
        }

        return result.Count == 0 ? throw new InvalidDataException("団体のファイルがありません。") : result;
    }

    /// <summary>1 つの団体を読む。<c>divisionRules</c> があれば、部門ごとに差分を本体へ重ねて読み直し（検査も同じ）、<see cref="Organization.Variants"/> に持たせる。</summary>
    private static Organization Read(string json)
    {
        var node = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })?.AsObject()
            ?? throw new InvalidDataException("ファイルが空です。");
        var rules = node["divisionRules"]?.AsObject();
        node.Remove("divisionRules");
        Organization Of(JsonObject from) => (JsonSerializer.Deserialize<Dto>(from.ToJsonString(), Options) ?? throw new InvalidDataException("ファイルが空です。")).ToOrganization();
        var org = Of(node);
        if (rules is null)
        {
            return org;
        }

        var variants = new Dictionary<string, Organization>(StringComparer.Ordinal);
        foreach (var (id, diff) in rules)
        {
            if (org.Divisions.All(d => d.Id != id))
            {
                throw new InvalidDataException($"divisionRules の '{id}' は divisions にありません（{string.Join(", ", org.Divisions.Select(d => d.Id))}）。");
            }

            var merged = node.DeepClone().AsObject();
            MiniRing.LocaleOverlay.Merge(merged, diff?.AsObject() ?? throw new InvalidDataException($"divisionRules.{id} は団体のファイルへ重ねる差分のオブジェクトにしてください。"));
            try
            {
                variants[id] = Of(merged) with { Variants = variants, Section = org.Divisions.First(d => d.Id == id) };
            }
            catch (Exception ex) when (ex is JsonException or InvalidDataException)
            {
                throw new InvalidDataException($"divisionRules.{id}: {ex.Message}", ex);
            }

            if (variants[id].Id != org.Id || !variants[id].Divisions.SequenceEqual(org.Divisions))
            {
                throw new InvalidDataException($"divisionRules.{id}: id と divisions は部門で変えられません。");
            }
        }

        return org with { Variants = variants };
    }

    private sealed class Dto
    {
        public required string Id { get; init; }
        public required string Name { get; init; }
        public required string LogoText { get; init; }
        public required string Sport { get; init; }
        public required string Emblem { get; init; }
        public required ColorsDto Colors { get; init; }
        public required ArenaMood ArenaMood { get; init; }
        public required string Bell { get; init; }
        public required CrowdDto Crowd { get; init; }
        public required bool CountsDowns { get; init; }
        public required TextDto Text { get; init; }
        public required string[] RulesSheet { get; init; }
        public required DraftDto Draft { get; init; }
        public required LintDto Lint { get; init; }
        public required DramaDto Drama { get; init; }
        public required CommentaryDto Commentary { get; init; }
        public required OrgMatch Match { get; init; }
        public required string Show { get; init; }
        public required CastDto Cast { get; init; }
        public required EntryDto Entry { get; init; }
        public required OrgDivision[] Divisions { get; init; }
        public required OrgTitles Titles { get; init; }
        public required OrgRanking Ranking { get; init; }
        public string[]? ShowSkip { get; init; }

        public Organization ToOrganization()
        {
            Need(Id, "id");
            if (!Id.All(ch => ch is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '_'))
            {
                throw new InvalidDataException($"id '{Id}' は小文字・数字・-・_ だけにしてください。");
            }

            if (!(float.IsFinite(Match.UnconsciousCountSeconds) && Match.UnconsciousCountSeconds >= 0f))
            {
                throw new InvalidDataException("match.unconsciousCountSeconds は 0 以上の有限の値にしてください（倒れて意識を失ったまま続くとその選手の負けになる秒数。0 なら無い）。");
            }

            if (Match.Regrowth is not { } regrowth || !(regrowth.Speed >= 0f && regrowth.TickSeconds > 0f && regrowth.StuckDoublingSeconds >= 0f))
            {
                throw new InvalidDataException("match.regrowth は speed ≥ 0・tickSeconds > 0・stuckDoublingSeconds ≥ 0 にしてください。");
            }

            Need(Name, "name");
            Need(LogoText, "logoText");
            Need(Sport, "sport");
            if (!EmblemIds.Contains(Emblem))
            {
                throw new InvalidDataException($"emblem '{Emblem}' は知りません（{string.Join(", ", EmblemIds)}）。");
            }

            if (!ShowIds.Contains(Show))
            {
                throw new InvalidDataException($"show '{Show}' は知りません（{string.Join(", ", ShowIds)}）。");
            }

            if (ShowSkip is { } skip && ShowFormats.UnknownScenes(Show, skip) is { Count: > 0 } unknown)
            {
                throw new InvalidDataException($"showSkip の '{string.Join("', '", unknown)}' は番組の型 '{Show}' の場面にありません（{string.Join(", ", ShowFormats.SceneTypes(Show))}）。");
            }

            if (!BellIds.Contains(Bell))
            {
                throw new InvalidDataException($"bell '{Bell}' は知りません（{string.Join(", ", BellIds)}）。");
            }

            ArenaMood.Validate();
            if (Match.KnockdownLimit < 0)
            {
                throw new InvalidDataException("match.knockdownLimit は 0 以上にしてください（0 = 無し）。");
            }

            if (Match.Attire is { } attire && !MiniRing.Attire.Wardrobe.Shipped.Occasions.Contains(attire))
            {
                throw new ArgumentException($"match.attire の場 {attire} が wardrobe.json にありません。");
            }

            if (Match.RoundSeconds is <= 0f || Match.Rounds is < 1)
            {
                throw new InvalidDataException("match.roundSeconds は正、match.rounds は 1 以上にしてください（書かなければ中継の標準）。");
            }

            try
            {
                Match.Points?.Validate();
                Match.Ring?.Validated();
            }
            catch (ArgumentException ex)
            {
                throw new InvalidDataException($"match: {ex.Message}", ex);
            }

            ValidateDivisions(Divisions);
            Need(Titles?.Belt, "titles.belt");
            Need(Titles?.TitleBout, "titles.titleBout");
            if (Titles!.Bout is null)
            {
                throw new InvalidDataException("titles.bout がありません（出さないなら空の文字にしてください）。");
            }

            if (Ranking is null || !float.IsFinite(Ranking.Win) || !float.IsFinite(Ranking.Draw) || !float.IsFinite(Ranking.FinishBonus)
                || Ranking.Win <= Ranking.Draw || Ranking.Draw < 0f || Ranking.FinishBonus < 0f)
            {
                throw new InvalidDataException("ranking は 勝ち > 引き分け ≥ 0、finishBonus ≥ 0 の有限値にしてください。");
            }
            if (RulesSheet.Length == 0 || RulesSheet.Any(string.IsNullOrWhiteSpace))
            {
                throw new InvalidDataException("rulesSheet は空でない文の並びにしてください。");
            }

            if (Lint.CallWords is not { Length: > 0 } || Lint.CallWords.Any(string.IsNullOrWhiteSpace))
            {
                throw new InvalidDataException("lint.callWords は空でない言葉の並びにしてください。");
            }

            return new Organization(Id, Name, LogoText, Sport, Emblem, Colors.ToColors(), ArenaMood, Bell, Crowd.ToCrowd(), CountsDowns, Text.ToText(), RulesSheet, Draft.ToDraft(), Lint.CallWords,
                Drama.ToWeights(), Commentary.ToCommentary(), Match, Show, Cast.ToCast(),
                Entry.ToEntry(), Divisions, Titles, Ranking, ShowSkip);
        }
    }

    private sealed class ColorsDto
    {
        public required float[] Accent { get; init; }
        public required float[] AccentLight { get; init; }
        public required float[] AccentDeep { get; init; }
        public required float[] Text { get; init; }
        public required float[] Muted { get; init; }
        public required float[] Ink { get; init; }
        public required float[] VoxelTop { get; init; }
        public required float[] VoxelBottom { get; init; }
        public required float[] VoxelSide { get; init; }
        public float[]? SecondCorner { get; init; }
        public float[]? SecondCornerDeep { get; init; }

        public OrgColors ToColors() => new OrgColors(Rgba(Accent, "colors.accent"), Rgba(AccentLight, "colors.accentLight"), Rgba(AccentDeep, "colors.accentDeep"), Rgba(Text, "colors.text"),
            Rgba(Muted, "colors.muted"), Rgba(Ink, "colors.ink"), Rgb(VoxelTop, "colors.voxelTop"), Rgb(VoxelBottom, "colors.voxelBottom"), Rgb(VoxelSide, "colors.voxelSide")) is var colors && SecondCorner is { } second
            ? colors with { SecondCorner = Rgba(second, "colors.secondCorner"), SecondCornerDeep = Rgba(SecondCornerDeep ?? second, "colors.secondCornerDeep") } : colors;
    }

    private sealed class EntryDto
    {
        public string? Gear { get; init; }
        public required bool Weapons { get; init; }
        public string[]? Textbooks { get; init; }
        public bool WeighIn { get; init; }
        public string[]? Wears { get; init; }
        public string? Issue { get; init; }
        public string? OffIssue { get; init; }
        public string[]? Forms { get; init; }
        public System.Text.Json.Nodes.JsonObject? WeaponBot { get; init; }
        public string[]? Countries { get; init; }

        private static MiniRing.Weapons.HandWear Wear(string name, string field)
        {
            try
            {
                return MiniRing.Weapons.HandWears.Parse(name);
            }
            catch (ArgumentException ex)
            {
                throw new InvalidDataException($"{field} '{name}' は知りません（{MiniRing.Weapons.HandWears.Names}）。", ex);
            }
        }

        public OrgEntry ToEntry()
        {
            MiniRing.Weapons.HandWear? gear = Gear is null ? null : Wear(Gear, "entry.gear");
            if (Wears is { Length: 0 } || (Wears is not null && Gear is not null))
            {
                throw new InvalidDataException("entry.wears は 1 つ以上の並びにし、entry.gear（着けさせる物）と両方は書かないでください。");
            }

            if (WeaponBot is not null && Issue is null)
            {
                throw new InvalidDataException("entry.weaponBot は entry.issue（渡す武器）の教科書への差分なので、issue と一緒に書いてください。");
            }

            if (Forms is not null && Issue is null)
            {
                throw new InvalidDataException("entry.forms は entry.issue（渡す武器）の型の名前なので、issue と一緒に書いてください。");
            }

            if (OffIssue is not null && Issue is null)
            {
                throw new InvalidDataException("entry.offIssue（二刀の左手の武器）は entry.issue（渡す武器）と一緒に書いてください。");
            }

            MiniRing.Weapons.WeaponKind? issue = null;
            if (Issue is not null)
            {
                try
                {
                    issue = MiniRing.Characters.CharacterRoster.ParseWeaponName(Issue);
                    MiniRing.Bots.FormSwordsman.CheckTechniqueNames(issue, Forms?.ToDictionary(f => f, _ => 0f), null);
                    _ = MiniRing.Bots.WeaponEducation.Resolve(issue, WeaponBot); // 差分の鍵・型の名前・値の範囲
                }
                catch (Exception ex) when (ex is ArgumentException or InvalidDataException)
                {
                    throw new InvalidDataException($"entry.issue・entry.forms・entry.weaponBot: {ex.Message}", ex);
                }
            }

            if (Textbooks is { } books && (books.Length == 0 || books.Any(b => !MiniRing.Bots.BotCatalog.Styles.Any(s => s.Name == b))))
            {
                throw new InvalidDataException($"entry.textbooks は BotCatalog のスタイルの名前の並びにしてください（{string.Join(", ", MiniRing.Bots.BotCatalog.Styles.Select(s => s.Name))}）。何でもよければ書かない。");
            }

            if (Countries is { } countries && (countries.Length == 0 || countries.Any(c => !MiniRing.Characters.CharacterRoster.Countries.ContainsKey(c))))
            {
                throw new InvalidDataException($"entry.countries は国の表の id の並びにしてください（{string.Join(", ", MiniRing.Characters.CharacterRoster.Countries.Keys)}）。国を問わなければ書かない。");
            }

            // null の欄は「差分なし」= 渡す武器の教科書のまま（部門の決まりが、団体の差分を外すのに使う。null のまま重ねると教科書の値まで消える）。
            var weaponBot = WeaponBot is null ? null : new System.Text.Json.Nodes.JsonObject(WeaponBot.Where(p => p.Value is not null).Select(p => KeyValuePair.Create(p.Key, p.Value?.DeepClone())));
            return new OrgEntry(gear, Weapons, Textbooks, WeighIn, Wears is null ? null : [.. Wears.Select(w => Wear(w, "entry.wears"))], issue, Forms) { WeaponBot = weaponBot, Countries = Countries, OffIssue = OffIssue is null ? null : MiniRing.Characters.CharacterRoster.ParseWeaponName(OffIssue) };
        }
    }

    /// <summary>階級は 1 つ以上・id が重ならない。体重の階級なら軽い順で上限なしは最後の 1 つだけ、部門なら全部が上限なし。</summary>
    private static void ValidateDivisions(OrgDivision[]? divisions)
    {
        if (divisions is not { Length: > 0 })
        {
            throw new InvalidDataException("divisions は 1 つ以上の階級にしてください（階級の無い団体は上限なしの 1 つ）。");
        }

        var weighed = divisions.Any(d => d.LimitKg is not null);
        for (var i = 0; i < divisions.Length; i++)
        {
            var d = divisions[i];
            Need(d.Id, $"divisions[{i}].id");
            Need(d.Name, $"divisions[{i}].name");
            if (divisions.Take(i).Any(o => o.Id == d.Id))
            {
                throw new InvalidDataException($"divisions の id '{d.Id}' が重複しています。");
            }

            var last = i == divisions.Length - 1;
            if (weighed && last != d.LimitKg is null)
            {
                throw new InvalidDataException("divisions は最後の 1 つだけを上限なし（limitKg: null）にしてください（どの体重もどこかの階級に入るように）。");
            }

            if (d.LimitKg is { } limit && (limit <= 0 || (i > 0 && divisions[i - 1].LimitKg >= limit)))
            {
                throw new InvalidDataException($"divisions[{i}].limitKg {limit} は正で、軽い順（前の階級より重い）にしてください。");
            }
        }
    }

    private sealed class CrowdDto
    {
        public required float ReactionGain { get; init; }
        public required float AmbienceGain { get; init; }

        public OrgCrowd ToCrowd()
        {
            Positive(ReactionGain, "crowd.reactionGain");
            Positive(AmbienceGain, "crowd.ambienceGain");
            return new OrgCrowd(ReactionGain, AmbienceGain);
        }
    }

    private sealed class TextDto
    {
        public required string OpeningRule { get; init; }
        public required string FinishWord { get; init; }
        public required string DecisionLine { get; init; }
        public string? LiveTag { get; init; }
        public string? Strapline { get; init; }
        public string? IntervalSign { get; init; }
        public Dictionary<string, string>? PointWords { get; init; }
        public List<string>? ColdOpen { get; init; }
        public string[]? CornerNames { get; init; }

        public OrgText ToText() => new(Need(OpeningRule, "text.openingRule"), Need(FinishWord, "text.finishWord"), Need(DecisionLine, "text.decisionLine"),
            string.IsNullOrWhiteSpace(LiveTag) ? "LIVE" : LiveTag, Strapline ?? "", IntervalSign ?? "", PointWords, ColdOpen?.Where(l => !string.IsNullOrWhiteSpace(l)).ToList() ?? [])
        {
            CornerNames = CornerNames is null or { Length: 2 } ? CornerNames : throw new InvalidDataException("text.cornerNames は 2 つ（赤・青の席の順）にしてください。"),
        };
    }

    private sealed class DraftDto
    {
        public required string BellWord { get; init; }
        public required string FinishCall { get; init; }
        public required string WinLine { get; init; }
        public required string DrawLine { get; init; }
        public required string FallenCall { get; init; }

        public OrgDraft ToDraft() => new(Need(BellWord, "draft.bellWord"), Need(FinishCall, "draft.finishCall"), Need(WinLine, "draft.winLine"), DrawLine ?? "", Need(FallenCall, "draft.fallenCall"));
    }

    private sealed class LintDto
    {
        public required string[] CallWords { get; init; }
    }

    private sealed class DramaDto
    {
        public required float PerRound { get; init; }
        public required float PerDown { get; init; }
        public required int DownCap { get; init; }
        public required float BothDowns { get; init; }
        public required float Ko { get; init; }
        public required float KoLastRound { get; init; }
        public required float Death { get; init; }
        public required float DeathPerRound { get; init; }
        public required float Comeback { get; init; }
        public required float BothHurt { get; init; }
        public required float BothHurtDamage { get; init; }
        public required float QuickSeconds { get; init; }
        public required float QuickPenalty { get; init; }
        public required float DrawPenalty { get; init; }

        public DramaWeights ToWeights()
        {
            foreach (var (name, value) in new[]
            {
                ("perRound", PerRound), ("perDown", PerDown), ("bothDowns", BothDowns), ("ko", Ko), ("koLastRound", KoLastRound), ("death", Death), ("deathPerRound", DeathPerRound),
                ("comeback", Comeback), ("bothHurt", BothHurt), ("quickSeconds", QuickSeconds), ("quickPenalty", QuickPenalty), ("drawPenalty", DrawPenalty),
            })
            {
                if (!float.IsFinite(value) || value < 0f)
                {
                    throw new InvalidDataException($"drama.{name} は 0 以上の有限値にしてください（減点の重み quickPenalty・drawPenalty も正の値で書く）。");
                }
            }

            if (DownCap < 0)
            {
                throw new InvalidDataException("drama.downCap は 0 以上にしてください。");
            }

            Positive(BothHurtDamage, "drama.bothHurtDamage");
            return new DramaWeights(PerRound, PerDown, DownCap, BothDowns, Ko, KoLastRound, Death, DeathPerRound, Comeback, BothHurt, BothHurtDamage, QuickSeconds, QuickPenalty, DrawPenalty);
        }
    }

    private sealed class CommentaryDto
    {
        public required string Intro { get; init; }
        public required string AnnouncerTone { get; init; }
        public required string AnalystTone { get; init; }
        public required string CallThing { get; init; }
        public required string CallExamples { get; init; }

        public OrgCommentary ToCommentary() => new(Need(Intro, "commentary.intro"), Need(AnnouncerTone, "commentary.announcerTone"), Need(AnalystTone, "commentary.analystTone"),
            Need(CallThing, "commentary.callThing"), Need(CallExamples, "commentary.callExamples"));
    }

    private sealed class CastDto
    {
        public required SeatDto Announcer { get; init; }
        public required SeatDto Commentator { get; init; }

        public OrgCast ToCast() => new(Announcer.ToSeat("cast.announcer"), Commentator.ToSeat("cast.commentator"));
    }

    private sealed class SeatDto
    {
        public required string Name { get; init; }
        public required string Persona { get; init; }
        public required string Role { get; init; }
        public required VoiceDto Voice { get; init; }

        public OrgSeat ToSeat(string field) => new(Need(Name, $"{field}.name"), Need(Persona, $"{field}.persona"), Need(Role, $"{field}.role"), Voice.ToVoice($"{field}.voice"));
    }

    private sealed class VoiceDto
    {
        public required string[] Voice { get; init; }
        public required string Rate { get; init; }
        public required string Pitch { get; init; }
        public required string Volume { get; init; }
        public required ProsodyDto Excited { get; init; }
        public string? Engine { get; init; }

        public OrgVoice ToVoice(string field)
        {
            if (Voice is not { Length: > 0 } || Voice.Any(string.IsNullOrWhiteSpace))
            {
                throw new InvalidDataException($"{field}.voice は空でない声の名前の断片の並びにしてください。");
            }

            return new OrgVoice(Voice, Percent(Rate, $"{field}.rate"), Pitch(Pitch, $"{field}.pitch"), Percent(Volume, $"{field}.volume"), Excited.ToProsody($"{field}.excited"), Engine ?? "");
        }
    }

    private sealed class ProsodyDto
    {
        public required string Rate { get; init; }
        public required string Pitch { get; init; }
        public required string Volume { get; init; }

        public OrgVoiceProsody ToProsody(string field) => new(Percent(Rate, $"{field}.rate"), Pitch(Pitch, $"{field}.pitch"), Percent(Volume, $"{field}.volume"));
    }

    /// <summary>声の高さ（割合「+5%」か、Edge の声の Hz「+6Hz」）。</summary>
    private static string Pitch(string? value, string field)
        => value is not null && System.Text.RegularExpressions.Regex.IsMatch(value, @"^[+-]\d{1,3}(%|Hz)$")
            ? value
            : throw new InvalidDataException($"{field} は「+5%」「-2%」「+6Hz」のように符号つきの割合か Hz にしてください（{value}）。");

    /// <summary>SSML の prosody の割合（「+30%」「-2%」）。</summary>
    private static string Percent(string? value, string field)
        => value is not null && System.Text.RegularExpressions.Regex.IsMatch(value, @"^[+-]\d{1,3}%$")
            ? value
            : throw new InvalidDataException($"{field} は「+30%」「-2%」の形で書いてください（{value}）。");

    private static string Need(string? value, string field)
        => string.IsNullOrWhiteSpace(value) ? throw new InvalidDataException($"{field} がありません（空です）。") : value;

    private static void Positive(float value, string field)
    {
        if (!float.IsFinite(value) || value <= 0f)
        {
            throw new InvalidDataException($"{field} は正の有限値にしてください。");
        }
    }

    private static Vector4 Rgba(float[] value, string field)
    {
        if (value is not { Length: 3 or 4 } || value.Any(v => !float.IsFinite(v) || v is < 0f or > 1f))
        {
            throw new InvalidDataException($"{field} は 0〜1 の有限値 3 つ（RGB）か 4 つ（RGBA）で指定してください。");
        }

        return new Vector4(value[0], value[1], value[2], value.Length == 4 ? value[3] : 1f);
    }

    private static Vector3 Rgb(float[] value, string field)
    {
        var rgba = Rgba(value, field);
        return new Vector3(rgba.X, rgba.Y, rgba.Z);
    }
}
