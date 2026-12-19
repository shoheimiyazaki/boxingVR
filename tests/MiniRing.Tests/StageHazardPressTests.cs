using System.Numerics;
using MiniRing.Bots;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>
/// 迫る物の先読みにプレスの板を入れた分（<see cref="HazardField"/>、段 S1c の 3 番）と、武器のボットが拳のボットと同じ地形の曲げ（<see cref="TerrainFooting"/>）を通ること。
/// 測った値の写しは持たず、順序・単調で確かめる。
/// </summary>
[TestClass]
public sealed class StageHazardPressTests
{
    private static readonly Vector3 Gravity = new(0f, -9.81f, 0f);

    private static VenuePress Press() => VenueCatalog.Get("press-factory").Presses![0];

    private static PressView View(PressMode mode, float depth, float clock, bool lamp)
    {
        var press = Press();
        var rest = press.CenterVector;
        return new PressView(press, new Vector3(rest.X, rest.Y - depth, rest.Z), press.HalfVector, mode, lamp, false, depth, 0f, 0f, clock);
    }

    /// <summary>板の真下は、板が下りてくるほど・近いほど危ない。板の広がりの外は危なくない。予告が始まったばかりの板より、あと少しで下りる板のほうが危ない。</summary>
    [TestMethod]
    public void PressPlate_UnderneathIsDangerous_GrowsAsTheDescentComesNear_AndOutsideIsSafe()
    {
        var press = Press();
        var under = new Vector3(press.Center[0], 0f, press.Center[2]);
        var outside = under + new Vector3(press.Half[0] + 2f, 0f, 0f);

        var soon = HazardField.Forecast([], Gravity, [View(PressMode.Idle, 0f, press.Warn - 0.2f, true)]);
        var late = HazardField.Forecast([], Gravity, [View(PressMode.Idle, 0f, 0f, true)]);
        Assert.IsGreaterThan(late.Cost(under, 0f), soon.Cost(under, 0f), "あと 0.2 s で下りる板の真下は、予告の始まりの板の真下より危ない（先の危なさは割り引く）");
        Assert.IsGreaterThan(0.3f, soon.Cost(under, 0f), "下り始める板の真下は危ない");
        Assert.IsLessThan(0.05f, soon.Cost(outside, 0f), "板の広がりの外は危なくない");

        var down = HazardField.Forecast([], Gravity, [View(PressMode.Dwelling, press.Stroke, 3f, false)]);
        Assert.IsGreaterThan(0.9f, down.Cost(under, 0f), "下りきった板の下は、いちばん危ない");

        var waiting = HazardField.Forecast([], Gravity, [View(PressMode.Idle, 0f, press.Warn + 0.1f, false)]);
        Assert.IsLessThan(soon.Cost(under, 0f), waiting.Cost(under, 0f), "次の周期まで間のある板の真下は、下りる直前の板の真下より危なくない");
    }

    /// <summary>鉄球と板は同じ 1 つの危なさ（0..1）に合わさる: 球だけ・板だけのどちらより小さくならない。</summary>
    [TestMethod]
    public void PressPlate_AndBall_ShareOneField()
    {
        var press = Press();
        var under = new Vector3(press.Center[0], 0f, press.Center[2]);
        var pivot = new Vector3(under.X, 6.2f, under.Z);
        var ball = new SwingView(null!, pivot, pivot - new Vector3(0f, 5f, 0f), new Vector3(0f, 0f, 4f), 1400f, 0.35f, 0f);
        var plate = View(PressMode.Descending, 0.5f, 2f, false);
        var both = HazardField.Forecast([ball], Gravity, [plate]).Cost(under, 0f);
        Assert.IsGreaterThanOrEqualTo(HazardField.Forecast([ball], Gravity).Cost(under, 0f), both);
        Assert.IsGreaterThanOrEqualTo(HazardField.Forecast([], Gravity, [plate]).Cost(under, 0f), both);
        Assert.IsLessThanOrEqualTo(1f, both);
    }

    /// <summary>武器のボットも拳のボットと同じ 1 つの曲げを通る: 縁へ向かう歩く指令は打ち消され、リングの試合（地形なし）では指令を変えない。</summary>
    [TestMethod]
    public void TerrainFooting_HoldsMovesTowardTheEdge_AndLeavesRingBoutsAlone()
    {
        var origin = new Vector3(0f, 2f, 0f);
        var terrain = Terrain.For(VenueCatalog.Get("building"), RingLayout.DrillBoxing, origin);
        var nearEdge = origin + new Vector3(-3.5f, 1f, -1.1f);
        var command = default(FighterCommand) with { MoveWorld = new Vector3(0f, 0f, -1f), Step = new Vector3(0f, 0f, -1f) };
        var sense = default(FighterSense) with { Self = new BodyFrame(nearEdge, 0f), Terrain = terrain };

        var footing = new TerrainFooting();
        var steered = footing.Apply(sense, command, 1f / 240f);
        Assert.IsGreaterThan(-0.5f, steered.MoveWorld.Z, "縁へ向かう歩みは武器のボットでも打ち消される");
        Assert.IsGreaterThan(-0.5f, steered.Step.Z, "縁の外へのステップも縮む");

        var ring = new TerrainFooting().Apply(default(FighterSense) with { Self = new BodyFrame(nearEdge, 0f) }, command, 1f / 240f);
        Assert.AreEqual(command, ring, "地形の無い（リングの）試合では指令を変えない");
    }
}
