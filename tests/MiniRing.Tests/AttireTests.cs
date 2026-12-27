using System.Numerics;
using MiniRing.Attire;
using MiniRing.Characters;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>選手の服（docs/CLOTHING.md）: 描画だけで試合を変えない・体が壊れた所で裂ける・揺れる布が発散しない・場ごとに決まる。</summary>
[TestClass]
[TestCategory("slow")]
public class AttireTests
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    public void 服を着ても試合は1ビットも変わらない()
    {
        using var bare = Bout("jin", "konrad", dressed: false);
        using var dressed = Bout("jin", "konrad", dressed: true);
        for (var i = 0; i < 6 * 240; i++)
        {
            bare.Step(default, Dt);
            dressed.Step(default, Dt);
            if (i % 60 == 0)
            {
                Assert.AreEqual(bare.StateChecksum(), dressed.StateChecksum(), $"{i * Dt:0.00} s で服が試合に響いた");
            }
        }

        Assert.AreEqual(0, bare.Costumes.Count);
        Assert.AreEqual(2, dressed.Costumes.Count);
    }

    [TestMethod]
    public void コーナーの色の服は_赤と青に染まり_試合を変えない()
    {
        using var plain = Bout("jin", "konrad", dressed: true);
        using var corners = Bout("jin", "konrad", dressed: false);
        corners.CornerColors = true;
        corners.Occasion = plain.Occasion;
        corners.Dressed = true;
        for (var i = 0; i < 3 * 240; i++)
        {
            plain.Step(default, Dt);
            corners.Step(default, Dt);
        }

        Assert.AreEqual(plain.StateChecksum(), corners.StateChecksum(), "服の色が試合に響いた");
        for (var seat = 0; seat < 2; seat++)
        {
            Assert.IsTrue(Colours(corners.Costumes[seat]).Contains(BoxingGame.CornerCloth[seat]), $"席 {seat} の服にコーナーの色が無い");
            Assert.IsFalse(Colours(corners.Costumes[seat]).Contains(BoxingGame.CornerCloth[1 - seat]), $"席 {seat} の服に相手の色がある");
            Assert.AreEqual(plain.Costumes[seat].Panels.Count, corners.Costumes[seat].Panels.Count, "服の形は変わらない");
        }

        static IEnumerable<string?> Colours(Costume c) => [c.Clothes.Shirt, c.Clothes.Vest, c.Clothes.Jacket, c.Clothes.Trousers];
    }

    [TestMethod]
    public void コーナーの色はかぶり物にも付く()
    {
        // 青コーナーの選手が赤いターバンのまま出て、どちらの選手か分かりにくかった。
        using var game = Bout("jin", "vikram", dressed: false);
        game.Occasion = "cage";
        game.CornerColors = true;
        game.Dressed = true;
        Assert.AreEqual(BoxingGame.CornerCloth[1], game.Costumes[1].Hat?.Color);
    }

    [TestMethod]
    public void 斬られると布が裂け_裂けた布は戻らず_揺れる布は飛び散らない()
    {
        using var game = Bout("jin", "konrad", dressed: true);
        var layers = game.AllFighters.SelectMany(f => f.Voxels!.Layers).Where(p => p.Cover is not null).ToArray();
        var before = layers.Sum(p => p.Cover!.Whole);
        Assert.IsTrue(before > 2000, $"布のセルが少ない: {before}");
        Assert.IsTrue(game.Panels.Count >= 2, "揺れる布が無い");
        var last = before;
        for (var i = 0; i < 10 * 240; i++)
        {
            game.Step(default, Dt);
            if (i % 120 != 0)
            {
                continue;
            }

            var whole = layers.Sum(p => p.Cover!.Whole);
            Assert.IsTrue(whole <= last, "裂けた布が戻った");
            last = whole;
            foreach (var (wearer, panel) in game.Panels)
            {
                foreach (var p in panel.Positions)
                {
                    Assert.IsTrue(float.IsFinite(p.X + p.Y + p.Z), "布が発散した");
                    Assert.IsTrue(panel.Whole == 0 || Vector3.Distance(p, wearer.PelvisPosition) < 4f, $"布が体から {Vector3.Distance(p, wearer.PelvisPosition):0.0} m 離れた");
                }
            }
        }

        Assert.IsTrue(last < before, "10 秒の斬り合いで布が 1 セルも裂けていない");
    }

    [TestMethod]
    public void 全部が布の服も試合を変えず_体から離れず_斬られると裂ける()
    {
        using var bare = Bout("jin", "konrad", dressed: false);
        using var dressed = Bout("jin", "konrad", dressed: true, allCloth: true);
        var before = dressed.Garments.Sum(g => g.Garment.Whole);
        Assert.AreEqual(4, dressed.Garments.Count, "二人の上着とズボン");
        var last = before;
        var (plain, cloth) = (new System.Diagnostics.Stopwatch(), new System.Diagnostics.Stopwatch());
        for (var i = 0; i < 6 * 240; i++)
        {
            plain.Start();
            bare.Step(default, Dt);
            plain.Stop();
            cloth.Start();
            dressed.Step(default, Dt);
            cloth.Stop();
            if (i % 60 != 0)
            {
                continue;
            }

            Assert.AreEqual(bare.StateChecksum(), dressed.StateChecksum(), $"{i * Dt:0.00} s で服が試合に響いた");
            var whole = dressed.Garments.Sum(g => g.Garment.Whole);
            Assert.IsTrue(whole <= last, "裂けた布が戻った");
            last = whole;
            foreach (var (wearer, garment) in dressed.Garments)
            {
                foreach (var p in garment.Positions)
                {
                    Assert.IsTrue(float.IsFinite(p.X + p.Y + p.Z), "布が発散した");
                    Assert.IsTrue(Vector3.Distance(p, wearer.PelvisPosition) < 5f, "布が飛び散った");
                }
            }
        }

        Console.WriteLine($"四角 {before} → {last}、粒 {dressed.Garments.Sum(g => g.Garment.Points)}、試合だけ {plain.Elapsed.TotalMilliseconds / 360:0.00} ms・布あり {cloth.Elapsed.TotalMilliseconds / 360:0.00} ms（60 Hz の 1 コマあたり）");
        Assert.IsTrue(last < before, "6 秒の斬り合いで布が裂けていない");
    }

    [TestMethod]
    public void 体の中を見せる人だけ_布の服を描かない()
    {
        using var game = Bout("jin", "konrad", dressed: true, allCloth: true);
        for (var i = 0; i < 4; i++)
        {
            game.Step(default, Dt);
        }

        int Drawn(Voxels.AnatomyView? view)
        {
            game.Anatomy = view;
            var instances = new List<Aigis.Render.PrimitiveInstance>();
            game.AddPanels(instances);
            return instances.Count;
        }

        var (all, one, none) = (Drawn(null), Drawn(new Voxels.AnatomyView { Depth = 1, Seat = 0 }), Drawn(new Voxels.AnatomyView { Depth = 1 }));
        Assert.IsTrue(all > one && one > none, $"布の三角形: 全員 {all}・一人を開く {one}・全員を開く {none}");
        Assert.AreEqual(0, none, "開いた体の上に布が残っている");
    }

    [TestMethod]
    public void 布の服の下のセルだけに印が付き_腕と胴の布は別の番号_破れると印が減る()
    {
        using var shell = Bout("jin", "konrad", dressed: true);
        shell.Step(default, Dt);
        Assert.IsTrue(shell.UnderCloth == 0f && shell.Player.Voxels!.Layers.All(p => p.Shelter is null && p.Worn == 0), "殻の服では、体の描き方を変えない");

        using var game = Bout("jin", "konrad", dressed: true, allCloth: true);
        for (var i = 0; i < 4; i++)
        {
            game.Step(default, Dt); // 布は 120 Hz
        }

        Assert.IsGreaterThan(0f, game.UnderCloth);
        int Marked(BodyPartKind kind) => game.AllFighters.Sum(f => f.Voxels!.Layers.Where(p => p.Kind == kind).Sum(p => p.Shelter?.Cells.Count(c => c) ?? 0));
        Assert.IsGreaterThan(0, Marked(BodyPartKind.Chest));
        Assert.IsGreaterThan(0, Marked(BodyPartKind.Thigh));
        Assert.AreEqual(0, Marked(BodyPartKind.Head), "頭には服が掛からない");
        foreach (var fighter in game.AllFighters)
        {
            var arms = fighter.Voxels!.Layers.Where(p => p.Kind == BodyPartKind.UpperArm).Select(p => p.Worn).ToArray();
            var trunk = fighter.Voxels!.Layers.First(p => p.Kind == BodyPartKind.Chest).Worn;
            Assert.AreEqual(2, arms.Distinct().Count(), "左右の腕の布は別");
            Assert.IsFalse(arms.Contains(trunk), "腕と胴の布は別");
        }

        Assert.AreEqual(2, game.AllFighters.Select(f => f.Voxels!.Layers.First(p => p.Kind == BodyPartKind.Chest).Worn).Distinct().Count(), "二人の布は別");
        int All() => game.AllFighters.Sum(f => f.Voxels!.Layers.Sum(p => p.Shelter?.Cells.Count(c => c) ?? 0));
        var before = All();
        for (var i = 0; i < 6 * 240; i++)
        {
            game.Step(default, Dt);
        }

        Assert.IsLessThan(before, All(), "6 秒の斬り合いで、布の下のセルが減っていない");
    }

    [TestMethod]
    public void 会場の見せ方が服の場を決め_多足の体と防具の人は着ない()
    {
        var wardrobe = Wardrobe.Shipped;
        foreach (var id in new[] { "station", "restaurant", "building", "demolition", "press-factory" })
        {
            Assert.IsTrue(StagingCatalog.For(id)?.Attire is { } occasion && wardrobe.Occasions.Contains(occasion), $"{id} の服の場が無い");
        }

        foreach (var person in wardrobe.People)
        {
            Assert.IsNotNull(CharacterRoster.Get(person), person);
        }

        using var game = Bout("jin", "galva", dressed: true);
        Assert.IsTrue(game.AllFighters[0].Voxels!.Layers.Any(p => p.Cover is not null));
        Assert.IsTrue(game.AllFighters[1].Voxels!.Layers.All(p => p.Cover is null), "多足の体に人の服を着せた");
    }

    [TestMethod]
    public void 剣道は袴と素足で_上は裸が基本()
    {
        var wardrobe = Wardrobe.Shipped;
        var chosen = Enumerable.Range(0, 200).Select(i => wardrobe.For("kendo", [$"選手{i}"]).Single()).ToArray();
        Assert.IsTrue(chosen.All(c => c.Barefoot && c.Leg == 2f && c.Panels.Any(p => p.Part == BodyPartKind.Pelvis)), "全員が袴と素足");
        Assert.IsGreaterThan(chosen.Length / 2, chosen.Count(c => c.Sleeve < 0f), "半分より多くが上半身裸");
        Assert.IsTrue(chosen.Any(c => c.Sleeve >= 0f), "上に着る人もいる");

        using var game = Bout("jin", "konrad", dressed: false);
        game.Occasion = "kendo";
        game.Dressed = true;
        var layers = game.Player.Voxels!.Layers;
        Assert.IsTrue(game.Costumes[0].Sleeve < 0f && layers.Where(p => p.Kind is BodyPartKind.Chest or BodyPartKind.Abdomen or BodyPartKind.UpperArm or BodyPartKind.Forearm).All(p => p.Cover is null), "上半身に布がある");
        Assert.IsTrue(layers.Where(p => p.Kind is BodyPartKind.Pelvis or BodyPartKind.Thigh or BodyPartKind.Shin).All(p => p.Cover is not null), "袴が無い");
        var foot = layers.First(p => p.Kind == BodyPartKind.Foot);
        var grid = foot.Body.Grid;
        var skin = grid.Palette[Voxels.BoxerAnatomy.Skin].SurfaceColor;
        var painted = Enumerable.Range(0, grid.CellCount).Select(i => foot.Cover!.Painted(i)).OfType<Vector4>().ToArray();
        Assert.IsTrue(painted.Length > 0 && painted.All(c => Vector4.Distance(c, skin) < 1e-3f), "足が、着ている人の肌の色でない");
    }

    [TestMethod]
    public void 同じ場の二人は違う服を着て_選び方は決定的()
    {
        var wardrobe = Wardrobe.Shipped;
        foreach (var occasion in wardrobe.Occasions)
        {
            var people = new[] { "誰か", "別の誰か", "もう一人" };
            var chosen = wardrobe.For(occasion, people).Select(c => c.Name).ToArray();
            Assert.AreEqual(3, chosen.Distinct().Count(), occasion);
            CollectionAssert.AreEqual(chosen, wardrobe.For(occasion, people).Select(c => c.Name).ToArray());
        }
    }

    [TestMethod]
    public void 書き間違えた衣装だんすは読み込みで断る()
    {
        Assert.ThrowsExactly<ArgumentException>(() => Wardrobe.FromJson("""{"costumes": {}, "occasions": {"x": ["無い服"]}, "people": {}}"""));
        Assert.ThrowsExactly<ArgumentException>(() => Wardrobe.FromJson("""{"costumes": {"a": {"Clothes": {"Shirt": "赤"}}}, "occasions": {"x": ["a"]}, "people": {}}"""));
        Assert.ThrowsExactly<ArgumentException>(() => Wardrobe.FromJson("""{"costumes": {"a": {"Panels": [{"Part": "Pelvis", "Length": 9, "Color": "#ffffff"}]}}, "occasions": {"x": ["a"]}, "people": {}}"""));
    }

    [TestMethod]
    public void 紺や濃い灰色の布は鉄として描かれない()
    {
        // 描画は、青 − 赤 が 0.03 を超える灰色のセルを鉄として描く（CinematicShaders.VoxelFragment）。
        var navy = ClothCover.NotIron(new Vector3(0.184f, 0.2f, 0.239f));
        Assert.IsLessThan(0.03f, navy.Z - navy.X);
        // 鮮やかな青は、もとから鉄に見えないので変えない。
        var blue = new Vector3(0.1f, 0.2f, 0.6f);
        Assert.AreEqual(blue, ClothCover.NotIron(blue));
    }

    private static BoxingGame Bout(string red, string blue, bool dressed, bool allCloth = false)
    {
        var corners = CharacterBout.For(CharacterRoster.Get(red), CharacterRoster.Get(blue), 1, referee: false);
        var game = new BoxingGame(null, 1, corners) { Occasion = "commute", AllCloth = allCloth };
        game.Dressed = dressed;
        return game;
    }
}
