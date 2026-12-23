using System.Numerics;
using Aigis.Foundation.Voxels;
using MiniRing.Audio;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Materials;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// ライトセーバー（docs/LIGHTSABER.md）: プラズマの刃は押さずに熱で取り去り、刃どうしは押し合う。柄は刀と同じ扱い（型・握り・教科書）。
/// 期待値は物理の不変量と同じビルドの中の比べ（金型を持たない）。
/// </summary>
[TestClass]
public sealed class LightsaberTests
{
    [TestMethod]
    public void Hilt_IsKatanaHandled_AndOnlyTheSteelHiltHasMass()
    {
        Assert.AreEqual(WeaponKind.Katana, Weapon.HandlingOf(WeaponKind.Lightsaber));
        Assert.AreEqual(Weapon.TwoHandGripsOf(WeaponKind.Katana), Weapon.TwoHandGripsOf(WeaponKind.Lightsaber), "the hands hold it where they hold a katana");
        Assert.AreEqual(Weapon.TipOf(WeaponKind.Katana).X, Weapon.TipOf(WeaponKind.Lightsaber).X, 1e-6f, "the blade reaches as far as the katana's point");

        var hilt = Weapon.Build(WeaponKind.Lightsaber);
        Assert.AreEqual(0, hilt.Remaining(BoxerAnatomy.Plasma), "the plasma is not in the contact grid");
        var mass = Weapon.MassOf(WeaponKind.Lightsaber);
        Assert.IsTrue(mass is > 0.5f and < 1.2f, $"a steel hilt of a real saber's weight (0.5-1.2 kg): {mass:0.00} kg");
        Assert.IsLessThan(Weapon.MassOf(WeaponKind.Katana), mass, "lighter than a katana: the blade weighs nothing");

        var blade = Weapon.LightsaberBlade();
        Assert.IsGreaterThan(0, blade.Remaining(BoxerAnatomy.Plasma));
        Assert.AreEqual(blade.FilledCount, blade.Remaining(BoxerAnatomy.Plasma), "the blade is all plasma");
    }

    [TestMethod]
    public void Ablation_CostsMoreHeatForDenserHarderToBoilMaterial()
    {
        // 1 m³ を取り去る熱 = 密度 × 取り去る熱。鋼は融かすだけで 1 kg あたりは肉より少ないが、密度が 7 倍で体積あたりは肉より多い。
        float PerVolume(Aigis.Foundation.Voxels.VoxelMechanics m) => m.Density * MaterialTable.AblationOf(m);
        Assert.IsGreaterThan(PerVolume(MaterialTable.Muscle), PerVolume(MaterialTable.Iron));
        Assert.IsGreaterThan(PerVolume(MaterialTable.Muscle), PerVolume(MaterialTable.Bone));
        Assert.IsLessThan(MaterialTable.AblationOf(MaterialTable.Muscle), MaterialTable.AblationOf(MaterialTable.Iron), "per kilogram, melting steel costs less than boiling flesh");

        // 10 m/s で振った刃は、3.5 mm の鋼のセルを通り抜ける間に融かす（刃の太さ + セルを 10 m/s で通る時間の熱）。
        var cell = 0.003521f;
        var dwell = ((2f * Weapon.SaberBladeRadius) + cell) / 10f;
        var deposited = MaterialTable.PlasmaHeatFlux * cell * cell * dwell;
        var needed = MaterialTable.Iron.Density * cell * cell * cell * MaterialTable.AblationOf(MaterialTable.Iron);
        Assert.IsGreaterThan(needed, deposited);
    }

    private static BoxingGame Game() =>
        new(seed: 1, corners: new BoxingCorners("champion", _ => new StandGuard(), _ => new StandGuard()));

    private static void Steps(BoxingGame game, int steps)
    {
        for (var i = 0; i < steps; i++)
        {
            game.Step(default, 1f / 240f);
        }
    }

    private static MiniRing.Voxels.VoxelPart Chest(Fighter f) => f.Voxels!.Parts.First(p => p.Kind == BodyPartKind.Chest);

    /// <summary>口の筒の、軸に近い 1 列のセル（どの輪切りにも 1 つずつ入る）を全部壊す。</summary>
    private static int BreakMouthColumn(Weapon saber)
    {
        var grid = saber.Body.Grid;
        var (nx, ny, nz) = grid.Dimensions;
        var removed = new List<RemovedVoxel>();
        var count = 0;
        for (var x = 0; x < nx; x++)
        {
            for (var y = 0; y < ny; y++)
            {
                for (var z = 0; z < nz; z++)
                {
                    var c = grid.CellCenter(x, y, z);
                    var inMouth = c.X <= Weapon.SaberBladeFrom && c.X >= Weapon.SaberBladeFrom - 0.014f;
                    if (inMouth && grid.At(x, y, z) != 0 && MathF.Abs(c.Y) <= grid.CellSize.X && MathF.Abs(c.Z) <= grid.CellSize.X)
                    {
                        grid.Break(grid.Index(x, y, z), removed);
                        count++;
                    }
                }
            }
        }

        return count;
    }

    [TestMethod]
    [TestCategory("slow")]
    public void ASaberWhoseMouthIsBroken_BurnsNothing_AndItsBladeGoesOut()
    {
        // 口のセルの有無で決まる（材料で壊れる）: 口が無事な間は焼き、口の筒の軸の列を壊すと刃が消えて何も焼かない。
        int Run(bool breakMouth, out bool lit)
        {
            using var game = Game();
            Steps(game, 60);
            var chest = Chest(game.Player);
            var s = game.World.GetState(chest.Body.BodyId);
            var side = Vector3.Transform(Vector3.UnitX, s.Orientation);
            var orientation = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(BasisWithX(side)));
            var saber = game.AddWeapon(WeaponKind.Lightsaber, s.Position - (side * 0.12f), orientation);
            Assert.IsTrue(saber.MouthIntact, "a new hilt's mouth is whole");
            if (breakMouth)
            {
                Assert.IsGreaterThan(0, BreakMouthColumn(saber));
                Assert.IsFalse(saber.MouthIntact, "no slice of the mouth is whole once the axis column is gone");
            }

            var before = chest.Body.Grid.FilledCount;
            Steps(game, 2);
            lit = saber.Plasma!.Lit;
            return before - chest.Body.Grid.FilledCount;
        }

        var whole = Run(false, out var litWhole);
        var broken = Run(true, out var litBroken);
        Assert.IsTrue(litWhole);
        Assert.IsGreaterThan(20, whole);
        Assert.IsFalse(litBroken, "the blade goes out with its mouth");
        Assert.AreEqual(0, broken, "a blade that is out burns nothing");
    }

    [TestMethod]
    [TestCategory("slow")]
    public void ASaberLetGoOf_GoesOut_AndLightsAgainWhenGripped()
    {
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("champion", _ => new StandGuard(), _ => new StandGuard(), PlayerWeapon: WeaponKind.Lightsaber, PlayerTwoHanded: true));
        Steps(game, 30);
        var saber = game.WeaponOf(game.Player)!;
        Assert.IsTrue(saber.Plasma!.Lit, "held: lit");
        Assert.AreSame(saber, game.WeaponOf(game.Player));
        game.Player.Unwield(BoxingGame.WeaponHand);
        Steps(game, 3);
        Assert.IsFalse(saber.Plasma.Lit, "dropped from the hand: the blade goes out");
        Assert.AreEqual(0, game.PlasmaBlades().Count, "an out blade is not drawn, lit or listed");
    }

    [TestMethod]
    public void AHeatSealedCell_IsDrawnCharred_WithoutChangingTheGrid()
    {
        var grid = new Aigis.Foundation.Voxels.VoxelGrid(BoxerAnatomy.Palette, new Vector3(0.02f, 0.02f, 0.02f), 0.01f, (_, _) => BoxerAnatomy.Iron);
        var volume = Aigis.Render.Voxels.VoxelVolume.For(grid);
        volume.Sync(grid);
        var index = grid.Index(1, 1, 1);
        var plain = volume.Rgba[(4 * index)..((4 * index) + 3)].Select(b => (int)b).Sum();
        var version = grid.Version;
        grid.Seal(index);
        grid.Seal(grid.Index(2, 1, 1));
        volume.Sync(grid); // Seal は版を変えないので、別の変更と同じ歩に起きる。今は印だけ付けて、版を進めた後に描き直す
        grid.Break(grid.Index(0, 0, 0), new List<RemovedVoxel>());
        volume.Sync(grid);
        var charred = volume.Rgba[(4 * index)..((4 * index) + 3)].Select(b => (int)b).Sum();
        Assert.IsLessThan(plain, charred, "a sealed cell is drawn darker (charred)");
        Assert.AreEqual(version + 1, grid.Version, "drawing and sealing leave the grid as it is (only the Break changed it)");
    }

    [TestMethod]
    [TestCategory("slow")]
    public void ABladeThroughTheChest_RemovesTheCellsItTouches_WithoutPushingTheBody()
    {
        // 刃を胸の中を横に通る所に置く（動かない刃）。熱で触れたセルが消え、胸は押されない: 胸の速さの変わり方は、何も置かない同じ試合と同じ。
        (int Removed, Vector3 Push) Run(WeaponKind? kind, out int sealedCells)
        {
            using var game = Game();
            Steps(game, 60);
            var chest = Chest(game.Player);
            var s = game.World.GetState(chest.Body.BodyId);
            var before = chest.Body.Grid.FilledCount;
            var side = Vector3.Transform(Vector3.UnitX, s.Orientation);
            // 刃の真ん中（局所 X ≈ 0.12）が胸の中心に来るように置く。刃は胸を左右に貫く。
            var orientation = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(BasisWithX(side)));
            if (kind is { } k)
            {
                game.AddWeapon(k, s.Position - (side * 0.12f), orientation);
            }

            var v0 = game.World.GetState(chest.Body.BodyId).LinearVelocity;
            Steps(game, 2);
            var v1 = game.World.GetState(chest.Body.BodyId).LinearVelocity;
            var grid = chest.Body.Grid;
            sealedCells = Enumerable.Range(0, grid.CellCount).Count(i => grid.AtIndex(i) != 0 && grid.IsSealed(i));
            return (before - grid.FilledCount, v1 - v0);
        }

        var saber = Run(WeaponKind.Lightsaber, out var sealedCells);
        var none = Run(null, out _);
        Assert.IsGreaterThan(20, saber.Removed, $"the plasma took away the cells it touched ({saber.Removed})");
        Assert.IsGreaterThan(0, sealedCells, "the cut face the plasma left is sealed by heat (nothing seeps from it)");
        Assert.AreEqual(0, none.Removed);
        var extra = (saber.Push - none.Push).Length();
        Assert.IsLessThan(0.05f, extra, $"the plasma does not push the chest: its velocity changes as with nothing there ({extra:0.000} m/s more)");
    }

    [TestMethod]
    [TestCategory("slow")]
    public void AnArteryCutByHeat_DoesNotBleed_WhileTheSameCutLeftOpenDoes()
    {
        // 太ももの動脈を真ん中の 3 分の 1 で断つ（同じセル）。焼いて塞いだ方（Fighter.Cauterize: 刃の熱の凝固）は噴き出さず、塞がない方は血が出る。
        // 刃が管に触れずに皮膚だけを焼いた（burnedArtery 偽）なら、刀で開いた傷は塞がらない。
        (float Rate, float Lost) Run(bool cauterize, bool burnedArtery = true)
        {
            using var game = Game();
            Steps(game, 30);
            var thigh = game.Player.Voxels!.Parts.First(p => p.Kind == BodyPartKind.Thigh);
            var grid = thigh.Body.Grid;
            var (_, h, _) = grid.Dimensions;
            var removed = new List<Aigis.Foundation.Voxels.RemovedVoxel>();
            for (var i = 0; i < grid.CellCount; i++)
            {
                if (grid.AtIndex(i) == BoxerAnatomy.Artery && grid.Coordinates(i).Y is var y && y > h / 3 && y < 2 * h / 3)
                {
                    grid.Break(i, removed, neighbourStain: 0f);
                }
            }

            Assert.IsNotEmpty(removed, "the thigh holds an artery to cut");
            if (cauterize)
            {
                game.Player.Cauterize(thigh, burnedArtery ? removed : [new Aigis.Foundation.Voxels.RemovedVoxel(Vector3.Zero, BoxerAnatomy.Skin, true)]);
            }

            Steps(game, 2);
            var rate = game.Player.BleedRate;
            Steps(game, 60);
            return (rate, game.Player.BloodLost);
        }

        var open = Run(false);
        var sealedCut = Run(true);
        Assert.IsGreaterThan(0f, open.Rate, "the open cut bleeds");
        Assert.AreEqual(0f, sealedCut.Rate, 1e-9f, "the cut sealed by heat does not");
        Assert.IsLessThan(0.1f * open.Lost, sealedCut.Lost, $"blood lost: sealed {sealedCut.Lost * 1e6f:0} mL vs open {open.Lost * 1e6f:0} mL");
        Assert.IsGreaterThan(0f, Run(true, burnedArtery: false).Rate, "a graze of the skin does not seal an artery the blade never touched");
    }

    [TestMethod]
    [TestCategory("slow")]
    public void ABladeLaidOnAKatana_MeltsTheSteel_AndTwoBladesPushApartInstead()
    {
        using var game = Game();
        Steps(game, 2);
        var at = new Vector3(0f, 3f, 0f);
        var across = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f);
        var katana = game.AddWeapon(WeaponKind.Katana, at, Quaternion.Identity);
        var saber = game.AddWeapon(WeaponKind.Lightsaber, at + new Vector3(0.1f, 0f, -0.12f), across); // 刃が刀身を横切る
        var steel = katana.Body.Grid.Remaining(BoxerAnatomy.Iron);
        Steps(game, 1);
        Assert.IsLessThan(steel, katana.Body.Grid.Remaining(BoxerAnatomy.Iron), "the plasma melted through the steel it lay on");
        Assert.IsTrue(game.PlasmaBurns.Any(b => b.Target == katana && b.Cells > 0));

        // 2 本の刃が向かい合って近づく: すり抜けずに押し返され、柄は焼けない。
        using var duel = Game();
        Steps(duel, 2);
        // 上から見て十字に交わる 2 本を、高さを 10 cm ずらして置き、上下から近づける（刃 a は −Z へ、刃 b は +X へ伸びる）。
        var a = duel.AddWeapon(WeaponKind.Lightsaber, at + new Vector3(-0.05f, -0.05f, 0f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f));
        var b = duel.AddWeapon(WeaponKind.Lightsaber, at + new Vector3(0f, 0.05f, -0.12f), Quaternion.Identity);
        duel.World.SetLinearVelocity(a.Body.BodyId, new Vector3(0f, 3f, 0f));
        duel.World.SetLinearVelocity(b.Body.BodyId, new Vector3(0f, -3f, 0f));
        var hiltA = a.Body.Grid.FilledCount;
        var hiltB = b.Body.Grid.FilledCount;
        var clashed = false;
        for (var i = 0; i < 24; i++)
        {
            Steps(duel, 1);
            clashed |= duel.PlasmaClashes.Count > 0;
        }

        Assert.IsTrue(clashed, "the blades met");
        var va = duel.World.GetState(a.Body.BodyId).LinearVelocity.Y;
        var vb = duel.World.GetState(b.Body.BodyId).LinearVelocity.Y;
        Assert.IsLessThan(0f, va - vb, $"they bounced apart instead of passing through ({va:0.00} vs {vb:0.00} m/s)");
        Assert.IsLessThan(duel.World.GetState(b.Body.BodyId).Position.Y, duel.World.GetState(a.Body.BodyId).Position.Y, "the lower blade stayed below");
        Assert.AreEqual(hiltA, a.Body.Grid.FilledCount, "a blade does not burn the other saber's hilt it never touched");
        Assert.AreEqual(hiltB, b.Body.Grid.FilledCount);
    }

    [TestMethod]
    public void Hikaru_IsJinsFrameWithALightsaber_AndTheForecastGuessDefense()
    {
        var hikaru = CharacterRoster.Get("hikaru");
        var jin = CharacterRoster.Get("jin");
        Assert.AreEqual(WeaponKind.Lightsaber, hikaru.Weapon);
        Assert.AreEqual(jin.Build with { Muscle = 0.95f }, hikaru.Build, "the same frame as Jin; Jin alone gained muscle on 2026-12-23 (docs/WEAPON_DEFENSE.md section 37)");
        Assert.AreEqual(jin.StyleName, hikaru.StyleName, "the same textbook as Jin");
        var style = hikaru.WeaponStyle ?? WeaponCatalog.Textbook(WeaponKind.Lightsaber);
        Assert.IsTrue(style.Defense.Forecast && style.Defense.Early && style.Defense.Guess, "the defense branch's best combination");
        Assert.IsTrue(FormSwordsman.Handles(hikaru.Weapon), "moved by the katana forms");
    }

    [TestMethod]
    public void PlasmaSounds_AreDeterministic_AndNotSilent()
    {
        foreach (var pcm in new[] { PlasmaSound.Clash(0.8f, 3), PlasmaSound.Burn(30, 0.7f, 3), PlasmaSound.Hum(4f, 3) })
        {
            Assert.IsGreaterThan(1000, pcm.Length);
            Assert.IsTrue(pcm.Any(b => b != 0));
        }

        CollectionAssert.AreEqual(PlasmaSound.Clash(0.5f, 7), PlasmaSound.Clash(0.5f, 7));
        CollectionAssert.AreNotEqual(PlasmaSound.Clash(0.5f, 7), PlasmaSound.Burn(10, 0.5f, 7));
    }

    private static Matrix4x4 BasisWithX(Vector3 x)
    {
        var up = MathF.Abs(Vector3.Dot(x, Vector3.UnitY)) > 0.9f ? Vector3.UnitZ : Vector3.UnitY;
        var z = Vector3.Normalize(Vector3.Cross(x, up));
        var y = Vector3.Cross(z, x);
        return new Matrix4x4(x.X, x.Y, x.Z, 0f, y.X, y.Y, y.Z, 0f, z.X, z.Y, z.Z, 0f, 0f, 0f, 0f, 1f);
    }
}
