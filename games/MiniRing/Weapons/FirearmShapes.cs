using System.Numerics;
using Aigis.Foundation.Voxels;
using MiniRing.Voxels;

namespace MiniRing.Weapons;

/// <summary>銃の格子のセルが、どの部品に属するか。</summary>
public enum FirearmPart : byte
{
    /// <summary>動かない部分（枠・銃身・銃床）。</summary>
    Frame,

    /// <summary>後ろへ動く部分（遊底・ボルト・先台）。</summary>
    Action,

    /// <summary>抜き差しする弾倉。</summary>
    Magazine,
}

/// <summary>
/// 銃 1 種の形: 部品の重なりの順の一覧（後ろの物が前の物を上書きする）。書く座標は (上, 前, 右) [m] で、格子のローカルは X = 上、Y = −前、Z = 右。
/// </summary>
internal sealed class FirearmShape
{
    private readonly record struct Solid(FirearmPart Part, byte Material, Func<Vector3, bool> Holds);

    private readonly List<Solid> _solids = [];
    private readonly Vector3 _center;
    private readonly Vector3 _half;
    private readonly float _cell;

    /// <summary>形の範囲（上・前の最小と最大、右の半幅）とセルの大きさ。</summary>
    public FirearmShape((float Min, float Max) up, (float Min, float Max) forward, float halfWidth, float cell)
    {
        _center = new Vector3(0.5f * (up.Min + up.Max), 0.5f * (forward.Min + forward.Max), 0f);
        _half = new Vector3(0.5f * (up.Max - up.Min), 0.5f * (forward.Max - forward.Min), halfWidth);
        _cell = cell;
    }

    /// <summary>(上, 前, 右) → 格子のローカル。</summary>
    public Vector3 ToLocal(Vector3 p) => new(p.X - _center.X, _center.Y - p.Y, p.Z);

    /// <summary>格子のローカル → (上, 前, 右)。</summary>
    public Vector3 FromLocal(Vector3 p) => new(p.X + _center.X, _center.Y - p.Y, p.Z);

    /// <summary>箱。<paramref name="lean"/> は上へ 1 m で前へ出る量（握りの傾き）。</summary>
    public FirearmShape Box(FirearmPart part, byte material, (float A, float B) up, (float A, float B) forward, (float A, float B) right, float lean = 0f) =>
        Add(part, material, p => p.X >= up.A && p.X <= up.B && p.Y - (lean * p.X) >= forward.A && p.Y - (lean * p.X) <= forward.B && p.Z >= right.A && p.Z <= right.B);

    /// <summary>左右対称の箱。</summary>
    public FirearmShape Box(FirearmPart part, byte material, (float A, float B) up, (float A, float B) forward, float halfWidth, float lean = 0f) =>
        Box(part, material, up, forward, (-halfWidth, halfWidth), lean);

    /// <summary>前後に伸びる円柱（芯の高さ <paramref name="up"/>）。</summary>
    public FirearmShape Tube(FirearmPart part, byte material, float up, float radius, (float A, float B) forward) =>
        Add(part, material, p => p.Y >= forward.A && p.Y <= forward.B && ((p.X - up) * (p.X - up)) + (p.Z * p.Z) <= radius * radius);

    /// <summary>断面が楕円の、傾いた握り。</summary>
    public FirearmShape Handle(FirearmPart part, byte material, (float A, float B) up, float halfDepth, float halfWidth, float lean) =>
        Add(part, material, p =>
        {
            var y = (p.Y - (lean * p.X)) / halfDepth;
            var z = p.Z / halfWidth;
            return p.X >= up.A && p.X <= up.B && MathF.Pow(MathF.Abs(y), 3f) + MathF.Pow(MathF.Abs(z), 3f) <= 1f;
        });

    public FirearmShape Add(FirearmPart part, byte material, Func<Vector3, bool> holds)
    {
        _solids.Add(new Solid(part, material, holds));
        return this;
    }

    private (FirearmPart Part, byte Material) At(Vector3 local)
    {
        var p = FromLocal(local);
        for (var i = _solids.Count - 1; i >= 0; i--)
        {
            if (_solids[i].Holds(p))
            {
                return (_solids[i].Part, _solids[i].Material);
            }
        }

        return (FirearmPart.Frame, 0);
    }

    public VoxelGrid Build() => new(BoxerAnatomy.Palette, _half, _cell, (p, _) => At(p).Material);

    /// <summary>作ったときの格子の、セルごとの部品。</summary>
    public FirearmPart[] Parts(VoxelGrid grid)
    {
        var parts = new FirearmPart[grid.CellCount];
        for (var i = 0; i < parts.Length; i++)
        {
            var (x, y, z) = grid.Coordinates(i);
            parts[i] = At(grid.CellCenter(x, y, z)).Part;
        }

        return parts;
    }
}

/// <summary>
/// 3 種の銃の形（架空の銃。実在の製品の写しではない）。寸法は同じ種類の銃のふつうの大きさ: 拳銃 20 cm、ポンプ式ショットガン 1 m、
/// サブマシンガン（銃床を伸ばして）66 cm。
/// </summary>
internal static class FirearmShapes
{
    private const byte Steel = BoxerAnatomy.GunSteel;
    private const byte Polymer = BoxerAnatomy.Polymer;
    private const byte Wood = BoxerAnatomy.Wood;
    private const FirearmPart Frame = FirearmPart.Frame;
    private const FirearmPart Action = FirearmPart.Action;
    private const FirearmPart Magazine = FirearmPart.Magazine;

    /// <summary>握りの傾き: 上へ 1 m で前へ 0.27 m（15°）。</summary>
    private const float Lean = 0.27f;

    public static FirearmShape Pistol { get; } = BuildPistol();

    public static FirearmShape Shotgun { get; } = BuildShotgun();

    public static FirearmShape SubmachineGun { get; } = BuildSubmachineGun();

    public static FirearmShape Of(WeaponKind kind) => kind switch
    {
        WeaponKind.Pistol => Pistol,
        WeaponKind.Shotgun => Shotgun,
        WeaponKind.SubmachineGun => SubmachineGun,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "銃だけ。"),
    };

    private static FirearmShape BuildPistol() => new FirearmShape((-0.112f, 0.058f), (-0.06f, 0.144f), 0.0165f, 0.0035f)
        .Handle(Frame, Polymer, (-0.1f, 0.01f), 0.027f, 0.0155f, Lean)
        .Box(Frame, 0, (-0.112f, 0.004f), (-0.0175f, 0.0175f), 0.0095f, Lean)
        .Box(Magazine, Steel, (-0.103f, 0f), (-0.0175f, 0.0175f), 0.0095f, Lean)
        .Box(Magazine, 0, (-0.095f, -0.01f), (-0.013f, 0.013f), 0.0055f, Lean)
        .Box(Magazine, Polymer, (-0.111f, -0.103f), (-0.024f, 0.026f), 0.0135f, Lean)
        .Box(Frame, Polymer, (0f, 0.018f), (-0.045f, 0.116f), 0.0125f)
        .Box(Frame, Polymer, (-0.033f, 0f), (0.022f, 0.078f), 0.005f)
        .Box(Frame, 0, (-0.026f, 0f), (0.022f, 0.071f), 0.005f)
        .Box(Frame, Steel, (-0.021f, 0f), (0.038f, 0.045f), 0.0036f)
        .Box(Action, Steel, (0.018f, 0.049f), (-0.055f, 0.136f), 0.0135f)
        .Box(Action, 0, (0.018f, 0.045f), (-0.046f, 0.131f), 0.0098f)
        .Tube(Action, 0, 0.034f, 0.0092f, (0.12f, 0.144f))
        .Box(Action, 0, (0.03f, 0.05f), (0.012f, 0.046f), (0.002f, 0.02f))
        .Box(Action, Polymer, (0.022f, 0.045f), (-0.05f, -0.047f), 0.014f)
        .Box(Action, Polymer, (0.022f, 0.045f), (-0.042f, -0.039f), 0.014f)
        .Box(Action, Polymer, (0.022f, 0.045f), (-0.034f, -0.031f), 0.014f)
        .Box(Action, Steel, (0.049f, 0.056f), (-0.05f, -0.04f), 0.009f)
        .Box(Action, 0, (0.0515f, 0.058f), (-0.05f, -0.04f), 0.002f)
        .Box(Action, Steel, (0.049f, 0.056f), (0.121f, 0.131f), 0.002f)
        .Box(Frame, Steel, (0.018f, 0.044f), (0.002f, 0.036f), 0.0095f)
        .Tube(Frame, Steel, 0.034f, 0.0072f, (0f, 0.142f))
        .Tube(Frame, 0, 0.034f, 0.0027f, (0.004f, 0.15f));

    private static FirearmShape BuildShotgun() => new FirearmShape((-0.108f, 0.067f), (-0.378f, 0.624f), 0.0235f, 0.0045f)
        .Add(Frame, Wood, p =>
        {
            // 銃床: 上の線はほぼまっすぐ、下の線は後ろへ下がって幅が増える。
            var back = Math.Clamp((-0.03f - p.Y) / 0.33f, 0f, 1f);
            return p.Y >= -0.376f && p.Y <= -0.03f && p.X <= 0.046f - (0.008f * back) && p.X >= 0.004f - (0.072f * back) && MathF.Abs(p.Z) <= 0.0165f;
        })
        .Add(Frame, Polymer, p => p.Y is >= -0.378f and <= -0.362f && p.X is <= 0.038f and >= -0.068f && MathF.Abs(p.Z) <= 0.0165f)
        .Handle(Frame, Wood, (-0.105f, 0.01f), 0.026f, 0.0165f, Lean)
        .Box(Frame, Steel, (0.003f, 0.058f), (-0.036f, 0.166f), 0.0165f)
        .Box(Frame, 0, (0.008f, 0.053f), (-0.03f, 0.155f), 0.012f)
        .Box(Frame, 0, (0f, 0.013f), (0.084f, 0.146f), 0.0103f)
        .Box(Frame, 0, (0.027f, 0.051f), (0.072f, 0.135f), (0.008f, 0.02f))
        .Box(Frame, Polymer, (-0.034f, 0.003f), (0.02f, 0.08f), 0.006f)
        .Box(Frame, 0, (-0.026f, 0.003f), (0.02f, 0.072f), 0.006f)
        .Box(Frame, Steel, (-0.021f, 0.003f), (0.037f, 0.045f), 0.0046f)
        .Box(Action, Steel, (0.027f, 0.053f), (0.055f, 0.142f), 0.012f)
        .Box(Action, 0, (0.032f, 0.048f), (0.06f, 0.137f), 0.0075f)
        .Tube(Frame, Polymer, 0.017f, 0.0125f, (0.15f, 0.5f))
        .Tube(Frame, 0, 0.017f, 0.0065f, (0.17f, 0.49f))
        .Tube(Frame, Steel, 0.043f, 0.0112f, (0.14f, 0.622f))
        .Tube(Frame, 0, 0.043f, 0.0058f, (0.15f, 0.63f))
        .Box(Frame, Steel, (0.017f, 0.034f), (0.482f, 0.5f), 0.007f)
        .Box(Frame, Steel, (0.053f, 0.061f), (0.6f, 0.611f), 0.0025f)
        .Box(Frame, Steel, (0.058f, 0.066f), (0f, 0.011f), 0.0085f)
        .Box(Frame, 0, (0.061f, 0.067f), (0f, 0.011f), 0.0024f)
        .Add(Action, Wood, p =>
        {
            // 先台: 筒を包む木（銃身は上に出る）。滑り止めの溝を彫る。
            var r2 = ((p.X - 0.017f) * (p.X - 0.017f)) + (p.Z * p.Z);
            var groove = p.Y is > 0.27f and < 0.4f && (p.Y % 0.018f) < 0.0046f;
            var outer = groove ? 0.0185f : 0.023f;
            return p.Y is >= 0.255f and <= 0.42f && r2 <= outer * outer && r2 > 0.0125f * 0.0125f && p.X <= 0.029f;
        });

    private static FirearmShape BuildSubmachineGun() => new FirearmShape((-0.208f, 0.069f), (-0.316f, 0.349f), 0.037f, 0.0045f)
        .Handle(Frame, Polymer, (-0.105f, 0.005f), 0.026f, 0.0155f, Lean)
        .Box(Frame, 0, (-0.09f, -0.02f), (-0.015f, 0.015f), 0.0075f, Lean)
        .Box(Frame, Polymer, (-0.002f, 0.022f), (-0.07f, 0.202f), 0.015f)
        .Tube(Frame, Steel, 0.034f, 0.0195f, (-0.105f, 0.202f))
        .Tube(Frame, 0, 0.034f, 0.0152f, (-0.098f, 0.195f))
        .Box(Frame, 0, (0.028f, 0.042f), (-0.062f, 0.012f), (-0.025f, -0.004f))
        .Box(Frame, 0, (0.026f, 0.046f), (0f, 0.042f), (0.004f, 0.025f))
        .Box(Frame, Polymer, (-0.034f, 0f), (0.02f, 0.08f), 0.006f)
        .Box(Frame, 0, (-0.026f, -0.002f), (0.02f, 0.072f), 0.006f)
        .Box(Frame, Steel, (-0.021f, 0f), (0.037f, 0.045f), 0.0046f)
        .Box(Frame, Polymer, (-0.046f, 0f), (0.103f, 0.15f), 0.0165f)
        .Box(Frame, 0, (-0.05f, 0.015f), (0.1095f, 0.1435f), 0.0114f)
        .Box(Magazine, Steel, (-0.205f, 0.015f), (0.1095f, 0.1435f), 0.0114f)
        .Box(Magazine, 0, (-0.198f, 0.008f), (0.115f, 0.138f), 0.0068f)
        .Box(Magazine, Polymer, (-0.208f, -0.199f), (0.105f, 0.148f), 0.014f)
        .Box(Frame, Polymer, (-0.002f, 0.058f), (0.2f, 0.312f), 0.0195f)
        .Tube(Frame, 0, 0.034f, 0.0135f, (0.206f, 0.306f))
        .Box(Frame, 0, (0.027f, 0.041f), (0.215f, 0.235f), 0.02f)
        .Box(Frame, 0, (0.027f, 0.041f), (0.248f, 0.268f), 0.02f)
        .Box(Frame, 0, (0.027f, 0.041f), (0.281f, 0.301f), 0.02f)
        .Tube(Action, Steel, 0.034f, 0.0152f, (-0.05f, 0.028f))
        .Tube(Action, 0, 0.034f, 0.0085f, (-0.045f, 0.03f))
        .Box(Action, Steel, (0.029f, 0.041f), (-0.004f, 0.008f), (-0.035f, -0.008f))
        .Tube(Frame, Steel, 0.034f, 0.0088f, (0.028f, 0.347f))
        .Box(Frame, Steel, (0.018f, 0.05f), (0.17f, 0.19f), 0.01f)
        .Tube(Frame, 0, 0.034f, 0.0032f, (0.03f, 0.35f))
        .Tube(Frame, Steel, 0.034f, 0.0065f, (-0.305f, -0.1f))
        .Add(Frame, Steel, p => p.Y is >= -0.305f and <= -0.09f && MathF.Abs(p.X - (0.02f + ((p.Y + 0.1f) * 0.38f))) <= 0.0062f && MathF.Abs(p.Z) <= 0.0062f)
        .Box(Frame, Polymer, (-0.076f, 0.05f), (-0.315f, -0.297f), 0.0135f)
        .Box(Frame, Steel, (0.052f, 0.068f), (-0.061f, -0.05f), 0.0085f)
        .Box(Frame, 0, (0.0625f, 0.069f), (-0.061f, -0.05f), 0.0024f)
        .Box(Frame, Steel, (0.052f, 0.068f), (0.185f, 0.196f), 0.0024f);
}
