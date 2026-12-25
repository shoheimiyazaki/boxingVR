using System.Numerics;
using MiniRing.Materials;
using MiniRing.Voxels;

namespace MiniRing;

/// <summary>休みの応急処置で済んだ 1 つの手当て: 包帯（<paramref name="Splinted"/> が偽）か添え木、手当てした部位。</summary>
public readonly record struct FirstAidEvent(Fighter Fighter, int Body, BodyPartKind Part, bool Splinted);

/// <summary>
/// 休みの応急処置（2026-12-25、ユーザーの指定「包帯による止血、骨折を添え木してごまかす」。docs/VOXEL_DAMAGE.md「応急処置」）。体は治さない: 失ったセルも折れた骨もそのままで、
/// 外から足した物の力だけで持たせる。手当てをする人は選手ごとに 1 人で、1 つずつ時間を使う（試合の決まり <see cref="MatchRules.BandageSeconds"/>・<see cref="MatchRules.SplintSeconds"/>）。
/// <list type="bullet">
/// <item>包帯: 傷の口を外から押す圧力。口から出る速さの式 √(2P/ρ) の P から包帯の圧を引く（<see cref="WoundRate"/>）。巻いた時に開いていた断面にだけ効き、後から開いた傷は押さえない。</item>
/// <item>添え木: 折れ目をまたぐ 2 枚の板。板の曲げの固さと強さ（木の値）で、折れた先をまっすぐに支える。支える力を超えて曲がれば板が折れ、また肉だけでぶら下がる。</item>
/// </list>
/// </summary>
public sealed partial class Fighter
{
    /// <summary>
    /// 折れ目に当てた添え木: 体に近い側の部位・折れた先・板の代わりの向きのバネ・板が折れるたわみ [rad]・折れる前の骨に対する支える強さの割合（0..1）・その割合で力が落ちる部位・
    /// 骨の折れ目（<c>Stub</c> のローカル）。<c>Age</c> は当ててからの時間 [s]（まっすぐに戻す間 <see cref="FighterTuning.SplintSettleSeconds"/> の曲がりでは板は折れない）。
    /// </summary>
    private readonly record struct Splint(int Stub, int Fragment, int Servo, float BreakAngle, float Share, int[] Carries, Vector3 CutLocal, Quaternion Straight, float Age);

    private readonly List<Splint> _splints = [];

    /// <summary>今している手当て: 部位と、添え木なら折れた先（包帯なら −1）。</summary>
    private (int Body, int Fragment)? _aidJob;

    private float _aidLeft;

    /// <summary>包帯を巻いた部位と、巻いた時の傷の場所（部位の格子の局所。描画用）。</summary>
    private readonly List<(VoxelPart Part, Vector3 Wound)> _dressings = [];

    internal IReadOnlyList<(VoxelPart Part, Vector3 Wound)> Dressings => _dressings;

    /// <summary>当てている添え木の数（調べもの・表示用）。</summary>
    public int Splints => _splints.Count;

    /// <summary>折れた先 <paramref name="fragment"/> を添え木が支えているか。</summary>
    public bool IsSplinted(int fragment) => _splints.Exists(s => s.Fragment == fragment);

    /// <summary>描画用: 添え木ごとの、体に近い側の部位・折れた先・折れ目（剛体のローカル）。</summary>
    internal IEnumerable<(int Stub, int Fragment, Vector3 CutLocal)> SplintsOn() => _splints.Select(s => (s.Stub, s.Fragment, s.CutLocal));

    /// <summary>
    /// 休みの 1 歩ぶんの応急処置。手が空いていれば次の手当てを選ぶ: 先に血（包帯で、次のラウンド <paramref name="roundSeconds"/> の間に失わずに済む血がいちばん多い部位。
    /// 血の量の <see cref="FighterTuning.BandageWorth"/> に届かない傷には手を使わない）、次に折れた腕・脚（折れた順）。済んだ手当てを返す。
    /// </summary>
    internal FirstAidEvent? FirstAid(float dt, float roundSeconds, float bandageSeconds, float splintSeconds)
    {
        if (IsDead || Voxels is null)
        {
            _aidJob = null;
            return null;
        }

        if (_aidJob is null)
        {
            if (bandageSeconds > 0f && WorstBleeding(roundSeconds) is { } bleeding)
            {
                (_aidJob, _aidLeft) = ((bleeding.Body.BodyId, -1), bandageSeconds);
            }
            else if (splintSeconds > 0f)
            {
                foreach (var link in _fleshLinks)
                {
                    if (CanSplint(link))
                    {
                        (_aidJob, _aidLeft) = ((link.Stub, link.Fragment), splintSeconds);
                        break;
                    }
                }
            }
        }

        if (_aidJob is not { } job || (_aidLeft -= dt) > 0f)
        {
            return null;
        }

        _aidJob = null;
        if (job.Fragment < 0)
        {
            Bandage(job.Body);
        }
        else if (_fleshLinks.FindIndex(l => l.Stub == job.Body && l.Fragment == job.Fragment && CanSplint(l)) is var at and >= 0)
        {
            ApplySplint(_fleshLinks[at]);
        }
        else
        {
            return null; // 手当ての間に肉が千切れた
        }

        return new FirstAidEvent(this, job.Body, KindOf(job.Body), job.Fragment >= 0);
    }

    /// <summary>休みが終わった: 途中の手当ては済まないまま手を引く。</summary>
    internal void StopFirstAid() => _aidJob = null;

    // ── 包帯 ──

    /// <summary>
    /// 傷の口から出る血の速さ [m³/s]（オリフィスの式）: 開いた断面 <paramref name="open"/> のうち、包帯で押さえた分（巻いた時に開いていた断面から、固まった分を引いた残り）は
    /// 中の圧から包帯の圧を引いた圧で、残りは中の圧で噴き出す。縮まない動脈・開いた傷で速く出る倍率（<see cref="OpenWoundRelease"/>）は両方に掛かる。
    /// </summary>
    private float WoundRate(BleedSource source, float pressure, float open, float dressed, float dressing)
    {
        var t = _tuning;
        var inside = t.MeanArterialPressure * pressure * source.PressureShare;
        var covered = Math.Clamp(dressed - source.Plug, 0f, open);
        return t.WoundDischarge * source.Release * ((MathF.Sqrt(2f * inside / t.BloodDensity) * (open - covered))
            + (MathF.Sqrt(2f * MathF.Max(0f, inside - dressing) / t.BloodDensity) * covered));
    }

    /// <summary>
    /// 包帯が出せる圧 [Pa]: 手足は骨のまわりを締められる。胴・首・頭は、締めると息・気道・頭への血が止まるので軽くしか押せない。
    /// </summary>
    private float DressingPressure(int part) => KindOf(part) is BodyPartKind.UpperArm or BodyPartKind.Forearm or BodyPartKind.Thigh or BodyPartKind.Shin or BodyPartKind.Foot or BodyPartKind.Toe
        ? _tuning.BandageLimbPressure
        : _tuning.BandageTrunkPressure;

    /// <summary>血の出ている部位のうち、包帯で次のラウンドに失わずに済む血がいちばん多いもの（少なければ null）。</summary>
    private VoxelPart? WorstBleeding(float roundSeconds)
    {
        if (BleedRate * roundSeconds < _tuning.BandageWorth * BloodVolume)
        {
            return null; // 体じゅうの傷を合わせても、巻く値打ちが無い（休みの毎歩に通る道なので、何も作らずに返す）
        }

        var body = Voxels!;
        var saved = _savedByPart;
        saved.Clear();
        VoxelPart? worst = null;
        foreach (var source in _bleeds)
        {
            if (source.Rate <= 0f || (source.Part ?? WoundPartOf(source, body)) is not { } part || _detached.Contains(part.Body.BodyId))
            {
                continue;
            }

            var dressed = WoundRate(source, ArterialPressure, source.OpenArea, source.OpenArea + source.Plug, DressingPressure(part.Body.BodyId));
            saved[part] = saved.GetValueOrDefault(part) + source.Rate - dressed;
            if (worst is null || saved[part] > saved[worst])
            {
                worst = part;
            }
        }

        return worst is not null && saved[worst] * roundSeconds >= _tuning.BandageWorth * BloodVolume ? worst : null;
    }

    private readonly Dictionary<VoxelPart, float> _savedByPart = new(ReferenceEqualityComparer.Instance);

    private void Bandage(int partId)
    {
        var body = Voxels!;
        var wound = Vector3.Zero;
        var most = 0f;
        VoxelPart? on = null;
        foreach (var source in _bleeds)
        {
            if ((source.Part ?? WoundPartOf(source, body)) is not { } part || part.Body.BodyId != partId || source.OpenArea <= 0f)
            {
                continue;
            }

            source.Dressed = source.OpenArea + source.Plug;
            source.Dressing = DressingPressure(partId);
            on = part;
            if (source.Rate >= most)
            {
                (most, wound) = (source.Rate, WoundCentroid(source, part, body));
            }
        }

        if (on is not null)
        {
            _dressings.RemoveAll(d => ReferenceEquals(d.Part, on));
            _dressings.Add((on, wound));
        }
    }

    // ── 添え木 ──

    /// <summary>添え木を当てられる骨折か: 体に付いた腕・脚の骨で、折れた先がまだ肉でつながり、まだ支えていない（首・切り落とされた手足は支えられない）。</summary>
    private bool CanSplint(FleshLink link) => Owns(link.Stub) && !IsSplinted(link.Fragment)
        && KindOf(link.Stub) is BodyPartKind.UpperArm or BodyPartKind.Forearm or BodyPartKind.Thigh or BodyPartKind.Shin;

    /// <summary>
    /// 添え木を当てる。板（樫、<see cref="FighterTuning.SplintBoards"/> 枚）は折れ目の両側に半分ずつ掛かる梁で、折れ目で曲げがいちばん大きい（3 点曲げ）:
    /// 支えられるトルク T = 枚数 × σ b t² / 6、折れるたわみ θ = (σ / E) / (t / 2) × 半分の長さ / 2 を両側で足したもの、固さ k = T / θ。
    /// 肉のつなぎは外さない（骨は折れたまま）。腕・脚は駆動する体に戻るが、筋が引ける力は、折れ目が受けられる曲げ（折れる前の骨に対する割合）までしか出ない（<see cref="SplintShare"/>）。
    /// </summary>
    private void ApplySplint(FleshLink link)
    {
        var t = _tuning;
        var wood = MaterialTable.HumanWood;
        var (stress, young) = (wood.Tensile!.Value, wood.Stiffness!.Value);
        var torque = t.SplintBoards * stress * t.SplintWidth * t.SplintThickness * t.SplintThickness / 6f;
        var breakAngle = stress / young / (0.5f * t.SplintThickness) * (0.5f * t.SplintLength);
        var stub = _world.GetState(link.Stub);
        var cut = _world.GetJointAnchors(link.Socket)?.AnchorA ?? _world.GetState(link.Fragment).Position;
        var inertia = _world.GetLocalInertiaDiagonal(link.Fragment);
        var hz = MathF.Sqrt(torque / breakAngle / MathF.Max(1e-7f, MathF.Max(inertia.Y, inertia.Z))) / (2f * MathF.PI);
        var servo = _world.AddAngularServo(link.Stub, link.Fragment, link.Straight, MathF.Min(hz, t.FractureLinkHz), 1f, t.ArmServoMaxSpeed, 0f, torque);
        var bone = Voxels!.BoneSectionStrength(link.Stub);
        _splints.Add(new Splint(link.Stub, link.Fragment, servo, breakAngle, bone > torque ? torque / bone : 1f, [], Vector3.Transform(cut - stub.Position, Quaternion.Conjugate(stub.Orientation)), link.Straight, 0f));
        var support = (_legSupport[0], _legSupport[1]);
        RejoinPiece(link.Stub, link.Fragment, cut);
        _splints[^1] = _splints[^1] with { Carries = [link.Stub, .. HangingFrom(link.Fragment)] };
        Array.Fill(_servoSettings, -1f);

        // 脚: 支えた脚で立つ力が足りなければ、折れ目までの長さ（膝立ち）のまま。
        for (var side = 0; side < 2; side++)
        {
            if (LegCondition(side == 0) < t.StandStrength)
            {
                _legSupport[side] = MathF.Min(_legSupport[side], side == 0 ? support.Item1 : support.Item2);
            }
        }

        if (_legsGaveOut && CanStand)
        {
            _legsGaveOut = false;
        }
    }

    /// <summary>部位 <paramref name="part"/> の筋が引ける割合: 折れ目を添え木だけが支えている骨と、その先の部位は、添え木が受けられる分まで。</summary>
    private float SplintShare(int part)
    {
        var share = 1f;
        foreach (var splint in _splints)
        {
            if (Array.IndexOf(splint.Carries, part) >= 0)
            {
                share = MathF.Min(share, splint.Share);
            }
        }

        return share;
    }

    /// <summary>添え木を見る: つないでいた肉が千切れた・切り株がまた断たれた・板が折れるまで曲がったら、支えを失う。</summary>
    private void WatchSplints(float dt)
    {
        for (var i = _splints.Count - 1; i >= 0; i--)
        {
            var splint = _splints[i];
            if (!_fleshLinks.Exists(l => l.Stub == splint.Stub && l.Fragment == splint.Fragment) || !_world.HasConstraint(splint.Servo))
            {
                LoseSplint(splint);
                continue;
            }

            var now = Quaternion.Concatenate(_world.GetState(splint.Fragment).Orientation, Quaternion.Conjugate(_world.GetState(splint.Stub).Orientation));
            var bend = 2f * MathF.Acos(Math.Clamp(MathF.Abs(Quaternion.Dot(now, splint.Straight)), 0f, 1f));
            if (splint.Age >= _tuning.SplintSettleSeconds && bend > splint.BreakAngle)
            {
                LoseSplint(splint);
            }
            else
            {
                _splints[i] = splint with { Age = splint.Age + dt };
            }
        }
    }

    /// <summary>添え木を失った: 折れた先は（まだあれば）肉だけでぶら下がり、その腕・脚は骨が折れた時（<see cref="Break"/>）と同じに駆動しなくなる。</summary>
    private void LoseSplint(Splint splint)
    {
        _splints.Remove(splint);
        if (_world.HasConstraint(splint.Servo))
        {
            _world.RemoveConstraint(splint.Servo, forget: true);
        }

        for (var i = 0; i < _joints.Count; i++)
        {
            if (_joints[i].ParentPart == splint.Fragment)
            {
                MoveJoint(i, splint.Fragment);
            }
        }

        SeparateCollisions(splint.Stub, splint.Fragment);
        // ぶら下がる先は全部、体に残った部位とまたぶつかる（RejoinPiece が外していた。切り株とは切り口で接しているので外したまま）。
        foreach (var hanging in HangingFrom(splint.Fragment))
        {
            foreach (var id in _all.Where(id => id != splint.Stub && !_detached.Contains(id)))
            {
                _world.SetPairCollisionEnabled(hanging, id, true);
            }
        }

        foreach (var arm in _arms)
        {
            if (!arm.Severed && (splint.Stub == arm.UpperArm || splint.Stub == arm.Forearm))
            {
                DisableArm(arm, splint.Stub, handGone: false);
            }
        }

        var state = _world.GetState(splint.Stub);
        LoseLeg(splint.Stub, state.Position + Vector3.Transform(splint.CutLocal, state.Orientation));
    }
}
