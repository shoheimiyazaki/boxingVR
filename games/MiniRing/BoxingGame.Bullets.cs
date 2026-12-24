using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics;
using Aigis.Physics.Voxels;
using MiniRing.Audio;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>
/// 弾の飛びと当たり（docs/FIREARMS.md）。1 歩で 1.5 m ほど進むので、歩の間の線分を相手の格子の座標でセルを 1 つも飛ばさずたどる（通り抜けない）。
/// 止める力・潰れ・跳ね・残る穴は <see cref="Ballistics"/> の式だけで、部位や種類の分岐・威力の倍率は無い。失った運動量は、その剛体の当たった点へ渡す。
/// 壊れた後（骨が断たれる・臓器で死ぬ・出血）は、刃・拳と同じ道。
/// </summary>
public sealed partial class BoxingGame
{
    /// <summary>1 歩に 1 発が当たれる物の数の上限（薄い物が重なっても、止まらずに終わるための番人）。</summary>
    private const int MaxBulletContacts = 48;

    /// <summary>弾を追う最長の時間 [s] と、会場の中心からの距離 [m]。</summary>
    private const float BulletSeconds = 3f;
    private const float BulletRange = 80f;

    /// <summary>抜けた・跳ねた面から離して続ける距離 [m]。</summary>
    private const float ContactSkin = 1e-4f;

    private sealed class Bullet(ProjectileSpec spec, Vector3 position, Vector3 velocity, Weapon gun, Fighter? shooter)
    {
        public ProjectileSpec Spec { get; } = spec;

        public Vector3 Position { get; set; } = position;

        public Vector3 Velocity { get; set; } = velocity;

        public float Area { get; set; } = spec.Area;

        public Weapon Gun { get; } = gun;

        public Fighter? Shooter { get; } = shooter;

        public float Age { get; set; }

        /// <summary>銃を出た所（曳いた線を描く始まり）。</summary>
        public Vector3 TrailFrom { get; set; } = position;

        public bool Stopped { get; set; }
    }

    private readonly record struct BulletTarget(VoxelBody Body, Fighter? Victim, VoxelPart? Part, Weapon? Weapon, BodyState Before, BodyState Now, Vector3 Center, float Radius);

    /// <summary>1 歩に同じ剛体の同じ部位へ当たった弾のまとめ（散弾の粒は 1 つの傷の列として後始末をする）。</summary>
    private sealed class BulletWound(BulletTarget target)
    {
        public BulletTarget Target { get; } = target;

        public List<RemovedVoxel> Removed { get; } = [];

        public Vector3 Impulse { get; set; }

        public Vector3 Moment { get; set; }

        public float Speed { get; set; }

        public Vector3 Point { get; set; }

        public Vector3 Direction { get; set; }

        public Fighter? Shooter { get; set; }

        public byte Face { get; set; }

        /// <summary>弾がこの部位の通り道に残した運動エネルギー [J] と、その場所（ワールド）。</summary>
        public List<(Vector3 Point, float Energy)> Deposits { get; } = [];

        public int Count { get; set; }

        /// <summary>体に残したエネルギー [J]。</summary>
        public float Energy => Deposits.Sum(d => d.Energy);

        /// <summary>弾が通った臓器・動脈: 材質・セルの番号・壁に開いた穴の断面 [m²]・一瞬の空洞に巻き込まれた体積 [m³]。</summary>
        public List<(byte Material, int Cell, float Hole, float Stretched)> Vessels { get; } = [];
    }

    private readonly List<Bullet> _bullets = [];
    private readonly List<BulletTarget> _bulletTargets = [];
    private readonly List<BulletWound> _bulletWounds = [];
    private readonly List<BulletHit> _bulletHits = [];
    private readonly List<VoxelPart> _bulletParts = [];
    private readonly List<(Vector3 From, Vector3 To, float Age)> _tracers = [];

    /// <summary>直近の歩に弾が当たった所（入った・抜けた・止まった・跳ねた）。</summary>
    public IReadOnlyList<BulletHit> BulletHits => _bulletHits;

    /// <summary>飛んでいる弾の数。</summary>
    public int BulletsInFlight => _bullets.Count;

    private void FlyBullets(float dt)
    {
        CollectBulletTargets();
        _bulletWounds.Clear();
        for (var i = 0; i < _bullets.Count; i++)
        {
            var bullet = _bullets[i];
            var from = bullet.Position;
            Fly(bullet, dt);
            bullet.Age += dt;
            _tracers.Add((from, bullet.Position, 0f));
            if (bullet.Age > BulletSeconds || Vector3.DistanceSquared(bullet.Position, Layout.Center) > BulletRange * BulletRange)
            {
                bullet.Stopped = true;
            }
        }

        _bullets.RemoveAll(b => b.Stopped);
        foreach (var wound in _bulletWounds)
        {
            Settle(wound);
        }
    }

    /// <summary>この歩に弾が当たりうる格子（全員の部位・会場の NPC・武器や物）と、歩の前後の姿勢。</summary>
    private void CollectBulletTargets()
    {
        _bulletTargets.Clear();
        foreach (var fighter in Fighters)
        {
            AddTargets(fighter);
        }

        foreach (var weapon in _weapons)
        {
            foreach (var grid in weapon.Grids)
            {
                Add(grid, null, null, weapon);
            }
        }

        void AddTargets(Fighter fighter)
        {
            _bulletParts.Clear();
            fighter.Voxels?.AddContactParts(_bulletParts);
            foreach (var part in _bulletParts)
            {
                Add(part.Body, fighter, part, null);
            }
        }

        void Add(VoxelBody body, Fighter? victim, VoxelPart? part, Weapon? weapon)
        {
            if (body.Grid.FilledCount == 0)
            {
                return;
            }

            var now = _world.GetState(body.BodyId);
            var before = _beforeStep.TryGetValue(body.BodyId, out var b) ? b : now;
            var center = now.Position + Vector3.Transform(body.GridCenterLocal, now.Orientation);
            _bulletTargets.Add(new BulletTarget(body, victim, part, weapon, before, now, center, body.Grid.HalfExtents.Length() + Vector3.Distance(before.Position, now.Position)));
        }
    }

    /// <summary>1 発を 1 歩ぶん進める: 残りの時間の線分で最初に当たる物を探し、通り抜けるか止まるか跳ねるまで解いて、残りの時間を続ける。</summary>
    private void Fly(Bullet bullet, float dt)
    {
        var speed = bullet.Velocity.Length();
        var drag = 0.5f * Ballistics.AirDensity * bullet.Spec.AirDrag * bullet.Area * speed / bullet.Spec.Mass;
        bullet.Velocity += ((bullet.Velocity * -drag) + _world.Gravity) * dt;
        var elapsed = 0f; // 歩のどこまで進んだか（0..1）
        for (var contact = 0; contact < MaxBulletContacts && elapsed < 1f && !bullet.Stopped; contact++)
        {
            var from = bullet.Position;
            var to = from + (bullet.Velocity * ((1f - elapsed) * dt));
            var travel = Vector3.Distance(from, to);
            if (travel < 1e-6f)
            {
                return;
            }

            var nearest = 1f;
            BulletTarget? struck = null;
            var cell = (X: 0, Y: 0, Z: 0);
            foreach (var target in _bulletTargets)
            {
                if (target.Weapon == bullet.Gun || SegmentDistanceSquared(from, to, target.Center) > target.Radius * target.Radius)
                {
                    continue;
                }

                var (a, b) = LocalSegment(target, from, to, elapsed);
                if (FirstFilled(target.Body.Grid, a, b, nearest) is { } entry)
                {
                    (nearest, cell) = entry;
                    struck = target;
                }
            }

            var ahead = travel * nearest;
            var wall = ahead > 1e-6f ? SolidAlong(from, to - from, ahead) : null;
            if (wall is { } hit)
            {
                elapsed += (1f - elapsed) * (hit.Hit.Distance / travel);
                StrikeSolid(bullet, hit);
                continue;
            }

            if (struck is not { } body)
            {
                bullet.Position = to;
                return;
            }

            elapsed += (1f - elapsed) * nearest;
            bullet.Position = Vector3.Lerp(from, to, nearest);
            elapsed = MathF.Min(1f, elapsed + (Penetrate(bullet, body, cell, elapsed) / dt));
        }
    }

    /// <summary>
    /// 光線の先の、弾を止める硬い物: 床・壁・支柱と、機械が動かす鉄の箱（電車・プレスの板）。<c>Machine</c> は、その箱の剛体の番号
    /// （動かない物なら null）。手から外して床下へしまった物も動力の剛体なので、光線の絞り込みでなく箱を直接調べる。
    /// </summary>
    internal (PhysicsWorld.RaycastHit Hit, int? Machine)? SolidAlong(Vector3 from, Vector3 way, float length)
    {
        (PhysicsWorld.RaycastHit Hit, int? Machine)? nearest = null;
        if (_world.Raycast(from, way, length, includeStatics: true, includeKinematics: false, includeDynamics: false) is { } still)
        {
            nearest = (still, null);
            length = still.Distance;
        }

        var direction = Vector3.Normalize(way);
        void Try(int body, Vector3 half)
        {
            var s = _world.GetState(body);
            var inverse = Quaternion.Conjugate(s.Orientation);
            if (Ballistics.EnterBox(Vector3.Transform(from - s.Position, inverse), Vector3.Transform(direction, inverse), half) is { } entry && entry.Distance < length)
            {
                length = entry.Distance;
                nearest = (new PhysicsWorld.RaycastHit(body, from + (direction * length), Vector3.Transform(entry.Normal, s.Orientation), length, IsStatic: false), body);
            }
        }

        foreach (var gimmick in _gimmicks)
        {
            if (gimmick is Gimmicks.IGimmickBarrier { Barrier: var (body, half) })
            {
                Try(body, half);
            }
        }

        return nearest;
    }

    /// <summary>硬い物（床・壁・支柱、電車・プレスの板）: 浅ければ跳ね、でなければそこで止まる。動く物へは、その面から見た速さで当たる。</summary>
    private void StrikeSolid(Bullet bullet, (PhysicsWorld.RaycastHit Hit, int? Machine) solid)
    {
        var hit = solid.Hit;
        var carried = solid.Machine is { } machine ? _world.GetState(machine).LinearVelocity : Vector3.Zero;
        bullet.Velocity -= carried;
        var normal = Vector3.Dot(hit.Normal, bullet.Velocity) > 0f ? -hit.Normal : hit.Normal;
        var material = solid.Machine is null ? StaticMaterialAt(hit.Point, normal) : BoxerAnatomy.Iron;
        var mechanics = BoxerAnatomy.Palette[material].MechanicsOrDefault;
        var speed = bullet.Velocity.Length();
        var into = -Vector3.Dot(bullet.Velocity, normal);
        var direction = bullet.Velocity / MathF.Max(1e-3f, speed);
        if (Ballistics.Ricochets(bullet.Spec, bullet.Area, into, mechanics) && speed > Ballistics.RestSpeed)
        {
            bullet.Velocity = Ballistics.Bounce(bullet.Velocity, normal) + carried;
            bullet.Position = hit.Point + (normal * ContactSkin);
            NoteBullet(new BulletHit(hit.Point, normal, direction, speed, material, BulletOutcome.Ricochet, null, null, bullet.Shooter));
            return;
        }

        bullet.Position = hit.Point;
        bullet.Stopped = true;
        NoteBullet(new BulletHit(hit.Point, normal, direction, speed, material, BulletOutcome.Stopped, null, null, bullet.Shooter));
    }

    /// <summary>
    /// 動かない物の材質: 上を向いた面は、その下の床の材質（<see cref="Venues.SurfaceMaterial"/>）に近い材料。壁・柱は材質の表が無いので、リングの会場は木、ほかはコンクリートとみる
    /// （近道: docs/DEBT.md「銃」）。
    /// </summary>
    private byte StaticMaterialAt(Vector3 point, Vector3 normal)
    {
        if (normal.Y < 0.5f)
        {
            return HasRing ? BoxerAnatomy.Wood : BoxerAnatomy.Concrete;
        }

        return Terrain.Below(point, 0.05f).Material.Name switch
        {
            "steel" => BoxerAnatomy.Iron,
            "concrete" or "gravel" => BoxerAnatomy.Concrete,
            _ => BoxerAnatomy.Wood,
        };
    }

    // ── 格子をたどる

    /// <summary>線分 <paramref name="from"/> → <paramref name="to"/>（歩の <paramref name="elapsed"/> から終わりまで）を、動く相手の格子の座標へ。</summary>
    private static (Vector3 A, Vector3 B) LocalSegment(in BulletTarget target, Vector3 from, Vector3 to, float elapsed)
    {
        var start = elapsed <= 0f ? target.Before : target.Before with
        {
            Position = Vector3.Lerp(target.Before.Position, target.Now.Position, elapsed),
            Orientation = Quaternion.Normalize(Quaternion.Lerp(target.Before.Orientation, target.Now.Orientation, elapsed)),
        };
        return (ToGrid(target.Body, start, from), ToGrid(target.Body, target.Now, to));

        static Vector3 ToGrid(VoxelBody body, in BodyState s, Vector3 p) => Vector3.Transform(p - s.Position, Quaternion.Conjugate(s.Orientation)) - body.GridCenterLocal;
    }

    private static float SegmentDistanceSquared(Vector3 a, Vector3 b, Vector3 p)
    {
        var ab = b - a;
        var t = Math.Clamp(Vector3.Dot(p - a, ab) / MathF.Max(1e-12f, ab.LengthSquared()), 0f, 1f);
        return Vector3.DistanceSquared(a + (ab * t), p);
    }

    /// <summary>線分が最初に入る埋まったセルと、そこまでの割合（<paramref name="limit"/> より手前だけ）。</summary>
    internal static (float At, (int X, int Y, int Z) Cell)? FirstFilled(VoxelGrid grid, Vector3 a, Vector3 b, float limit)
    {
        var walk = new CellWalk(grid, a, b);
        while (walk.Inside)
        {
            if (walk.Enter >= limit)
            {
                return null;
            }

            if (grid.At(walk.X, walk.Y, walk.Z) != 0)
            {
                return (walk.Enter, (walk.X, walk.Y, walk.Z));
            }

            walk.Advance();
        }

        return null;
    }

    /// <summary>線分が通るセルを、1 つも飛ばさず順にたどる（Amanatides–Woo）。割合は線分の 0..1。</summary>
    private struct CellWalk
    {
        private readonly int _nx;
        private readonly int _ny;
        private readonly int _nz;
        private readonly int _sx;
        private readonly int _sy;
        private readonly int _sz;
        private readonly float _dx;
        private readonly float _dy;
        private readonly float _dz;
        private readonly float _end;
        private float _tx;
        private float _ty;
        private float _tz;

        public CellWalk(VoxelGrid grid, Vector3 a, Vector3 b)
        {
            var half = grid.HalfExtents;
            var d = b - a;
            var (enter, leave) = (0f, 1f);
            Clip(a.X, d.X, half.X, ref enter, ref leave);
            Clip(a.Y, d.Y, half.Y, ref enter, ref leave);
            Clip(a.Z, d.Z, half.Z, ref enter, ref leave);
            (_nx, _ny, _nz) = grid.Dimensions;
            Enter = enter;
            _end = leave;
            Inside = enter < leave;
            var cell = grid.CellSize;
            var p = ((a + (d * enter)) + half) / cell;
            X = Math.Clamp((int)MathF.Floor(p.X), 0, _nx - 1);
            Y = Math.Clamp((int)MathF.Floor(p.Y), 0, _ny - 1);
            Z = Math.Clamp((int)MathF.Floor(p.Z), 0, _nz - 1);
            (_sx, _dx, _tx) = Axis(a.X + half.X, d.X, cell.X, X);
            (_sy, _dy, _ty) = Axis(a.Y + half.Y, d.Y, cell.Y, Y);
            (_sz, _dz, _tz) = Axis(a.Z + half.Z, d.Z, cell.Z, Z);
        }

        public int X { get; private set; }

        public int Y { get; private set; }

        public int Z { get; private set; }

        /// <summary>今のセルに入った割合。</summary>
        public float Enter { get; private set; }

        /// <summary>今のセルを出る割合。</summary>
        public readonly float Leave => MathF.Max(Enter, MathF.Min(_end, MathF.Min(_tx, MathF.Min(_ty, _tz))));

        public bool Inside { get; private set; }

        public void Advance()
        {
            Enter = Leave;
            if (Enter >= _end)
            {
                Inside = false;
                return;
            }

            if (_tx <= _ty && _tx <= _tz)
            {
                X += _sx;
                _tx += _dx;
                Inside = X >= 0 && X < _nx;
            }
            else if (_ty <= _tz)
            {
                Y += _sy;
                _ty += _dy;
                Inside = Y >= 0 && Y < _ny;
            }
            else
            {
                Z += _sz;
                _tz += _dz;
                Inside = Z >= 0 && Z < _nz;
            }
        }

        private static void Clip(float a, float d, float half, ref float enter, ref float leave)
        {
            if (MathF.Abs(d) < 1e-12f)
            {
                if (MathF.Abs(a) > half)
                {
                    leave = -1f;
                }

                return;
            }

            var (t0, t1) = ((-half - a) / d, (half - a) / d);
            enter = MathF.Max(enter, MathF.Min(t0, t1));
            leave = MathF.Min(leave, MathF.Max(t0, t1));
        }

        private static (int Step, float Delta, float Next) Axis(float a, float d, float cell, int index)
        {
            if (MathF.Abs(d) < 1e-12f)
            {
                return (0, float.PositiveInfinity, float.PositiveInfinity);
            }

            var step = d > 0f ? 1 : -1;
            var edge = (index + (d > 0f ? 1 : 0)) * cell;
            return (step, cell / MathF.Abs(d), (edge - a) / d);
        }
    }

    // ── 物の中を進む

    /// <summary>
    /// 埋まったセル <paramref name="cell"/> から物の中を進む。セルごとに、止める力で速さを失い、先端の圧力で潰れ、通った後の穴の太さだけセルが傷む。隙間へ出たら抜けた、
    /// 遅くなり切ったら止まった。中を進む間、相手の姿勢は歩の途中のまま動かさない（0.2 ms ほど）。かかった時間 [s] を返す。
    /// </summary>
    private float Penetrate(Bullet bullet, BulletTarget target, (int X, int Y, int Z) cell, float elapsed)
    {
        var grid = target.Body.Grid;
        var pose = target.Before with
        {
            Position = Vector3.Lerp(target.Before.Position, target.Now.Position, elapsed),
            Orientation = Quaternion.Normalize(Quaternion.Lerp(target.Before.Orientation, target.Now.Orientation, elapsed)),
        };
        var inverse = Quaternion.Conjugate(pose.Orientation);
        var entry = bullet.Position;
        var live = target.Now;
        var bodyVelocity = live.LinearVelocity + Vector3.Cross(live.AngularVelocity, entry - live.Position);
        var relative = bullet.Velocity - bodyVelocity;
        var speed = relative.Length();
        var wound = WoundOf(target);
        var face = grid.At(cell.X, cell.Y, cell.Z);
        var normal = Vector3.Transform(SurfaceNormal(grid, cell, Vector3.Transform(relative, inverse)), pose.Orientation);
        var into = -Vector3.Dot(relative, normal);
        if (speed < Ballistics.RestSpeed || into <= 0f)
        {
            // 相手の方が速く離れて行く・触れているだけ: 弾はそこで落ちる。
            bullet.Stopped = speed < Ballistics.RestSpeed;
            bullet.Position = entry + (normal * grid.CellSize.X);
            return 0f;
        }

        if (Ballistics.Ricochets(bullet.Spec, bullet.Area, into, grid.Palette[face].MechanicsOrDefault))
        {
            var bounced = Ballistics.Bounce(relative, normal);
            Give(wound, bullet, bullet.Spec.Mass * (relative - bounced), entry, speed, relative / speed, face);
            bullet.Velocity = bounced + bodyVelocity;
            bullet.Position = entry + (normal * (0.5f * grid.CellSize.X));
            NoteBullet(new BulletHit(entry, normal, relative / speed, speed, face, BulletOutcome.Ricochet, target.Victim, target.Part?.Kind, bullet.Shooter));
            return 0f;
        }

        var direction = relative / speed;
        var local = Vector3.Transform(entry - pose.Position, inverse) - target.Body.GridCenterLocal;
        var along = Vector3.Transform(direction, inverse);
        var length = 2f * grid.HalfExtents.Length() + 0.01f;
        var walk = new CellWalk(grid, local, local + (along * length));
        var (inside, time, entrySpeed) = (0f, 0f, speed);
        var last = 0; // 直前のセルの血の通り道（0 = 通り道でない）
        var owed = 0.5f; // 半端の体積（四捨五入: 片寄らない）
        while (walk.Inside && speed > 0f)
        {
            var material = grid.At(walk.X, walk.Y, walk.Z);
            var span = (walk.Leave - walk.Enter) * length;
            if (material == 0)
            {
                if (span > 1e-5f)
                {
                    break; // 隙間へ出た
                }

                walk.Advance();
                continue;
            }

            var mechanics = grid.Palette[material].MechanicsOrDefault;
            var solidity = Math.Clamp(grid.HealthAt(grid.Index(walk.X, walk.Y, walk.Z)) / MathF.Max(1e-6f, grid.Palette[material].Toughness), 0f, 1f);
            var (after, travelled) = Ballistics.Through(bullet.Spec, bullet.Area, speed, mechanics, span, solidity);
            Bore(grid, wound.Removed, local + (along * (walk.Enter * length)), along, travelled, Ballistics.HoleArea(bullet.Spec, bullet.Area, 0.5f * (speed + after), grid.Palette[material]), ref owed);
            wound.Deposits.Add((entry + (direction * (inside + (0.5f * travelled))), 0.5f * bullet.Spec.Mass * ((speed * speed) - (after * after))));
            var pathway = target.Victim is { } bled && target.Part is { } struck ? bled.PathwayOf(struck, material, grid.Index(walk.X, walk.Y, walk.Z)) : 0;
            if (pathway != 0)
            {
                var hole = Ballistics.HoleArea(bullet.Spec, bullet.Area, 0.5f * (speed + after), grid.Palette[material]);
                var walls = pathway == last ? 0 : after > 0f ? 2 : 1; // 入る壁と、抜ける壁
                wound.Vessels.Add((material, grid.Index(walk.X, walk.Y, walk.Z), hole * walls, 0.5f * bullet.Spec.Mass * ((speed * speed) - (after * after)) / Ballistics.CavityPressure));
            }

            last = pathway;
            bullet.Area = Ballistics.Upset(bullet.Spec, bullet.Area, speed, mechanics, travelled);
            time += travelled / MathF.Max(1f, 0.5f * (speed + after));
            inside += travelled;
            speed = after;
            walk.Advance();
        }

        var leave = (walk.Inside ? walk.Enter : MathF.Min(1f, walk.Enter)) * length;
        var exit = entry + (direction * (speed > 0f ? leave + ContactSkin : inside));
        Give(wound, bullet, direction * (bullet.Spec.Mass * (entrySpeed - speed)), entry + (direction * (0.5f * inside)), entrySpeed, direction, face);
        bullet.Velocity = (direction * speed) + bodyVelocity;
        bullet.Position = exit;
        bullet.Stopped = speed <= 0f;
        NoteBullet(new BulletHit(entry, normal, direction, entrySpeed, face, speed > 0f ? BulletOutcome.Through : BulletOutcome.Stopped, target.Victim, target.Part?.Kind, bullet.Shooter,
            exit, speed, inside));
        return time;
    }

    private static readonly (float X, float Y)[] BoreRing = SunflowerDisc(48);

    /// <summary>円板を等しい面積で覆う点の並び（ひまわりの種の並び）。</summary>
    private static (float X, float Y)[] SunflowerDisc(int count)
    {
        var points = new (float, float)[count];
        for (var i = 0; i < count; i++)
        {
            var radius = MathF.Sqrt((i + 0.5f) / count);
            var (sin, cos) = MathF.SinCos(i * 2.3999632f);
            points[i] = (radius * cos, radius * sin);
        }

        return points;
    }

    /// <summary>
    /// 弾の通った長さ <paramref name="length"/>・断面 <paramref name="area"/> の体積ぶんのセルを、弾の芯に近い順に取り去る。体のセル（14 mm）は弾の穴（9 mm）より太いので、
    /// セル 1 個に満たない体積は <paramref name="owed"/> に持ち越し、1 個分たまった所のセルを消す（道のりに沿って、穴の体積だけセルが抜ける。薄く広く傷めるのでは、
    /// 臓器・動脈に穴が開かない）。
    /// </summary>
    private static void Bore(VoxelGrid grid, List<RemovedVoxel> removed, Vector3 from, Vector3 along, float length, float area, ref float owed)
    {
        owed += area * length / grid.CellVolume;
        if (owed < 1f)
        {
            return;
        }

        var radius = MathF.Sqrt(area / MathF.PI);
        var side = Vector3.Normalize(Vector3.Cross(along, MathF.Abs(along.X) < 0.8f ? Vector3.UnitX : Vector3.UnitY));
        var other = Vector3.Cross(along, side);
        var middle = from + (along * (0.5f * length));
        foreach (var (x, y) in BoreRing)
        {
            if (owed < 1f)
            {
                return;
            }

            var at = grid.FilledCellAt(middle + (side * (radius * x)) + (other * (radius * y)));
            if (at >= 0)
            {
                grid.Wear(at, 1f, removed);
                owed -= 1f;
            }
        }

        owed = MathF.Min(owed, 1f); // 削る物が残っていない所の分は持ち越さない
    }

    /// <summary>
    /// 当たった面の外向きの法線（格子のローカル）: まわり 2 セルの、空いている向きの平均。平均が決まらない所は、弾の来た向きを向くセルの面。
    /// </summary>
    private static Vector3 SurfaceNormal(VoxelGrid grid, (int X, int Y, int Z) cell, Vector3 travel)
    {
        const int reach = 2;
        var (nx, ny, nz) = grid.Dimensions;
        var open = Vector3.Zero;
        for (var z = -reach; z <= reach; z++)
        {
            for (var y = -reach; y <= reach; y++)
            {
                for (var x = -reach; x <= reach; x++)
                {
                    var (ax, ay, az) = (cell.X + x, cell.Y + y, cell.Z + z);
                    var empty = ax < 0 || ay < 0 || az < 0 || ax >= nx || ay >= ny || az >= nz || grid.At(ax, ay, az) == 0;
                    if (empty)
                    {
                        open += new Vector3(x, y, z) * grid.CellSize;
                    }
                }
            }
        }

        var back = -Vector3.Normalize(travel);
        if (open.LengthSquared() > 1e-10f && Vector3.Dot(Vector3.Normalize(open), back) > 0f)
        {
            return Vector3.Normalize(open);
        }

        var a = Vector3.Abs(back);
        return a.X >= a.Y && a.X >= a.Z ? new Vector3(MathF.Sign(back.X), 0f, 0f) : a.Y >= a.Z ? new Vector3(0f, MathF.Sign(back.Y), 0f) : new Vector3(0f, 0f, MathF.Sign(back.Z));
    }

    // ── 後始末

    private BulletWound WoundOf(in BulletTarget target)
    {
        foreach (var wound in _bulletWounds)
        {
            if (ReferenceEquals(wound.Target.Body, target.Body))
            {
                return wound;
            }
        }

        var fresh = new BulletWound(target);
        _bulletWounds.Add(fresh);
        return fresh;
    }

    /// <summary>弾が失った運動量を、相手の剛体の当たった点へ渡す。</summary>
    private void Give(BulletWound wound, Bullet bullet, Vector3 impulse, Vector3 point, float speed, Vector3 direction, byte face)
    {
        var id = wound.Target.Body.BodyId;
        var s = _world.GetState(id);
        _world.ApplyLinearImpulse(id, impulse);
        _world.ApplyAngularImpulse(id, Vector3.Cross(point - s.Position, impulse));
        wound.Impulse += impulse;
        wound.Moment += Vector3.Cross(point - s.Position, impulse);
        wound.Shooter = bullet.Shooter;
        wound.Count++;
        if (speed > wound.Speed)
        {
            (wound.Speed, wound.Point, wound.Direction, wound.Face) = (speed, point, direction, face);
        }
    }

    /// <summary>1 歩の弾がこの剛体に残した傷の後始末: 質量・頭のねじれ・得点・骨の断ち・臓器の死・破片。刃・拳と同じ道を通る。</summary>
    private void Settle(BulletWound wound)
    {
        var target = wound.Target;
        var energy = wound.Energy;
        var torn = target.Victim is not null && energy > 0f ? Burst(wound) : 0f;
        if (wound.Removed.Count > 0)
        {
            target.Body.UpdateMass();
        }

        if (target.Victim is { } victim && target.Part is { } part)
        {
            var twist = part.Kind == BodyPartKind.Head && part.FragmentOf is null
                ? new HeadBlow(wound.Moment, wound.Impulse, wound.Point, wound.Speed)
                : default;
            if (!twist.IsZero && MayStrike(victim))
            {
                victim.TwistHead(twist);
            }

            if (part.FragmentOf is null && !RoundOver && !Holding && MayStrike(victim) && Fighters.Contains(victim))
            {
                var momentum = wound.Impulse.Length();
                var (kind, normalized, arm) = victim.Locate(part.Body.BodyId, wound.Point);
                var zone = HitZones.Classify(kind, normalized, arm.LocalSide());
                // 1 歩に同じ人へ入った弾は、部位をまたいでも 1 つの打撃（分けて数えると、散弾が部位の数だけ得をする）。点は残したエネルギーの割合で部位へ分ける。
                var whole = _bulletWounds.Where(w => w.Target.Victim == victim).Sum(w => w.Energy);
                var damage = whole > 0f ? PunchMechanics.DamageOfEnergy(whole) * (energy / whole) * ZoneDamage.Multiplier(zone) : 0f;
                victim.Condition.ApplyHit(zone, damage);
                if (wound.Shooter is { } shooter && shooter != victim)
                {
                    NoteHit(shooter, victim, zone, damage);
                    NoteCut(shooter, victim);
                    WeaponHits.Add(new WeaponHitEvent(shooter, victim, part.Kind, zone, wound.Point, wound.Removed.Count, wound.Speed, momentum, twist.IsZero ? 0f : victim.LastHeadTwist, damage,
                        BoxerAnatomy.GunSteel, Swing: wound.Direction * MathF.Min(wound.Speed, 30f)));
                }
            }

            // 弾が組織を押しのけた衝撃は、拳・落下と同じ式で臓器を打つ（1 歩に入った散弾の粒は 1 つの衝撃）。裂けた分は穴の太さ（Ballistics.HoleArea）で
            // もう削っているので、破裂へは数えない。
            if (part.FragmentOf is null && wound.Deposits.Count > 0)
            {
                var kept = energy > 0f ? 1f - (torn / energy) : 0f; // 千切るのに使った分は、もう衝撃にならない
                victim.BruiseOrgans([.. wound.Deposits.Select(d => (d.Point, d.Energy * kept))], rupturePerExcess: 0f);
            }

            if (part.FragmentOf is null)
            {
                foreach (var (material, cell, hole, stretched) in wound.Vessels)
                {
                    victim.Puncture(part, material, cell, hole, stretched);
                }
            }

            if (wound.Removed.Count > 0 && victim.Voxels is { } voxels)
            {
                if (part.FragmentOf is null && voxels.BreakIfSevered(part.Body.BodyId) is { } broken)
                {
                    BreakBone(victim, broken, Math.Clamp(wound.Removed.Count / 40f, 0.3f, 1f), "bullet");
                }

                if (!victim.IsDead && voxels.DeathCause() is { } cause)
                {
                    victim.Die(cause);
                }
            }
        }

        if (wound.Removed.Count == 0)
        {
            return;
        }

        var strength = Math.Clamp(wound.Removed.Count / 40f, 0.15f, 1f);
        _chips.Clear();
        _chunks.Clear();
        Eject(target.Body, wound, energy, strength);
        SpawnDebris(_chips, wound.Point, wound.Direction, strength, attacker: null, recoil: Vector3.Zero, from: target.Body);
        SpawnChunks(_chunks, Vector3.Zero, target.Body, WetHeat);
        var (_, copper) = DebrisLook(target.Body);
        foreach (var chunk in _chunks)
        {
            var wet = chunk.Cells.Count(c => target.Body.Grid.Palette[c.Material].Tissue is VoxelTissue.Flesh or VoxelTissue.Organ);
            if (wet > 0)
            {
                _blood.Splash(chunk.Position, chunk.Velocity * 1.4f, wet * target.Body.Grid.CellVolume * BloodPerFleshVolume, copper);
            }
        }

        var grains = new ShatterGrain[wound.Removed.Count];
        for (var i = 0; i < grains.Length; i++)
        {
            grains[i] = new ShatterGrain(wound.Removed[i].Material, MathF.Min(0.2f, i * 0.0025f));
        }

        _recentShatters.Add(new ShatterEvent(wound.Point, grains, false));
    }

    /// <summary>
    /// 千切れた組織の飛び方: 残したエネルギーの一部（<see cref="EjectaShare"/>）を勢いにして、入口の側は後ろへ、残りは弾の進む向きへ噴き出す。
    /// 速さは √(2E/m) なので、軽い傷の欠片は速く少なく、大きな傷は塊が大量に飛ぶ。
    /// </summary>
    private void Eject(VoxelBody body, BulletWound wound, float energy, float strength)
    {
        var mass = 0f;
        var palette = body.Grid.Palette;
        foreach (var cell in wound.Removed)
        {
            mass += palette[cell.Material].MechanicsOrDefault.Density * body.Grid.CellVolume;
        }

        var density = energy / (wound.Removed.Count * body.Grid.CellVolume);
        var slow = _tuning.ChipSpeed * (0.6f + strength);
        var pace = Math.Clamp(MathF.Sqrt(2f * EjectaShare * energy / MathF.Max(1e-3f, mass)), slow, EjectaMost * strength + slow);
        var along = Vector3.Transform(wound.Direction, Quaternion.Conjugate(_world.GetState(body.BodyId).Orientation));
        var (near, far) = (float.MaxValue, float.MinValue);
        foreach (var cell in wound.Removed)
        {
            var d = Vector3.Dot(cell.LocalCenter, along);
            (near, far) = (MathF.Min(near, d), MathF.Max(far, d));
        }

        var entry = near + (EntryShare * (far - near));
        AddChips(body, [.. wound.Removed.Where(c => Vector3.Dot(c.LocalCenter, along) <= entry)], -wound.Direction, Vector3.Zero, 0.5f * pace, density);
        AddChips(body, [.. wound.Removed.Where(c => Vector3.Dot(c.LocalCenter, along) > entry)], wound.Direction, wound.Direction, pace, density);
    }

    /// <summary>
    /// 塊 <paramref name="groups"/> を、エネルギーの密度 <paramref name="density"/> で決まる大きさの破片（<see cref="Ballistics.PieceSize"/>）へ割る: 塊の中に等間隔に選んだ種のうち、
    /// いちばん近い種の破片になる。セル 1 個より小さくは割らない。
    /// </summary>
    private static List<List<int>> Shattered(VoxelGrid grid, IReadOnlyList<RemovedVoxel> removed, List<List<int>> groups, float density)
    {
        var pieces = new List<List<int>>();
        foreach (var group in groups)
        {
            var size = Ballistics.PieceSize(grid.Palette[removed[group[0]].Material], density);
            var count = Math.Clamp((int)MathF.Round(group.Count * grid.CellVolume / (size * size * size)), 1, group.Count);
            var first = pieces.Count;
            for (var p = 0; p < count; p++)
            {
                pieces.Add([]);
            }

            foreach (var i in group)
            {
                var (best, least) = (0, float.MaxValue);
                for (var p = 0; p < count; p++)
                {
                    var d = Vector3.DistanceSquared(removed[i].LocalCenter, removed[group[(int)((long)p * group.Count / count)]].LocalCenter);
                    (best, least) = d < least ? (p, d) : (best, least);
                }

                pieces[first + best].Add(i);
            }
        }

        pieces.RemoveAll(p => p.Count == 0);
        return pieces;
    }

    /// <summary>弾で千切れた塊の断面が光っている時間 [s]（濡れた組織なので、打撃の欠片より早く元の色へ戻る）。</summary>
    private const float WetHeat = 0.06f;

    /// <summary>残したエネルギーのうち、飛び散る組織の勢いになる割合（見た目だけ）。</summary>
    private const float EjectaShare = 0.03f;

    /// <summary>飛び散る組織の速さの上限 [m/s]（大きな傷のとき。これより速いと目に見えない）。</summary>
    private const float EjectaMost = 9f;

    /// <summary>傷の深さのうち、入口の側へ跳ね返る所の割合。</summary>
    private const float EntryShare = 0.12f;

    private void NoteBullet(BulletHit hit)
    {
        _bulletHits.Add(hit);
        ImpactPuff(hit);
    }

    /// <summary>着弾の見た目: 金属は火花、石・木は砂ぼこり、床と壁には跡が残る（描くだけ）。</summary>
    private void ImpactPuff(BulletHit hit)
    {
        if (BoxerAnatomy.IsMetal(hit.Material))
        {
            MetalSparks(hit.Point, hit.Normal, Vector3.Reflect(hit.Direction, hit.Normal), 9f);
            AddPlasmaFlash(hit.Point, 0.7f, MuzzleFlashColor);
        }

        if (hit.Victim is not null)
        {
            return;
        }

        var dust = BoxerAnatomy.Palette[hit.Material].Color;
        for (var k = 0; k < 10; k++)
        {
            var dir = Vector3.Normalize((hit.Normal * 1.2f) + new Vector3(Jitter(), Jitter(), Jitter()) + new Vector3(1e-4f));
            _debris.Spawn(hit.Point + (hit.Normal * 0.01f), dir * (1f + (3f * MathF.Abs(Jitter()))), Quaternion.Identity, new Vector3(0.004f + (0.005f * MathF.Abs(Jitter()))),
                new Vector3(Jitter(), Jitter(), Jitter()) * 20f, dust, life: 1.2f, tag: VoxelBreakSound.DustTag, trail: 0f);
        }
    }
}

/// <summary>弾がどうなったか。</summary>
public enum BulletOutcome
{
    /// <summary>中で止まった。</summary>
    Stopped,

    /// <summary>抜けた。</summary>
    Through,

    /// <summary>跳ねた。</summary>
    Ricochet,
}

/// <summary>
/// 弾が物に当たった 1 回: 所・面の外向き・弾の向き・当たった速さ [m/s]・面の材質・どうなったか・当たった人と部位（物なら null）・撃った人・抜けた所（止まった所）・
/// 抜けた速さ・中を進んだ長さ [m]。
/// </summary>
public readonly record struct BulletHit(Vector3 Point, Vector3 Normal, Vector3 Direction, float Speed, byte Material, BulletOutcome Outcome, Fighter? Victim, BodyPartKind? Part, Fighter? Shooter,
    Vector3 Exit = default, float ExitSpeed = 0f, float Depth = 0f);
