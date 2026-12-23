using System.Numerics;
using Aigis.Render;
using Aigis.Render.Cinematic;
using MiniRing.Venues;

namespace MiniRing.Gimmicks;

/// <summary>ギミックの様子（<see cref="GimmickView"/>）と見た目（<see cref="GimmickLook"/>）を、描く形と灯りにする（描画だけ。物理の空間）。種類は知らない。</summary>
internal static class GimmickStage
{
    public static void Write(GimmickView view, GimmickLook look, VenueStaging? staging, List<PrimitiveInstance> into)
    {
        var replaced = view.Part(look.Mover) is { } mover && VenueStage.Move(staging, view.Name, mover.Center, mover.Orientation, into);
        foreach (var box in look.Boxes)
        {
            if ((box.Always || !replaced) && view.Part(box.On) is { } part)
            {
                AddBox(view, box, part, into);
            }
        }

        foreach (var rod in look.Rods)
        {
            if ((rod.Always || !replaced) && view.Part(rod.From) is { } from && view.Part(rod.To) is { } to)
            {
                AddRod(rod, from, to, into);
            }
        }

        if (replaced)
        {
            return;
        }

        foreach (var cars in look.Cars)
        {
            if (view.Part(cars.On) is { } part)
            {
                AddCars(cars, part, into);
            }
        }
    }

    public static IEnumerable<EnvironmentLight> Lights(GimmickView view, GimmickLook look)
    {
        foreach (var light in look.Lights)
        {
            if (view.Part(light.On) is not { } part || (light.Signal is { } signal && view.Signal(signal) <= 0f))
            {
                continue;
            }

            var direction = light.Direction is { } d ? Vector3.Normalize(Vector3.Transform(GimmickLook.V(d), part.Orientation)) : Vector3.Zero;
            var count = light.Every is { } every ? Math.Max(2, (int)(2f * part.Half.X / every)) : 1;
            for (var k = 0; k < count; k++)
            {
                var along = new Vector3(((k + 0.5f) * 2f / count) - 1f, 0f, 0f); // 1 つなら 0（真ん中）
                yield return new EnvironmentLight(part.Point(GimmickLook.V(light.At) + along, GimmickLook.V(light.Offset)), GimmickLook.V(light.Color), light.Intensity, light.Range,
                    direction, light.Inner, light.Outer, Radius: light.Radius, Scatter: light.Scatter);
            }
        }
    }

    private static void AddBox(GimmickView view, LookBox box, GimmickPart part, List<PrimitiveInstance> into)
    {
        var lit = box.Signal is { } signal && view.Signal(signal) > 0f;
        var size = (part.Half * GimmickLook.V(box.Fill)) + GimmickLook.V(box.Half);
        into.Add(new PrimitiveInstance(PrimitiveKind.Cube,
            Matrix4x4.CreateScale(size * 2f) * Matrix4x4.CreateFromQuaternion(part.Orientation) * Matrix4x4.CreateTranslation(part.Point(GimmickLook.V(box.At), GimmickLook.V(box.Offset))),
            Vector3.Zero, new Vector4(GimmickLook.V(lit ? box.Lit ?? box.Color : box.Color), 1f), lit ? MaterialKind.Emissive : MaterialKind.Standard));
    }

    private static void AddRod(LookRod rod, GimmickPart from, GimmickPart to, List<PrimitiveInstance> into)
    {
        var tip = to.Center + new Vector3(0f, rod.Lift, 0f);
        var root = rod.Level ? from.Center with { Y = tip.Y } : from.Center;
        var span = tip - root;
        var length = span.Length() - (rod.Trim ? to.Half.X : 0f);
        if (length <= 0.01f)
        {
            return;
        }

        var direction = Vector3.Normalize(span);
        var axis = Vector3.Cross(-Vector3.UnitY, direction);
        var turn = axis.LengthSquared() < 1e-10f ? Quaternion.Identity
            : Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Acos(Math.Clamp(Vector3.Dot(-Vector3.UnitY, direction), -1f, 1f)));
        into.Add(new PrimitiveInstance(PrimitiveKind.Cube,
            Matrix4x4.CreateScale(new Vector3(rod.Thick, length, rod.Thick)) * Matrix4x4.CreateFromQuaternion(turn) * Matrix4x4.CreateTranslation(root + (direction * (0.5f * length))),
            Vector3.Zero, new Vector4(GimmickLook.V(rod.Color), 1f)));
    }

    /// <summary>車両のモデルを並べる。倍率は部品の高さに合わせ、モデルの底を部品の底に合わせる（当たりは箱のまま）。</summary>
    private static void AddCars(LookCars cars, GimmickPart part, List<PrimitiveInstance> into)
    {
        var assets = RoomAssets.Instance;
        var (head, middle) = (assets.Scenery(cars.End), assets.Scenery(cars.Middle));
        var (min, max) = head.Bounds;
        var scale = part.Half.Y * 2f / (max.Y - min.Y);
        var carLength = (max.Z - min.Z) * scale;
        var count = Math.Max(2, (int)MathF.Round(part.Half.X * 2f / carLength));
        var step = part.Half.X * 2f / count;
        var fit = step / carLength; // 長さを箱にぴったり合わせる（横・高さは変えない）
        for (var i = 0; i < count; i++)
        {
            var model = i == 0 || i == count - 1 ? head : middle;
            var (lo, hi) = model.Bounds;
            var pivot = new Vector3((lo.X + hi.X) * 0.5f, lo.Y, (lo.Z + hi.Z) * 0.5f);
            // モデルの長さは Z（正面が +Z）。部品の長さは局所の X なので、Y 軸まわりに 90° 回す。先頭車の鼻は進む向き（+X）、後ろの先頭車は逆向き。
            var yaw = i == count - 1 ? -MathF.PI / 2f : MathF.PI / 2f;
            var world = Matrix4x4.CreateTranslation(-pivot)
                * Matrix4x4.CreateScale(scale, scale, scale * fit)
                * Matrix4x4.CreateRotationY(yaw)
                * Matrix4x4.CreateTranslation(-part.Half.X + ((i + 0.5f) * step), -part.Half.Y, 0f)
                * Matrix4x4.CreateFromQuaternion(part.Orientation) * Matrix4x4.CreateTranslation(part.Center);
            foreach (var piece in model.Parts)
            {
                into.Add(new PrimitiveInstance(PrimitiveKind.Cube, world, Vector3.Zero, piece.Color, Mesh: piece.Mesh));
            }
        }
    }
}
