using MiniRing.Venues;

namespace MiniRing.Arena;

/// <summary>
/// 会場（<c>--venue &lt;id|file.json&gt;</c>、docs/plans/STAGES_PLAN.md）: 組み込みの会場の名前（<see cref="VenueCatalog.Ids"/>）か、会場のファイルの道。
/// 渡さなければ会場なし（部品の無い今までの部屋とリング）。引数は 1 か所で読み、コマンドごとに写さない。
/// </summary>
internal static class VenueOption
{
    /// <summary>引数の名前（<c>--venue</c>）。試合を作るコマンドの <see cref="Options.Parse"/> の名前に足す。</summary>
    public const string OptionName = "venue";

    /// <summary><c>--venue</c> の会場（無ければ null）。</summary>
    public static Venue? Get(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        return o.Get(OptionName) is { } value ? VenueCatalog.Load(value) : null;
    }

    /// <summary><paramref name="corners"/> に <c>--venue</c> の会場を置く（無ければそのまま返す）。</summary>
    public static BoxingCorners Apply(BoxingCorners corners, Options o) => Get(o) is { } venue ? corners with { Venue = venue } : corners;
}
