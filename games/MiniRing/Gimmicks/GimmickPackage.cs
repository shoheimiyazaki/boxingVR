using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MiniRing.Characters;

namespace MiniRing.Gimmicks;

/// <summary>
/// 会場のギミック 1 個のパッケージ（docs/plans/STAGE_GIMMICK_DESIGN.md §3.1。1 フォルダ = 1 個、ファイターのパッケージと同じ考え）。
/// <code>
/// Gimmicks/&lt;id&gt;/
///   gimmick.json   試合に響く値: 力学の部品（Kind）・形と材質（Body）・部品ごとの値・前触れの長さ
///   look.json      描画と音だけ（記録に入れない）
///   card/          自動で作る絵と測った危なさ（読み込みもハッシュも見ない）
/// </code>
/// 威力・ダメージの欄は無い: 怪我は質量・速さ・材質から出る（CLAUDE.md §1.4・§1.7）。
/// </summary>
public sealed class GimmickPackage
{
    /// <summary>このビルドが読む <c>gimmick.json</c> の形式の版。</summary>
    public const int Format = 1;

    public const string ManifestName = "gimmick.json";

    public const string LookName = "look.json";

    private static readonly string[] HeadFields = ["Format", "Id", "Name", "Kind"];

    private static readonly Regex IdPattern = new("^[a-z0-9][a-z0-9-]{0,31}$", RegexOptions.CultureInvariant);

    private readonly JsonObject _values;

    private GimmickPackage(string id, string name, IGimmickKind kind, JsonObject values, GimmickLook look, string hash)
        => (Id, Name, Kind, _values, Look, Hash) = (id, name, kind, values, look, hash);

    /// <summary>名前（小文字の英数字とハイフン、1〜32 文字）。フォルダの名前と同じ。</summary>
    public string Id { get; }

    /// <summary>人が読む名前。</summary>
    public string Name { get; }

    /// <summary>力学の部品。</summary>
    public IGimmickKind Kind { get; }

    /// <summary>見た目と音（試合に響かない）。</summary>
    public GimmickLook Look { get; }

    /// <summary><c>gimmick.json</c> の中身のハッシュ（<see cref="FighterPackage.Hash"/> と同じ作り方）。<c>look.json</c> は試合に響かないので入れない。</summary>
    public string Hash { get; }

    /// <summary>2 つのファイルの中身から作る。形が壊れていれば <see cref="ArgumentException"/>。</summary>
    public static GimmickPackage Parse(string manifestJson, string? lookJson)
    {
        ArgumentNullException.ThrowIfNull(manifestJson);
        var manifest = GimmickValues.ParseObject(manifestJson, ManifestName);
        var head = new JsonObject(HeadFields.Where(manifest.ContainsKey).Select(f => KeyValuePair.Create(f, manifest[f]?.DeepClone())));
        var (format, id, name, kindName) = GimmickValues.Read<Head>(head, ManifestName);
        if (format != Format)
        {
            throw new ArgumentException($"ギミック {id} の形式の版 {format} は読めません（このビルドは {Format}）。");
        }

        if (!IsValidId(id))
        {
            throw new ArgumentException($"ギミックの Id は小文字の英数字とハイフンで 1〜32 文字です（{id}）。");
        }

        if (string.IsNullOrWhiteSpace(name) || name.Length > 64 || name.Any(char.IsControl))
        {
            throw new ArgumentException($"ギミック {id} の Name は 1〜64 文字の制御文字なしです。");
        }

        var kind = GimmickKinds.Get(kindName);
        var values = new JsonObject(manifest.Where(p => !HeadFields.Contains(p.Key)).Select(p => KeyValuePair.Create(p.Key, p.Value?.DeepClone())));
        var package = new GimmickPackage(id, name, kind, values, GimmickLook.FromJson(lookJson, id),
            FighterPackage.Hash([(ManifestName, Encoding.UTF8.GetBytes(manifestJson))]));
        package.Place(new GimmickPlacement(id, id, [0f, 0f, 0f])).Validate($"（ギミック {id} の素の値）"); // 差し替えなしでも置ける値か（置かれる前に誤りを見つける）
        return package;
    }

    internal static bool IsValidId(string? id) => id is not null && IdPattern.IsMatch(id);

    /// <summary>会場の置き場所と差し替え（<see cref="GimmickPlacement.With"/>）を重ねた、試合が使う値。差し替えた後の値をもう一度検証する。</summary>
    public IGimmickSpec Place(GimmickPlacement at)
    {
        ArgumentNullException.ThrowIfNull(at);
        if (at.With is { } with && HeadFields.FirstOrDefault(with.ContainsKey) is { } fixedField)
        {
            throw new ArgumentException($"{at.Where}: With で {fixedField} は替えられません。");
        }

        return Kind.Place(GimmickValues.Merge(_values, at.With), at);
    }

    private sealed record Head(int Format, string Id, string Name, string Kind);
}
