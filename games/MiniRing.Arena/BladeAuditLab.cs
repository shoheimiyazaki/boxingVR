using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;
using System.Text;
using Aigis.Foundation.Voxels;
using Aigis.Physics;
using Aigis.Physics.Voxels;
using MiniRing.Characters;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Arena;

/// <summary>
/// 試合の中の刃の当たりを「1 回の斬り込み（刃が相手の体に触れ続けた区間）」ごとに記録する調べもの（2026-12-19、docs/BLADE_CUT_STUDY.md §9）。
/// 何も変えず読むだけ: 触れた最初の歩の前の状態から、刃先の相対速度・換算質量・接触エネルギー・刃筋の傾き・引き切りの滑り・握った手の押す力・
/// 相手の逃げ、触れ終わりの圧力と材質、壊したセルの内訳を出し、止まった斬り込みを物理量の境目で分類するための生の表（CSV）にする。
/// </summary>
internal static class BladeAuditLab
{
    /// <summary>触れが途切れてから斬り込みを閉じるまでの歩数（240 Hz の 6 歩 = 25 ms）。</summary>
    private const int GapSteps = 6;

    private sealed class Episode
    {
        public string Tag = "";
        public string Weapon = "";
        public string First = "";
        public readonly SortedSet<string> Parts = [];
        public float Start;
        public int Steps, LastTouchStep;
        public float V0, Mu, MeffSword, MeffPart, Tilt, Slide, E0, DriveSum, DriveMax, VEnd, EscapeFirst, EscapeLast, ArmMass;
        public float Spent, PeakPressure, LastPressure, LastForce, LastStrength, LastApproach;
        public bool LastStopped, BoneCut, Sever;
        public string LastFace = "";
        public int Skin, Muscle, Bone, Organ, TorsoBone, HeadBone;
        public Vector3 D0;
    }

    public static string Run(IReadOnlyList<(string Red, string Blue)> pairs, int seeds, float seconds, int parallel, TextWriter log)
    {
        var rows = new ConcurrentBag<Episode>();
        var jobs = pairs.SelectMany(p => Enumerable.Range(1, seeds).Select(s => (p.Red, p.Blue, Seed: s))).ToList();
        Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = parallel }, job =>
        {
            foreach (var e in One(job.Red, job.Blue, job.Seed, seconds))
            {
                rows.Add(e);
            }

            lock (log)
            {
                log.WriteLine($"audit {job.Red}-{job.Blue} seed {job.Seed} done");
            }
        });

        var text = new StringBuilder();
        text.AppendLine("tag,weapon,first_part,parts,t0,steps,v0,meff_sword,meff_part,mu,E0_J,tilt_deg,slide,drive_mean_N,drive_max_N,v_end_ratio,escape_first,escape_last,spent_J,peak_MPa,last_MPa,last_force_N,last_strength_MPa,last_face,last_stopped,approach,skin,muscle,bone,organ,torso_bone,bone_cut,sever,arm_mass_kg,head_bone");
        foreach (var e in rows.OrderBy(r => r.Tag).ThenBy(r => r.Start))
        {
            var drive = e.Steps > 0 ? e.DriveSum / e.Steps : 0f;
            text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"{e.Tag},{e.Weapon},{e.First},{string.Join('+', e.Parts)},{e.Start:0.000},{e.Steps},{e.V0:0.00},{e.MeffSword:0.000},{e.MeffPart:0.000},{e.Mu:0.000},{e.E0:0.00},{e.Tilt:0.0},{e.Slide:0.00},{drive:0},{e.DriveMax:0},{(e.V0 > 0 ? e.VEnd / e.V0 : 0):0.00},{e.EscapeFirst:0.00},{e.EscapeLast:0.00},{e.Spent:0.00},{e.PeakPressure / 1e6f:0.00},{e.LastPressure / 1e6f:0.00},{e.LastForce:0},{e.LastStrength / 1e6f:0.00},{e.LastFace},{(e.LastStopped ? 1 : 0)},{e.LastApproach:0.00},{e.Skin},{e.Muscle},{e.Bone},{e.Organ},{e.TorsoBone},{(e.BoneCut ? 1 : 0)},{(e.Sever ? 1 : 0)},{e.ArmMass:0.00},{e.HeadBone}"));
        }

        return text.ToString();
    }

    private static List<Episode> One(string redId, string blueId, int seed, float seconds)
    {
        var red = CharacterRoster.Get(redId);
        var blue = CharacterRoster.Get(blueId);
        var redContender = RosterLeague.ContenderOf(red, blue.Id, null);
        var blueContender = RosterLeague.ContenderOf(blue, red.Id, null);
        var corners = VideoMaker.Corners(redContender, blueContender, seed, red.Wear, blue.Wear, red.Weapon, blue.Weapon,
            s => blueContender.Create(s), s => redContender.Create(s), referee: true);
        corners = VideoMaker.WithCharacters(corners, red, blue);
        using var game = new BoxingGame(seed: seed, corners: corners);
        var world = game.World;
        var done = new List<Episode>();
        var open = new Dictionary<(Fighter, Fighter), Episode>();
        var dt = 1f / BoxingGame.DefaultSubstepRate;
        var palette = BoxerAnatomy.Palette;
        var step = 0;
        for (var t = 0f; t < seconds; t += dt, step++)
        {
            if (!ReferenceEquals(world, game.World))
            {
                // ラウンドが替わるとワールドごと作り直される: 開いた斬り込みは閉じて、新しいワールドで続ける。
                done.AddRange(open.Values);
                open.Clear();
                world = game.World;
            }

            // 歩の前の状態（武器・相手の全部位）。
            var weaponBefore = new Dictionary<Fighter, (Weapon W, BodyState S)>();
            var partBefore = new Dictionary<int, BodyState>();
            foreach (var f in new[] { game.Player, game.Cpu })
            {
                if (game.WeaponOf(f) is { } w && !Weapon.IsBlunt(w.Kind) && !Weapon.IsWorn(w.Kind))
                {
                    weaponBefore[f] = (w, world.GetState(w.Body.BodyId));
                }

                if (f.Voxels is { } v)
                {
                    foreach (var p in v.Parts)
                    {
                        partBefore[p.Body.BodyId] = world.GetState(p.Body.BodyId);
                    }

                    foreach (var fr in v.Fragments)
                    {
                        partBefore[fr.Body.BodyId] = world.GetState(fr.Body.BodyId);
                    }
                }
            }

            game.Step(default, dt);
            foreach (var (attacker, (weapon, wb)) in weaponBefore)
            {
                var victim = attacker == game.Player ? game.Cpu : game.Player;
                var grids = weapon.Grids.ToHashSet();
                foreach (var hit in game.RecentCuts)
                {
                    if (!hit.Touched || !(grids.Contains(hit.A) || grids.Contains(hit.B)))
                    {
                        continue;
                    }

                    var weaponIsA = grids.Contains(hit.A);
                    var struck = weaponIsA ? hit.B : hit.A;
                    var kind = victim.Voxels!.PartOf(struck.BodyId)?.Kind.ToString();
                    var isFragment = kind is null && victim.Voxels.Fragments.Any(f => f.Body == struck);
                    if (kind is null && !isFragment)
                    {
                        continue; // 自分の体・床・ほかの物
                    }

                    kind ??= "fragment";
                    if (!partBefore.TryGetValue(struck.BodyId, out var pb))
                    {
                        continue;
                    }

                    if (!open.TryGetValue((attacker, victim), out var ep))
                    {
                        ep = Start(weapon, wb, struck.BodyId, pb, hit, kind, $"{redId}-{blueId}#{seed}", attacker, world, t);
                        open[(attacker, victim)] = ep;
                    }

                    Update(ep, hit, weaponIsA, kind, struck, wb, pb, attacker, victim, world, step, palette);
                }

                // 斬り込みの結果（この歩の骨折・切断）。
                if (open.TryGetValue((attacker, victim), out var current))
                {
                    current.BoneCut |= game.BrokenBones.Any(b => b.Victim == victim);
                    current.Sever |= game.RecentSevers.Any(s => s.Victim == victim);
                }
            }

            foreach (var key in open.Keys.ToList())
            {
                if (step - open[key].LastTouchStep > GapSteps)
                {
                    done.Add(open[key]);
                    open.Remove(key);
                }
            }
        }

        done.AddRange(open.Values);
        return done;
    }

    private static Episode Start(Weapon weapon, BodyState wb, int partId, BodyState pb, VoxelContactResult hit, string kind, string tag, Fighter attacker, PhysicsWorld world, float t)
    {
        var point = hit.Point;
        var vw = wb.LinearVelocity + Vector3.Cross(wb.AngularVelocity, point - wb.Position);
        var vp = pb.LinearVelocity + Vector3.Cross(pb.AngularVelocity, point - pb.Position);
        var rel = vw - vp;
        var speed = rel.Length();
        var d = speed > 1e-5f ? rel / speed : Vector3.Zero;
        var ms = EffectiveMass(world, weapon.Body.BodyId, wb, point, d);
        var mp = EffectiveMass(world, partId, pb, point, d);
        var mu = ms > 0f && mp > 0f ? 1f / ((1f / ms) + (1f / mp)) : 0f;
        var xAxis = Vector3.Transform(Vector3.UnitX, wb.Orientation);
        var edge = Vector3.Transform(-Vector3.UnitY, wb.Orientation);
        var flat = Vector3.Transform(Vector3.UnitZ, wb.Orientation);
        var slide = MathF.Abs(Vector3.Dot(d, xAxis));
        var tilt = MathF.Atan2(MathF.Abs(Vector3.Dot(d, flat)), Vector3.Dot(d, edge)) * 180f / MathF.PI;
        var hand = attacker.Wields(Hand.Right) ? Hand.Right : Hand.Left;
        return new Episode
        {
            Tag = tag,
            Weapon = weapon.Kind.ToString(),
            First = kind,
            Start = t,
            V0 = speed,
            MeffSword = ms,
            MeffPart = mp,
            Mu = mu,
            E0 = 0.5f * mu * speed * speed,
            Tilt = tilt,
            Slide = slide,
            D0 = d,
            EscapeFirst = Vector3.Dot(vp, d),
            ArmMass = attacker.ArmMass(hand),
        };
    }

    private static void Update(Episode e, VoxelContactResult hit, bool weaponIsA, string kind, VoxelBody struck, BodyState wb, BodyState pb, Fighter attacker, Fighter victim, PhysicsWorld world, int step, VoxelPalette palette)
    {
        e.Steps++;
        e.LastTouchStep = step;
        e.Parts.Add(kind);
        var point = hit.Point;
        var vw = wb.LinearVelocity + Vector3.Cross(wb.AngularVelocity, point - wb.Position);
        var vp = pb.LinearVelocity + Vector3.Cross(pb.AngularVelocity, point - pb.Position);
        var rel = vw - vp;
        e.VEnd = Vector3.Dot(rel, e.D0);
        e.EscapeLast = Vector3.Dot(vp, e.D0);
        var drive = Vector3.Zero;
        foreach (var hand in new[] { Hand.Left, Hand.Right })
        {
            drive += attacker.Wields(hand) ? attacker.HandPush(hand) : Vector3.Zero;
        }

        var along = MathF.Max(0f, Vector3.Dot(drive, e.D0));
        e.DriveSum += along;
        e.DriveMax = MathF.Max(e.DriveMax, along);
        e.Spent += hit.EnergySpent;
        e.PeakPressure = MathF.Max(e.PeakPressure, hit.Pressure);
        e.LastPressure = hit.Pressure;
        e.LastForce = hit.Force;
        e.LastStopped = hit.Stopped;
        e.LastApproach = hit.ApproachSpeed;
        var face = weaponIsA ? hit.FaceB : hit.FaceA;
        e.LastFace = face == 0 ? "?" : palette[face].Name;
        e.LastStrength = face == 0 ? 0f : palette[face].MechanicsOrDefault.Strength;
        foreach (var v in hit.RemovedFor(struck))
        {
            var m = palette[v.Material];
            if (m.Tissue == VoxelTissue.Bone)
            {
                e.Bone++;
                if (kind is "Chest" or "Pelvis")
                {
                    e.TorsoBone++;
                }
                else if (kind == "Head")
                {
                    e.HeadBone++;
                }
            }
            else if (m.Tissue == VoxelTissue.Organ || v.Material == BoxerAnatomy.Cord)
            {
                e.Organ++;
            }
            else if (v.Material is BoxerAnatomy.Muscle or BoxerAnatomy.Artery)
            {
                e.Muscle++;
            }
            else
            {
                e.Skin++;
            }
        }
    }

    /// <summary>剛体 <paramref name="id"/> の、<paramref name="point"/> で <paramref name="direction"/> へ押したときの有効質量 [kg]（<c>VoxelContact.InverseMass</c> と同じ式）。</summary>
    private static float EffectiveMass(PhysicsWorld world, int id, BodyState s, Vector3 point, Vector3 direction)
    {
        var r = point - s.Position;
        var local = Vector3.Transform(Vector3.Cross(r, direction), Quaternion.Conjugate(s.Orientation));
        var inertia = world.GetLocalInertiaDiagonal(id);
        var spin = Vector3.Transform(local / Vector3.Max(inertia, new Vector3(1e-12f)), s.Orientation);
        var inverse = (1f / world.GetMass(id)) + Vector3.Dot(Vector3.Cross(spin, r), direction);
        return inverse > 1e-12f ? 1f / inverse : 0f;
    }
}
