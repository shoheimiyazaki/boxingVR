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
        var v = spec.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        if (v.Length is not (5 or 6))
        {
            throw new ArgumentException("--pose x,y,z,方位角,仰角[,回り] の 5 または 6 つの数が要ります。");
        }

        // 回り: 刀の軸まわり [rad]（基準は刃が真下。Studio の pose 場面が出す 6 つ目の数）
        var blade = SwordForms.Direction(v[3], v[4]);
        var reference = -Vector3.UnitY - (Vector3.Dot(-Vector3.UnitY, blade) * blade);
        reference = reference.LengthSquared() > 1e-6f ? Vector3.Normalize(reference) : Vector3.UnitZ;
        var edge = Vector3.Transform(reference, Quaternion.CreateFromAxisAngle(blade, v.Length == 6 ? v[5] : 0f));
        return SwordForms.Block(new Vector3(v[0], v[1], v[2]), blade, edge, spacing);
    }

    public HoldControl(string spec, float spacing) => _frame = Parse(spec, spacing);

    public HoldControl(MotionFrame frame) => _frame = frame;

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        var toOpponent = sense.OpponentChest - sense.Self.Origin;
        toOpponent.Y = 0f;
        var face = toOpponent.LengthSquared() > 1e-6f ? Vector3.Normalize(toOpponent) : sense.Self.Forward;
        return MotionImitation.ToCommand(_frame, sense, face, 0f, 0f, 0.5f) with { MoveWorld = Vector3.Zero, Stance = SwordForms.KatanaFeet };
    }
}
