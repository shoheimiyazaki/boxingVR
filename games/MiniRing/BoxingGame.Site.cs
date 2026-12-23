using System.Numerics;
using Aigis.Physics;
using MiniRing.Materials;
using MiniRing.Venues;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>
/// 解体現場の備え付け（docs/plans/STAGES_PLAN.md 段 S1c、§10.2 の 2）: クレーンから吊った鉄球と、壊せる壁。どちらも会場のファイルの値
/// （<see cref="Venue.Swings"/>・<see cref="Venue.Walls"/>）だけで決まり、コードに会場の名前・「鉄球に当たったら」のような分岐は無い。
/// <para>
/// <b>鉄球と壁はボクセルの物</b>（<see cref="Weapon"/> の備え付け: <see cref="Weapon.IsFixture"/>）で、体・ほかの物とは武器・拾える物と同じボクセルの当たり
/// （運動量の受け渡しと、応力と材質の強さで潰れる。§1.5: 一つの現象には一つのモデル）で触れる。つながりの切れた壁の塊は、折れた武器と同じ道
/// （<c>SplitDisconnectedWeapons</c>）で別の剛体になって落ち、床に残る。
/// </para>
/// <para>
/// <b>鉄球</b>は、吊り点の動かない（キネマティックな）点と長さ L の玉継手でつながった剛体で、重力で振り子として振れる（周期は 2π√(L/g) から出る）。
/// <b>クレーンの運転</b>: 振りのエネルギー E（運動 ＋ 位置、いちばん低い所から）が、保つ振れ幅のエネルギー E* = m g L (1 − cos A) より小さければ足し、
/// 大きければ抜く。足す仕事率は (E* − E) / (<see cref="SwingEnergyBand"/> E*) を ±1 に飽和させた割合 × モーターの上限 <see cref="VenueSwing.Power"/>、
/// 向きは振る向き（<see cref="VenueSwing.Direction"/>）の速さに沿う（力 = 仕事率 × 速さ /（速さ² ＋ <see cref="SwingDriveSpeed"/>²）: 止まりぎわで力が発散しない）。
/// 当たって振る面から外れた横の揺れは、同じモーターの上限で抜く（実物のクレーンの横揺れ止め。力 = −上限 × 横の速さ /（横の速さ² ＋ 同じやわらげ²））。実物のクレーンは吊り点を横へ動かして振るが、
/// ここでは球へ直接足す近道（docs/DEBT.md「解体現場」）。
/// </para>
/// </summary>
public sealed partial class BoxingGame
{
    /// <summary>
    /// 鉄球の吊り具（玉継手）のばねの固さ [Hz]（物理の質量で割ったばね）。8.9 Hz の既定では 500 kg 級の球が振れるたびに吊り具が数 cm 伸び縮みしたので、
    /// ワイヤーとして伸びない側（歩 240 Hz の 1/8）にした。
    /// </summary>
    private const float SwingCableFrequency = 30f;

    /// <summary>壁の足元の留め（溶接の継手）のばねの固さ [Hz]: 吊り具と同じ、歩 240 Hz の 1/8（数 t の壁が鉄球に押されても mm しか動かない）。</summary>
    private const float WallFootingFrequency = 30f;

    /// <summary>振りのエネルギーの差がこの割合（保つエネルギーに対して）で、クレーンのモーターが上限まで出す（差が小さいほど弱く足す・抜く）。</summary>
    private const float SwingEnergyBand = 0.1f;

    /// <summary>クレーンが力を出すときの速さのやわらげ [m/s]（力 = 仕事率 × v /(v² + これ²)）: 振りの端で速さ 0 に近づいても力は 仕事率 /(2 × これ) まで。</summary>
    private const float SwingDriveSpeed = 0.5f;

    /// <summary>
    /// クレーンがフックを横へずらせる幅 [m]: 球を横へ押す力の上限は、吊り具が傾いた分の重力の横の成分 m g × これ / L（L = 5 m・1400 kg で約 1.4 kN）。
    /// 球を壁へ押し当て続ける力はこれまで（振りは共振で少しずつ大きくする）。
    /// </summary>
    private const float SwingHookTravel = 0.5f;

    private sealed class SwingRuntime(VenueSwing swing, Weapon ball, int anchor, Vector3 pivot, Vector3 hook)
    {
        public VenueSwing Swing { get; } = swing;
        public Weapon Ball { get; } = ball;
        public int Anchor { get; } = anchor;

        /// <summary>吊り点の今の位置と速さ（クレーンが旋回しなければ動かない）、振る向き（旋回と一緒に回る）。</summary>
        public Vector3 Pivot { get; set; } = pivot;
        public Vector3 PivotVelocity { get; set; }
        public Vector3 Along { get; set; } = swing.DirectionVector;

        /// <summary>旋回の始めの吊り点と、今の角 [度]・何番目の行き先か・着いてから待った長さ [s]。</summary>
        public Vector3 Home { get; } = pivot;
        public float Yaw { get; set; }
        public int Heading { get; set; }
        public float Waited { get; set; }

        /// <summary>吊り具が球に付く点（球の座標）。</summary>
        public Vector3 Hook { get; } = hook;
    }

    private readonly List<SwingRuntime> _swings = [];
    private readonly List<Weapon> _walls = [];

    /// <summary>壁・床の板ごとの、足元の留め（溶接）の継手。切れたら（<see cref="Venues.VenueWall.Bond"/> が mortar）板は支えを離れて落ちる。</summary>
    private readonly List<int> _wallWelds = [];

    /// <summary>試験用: 壁・床の板ごとの足元の留めの継手の番号（<see cref="Walls"/> と同じ並び）。</summary>
    internal IReadOnlyList<int> WallWelds => _wallWelds;

    /// <summary>鉄球の今の様子（描画・試験・ボットの読み）。会場に鉄球が無ければ空。</summary>
    public IReadOnlyList<SwingView> Swings => _swings.ConvertAll(ViewOf);

    /// <summary>会場の壁（作ったときの板。壊れて落ちた塊は <see cref="Weapons"/> に入る）。</summary>
    public IReadOnlyList<Weapon> Walls => _walls;

    private SwingView ViewOf(SwingRuntime s)
    {
        var state = _world.GetState(s.Ball.Body.BodyId);
        return new SwingView(s.Swing, s.Pivot, state.Position, state.LinearVelocity, _world.GetMass(s.Ball.Body.BodyId), s.Swing.Radius, SwingEnergy(s), s.PivotVelocity, s.Yaw);
    }

    /// <summary>
    /// 会場の壁と鉄球を置く（選手と拾える物の後）。壁は床の上に立てた板、鉄球は始めの角で止めた所から放す。吊り点は誰とも当たらない点。
    /// </summary>
    private void BuildSite(Venue? venue, Vector3 surface)
    {
        _swings.Clear();
        _walls.Clear();
        _wallWelds.Clear();
        _hazards = null;
        Terrain.Breakable = null;
        BuildCollapse(null, surface);
        if (venue is null)
        {
            return;
        }

        foreach (var wall in venue.Walls ?? [])
        {
            var grid = SiteShapes.Wall(wall.HalfVector, wall.Cell, wall.MaterialIndex);
            var weapon = Weapon.CreateFixture(_world, WeaponKind.Wall, grid, surface + wall.CenterVector, wall.Orientation);
            Track(weapon);
            // 壁の足元は床に留まっている（目地・差し筋で床の版とつながる）: 動かない点へ固く留める。削れてつながりの切れた塊だけが落ちる
            // （残る側は足元につながった塊: FootingOf）。留めは切れない近道（docs/DEBT.md「解体現場」）。
            var footing = _world.AddKinematicSphere(surface + wall.CenterVector, 0.05f);
            _world.SetCollisionEnabled(footing, false);
            var weld = _world.AddWeld(footing, weapon.Body.BodyId, WallFootingFrequency, 1f);
            if (wall.Bond == "mortar")
            {
                // 留めはモルタルの目地: 支えに載っている面（水平の断面 2 Hx × 2 Hz）× モルタルの引張の強さを越える力で切れる（切れた板は支えを離れて落ちる）。
                _world.MakeBreakable(weld, 4f * wall.Half[0] * wall.Half[2] * MaterialTable.Mortar.Tensile!.Value);
            }

            _walls.Add(weapon);
            _wallWelds.Add(weld);
        }

        BuildCollapse(venue.Collapse, surface);

        // 壁・床の板は足の下の面でもある（Terrain の壊れる面: 削り切れた・離れた板は面を失い、そこから下へ落ちる）。
        Terrain.Breakable = _walls.Count + _loads.Count > 0 ? new WallSurfaces(this, _world, _walls, _wallWelds) : null;

        foreach (var swing in venue.Swings ?? [])
        {
            var grid = SiteShapes.Ball(swing.Radius, swing.Cell);
            var center = surface + swing.StartCenter;
            var pivot = surface + swing.PivotVector;
            var ball = Weapon.CreateFixture(_world, WeaponKind.WreckingBall, grid, center, Quaternion.Identity);
            Track(ball);
            var anchor = _world.AddKinematicSphere(pivot, 0.05f);
            _world.SetCollisionEnabled(anchor, false);
            _world.AddBallSocket(anchor, ball.Body.BodyId, Vector3.Zero, pivot - center, SwingCableFrequency, 1f);
            _swings.Add(new SwingRuntime(swing, ball, anchor, pivot, pivot - center));
        }
    }

    /// <summary>
    /// 会場の壁・床の板の今の当たりの箱の上面を、足の下の面として <see cref="Terrain"/> へ渡す（物理の当たりと同じ箱を読む: 見えない箱で立たせない・箱の無い所を床と読まない）。
    /// 削り切れた板（セルが 1 つも残らない）・留めが切れて支えを離れた板と、つながりが切れて別の剛体になった塊（<see cref="Weapons"/> の破片）は面を持たない。
    /// 崩れて落ち、止まった物（<see cref="VenueCollapse"/>）の上面も同じ面（上に乗れる段になる）。
    /// 材質は板の材質に依らずコンクリート（床の衝撃の潰し方の値: 近道、docs/DEBT.md「解体現場」）。
    /// </summary>
    private sealed class WallSurfaces(BoxingGame game, PhysicsWorld world, List<Weapon> walls, List<int> welds) : Terrain.ISurfaceSource
    {
        public int Count => walls.Count + game._loads.Count;

        public bool TryGet(int i, out (Vector3 Center, Vector3 Half, Quaternion Inverse, float Y, SurfaceMaterial Material) box)
        {
            if (i >= walls.Count)
            {
                return game.RestingSurface(game._loads[i - walls.Count], out box);
            }

            var body = walls[i].Body;
            if (body.Grid.FilledCount == 0 || !world.HasConstraint(welds[i]))
            {
                box = default;
                return false;
            }

            var state = world.GetState(body.BodyId);
            var (local, half) = body.ColliderBox;
            var center = state.Position + Vector3.Transform(local, state.Orientation);
            box = (center, half, Quaternion.Conjugate(state.Orientation), center.Y + half.Y, SurfaceMaterials.Concrete);
            return true;
        }
    }

    /// <summary>振りのエネルギー [J]: 球の運動エネルギー（吊り点から見た速さ）と、いちばん低い所（吊り点の L 下）からの位置エネルギー。</summary>
    private float SwingEnergy(SwingRuntime s)
    {
        var state = _world.GetState(s.Ball.Body.BodyId);
        var mass = _world.GetMass(s.Ball.Body.BodyId);
        var height = s.Swing.Length + (state.Position.Y - s.Pivot.Y);
        return (0.5f * mass * (state.LinearVelocity - s.PivotVelocity).LengthSquared()) + (mass * MathF.Abs(_world.Gravity.Y) * MathF.Max(0f, height));
    }

    /// <summary>歩の前: クレーンの運転（振りのエネルギーを保つ振れ幅のエネルギーへ、モーターの上限までで寄せる）と、ボットが読む鉄球の先読みを作り直す印。</summary>
    private void AdvanceSite(float dt)
    {
        _hazards = null;
        AdvanceCollapse(dt);
        foreach (var s in _swings)
        {
            AdvanceSlew(s, dt);
            if (s.Swing.Power <= 0f)
            {
                continue;
            }

            var id = s.Ball.Body.BodyId;
            var state = _world.GetState(id);
            var mass = _world.GetMass(id);
            var amplitude = s.Swing.Amplitude * (MathF.PI / 180f);
            var target = mass * MathF.Abs(_world.Gravity.Y) * s.Swing.Length * (1f - MathF.Cos(amplitude));
            if (target <= 0f)
            {
                continue;
            }

            // 吊り点から見た、振る向きの速さ u と、それに直角な水平の速さ（横揺れ）w（旋回で一緒に動く分は揺れではない）。
            var along = s.Along;
            var swing = state.LinearVelocity - s.PivotVelocity;
            var u = Vector3.Dot(swing, along);
            var sideways = (swing with { Y = 0f }) - (along * u);
            var share = Math.Clamp((target - SwingEnergy(s)) / (SwingEnergyBand * target), -1f, 1f);
            var hookForce = mass * MathF.Abs(_world.Gravity.Y) * SwingHookTravel / s.Swing.Length; // フックを横へずらして出せる力の上限
            var drive = along * (share * CraneForce(u, hookForce, s.Swing.Power));
            var w = sideways.Length();
            var antiSway = w < 1e-6f ? Vector3.Zero : sideways * (-CraneForce(w, hookForce, s.Swing.Power) / w); // 横揺れ止め: 同じ上限で横の揺れを抜く
            _world.ApplyLinearImpulse(id, (drive + antiSway) * dt);
        }
    }

    /// <summary>
    /// クレーンの旋回（<see cref="VenueSlew"/>）: 吊り点を軸のまわりに、種から引いた角へ一定の速さで回し、着いたら種から引いた長さだけ待つ。球は吊り具に引かれて付いてくる
    /// （横へ振れた分は横揺れ止めが抜く）。始め・休みの間は止まる。
    /// </summary>
    private void AdvanceSlew(SwingRuntime s, float dt)
    {
        if (s.Swing.Slew is not { } slew)
        {
            return;
        }

        var (degrees, dwell) = slew.Target(_seed + _round, s.Heading);
        var turn = MachinesRunning ? Math.Clamp(degrees - s.Yaw, -slew.Speed * dt, slew.Speed * dt) : 0f;
        s.Yaw += turn;
        if (turn == 0f && MachinesRunning)
        {
            s.Waited += dt;
            if (s.Waited >= dwell)
            {
                (s.Heading, s.Waited) = (s.Heading + 1, 0f);
            }
        }

        var axis = _ring.SurfaceCenter + new Vector3(slew.Center[0], 0f, slew.Center[1]);
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, s.Yaw * (MathF.PI / 180f));
        var next = Vector3.Transform(s.Home - axis, rotation) + axis;
        s.PivotVelocity = (next - _world.GetState(s.Anchor).Position) / dt; // 次の歩の終わりに行き先へ届く速さ（ずれが溜まらない）
        _world.SetKinematicVelocity(s.Anchor, s.PivotVelocity, Vector3.Zero);
        s.Pivot = next;
        s.Along = Vector3.Transform(s.Swing.DirectionVector, rotation);
    }

    /// <summary>
    /// 当たりの後: 吊り具は伸びない。ボクセルの当たりが重なりを解くために球を動かした（<c>VoxelContact</c> の押し戻しは位置を直接ずらす）ときは、
    /// 吊り具の付く点が吊り点へ戻るよう球を戻し、吊り具の向きの速さ（付く点の、吊り点から離れる・近づく速さ）を消す。
    /// 戻さないと、継手のばねが次の歩でずれを 20〜50 m/s の速さで引き戻し、振りにエネルギーを足した（段 S1c）。
    /// </summary>
    private void HoldSwingCables()
    {
        foreach (var s in _swings)
        {
            var id = s.Ball.Body.BodyId;
            var state = _world.GetState(id);
            var lever = Vector3.Transform(s.Hook, state.Orientation);
            var error = state.Position + lever - s.Pivot;
            if (error.LengthSquared() > SwingCableSlack * SwingCableSlack)
            {
                _world.TranslateBody(id, -error);
                var radial = Vector3.Normalize(-lever);
                var hookVelocity = state.LinearVelocity + Vector3.Cross(state.AngularVelocity, lever);
                _world.SetLinearVelocity(id, state.LinearVelocity - (radial * Vector3.Dot(hookVelocity - s.PivotVelocity, radial)));
            }
        }
    }

    /// <summary>吊り具の伸び縮みとして見逃す幅 [m]（継手のばねが 1 歩で直す程度: 1 mm）。</summary>
    private const float SwingCableSlack = 0.001f;

    /// <summary>
    /// クレーンが球へ速さ <paramref name="speed"/> の向きに出す力 [N]（速さの符号つき）: フックをずらして出せる力の上限 <paramref name="hookForce"/> と、
    /// モーターの仕事率の上限 <paramref name="power"/> のうち小さいほう。速さ 0 の前後で滑らかに符号が変わる（v / √(v² + <see cref="SwingDriveSpeed"/>²)）。
    /// </summary>
    private static float CraneForce(float speed, float hookForce, float power)
    {
        var soft = SwingDriveSpeed * SwingDriveSpeed;
        var byHook = hookForce * speed / MathF.Sqrt((speed * speed) + soft);
        var byPower = power * speed / ((speed * speed) + soft);
        return MathF.Abs(byHook) <= MathF.Abs(byPower) ? byHook : byPower;
    }

    /// <summary>折れた・崩れた物のどの塊を元の剛体に残すか（<c>SplitDisconnectedWeapons</c>）: 床に立てた壁は、格子の底の真ん中（床に載っている所）に近い塊。それ以外は null（いちばん大きい塊）。</summary>
    private Vector3? FootingOf(Weapon weapon) =>
        weapon.Kind == WeaponKind.Wall && !weapon.IsPiece && _walls.Contains(weapon) ? new Vector3(0f, -weapon.Body.Grid.HalfExtents.Y, 0f) : null;

    private HazardField? _hazards;

    /// <summary>ボットが読む、迫る鉄球の先読み（<see cref="HazardField"/>）。この歩で初めて読むときに作る（全員で同じ物）。鉄球の無い会場では null。</summary>
    private HazardField? HazardsNow() => _swings.Count == 0 && _presses.Count == 0 && _trains.Count == 0 && _loads.Count == 0 ? null : _hazards ??= HazardField.Forecast(Swings, _world.Gravity, Presses, Trains, Loads);
}

/// <summary>
/// 鉄球 1 つの今の様子（描画・試験・ボットの読み）: 会場の値、吊り点、球の中心と速さ [m/s]、質量 [kg]、半径 [m]、振りのエネルギー [J]、吊り点の速さ [m/s] と旋回の角 [度]。
/// </summary>
public readonly record struct SwingView(VenueSwing Swing, Vector3 Pivot, Vector3 Center, Vector3 Velocity, float Mass, float Radius, float Energy, Vector3 PivotVelocity = default, float Yaw = 0f);
