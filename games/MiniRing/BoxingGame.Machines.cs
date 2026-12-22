using System.Numerics;
using Aigis.Foundation.Voxels;
using MiniRing.Venues;
using MiniRing.Voxels;

namespace MiniRing;

/// <summary>
/// 会場の動く物（docs/plans/STAGES_PLAN.md 段 S1b）: ベルトコンベア（動く床）と周期で下りる油圧プレス。どちらも会場のファイルの値（<see cref="Venue.Presses"/>・
/// <see cref="VenuePiece.Belt"/>）だけで決まり、コードに会場の名前・体の部位・「挟まれたら死ぬ」のような分岐は無い。
/// <para>
/// <b>ベルト</b>: 床の面が動く速さ vb。上に乗った足（部位の箱）は、動かない床の摩擦（物理が解く）の代わりに、ベルトとの相対速度で決まる摩擦を受ける:
/// 物理が解いた摩擦の力積のうちベルトに沿う分を取り消し、クーロンの法則（上限 μ × 垂直抗力の力積）でベルトの速さへ引く。
/// 意識のはっきりした体は運ばれた分を踏み返して立ち位置を保ち（<see cref="Brace"/>）、意識が薄れるほど踏み返せずに運ばれる。気を失って倒れた体は、ベルトの速さで運ばれる。
/// </para>
/// <para>
/// <b>プレス</b>: 板は物理のワールドのキネマティックな箱で、体を押す（押し込まれた部位は箱どうしの当たりで下へ押される）。挟まれて動けない部位のボクセルは板に
/// 食い込む。板の下面より上にボクセルの中心が入ったセルを、<b>応力 = 板の力の上限 ÷ 板が押している面積</b>（面積 = 食い込んだセルの柱の断面の和、全員・全部位）と
/// そのセルの材質の強さ（<see cref="VoxelMechanics.Strength"/>）で比べる: 応力が強さ以上のセルは潰れて砕け、届かないセルが 1 つでもあれば油圧は押し返されて板は止まる。
/// 細い物（腕）ほど面積が小さく応力が高いので骨まで断たれ、広く押された胴は柔らかい筋肉・臓器だけが潰れて骨は残る。種類で分けた式は無い。
/// 潰れた後の骨の断ち・臓器の破壊による死は、拳・武器と同じ道（<see cref="BreakBone"/>・<c>DeathCause</c>）。
/// </para>
/// </summary>
public sealed partial class BoxingGame
{
    private sealed class PressRuntime(PressState state, int body, Vector3 rest, Vector3 half)
    {
        public PressState State { get; } = state;
        public int Body { get; } = body;
        public Vector3 Rest { get; } = rest;
        public Vector3 Half { get; } = half;
        public bool Stalled { get; set; }
        public float Area { get; set; }
        public float Stress { get; set; }
    }

    private readonly record struct BeltPiece(string Name, Vector3 Center, Vector3 Half, Quaternion Inverse, Vector2 Velocity, float Top);

    private readonly List<PressRuntime> _presses = [];
    private readonly List<BeltPiece> _belts = [];
    private readonly List<PressCrush> _pressCrushes = [];

    /// <summary>この歩で潰れたセル（会場のプレス）。試験・観戦用。歩の頭で空にする。</summary>
    public IReadOnlyList<PressCrush> PressCrushes => _pressCrushes;

    /// <summary>プレスの今の様子（描画・試験用。会場にプレスが無ければ空）。</summary>
    public IReadOnlyList<PressView> Presses => _presses.ConvertAll(p => ViewOf(p));

    /// <summary>プレスの予告が始まった（ブザーを鳴らす印。1 周期に 1 回）。</summary>
    public event Action<PressView>? PressWarned;

    private PressView ViewOf(PressRuntime p)
    {
        var s = _world.GetState(p.Body);
        var depth = p.Rest.Y - s.Position.Y;
        return new PressView(p.State.Press, s.Position, p.Half, p.State.Mode, p.State.Lamp, p.Stalled, depth, p.Stress, p.Area, p.State.Clock);
    }

    /// <summary>会場の動く物を作る（ラウンドごとの世界づくりの後。部品の位置はリングの面の中心 <paramref name="surface"/> から）。</summary>
    private void BuildMachines(Venue? venue, Vector3 surface)
    {
        _presses.Clear();
        _belts.Clear();
        BeltSeconds = 0f;
        if (venue is null)
        {
            return;
        }

        foreach (var piece in venue.Pieces.Where(p => p.Solid && p.Belt is not null))
        {
            var center = surface + piece.CenterVector;
            _belts.Add(new BeltPiece(piece.Name, center, piece.HalfVector, Quaternion.Conjugate(piece.Orientation),
                piece.BeltVelocity, center.Y + piece.HalfVector.Y));
        }

        foreach (var press in venue.Presses ?? [])
        {
            var rest = surface + press.CenterVector;
            var body = _world.AddKinematicBox(rest, press.HalfVector);
            _presses.Add(new PressRuntime(new PressState(press), body, rest, press.HalfVector));
        }
    }

    /// <summary>歩の前: プレスの板を動かす（段階を進め、板の速さを決める。押し止められているかは前の歩の当たりが決めた）。</summary>
    private void AdvanceMachines(float dt)
    {
        _pressCrushes.Clear();
        if (!MachinesRunning)
        {
            foreach (var press in _presses)
            {
                _world.SetKinematicVelocity(press.Body, Vector3.Zero, Vector3.Zero); // 板はその高さで止まり、時計も進まない
            }

            return;
        }

        foreach (var press in _presses)
        {
            var depth = press.Rest.Y - _world.GetState(press.Body).Position.Y;
            var velocity = press.State.Advance(dt, depth, press.Stalled);
            _world.SetKinematicVelocity(press.Body, new Vector3(0f, velocity, 0f), Vector3.Zero);
            if (press.State.WarnStarted)
            {
                PressWarned?.Invoke(ViewOf(press));
            }
        }
    }

    /// <summary>歩の後: ベルトの摩擦と、プレスに挟まれたボクセルの潰れ。</summary>
    private void ResolveMachines(float dt)
    {
        if (_belts.Count > 0 && MachinesRunning)
        {
            ResolveBelts(dt);
        }

        foreach (var press in _presses)
        {
            ResolvePress(press);
        }
    }

    // ── ベルトコンベア ──

    private BeltPiece? BeltAt(Vector3 point)
    {
        foreach (var belt in _belts)
        {
            var local = Vector3.Transform(point - belt.Center, belt.Inverse);
            if (MathF.Abs(local.X) <= belt.Half.X + _tuning.SupportContactGap && MathF.Abs(local.Z) <= belt.Half.Z + _tuning.SupportContactGap
                && point.Y <= belt.Top + _tuning.SupportContactGap + GroundReach && point.Y >= belt.Top - GroundReach)
            {
                return belt;
            }
        }

        return null;
    }

    /// <summary>会場の機械（ベルト・プレス）が動いているか: ラウンドの間と決着の後。始めの挨拶・ラウンドの間の休み・生成直後の助走では止まり、ゴングで動き出す。</summary>
    public bool MachinesRunning => !_settling && !InIntro && !InBreak;

    /// <summary>ベルトが動いていた時間 [s]（描画で、ベルトの桟を速さ × この時間だけ進める。試合の計算には使わない）。</summary>
    public float BeltSeconds { get; private set; }

    /// <summary>ベルトの今の様子（描画用。会場にベルトが無ければ空）。</summary>
    public IReadOnlyList<BeltView> Belts => _belts.ConvertAll(b => new BeltView(b.Name, b.Center, b.Half, Quaternion.Conjugate(b.Inverse), new Vector3(b.Velocity.X, 0f, b.Velocity.Y), BeltSeconds));

    /// <summary>足元 <paramref name="p"/> の床の面が動く速さ [m/s]（水平。動かない床・止まったベルトは 0）。</summary>
    private Vector3 FloorVelocity(Vector3 p)
    {
        if (_belts.Count == 0 || !MachinesRunning)
        {
            return Vector3.Zero;
        }

        return BeltAt(p with { Y = Terrain.StandHeight(p) }) is { } belt ? new Vector3(belt.Velocity.X, 0f, belt.Velocity.Y) : Vector3.Zero;
    }

    /// <summary>
    /// 動く床の上で立ち位置を保つ踏み返し: 立っている体は、足の下の床が動く速さのうち <see cref="FighterTuning.BeltBraceShare"/> だけ、歩く目標を逆へ足す（動く歩道の上で同じ所に立とうとする人の歩き）。
    /// 自分が運ばれていると感じて踏み返すのは平衡の感覚なので、意識が薄れた分（<see cref="Fighter.Faintness"/>）だけ連続に弱まり、薄れきると踏み返さずに運ばれる。
    /// どの入力元（ボット・コントローラ・VR・審判の指示）の指令にも同じ 1 つが掛かる。動く床が無ければ指令はそのまま。
    /// </summary>
    private FighterCommand Brace(Fighter fighter, FighterCommand command)
    {
        if (_belts.Count == 0 || fighter.State != FighterState.Standing || fighter.IsDead)
        {
            return command;
        }

        var flow = FloorVelocity(fighter.PelvisPosition);
        return flow == Vector3.Zero ? command : command with { MoveWorld = command.MoveWorld - (flow * (_tuning.BeltBraceShare * (1f - fighter.Faintness) / _tuning.WalkSpeed)) };
    }

    private readonly List<int> _beltParts = [];
    private readonly List<Aigis.Physics.ContactForce> _beltContacts = [];

    /// <summary>
    /// ベルトの上の物を運ぶ: 体につながった部位は 1 人分をまとめて、ちぎれた部位と床に落ちた武器・物は 1 つずつ（<see cref="CarryOnBelt"/>）。
    /// </summary>
    private void ResolveBelts(float dt)
    {
        BeltSeconds += dt;
        foreach (var fighter in Fighters)
        {
            _beltParts.Clear();
            foreach (var id in fighter.AllParts)
            {
                if (!fighter.IsDetachedPart(id))
                {
                    _beltParts.Add(id);
                }
            }

            CarryOnBelt(fighter.TotalMass, dt);
            foreach (var id in fighter.AllParts)
            {
                if (fighter.IsDetachedPart(id))
                {
                    CarryAlone(id, dt);
                }
            }
        }

        foreach (var weapon in _weapons)
        {
            if (HolderOf(weapon) is null)
            {
                CarryAlone(weapon.Body.BodyId, dt);
            }
        }
    }

    private void CarryAlone(int body, float dt)
    {
        _beltParts.Clear();
        _beltParts.Add(body);
        CarryOnBelt(_world.GetMass(body), dt);
    }

    /// <summary>
    /// <see cref="_beltParts"/>（合わせて質量 <paramref name="mass"/>）に、ベルトとの相対速度で決まる摩擦を与える: 物理の解いた床の摩擦の力積のうちベルトに沿う分を取り消し、
    /// 垂直抗力の力積 × <see cref="FighterTuning.BeltFriction"/>（クーロンの上限）を、ベルトの速さとの差で飽和させた向きに加える。
    /// </summary>
    private void CarryOnBelt(float mass, float dt)
    {
        // ベルトに触れている接触（足・膝・手…）を集める。体は床からの支え（ホバー: docs/DEBT.md「体を支える力」）で浮いていて足の垂直抗力が体重より小さいので、
        // 摩擦の荷重は、読んだ垂直抗力の力積と、体重の力積 M g dt を接触の数で分けた分の大きいほうにする（床に立つ体は体重を床に預ける）。
        _beltContacts.Clear();
        foreach (var contact in _world.ContactForcesOn(_beltParts))
        {
            if (contact.StaticB && contact.Normal.Y >= 0.5f && _beltParts.Contains(contact.A) && BeltAt(contact.Point) is not null)
            {
                _beltContacts.Add(contact);
            }
        }

        var weightShare = _beltContacts.Count == 0 ? 0f : mass * MathF.Abs(_world.Gravity.Y) * dt / _beltContacts.Count;
        foreach (var contact in _beltContacts)
        {
            var belt = BeltAt(contact.Point)!.Value;
            var speed = belt.Velocity.Length();
            if (speed < 1e-6f)
            {
                continue;
            }

            var along = new Vector3(belt.Velocity.X, 0f, belt.Velocity.Y) / speed;
            var readNormal = MathF.Max(0f, Vector3.Dot(contact.Impulse, contact.Normal));
            var normalImpulse = MathF.Max(weightShare, readNormal);
            var friction = contact.Impulse - (readNormal * contact.Normal);
            var v = _world.GetState(contact.A).LinearVelocity;
            var slip = speed - Vector3.Dot(v, along); // ベルトの速さに対する、足の遅れ（正ならベルトのほうが速い）
            var drag = _tuning.BeltFriction * normalImpulse * Math.Clamp(slip / _tuning.BeltSlipSpeed, -1f, 1f);
            _world.ApplyLinearImpulse(contact.A, along * (drag - Vector3.Dot(friction, along)));
        }
    }

    // ── 油圧プレス ──

    /// <summary>板に触れているとみなすセルの深さ（セルの大きさの倍数）: 板の下面から 1.5 セル下まで。接触面の面積は、触れ始めた面全体の柱で数える（食い込んだセルだけだと、触れ始めに面積が極端に小さく応力が跳ね上がる）。</summary>
    private const float TouchCells = 1.5f;

    private readonly record struct Overlap(Fighter Victim, VoxelPart Part, List<int> Cells, float ColumnArea);

    private readonly List<Overlap> _overlaps = [];
    private readonly HashSet<long> _columns = [];
    private readonly List<RemovedVoxel> _crushed = [];

    /// <summary>
    /// プレスの板の下面より上へ中心が入ったセル（板の下の面の中に食い込んだセル）を数え、応力と材質の強さを比べて潰す。
    /// 面積は食い込んだセルの柱の断面の和（柱 = 世界の水平の格子に載るセル。同じ柱の上下は 1 つ）。
    /// </summary>
    private void ResolvePress(PressRuntime press)
    {
        var plate = _world.GetState(press.Body).Position;
        var floor = plate.Y - press.Half.Y; // 板の下面の高さ
        var top = plate.Y + press.Half.Y;
        _overlaps.Clear();
        var area = 0f;
        foreach (var fighter in Fighters)
        {
            if (fighter.Voxels is not { } body)
            {
                continue;
            }

            foreach (var part in body.Parts)
            {
                if (Gather(press, part, plate, floor, top) is { } overlap)
                {
                    _overlaps.Add(overlap with { Victim = fighter });
                    area += overlap.ColumnArea;
                }
            }
        }

        press.Area = area;
        if (_overlaps.Count == 0)
        {
            press.Stalled = false;
            press.Stress = 0f;
            return;
        }

        var stress = press.State.Press.MaxForce / MathF.Max(area, 1e-6f);
        press.Stress = stress;
        var stalled = false;
        foreach (var (victim, part, cells, _) in _overlaps)
        {
            var grid = part.Body.Grid;
            _crushed.Clear();
            foreach (var index in cells)
            {
                if (grid.MaterialAt(index) is var material && material != 0 && grid.Palette[material].MechanicsOrDefault.Strength <= stress)
                {
                    grid.Break(index, _crushed);
                }
                else if (grid.MaterialAt(index) != 0)
                {
                    stalled = true; // 強さに届かない材質を押している: 油圧は押し返される
                }
            }

            if (_crushed.Count > 0)
            {
                Crushed(press, victim, part, plate, stress);
            }
        }

        press.Stalled = stalled;
    }

    /// <summary>板の下の面に食い込んだセル（中心が板の下面と上面の間・板の水平の広がりの中）を集める。無ければ null。</summary>
    private Overlap? Gather(PressRuntime press, VoxelPart part, Vector3 plate, float floor, float top)
    {
        var body = part.Body;
        var state = _world.GetState(body.BodyId);
        var (boxCenter, boxHalf) = body.ColliderBox;
        var reach = boxHalf.Length() + 0.02f; // 部位の箱を覆う球（外れる部位を速く捨てる）
        var center = state.Position + Vector3.Transform(boxCenter, state.Orientation);
        if (MathF.Abs(center.X - plate.X) > press.Half.X + reach || MathF.Abs(center.Z - plate.Z) > press.Half.Z + reach || center.Y - reach > top || center.Y + reach < floor)
        {
            return null;
        }

        var grid = body.Grid;
        var toWorld = body.GridToWorld(state);
        var (nx, ny, nz) = grid.Dimensions;
        var cell = grid.CellSize;
        // 板の範囲（水平の広がり × 下面〜上面）の角を格子の座標へ移して、見るセルの範囲を絞る。
        var low = new Vector3(float.PositiveInfinity);
        var high = new Vector3(float.NegativeInfinity);
        for (var k = 0; k < 8; k++)
        {
            var corner = new Vector3(
                (k & 1) == 0 ? plate.X - press.Half.X : plate.X + press.Half.X,
                (k & 2) == 0 ? floor : top,
                (k & 4) == 0 ? plate.Z - press.Half.Z : plate.Z + press.Half.Z);
            var local = body.WorldToGrid(corner);
            low = Vector3.Min(low, local);
            high = Vector3.Max(high, local);
        }

        int Cell(float value, float half, float size, int count) => Math.Clamp((int)MathF.Floor((value + half) / size), 0, count - 1);
        var (x0, x1) = (Cell(low.X, grid.HalfExtents.X, cell.X, nx), Cell(high.X, grid.HalfExtents.X, cell.X, nx));
        var (y0, y1) = (Cell(low.Y, grid.HalfExtents.Y, cell.Y, ny), Cell(high.Y, grid.HalfExtents.Y, cell.Y, ny));
        var (z0, z1) = (Cell(low.Z, grid.HalfExtents.Z, cell.Z, nz), Cell(high.Z, grid.HalfExtents.Z, cell.Z, nz));
        var columnSize = MathF.Min(cell.X, MathF.Min(cell.Y, cell.Z));
        List<int>? cells = null;
        var touching = false;
        var touch = TouchCells * MathF.Max(cell.X, MathF.Max(cell.Y, cell.Z)); // 板に触れているとみなす深さ（面積を数えるだけ。潰すのは食い込んだセル）
        _columns.Clear();
        for (var z = z0; z <= z1; z++)
        {
            for (var y = y0; y <= y1; y++)
            {
                for (var x = x0; x <= x1; x++)
                {
                    if (grid.At(x, y, z) == 0)
                    {
                        continue;
                    }

                    var world = Vector3.Transform(grid.CellCenter(x, y, z), toWorld);
                    if (world.Y < floor - touch || world.Y > top || MathF.Abs(world.X - plate.X) > press.Half.X || MathF.Abs(world.Z - plate.Z) > press.Half.Z)
                    {
                        continue;
                    }

                    if (world.Y >= floor)
                    {
                        (cells ??= []).Add(grid.Index(x, y, z)); // 板の下面より上へ中心が入った: 潰す候補
                    }

                    touching = true;
                    _columns.Add(((long)MathF.Floor(world.X / columnSize) << 32) ^ (uint)(int)MathF.Floor(world.Z / columnSize));
                }
            }
        }

        return touching ? new Overlap(null!, part, cells ?? [], _columns.Count * columnSize * columnSize) : null;
    }

    /// <summary>潰れたセルの後始末: 部位の箱を残ったセルへ合わせ、砕けた欠片を横へ絞り出し、骨が断たれたら先を落とし、臓器が壊れたら死なせる（拳・武器と同じ道）。</summary>
    private void Crushed(PressRuntime press, Fighter victim, VoxelPart part, Vector3 plate, float stress)
    {
        var body = part.Body;
        body.UpdateMass();
        var state = _world.GetState(body.BodyId);
        var outward = state.Position - plate;
        outward.Y = 0f;
        outward = outward.LengthSquared() > 1e-8f ? Vector3.Normalize(outward) : Vector3.UnitX;
        _chips.Clear();
        _chunks.Clear();
        var strength = Math.Clamp(_crushed.Count / 80f, 0.15f, 1f);
        AddChips(body, _crushed, outward, Vector3.Zero, _tuning.ChipSpeed * (0.5f + (1.3f * strength)));
        SpawnDebris(_chips, state.Position, outward, strength, attacker: null, recoil: Vector3.Zero);
        SpawnChunks(_chunks, Vector3.Zero);
        var fatal = false;
        if (victim.Voxels is { } voxels)
        {
            if (part.FragmentOf is null && voxels.BreakIfSevered(body.BodyId) is { } broken)
            {
                BreakBone(victim, broken, 1f, "press");
            }

            if (!victim.IsDead && voxels.DeathCause() is { } cause)
            {
                victim.Die(cause);
                fatal = true;
            }
        }

        var grains = new ShatterGrain[_crushed.Count];
        for (var i = 0; i < grains.Length; i++)
        {
            grains[i] = new ShatterGrain(_crushed[i].Material, MathF.Min(0.3f, (i * 0.0035f) + (0.002f * (1f + Jitter()))));
        }

        _recentShatters.Add(new ShatterEvent(state.Position, grains, fatal));
        _pressCrushes.Add(new PressCrush(press.State.Press.Name, victim, part.Kind, _crushed.Count, stress, _crushed.Max(c => body.Grid.Palette[c.Material].MechanicsOrDefault.Strength), fatal));
    }
}

/// <summary>プレスが 1 歩で潰したもの: どのプレスが・誰の・どの部位の・何セルを・どれだけの応力で。<paramref name="MaxStrength"/> は潰れたセルの材質の強さのうち最大 [Pa]（応力 <paramref name="Stress"/> 以下のはず: 潰れる条件そのもの）。</summary>
public readonly record struct PressCrush(string Press, Fighter Victim, BodyPartKind Part, int Cells, float Stress, float MaxStrength, bool Fatal);

/// <summary>ベルト 1 本の今の様子（描画用）: 部品の名前・箱（中心・半分の大きさ・向き）・上面の速さ [m/s]・動いていた時間 [s]。</summary>
public readonly record struct BeltView(string Name, Vector3 Center, Vector3 Half, Quaternion Orientation, Vector3 Velocity, float Seconds);

/// <summary>プレス 1 台の今の様子（描画・試験用）: 板の中心・大きさ、段階、予告のランプ、押し止められているか、下りた深さ、応力 [Pa]、押している面積 [m²]、周期の中の時刻 [s]（ボットの先読み用）。</summary>
public readonly record struct PressView(VenuePress Press, Vector3 Center, Vector3 Half, PressMode Mode, bool Lamp, bool Stalled, float Depth, float Stress, float Area, float Clock = 0f);
