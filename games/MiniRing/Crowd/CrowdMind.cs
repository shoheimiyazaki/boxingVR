using System.Numerics;
using MiniRing.Venues;

namespace MiniRing.Crowd;

/// <summary>
/// NPC が見ている状況（<see cref="CrowdMind"/> の入力）: 自分の体と、戦う選手と他の NPC の見える位置・速さ。数値はワールドの物理の空間。
/// 一覧はゲームが持つ使い回しの配列（毎歩の割り当てを出さない）。
/// </summary>
/// <param name="Self">自分の体フレーム（肩の中心・向き）。</param>
/// <param name="SelfCenter">自分の重心。</param>
/// <param name="Standing">立っているか（倒れた・起き上がり中なら偽）。</param>
/// <param name="ArmReach">腕の長さ [m]。</param>
/// <param name="Holding">何かを握っているか（店員のトレイ）。</param>
/// <param name="Fighters">戦う選手の胸の位置。</param>
/// <param name="FighterVelocities">戦う選手の重心の速さ（<paramref name="Fighters"/> と同じ並び）。</param>
/// <param name="Others">他の NPC の重心（自分を除く）。</param>
public readonly record struct CrowdSense(BodyFrame Self, Vector3 SelfCenter, bool Standing, float ArmReach, bool Holding,
    IReadOnlyList<Vector3> Fighters, IReadOnlyList<Vector3> FighterVelocities, IReadOnlyList<Vector3> Others);

/// <summary>
/// NPC の頭（docs/plans/STAGES_PLAN.md §5.1）: <see cref="FighterCommand"/> だけを出す小さな入力元（ボットと同じ契約、CLAUDE.md §1.1）。
/// 役の違いは「どこを目標にするか」だけで、体の動き・転び方・起き上がり方は体（<see cref="CrowdBody"/>）の物理から出る。
/// <list type="bullet">
/// <item><b>店員</b>（<see cref="VenueExtra.Waiter"/>）: 道の点を順に往復し、トレイを両手で胸の前に持つ。周りを見ない（ぶつかればトレイが飛ぶのは体の物理）。
/// 倒れたら握りを開く（転んだ人は持ち物を放して手をつく）。</item>
/// <item><b>野次馬</b>（<see cref="VenueExtra.Onlooker"/>）: 戦う 2 人の中点から決まった距離（輪）を保つ。近づいてくる人（選手）からは、近づく速さ ÷ 距離に比例して離れる
/// （飛んでくる人ほど・近いほど強く逃げる。閾値で分けない）。他の野次馬とは近いほど押し合って輪に広がる。</item>
/// </list>
/// 倒れた NPC も同じ目標を追い続ける（店員は次の点へ、野次馬は輪へ）: 起き上がるのは体の張りが許す高さまでで（<c>StandReach</c>）、それまでの手足の
/// 振り回しが近くの選手の脚にかかる。場合分けでなく、目標を追った結果として出る（§1.3）。判断は種を使わない決まった式（§1.6）。
/// </summary>
public sealed class CrowdMind
{
    /// <summary>道の点に着いたとみなす水平の距離 [m]（足の広がりほど: 層の歩きは 0.3 m/s で止まるまで 0.2〜0.3 m 流れる）。</summary>
    private const float ArriveRadius = 0.35f;

    /// <summary>野次馬が輪の距離のずれを歩く指令へ写す割合 [1/m]（ずれ 0.5 m で全力の歩き）。</summary>
    private const float RingGain = 2f;

    /// <summary>
    /// 野次馬が近づいてくる人から離れる強さ [s]: 指令 = 近づく速さ / 距離 × この値。人が 2 m/s で 1 m に迫れば 1（全力で離れる）。
    /// 歩いて寄ってくる選手（0.3 m/s を 2 m）は 0.075 で、輪の保ち方を崩さない。
    /// </summary>
    private const float FleeGain = 0.5f;

    /// <summary>他の NPC と押し合う距離 [m]（肩幅 2 つ分ほど。これより近いほど強く離れる）。</summary>
    private const float PersonalSpace = 0.9f;

    /// <summary>店員の歩く指令の大きさ（層の歩ける上限の割合: 指令 × 0.3 m/s。0.8 で 0.24 m/s のゆっくりした給仕の歩き）。</summary>
    private const float WaiterPace = 0.8f;

    private readonly VenueExtra _role;
    private readonly Vector2[] _path;
    private int _next;
    private int _direction = 1;
    private Vector3 _facing;

    /// <param name="role">役（会場のファイルの値）。</param>
    /// <param name="origin">会場の位置の基準（リングの面の中心）。</param>
    /// <param name="facing">始めの向き（水平）。</param>
    public CrowdMind(VenueExtra role, Vector3 origin, Vector3 facing)
    {
        _role = role ?? throw new ArgumentNullException(nameof(role));
        _path = role.PathPoints.Select(p => new Vector2(p.X + origin.X, p.Y + origin.Z)).ToArray();
        _facing = facing;
    }

    /// <summary>役。</summary>
    public VenueExtra Role => _role;

    /// <summary>今向かっている道の点の番号（店員。道が無ければ −1）。</summary>
    public int NextPoint => _path.Length == 0 ? -1 : _next;

    /// <summary>1 歩の指令。</summary>
    public FighterCommand Read(in CrowdSense sense)
    {
        var move = _role.Role == VenueExtra.Waiter ? WaiterMove(sense) : OnlookerMove(sense);
        var flat = new Vector3(move.X, 0f, move.Z);
        var face = _role.Role == VenueExtra.Waiter ? flat : TowardFight(sense);
        if (face.LengthSquared() > 1e-4f)
        {
            _facing = Vector3.Normalize(face);
        }

        var length = flat.Length();
        if (length > 1f)
        {
            flat /= length;
        }

        var (left, right) = Hands(sense);
        return new FighterCommand(flat, _facing, left, right);
    }

    /// <summary>
    /// 手の目標: トレイを握っていれば胸の前の腰の高さに両手（トレイの縁を持つ。トレイの面は水平・+Z の縁が手前: Y 軸まわりに半回転）、
    /// 倒れていれば握りを開き、手は体の前の低い所（床へ手をつく向き）へ。何も持たない立ち姿は腕を下ろして体の前で軽く構える。
    /// </summary>
    private static (HandCommand Left, HandCommand Right) Hands(in CrowdSense sense)
    {
        if (!sense.Standing)
        {
            var low = new Vector3(0.25f, -0.55f, 0.35f) * sense.ArmReach;
            return (new HandCommand(low, false, LetGo: sense.Holding), new HandCommand(low with { X = -low.X }, false, LetGo: sense.Holding));
        }

        if (sense.Holding)
        {
            var tray = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI);
            var hold = new Vector3(0.15f, -0.3f, 0.3f);
            return (new HandCommand(hold, true, Orientation: tray), new HandCommand(hold with { X = -hold.X }, true, Orientation: tray));
        }

        var rest = new Vector3(0.18f, -0.45f, 0.2f) * sense.ArmReach;
        return (new HandCommand(rest, false), new HandCommand(rest with { X = -rest.X }, false));
    }

    /// <summary>店員: 次の道の点へ歩く。着いたら次の点へ（端で折り返す）。道が無ければ立っている。</summary>
    private Vector3 WaiterMove(in CrowdSense sense)
    {
        if (_path.Length == 0)
        {
            return Vector3.Zero;
        }

        var here = new Vector2(sense.SelfCenter.X, sense.SelfCenter.Z);
        if (Vector2.Distance(here, _path[_next]) < ArriveRadius && _path.Length > 1)
        {
            if (_next + _direction is var step && (step < 0 || step >= _path.Length))
            {
                _direction = -_direction;
            }

            _next += _direction;
        }

        var to = _path[_next] - here;
        var distance = to.Length();
        if (distance < 1e-4f)
        {
            return Vector3.Zero;
        }

        // 着く手前で緩める（止まるまでの流れ）。
        var pace = WaiterPace * MathF.Min(1f, distance / ArriveRadius);
        return new Vector3(to.X, 0f, to.Y) / distance * pace;
    }

    /// <summary>野次馬: 戦いの中点から輪の距離を保ち、近づいてくる人から離れ、他の NPC と押し合う（どれも連続の量の和）。</summary>
    private Vector3 OnlookerMove(in CrowdSense sense)
    {
        var self = sense.SelfCenter with { Y = 0f };
        var move = Vector3.Zero;
        if (sense.Fighters.Count > 0)
        {
            var center = Vector3.Zero;
            for (var i = 0; i < sense.Fighters.Count; i++)
            {
                center += sense.Fighters[i] with { Y = 0f };
            }

            center /= sense.Fighters.Count;
            var out_ = self - center;
            var distance = out_.Length();
            var radial = distance > 1e-3f ? out_ / distance : Vector3.UnitX;
            move += radial * Math.Clamp((_role.Ring - distance) * RingGain, -1f, 1f);
        }

        for (var i = 0; i < sense.Fighters.Count; i++)
        {
            var away = self - (sense.Fighters[i] with { Y = 0f });
            var distance = MathF.Max(away.Length(), 0.3f);
            var dir = away / distance;
            var closing = Vector3.Dot(sense.FighterVelocities[i] with { Y = 0f }, dir); // 正 = こちらへ近づく
            if (closing > 0f)
            {
                move += dir * (closing / distance * FleeGain);
            }
        }

        for (var i = 0; i < sense.Others.Count; i++)
        {
            var away = self - (sense.Others[i] with { Y = 0f });
            var distance = away.Length();
            if (distance < PersonalSpace && distance > 1e-3f)
            {
                move += away / distance * ((PersonalSpace - distance) / PersonalSpace);
            }
        }

        return move;
    }

    /// <summary>戦いの中点への水平の向き（野次馬はそちらを見る）。</summary>
    private static Vector3 TowardFight(in CrowdSense sense)
    {
        if (sense.Fighters.Count == 0)
        {
            return Vector3.Zero;
        }

        var center = Vector3.Zero;
        for (var i = 0; i < sense.Fighters.Count; i++)
        {
            center += sense.Fighters[i];
        }

        var to = (center / sense.Fighters.Count) - sense.SelfCenter;
        return to with { Y = 0f };
    }
}
