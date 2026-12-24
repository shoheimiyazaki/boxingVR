using System.Numerics;
using Aigis.Render.Voxels;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>
/// 銃（docs/FIREARMS.md）: 仕掛け（引き金・薬室・弾倉・手で引く部品）、撃った銃への反動、銃床を受ける肩。弾の飛びと当たりは <c>BoxingGame.Bullets.cs</c>。
/// 銃の無い試合では何も足さず、何も変えない。
/// </summary>
public sealed partial class BoxingGame
{
    private readonly Dictionary<Fighter, FirearmCommand> _firearmCommands = [];
    private readonly List<ShotEvent> _shots = [];
    private readonly List<FirearmEvent> _firearmEvents = [];

    /// <summary>直近の歩で撃った銃。</summary>
    public IReadOnlyList<ShotEvent> Shots => _shots;

    /// <summary>直近の歩に銃の仕掛けで起きたこと（弾倉を抜いた・差した・引いた・戻した…）。</summary>
    public IReadOnlyList<FirearmEvent> FirearmEvents => _firearmEvents;

    /// <summary>試合に銃があるか。</summary>
    private bool HasFirearms
    {
        get
        {
            for (var i = 0; i < _weapons.Count; i++)
            {
                if (_weapons[i].Firearm is not null)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>手で引いた部品が、手を離れてバネで前へ戻るのにかかる時間 [s]。</summary>
    private const float SpringShutSeconds = 0.05f;

    /// <summary>先台を手で引ける速さ: 端から端までにかかる最短の時間 [s]（人が速く引いて 0.1 s 前後）。</summary>
    private const float PumpStrokeSeconds = 0.1f;

    /// <summary>先台が動き始めたとみるずれ（動く長さに対する割合）。</summary>
    private const float PumpSlack = 0.03f;

    /// <summary>回転弾倉・中折れが、開き切る・閉じ切るまでの時間 [s]。</summary>
    private const float HingeSeconds = 0.35f;

    // ── 銃床を受ける肩（押すだけのバネ）: 三角筋と胸の筋肉の厚い所 1.5〜2 cm が、反動の力 300 N ほどで沈む固さ。
    // 2026-12-23: 肩甲骨ごと 3〜5 cm 押し込まれる分を入れて 18000 → 8000 N/m（反動が見えない、というユーザーの指摘）。
    private const float ShoulderStiffness = 8000f;
    private const float ShoulderDamping = 170f;

    /// <summary>肩のくぼみの半径 [m]: 銃床の端がこれより横へ外れていれば、受けない。</summary>
    private const float ShoulderPocket = 0.11f;

    /// <summary>腰の弾入れの所（添える手の側の腰の前、骨盤のローカルでなく体の向きの枠）。</summary>
    public static Vector3 PouchOf(Fighter fighter, Hand hand)
    {
        ArgumentNullException.ThrowIfNull(fighter);
        return fighter.PelvisPosition + fighter.Frame.Rotate(new Vector3(hand.LocalSide() * 0.15f, 0.08f, 0.13f));
    }

    /// <summary>選手の銃の指令を覚える（指令を体へ渡す所が毎歩呼ぶ。撃つのは物理の歩の後の銃の姿勢から）。</summary>
    private void NoteFirearmCommand(Fighter fighter, FirearmCommand? command)
    {
        if (command is { } c)
        {
            _firearmCommands[fighter] = c;
        }
        else if (_firearmCommands.Count > 0)
        {
            _firearmCommands.Remove(fighter);
        }
    }

    private void ResolveFirearms(float dt)
    {
        StepFirearmLook(dt);
        if (_bullets.Count > 0)
        {
            FlyBullets(dt);
        }

        for (var i = 0; i < _weapons.Count; i++)
        {
            if (_weapons[i] is { Firearm: { } firearm } weapon)
            {
                StepFirearm(weapon, firearm, dt);
            }
        }
    }

    private void StepFirearm(Weapon weapon, Firearm firearm, float dt)
    {
        var spec = firearm.Spec;
        var holder = HolderOf(weapon);
        var command = holder is not null && _firearmCommands.TryGetValue(holder, out var c) && !holder.IsDead && !Holding ? c : default;
        if (firearm.Cycle(dt))
        {
            EjectCase(weapon, firearm);
        }

        if (spec.Feed == FeedKind.Chambers && firearm.Swing(dt / HingeSeconds))
        {
            for (var k = 0; k < spec.Capacity; k++)
            {
                EjectCase(weapon, firearm);
            }
        }

        weapon.HeldMagazineAt = null;
        if (holder is null)
        {
            firearm.TriggerHeld = false;
            firearm.Drop(); // 手の中の弾倉は、銃でなく手に付いていた
            firearm.HandleHeld = false;
            ReleasePart(weapon, firearm, dt);
            return;
        }

        var main = HandOf(weapon);
        BraceStock(weapon, spec, holder, main, dt);
        WorkByHand(weapon, firearm, holder, main == Hand.Left ? Hand.Right : Hand.Left, command, dt);

        var pulled = command.Trigger >= 0.5f && AtGrip(holder, main, spec); // 先台だけを持った手の指は、引き金に届かない
        if (pulled && (spec.Automatic || !firearm.TriggerHeld))
        {
            if (firearm.Ready && firearm.BarrelIntact(weapon.Body.Grid))
            {
                Discharge(weapon, firearm, holder);
            }
            else if (!firearm.TriggerHeld)
            {
                Note(weapon, FirearmEventKind.DryFire, spec.Grip);
            }
        }

        firearm.TriggerHeld = pulled;
    }

    /// <summary>手 <paramref name="hand"/> が、引き金のある握り（添える点でなく）を持っているか。</summary>
    private static bool AtGrip(Fighter holder, Hand hand, FirearmSpec spec) =>
        holder.WieldedGrip(hand) is { } held && Vector3.Distance(held, spec.Grip) < Vector3.Distance(held, spec.Support);

    /// <summary>
    /// 先台だけを持った手 <paramref name="fore"/> に、もう一方の手 <paramref name="hand"/> が握りを持ちに行く: 引き金の手を替え、前の手は添える手に戻る。
    /// </summary>
    private void TakeGrip(Fighter self, Hand hand, Hand fore, Weapon weapon, FirearmSpec spec, Vector3 supportAt)
    {
        RetireWorn(self, hand);
        self.Unwield(fore);
        self.Grasp(hand, weapon.Body.BodyId, spec.Grip, Weapon.CanTwoHand(weapon.Kind), Weapon.SlideSpanOf(weapon.Kind), Weapon.HeldFromAbove(weapon.Kind), Weapon.HandleObliqueOf(weapon.Kind));
        self.Support(fore, hand, supportAt, spec.SupportTurn);
        _wielders[weapon] = self;
        _wieldHand[weapon] = hand;
        SyncGripHands(self);
    }

    /// <summary>
    /// 撃つ: 銃口の点から、銃の今の向きへ粒を放ち、出て行った運動量（粒とガス）と等しく逆向きの力積を、銃口の点で銃に渡す。腕・手首・肩が受けるのは物理。
    /// 散らばりは試合の種・銃・何発目かから引く（同じ種なら同じ弾）。
    /// </summary>
    internal void Discharge(Weapon weapon, Firearm firearm, Fighter? shooter)
    {
        var spec = firearm.Spec;
        var s = _world.GetState(weapon.Body.BodyId);
        var toWorld = weapon.Body.GridToWorld(s);
        var muzzle = Vector3.Transform(spec.MuzzleFor(firearm.Rounds), toWorld);
        var forward = Vector3.Normalize(Vector3.TransformNormal(FirearmSpec.Forward, toWorld));
        var up = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitX, toWorld));
        var right = Vector3.Cross(forward, up);
        var carried = s.LinearVelocity + Vector3.Cross(s.AngularVelocity, muzzle - s.Position);
        var random = new Random(HashCode(_seed, _round, _weapons.IndexOf(weapon), firearm.Shots));
        var momentum = forward * (spec.GasImpulse * (1f - spec.Brake));
        for (var p = 0; p < spec.Pellets; p++)
        {
            var direction = Vector3.Normalize(forward + (right * (spec.Spread * Gaussian(random))) + (up * (spec.Spread * Gaussian(random))));
            var velocity = (direction * spec.MuzzleSpeed) + carried;
            momentum += spec.Projectile.Mass * (velocity - carried);
            _bullets.Add(new Bullet(spec.Projectile, muzzle, velocity, weapon, shooter));
        }

        _world.ApplyLinearImpulse(weapon.Body.BodyId, -momentum);
        _world.ApplyAngularImpulse(weapon.Body.BodyId, Vector3.Cross(muzzle - s.Position, -momentum));
        shooter?.PushedBy(-momentum);
        firearm.Shots++;
        firearm.Chambered = false;
        firearm.Spent = true;
        firearm.Cycling = spec.SelfLoading ? spec.CycleSeconds : 0f;
        _shots.Add(new ShotEvent(weapon, shooter, muzzle, forward, spec.Pellets * spec.Projectile.Mass * spec.MuzzleSpeed * spec.MuzzleSpeed * 0.5f));
        MuzzleBlast(spec, muzzle, forward, carried);

        // 決まった混ぜ方（実行ごとに変わる System.HashCode は使わない）。
        static int HashCode(int a, int b, int c, int d) => unchecked((((((a * 397) ^ b) * 397) ^ c) * 16777619) ^ (d * 7919));
        static float Gaussian(Random r) => MathF.Sqrt(-2f * MathF.Log(1f - r.NextSingle())) * MathF.Cos(2f * MathF.PI * r.NextSingle());
    }

    /// <summary>
    /// 肩当て: 銃床の端が肩のくぼみの面より体の側へ入った分だけ、胸が銃を前へ押し返す（押すだけのバネと減衰。胸へは等しく逆向き）。銃床を肩から外していれば何も起きない。
    /// </summary>
    private void BraceStock(Weapon weapon, FirearmSpec spec, Fighter holder, Hand main, float dt)
    {
        if (spec.Butt is not { } butt || holder.ArmSevered(main))
        {
            return;
        }

        var gun = _world.GetState(weapon.Body.BodyId);
        var chest = _world.GetState(holder.Parts.Chest);
        var end = gun.Position + Vector3.Transform(butt, gun.Orientation);
        var forward = Vector3.Transform(FirearmSpec.Forward, gun.Orientation);
        var pocket = holder.ShoulderPosition(main) + holder.Frame.Rotate(FirearmSpec.ShoulderPocketLocal(main));
        var offset = end - pocket;
        var depth = -Vector3.Dot(offset, forward);
        var aside = (offset + (forward * depth)).Length();
        if (depth <= 0f || depth > 0.12f || aside > ShoulderPocket || Vector3.Dot(forward, holder.Frame.Forward) < 0.3f)
        {
            return;
        }

        var closing = -Vector3.Dot(gun.LinearVelocity + Vector3.Cross(gun.AngularVelocity, end - gun.Position)
            - chest.LinearVelocity - Vector3.Cross(chest.AngularVelocity, end - chest.Position), forward);
        var push = (ShoulderStiffness * depth) + (ShoulderDamping * closing);
        if (push <= 0f)
        {
            return;
        }

        var impulse = forward * (push * dt);
        _world.ApplyLinearImpulse(weapon.Body.BodyId, impulse);
        _world.ApplyAngularImpulse(weapon.Body.BodyId, Vector3.Cross(end - gun.Position, impulse));
        _world.ApplyLinearImpulse(holder.Parts.Chest, -impulse);
        _world.ApplyAngularImpulse(holder.Parts.Chest, Vector3.Cross(end - chest.Position, -impulse));
    }

    // ── 空いた手の仕事（装填）。どれも手の実際の位置で起きる: 指令が指を閉じても、手が届いていなければ何も起きない。

    private void WorkByHand(Weapon weapon, Firearm firearm, Fighter holder, Hand off, in FirearmCommand command, float dt)
    {
        var spec = firearm.Spec;
        var pressed = command.Release && !firearm.ReleaseHeld;
        firearm.ReleaseHeld &= command.Release;
        if (spec.Feed == FeedKind.Chambers)
        {
            if (pressed && firearm.MagazineIn && firearm.Action <= 0.02f && firearm.Cycling <= 0f)
            {
                firearm.ReleaseHeld = true;
                DropMagazine(weapon, firearm);
            }
            else if (pressed && !firearm.MagazineIn && firearm.Action >= 0.98f)
            {
                firearm.ReleaseHeld = true;
                firearm.MagazineIn = true; // 閉じ始める（閉じ切ると次の弾が撃てる）
                Note(weapon, FirearmEventKind.MagazineIn, spec.LoadPort);
            }
        }
        else if (command.Release && firearm.MagazineIn && spec.Feed != FeedKind.Tube && firearm.Action is <= 0.02f or >= 0.98f)
        {
            DropMagazine(weapon, firearm);
        }

        if (holder.ArmSevered(off))
        {
            firearm.Drop();
            ReleasePart(weapon, firearm, dt);
            return;
        }

        var gun = _world.GetState(weapon.Body.BodyId);
        var fist = holder.GloveCenter(off);
        var fistLocal = Vector3.Transform(fist - gun.Position, Quaternion.Conjugate(gun.Orientation));
        var closed = command.Handle;
        var closing = closed && !firearm.HandleHeld;
        firearm.HandleHeld = closed;

        // 先台を引いて戻す銃: 添えた手が先台を握ったまま、先台ごと後ろ・前へ動く。
        if (!spec.SelfLoading && holder.SupportOf(HandOf(weapon)) == off)
        {
            var step = dt / PumpStrokeSeconds;
            var before = firearm.Action;
            MoveAction(weapon, firearm, firearm.Action + Math.Clamp(Math.Clamp(command.Pump, 0f, 1f) - firearm.Action, -step, step));
            if (before <= PumpSlack && firearm.Action > PumpSlack)
            {
                Note(weapon, FirearmEventKind.PumpBack, spec.Handle);
            }
            else if (before >= 1f - PumpSlack && firearm.Action < 1f - PumpSlack)
            {
                Note(weapon, FirearmEventKind.PumpForward, spec.Handle);
            }

            holder.SlideSupport(off, spec.Support + new Vector3(0f, firearm.Action * spec.Travel, 0f));
        }

        if (!closed)
        {
            firearm.Drop(); // 指を開けば落ちる
        }
        else if (closing && firearm.Carried == CarriedAmmo.None && !holder.Wields(off))
        {
            if (Vector3.Distance(fist, PouchOf(holder, off)) <= FirearmSpec.HandReachOfPouch)
            {
                // 弾倉は 1 つ、ばらの弾は、入る分だけ何発かまとめて握る。
                var room = spec.Capacity - firearm.Rounds;
                (firearm.Carried, firearm.InHand) = spec.Feed == FeedKind.Magazine ? (CarriedAmmo.Magazine, 1) : (CarriedAmmo.Round, Math.Clamp(room, 1, FirearmSpec.Handful));
                firearm.AtPort = false;
                Note(weapon, FirearmEventKind.Grab, spec.LoadPort);
            }
            else if (spec.HasBolt && Vector3.Distance(fistLocal, spec.Handle + new Vector3(0f, firearm.Action * spec.Travel, 0f)) <= FirearmSpec.HandReachOfPart)
            {
                firearm.Pulling = true;
                firearm.PullFrom = fistLocal.Y - (firearm.Action * spec.Travel);
            }
        }

        // 1 発入れたら、次の弾を指先へ送るために、手はいったん口から離れる。
        var toPort = Vector3.Distance(fistLocal, spec.LoadPort);
        firearm.AtPort &= toPort <= FirearmSpec.HandReachOfPart + FirearmSpec.HandClearOfPart;
        if (firearm.Carried != CarriedAmmo.None && !firearm.AtPort && toPort <= FirearmSpec.HandReachOfPart)
        {
            Load(weapon, firearm);
        }

        if (firearm.Pulling && closed)
        {
            MoveAction(weapon, firearm, (fistLocal.Y - firearm.PullFrom) / spec.Travel);
        }
        else
        {
            ReleasePart(weapon, firearm, dt);
        }

        if (firearm.Carried != CarriedAmmo.None)
        {
            // 手の中の弾倉: 銃と同じ向きで、入れる口のすぐ外にある手の所に描く（描くだけ）。
            weapon.HeldMagazineAt = Matrix4x4.CreateTranslation(fistLocal - firearm.RoundCenter) * weapon.Body.GridToWorld(gun);
        }
    }

    /// <summary>
    /// 銃を扱う持ち主の空いた手と、その銃の組か: 開いた部品を押す・弾を入れる手が、握っている拳と同じく、自分の銃の鋼を打って欠かない。
    /// </summary>
    private bool WorksOwnGun(Weapon a, Weapon b)
    {
        var (gun, hand) = a.Firearm is not null ? (a, b) : (b, a);
        return gun.Firearm is not null && Weapon.IsWorn(hand.Kind) && HolderOf(gun) is { } holder && OwnerOf(hand) == holder;
    }

    /// <summary>込める: 弾倉は口が空いていれば差さって満ち、筒と開いた薬室には 1 発ずつ入る（手の中の弾が 1 発減る）。</summary>
    private void Load(Weapon weapon, Firearm firearm)
    {
        var spec = firearm.Spec;
        if (firearm.Carried == CarriedAmmo.Magazine && !firearm.MagazineIn)
        {
            firearm.MagazineIn = true;
            firearm.Rounds = spec.Capacity;
            firearm.Drop();
            Note(weapon, FirearmEventKind.MagazineIn, spec.LoadPort);
        }
        else if (firearm.Carried == CarriedAmmo.Round && firearm.Rounds < spec.Capacity && (spec.Feed == FeedKind.Tube || (!firearm.MagazineIn && firearm.Action >= 0.95f)))
        {
            firearm.Rounds++;
            firearm.AtPort = true;
            firearm.InHand--;
            firearm.Carried = firearm.InHand > 0 ? CarriedAmmo.Round : CarriedAmmo.None;
            Note(weapon, FirearmEventKind.RoundIn, spec.LoadPort);
        }
    }

    /// <summary>つかんでいた手が離れた部品は、バネで前へ戻る（先台は手で動かす物なので、そのまま残る）。</summary>
    private void ReleasePart(Weapon weapon, Firearm firearm, float dt)
    {
        if (firearm.Pulling)
        {
            firearm.Pulling = false;
            firearm.LockedOpen = firearm.MagazineIn && firearm.Rounds == 0 && firearm.Opened && firearm.Spec.HoldsOpen; // 空の弾倉は、部品を後ろで止める
        }

        if (firearm.Spec.HasBolt && firearm.Cycling <= 0f && !firearm.LockedOpen && firearm.Action > 0f)
        {
            MoveAction(weapon, firearm, firearm.Action - (dt / SpringShutSeconds));
        }
    }

    /// <summary>手かバネで動く部品を <paramref name="to"/> へ: 後ろいっぱいで薬室の物が出て、前まで戻ると次の弾が入る。</summary>
    private void MoveAction(Weapon weapon, Firearm firearm, float to)
    {
        if (firearm.Cycling > 0f)
        {
            return;
        }

        firearm.Action = Math.Clamp(to, 0f, 1f);
        if (firearm.Action >= 0.95f && !firearm.Opened)
        {
            firearm.Opened = true;
            Note(weapon, FirearmEventKind.ActionBack, firearm.Spec.Handle);
            if (firearm.Spent || firearm.Chambered)
            {
                firearm.Spent = false;
                firearm.Chambered = false;
                EjectCase(weapon, firearm);
            }
        }
        else if (firearm.Action <= 0.02f && firearm.Opened)
        {
            firearm.Action = 0f;
            firearm.LockedOpen = false;
            firearm.Feed();
            Note(weapon, FirearmEventKind.ActionForward, firearm.Spec.Handle);
        }
    }

    private void Note(Weapon weapon, FirearmEventKind kind, Vector3 local) =>
        _firearmEvents.Add(new FirearmEvent(weapon, kind, Vector3.Transform(local, weapon.Body.GridToWorld())));

    /// <summary><paramref name="fighter"/> が握っている銃の見え方（見通しは <paramref name="target"/> まで。null ならいつもの相手）。握っていなければ null。</summary>
    internal FirearmSense? FirearmSenseOf(Fighter fighter, Fighter? target = null)
    {
        foreach (var weapon in _weapons)
        {
            if (weapon.Firearm is { } gun && HolderOf(weapon) == fighter)
            {
                var main = HandOf(weapon);
                var off = main == Hand.Left ? Hand.Right : Hand.Left;
                var s = _world.GetState(weapon.Body.BodyId);
                return new FirearmSense(weapon.Kind, main, s.Position, s.Orientation, s.AngularVelocity, gun.Rounds, gun.Chambered, gun.Spent, gun.MagazineIn, gun.Action, gun.LockedOpen,
                    gun.Carried, fighter.SupportOf(main) == off, fighter.GloveCenter(off), PouchOf(fighter, off), gun.BarrelIntact(weapon.Body.Grid), LineClear(s.Position, (target ?? TargetOf(fighter)).ChestPosition));
            }
        }

        return null;
    }

    /// <summary>銃から相手の胸までの間に、動かない物（壁・柱・台）が無いか（選手の目に見えること）。</summary>
    private bool LineClear(Vector3 from, Vector3 to)
    {
        var way = to - from;
        var length = way.Length();
        return length < 0.05f || SolidAlong(from, way, length) is null;
    }

    // ── 見た目（試合に響かない: 効果の乱数 Jitter、描くだけの破片と光）

    /// <summary>落ちた弾倉（描くだけの塊）。残っていた弾ごと落ちる。</summary>
    private void DropMagazine(Weapon weapon, Firearm firearm)
    {
        var chambers = firearm.Spec.Feed == FeedKind.Chambers;
        firearm.MagazineIn = false;
        firearm.Rounds = 0;
        firearm.Chambered &= !chambers;
        firearm.Spent &= !chambers;
        firearm.CasesIn = chambers;
        Note(weapon, FirearmEventKind.MagazineOut, firearm.Spec.LoadPort);
        if (chambers)
        {
            return; // 薬莢は、開き切った所で落ちる（StepFirearm）
        }

        var (center, cells) = firearm.MagazineCells(weapon.Body.Grid);
        if (cells.Count == 0)
        {
            return;
        }

        var s = _world.GetState(weapon.Body.BodyId);
        var at = Vector3.Transform(center, weapon.Body.GridToWorld(s));
        var palette = weapon.Body.Grid.Palette;
        var draw = cells.Select(c => new DebrisCell(c.Offset, palette[c.Material].SurfaceColor, 0)).ToArray();
        var down = Vector3.Transform(-Vector3.UnitX, s.Orientation);
        _debris.SpawnChunk(at + (down * 0.05f), s.LinearVelocity + (down * 0.8f), s.Orientation, weapon.Body.Grid.CellSize, draw, new Vector3(Jitter(), Jitter(), Jitter()) * 2f, tag: BoxerAnatomy.GunSteel);
    }

    /// <summary>薬莢が右へ飛び出す。</summary>
    private void EjectCase(Weapon weapon, Firearm firearm)
    {
        var s = _world.GetState(weapon.Body.BodyId);
        var toWorld = weapon.Body.GridToWorld(s);
        var at = Vector3.Transform(firearm.Spec.EjectPort, toWorld);
        // 遊底の銃は右へ弾き出し、開いて込める銃は後ろへ抜け落ちる。
        var out_ = Vector3.TransformNormal(firearm.Spec.Feed == FeedKind.Chambers ? new Vector3(0.25f, 0.45f, 0.1f * Jitter()) : new Vector3(0.55f, 0.25f, 1f), toWorld);
        var velocity = s.LinearVelocity + (out_ * (2.2f + (0.5f * Jitter()))) + (new Vector3(Jitter(), Jitter(), Jitter()) * 0.25f);
        var shell = firearm.Spec.Pellets > 1;
        var width = 1.05f * firearm.Spec.Projectile.Diameter;
        var size = shell ? new Vector3(0.02f, 0.06f, 0.02f) : new Vector3(width, firearm.Spec.CaseLength, width);
        var color = shell ? ShellColor : DebrisPalette[BoxerAnatomy.Brass].SurfaceColor;
        _debris.Spawn(at, velocity, s.Orientation, size, new Vector3(Jitter(), Jitter(), Jitter()) * 28f, color, life: 12f, tag: BoxerAnatomy.Brass, trail: 0f);
        _firearmEvents.Add(new FirearmEvent(weapon, FirearmEventKind.CaseOut, at));
    }

    private static readonly Vector4 ShellColor = new(0.62f, 0.07f, 0.06f, 1f);
    private static readonly Vector3 MuzzleFlashColor = new(1f, 0.72f, 0.36f);

    /// <summary>銃口の炎（一瞬の光と火の粉）と煙。大きさはガスの運動量から。</summary>
    private void MuzzleBlast(FirearmSpec spec, Vector3 muzzle, Vector3 forward, Vector3 carried)
    {
        var size = MathF.Sqrt(spec.GasImpulse);
        AddPlasmaFlash(muzzle + (forward * 0.08f), 3.5f * size, MuzzleFlashColor);
        for (var k = 0; k < (int)(16f * size); k++)
        {
            var dir = Vector3.Normalize(forward + (new Vector3(Jitter(), Jitter(), Jitter()) * 0.3f));
            var pace = (6f + (14f * MathF.Abs(Jitter()))) * size;
            _debris.Spawn(muzzle, carried + (dir * pace), Quaternion.Identity, new Vector3(0.006f + (0.006f * MathF.Abs(Jitter()))), Vector3.Zero, new Vector4(MuzzleFlashColor * 3f, 1f),
                life: 0.03f + (0.05f * MathF.Abs(Jitter())), glow: true, tag: Audio.VoxelBreakSound.SparkTag, heat: 0.06f, trail: 1.4f);
        }

        _smoke.Add(new GunSmoke(muzzle + (forward * 0.12f), carried + (forward * (1.6f * size)), size, 0f));
    }

    private readonly List<GunSmoke> _smoke = [];

    private readonly record struct GunSmoke(Vector3 Position, Vector3 Velocity, float Size, float Age);
}

/// <summary>
/// 銃の指令（<see cref="FighterCommand.Firearm"/>）。どれも指の目標で、結果は手の実際の位置で決まる（届いていなければ何も起きない）。
/// </summary>
/// <param name="Trigger">引き金を引く（0..1。0.5 以上で引いた）。</param>
/// <param name="Release">弾倉を落とす。回転弾倉・中折れは、押し直すたびに開く・閉じる。</param>
/// <param name="Handle">空いた手の指を閉じる: 弾入れの所なら弾倉か散弾を取り、動く部品の所ならつかむ。開けば放す。</param>
/// <param name="Pump">先台の目標（0 = 前、1 = 後ろいっぱい）。添えた手が先台を握っているときだけ。</param>
public readonly record struct FirearmCommand(float Trigger = 0f, bool Release = false, bool Handle = false, float Pump = 0f);

/// <summary>
/// 握っている銃の見え方（<see cref="FighterSense.SelfFirearm"/>）: 種類・引き金の手・剛体の姿勢（ワールド）・残り・薬室・動く部品・空いた手の持ち物・添えているか・空いた手の拳・
/// 弾入れの所・銃身が無事か・相手の胸までの間に遮る物が無いか。
/// </summary>
public readonly record struct FirearmSense(WeaponKind Kind, Hand Main, Vector3 Position, Quaternion Orientation, Vector3 AngularVelocity, int Rounds, bool Chambered, bool Spent, bool MagazineIn,
    float Action, bool LockedOpen, CarriedAmmo Carried, bool Supported, Vector3 OffFist, Vector3 Pouch, bool BarrelIntact, bool LineClear = true)
{
    /// <summary>種類の値。</summary>
    public FirearmSpec Spec => FirearmSpec.For(Kind);

    /// <summary>これ以上込められないか（薬室へ直に込める銃は、薬室の 1 発も数のうち）。</summary>
    public bool Full => Rounds + (Spec.Feed == FeedKind.Chambers && Chambered ? 1 : 0) >= Spec.Capacity;

    /// <summary>銃のローカルの点をワールドへ。</summary>
    public Vector3 At(Vector3 local) => Position + Vector3.Transform(local, Orientation);

    /// <summary>銃口の向き（ワールド）。</summary>
    public Vector3 Forward => Vector3.Transform(FirearmSpec.Forward, Orientation);
}

/// <summary>銃の仕掛けで起きたことの種類（音・見た目・実況が読む）。</summary>
public enum FirearmEventKind
{
    DryFire,
    MagazineOut,
    Grab,
    MagazineIn,
    RoundIn,
    ActionBack,
    ActionForward,
    CaseOut,

    /// <summary>先台を引き始めた。</summary>
    PumpBack,

    /// <summary>先台を前へ押し始めた。</summary>
    PumpForward,
}

/// <summary>銃の仕掛けで起きたこと 1 つ。</summary>
public readonly record struct FirearmEvent(Weapon Weapon, FirearmEventKind Kind, Vector3 Position);

/// <summary>撃った 1 発: 銃・撃った人・銃口・向き・飛んで行った運動エネルギー [J]。</summary>
public readonly record struct ShotEvent(Weapon Weapon, Fighter? Shooter, Vector3 Muzzle, Vector3 Direction, float Energy);
