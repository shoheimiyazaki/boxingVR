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
    private const int Fps = 30;
    private static Vector3? _eye;

    public static int Run(Options o)
    {
        var wound = o.Get("wound") ?? "heart";
        var seconds = o.Float("seconds", 40f, min: 1f);
        var speed = o.Float("speed", 1f, min: 0.1f);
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

        var victim = game.Cpu;
        _eye = null;
        var title = Wound(victim, wound);
        using var renderer = new HeadlessRenderer((uint)width, (uint)height);
        using var ffmpeg = Process.Start(new ProcessStartInfo("ffmpeg",
            $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {width}x{height} -r {Fps} -i - -c:v libx264 -pix_fmt yuv420p -crf 23 -preset medium \"{path}\"")
        {
            RedirectStandardInput = true,
            UseShellExecute = false,
        }) ?? throw new IOException("ffmpeg を起動できません（PATH にありますか）。");

        var stepsPerFrame = Math.Max(1, (int)MathF.Round(speed * 2f)); // 1 コマ = 1/30 s × speed（1/60 s の歩で進める）
        var downAt = float.NaN;
        for (var t = 0f; t < seconds && !game.MatchOver;)
        {
            for (var k = 0; k < stepsPerFrame; k++)
            {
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
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{path}: down {downAt:0.0} s, dead {victim.IsDead} ({victim.DeathCause}), lost {victim.BloodLoss:P0}, drops {game.Spill.Count}, stain {game.Spill.StainCoverage}"));
        return 0;
    }

    private static string Wound(Fighter f, string wound)
    {
        switch (wound)
        {
            case "heart":
                RemoveOrgan(f, BoxerAnatomy.Heart, 0.44f);
                return "心臓の 44 % を失った体";
            case "carotid":
                CutArtery(f, f.Parts.Head, axis: 1);
                return "首の両方の頸動脈を断たれた体";
            case "arm":
                CutArtery(f, f.Parts.LeftUpperArm, axis: null);
                return "上腕の動脈を断たれた体";
            default:
                throw new ArgumentException("--wound は heart・carotid・arm のどれかにしてください。");
        }
    }

    /// <summary>部位の動脈を、伸びた軸（か <paramref name="axis"/>）の真ん中の薄切りで断つ（BleedingProbe の BleedWound と同じ）。</summary>
    private static void CutArtery(Fighter f, int part, int? axis)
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
        foreach (var c in cells.Where(c => Along(c) == middle))
        {
            grid.SetCellState(c.Index, (0, 0f, false, 0f));
        }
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
