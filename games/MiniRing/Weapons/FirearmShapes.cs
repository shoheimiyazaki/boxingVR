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
/// 銃の形（外形の寸法だけで作る、中の仕掛けの無い見た目の形）。大きさは同じ種類の銃のふつうの大きさ: 拳銃 20〜22 cm、回転式 28 cm、ポンプ式・上下二連のショットガン 1〜1.1 m、
/// サブマシンガン（銃床を伸ばして）66 cm、アサルトライフル 89 cm、対物ライフル 1.33 m。
/// </summary>
internal static class FirearmShapes
{
    private const byte Steel = BoxerAnatomy.GunSteel;
    private const byte Polymer = BoxerAnatomy.Polymer;
    private const byte Wood = BoxerAnatomy.Wood;
    private const byte Brass = BoxerAnatomy.Brass;
    private const FirearmPart Frame = FirearmPart.Frame;
    private const FirearmPart Action = FirearmPart.Action;
    private const FirearmPart Magazine = FirearmPart.Magazine;

    /// <summary>握りの傾き: 上へ 1 m で前へ 0.27 m（15°）。</summary>
    private const float Lean = 0.27f;

    public static FirearmShape Pistol { get; } = BuildPistol();

    public static FirearmShape Shotgun { get; } = BuildShotgun();

    public static FirearmShape SubmachineGun { get; } = BuildSubmachineGun();

    public static FirearmShape Pistol45 { get; } = BuildPistol45();

    public static FirearmShape Pistol9 { get; } = BuildPistol9();

    public static FirearmShape Revolver { get; } = BuildRevolver();

    public static FirearmShape OverUnder { get; } = BuildOverUnder();

    public static FirearmShape AssaultRifle { get; } = BuildAssaultRifle();

    public static FirearmShape AntiMaterielRifle { get; } = BuildAntiMaterielRifle();

    /// <summary>手に握った散弾 3 発（真鍮の底と、樹脂の筒。横に並ぶ）。</summary>
    public static FirearmShape LooseShells { get; } = new FirearmShape((-0.011f, 0.011f), (-0.03f, 0.03f), 0.033f, 0.0045f)
        .Add(Magazine, BoxerAnatomy.RedTrunks, p => InShell(p))
        .Add(Magazine, Brass, p => p.Y < -0.016f && InShell(p));

    private static bool InShell(Vector3 p)
    {
        var z = p.Z - (0.022f * Math.Clamp(MathF.Round(p.Z / 0.022f), -1f, 1f));
        return (p.X * p.X) + (z * z) <= 0.0105f * 0.0105f;
    }

    public static FirearmShape Of(WeaponKind kind) => kind switch
    {
        WeaponKind.Pistol => Pistol,
        WeaponKind.Shotgun => Shotgun,
        WeaponKind.SubmachineGun => SubmachineGun,
        WeaponKind.Pistol45 => Pistol45,
        WeaponKind.Pistol9 => Pistol9,
        WeaponKind.Revolver => Revolver,
        WeaponKind.OverUnder => OverUnder,
        WeaponKind.AssaultRifle => AssaultRifle,
        WeaponKind.AntiMaterielRifle => AntiMaterielRifle,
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

    /// <summary>薄い鋼の遊底と枠・木の握り・起きた撃鉄。</summary>
    private static FirearmShape BuildPistol45() => new FirearmShape((-0.112f, 0.058f), (-0.082f, 0.152f), 0.0165f, 0.0035f)
        .Handle(Frame, Steel, (-0.098f, 0.01f), 0.026f, 0.0105f, Lean)
        .Handle(Frame, Wood, (-0.09f, -0.004f), 0.022f, 0.0155f, Lean)
        .Box(Frame, 0, (-0.112f, 0.004f), (-0.0165f, 0.0165f), 0.0068f, Lean)
        .Box(Magazine, Steel, (-0.103f, 0f), (-0.0165f, 0.0165f), 0.0068f, Lean)
        .Box(Magazine, 0, (-0.095f, -0.01f), (-0.012f, 0.012f), 0.0034f, Lean)
        .Box(Magazine, Steel, (-0.108f, -0.101f), (-0.02f, 0.024f), 0.0105f, Lean)
        .Box(Frame, Steel, (0.002f, 0.019f), (-0.05f, 0.09f), 0.0105f)
        .Box(Frame, Steel, (0.004f, 0.012f), (-0.066f, -0.045f), 0.0075f)
        .Box(Frame, Steel, (-0.033f, 0.002f), (0.02f, 0.072f), 0.005f)
        .Box(Frame, 0, (-0.027f, 0.002f), (0.02f, 0.066f), 0.005f)
        .Box(Frame, Steel, (-0.021f, 0.002f), (0.034f, 0.041f), 0.0036f)
        .Add(Frame, Steel, p => MathF.Abs(p.Z) <= 0.0036f && p.X is >= 0.008f and <= 0.048f && MathF.Abs(p.Y + 0.06f + (0.35f * (p.X - 0.02f))) <= 0.0045f)
        .Tube(Action, Steel, 0.036f, 0.0125f, (-0.055f, 0.147f))
        .Box(Action, Steel, (0.019f, 0.037f), (-0.055f, 0.147f), 0.0112f)
        .Box(Action, 0, (0.017f, 0.0445f), (-0.045f, 0.141f), 0.0085f)
        .Tube(Action, 0, 0.034f, 0.0085f, (0.13f, 0.152f))
        .Box(Action, 0, (0.032f, 0.05f), (0.012f, 0.046f), (0.002f, 0.02f))
        .Box(Action, Polymer, (0.022f, 0.042f), (-0.05f, -0.047f), 0.0122f)
        .Box(Action, Polymer, (0.022f, 0.042f), (-0.043f, -0.040f), 0.0122f)
        .Box(Action, Polymer, (0.022f, 0.042f), (-0.036f, -0.033f), 0.0122f)
        .Box(Action, Steel, (0.046f, 0.0545f), (-0.052f, -0.043f), 0.008f)
        .Box(Action, 0, (0.051f, 0.058f), (-0.052f, -0.043f), 0.002f)
        .Box(Action, Steel, (0.046f, 0.0545f), (0.13f, 0.138f), 0.002f)
        .Box(Frame, Steel, (0.019f, 0.043f), (0.002f, 0.036f), 0.0082f)
        .Tube(Frame, Steel, 0.034f, 0.0074f, (0f, 0.15f))
        .Tube(Frame, 0, 0.034f, 0.0034f, (0.004f, 0.158f));

    /// <summary>角ばった太い遊底・黒い握り・丸い引き金の囲い・前まで伸びる枠。</summary>
    private static FirearmShape BuildPistol9() => new FirearmShape((-0.114f, 0.061f), (-0.074f, 0.138f), 0.02f, 0.0035f)
        .Handle(Frame, Polymer, (-0.1f, 0.01f), 0.0275f, 0.0172f, Lean)
        .Box(Frame, 0, (-0.114f, 0.004f), (-0.0175f, 0.0175f), 0.0095f, Lean)
        .Box(Magazine, Steel, (-0.103f, 0f), (-0.0175f, 0.0175f), 0.0095f, Lean)
        .Box(Magazine, 0, (-0.095f, -0.01f), (-0.013f, 0.013f), 0.0055f, Lean)
        .Box(Magazine, Polymer, (-0.111f, -0.103f), (-0.024f, 0.026f), 0.0135f, Lean)
        .Box(Frame, Polymer, (0f, 0.02f), (-0.045f, 0.108f), 0.0132f) // 軽い合金の枠（材質は樹脂で代える）
        .Box(Frame, Steel, (0.004f, 0.012f), (-0.058f, -0.04f), 0.009f)
        .Box(Frame, Polymer, (-0.037f, 0f), (0.02f, 0.08f), 0.0055f)
        .Add(Frame, 0, p => MathF.Abs(p.Z) <= 0.006f && p.X <= 0f && ((p.X + 0.004f) * (p.X + 0.004f) / (0.027f * 0.027f)) + ((p.Y - 0.047f) * (p.Y - 0.047f) / (0.025f * 0.025f)) <= 1f)
        .Add(Frame, Steel, p => MathF.Abs(p.Z) <= 0.0036f && p.X is >= -0.023f and <= 0f && MathF.Abs(p.Y - 0.042f - (9f * p.X * p.X)) <= 0.0036f)
        .Box(Frame, Polymer, (0.004f, 0.015f), (-0.01f, 0.012f), (-0.017f, -0.012f))
        .Add(Frame, Steel, p => MathF.Abs(p.Z) <= 0.0036f && p.X is >= 0.006f and <= 0.043f && MathF.Abs(p.Y + 0.054f + (0.3f * (p.X - 0.02f))) <= 0.0045f)
        .Box(Action, Steel, (0.02f, 0.046f), (-0.05f, 0.13f), 0.0147f)
        .Box(Action, Steel, (0.046f, 0.0525f), (-0.05f, 0.13f), 0.0105f)
        .Box(Action, 0, (0.018f, 0.0465f), (-0.041f, 0.124f), 0.0105f)
        .Tube(Action, 0, 0.036f, 0.0095f, (0.114f, 0.138f))
        .Box(Action, 0, (0.033f, 0.055f), (0.008f, 0.044f), (0.002f, 0.02f))
        .Box(Action, Polymer, (0.024f, 0.045f), (-0.046f, -0.043f), 0.0152f)
        .Box(Action, Polymer, (0.024f, 0.045f), (-0.038f, -0.035f), 0.0152f)
        .Box(Action, Polymer, (0.024f, 0.045f), (-0.03f, -0.027f), 0.0152f)
        .Box(Action, Steel, (0.0525f, 0.0595f), (-0.048f, -0.038f), 0.009f)
        .Box(Action, 0, (0.055f, 0.061f), (-0.048f, -0.038f), 0.002f)
        .Box(Action, Steel, (0.0525f, 0.0595f), (0.115f, 0.125f), 0.002f)
        .Box(Frame, Steel, (0.02f, 0.046f), (0.002f, 0.034f), 0.0098f)
        .Tube(Frame, Steel, 0.036f, 0.0074f, (0f, 0.136f))
        .Tube(Frame, 0, 0.036f, 0.0027f, (0.004f, 0.144f));

    /// <summary>回転弾倉の薬室の芯までの半径と、弾倉の芯の高さ（いちばん上の薬室が銃身とそろう）。</summary>
    private const float ChamberRing = 0.013f;
    private const float CylinderUp = 0.028f;

    private static bool InChamber(Vector3 p, float radius)
    {
        for (var k = 0; k < 6; k++)
        {
            var (sin, cos) = MathF.SinCos(k * MathF.PI / 3f);
            var (x, z) = (p.X - CylinderUp - (ChamberRing * cos), p.Z - (ChamberRing * sin));
            if ((x * x) + (z * z) <= radius * radius)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>長い銃身と、その下の重い筒・上の放熱の穴の桟・溝のある弾倉・後ろへ膨らむ木の握り。</summary>
    private static FirearmShape BuildRevolver() => new FirearmShape((-0.112f, 0.067f), (-0.066f, 0.214f), 0.0225f, 0.0035f)
        .Add(Frame, Wood, p =>
        {
            // 握り: 下へ行くほど前後に太く、後ろの線は丸く張り出す。
            var down = Math.Clamp(-p.X / 0.1f, 0f, 1f);
            var middle = (Lean * p.X) - 0.006f;
            var half = 0.021f + (0.008f * down * down);
            var (y, z) = ((p.Y - middle) / half, p.Z / (0.0145f + (0.003f * down)));
            return p.X is >= -0.108f and <= 0.012f && MathF.Pow(MathF.Abs(y), 2.6f) + MathF.Pow(MathF.Abs(z), 2.6f) <= 1f;
        })
        .Box(Frame, Steel, (-0.002f, 0.054f), (-0.036f, 0.066f), 0.0085f)
        .Box(Frame, Steel, (0.012f, 0.05f), (-0.034f, 0.006f), 0.0118f)
        .Box(Frame, 0, (0.004f, 0.0495f), (0.009f, 0.0605f), 0.03f)
        .Box(Frame, Steel, (-0.034f, 0f), (0.012f, 0.066f), 0.0045f)
        .Box(Frame, 0, (-0.028f, -0.002f), (0.012f, 0.06f), 0.0045f)
        .Add(Frame, Steel, p => MathF.Abs(p.Z) <= 0.0036f && p.X is >= -0.022f and <= 0f && MathF.Abs(p.Y - 0.034f - (12f * p.X * p.X)) <= 0.0036f)
        .Add(Frame, Steel, p => MathF.Abs(p.Z) <= 0.0038f && p.X is >= 0.03f and <= 0.06f && MathF.Abs(p.Y + 0.04f + (0.55f * (p.X - 0.032f))) <= 0.005f)
        .Add(Action, Steel, p =>
        {
            var (x, z) = (p.X - CylinderUp, p.Z);
            var r = MathF.Sqrt((x * x) + (z * z));
            var flute = p.Y > 0.03f && MathF.Cos(6f * MathF.Atan2(z, x)) < -0.72f && r > 0.0165f; // 薬室の間の溝
            return p.Y is >= 0.012f and <= 0.058f && r <= 0.0205f && !flute;
        })
        .Add(Magazine, Brass, p => p.Y is >= 0.009f and <= 0.0125f && InChamber(p, 0.0058f))
        .Add(Magazine, Brass, p => p.Y is >= 0.0125f and <= 0.05f && InChamber(p, 0.0046f))
        .Box(Frame, Steel, (0.018f, 0.041f), (0.062f, 0.206f), 0.005f)
        .Tube(Frame, Steel, 0.021f, 0.0078f, (0.062f, 0.206f))
        .Tube(Frame, 0, 0.021f, 0.0045f, (0.066f, 0.2f))
        .Tube(Frame, Steel, 0.041f, 0.0095f, (0.062f, 0.212f))
        .Box(Frame, Steel, (0.049f, 0.0565f), (0.062f, 0.208f), 0.004f)
        .Add(Frame, 0, p => p.X is >= 0.0515f and <= 0.0535f && p.Y is > 0.075f and < 0.195f && (p.Y % 0.03f) < 0.016f && MathF.Abs(p.Z) <= 0.006f)
        .Add(Frame, Steel, p => MathF.Abs(p.Z) <= 0.002f && p.Y is >= 0.18f and <= 0.206f && p.X >= 0.054f && p.X <= 0.0565f + (0.35f * (p.Y - 0.18f)))
        .Box(Frame, Steel, (0.053f, 0.061f), (-0.026f, -0.016f), 0.0075f)
        .Box(Frame, 0, (0.0565f, 0.063f), (-0.026f, -0.016f), 0.002f)
        .Tube(Frame, 0, 0.041f, 0.003f, (0.062f, 0.22f));

    /// <summary>上下に重なる 2 本の銃身・上の桟・細い木の先台・短い機関部。先台と銃身は、機関部の前の軸で折れる。</summary>
    private static FirearmShape BuildOverUnder() => new FirearmShape((-0.108f, 0.071f), (-0.378f, 0.704f), 0.0235f, 0.0045f)
        .Add(Frame, Wood, p =>
        {
            var back = Math.Clamp((-0.03f - p.Y) / 0.33f, 0f, 1f);
            return p.Y >= -0.366f && p.Y <= -0.03f && p.X <= 0.046f - (0.01f * back) && p.X >= 0.004f - (0.076f * back) && MathF.Abs(p.Z) <= 0.0165f;
        })
        .Add(Frame, Polymer, p => p.Y is >= -0.378f and <= -0.364f && p.X is <= 0.038f and >= -0.072f && MathF.Abs(p.Z) <= 0.0165f)
        .Handle(Frame, Wood, (-0.105f, 0.01f), 0.025f, 0.0165f, Lean)
        .Box(Frame, Steel, (-0.004f, 0.058f), (-0.036f, 0.07f), 0.0165f)
        .Box(Frame, 0, (0.006f, 0.052f), (-0.028f, 0.05f), 0.0115f)
        .Box(Frame, Steel, (-0.004f, 0.012f), (0.07f, 0.084f), 0.0165f)
        .Box(Frame, Steel, (-0.034f, -0.004f), (0.018f, 0.078f), 0.006f)
        .Box(Frame, 0, (-0.027f, -0.004f), (0.018f, 0.071f), 0.006f)
        .Box(Frame, Steel, (-0.021f, -0.004f), (0.036f, 0.044f), 0.0046f)
        .Box(Frame, Steel, (0.056f, 0.0635f), (-0.034f, 0.0f), 0.0046f)
        .Box(Action, Steel, (0.012f, 0.056f), (0.072f, 0.105f), 0.0165f)
        .Add(Action, Wood, p =>
        {
            // 先台: 下の銃身を下と横から包む。前へ細くなる。
            var taper = 0.004f * Math.Clamp((p.Y - 0.12f) / 0.26f, 0f, 1f);
            var (x, z) = ((p.X - 0.018f) / (0.025f - taper), p.Z / (0.0225f - taper));
            return p.Y is >= 0.105f and <= 0.38f && (x * x) + (z * z) <= 1f && p.X <= 0.03f;
        })
        .Box(Action, Steel, (0.02f, 0.044f), (0.1f, 0.69f), 0.0023f)
        .Tube(Action, Steel, 0.02f, 0.0115f, (0.072f, 0.702f))
        .Tube(Action, Steel, 0.044f, 0.0115f, (0.072f, 0.702f))
        .Tube(Action, 0, 0.02f, 0.0078f, (0.1f, 0.71f))
        .Tube(Action, 0, 0.044f, 0.0078f, (0.1f, 0.71f))
        .Tube(Magazine, Brass, 0.02f, 0.0105f, (0.0715f, 0.083f))
        .Tube(Magazine, Brass, 0.044f, 0.0105f, (0.0715f, 0.083f))
        .Tube(Magazine, Polymer, 0.02f, 0.009f, (0.083f, 0.13f))
        .Tube(Magazine, Polymer, 0.044f, 0.009f, (0.083f, 0.13f))
        .Add(Action, Steel, p => p.X is >= 0.058f and <= 0.0645f && p.Y is >= 0.085f and <= 0.7f && MathF.Abs(p.Z) <= 0.0046f)
        .Add(Action, 0, p => p.X is >= 0.0555f and <= 0.06f && p.Y is > 0.14f and < 0.68f && (p.Y % 0.05f) < 0.032f && MathF.Abs(p.Z) <= 0.0046f)
        .Box(Action, Brass, (0.0645f, 0.069f), (0.688f, 0.696f), 0.0024f);

    /// <summary>曲がった弾倉・木の銃床と握りと先台・銃身の上のガスの筒・高い照星。</summary>
    private static FirearmShape BuildAssaultRifle() => new FirearmShape((-0.222f, 0.089f), (-0.326f, 0.564f), 0.037f, 0.0045f)
        .Add(Frame, Wood, p =>
        {
            var back = Math.Clamp((-0.07f - p.Y) / 0.25f, 0f, 1f);
            return p.Y is >= -0.316f and <= -0.065f && p.X <= 0.034f - (0.012f * back) && p.X >= 0f - (0.082f * back) && MathF.Abs(p.Z) <= 0.0155f;
        })
        .Add(Frame, Steel, p => p.Y is >= -0.325f and <= -0.314f && p.X is <= 0.022f and >= -0.084f && MathF.Abs(p.Z) <= 0.0155f)
        .Handle(Frame, Wood, (-0.105f, 0.002f), 0.0235f, 0.0145f, Lean + 0.08f)
        .Box(Frame, Steel, (-0.004f, 0.036f), (-0.075f, 0.205f), 0.0165f)
        .Add(Frame, Polymer, p => p.Y is >= -0.072f and <= 0.19f && p.X >= 0.036f && (((p.X - 0.034f) * (p.X - 0.034f) / (0.022f * 0.022f)) + (p.Z * p.Z / (0.0165f * 0.0165f))) <= 1f)
        .Box(Frame, 0, (0.001f, 0.044f), (-0.066f, 0.198f), 0.0118f)
        .Box(Frame, 0, (0.03f, 0.044f), (0.004f, 0.108f), (0.008f, 0.02f))
        .Add(Frame, Steel, p => p.Y is >= -0.06f and <= 0.18f && p.X is >= 0.052f and <= 0.059f && (p.Y + 0.06f) % 0.03f < 0.009f && MathF.Abs(p.Z) <= 0.009f)
        .Box(Frame, Steel, (-0.036f, -0.004f), (0.016f, 0.08f), 0.005f)
        .Box(Frame, 0, (-0.029f, -0.004f), (0.016f, 0.073f), 0.005f)
        .Box(Frame, Steel, (-0.022f, -0.004f), (0.036f, 0.044f), 0.0046f)
        .Box(Frame, 0, (-0.01f, 0.012f), (0.094f, 0.154f), 0.0125f)
        .Add(Magazine, Steel, p =>
        {
            // 弾倉: 下へ行くほど前へ曲がる。横に溝を打ち出す。
            var down = 0.012f - p.X;
            var middle = 0.122f + (0.06f * down) + (1.25f * down * down);
            var rib = MathF.Abs(p.Y - middle) is > 0.006f and < 0.012f;
            return p.X is >= -0.212f and <= 0.012f && MathF.Abs(p.Y - middle) <= 0.028f && MathF.Abs(p.Z) <= (rib ? 0.0135f : 0.0118f);
        })
        .Add(Magazine, 0, p =>
        {
            var down = 0.012f - p.X;
            var middle = 0.122f + (0.06f * down) + (1.25f * down * down);
            return p.X is >= -0.204f and <= 0.006f && MathF.Abs(p.Y - middle) <= 0.023f && MathF.Abs(p.Z) <= 0.0068f;
        })
        .Add(Frame, Wood, p =>
        {
            // 下の先台と、ガスの筒を包む上の先台（間に放熱の隙間）。
            var bulge = 0.003f * MathF.Sin(MathF.PI * Math.Clamp((p.Y - 0.205f) / 0.17f, 0f, 1f));
            var lower = p.Y is >= 0.205f and <= 0.375f && p.X >= 0.004f - bulge && p.X <= 0.037f && MathF.Abs(p.Z) <= 0.0185f + bulge;
            var upper = p.Y is >= 0.225f and <= 0.365f && p.X is >= 0.042f and <= 0.0675f && MathF.Abs(p.Z) <= 0.0135f;
            return lower || upper;
        })
        .Tube(Action, Steel, 0.034f, 0.0115f, (-0.02f, 0.11f))
        .Tube(Action, 0, 0.034f, 0.006f, (-0.014f, 0.112f))
        .Box(Action, Steel, (0.031f, 0.041f), (0.09f, 0.1f), (0.008f, 0.036f))
        .Tube(Frame, Steel, 0.057f, 0.0085f, (0.2f, 0.405f))
        .Tube(Frame, 0, 0.057f, 0.006f, (0.21f, 0.39f))
        .Box(Frame, Steel, (0.034f, 0.066f), (0.39f, 0.415f), 0.0085f)
        .Tube(Frame, Steel, 0.034f, 0.0086f, (0.14f, 0.55f))
        .Tube(Frame, Steel, 0.034f, 0.0115f, (0.532f, 0.562f))
        .Tube(Frame, Steel, 0.012f, 0.0032f, (0.375f, 0.545f))
        .Box(Frame, Steel, (0.024f, 0.068f), (0.508f, 0.53f), 0.0068f)
        .Box(Frame, Steel, (0.066f, 0.082f), (0.516f, 0.523f), 0.0024f)
        .Box(Frame, Steel, (0.066f, 0.082f), (0.51f, 0.529f), (-0.011f, -0.0065f))
        .Box(Frame, Steel, (0.066f, 0.082f), (0.51f, 0.529f), (0.0065f, 0.011f))
        .Box(Frame, Steel, (0.052f, 0.074f), (0.19f, 0.222f), 0.0105f)
        .Box(Frame, 0, (0.069f, 0.08f), (0.19f, 0.222f), 0.0024f)
        .Tube(Frame, 0, 0.034f, 0.0034f, (0.142f, 0.57f));

    /// <summary>角ばった長い機関部・太い銃身と矢じり形の制退器・大きな照準鏡・畳んだ二脚。</summary>
    private static FirearmShape BuildAntiMaterielRifle() => new FirearmShape((-0.122f, 0.118f), (-0.356f, 0.982f), 0.042f, 0.006f)
        .Handle(Frame, Polymer, (-0.105f, 0.005f), 0.026f, 0.0165f, Lean)
        .Box(Frame, Polymer, (-0.006f, 0.066f), (-0.3f, 0.4f), 0.024f)
        .Box(Frame, Steel, (-0.006f, 0.006f), (-0.06f, 0.4f), 0.024f)
        .Box(Frame, 0, (0.002f, 0.058f), (-0.29f, 0.395f), 0.0178f)
        .Box(Frame, 0, (0.03f, 0.05f), (0.03f, 0.19f), (0.012f, 0.03f))
        .Add(Frame, 0, p => p.Y is > 0.24f and < 0.39f && p.X is > 0.022f and < 0.05f && (p.Y % 0.04f) < 0.024f && MathF.Abs(p.Z) > 0.012f)
        .Box(Frame, Polymer, (-0.082f, 0.058f), (-0.355f, -0.325f), 0.024f)
        .Box(Frame, Steel, (0.012f, 0.05f), (-0.33f, -0.295f), 0.018f)
        .Add(Frame, Steel, p => p.Y is >= -0.33f and <= -0.17f && MathF.Abs(p.X + 0.062f - (0.36f * (p.Y + 0.33f))) <= 0.007f && MathF.Abs(p.Z) <= 0.007f)
        .Box(Frame, Polymer, (0.066f, 0.078f), (-0.29f, -0.14f), 0.018f)
        .Box(Frame, Polymer, (-0.038f, -0.006f), (0.016f, 0.086f), 0.007f)
        .Box(Frame, 0, (-0.03f, -0.006f), (0.016f, 0.079f), 0.007f)
        .Box(Frame, Steel, (-0.024f, -0.006f), (0.036f, 0.046f), 0.006f)
        .Box(Frame, 0, (-0.01f, 0.01f), (0.105f, 0.225f), 0.0178f)
        .Box(Magazine, Steel, (-0.112f, 0.01f), (0.108f, 0.222f), 0.0172f)
        .Box(Magazine, 0, (-0.105f, 0.004f), (0.114f, 0.216f), 0.0115f)
        .Box(Magazine, Steel, (-0.118f, -0.108f), (0.102f, 0.228f), 0.0205f)
        .Tube(Action, Steel, 0.036f, 0.0165f, (0.0f, 0.195f))
        .Tube(Action, 0, 0.036f, 0.0105f, (0.007f, 0.2f))
        .Box(Action, Steel, (0.03f, 0.043f), (0.044f, 0.057f), (0.012f, 0.041f))
        .Tube(Frame, Steel, 0.036f, 0.0145f, (0.24f, 0.62f))
        .Tube(Frame, Steel, 0.036f, 0.0125f, (0.6f, 0.98f))
        .Add(Frame, Steel, p =>
        {
            // 制退器: 後ろへ開く矢じりを 2 つ重ねた形。横に穴が抜ける。
            var along = (p.Y - 0.885f) % 0.048f;
            var half = 0.018f + (0.45f * (0.048f - along));
            var port = along is > 0.016f and < 0.032f && MathF.Abs(p.Z) > 0.0145f;
            return p.Y is >= 0.885f and <= 0.98f && MathF.Abs(p.X - 0.036f) <= 0.021f && MathF.Abs(p.Z) <= half && !port;
        })
        .Tube(Frame, 0, 0.036f, 0.0075f, (0.25f, 0.99f))
        .Box(Frame, Steel, (0.066f, 0.082f), (0.0f, 0.022f), 0.0085f)
        .Box(Frame, Steel, (0.066f, 0.082f), (0.13f, 0.152f), 0.0085f)
        .Tube(Frame, Polymer, 0.095f, 0.0145f, (-0.06f, 0.23f))
        .Tube(Frame, Polymer, 0.095f, 0.021f, (0.18f, 0.25f))
        .Tube(Frame, Polymer, 0.095f, 0.0185f, (-0.08f, -0.025f))
        .Tube(Frame, 0, 0.095f, 0.0095f, (-0.07f, 0.24f))
        .Box(Frame, Steel, (-0.02f, 0.0f), (0.395f, 0.425f), 0.02f)
        .Box(Frame, Polymer, (-0.02f, -0.008f), (0.41f, 0.66f), (-0.02f, -0.008f))
        .Box(Frame, Polymer, (-0.02f, -0.008f), (0.41f, 0.66f), (0.008f, 0.02f))
        .Box(Frame, Polymer, (-0.026f, -0.004f), (0.65f, 0.672f), (-0.024f, -0.005f))
        .Box(Frame, Polymer, (-0.026f, -0.004f), (0.65f, 0.672f), (0.005f, 0.024f))
        .Box(Frame, Steel, (0f, 0.03f), (0.395f, 0.42f), 0.0085f);
}
