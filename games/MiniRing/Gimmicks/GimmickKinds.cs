using MiniRing.Gimmicks.Kinds;

namespace MiniRing.Gimmicks;

/// <summary>力学の部品の種類の登録。新しい動き方は、<see cref="IGimmickKind"/> を 1 ファイルで書いて、ここへ 1 行足す。</summary>
public static class GimmickKinds
{
    private static readonly IReadOnlyDictionary<string, IGimmickKind> ByName = new IGimmickKind[]
    {
        new PressKind(),
        new RunKind(),
        new SlabKind(),
        new ReleaseKind(),
        new SwingKind(),
        new CrawlKind(),
    }.ToDictionary(k => k.Name, StringComparer.Ordinal);

    /// <summary>種類の名前（登録の順）。</summary>
    public static IReadOnlyList<string> Names { get; } = [.. ByName.Keys];

    /// <summary>登録の順の番号（古い会場の、剛体を足した順）。</summary>
    internal static int Order(string name) => Names.ToList().IndexOf(name);

    /// <summary>値の型で引く。</summary>
    internal static IGimmickKind Of(Type spec) => ByName.Values.First(k => k.SpecType == spec);

    /// <summary>名前で引く。無ければ <see cref="ArgumentException"/>（あるものの一覧を添える）。</summary>
    public static IGimmickKind Get(string name) => name is not null && ByName.TryGetValue(name, out var kind)
        ? kind
        : throw new ArgumentException($"力学の部品 {name} はありません（{string.Join("・", Names)}）。", nameof(name));
}
