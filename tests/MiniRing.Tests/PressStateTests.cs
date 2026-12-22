using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>
/// プレスの動きの時計（<see cref="PressState"/>、docs/plans/STAGES_PLAN.md 段 S1b）: 予告 → 下り → 止まる → 上がる → 待つの順に、固定の歩で進むこと。
/// 板の高さそのものは物理のワールドの板の剛体が持つので、ここでは速さの指令から深さを自分で積んで確かめる。
/// </summary>
[TestClass]
public sealed class PressStateTests
{
    private const float Dt = 1f / 240f;

    private static VenuePress Press(float warn = 1f, float dwell = 0.5f, float period = 8f, float phase = 0f) =>
        new("p", [0f, 3f, 0f], [0.5f, 0.3f, 0.5f], Stroke: 2f, Period: period, Phase: phase, Warn: warn, DownSpeed: 1f, UpSpeed: 0.5f, Dwell: dwell, Pressure: 20e6f, PistonArea: 0.01f);

    /// <summary>指令の速さで深さを積みながら 1 周期を回し、段階の変わった時刻と、予告のランプが点いていた時間を返す。</summary>
    private static (Dictionary<PressMode, float> FirstAt, float LampSeconds, float MaxDepth) Run(VenuePress press, Func<float, bool> stalled, float seconds)
    {
        var state = new PressState(press);
        var depth = 0f;
        var first = new Dictionary<PressMode, float>();
        var lamp = 0f;
        var max = 0f;
        for (var i = 0; i < (int)(seconds / Dt); i++)
        {
            var t = i * Dt;
            var velocity = state.Advance(Dt, depth, stalled(t));
            depth = Math.Max(0f, depth - (velocity * Dt));
            max = Math.Max(max, depth);
            first.TryAdd(state.Mode, t);
            lamp += state.Lamp ? Dt : 0f;
        }

        return (first, lamp, max);
    }

    [TestMethod]
    public void Cycle_WarnsThenDescendsToTheStrokeThenRises()
    {
        var press = Press();
        var (first, lamp, max) = Run(press, _ => false, 7.9f);
        Assert.AreEqual(press.Warn, lamp, 0.05f, "the lamp is lit for the warning time only");
        Assert.AreEqual(press.Warn, first[PressMode.Descending], 0.02f, "it starts down when the warning ends");
        Assert.AreEqual(press.Stroke, max, 1e-3f, "it stops at the bottom of the stroke, never past it");
        Assert.AreEqual(press.Warn + (press.Stroke / press.DownSpeed), first[PressMode.Dwelling], 0.03f, "it waits at the bottom");
        Assert.AreEqual(press.Warn + (press.Stroke / press.DownSpeed) + press.Dwell, first[PressMode.Rising], 0.03f, "then rises");
    }

    /// <summary>押し止められた（材質の強さに応力が届かない）間は進まず、待ちの時間が過ぎれば引き上げる（下死点まで行かない）。</summary>
    [TestMethod]
    public void Stalled_StopsAndReleasesAfterTheDwell()
    {
        var press = Press();
        var stallFrom = press.Warn + 0.5f; // 0.5 m 下りた所で押し止められる
        var (first, _, max) = Run(press, t => t >= stallFrom, 7.9f);
        Assert.AreEqual(0.5f, max, 0.02f, "it does not advance while pushed back");
        Assert.AreEqual(stallFrom + press.Dwell, first[PressMode.Dwelling], 0.03f, "the stall counts as the wait");
    }

    [TestMethod]
    public void Cycle_RepeatsEveryPeriod_AndPhaseShiftsTheStart()
    {
        var shifted = Press(period: 8f, phase: 3f);
        var state = new PressState(shifted);
        var depth = 0f;
        var firstDown = -1f;
        var secondDown = -1f;
        var wasDescending = false;
        for (var i = 0; i < (int)(20f / Dt); i++)
        {
            var velocity = state.Advance(Dt, depth, false);
            depth = Math.Max(0f, depth - (velocity * Dt));
            var descending = state.Mode == PressMode.Descending;
            if (descending && !wasDescending)
            {
                if (firstDown < 0f)
                {
                    firstDown = i * Dt;
                }
                else if (secondDown < 0f)
                {
                    secondDown = i * Dt;
                }
            }

            wasDescending = descending;
        }

        Assert.AreEqual(3f + shifted.Warn, firstDown, 0.05f, "the phase delays the start of the first cycle");
        Assert.AreEqual(8f, secondDown - firstDown, 0.05f, "and it repeats every period");
    }

    [TestMethod]
    public void WarnStarted_FiresOncePerCycle()
    {
        var state = new PressState(Press());
        var depth = 0f;
        var count = 0;
        for (var i = 0; i < (int)(24.5f / Dt); i++)
        {
            var velocity = state.Advance(Dt, depth, false);
            depth = Math.Max(0f, depth - (velocity * Dt));
            count += state.WarnStarted ? 1 : 0;
        }

        Assert.AreEqual(4, count, "t = 0, 8, 16, 24");
    }

    [TestMethod]
    public void Validation_RejectsAPeriodShorterThanTheLongestCycle_AndBrokenNumbers()
    {
        var ok = Press();
        _ = new Venue("t", "t", []) { Presses = [ok] }.Validated();
        Assert.ThrowsExactly<ArgumentException>(() => new Venue("t", "t", []) { Presses = [ok with { Period = ok.LongestCycle - 0.1f }] }.Validated());
        Assert.ThrowsExactly<ArgumentException>(() => new Venue("t", "t", []) { Presses = [ok with { Pressure = 0f }] }.Validated());
        Assert.ThrowsExactly<ArgumentException>(() => new Venue("t", "t", []) { Presses = [ok with { Stroke = float.NaN }] }.Validated());
        Assert.ThrowsExactly<ArgumentException>(() => new Venue("t", "t", []) { Presses = [ok with { Phase = ok.Period }] }.Validated());
        var belt = new VenuePiece("b", [0f, 0f, 0f], [1f, 0.1f, 1f], Belt: [VenuePiece.MaxBeltSpeed * 2f, 0f]);
        Assert.ThrowsExactly<ArgumentException>(() => new Venue("t", "t", [belt]).Validated());
    }

    [TestMethod]
    public void FactoryVenue_LoadsAndRoundTripsThroughJson()
    {
        var venue = VenueCatalog.Get("press-factory");
        Assert.HasCount(1, venue.Presses!);
        Assert.IsTrue(venue.Pieces.Any(p => p.Belt is not null));
        var again = Venue.FromJson(System.Text.Json.JsonSerializer.Serialize(venue));
        Assert.AreEqual(venue, again);
    }
}
