using System.Numerics;
using MiniRing.Gimmicks.Kinds;
using MiniRing.Venues;

namespace MiniRing.Gimmicks.Kinds
{
    /// <summary>
    /// 決まった道を時刻表で走り抜ける（電車、docs/plans/STAGES_PLAN.md 段 S2）: 質量が無限大のキネマティックな箱が線路を走り、体を押す。ファイルの値
    /// だけで決まり、コードに「電車に当たったら死ぬ」のような分岐は無い。
    /// <para>
    /// <b>体への効き方</b>は床に落ちた衝撃（<see cref="IGimmickHost.Blow"/>）と同じ道: 電車に触れている部位が押されて加速される間に失う相対運動のエネルギー
    /// ½ m (v_電車 − v_部位)² の差し引き（1 歩ごと）を足し、電車の材質（鋼）の固さの割合で、ボクセルを潰し・頭をねじり・臓器を打つ。電車の速さが 14 m/s なら体重 70 kg の
    /// 部位の合計は約 7 kJ（30 m 落ちる約 20 kJ のおよそ 1/3）、通過列車の 25 m/s なら約 22 kJ。当たった体が電車と同じ速さになってしまえば（一緒に運ばれれば）、そこからは
    /// 失うエネルギーは 0。種類で分けた式は無い。
    /// </para>
    /// <para>
    /// 電車の時刻は種付きの時刻表（<see cref="TrainState"/>）。接近の手がかり（<see cref="TrainView.Cue"/>: ベル・ヘッドライト）は先頭が関所へ着く <see cref="VenueTrain.Warn"/> 秒前から。
    /// </para>
    /// </summary>
    internal sealed class RunGimmick : IGimmick, IHazardSource, IGimmickMachine, IGimmickState<TrainView>
    {
        /// <summary>電車に触れているとみなす、箱の外へのすき間 [m]（部位の箱を球とみなす近似と 1 歩の動きの余白）。</summary>
        private const float TrainTouchGap = 0.05f;

        /// <summary>電車の箱をしまう（走っていない間の）深さ [m]: 線路より十分下の誰とも当たらない所。</summary>
        private const float TrainParkDepth = 80f;

        private readonly IGimmickHost _host;
        private readonly TrainState _state;
        private readonly int _body;
        private readonly Vector3 _gate;

        /// <summary>歩の前の部位の速さ（走っている間だけ）と、触れている部位ごとの 1 回の衝撃。</summary>
        private readonly Dictionary<int, Vector3> _before = [];
        private readonly Dictionary<int, Episode> _episodes = [];
        private readonly List<int> _finished = [];
        private readonly List<TrainImpact> _impacts = [];
        private bool _running;
        private bool _cued;
        private int _index = -1;
        private Vector3 _velocity;

        public (int Body, Vector3 Half) Machine => (_body, _state.Train.HalfVector);

        /// <summary>電車を置く。走っていない間は線路の下深くにしまっておく。</summary>
        public RunGimmick(VenueTrain train, IGimmickHost host)
        {
            (_host, _state, _gate) = (host, new TrainState(train, host.MatchSeed), host.Origin + train.CenterVector);
            _body = host.World.AddKinematicBox(_gate - new Vector3(0f, TrainParkDepth, 0f), train.Orientation, train.HalfVector);
        }

        private readonly record struct Episode(Fighter Fighter, int Id, Vector3 Point, float Impulse, float Stop, float Energy, bool Touched);

        public string Name => _state.Train.Name;

        /// <summary>部品: 走っている間の車体（car: +X が進む向き、side: 同じ箱を +Z がホームへ向くように見た物）と、ホームの側（platform: 関所の真下・リングの面の高さ、+Z がホーム）。信号: 接近の手がかり（cue）。</summary>
        public GimmickView View
        {
            get
            {
                var train = _state.Train;
                var side = PlatformSide();
                var facing = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(side.X, side.Z));
                var parts = new List<GimmickPart> { new("platform", _gate with { Y = _host.Origin.Y }, facing, train.HalfVector) };
                if (_running)
                {
                    var center = _host.World.GetState(_body).Position;
                    parts.Add(new GimmickPart("car", center, train.Orientation, train.HalfVector));
                    parts.Add(new GimmickPart("side", center, facing, train.HalfVector));
                }

                return new GimmickView(Name, _running ? GimmickPhase.Active : _cued ? GimmickPhase.Warned : GimmickPhase.Idle, parts, new Dictionary<string, float> { ["cue"] = _cued ? 1f : 0f });
            }
        }

        /// <summary>電車から見たホーム（会場の真ん中）の側（水平の単位の向き）。</summary>
        private Vector3 PlatformSide()
        {
            var direction = _state.Train.Direction;
            var toSurface = _host.Origin - _gate;
            toSurface -= direction * Vector3.Dot(toSurface, direction);
            toSurface.Y = 0f;
            return toSurface.LengthSquared() > 1e-6f ? Vector3.Normalize(toSurface) : Vector3.UnitZ;
        }

        /// <summary>この歩で体へ与えた衝撃。</summary>
        public IReadOnlyList<TrainImpact> Impacts => _impacts;

        /// <summary>今の様子。</summary>
        public TrainView State
        {
            get
            {
                var train = _state.Train;
                return new TrainView(train, _host.World.GetState(_body).Position, train.HalfVector, train.Orientation, _velocity, _running, _cued, _state.TimeToFront(_state.Clock), _state.Clock, _gate);
            }
        }

        /// <summary>電車を動かす（時計を進め、走る間は速さを与え、走り終えたら地下へしまう）。この時点の部位の速さを、歩の後の差し引きのために覚える。</summary>
        public void BeforeStep(float dt)
        {
            _impacts.Clear();
            _state.Advance(dt);
            var world = _host.World;
            var train = _state.Train;
            var now = _state.At(_state.Clock);
            var cue = _state.Cue(_state.Clock);
            if (cue && !_cued)
            {
                _host.Cue(new GimmickCue(Name, RunKind.KindName, _gate, _state.TimeToFront(_state.Clock)));
            }

            _cued = cue;
            if (now.Index >= 0)
            {
                var direction = train.Direction;
                if (!_running || now.Index != _index)
                {
                    world.SetKinematicPose(_body, _gate + (direction * now.Along)); // 出発点へ（走り始め）
                }

                _velocity = direction * train.Speed;
                world.SetKinematicVelocity(_body, _velocity, Vector3.Zero);
                (_running, _index) = (true, now.Index);
            }
            else if (_running)
            {
                (_running, _velocity) = (false, Vector3.Zero);
                world.SetKinematicVelocity(_body, Vector3.Zero, Vector3.Zero);
                world.SetKinematicPose(_body, _gate - new Vector3(0f, TrainParkDepth, 0f));
            }

            _before.Clear();
            if (!_running)
            {
                return;
            }

            foreach (var fighter in _host.Fighters)
            {
                foreach (var id in fighter.AllParts)
                {
                    if (!fighter.IsDetachedPart(id))
                    {
                        _before[id] = world.GetState(id).LinearVelocity;
                    }
                }
            }
        }

        public void AfterStep()
        {
            if (_running)
            {
                Touch();
            }

            Finish();
        }

        /// <summary>触れている部位が、押されて電車の速さへ近づく間に失った相対運動のエネルギーを数える。</summary>
        private void Touch()
        {
            var train = _state.Train;
            var box = _host.World.GetState(_body);
            var inverse = Quaternion.Conjugate(box.Orientation);
            var direction = train.Direction;
            var along = Vector3.Dot(_velocity, direction);
            foreach (var fighter in _host.Fighters)
            {
                foreach (var id in fighter.AllParts)
                {
                    if (!_before.TryGetValue(id, out var before) || fighter.IsDetachedPart(id))
                    {
                        continue;
                    }

                    var s = _host.World.GetState(id);
                    var half = fighter.HalfExtentsOf(id);
                    var local = Vector3.Transform(s.Position - box.Position, inverse);
                    var reach = half.Length() + TrainTouchGap;
                    if (MathF.Abs(local.X) > train.Half[0] + reach || MathF.Abs(local.Y) > train.Half[1] + reach || MathF.Abs(local.Z) > train.Half[2] + reach)
                    {
                        continue;
                    }

                    var vBefore = along - Vector3.Dot(before, direction); // 電車に対する、部位の遅れ（正なら電車のほうが速い）
                    var vAfter = along - Vector3.Dot(s.LinearVelocity, direction);
                    var stop = vBefore - vAfter;
                    if (stop <= 0f || vBefore <= 0f)
                    {
                        continue; // 押されて加速されたときだけ（電車の速さを追い越す・離れる向きは数えない）
                    }

                    var mass = _host.World.GetMass(id);
                    var energy = 0.5f * mass * ((vBefore * vBefore) - (MathF.Max(0f, vAfter) * MathF.Max(0f, vAfter)));
                    var episode = _episodes.TryGetValue(id, out var e) ? e : new Episode(fighter, id, s.Position, 0f, 0f, 0f, true);
                    _episodes[id] = episode with
                    {
                        Point = s.Position,
                        Impulse = episode.Impulse + (mass * stop),
                        Stop = episode.Stop + stop,
                        Energy = episode.Energy + energy,
                        Touched = true,
                    };
                }
            }
        }

        /// <summary>触れ終えた衝撃を体へ効かせる。</summary>
        private void Finish()
        {
            _finished.Clear();
            foreach (var (id, episode) in _episodes)
            {
                if (episode.Touched)
                {
                    _episodes[id] = episode with { Touched = false };
                }
                else
                {
                    _finished.Add(id);
                }
            }

            foreach (var id in _finished)
            {
                var episode = _episodes[id];
                _episodes.Remove(id);
                var train = _state.Train;
                var impact = _host.Blow(new BodyBlow(train.Name, train.Mass, episode.Fighter, episode.Id, episode.Point, episode.Impulse, episode.Stop, episode.Energy, train.SurfaceMaterial, train.Direction));
                if (impact is { } hit)
                {
                    _impacts.Add(new TrainImpact(train.Name, hit.Fighter, hit.Part, hit.Energy, episode.Stop));
                }
            }
        }

        public void Forecast(HazardSink into) => Forecast(State, into);

        /// <summary>電車の先読みの長さ [s]: 接近の手がかり（ベル・ヘッドライト）が出る長さ（会場の <see cref="VenueTrain.Warn"/>）より少し長い。球・板より長いのは、電車は遠くから決まった道を来て、避けるのに歩数が要るから。</summary>
        public const float TrainHorizon = 8f;

        /// <summary>電車の先読みの刻み [s]（電車は箱の長さ 10〜20 m で、1 刻み 3.5 m 進んでも通り道は途切れない）。</summary>
        public const float TrainStep = 0.25f;

        /// <summary>電車の先の危なさを割り引く時間 [s]: この時間先に通る所は e⁻¹ 倍（鉄球より長い: 電車は遠くから来て、通り道を出るのに数秒かかる（歩いて 2〜3 m ≈ 1〜2 s、ステップの足場がなければもっと）ので、手がかりが出た時点から逃げ始められるよう、来るまでの 7 s を割り引きすぎない）。</summary>
        public const float TrainDiscount = 6f;

        /// <summary>
        /// 先読み: 見える手がかり（走っている・ベルとヘッドライトが出ている）がある電車だけ。走っていれば今の箱の位置と速さから、まだ来ていなければ「先頭が関所へ着くまでの時間」
        /// （ベルの時刻表の残り）から、箱の中心の道のりを出す。電車の運動エネルギーは数 MJ なので、当たったときの危なさは 1 に飽和する。
        /// </summary>
        internal static void Forecast(in TrainView view, HazardSink into)
        {
            if (!view.Running && !view.Cue)
            {
                return;
            }

            var direction = view.Train.Direction;
            var danger = HazardField.Harm(view.Train.KineticEnergy);
            for (var t = 0f; t <= TrainHorizon + 1e-4f; t += TrainStep)
            {
                var center = view.Running
                    ? view.Center + (direction * (view.Train.Speed * t))
                    : view.Gate + (direction * ((view.Train.Speed * (t - view.TimeToFront)) - view.Half.X));
                into.Near(center, view.Half, Quaternion.Conjugate(view.Orientation), 0f, danger * MathF.Exp(-t / TrainDiscount));
            }
        }
    }
}

namespace MiniRing
{
    /// <summary>電車 1 本の今の様子: 会場の値、箱の中心・半分の大きさ・向き、速さ、走っているか、接近の手がかり（ベル・ヘッドライト）が出ているか、先頭が関所へ着くまでの時間 [s]（先頭が過ぎていれば次の電車まで）、試合の時計、関所（箱の中心が通る点、ワールド）。</summary>
    public readonly record struct TrainView(VenueTrain Train, Vector3 Center, Vector3 Half, Quaternion Orientation, Vector3 Velocity, bool Running, bool Cue, float TimeToFront, float Clock, Vector3 Gate = default);

    /// <summary>電車が 1 回の接触で体へ与えた衝撃: どの電車が・誰の・どの部位へ・失った相対運動のエネルギー [J]・止められた速さの変化の和 [m/s]。</summary>
    public readonly record struct TrainImpact(string Train, Fighter Victim, BodyPartKind Part, float Energy, float DeltaSpeed);

    /// <summary>置いた電車の様子を試合から読む（試験・研究の道具用）。</summary>
    public static class TrainReadout
    {
        extension(BoxingGame game)
        {
            /// <summary>電車の今の様子（会場に電車が無ければ空）。</summary>
            public IReadOnlyList<TrainView> Trains => game.GimmickStates<TrainView>();

            /// <summary>この歩で電車が体へ与えた衝撃。</summary>
            public IReadOnlyList<TrainImpact> TrainImpacts => [.. game.Gimmicks.OfType<RunGimmick>().SelectMany(t => t.Impacts)];
        }
    }
}
