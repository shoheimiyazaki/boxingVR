using System.Collections.Immutable;
using System.Numerics;
using Aigis.Render.Cinematic;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>番組の撮り方（描画だけ。試合・記録に響かない）: 本人の目から見る・暗い会場と手持ちの灯り・体の中を見せる。</summary>
public sealed partial class BoxingGame
{
    /// <summary>この人の目から写しているか（その人の頭を描かない）。</summary>
    public Fighter? EyesOf { get; set; }

    /// <summary>体を描かない人（解析の映像で、傷を隠す相手の体を外す。武器は残る。描画だけ）。</summary>
    public Fighter? Unseen { get; set; }

    /// <summary>描かない主審（<see cref="Unseen"/>）の旗か。選手の体を外すときは武器を残すが、主審は旗ごと外す。</summary>
    internal bool IsUnseenFlag(Weapon weapon) => Unseen is not null && ReferenceEquals(Unseen, Official) && _flags.Any(f => ReferenceEquals(f.Pole, weapon));

    /// <summary>会場の空・灯りの明るさの倍率（1 = 会場のまま）。</summary>
    public float StageDim { get; set; } = 1f;

    /// <summary>手持ちの灯り（物理の空間の場所と向き・明るさ・円すいの半分の角 [°]）。null なら無い。</summary>
    public (Vector3 Position, Vector3 Direction, float Intensity, float HalfAngle)? ViewLamp { get; set; }

    /// <summary>体の中の見せ方（<see cref="AnatomyView"/>）。null なら今までの見た目。</summary>
    public AnatomyView? Anatomy { get; set; }

    /// <summary>会場の光を <see cref="StageDim"/> 倍にして、手持ちの灯りを足す。</summary>
    private SceneEnvironment ForViewer(SceneEnvironment environment)
    {
        if (StageDim == 1f && ViewLamp is null)
        {
            return environment;
        }

        var lights = environment.Lights.Select(l => l with { Intensity = l.Intensity * StageDim }).ToImmutableArray();
        if (ViewLamp is { } lamp)
        {
            var half = lamp.HalfAngle * MathF.PI / 180f;
            var spot = new EnvironmentLight(Display.Point(lamp.Position), new Vector3(1f, 0.93f, 0.8f), lamp.Intensity, Display.Length(14f), Vector3.Normalize(lamp.Direction),
                MathF.Cos(half * 0.45f), MathF.Cos(half), CastsShadow: false, Radius: Display.Length(0.03f), Scatter: 0.35f);
            lights = [spot, .. lights.Take(SceneEnvironment.MaxLights - 1)];
        }

        return environment with
        {
            SunIntensity = environment.SunIntensity * StageDim,
            SkyIntensity = environment.SkyIntensity * StageDim,
            SkyAmbient = environment.SkyAmbient * StageDim,
            SkyReflection = environment.SkyReflection * StageDim,
            Ambient = environment.Ambient * StageDim,
            Lights = lights,
        };
    }
}
