using System.Numerics;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 血の描画の設計（描画だけ。試合に効かない）: 噴流は収縮期のピークだけ・普段は表面を伝う・床の血は途中で消えず乾いて同じ形で焼き付く・
/// 描画の設定を変えても試合の状態は同じ。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class BloodLookTests
{
    private static BleedOutlet Outlet(float pressure, float phase, float mouth = 3e-3f, float openness = 1f) =>
        new(Vector3.Zero, Vector3.UnitX, 5e-6f, pressure, true, Vector3.Zero, phase, 1.2f, null!, Vector3.Zero, mouth, openness);

    /// <summary>1 拍の 100 の位相のうち、空中へ噴く（塊が出る）位相の数。</summary>
    private static int Jets(BloodLook look, float pressure, float mouth = 3e-3f, float openness = 1f)
    {
        var rng = new BloodNoise();
        var jets = 0;
        for (var i = 0; i < 100; i++)
        {
            var streams = new BloodStreams(rng);
            var surface = streams.Emit("k", Outlet(pressure, i / 100f, mouth, openness), i / 100f, 1f / 240f, look);
            jets += streams.Count > 0 ? 1 : 0;
            Assert.IsTrue(surface >= 0f);
        }

        return jets;
    }

    [TestMethod]
    public void TheJet_DependsOnPressureMouthAndOpening()
    {
        var look = BloodLook.Default;
        var healthy = Jets(look, 1f);
        Assert.IsTrue(healthy > 50, $"血圧が保たれ、口が開いていれば、拍の大半で噴く（{healthy} / 100）");
        Assert.IsTrue(Jets(look, 0.5f) < healthy, "血を失って圧が下がれば噴流は減る");
        Assert.AreEqual(0, Jets(look, 0.15f), "低い圧では傷の周りを伝うだけ");
        Assert.AreEqual(0, Jets(look, 1f, openness: 0.05f), "出口が埋まった傷は噴かない");
        Assert.IsTrue(Jets(look, 0.5f, mouth: 6e-3f) > Jets(look, 0.5f, mouth: 1e-3f), "口が太いほど低い圧でも噴く");
    }

    /// <summary>縮まない口（頸動脈）は噴く力が落ちずに噴き続け、縮む口（手足）は同じ太さ・同じ圧でも数秒で流れと滴りになる。</summary>
    [TestMethod]
    public void AMouthThatStaysOpen_KeepsJetting_WhileAShrinkingOneTurnsToADrip()
    {
        (float Early, float Late) Airborne(float release)
        {
            var streams = new BloodStreams(new BloodNoise());
            const float h = 1f / 240f;
            var early = 0f;
            var late = 0f;
            var flow = 0f;
            for (var i = 0; i < 240 * 8; i++)
            {
                var phase = i * h * 1.2f;
                var before = streams.AirborneVolume();
                streams.Emit("k", Outlet(1f, phase) with { Release = release }, phase, h, BloodLook.Default);
                var added = streams.AirborneVolume() - before;
                early += i < 240 ? added : 0f;
                late += i >= 240 * 7 ? added : 0f;
                streams.Step(h, -50f, [], null, BloodLook.Default);
                flow += 5e-6f * h;
            }

            return (early / (flow / 8f), late / (flow / 8f));
        }

        var neck = Airborne(2.5f);
        var limb = Airborne(1f);
        Assert.IsTrue(neck.Late > 0.8f, $"縮まない口は 7 秒後も大半が空中へ噴く（{neck.Late:P0}）");
        Assert.IsTrue(limb.Early > 0.5f && limb.Late < 0.3f, $"縮む口は初めだけ噴く（{limb.Early:P0} → {limb.Late:P0}）");
    }

    [TestMethod]
    public void DramaticLook_JetsMoreThanRestrained()
    {
        Assert.IsTrue(Jets(BloodLook.Dramatic, 0.5f) > Jets(BloodLook.Default, 0.5f), "派手な設定は同じ血圧でも噴きやすい");
    }

    [TestMethod]
    public void AFasterHeart_FlattensThePulse()
    {
        var look = BloodLook.Default;
        Assert.IsTrue(look.PulseRetention(3f) < look.PulseRetention(1f), "心拍が速いほど波は均される");
        Assert.IsTrue(look.PulseRetention(0f) > 0.99f, "止まった心拍には均す相手がない");
    }

    [TestMethod]
    public void TheSurfaceShareIsTheRestOfTheFlow_NothingIsLost()
    {
        // 出た血は、空中の塊と体表の血に分かれるだけ（描画の設定で総量は変わらない）。
        var streams = new BloodStreams(new BloodNoise());
        var flow = 5e-6f * (1f / 240f);
        var surface = streams.Emit("k", Outlet(0.3f, 0.7f), 0.7f, 1f / 240f, BloodLook.Default);
        Assert.IsTrue(surface > 0f && surface <= flow * 3f, "低い圧・拍の谷では、ほぼ全部が表面を伝う");
    }

    [TestMethod]
    public void AJet_BreaksIntoFewBigBlobs_NotAFineSpray_AndKeepsItsVolume()
    {
        // 粘い（見かけの粘度が大きい）筋は、塊ごとに切れて少数の滴になる。細かい粒にばらけず、体積は保たれる。
        var look = BloodLook.Default with { JetFadeFloor = 1f };
        var streams = new BloodStreams(new BloodNoise());
        var landed = new List<BloodStreams.Parcel>();
        const float h = 1f / 240f;
        var emitted = 0f;
        var parcels = 0;
        for (var i = 0; i < 240; i++)
        {
            var before = streams.Count;
            var volumeBefore = streams.AirborneVolume();
            streams.Emit("k", Outlet(1f, i / 240f * 1.2f), i / 240f * 1.2f, h, look);
            emitted += streams.AirborneVolume() - volumeBefore; // 空中へ出た分（残りは体表を伝う）
            parcels += streams.Count - before;
            streams.Step(h, -50f, landed, null, look);
        }

        for (var i = 0; i < 480; i++)
        {
            streams.Step(h, -50f, landed, null, look); // 出血が止まった後、残りの区間も塊になる
        }

        Assert.IsTrue(parcels > 80, $"筋は細かい塊の列として出る（{parcels}）");
        Assert.IsTrue(streams.Count > 0 && streams.Count < parcels / 3, $"切れた筋は少数の塊になる（出た {parcels} → 空中 {streams.Count}）");
        Assert.AreEqual(emitted, streams.AirborneVolume(), emitted * 0.02f, "ひもが塊になっても体積は保たれる");
    }

    /// <summary>首の片側（30 ml/s、縮まない口）の噴流を、高さ 1 m から 3 秒噴かせて床に落とす。落ちた塊（体積・落ちた距離）と、各瞬間の「つながった筋の長さ」。</summary>
    private static (List<(float Volume, float Reach)> Landed, List<float> Unbroken) NeckJet(BloodLook look)
    {
        var streams = new BloodStreams(new BloodNoise());
        var landed = new List<BloodStreams.Parcel>();
        var all = new List<(float, float)>();
        var unbroken = new List<float>();
        const float h = 1f / 240f;
        for (var i = 0; i < 240 * 3; i++)
        {
            var phase = i * h * 1.2f;
            var outlet = Outlet(1f, phase) with { Point = Vector3.UnitY, Rate = 3e-5f, Release = 2.45f };
            streams.Emit("k", outlet, phase, h, look);
            landed.Clear();
            streams.Step(h, 0f, landed, null, look);
            all.AddRange(landed.Select(p => (p.Volume, p.Position.X)));
            if (i > 240)
            {
                unbroken.Add(streams.UnbrokenLength("k"));
            }
        }

        return (all, unbroken);
    }

    private static float At(IEnumerable<float> values, float share)
    {
        var sorted = values.Order().ToList();
        return sorted[(int)((sorted.Count - 1) * share)];
    }

    /// <summary>
    /// 噴流は傷口の近くだけつながっていて、着地する前に大小の滴に切れる（2026-12-25、ユーザーの指摘「血液が長い一本のひものように見える」）。
    /// 落ちる所もばらつくが、いちばん遠くへ届く距離は、むらも深い脈も無い噴流と同じくらい（「飛距離は一旦維持」）。
    /// </summary>
    [TestMethod]
    public void TheNeckJet_IsAStreamOnlyNearTheWound_ThenDropsOfManySizes()
    {
        var (landed, unbroken) = NeckJet(BloodLook.Default);
        var (even, _) = NeckJet(BloodLook.Default with { JetSpeedScatter = 0f, JetAngleScatter = 0f, PulseDepthScale = 0.6f, PulseSmoothing = 0.15f });
        var far = At(landed.Select(l => l.Reach), 0.9f);
        var evenFar = At(even.Select(l => l.Reach), 0.9f);
        var near = At(landed.Select(l => l.Reach), 0.1f);
        var stream = At(unbroken, 0.5f);
        var small = At(landed.Select(l => l.Volume), 0.1f);
        var big = At(landed.Select(l => l.Volume), 0.9f);
        Console.WriteLine($"つながった筋 {stream:F2} m（10〜90 % {At(unbroken, 0.1f):F2}〜{At(unbroken, 0.9f):F2}）、着地 {near:F2}〜{far:F2} m（むら無し {At(even.Select(l => l.Reach), 0.1f):F2}〜{evenFar:F2}）、滴 {small * 1e6f:F2}〜{big * 1e6f:F2} ml、数 {landed.Count}");
        Assert.IsTrue(stream > 0.05f, $"傷口の近くは連続した流れ（{stream:F2} m）");
        Assert.IsTrue(At(unbroken, 0.9f) < 0.6f * far, $"着地の前に切れている（つながった筋 {At(unbroken, 0.9f):F2} m、着地 {far:F2} m）");
        Assert.IsTrue(big > 3f * small, $"大小の滴が混ざる（{small:E1}〜{big:E1} m³）");
        Assert.IsTrue(far - near > 0.25f * far, $"落ちる所がばらつく（{near:F2}〜{far:F2} m）");
        Assert.AreEqual(evenFar, far, 0.15f * evenFar, "飛距離は保つ");
    }

    /// <summary>
    /// 裂けた口から出る血は、1 点からのきれいな 1 本でなく、縁のあちこちから、向き・太さのまちまちな何本もの筋になる（2026-12-25、ユーザーの指摘「ホースの先端からでるような綺麗な流路」）。
    /// 管の先が肉（あごなど）で塞がっているほど広く割れる。何本に割れても、出る血の量は同じ。
    /// </summary>
    [TestMethod]
    public void ATornMouth_SplitsTheJet_AndMoreSoWhenTheVesselFacesFlesh()
    {
        // 肉に掘った深さ 2 セルの穴で、前（+X）だけが開いている。管は、前を向く（ぶつからない）か、肉で埋まった上（+Y）を向く（ぶつかる）。
        static WoundMouth Mouth(Vector3 axis) => WoundMouth.Of(Vector3.Zero, new Vector3(0.014f), 5, axis, (x, y, z) => x < 0 || (x < 2 && (Math.Abs(y) > 1 || Math.Abs(z) > 2)));
        var open = Mouth(Vector3.UnitX);
        var struck = Mouth(Vector3.UnitY);
        Assert.IsTrue(open.Struck < 0.35f && struck.Struck > 0.9f, $"管の先が肉で塞がっているかを読む（{open.Struck:F2}・{struck.Struck:F2}）");
        Assert.IsTrue(struck.Lips.Length > 5 && struck.Lips.All(l => l.Direction.X > -0.2f), "血は開いた側へだけ抜ける");

        var (free, freeVolume) = Spread(open);
        var (split, splitVolume) = Spread(struck);
        var (single, singleVolume) = Spread(null);
        Console.WriteLine($"筋の数 {single.Count:F1}・{free.Count:F1}・{split.Count:F1}、向きの散らばり {single.Angle:F0}°・{free.Angle:F0}°・{split.Angle:F0}°、縁の幅 {split.Width * 1000f:F0} mm、量 {singleVolume * 1e6f:F1}・{freeVolume * 1e6f:F1}・{splitVolume * 1e6f:F1} ml");
        Assert.AreEqual(1f, single.Count, 0.01f, "口の形が無ければ 1 本");
        Assert.IsTrue(split.Count >= 4f && split.Count > free.Count, "ぶつかるほど多くの筋に割れる");
        Assert.IsTrue(split.Angle > 1.5f * free.Angle, "ぶつかるほど広く散る");
        Assert.IsTrue(split.Width is > 0.01f and < 0.06f, "1 点でなく、縁のあちこちから出る");
        Assert.AreEqual(singleVolume, splitVolume, 0.01f * singleVolume, "何本に割れても量は同じ");
        Assert.AreEqual(singleVolume, freeVolume, 0.01f * singleVolume);
    }

    /// <summary>
    /// 出た血が全部落ちれば、空中の塊の数は 0 に戻る（付随滴を二重に数えていて、長い出血では上限に届き、血が出なくなった）。
    /// 途中で流れが細って 1 本になり、また増えても、筋は固まらずに複数本へ戻る。
    /// </summary>
    [TestMethod]
    public void WhenAllTheBloodHasLanded_NothingIsLeftInTheCount_AndTheStrandsComeBack()
    {
        var look = BloodLook.Default with { ThreadViscosityScale = 1f, MinDropVolume = 2e-8f }; // 粘りが小さく、細かい滴まで描くほど付随滴が出る
        var mouth = WoundMouth.Of(Vector3.Zero, new Vector3(0.014f), 5, Vector3.UnitY, (x, y, z) => x < 0 || (x < 2 && (Math.Abs(y) > 1 || Math.Abs(z) > 2)));
        var streams = new BloodStreams(new BloodNoise());
        var landed = new List<BloodStreams.Parcel>();
        var shares = new List<float>();
        for (var i = 0; i < 960; i++)
        {
            var phase = i / 240f * 1.2f;
            var rate = i is > 240 and < 480 ? 3e-6f : 4e-5f;
            var outlet = Outlet(1f, phase) with { Point = Vector3.UnitY, Rate = rate, Release = 2.45f, Mouth = mouth, ToWorld = Matrix4x4.Identity };
            streams.Emit("k", outlet, phase, 1f / 240f, look);
            streams.Step(1f / 240f, 0f, landed, null, look);
            if (i > 600)
            {
                shares.Add(streams.StrandShares("k")[0]);
            }
        }

        for (var i = 0; i < 1200; i++)
        {
            streams.Step(1f / 240f, 0f, landed, null, look);
        }

        Assert.AreEqual(0f, streams.AirborneVolume(), 1e-12f, "全部落ちた");
        Assert.AreEqual(0, streams.Count, "空中に何も無ければ数も 0");
        Assert.IsTrue(shares.Max() > 0.1f, $"1 本だった筋も、また膨らむ（最大の割合 {shares.Max():F3}）");
    }

    private static ((float Count, float Angle, float Width) Shape, float Volume) Spread(WoundMouth? mouth)
    {
        var streams = new BloodStreams(new BloodNoise());
        var landed = new List<BloodStreams.Parcel>();
        var (count, angle, width, surface) = (0f, 0f, 0f, 0f);
        const int steps = 480;
        for (var i = 0; i < steps; i++)
        {
            var phase = i / 240f * 1.2f;
            var outlet = Outlet(1f, phase) with { Rate = 3e-5f, Release = 2.45f, Mouth = mouth, ToWorld = Matrix4x4.Identity };
            surface += streams.Emit("k", outlet, phase, 1f / 240f, BloodLook.Default);
            streams.Step(1f / 240f, -50f, landed, null, BloodLook.Default);
            var strands = streams.Strands("k").ToList();
            count += strands.Count / (float)steps;
            var mean = strands.Aggregate(Vector3.Zero, (a, s) => a + s.Direction);
            foreach (var (offset, direction) in strands)
            {
                angle += mean == Vector3.Zero ? 0f : float.RadiansToDegrees(MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(mean), direction), -1f, 1f))) / strands.Count / steps;
                width = MathF.Max(width, Vector3.Distance(offset, strands[0].Offset));
            }
        }

        return ((count, angle, width), surface + streams.AirborneVolume());
    }

    /// <summary>首から噴いている間も、傷の縁を濡らした血が首の皮膚を伝い、胸へ流れ落ちる。</summary>
    [TestMethod]
    public void ACutNeck_AlsoRunsDownTheSkinToTheChest()
    {
        using var game = WeaponDrills.StillMatch();
        var cpu = game.Cpu;
        BleedWound.OpenCarotid(cpu, 0);
        for (var t = 0f; t < 6f; t += 1f / 60f)
        {
            game.Step(default, 1f / 60f);
        }

        var body = cpu.Voxels!;
        foreach (var part in body.Layers)
        {
            Console.WriteLine($"{part.Kind} cell {part.Body.Grid.CellSize.X * 1000f:F1} mm: {game.Spill.WetCellsOn(part)} セル、{game.Spill.BloodOn(part) * 1e6f:F2} ml");
        }

        Assert.IsTrue(game.Spill.WetCellsOn(body.Face!) >= 5, "首の皮膚（顔の層）が濡れる");
        Assert.IsTrue(game.Spill.WetCellsOn(body.PartOf(cpu.Parts.Chest)!) >= 10, "胸へ流れ落ちる");
    }

    [TestMethod]
    public void TheFilm_TakeMovesBloodOffTheFloor_AndTheTotalIsKept()
    {
        var film = new BloodFilm(256);
        film.Place(new Vector2(0f, 0f), 2f);
        film.Deposit(Vector2.Zero, 2e-6f, 0f, Vector2.Zero, 2f, BloodLook.Default);
        var before = film.Volume();
        var taken = film.Take(Vector2.Zero, 0.05f, 0.5f, 0f);
        Assert.IsTrue(taken > 0f, "足の下の血を取れる");
        Assert.AreEqual(before, film.Volume() + taken, before * 0.001f, "取った分だけ床から減る（消えない）");
        film.Deposit(new Vector2(0.3f, 0f), taken, 0f, new Vector2(0.1f, 0f), 2f, BloodLook.Default);
        Assert.AreEqual(before, film.Volume(), before * 0.001f, "運んで塗れば元の総量に戻る");
    }

    [TestMethod]
    public void TheLook_DoesNotChangeTheBout()
    {
        using var restrained = WeaponDrills.StillMatch();
        using var dramatic = WeaponDrills.StillMatch();
        dramatic.Spill.Look = BloodLook.Dramatic;
        BleedWound.CutArtery(restrained.Cpu, restrained.Cpu.Parts.LeftUpperArm, 1f);
        BleedWound.CutArtery(dramatic.Cpu, dramatic.Cpu.Parts.LeftUpperArm, 1f);
        for (var t = 0f; t < 4f; t += 1f / 60f)
        {
            restrained.Step(default, 1f / 60f);
            dramatic.Step(default, 1f / 60f);
        }

        Assert.AreEqual(restrained.StateChecksum(), dramatic.StateChecksum(), "描画の設定は残りの血・出血ダメージを変えない");
        Assert.AreEqual(restrained.Cpu.BloodLoss, dramatic.Cpu.BloodLoss);
    }

    /// <summary>体の先から、流れ込む量 <paramref name="inflow"/> [m³/s] で 4 秒垂らし、離れて見える塊の数の平均と、糸がつながっている長さの平均、落ちた量を返す。</summary>
    private static (float Pieces, float Thread, float Volume) Drip(float inflow)
    {
        const float h = 1f / 240f;
        var look = BloodLook.Default;
        var streams = new BloodStreams(new BloodNoise());
        var tip = new BodyBlood.Tip(null!, BloodFluid.DripVolumeAt(0.014f)) { At = Vector3.UnitY };
        var noise = new BloodNoise();
        var landed = new List<BloodStreams.Parcel>();
        var (pieces, thread) = (0f, 0f);
        const int steps = 960;
        for (var i = 0; i < steps; i++)
        {
            tip.Pending += inflow * h;
            BodyBlood.PourFrom(tip, h, 0f, streams, noise, look);
            streams.Step(h, 0f, landed, null, look);
            pieces += streams.Pieces() / (float)steps;
            thread += streams.PourLength(tip) / steps;
        }

        return (pieces, thread, landed.Sum(p => p.Volume) + streams.AirborneVolume() + tip.Pending + tip.Owed);
    }

    /// <summary>
    /// 体の先から垂れる血は、量が多ければ途切れにくい糸、少なければ間の空いた滴になる（同じ式の流量だけの違い）。
    /// どちらも同じ高さに何十個もの粒が並ぶことはなく、量は保たれる（2026-12-27、ユーザーの指摘「全て粒なのが変」）。
    /// </summary>
    [TestMethod]
    public void BloodFallingFromTheBody_IsAThreadWhenPlenty_AndSparseDropsWhenLittle()
    {
        var little = Drip(5e-7f);
        var plenty = Drip(1e-5f);
        Console.WriteLine($"少ない: 塊 {little.Pieces:F1}・糸 {little.Thread * 100f:F0} cm、多い: 塊 {plenty.Pieces:F1}・糸 {plenty.Thread * 100f:F0} cm");
        Assert.AreEqual(5e-7f * 4f, little.Volume, 2e-9f, "量は保たれる");
        Assert.AreEqual(1e-5f * 4f, plenty.Volume, 4e-8f, "量は保たれる");
        Assert.IsTrue(little.Pieces < 2f, $"少ない血は、間の空いた滴（宙に平均 {little.Pieces:F1} 個）");
        Assert.IsTrue(plenty.Thread > 0.15f && plenty.Thread > 4f * little.Thread, $"多い血は、つながった糸（{plenty.Thread:F2} m）");
        Assert.IsTrue(plenty.Pieces < 12f, $"20 倍の血でも粒の群れにならない（{plenty.Pieces:F1} 個）");
    }

    /// <summary>
    /// 体から滴る血の 1 滴は、ぶら下がる接触の面が広いほど大きい（タテの法則 V ∝ r）。セル 1 つ分の接触（14 mm）の滴は傷の口（3 mm）の滴より大きく、
    /// 描く下限（MinDropVolume）以上になる。細かい点の霧にならず、同じ量の血が少ない数の滴になる。
    /// </summary>
    [TestMethod]
    public void DripGrowsWithContactAndStaysAboveMinimumDrawnDrop()
    {
        var cell = new FighterTuning().VoxelSize;
        var wide = BloodFluid.DripVolumeAt(cell);
        Assert.IsTrue(wide > 2f * BloodFluid.DripVolume, "セルの面で支えた滴は傷の口の滴より十分大きい");
        Assert.AreEqual(2f, BloodFluid.DripVolumeAt(2f * cell) / wide, 1e-4f, "滴の体積は接触の半径に比例する");
        Assert.IsTrue(wide >= BloodLook.Default.MinDropVolume, "体の滴は描く下限より小さくならない");
    }
}
