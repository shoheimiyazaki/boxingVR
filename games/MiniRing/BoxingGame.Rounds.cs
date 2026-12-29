using System.Numerics;
using Aigis.Physics;
using Aigis.Foundation.Voxels;
using MiniRing.Crowd;
using MiniRing.LowPoly;
using MiniRing.Voxels;

namespace MiniRing;

/// <summary>ラウンドの組み立て: 世界・選手・体・持ち物・操作元を決まった順に作り直す（順は試合の再現に依る）。</summary>
public sealed partial class BoxingGame
{
    /// <summary>
    /// ラウンドを作り直す。Aigis では剛体の削除がハンドル再利用で危険（architecture.md risk 4）なので、
    /// ワールドごと作り直す（体の状態もラウンドごとに新品）。
    /// </summary>
    private void StartRound()
    {
        // 呼ぶ順は固定（試合の再現がこの順に依る）: 世界（L2）→ 選手 → 体 → 持ち物 → 操作元 → 規則の初期化（L6）。
        var surface = BuildRoundWorld();
        var (playerTuning, cpuTuning, otherTunings) = SpawnRoundFighters(surface);
        BuildRoundBodies(playerTuning, cpuTuning, otherTunings);
        ResetRoundScratch();
        BearWounds();
        ArmRoundFighters();
        Dress();
        BuildRoundControls();
        ResetRoundRules(surface.Y);
    }

    /// <summary>前のラウンドの世界・持ち物の記録を捨て、物理ワールドとリング（と部屋の当たり）を作る。リングの面の中心を返す。</summary>
    private Vector3 BuildRoundWorld()
    {
        var worldStart = StepProfile.Begin();
        _perception.Clear();
        _perceived.Clear();
        _world?.Dispose();
        _weapons.Clear(); // 武器は世界ごと消える
        _plasmaGripped.Clear();
        _bullets.Clear(); // 飛んでいる弾も、銃の指令も世界と一緒に捨てる
        _firearmCommands.Clear();
        _smoke.Clear();
        _tracers.Clear();
        _connectedAt.Clear();
        _holdable.Clear();
        EndBreakActions(); // 休みの小物・入力元も世界と一緒に捨てる
        _recentCuts.Clear();
        _beforeStep.Clear();
        RestartContactIntervals();
        _resumeHold = 0f;
        _wasCounted.Clear();
        _blackout.Clear();
        _neutralCorners.Clear();
        _round++;
        _world = new PhysicsWorld(conserveAngularMomentum: _tuning.JointDrive, totalFriction: _tuning.TotalFriction);
        if (HasRing)
        {
            LivingRoom.AddColliders(_world, Layout);
            _ring = new Ring(_world, Layout, RingSurfaceHeight, LivingRoom.PhysicsStageBase);
        }
        else
        {
            _ring = Ring.Bare(Layout.Center, Layout.Size, RingSurfaceHeight); // 足場だけの会場: 部屋もリングも作らず、部品の位置の基準だけ
        }

        var surface = _ring.SurfaceCenter;
        // 会場の部品（docs/plans/STAGES_PLAN.md）: リングの後に、並びの順で静的な箱を足す。部品の無い会場は何も足さない（今までの試合と同じ）。
        VenueVisuals = _corners.Venue is { } venue ? Venues.VenueBuilder.AddPieces(_world, venue, surface) : [];
        Terrain = Venues.Terrain.For(_corners.Venue, Layout, surface);
        BuildBelts(_corners.Venue, surface); // 動く床（段 S1b）
        BuildGimmicksBeforeFighters(); // 会場の仕掛け（プレス・電車…）
        // 練習の場面だけ: サンドバッグを吊る（docs/plans/BOXER_TRAINING_PLAN.md）。試合（Training が null）の世界には何も足さない。
        Bag = _corners.Training?.Bag is { } bag ? Training.HeavyBag.Build(_world, bag, surface) : null;
        StepProfile.End(StepProfile.Slot.RoundWorld, worldStart);
        return surface;
    }

    /// <summary>
    /// 生む足の位置 <paramref name="feet"/>（床の高さ）を、会場の部品の上なら部品の上面へ上げる（<see cref="Venues.VenueBuilder.SpawnHeight"/>。生成の位置だけ）。
    /// 会場が無ければそのまま返す（今までの試合と同じ値）。
    /// </summary>
    private Vector3 OnVenue(Vector3 feet) =>
        _corners.Venue is not null ? feet with { Y = Terrain.SpawnHeight(feet, feet.Y) } : feet;

    /// <summary>部屋とリングを作る試合か（会場が無いか、会場の <see cref="Venues.Venue.Ring"/> が真）。</summary>
    public bool HasRing => _corners.Venue?.Ring != false;

    /// <summary>足の下の当たりの面（床の衝撃・破片・生成・ボットの地形の読み。<see cref="Venues.Terrain"/>）。ラウンドごとに作り直す。</summary>
    public Venues.Terrain Terrain { get; private set; } = null!;

    /// <summary>
    /// 席 <paramref name="seat"/> の始めの足の位置（会場の <see cref="Venues.Venue.Starts"/>、リングの面の中心から）。無ければ null。
    /// </summary>
    private Vector3? VenueStart(int seat) => _corners.Venue?.StartOf(seat) is { } start ? _ring.SurfaceCenter + start : null;

    /// <summary>
    /// 席 <paramref name="seat"/> の休む所: 会場に始めの立ち位置があればそこ、無ければリングのコーナー（<see cref="RingLayout.SeatCorner"/>）。
    /// </summary>
    private Vector3 SeatSpot(int seat, IReadOnlyList<Vector2> footprint) =>
        VenueStart(seat) ?? Layout.SeatCorner(seat, _fighters.Length, footprint);

    /// <summary>
    /// ダウンを取った側が数えている間に下がる所: 会場に始めの立ち位置があれば、倒れた相手 <paramref name="awayFrom"/> からいちばん遠い立ち位置
    /// （リングのニュートラルコーナーと同じ考え: 倒れた相手からいちばん遠い場の隅）。無ければリングのニュートラルコーナー。
    /// </summary>
    private Vector3 NeutralSpot(Vector3 awayFrom, IReadOnlyList<Vector2> footprint)
    {
        if (_corners.Venue?.Starts is not { } starts)
        {
            return Layout.NeutralCorner(awayFrom, footprint);
        }

        static float Flat(Vector3 p, Vector3 q) => new Vector2(p.X - q.X, p.Z - q.Z).LengthSquared();
        return Enumerable.Range(0, starts.Length).Select(k => VenueStart(k)!.Value).MaxBy(s => Flat(s, awayFrom));
    }

    /// <summary>
    /// 場から出たか: リングの会場はリングの縁（<see cref="Ring.IsOut"/>: 腰がリングの面より下）、会場に <see cref="Venues.Venue.OutBelow"/> があれば、
    /// 腰がその高さより下で、体が落ちきって止まった（重心の速さが <see cref="OutSettledSpeed"/> より遅い）とき。落ちる途中で決めると、床の衝撃（材料の壊れ方）を
    /// 効かせる前にラウンドが終わる（終わった後は衝撃を測らない）。
    /// </summary>
    private bool IsOut(Fighter fighter)
    {
        if (_corners.Venue?.OutBelow is { } below)
        {
            return fighter.PelvisPosition.Y < _ring.SurfaceHeight + below && fighter.CenterOfMassVelocity.Length() < OutSettledSpeed;
        }

        return HasRing && _ring.IsOut(fighter.PelvisPosition);
    }

    /// <summary>落ちきったとみなす重心の速さ [m/s]（転がり・跳ねが収まった: 歩く速さの半分ほど）。</summary>
    private const float OutSettledSpeed = 0.5f;

    /// <summary>場から出たときの決着の名前（リングならリングアウト、足場の会場なら落ちた）。</summary>
    private string OutCall => HasRing ? "RING OUT" : "FELL";

    /// <summary>席ごとの始めの位置・向きを決め、選手（剛体の人形）を生む。体の調整値（赤・青・席ごと）を返す。</summary>
    private (FighterTuning Player, FighterTuning Cpu, FighterTuning[] Others) SpawnRoundFighters(Vector3 surface)
    {
        var spawnStart = StepProfile.Begin();
        // コーナーから始める試合は、赤・青の休むコーナー（四角は手前左・奥右、檻は 240°・60° の頂点の側）の対角線の上で、互いに向き合う（生成の向きは +Z が 0、Y 軸まわり）。
        // ここでは仮に角の近くへ生み、持ち物を持たせてから、体と持ち物の輪郭が縁に触れない所へ移す（PlaceAtCorner）。
        // コーナーから始めない形（ドリル）は、中央で StartGap だけ離れて Z 軸の上で向き合う。
        // バトルロイヤル（3 人以上）は、席ごとの頂点（RingLayout.SeatCorner）から全員が場の中心を向いて始める（コーナーから始めない形は無い）。
        var seats = _corners.Seats;
        var redCorner = Layout.SeatCorner(0, seats, []);
        var blueCorner = Layout.SeatCorner(1, seats, []);
        var (redFeet, blueFeet, redYaw) = VenueStart(0) is { } redStart && VenueStart(1) is { } blueStart
            ? (OnVenue(redStart), OnVenue(blueStart), MathF.Atan2(blueStart.X - redStart.X, blueStart.Z - redStart.Z)) // 会場の始めの立ち位置から向き合う
            : Layout.FromCorners
            ? (OnVenue(redCorner with { Y = surface.Y }), OnVenue(blueCorner with { Y = surface.Y }), MathF.Atan2(blueCorner.X - redCorner.X, blueCorner.Z - redCorner.Z))
            : (OnVenue(surface - new Vector3(0f, 0f, Layout.StartGap * 0.5f)), OnVenue(surface + new Vector3(0f, 0f, Layout.StartGap * 0.5f)), 0f);
        var blueYaw = redYaw + MathF.PI;
        float FacingCenter(Vector3 feet) => MathF.Atan2(surface.X - feet.X, surface.Z - feet.Z);
        if (seats > 2)
        {
            (redFeet, blueFeet) = (OnVenue(redCorner with { Y = surface.Y }), OnVenue(blueCorner with { Y = surface.Y }));
            (redYaw, blueYaw) = (FacingCenter(redFeet), FacingCenter(blueFeet));
        }

        // VR のプレイヤーには、手触りの調整が終わるまでスタミナの疲れを効かせない（FighterTuning.PlayerFatigue）。
        var concussionSpin = _tuning.ConcussionSpin * (Rules?.ConcussionSpinScale ?? 1f);
        var playerTuning = (_tuning.PlayerFatigue ? _tuning : _tuning with { StaminaFatigue = false })
            with { Build = _corners.PlayerBody ?? _tuning.Build, ConcussionSpin = concussionSpin };
        var cpuTuning = _tuning with { Build = _corners.CpuBody ?? _tuning.Build, ConcussionSpin = concussionSpin };
        if (!_corners.Referee)
        {
            // レフェリーなし: 倒れた相手を打ち下ろせるよう、腰を落とせる深さを広げる（レフェリーありの試合の体は変わらない）。
            playerTuning = playerTuning with { MaxCrouch = playerTuning.GroundCrouch };
            cpuTuning = cpuTuning with { MaxCrouch = cpuTuning.GroundCrouch };
        }

        Player = Fighter.Spawn(_world, playerTuning, "player", redFeet, redYaw);
        Cpu = Fighter.Spawn(_world, cpuTuning, "cpu", blueFeet, blueYaw);
        var others = _corners.Others ?? [];
        var otherTunings = new FighterTuning[others.Count];
        _others = new Fighter[others.Count];
        for (var k = 0; k < others.Count; k++)
        {
            var tuning = _tuning with { Build = others[k].Body ?? _tuning.Build, ConcussionSpin = concussionSpin };
            otherTunings[k] = _corners.Referee ? tuning : tuning with { MaxCrouch = tuning.GroundCrouch };
            var feet = OnVenue(VenueStart(k + 2) ?? (Layout.SeatCorner(k + 2, seats, []) with { Y = surface.Y }));
            _others[k] = Fighter.Spawn(_world, otherTunings[k], $"seat{k + 2}", feet, FacingCenter(feet));
        }

        _crowdTunings = SpawnCrowd(surface); // 会場の NPC（段 S4。いなければ何も足さない）
        SpawnOfficial(surface);
        StepProfile.End(StepProfile.Slot.RoundSpawn, spawnStart);
        return (playerTuning, cpuTuning, otherTunings);
    }

    /// <summary>席の身なり（防具を着けるなら、裸の体に防具と道着を着せる: <see cref="Armor"/>）。</summary>
    private Outfit? KitOf(int seat) => _corners.Armor != ArmorKind.None ? null : _corners.RedKit(seat) ? Outfit.RedCorner : Outfit.BlueCorner;

    /// <summary>選手の体（ボクセル・顔・服）と皮を作る。</summary>
    private void BuildRoundBodies(FighterTuning playerTuning, FighterTuning cpuTuning, FighterTuning[] otherTunings)
    {
        var others = _corners.Others ?? [];
        var bodiesStart = StepProfile.Begin();
        var playerModel = Models.GetOrAdd((playerTuning.HalfExtents, _tuning.ModelSubdivisions), key => BoxerModel.Build(key.Item1, key.Item2));
        var cpuModel = Models.GetOrAdd((cpuTuning.HalfExtents, _tuning.ModelSubdivisions), key => BoxerModel.Build(key.Item1, key.Item2));
        PlayerSkin = new BoxerSkin(playerModel, Player, playerTuning);
        // 体の形はローポリのモデル（頭・胸・腕の形）。その内側をボクセルで埋める。トランクスはグローブと同じコーナーの色。
        // 顔はボットのリングネームから（同じボットはいつも同じ顔）。人が操る赤コーナーは名前が無ければ既定の顔。
        var playerLook = _corners.PlayerLook ?? (_corners.PlayerName is { } redName ? FaceLook.For(Bots.BotNames.RingNameOf(redName)) with { Parts = _corners.PlayerFace ?? FaceParts.For(redName) } : null);
        var cpuLook = _corners.CpuLook ?? (FaceLook.For(Bots.BotNames.RingNameOf(_corners.CpuName)) with { Parts = _corners.CpuFace ?? FaceParts.For(_corners.CpuName) });
        // 顔の層の形（部品）: 名簿のキャラは自分の顔（PlayerFaceSpec / CpuFaceSpec）、無ければ見た目の髪型・眉・ひげと名前から（FaceSpec.FromLook）。
        var limbBendStrength = Rules?.LimbBendStrengthScale ?? (LimbBendProbeScale > 0f ? LimbBendProbeScale : 1f);
        Player.Voxels = new BoxerBody(Player, _world, playerTuning, playerModel, KitOf(0), BoxerVoxelOverrides.Shipped, playerLook,
            _corners.PlayerFaceSpec ?? (playerLook is null ? null : FaceSpec.FromLook(playerLook, _corners.PlayerLabel ?? _corners.PlayerName ?? "player")), limbBendStrength, Armor.Of(_corners.Armor, _corners.RedKit(0)));
        Cpu.Voxels = new BoxerBody(Cpu, _world, cpuTuning, cpuModel, KitOf(1), BoxerVoxelOverrides.Shipped, cpuLook,
            _corners.CpuFaceSpec ?? FaceSpec.FromLook(cpuLook, _corners.CpuLabel ?? _corners.CpuName), limbBendStrength, Armor.Of(_corners.Armor, _corners.RedKit(1)));
        Player.RefreshVoxelMass();
        Cpu.RefreshVoxelMass();
        _otherSkins = new BoxerSkin[others.Count];
        for (var k = 0; k < others.Count; k++)
        {
            // 追加の席: 赤・青と同じ作り。トランクス・グローブは席の番号で赤・青の交互（6 色の材質は無い。docs/DEBT.md）。
            var entrant = others[k];
            var model = Models.GetOrAdd((otherTunings[k].HalfExtents, _tuning.ModelSubdivisions), key => BoxerModel.Build(key.Item1, key.Item2));
            var look = entrant.Look ?? (FaceLook.For(Bots.BotNames.RingNameOf(entrant.Name)) with { Parts = FaceParts.For(entrant.Name) });
            _others[k].Voxels = new BoxerBody(_others[k], _world, otherTunings[k], model, _corners.RedKit(k + 2) ? Outfit.RedCorner : Outfit.BlueCorner, BoxerVoxelOverrides.Shipped, look,
                entrant.Face ?? FaceSpec.FromLook(look, entrant.Label), limbBendStrength);
            _others[k].RefreshVoxelMass();
            _otherSkins[k] = new BoxerSkin(model, _others[k], otherTunings[k]);
        }
        BuildCrowdBodies(_crowdTunings, limbBendStrength);
        BuildOfficialBody(limbBendStrength);
        StepProfile.End(StepProfile.Slot.RoundBodies, bodiesStart);
        CpuSkin = new BoxerSkin(cpuModel, Cpu, cpuTuning);
    }

    /// <summary>破片・手の傷・持ち物の記録を、新しい選手に合わせて空にする（`_fighters` を作り直す）。</summary>
    private void ResetRoundScratch()
    {
        // 破片はリングの上ならリングの面、その外は箱庭の台座・ローテーブルの天板、さらに外は床で止まる。
        _debris.Clear();
        _impacts.Clear();
        _wounds.Clear();
        _plasmaFlashes.Clear();
        _blood.ClearDrops();
        var terrain = Terrain;
        _debris.GroundAt = terrain.GroundAt; // 部品の無いリングの会場では LivingRoom.GroundAt と同じ値
        _debris.Gravity = 9.81f * _tuning.DebrisGravityScale;
        _fighters = [Player, Cpu, .. _others];
        _bodies = [.. _fighters, .. Bystanders]; // 物理と当たりを回す並び: 選手の後に会場の NPC と主審
        _wielders.Clear();
        _handLedgers.Clear(); // 選手は作り直した（手の傷も新しい体のもの）
        _deadHands.Clear();
        _untilApart.Clear();
        _apartCheckedAt = -1f;
        _reach.Clear();
        _fullReach.Clear();
        _wieldHand.Clear();
        _weaponCooldown.Clear();
        _selfCooldown.Clear();
        _spawnGrace.Clear();
        _spawnOverlaps.Clear();
        _rest.Clear();
        _envelopes.Clear();
        _disturbed.Clear();
        ClearFloating();
    }

    /// <summary>武器を握らせ（または VR では浮かせ）、はめる物をはめ、コーナーへ置く。</summary>
    private void ArmRoundFighters()
    {
        var others = _corners.Others ?? [];
        var armStart = StepProfile.Begin();
        if (_corners.PlayerWeapon is { } playerWeapon)
        {
            if (FloatsFor(Player, playerWeapon))
            {
                FloatWeapon(Player, playerWeapon); // VR: 手に持たせず、目の前に浮かせて置く（BoxingGame.Floating.cs）
            }
            else
            {
                ArmWounded(Player, playerWeapon, _corners.PlayerTwoHanded, _corners.PlayerWounds);
            }
        }

        if (_corners.CpuWeapon is { } cpuWeapon)
        {
            ArmWounded(Cpu, cpuWeapon, _corners.CpuTwoHanded, _corners.CpuWounds);
        }

        for (var k = 0; k < others.Count; k++)
        {
            if (others[k].Weapon is { } weapon)
            {
                Arm(_others[k], weapon, others[k].TwoHanded);
            }
        }

        _offWeapons.Clear();
        foreach (var fighter in _fighters)
        {
            ArmOffHand(fighter); // 二刀流の席だけ
        }

        if (_corners.VoxelGloves)
        {
            // 浮いた武器を取りに行く手は素手（グローブの手は握れない）。
            Wear(Player, _corners.PlayerWeapon is { } floated && FloatsFor(Player, floated) && _corners.PlayerWear == MiniRing.Weapons.HandWear.Glove ? MiniRing.Weapons.HandWear.None : _corners.PlayerWear);
            Wear(Cpu, _corners.CpuWear);
            for (var k = 0; k < others.Count; k++)
            {
                Wear(_others[k], others[k].Wear);
            }
        }

        _footprints.Clear();
        for (var seat = 0; seat < _fighters.Length; seat++)
        {
            PlaceAtCorner(_fighters[seat], seat);
        }

        // 会場の床の拾える物（docs/GRAB.md）: 選手の持ち物の後に、並びの順で置く。物の無い会場は何も足さない。
        foreach (var prop in _corners.Venue?.Props ?? [])
        {
            AddWeapon(prop.WeaponKind, _ring.SurfaceCenter + prop.CenterVector, prop.Orientation);
        }

        ArmCrowd(); // 会場の NPC の持ち物（店員のトレイ）と素手
        ArmOfficial();
        BuildGimmicksAfterFighters(); // 会場の仕掛け（壁・崩れる物・鉄球…）: 拾える物・NPC の持ち物の後

        StepProfile.End(StepProfile.Slot.RoundArm, armStart);
    }

    /// <summary>赤・青・席ごとの操作元（ボット・外部）を作り、前のラウンドから覚えたことを引き継がせる。</summary>
    private void BuildRoundControls()
    {
        var others = _corners.Others ?? [];
        var controlStart = StepProfile.Begin();
        // 前のラウンドの操作元から、覚えたことを引き継がせる（学ぶボット。IFighterControl.CarryOver）。
        var previousCpu = _round > 1 ? _cpuControl : null;
        var previousPlayer = _playerControl;
        var cpuSeed = _seed + _round;
        _cpuControl = WeaponBot(_corners.CpuWeapon, _corners.CpuWeaponStyle, Cpu, cpuSeed, _corners.CpuWear, _corners.CpuTwoHanded, _corners.CpuOffWeapon) ?? _corners.Cpu(cpuSeed);
        var playerSeed = (_seed * 7919) + _round;
        _playerControl = _corners.RedBotStyle is { } style ? WeaponBot(_corners.PlayerWeapon, _corners.PlayerWeaponStyle, Player, playerSeed, _corners.PlayerWear, _corners.PlayerTwoHanded, _corners.PlayerOffWeapon) ?? new Bots.BoxerBot(style, playerSeed) : _corners.Player?.Invoke(playerSeed);
        // 主審のいる試合は、主審が倒れると規則が無くなるので、始めから包んでおく（攻めてよいかは FighterSense.MayStrikeDowned が決める）。
        var groundFight = !_corners.Referee || _official is not null;
        if (groundFight)
        {
            // レフェリーなし: ボットは倒れた相手への攻め（GroundStrike）を足す。レフェリーありの試合には何も足さない（振る舞いも記録も今のまま）。
            if (!_corners.ExternalBlue && _cpuControl is not (IntentControl or ExternalControl or Bots.PassiveControl))
            {
                _cpuControl = GroundStriking(_cpuControl, Cpu, WithWeaponGround(GroundStyle(_corners.CpuStyle), _corners.CpuWeaponStyle, _corners.CpuWeapon), _corners.CpuWeapon, _corners.CpuTwoHanded, cpuSeed);
            }

            if (_playerControl is not null and not (IntentControl or ExternalControl or Bots.PassiveControl))
            {
                _playerControl = GroundStriking(_playerControl, Player, WithWeaponGround(GroundStyle(_corners.RedBotStyle ?? _corners.PlayerStyle), _corners.PlayerWeaponStyle, _corners.PlayerWeapon), _corners.PlayerWeapon, _corners.PlayerTwoHanded, playerSeed);
            }
        }

        // キャラの脳（パッケージの mind/*.luau）: 教科書と教育のボットを包む。rand() の種はボットの種から（§1.6）。
        // 外から入れる入力（プレイヤー・ホスト・抵抗しない相手）は脳で包まない: 脳はキャラのボットの判断を差し替える物。
        if (_corners.CpuScript is { } cpuScript && _cpuControl is not (IntentControl or ExternalControl or Bots.PassiveControl or StandGuard))
        {
            _cpuControl = Brains.BrainControl.Wrap(_cpuControl, cpuScript, cpuSeed, _corners.CpuMindParams);
        }

        if (_corners.PlayerScript is { } playerScript && _playerControl is not (null or IntentControl or ExternalControl or Bots.PassiveControl or StandGuard))
        {
            _playerControl = Brains.BrainControl.Wrap(_playerControl, playerScript, playerSeed, _corners.PlayerMindParams);
        }

        // 脳（ファイターのスクリプト、docs/plans/LUAU_BRAIN_PLAN.md）: 作った操作元を包む（赤は true）。包みは CarryOver を中へ渡す。
        if (_corners.Mind is { } mind)
        {
            _cpuControl = mind(_cpuControl, false);
            _playerControl = _playerControl is null ? null : mind(_playerControl, true);
        }

        if (previousCpu is not null)
        {
            _cpuControl.CarryOver(previousCpu);
        }

        if (previousPlayer is not null)
        {
            _playerControl?.CarryOver(previousPlayer);
        }

        // 追加の席の操作元（いつもボット）: 武器を握るならその武器のボット、無ければスタイルの BoxerBot。種は席ごと。
        var previousOthers = _otherControls;
        _otherControls = new IFighterControl?[others.Count];
        for (var k = 0; k < others.Count; k++)
        {
            var entrant = others[k];
            var seed = unchecked((_seed * 104729) + ((k + 2) * 7919) + _round);
            IFighterControl control = WeaponBot(entrant.Weapon, entrant.WeaponStyle, _others[k], seed, entrant.Wear, entrant.TwoHanded, entrant.OffWeapon) ?? new Bots.BoxerBot(entrant.Style, seed);
            if (groundFight)
            {
                control = GroundStriking(control, _others[k], WithWeaponGround(GroundStyle(entrant.Style), entrant.WeaponStyle, entrant.Weapon), entrant.Weapon, entrant.TwoHanded, seed);
            }

            if (k < previousOthers.Length && previousOthers[k] is { } previous)
            {
                control.CarryOver(previous);
            }

            _otherControls[k] = control;
        }

        StepProfile.End(StepProfile.Slot.RoundControl, controlStart);
    }

    /// <summary>試合の規則の状態（ゴング・メッセージ・ラウンドの残り・決着）を始めに戻す（L6）。</summary>
    private void ResetRoundRules(float surfaceY)
    {
        ResetSeats(surfaceY);
        _roundOverTimer = 0f;
        LastHit = null;
        _preStepGloveVelocity.Clear();
        _preStepBodies.Clear();
        _hitCooldown.Clear();
        _kickCooldown.Clear();
        _elbowCooldown.Clear();
        _elbowFiltered.Clear();
        _kickFiltered.Clear(); // 世界ごと作り直すので、切った組も消える
        // 試合の始め（入場してから最初のゴングまで）の間 IntroSeconds があれば、ゴングはその後（UpdateMatch）。
        InIntro = Rules is { IntroSeconds: > 0f };
        IntroLeft = InIntro ? Rules!.IntroSeconds : 0f;
        ShowMessage(InIntro ? string.Empty : Rules is null ? "FIGHT!" : "ROUND 1", InIntro ? 0f : 1.5f);
        _startBellPending = !InIntro;
        if (!InIntro)
        {
            Call("HAJIME", FlagSignal.Lowered);
        }

        _suppliedAfterRound.Clear();
        _offSuppliedAfterRound.Clear();
        _supplies.Clear();
        _regrowClock = 0f;
        _stuckTime = 0f;
        RegrowingWhileStuck = false;
        _grazeArmed.Clear();
        MatchRound = 1;
        RoundLeft = Rules?.RoundSeconds ?? 0f;
        RestartMatchClock();
        InBreak = false;
        MatchOver = false;
        Decision = null;
        FinishReason = null;
        ResetPoints();
        _roundFadeIn = _round > 1 ? RoundFadeSeconds : 0f; // 作り直した後は暗いところから明ける（最初のラウンドは暗くしない）
    }

    /// <summary>
    /// 直近の <see cref="Step"/> で鳴ったゴング（ホストの音用。試合には響かない）。ラウンドの始まりは、そのラウンドの最初の <see cref="Step"/> で
    /// <see cref="RoundBell.Start"/>、終わり（K.O.・リングアウト）は終わった <see cref="Step"/> で <see cref="RoundBell.End"/>。
    /// </summary>
    public RoundBell RecentBell
    {
        get => _official is null ? field : RoundBell.None; // 主審のいる試合はゴングを鳴らさず、声で始めて声で終わる
        private set;
    }

    private bool _startBellPending;

    private void ShowMessage(string text, float seconds)
    {
        _roundMessage = text;
        _messageTimer = seconds;
    }

    /// <summary>
    /// 倒れた相手への好み（<c>Ground*</c>）を持つスタイル: コーナーの解決済みのスタイル（名簿のキャラクターなら教育を重ねたもの）、無ければボクサー。
    /// 武器のボット（BoxerBot ではない）にも、そのスタイルの好み（空手の踏みつけなど）を効かせる。名前では引き直さない。
    /// </summary>
    private static Bots.BotStyle GroundStyle(Bots.BotStyle? resolved) => resolved ?? Bots.BotCatalog.Boxer;

    /// <summary>
    /// 武器を握るなら、とどめの経路は武器の教科書（<see cref="Bots.WeaponStyle.Ground"/>。キャラの教育を重ねた物があればそれ）の値。武器の長さ・重さ・握りで合う経路が違うので、
    /// 武器の側に持つ（2026-11-24、退避していた shelf/ground-weapon-finish から移した）。無ければスタイルの値のまま。
    /// </summary>
    private static Bots.BotStyle WithWeaponGround(Bots.BotStyle style, Bots.WeaponStyle? weaponStyle, MiniRing.Weapons.WeaponKind? weapon)
    {
        var textbook = weaponStyle ?? (Bots.WeaponCatalog.HasBot(weapon) ? Bots.WeaponCatalog.Textbook(weapon!.Value) : null);
        return textbook?.Ground is { } ground ? style with { Ground = ground.Validated() } : style;
    }

    /// <summary>ボットに倒れた相手への攻めを足す（武器を握る側は、その武器の長さ・握りで）。</summary>
    private static IFighterControl GroundStriking(IFighterControl bot, Fighter self, Bots.BotStyle style, MiniRing.Weapons.WeaponKind? weapon, bool twoHanded, int seed)
    {
        if (weapon is { } gun && MiniRing.Weapons.Weapon.IsFirearm(gun))
        {
            return bot; // 銃を持つ者は、倒れた相手にも同じ狙いで撃つ（MayStrikeDowned）。込め直しの途中で銃を振り上げさせない
        }

        var tool = Bots.GroundTool.Fist;
        var club = false;
        if (weapon is { } kind && !MiniRing.Weapons.Weapon.IsWorn(kind))
        {
            var length = MiniRing.Weapons.Weapon.TipOf(kind).X - MiniRing.Weapons.Weapon.GripOf(kind).X;
            var spacing = !twoHanded ? 0f : Bots.FormSwordsman.Handles(kind) ? Bots.FormSwordsman.Spacing(kind) : MiniRing.Weapons.Weapon.HandSpacing / self.ArmReach;
            tool = new Bots.GroundTool(length / self.ArmReach, twoHanded, spacing);
            club = MiniRing.Weapons.Weapon.HandlingOf(kind) is MiniRing.Weapons.WeaponKind.WoodenClub or MiniRing.Weapons.WeaponKind.Bat;
        }

        return new Bots.GroundStriker(bot, bot is Bots.BoxerBot boxer ? boxer.Style : style, tool, seed ^ 0x2a2a, club);
    }
}
