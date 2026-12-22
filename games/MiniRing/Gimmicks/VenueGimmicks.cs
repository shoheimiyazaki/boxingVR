using System.Text.Json;
using System.Text.Json.Nodes;
using MiniRing.Venues;

namespace MiniRing.Gimmicks;

/// <summary>会場に置いたギミックの並びの検証・差し替えと、版 26 までの会場の形からの読み替え。</summary>
internal static class VenueGimmicks
{
    /// <summary>1 つの会場に置けるギミックの上限（壊れたファイル・記録で何千もの物を作らない）。</summary>
    public const int MaxGimmicks = 128;

    /// <summary>並びと筋書きを確かめる: 名前が重ならない・値が範囲の中・合図を受ける物と筋書きが合う。</summary>
    public static void Validate(Venue venue)
    {
        var placed = venue.Gimmicks ?? [];
        var cues = venue.Cues ?? new Dictionary<string, CueSheet>();
        if (placed.Count > MaxGimmicks)
        {
            throw new ArgumentException($"会場 {venue.Id} に置けるギミックは {MaxGimmicks} 個までです。");
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in placed)
        {
            if (item?.Spec is null)
            {
                throw new ArgumentException($"会場 {venue.Id} に空のギミックがあります。");
            }

            item.Spec.Validate(venue.Id);
            if (!names.Add(item.Name))
            {
                throw new ArgumentException($"会場 {venue.Id} に {item.Name} が 2 つあります（置いた物の名前は重ならない）。");
            }

            if (GimmickKinds.Get(item.Kind).TakesCue != item.Cue is not null)
            {
                throw new ArgumentException(item.Cue is null
                    ? $"会場 {venue.Id} の {item.Name}: 前触れの合図を受ける物なので Cue が要ります。"
                    : $"会場 {venue.Id} の {item.Name}: 自分の時計で動く物なので Cue は書けません。");
            }

            if (item.Cue is { } cue && !cues.ContainsKey(cue))
            {
                throw new ArgumentException($"会場 {venue.Id} の {item.Name}: 筋書き {cue} が Cues にありません。");
            }
        }

        foreach (var kind in placed.GroupBy(p => p.Kind))
        {
            GimmickKinds.Get(kind.Key).ValidateAll(venue.Id, [.. kind.Select(p => p.Spec)]);
        }

        if (cues.Count > 1)
        {
            // 2 つ目の筋書きは同じ種・同じ番号から引くと 1 つ目と揃って動く: 乱数の鍵を 1 個ずつ独立にする段（設計 §4.3・G3）まで 1 つに限る。
            throw new ArgumentException($"会場 {venue.Id} の筋書き（Cues）は 1 つまでです。");
        }

        foreach (var (name, sheet) in cues)
        {
            (sheet ?? throw new ArgumentException($"会場 {venue.Id} の筋書き {name} が空です。")).Validate(venue.Id, name);
            if (placed.All(p => p.Cue != name))
            {
                throw new ArgumentException($"会場 {venue.Id} の筋書き {name} を受ける物がありません。");
            }
        }
    }

    /// <summary>種類 <typeparamref name="T"/> の値だけを <paramref name="specs"/> に差し替えた並び（残りはそのまま。同じ名前の物はパッケージの印を引き継ぐ）。種類の並びは登録の順を保つ。</summary>
    public static IReadOnlyList<PlacedGimmick>? Replace<T>(IReadOnlyList<PlacedGimmick>? placed, IReadOnlyList<T>? specs, string? cue = null)
        where T : class, IGimmickSpec
    {
        var kind = GimmickKinds.Of(typeof(T));
        var old = (placed ?? []).Where(p => p.Spec is T).ToArray();
        var rest = (placed ?? []).Where(p => p.Spec is not T).ToList();
        var at = rest.FindIndex(p => GimmickKinds.Order(p.Kind) > GimmickKinds.Order(kind.Name));
        rest.InsertRange(at < 0 ? rest.Count : at, (specs ?? []).Select(s => old.FirstOrDefault(o => o.Name == s?.Name) is { } was
            ? was with { Spec = s, Cue = cue }
            : new PlacedGimmick(kind.Name, s, Cue: cue)));
        return rest.Count == 0 ? null : rest;
    }

    /// <summary>版 26 までの会場の欄と、その種類。並びは剛体を足した順。</summary>
    private static readonly (string Field, string Kind)[] OldFields = [("Presses", "press"), ("Trains", "run"), ("Walls", "slab"), ("Collapse", "release"), ("Swings", "swing")];

    /// <summary>描画だけの値で、版 27 からパッケージの <c>look.json</c> へ移った欄（電車の板・車体の色など）。</summary>
    private static readonly string[] OldLookFields = ["Color", "Look", "Gap"];

    /// <summary>
    /// 版 26 までの会場の形（<c>Presses</c>・<c>Trains</c>・<c>Walls</c>・<c>Collapse</c>・<c>Swings</c>）を、置いた物の並びと筋書きへ直す。読み込みの入口（会場のファイルと記録）だけで使う。
    /// 新しい形の会場はそのまま。
    /// </summary>
    public static void Upgrade(JsonObject venue)
    {
        var placed = new List<PlacedGimmick>();
        foreach (var (field, kind) in OldFields)
        {
            if (!venue.TryGetPropertyValue(field, out var value))
            {
                continue;
            }

            venue.Remove(field);
            if (value is null)
            {
                continue;
            }

            string? cue = null;
            if (value is JsonObject script)
            {
                // 崩れ: 物の並び（Loads）と筋書きが 1 つの欄に入っていた。
                cue = field.ToLowerInvariant();
                value = script["Loads"];
                script.Remove("Loads");
                venue["Cues"] = new JsonObject { [cue] = script.DeepClone() };
            }

            foreach (var item in value as JsonArray ?? throw new ArgumentException($"会場の {field} は並びです。"))
            {
                var spec = item as JsonObject ?? throw new ArgumentException($"会場の {field} に空の物があります。");
                if (!GimmickKinds.Get(kind).TakesCue)
                {
                    OldLookFields.ToList().ForEach(f => spec.Remove(f));
                }

                placed.Add(new PlacedGimmick(kind, GimmickValues.ReadSpec(spec, GimmickKinds.Get(kind), Venue.ReadOptions), Cue: cue));
            }
        }

        if (placed.Count == 0)
        {
            return;
        }

        if (venue["Gimmicks"] is not null)
        {
            throw new ArgumentException("会場に Gimmicks と、版 26 までの欄（Presses・Trains・Walls・Collapse・Swings）の両方は書けません。");
        }

        venue["Gimmicks"] = JsonSerializer.SerializeToNode(placed);
    }
}
