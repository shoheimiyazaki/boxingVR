using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Venues;

namespace MiniRing.Arena;

/// <summary>
/// 落ちる高さと床の材質で体がどう壊れるかを測るドリル（docs/plans/STAGES_PLAN.md 段 S1・§9「衝撃の式の範囲」）: 高さ h の台の端から 0.4 m の所に立った赤が、
/// 前（相手のいる向き）へ歩いて台から落ち、材質 M の床で止まる。青は遠くの床の上で構えて立つだけ。落ちてから決めた時間の後の体の状態
/// （死んだか・意識・立てるか・傷み・床の衝撃のエネルギー）を高さ × 材質の表にする。入力は歩く向きだけで、壊れ方は床の衝撃（GRAPPLING.md §9.1）と材料から出る。
/// <c>falllab --heights 1,2,3,5,10,20,30 --materials concrete,wood,net --seeds 1,2,3 --after 5 --out docs/arena/falllab.md</c>
/// </summary>
internal static class FallLab
{
    /// <summary>1 回ごとの床の衝撃を書き出す（<c>--verbose</c>）。</summary>
    private static bool Verbose { get; set; }

    /// <summary>台の端から立つ所までの距離 [m]。</summary>
    private const float EdgeGap = 0.4f;

    public static int Run(Options o)
    {
        var heights = (o.Get("heights") ?? "1,2,3,5,10,20,30").Split(',').Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        var materials = (o.Get("materials") ?? "concrete,wood,net").Split(',').Select(SurfaceMaterials.Get).ToArray();
        var seeds = (o.Get("seeds") ?? "1,2,3").Split(',').Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        var after = o.Float("after", 5f, min: 0.5f);
        Verbose = o.Get("verbose") is not null;
        var tuning = FighterTuning.Default with { OrganRupturePerExcess = o.Float("rupture", FighterTuning.Default.OrganRupturePerExcess, min: 0f) };
        var rows = new List<Result>();
        foreach (var material in materials)
        {
            foreach (var h in heights)
            {
                foreach (var seed in seeds)
                {
                    var r = Drop(h, material, seed, after, tuning);
                    rows.Add(r);
                    Console.WriteLine(r.Line());
                }
            }
        }

        var md = Table(rows, after);
        if (o.Get("out") is { } path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, md);
            Console.WriteLine($"書いた: {path}");
        }

        return 0;
    }

    /// <summary>落ちた 1 回の結果。</summary>
    internal readonly record struct Result(float Height, string Material, int Seed, bool Fell, bool Dead, string? Cause, float Consciousness, bool CanStand,
        float Injury, float Core, float Energy, float PeakEnergy, float HeadTwist, int Impacts)
    {
        public string Line() => string.Create(CultureInfo.InvariantCulture,
            $"{Material,-8} h={Height,5:0.#} seed={Seed} fell={Fell} dead={Dead}({Cause ?? "-"}) 意識={Consciousness:0.00} 立てる={CanStand} 傷み={Injury:0.00} 腹={Core:0.00} 衝撃 Σ{Energy:0} J（最大 {PeakEnergy:0} J・{Impacts} 回） 頭のねじれ {HeadTwist:0} rad/s");
    }

    /// <summary>落下の会場: 高さ <paramref name="height"/> の台（鋼）と、材質 <paramref name="material"/> の床。</summary>
    /// <remarks>種 <paramref name="seed"/> で、青の立つ所を横（Z）へずらす（赤が台の縁へ斜めに歩き出し、落ち方が変わる: 種 2 が真正面）。</remarks>
    internal static Venue DropVenue(float height, SurfaceMaterial material, int seed = 2) => new Venue("falllab", "Fall lab",
    [
        new VenuePiece("ledge", [-1.5f, height - 0.15f, 0f], [1.5f, 0.15f, 1f], Color: [0.45f, 0.45f, 0.5f], Material: "steel"),
        new VenuePiece("floor", [5f, -0.25f, 0f], [10f, 0.25f, 6f], Color: [0.6f, 0.58f, 0.55f], Material: material.Name),
    ], Ring: false, Starts: [[-EdgeGap, height, 0f], [12f, 0f, 4f * ((seed % 3) - 1)]]).Validated();

    /// <summary>赤が台から落ちて <paramref name="after"/> 秒後の状態。</summary>
    internal static Result Drop(float height, SurfaceMaterial material, int seed, float after, FighterTuning? tuning = null)
    {
        var corners = new BoxingCorners("stand", _ => new StandGuard(), _ => new WalkOff()) with { Venue = DropVenue(height, material, seed) };
        using var game = new BoxingGame(tuning, seed, corners);
        var red = game.Player;
        var energy = 0f;
        var peak = 0f;
        var twist = 0f;
        var impacts = 0;
        game.Landed += i =>
        {
            if (i.Fighter == game.Player)
            {
                energy += i.Energy;
                peak = MathF.Max(peak, i.Energy);
                twist = MathF.Max(twist, i.HeadTwist);
                impacts++;
                if (Verbose)
                {
                    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"    {i.Part,-10} {i.Speed,6:0.0} m/s {i.Energy,8:0} J ねじれ {i.HeadTwist:0}"));
                }
            }
        };

        const float dt = 1f / 240f;
        var fallTime = MathF.Sqrt(2f * MathF.Max(height, 0.5f) / 9.81f);
        var limit = 3f + fallTime + after;
        var landedAt = float.NaN;
        var top = game.Ring.SurfaceHeight + height;
        for (var t = 0f; t < limit && !game.RoundOver; t += dt)
        {
            game.Step(default, dt);
            if (float.IsNaN(landedAt) && red.PelvisPosition.Y < top - 1.2f && MathF.Abs(red.CenterOfMassVelocity.Y) < 0.5f && red.PelvisPosition.Y < game.Ring.SurfaceHeight + 1.2f)
            {
                landedAt = t;
                limit = MathF.Min(limit, t + after);
            }
        }

        return new Result(height, material.Name, seed, !float.IsNaN(landedAt) || red.IsDead, red.IsDead, red.DeathCause, red.Consciousness, red.CanStand,
            red.Injury(true), red.Core, energy, peak, twist, impacts);
    }

    private static string Table(List<Result> rows, float after)
    {
        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"# 落下のドリル（falllab、{PhysicsVersions.Label}）");
        sb.AppendLine();
        sb.AppendLine(CultureInfo.InvariantCulture, $"台の端から {EdgeGap} m に立った体が前へ歩いて落ち、床で止まってから {after} 秒後の状態（種ごと）。衝撃は床の衝撃のエネルギー（体が受け持つ分）の和と最大の 1 回。");
        sb.AppendLine();
        sb.AppendLine("| 材質 | 高さ [m] | 死んだ | 死因 | 意識 | 立てる | 傷み | 腹 | 衝撃 Σ [J] | 最大 [J] | 頭のねじれ [rad/s] |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var g in rows.GroupBy(r => (r.Material, r.Height)))
        {
            var n = g.Count();
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"| {g.Key.Material} | {g.Key.Height:0.#} | {g.Count(r => r.Dead)}/{n} | {string.Join(",", g.Where(r => r.Cause is not null).Select(r => r.Cause).Distinct())} | {g.Average(r => r.Consciousness):0.00} | {g.Count(r => r.CanStand)}/{n} | {g.Average(r => r.Injury):0.00} | {g.Average(r => r.Core):0.00} | {g.Average(r => r.Energy):0} | {g.Average(r => r.PeakEnergy):0} | {g.Average(r => r.HeadTwist):0} |"));
        }

        return sb.ToString();
    }

    /// <summary>相手の方へ（前へ）歩き続けるだけの入力元（意図の操作の前）。</summary>
    private sealed class WalkOff : IFighterControl
    {
        private readonly IntentControl _inner = new();

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            _inner.Input = new FighterIntent(new Vector2(0f, 1f));
            return _inner.Read(sense, dt);
        }
    }
}
