using System.Globalization;
using System.Numerics;
using MiniRing.Motion;

namespace MiniRing.Arena;

/// <summary>
/// 静止した構えを取って止まる入力（確かめ用、<c>holdpose --pose x,y,z,方位角,仰角</c>）: 握りの手の位置（体フレーム、腕の長さ = 1）と刀の向き
/// （方位角: 正 = 左、仰角: 正 = 上 [rad]）だけを目標に渡し、体はバネで追う（姿勢を書き込まない）。相手の方を向いて立つだけ。
/// </summary>
internal sealed class HoldControl : IFighterControl
{
    private readonly MotionFrame _frame;

    public static MotionFrame Parse(string spec, float spacing)
    {
        var parts = spec.Split(";左="); // Studio の pose 場面の行: 左手を別に置いたら後ろに付く
        var v = parts[0].Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        if (v.Length is not (5 or 6))
        {
            throw new ArgumentException("--pose x,y,z,方位角,仰角[,回り] の 5 または 6 つの数が要ります。");
        }

        // 回り: 刀の軸まわり [rad]（基準は刃が真下。Studio の pose 場面が出す 6 つ目の数）
        var blade = SwordForms.Direction(v[3], v[4]);
        var reference = -Vector3.UnitY - (Vector3.Dot(-Vector3.UnitY, blade) * blade);
        reference = reference.LengthSquared() > 1e-6f ? Vector3.Normalize(reference) : Vector3.UnitZ;
        var edge = Vector3.Transform(reference, Quaternion.CreateFromAxisAngle(blade, v.Length == 6 ? v[5] : 0f));
        var frame = SwordForms.Block(new Vector3(v[0], v[1], v[2]), blade, edge, spacing) with { Left = new Vector3(v[0], v[1], v[2]) - (blade * spacing) };
        if (parts.Length == 1) { return frame; }
        var l = parts[1].Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        return l.Length == 3 ? frame with { Left = new Vector3(l[0], l[1], l[2]) } : throw new ArgumentException("左= は x,y,z の 3 つの数です。");
    }

    public HoldControl(string spec, float spacing) => _frame = Parse(spec, spacing);

    public HoldControl(MotionFrame frame) => _frame = frame;

    /// <summary>足の置き方（既定は刀。棒などは教科書の値、null で体の調整の構え）。</summary>
    public FootStance? Feet { get; init; } = SwordForms.KatanaFeet;

    /// <summary>この構え（両手で握った状態）から <see cref="RampSeconds"/> かけて目標へ移る。Studio で手を動かして作るのと同じ条件。null なら最初から目標。</summary>
    public MotionFrame? From { get; init; }

    /// <summary>両手で握って落ち着くまで待つ時間 [s]。</summary>
    public float SettleSeconds { get; init; } = 3f;

    /// <summary>移る時間 [s]。</summary>
    public float RampSeconds { get; init; } = 1f;

    private float _time;

    private MotionFrame Now()
    {
        if (From is not { } from) { return _frame; }
        var u = Math.Clamp((_time - SettleSeconds) / RampSeconds, 0f, 1f);
        var blade = SwordForms.Slerp(from.Blade, _frame.Blade, u);
        return _frame with
        {
            Right = Vector3.Lerp(from.Right, _frame.Right, u),
            Left = Vector3.Lerp(from.Left, _frame.Left, u),
            Blade = blade,
            Edge = SwordMotion.Perpendicular(Vector3.Lerp(from.Edge, _frame.Edge, u), blade),
        };
    }

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        _time += dt;
        var toOpponent = sense.OpponentChest - sense.Self.Origin;
        toOpponent.Y = 0f;
        var face = toOpponent.LengthSquared() > 1e-6f ? Vector3.Normalize(toOpponent) : sense.Self.Forward;
        return MotionImitation.ToCommand(Now(), sense, face, 0f, 0f, 0.5f) with { MoveWorld = Vector3.Zero, Stance = Feet };
    }
}
