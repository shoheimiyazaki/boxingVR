using System.Numerics;
using Aigis.Physics;
using MiniRing.Crowd;
using MiniRing.LowPoly;
using MiniRing.Venues;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>
/// 会場の NPC（段 S4、docs/plans/STAGES_PLAN.md §5.1）: 店員・客。体は選手と同じ <see cref="Fighter"/>（粗いボクセルで、足で支えられる分だけで立つ、歩けるけれど転ぶ体
/// <see cref="CrowdBody"/>）で、当たり・床の衝撃・掴み・武器の接触・体の分かれ方はすべて選手と同じ道を通る（§1.5: 一つの現象には一つのモデル）。
/// 違うのは 2 つ: 入力元が <see cref="CrowdMind"/> であること、試合の決まり（得点・ダウンの数え・決着・休み・狙い）に入らないこと。
/// 試合の選手の並び <see cref="_fighters"/> は今まで通り（席の番号・バトルロイヤル・記録の順は変わらない）。物理と当たりを回す並び <see cref="Fighters"/> だけに足す。
/// NPC のいない会場では何も足さない（今までの試合と同じ計算の順）。
/// </summary>
public sealed partial class BoxingGame
{
    /// <summary>NPC の体（会場の <see cref="Venue.Crowd"/> の並びの順）。</summary>
    private Fighter[] _crowd = [];

    /// <summary>NPC の頭（<see cref="_crowd"/> と同じ並び）。</summary>
    private CrowdMind[] _crowdMinds = [];

    /// <summary>NPC の皮膚（描画）。</summary>
    private BoxerSkin[] _crowdSkins = [];

    /// <summary>このラウンドの NPC の体の調整値（生成と体の作りの間で渡す）。</summary>
    private FighterTuning[] _crowdTunings = [];

    /// <summary>物理と当たりを回す体の並び: 選手（席の順）の後に NPC。</summary>
    private Fighter[] _bodies = [];

    /// <summary>トレイに載せる物をまだ置いていない店員（助走が終わって腕がトレイを構えてから置く）。</summary>
    private readonly List<int> _traysToLoad = [];

    // NPC の見ている状況の使い回し（毎歩の割り当てを出さない）。
    private readonly List<Vector3> _crowdFighters = [];
    private readonly List<Vector3> _crowdFighterVelocities = [];
    private readonly List<Vector3> _crowdOthers = [];
    private readonly List<Vector3> _crowdTables = [];
    private readonly List<Vector3> _crowdDishes = [];
    private readonly List<bool> _crowdFightersUp = [];

    /// <summary>NPC が掴みの相手にしている選手（掴んでいる間は、近い人が入れ替わっても掴んだ人のまま: 放すときに数えを戻す相手が要る）。</summary>
    private Fighter[] _crowdGrips = [];

    /// <summary>備え付けの机・長椅子の中心（動かないので、始めに 1 度だけ集める）。</summary>
    private Vector3[] _crowdFixtures = [];

    /// <summary>NPC が選手から受けたダメージの合計と、最後に与えた選手の席（<see cref="CrowdSense.Hurt"/>。危害を受けた後だけ手を出すため）。</summary>
    private (float Sum, int By)[] _crowdHurt = [];

    /// <summary>NPC が選手の体から受けた衝撃の、覚えている分 [m/s] と相手の席（<see cref="FeelBump"/>）。</summary>
    private (Vector3 Speed, int By)[] _crowdBumps = [];

    /// <summary>NPC の体の部位（接触を読むための配列）と、接触の読み取りの使い回し。</summary>
    private int[][] _crowdParts = [];
    private readonly List<ContactForce> _crowdContacts = [];
    private readonly HashSet<int> _crowdContactsSeen = [];

    /// <summary>この近さ [m]（重心どうし）の選手だけ、体の接触を読む（伸ばした脚が届くまで。遠い NPC の接触を毎歩読まない）。</summary>
    private const float BumpRange = 1.8f;

    /// <summary>ぶつかられた衝撃を覚えている時間 [s]: 人の体どうしの体当たりが続く長さ。これより長く寄りかかられた分は、寄りかかる力 × この時間 になる。</summary>
    private const float BumpSeconds = 0.25f;

    /// <summary>選手が NPC から受けたダメージとクリーンヒットの数（得点に入れない分: <see cref="ScoredAgainst"/>・<see cref="CleanHitsAgainst"/>）。</summary>
    private readonly Dictionary<Fighter, (float Damage, int Clean)> _crowdDamage = [];

    /// <summary>会場の NPC（店員・客）。試合の選手ではない（<see cref="AllFighters"/> に入らない）。</summary>
    public IReadOnlyList<Fighter> Crowd => _crowd;

    /// <summary>NPC の頭（調べもの・道具用）。</summary>
    public IReadOnlyList<CrowdMind> CrowdMinds => _crowdMinds;

    /// <summary>物理と当たりを回す全部の体（選手と NPC）。</summary>
    private Fighter[] Fighters => _bodies;

    /// <summary>NPC の皮膚。</summary>
    public BoxerSkin CrowdSkinOf(Fighter npc) => ReferenceEquals(npc, _official) && _officialSkin is { } skin ? skin :
        Array.IndexOf(_crowd, npc) is var k and >= 0 ? _crowdSkins[k] : throw new ArgumentException($"この試合の NPC ではありません: {npc?.Name}", nameof(npc));

    /// <summary>NPC を生む（選手を生んだ後。並びの順）。体の調整値を返す。</summary>
    private FighterTuning[] SpawnCrowd(Vector3 surface)
    {
        var crowd = _corners.Venue?.Crowd ?? [];
        _crowd = new Fighter[crowd.Count];
        _crowdMinds = new CrowdMind[crowd.Count];
        _crowdGrips = new Fighter[crowd.Count];
        // 備え付けの机・長椅子（腰の高さまでの、人が回り込める大きさの箱）も、歩くときに避ける物。
        _crowdFixtures = [.. (Venue?.Pieces ?? []).Where(p => p.Solid && p.CenterVector.Y + p.HalfVector.Y is > 0.3f and < 1.2f && MathF.Max(p.HalfVector.X, p.HalfVector.Z) is > 0.2f and < 1f)
            .Select(p => Ring.SurfaceCenter + p.CenterVector)];
        _crowdHurt = [.. crowd.Select(_ => (0f, -1))];
        _crowdBumps = [.. crowd.Select(_ => (Vector3.Zero, -1))];
        _crowdParts = new int[crowd.Count][];
        _crowdDamage.Clear();
        var tunings = new FighterTuning[crowd.Count];
        for (var k = 0; k < crowd.Count; k++)
        {
            var extra = crowd[k];
            tunings[k] = CrowdBody.For(_tuning, extra.Look?.Build);
            var at = surface + extra.StartVector;
            var feet = extra.Seat is null ? OnVenue(at) : at; // 掛ける人の足の下は座面でなく床
            // 始めの向き: 店員は最初の道の点へ、客は場の中心（戦いの始まる所）へ。ファイルに向きがあればそれ。
            var toward = extra.PathPoints.Count > 0 ? surface + new Vector3(extra.PathPoints[0].X, 0f, extra.PathPoints[0].Y) : surface;
            var facing = toward - feet;
            var yaw = extra.FacingDegrees is { } degrees ? degrees * MathF.PI / 180f : MathF.Atan2(facing.X, facing.Z);
            _crowd[k] = Fighter.Spawn(_world, tunings[k], $"npc{k}", feet, yaw);
            _crowdParts[k] = [.. _crowd[k].AllParts];
            _crowdMinds[k] = new CrowdMind(extra, surface, new Vector3(MathF.Sin(yaw), 0f, MathF.Cos(yaw)), tunings[k]);
        }

        return tunings;
    }

    /// <summary>NPC の体（粗いボクセル・顔・服）と皮を作る。体格・顔・服は会場のファイルの <see cref="VenueExtra.Look"/>。</summary>
    private void BuildCrowdBodies(FighterTuning[] tunings, float limbBendStrength)
    {
        var crowd = _corners.Venue?.Crowd ?? [];
        _crowdSkins = new BoxerSkin[crowd.Count];
        // 同じ体を試合の細かさで表したもの（腕の関節の保持力の基準。体格ごとに 1 つ）。毎ラウンド作るのは、剛体への書き込みの順を同じに保つため。
        var fine = new Dictionary<BodyBuild, BoxerBody>();
        for (var k = 0; k < crowd.Count; k++)
        {
            var model = Models.GetOrAdd((tunings[k].HalfExtents, _tuning.ModelSubdivisions), key => BoxerModel.Build(key.Item1, key.Item2));
            var name = $"npc{k}";
            var style = crowd[k].Look;
            var look = FaceLook.For(name) with { Parts = FaceParts.For(name) };
            var face = style is null ? FaceSpec.FromLook(look, name) : style.FaceOf(name);
            var clothes = style?.Clothes;
            var outfit = clothes?.Outfit ?? (crowd[k].Role == VenueExtra.Waiter ? Outfit.Waiter : Outfit.Casual);
            if (!fine.TryGetValue(tunings[k].Build, out var detailed))
            {
                // 質量・慣性は次の行の体が書き直す。
                detailed = new BoxerBody(_crowd[k], _world, tunings[k] with { VoxelSize = _tuning.VoxelSize }, model, outfit, BoxerVoxelOverrides.Shipped, look, face, limbBendStrength);
                fine.Add(tunings[k].Build, detailed);
            }

            _crowd[k].Voxels = new BoxerBody(_crowd[k], _world, tunings[k], model, outfit, BoxerVoxelOverrides.Shipped, look, face, limbBendStrength, clothes: clothes);
            _crowd[k].Voxels!.HoldJointsLike(detailed);
            _crowd[k].RefreshVoxelMass();
            _crowdSkins[k] = new BoxerSkin(model, _crowd[k], tunings[k]);
            if (crowd[k].Seat is { } seat)
            {
                _crowd[k].SeatAtSpawn(seat); // 立った形で部位と関節のつなぎを作ってから、掛けた形に置く
            }
        }
    }

    /// <summary>NPC に持ち物を持たせる（店員はトレイを両手で）・素手をはめる。選手の持ち物の後。</summary>
    private void ArmCrowd()
    {
        var crowd = _corners.Venue?.Crowd ?? [];
        _traysToLoad.Clear();
        for (var k = 0; k < crowd.Count; k++)
        {
            if (crowd[k].Role == VenueExtra.Waiter && crowd[k].PathPoints.Count > 0)
            {
                Arm(_crowd[k], WeaponKind.Tray, twoHanded: true);
                if (crowd[k].Tray is { Count: > 0 })
                {
                    _traysToLoad.Add(k);
                }
            }

            if (crowd[k].Weapon is { } weapon)
            {
                Arm(_crowd[k], FirearmCatalog.Find(weapon)!.Kind);
            }

            if (_corners.VoxelGloves)
            {
                Wear(_crowd[k], HandWear.None); // 素手（拳も選手の素手と同じボクセルの手で当たる）
            }
        }
    }

    /// <summary>
    /// 店員のトレイに物を載せる: 助走（<see cref="BoxingCorners.SettleSeconds"/>）が終わった最初の歩に、トレイの今の姿勢の上へ並べて置く（生成の書き込みだけ。
    /// 載せた物はそのあと物理で運ばれる）。助走の前に置くと、腕が T 字の生成の姿勢から構えへ下りる間に振り落とされる。
    /// </summary>
    private void LoadTrays()
    {
        if (_traysToLoad.Count == 0 || _settling)
        {
            return;
        }

        var crowd = _corners.Venue!.Crowd!;
        foreach (var k in _traysToLoad)
        {
            var npc = _crowd[k];
            if (npc.WieldedBody(WeaponHand) is not { } trayId)
            {
                continue;
            }

            var tray = _world.GetState(trayId);
            var items = crowd[k].Tray!;
            for (var i = 0; i < items.Count; i++)
            {
                var kind = new VenueProp(items[i], [0f, 0f, 0f]).WeaponKind;
                // トレイの面の上に横へ並べる（トレイのローカル X に沿って、物の半分の高さだけ浮かせる）。
                var along = ((i + 0.5f) / items.Count) - 0.5f;
                var local = new Vector3(along * 0.34f, TrayItemLift(kind), 0f);
                var upright = kind is WeaponKind.Cup or WeaponKind.Bottle
                    ? Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -MathF.PI / 2f) // 長い向き（ローカル X）を真下へ: 立てて置く（VenueProp の Pitch 90 と同じ）
                    : Quaternion.Identity;
                AddWeapon(kind, tray.Position + Vector3.Transform(local, tray.Orientation), tray.Orientation * upright);
            }
        }

        _traysToLoad.Clear();
    }

    /// <summary>トレイの面から物の中心までの高さ [m]（物の半分の高さ ＋ トレイの底の上面）。</summary>
    private static float TrayItemLift(WeaponKind kind) => kind switch
    {
        WeaponKind.Cup => 0.06f,
        WeaponKind.Bottle => 0.165f,
        _ => 0.02f,
    };

    /// <summary>NPC の指令を読んで体を動かす（選手を動かした後、同じ歩の中で）。</summary>
    private void DriveCrowd(float dt)
    {
        if (_crowd.Length == 0)
        {
            return;
        }

        LoadTrays();
        _crowdFighters.Clear();
        _crowdFighterVelocities.Clear();
        _crowdFightersUp.Clear();
        _crowdTables.Clear();
        _crowdTables.AddRange(_crowdFixtures);
        _crowdDishes.Clear();
        foreach (var fighter in _fighters)
        {
            _crowdFightersUp.Add(fighter.State == FighterState.Standing);
            _crowdFighters.Add(fighter.ChestPosition);
            _crowdFighterVelocities.Add(fighter.CenterOfMassVelocity);
        }

        foreach (var weapon in _weapons)
        {
            if (weapon.Kind == WeaponKind.Table && !weapon.IsPiece)
            {
                _crowdTables.Add(_world.GetState(weapon.Body.BodyId).Position);
            }
            else if (weapon.Kind == WeaponKind.Plate && !weapon.IsPiece)
            {
                _crowdDishes.Add(_world.GetState(weapon.Body.BodyId).Position);
            }
        }

        for (var k = 0; k < _crowd.Length; k++)
        {
            var npc = _crowd[k];
            _crowdOthers.Clear();
            for (var j = 0; j < _crowd.Length; j++)
            {
                if (j != k)
                {
                    _crowdOthers.Add(_crowd[j].CenterOfMass);
                }
            }

            var holding = npc.Wields(Hand.Left) || npc.Wields(Hand.Right);
            var gripping = npc.IsHolding(Hand.Left) || npc.IsHolding(Hand.Right);
            var mind = _crowdMinds[k];
            // 掴みに行く間は、近い人が入れ替わっても頭が決めた人のまま（違う人を掴むと、引きはがす向きが逆になる）。
            var other = gripping && _crowdGrips[k] is { } gripped ? gripped
                : mind is { Act: CrowdAct.PullApart or CrowdAct.Shoot, Target: >= 0 and var aim } ? _fighters[aim]
                : mind is { Role.Weapon: not null, Offender: >= 0 and var foe } ? _fighters[foe] : NearestFighter(npc);
            _crowdGrips[k] = other;
            FeelBump(k, dt);
            var sense = new CrowdSense(npc.Frame, npc.CenterOfMass, npc.State == FighterState.Standing && !npc.IsDead, npc.ArmReach, holding,
                _crowdFighters, _crowdFighterVelocities, _crowdOthers, _crowdHurt[k].Sum, _crowdHurt[k].By, _crowdTables, _crowdDishes, _crowdFightersUp,
                mind.Act == CrowdAct.PullApart ? GrappleSenseOf(npc, other) : null, SeatOf(other), mind.WantsProp ? PropSenseOf(npc, oneHanded: true) : null, npc.IsSeated,
                mind.Role.Weapon is not null ? GunSenseOf(npc, other) : null, _crowdBumps[k].Speed.Length(), _crowdBumps[k].By, OverSeat(k) ? npc.SeatBearing : 0f);
            // 死んだ人の頭も読む（体は動かさない）: 受けた危害の量がこの歩の分に進むので、致命の一撃も同じ組の人へ伝わり、その後は 0 に戻る。
            var wish = mind.Read(sense, dt);
            var command = npc.IsDead ? HoldCommand(npc, Player) : wish;
            Drive(npc, other, command, dt);
        }

        for (var k = 0; k < _crowd.Length; k++)
        {
            for (var j = 0; j < _crowd.Length; j++)
            {
                if (j != k && _crowdMinds[k].Role.Party is { } party && party == _crowdMinds[j].Role.Party && !_crowd[k].IsDead)
                {
                    _crowdMinds[k].Side(_crowdMinds[j]);
                }
            }
        }
    }

    /// <summary>掛けている客の腰の中心の真下に、座面（会場の動かない箱）があるか。縁に太腿だけが引っかかっている人は、もう腰掛けていない。</summary>
    private bool OverSeat(int k)
    {
        if (_crowdMinds[k].Role.Seat is not { } height)
        {
            return false;
        }

        var hip = _crowd[k].PelvisPosition - Ring.SurfaceCenter;
        foreach (var piece in Venue?.Pieces ?? [])
        {
            if (!piece.Solid || MathF.Abs(piece.CenterVector.Y + piece.HalfVector.Y - height) > SeatTolerance)
            {
                continue;
            }

            var at = Vector3.Transform(hip - piece.CenterVector, Quaternion.CreateFromAxisAngle(Vector3.UnitY, -piece.YawDegrees * MathF.PI / 180f));
            if (MathF.Abs(at.X) <= piece.HalfVector.X && MathF.Abs(at.Z) <= piece.HalfVector.Z)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>座面の高さと、客の <see cref="VenueExtra.Seat"/> の許す差 [m]。</summary>
    private const float SeatTolerance = 0.02f;

    /// <summary>
    /// 選手の体にぶつかられた衝撃を読む: 前の歩に選手の体から受けた力積 ÷ 自分の質量 = 与えられた速さ [m/s]。短い間だけ覚える（<see cref="BumpSeconds"/>）ので、触れているだけの力は小さく、
    /// 体当たり・倒れ込みは大きく出る。拳と蹴りの痛みは <see cref="NoteCrowdHit"/> が別に数える（拳 1 発の押しはこの物差しでは 0.1 m/s ほど）。
    /// </summary>
    private void FeelBump(int k, float dt)
    {
        var npc = _crowd[k];
        var (speed, by) = _crowdBumps[k];
        speed *= MathF.Exp(-dt / BumpSeconds);
        var near = false;
        foreach (var fighter in _fighters)
        {
            near |= Vector3.DistanceSquared(fighter.CenterOfMass, npc.CenterOfMass) < BumpRange * BumpRange;
        }

        if (near)
        {
            _world.GatherContactForces(_crowdParts[k], _crowdContacts, _crowdContactsSeen);
            var strongest = 0f;
            foreach (var contact in _crowdContacts)
            {
                var own = npc.Owns(contact.A);
                var seat = SeatOfPart(own ? contact.B : contact.A);
                if (seat < 0)
                {
                    continue;
                }

                var push = (own ? contact.Impulse : -contact.Impulse) / npc.TotalMass;
                speed += push;
                if (push.LengthSquared() > strongest)
                {
                    (strongest, by) = (push.LengthSquared(), seat);
                }
            }
        }

        _crowdBumps[k] = (speed, by);
    }

    /// <summary>その部位が体につながっている選手の席（誰の体でもなければ −1）。</summary>
    private int SeatOfPart(int body)
    {
        for (var i = 0; i < _fighters.Length; i++)
        {
            if (_fighters[i].Owns(body))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// 当たりを会場の側で数える: 選手から NPC への当たりは、その NPC が受けた危害として覚え、NPC から選手への当たりは得点に入れない分として覚える（NPC のいない会場では何もしない）。
    /// </summary>
    private void NoteCrowdHit(Fighter attacker, Fighter victim, HitZone zone, float damage)
    {
        if (_crowd.Length == 0 && _official is null)
        {
            return;
        }

        var by = SeatOf(attacker);
        if (Array.IndexOf(_crowd, victim) is var k and >= 0)
        {
            if (by >= 0)
            {
                _crowdHurt[k] = (_crowdHurt[k].Sum + MathF.Max(0f, damage), by);
            }
        }
        else if (by < 0 && SeatOf(victim) >= 0)
        {
            var (sum, clean) = _crowdDamage.GetValueOrDefault(victim);
            _crowdDamage[victim] = (sum + MathF.Max(0f, damage), clean + (zone != HitZone.Guard ? 1 : 0));
        }
    }

    /// <summary><paramref name="fighter"/> が受けたダメージのうち、相手の得点になる分（会場の NPC から受けた分を除く。NPC のいない試合では受けた合計そのまま）。</summary>
    public float ScoredAgainst(Fighter fighter) =>
        _crowdDamage.TryGetValue(fighter, out var outside) ? fighter.Condition.TotalDamage - outside.Damage : fighter.Condition.TotalDamage;

    /// <summary><paramref name="fighter"/> が受けたクリーンヒットのうち、会場の NPC から受けた分を除いた数。</summary>
    public int CleanHitsAgainst(Fighter fighter) => fighter.Condition.CleanHitsTaken - _crowdDamage.GetValueOrDefault(fighter).Clean;

    /// <summary>選手どうしの当たりか（会場の NPC が打った・打たれた当たりは、得点・打撃数・一本に数えない）。NPC のいない試合ではいつも真。</summary>
    public bool BetweenFighters(Fighter? attacker, Fighter? victim) => attacker is not null && victim is not null && SeatOf(attacker) >= 0 && SeatOf(victim) >= 0;

    /// <summary>
    /// 手を握ったとき、その物を取ってよいか。選手はいつも真。NPC は、皿・コップを取りに行っている間の片手の物だけ（人を掴む手・トレイを放した手が、そばの椅子や皿を拾わない）。
    /// </summary>
    private bool MayPickUp(Fighter self, WeaponKind kind) => !ReferenceEquals(self, _official) &&
        (Array.IndexOf(_crowd, self) is var k && (k < 0 || (_crowdMinds[k].WantsProp && Weapon.IsProp(kind) && !Weapon.CanTwoHand(kind))));

    /// <summary>
    /// 会場の人が持つ物の当たりに、持つ人の腕と体の運動量を乗せる割合: 近づく速さのうち、持つ側が動いて出した分。止まって持つトレイに選手が肘をぶつけても、持つ人は何も打っていない
    /// （トレイそのものとの接触は物理が別に解く）。全部を乗せていた間は、12 試合中 2 試合で、歩く店員のトレイに当たった選手の腕が折れた・落ちた。選手が振る武器は今までどおり 1
    /// （docs/DEBT.md「会場の NPC と店の物」）。
    /// </summary>
    private float HeldShare(Fighter holder, Vector3 held, Vector3 struck, Vector3 direction) =>
        !IsBystander(holder) ? 1f : OwnShare(held, struck, direction);

    /// <summary>近づく速さのうち、持つ物の側が動いて出した割合（0 = 止まった物へ相手がぶつかった、1 = 止まった相手へ物が動いた）。<paramref name="direction"/> は物から相手へ。</summary>
    internal static float OwnShare(Vector3 held, Vector3 struck, Vector3 direction)
    {
        var own = MathF.Max(0f, Vector3.Dot(held, direction));
        var theirs = MathF.Max(0f, -Vector3.Dot(struck, direction));
        return own / MathF.Max(1e-4f, own + theirs);
    }

    /// <summary>銃を持つ客の、銃と的の見え方（選手の <see cref="RawArmedSense"/> のうち、得点・相手の武器を除いた分）。</summary>
    private FighterSense GunSenseOf(Fighter npc, Fighter target) =>
        Sense(npc, target) with { Ring = Layout, Terrain = HasRing ? null : Terrain, SelfFirearm = FirearmSenseOf(npc, target) };

    /// <summary>NPC にいちばん近い選手（掴みの相手・目の向きの相手）。</summary>
    private Fighter NearestFighter(Fighter npc)
    {
        var best = _fighters[0];
        var bestDistance = float.MaxValue;
        foreach (var fighter in _fighters)
        {
            var distance = Vector3.DistanceSquared(fighter.ChestPosition, npc.ChestPosition);
            if (distance < bestDistance)
            {
                (best, bestDistance) = (fighter, distance);
            }
        }

        return best;
    }
}
