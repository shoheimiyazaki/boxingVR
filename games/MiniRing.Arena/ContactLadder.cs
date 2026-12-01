using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Arena;

/// <summary>
/// 武器の当たりの費用を、種類ごとに独立に測る実験系の梯子（docs/PERFORMANCE.md §12.10）。
/// 当たりには 4 種類ある: 相手の体（Other）・握った本人の体（Self、自傷）・武器どうし（Clash）・掃き直し（Repass。Other/Self が刃を押し戻したときだけ起きる派生）。
/// 時間と近い掃きの数は種類ごとに数えられる（<see cref="StepProfile.Slot.ContactOther"/> など）ので、場面を「1 種類だけが起きる」ように作れば、
/// その種類の費用が独立に取れる。種類の足し算になるかは、同じ場面を 1 つの試合へ合成して比べる（接触が同じフレームに重なるよう、現れるフレームを合わせる）。
/// 手にはめる物（グローブ）は武器として数えられ、刃との組が Clash に入ってしまうので、梯子の試合は拳の格子を作らない（<c>VoxelGloves: false</c>）。
/// </summary>
internal static partial class ContactLadder
{
    /// <summary>右手で握る武器を、持ち主の体へ向けて動かす台本（<see cref="FighterCommand"/> だけを出す。体はバネで追う）。</summary>
    internal sealed class HolderScript(Func<FighterSense, float, FighterCommand> read) : IFighterControl
    {
        public FighterCommand Read(in FighterSense sense, float dt) => read(sense, dt);
    }

    /// <summary>自傷の姿勢: 右手の位置（体フレーム、腕の長さ単位）と、武器の向き（武器のローカル → 体フレーム）。</summary>
    internal sealed record SelfPose(string Name, Vector3 Hand, Quaternion Weapon);

    private static FighterCommand Face(in FighterSense s, HandCommand left, HandCommand right)
    {
        var face = s.OpponentChest - s.Self.Origin;
        face.Y = 0f;
        return new FighterCommand(Vector3.Zero, face.LengthSquared() > 1e-6f ? Vector3.Normalize(face) : Vector3.UnitZ, left, right);
    }

    private static readonly Quaternion Up = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f);

    /// <summary>手を構えの位置から <paramref name="pose"/> へ <paramref name="ramp"/> 秒かけて動かす台本。<paramref name="clock"/> が <paramref name="startAt"/> を過ぎてから動く。</summary>
    private static HolderScript Script(SelfPose? pose, float startAt, float ramp, Func<float> clock)
        => new((s, dt) =>
        {
            var reach = s.ArmReach;
            var guard = new Vector3(-0.15f, 0.1f, 0.45f);
            var k = pose is null ? 0f : Math.Clamp((clock() - startAt) / MathF.Max(ramp, 1e-3f), 0f, 1f);
            var hand = Vector3.Lerp(guard, pose?.Hand ?? guard, k) * reach;
            var orient = Quaternion.Slerp(Up, pose?.Weapon ?? Up, k);
            return Face(s, new HandCommand(new Vector3(0.15f, 0.1f, 0.45f) * reach, false), new HandCommand(hand, false, Orientation: orient));
        });

    private sealed class Clock
    {
        public float Now;
    }

    /// <summary>自傷の姿勢の名前つきの一覧（調べものの総当たり `ladder --mode probe --weapon longsword` で見つけた、自傷だけが起きる（相手・武器どうしが 0）姿勢）。</summary>
    internal static SelfPose NamedPose(string name) => name switch
    {
        // 刃を右へ向け、手を腹の高さの体の中（背中側 0.1）へ: 腹を横に斬り抜ける（長剣で 330 セル、最大 25 ms）。
        "through" => new SelfPose("through", new Vector3(0f, -0.3f, -0.1f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI)),
        // 同じ向きで、手を肩の高さの体の中（背中側 0.1）へ: 胸に食い込んだまま押し続ける（長剣で 520 セル、最大 20 ms）。
        "chest" => new SelfPose("chest", new Vector3(0f, 0f, -0.1f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI)),
        _ => throw new ArgumentException($"自傷の姿勢は through / chest のどれか（{name}）"),
    };

    /// <summary>調べもの: 握った刃を自分の体へ当てる姿勢を総当たりし、自傷だけが起きる（相手・武器どうしが 0）姿勢と、そのときの削れ・時間を出す。</summary>
    public static string Probe(WeaponKind kind, float ramp, TextWriter log)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("| 姿勢 | 手 (x,y,z) | 自傷の削れ | 自傷の掃き | 相手の掃き | 武器どうし | 掃き直し | 最大 ms | 骨折 | 落ちた |");
        sb.AppendLine("|---|---|---:|---:|---:|---:|---:|---:|---:|---:|");
        var dirs = new (string, Quaternion)[]
        {
            ("先が左", Quaternion.Identity),
            ("先が右", Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI)),
            ("先が前", Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathF.PI / 2f)),
            ("先が上", Up),
        };
        var rolls = new[] { 0f, 90f, 180f, 270f };
        var ys = new[] { 0.0f, -0.3f, -0.6f };
        var zs = new[] { -0.1f, 0.05f, 0.2f };
        foreach (var (dirName, dir) in dirs)
        {
            foreach (var roll in rolls)
            {
                foreach (var y in ys)
                {
                    foreach (var z in zs)
                    {
                        var weaponRot = Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitX, roll * MathF.PI / 180f), dir);
                        var pose = new SelfPose($"{dirName} 回し{roll:0}", new Vector3(0f, y, z), weaponRot);
                        var spec = new Spec("probe", pose.Name, Self: new SelfSpec(kind, pose, ramp));
                        Simulate(spec, default, 90); // 暖機
                        var swing = Simulate(spec, default, 90);
                        var near = (S: swing.Frames.Sum(f => f.NearSelf), O: swing.Frames.Sum(f => f.NearOther), C: swing.Frames.Sum(f => f.NearClash), R: swing.Frames.Sum(f => f.NearRepass));
                        sb.AppendLine(inv, $"| {pose.Name} | (0,{y:0.0#},{z:0.0#}) | {swing.Removed} | {near.S} | {near.O} | {near.C} | {near.R} | {swing.Frames.Max(f => f.Total):0.0} | - | - |");
                        log.WriteLine($"{pose.Name} y={y} z={z}: 削れ {swing.Removed} 自傷 {near.S} 相手 {near.O} 武器どうし {near.C}");
                    }
                }
            }
        }

        return sb.ToString();
    }

    // ───────────── 梯子: 場面を 1 つの試合へ合成し、種類ごとの費用を測る ─────────────

    /// <summary>握った刃の自傷（手を体の中へ動かして押し当てる）。</summary>
    internal sealed record SelfSpec(WeaponKind Kind, SelfPose Pose, float Ramp = 0.3f);

    /// <summary>
    /// 空中で刃どうしを当てる（体からは遠い）。<paramref name="Cross"/> は刃を十字に、そうでなければ平行（刃の全長で当たる）。
    /// <paramref name="Imposed"/> は当たった後も速さを保つ（押し合ったまま互いを削る）、そうでなければ当たった後は自由。
    /// <paramref name="Drive"/> [N] は、握った手の代わりに互いへ押し込む力（押し合って離れない「鍔迫り合い」）。
    /// </summary>
    internal sealed record ClashSpec(WeaponKind A, WeaponKind B, float Speed, bool Cross, bool Imposed, float Drive = 0f);

    /// <summary>1 つの実験系。<see cref="Self"/>・<see cref="Cut"/>・<see cref="Clash"/> のどれを入れるかで、起きる当たりの種類を選ぶ（全部 null は基準）。</summary>
    internal sealed record Spec(string Id, string Label, SelfSpec? Self = null, BladeCutLab.Case? Cut = null, ClashSpec? Clash = null);

    /// <summary>各成分が現れるフレーム（接触が同じフレームに始まるよう、接触までが短い成分ほど遅れて現れる）。</summary>
    private readonly record struct Arrival(int Self, int Cut, int Clash);

    private const int SettleFrames = 101;

    /// <summary>握った刃が持ち主の体に当たる掃きの、標本の間隔の倍率（<see cref="BoxingGame.SelfSampleFactor"/>。調べもの）。</summary>
    public static float SelfFactor { get; set; } = BoxingGame.DefaultSelfSampleFactor;

    /// <summary>握った刃が相手の体に当たる掃きの、標本の間隔の倍率（<see cref="BoxingGame.OtherSampleFactor"/>。調べもの）。</summary>
    public static float OtherFactor { get; set; } = BoxingGame.DefaultOtherSampleFactor;

    private sealed class Frame
    {
        public double Total;
        public double[] Slots = new double[Enum.GetValues<StepProfile.Slot>().Length];
        public long NearSelf, NearOther, NearRepass, NearClash, Candidates;
        public long[] Counts = new long[Enum.GetValues<StepProfile.Counter>().Length];
        public int RemovedSelf, RemovedOther, RemovedClash;

        public int Removed => RemovedSelf + RemovedOther + RemovedClash;

        public long Near => NearSelf + NearOther + NearRepass + NearClash;
    }

    private sealed record Swing(List<Frame> Frames, int Removed);

    private static double At(Frame f, StepProfile.Slot slot) => f.Slots[(int)slot];

    private static Swing Simulate(Spec spec, Arrival arrival, int frames)
    {
        var clock = new Clock();
        var target = spec.Cut?.Target ?? BladeCutLab.Target.Torso;
        var corners = new BoxingCorners("ladder", _ => new StandGuard(BladeCutLab.PostureFor(target)),
            _ => Script(spec.Self?.Pose, arrival.Self / 60f, spec.Self?.Ramp ?? 0.3f, () => clock.Now), PlayerWeapon: spec.Self?.Kind, VoxelGloves: false);
        using var game = new BoxingGame(seed: 1, corners: corners);
        game.SelfSampleFactor = SelfFactor;
        game.OtherSampleFactor = OtherFactor;
        var steps = (int)MathF.Round(BoxingGame.DefaultSubstepRate / 60f);
        var dt = 1f / BoxingGame.DefaultSubstepRate;
        for (var f = 0; f < SettleFrames; f++)
        {
            for (var k = 0; k < steps; k++)
            {
                game.Step(default, dt);
            }
        }

        BladeCutLab.Stage? cut = null;
        Weapon? clashA = null, clashB = null;
        var (vA, vB) = (Vector3.Zero, Vector3.Zero);
        var cutHit = false;
        var clashHit = false;
        var drives = new Dictionary<Weapon, Func<Vector3>>();
        game.FreeDrive = w => drives.TryGetValue(w, out var d) ? d() : Vector3.Zero;
        var weaponGrids = new HashSet<VoxelBody>();
        if (game.WeaponOf(game.Player) is { } held)
        {
            weaponGrids.UnionWith(held.Grids);
        }

        var slots = Enum.GetValues<StepProfile.Slot>();
        var list = new List<Frame>();
        var removed = 0;
        StepProfile.Enabled = true;
        try
        {
            for (var f = 0; f < frames; f++)
            {
                if (spec.Cut is { } cutCase && f == arrival.Cut)
                {
                    cut = BladeCutLab.Prepare(cutCase with { Drive = 0f }, game);
                    weaponGrids.UnionWith(cut.Weapon.Grids);
                    if (cutCase.Drive > 0f)
                    {
                        var stage = cut;
                        drives[cut.Weapon] = () => BladeCutLab.Tangent(stage) * cutCase.Drive;
                    }
                }

                if (spec.Clash is { } c && f == arrival.Clash)
                {
                    (clashA, clashB, vA, vB) = AddClash(game, c);
                    weaponGrids.UnionWith(clashA.Grids);
                    weaponGrids.UnionWith(clashB.Grids);
                    if (c.Drive > 0f)
                    {
                        var (dirA, dirB) = (Vector3.Normalize(vA), Vector3.Normalize(vB));
                        drives[clashA] = () => dirA * c.Drive;
                        drives[clashB] = () => dirB * c.Drive;
                    }
                }

                StepProfile.Reset();
                var frame = new Frame();
                var start = Stopwatch.GetTimestamp();
                for (var k = 0; k < steps; k++)
                {
                    clock.Now += dt;
                    if (cut is not null && (!cutHit || spec.Cut!.Mode == BladeCutLab.Mode.Imposed))
                    {
                        BladeCutLab.Impose(cut);
                    }

                    if (clashA is not null && clashB is not null && (!clashHit || spec.Clash!.Imposed))
                    {
                        game.World.SetLinearVelocity(clashA.Body.BodyId, vA);
                        game.World.SetAngularVelocity(clashA.Body.BodyId, Vector3.Zero);
                        game.World.SetLinearVelocity(clashB.Body.BodyId, vB);
                        game.World.SetAngularVelocity(clashB.Body.BodyId, Vector3.Zero);
                    }

                    game.Step(default, dt);
                    foreach (var hit in game.RecentCuts)
                    {
                        if (!hit.Touched)
                        {
                            continue;
                        }

                        var (a, b) = (weaponGrids.Contains(hit.A), weaponGrids.Contains(hit.B));
                        var cells = hit.RemovedA.Count + hit.RemovedB.Count;
                        if (a && b)
                        {
                            frame.RemovedClash += cells;
                            clashHit |= clashA is not null && (clashA.Grids.Contains(hit.A) || clashA.Grids.Contains(hit.B));
                        }
                        else if (a || b)
                        {
                            var struck = a ? hit.B : hit.A;
                            if (OwnerOf(game, struck) == game.Player)
                            {
                                frame.RemovedSelf += cells;
                            }
                            else
                            {
                                frame.RemovedOther += cells;
                                cutHit |= cut is not null && (cut.Weapon.Grids.Contains(hit.A) || cut.Weapon.Grids.Contains(hit.B));
                            }
                        }
                    }
                }

                frame.Total = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                foreach (var slot in slots)
                {
                    frame.Slots[(int)slot] = StepProfile.Milliseconds(slot);
                }

                frame.NearSelf = StepProfile.CountOf(StepProfile.Counter.NearSweepsSelf);
                frame.NearOther = StepProfile.CountOf(StepProfile.Counter.NearSweepsOther);
                frame.NearRepass = StepProfile.CountOf(StepProfile.Counter.NearSweepsRepass);
                frame.NearClash = StepProfile.CountOf(StepProfile.Counter.NearSweepsClash);
                frame.Candidates = StepProfile.CountOf(StepProfile.Counter.Candidates);
                foreach (var counter in Enum.GetValues<StepProfile.Counter>())
                {
                    frame.Counts[(int)counter] = StepProfile.CountOf(counter);
                }

                removed += frame.Removed;
                list.Add(frame);
            }
        }
        finally
        {
            StepProfile.Enabled = false;
        }

        return new Swing(list, removed);
    }

    /// <summary>その体の格子（部位・顔の層・破片）の持ち主。</summary>
    private static Fighter? OwnerOf(BoxingGame game, VoxelBody body)
    {
        foreach (var fighter in game.AllFighters)
        {
            if (fighter.Voxels is { } voxels && (voxels.Layers.Any(p => p.Body == body) || voxels.Fragments.Any(p => p.Body == body)))
            {
                return fighter;
            }
        }

        return null;
    }

    /// <summary>体から遠い空中（的の胸の真上）に、2 本の刃を向かい合わせに置く。</summary>
    private static (Weapon A, Weapon B, Vector3 VA, Vector3 VB) AddClash(BoxingGame game, ClashSpec c)
    {
        var centre = game.Cpu.ChestPosition + new Vector3(0f, 2.5f, 0f);
        var heading = Vector3.UnitX;
        var acrossA = Vector3.UnitZ;
        var acrossB = c.Cross ? Vector3.UnitY : Vector3.UnitZ;
        // 刃の長さ（X）は across に沿い、縁は進む向きへ。向かい合う 2 本の間は 0.2 m（互いの速さで数フレームで当たる）。
        var a = game.AddWeapon(c.A, centre - (heading * 0.1f) - (acrossA * 0.1f), WeaponDrills.Edge(heading, acrossA));
        var b = game.AddWeapon(c.B, centre + (heading * 0.1f) - (acrossB * (c.Cross ? 0.4f : 0.1f)), WeaponDrills.Edge(-heading, acrossB));
        return (a, b, heading * c.Speed, -heading * c.Speed);
    }
}
