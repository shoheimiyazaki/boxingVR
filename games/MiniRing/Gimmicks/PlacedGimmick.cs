using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace MiniRing.Gimmicks;

/// <summary>試合が使う、解決済みのギミックの値（部品の種類ごとの record。会場の座標で書き、パッケージ・差し替えを見なくても試合が決まる）。</summary>
public interface IGimmickSpec
{
    /// <summary>置いた物の名前（会場の中で重ならない）。</summary>
    public string Name { get; }

    /// <summary>値の範囲を確かめる。外れていれば <see cref="ArgumentException"/>。</summary>
    public void Validate(string venue);
}

/// <summary>
/// 会場に置いたギミック 1 個（<see cref="Venues.Venue.Gimmicks"/>）。会場のファイルには置き場所（<see cref="GimmickPlacement"/>）で書き、読むときにパッケージの値と差し替えを重ねて
/// <paramref name="Spec"/> にする。記録には解決済みの値が入るので、パッケージのファイルを後で直しても同じ試合を再生する（docs/plans/STAGE_GIMMICK_DESIGN.md §5）。
/// </summary>
/// <param name="Kind">力学の部品の名前（<see cref="GimmickKinds"/>）。</param>
/// <param name="Spec">解決済みの値。</param>
/// <param name="Use">パッケージの id。見た目を引くのと、何を置いたかの印。値を直に作った物は null。</param>
/// <param name="Hash">読んだときの <c>gimmick.json</c> のハッシュ（<see cref="GimmickPackage.Hash"/>）。どの版で撮ったかを見分ける印で、再生には使わない。</param>
/// <param name="Cue">前触れの合図を受ける筋書き（<see cref="Venues.Venue.Cues"/>）の名前。</param>
[JsonConverter(typeof(PlacedGimmickConverter))]
public sealed record PlacedGimmick(string Kind, IGimmickSpec Spec, string? Use = null, string? Hash = null, string? Cue = null)
{
    public string Name => Spec.Name;

    /// <summary>見た目（描画と音だけ）。パッケージが分からなければ、同じ部品のパッケージの物を借りる（古い記録）。</summary>
    public GimmickLook Look => GimmickCatalog.LookOf(this);

    /// <summary>会場のファイルの置き場所を解決する。</summary>
    internal static PlacedGimmick Resolve(GimmickPlacement at)
    {
        at.Check();
        var package = GimmickCatalog.Get(at.Use);
        return new PlacedGimmick(package.Kind.Name, package.Place(at), package.Id, package.Hash, at.Cue);
    }
}

/// <summary>書くときは解決済みの値（<c>Kind</c>・<c>Spec</c>…）。読むときは、<c>Spec</c> があれば解決済み（記録）、無ければ置き場所（会場のファイル）。知らない部品・知らない欄は断る。</summary>
internal sealed class PlacedGimmickConverter : JsonConverter<PlacedGimmick>
{
    private const string SpecField = nameof(PlacedGimmick.Spec);

    public override PlacedGimmick Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        const string Where = "会場の Gimmicks";
        var item = JsonNode.Parse(ref reader) as JsonObject ?? throw new ArgumentException($"{Where} に空の物があります。");
        if (!item.ContainsKey(SpecField))
        {
            return PlacedGimmick.Resolve(GimmickValues.Read<GimmickPlacement>(item, Where));
        }

        var stored = GimmickValues.Read<Stored>(item, Where);
        return new PlacedGimmick(stored.Kind, GimmickValues.ReadSpec(stored.Spec, GimmickKinds.Get(stored.Kind), GimmickValues.ReadOptions), stored.Use, stored.Hash, stored.Cue);
    }

    public override void Write(Utf8JsonWriter writer, PlacedGimmick value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, new Stored(value.Kind, JsonSerializer.SerializeToNode(value.Spec, value.Spec.GetType())!.AsObject(), value.Use, value.Hash, value.Cue));

    private sealed record Stored(string Kind, JsonObject Spec, string? Use = null, string? Hash = null, string? Cue = null);
}
