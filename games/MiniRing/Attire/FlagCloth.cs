using System.Numerics;
using Aigis.Render;

namespace MiniRing.Attire;

/// <summary>
/// 主審の旗の布（描画だけ）: 柄の先の側に片方の縁を留めた粒の格子を、距離の拘束でつなぐ（PBD、<see cref="ClothPanel"/> と同じ考え）。体にも床にも当たらない。
/// </summary>
internal sealed class FlagCloth
{
    private const int Along = 5; // 柄に沿う粒
    private const int Out = 6; // 柄から離れる粒
    private const float Height = 0.25f; // 柄に沿う長さ [m]
    private const float Width = 0.32f;
    private const float Thickness = 0.006f;
    private const float StepSeconds = 1f / 120f;

    /// <summary>重力のうち、布が空気に支えられずに落ちる分と、空気の抵抗 [1/s]（薄い布は棒より遅れてなびく）。</summary>
    private const float Fall = 5f;
    private const float AirDrag = 3f;

    private readonly Vector4 _color;
    private readonly Vector3[] _position = new Vector3[Along * Out];
    private readonly Vector3[] _previous = new Vector3[Along * Out];
    private readonly List<(int A, int B, float Length, float Stiffness)> _links = [];
    private float _clock;
    private bool _placed;

    public FlagCloth(Vector3 color)
    {
        _color = new Vector4(color, 1f);
        static Vector2 At(int i, int j) => new(Height * i / (Along - 1), Width * j / (Out - 1));
        for (var i = 0; i < Along; i++)
        {
            for (var j = 0; j < Out; j++)
            {
                foreach (var (di, dj, stiffness) in new[] { (1, 0, 1f), (0, 1, 1f), (1, 1, 0.6f), (1, -1, 0.6f), (2, 0, 0.3f), (0, 2, 0.3f) })
                {
                    var (k, l) = (i + di, j + dj);
                    if (k < Along && l is >= 0 and < Out)
                    {
                        _links.Add((Index(i, j), Index(k, l), Vector2.Distance(At(i, j), At(k, l)), stiffness));
                    }
                }
            }
        }
    }

    private static int Index(int i, int j) => (i * Out) + j;

    /// <summary>柄の格子（ローカル X が先）に縁を留めて 1 歩進める。</summary>
    public void Step(Matrix4x4 pole, float halfLength, float dt)
    {
        Vector3 Pin(int i) => Vector3.Transform(new Vector3(halfLength - Height + (Height * i / (Along - 1)), 0f, 0f), pole);
        if (!_placed)
        {
            _placed = true;
            for (var n = 0; n < _position.Length; n++)
            {
                _position[n] = _previous[n] = Pin(n / Out) - new Vector3(0f, Width * (n % Out) / (Out - 1), 0f);
            }
        }

        _clock += MathF.Min(dt, 0.05f);
        while (_clock >= StepSeconds)
        {
            _clock -= StepSeconds;
            var keep = MathF.Exp(-AirDrag * StepSeconds);
            for (var n = 0; n < _position.Length; n++)
            {
                var next = _position[n] + (keep * (_position[n] - _previous[n])) - new Vector3(0f, Fall * StepSeconds * StepSeconds, 0f);
                (_previous[n], _position[n]) = (_position[n], next);
            }

            for (var pass = 0; pass < 6; pass++)
            {
                for (var i = 0; i < Along; i++)
                {
                    _position[Index(i, 0)] = Pin(i);
                }

                foreach (var (a, b, length, stiffness) in _links)
                {
                    var d = _position[b] - _position[a];
                    var now = d.Length();
                    if (now < 1e-6f)
                    {
                        continue;
                    }

                    var (freeA, freeB) = (a % Out > 0 ? 1f : 0f, b % Out > 0 ? 1f : 0f);
                    var push = d * (stiffness * (now - length) / now / MathF.Max(1f, freeA + freeB));
                    _position[a] += push * freeA;
                    _position[b] -= push * freeB;
                }
            }
        }
    }

    public void Draw(List<PrimitiveInstance> instances)
    {
        if (!_placed)
        {
            return;
        }

        for (var i = 0; i + 1 < Along; i++)
        {
            for (var j = 0; j + 1 < Out; j++)
            {
                var (p, q, r, s) = (_position[Index(i, j)], _position[Index(i + 1, j)], _position[Index(i, j + 1)], _position[Index(i + 1, j + 1)]);
                var across = 0.5f * (q + s - p - r);
                var along = 0.5f * (r + s - p - q);
                var normal = Vector3.Cross(along, across);
                var (length, area) = (along.Length(), normal.Length());
                if (length < 1e-6f || area < 1e-9f)
                {
                    continue;
                }

                along /= length;
                normal /= area;
                var side = Vector3.Cross(normal, along);
                var (wide, tall, center) = (1.12f * across.Length(), 1.1f * length, 0.25f * (p + q + r + s));
                instances.Add(new PrimitiveInstance(PrimitiveKind.Cube, new Matrix4x4(side.X * wide, side.Y * wide, side.Z * wide, 0f, normal.X * Thickness, normal.Y * Thickness, normal.Z * Thickness, 0f,
                    along.X * tall, along.Y * tall, along.Z * tall, 0f, center.X, center.Y, center.Z, 1f), Vector3.Zero, _color));
            }
        }
    }
}
