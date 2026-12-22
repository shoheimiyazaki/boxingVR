using System.Text.Json.Serialization;
using MiniRing.Gimmicks;

namespace MiniRing.Venues;

/// <summary>
/// <see cref="Gimmicks"/> を種類ごとの値の並びとして読み書きする窓（試験と研究の道具が、1 種だけ外す・値を変えるのに使う: <c>venue with { Swings = [] }</c>）。
/// 値はどれも <see cref="Gimmicks"/> と <see cref="Cues"/> にあり、ここは持たない。試合・描画はこの窓を使わない。
/// </summary>
public sealed partial record Venue
{
    [JsonIgnore]
    public IReadOnlyList<VenuePress>? Presses { get => Of<VenuePress>(); init => Gimmicks = VenueGimmicks.Replace(Gimmicks, value); }

    [JsonIgnore]
    public IReadOnlyList<VenueTrain>? Trains { get => Of<VenueTrain>(); init => Gimmicks = VenueGimmicks.Replace(Gimmicks, value); }

    [JsonIgnore]
    public IReadOnlyList<VenueWall>? Walls { get => Of<VenueWall>(); init => Gimmicks = VenueGimmicks.Replace(Gimmicks, value); }

    [JsonIgnore]
    public IReadOnlyList<VenueSwing>? Swings { get => Of<VenueSwing>(); init => Gimmicks = VenueGimmicks.Replace(Gimmicks, value); }

    /// <summary>支えを離れる物と、その筋書き（<see cref="Cues"/> の 1 つ）。</summary>
    [JsonIgnore]
    public VenueCollapse? Collapse
    {
        get => Of<VenueLoad>() is { } loads && Cues?.Values.FirstOrDefault() is { } sheet ? new VenueCollapse(loads, sheet.FirstAt, sheet.Interval, sheet.Jitter, sheet.Warn) : null;
        init
        {
            var cue = Cues?.Keys.FirstOrDefault() ?? "collapse";
            Gimmicks = VenueGimmicks.Replace(Gimmicks, value?.Loads, cue);
            Cues = value is null ? null : new Dictionary<string, CueSheet> { [cue] = value.Sheet };
        }
    }

    /// <summary>置いた物 <paramref name="name"/> の見た目。</summary>
    internal GimmickLook LookOf(string name) => Gimmicks?.FirstOrDefault(g => g.Name == name)?.Look ?? new GimmickLook();

    private T[]? Of<T>()
        where T : class, IGimmickSpec => (Gimmicks ?? []).Select(g => g.Spec).OfType<T>().ToArray() is { Length: > 0 } specs ? specs : null;
}
