using System.Numerics;
using MiniRing.Venues;
using MiniRing.Weapons;

namespace MiniRing.Gimmicks.Kinds
{
    /// <summary>
    /// 吊って振る（クレーンの鉄球）: 吊り点の動かない（キネマティックな）点と長さ L の玉継手でつながった剛体が、重力で振り子として振れる（周期は 2π√(L/g) から出る）。
    /// <para>
    /// <b>クレーンの運転</b>: 振りのエネルギー E（運動 ＋ 位置、いちばん低い所から）が、保つ振れ幅のエネルギー E* = m g L (1 − cos A) より小さければ足し、大きければ抜く。
    /// 足す仕事率は (E* − E) / (<see cref="EnergyBand"/> E*) を ±1 に飽和させた割合 × モーターの上限 <see cref="VenueSwing.Power"/>、向きは振る向き（<see cref="VenueSwing.Direction"/>）の速さに沿う
    /// （力 = 仕事率 × 速さ /（速さ² ＋ <see cref="DriveSpeed"/>²）: 止まりぎわで力が発散しない）。当たって振る面から外れた横の揺れは、同じモーターの上限で抜く（実物のクレーンの横揺れ止め）。
    /// 実物のクレーンは吊り点を横へ動かして振るが、ここでは球へ直接足す近道（docs/DEBT.md「解体現場」）。
    /// </para>
    /// </summary>
    internal sealed class SwingGimmick : IGimmick, IHazardSource, IGimmickState<SwingView>
    {
        /// <summary>
        /// 吊り具（玉継手）のばねの固さ [Hz]（物理の質量で割ったばね）。8.9 Hz の既定では 500 kg 級の球が振れるたびに吊り具が数 cm 伸び縮みしたので、
        /// ワイヤーとして伸びない側（歩 240 Hz の 1/8）にした。
        /// </summary>
        private const float CableFrequency = 30f;

        /// <summary>振りのエネルギーの差がこの割合（保つエネルギーに対して）で、クレーンのモーターが上限まで出す（差が小さいほど弱く足す・抜く）。</summary>
        private const float EnergyBand = 0.1f;

        /// <summary>クレーンが力を出すときの速さのやわらげ [m/s]（力 = 仕事率 × v /(v² + これ²)）: 振りの端で速さ 0 に近づいても力は 仕事率 /(2 × これ) まで。</summary>
        private const float DriveSpeed = 0.5f;

        /// <summary>
        /// クレーンがフックを横へずらせる幅 [m]: 球を横へ押す力の上限は、吊り具が傾いた分の重力の横の成分 m g × これ / L（L = 5 m・1400 kg で約 1.4 kN）。
        /// 球を壁へ押し当て続ける力はこれまで（振りは共振で少しずつ大きくする）。
        /// </summary>
        private const float HookTravel = 0.5f;

        /// <summary>吊り具の伸び縮みとして見逃す幅 [m]（継手のばねが 1 歩で直す程度: 1 mm）。</summary>
        private const float CableSlack = 0.001f;

        private readonly VenueSwing _swing;
        private readonly IGimmickHost _host;
        private readonly Weapon _ball;
        private readonly int _anchor;

        /// <summary>旋回の始めの吊り点と、吊り具が球に付く点（球の座標）。</summary>
        private readonly Vector3 _home;
        private readonly Vector3 _hook;

        /// <summary>吊り点の今の位置と速さ（クレーンが旋回しなければ動かない）、振る向き（旋回と一緒に回る）。</summary>
        private Vector3 _pivot;
        private Vector3 _pivotVelocity;
        private Vector3 _along;

        /// <summary>旋回の今の角 [度]・何番目の行き先か・着いてから待った長さ [s]。</summary>
        private float _yaw;
        private int _heading;
        private float _waited;

        public SwingGimmick(VenueSwing swing, IGimmickHost host)
        {
            (_swing, _host, _along) = (swing, host, swing.DirectionVector);
            var world = host.World;
            var center = host.Origin + swing.StartCenter;
            _home = _pivot = host.Origin + swing.PivotVector;
            _hook = _pivot - center;
            _ball = host.AddFixture(WeaponKind.WreckingBall, SiteShapes.Ball(swing.Radius, swing.Cell), center, Quaternion.Identity, swing.Name, SurfaceMaterials.Steel);
            _anchor = world.AddKinematicSphere(_pivot, 0.05f);
            world.SetCollisionEnabled(_anchor, false);
            world.AddBallSocket(_anchor, _ball.Body.BodyId, Vector3.Zero, _hook, CableFrequency, 1f);
        }

        public string Name => _swing.Name;

        /// <summary>部品: 吊り点（pivot）・球（ball、半分の大きさ = 半径）・旋回するなら旋回の軸（axis: リングの面の高さ、向きは旋回の角）。</summary>
        public GimmickView View
        {
            get
            {
                var ball = _host.World.GetState(_ball.Body.BodyId);
                var parts = new List<GimmickPart> { new("pivot", _pivot, Quaternion.Identity, Vector3.Zero), new("ball", ball.Position, ball.Orientation, new Vector3(_swing.Radius)) };
                if (_swing.Slew is { } slew)
                {
                    parts.Add(new GimmickPart("axis", _host.Origin + new Vector3(slew.Center[0], 0f, slew.Center[1]), Quaternion.CreateFromAxisAngle(Vector3.UnitY, _yaw * (MathF.PI / 180f)), Vector3.Zero));
                }

                return new GimmickView(Name, GimmickPhase.Active, parts);
            }
        }

        /// <summary>今の様子。</summary>
        public SwingView State
        {
            get
            {
                var state = _host.World.GetState(_ball.Body.BodyId);
                return new SwingView(_swing, _pivot, state.Position, state.LinearVelocity, _host.World.GetMass(_ball.Body.BodyId), _swing.Radius, Energy(), _pivotVelocity, _yaw);
            }
        }

        /// <summary>振りのエネルギー [J]: 球の運動エネルギー（吊り点から見た速さ）と、いちばん低い所（吊り点の L 下）からの位置エネルギー。</summary>
        private float Energy()
        {
            var world = _host.World;
            var state = world.GetState(_ball.Body.BodyId);
            var mass = world.GetMass(_ball.Body.BodyId);
            var height = _swing.Length + (state.Position.Y - _pivot.Y);
            return (0.5f * mass * (state.LinearVelocity - _pivotVelocity).LengthSquared()) + (mass * MathF.Abs(world.Gravity.Y) * MathF.Max(0f, height));
        }

        /// <summary>クレーンの旋回と運転（振りのエネルギーを保つ振れ幅のエネルギーへ、モーターの上限までで寄せる）。</summary>
        public void BeforeStep(float dt)
        {
            Turn(dt);
            if (_swing.Power <= 0f)
            {
                return;
            }

            var world = _host.World;
            var id = _ball.Body.BodyId;
            var state = world.GetState(id);
            var mass = world.GetMass(id);
            var amplitude = _swing.Amplitude * (MathF.PI / 180f);
            var target = mass * MathF.Abs(world.Gravity.Y) * _swing.Length * (1f - MathF.Cos(amplitude));
            if (target <= 0f)
            {
                return;
            }

            // 吊り点から見た、振る向きの速さ u と、それに直角な水平の速さ（横揺れ）w（旋回で一緒に動く分は揺れではない）。
            var along = _along;
            var swing = state.LinearVelocity - _pivotVelocity;
            var u = Vector3.Dot(swing, along);
            var sideways = (swing with { Y = 0f }) - (along * u);
            var share = Math.Clamp((target - Energy()) / (EnergyBand * target), -1f, 1f);
            var hookForce = mass * MathF.Abs(world.Gravity.Y) * HookTravel / _swing.Length; // フックを横へずらして出せる力の上限
            var drive = along * (share * CraneForce(u, hookForce, _swing.Power));
            var w = sideways.Length();
            var antiSway = w < 1e-6f ? Vector3.Zero : sideways * (-CraneForce(w, hookForce, _swing.Power) / w); // 横揺れ止め: 同じ上限で横の揺れを抜く
            world.ApplyLinearImpulse(id, (drive + antiSway) * dt);
        }

        /// <summary>
        /// クレーンの旋回（<see cref="VenueSlew"/>）: 吊り点を軸のまわりに、種から引いた角へ一定の速さで回し、着いたら種から引いた長さだけ待つ。球は吊り具に引かれて付いてくる
        /// （横へ振れた分は横揺れ止めが抜く）。始め・休みの間は止まる。
        /// </summary>
        private void Turn(float dt)
        {
            if (_swing.Slew is not { } slew)
            {
                return;
            }

            var world = _host.World;
            var (degrees, dwell) = slew.Target(_host.RoundSeed, _heading);
            var turn = _host.Running ? Math.Clamp(degrees - _yaw, -slew.Speed * dt, slew.Speed * dt) : 0f;
            _yaw += turn;
            if (turn == 0f && _host.Running)
            {
                _waited += dt;
                if (_waited >= dwell)
                {
                    (_heading, _waited) = (_heading + 1, 0f);
                }
            }

            var axis = _host.Origin + new Vector3(slew.Center[0], 0f, slew.Center[1]);
            var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, _yaw * (MathF.PI / 180f));
            var next = Vector3.Transform(_home - axis, rotation) + axis;
            _pivotVelocity = (next - world.GetState(_anchor).Position) / dt; // 次の歩の終わりに行き先へ届く速さ（ずれが溜まらない）
            world.SetKinematicVelocity(_anchor, _pivotVelocity, Vector3.Zero);
            _pivot = next;
            _along = Vector3.Transform(_swing.DirectionVector, rotation);
        }

        /// <summary>
        /// 吊り具は伸びない。ボクセルの当たりが重なりを解くために球を動かした（<c>VoxelContact</c> の押し戻しは位置を直接ずらす）ときは、
        /// 吊り具の付く点が吊り点へ戻るよう球を戻し、吊り具の向きの速さ（付く点の、吊り点から離れる・近づく速さ）を消す。
        /// 戻さないと、継手のばねが次の歩でずれを 20〜50 m/s の速さで引き戻し、振りにエネルギーを足した（段 S1c）。
        /// </summary>
        public void AfterContacts()
        {
            var world = _host.World;
            var id = _ball.Body.BodyId;
            var state = world.GetState(id);
            var lever = Vector3.Transform(_hook, state.Orientation);
            var error = state.Position + lever - _pivot;
            if (error.LengthSquared() > CableSlack * CableSlack)
            {
                world.TranslateBody(id, -error);
                var radial = Vector3.Normalize(-lever);
                var hookVelocity = state.LinearVelocity + Vector3.Cross(state.AngularVelocity, lever);
                world.SetLinearVelocity(id, state.LinearVelocity - (radial * Vector3.Dot(hookVelocity - _pivotVelocity, radial)));
            }
        }

        /// <summary>
        /// クレーンが球へ速さ <paramref name="speed"/> の向きに出す力 [N]（速さの符号つき）: フックをずらして出せる力の上限 <paramref name="hookForce"/> と、
        /// モーターの仕事率の上限 <paramref name="power"/> のうち小さいほう。速さ 0 の前後で滑らかに符号が変わる（v / √(v² + <see cref="DriveSpeed"/>²)）。
        /// </summary>
        private static float CraneForce(float speed, float hookForce, float power)
        {
            const float Soft = DriveSpeed * DriveSpeed;
            var byHook = hookForce * speed / MathF.Sqrt((speed * speed) + Soft);
            var byPower = power * speed / ((speed * speed) + Soft);
            return MathF.Abs(byHook) <= MathF.Abs(byPower) ? byHook : byPower;
        }

        public void Forecast(HazardSink into) => Forecast(State, into);

        /// <summary>
        /// 先読み: 今の球の位置と速さから、吊り点のまわりの長さ L の振り子（重力だけ。クレーンの運転と空気は入れない）を進めた通り道。見えている物（球の位置・速さ・大きさ）と、見える吊り具の長さだけから出る。
        /// </summary>
        internal static void Forecast(in SwingView s, HazardSink into)
        {
            var length = Vector3.Distance(s.Center, s.Pivot);
            var position = s.Center;
            var velocity = s.Velocity;
            var pivot = s.Pivot;
            for (var k = 0; k <= HazardField.ForecastSteps; k++)
            {
                var energy = 0.5f * s.Mass * velocity.LengthSquared();
                into.Near(position, Vector3.Zero, Quaternion.Identity, s.Radius, HazardField.Harm(energy) * HazardField.Soon(k * HazardField.ForecastStep));

                // 振り子を 1 刻み進める: 重力で速さを変え、吊り具の長さの球面へ戻し、速さは動いた分から（半陰的）。
                var next = position + ((velocity + (into.Gravity * HazardField.ForecastStep)) * HazardField.ForecastStep);
                pivot += s.PivotVelocity * HazardField.ForecastStep; // 旋回しているクレーンの吊り点（止まっていれば動かない）
                var arm = next - pivot;
                next = pivot + (arm * (length / MathF.Max(arm.Length(), 1e-6f)));
                velocity = (next - position) / HazardField.ForecastStep;
                position = next;
            }
        }
    }
}

namespace MiniRing
{
    /// <summary>
    /// 鉄球 1 つの今の様子（描画・試験・ボットの読み）: 会場の値、吊り点、球の中心と速さ [m/s]、質量 [kg]、半径 [m]、振りのエネルギー [J]、吊り点の速さ [m/s] と旋回の角 [度]。
    /// </summary>
    public readonly record struct SwingView(VenueSwing Swing, Vector3 Pivot, Vector3 Center, Vector3 Velocity, float Mass, float Radius, float Energy, Vector3 PivotVelocity = default, float Yaw = 0f);

    /// <summary>置いた鉄球の様子を試合から読む（試験・研究の道具用）。</summary>
    public static class SwingReadout
    {
        extension(BoxingGame game)
        {
            /// <summary>鉄球の今の様子（会場に鉄球が無ければ空）。</summary>
            public IReadOnlyList<SwingView> Swings => game.GimmickStates<SwingView>();
        }
    }
}
