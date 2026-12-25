using System.Numerics;

namespace MiniRing;

/// <summary>
/// 床（キャンバス）に落ちた衝撃（docs/GRAPPLING.md 段 5・§9）: 物理の歩の前後の全身の重心の速さの変化から、重力と近似の支え
/// （<see cref="Fighter.SupportLift"/>）の分を引いて、床が体へ与えた上向きの力積 J を出し、床に当たった部位へ、それぞれが止められた
/// 下向きの運動量（m Δv）の割合で分ける。部位の衝撃のエネルギーは ½ J_部位 Δv_部位（関節を通って乗ってくる体の重さも入る）。拳の打撃と同じ道で体へ効かせる: 頭なら、当たった点が頭の重心から
/// ずれた分だけ頭がねじられ（<see cref="Fighter.TwistHead"/>、脳しんとう）、胴・頭は当たった所が潰れ（ボクセル）、圧力が体の中の筋肉・臓器へ届く。
/// 投げの種類で分けない: 高く・速く・頭から落ちるほど効く。足（足・つま先）は着地の部位なので数えない。
/// </summary>
public sealed partial class BoxingGame
{
    private readonly Dictionary<int, Vector3> _canvasBefore = [];
    private readonly Dictionary<Fighter, Vector3> _comBefore = [];
    private readonly List<(int Id, float Stop, Vector3 Point, float Weight, float MeanSpeed, Venues.SurfaceMaterial Material)> _landing = [];

    /// <summary>この歩で床に落ちた衝撃（観戦・ドリル用）。</summary>
    public IReadOnlyList<CanvasImpact> CanvasImpacts => _canvasImpacts;

    private readonly List<CanvasImpact> _canvasImpacts = [];

    /// <summary>床に落ちた衝撃が起きた（ドリル・記録用）。</summary>
    public event Action<CanvasImpact>? Landed;

    /// <summary>
    /// 背負っている相手の重さを入れる（docs/GRAPPLING.md §13）: 相手を掴み、胴（胸・腰）どうしが <see cref="CarryContactGap"/> 以内に触れていれば、
    /// 相手が自分の脚で支えきれていない分の重さを、掴んでいる側の脚が感じる重さにする。
    /// </summary>
    private void UpdateCarriedLoads()
    {
        foreach (var self in Fighters)
        {
            var other = TargetOf(self);
            var holding = self.IsHolding(Hand.Left) || self.IsHolding(Hand.Right);
            if (!holding || self.State != FighterState.Standing || !TorsosTouch(self, other))
            {
                self.CarriedLoad = 0f;
                continue;
            }

            var upper = other.SupportedMass - other.LegMass;
            self.CarriedLoad = (1f - other.VerticalBalance) * upper * -_world.Gravity.Y;
            self.CarriedCenter = other.CenterOfMass;
        }
    }

    /// <summary>背負う接触とみなす、胴の箱どうしの水平のすき間 [m]。</summary>
    private const float CarryContactGap = 0.02817f;

    private bool TorsosTouch(Fighter a, Fighter b)
    {
        foreach (var pa in (ReadOnlySpan<int>)[a.Parts.Chest, a.Parts.Pelvis])
        {
            foreach (var pb in (ReadOnlySpan<int>)[b.Parts.Chest, b.Parts.Pelvis])
            {
                var x = _world.GetState(pa).Position;
                var y = _world.GetState(pb).Position;
                var gap = new Vector2(x.X - y.X, x.Z - y.Z).Length() - a.HalfExtentsOf(pa).Z - b.HalfExtentsOf(pb).Z;
                if (gap <= CarryContactGap && MathF.Abs(x.Y - y.Y) <= a.HalfExtentsOf(pa).Y + b.HalfExtentsOf(pb).Y)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void RememberCanvasVelocities()
    {
        _canvasBefore.Clear();
        foreach (var fighter in Fighters)
        {
            _comBefore[fighter] = fighter.CenterOfMassVelocity;
            foreach (var id in fighter.AllParts)
            {
                if (!fighter.IsDetachedPart(id) && !fighter.StepsOn(id))
                {
                    _canvasBefore[id] = _world.GetState(id).LinearVelocity;
                }
            }
        }
    }

    private void DetectCanvasImpacts(float dt)
    {
        _canvasImpacts.Clear();
        if (RoundOver || Resting || Holding)
        {
            _episodes.Clear();
            ClearPairLifts();
            return;
        }

        // 床は足の下の当たりの面（Terrain: リングのキャンバス・会場の部品の上面）。部位の触れている所の真下の面の高さと材質を引く。
        var gap = _tuning.SupportContactGap;
        foreach (var fighter in Fighters)
        {
            _landing.Clear();
            var weights = 0f;
            foreach (var id in fighter.AllParts)
            {
                if (!_canvasBefore.TryGetValue(id, out var before) || before.Y >= 0f)
                {
                    continue;
                }

                var s = _world.GetState(id);
                var stop = MathF.Min(s.LinearVelocity.Y - before.Y, -before.Y);
                if (stop <= 0f)
                {
                    continue;
                }

                var (lowest, lowY) = LowestCorner(fighter, id, s, gap);
                var (floorY, material) = Terrain.Below(lowest, GroundReach);
                if (lowY > floorY + gap)
                {
                    continue;
                }

                var weight = _world.GetMass(id) * stop;
                _landing.Add((id, stop, lowest, weight, -before.Y - (0.5f * stop), material));
                weights += weight;
            }

            if (_landing.Count == 0 || !_comBefore.TryGetValue(fighter, out var comBefore))
            {
                continue;
            }

            // 床の衝撃の力積 = 全身の上向きの運動量の変化 − 近似の支えの分。床に乗っている体の重さを支える分（M g dt）は衝撃ではないので数えない。
            var total = MathF.Max(0f, (fighter.SupportedMass * (fighter.CenterOfMassVelocity.Y - comBefore.Y)) - fighter.SupportLift);
            _ = dt;
            foreach (var (id, stop, point, weight, meanSpeed, material) in _landing)
            {
                // 柔らかい接触は数歩かけて止める: 止まり始めてから止まり終わるまでの力積と速さの変化を 1 回の衝撃として足していく。
                // エネルギーは 1 歩ごとの仕事（失った運動エネルギー: 力積 × その歩の前後の速さの平均）の和: 1 回の本当の衝突は 1 歩でも数歩でも同じ ½ m v² になる。
                // 全体の ½ ΣJ × ΣΔv だと、手や膝を床に置いて微小に跳ね続けるとエピソードが閉じず、ΣΔv が 60〜88 m/s まで積み上がって積が長さの 2 乗で増え、
                // 上腕が断たれた（起き上がりの試験台、docs/plans/GAIT_SPIKE.md §16.2）。跳ねの速さはほぼ 0 なので、この式ではほぼ 0 しか積もらない。
                var share = total * weight / weights;
                var episode = _episodes.TryGetValue(id, out var e) ? e : new CanvasEpisode(fighter, id, point, 0f, 0f, true, Material: material);
                _episodes[id] = episode with { Impulse = episode.Impulse + share, Stop = episode.Stop + stop, Point = point, Touched = true, Energy = episode.Energy + (share * meanSpeed), Material = material };
            }
        }

        ClearPairLifts();

        // この歩で止まらなかった部位の衝撃を締めて、体へ効かせる。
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
            _ = Land(episode);
        }
    }

    private void ClearPairLifts()
    {
        foreach (var fighter in Fighters)
        {
            fighter.ClearPairLift();
        }
    }

    private readonly Dictionary<int, CanvasEpisode> _episodes = [];
    private readonly List<int> _finished = [];

    private readonly record struct CanvasEpisode(Fighter Fighter, int Id, Vector3 Point, float Impulse, float Stop, bool Touched, float Energy = 0f, Venues.SurfaceMaterial? Material = null);

    /// <summary>
    /// 部位の触れている所から、どれだけ上まで床の面を探すか [m]: 部位の角が面へ沈み込んでいても（当たりの押し出しの数 mm〜数 cm）その面を拾い、
    /// 張り出した床の下にぶら下がった部位（床の厚み 0.2 m 以上の下）は上の床を拾わない。
    /// </summary>
    private const float GroundReach = 0.1f;

    /// <summary>1 回の床の衝撃を体へ効かせる: エネルギー Σ J × 平均の速さ（1 歩ごとの仕事）、頭なら当たった点のずれで頭がねじられる。</summary>
    private CanvasImpact? Land(CanvasEpisode episode, Vector3? force = null)
    {
        // force: 相手（床・電車）が体を押す向き。床は上（既定）、電車は走る向き。頭のねじりの力積はこの向き、削る向きは床なら体が床へ向かう下、それ以外は押す向き。
        var push = force ?? Vector3.UnitY;
        var fighter = episode.Fighter;
        if (SeatOf(fighter) < 0 && Array.IndexOf(_crowd, fighter) < 0)
        {
            return null; // ラウンドが替わって作り直された前の体（会場の NPC は席を持たないが、床の衝撃は選手と同じに受ける）
        }

        // 床の材質: 止めたエネルギーのうち体が受け持つ割合（直列のばね、Venues.SurfaceMaterial）を、手の値を合わせたキャンバスに対する比で掛ける（キャンバスでちょうど 1）。
        // 音・あざ・出来事に出すエネルギーは、止めたエネルギー全体を上限に、柔らかい床（ネット・砂）ほど小さく。体の中の圧力は、体が受け持つ割合そのもの（下）。
        // 潰す量に上限（MaxCarve: 拳の速さの測り違いの外れを抑える手の値）を掛けない: 床の衝撃は全身の運動量の変化から出すので外れが無く、
        // 高い所から落ちた kJ の衝撃が、上限で 280 J の 1 発と同じに丸められると、地上まで落ちても体が壊れなかった（falllab、2026-12-12）。
        var hardness = Venues.SurfaceMaterials.RelativeToCanvas(episode.Material ?? Venues.SurfaceMaterials.Canvas);
        var energy = episode.Energy * MathF.Min(1f, hardness);
        var carve = episode.Energy * _tuning.CarvePerJoule * _tuning.CanvasCarveShare * hardness;
        if (carve < _tuning.CanvasMinCarve || fighter.IsDetachedPart(episode.Id))
        {
            return null; // 1 つのボクセルにも満たない（座り込む・手を着く程度）
        }

        var twist = 0f;
        if (episode.Id == fighter.Parts.Head)
        {
            // 頭を回すのは頭そのものを止めた力積（頭の質量 × 止まった速さ）まで。部位へ分けた力積には首を通って乗ってくる体の重さも入るが、
            // その分は首から体へ伝わって体を止める力で、頭の重心まわりには回さない（全部を頭の角に掛けると、倒れただけで 280 rad/s 回り、
            // 脳しんとうが 1.2 → 3.9 に跳ねて 16 秒たっても意識が戻らなかった）。
            var head = _world.GetState(episode.Id);
            // 柔らかい床（ネット・砂）は止めたエネルギーの多くを自分で受け、頭へ戻す回転のエネルギーもその割合（回転の速さは平方根）。キャンバスより固い床は今まで通り。
            var own = MathF.Min(episode.Impulse, _world.GetMass(episode.Id) * episode.Stop) * MathF.Sqrt(MathF.Min(1f, hardness));
            fighter.TwistHead(HeadBlow.At(head.Position, episode.Point, push * own, episode.Stop));
            twist = fighter.LastHeadTwist;
        }

        // 床が押す面: 部位の箱の、押す向きに向いた面の広さ（同じ広さの円の半径）。
        var half = fighter.HalfExtentsOf(episode.Id);
        var facing = Vector3.Abs(Vector3.Transform(push, Quaternion.Conjugate(_world.GetState(episode.Id).Orientation)));
        var area = 4f * ((facing.X * half.Y * half.Z) + (facing.Y * half.X * half.Z) + (facing.Z * half.X * half.Y));
        var share = Venues.SurfaceMaterials.BodyShare(episode.Material ?? Venues.SurfaceMaterials.Canvas); // 止めたエネルギーのうち、床でなく体がたわんで受けた分
        fighter.TakePressure(new Voxels.PressingBlow(episode.Id, episode.Point, push, episode.Energy * share, MathF.Sqrt(area / MathF.PI)));
        Strike(fighter, episode.Id, episode.Point, force is null ? -Vector3.UnitY : push, carve / _tuning.CarvePerDamage, carve: carve);
        var impact = new CanvasImpact(fighter, fighter.KindOf(episode.Id), episode.Point, episode.Stop, energy, twist);
        _canvasImpacts.Add(impact);
        Landed?.Invoke(impact);
        return impact;
    }

    /// <summary>
    /// 部位が床に触れている所: 一番低い角の高さと、床から <paramref name="gap"/> 以内にある角の真ん中（床が押す力の合力の点）。
    /// 平らに落ちた面は面の真ん中を押される（一番低い角 1 点を押されるとすると、後頭部から平らに落ちただけで頭が角を軸に強く回った）。
    /// </summary>
    private static (Vector3 Point, float Y) LowestCorner(Fighter fighter, int id, Aigis.Physics.BodyState s, float gap)
    {
        var half = fighter.HalfExtentsOf(id);
        Span<Vector3> corners = stackalloc Vector3[8];
        var lowY = float.PositiveInfinity;
        for (var i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? -half.X : half.X, (i & 2) == 0 ? -half.Y : half.Y, (i & 4) == 0 ? -half.Z : half.Z);
            corners[i] = s.Position + Vector3.Transform(corner, s.Orientation);
            lowY = MathF.Min(lowY, corners[i].Y);
        }

        var sum = Vector3.Zero;
        var count = 0;
        foreach (var p in corners)
        {
            if (p.Y <= lowY + gap)
            {
                sum += p;
                count++;
            }
        }

        return (sum / count, lowY);
    }
}

/// <summary>床に落ちた衝撃 1 つ: 誰の・どの部位が・どこで・どれだけの速さを止められたか、運動エネルギー、頭がねじられた速さ（頭でなければ 0）。</summary>
public readonly record struct CanvasImpact(Fighter Fighter, BodyPartKind Part, Vector3 Point, float Speed, float Energy, float HeadTwist);
