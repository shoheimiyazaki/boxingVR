using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 調査用（通常の実行から外す）: 刀の今の型と流れる型を、本体の体で同じ相手（構えて立つ青）へ 1 回ずつ出させ、切先の最高の速さ・握りの道のり・握りの最高の速さ・
/// 武器の運動量・斬った量・自分を斬った量を測って <c>docs/arena/labweapons/katana_flow.tsv</c> へ書く。目標の経路そのもの（体の遅れ抜き）の同じ量と、
/// 目標の刃が自分の体の箱へ近づいた最小の距離（<see cref="SelfClearance.Nearest"/>）も並べる。
/// 実行: <c>dotnet test tests/MiniRing.Tests -c Release --filter "FullyQualifiedName~FlowFormsMeasureProbe"</c>
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class FlowFormsMeasureProbe
{
    private const float Dt = 1f / 240f;
    private const float BladeArm = 1.7f; // SwordForms の剣の先を測る長さ（腕の長さ）

    private static readonly (string Label, string Current, string Flow)[] Pairs =
    [
        ("men", "shomen", "flow-men"), ("kesa", "kesa", "flow-kesa"), ("do", "nuki-do", "flow-do"),
    ];

    private static string RepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            if (File.Exists(Path.Combine(d.FullName, "CLAUDE.md")))
            {
                return d.FullName;
            }
        }

        throw new DirectoryNotFoundException("CLAUDE.md");
    }

    private static string F(float v) => v.ToString("0.000", CultureInfo.InvariantCulture);

    [TestMethod]
    public void MeasureCurrentVersusFlow()
    {
        float arm;
        using (var probe = new BoxingGame(SwordStance.Tuning, seed: 1))
        {
            arm = probe.Player.ArmReach;
        }

        var all = FormSwordsman.LegacyKatanaForms.Concat(SwordForms.KatanaFlow()).ToList();
        var names = Environment.GetEnvironmentVariable("FLOW_FORMS") is { Length: > 0 } list
            ? list.Split(',')
            : [.. Pairs.SelectMany(p => new[] { p.Current, p.Flow })];
        var sb = new StringBuilder();
        sb.AppendLine("form\ttargetTipPeak\ttargetGripPath\ttargetGripPeak\ttargetMinClear\tduration\ttipPeak\tgripPath\tgripPeak\tmomentumPeak\tcells\tselfCells\trange\tfirst"
            + "\tselfCut\ttargetEdgeMin\ttargetSpine\tcutSteps\tspineSteps\tentries\tspineEntries\tentryEdgeMin");
        foreach (var name in names)
        {
            var motion = all.First(m => m.Name == name);
            var (targetEdgeMin, targetSpine) = TargetEdge(motion, BladeArm);
            var technique = new MotionTechnique(motion.Name, WeaponKind.Katana, motion, 0f);
            technique = technique with { Range = StrikeDrill.ReachOf(technique, arm) };

            // 目標の経路そのもの（体の遅れ抜き）。
            float tipPeak = 0f, gripPeak = 0f, gripPath = 0f, minClear = float.MaxValue;
            for (var i = 1; i < motion.Frames.Count; i++)
            {
                var (a, b) = (motion.Frames[i - 1], motion.Frames[i]);
                var dt = motion.FrameTime;
                tipPeak = MathF.Max(tipPeak, Vector3.Distance(a.Right + (a.Blade * BladeArm), b.Right + (b.Blade * BladeArm)) * arm / dt);
                var g = Vector3.Distance(a.Right, b.Right) * arm;
                gripPath += g;
                gripPeak = MathF.Max(gripPeak, g / dt);
            }

            foreach (var f in motion.Frames)
            {
                for (var s = 0.45f; s <= BladeArm; s += 0.05f)
                {
                    minClear = MathF.Min(minClear, SelfClearance.Nearest(f.Right + (f.Blade * s), f.Head).Distance);
                }
            }

            // 体が追った実際の振り（StrikeDrill と同じ。相手は構えて立つだけ）。
            var tip = 0f;
            var grip = 0f;
            var gripSpeed = 0f;
            var momentum = 0f;
            var edge = new EdgeTally();
            Vector3? lastTip = null, lastGrip = null;
            var result = StrikeDrill.Run(technique, motion.Frames[0], SwordStance.Rate, SwordStance.Tuning, (game, time, active) =>
            {
                var sword = game.WeaponOf(game.Player);
                edge.Add(game, sword, time);
                if (sword is null || !active)
                {
                    lastTip = lastGrip = null;
                    return;
                }

                var s = game.World.GetState(sword.Body.BodyId);
                var tipNow = s.Position + Vector3.Transform(Weapon.TipOf(sword.Kind), s.Orientation);
                var gripNow = s.Position + Vector3.Transform(Weapon.GripOf(sword.Kind), s.Orientation);
                if (lastTip is { } lt && lastGrip is { } lg)
                {
                    tip = MathF.Max(tip, Vector3.Distance(lt, tipNow) / Dt);
                    var step = Vector3.Distance(lg, gripNow);
                    grip += step;
                    gripSpeed = MathF.Max(gripSpeed, step / Dt);
                }

                momentum = MathF.Max(momentum, game.World.GetMass(sword.Body.BodyId) * s.LinearVelocity.Length());
                lastTip = tipNow;
                lastGrip = gripNow;
            });
            sb.AppendLine(string.Join('\t', name, F(tipPeak), F(gripPath), F(gripPeak), F(minClear), F(motion.Duration), F(tip), F(grip), F(gripSpeed), F(momentum),
                result.Cells.ToString(CultureInfo.InvariantCulture), result.SelfCells.ToString(CultureInfo.InvariantCulture), F(technique.Range), result.FirstPart?.ToString() ?? "-",
                edge.SelfCut.ToString(CultureInfo.InvariantCulture), F(targetEdgeMin), targetSpine.ToString(CultureInfo.InvariantCulture),
                edge.CutSteps.ToString(CultureInfo.InvariantCulture), edge.SpineSteps.ToString(CultureInfo.InvariantCulture), edge.Entries.ToString(CultureInfo.InvariantCulture), edge.SpineEntries.ToString(CultureInfo.InvariantCulture), edge.Entries > 0 ? F(edge.EntryMin) : "-"));
            Console.WriteLine(sb.ToString().Split('\n')[^2]);
        }

        var path = Path.Combine(RepoRoot(), "docs", "arena", "labweapons", Environment.GetEnvironmentVariable("FLOW_OUT") ?? "katana_flow.tsv");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, sb.ToString());
        Console.WriteLine(sb.ToString());
    }

    /// <summary>
    /// 目標の経路の、当たりの時刻（<see cref="SwordMotion.Strikes"/>）の刃の向きの最小（刃と、切先の進む向きのうち軸に垂直な分の余弦。+1 = 刃が先、−1 = 峰が先）と、
    /// 峰が先の当たりの数。切先が軸に沿って進む当たり（突き・柄当て: 垂直な分が全部の半分未満）は数えない（FlowFormsTests と同じ見方）。
    /// </summary>
    private static (float Min, int Spine) TargetEdge(SwordMotion motion, float bladeArm)
    {
        var (min, spine) = (1f, 0);
        foreach (var t in motion.Strikes ?? [])
        {
            var h = motion.FrameTime;
            var (a, b, f) = (motion.Sample(t - h), motion.Sample(t + h), motion.Sample(t));
            var v = ((b.Right + (b.Blade * bladeArm)) - (a.Right + (a.Blade * bladeArm))) / (2f * h);
            var across = v - (Vector3.Dot(v, f.Blade) * f.Blade);
            if (across.Length() < 0.5f * v.Length() || across.LengthSquared() < 1e-8f)
            {
                continue;
            }

            var lead = Vector3.Dot(Vector3.Normalize(f.Edge), Vector3.Normalize(across));
            min = MathF.Min(min, lead);
            spine += lead < 0f ? 1 : 0;
        }

        return (min, spine);
    }

    /// <summary>
    /// 体が追った実際の刃の向き: 自分の刀が相手の体を削ったステップごとに、当たった点の速さ（軸に垂直な分、CutSpeed 以上）と刃（刀の持ち物のローカル −Y: Weapon.cs）の余弦。
    /// 削りが 0.1 秒以上途切れてから始まった削りを「入り」として、入りの刃の向きも数える（ラボ CutDrill の「的に入った瞬間の刃の向き」に近い見方。
    /// 削りのステップには振りかぶり・振り抜きで刃が相手の構えた腕を通る所も入る）。あわせて、自分の刀が自分の体を削ったセルの数。
    /// </summary>
    private sealed class EdgeTally
    {
        /// <summary>数える削りの、当たった点が軸を横切る速さの下限 [m/s]（斬りの速さ。戻し・振りかぶりで刃がゆっくり構えた腕を通る所を除く: flow-kote のドリルで、当たりは戻しの 5.8 m/s で峰から）。</summary>
        private const float CutSpeed = 6f;

        private float _last = float.NegativeInfinity;

        public int CutSteps { get; private set; }

        public int SpineSteps { get; private set; }

        public int Entries { get; private set; }

        public int SpineEntries { get; private set; }

        public float EntryMin { get; private set; } = 1f;

        public int SelfCut { get; private set; }

        public void Add(BoxingGame game, Weapon? held, float time)
        {
            if (held is null)
            {
                return;
            }

            SelfCut += game.RecentCuts.Where(c => c.A == held.Body && game.Player.Voxels!.Parts.Any(p => p.Body == c.B)).Sum(c => c.RemovedB.Count);
            var s = game.World.GetState(held.Body.BodyId);
            var axis = Vector3.Transform(Vector3.UnitX, s.Orientation);
            var edgeWorld = Vector3.Transform(-Vector3.UnitY, s.Orientation);
            foreach (var c in game.RecentCuts.Where(c => c.A == held.Body && c.RemovedB.Count > 0 && game.Cpu.Voxels!.Parts.Any(p => p.Body == c.B)))
            {
                var v = s.LinearVelocity + Vector3.Cross(s.AngularVelocity, c.Point - s.Position);
                var across = v - (Vector3.Dot(v, axis) * axis);
                if (across.Length() < CutSpeed)
                {
                    continue;
                }

                var lead = Vector3.Dot(edgeWorld, Vector3.Normalize(across));
                CutSteps++;
                SpineSteps += lead < 0f ? 1 : 0;
                if (time - _last > 0.1f)
                {
                    Entries++;
                    SpineEntries += lead < 0f ? 1 : 0;
                    EntryMin = MathF.Min(EntryMin, lead);
                }

                _last = time;
                break;
            }
        }
    }

    /// <summary>
    /// 刀以外の武器（環境変数 <c>FLOW_WEAPON</c> = Longsword・IronSword・WoodenClub・Bat）の、退避した本体の型と流れる型を同じ測り方で全部測り、
    /// <c>docs/arena/labweapons/&lt;weapon&gt;_flow.tsv</c> へ書く（列は <see cref="MeasureCurrentVersusFlow"/> と同じ + 組 set）。こん棒の今までの動きは型でなく ClubBot なので流れる型だけ。
    /// 実行: <c>FLOW_WEAPON=Longsword dotnet test tests/MiniRing.Tests -c Release --filter "FullyQualifiedName~FlowFormsMeasureProbe.MeasureWeapon"</c>
    /// </summary>
    [TestMethod]
    public void MeasureWeaponLegacyVersusFlow()
    {
        var weapon = Enum.Parse<WeaponKind>(Environment.GetEnvironmentVariable("FLOW_WEAPON") ?? "Longsword", ignoreCase: true);
        float arm;
        using (var probe = new BoxingGame(SwordStance.Tuning, seed: 1))
        {
            arm = probe.Player.ArmReach;
        }

        var (legacy, legacyGuard) = weapon switch
        {
            WeaponKind.Longsword => (FormSwordsman.LegacyLongswordForms, FormSwordsman.LegacyLongswordGuard),
            WeaponKind.IronSword => (FormSwordsman.LegacySwordShieldForms, SwordShieldForms.Guard()),
            WeaponKind.Bat => (FormSwordsman.LegacyBatForms, BatForms.Guard()),
            _ => ((IReadOnlyList<SwordMotion>)[], default(MotionFrame)),
        };
        var wear = weapon == WeaponKind.IronSword ? HandWear.Shield : HandWear.Glove;
        var bladeArm = (Weapon.TipOf(weapon).X - Weapon.GripOf(weapon).X) / arm;
        var flowOnly = Environment.GetEnvironmentVariable("FLOW_SET") == "flow"; // 流れる型だけ測る（退避した型は前の記録のまま）
        var sets = (flowOnly ? (IReadOnlyList<SwordMotion>)[] : legacy).Select(m => (Set: "legacy", Motion: m, Guard: legacyGuard))
            .Concat(FormSwordsman.Forms(weapon).Select(m => (Set: "flow", Motion: m, Guard: FormSwordsman.Guard(weapon))));
        var sb = new StringBuilder();
        sb.AppendLine("set\tform\ttargetTipPeak\ttargetGripPath\ttargetGripPeak\ttargetMinClear\tduration\ttipPeak\tgripPath\tgripPeak\tmomentumPeak\tcells\tselfCells\tselfCut\trange\tfirst\ttargetEdgeMin\ttargetBackEdge");
        foreach (var (set, motion, guard) in sets)
        {
            var technique = new MotionTechnique(motion.Name, weapon, motion, 0f);
            technique = technique with { Range = StrikeDrill.ReachOf(technique, arm) };
            var (edgeMin, backEdge) = TargetEdge(motion, bladeArm); // 両刃の剣では負 = 裏の刃が先（ラボ ShortEdge の技）
            float tipPeak = 0f, gripPeak = 0f, gripPath = 0f, minClear = float.MaxValue;
            for (var i = 1; i < motion.Frames.Count; i++)
            {
                var (a, b) = (motion.Frames[i - 1], motion.Frames[i]);
                tipPeak = MathF.Max(tipPeak, Vector3.Distance(a.Right + (a.Blade * bladeArm), b.Right + (b.Blade * bladeArm)) * arm / motion.FrameTime);
                var g = Vector3.Distance(a.Right, b.Right) * arm;
                gripPath += g;
                gripPeak = MathF.Max(gripPeak, g / motion.FrameTime);
            }

            foreach (var f in motion.Frames)
            {
                for (var s = 0.45f; s <= bladeArm; s += 0.05f)
                {
                    minClear = MathF.Min(minClear, SelfClearance.Nearest(f.Right + (f.Blade * s), f.Head).Distance);
                }
            }

            float tip = 0f, grip = 0f, gripSpeed = 0f, momentum = 0f;
            var selfCut = 0;
            Vector3? lastTip = null, lastGrip = null;
            var result = StrikeDrill.Run(technique, guard, SwordStance.Rate, SwordStance.Tuning, (game, _, active) =>
            {
                var held = game.WeaponOf(game.Player);
                if (held is not null)
                {
                    // 自分の武器が自分の体を削った量（SelfCells は自分の体の減りの全部で、相手との接触も入る）。
                    selfCut += game.RecentCuts.Where(c => c.A == held.Body && game.Player.Voxels!.Parts.Any(p => p.Body == c.B)).Sum(c => c.RemovedB.Count);
                }

                if (held is null || !active)
                {
                    lastTip = lastGrip = null;
                    return;
                }

                var st = game.World.GetState(held.Body.BodyId);
                var tipNow = st.Position + Vector3.Transform(Weapon.TipOf(held.Kind), st.Orientation);
                var gripNow = st.Position + Vector3.Transform(Weapon.GripOf(held.Kind), st.Orientation);
                if (lastTip is { } lt && lastGrip is { } lg)
                {
                    tip = MathF.Max(tip, Vector3.Distance(lt, tipNow) / Dt);
                    var step = Vector3.Distance(lg, gripNow);
                    grip += step;
                    gripSpeed = MathF.Max(gripSpeed, step / Dt);
                }

                momentum = MathF.Max(momentum, game.World.GetMass(held.Body.BodyId) * st.LinearVelocity.Length());
                lastTip = tipNow;
                lastGrip = gripNow;
            }, wear: wear);
            var line = string.Join('\t', set, motion.Name, F(tipPeak), F(gripPath), F(gripPeak), F(minClear), F(motion.Duration), F(tip), F(grip), F(gripSpeed), F(momentum),
                result.Cells.ToString(CultureInfo.InvariantCulture), result.SelfCells.ToString(CultureInfo.InvariantCulture), selfCut.ToString(CultureInfo.InvariantCulture), F(technique.Range), result.FirstPart?.ToString() ?? "-",
                F(edgeMin), backEdge.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine(line);
            Console.WriteLine(line);
        }

        var path = Path.Combine(RepoRoot(), "docs", "arena", "labweapons", $"{weapon.ToString().ToLowerInvariant()}_flow{Environment.GetEnvironmentVariable("FLOW_SUFFIX")}.tsv");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, sb.ToString());
    }

    /// <summary>
    /// 型 <c>FLOW_FORM</c>（既定 flow-kote）をドリルで 1 回出し、ステップごとに: 指令の刃の向きと実際の刃（刀のローカル −Y）の余弦、実際の刃と切先の横切る向きの余弦、
    /// 相手を削ったか。体が刃の向きを追えているか・当たりの時の刃の向きを見る。
    /// </summary>
    [TestMethod]
    public void PrintEdgeTrack()
    {
        var name = Environment.GetEnvironmentVariable("FLOW_FORM") ?? "flow-kote";
        float arm;
        using (var probe = new BoxingGame(SwordStance.Tuning, seed: 1))
        {
            arm = probe.Player.ArmReach;
        }

        var motion = SwordForms.KatanaFlow().First(m => m.Name == name);
        var technique = new MotionTechnique(motion.Name, WeaponKind.Katana, motion, 0f);
        technique = technique with { Range = StrikeDrill.ReachOf(technique, arm) };
        var step = 0;
        StrikeDrill.Run(technique, motion.Frames[0], SwordStance.Rate, SwordStance.Tuning, (game, time, active) =>
        {
            var sword = game.WeaponOf(game.Player);
            if (sword is null || step++ % 6 != 0 && !game.RecentCuts.Any(c => c.A == sword.Body))
            {
                return;
            }

            var s = game.World.GetState(sword.Body.BodyId);
            var axis = Vector3.Transform(Vector3.UnitX, s.Orientation);
            var edge = Vector3.Transform(-Vector3.UnitY, s.Orientation);
            var command = game.Player.LastCommand.Right.Orientation is { } o
                ? Vector3.Transform(-Vector3.UnitY, Quaternion.Concatenate(o, Quaternion.CreateFromAxisAngle(Vector3.UnitY, game.Player.Frame.YawRadians)))
                : Vector3.Zero;
            var tip = s.Position + Vector3.Transform(Weapon.TipOf(sword.Kind), s.Orientation);
            var v = s.LinearVelocity + Vector3.Cross(s.AngularVelocity, tip - s.Position);
            var across = v - (Vector3.Dot(v, axis) * axis);
            var cut = game.RecentCuts.Where(c => c.A == sword.Body && game.Cpu.Voxels!.Parts.Any(p => p.Body == c.B)).Sum(c => c.RemovedB.Count);
            Console.WriteLine($"t={time:0.000} active={active} cmd·edge={Vector3.Dot(command, edge):+0.00;-0.00} lead={(across.Length() > 0.5f ? Vector3.Dot(edge, Vector3.Normalize(across)) : 0f):+0.00;-0.00} tip={v.Length():0.0} cut={cut}");
        });
    }

    /// <summary>流れる面の目標の切先の速さの時間変化（振りかぶりと振り下ろしのどちらが速いか）。</summary>
    [TestMethod]
    public void PrintFlowMenTipProfile()
    {
        var m = SwordForms.KatanaFlow().First(f => f.Name == "flow-men");
        for (var i = 1; i < m.Frames.Count; i += 3)
        {
            var (a, b) = (m.Frames[i - 1], m.Frames[i]);
            var v = ((b.Right + (b.Blade * BladeArm)) - (a.Right + (a.Blade * BladeArm))) * 0.581f / m.FrameTime;
            Console.WriteLine($"t={i * m.FrameTime:F2} tipSpeed={v.Length():F1} vy={v.Y:F1} vz={v.Z:F1}");
        }
    }
}
