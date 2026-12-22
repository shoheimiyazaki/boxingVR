using System.Numerics;
using MiniRing.Venues;
using MiniRing.Weapons;

namespace MiniRing.Gimmicks.Kinds
{
    /// <summary>
    /// 支えを離す（天井の版・梁・背の高い壁）: 動く支えの点（キネマティック）へ溶接で付いた、備え付けのボクセルの物。合図を受けると、前触れの間は支えの点がゆっくり下がり・傾き
    /// （<see cref="VenueLoad.PoseAt"/>）、終わりに溶接を外す。その後は重力と当たりだけ: 吊られた物は落ち、足元の角で傾いた壁は倒れる。体への効き方は武器と同じ 1 つの当たりで、
    /// 落ちる速さ・質量・材質の強さから出る。
    /// </summary>
    internal sealed class ReleaseGimmick : IGimmick, IHazardSource, IGimmickSurface, IGimmickState<LoadView>
    {
        /// <summary>着いたと見る、1 歩で失った落ちる速さ [m/s]（粉だけ。試合には響かない）。</summary>
        private const float ThudSpeed = 1f;

        /// <summary>落ちて止まった物を足の下の面と読む速さの上限 [m/s] と、面の傾きの上限（cos、約 11°）。動いている・傾いた物の上には立てると読まない。</summary>
        private const float RestSpeed = 0.2f;

        private const float RestUpright = 0.98f;

        /// <summary>落ちている最中と見る速さ [m/s]（描画だけ）。</summary>
        private const float FallSpeed = 1f;

        /// <summary>離れた物が止まったと見る速さ [m/s]（先読み）。</summary>
        private const float StillSpeed = 0.3f;

        private readonly VenueLoad _load;
        private readonly IGimmickHost _host;
        private readonly Weapon _body;
        private readonly int _anchor;
        private readonly int _weld;
        private LoadPhase _phase;

        /// <summary>前触れの進み [s] と長さ [s]。</summary>
        private float _elapsed;
        private float _warn;

        /// <summary>前の歩の落ちる速さ（着いた瞬間の粉。見た目だけ）と、次に粉を立てられるまでの時間。</summary>
        private float _falling;
        private float _quiet;

        /// <summary>前触れの間に支えがされた仕事 [J]（音だけ）。離れたときに鳴って 0 に戻る。</summary>
        private float _strain;

        public ReleaseGimmick(VenueLoad load, IGimmickHost host)
        {
            (_load, _host) = (load, host);
            var world = host.World;
            _body = host.AddFixture(WeaponKind.Wall, SiteShapes.Wall(load.HalfVector, load.Cell, load.MaterialIndex), host.Origin + load.CenterVector, load.Orientation, load.Name,
                load.Material == "steel" ? SurfaceMaterials.Steel : SurfaceMaterials.Concrete);
            _anchor = world.AddKinematicSphere(host.Origin + load.PoseAt(0f).Hinge, 0.05f);
            world.SetCollisionEnabled(_anchor, false);
            _weld = world.AddWeld(_anchor, _body.Body.BodyId, SlabGimmick.FootingFrequency, 1f);
        }

        public string Name => _load.Name;

        /// <summary>部品: 物（body）。段は、支えにある間 Idle、前触れの間 Warned、離れて動いている間 Active、止まったら Spent。信号: 前触れの進み（cue）。</summary>
        public GimmickView View
        {
            get
            {
                var state = _host.World.GetState(_body.Body.BodyId);
                var phase = _phase switch
                {
                    LoadPhase.Held => GimmickPhase.Idle,
                    LoadPhase.Warned => GimmickPhase.Warned,
                    _ => state.LinearVelocity.Length() > FallSpeed ? GimmickPhase.Active : GimmickPhase.Spent,
                };
                return new GimmickView(Name, phase, [new GimmickPart("body", state.Position, state.Orientation, _load.HalfVector)],
                    new Dictionary<string, float> { ["cue"] = _phase == LoadPhase.Warned ? MathF.Max(1e-3f, _elapsed / _warn) : 0f });
            }
        }

        /// <summary>今の様子。</summary>
        public LoadView State
        {
            get
            {
                var world = _host.World;
                var state = world.GetState(_body.Body.BodyId);
                var (center, orientation) = (state.Position, state.Orientation);
                if (_phase == LoadPhase.Warned)
                {
                    // 前触れの間は、離れるときの姿勢（傾いていく先は見れば分かる）から先を読む。
                    var (hinge, turned) = _load.PoseAt(1f);
                    (center, orientation) = (_host.Origin + hinge - Vector3.Transform(_load.HingeVector, turned), turned);
                }

                return new LoadView(_load, _phase, state.Position, state.Orientation, center, orientation, state.LinearVelocity, state.AngularVelocity, _load.HalfVector,
                    world.GetMass(_body.Body.BodyId), _phase != LoadPhase.Held && Supported(center, orientation, _load.HalfVector));
            }
        }

        /// <summary>物のいちばん低い角が床に載っているか（載っていれば、離れたとき落ちずに倒れる）。</summary>
        private bool Supported(Vector3 center, Quaternion orientation, Vector3 half)
        {
            var low = LoadView.LowestPoint(center, orientation, half);
            return low.Y - _host.Terrain.Below(low + new Vector3(0f, 0.1f, 0f), 0f).Y < 0.05f;
        }

        public void Trigger(float warn)
        {
            (_phase, _warn, _elapsed) = (LoadPhase.Warned, warn, 0f);
            _host.Cue(new GimmickCue(Name, ReleaseKind.KindName, _host.World.GetState(_body.Body.BodyId).Position, warn));
        }

        /// <summary>前触れの間の支えを動かし、終わった支えを離す。始め・休みの間は止まる。</summary>
        public void BeforeStep(float dt)
        {
            if (_phase != LoadPhase.Warned)
            {
                return;
            }

            var world = _host.World;
            if (!_host.Running)
            {
                world.SetKinematicVelocity(_anchor, Vector3.Zero, Vector3.Zero); // 休みの間も世界は進む: 止めないと支えが動き続け、再開の 1 歩で跳ね戻る
                return;
            }

            if (_elapsed >= _warn)
            {
                _phase = LoadPhase.Released;
                world.SetKinematicVelocity(_anchor, Vector3.Zero, Vector3.Zero);
                world.RemoveConstraint(_weld, forget: true);
                return;
            }

            // 支えの点を、次の歩の終わりの姿勢へ届く速さで動かす（姿勢を書き込むと、溶接された物へ速さが伝わらない）。
            _elapsed += dt;
            var (hinge, orientation) = _load.PoseAt(MathF.Min(1f, _elapsed / _warn));
            var state = world.GetState(_anchor);
            var turn = orientation * Quaternion.Conjugate(_load.Orientation) * Quaternion.Conjugate(state.Orientation);
            turn = turn.W < 0f ? -turn : turn;
            var spin = 2f * new Vector3(turn.X, turn.Y, turn.Z) / dt; // 小さい回転の角速度（1 歩に 0.1° ほど）
            world.SetKinematicVelocity(_anchor, (_host.Origin + hinge - state.Position) / dt, spin);
        }

        /// <summary>落ちて止まった物の上面。いちばん鉛直に近い軸を上に取り直す（倒れた壁は厚さの向きが上）。動いている・傾いた物は面にしない。</summary>
        public bool TryGetSurface(out (Vector3 Center, Vector3 Half, Quaternion Inverse, float Y, SurfaceMaterial Material) box)
        {
            box = default;
            if (_phase != LoadPhase.Released || _body.Body.Grid.FilledCount == 0)
            {
                return false;
            }

            var state = _host.World.GetState(_body.Body.BodyId);
            if (state.LinearVelocity.Length() > RestSpeed)
            {
                return false;
            }

            var (local, half) = _body.Body.ColliderBox;
            var up = Vector3.Transform(Vector3.UnitY, Quaternion.Conjugate(state.Orientation)); // 鉛直を物の座標で
            var (x, y, z) = (MathF.Abs(up.X), MathF.Abs(up.Y), MathF.Abs(up.Z));
            var (turn, size) = y >= x && y >= z ? (Quaternion.Identity, half)
                : z >= x ? (Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2f), new Vector3(half.X, half.Z, half.Y))
                : (Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f), new Vector3(half.Y, half.X, half.Z));
            if (MathF.Max(x, MathF.Max(y, z)) < RestUpright)
            {
                return false;
            }

            var center = state.Position + Vector3.Transform(local, state.Orientation);
            box = (center, size, Quaternion.Conjugate(state.Orientation * turn), center.Y + size.Y, SurfaceMaterials.Concrete);
            return true;
        }

        public void Effects(float dt)
        {
            if (_phase == LoadPhase.Held)
            {
                return;
            }

            SpillDust(dt);
            Creak(dt);
        }

        /// <summary>前触れの間は物の下からこぼれる小石と粉、着いた瞬間は床を這う粉。</summary>
        private void SpillDust(float dt)
        {
            var random = _host.LookRandom;
            float Jitter() => (2f * random.NextSingle()) - 1f;
            var state = _host.World.GetState(_body.Body.BodyId);
            var half = _load.HalfVector;
            Vector3 Under() => state.Position + Vector3.Transform(half * new Vector3(Jitter(), Jitter(), Jitter()), state.Orientation) - new Vector3(0f, 0.05f, 0f);
            if (_phase == LoadPhase.Warned)
            {
                var pour = 10f + (50f * _elapsed / MathF.Max(_warn, 0.1f)); // 離れる間際ほど多くこぼれる [個/s]
                if (random.NextSingle() < pour * dt)
                {
                    _host.Pebble(Under(), new Vector3(Jitter(), -0.5f, Jitter()) * 0.3f, state.Orientation, 0.012f + (0.03f * random.NextSingle()), new Vector3(Jitter(), Jitter(), Jitter()) * 12f);
                }

                if (random.NextSingle() < pour * dt)
                {
                    _host.Puff(Under(), new Vector3(0.15f * Jitter(), -1.6f, 0.15f * Jitter()), 1.6f, 0.16f);
                }
            }

            // 着いた: 落ちる速さが 1 歩で大きく減った。
            var falling = -state.LinearVelocity.Y;
            _quiet -= dt;
            if (_falling - falling > ThudSpeed && _quiet <= 0f)
            {
                _quiet = 0.3f;
                var weight = Math.Clamp(_falling / 6f, 0.2f, 1f);
                for (var i = 0; i < (int)(40f * weight); i++)
                {
                    var outward = Vector3.Normalize(new Vector3(Jitter(), 0.15f, Jitter()) + new Vector3(1e-4f));
                    _host.Puff(Under(), outward * (0.6f + (2.4f * weight * random.NextSingle())), 1.2f + (1.6f * random.NextSingle()), 0.35f);
                }
            }

            _falling = falling;
        }

        /// <summary>支えの滑り（前触れ）と、支えの切れを音のもとになる量にする。</summary>
        private void Creak(float dt)
        {
            if (_phase == LoadPhase.Released)
            {
                if (_strain > 0f)
                {
                    _host.Sound(StructureSoundKind.Release, _body, _strain);
                    _strain = 0f;
                }

                return;
            }

            if (!_host.Running)
            {
                return;
            }

            // 支えの上で滑った長さ（いちばん遠い角の動き）× 重さ = 支えがされた仕事。
            var world = _host.World;
            var state = world.GetState(_body.Body.BodyId);
            var weight = world.GetMass(_body.Body.BodyId) * world.Gravity.Length();
            var slip = (state.LinearVelocity.Length() + (state.AngularVelocity.Length() * _load.HalfVector.Length())) * dt;
            if (_strain == 0f)
            {
                // 始まりに 1 回: 終わりまでに支えの上を動く長さ（垂れる深さ＋傾いた分のいちばん遠い角の動き）と、続く長さ。
                var (from, to) = (_load.PoseAt(0f), _load.PoseAt(1f));
                var corner = _load.HalfVector - _load.HingeVector;
                var travel = Vector3.Distance(from.Hinge + Vector3.Transform(corner, from.Orientation), to.Hinge + Vector3.Transform(corner, to.Orientation));
                _host.Sound(StructureSoundKind.Strain, _body, weight * travel, _warn);
            }

            _strain += MathF.Max(weight * slip, 1e-3f);
        }

        public void Forecast(HazardSink into) => Forecast(State, into);

        /// <summary>
        /// 先読み: 前触れの見えている物（支えが下がり傾き、粉がこぼれている）と、離れて動いている物だけ。いつ離れるかは見えないので、前触れの間は「今離れる」とみなす（危ない側）。
        /// いちばん低い角が床に載っていれば、その角のまわりに倒れる棒（θ'' = (3/4) g/L · sin θ、L は角から中心まで）、載っていなければ自由に落ちる箱として進める。
        /// </summary>
        internal static void Forecast(in LoadView load, HazardSink into)
        {
            const float Step = HazardField.ForecastStep;
            if (load.Phase == LoadPhase.Held || (load.Phase == LoadPhase.Released && load.Velocity.Length() < StillSpeed))
            {
                return;
            }

            var g = into.Gravity.Length();
            var (center, orientation) = (load.StartCenter, load.StartOrientation);
            var velocity = load.Phase == LoadPhase.Released ? load.Velocity : Vector3.Zero;
            var pivot = load.Supported ? LoadView.LowestPoint(center, orientation, load.Half) : center;
            var arm = center - pivot;
            var length = arm.Length();
            var lean = new Vector3(arm.X, 0f, arm.Z);
            var topples = load.Supported && lean.Length() > 1e-4f;
            if (load.Supported && !topples)
            {
                return; // 床に平らに載っている
            }

            var axis = topples ? Vector3.Normalize(Vector3.Cross(Vector3.UnitY, lean)) : Vector3.UnitY;
            var rate = topples ? Vector3.Dot(Vector3.Cross(arm, velocity), axis) / (length * length) : 0f;
            for (var k = 0; k <= HazardField.ForecastSteps; k++)
            {
                var pace = topples ? rate * length : velocity.Length();
                into.Under(center, load.Half, Quaternion.Conjugate(orientation), HazardField.Harm(0.5f * load.Mass * pace * pace) * HazardField.Soon(k * Step));
                if (topples)
                {
                    var angle = MathF.Atan2(new Vector2(arm.X, arm.Z).Length(), arm.Y);
                    if (angle > 0.5f * MathF.PI)
                    {
                        return; // 倒れきった
                    }

                    rate += 0.75f * g / length * MathF.Sin(angle) * Step;
                    var turn = Quaternion.CreateFromAxisAngle(axis, rate * Step);
                    arm = Vector3.Transform(arm, turn);
                    (center, orientation) = (pivot + arm, Quaternion.Normalize(turn * orientation));
                }
                else
                {
                    velocity += into.Gravity * Step;
                    center += velocity * Step;
                }
            }
        }
    }
}

namespace MiniRing
{
    /// <summary>崩れる物の段: 支えに付いている・前触れ（支えが下がり傾いている）・支えを離れた。</summary>
    public enum LoadPhase
    {
        Held,
        Warned,
        Released,
    }

    /// <summary>
    /// 崩れる物 1 つの今の様子（描画・試験・ボットの読み）。<paramref name="StartCenter"/>・<paramref name="StartOrientation"/> は先読みの始めの姿勢（前触れの間は離れるときの姿勢、
    /// 離れた後は今の姿勢）、<paramref name="Supported"/> はその姿勢でいちばん低い角が床に載っているか（載っていれば倒れる、いなければ落ちる）。
    /// </summary>
    public readonly record struct LoadView(VenueLoad Load, LoadPhase Phase, Vector3 Center, Quaternion Orientation, Vector3 StartCenter, Quaternion StartOrientation,
        Vector3 Velocity, Vector3 AngularVelocity, Vector3 Half, float Mass, bool Supported)
    {
        /// <summary>箱のいちばん低い点。同じ高さの角（1 cm 以内）は真ん中を取る（水平な辺・面の真ん中）。</summary>
        public static Vector3 LowestPoint(Vector3 center, Quaternion orientation, Vector3 half)
        {
            Span<Vector3> corners = stackalloc Vector3[8];
            var low = float.PositiveInfinity;
            for (var i = 0; i < 8; i++)
            {
                corners[i] = center + Vector3.Transform(half * new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f), orientation);
                low = MathF.Min(low, corners[i].Y);
            }

            var (sum, count) = (Vector3.Zero, 0);
            foreach (var corner in corners)
            {
                if (corner.Y - low < 0.01f)
                {
                    (sum, count) = (sum + corner, count + 1);
                }
            }

            return sum / count;
        }
    }

    /// <summary>置いた崩れる物の様子を試合から読む（試験・研究の道具用）。</summary>
    public static class LoadReadout
    {
        extension(BoxingGame game)
        {
            /// <summary>崩れる物の今の様子（会場に無ければ空）。</summary>
            public IReadOnlyList<LoadView> Loads => game.GimmickStates<LoadView>();

            /// <summary>このラウンドの崩れの筋書き。</summary>
            public IReadOnlyList<Gimmicks.CueEntry> CollapsePlan => game.CueScripts is [var script, ..] ? script.Plan : [];
        }
    }
}
