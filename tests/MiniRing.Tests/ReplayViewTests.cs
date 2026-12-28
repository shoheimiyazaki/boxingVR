using System.Numerics;
using Aigis.Render;
using MiniRing.Desktop;
using MiniRing.Highlights;
using MiniRing.Presentation;
using MiniRing.Replay;

namespace MiniRing.Tests;

/// <summary>リプレイの画面の計算（カメラ・盛り上がりの山・分析の値・ボタンの場所）。描画と試合の再生は使わない。</summary>
[TestClass]
public sealed class ReplayViewTests
{
    private static readonly Vector2 Screen = new(1920f, 1080f);

    /// <summary>床に立つ人の形の姿（物理の空間）。</summary>
    private static ReplayPose Standing(Vector3 at, Vector3 look)
    {
        var points = new Vector3[ReplayPose.PointCount];
        void Set(ReplayPoint p, float x, float y, float z) => points[(int)p] = at + new Vector3(x, y, z);
        Set(ReplayPoint.Head, 0f, 1.65f, 0f);
        Set(ReplayPoint.Chest, 0f, 1.3f, 0f);
        Set(ReplayPoint.Pelvis, 0f, 0.95f, 0f);
        Set(ReplayPoint.CenterOfMass, 0f, 1f, 0f);
        for (var side = 0; side < 2; side++)
        {
            var x = side == 0 ? 0.2f : -0.2f;
            Set(ReplayPoint.LeftShoulder + side, x, 1.45f, 0f);
            Set(ReplayPoint.LeftElbow + side, x, 1.2f, 0.1f);
            Set(ReplayPoint.LeftHand + side, x, 1.4f, 0.3f);
            Set(ReplayPoint.LeftTarget + side, x, 1.4f, 0.3f);
            points[(int)ReplayPoint.LeftTip + side] = new Vector3(float.NaN);
            Set(ReplayPoint.LeftHip + side, x * 0.6f, 0.9f, 0f);
            Set(ReplayPoint.LeftKnee + side, x * 0.6f, 0.5f, 0f);
            Set(ReplayPoint.LeftAnkle + side, x, 0.08f, 0f);
        }

        return new ReplayPose(points, look, [1f, 1f, 1f, 1f, 1f, 1f, 1f], 0.7f, 0f, 90f, false, "");
    }

    private static ReplayPose[] Pair(float gap, float x = 0f) =>
    [
        Standing(new Vector3(x - (gap * 0.5f), 0f, 0f), Vector3.UnitX), Standing(new Vector3(x + (gap * 0.5f), 0f, 0f), -Vector3.UnitX),
    ];

    private static ReplayFocus Focus(ReplayPose[] poses) => new(DisplaySpace.Standard.Point(poses[0][ReplayPoint.Chest]),
        DisplaySpace.Standard.Point(poses[1][ReplayPoint.Chest]), DisplaySpace.Standard.Point(new Vector3(0f, 1f, 0f)), 1, 1);

    private static void Settle(ReplayCamera camera, ReplayPose[] poses)
    {
        for (var i = 0; i < 600; i++) { camera.Update(Focus(poses), poses, 1f / 60f); }
    }

    private static Vector2 Project(ReplayCamera camera, ReplayPose pose, ReplayPoint point)
    {
        Assert.IsTrue(Camera.TryWorldToScreen(camera.ViewProjection(Screen.X / Screen.Y), DisplaySpace.Standard.Point(pose[point]), Screen, out var at), $"{point} がカメラの前にある");
        return at;
    }

    [TestMethod]
    public void AutoCamera_KeepsBothFightersOnScreen_AtAnyDistance()
    {
        foreach (var gap in new[] { 0.6f, 1.5f, 3f, 5f })
        {
            var poses = Pair(gap);
            var camera = new ReplayCamera();
            camera.Reset(Focus(poses));
            Settle(camera, poses);
            foreach (var pose in poses)
            {
                foreach (var point in new[] { ReplayPoint.Head, ReplayPoint.LeftAnkle, ReplayPoint.RightAnkle })
                {
                    var at = Project(camera, pose, point);
                    Assert.IsTrue(at.X > 0f && at.X < Screen.X && at.Y > 0f && at.Y < Screen.Y, $"間合い {gap} m の {point} が画面の中（{at}）");
                }
            }
        }
    }

    [TestMethod]
    public void Follow_KeepsTheChosenFighterCentered_AsTheyMove()
    {
        var camera = new ReplayCamera();
        camera.Reset(Focus(Pair(2f)));
        camera.FollowSeat(1);
        Settle(camera, Pair(2f));
        var moved = Pair(2f, 1.2f);
        Settle(camera, moved);
        Assert.IsTrue(Vector2.Distance(Project(camera, moved[1], ReplayPoint.Chest), Screen * 0.5f) < 5f, "追う選手の胸が真ん中");

        camera.SetPart(ReplayFollowPart.RightHand);
        Settle(camera, moved);
        Assert.IsTrue(Vector2.Distance(Project(camera, moved[1], ReplayPoint.RightHand), Screen * 0.5f) < 5f, "右手を選ぶと右手が真ん中");
    }

    [TestMethod]
    public void BehindCamera_StandsBehindTheFighter_AndSeesTheOpponent()
    {
        var poses = Pair(1.5f);
        var camera = new ReplayCamera();
        camera.Reset(Focus(poses));
        camera.SetMode(ReplayCameraMode.Behind);
        Settle(camera, poses);
        Assert.AreEqual(0, camera.Seat);
        Assert.IsTrue(camera.Eye.X < DisplaySpace.Standard.Point(poses[0][ReplayPoint.Chest]).X, "目は赤の、青と反対の側");
        var at = Project(camera, poses[1], ReplayPoint.Head);
        Assert.IsTrue(at.X > 0f && at.X < Screen.X && at.Y > 0f && at.Y < Screen.Y, "相手が画面に入る");
    }

    [TestMethod]
    public void FirstPerson_LooksWhereTheFighterLooks()
    {
        var poses = Pair(1.5f);
        var camera = new ReplayCamera();
        camera.Reset(Focus(poses));
        camera.SetMode(ReplayCameraMode.FirstPerson);
        Settle(camera, poses);
        Assert.IsTrue(Vector3.Dot(camera.Forward, poses[0].Look) > 0.999f);
        Assert.IsTrue(Vector3.Distance(camera.Eye, DisplaySpace.Standard.Point(poses[0][ReplayPoint.Head])) < 0.1f, "目は頭のすぐ前");
    }

    [TestMethod]
    public void SwitchingToOrbitOrFree_KeepsTheEyeAndTheView()
    {
        var poses = Pair(1.5f);
        var camera = new ReplayCamera();
        camera.Reset(Focus(poses));
        Settle(camera, poses);
        foreach (var mode in new[] { ReplayCameraMode.Free, ReplayCameraMode.Orbit })
        {
            var (eye, forward) = (camera.Eye, camera.Forward);
            camera.SetMode(mode);
            Assert.IsTrue(Vector3.Distance(eye, camera.Eye) < 1e-3f, $"{mode}: 目が飛ばない");
            Assert.IsTrue(Vector3.Dot(forward, camera.Forward) > 0.9999f, $"{mode}: 視線が飛ばない");
        }
    }

    [TestMethod]
    public void EveryPlacement_StaysInsideTheLivingRoom()
    {
        // 「真上」が天井（2.4 m）の裏へ出て、画面が真っ白になっていた。
        var poses = Pair(1.5f);
        var center = LivingRoom.KeepInside(new Vector3(0f, 0.9f, 0f), 0.05f);
        var focus = Focus(poses) with { RedChest = center - new Vector3(0.2f, 0f, 0f), BlueChest = center + new Vector3(0.2f, 0f, 0f), RingCenter = center, InRoom = true };
        for (var preset = 0; preset < 4; preset++)
        {
            var camera = new ReplayCamera();
            camera.Reset(focus);
            camera.Preset(preset, focus);
            for (var i = 0; i < 60; i++) { camera.Update(focus, [], 1f / 60f); }
            Assert.IsTrue(Vector3.Distance(camera.Eye, LivingRoom.KeepInside(camera.Eye, 0.04f)) < 1e-3f, $"定位置 {preset} の目 {camera.Eye} が部屋の中");
        }
    }

    [TestMethod]
    public void Bookmark_RestoresTheCamera()
    {
        var poses = Pair(1.5f);
        var camera = new ReplayCamera();
        camera.Reset(Focus(poses));
        camera.Rotate(new Vector2(60f, 30f));
        camera.Scroll(2f);
        Settle(camera, poses);
        var (saved, eye) = (camera.Save(), camera.Eye);
        camera.SetMode(ReplayCameraMode.Free);
        camera.Move(new Vector3(1f, 1f, 1f), 1f, 1f);
        camera.Restore(saved);
        Settle(camera, poses);
        Assert.AreEqual(ReplayCameraMode.Auto, camera.Mode);
        Assert.IsTrue(Vector3.Distance(eye, camera.Eye) < 0.01f, "覚えた所へ戻る");
    }

    [TestMethod]
    public void Heat_PeaksAtTheBigMoment_AndStaysInRange()
    {
        const float duration = 120f;
        var timeline = new ReplayTimeline();
        for (var t = 0f; t <= duration; t += ReplayTimeline.SampleInterval)
        {
            timeline.AddSample(new ReplaySample(t, 1, false, new ReplaySideSample(1f, 1f, 1f, false), new ReplaySideSample(1f, 1f, 1f, false), 0.5f));
        }

        timeline.AddMark(new ReplayMark(80f, ReplayMarkKind.Highlight, HighlightKind.Knockdown, true, 1f, ""));
        var heat = timeline.Heat(duration);
        Assert.AreEqual(ReplayTimeline.HeatBins, heat.Count);
        Assert.IsTrue(heat.All(v => v is >= 0f and <= 1f));
        var top = heat.ToList().IndexOf(heat.Max());
        Assert.IsTrue(MathF.Abs(((top + 0.5f) / ReplayTimeline.HeatBins * duration) - 80f) < 4f, "山の頂はダウンの所");
        Assert.IsTrue(heat[(int)(30f / duration * heat.Count)] < heat.Max() * 0.3f, "何も無い所は低い");
    }

    [TestMethod]
    public void PeakSpeed_IsDistanceOverTime_AndIgnoresTheRebuiltBody()
    {
        // 右手だけを 6 m/s で前へ動かし、最後に体ごと 3 m 飛ばす（ラウンドの作り直し）。
        var samples = new List<(float, ReplayPose[])>();
        for (var i = 0; i < 12; i++)
        {
            var pose = Standing(i == 11 ? new Vector3(3f, 0f, 0f) : Vector3.Zero, Vector3.UnitZ);
            pose.Points[(int)ReplayPoint.RightHand] += new Vector3(0f, 0f, 0.1f * i);
            samples.Add((i / 60f, [pose]));
        }

        var (speed, _) = ReplayAnalysis.PeakSpeed(samples, 0, ReplayPoint.RightHand, 11f / 60f, 1f);
        Assert.AreEqual(6f, speed, 0.01f);
    }

    [TestMethod]
    public void OffFeet_GrowsAsTheMassLeavesTheFeet()
    {
        var pose = Standing(Vector3.Zero, Vector3.UnitZ);
        Assert.AreEqual(0f, ReplayAnalysis.OffFeet(pose), 1e-4f);
        pose.Points[(int)ReplayPoint.CenterOfMass] += new Vector3(0f, 0f, 0.4f);
        Assert.AreEqual(0.4f, ReplayAnalysis.OffFeet(pose), 1e-4f);
    }

    [TestMethod]
    public void MenusAndButtons_FitOnScreen_AndDoNotOverlapTheSeekBar()
    {
        foreach (var screen in new[] { new Vector2(1280f, 720f), Screen })
        {
            var items = Enumerable.Range(0, 20).Select(i => new ReplayMenuItem($"行 {i}", "", null, () => { })).ToArray();
            foreach (var graphs in new[] { false, true })
            {
                var rows = ReplayHud.MenuRows(screen, graphs, items);
                Assert.IsTrue(rows[0].Center.Y - (rows[0].Size.Y * 0.5f) >= 0f && rows[^1].Center.Y + (rows[^1].Size.Y * 0.5f) <= screen.Y - ReplayHud.Height(graphs), $"{screen}: 一覧が収まる");
                foreach (var button in ReplayHud.Buttons(screen, items[..4]))
                {
                    Assert.IsNull(ReplayHud.TimeAt(button.Center, screen, 100f, graphs), "ボタンの上はシークにならない");
                }
            }
        }
    }

    [TestMethod]
    public void ViewSettings_RoundTrip_AndFallBackWhenBroken()
    {
        var path = Path.Combine(Path.GetTempPath(), $"replay_view_{Guid.NewGuid():N}.json");
        var log = new List<string>();
        try
        {
            var settings = new ReplayViewSettings(ReplayLayers.Default | ReplayLayers.Trails, true);
            settings.Save(path, log.Add);
            Assert.AreEqual(settings, ReplayViewSettings.Load(path, log.Add));
            Assert.AreEqual(0, log.Count);
            File.WriteAllText(path, "{ こわれた");
            Assert.AreEqual(ReplayViewSettings.Default, ReplayViewSettings.Load(path, log.Add));
            Assert.AreEqual(1, log.Count, "読めなければ理由を出す");
        }
        finally
        {
            File.Delete(path);
        }
    }
}
