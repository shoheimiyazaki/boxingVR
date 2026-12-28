using System.Globalization;
using System.Numerics;
using MiniRing.Arena;
using MiniRing.Presentation;

namespace MiniRing.Tests;

/// <summary>番組の解析の記録（<see cref="FeatureRecord"/>）は、試合を変えずに、試合の値をそのまま写す。</summary>
[TestClass]
public sealed class FeatureRecordTests
{
    [TestMethod]
    public void CameraLine_ProjectsAPhysicsPoint_WhereTheRendererDrawsIt()
    {
        var (vp, _) = DisplaySpace.Standard.Camera(new Vector3(2f, 3f, 4f), new Vector3(0.2f, 1.1f, -0.3f), Vector3.UnitY, 0.7f, 16f / 9f, 0.02f, 30f);
        var cells = FeatureRecord.CameraLine(7, 1.25f, vp).Split(',');
        Assert.AreEqual(FeatureRecord.CameraHeader.Split(',').Length, cells.Length);
        var m = cells[2..].Select(c => float.Parse(c, CultureInfo.InvariantCulture)).ToArray();
        var point = new Vector3(0.4f, 1.5f, 0.1f);

        var expected = Vector4.Transform(new Vector4(DisplaySpace.Standard.Point(point), 1f), vp);
        var actual = Vector4.Transform(new Vector4(point, 1f), new Matrix4x4(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7], m[8], m[9], m[10], m[11], m[12], m[13], m[14], m[15]));

        Assert.IsTrue(actual.W > 0f);
        Assert.AreEqual(expected.X / expected.W, actual.X / actual.W, 1e-3f);
        Assert.AreEqual(expected.Y / expected.W, actual.Y / actual.W, 1e-3f);
    }

    [TestMethod]
    [TestCategory("slow")]
    public void Recording_DoesNotChangeTheBout_AndCopiesItsNumbers()
    {
        var card = new FeatureCommand.Card(["jin", "sean"], Seed: 3, Org: "vfc", Rounds: 1);
        var folder = Directory.CreateTempSubdirectory("feature-record");
        try
        {
            var path = Path.Combine(folder.FullName, "bout");
            const int Steps = 240 * 14;
            var hits = 0;
            ulong recorded;
            float lost;
            using (var game = FeatureCommand.Create(card))
            {
                using var record = new FeatureRecord(game, path);
                for (var i = 1; i <= Steps; i++)
                {
                    game.Step(default, FeatureCommand.Dt);
                    record.Record(i, i * FeatureCommand.Dt);
                    hits += game.WeaponHits.Count;
                }

                recorded = game.StateChecksum();
                lost = game.AllFighters.Max(f => f.BloodLoss);
            }

            using (var plain = FeatureCommand.Create(card))
            {
                for (var i = 1; i <= Steps; i++)
                {
                    plain.Step(default, FeatureCommand.Dt);
                }

                Assert.AreEqual(plain.StateChecksum(), recorded, "記録を取ると試合が変わった");
            }

            Assert.AreEqual(1 + (Steps * 2), File.ReadLines(path + ".motion.csv").Count(), "歩ごとに 2 人ぶんの場所");
            Assert.AreEqual(1 + hits, File.ReadLines(path + ".strikes.csv").Count(), "武器の当たりごとに 1 行");
            Assert.IsTrue(hits > 0, "当たりの無い試合では何も確かめられない");
            var vitals = Rows(path + ".vitals.csv");
            Assert.AreEqual(lost, vitals.TakeLast(2).Max(r => Number(r["blood_lost"])), 1e-3f, "失った血");
            foreach (var row in Rows(path + ".wounds.csv"))
            {
                Assert.IsTrue(Number(row["muscle"]) <= Number(row["muscle0"]) && Number(row["bone"]) <= Number(row["bone0"]), "ラウンドの中で組織は増えない");
            }

            StringAssert.Contains(File.ReadAllText(path + ".info.json"), "\"kind\": \"Katana\"");
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    /// <summary>中継の会場と、相手の体を外した解析の映像は、描くだけで試合を変えない。</summary>
    [TestMethod]
    [TestCategory("slow")]
    public void HallAndHiddenFighter_ChangeOnlyThePicture()
    {
        var card = new FeatureCommand.Card(["jin", "sean"], Seed: 3, Org: "vfc", Rounds: 1);
        using var plain = FeatureCommand.Create(card);
        using var shown = FeatureCommand.Create(card);
        shown.Hall = new BroadcastHall(HallKind.Warehouse, shown.Layout, "VFC", Vector4.One, Vector4.One);
        var all = 0;
        var alone = 0;
        for (var i = 1; i <= 240 * 3; i++)
        {
            plain.Step(default, FeatureCommand.Dt);
            shown.Step(default, FeatureCommand.Dt);
            if (i % 60 == 0)
            {
                shown.Hall.Cheer(1f);
                shown.Hall.Advance(0.25f);
                shown.Unseen = null;
                BoxingRenderer.Fill(shown, showTargetGhosts: false, [], []);
                all = shown.BuildVoxelVolumes().Count;
                shown.Unseen = shown.Cpu;
                alone = shown.BuildVoxelVolumes().Count;
            }
        }

        Assert.IsTrue(alone < all && alone > 0, $"相手の体が外れていない: {all} → {alone}");
        Assert.IsTrue(shown.Hall.Spectators > 100, "客席が空");
        Assert.AreEqual(plain.StateChecksum(), shown.StateChecksum(), "見せ方が試合を変えた");
    }

    [TestMethod]
    public void HallSign_RejectsLettersItCannotDraw() =>
        Assert.ThrowsExactly<ArgumentException>(() => new BroadcastHall(HallKind.Warehouse, RingLayout.Cage, "xyz?", Vector4.One, Vector4.One));

    /// <summary>道場は、電光の字でなく連盟の印を掛ける。団体の略称が漢字でも撮れる。</summary>
    [TestMethod]
    public void Dojo_HangsTheCrest_WhateverTheFederationIsCalled()
    {
        var hall = new BroadcastHall(HallKind.Dojo, RingLayout.Cage, "全撲連", Vector4.One, Vector4.One);
        Assert.IsTrue(hall.Spectators > 100, "客席が空");
    }

    private static List<Dictionary<string, string>> Rows(string path)
    {
        var lines = File.ReadAllLines(path);
        var names = lines[0].Split(',');
        return [.. lines.Skip(1).Select(l => names.Zip(l.Split(',')).ToDictionary(p => p.First, p => p.Second))];
    }

    private static float Number(string s) => float.Parse(s, CultureInfo.InvariantCulture);
}
