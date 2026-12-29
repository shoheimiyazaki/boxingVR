using System.Numerics;

namespace MiniRing.Motion;

/// <summary>
/// 型の経路への教育の差分（CLAUDE.md §1.8: 教育は技の経路・タイミング・間合いだけ）。教科書の型（<see cref="SwordMotion"/>）の目標の時間変化を、
/// 型ごとに少しだけ変える: 時計の速さ・胴のひねりの大きさ・両手の高さ・頭の前への出し・間合い。筋力・質量・材料・威力の倍率は無い（§1.7）。
/// 振りが速くなるのは目標が速く動いた結果を体がバネで追うからで、追い切れなければ目標から遅れる（§1.1）。
/// 型の種類で式を分けない（§1.3）: どの型にも同じ変換を掛ける。既定値（<see cref="Identity"/>）では型はそのまま。
/// </summary>
/// <param name="Tempo">型の時計の速さの倍率（1 で教科書の速さ。2 なら同じ経路を半分の時間で）。腰の歩く速さも同じ倍率にして、同じ距離を踏み込む。</param>
/// <param name="Twist">胴のひねりの目標の倍率（1 で教科書のまま。大きいほど、ひねって貯めて戻すバネが大きい）。</param>
/// <param name="Lift">両手の目標の高さのずれ [腕の長さ]（型の全部の間。上へ正。刃が通る高さが変わる）。</param>
/// <param name="Lean">頭の目標の前へのずれ [腕の長さ]（型の全部の間。前へ正。体を打ちへ乗せる）。</param>
/// <param name="Reach">間合いのずれ [m]（型の動きから出す間合い <see cref="StrikeDrill.ReachOf"/> に足す。負なら近くから打ち込み、深く斬る）。</param>
/// <param name="Follow">相手の頭の高さを追う割合（型を出す瞬間の、相手の頭と自分の頭の高さの差のこの割合だけ、両手の通り道を上下へずらす。0 で体格を問わず同じ通り道、
/// 1 で頭の高さの差だけそのまま）。見えている相手の体（背・構え）から引く、相手ごとの備え（§1.8）。</param>
/// <param name="Tilt">刃の向きの目標を上へ起こす角 [rad]（型の全部の間。右手を中心に、柄ごと起こす。真上・真下を向く刃ほど小さく、連続に 0 になる）。
/// 速い振りでは体の刃が目標に遅れ、追いつく間に切っ先が下がる（首の高さの水平の薙ぎで 40° ほど、docs/ONE_CUT.md）。その分を目標の側で先に起こしておく。</param>
/// <param name="Yaw">両手と刃の通り道を、体の真ん中の縦の軸のまわりに回す角 [rad]（型の全部の間）。両手で速く振り下ろすと、前の手が後ろの手より横へずれて刃が 12〜17° 横を向き、
/// 剣先が的の横を通る（中段の相手への面で、刀 15〜20 cm、長い竹刀は 20〜40 cm。2026-12-23）。その分を目標の側で先に戻しておく。</param>
/// <param name="Seek">最初の打ちで相手の刀を狙う割合（0 = 決まった通り道のまま、1 = その時に相手の刀があると読んだ所へ、両手の通り道をいちばん短いずれだけ寄せる）。
/// 払ってから打つ連続技のため（<see cref="Bots.BladeSeek"/>）。2 つ目からの打ちは元の通り道。打ちが 1 つの型では何もしない。</param>
public sealed record FormTune(float Tempo = 1f, float Twist = 1f, float Lift = 0f, float Lean = 0f, float Reach = 0f, float Follow = 0f, float Tilt = 0f, float Yaw = 0f, float Seek = 0f)
{
    /// <summary>何も変えない差分。</summary>
    public static FormTune Identity { get; } = new();

    /// <summary>範囲の検査（どれも型の形が保たれる幅。外は <see cref="ArgumentOutOfRangeException"/>）。</summary>
    public FormTune Validated(string name)
    {
        Bots.WeaponStyle.InRange(Tempo, 0.5f, 2.5f, $"Forms.{name}.Tempo");
        Bots.WeaponStyle.InRange(Twist, 0f, 2.5f, $"Forms.{name}.Twist");
        Bots.WeaponStyle.InRange(Lift, -0.5f, 0.5f, $"Forms.{name}.Lift");
        Bots.WeaponStyle.InRange(Lean, -0.3f, 0.3f, $"Forms.{name}.Lean");
        Bots.WeaponStyle.InRange(Reach, -0.4f, 0.4f, $"Forms.{name}.Reach");
        Bots.WeaponStyle.InRange(Follow, -0.5f, 1.5f, $"Forms.{name}.Follow");
        Bots.WeaponStyle.InRange(Tilt, -1f, 1f, $"Forms.{name}.Tilt");
        Bots.WeaponStyle.InRange(Yaw, -0.6f, 0.6f, $"Forms.{name}.Yaw");
        Bots.WeaponStyle.InRange(Seek, 0f, 1f, $"Forms.{name}.Seek");
        return this;
    }

    /// <summary>
    /// 両手の通り道を上下へ <paramref name="lift"/> [腕の長さ] ずらした型（<see cref="Follow"/> で、型を出す瞬間に相手の頭の高さへ合わせる。0 なら同じ物）。
    /// </summary>
    public static SwordMotion Raised(SwordMotion motion, float lift)
    {
        ArgumentNullException.ThrowIfNull(motion);
        if (lift == 0f)
        {
            return motion;
        }

        var up = new Vector3(0f, lift, 0f);
        return motion with { Frames = motion.Frames.Select(f => f with { Right = f.Right + up, Left = f.Left + up }).ToList() };
    }

    /// <summary>
    /// 型を出す瞬間の両手のずらし [腕の長さ]: 相手の頭と自分の頭の高さの差 [m] の <see cref="Follow"/> の割合を腕の長さで割る（±0.5 で止める: 型の形が保たれる幅）。
    /// </summary>
    public static float FollowLift(float follow, float opponentHeadY, float selfHeadY, float armReach) =>
        follow == 0f || armReach <= 0f ? 0f : Math.Clamp(follow * (opponentHeadY - selfHeadY) / armReach, -0.5f, 0.5f);

    /// <summary>両手で握っていると見なす、左手から剣の軸までの距離 [腕の長さ]（盾・空の手は軸から離れているので動かさない）。</summary>
    private const float OnHilt = 0.08f;

    /// <summary>1 フレームの刃を上へ <paramref name="tilt"/> [rad] 起こす（<see cref="Tilt"/>）: 右手を中心に、柄を握る左手・刃の向きも同じだけ回す。</summary>
    private static MotionFrame Tilted(MotionFrame f, float tilt)
    {
        var turn = Vector3.Cross(f.Blade, Vector3.UnitY) * tilt; // 長さ = 水平の成分 × 角。真上・真下で 0 になる
        var angle = turn.Length();
        if (angle < 1e-6f)
        {
            return f;
        }

        var q = Quaternion.CreateFromAxisAngle(turn / angle, angle);
        var left = f.Left - f.Right;
        var held = (left - (f.Blade * Vector3.Dot(left, f.Blade))).Length() < OnHilt;
        return f with
        {
            Blade = Vector3.Normalize(Vector3.Transform(f.Blade, q)),
            Edge = Vector3.Normalize(Vector3.Transform(f.Edge, q)),
            Left = held && f.LeftEdge == default ? f.Right + Vector3.Transform(left, q) : f.Left,
        };
    }

    /// <summary>1 フレームの両手と刃を、体の縦の軸のまわりに <paramref name="q"/> だけ回す（<see cref="Yaw"/>）。胴・頭・足はそのまま。</summary>
    private static MotionFrame Turned(MotionFrame f, Quaternion q) => f with
    {
        Right = Vector3.Transform(f.Right, q),
        Left = Vector3.Transform(f.Left, q),
        Blade = Vector3.Transform(f.Blade, q),
        Edge = Vector3.Transform(f.Edge, q),
        LeftFacing = Vector3.Transform(f.LeftFacing, q),
        LeftEdge = Vector3.Transform(f.LeftEdge, q),
    };

    /// <summary>型 <paramref name="motion"/> に差分を掛けた型（<see cref="Identity"/> なら同じ物を返す）。</summary>
    public SwordMotion Apply(SwordMotion motion)
    {
        ArgumentNullException.ThrowIfNull(motion);
        if (this == Identity)
        {
            return motion;
        }

        var lift = new Vector3(0f, Lift, 0f);
        var lean = new Vector3(0f, 0f, Lean);
        var yaw = Quaternion.CreateFromAxisAngle(Vector3.UnitY, Yaw);
        var frames = motion.Frames.Select(f => Tilt == 0f ? f : Tilted(f, Tilt)).Select(f => Yaw == 0f ? f : Turned(f, yaw)).Select(f => f with
        {
            Right = f.Right + lift,
            Left = f.Left + lift,
            Head = f.Head + lean,
            Twist = f.Twist * Twist,
            Velocity = f.Velocity * Tempo,
        }).ToList();
        return motion with
        {
            FrameTime = motion.FrameTime / Tempo,
            Frames = frames,
            StrikeUntil = motion.StrikeUntil / Tempo,
            // 的を通る時刻も同じ時計で縮める（フレームの番号は変わらない）。
            Strikes = motion.Strikes is { } strikes ? [.. strikes.Select(s => s / Tempo)] : null,
        };
    }
}
