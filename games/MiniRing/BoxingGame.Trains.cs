using System.Numerics;
using MiniRing.Venues;

namespace MiniRing;

/// <summary>
/// 会場の電車（docs/plans/STAGES_PLAN.md 段 S2「駅のホーム」）: 質量が無限大のキネマティックな箱が線路を走り、体を押す。会場のファイルの値（<see cref="Venue.Trains"/>）
/// だけで決まり、コードに会場の名前・「電車に当たったら死ぬ」のような分岐は無い。
/// <para>
/// <b>体への効き方</b>は床に落ちた衝撃（<c>BoxingGame.Canvas.cs</c> の <c>Land</c>）と同じ道: 電車に触れている部位が押されて加速される間に失う相対運動のエネルギー
/// ½ m (v_電車 − v_部位)² の差し引き（1 歩ごと）を足し、電車の材質（鋼）の固さの割合で、ボクセルを潰し・頭をねじり・臓器を打つ。電車の速さが 14 m/s なら体重 70 kg の
/// 部位の合計は約 7 kJ（30 m 落ちる約 20 kJ のおよそ 1/3）、通過列車の 25 m/s なら約 22 kJ。当たった体が電車と同じ速さになってしまえば（一緒に運ばれれば）、そこからは
/// 失うエネルギーは 0。種類で分けた式は無い。
/// </para>
/// <para>
/// 電車の時刻は種付きの時刻表（<see cref="TrainState"/>）。接近の手がかり（<see cref="TrainView.Cue"/>: ベル・ヘッドライト）は先頭が関所へ着く <see cref="VenueTrain.Warn"/> 秒前から。
/// </para>
/// </summary>
public sealed partial class BoxingGame
{
    /// <summary>電車に触れているとみなす、箱の外へのすき間 [m]（部位の箱を球とみなす近似と 1 歩の動きの余白）。</summary>
    private const float TrainTouchGap = 0.05f;

    /// <summary>電車の箱をしまう（走っていない間の）深さ [m]: 線路より十分下の誰とも当たらない所。</summary>
    private const float TrainParkDepth = 80f;

    private sealed class TrainRuntime(TrainState state, int body, Vector3 gate)
    {
        public TrainState State { get; } = state;
        public int Body { get; } = body;
        public Vector3 Gate { get; } = gate;
        public bool Running { get; set; }
        public bool Cued { get; set; }
        public int Index { get; set; } = -1;
        public Vector3 Velocity { get; set; }
    }

    private readonly List<TrainRuntime> _trains = [];
    private readonly Dictionary<int, Vector3> _trainBefore = [];
    private readonly Dictionary<int, TrainEpisode> _trainEpisodes = [];
    private readonly List<int> _trainFinished = [];

    private readonly record struct TrainEpisode(Fighter Fighter, int Id, Vector3 Point, float Impulse, float Stop, float Energy, bool Touched, TrainRuntime Train);

    /// <summary>この歩で電車が体へ与えた衝撃（試験・観戦用）。</summary>
    public IReadOnlyList<TrainImpact> TrainImpacts => _trainImpacts;

    private readonly List<TrainImpact> _trainImpacts = [];

    /// <summary>電車の接近の手がかりが出始めた（ベルを鳴らす印。1 本に 1 回）。</summary>
    public event Action<TrainView>? TrainWarned;

    /// <summary>電車の今の様子（描画・試験・ボットの読み）。会場に電車が無ければ空。</summary>
    public IReadOnlyList<TrainView> Trains => _trains.ConvertAll(ViewOf);

    private TrainView ViewOf(TrainRuntime t)
    {
        var train = t.State.Train;
        var state = _world.GetState(t.Body);
        return new TrainView(train, state.Position, train.HalfVector, train.Orientation, t.Velocity, t.Running, t.Cued, t.State.TimeToFront(t.State.Clock), t.State.Clock, t.Gate);
    }

    /// <summary>電車を置く（ラウンドごとの世界づくりの後）。走っていない間は線路の下深くにしまっておく。</summary>
    private void BuildTrains(Venue? venue, Vector3 surface)
    {
        _trains.Clear();
        _trainBefore.Clear();
        _trainEpisodes.Clear();
        foreach (var train in venue?.Trains ?? [])
        {
            var gate = surface + train.CenterVector;
            var body = _world.AddKinematicBox(gate - new Vector3(0f, TrainParkDepth, 0f), train.Orientation, train.HalfVector);
            _trains.Add(new TrainRuntime(new TrainState(train, _seed), body, gate));
        }
    }

    /// <summary>歩の前: 電車を動かす（時計を進め、走る間は速さを与え、走り終えたら地下へしまう）。この時点の部位の速さを、歩の後の差し引きのために覚える。</summary>
    private void AdvanceTrains(float dt)
    {
        _trainImpacts.Clear();
        foreach (var t in _trains)
        {
            t.State.Advance(dt);
            var train = t.State.Train;
            var now = t.State.At(t.State.Clock);
            var cue = t.State.Cue(t.State.Clock);
            if (cue && !t.Cued)
            {
                t.Cued = true;
                TrainWarned?.Invoke(ViewOf(t));
            }
            else if (!cue)
            {
                t.Cued = false;
            }

            if (now.Index >= 0)
            {
                var direction = train.Direction;
                var next = t.Gate + (direction * now.Along);
                if (!t.Running || now.Index != t.Index)
                {
                    _world.SetKinematicPose(t.Body, next); // 出発点へ（走り始め）
                }

                t.Velocity = direction * train.Speed;
                _world.SetKinematicVelocity(t.Body, t.Velocity, Vector3.Zero);
                t.Running = true;
                t.Index = now.Index;
            }
            else if (t.Running)
            {
                t.Running = false;
                t.Velocity = Vector3.Zero;
                _world.SetKinematicVelocity(t.Body, Vector3.Zero, Vector3.Zero);
                _world.SetKinematicPose(t.Body, t.Gate - new Vector3(0f, TrainParkDepth, 0f));
            }
        }

        _trainBefore.Clear();
        if (_trains.Any(t => t.Running))
        {
            foreach (var fighter in Fighters)
            {
                foreach (var id in fighter.AllParts)
                {
                    if (!fighter.IsDetachedPart(id))
                    {
                        _trainBefore[id] = _world.GetState(id).LinearVelocity;
                    }
                }
            }
        }
    }

    /// <summary>歩の後: 電車に触れている部位が、押されて電車の速さへ近づく間に失った相対運動のエネルギーを数え、触れ終えた衝撃を体へ効かせる。</summary>
    private void ResolveTrains()
    {
        foreach (var t in _trains)
        {
            if (!t.Running)
            {
                continue;
            }

            var train = t.State.Train;
            var box = _world.GetState(t.Body);
            var inverse = Quaternion.Conjugate(box.Orientation);
            var direction = train.Direction;
            var along = Vector3.Dot(t.Velocity, direction);
            foreach (var fighter in Fighters)
            {
                foreach (var id in fighter.AllParts)
                {
                    if (!_trainBefore.TryGetValue(id, out var before) || fighter.IsDetachedPart(id))
                    {
                        continue;
                    }

                    var s = _world.GetState(id);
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

                    var mass = _world.GetMass(id);
                    var energy = 0.5f * mass * ((vBefore * vBefore) - (MathF.Max(0f, vAfter) * MathF.Max(0f, vAfter)));
                    var episode = _trainEpisodes.TryGetValue(id, out var e) ? e : new TrainEpisode(fighter, id, s.Position, 0f, 0f, 0f, true, t);
                    _trainEpisodes[id] = episode with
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

        _trainFinished.Clear();
        foreach (var (id, episode) in _trainEpisodes)
        {
            if (episode.Touched)
            {
                _trainEpisodes[id] = episode with { Touched = false };
            }
            else
            {
                _trainFinished.Add(id);
            }
        }

        foreach (var id in _trainFinished)
        {
            var episode = _trainEpisodes[id];
            _trainEpisodes.Remove(id);
            var train = episode.Train.State.Train;
            var impact = Land(
                new CanvasEpisode(episode.Fighter, episode.Id, episode.Point, episode.Impulse, episode.Stop, false, episode.Energy, train.SurfaceMaterial),
                train.Direction);
            if (impact is { } hit)
            {
                _trainImpacts.Add(new TrainImpact(train.Name, hit.Fighter, hit.Part, hit.Energy, episode.Stop));
            }
        }
    }
}

/// <summary>電車 1 本の今の様子: 会場の値、箱の中心・半分の大きさ・向き、速さ、走っているか、接近の手がかり（ベル・ヘッドライト）が出ているか、先頭が関所へ着くまでの時間 [s]（先頭が過ぎていれば次の電車まで）、試合の時計、関所（箱の中心が通る点、ワールド）。</summary>
public readonly record struct TrainView(VenueTrain Train, Vector3 Center, Vector3 Half, Quaternion Orientation, Vector3 Velocity, bool Running, bool Cue, float TimeToFront, float Clock, Vector3 Gate = default);

/// <summary>電車が 1 回の接触で体へ与えた衝撃: どの電車が・誰の・どの部位へ・失った相対運動のエネルギー [J]・止められた速さの変化の和 [m/s]。</summary>
public readonly record struct TrainImpact(string Train, Fighter Victim, BodyPartKind Part, float Energy, float DeltaSpeed);
