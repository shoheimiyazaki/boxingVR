using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;

namespace Aigis.Physics;

/// <summary>体の当たり形の読み取り（調べもの用。試合の計算には入らない）。Bepu の型はここから外へ出さない。</summary>
public sealed partial class PhysicsWorld
{
    /// <summary>
    /// 物体の当たり形の一番低い点（ワールドの Y）。箱と、箱だけの複合形（削れた部位・原点から外れた箱）は実際の当たり形の角を回して読む。
    /// それ以外の形（カプセル・球…）は記録してある寸法から見積もる（<see cref="SupportPointY"/>）。
    /// 原点を外した箱の複合形では、記録してある寸法（<see cref="BodyShape"/>）が実際より大きいので、こちらを使う。
    /// </summary>
    public float LowestPoint(int id)
    {
        ThrowIfDisposed();
        var state = GetState(id);
        var body = _simulation.Bodies[new BodyHandle(id)];
        var shape = body.Collidable.Shape;
        var low = float.PositiveInfinity;
        if (shape.Type == Box.Id)
        {
            low = LowestOfBox(_simulation.Shapes.GetShape<Box>(shape.Index), new RigidPose(Vector3.Zero), state);
        }
        else if (shape.Type == Compound.Id)
        {
            var compound = _simulation.Shapes.GetShape<Compound>(shape.Index);
            for (var i = 0; i < compound.Children.Length; i++)
            {
                var child = compound.Children[i];
                if (child.ShapeIndex.Type != Box.Id)
                {
                    return SupportPointY(state);
                }

                low = MathF.Min(low, LowestOfBox(_simulation.Shapes.GetShape<Box>(child.ShapeIndex.Index), child.LocalPose, state));
            }
        }
        else
        {
            return SupportPointY(state);
        }

        return float.IsFinite(low) ? low : SupportPointY(state);
    }

    private static float LowestOfBox(Box box, RigidPose local, BodyState state)
    {
        var half = new Vector3(box.HalfWidth, box.HalfHeight, box.HalfLength);
        var low = float.PositiveInfinity;
        for (var i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? -half.X : half.X, (i & 2) == 0 ? -half.Y : half.Y, (i & 4) == 0 ? -half.Z : half.Z);
            var inBody = local.Position + Vector3.Transform(corner, local.Orientation);
            low = MathF.Min(low, state.Position.Y + Vector3.Transform(inBody, state.Orientation).Y);
        }

        return low;
    }
}
