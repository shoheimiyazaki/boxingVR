using System.Numerics;
using System.Text.Json;
using Aigis.Physics;

namespace GaitSpike;

internal static class U
{
    /// <summary>X まわりの回転（正 = 上向きの軸が +Z（前）へ倒れる = 前傾。下向きの脚なら後ろへ振れる）。</summary>
    public static float PitchX(Quaternion q)
    {
        var up = Vector3.Transform(Vector3.UnitY, q);
        return MathF.Atan2(up.Z, up.Y);
    }

    /// <summary>Z まわりの回転（正 = 上向きの軸が −X へ倒れる。下向きの脚なら足が +X へ振れる）。</summary>
    public static float RollZ(Quaternion q)
    {
        var up = Vector3.Transform(Vector3.UnitY, q);
        return MathF.Atan2(-up.X, up.Y);
    }

    public static Quaternion Rx(float a) => Quaternion.CreateFromAxisAngle(Vector3.UnitX, a);

    public static Quaternion Rz(float a) => Quaternion.CreateFromAxisAngle(Vector3.UnitZ, a);

    /// <summary>親に対する子の回転の、X まわり・Z まわりの小さな角（親の座標系）。</summary>
    public static (float X, float Z) RelativeXZ(Quaternion parent, Quaternion child)
    {
        // Fighter（SetLegHipTarget など）と同じ書き方: 子の回転の後に親の逆 = 親から見た子の回転。
        var q = Quaternion.Concatenate(child, Quaternion.Conjugate(parent));
        if (q.W < 0f)
        {
            q = new Quaternion(-q.X, -q.Y, -q.Z, -q.W);
        }

        return (2f * MathF.Atan2(q.X, q.W), 2f * MathF.Atan2(q.Z, q.W));
    }

    public static float Clamp(float v, float lo, float hi) => MathF.Max(lo, MathF.Min(hi, v));

    public static Vector3 BodyCom(PhysicsWorld w, IEnumerable<int> ids, out Vector3 velocity, out float mass)
    {
        var sum = Vector3.Zero;
        var vel = Vector3.Zero;
        mass = 0f;
        foreach (var id in ids)
        {
            var s = w.GetState(id);
            var m = w.GetMass(id);
            sum += s.Position * m;
            vel += s.LinearVelocity * m;
            mass += m;
        }

        velocity = vel / mass;
        return sum / mass;
    }

    /// <summary>箱の最も低い点の高さ。</summary>
    public static float LowestY(PhysicsWorld w, int id, Vector3 half)
    {
        var s = w.GetState(id);
        var low = float.PositiveInfinity;
        for (var i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? -half.X : half.X, (i & 2) == 0 ? -half.Y : half.Y, (i & 4) == 0 ? -half.Z : half.Z);
            low = MathF.Min(low, (s.Position + Vector3.Transform(corner, s.Orientation)).Y);
        }

        return low;
    }

    public static float Smooth(float t) => 0.5f - (0.5f * MathF.Cos(MathF.PI * Clamp(t, 0f, 1f)));
}

/// <summary>棒人間の絵を作るための記録（箱の位置と向きを 30 fps で JSON に書く）。</summary>
internal sealed class Recorder
{
    private readonly PhysicsWorld _world;
    private readonly List<(int Id, string Name, Vector3 Half)> _bodies = [];
    private readonly List<float[]> _frames = [];

    public Recorder(PhysicsWorld world) => _world = world;

    public void Track(int id, string name, Vector3 half) => _bodies.Add((id, name, half));

    public void Capture(float time)
    {
        var f = new float[1 + (_bodies.Count * 7)];
        f[0] = time;
        for (var i = 0; i < _bodies.Count; i++)
        {
            var s = _world.GetState(_bodies[i].Id);
            var o = 1 + (i * 7);
            f[o] = s.Position.X;
            f[o + 1] = s.Position.Y;
            f[o + 2] = s.Position.Z;
            f[o + 3] = s.Orientation.X;
            f[o + 4] = s.Orientation.Y;
            f[o + 5] = s.Orientation.Z;
            f[o + 6] = s.Orientation.W;
        }

        _frames.Add(f);
    }

    public void Save(string path, string title)
    {
        var doc = new
        {
            title,
            bodies = _bodies.Select(b => new { name = b.Name, half = new[] { b.Half.X, b.Half.Y, b.Half.Z } }).ToArray(),
            frames = _frames.Select(f => f.Select(v => MathF.Round(v, 4)).ToArray()).ToArray(),
        };
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, JsonSerializer.Serialize(doc));
    }
}
