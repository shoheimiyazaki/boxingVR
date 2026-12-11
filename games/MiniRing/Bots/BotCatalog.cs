namespace MiniRing.Bots;

/// <summary>
/// 名前で選べるボットの一覧。<c>legacy</c> は最初の単純な CPU（<see cref="AiControl"/>）で、改善の基準線として残す。
/// ほかはボクシングの代表的なスタイル。改善（docs/BOT_PDCA.md）の結果は <c>champion</c> に反映する。
/// </summary>
public static class BotCatalog
{
    public const string Legacy = "legacy";

    /// <summary>ゲームの CPU に使うボット。</summary>
    public const string DefaultCpu = "champion";

    /// <summary>バランス型（ボクサーパンチャー）: ジャブで組み立てて 1-2-3、守りも一通り。</summary>
    public static BotStyle Boxer { get; } = LoadEmbedded("MiniRing.Bots.boxer.json");

    /// <summary>アウトボクサー: 遠い間合いからジャブ、打ったら離れる、回る、スウェーとバックステップで外す。</summary>
    public static BotStyle OutBoxer { get; } = LoadEmbedded("MiniRing.Bots.outboxer.json");

    /// <summary>
    /// インファイター（スウォーマー）: 頭を振りながら詰め、胴とフックの連打。攻めの値は最初の手書きのまま、守りは回避編で磨いた
    /// 回避技（ウィービング・ダッキング・ローリング・インサイドスリップなど）と、回避しながら打つカウンターの表を持つ。
    /// 回避の間合いで戦うスタイルなので、磨いた回避がいちばん効いた（勝率 6% → 14%、元の版に 6-1-3。docs/BOT_PDCA.md 回避編）。
    /// 値が多いので JSON（Bots/swarmer.json）を組み込んで読む。
    /// </summary>
    public static BotStyle Swarmer { get; } = LoadEmbedded("MiniRing.Bots.swarmer.json");

    /// <summary>カウンターパンチャー: 手数は少なく、守り切ってから打ち返す。</summary>
    public static BotStyle Counter { get; } = LoadEmbedded("MiniRing.Bots.counter.json");

    /// <summary>スラッガー: 守りは薄く、大きなフック・アッパー・オーバーハンドで倒しに行く。</summary>
    public static BotStyle Slugger { get; } = LoadEmbedded("MiniRing.Bots.slugger.json");

    /// <summary>
    /// ジャブ連打のアウトボクサー（docs/BOT_PDCA.md のサイクル 5 で outboxer から自動調整した tuned5）。総当たりの勝率がいちばん高いが、
    /// 技はほぼジャブとストレートだけ。物理ではジャブだけが相手の構えの外を通るため、強さだけを求めるとこうなる。
    /// </summary>
    public static BotStyle Jabber { get; } = LoadEmbedded("MiniRing.Bots.jabber.json");

    /// <summary>
    /// 1 代目の champion（docs/BOT_PDCA.md のサイクル 7 で boxer から自動調整した tuned7）。手数を最大にした攻めのボクサーで、
    /// 1-2 と 1-2-3 を軸に、アッパーからのフックも混ぜる。守りは手書きのままで、動き出しも読まない。
    /// 防御編で <see cref="Champion"/>（2 代目）に代わった。比べる基準として残す。
    /// </summary>
    public static BotStyle ChampionV1 { get; } = LoadEmbedded("MiniRing.Bots.champion-v1.json");

    /// <summary>
    /// ゲームの CPU（2 代目）。攻めは <see cref="ChampionV1"/> のまま、防御技を防御ドリルで技ごとに最適化し（<see cref="DefenseBook"/>）、
    /// 守りと間合いの値（動き出しの読み・守る率・技の好み・ストップジャブ・ピボット・距離）を実戦で調整した（docs/BOT_PDCA.md 防御編）。
    /// 腕の長さ 1.3 倍の外から打ち、踏み込まれたらストップジャブ、打ったら出る間合いの名手。総当たりで 70-0-0（1 代目にも
    /// <see cref="Jabber"/> にも 10 戦全勝）、被ダメージは 1 代目より 39% 少ない。値が多いので JSON（Bots/champion.json）を組み込んで読む。
    /// </summary>
    public static BotStyle Champion { get; } = LoadEmbedded("MiniRing.Bots.champion.json");

    public static BotStyle Karate { get; } = LoadEmbedded("MiniRing.Bots.karate.json");

    /// <summary>テコンドー。蹴りが主（回し蹴り・横蹴り・後ろ蹴り・かかと落とし）、拳は補助。KickRangeFit で届く間合いに合う蹴りを選ぶ。</summary>
    public static BotStyle Taekwondo { get; } = LoadEmbedded("MiniRing.Bots.taekwondo.json");

    /// <summary>ムエタイ。ボクシングの拳・すねの回し蹴り（下段・中段・上段）・膝・近い間合いの肘（Bots/muaythai.json、docs/MUAYTHAI.md）。</summary>
    public static BotStyle MuayThai { get; } = LoadEmbedded("MiniRing.Bots.muaythai.json");

    /// <summary>トンファー。両手の木の棒で突き、前腕に沿う棒で受ける。違いは JSON の値だけ（Bots/tonfa.json、docs/TONFA.md）。</summary>
    public static BotStyle Tonfa { get; } = LoadEmbedded("MiniRing.Bots.tonfa.json");

    /// <summary>柔術。打撃は控えめで組める間合いに居て、袖と襟を取って投げ・肘の関節技をかける（Bots/jujutsu.json と組み技の教科書 Bots/grapple/jujutsu.json、docs/GRAPPLING.md）。</summary>
    public static BotStyle Jujutsu { get; } = LoadEmbedded("MiniRing.Bots.jujutsu.json");

    public static IReadOnlyList<BotStyle> Styles { get; } = [Boxer, OutBoxer, Swarmer, Counter, Slugger, Jabber, ChampionV1, Champion, Karate, Taekwondo, MuayThai, Tonfa, Jujutsu];

    /// <summary>
    /// スタイルのボット: 打撃の教科書のボット（<see cref="BoxerBot"/>）。スタイルに組み技の教科書（<see cref="BotStyle.Grapple"/>）があれば、
    /// それを <see cref="JujutsuBot"/> で包む（入力元の違い。体の強さは変えない）。
    /// </summary>
    public static IFighterControl Bot(BotStyle style, int seed)
    {
        ArgumentNullException.ThrowIfNull(style);
        var boxer = new BoxerBot(style, seed);
        return GrappleBook.Named(style.Grapple) is { } book ? new JujutsuBot(boxer, book, seed) : boxer;
    }

    private static BotStyle LoadEmbedded(string resource)
    {
        using var stream = typeof(BotCatalog).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"組み込みのスタイル {resource} が見つかりません（MiniRing.csproj の EmbeddedResource）。");
        using var reader = new StreamReader(stream);
        return BotStyle.FromJson(reader.ReadToEnd());
    }

    public static IEnumerable<string> Names => Styles.Select(s => s.Name).Prepend(Legacy);

    public static BotStyle Style(string name) => Styles.FirstOrDefault(s => s.Name == name)
        ?? throw new ArgumentException($"ボット '{name}' はありません（{string.Join(", ", Names)}）。", nameof(name));

    /// <summary>名前のボットを作る（<c>legacy</c> は <see cref="AiControl"/>）。</summary>
    public static IFighterControl Create(string name, int seed)
        => name == Legacy ? new AiControl(seed, 0.5f) : Bot(Style(name), seed);

    /// <summary>CPU 側を名前のボットにした両コーナー（プレイヤー側は人）。</summary>
    public static BoxingCorners Corners(string cpuName)
    {
        ArgumentException.ThrowIfNullOrEmpty(cpuName);
        return cpuName == Legacy ? new BoxingCorners(Legacy, seed => new AiControl(seed, 0.5f)) : Corners(Style(cpuName));
    }

    /// <summary>CPU 側をこのスタイルのボットにした両コーナー。スタイルの JSON も持たせる（リプレイ用）。</summary>
    public static BoxingCorners Corners(BotStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        var validated = style.Validated();
        return new BoxingCorners(validated.Name, seed => Bot(validated, seed), CpuStyleJson: validated.ToJson(), CpuBody: validated.Build, CpuFace: validated.Face);
    }
}
