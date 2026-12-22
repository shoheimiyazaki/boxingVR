using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace MiniRing.Gimmicks;

/// <summary>
/// 力学の部品の種類（docs/plans/STAGE_GIMMICK_DESIGN.md §3.2）: 物の名前でなく動き方で付ける（吊って振る・支えを離す・壊れる板・押し下げる・走り抜ける）。
/// パッケージ（<see cref="GimmickPackage"/>）の値を読み、会場の置き場所（<see cref="GimmickPlacement"/>）と合わせて、試合が使う値にする。
/// 種類の名前が出るのは <see cref="GimmickKinds"/> の登録と、この型を実装したファイルの中だけ（CLAUDE.md §1.3）。
/// </summary>
public interface IGimmickKind
{
    /// <summary><c>gimmick.json</c> の <c>Kind</c> に書く名前。</summary>
    public string Name { get; }

    /// <summary>会場の筋書き（<c>Cues</c>）から前触れの合図を受けて動くか。真なら置き場所に <c>Cue</c> が要り、偽なら書けない（自分の時計・物理で動く）。</summary>
    public bool TakesCue { get; }

    /// <summary>
    /// パッケージの値（会場の差し替えを重ねた後）を読み、置き場所と合わせた、試合が使う値を返す。知らない欄・範囲の外は <see cref="ArgumentException"/>。
    /// </summary>
    public IGimmickSpec Place(JsonObject values, GimmickPlacement at);

    /// <summary>解決済みの値の型（記録から読むとき）。</summary>
    public Type SpecType { get; }

    /// <summary>選手より前に組む物か（剛体を足す順 = 試合の再現。動く床・線路は会場の部品の続き、壊れる物は拾える物の後）。</summary>
    public bool BeforeFighters { get; }

    /// <summary>試合に組む（ラウンドごと）。</summary>
    public IGimmick Build(IGimmickSpec spec, IGimmickHost host);

    /// <summary>1 つの会場に置いたこの種類の全部を確かめる（数・重さの上限）。</summary>
    public void ValidateAll(string venue, IReadOnlyList<IGimmickSpec> specs);
}

/// <summary>パッケージの形と材質（<c>Body</c>）。質量は書かない: 見える大きさ × 材質の密度から出す（CLAUDE.md §1.7）。</summary>
/// <param name="Shape"><c>ball</c>（<paramref name="Radius"/>）か <c>box</c>（<paramref name="Half"/>）。</param>
/// <param name="Material">材質の名前。</param>
/// <param name="Radius">球の半径 [m]。</param>
/// <param name="Half">箱の半分の大きさ [m]（X, Y, Z。回す前）。</param>
/// <param name="Cell">ボクセルのセルの大きさ [m]（ボクセルで作る種類だけ）。</param>
public sealed record GimmickBody(string Shape, string Material, float? Radius = null, float[]? Half = null, float? Cell = null)
{
    /// <summary>球の半径。箱なら誤り。</summary>
    internal float Ball(string where) => Shape == "ball" && Radius is { } radius && Half is null
        ? radius
        : throw new ArgumentException($"{where}: Body は Shape \"ball\" と Radius です。");

    /// <summary>箱の半分の大きさ（写し）。球なら誤り。</summary>
    internal float[] Box(string where) => Shape == "box" && Half is { Length: 3 } half && Radius is null
        ? [.. half]
        : throw new ArgumentException($"{where}: Body は Shape \"box\" と Half（数 3 つ）です。");

    /// <summary>セルの大きさ。ボクセルで作る種類では必ず書く。</summary>
    internal float Voxels(string where) => Cell ?? throw new ArgumentException($"{where}: Body に Cell（セルの大きさ [m]）が要ります。");

    /// <summary>ボクセルで作らない種類に <c>Cell</c> を書いたら誤り（効かない欄を黙って受け取らない）。</summary>
    internal void NoVoxels(string where)
    {
        if (Cell is not null)
        {
            throw new ArgumentException($"{where}: この種類は 1 つの箱で動くので Body に Cell は書けません。");
        }
    }
}

/// <summary>種類の実装が使う読み込み。</summary>
internal static class GimmickValues
{
    /// <summary>ファイルを読む設定: 知らない欄・足りない欄は誤りにする。</summary>
    internal static readonly JsonSerializerOptions ReadOptions = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    internal static readonly JsonDocumentOptions DocumentOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>文字を JSON の対象（<c>{…}</c>）として読む。</summary>
    internal static JsonObject ParseObject(string json, string where)
    {
        try
        {
            return JsonNode.Parse(json, documentOptions: DocumentOptions) as JsonObject ?? throw new ArgumentException($"{where}: JSON の {{…}} ではありません。");
        }
        catch (JsonException e)
        {
            throw new ArgumentException($"{where} が読めません: {e.Message}", e);
        }
    }

    internal static T Read<T>(JsonNode node, string where)
    {
        try
        {
            return node.Deserialize<T>(ReadOptions) ?? throw new ArgumentException($"{where} が空です。");
        }
        catch (JsonException e)
        {
            throw new ArgumentException($"{where} が読めません: {e.Message}", e);
        }
    }

    /// <summary>解決済みの値を <paramref name="kind"/> の型で読む。</summary>
    internal static IGimmickSpec ReadSpec(JsonObject spec, IGimmickKind kind, JsonSerializerOptions options)
    {
        try
        {
            return (IGimmickSpec)(spec.Deserialize(kind.SpecType, options) ?? throw new ArgumentException($"{kind.Name} の値が空です。"));
        }
        catch (JsonException e)
        {
            throw new ArgumentException($"{kind.Name} の値が読めません: {e.Message}", e);
        }
    }

    /// <summary>
    /// <paramref name="with"/> に書いた欄だけを上書きした写し（<c>{…}</c> どうしは中へ入って重ね、数・並び・文字は丸ごと替える）。元は変えない。
    /// </summary>
    internal static JsonObject Merge(JsonObject values, JsonObject? with)
    {
        var merged = values.DeepClone().AsObject();
        foreach (var (key, value) in with ?? [])
        {
            merged[key] = value is JsonObject inner && merged[key] is JsonObject under ? Merge(under, inner) : value?.DeepClone();
        }

        return merged;
    }

    /// <summary>水平の向き・ずれ（X, Z）を、置き場所の回転だけ回す。回転 0 は値をそのまま返す（丸めを足さない）。</summary>
    internal static float[] Turn(float[] flat, float yawDegrees, string where)
    {
        if (flat is not { Length: 2 })
        {
            throw new ArgumentException($"{where}: 水平の向き・ずれは X, Z の数 2 つです。");
        }

        if (yawDegrees == 0f)
        {
            return [.. flat];
        }

        var turned = Vector3.Transform(new Vector3(flat[0], 0f, flat[1]), Quaternion.CreateFromAxisAngle(Vector3.UnitY, yawDegrees * (MathF.PI / 180f)));
        return [turned.X, turned.Z];
    }
}
