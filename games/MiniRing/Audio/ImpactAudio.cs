using System.Numerics;
using MiniRing.Voxels;

namespace MiniRing.Audio;

/// <summary>同一の打撃について重複して届く表示用イベント。Source は攻撃者・手の識別子（0 は不明）。</summary>
/// <remarks><c>Wound</c> は打撃の確定しない砕け（<see cref="ImpactAudio.Gather"/>）の傷。空でなければ背景でなく主音として鳴る。</remarks>
public sealed record ImpactCue(Vector3 Position, int Source, HitTone? Hit = null, ContactSoundEvent? Contact = null, ShatterEvent? Shatter = null, Injury Wound = default)
{
    /// <summary>主音として鳴らす（背景の予算を使わない）: 確定した打撃か、傷のある砕けか、背景の 1 声より大きく鳴る硬い物どうし（剣と剣の打ち合い）。</summary>
    public bool IsPrimary => Hit is not null || !Wound.IsNone || IsRing || IsBreak;

    /// <summary>武器が折れて、背景の 1 声より大きく鳴ったか（削れて落ちた小さな欠けは背景のまま）。</summary>
    private bool IsBreak => Shatter?.Break is { } b && WeaponBreakSound.Loudness(b) > ImpactAudio.BackgroundVoicePeak;

    /// <summary>硬い物どうしが、背景の 1 声より大きく鳴ったか（木刀・刀の打ち合い。旗の柄の触れ合いのような小さい音は背景のまま）。</summary>
    private bool IsRing => Hit is null && Contact is { } c && ContactPairs.Rings(c.Pair) && ImpactAudio.ContactGain(c) * ContactSound.Loudness(c.Pair, c.Strength) > ImpactAudio.BackgroundVoicePeak;

    public static ImpactCue Touch(ContactSoundEvent contact) => new(contact.Position, 0, Contact: contact);
    public int Priority => Hit is not null ? 2 : Shatter is not null ? 1 : 0;
    public float Weight => Hit?.Intensity ?? (Shatter?.Break is { } b ? WeaponBreakSound.Loudness(b) : Shatter is { } s ? s.Grains.Count / (s.Grains.Count + 20f) : Contact is { } c ? ImpactAudio.ContactGain(c) : 0);
}

public sealed record ImpactVoice(ImpactCue Cue, byte[] Pcm, double OccurredAt = 0);

/// <summary>確定した打撃は同じ歩で1声。接触・破片は予算付きの背景層。試合の状態は変更しない。</summary>
public sealed class ImpactAudio
{
    public const double WindowSeconds = 0; // 互換用。打撃を保留しない。
    public const float RadiusMeters = 0.1972f; // 同じ打撃とみなす距離 [m]（人形の単位で 0.07 m）
    public const int MaxBackgroundVoices = 2;
    public const float BackgroundPeakBudget = 0.12f;

    /// <summary>背景の 1 声の上限のピーク。</summary>
    public const float BackgroundVoicePeak = 0.06f;
    // 衝撃の基準エネルギー[J]（人形の単位で 0.08 J）。半分の音量になる値で、発音を切る閾値ではない。
    public const float ContactEnergyScale = 2.254f;
    private sealed record Background(double Ends, float Peak);
    private IReadOnlyList<Background> _background = [];

    /// <summary>鳴っている傷の声（打撃に属さない砕けと、断った・砕いたセルのある打撃。終わる時刻と場所）。同じ所で鳴っている間に届く次の砕けは、傷の層を重ねず普通の破片として鳴らす。</summary>
    private IReadOnlyList<(double Ends, Vector3 Position, bool Grave)> _wounds = [];
    private double _time;
    private int _seed;

    public IReadOnlyList<ImpactVoice> Flush(BreakStyle style = VoxelBreakSound.DefaultStyle) => Push(_time, [], style);

    public static float HitGain(float intensity) => MathF.Pow(Math.Clamp(intensity, 0, 1), 0.7f);

    /// <summary>主音の音量: ダメージの大きさから。傷（<see cref="InjurySound.Severity"/>）が大きいほど連続に 1 へ寄せる（意識を大きく飛ばした一撃を、ダメージの数字が小さくても小さく鳴らさない）。</summary>
    public static float HitGain(HitTone tone)
    {
        var gain = HitGain(tone.Intensity);
        return gain + ((1f - gain) * MathF.Max(InjurySound.Severity(tone.Injury), InjurySound.CutAmount(tone.Injury))); // 速さの遅い当たりでも、断った量の分は鳴らす
    }

    /// <summary>硬い物どうしの音が、これより小さいエネルギー [J] の触れ合いでは弱まる（測った値: 主審が束ねて持つ旗の柄の触れ合いが 0.013 J、試合の打ち合いは 0.1〜13 J）。</summary>
    public const float RingEnergyScale = 0.05f;

    /// <summary>これより小さいピークの背景の声は聞こえないので、鳴らさず枠も使わない（−39 dB。旗の柄が 0.25 秒ごとに枠をふさいでいた。木どうしの音を上げた 2026-12-31 に、旗の柄がまた鳴らないよう −42 dB から同じだけ上げた）。</summary>
    private const float InaudiblePeak = 0.011f;

    /// <summary>
    /// 接触の音の倍率。柔らかい物は運んだエネルギーから。硬い物どうし（<see cref="ContactPairs.Rings"/>）は、鳴る物の表面の速さが音の大きさになるので、近づく速さ（強さ）に比例する
    /// （1 歩の間に渡したエネルギーは、刃が滑る・跳ねる当たりでは小さく出て、試合の打ち合いが聞こえなかった。2026-12-30）。
    /// </summary>
    public static float ContactGain(ContactSoundEvent contact) => ContactPairs.Rings(contact.Pair)
        ? Math.Clamp(contact.Strength, 0f, 1f) * (contact.Energy >= 0f ? contact.Energy / (RingEnergyScale + contact.Energy) : 1f)
        : contact.Energy >= 0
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
                       h.Momentum / MathF.Max(h.Speed, 1e-6f), 0f, h.Damage, h.Face)) with { Injury = new Injury(CutCells: h.CutCells) }, h.Sound))]
            : [];
        Fighter[] victims = playHits ? [.. hits.Select(h => h.Victim), .. (weaponHits ?? []).Select(h => h.Victim)] : [];
        // 壁・床の版の砕けは体の砕ける音に混ぜない（SiteAudio が砕けた質量から鳴らす）。
        shatters = [.. shatters.Select(s => s.Grains.Any(g => SiteSound.IsStructure(g.Material)) ? s with { Grains = [.. s.Grains.Where(g => !SiteSound.IsStructure(g.Material))] } : s)];
        var cells = shatters.Select(CellsOf).ToArray();
        var owner = shatters.Select(s => NearestWithin(struck, s.Point, InjuryRadiusMeters)).ToArray();
        var wounds = playHits ? UnclaimedWounds(shatters, cells, owner) : new Injury[shatters.Count];
        return
        [
            .. WithInjuries(struck, victims, cells, owner),
            // 打撃の確定しない歩でも（刃が通り抜けた・接触だけで砕けた）、骨・臓器が砕ければ傷の層を主音として鳴らす（同じ量・同じ層）。
            .. shatters.Select((s, i) => (s, i)).Where(x => x.s.Grains.Count > 0 || x.s.Break is not null).Select(x => new ImpactCue(x.s.Point, 0, Shatter: x.s, Wound: wounds[x.i])),
            .. contacts.Select(ImpactCue.Touch),
        ];
    }

    /// <summary>
    /// 打撃に属さない砕けの傷: 同じ歩で <see cref="InjuryRadiusMeters"/> 以内の砕けは 1 つの傷にまとめ（セルの数を足す）、最初の砕けに持たせる。
    /// 刃が肉と骨を数か所で同時に断つと、砕けが何個も届くので、1 つの声にする。
    /// </summary>
    private static Injury[] UnclaimedWounds(IReadOnlyList<ShatterEvent> shatters, (int Bone, int Organ, int Flesh)[] cells, int[] owner)
    {
        var wounds = new Injury[shatters.Count];
        var taken = new bool[shatters.Count];
        for (var i = 0; i < shatters.Count; i++)
        {
            if (taken[i] || owner[i] >= 0 || Total(cells[i]) == 0)
            {
                continue;
            }

            var (bone, organ, flesh) = cells[i];
            for (var j = i + 1; j < shatters.Count; j++)
            {
                if (!taken[j] && owner[j] < 0 && Total(cells[j]) > 0
                    && Vector3.DistanceSquared(shatters[i].Point, shatters[j].Point) <= InjuryRadiusMeters * InjuryRadiusMeters)
                {
                    taken[j] = true;
                    bone += cells[j].Bone;
                    organ += cells[j].Organ;
                    flesh += cells[j].Flesh;
                }
            }

            // 打撃の確定しない砕けは、接触の圧力がセルを取った（断った）分: 肉・皮膚のセルは斬る量（音量も斬る量から: InjurySound.Synthesize）。
            // 肉だけの断ちで、その音が背景の 1 声より小さい（刃が触れたまま 1 セル削れた）ものは、主音にせず今まで通り背景の破片。
            var wound = new Injury(0f, bone, organ, CutCells: flesh);
            wounds[i] = bone + organ > 0 || InjurySound.CutLoudness(0f, wound) >= BackgroundVoicePeak ? wound : default;
        }

        return wounds;
    }

    /// <summary>断ったときに斬る層に数える材質: 骨・臓器（傷の層が別に数える）と武器の鉄・木を除いた体（皮膚・肉・服・髪など）。</summary>
    public static bool IsCutFlesh(byte material) =>
        material is not (BoxerAnatomy.Bone or BoxerAnatomy.HandBone or BoxerAnatomy.Iron or BoxerAnatomy.Wood or BoxerAnatomy.GunSteel or BoxerAnatomy.Polymer or BoxerAnatomy.Brass or 0)
        && VoxelBreakSound.KindOf(material) is not (GrainKind.Organ or GrainKind.Brain);

    private static int Total((int Bone, int Organ, int Flesh) cells) => cells.Bone + cells.Organ + cells.Flesh;

    /// <summary>砕けた骨（骨・手の骨）・臓器（心臓・肺・肝臓・腸・脳）のセルの数と、接触が断った（<see cref="ShatterEvent.Cut"/>）それ以外の体（皮膚・肉・服など）のセルの数。武器の鉄・木は数えない。</summary>
    private static (int Bone, int Organ, int Flesh) CellsOf(ShatterEvent shatter)
    {
        int bone = 0, organ = 0, flesh = 0;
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
            else if (shatter.Cut && IsCutFlesh(grain.Material))
            {
                flesh++; // 接触の圧力が断った肉・皮膚（潰して掘った砕けは斬る量に数えない）
            }
        }

        return (bone, organ, flesh);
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
    private static IEnumerable<ImpactCue> WithInjuries(ImpactCue[] struck, Fighter[] victims, (int Bone, int Organ, int Flesh)[] cells, int[] owner)
    {
        var bone = new int[struck.Length];
        var organ = new int[struck.Length];
        var cut = new int[struck.Length];
        for (var s = 0; s < owner.Length; s++)
        {
            if (owner[s] >= 0)
            {
                bone[owner[s]] += cells[s].Bone;
                organ[owner[s]] += cells[s].Organ;
                cut[owner[s]] += cells[s].Flesh;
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

        // 武器の打撃は、断った肉・皮膚のセルを自分で数えている（WeaponHitEvent.CutCells）。同じ歩の断った砕けはその同じセルなので、大きい方だけ（二重に数えない）。
        return struck.Select((cue, i) => cue.Hit is { } tone && (bone[i] > 0 || organ[i] > 0 || concussion[i] > 0f || cut[i] > 0)
            ? cue with { Hit = tone with { Injury = tone.Injury with { Concussion = concussion[i], BoneCells = bone[i], OrganCells = organ[i], CutCells = Math.Max(tone.Injury.CutCells, cut[i]) } } }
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
        // 骨・臓器の砕けを抑えるのは、骨・臓器を砕いたか深く断った声（Grave）だけ。肉だけの断ちは、どの傷の声の近くでも重ねない。
        cues = [.. cues.Select(c => c.Hit is null && !c.Wound.IsNone && _wounds.Any(w => Vector3.DistanceSquared(w.Position, c.Position) <= InjuryRadiusMeters * InjuryRadiusMeters
                && (w.Grave || c.Wound.BoneCells + c.Wound.OrganCells == 0))
            ? c with { Wound = default } : c)];
        var hits = cues.Where(c => c.IsPrimary).ToArray();
        // HitEvent は打撃側で確定済み。近接した別の拳や次の歩の打撃を潰さない。
        foreach (var hit in hits)
        {
            var contact = hit.Hit is null ? hit.Contact : hit.Contact ?? cues.Where(c => c.Contact is not null && Nearby(c, hit)).MaxBy(c => c.Weight)?.Contact;
            if (Render(hit with { Contact = contact }, ++_seed, style) is { } voice)
            {
                ready.Add(voice with { OccurredAt = time });
                // 傷のある声は、鳴っている間その近くの傷を抑える。骨・臓器を砕いたか深く断った（斬る量が半分を超えた）声だけが骨・臓器の傷まで抑える
                // （かすった刃の後に続く骨・臓器の砕けを消さない）。
                var injury = hit.Hit?.Injury ?? hit.Wound;
                if (!injury.IsNone)
                {
                    var grave = injury.BoneCells + injury.OrganCells > 0 || InjurySound.CutAmount(injury) >= 0.5f;
                    _wounds = [.. _wounds, (time + (voice.Pcm.Length / (2d * HitSound.SampleRate)), hit.Position, grave)];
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
            if (Peak(voice.Pcm) < InaudiblePeak)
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
        var gain = MathF.Min(BackgroundVoicePeak, budget) / MathF.Max(Peak(pcm), 1e-6f);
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
        else if (cue.Shatter?.Break is { } broken)
        {
            pcm = WeaponBreakSound.Synthesize(broken, seed);
            gain = 1f; // 音量は折れのエネルギーから、合成の中で入っている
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
