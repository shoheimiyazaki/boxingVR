using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Render.Voxels;

namespace MiniRing.Weapons;

/// <summary>
/// ライトセーバーの刃（docs/LIGHTSABER.md）: 柄の口から伸びるプラズマの円柱。ボクセル（材質 <see cref="MiniRing.Voxels.BoxerAnatomy.Plasma"/>）で
/// 描くが、押す当たり（<c>VoxelContact</c>）の格子ではない: 刃に触れた物のセルは熱で取り去られ（<c>BoxingGame.ResolvePlasma</c>）、
/// 刃どうしは閉じ込めの場で押し合う。形は軸（局所 X の <see cref="From"/> → <see cref="AxisEnd"/>）のまわりの半径 <see cref="Radius"/> のカプセル。
/// 質量は持たない（武器の剛体の質量は柄の鋼だけ）。
/// </summary>
public sealed class PlasmaBlade
{
    private readonly VoxelVolume _volume;

    public PlasmaBlade()
    {
        Grid = Weapon.LightsaberBlade();
        _volume = VoxelVolume.For(Grid);
    }

    /// <summary>刃の格子（描くためだけ。セルは減らない）。中心は武器の原点（柄の格子と同じ局所の座標）。</summary>
    public VoxelGrid Grid { get; }

    /// <summary>青い刃の色（刃の材質の縁の色と同じ）。</summary>
    public static readonly Vector3 BlueHue = new(0.45f, 0.82f, 1f);

    /// <summary>赤い刃の色。</summary>
    public static readonly Vector3 RedHue = new(1f, 0.2f, 0.14f);

    /// <summary>刃の色（縁・光・火花の色。芯は白熱）。握った選手の角で決まる（赤の角は赤、青の角は青）。見た目だけ。</summary>
    public Vector3 Hue { get; set; } = BlueHue;

    /// <summary>刃が出ているか。消えた刃は何にも触れず、描かれず、光らない。</summary>
    public bool Lit { get; set; } = true;

    /// <summary>刃の半径 [m]。</summary>
    public static float Radius => Weapon.SaberBladeRadius;

    /// <summary>刃の根元（口の先）の局所 X [m]。</summary>
    public static float From => Weapon.SaberBladeFrom;

    /// <summary>刃の軸の先（丸い先の中心）の局所 X [m]: 刃の先から半径だけ手前。</summary>
    public static float AxisEnd => Weapon.SaberBladeTo - Weapon.SaberBladeRadius;

    /// <summary>刃の先の局所 X [m]。</summary>
    public static float Tip => Weapon.SaberBladeTo;

    /// <summary>刃の軸の両端（ワールド）: 武器の姿勢 <paramref name="position"/>・<paramref name="orientation"/> での根元と先。</summary>
    public static (Vector3 Root, Vector3 End) AxisWorld(Vector3 position, Quaternion orientation) =>
        (position + Vector3.Transform(new Vector3(From, 0f, 0f), orientation), position + Vector3.Transform(new Vector3(AxisEnd, 0f, 0f), orientation));

    private VoxelRecolor Recolor => (_, color, _, _, _) => color.X < 0.6f
        ? new Vector4(Hue, color.W)
        : Vector4.Lerp(color, new Vector4(Hue, color.W), 0.2f);

    /// <summary>刃を描く指示（<paramref name="gridToWorld"/> は武器の格子の局所 → ワールド）。</summary>
    public VoxelVolumeDraw Draw(Matrix4x4 gridToWorld)
    {
        // 青は材質の色のまま。赤は縁のセル（青い色）を赤へ、芯（白）は赤みを少し足す。
        var red = Hue == RedHue;
        _volume.Sync(Grid, red ? 1 : 0, red ? Recolor : null);
        return new VoxelVolumeDraw(_volume, VoxelVolume.CellToWorld(Grid, gridToWorld));
    }
}
