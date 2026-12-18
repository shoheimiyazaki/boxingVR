using System.Numerics;
using MiniRing.Voxels;

namespace MiniRing.Audio;

/// <summary>同一の打撃について重複して届く表示用イベント。Source は攻撃者・手の識別子（0 は不明）。</summary>
/// <remarks><c>Wound</c> は打撃の確定しない砕け（<see cref="ImpactAudio.Gather"/>）の傷。空でなければ背景でなく主音として鳴る。</remarks>
public sealed record ImpactCue(Vector3 Position, int Source, HitTone? Hit = null, ContactSoundEvent? Contact = null, ShatterEvent? Shatter = null, Injury Wound = default)
{
    /// <summary>主音として鳴らす（背景の予算を使わない）: 確定した打撃か、傷のある砕け。</summary>
    public bool IsPrimary => Hit is not null || !Wound.IsNone;

    public static ImpactCue Touch(ContactSoundEvent contact) => new(contact.Position, 0, Contact: contact);
    public int Priority => Hit is not null ? 2 : Shatter is not null ? 1 : 0;
    public float Weight => Hit?.Intensity ?? (Shatter is { } s ? s.Grains.Count / (s.Grains.Count + 20f) : Contact is { } c ? ImpactAudio.ContactGain(c) : 0);
}

public sealed record ImpactVoice(ImpactCue Cue, byte[] Pcm, double OccurredAt = 0);

/// <summary>確定した打撃は同じ歩で1声。接触・破片は予算付きの背景層。試合の状態は変更しない。</summary>
public sealed class ImpactAudio
{
    public const double WindowSeconds = 0; // 互換用。打撃を保留しない。
    public const float RadiusMeters = 0.1972f; // 同じ打撃とみなす距離 [m]（人形の単位で 0.07 m）
    public const int MaxBackgroundVoices = 2;
    public const float BackgroundPeakBudget = 0.12f;
    // 衝撃の基準エネルギー[J]（人形の単位で 0.08 J）。半分の音量になる値で、発音を切る閾値ではない。
    public const float ContactEnergyScale = 2.254f;
    private sealed record Background(double Ends, float Peak);
    private IReadOnlyList<Background> _background = [];

    /// <summary>鳴っている、打撃に属さない傷の声（終わる時刻と場所）。同じ所で鳴っている間に届く次の砕けは、傷の層を重ねず普通の破片として鳴らす。</summary>
    private IReadOnlyList<(double Ends, Vector3 Position)> _wounds = [];
    private double _time;
    private int _seed;

    public IReadOnlyList<ImpactVoice> Flush(BreakStyle style = VoxelBreakSound.DefaultStyle) => Push(_time, [], style);

    public static float HitGain(float intensity) => MathF.Pow(Math.Clamp(intensity, 0, 1), 0.7f);

    /// <summary>主音の音量: ダメージの大きさから。傷（<see cref="InjurySound.Severity"/>）が大きいほど連続に 1 へ寄せる（意識を大きく飛ばした一撃を、ダメージの数字が小さくても小さく鳴らさない）。</summary>
    public static float HitGain(HitTone tone)
    {
        var gain = HitGain(tone.Intensity);
        return gain + ((1f - gain) * InjurySound.Severity(tone.Injury));
    }

    public static float ContactGain(ContactSoundEvent contact) => contact.Energy >= 0
        ? contact.Energy / (ContactEnergyScale + contact.Energy)
        : MathF.Pow(Math.Clamp(contact.Strength, 0, 1), 2);

    /// <summary>
    /// 砕けたセルを、いちばん近い打撃の傷とみなす距離 [m]。打撃の点（拳・刃の当たった所）と砕けた所の重心は数 cm ずれるので、
    /// 同じ打撃とみなす距離 <see cref="RadiusMeters"/> より少し広い（拳 1 つ半）。
    /// </summary>
    public const float InjuryRadiusMeters = 0.3f;

    public static IReadOnlyList<ImpactCue> Gather(IReadOnlyList<HitEvent> hits, IReadOnlyList<ContactSoundEvent> contacts,
        IReadOnlyList<ShatterEvent> shatters, bool playHits = true, IReadOnlyList<WeaponHitEvent>? weaponHits = null)
    {
        ImpactCue[] struck = playHits
            ? [.. hits.Select(h => new ImpactCue(h.Point, h.Attacker.ForearmId(h.Hand) + 1, HitTone.Of(h))),
               .. (weaponHits ?? []).Select(h => new ImpactCue(h.Point, h.Attacker.ForearmId(BoxingGame.WeaponHand) + 1,
                   HitTone.Of(new HitEvent(h.Attacker, BoxingGame.WeaponHand, h.Victim, h.Zone, h.Point, h.Speed,
                       h.Momentum / MathF.Max(h.Speed, 1e-6f), 0f, h.Damage, h.Face)), h.Sound))]
            : [];
        Fighter[] victims = playHits ? [.. hits.Select(h => h.Victim), .. (weaponHits ?? []).Select(h => h.Victim)] : [];
        var cells = shatters.Select(CellsOf).ToArray();
        var owner = shatters.Select(s => NearestWithin(struck, s.Point, InjuryRadiusMeters)).ToArray();
        var wounds = playHits ? UnclaimedWounds(shatters, cells, owner) : new Injury[shatters.Count];
        return
        [
            .. WithInjuries(struck, victims, cells, owner),
            // 打撃の確定しない歩でも（刃が通り抜けた・接触だけで砕けた）、骨・臓器が砕ければ傷の層を主音として鳴らす（同じ量・同じ層）。
            .. shatters.Select((s, i) => (s, i)).Where(x => x.s.Grains.Count > 0).Select(x => new ImpactCue(x.s.Point, 0, Shatter: x.s, Wound: wounds[x.i])),
            .. contacts.Select(ImpactCue.Touch),
        ];
    }

    /// <summary>
    /// 打撃に属さない砕けの傷: 同じ歩で <see cref="InjuryRadiusMeters"/> 以内の砕けは 1 つの傷にまとめ（セルの数を足す）、最初の砕けに持たせる。
    /// 刃が肉と骨を数か所で同時に断つと、砕けが何個も届くので、1 つの声にする。
    /// </summary>
    private static Injury[] UnclaimedWounds(IReadOnlyList<ShatterEvent> shatters, (int Bone, int Organ)[] cells, int[] owner)
    {
        var wounds = new Injury[shatters.Count];
        var taken = new bool[shatters.Count];
        for (var i = 0; i < shatters.Count; i++)
        {
            if (taken[i] || owner[i] >= 0 || cells[i].Bone + cells[i].Organ == 0)
            {
                continue;
            }

            var (bone, organ) = cells[i];
            for (var j = i + 1; j < shatters.Count; j++)
            {
                if (!taken[j] && owner[j] < 0 && cells[j].Bone + cells[j].Organ > 0
                    && Vector3.DistanceSquared(shatters[i].Point, shatters[j].Point) <= InjuryRadiusMeters * InjuryRadiusMeters)
                {
                    taken[j] = true;
                    bone += cells[j].Bone;
                    organ += cells[j].Organ;
                }
            }

            wounds[i] = new Injury(0f, bone, organ);
        }

        return wounds;
    }

    /// <summary>砕けた骨（骨・手の骨）と臓器（心臓・肺・肝臓・腸・脳）のセルの数。</summary>
    private static (int Bone, int Organ) CellsOf(ShatterEvent shatter)
    {
        int bone = 0, organ = 0;
        foreach (var grain in shatter.Grains)
        {
            if (grain.Material is BoxerAnatomy.Bone or BoxerAnatomy.HandBone)
            {
                bone++;
            }
            else if (VoxelBreakSound.KindOf(grain.Material) is GrainKind.Organ or GrainKind.Brain)
            {
                organ++;
            }
        }

        return (bone, organ);
    }

    /// <summary><paramref name="point"/> にいちばん近い打撃の番号（<paramref name="radius"/> より遠ければ −1）。</summary>
    private static int NearestWithin(ImpactCue[] struck, Vector3 point, float radius)
    {
        var best = -1;
        var bestDistance = radius * radius;
        for (var i = 0; i < struck.Length; i++)
        {
            var distance = Vector3.DistanceSquared(struck[i].Position, point);
            if (distance <= bestDistance)
            {
                best = i;
                bestDistance = distance;
            }
        }

        return best;
    }

    /// <summary>
    /// 打撃の主音に、その歩の傷を割り当てる（種類で分けず、量だけ）: 砕けた骨・臓器のセルはいちばん近い打撃へ（<see cref="InjuryRadiusMeters"/> 以内、<paramref name="owner"/>）、
    /// 打たれた人の頭のねじれで飛んだ意識（<see cref="Fighter.StepConcussion"/>）は、その人への打撃のうち頭にいちばん近いものへ。
    /// </summary>
    private static IEnumerable<ImpactCue> WithInjuries(ImpactCue[] struck, Fighter[] victims, (int Bone, int Organ)[] cells, int[] owner)
    {
        var bone = new int[struck.Length];
        var organ = new int[struck.Length];
        for (var s = 0; s < owner.Length; s++)
        {
            if (owner[s] >= 0)
            {
                bone[owner[s]] += cells[s].Bone;
                organ[owner[s]] += cells[s].Organ;
            }
        }

        var concussion = new float[struck.Length];
        foreach (var victim in victims.Where(v => v is not null).Distinct())
        {
            if (!(victim.StepConcussion > 0f) || !float.IsFinite(victim.StepConcussion))
            {
                continue;
            }

            var head = victim.HeadPosition;
            var nearest = Enumerable.Range(0, struck.Length).Where(i => ReferenceEquals(victims[i], victim))
                .MinBy(i => Vector3.DistanceSquared(struck[i].Position, head));
            concussion[nearest] += victim.StepConcussion;
        }

        return struck.Select((cue, i) => cue.Hit is { } tone && (bone[i] > 0 || organ[i] > 0 || concussion[i] > 0f)
            ? cue with { Hit = tone with { Injury = new Injury(concussion[i], bone[i], organ[i]) } }
            : cue);
    }

    public IReadOnlyList<ImpactVoice> Push(double time, IReadOnlyList<ImpactCue> cues, BreakStyle style = VoxelBreakSound.DefaultStyle)
    {
        ArgumentNullException.ThrowIfNull(cues);
        if (!double.IsFinite(time) || time < _time)
        {
            throw new ArgumentOutOfRangeException(nameof(time), "音の時刻は有限で単調に増える必要があります。");
        }
        foreach (var cue in cues)
        {
            if (!float.IsFinite(cue.Position.X + cue.Position.Y + cue.Position.Z + cue.Weight) ||
                (cue.Hit is { } h && (!float.IsFinite(h.Clean) || !float.IsFinite(h.Injury.Concussion))) ||
                !float.IsFinite(cue.Wound.Concussion) ||
                (cue.Contact is { } c && (!float.IsFinite(c.Energy) || !float.IsFinite(c.Strength) || (c.Resonance is { } r && (!float.IsFinite(r.DecayScale) || r.DecayScale <= 0)))) ||
                (cue.Shatter is { } s && s.Grains.Any(g => !float.IsFinite(g.Delay) || g.Delay < 0)))
            {
                throw new ArgumentException("音の入力に有限でない値があります。", nameof(cues));
            }
        }
        _time = time;
        _background = [.. _background.Where(b => b.Ends > time)];
        var ready = new List<ImpactVoice>();
        _wounds = [.. _wounds.Where(w => w.Ends > time)];
        // 刃が何歩もかけて骨・臓器を断つと、歩ごとに砕けが届く。鳴っている傷の声の近くの砕けは傷の層を重ねず背景へ（声が積み重なって割れない）。
        cues = [.. cues.Select(c => c.Hit is null && !c.Wound.IsNone && _wounds.Any(w => Vector3.DistanceSquared(w.Position, c.Position) <= InjuryRadiusMeters * InjuryRadiusMeters)
            ? c with { Wound = default } : c)];
        var hits = cues.Where(c => c.IsPrimary).ToArray();
        // HitEvent は打撃側で確定済み。近接した別の拳や次の歩の打撃を潰さない。
        foreach (var hit in hits)
        {
            var contact = hit.Hit is null ? hit.Contact : hit.Contact ?? cues.Where(c => c.Contact is not null && Nearby(c, hit)).MaxBy(c => c.Weight)?.Contact;
            if (Render(hit with { Contact = contact }, ++_seed, style) is { } voice)
            {
                ready.Add(voice with { OccurredAt = time });
                if (hit.Hit is null)
                {
                    _wounds = [.. _wounds, (time + (voice.Pcm.Length / (2d * HitSound.SampleRate)), hit.Position)];
                }
            }
        }
        var selected = new List<ImpactCue>();
        foreach (var cue in cues.Where(c => !c.IsPrimary).OrderByDescending(c => c.Priority).ThenByDescending(c => c.Weight))
        {
            if (_background.Count >= MaxBackgroundVoices)
            {
                break;
            }
            // 同じ歩の打撃に属する微小接触は主音へ吸収。破片は独立した小さな層。
            if ((cue.Contact is not null && hits.Any(h => Nearby(h, cue))) || selected.Any(c => Nearby(c, cue)))
            {
                continue;
            }
            if (Render(cue, ++_seed, style) is not { } voice)
            {
                continue;
            }
            if (LimitBackground(time, voice.Pcm) is not { } pcm)
            {
                break;
            }
            ready.Add(voice with { Pcm = pcm, OccurredAt = time });
            selected.Add(cue);
        }
        return ready;
    }

    /// <summary>破片の着地も接触・破壊と同じ同時数・ピーク和予算を共有する。待たず、満杯なら譲る。</summary>
    public byte[]? LimitBackground(double time, byte[] pcm)
    {
        ArgumentNullException.ThrowIfNull(pcm);
        if (!double.IsFinite(time) || time < _time)
        {
            throw new ArgumentOutOfRangeException(nameof(time));
        }
        if (pcm.Length % 2 != 0)
        {
            throw new ArgumentException("16-bit PCMの長さは偶数である必要があります。", nameof(pcm));
        }
        _time = time;
        _background = [.. _background.Where(b => b.Ends > time)];
        if (_background.Count >= MaxBackgroundVoices || pcm.Length == 0)
        {
            return null;
        }
        var budget = MathF.Max(0, BackgroundPeakBudget - _background.Sum(b => b.Peak));
        if (budget <= 0)
        {
            return null;
        }
        var gain = MathF.Min(0.06f, budget) / MathF.Max(Peak(pcm), 1e-6f);
        var scaled = Scale(pcm, MathF.Min(1f, gain));
        _background = [.. _background, new Background(time + scaled.Length / (2d * HitSound.SampleRate), Peak(scaled))];
        return scaled;
    }

    /// <summary>16-bit PCM の和（長い方の長さ。<paramref name="b"/> に <paramref name="gainB"/> を掛ける）。</summary>
    private static byte[] MixPcm(byte[] a, byte[] b, float gainB)
    {
        var mixed = new byte[Math.Max(a.Length, b.Length)];
        for (var at = 0; at < mixed.Length; at += 2)
        {
            var x = at < a.Length ? BitConverter.ToInt16(a, at) : 0;
            var y = at < b.Length ? BitConverter.ToInt16(b, at) : 0;
            var sample = (short)Math.Clamp(x + (y * gainB), short.MinValue, short.MaxValue);
            mixed[at] = (byte)sample;
            mixed[at + 1] = (byte)(sample >> 8);
        }

        return mixed;
    }

    private static bool Nearby(ImpactCue a, ImpactCue b) => Vector3.DistanceSquared(a.Position, b.Position) <= RadiusMeters * RadiusMeters;

    private static float Peak(byte[] pcm) => Enumerable.Range(0, pcm.Length / 2).Max(i => MathF.Abs(BitConverter.ToInt16(pcm, i * 2) / 32768f));

    private static byte[] Scale(byte[] pcm, float gain)
    {
        var scaled = new byte[pcm.Length];
        for (var at = 0; at < pcm.Length; at += 2)
        {
            var sample = (short)Math.Clamp(BitConverter.ToInt16(pcm, at) * gain, short.MinValue, short.MaxValue);
            scaled[at] = (byte)sample;
            scaled[at + 1] = (byte)(sample >> 8);
        }
        return scaled;
    }

    private static ImpactVoice? Render(ImpactCue cue, int seed, BreakStyle style)
    {
        byte[] pcm;
        float gain;
        if (cue.Hit is { } hit)
        {
            pcm = HitSound.Synthesize(hit, seed, immediate: true);
            gain = HitGain(hit);
        }
        else if (cue.Shatter is { } shatter)
        {
            // セルごとの遅延を10 ms内に圧縮し、1つの破壊音の立ち上がりにする。
            var compact = shatter with { Grains = [.. shatter.Grains.Select(g => g with { Delay = MathF.Min(g.Delay, 0.01f) })] };
            pcm = VoxelBreakSound.Synthesize(compact, seed, style);
            gain = 0.55f * HitGain(cue.Weight);
            if (!cue.Wound.IsNone)
            {
                // 傷の層を主音として、砕ける粒の上に同時に重ねる。
                pcm = MixPcm(InjurySound.Synthesize(cue.Wound, seed), Scale(pcm, gain), 1f);
                gain = 1f;
            }
        }
        else if (cue.Contact is { } contact)
        {
            pcm = ContactSound.Synthesize(contact.Pair, contact.Strength, seed, contact.Resonance);
            // 接近速度の二乗は運動エネルギーに比例。微小な接触を固定音量に正規化しない。
            gain = ContactGain(contact);
        }
        else
        {
            return null;
        }
        var scaled = Scale(pcm, gain);
        if (cue.Hit is { } tone && cue.Contact is { } surface)
        {
            // 材質の響きは同時に混ぜ、別の声や別の立ち上がりを作らない。
            var layer = ContactSound.Synthesize(surface.Pair, surface.Strength, seed, surface.Resonance);
            var mixed = new byte[Math.Max(scaled.Length, layer.Length)];
            for (var at = 0; at < mixed.Length; at += 2)
            {
                var core = at < scaled.Length ? BitConverter.ToInt16(scaled, at) : 0;
                var face = at < layer.Length ? BitConverter.ToInt16(layer, at) : 0;
                var sample = (short)Math.Clamp(core + face * 0.12f * HitGain(tone.Intensity), short.MinValue, short.MaxValue);
                mixed[at] = (byte)sample;
                mixed[at + 1] = (byte)(sample >> 8);
            }
            scaled = mixed;
        }
        return scaled.Any(b => b != 0) ? new ImpactVoice(cue, scaled) : null;
    }
}
