using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Weapons;

namespace MiniRing.Training;

/// <summary>
/// 刃の軌道の幾何の記録（読むだけ。試合を変えない）: 毎歩、両者の体の部位の箱・握る武器の刃（握り・鍔・切っ先・切っ先の速度・残った形の箱）・
/// はめた盾（中心・法線・半径）と、その歩の接触（当たり・刃どうし・刃と盾・刃と体。点・法線・近づく速さ）を世界座標で 1 行の JSON に書く。
/// 解析と描画は <c>tools/swinggeom/</c>（狙い・軌道の良し悪し・外し・受けの分け、エージェント用の図）。
/// 座標: 世界（m、Y が上）。部位の箱は、ボクセルの体ならその部位の残ったセルを囲む箱（削れ・断たれを映す）、無ければ骨組みの箱。
/// 部位の左右は本人から見た左右（Aigis の Left 部位 = -X = 本人の右）。
/// </summary>
public sealed class SwingGeometryLedger
{
    /// <summary>行の形の版（読む側が確かめる）。</summary>
    public const int Format = 1;

    private readonly BoxingGame _game;
    private readonly TextWriter _out;
    private readonly int _every;
    private int _step;

    public SwingGeometryLedger(BoxingGame game, TextWriter output, int every = 1)
    {
        _game = game;
        _out = output;
        _every = Math.Max(1, every);
    }

    public static string FileName(string red, string blue, int seed) => $"{red}-{blue}-{seed}.geom.jsonl";

    /// <summary>先頭の 1 行（版・コマンドなど）。</summary>
    public void WriteHeader(IReadOnlyDictionary<string, string> meta)
    {
        var sb = new StringBuilder("{\"kind\":\"meta\",\"format\":").Append(Format);
        foreach (var (k, v) in meta)
        {
            sb.Append(",\"").Append(k).Append("\":\"").Append(v.Replace("\\", "/").Replace("\"", "'")).Append('"');
        }

        _out.WriteLine(sb.Append('}').ToString());
    }

    /// <summary><see cref="BoxingGame.Step"/> の後に毎歩呼ぶ。接触は毎歩、体と刃の形は <c>every</c> 歩ごと。</summary>
    public void Observe(float t)
    {
        var events = Events();
        var full = _step++ % _every == 0;
        if (!full && events.Length == 0)
        {
            return;
        }

        var sb = new StringBuilder(full ? 4096 : 256);
        sb.Append("{\"kind\":\"step\",\"t\":").Append(F(t));
        if (full)
        {
            sb.Append(",\"f\":[");
            Fighter(sb, _game.Player);
            sb.Append(',');
            Fighter(sb, _game.Cpu);
            sb.Append(']');
        }

        if (events.Length > 0)
        {
            sb.Append(",\"ev\":[").Append(events).Append(']');
        }

        _out.WriteLine(sb.Append('}').ToString());
    }

    private void Fighter(StringBuilder sb, Fighter f)
    {
        sb.Append("{\"con\":").Append(F(f.Consciousness)).Append(",\"down\":").Append(f.IsKnockedDown ? 1 : 0).Append(",\"dead\":").Append(f.IsDead ? 1 : 0);
        sb.Append(",\"parts\":[");
        var first = true;
        foreach (var id in f.AllParts)
        {
            if (!first)
            {
                sb.Append(',');
            }

            first = false;
            var s = _game.World.GetState(id);
            var (center, half) = PartBox(f, id, s);
            sb.Append("{\"k\":\"").Append(f.KindOf(id)).Append("\",\"s\":\"").Append(SideOf(f, id)).Append("\",\"d\":").Append(f.IsDetachedPart(id) ? 1 : 0);
            sb.Append(",\"c\":"); V(sb, center);
            sb.Append(",\"q\":"); Q(sb, s.Orientation);
            sb.Append(",\"h\":"); V(sb, half);
            sb.Append(",\"v\":"); V(sb, s.LinearVelocity);
            sb.Append('}');
        }

        sb.Append(']');
        if (_game.WeaponOf(f) is { } held)
        {
            sb.Append(",\"w\":");
            Blade(sb, f, held);
        }

        foreach (var hand in new[] { Hand.Left, Hand.Right })
        {
            if (_game.GloveOf(f, hand) is { Kind: WeaponKind.Shield } shield)
            {
                sb.Append(",\"shield\":");
                Shield(sb, shield);
                break;
            }
        }

        sb.Append('}');
    }

    /// <summary>部位の箱: ボクセルの体ならその部位の残ったセルを囲む箱（体の向きのまま、中心だけ世界へ）。</summary>
    private static (Vector3 Center, Vector3 Half) PartBox(Fighter f, int id, Aigis.Physics.BodyState s)
    {
        if (f.Voxels?.PartOf(id) is { } vp && vp.Body.Grid.OccupiedBounds() is { } b)
        {
            return (s.Position + Vector3.Transform(vp.Body.GridCenterLocal + b.Center, s.Orientation), b.HalfExtents);
        }

        return (s.Position, f.HalfExtentsOf(id));
    }

    private static string SideOf(Fighter f, int id)
    {
        var p = f.Parts;
        // Aigis の Left 部位は -X 側 = 本人の右。
        if (id == p.LeftUpperArm || id == p.LeftForearm || id == p.LeftThigh || id == p.LeftShin || id == p.LeftFoot)
        {
            return "R";
        }

        return id == p.RightUpperArm || id == p.RightForearm || id == p.RightThigh || id == p.RightShin || id == p.RightFoot ? "L" : "-";
    }

    private void Blade(StringBuilder sb, Fighter f, Weapon held)
    {
        var hand = f.WieldedBody(Hand.Left) == held.Body.BodyId && f.WieldedBody(Hand.Right) != held.Body.BodyId ? Hand.Left : Hand.Right;
        var mirrored = Weapon.MirroredOn(held.Kind, hand);
        var ws = _game.World.GetState(held.Body.BodyId);
        var grip = Weapon.GripOf(held.Kind, mirrored);
        var tip = Weapon.TipOf(held.Kind);
        var guardX = HandleMaxOrNull(held.Kind) ?? grip.X;
        // 折れた刃: 残ったセルの箱の +X の端までが本当の切っ先（TipOf は元の形の値のまま）。
        var bounds = held.Body.Grid.OccupiedBounds();
        var reachX = bounds is { } bb ? held.Body.GridCenterLocal.X + bb.Center.X + bb.HalfExtents.X : tip.X;
        var tipNow = tip with { X = MathF.Min(tip.X, reachX) };
        Vector3 W(Vector3 local) => ws.Position + Vector3.Transform(local, ws.Orientation);
        var tipWorld = W(tipNow);
        var tipVel = ws.LinearVelocity + Vector3.Cross(ws.AngularVelocity, tipWorld - ws.Position);
        sb.Append("{\"kind\":\"").Append(held.Kind).Append("\",\"hand\":\"").Append(hand == Hand.Left ? "R" : "L").Append('"');
        sb.Append(",\"grip\":"); V(sb, W(grip));
        sb.Append(",\"guard\":"); V(sb, W(new Vector3(guardX, grip.Y, grip.Z)));
        sb.Append(",\"tip\":"); V(sb, tipWorld);
        sb.Append(",\"tipv\":"); V(sb, tipVel);
        // 刃の面の向き（ローカル -Y が刃・+Z が厚みの向き）: 受けの角度と、刃で当たったか鎬で当たったかを見る用。
        sb.Append(",\"edge\":"); V(sb, Vector3.Transform(-Vector3.UnitY, ws.Orientation));
        if (bounds is { } box)
        {
            sb.Append(",\"box\":{\"c\":"); V(sb, W(held.Body.GridCenterLocal + box.Center));
            sb.Append(",\"q\":"); Q(sb, ws.Orientation);
            sb.Append(",\"h\":"); V(sb, box.HalfExtents);
            sb.Append('}');
        }

        sb.Append('}');
    }

    private static float? HandleMaxOrNull(WeaponKind kind)
    {
        try
        {
            return Weapon.HandleSpanOf(kind).Max;
        }
        catch (ArgumentOutOfRangeException)
        {
            return null; // はめる物・柄の無い物
        }
    }

    private void Shield(StringBuilder sb, Weapon shield)
    {
        var ws = _game.World.GetState(shield.Body.BodyId);
        var b = shield.Body.Grid.OccupiedBounds();
        var center = b is { } bb ? ws.Position + Vector3.Transform(shield.Body.GridCenterLocal + bb.Center, ws.Orientation) : ws.Position;
        sb.Append("{\"c\":"); V(sb, center);
        sb.Append(",\"n\":"); V(sb, Vector3.Transform(Vector3.UnitX, ws.Orientation));
        sb.Append(",\"r\":").Append(F(Weapon.CoverRadiusOf(WeaponKind.Shield)));
        sb.Append('}');
    }

    /// <summary>この歩の当たり（武器 → 体）と、武器が触れた接触（刃どうし・刃と盾・刃と体）。</summary>
    private string Events()
    {
        var sb = new StringBuilder();
        foreach (var h in _game.WeaponHits)
        {
            var a = Side(h.Attacker);
            var v = Side(h.Victim);
            if (a < 0 || v < 0)
            {
                continue;
            }

            Sep(sb);
            sb.Append("{\"e\":\"hit\",\"a\":").Append(a).Append(",\"v\":").Append(v).Append(",\"part\":\"").Append(h.Part).Append("\",\"zone\":\"").Append(h.Zone);
            sb.Append("\",\"speed\":").Append(F(h.Speed)).Append(",\"cells\":").Append(h.Cells).Append(",\"p\":"); V(sb, h.Point);
            sb.Append(",\"swing\":"); V(sb, h.Swing);
            sb.Append('}');
        }

        foreach (var c in _game.RecentCuts)
        {
            if (!c.Touched)
            {
                continue;
            }

            var a = Label(c.A);
            var b = Label(c.B);
            if (a is null && b is null)
            {
                continue;
            }

            Sep(sb);
            sb.Append("{\"e\":\"touch\",\"A\":\"").Append(a ?? "?").Append("\",\"B\":\"").Append(b ?? "?").Append("\",\"p\":"); V(sb, c.Point);
            sb.Append(",\"n\":"); V(sb, c.Normal);
            sb.Append(",\"dir\":"); V(sb, c.Direction);
            sb.Append(",\"approach\":").Append(F(c.ApproachSpeed)).Append(",\"force\":").Append(F(c.Force)).Append(",\"stopped\":").Append(c.Stopped ? 1 : 0);
            sb.Append(",\"rmA\":").Append(c.RemovedA.Count).Append(",\"rmB\":").Append(c.RemovedB.Count);
            sb.Append('}');
        }

        return sb.ToString();
    }

    /// <summary>接触の相手の名前: w0 / w1（握る武器）・h0 / h1（柄を握る拳）・s0 / s1（盾など、はめる物）・b0:Head（体の部位）・p（破片・床の物など）。</summary>
    private string? Label(Aigis.Physics.Voxels.VoxelBody body)
    {
        for (var side = 0; side < 2; side++)
        {
            var f = side == 0 ? _game.Player : _game.Cpu;
            if (_game.WeaponOf(f) is { } held)
            {
                if (held.Body == body)
                {
                    return $"w{side}";
                }

                for (var i = 1; i < held.Grids.Count; i++)
                {
                    if (held.Grids[i] == body)
                    {
                        return $"h{side}"; // 柄を握る拳の格子（武器の剛体に乗った持ち主の手）
                    }
                }
            }

            if (_game.GloveOf(f, Hand.Left)?.Body == body || _game.GloveOf(f, Hand.Right)?.Body == body)
            {
                return $"s{side}";
            }

            if (f.Voxels?.PartOf(body.BodyId) is { } part)
            {
                return $"b{side}:{part.Kind}";
            }
        }

        return _game.Weapons.Any(w => w.Body == body) ? "p" : null;
    }

    private int Side(Fighter f) => ReferenceEquals(f, _game.Player) ? 0 : ReferenceEquals(f, _game.Cpu) ? 1 : -1;

    private static void Sep(StringBuilder sb)
    {
        if (sb.Length > 0)
        {
            sb.Append(',');
        }
    }

    private static string F(float x) => float.IsFinite(x) ? x.ToString("0.#####", CultureInfo.InvariantCulture) : "0";

    private static void V(StringBuilder sb, Vector3 v) => sb.Append('[').Append(F(v.X)).Append(',').Append(F(v.Y)).Append(',').Append(F(v.Z)).Append(']');

    private static void Q(StringBuilder sb, Quaternion q) => sb.Append('[').Append(F(q.X)).Append(',').Append(F(q.Y)).Append(',').Append(F(q.Z)).Append(',').Append(F(q.W)).Append(']');
}
