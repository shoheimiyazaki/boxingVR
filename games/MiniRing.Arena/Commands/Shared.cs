using System.Globalization;
using MiniRing.Arena;
using MiniRing.Bots;

/// <summary>コマンドが共通で使う読み取り（選手・スタイル・団体・決まり・リング・種）。</summary>
internal partial class Program
{
    /// <summary>人が読む JSON（字下げあり）。</summary>
    private static readonly System.Text.Json.JsonSerializerOptions IndentedJson = new() { WriteIndented = true };

    // 簡素化の測定（docs/arena/gen13_simplify.md）: 既定は変えず、試合を作る前に静的な既定だけを変える。
    private static void ApplySimplify(Options o)
    {
        MiniRing.BoxingGame.DefaultSubstepRate = o.Float("hz", 240f, min: 30f);
        MiniRing.BoxingGame.DefaultMaxContactPasses = o.Int("passes", MiniRing.BoxingGame.DefaultMaxContactPasses, min: 1);
        Aigis.Physics.Voxels.VoxelContact.SampleSpacingScale = o.Float("sample", 0.5f, min: 0.1f);
    }

    // レフェリーの有無（--referee on|off、既定 on）。off ではダウンのカウント中も攻撃でき、立ち直った後の一呼吸も無い。
    private static bool Referee(Options o) => (o.Get("referee") ?? "on") switch
    {
        "on" => true,
        "off" => false,
        _ => throw new ArgumentException("--referee は on か off にしてください。"),
    };

    // --set "A=0.5,B=1": BotStyle の値を全員に上書きして試す（体格を読む層の係数を探すとき）。
    private static Dictionary<string, float> SetOf(Options o)
        => o.List("set", []).Select(p => p.Split('=')).ToDictionary(p => p.Length == 2 ? p[0] : throw new ArgumentException("--set は 名前=値 をカンマで区切ってください。"), p => float.Parse(p[1], CultureInfo.InvariantCulture));

    private static DefenseMove LoadMove(string path)
        => (System.Text.Json.JsonSerializer.Deserialize<DefenseMove>(File.ReadAllText(path)) ?? throw new System.Text.Json.JsonException("空の動きです。")).Validated();

    private static DefenseBook LoadBook(string? path) => path is null ? DefenseBook.Default
        : (System.Text.Json.JsonSerializer.Deserialize<DefenseBook>(File.ReadAllText(path)) ?? throw new System.Text.Json.JsonException("空の本です。")).Validated();

    private static int Print(string line)
    {
        Console.WriteLine(line);
        return 0;
    }

    // 中継の主催団体（--org wvc|vfc|ivf）。指定が無ければ null（動画・下見は WVC、台本の道具は記録の org に従う）。
    // --rules vfc|ippon: 中継でない動画（テストの HUD のまま）を VFC の試合の決まり（ダウンを数えず死まで、MatchRules.Vfc）で撮る。中継（--tv on）は団体の決まりを番組が持つので一緒に使えない。
    private static MiniRing.MatchRules? PlainRules(Options o, bool tv) => o.Get("rules") switch
    {
        null or "standard" => null,
        "vfc" when tv => throw new ArgumentException("--rules は中継でない動画（--tv off）だけです。中継の決まりは --org で選びます。"),
        "vfc" => MiniRing.MatchRules.Vfc,
        "ippon" when tv => throw new ArgumentException("--rules ippon は中継でない動画（--tv off）だけです。"),
        "ippon" => MiniRing.MatchRules.Ippon(o.Float("seconds", 45f, min: 1f)), // 一本勝負（剣の練習用）: 先に有効打 1 本、返されたら相打ち
        var other => throw new ArgumentException($"--rules '{other}' はありません（standard・vfc・ippon）。"),
    };

    private static Organization? OrgOption(Options o) => o.Get("org") is not { } id ? o.Get("division") is null ? null : throw new ArgumentException("--division は --org と一緒に渡してください。")
        : Organizations.Get(id) is var org && o.Get("division") is { } division ? org.In(org.Division(division)) : org;

    // 場（--ring cage | weaponscage | boxing | weapons）: 団体・武器から決まる既定の場の代わりに使う（例: 狭い檻で武器どうしを撮る）。
    private static MiniRing.RingLayout? RingOption(string? name) => name switch
    {
        null => null,
        "cage" => MiniRing.RingLayout.Cage,
        "weaponscage" => MiniRing.RingLayout.WeaponsCage,
        "boxing" => MiniRing.RingLayout.Boxing,
        "weapons" => MiniRing.RingLayout.Weapons,
        _ => throw new ArgumentException("--ring は cage・weaponscage・boxing・weapons のどれかにしてください。"),
    };

    // 団体の試合に両者を通す（両方が名簿のキャラのとき）: 出場の条件・計量（階級制なら同じ階級）を確かめ、団体のはめる物（IVF はグローブ）を着ける。
    // 片方でもキャラでなければそのまま（ボットの名前で組む試し撮りは計量しない）。
    private static (MiniRing.Characters.FighterCharacter? Red, MiniRing.Characters.FighterCharacter? Blue, OrgDivision? Division) EnterOrg(Options o,
        MiniRing.Characters.FighterCharacter? red, MiniRing.Characters.FighterCharacter? blue)
    {
        var org = OrgOption(o);
        if (org?.Entry.Gear is { } gear && new[] { o.Get("red-wear"), o.Get("blue-wear") }.FirstOrDefault(w => w is not null && MiniRing.Weapons.HandWears.Parse(w) != gear) is { } wear)
        {
            // 団体が着けさせるはめる物と違う物を渡されたら止める（IVF の中継なのに素手で撮らない）。
            throw new ArgumentException($"{org.LogoText} の試合は {gear} を着けます（--red-wear / --blue-wear {wear} とは組めません）。");
        }

        if (org is null || red is null || blue is null)
        {
            return (red, blue, null);
        }

        var (r, b, division) = OrgBouts.Enter(org, red, blue);
        return (r, b, division);
    }

    private static Contender Load(string nameOrPath)
    {
        if (!nameOrPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            return Contender.Named(Check(nameOrPath));
        }

        // JSON に Name が無ければ既定の "boxer" になり、本物の boxer と 1 行に混ざる。名簿の名前と重なるならファイル名で呼ぶ。
        var style = LoadStyle(nameOrPath);
        return Contender.Of(BotCatalog.Names.Contains(style.Name) ? style with { Name = Path.GetFileNameWithoutExtension(nameOrPath) } : style);
    }

    private static Contender LoadWith(string nameOrPath, Dictionary<string, float> set)
        => set.Count == 0 ? Load(nameOrPath) : Contender.Of(StyleSet.Apply(LoadStyle(nameOrPath), set));

    private static BotStyle LoadStyle(string nameOrPath)
        => nameOrPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? BotStyle.FromJson(File.ReadAllText(nameOrPath)) : BotCatalog.Style(nameOrPath);

    private static string Check(string name) => BotCatalog.Names.Contains(name) ? name : throw new ArgumentException($"ボット '{name}' はありません（{string.Join(", ", BotCatalog.Names)}）。名簿のキャラの判断は vgv-fighter debug bottrace --red <id> --blue <id>（docs/BOT_TRACE.md）。");
}
