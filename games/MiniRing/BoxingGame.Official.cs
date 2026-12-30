using System.Numerics;
using Aigis.Render;
using MiniRing.Attire;
using MiniRing.Crowd;
using MiniRing.LowPoly;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>
/// 試合場の主審（<see cref="MatchRules.Official"/>、撲刀）。体は選手・会場の人と同じ <see cref="Fighter"/>（<see cref="CrowdBody"/>）で、当たり・壊れ方も同じ道を通る。
/// 入力元だけが <see cref="OfficialMind"/>。笛（<see cref="RecentOfficialCalls"/>、鳴らし方は <see cref="Audio.OfficialWhistle"/>）と旗は同じ歩に出る。
/// 主審が倒れるか死ぬと <see cref="Lawless"/>: 本数・反則・「やめ」・10 カウントが無くなり、死か、意識を失って倒れたまま 10 カウントで決まる。
/// 主審のいない試合では何も足さない（今までの試合と同じ計算の順）。
/// </summary>
public sealed partial class BoxingGame
{
    /// <summary>1 つの合図の後、次の合図まで空ける時間 [s]（笛と旗を、続けて来る次の物と見分けられる間）。</summary>
    private const float CallSeconds = 1.05f;

    /// <summary>旗 1 本（両手に 1 本ずつ）: 木の柄。布は描画だけ（<see cref="FlagCloth"/>）。</summary>
    private static readonly Lazy<WeaponKind> FlagPole = new(() => WeaponDesign.Load(new WeaponSource("""
        {"format": 1, "name": "主審の旗", "handling": "club", "grip": 0.06, "handle": {"from": 0, "to": 0.14}, "tip": [0.42, 0],
         "parts": [{"shape": "rod", "material": "wood", "from": [0, 0, 0], "to": [0.42, 0, 0], "radius": 0.0115}]}
        """)).Kind);

    private readonly Queue<(string Word, Fighter? For, FlagSignal Signal)> _callQueue = [];
    private readonly List<OfficialCall> _recentOfficialCalls = [];
    private readonly List<(Weapon Pole, FlagCloth Cloth)> _flags = [];
    private Fighter? _official;
    private OfficialMind? _officialMind;
    private BoxerSkin? _officialSkin;
    private FighterTuning? _officialTuning;
    private float _callWait;
    private int _countCalled;
    private bool _wasCounting;

    /// <summary>主審（いなければ null）。試合の選手ではない。</summary>
    public Fighter? Official => _official;

    /// <summary>主審の頭（調べもの・テスト用）。</summary>
    public OfficialMind? OfficialMind => _officialMind;

    /// <summary>主審が倒れて、規則が無くなったか（その試合の間は戻らない）。</summary>
    public bool Lawless { get; private set; }

    /// <summary>2 人目の席の印の色（画面の文字）: 赤白の旗で裁く試合は白、ほかは <paramref name="usual"/>（青）。</summary>
    public Vector4 SecondTint(Vector4 usual) => _official is null ? usual : new Vector4(0.96f, 0.96f, 0.98f, usual.W);

    /// <summary>このラウンドの始めから時計が進んだ時間 [s]（規則が無くなった後の時間も足す）。</summary>
    public float RoundElapsed => Rules is not { } rules ? 0f : Lawless ? _lawlessAt + rules.Official!.LawlessSeconds - RoundLeft : rules.RoundSeconds - RoundLeft;

    private float _lawlessAt;

    /// <summary>直前の <see cref="Step"/> で主審が出した声（ホストの音用）。</summary>
    public IReadOnlyList<OfficialCall> RecentOfficialCalls => _recentOfficialCalls;

    /// <summary>審判の決まりが今効いているか（レフェリーがいて、規則が無くなっていない）。</summary>
    private bool Refereed => _corners.Referee && !Lawless;

    /// <summary>倒れて意識を失ったまま負けになる秒数（規則が無くなった後は 10 カウント）。0 なら無い。</summary>
    private float OutColdSeconds => Lawless ? CountSeconds : Rules?.UnconsciousCountSeconds ?? 0f;

    /// <summary>試合の選手でない体（会場の人と主審）。</summary>
    public IEnumerable<Fighter> Bystanders => _official is { } official ? _crowd.Append(official) : _crowd;

    private bool IsBystander(Fighter fighter) => ReferenceEquals(fighter, _official) || Array.IndexOf(_crowd, fighter) >= 0;

    /// <summary>主審が見る両者の位置の差し替え（歩き方だけを見る試験用。null なら本物の選手）。</summary>
    internal Func<(Vector3 Red, Vector3 White)>? OfficialSight { get; set; }

    private void SpawnOfficial(Vector3 surface)
    {
        (_official, _officialMind, _officialSkin, _officialTuning) = (null, null, null, null);
        Lawless = false;
        _flags.Clear();
        _callQueue.Clear();
        _recentOfficialCalls.Clear();
        (_callWait, _countCalled, _wasCounting) = (0f, 0, false);
        if (Rules?.Official is not { } spec || !_corners.Referee || IsRoyale)
        {
            return;
        }

        var line = Player.PelvisPosition - Cpu.PelvisPosition;
        var side = MiniRing.Crowd.OfficialMind.SideOf(Vector3.Normalize(new Vector3(-line.X, 0f, -line.Z)));
        // 歩き方は会場の人と同じ（足を上げて踏み出す）で、支え方だけは選手と同じ: 主審は打ち合いの横を 1 試合ずっと後ろ・横へ歩く人で、会場の人の「歩けるけれど転ぶ」支え
        // （SupportModel.SoftCop）では、誰にも触られずに 96 試合中 5〜10 試合で転んだ（2026-12-27）。頭を打たれたときの効き方も選手と同じ（同じ木刀で打たれる）。
        _officialTuning = CrowdBody.For(_tuning, spec.Look?.Build) with { SupportModel = _tuning.SupportModel, ConcussionSpin = _tuning.ConcussionSpin };
        _officialMind = new OfficialMind(spec.Distance, -side);
        _official = Fighter.Spawn(_world, _officialTuning, "official", OnVenue(surface + (side * spec.Distance)), MathF.Atan2(-side.X, -side.Z));
    }

    private void BuildOfficialBody(float limbBendStrength)
    {
        if (_official is not { } official || _officialTuning is not { } tuning)
        {
            return;
        }

        var model = Models.GetOrAdd((tuning.HalfExtents, _tuning.ModelSubdivisions), key => BoxerModel.Build(key.Item1, key.Item2));
        var style = Rules!.Official!.Look;
        var look = FaceLook.For("official") with { Parts = FaceParts.For("official") };
        var face = style is null ? FaceSpec.FromLook(look, "official") : style.FaceOf("official");
        var clothes = style?.Clothes ?? new Clothes();
        // 腕の関節の保持力の基準（試合の細かさの同じ体）。会場の人と同じ作り（BuildCrowdBodies）。質量・慣性は次の行の体が書き直す。
        var fine = new BoxerBody(official, _world, tuning with { VoxelSize = _tuning.VoxelSize }, model, clothes.Outfit, BoxerVoxelOverrides.Shipped, look, face, limbBendStrength);
        official.Voxels = new BoxerBody(official, _world, tuning, model, clothes.Outfit, BoxerVoxelOverrides.Shipped, look, face, limbBendStrength, clothes: clothes);
        official.Voxels.HoldJointsLike(fine);
        official.RefreshVoxelMass();
        _officialSkin = new BoxerSkin(model, official, tuning);
    }

    private void ArmOfficial()
    {
        if (_official is not { } official)
        {
            return;
        }

        foreach (var (hand, color) in new[] { (Hand.Right, new Vector3(0.78f, 0.06f, 0.05f)), (Hand.Left, new Vector3(0.95f, 0.94f, 0.9f)) })
        {
            _flags.Add((ArmHand(official, FlagPole.Value, hand), new FlagCloth(color)));
        }
    }

    /// <summary>主審の体を動かし、待っている声を 1 つずつ出す（選手を動かした後、同じ歩の中で）。</summary>
    private void DriveOfficial(float dt)
    {
        if (_official is not { } official || _officialMind is not { } mind)
        {
            return;
        }

        if (!_settling && _stagePose is null)
        {
            SpeakNext(mind, dt);
        }

        var sight = OfficialSight?.Invoke() ?? (Red: Player.PelvisPosition, White: Cpu.PelvisPosition);
        var sense = new OfficialSense(official.Frame, official.CenterOfMass, official.State == FighterState.Standing && !official.IsDead, official.ArmReach, sight.Red, sight.White, Layout, Lawless);
        var wish = mind.Read(sense, dt);
        Drive(official, NearestFighter(official), official.IsDead ? HoldCommand(official, Player) : wish, dt);
    }

    private void SpeakNext(OfficialMind mind, float dt)
    {
        _callWait = MathF.Max(0f, _callWait - dt);
        if (_callWait > 0f || Lawless || !_callQueue.TryDequeue(out var next))
        {
            return;
        }

        _callWait = CallSeconds;
        mind.Show(next.Signal, next.For is null ? null : next.For == Player);
        _recentOfficialCalls.Add(new OfficialCall(next.Word, next.For, _time));
    }

    /// <summary>主審に合図させる（笛と旗。主審がいなければ・倒れていれば何もしない）。</summary>
    private void Call(string word, FlagSignal signal, Fighter? side = null)
    {
        if (_official is not null && !Lawless)
        {
            _callQueue.Enqueue((word, side, signal));
        }
    }

    /// <summary>ダウンの数え: 倒れたら「やめ」、数の変わり目に数を言う（画面の数えと同じ時刻）。</summary>
    private void CallCount()
    {
        var counting = _official is not null && Counting && CountsDowns;
        if (counting && !_wasCounting)
        {
            Call("YAME", FlagSignal.BothUp);
            _countCalled = 0;
        }

        _wasCounting = counting;
        if (!counting)
        {
            return;
        }

        var number = Math.Min(CountNumbers, (int)MathF.Floor(MathF.Max(Player.DownTime, Cpu.DownTime) / CountInterval));
        if (number > _countCalled)
        {
            _countCalled = number;
            Call($"COUNT{number}", FlagSignal.BothUp);
        }
    }

    /// <summary>主審が立っていなければ、規則を無くす（この試合の間は戻らない）。選手は倒れた相手も打てるようになり、腰を深く落とせる。</summary>
    private void WatchOfficial()
    {
        if (Lawless || _official is not { } official || (official.State == FighterState.Standing && !official.IsDead))
        {
            return;
        }

        InReset = false;
        _tosses.Clear();
        _pendingPoint = null;
        _resumeHold = 0f;
        _neutralCorners.Clear();
        _callQueue.Clear();
        _blackout.Clear();
        _lawlessAt = RoundElapsed;
        RoundLeft = Rules!.Official!.LawlessSeconds;
        Lawless = true;
        foreach (var fighter in _fighters)
        {
            fighter.CrouchToGround();
        }

        _pointCalls.Add(new PointCall(null, "LAWLESS", false, _time, MatchRound));
        ShowMessage("NO REFEREE — NO RULES", 2.5f);
    }

    private void StepFlags(float dt)
    {
        foreach (var (pole, cloth) in _flags)
        {
            cloth.Step(pole.Body.GridToWorld(), pole.Body.Grid.HalfExtents.X, dt);
        }
    }

    internal void AddFlags(List<PrimitiveInstance> instances)
    {
        foreach (var (_, cloth) in _flags.Where(f => !IsUnseenFlag(f.Pole)))
        {
            cloth.Draw(instances);
        }
    }
}
