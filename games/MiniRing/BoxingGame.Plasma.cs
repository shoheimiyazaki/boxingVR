using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics;
using Aigis.Physics.Voxels;
using MiniRing.Audio;
using MiniRing.Materials;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>
/// ライトセーバーの刃（プラズマ、docs/LIGHTSABER.md）の物理: 押す当たり（<see cref="VoxelContact"/>）とは別の 2 つの現象。
/// <para>
/// <b>熱で取り去る</b>: 刃（半径 r のカプセル）が 1 歩のあいだに掃いた所に中心が入ったセルへ、刃の表面から熱 q（<see cref="MaterialTable.PlasmaHeatFlux"/>）を、
/// セルの面の広さ × 触れていた時間だけ注ぐ。触れていた時間 = 歩の長さ × 刃の通り道を相手の格子の座標で細かく刻んだうち、そのセルに触れていた刻みの割合。
/// 注いだ熱がセルを取り去る熱（密度 × 体積 × <see cref="MaterialTable.AblationOf"/>）に届けばセルは消え、届かなければ届いた割合だけ傷む（同じ式で連続に）。
/// 押す力は掛からない（刃は物を押さず、消えたセルの運動量は持ち去らない）ので、斬られた体は打たれた体のようには飛ばない。皮膚・肉・骨・臓器・鋼・木の違いは
/// 材質の値（密度と取り去る熱）だけで、部位や武器の種類の分岐は無い。消えた後の骨の断ち・臓器による死は、拳・武器・プレスと同じ道（<see cref="BreakBone"/>・<c>DeathCause</c>）。
/// </para>
/// <para>
/// <b>刃どうし</b>: 2 本の刃の軸の距離が 2r より近づくと、閉じ込めの場どうしが押し合う。近づく速さを止める力積（はね返り <see cref="PlasmaClashRestitution"/>）と、
/// 食い込み・すり抜けの深さを戻す力積（<see cref="PlasmaClashBias"/>）を、2 本の柄に等しく逆向きに、近い点で加える（運動量を保つ）。
/// 刃が刃を熱で取り去ることは無い（自分が熱源の物は取り去らない: 材質の取り去る熱でなく、刃の格子を相手の一覧に入れない）。
/// </para>
/// </summary>
public sealed partial class BoxingGame
{
    /// <summary>刃どうしが当たったときのはね返り（0 = 止まるだけ、1 = 速さのまま返す）: 閉じ込めの場は弾む固い面としてふるまう、と置く（鋼の打ち合いと同じ程度）。</summary>
    private const float PlasmaClashRestitution = 0.3f;

    /// <summary>食い込み（すり抜け）の深さを 1 歩で戻す割合（位置のずれを速さで直す、拘束の解き方の Baumgarte の係数）。</summary>
    private const float PlasmaClashBias = 0.2f;

    /// <summary>1 歩の刃の通り道を刻む最大の数（速く振った刃でも、刻みはセルの半分ほどに保つ。上限で打ち切る）。</summary>
    private const int PlasmaMaxSubsteps = 48;

    /// <summary>続けて焼いている・押し合っている組の音を鳴らし直す間 [s]（音の重なりを抑えるだけで、物理は毎歩）。</summary>
    private const float PlasmaSoundInterval = 0.09f;

    private readonly List<PlasmaBurn> _plasmaBurns = [];
    private readonly List<PlasmaClash> _plasmaClashes = [];
    private readonly List<RemovedVoxel> _ablated = [];
    private readonly List<int> _exposedOrder = [];
    private readonly Dictionary<int, int> _exposedCount = [];
    private readonly HashSet<int> _exposedThisSub = [];
    private readonly List<VoxelPart> _plasmaParts = [];
    private readonly List<(Weapon Weapon, BodyState Before)> _litBlades = [];
    private readonly Dictionary<(int Blade, int Target), float> _plasmaLastSound = [];
    private float _plasmaClock;

    /// <summary>直近の歩で、刃が熱で取り去った物（標的の格子ごとに 1 つ）。</summary>
    public IReadOnlyList<PlasmaBurn> PlasmaBurns => _plasmaBurns;

    /// <summary>直近の歩で、刃どうしが押し合った所（組ごとに 1 つ）。</summary>
    public IReadOnlyList<PlasmaClash> PlasmaClashes => _plasmaClashes;

    /// <summary>出ている刃の一覧（描画・光源・音のため）: 刃の根元と先（ワールド）と、先の速さ。</summary>
    public IReadOnlyList<PlasmaBladeView> PlasmaBlades()
    {
        var list = new List<PlasmaBladeView>();
        foreach (var weapon in _weapons)
        {
            if (weapon.Plasma is not { Lit: true })
            {
                continue;
            }

            var s = _world.GetState(weapon.Body.BodyId);
            var (root, end) = PlasmaBlade.AxisWorld(s.Position, s.Orientation);
            var tipVelocity = s.LinearVelocity + Vector3.Cross(s.AngularVelocity, end - s.Position);
            list.Add(new PlasmaBladeView(weapon, root, end, PlasmaBlade.Radius, tipVelocity.Length()));
        }

        return list;
    }

    /// <summary>握られた（または持ち主の死んだ手が握っている）ことのあるセーバー: 手を離れて落ちたら刃を消す（握り直せば点く）。</summary>
    private readonly HashSet<Weapon> _plasmaGripped = [];

    /// <summary>
    /// 刃を点ける・消す。口が壊れて閉じ込められなければ刃は保てない（<see cref="Weapon.MouthIntact"/>）。握りが手を離れて浮いても置かれてもいない（落ちた）なら消え、
    /// 握り直す（または VR の浮いた置き場へ戻る）と、口が無事なら点く。握られたことのない物（置いただけ）は点いたまま。
    /// </summary>
    private void UpdatePlasmaLit()
    {
        foreach (var weapon in _weapons)
        {
            if (weapon.Plasma is not { } plasma)
            {
                continue;
            }

            if (!weapon.MouthIntact)
            {
                plasma.Lit = false;
                continue;
            }

            if (OwnerOf(weapon) is { } owner)
            {
                plasma.Hue = owner == Player ? PlasmaBlade.RedHue : PlasmaBlade.BlueHue; // 赤の角は赤い刃、青の角は青い刃
            }

            if (_floating.ContainsKey(weapon) || OwnerOf(weapon) is not null)
            {
                _plasmaGripped.Add(weapon);
                plasma.Lit = true;
            }
            else if (_plasmaGripped.Contains(weapon))
            {
                plasma.Lit = false;
            }
        }
    }

    private void ResolvePlasma(float dt)
    {
        UpdatePlasmaLit();
        _plasmaClock += dt;
        for (var f = _plasmaFlashes.Count - 1; f >= 0; f--)
        {
            var (position, strength, color, age) = _plasmaFlashes[f];
            if (age + dt >= PlasmaFlashSeconds)
            {
                _plasmaFlashes.RemoveAt(f);
            }
            else
            {
                _plasmaFlashes[f] = (position, strength, color, age + dt);
            }
        }
        _litBlades.Clear();
        foreach (var weapon in _weapons)
        {
            if (weapon.Plasma is { Lit: true } && !_floating.ContainsKey(weapon))
            {
                var now = _world.GetState(weapon.Body.BodyId);
                _litBlades.Add((weapon, _beforeStep.TryGetValue(weapon.Body.BodyId, out var before) ? before : now));
            }
        }

        if (_litBlades.Count == 0)
        {
            return;
        }

        foreach (var (weapon, _) in _litBlades)
        {
            ShedEmbers(weapon);
        }

        for (var i = 0; i < _litBlades.Count; i++)
        {
            for (var j = i + 1; j < _litBlades.Count; j++)
            {
                ClashBlades(_litBlades[i], _litBlades[j], dt);
            }
        }

        foreach (var (weapon, before) in _litBlades)
        {
            BurnWith(weapon, before, dt);
        }
    }

    // ── 刃どうし

    private void ClashBlades((Weapon Weapon, BodyState Before) a, (Weapon Weapon, BodyState Before) b, float dt)
    {
        var sa = _world.GetState(a.Weapon.Body.BodyId);
        var sb = _world.GetState(b.Weapon.Body.BodyId);
        var (ra0, ea0) = PlasmaBlade.AxisWorld(a.Before.Position, a.Before.Orientation);
        var (rb0, eb0) = PlasmaBlade.AxisWorld(b.Before.Position, b.Before.Orientation);
        var (ra1, ea1) = PlasmaBlade.AxisWorld(sa.Position, sa.Orientation);
        var (rb1, eb1) = PlasmaBlade.AxisWorld(sb.Position, sb.Orientation);
        var reach = 2f * PlasmaBlade.Radius;
        var travel = MathF.Max(MathF.Max(Vector3.Distance(ra0, ra1), Vector3.Distance(ea0, ea1)), MathF.Max(Vector3.Distance(rb0, rb1), Vector3.Distance(eb0, eb1)));
        var steps = Math.Clamp((int)MathF.Ceiling(2f * travel / reach), 1, PlasmaMaxSubsteps);

        // 歩のあいだで最初に近づいた刻み（すり抜けた刃も、途中で近づいた所で当たったとみる）。
        var touchedAt = -1;
        var (pa, pb) = (Vector3.Zero, Vector3.Zero);
        for (var k = 1; k <= steps; k++)
        {
            var t = k / (float)steps;
            (pa, pb) = ClosestBetweenSegments(Vector3.Lerp(ra0, ra1, t), Vector3.Lerp(ea0, ea1, t), Vector3.Lerp(rb0, rb1, t), Vector3.Lerp(eb0, eb1, t));
            if (Vector3.DistanceSquared(pa, pb) < reach * reach)
            {
                touchedAt = k;
                break;
            }
        }

        var key = (Math.Min(a.Weapon.Body.BodyId, b.Weapon.Body.BodyId), Math.Max(a.Weapon.Body.BodyId, b.Weapon.Body.BodyId));
        if (touchedAt < 0)
        {
            _plasmaLastSound.Remove(key);
            return;
        }

        // 押す向き: 当たった刻みの、b の軸の近い点から a の軸の近い点へ。軸が交わっていれば（距離 0）2 本の軸に直角な向き。
        var normal = pa - pb;
        if (normal.LengthSquared() < 1e-12f)
        {
            normal = Vector3.Cross(ea1 - ra1, eb1 - rb1);
        }

        normal = normal.LengthSquared() > 1e-12f ? Vector3.Normalize(normal) : Vector3.UnitY;

        // 今の姿勢での近い点（力積を加える所）と、向きに沿った隔たり（すり抜けていれば負）。
        var (qa, qb) = ClosestBetweenSegments(ra1, ea1, rb1, eb1);
        var separation = Vector3.Dot(qa - qb, normal);
        var va = sa.LinearVelocity + Vector3.Cross(sa.AngularVelocity, qa - sa.Position);
        var vb = sb.LinearVelocity + Vector3.Cross(sb.AngularVelocity, qb - sb.Position);
        var approach = -Vector3.Dot(va - vb, normal); // 正なら近づいている
        var ma = _world.GetMass(a.Weapon.Body.BodyId);
        var mb = _world.GetMass(b.Weapon.Body.BodyId);
        var effective = ma * mb / MathF.Max(1e-6f, ma + mb);
        var depth = MathF.Max(0f, reach - separation);
        var impulse = (effective * MathF.Max(0f, approach) * (1f + PlasmaClashRestitution)) + (effective * PlasmaClashBias * depth / dt);
        if (impulse > 0f)
        {
            var j = normal * impulse;
            _world.ApplyLinearImpulse(a.Weapon.Body.BodyId, j);
            _world.ApplyAngularImpulse(a.Weapon.Body.BodyId, Vector3.Cross(qa - sa.Position, j));
            _world.ApplyLinearImpulse(b.Weapon.Body.BodyId, -j);
            _world.ApplyAngularImpulse(b.Weapon.Body.BodyId, Vector3.Cross(qb - sb.Position, -j));
        }

        var point = 0.5f * (qa + qb);
        var fresh = !_plasmaLastSound.TryGetValue(key, out var last);
        var sounding = fresh || _plasmaClock - last >= PlasmaSoundInterval;
        if (sounding)
        {
            _plasmaLastSound[key] = _plasmaClock;
            var along = Vector3.Cross(normal, ea1 - ra1);
            along = along.LengthSquared() > 1e-10f ? Vector3.Normalize(along) : Vector3.Zero;
            MetalSparks(point, normal, along, MathF.Max(1.5f, MathF.Abs(approach)));
            PlasmaClashBurst(point, normal, MathF.Max(0f, approach), fresh, a.Weapon.Plasma?.Hue ?? PlasmaBlade.BlueHue, b.Weapon.Plasma?.Hue ?? PlasmaBlade.BlueHue);
        }

        _plasmaClashes.Add(new PlasmaClash(point, MathF.Max(0f, approach), impulse, a.Weapon, b.Weapon, sounding, fresh));
    }

    /// <summary>2 つの線分 p0–p1・q0–q1 のいちばん近い点の組。</summary>
    internal static (Vector3 OnP, Vector3 OnQ) ClosestBetweenSegments(Vector3 p0, Vector3 p1, Vector3 q0, Vector3 q1)
    {
        var d1 = p1 - p0;
        var d2 = q1 - q0;
        var r = p0 - q0;
        var a = Vector3.Dot(d1, d1);
        var e = Vector3.Dot(d2, d2);
        var f = Vector3.Dot(d2, r);
        float s, t;
        if (a <= 1e-12f && e <= 1e-12f)
        {
            return (p0, q0);
        }

        if (a <= 1e-12f)
        {
            s = 0f;
            t = Math.Clamp(f / e, 0f, 1f);
        }
        else
        {
            var c = Vector3.Dot(d1, r);
            if (e <= 1e-12f)
            {
                t = 0f;
                s = Math.Clamp(-c / a, 0f, 1f);
            }
            else
            {
                var b = Vector3.Dot(d1, d2);
                var denom = (a * e) - (b * b);
                s = denom > 1e-12f ? Math.Clamp(((b * f) - (c * e)) / denom, 0f, 1f) : 0f;
                t = ((b * s) + f) / e;
                if (t < 0f)
                {
                    t = 0f;
                    s = Math.Clamp(-c / a, 0f, 1f);
                }
                else if (t > 1f)
                {
                    t = 1f;
                    s = Math.Clamp((b - c) / a, 0f, 1f);
                }
            }
        }

        return (p0 + (d1 * s), q0 + (d2 * t));
    }

    // ── 熱で取り去る

    private void BurnWith(Weapon blade, BodyState before, float dt)
    {
        var now = _world.GetState(blade.Body.BodyId);
        var holder = HolderOf(blade);
        foreach (var fighter in Fighters)
        {
            if (fighter == holder && !WeaponsHitHolder)
            {
                continue;
            }

            _plasmaParts.Clear();
            fighter.Voxels?.AddContactParts(_plasmaParts);
            for (var i = 0; i < _plasmaParts.Count; i++)
            {
                var part = _plasmaParts[i];
                _plasmaCutFaces.Clear();
                if (Burn(blade, before, now, part.Body, dt) is { } burn)
                {
                    _plasmaBurns.Add(burn with { Victim = fighter, Part = part.Kind });
                    AfterBurnOfPart(fighter, part, burn);
                    if (_plasmaCutFaces.Count > 0)
                    {
                        _wounds.Add(part, _plasmaCutFaces); // 焼いた切り口は白く光って冷めていく（描画だけ）
                    }
                }
            }
        }

        // ほかの物（相手の柄・刀・棍棒・拾える物・握る拳の格子）。自分の柄と自分を握る拳は焼かない（刃の口の後ろ）。
        for (var w = 0; w < _weapons.Count; w++)
        {
            var other = _weapons[w];
            if (other == blade || _floating.ContainsKey(other))
            {
                continue;
            }

            var grids = other.Grids;
            for (var g = 0; g < grids.Count; g++)
            {
                if (Burn(blade, before, now, grids[g], dt) is { } burn)
                {
                    _plasmaBurns.Add(burn with { Target = other });
                    grids[g].UpdateMass();
                    if (g == 0)
                    {
                        other.Body.UpdateMass();
                    }
                }
            }
        }
    }

    /// <summary>
    /// 刃 <paramref name="blade"/>（歩の前の姿勢 <paramref name="before"/> → 今 <paramref name="now"/>）が格子 <paramref name="target"/> を焼く。
    /// 何も変わらなければ null。
    /// </summary>
    private PlasmaBurn? Burn(Weapon blade, BodyState before, BodyState now, VoxelBody target, float dt)
    {
        var grid = target.Grid;
        if (grid.FilledCount == 0)
        {
            return null;
        }

        var targetNow = _world.GetState(target.BodyId);
        var targetBefore = _beforeStep.TryGetValue(target.BodyId, out var tb) ? tb : targetNow;
        var (root0, end0) = PlasmaBlade.AxisWorld(before.Position, before.Orientation);
        var (root1, end1) = PlasmaBlade.AxisWorld(now.Position, now.Orientation);
        var radius = PlasmaBlade.Radius;

        // 遠い物は捨てる（格子を覆う球と、刃の通り道を覆う線分の距離）。
        var toWorld = target.GridToWorld(targetNow);
        var center = Vector3.Transform(Vector3.Zero, toWorld);
        var bound = grid.HalfExtents.Length() + radius + Vector3.Distance(root0, root1) + Vector3.Distance(end0, end1)
            + Vector3.Distance(targetBefore.Position, targetNow.Position);
        var (onAxis, _) = ClosestBetweenSegments(root1, end1, center, center);
        if (Vector3.DistanceSquared(onAxis, center) > bound * bound)
        {
            return null;
        }

        // 相手の格子の座標での刃の軸（歩の前と今）。相手も動くので、両方の姿勢で格子の座標へ移す。
        Matrix4x4.Invert(target.GridToWorld(targetBefore), out var fromWorldBefore);
        Matrix4x4.Invert(toWorld, out var fromWorldNow);
        var lr0 = Vector3.Transform(root0, fromWorldBefore);
        var le0 = Vector3.Transform(end0, fromWorldBefore);
        var lr1 = Vector3.Transform(root1, fromWorldNow);
        var le1 = Vector3.Transform(end1, fromWorldNow);
        var cell = grid.CellSize;
        var minCell = MathF.Min(cell.X, MathF.Min(cell.Y, cell.Z));
        var travel = MathF.Max(Vector3.Distance(lr0, lr1), Vector3.Distance(le0, le1));
        var steps = Math.Clamp((int)MathF.Ceiling(travel / (0.5f * minCell)), 1, PlasmaMaxSubsteps);

        _exposedOrder.Clear();
        _exposedCount.Clear();
        var reach = radius + (0.5f * minCell); // 刃の表面がセルの中心まで来たら触れた（セルの半分の厚みを含める）
        var (nx, ny, nz) = grid.Dimensions;
        var half = grid.HalfExtents;
        for (var k = 0; k < steps; k++)
        {
            var t = (k + 0.5f) / steps;
            var a = Vector3.Lerp(lr0, lr1, t);
            var b = Vector3.Lerp(le0, le1, t);
            var axis = b - a;
            var length = axis.Length();
            var samples = Math.Max(1, (int)MathF.Ceiling(length / minCell));
            _exposedThisSub.Clear();
            for (var s = 0; s <= samples; s++)
            {
                var p = a + (axis * (s / (float)samples));
                var x0 = Math.Max(0, (int)MathF.Floor((p.X - reach + half.X) / cell.X));
                var x1 = Math.Min(nx - 1, (int)MathF.Floor((p.X + reach + half.X) / cell.X));
                var y0 = Math.Max(0, (int)MathF.Floor((p.Y - reach + half.Y) / cell.Y));
                var y1 = Math.Min(ny - 1, (int)MathF.Floor((p.Y + reach + half.Y) / cell.Y));
                var z0 = Math.Max(0, (int)MathF.Floor((p.Z - reach + half.Z) / cell.Z));
                var z1 = Math.Min(nz - 1, (int)MathF.Floor((p.Z + reach + half.Z) / cell.Z));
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

                            var index = grid.Index(x, y, z);
                            if (_exposedThisSub.Contains(index))
                            {
                                continue;
                            }

                            var c = grid.CellCenter(x, y, z);
                            var (onBlade, _) = ClosestBetweenSegments(a, b, c, c);
                            if (Vector3.DistanceSquared(onBlade, c) > reach * reach)
                            {
                                continue;
                            }

                            _exposedThisSub.Add(index);
                            if (_exposedCount.TryGetValue(index, out var n))
                            {
                                _exposedCount[index] = n + 1;
                            }
                            else
                            {
                                _exposedCount[index] = 1;
                                _exposedOrder.Add(index);
                            }
                        }
                    }
                }
            }
        }

        if (_exposedOrder.Count == 0)
        {
            return null;
        }

        // 注いだ熱 = q × セルの面 × 触れていた時間、取り去る熱 = 密度 × 体積 × 取り去る熱 [J/kg]。比が 1 に届けば消える（Wear: 届いた割合だけ傷み、使い切れば消える）。
        var volume = cell.X * cell.Y * cell.Z;
        var face = MathF.Pow(volume, 2f / 3f);
        _ablated.Clear();
        var heat = 0f;
        foreach (var index in _exposedOrder)
        {
            var material = grid.MaterialAt(index);
            if (material == 0 || material == BoxerAnatomy.Plasma)
            {
                continue;
            }

            var mechanics = grid.Palette[material].MechanicsOrDefault;
            var deposited = MaterialTable.PlasmaHeatFlux * face * dt * (_exposedCount[index] / (float)steps);
            var needed = mechanics.Density * volume * MaterialTable.AblationOf(mechanics);
            var share = deposited / MathF.Max(1e-12f, needed);
            heat += MathF.Min(deposited, needed * (grid.HealthAt(index) / MathF.Max(1e-6f, grid.Palette[material].Toughness)));
            if (share * grid.Palette[material].Toughness >= grid.HealthAt(index) - 1e-4f)
            {
                grid.Break(index, _ablated, neighbourStain: 0f); // 焼き切った面は血がにじまない（熱で固まる）
                SealAround(grid, index, _plasmaCutFaces);
            }
            else
            {
                grid.Wear(index, share, _ablated);
                grid.Seal(index);
            }
        }

        var carved = _ablated.Count;
        if (carved == 0 && heat <= 0f)
        {
            return null;
        }

        var hit = Vector3.Zero;
        foreach (var removed in _ablated)
        {
            hit += removed.LocalCenter;
        }

        var point = carved > 0 ? Vector3.Transform(hit / carved, toWorld) : Vector3.Lerp(root1, end1, 0.5f);
        var tipSpeed = Vector3.Distance(end0, end1) / MathF.Max(1e-6f, dt);
        var key = (blade.Body.BodyId, target.BodyId);
        var sounding = carved > 0 && (!_plasmaLastSound.TryGetValue(key, out var last) || _plasmaClock - last >= PlasmaSoundInterval);
        if (sounding)
        {
            _plasmaLastSound[key] = _plasmaClock;
        }

        var tissue = CountTissue(grid, _ablated);
        PlasmaEjecta(point, Vector3.Normalize((end1 - end0) + (root1 - root0) + new Vector3(1e-4f)), carved, heat, blade.Plasma?.Hue ?? PlasmaBlade.BlueHue, sounding);
        return new PlasmaBurn(point, carved, heat, tipSpeed, blade, null, null, null, sounding, tissue);
    }

    /// <summary>焼き切ったセルの 6 近傍（新しく出た切り口）に、熱で塞いだ印を付ける（描画だけ: 切り口から血がにじまない、<see cref="VoxelGrid.IsSealed"/>）。</summary>
    private static void SealAround(VoxelGrid grid, int index, List<VoxelCutFace>? cutFaces = null)
    {
        var (x, y, z) = grid.Coordinates(index);
        var (w, h, d) = grid.Dimensions;
        ReadOnlySpan<(int, int, int)> around = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];
        foreach (var (dx, dy, dz) in around)
        {
            var (ax, ay, az) = (x + dx, y + dy, z + dz);
            if (ax >= 0 && ay >= 0 && az >= 0 && ax < w && ay < h && az < d)
            {
                var neighbour = grid.Index(ax, ay, az);
                grid.Seal(neighbour);
                if (cutFaces is not null && grid.MaterialAt(neighbour) != 0)
                {
                    // 隣のセルの、消えたセルを向いた面（+X, −X, +Y, −Y, +Z, −Z の 0..5）。
                    var face = dx == 1 ? 1 : dx == -1 ? 0 : dy == 1 ? 3 : dy == -1 ? 2 : dz == 1 ? 5 : 4;
                    cutFaces.Add(new VoxelCutFace(ax, ay, az, (byte)face));
                }
            }
        }
    }

    /// <summary>取り去ったセルのうち、肉・臓器（湯気と焼ける音を出す組織）の数。</summary>
    private static int CountTissue(VoxelGrid grid, List<RemovedVoxel> removed)
    {
        var n = 0;
        foreach (var r in removed)
        {
            n += grid.Palette[r.Material].Tissue is VoxelTissue.Flesh or VoxelTissue.Organ ? 1 : 0;
        }

        return n;
    }

    /// <summary>焼き切った後の体の始末（プレス・武器と同じ道）: 部位の質量を残ったセルへ、骨が断たれたら先を落とし、臓器が壊れたら死なせる。</summary>
    private void AfterBurnOfPart(Fighter victim, VoxelPart part, PlasmaBurn burn)
    {
        if (burn.Cells == 0)
        {
            return;
        }

        part.Body.UpdateMass();
        victim.Cauterize(part, _ablated); // 刃の熱が切り口を固める: 焼いて断った動脈・臓器は噴き出さない（_ablated はこの焼き切りで消えたセル）
        if (victim.Voxels is not { } voxels)
        {
            return;
        }

        if (part.FragmentOf is null && voxels.BreakIfSevered(part.Body.BodyId) is { } broken)
        {
            BreakBone(victim, broken, Math.Clamp(burn.Cells / 40f, 0.3f, 1f), "plasma");
        }

        if (!victim.IsDead && voxels.DeathCause() is { } cause)
        {
            victim.Die(cause);
        }
    }

    // ── 見た目（試合に響かない: 効果の乱数 Jitter・描くだけの光と粒）

    private readonly List<VoxelCutFace> _plasmaCutFaces = [];
    private readonly List<(Vector3 Position, float Strength, Vector3 Color, float Age)> _plasmaFlashes = [];

    /// <summary>当たった所の一瞬の光が消えるまで [s]。</summary>
    private const float PlasmaFlashSeconds = 0.14f;

    // 1 を超える分は光ってにじむ（HDR）。
    /// <summary>刃の色の火花（HDR）: 刃の色を明るく。</summary>
    private static Vector4 SparkOf(Vector3 hue) => new(hue * 2.6f, 1f);

    private static readonly Vector4 PlasmaWhite = new(2.2f, 2.5f, 3f, 1f);

    private void AddPlasmaFlash(Vector3 at, float strength, Vector3 color)
    {
        if (_plasmaFlashes.Count < 24)
        {
            _plasmaFlashes.Add((at, strength, color, 0f));
        }
    }

    /// <summary>
    /// 焼かれた組織がプラズマになって飛び散る: 青白い粒と、肉・臓器ならオレンジの粒（焼けた組織）が、刃の振りの勢いを乗せて四方へ散り、
    /// 光って冷めながら落ちる。触れただけ（セルが消えない）でも小さく散る。大きな光る塊が数個、ゆっくり飛ぶ。
    /// </summary>
    private void PlasmaEjecta(Vector3 point, Vector3 swing, int cells, float heat, Vector3 hue, bool sounding)
    {
        var touchOnly = cells == 0;
        var count = touchOnly ? (heat > 0f ? 3 : 0) : Math.Min(64, 10 + (3 * cells));
        for (var k = 0; k < count; k++)
        {
            var scatter = new Vector3(Jitter(), Jitter(), Jitter());
            var dir = Vector3.Normalize((scatter * 1.1f) + (swing * 0.55f) + new Vector3(0f, 0.25f, 0f) + new Vector3(1e-4f));
            var speed = (touchOnly ? 1.2f : 2f) + (4f * MathF.Abs(Jitter()));
            var color = Vector4.Lerp(SparkOf(hue), PlasmaWhite, 0.6f * MathF.Abs(Jitter())); // 刃の色から白熱の芯の色へ: 何を焼いても刃の色の火花
            var size = 0.0028f + (0.0035f * MathF.Abs(Jitter()));
            _debris.Spawn(point, dir * speed, Quaternion.Identity, new Vector3(size), Vector3.Zero, color, life: 0.35f + (0.55f * MathF.Abs(Jitter())), glow: true,
                tag: VoxelBreakSound.SparkTag, heat: 0.9f, trail: BoneTrail);
        }

        if (touchOnly)
        {
            return;
        }

        // プラズマ化した組織の塊（大きく光ってゆっくり飛ぶ）。
        for (var k = 0; k < Math.Min(4, 1 + (cells / 6)); k++)
        {
            var dir = Vector3.Normalize((new Vector3(Jitter(), Jitter(), Jitter()) * 0.9f) + (swing * 0.4f) + new Vector3(0f, 0.5f, 0f) + new Vector3(1e-4f));
            var color = Vector4.Lerp(SparkOf(hue), PlasmaWhite, 0.6f * MathF.Abs(Jitter()));
            _debris.Spawn(point, dir * (0.8f + (1.6f * MathF.Abs(Jitter()))), Quaternion.Identity, new Vector3(0.007f + (0.004f * MathF.Abs(Jitter()))), Vector3.Zero, color,
                life: 0.7f + (0.5f * MathF.Abs(Jitter())), glow: true, tag: VoxelBreakSound.SparkTag, heat: 1f, trail: BoneTrail);
        }

        if (sounding)
        {
            AddPlasmaFlash(point, 0.9f + MathF.Min(1.2f, cells / 40f), hue);
        }
    }

    /// <summary>刃どうしがぶつかった所の爆ぜ: 四方へ高速で飛ぶ青白い火花と、強い一瞬の光（始まりの歩は一回り強い）。</summary>
    private void PlasmaClashBurst(Vector3 point, Vector3 normal, float approach, bool fresh, Vector3 hueA, Vector3 hueB)
    {
        var strength = Math.Clamp(approach / 8f, 0.2f, 1f);
        var count = (int)((36f + (60f * strength)) * (fresh ? 1f : 0.5f));
        for (var k = 0; k < count; k++)
        {
            var dir = Vector3.Normalize(new Vector3(Jitter(), Jitter(), Jitter()) + (normal * 0.35f * Jitter()) + new Vector3(1e-4f));
            var speed = 3f + (9f * strength * MathF.Abs(Jitter())) + (2f * MathF.Abs(Jitter()));
            var color = Vector4.Lerp(SparkOf(k % 2 == 0 ? hueA : hueB), PlasmaWhite, 0.6f * MathF.Abs(Jitter())); // 2 本の刃の色を半々に
            _debris.Spawn(point, dir * speed, Quaternion.Identity, new Vector3(0.003f + (0.003f * MathF.Abs(Jitter()))), Vector3.Zero, color,
                life: 0.3f + (0.5f * MathF.Abs(Jitter())), glow: true, tag: VoxelBreakSound.SparkTag, heat: 1f, trail: BoneTrail);
        }

        AddPlasmaFlash(point, (1.8f + (2.2f * strength)) * (fresh ? 1.3f : 1f), Vector3.Normalize(hueA + hueB));
    }

    /// <summary>振っている刃からこぼれる熱の粒（先ほど多い）。速い刃ほど多く、光って尾を引いて消える。</summary>
    private void ShedEmbers(Weapon weapon)
    {
        var s = _world.GetState(weapon.Body.BodyId);
        var (root, end) = PlasmaBlade.AxisWorld(s.Position, s.Orientation);
        var tip = s.LinearVelocity + Vector3.Cross(s.AngularVelocity, end - s.Position);
        var speed = tip.Length();
        if (speed < 2f || MathF.Abs(Jitter()) > 0.35f * MathF.Min(2f, speed / 4f))
        {
            return;
        }

        var along = MathF.Sqrt(MathF.Abs(Jitter())); // 先寄り
        var at = Vector3.Lerp(root, end, along);
        var v = (new Vector3(Jitter(), Jitter(), Jitter()) * 0.7f) - (tip * 0.1f);
        _debris.Spawn(at, v, Quaternion.Identity, new Vector3(0.0025f), Vector3.Zero, MathF.Abs(Jitter()) < 0.5f ? SparkOf(weapon.Plasma?.Hue ?? PlasmaBlade.BlueHue) : PlasmaWhite, life: 0.2f + (0.25f * MathF.Abs(Jitter())),
            glow: true, tag: VoxelBreakSound.SparkTag, heat: 0.8f, trail: BoneTrail);
    }
}

/// <summary>
/// 刃が 1 歩で焼いた物: 所・取り去ったセルの数・注いだ熱 [J]・刃の先の速さ [m/s]・刃・焼かれた人（と部位）か物・音を鳴らす歩か・うち肉と臓器のセルの数。
/// </summary>
public sealed record PlasmaBurn(Vector3 Point, int Cells, float Heat, float TipSpeed, Weapon Blade, Fighter? Victim, BodyPartKind? Part, Weapon? Target, bool Sounding, int TissueCells);

/// <summary>
/// 刃どうしが 1 歩で押し合った所: 所・近づく速さ [m/s]・加えた力積 [N·s]・2 本の刃・音を鳴らす歩か・押し合いが始まった歩か。
/// </summary>
public sealed record PlasmaClash(Vector3 Point, float ApproachSpeed, float Impulse, Weapon A, Weapon B, bool Sounding, bool Fresh);

/// <summary>出ている刃 1 本の様子（描画・光源・音）: 武器・刃の根元と先（ワールド）・半径・先の速さ [m/s]。</summary>
public readonly record struct PlasmaBladeView(Weapon Weapon, Vector3 Root, Vector3 End, float Radius, float TipSpeed);
