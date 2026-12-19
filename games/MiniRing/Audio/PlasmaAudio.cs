using MiniRing.Weapons;

namespace MiniRing.Audio;

/// <summary>ライトセーバーの音 1 つぶんの合図（何の音か・強さ）。合成は <see cref="Synthesize"/>（試合の歩の外でもよい）。</summary>
public readonly record struct PlasmaCue(PlasmaCueKind Kind, float Strength, int Cells, float TissueShare)
{
    public byte[] Synthesize(int seed) => Kind switch
    {
        PlasmaCueKind.Clash => PlasmaSound.Clash(Strength, seed),
        PlasmaCueKind.Burn => PlasmaSound.Burn(Cells, TissueShare, seed),
        _ => PlasmaSound.Hum(Strength, seed),
    };
}

public enum PlasmaCueKind
{
    Clash,
    Burn,
    Hum,
}

/// <summary>
/// 1 歩ぶんのライトセーバーの音を選ぶ（動画とゲームのホストで同じ選び方）: 刃どうし（<see cref="PlasmaClash.Sounding"/>）・
/// 焼き切り（<see cref="PlasmaBurn.Sounding"/>）は試合が間引いた物をそのまま、振りの唸りは刃ごとに <see cref="HumInterval"/> 秒に 1 度まで。
/// 音だけの状態で、試合の計算には響かない（§1.6）。
/// </summary>
public sealed class PlasmaAudio
{
    /// <summary>同じ刃の唸りを鳴らし直すまでの間 [s]（唸り 1 つの長さの半分ほど。振りの間に重ならない）。</summary>
    public const float HumInterval = 0.25f;

    /// <summary>刃どうしの音の強さを 1 にする近づく速さ [m/s]（打ち合いの速い刃）。</summary>
    public const float ClashFullSpeed = 5f;

    private const float ClashMinStrength = 0.2f;

    private readonly Dictionary<Weapon, float> _lastHum = new(ReferenceEqualityComparer.Instance);
    private float _time;

    /// <summary>この歩で鳴らす音の合図。<paramref name="dt"/> は今の歩の長さ [s]（唸りの間引きの時計を進める）。</summary>
    public IReadOnlyList<PlasmaCue> Gather(BoxingGame game, float dt)
    {
        ArgumentNullException.ThrowIfNull(game);
        _time += dt;
        var time = _time;
        var cues = new List<PlasmaCue>();
        foreach (var clash in game.PlasmaClashes)
        {
            if (clash.Sounding)
            {
                cues.Add(new PlasmaCue(PlasmaCueKind.Clash, Math.Clamp(clash.ApproachSpeed / ClashFullSpeed, ClashMinStrength, 1f), 0, 0f));
            }
        }

        foreach (var burn in game.PlasmaBurns)
        {
            if (burn.Sounding && burn.Cells > 0)
            {
                cues.Add(new PlasmaCue(PlasmaCueKind.Burn, 0f, burn.Cells, burn.TissueCells / (float)burn.Cells));
            }
        }

        foreach (var blade in game.PlasmaBlades())
        {
            if (blade.TipSpeed < PlasmaSound.HumSpeed
                || (_lastHum.TryGetValue(blade.Weapon, out var last) && time - last < HumInterval))
            {
                continue;
            }

            _lastHum[blade.Weapon] = time;
            cues.Add(new PlasmaCue(PlasmaCueKind.Hum, blade.TipSpeed, 0, 0f));
        }

        return cues;
    }

    /// <summary>この歩の音を合成して返す（動画の混ぜ用）。<paramref name="seed"/> は歩の番号など。</summary>
    public IEnumerable<byte[]> Step(BoxingGame game, float dt, int seed)
    {
        var cues = Gather(game, dt);
        for (var i = 0; i < cues.Count; i++)
        {
            yield return cues[i].Synthesize(seed + (7919 * i));
        }
    }
}
