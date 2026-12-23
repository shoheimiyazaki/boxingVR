using System.Numerics;
using Aigis.Foundation.Voxels;
using MiniRing.Gimmicks.Kinds;
using MiniRing.Venues;
using MiniRing.Voxels;

namespace MiniRing.Gimmicks.Kinds
{
    /// <summary>
    /// 押し下げる（油圧プレス）: 板は物理のワールドのキネマティックな箱で、体を押す（押し込まれた部位は箱どうしの当たりで下へ押される）。挟まれて動けない部位のボクセルは板に
    /// 食い込む。板の下面より上にボクセルの中心が入ったセルを、<b>応力 = 板の力の上限 ÷ 板が押している面積</b>（面積 = 食い込んだセルの柱の断面の和、全員・全部位）と
    /// そのセルの材質の強さ（<see cref="VoxelMechanics.Strength"/>）で比べる: 応力が強さ以上のセルは潰れて砕け、届かないセルが 1 つでもあれば油圧は押し返されて板は止まる。
    /// 細い物（腕）ほど面積が小さく応力が高いので骨まで断たれ、広く押された胴は柔らかい筋肉・臓器だけが潰れて骨は残る。種類で分けた式は無い。
    /// 潰れた後の骨の断ち・臓器の破壊による死は、拳・武器と同じ道（<see cref="IGimmickHost.Crush"/>）。
    /// </summary>
    internal sealed class PressGimmick : IGimmick, IHazardSource, IGimmickMachine, IGimmickState<PressView>
    {
        public (int Body, Vector3 Half) Machine => (_body, _half);

        /// <summary>板に触れているとみなすセルの深さ（セルの大きさの倍数）: 板の下面から 1.5 セル下まで。接触面の面積は、触れ始めた面全体の柱で数える（食い込んだセルだけだと、触れ始めに面積が極端に小さく応力が跳ね上がる）。</summary>
        private const float TouchCells = 1.5f;

        private readonly IGimmickHost _host;
        private readonly PressState _state;
        private readonly int _body;

        private readonly Vector3 _rest;
        private readonly Vector3 _half;
        private readonly List<PressCrush> _crushes = [];
        private readonly List<Overlap> _overlaps = [];
        private readonly HashSet<long> _columns = [];
        private readonly List<RemovedVoxel> _crushed = [];
        private bool _stalled;
        private float _area;
        private float _stress;

        public PressGimmick(VenuePress press, IGimmickHost host)
        {
            (_host, _state, _half) = (host, new PressState(press), press.HalfVector);
            _rest = host.Origin + press.CenterVector;
            _body = host.World.AddKinematicBox(_rest, _half);
        }

        private readonly record struct Overlap(Fighter Victim, VoxelPart Part, List<int> Cells, float ColumnArea);

        public string Name => _state.Press.Name;

        /// <summary>部品: 板（plate）と、板の上がりきった所（rest）。信号: 予告のランプ（lamp）。</summary>
        public GimmickView View => new(Name, _state.Lamp ? GimmickPhase.Warned : _state.Mode == PressMode.Idle ? GimmickPhase.Idle : GimmickPhase.Active,
            [new GimmickPart("plate", _host.World.GetState(_body).Position, Quaternion.Identity, _half), new GimmickPart("rest", _rest, Quaternion.Identity, _half)],
            new Dictionary<string, float> { ["lamp"] = _state.Lamp ? 1f : 0f });

        /// <summary>この歩で潰れたセル。歩の頭で空にする。</summary>
        public IReadOnlyList<PressCrush> Crushes => _crushes;

        /// <summary>今の様子。</summary>
        public PressView State
        {
            get
            {
                var s = _host.World.GetState(_body);
                return new PressView(_state.Press, s.Position, _half, _state.Mode, _state.Lamp, _stalled, _rest.Y - s.Position.Y, _stress, _area, _state.Clock);
            }
        }

        /// <summary>板を動かす（段階を進め、板の速さを決める。押し止められているかは前の歩の当たりが決めた）。</summary>
        public void BeforeStep(float dt)
        {
            _crushes.Clear();
            var world = _host.World;
            if (!_host.Running)
            {
                world.SetKinematicVelocity(_body, Vector3.Zero, Vector3.Zero); // 板はその高さで止まり、時計も進まない
                return;
            }

            var position = world.GetState(_body).Position;
            world.SetKinematicVelocity(_body, new Vector3(0f, _state.Advance(dt, _rest.Y - position.Y, _stalled), 0f), Vector3.Zero);
            if (_state.WarnStarted)
            {
                _host.Cue(new GimmickCue(Name, PressKind.KindName, position, _state.Press.Warn));
            }
        }

        /// <summary>
        /// プレスの板の下面より上へ中心が入ったセル（板の下の面の中に食い込んだセル）を数え、応力と材質の強さを比べて潰す。
        /// 面積は食い込んだセルの柱の断面の和（柱 = 世界の水平の格子に載るセル。同じ柱の上下は 1 つ）。
        /// </summary>
        public void AfterStep()
        {
            var plate = _host.World.GetState(_body).Position;
            var floor = plate.Y - _half.Y; // 板の下面の高さ
            var top = plate.Y + _half.Y;
            _overlaps.Clear();
            var area = 0f;
            foreach (var fighter in _host.Fighters)
            {
                if (fighter.Voxels is not { } body)
                {
                    continue;
                }

                foreach (var part in body.Parts)
                {
                    if (Gather(part, plate, floor, top) is { } overlap)
                    {
                        _overlaps.Add(overlap with { Victim = fighter });
                        area += overlap.ColumnArea;
                    }
                }
            }

            _area = area;
            if (_overlaps.Count == 0)
            {
                _stalled = false;
                _stress = 0f;
                return;
            }

            var stress = _state.Press.MaxForce / MathF.Max(area, 1e-6f);
            _stress = stress;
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
                    var strongest = _crushed.Max(c => grid.Palette[c.Material].MechanicsOrDefault.Strength);
                    var fatal = _host.Crush(new CrushedCells(Name, stress * _crushed.Count * grid.CellSize.X * grid.CellSize.Y * grid.CellSize.Z, victim, part, _crushed, plate, PressKind.KindName));
                    _crushes.Add(new PressCrush(Name, victim, part.Kind, _crushed.Count, stress, strongest, fatal));
                }
            }

            _stalled = stalled;
        }

        /// <summary>板の下の面に食い込んだセル（中心が板の下面と上面の間・板の水平の広がりの中）を集める。無ければ null。</summary>
        private Overlap? Gather(VoxelPart part, Vector3 plate, float floor, float top)
        {
            var body = part.Body;
            var state = _host.World.GetState(body.BodyId);
            var (boxCenter, boxHalf) = body.ColliderBox;
            var reach = boxHalf.Length() + 0.02f; // 部位の箱を覆う球（外れる部位を速く捨てる）
            var center = state.Position + Vector3.Transform(boxCenter, state.Orientation);
            if (MathF.Abs(center.X - plate.X) > _half.X + reach || MathF.Abs(center.Z - plate.Z) > _half.Z + reach || center.Y - reach > top || center.Y + reach < floor)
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
                    (k & 1) == 0 ? plate.X - _half.X : plate.X + _half.X,
                    (k & 2) == 0 ? floor : top,
                    (k & 4) == 0 ? plate.Z - _half.Z : plate.Z + _half.Z);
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
                        if (world.Y < floor - touch || world.Y > top || MathF.Abs(world.X - plate.X) > _half.X || MathF.Abs(world.Z - plate.Z) > _half.Z)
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

        public void Forecast(HazardSink into) => Forecast(State, into);

        /// <summary>先読み: 板の周期（見えているランプ・高さ・段階）を進めた板の箱。押し止められる動きは先読みしない。</summary>
        internal static void Forecast(in PressView press, HazardSink into)
        {
            var rest = press.Center.Y + press.Depth; // 上がりきった板の中心の高さ
            var depth = press.Depth;
            var mode = press.Mode;
            var wait = mode switch
            {
                PressMode.Idle => TimeToFire(press),
                PressMode.Dwelling => press.Press.Dwell, // 止まっていた長さは見えない: 全部これからとみなす（危ない側）
                _ => 0f,
            };
            for (var k = 0; k <= HazardField.ForecastSteps; k++)
            {
                into.Near(new Vector3(press.Center.X, rest - depth, press.Center.Z), press.Half, Quaternion.Identity, 0f, HazardField.Soon(k * HazardField.ForecastStep));
                (mode, depth, wait) = AdvancePlate(press.Press, mode, depth, wait, HazardField.ForecastStep);
            }
        }

        /// <summary>上がりきって待つ板が、次に下り始めるまでの時間 [s]（予告のランプが点いていればその残り、そうでなければ次の周期の予告の後）。</summary>
        private static float TimeToFire(PressView press) =>
            press.Lamp ? press.Press.Warn - press.Clock : press.Press.Period - press.Clock + press.Press.Warn;

        /// <summary>板の動きを 1 刻み進める（<see cref="PressState"/> と同じ周期: 待つ → 下りる → 底で止まる → 上がる。押し止められる動きは先読みしない）。</summary>
        private static (PressMode Mode, float Depth, float Wait) AdvancePlate(VenuePress p, PressMode mode, float depth, float wait, float dt)
        {
            switch (mode)
            {
                case PressMode.Idle:
                    wait -= dt;
                    return wait <= 0f ? (PressMode.Descending, depth, 0f) : (mode, depth, wait);
                case PressMode.Descending:
                    depth += p.DownSpeed * dt;
                    return depth >= p.Stroke ? (PressMode.Dwelling, p.Stroke, p.Dwell) : (mode, depth, wait);
                case PressMode.Dwelling:
                    wait -= dt;
                    return wait <= 0f ? (PressMode.Rising, depth, 0f) : (mode, depth, wait);
                default:
                    depth -= p.UpSpeed * dt;
                    return depth <= 0f ? (PressMode.Idle, 0f, p.Period) : (mode, depth, wait);
            }
        }
    }
}

namespace MiniRing
{
    /// <summary>プレスが 1 歩で潰したもの: どのプレスが・誰の・どの部位の・何セルを・どれだけの応力で。<paramref name="MaxStrength"/> は潰れたセルの材質の強さのうち最大 [Pa]（応力 <paramref name="Stress"/> 以下のはず: 潰れる条件そのもの）。</summary>
    public readonly record struct PressCrush(string Press, Fighter Victim, BodyPartKind Part, int Cells, float Stress, float MaxStrength, bool Fatal);

    /// <summary>プレス 1 台の今の様子（描画・試験用）: 板の中心・大きさ、段階、予告のランプ、押し止められているか、下りた深さ、応力 [Pa]、押している面積 [m²]、周期の中の時刻 [s]（ボットの先読み用）。</summary>
    public readonly record struct PressView(VenuePress Press, Vector3 Center, Vector3 Half, PressMode Mode, bool Lamp, bool Stalled, float Depth, float Stress, float Area, float Clock = 0f);

    /// <summary>置いたプレスの様子を試合から読む（試験・研究の道具用）。</summary>
    public static class PressReadout
    {
        extension(BoxingGame game)
        {
            /// <summary>プレスの今の様子（会場にプレスが無ければ空）。</summary>
            public IReadOnlyList<PressView> Presses => game.GimmickStates<PressView>();

            /// <summary>この歩で潰れたセル。</summary>
            public IReadOnlyList<PressCrush> PressCrushes => [.. game.Gimmicks.OfType<PressGimmick>().SelectMany(p => p.Crushes)];
        }
    }
}
