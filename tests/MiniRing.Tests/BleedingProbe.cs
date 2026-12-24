using System.Globalization;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 調査用（2026-12-16、出血と脳の酸素）: 構えて立つ CPU の動脈・臓器を傷つけ（セルを空にする）、血の喪失・圧・脳の酸素・意識の時間の経過と、
/// 意識がダウンの線を割るまで・死ぬまでの時間を出す。傷の種類は <see cref="BleedWound"/>。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class BleedingProbe
{
    [TestMethod]
    [DataRow("brachial", 600f)]
    [DataRow("brachial-partial", 600f)]
    [DataRow("femoral", 400f)]
    [DataRow("carotid-one", 300f)]
    [DataRow("carotid-both", 120f)]
    [DataRow("neck-open-one", 400f)]
    [DataRow("neck-open-both", 120f)]
    [DataRow("aorta", 120f)]
    [DataRow("heart44", 300f)]
    [DataRow("none", 30f)]
    public void TimeCourse(string wound, float seconds)
    {
        if (Environment.GetEnvironmentVariable("BLEED_WOUNDS") is { Length: > 0 } only && !only.Split(',').Contains(wound))
        {
            return; // 調べる傷だけを回す（例: BLEED_WOUNDS=carotid-both,none）
        }

        using var game = BleedWound.Match();
        var cpu = game.Cpu;
        BleedWound.Apply(game, cpu, wound);
        var knockout = float.NaN;
        var deadAt = float.NaN;
        var step = 1f / 60f;
        for (var t = 0f; t < seconds && !cpu.IsDead; t += step)
        {
            game.Step(default, step);
            deadAt = cpu.IsDead ? t : deadAt;
            if (float.IsNaN(knockout) && cpu.Consciousness < FighterTuning.Default.KnockoutConsciousness)
            {
                knockout = t;
            }

            if (MathF.Abs(t % 10f) < step * 0.5f || (t < 20f && MathF.Abs(t % 2f) < step * 0.5f))
            {
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"t={t,6:F1} lost={cpu.BloodLoss:P1} bleed={cpu.BleedRate * 1e6f,6:F1}ml/s P={cpu.ArterialPressure:F2} supply={cpu.BrainSupply:F2} O2={cpu.BrainOxygen:F2} perf={cpu.BrainPerfusion:F2} debt={cpu.BrainDebt,5:F1} c={cpu.Consciousness:F2} tone={cpu.Tone:F2} blood={cpu.BloodOxygen:F2} state={cpu.State}"));
            }
        }

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"== {wound}: knockout at {knockout:F1} s, dead at {deadAt:F1} s ({cpu.DeathCause}) lost={cpu.BloodLoss:P1} volume={cpu.BloodVolume * 1e3f:F2} L cardiacOutput={cpu.CardiacOutput * 6e7f:F0} ml/min"));
        foreach (var s in cpu.BleedSources())
        {
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"   {s.Name,-14} rate={s.Rate * 1e6f,6:F2} ml/s open={s.Open:F2} plug={s.Plug:F2}"));
        }
    }

    /// <summary>
    /// 拳の試合（傷の無い体）で、血の酸素（<see cref="Fighter.BloodOxygen"/>）がどこまで下がるか: 脳へ運ぶ酸素の平らな所の下限
    /// （<see cref="FighterTuning.BrainBloodOxygenFloor"/>）を、ふつうの試合で下回らない値に選ぶための測定。
    /// </summary>
    [TestMethod]
    [DataRow("champion", "swarmer", 11)]
    [DataRow("slugger", "swarmer", 12)]
    public void BoxingBloodOxygen(string red, string blue, int seed)
    {
        using var game = new BoxingGame(seed: seed, corners: new BoxingCorners(red, s => MiniRing.Bots.BotCatalog.Create(blue, s), s => MiniRing.Bots.BotCatalog.Create(red, s)));
        var low = new[] { 1f, 1f };
        var lowBrain = new[] { 1f, 1f };
        for (var t = 0f; t < 120f; t += 1f / 60f)
        {
            game.Step(default, 1f / 60f);
            low[0] = MathF.Min(low[0], game.Player.BloodOxygen);
            low[1] = MathF.Min(low[1], game.Cpu.BloodOxygen);
            lowBrain[0] = MathF.Min(lowBrain[0], game.Player.BrainPerfusion);
            lowBrain[1] = MathF.Min(lowBrain[1], game.Cpu.BrainPerfusion);
        }

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"== {red} vs {blue} seed {seed}: min blood oxygen {low[0]:F3} / {low[1]:F3}, min brain perfusion {lowBrain[0]:F3} / {lowBrain[1]:F3}, lost {game.Player.BloodLoss:P2} / {game.Cpu.BloodLoss:P2}"));
    }
}

/// <summary>出血の調べもの・テストの傷: 部位の動脈の薄切りのセルを空にする・心臓のセルを空にする。</summary>
internal static class BleedWound
{
    /// <summary>構えて立つ 2 人（審判なし・ダウンを数えない VFC の決まり: ダウンで試合が止まらず、倒れた後も血が出続け、死ぬまで測れる）。<see cref="WeaponDrills.StillMatch"/> と同じく 101 歩構えさせる。</summary>
    public static BoxingGame Match()
    {
        var game = new BoxingGame(seed: 1, rules: new MatchRules(RoundSeconds: 2000f, Rounds: 1) { CountsDowns = false, JudgesDecision = false }, corners: new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()) { Referee = false });
        for (var f = 0; f < 101; f++)
        {
            game.Step(default, 1f / 60f);
        }

        return game;
    }

    public static void Apply(BoxingGame game, Fighter f, string wound)
    {
        var p = f.Parts;
        switch (wound)
        {
            case "neck-open-one": // 首の片側が外へ開いた切り傷
                OpenCarotid(f, 0);
                break;
            case "neck-open-both":
                OpenCarotid(f, 0);
                OpenCarotid(f, 1);
                break;
            case "brachial":
                CutArtery(f, p.LeftUpperArm, 1f);
                break;
            case "brachial-partial":
                CutArtery(f, p.LeftUpperArm, 0.5f);
                break;
            case "femoral":
                CutArtery(f, p.LeftThigh, 1f);
                break;
            case "carotid-one":
                CutArtery(f, p.Head, 1f, side: -1, axis: 1);
                break;
            case "carotid-both":
                CutArtery(f, p.Head, 1f, axis: 1);
                break;
            case "aorta":
                CutArtery(f, p.Chest, 1f);
                break;
            case "aorta-quarter":
                CutArtery(f, p.Chest, 0.25f);
                break;
            case "heart44":
                RemoveOrgan(f, BoxerAnatomy.Heart, 0.44f);
                break;
            case "none":
                break;
            default:
                throw new ArgumentException(wound, nameof(wound));
        }
    }

    /// <summary>
    /// 部位 <paramref name="part"/> の動脈を、動脈がいちばん長く伸びた軸の真ん中の薄切りで <paramref name="share"/> の割合だけ空にする。<paramref name="side"/> が
    /// −1 / +1 なら格子の X の小さい側 / 大きい側の半分の管だけ（左右の頸動脈）。<paramref name="axis"/> で薄切りの軸を決められる（首は縦 = 1）。
    /// </summary>
    public static int CutArtery(Fighter f, int part, float share, int side = 0, int? axis = null)
    {
        var voxelPart = f.Voxels!.PartOf(part)!;
        var grid = voxelPart.Body.Grid;
        var cells = new List<(int Index, int X, int Y, int Z)>();
        foreach (var i in Vasculature.Of(f.Voxels).CellsOf(voxelPart))
        {
            {
                var (x, y, z) = grid.Coordinates(i);
                if (side == 0 || (side < 0 ? x < grid.Dimensions.X / 2 : x >= grid.Dimensions.X / 2))
                {
                    cells.Add((i, x, y, z));
                }
            }
        }

        var ex = cells.Max(c => c.X) - cells.Min(c => c.X);
        var ey = cells.Max(c => c.Y) - cells.Min(c => c.Y);
        var ez = cells.Max(c => c.Z) - cells.Min(c => c.Z);
        var along = axis ?? (ex >= ey && ex >= ez ? 0 : ey >= ez ? 1 : 2);
        int Along((int Index, int X, int Y, int Z) c) => along == 0 ? c.X : along == 1 ? c.Y : c.Z;
        var middle = cells.Select(Along).OrderBy(v => v).ElementAt(cells.Count / 2);
        var slice = cells.Where(c => Along(c) == middle).OrderBy(c => c.Index).ToList();
        var count = Math.Max(1, (int)MathF.Round(slice.Count * share));
        foreach (var c in slice.Take(count))
        {
            grid.SetCellState(c.Index, (0, 0f, false, 0f));
        }

        return count;
    }

    /// <summary>
    /// 頸動脈の <paramref name="tube"/> 番目（左右のどちらか）を断ち、首の軸から外の横へ、頭の格子と重ねた顔の層を同じ太さで空にする（外へ開いた切り傷。頸椎と反対側は残す）。
    /// </summary>
    public static void OpenCarotid(Fighter f, int tube)
    {
        var body = f.Voxels!;
        var head = body.PartOf(f.Parts.Head)!;
        var grid = head.Body.Grid;
        var wall = Vasculature.Of(body).CellsOf(head, tube)[0];
        var (cx, cy, cz) = grid.Coordinates(wall);
        var left = grid.CellCenter(cx, cy, cz).X < 0f;
        Clear(grid, 1);
        if (body.Face is { } face)
        {
            Clear(face.Body.Grid, FaceLayer.Subdivision);
        }

        void Clear(Aigis.Foundation.Voxels.VoxelGrid g, int sub)
        {
            for (var i = 0; i < g.CellCount; i++)
            {
                var (x, y, z) = g.Coordinates(i);
                var (hx, hy, hz) = (x / sub, y / sub, z / sub);
                if ((left ? hx <= cx : hx >= cx) && Math.Abs(hy - cy) <= 1 && Math.Abs(hz - cz) <= 1
                    && g.AtIndex(i) != 0 && (sub != 1 || g.AtIndex(i) is not (BoxerAnatomy.Bone or BoxerAnatomy.Cord))) // 頸椎と脊髄は残す
                {
                    g.SetCellState(i, (0, 0f, false, 0f));
                }
            }
        }
    }

    /// <summary>首をはねる: 頸動脈のある段を頭の格子と顔の層で全部空にし、刃と同じ後始末（<see cref="BoxerBody.BreakIfSevered"/> → BreakBone）をする。</summary>
    public static void Behead(BoxingGame game, Fighter f)
    {
        var body = f.Voxels!;
        var head = body.PartOf(f.Parts.Head)!;
        var row = head.Body.Grid.Coordinates(Vasculature.Of(body).CellsOf(head, 0)[0]).Y;
        var removed = new List<Aigis.Foundation.Voxels.RemovedVoxel>();
        foreach (var (grid, sub) in body.Face is { } face ? new[] { (head.Body.Grid, 1), (face.Body.Grid, FaceLayer.Subdivision) } : [(head.Body.Grid, 1)])
        {
            for (var i = 0; i < grid.CellCount; i++)
            {
                if (grid.Coordinates(i).Y / sub == row && grid.AtIndex(i) != 0)
                {
                    grid.Break(i, removed);
                }
            }
        }

        game.BreakBone(f, body.BreakIfSevered(f.Parts.Head)!, 1f, "blade");
    }

    /// <summary>刀で断つ代わり: 部位 <paramref name="part"/> の格子の、軸 <paramref name="axis"/> の真ん中の 2 枚の薄切りを全部空にする（つながりが切れて先が分かれる）。</summary>
    public static void Sever(VoxelPart part, int axis)
    {
        var grid = part.Body.Grid;
        var dims = grid.Dimensions;
        var middle = (axis == 0 ? dims.X : axis == 1 ? dims.Y : dims.Z) / 2;
        var removed = new List<Aigis.Foundation.Voxels.RemovedVoxel>();
        for (var i = 0; i < grid.CellCount; i++)
        {
            var c = grid.Coordinates(i);
            var at = axis == 0 ? c.X : axis == 1 ? c.Y : c.Z;
            if ((at == middle || at == middle + 1) && grid.MaterialAt(i) != 0)
            {
                grid.Break(i, removed);
            }
        }
    }

    /// <summary>臓器 <paramref name="organ"/> のセルを、全身の最初の数の <paramref name="share"/> だけ空にする（番号の順に）。</summary>
    public static void RemoveOrgan(Fighter f, byte organ, float share)
    {
        var total = f.Voxels!.Parts.Sum(p => p.Body.Grid.Initial(organ));
        var left = (int)MathF.Round(total * share);
        foreach (var part in f.Voxels.Parts)
        {
            var grid = part.Body.Grid;
            for (var i = 0; i < grid.CellCount && left > 0; i++)
            {
                if (grid.AtIndex(i) == organ)
                {
                    grid.SetCellState(i, (0, 0f, false, 0f));
                    left--;
                }
            }
        }
    }
}
