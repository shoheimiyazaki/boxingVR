using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Voxels;

namespace MiniRing.Arena;

/// <summary>
/// 出血で弱っていく体を寄って撮る（2026-12-16、調べ用・docs/VOXEL_DAMAGE.md「出血と脳の酸素」）: 構えて立つ 2 人（審判なし・ダウンを数えない）の青に傷を入れ、
/// 青を斜め前から撮る。左上に失った血・動脈の圧・脳の働き・意識・心臓の酸素を出す。傷は <c>heart</c>（心臓の 44 %）・<c>carotid</c>（両方の頸動脈）・<c>arm</c>（上腕の動脈）。
/// </summary>
internal static class BleedVideo
{
    private static Vector3? _eye;
    private static Vector3? _aim;
    private static float _distance;
    private static bool _follow;
    private static bool _floorCam;
    private static bool _fromFront;
    private static bool _fromQuarter;

    /// <summary>肘がちぎれる傷（<c>elbow-tear</c>）: 撮り始めてからこの時間 [s] に肘をちぎる（無ければ 0）。</summary>
    private static float _tearAt;

    /// <summary>骨折の後に肉を断つ傷（<c>arm-broken-cut</c>）: この時間 [s] に、折れ目をつなぐ肉（<see cref="_bridge"/>）を断ち切る（無ければ 0）。</summary>
    private static float _cutBridgeAt;

    /// <summary>首をはねる傷（<c>behead</c>）: この時間 [s] に首の段を断つ（無ければ 0）。</summary>
    private static float _beheadAt;

    private static FleshBridge? _bridge;

    public static int Run(Options o)
    {
        var wound = o.Get("wound") ?? "heart";
        var seconds = o.Float("seconds", 40f, min: 1f);
        var speed = o.Float("speed", 1f, min: 0.1f);
        var fps = (int)o.Float("fps", 30f, min: 10f);
        _distance = o.Float("dist", 0.9f, min: 0.2f);
        _floorCam = o.Get("camera") == "floor"; // --camera floor: 倒れた体と床の血だまりを斜め上から（血だまりの広がりと乾きを見る。--speed を上げて早回し）
        _follow = (o.Get("camera") ?? "follow") == "follow"; // 既定は傷を横から追う（--camera fixed で従来の固定カメラ）
        _fromFront = (o.Get("from") ?? "side") == "front"; // --from front: 噴き出す向きの正面から（血が手前へ来る）
        _fromQuarter = o.Get("from") == "quarter"; // --from quarter: 噴き出す向きの斜め前の、相手がいない側から（噴流の長さと弱まり方を見る）
        var width = (int)o.Float("width", 960f, min: 160f);
        var height = (int)o.Float("height", 540f, min: 120f);
        var path = o.Get("out") ?? $"media_tmp/bleedvideo/{wound}.mp4";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);

        using var game = new BoxingGame(seed: 1, rules: new MatchRules(RoundSeconds: 5000f, Rounds: 1) { CountsDowns = false, JudgesDecision = false },
            corners: new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()) { Referee = false });
        for (var f = 0; f < 101; f++)
        {
            game.Step(default, 1f / 60f);
        }

        // 描画の設定（試合の計算には効かない。同じ出血で見え方だけを比べる）: style = restrained（既定）| dramatic、個別の上書きは jet / pulse / splash / dry
        var look = o.Get("style") == "dramatic" ? BloodLook.Dramatic : BloodLook.Default;
        look = look with
        {
            JetSpeedScale = Num(o, "jet") ?? look.JetSpeedScale,
            PulseDepthScale = Num(o, "pulse") ?? look.PulseDepthScale,
            SplashScale = Num(o, "splash") ?? look.SplashScale,
            DryingSeconds = Num(o, "dry") ?? look.DryingSeconds, // 乾く時間（早回しの動画で乾く様子を見るため短くする）
        };
        game.Spill.Look = look;

        var victim = game.Cpu;
        _eye = null;
        _aim = null;
        var title = Wound(game, victim, wound);
        using var renderer = new HeadlessRenderer((uint)width, (uint)height);
        using var ffmpeg = Process.Start(new ProcessStartInfo("ffmpeg",
            $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {width}x{height} -r {fps} -i - -c:v libx264 -pix_fmt yuv420p -crf 23 -preset medium \"{path}\"")
        {
            RedirectStandardInput = true,
            UseShellExecute = false,
        }) ?? throw new IOException("ffmpeg を起動できません（PATH にありますか）。");

        var stepsPerFrame = Math.Max(1, (int)MathF.Round(speed * 60f / fps)); // 1 コマ = speed / fps 秒（1/60 s の歩で進める。fps 30・speed 0.5 なら 1 歩 = 半分の速さ）
        var downAt = float.NaN;
        for (var t = 0f; t < seconds; /* 死んで試合が終わった後も、残った圧で出る血を撮る */)
        {
            for (var k = 0; k < stepsPerFrame; k++)
            {
                TearElbow(game, victim, t);
                CutBridge(t);
                Behead(game, victim, t);
                game.Step(default, 1f / 60f);
                t += 1f / 60f;
            }

            if (float.IsNaN(downAt) && victim.State == FighterState.Down)
            {
                downAt = t;
            }

            var white = new Vector4(1f, 1f, 1f, 1f);
            var grey = new Vector4(0.85f, 0.85f, 0.85f, 1f);
            ScreenTextDraw[] text =
            [
                new(title, new Vector2(16f, 30f), 24f, white, TextAnchor.Left),
                new(string.Create(CultureInfo.InvariantCulture, $"{t,5:0.0} 秒{(speed > 1.01f ? $"（{speed:0} 倍速）" : "")}{(float.IsNaN(downAt) ? "" : $"   倒れた {downAt:0.0} 秒")}{(victim.IsDead ? "   死" : "")}"), new Vector2(16f, 62f), 22f, new Vector4(1f, 0.85f, 0.3f, 1f), TextAnchor.Left),
                new(string.Create(CultureInfo.InvariantCulture, $"失った血 {victim.BloodLoss * 100f:0} %   出血 {victim.BleedRate * 1e6f * 60f:0} ml/分   動脈の圧 {victim.ArterialPressure * 100f:0} %"), new Vector2(16f, 92f), 20f, grey, TextAnchor.Left),
                new(string.Create(CultureInfo.InvariantCulture, $"脳の働き {victim.BrainPerfusion * 100f:0} %   意識 {victim.Consciousness * 100f:0} %   心臓の酸素 {victim.HeartOxygen * 100f:0} %"), new Vector2(16f, 120f), 20f, grey, TextAnchor.Left),
            ];
            ffmpeg.StandardInput.BaseStream.Write(Render(renderer, width, height, game, victim, text));
        }

        ffmpeg.StandardInput.Close();
        ffmpeg.WaitForExit();
        var outlets = new List<BleedOutlet>();
        victim.WriteBleedOutlets(outlets);
        foreach (var w in outlets)
        {
            var onset = game.Spill.Look.JetOnsetSpeed(w.MouthRadius);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  傷 {w.Part.Kind} 頭から {w.Point - victim.HeadPosition:0.000} 向き {w.Outward:0.00} 出血 {w.Rate * 6e7f:0} ml/分: 口の半径 {w.MouthRadius * 1000f:0.0} mm、出口の開き {w.Openness:0.00}、圧 {w.Pressure:0.00}、口の倍率 {w.Release:0.00}、噴流になる速さ {onset:0.00} m/s、直後の速さ {MathF.Min(1f, game.Spill.Look.JetSpeedScale * w.Release) * MathF.Sqrt(2f * 12400f * w.Pressure / 1060f) * MathF.Sqrt(w.Openness):0.00} m/s"));
        }

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{path}: down {downAt:0.0} s, dead {victim.IsDead} ({victim.DeathCause}), lost {victim.BloodLoss:P0}, drops {game.Spill.Count}, wet {game.Spill.WetCells}, wet {game.Spill.WetArea:0.00} m2, stain {game.Spill.StainCoverage}, checksum {game.StateChecksum():x16}"));
        return 0;
    }

    private static string Wound(BoxingGame game, Fighter f, string wound)
    {
        var toward = Vector3.Normalize((game.Player.ChestPosition - f.ChestPosition) with { Y = 0f });
        var side = Vector3.Cross(Vector3.UnitY, toward);
        switch (wound)
        {
            case "liver":
                OpenOrganToFront(f, BoxerAnatomy.Liver, toward);
                RemoveOrgan(f, BoxerAnatomy.Liver, 0.3f);
                return "肝臓の 30 % を失った体";
            case "heart":
                OpenOrganToFront(f, BoxerAnatomy.Heart, toward);
                RemoveOrgan(f, BoxerAnatomy.Heart, 0.44f);
                return "心臓の 44 % を失った体";
            case "carotid":
                CutCarotid(f, 0);
                CutCarotid(f, 1);
                return "首の両方の頸動脈を断たれた体";
            case "carotid-one":
                CutCarotid(f, 0);
                return "首の片側の頸動脈を断たれた体";
            case "behead":
                _beheadAt = 0.5f;
                return "首をはねられた体（0.5 秒に）";
            case "arm":
                CutArtery(f, f.Parts.LeftUpperArm, axis: null, opening: -side);
                return "上腕の動脈を断たれた体";
            case "forearm-cut":
                Sever(f.Voxels!.PartOf(f.Parts.LeftForearm)!);
                return "前腕を断たれた体（刃の代わりに真ん中の 2 枚を消す）";
            case "arm-broken":
            case "arm-broken-cut":
            {
                var upper = f.Voxels!.PartOf(f.Parts.LeftUpperArm)!;
                var broken = f.Voxels.BreakBent(upper.Body.BodyId, new Aigis.Physics.Voxels.VoxelBreak(0, upper.Body.Grid.Dimensions.X / 2, true, 2f))!;
                game.BreakBone(f, broken, 1f, "bent");
                if (wound == "arm-broken")
                {
                    return "上腕の骨だけが折れて、肉でぶら下がる体";
                }

                _bridge = broken.Bridge;
                _cutBridgeAt = 3f;
                return "上腕の骨が折れてぶら下がり、3 秒に折れ目の肉を断つ体";
            }
            case "elbow-tear":
                _tearAt = 0.5f;
                return "肘がちぎれた体（0.5 秒に。落ちて腕が外れたのと同じ後始末）";
            default:
                throw new ArgumentException("--wound は heart・liver・carotid・carotid-one・behead・arm・arm-broken・arm-broken-cut・forearm-cut・elbow-tear のどれかにしてください。");
        }
    }

    /// <summary>
    /// 肘がちぎれる（<c>elbow-tear</c>）: 試合で肘の肉が関節の引きに耐えきれなかったときと同じ後始末（<c>TearJoints</c>: <see cref="BoxerBody.BreakJointTorn"/> →
    /// <see cref="BoxingGame.BreakBone"/>）を、<see cref="_tearAt"/> 秒に行う（落ちて腕が外れる場面の代わり。引く力の大きさは測らない）。
    /// </summary>
    private static void TearElbow(BoxingGame game, Fighter f, float t)
    {
        if (_tearAt <= 0f || t < _tearAt || f.ArmSevered(Hand.Left))
        {
            return;
        }

        game.BreakBone(f, f.Voxels!.BreakJointTorn(f.UpperArmId(Hand.Left))!, 1f, "joint-torn");
        _tearAt = 0f;
    }

    /// <summary>
    /// 頸動脈の <paramref name="tube"/> 番目（左右のどちらか）を断ち、首の軸から外へ向かって、頭の格子と重ねた顔の層の両方を掘る（反対側と頸椎は残す）。
    /// </summary>
    private static void CutCarotid(Fighter f, int tube)
    {
        var body = f.Voxels!;
        var head = body.PartOf(f.Parts.Head)!;
        var grid = head.Body.Grid;
        var wall = Vasculature.Of(body).CellsOf(head, tube);
        var from = Vector3.Zero;
        foreach (var i in wall)
        {
            var (x, y, z) = grid.Coordinates(i);
            from += grid.CellCenter(x, y, z) / wall.Count;
        }

        var toWorld = head.Body.GridToWorld();
        var opening = Vector3.TransformNormal(new Vector3(MathF.Sign(from.X), 0f, 0.5f), toWorld);
        foreach (var i in wall)
        {
            grid.SetCellState(i, (0, 0f, false, 0f));
        }

        from += Vector3.UnitX * (MathF.Sign(from.X) * grid.CellSize.X); // 気管と反対側の管は残す（1 セル外から掘る）
        Carve(grid, toWorld, from, opening);
        if (body.Face is { } face)
        {
            Carve(face.Body.Grid, toWorld, from, opening, radius: 3);
        }
    }

    /// <summary>首をはねる（<c>behead</c>）: 頸動脈のある段を頭の格子と顔の層で全部空にし、断たれた後始末（刃と同じ <see cref="BoxerBody.BreakIfSevered"/>）をする。</summary>
    private static void Behead(BoxingGame game, Fighter f, float t)
    {
        if (_beheadAt <= 0f || t < _beheadAt)
        {
            return;
        }

        _beheadAt = 0f;
        var body = f.Voxels!;
        var head = body.PartOf(f.Parts.Head)!;
        var row = head.Body.Grid.Coordinates(Vasculature.Of(body).CellsOf(head, 0)[0]).Y;
        var removed = new List<Aigis.Foundation.Voxels.RemovedVoxel>();
        Clear(head.Body.Grid, row, 1);
        if (body.Face is { } face)
        {
            Clear(face.Body.Grid, row, FaceLayer.Subdivision);
        }

        if (body.BreakIfSevered(f.Parts.Head) is { } broken)
        {
            game.BreakBone(f, broken, 1f, "blade");
        }

        void Clear(Aigis.Foundation.Voxels.VoxelGrid grid, int at, int sub)
        {
            for (var i = 0; i < grid.CellCount; i++)
            {
                if (grid.Coordinates(i).Y / sub == at && grid.AtIndex(i) != 0)
                {
                    grid.Break(i, removed);
                }
            }
        }
    }

    /// <summary>折れ目をつなぐ肉を、<see cref="_cutBridgeAt"/> 秒に切り株の側で断ち切る（刃の代わり。ぶら下がる先は肉のつなぎが外れて落ちる）。</summary>
    private static void CutBridge(float t)
    {
        if (_bridge is not { } bridge || _cutBridgeAt <= 0f || t < _cutBridgeAt)
        {
            return;
        }

        var removed = new List<Aigis.Foundation.Voxels.RemovedVoxel>();
        foreach (var cell in bridge.Cells)
        {
            bridge.Stub.Grid.Break(cell.StubIndex, removed);
        }

        _bridge = null;
        _cutBridgeAt = 0f;
    }

    /// <summary>刃の代わり: 部位の格子の、いちばん長い軸の真ん中の 2 枚の薄切りを全部空にする（つながりが切れて先が分かれる）。</summary>
    private static void Sever(VoxelPart part)
    {
        var grid = part.Body.Grid;
        var (w, h, d) = grid.Dimensions;
        var axis = w >= h && w >= d ? 0 : h >= d ? 1 : 2;
        var middle = (axis == 0 ? w : axis == 1 ? h : d) / 2;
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

    /// <summary>部位の動脈を、伸びた軸（か <paramref name="axis"/>）の真ん中の薄切りで断つ（BleedingProbe の BleedWound と同じ）。</summary>
    private static void CutArtery(Fighter f, int part, int? axis, Vector3 opening)
    {
        var voxelPart = f.Voxels!.PartOf(part)!;
        var grid = voxelPart.Body.Grid;
        var cells = new List<(int Index, int X, int Y, int Z)>();
        foreach (var i in Vasculature.Of(f.Voxels).CellsOf(voxelPart))
        {
            {
                var (x, y, z) = grid.Coordinates(i);
                cells.Add((i, x, y, z));
            }
        }

        var ex = cells.Max(c => c.X) - cells.Min(c => c.X);
        var ey = cells.Max(c => c.Y) - cells.Min(c => c.Y);
        var ez = cells.Max(c => c.Z) - cells.Min(c => c.Z);
        var along = axis ?? (ex >= ey && ex >= ez ? 0 : ey >= ez ? 1 : 2);
        int Along((int Index, int X, int Y, int Z) c) => along == 0 ? c.X : along == 1 ? c.Y : c.Z;
        var middle = cells.Select(Along).OrderBy(v => v).ElementAt(cells.Count / 2);
        var slice = cells.Where(c => Along(c) == middle).ToList();
        foreach (var c in slice)
        {
            grid.SetCellState(c.Index, (0, 0f, false, 0f));
        }

        Carve(grid, voxelPart.Body.GridToWorld(), slice.Select(c => grid.CellCenter(c.X, c.Y, c.Z)).Aggregate(Vector3.Zero, (a, b) => a + b) / slice.Count, opening);
    }

    /// <summary>
    /// 動脈の断面から体の外へ、世界の向き <paramref name="opening"/> へ細い道（3 セル幅）を掘る: 傷が外へ開いた本当の切り傷にする
    /// （動脈の管だけを消すと、血が出る口が体の中に閉じていて、外から見えない）。
    /// </summary>
    private static void Carve(Aigis.Foundation.Voxels.VoxelGrid grid, Matrix4x4 toWorld, Vector3 from, Vector3 opening, int radius = 1)
    {
        if (!Matrix4x4.Invert(toWorld, out var inverse))
        {
            return;
        }

        var direction = Vector3.TransformNormal(Vector3.Normalize(opening), inverse);
        direction = Vector3.Normalize(direction);
        var size = grid.CellSize;
        var reach = (grid.HalfExtents.Length() * 2f) / size.X;
        var (w, h, d) = grid.Dimensions;
        var seen = false;
        for (var t = 0f; t < reach; t += 0.5f)
        {
            var p = from + (direction * t * size.X);
            var cx = (int)MathF.Round(((p.X + grid.HalfExtents.X) / size.X) - 0.5f);
            var cy = (int)MathF.Round(((p.Y + grid.HalfExtents.Y) / size.Y) - 0.5f);
            var cz = (int)MathF.Round(((p.Z + grid.HalfExtents.Z) / size.Z) - 0.5f);
            var solid = cx >= 0 && cy >= 0 && cz >= 0 && cx < w && cy < h && cz < d && grid.At(cx, cy, cz) != 0;
            if (solid)
            {
                seen = true;
            }
            else if (seen)
            {
                break; // 体の外へ出た: 反対側まで貫かない（外へ開く片側の切り傷）
            }

            for (var dz = -radius; dz <= radius; dz++)
            {
                for (var dy = -radius; dy <= radius; dy++)
                {
                    for (var dx = -radius; dx <= radius; dx++)
                    {
                        var x = (int)MathF.Round(((p.X + grid.HalfExtents.X) / size.X) - 0.5f) + dx;
                        var y = (int)MathF.Round(((p.Y + grid.HalfExtents.Y) / size.Y) - 0.5f) + dy;
                        var z = (int)MathF.Round(((p.Z + grid.HalfExtents.Z) / size.Z) - 0.5f) + dz;
                        if (x >= 0 && y >= 0 && z >= 0 && x < w && y < h && z < d && grid.At(x, y, z) != 0)
                        {
                            grid.SetCellState(grid.Index(x, y, z), (0, 0f, false, 0f));
                        }
                    }
                }
            }
        }
    }

    /// <summary>臓器の場所から体の前（相手の側）へ、外へ開く道を掘る（臓器を失う前に。傷が外から見えるように）。臓器がいちばん多い部位に掘る。</summary>
    private static float? Num(Options o, string name) => o.Get(name) is { } v ? float.Parse(v, CultureInfo.InvariantCulture) : null;

    private static void OpenOrganToFront(Fighter f, byte organ, Vector3 toward)
    {
        VoxelPart? best = null;
        var most = 0;
        foreach (var part in f.Voxels!.Parts)
        {
            var count = 0;
            var grid = part.Body.Grid;
            for (var i = 0; i < grid.CellCount; i++)
            {
                count += grid.AtIndex(i) == organ ? 1 : 0;
            }

            if (count > most)
            {
                (most, best) = (count, part);
            }
        }

        if (best is null)
        {
            return;
        }

        var g = best.Body.Grid;
        var sum = Vector3.Zero;
        for (var i = 0; i < g.CellCount; i++)
        {
            if (g.AtIndex(i) == organ)
            {
                var (x, y, z) = g.Coordinates(i);
                sum += g.CellCenter(x, y, z);
            }
        }

        Carve(g, best.Body.GridToWorld(), sum / most, toward);
    }

    private static void RemoveOrgan(Fighter f, byte organ, float share)
    {
        var left = (int)MathF.Round(f.Voxels!.Parts.Sum(p => p.Body.Grid.Initial(organ)) * share);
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

    private static byte[] Render(HeadlessRenderer renderer, int width, int height, BoxingGame game, Fighter victim, IReadOnlyList<ScreenTextDraw> text)
    {
        var instances = new List<PrimitiveInstance>();
        var lines = new List<DebugLine>();
        BoxingRenderer.Fill(game, showTargetGhosts: false, instances, lines);
        var v = victim.ChestPosition;
        var middle = v with { Y = MathF.Max(0.3f, v.Y - 0.3f) };
        if (_floorCam)
        {
            var aimAt = new Vector3(v.X, BoxingGame.RingSurfaceHeight + 0.05f, v.Z);
            var eyeAt = aimAt + new Vector3(_distance * 0.3f, _distance * 1.1f, _distance * 0.45f);
            _aim = _aim is { } a0 ? Vector3.Lerp(a0, aimAt, 0.05f) : aimAt;
            _eye = _eye is { } e0 ? Vector3.Lerp(e0, eyeAt, 0.05f) : eyeAt;
            var (floorVp, floorEye) = DisplaySpace.Standard.Camera(_eye.Value, _aim.Value, Vector3.UnitY, 45f * MathF.PI / 180f, (float)width / height, 0.02f, 30f);
            return renderer.RenderPrimitiveScene(ArenaLook.Background, floorVp, instances, lines, text, particles: game.BuildParticles(), decals: game.BuildDecals(), lighting: game.BuildLighting(),
                shadow: game.BuildShadow(), cameraPosition: floorEye, shapes: [], postProcess: game.BuildPostProcess(), voxels: game.BuildVoxelVolumes());
        }

        if (_follow)
        {
            var outlets = new List<BleedOutlet>();
            victim.WriteBleedOutlets(outlets);
            if (outlets.Any(o => o.Artery))
            {
                outlets.RemoveAll(o => !o.Artery); // 体の傷を追う（切り落とされた手足の滴る口は追わない）
            }

            if (outlets.Count > 0)
            {
                // 傷（出ている所の平均）を、噴き出す向きと直角の横（--from front なら正面）から寄って追う。動きはなめらかに（体が揺れてもカメラは暴れない）。
                var point = Vector3.Zero;
                var outward = Vector3.Zero;
                foreach (var outlet in outlets)
                {
                    point += outlet.Point;
                    outward += outlet.Outward;
                }

                point /= outlets.Count;
                outward = outward.LengthSquared() > 1e-6f ? Vector3.Normalize(outward) : Vector3.UnitX;
                var flat = Vector3.Normalize((outward with { Y = 0f }) + new Vector3(1e-4f, 0f, 0f));
                var across = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, flat));
                var aimAt = point + (flat * (_fromFront ? 0.05f : 0.4f)) - new Vector3(0f, 0.1f, 0f);
                if (_fromQuarter)
                {
                    var away = Vector3.Dot(across, game.Player.ChestPosition - point) > 0f ? -across : across;
                    across = Vector3.Normalize(away + (0.6f * flat));
                }

                var eyeAt = point + (_fromFront ? flat * _distance : across * _distance) + new Vector3(0f, 0.12f, 0f);
                _aim = _aim is { } a ? Vector3.Lerp(a, aimAt, 0.12f) : aimAt;
                _eye = _eye is { } e ? Vector3.Lerp(e, eyeAt, 0.12f) : eyeAt;
                var (followVp, followEye) = DisplaySpace.Standard.Camera(_eye.Value, _aim.Value, Vector3.UnitY, 45f * MathF.PI / 180f, (float)width / height, 0.02f, 30f);
                return renderer.RenderPrimitiveScene(ArenaLook.Background, followVp, instances, lines, text, particles: game.BuildParticles(), decals: game.BuildDecals(), lighting: game.BuildLighting(),
                    shadow: game.BuildShadow(), cameraPosition: followEye, shapes: [], postProcess: game.BuildPostProcess(), voxels: game.BuildVoxelVolumes());
            }
        }

        if (_eye is not { } eye)
        {
            // 撮る位置は初めのコマで決めて動かさない（倒れる体を追ってロープの外へ出ない）: リングの中心の側（相手の方）へ寄り、横へずらした所から。
            var toward = Vector3.Normalize((game.Player.ChestPosition - v) with { Y = 0f });
            var side = Vector3.Cross(Vector3.UnitY, toward);
            eye = middle + (toward * 1.3f) + (side * 1.0f) + new Vector3(0f, 0.25f, 0f);
            _eye = eye;
        }

        var (vp, displayEye) = DisplaySpace.Standard.Camera(eye, middle, Vector3.UnitY, 45f * MathF.PI / 180f, (float)width / height, 0.02f, 30f);
        return renderer.RenderPrimitiveScene(ArenaLook.Background, vp, instances, lines, text, particles: game.BuildParticles(), decals: game.BuildDecals(), lighting: game.BuildLighting(),
            shadow: game.BuildShadow(), cameraPosition: displayEye, shapes: [], postProcess: game.BuildPostProcess(), voxels: game.BuildVoxelVolumes());
    }
}
