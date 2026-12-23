using System.Numerics;
using Aigis.Render;

namespace MiniRing;

/// <summary>銃の見た目だけの物（docs/FIREARMS.md）: 銃口の煙と、弾の通った線。試合には響かない（読むだけ・足すだけ）。</summary>
public sealed partial class BoxingGame
{
    /// <summary>弾の通った線が消えるまで [s]（目に残る間。30 fps の 1〜2 コマ）。</summary>
    private const float TracerSeconds = 0.05f;

    /// <summary>煙が消えるまで [s]。</summary>
    private const float SmokeSeconds = 1.4f;

    /// <summary>煙の勢いが空気に止められる速さ [1/s] と、熱で昇る速さ [m/s]。</summary>
    private const float SmokeDrag = 4.5f;
    private const float SmokeRise = 0.22f;

    /// <summary>線の光の玉の間隔 [m]。</summary>
    private const float TracerSpacing = 0.05f;

    private static readonly Vector3 TracerColor = new(1f, 0.82f, 0.5f);

    /// <summary>煙と線を 1 歩進め、古い物を消す。</summary>
    private void StepFirearmLook(float dt)
    {
        for (var i = _tracers.Count - 1; i >= 0; i--)
        {
            var tracer = _tracers[i];
            if (tracer.Age + dt > TracerSeconds)
            {
                _tracers.RemoveAt(i);
            }
            else
            {
                _tracers[i] = tracer with { Age = tracer.Age + dt };
            }
        }

        for (var i = _smoke.Count - 1; i >= 0; i--)
        {
            var puff = _smoke[i];
            if (puff.Age + dt > SmokeSeconds)
            {
                _smoke.RemoveAt(i);
                continue;
            }

            _smoke[i] = puff with
            {
                Position = puff.Position + ((puff.Velocity + new Vector3(0f, SmokeRise, 0f)) * dt),
                Velocity = puff.Velocity * MathF.Exp(-SmokeDrag * dt),
                Age = puff.Age + dt,
            };
        }
    }

    private void WriteFirearmParticles(List<ParticleInstance> into)
    {
        foreach (var puff in _smoke)
        {
            // 広がるほど薄い（同じ量の煙が大きい玉になる）。
            var radius = puff.Size * (0.05f + (0.16f * MathF.Sqrt(puff.Age / SmokeSeconds)));
            var alpha = 0.3f * (1f - (puff.Age / SmokeSeconds)) * MathF.Min(1f, puff.Age / 0.02f);
            for (var k = 0; k < 3; k++)
            {
                var (sin, cos) = MathF.SinCos((k * 2.1f) + (puff.Position.X * 9f));
                into.Add(new ParticleInstance(puff.Position + (new Vector3(cos, 0.5f * sin, sin) * (0.45f * radius)), radius * 2f, new Vector4(0.72f, 0.72f, 0.74f, alpha)));
            }
        }

        foreach (var (from, to, age) in _tracers)
        {
            var length = Vector3.Distance(from, to);
            var count = Math.Max(1, (int)(length / TracerSpacing));
            var alpha = 0.35f * (1f - (age / TracerSeconds));
            for (var k = 0; k < count; k++)
            {
                into.Add(new ParticleInstance(Vector3.Lerp(from, to, (k + 0.5f) / count), 0.018f, new Vector4(TracerColor, alpha), Blend: ParticleBlend.Additive));
            }
        }
    }
}
