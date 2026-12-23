using System.Numerics;
using MiniRing.Weapons;

namespace MiniRing.Bots;

/// <summary>何をしたいか（ボットの頭・意図操作が毎歩渡す）。</summary>
/// <param name="AimAt">狙う点（ワールド）。null なら銃口を下げて持つ。</param>
/// <param name="Fire">撃ってよい（照準が合っていて仕掛けが閉じていれば引き金を引く）。</param>
/// <param name="Reload">込めてよい。</param>
/// <param name="Tolerance">撃ってよいとみる、銃口の向きと狙う点のずれ [m]（狙う点での外れ）。</param>
public readonly record struct GunIntent(Vector3? AimAt, bool Fire, bool Reload, float Tolerance = 0.12f);

/// <summary>
/// 銃の扱いの技（docs/FIREARMS.md §5）: 構え・狙い・撃つ・先台を引く・込める手順を、両手・頭・胴の<b>目標の経路</b>として書く。体はバネで追う。
/// 手順の次へ進むのは時計ではなく、実際に手が着いた・仕掛けが動いたことから（<see cref="FirearmSense"/>）。ボットと意図操作が同じ物を使う。
/// </summary>
/// <param name="recoilControl">跳ねを抑える上手さ（0..1）: 連射の間に、上がった銃口を狙いへ戻す目標の補正の強さ。教育の値（体の強さは変えない）。</param>
public sealed class GunHandling(float recoilControl = 0.5f)
{
    /// <summary>込める手順の段。</summary>
    public enum Stage
    {
        /// <summary>込めていない。</summary>
        None,

        /// <summary>添えていた手を放し、空の弾倉を落とす。</summary>
        Drop,

        /// <summary>腰の弾入れへ手を伸ばして取る。</summary>
        Fetch,

        /// <summary>口の下へ運び、差し込む。</summary>
        Insert,

        /// <summary>動く部品を引いて放す。</summary>
        Charge,

        /// <summary>添える手を戻す。</summary>
        Regrip,

        /// <summary>開いた回転弾倉・銃身を、手を当てて閉じる。</summary>
        Close,
    }

    /// <summary>1 つの段がこれより長く進まなければ、初めからやり直す [s]（手を払われた・持ち物を落とした）。</summary>
    private const float StageTimeout = 3f;

    /// <summary>抜けていた力がここまで戻れば、次を撃つ（重く長い銃は、振り戻しにくい分だけ長くかかる: <see cref="Nimbleness"/>。連射の銃は、跳ねの中でも撃ち続ける）。</summary>
    private const float SteadyGive = 0.12f;

    /// <summary>1 回引いて 1 発の引き金を、戻して引き直すのにかかる時間 [s]（人が速く続けて撃って 1 秒に 5 発ほど）。</summary>
    private const float TriggerReset = 0.17f;

    /// <summary>空いた手の目標が動く速さの上限 [m/s]（人が物を扱う手の速さ。打つ速さではない）。</summary>
    private const float HandPace = 2.0f;

    // ── 込める手の拍子（2026-12-23、「速すぎる、もたつく感じに」というユーザーの指定）: 運ぶ手は撃つ構えの手より遅く、取る・口に合わせる所で止まる。
    // 弾倉の交換 3 秒前後、ばらの弾は 1 発 1.7 秒前後（慣れていない人の、公開の動画の拍子）。
    private const float CarryPace = 0.8f;
    private const float PushPace = 0.35f;

    /// <summary>弾入れの中で探ってつかむ間・口の前で向きを合わせる間・開いてから薬莢を振り落とす間 [s]。</summary>
    private const float FumbleSeconds = 0.5f;
    private const float AlignSeconds = 0.35f;
    private const float ShakeSeconds = 0.4f;

    /// <summary>握った弾の次の 1 発を、指先へ送る時間 [s]。</summary>
    private const float NextRoundSeconds = 0.45f;

    // ── 反動の間の手（2026-12-23）: 人の筋肉は、押されてから力を足すまでに 0.1 秒ほどかかる（伸張反射〜随意の反応）。その間、手と手首は今ある所を保つだけで、
    // 狙いへ押し戻さない。跳ねの大きさは、銃の力積・質量・銃身の高さと腕の重さから出る（種類ごとの値は無い）。
    private const float ReflexSeconds = 0.1f;

    /// <summary>続けて撃つと、次の跳ねに備えて前から押さえる: 1 発ごとに抜ける力が減る割合・その限り・撃つのをやめて備えが解ける時定数 [s]。</summary>
    private const float BracePerShot = 0.25f;
    private const float BraceMost = 0.9f;
    private const float BraceSeconds = 0.5f;

    /// <summary>跳ねがおさまるまで、照準の補正を動かさない間 [s]。</summary>
    private const float SettleSeconds = 0.3f;

    /// <summary>力が戻ってくる時定数 [s]（下手なら長い: 上手さ 1 で 1 倍、0 で 1.5 倍）。</summary>
    private const float RecoverSeconds = 0.16f;

    /// <summary>筋肉の粘り（動く向きへ逆らう分）を打ち消して、反動が押した向きへの流れに任せる先読み [s]。垂れる・横へ振れる動きは、いつもの手が止める。</summary>
    private const float YieldLead = 0.036f;

    /// <summary>握る所の目標が動く速さの上限 [m/s] と、銃の向きの目標が回る速さの上限 [rad/s]: 下げた銃を肩へ上げて狙うまで 0.3〜0.4 s（人の速い構え）。</summary>
    private const float MountPace = 1.8f;
    private const float TurnPace = 4.5f;

    private float _clock;
    private Vector3? _offTarget;
    private Vector2 _aimTrim;
    private float _pull;
    private float _rack;
    private float _backAt;

    // ── 先台を引く拍子 [s]: 反動を受け止める → 後ろいっぱいまで引く → 薬莢が出るのを待つ → 前まで押す。合わせて約 0.5 s（慣れた人の撃つ間隔 0.6 s 前後）。
    private const float RackSettle = 0.12f;
    private const float RackPull = 0.18f;
    private const float RackDwell = 0.05f;
    private const float RackPush = 0.16f;
    private int _charging;
    private bool _pumped;
    private float _sinceShot = 1f;
    private int _lastRounds;
    private Vector3 _offBias;
    private float _there;
    private Vector3? _lastHeld;
    private (Vector3 Grip, Quaternion Turn) _effort = (Vector3.Zero, Quaternion.Identity);
    private float _brace;
    private float _unsteady;
    private int _roundsIn;
    private (Vector3 Grip, Quaternion Turn)? _carried;

    /// <summary>今の段。</summary>
    public Stage Reloading { get; private set; }

    /// <summary>銃口の延長が狙う点からどれだけ外れているか [m]（狙っていなければ無限大）。</summary>
    public float AimError { get; private set; } = float.PositiveInfinity;

    /// <summary>込める必要があるか: 撃てる弾が銃の中に 1 発も無い。</summary>
    public static bool Empty(in FirearmSense gun) => !gun.Chambered && gun.Rounds == 0;

    /// <summary>薬室を開いて込めている途中で、もう何発か入っている（閉じれば撃てる）。</summary>
    public static bool PartLoaded(in FirearmSense gun) => gun.Spec.Feed == FeedKind.Chambers && !gun.MagazineIn && gun.Rounds > 0;

    /// <summary>弾倉に弾があるのに薬室が空のまま止まっている（弾倉を差した後、動く部品をまだ引いていない）。</summary>
    public static bool Uncharged(in FirearmSense gun) =>
        gun.Spec.HasBolt && gun.MagazineIn && gun.Rounds > 0 && !gun.Chambered && !gun.Spent && (gun.LockedOpen || gun.Action <= 0f);

    /// <summary>込め直さずに次が撃てるか: 薬室に弾があるか、仕掛けが動き終われば（先台なら引けば）次の弾が入る。</summary>
    public static bool Loaded(in FirearmSense gun) =>
        (gun.Chambered && !gun.Spent) || (gun.MagazineIn && gun.Rounds > 0 && !Uncharged(gun));

    /// <summary>手順をやめて初めへ（銃を放した・替えた）。</summary>
    public void Reset()
    {
        Reloading = Stage.None;
        _offTarget = null;
        _aimTrim = default;
        _pull = 0f;
        _rack = 0f;
    }

    /// <summary>
    /// 1 歩ぶんの指令。<paramref name="move"/> はワールドの足の指令、<paramref name="face"/> は体を向けたい向き（狙う点の方。長い銃は体を少し斜めにする）。
    /// </summary>
    public FighterCommand Drive(in FighterSense sense, in FirearmSense gun, in GunIntent intent, Vector3 move, Vector3 face, float dt)
    {
        _clock += dt;
        var spec = gun.Spec;
        var side = gun.Main.LocalSide(); // 右手 −1
        var braced = spec.Butt is not null;
        Advance(gun, intent);
        // 添える手を戻す間は、片手で狙って撃てる（跳ねは大きくなる）。片手では銃口を上げていられない重い銃は、両手がそろうまで胸の前で待つ。
        var oneHanded = Nimbleness(gun.Kind) > 0.6f;
        var busy = Reloading != Stage.None && !(Reloading == Stage.Regrip && oneHanded);
        var frame = sense.Self;

        var aim = intent.AimAt is { } at && !busy ? at : (Vector3?)null;
        var eye = frame.WorldToLocal(sense.SelfHead);

        // 握る所の目標（体フレーム）と銃の向き。
        Vector3 grip;
        Quaternion orientation;
        var head = Vector3.Zero;
        if (Reloading != Stage.None && spec.Feed == FeedKind.Chambers && busy)
        {
            AimError = float.PositiveInfinity;
            _aimTrim = default;
            (grip, orientation, head) = OpenPose(gun, sense, side);
        }
        else if (aim is { } point)
        {
            var local = frame.WorldToLocal(point);
            // 短い銃は、近い相手の手前へ引き付ける（銃口が相手の体の向こうへ出ない）。
            var room = MathF.Max(0.3f * sense.ArmReach, local.Z - 0.42f);
            grip = braced ? ShoulderGrip(spec, sense, side) : new Vector3(side * 0.02f, Math.Clamp(eye.Y - 0.105f, 0.02f, 0.2f), MathF.Min(0.80f * sense.ArmReach, room));
            var direction = Reachable(local - grip);
            AimError = Miss(gun, point);
            Trim(gun, point, dt);
            orientation = Pointing(direction, _aimTrim, roll: 0f);
            if (braced)
            {
                grip = ShoulderGrip(spec, sense, side, orientation);
                head = new Vector3(side * 0.075f, -0.015f, 0.07f); // 頬を銃床へ寄せる。頭を下げてしゃがむと、引けた腰を足が追って、撃たなくても後ろへ歩き続けた（25 cm/s）
            }
        }
        else
        {
            AimError = float.PositiveInfinity;
            _aimTrim = default;
            if (busy)
            {
                // 込める間は胸の前へ引き、口が見えるように銃口を少し上げ、体の内へ傾ける。
                // 片手で支え切れない銃は銃口が垂れるので、高く・体の近くで持つ（添える手の届く所に支える点が残る）。
                grip = oneHanded ? new Vector3(side * 0.12f, braced ? -0.12f : -0.02f, 0.62f * sense.ArmReach) : new Vector3(side * 0.1f, 0.1f, 0.5f * sense.ArmReach);
                var roll = side * (spec.Feed == FeedKind.Tube ? -0.55f : spec.Feed == FeedKind.Chambers ? 0.15f : -0.3f);
                orientation = Pointing(Vector3.Normalize(new Vector3(-side * 0.22f, 0.3f, 1f)), default, roll);
                head = new Vector3(0f, -0.03f, 0.04f);
            }
            else
            {
                // 銃口を下げて持つ。
                grip = new Vector3(side * (braced ? 0.13f : 0.04f), braced ? -0.14f : -0.17f, (braced ? 0.42f : 0.66f) * sense.ArmReach);
                orientation = Pointing(Vector3.Normalize(new Vector3(-side * 0.12f, -0.55f, 1f)), default, roll: 0f);
            }
        }

        (grip, orientation) = Yield(gun, frame, Carry(grip, orientation, dt), dt);
        var pumping = !spec.SelfLoading && gun.Supported && !busy && (gun.Spent || !gun.Chambered) && gun.Rounds + (gun.Spent ? 1 : 0) > 0;
        // 先台: 後ろいっぱいまで引いてから、前まで戻す（戻り切ると次の弾が入る）。
        _rack = pumping ? _rack + dt : 0f;
        var back = pumping && (_pumped ? gun.Action > 0.02f : gun.Action >= 0.97f);
        _backAt = back && !_pumped ? _rack : _backAt;
        _pumped = back;
        _pull = !pumping ? 0f
            : _pumped ? 1f - Math.Clamp((_rack - _backAt - RackDwell) / RackPush, 0f, 1f)
            : Math.Clamp((_rack - RackSettle) / RackPull, 0f, 1f);
        var (offTarget, offCommand, handle) = OffHand(gun, spec, grip, orientation, frame, dt);
        var trigger = aim is not null && intent.Fire && (spec.Automatic || _unsteady < SteadyGive) && AimError <= intent.Tolerance && !pumping ? 1f : 0f;
        var held = gun.Rounds + (gun.Chambered ? 1 : 0);
        _sinceShot = held < _lastRounds && gun.MagazineIn ? 0f : _sinceShot + dt;
        _lastRounds = held;
        if (!spec.Automatic && (!gun.Chambered || _sinceShot < TriggerReset))
        {
            trigger = 0f; // 引き金を戻す（1 回引いて 1 発）
        }

        var main = new HandCommand(grip, true, Orientation: orientation);
        var off = new HandCommand(offTarget, offCommand == OffAction.Hold, LetGo: offCommand == OffAction.LetGo, Orientation: gun.Supported ? orientation : null);
        var firearm = new FirearmCommand(trigger, Release: (Reloading == Stage.Drop && gun.MagazineIn) || (Reloading == Stage.Close && !gun.MagazineIn && _there > 0.15f), Handle: handle, Pump: _pull);
        return new FighterCommand(move, Faced(face, braced && !busy ? side : 0f), gun.Main == Hand.Left ? main : off, gun.Main == Hand.Left ? off : main, HeadOffset: head, Firearm: firearm);
    }

    /// <summary>1 回の打ちの長さ [s]: 引く・突き出す・戻す。</summary>
    private const float StrikeDraw = 0.22f;
    private const float StrikeOut = 0.4f;
    private const float StrikeCycle = 0.75f;

    private float _strike;

    /// <summary>
    /// 近い相手への技: 撃てない間、銃を両手で持って、来る拳の前へかざし（<paramref name="threat"/>）、引いて銃口から <paramref name="at"/> へ突き出す。
    /// 当たりの重さは、銃の質量と体のバネが出す（ほかの握った物の打ちと同じ接触）。
    /// </summary>
    public FighterCommand Strike(in FighterSense sense, in FirearmSense gun, Vector3 at, Vector3 threat, Vector3 move, Vector3 face, float dt)
    {
        Reset(); // 込める手順は初めから（持っていた弾は、手を放した所で落ちる）
        _strike = (_strike + dt) % StrikeCycle;
        var side = gun.Main.LocalSide();
        var target = sense.Self.WorldToLocal(at);
        var guard = sense.Self.WorldToLocal(threat);
        var ready = new Vector3(side * 0.1f, Math.Clamp(guard.Y, -0.15f, 0.2f), 0.45f * sense.ArmReach);
        var drawn = new Vector3(side * 0.18f, -0.08f, 0.25f * sense.ArmReach);
        var reach = Vector3.Normalize(target) * (0.95f * sense.ArmReach);
        var grip = _strike < StrikeDraw ? Vector3.Lerp(ready, drawn, _strike / StrikeDraw)
            : _strike < StrikeOut ? Vector3.Lerp(drawn, reach, (_strike - StrikeDraw) / (StrikeOut - StrikeDraw))
            : Vector3.Lerp(reach, ready, (_strike - StrikeOut) / (StrikeCycle - StrikeOut));
        var orientation = Pointing(Vector3.Normalize(target - grip + new Vector3(0f, 0f, 0.05f)), default, 0f);
        _carried = (grip, orientation); // 打つ速さは体のバネが出す。戻る時はここから
        var support = grip + Vector3.Transform(gun.Spec.Support - gun.Spec.Grip, orientation);
        var main = new HandCommand(grip, true, Orientation: orientation);
        var off = new HandCommand(support, true, Orientation: gun.Supported ? orientation : null);
        return new FighterCommand(move, face, gun.Main == Hand.Left ? main : off, gun.Main == Hand.Left ? off : main, Firearm: new FirearmCommand());
    }

    private enum OffAction
    {
        Hold,
        LetGo,
        Free,
    }

    /// <summary>
    /// 銃の目標を、前の目標から人の手の速さで動かす（構えを替えるとき、銃身が跳ね上がらない）。照準を合わせている間の小さな動きは上限にかからない。
    /// </summary>
    private (Vector3 Grip, Quaternion Turn) Carry(Vector3 grip, Quaternion turn, float dt)
    {
        if (_carried is { } last)
        {
            var step = grip - last.Grip;
            var length = step.Length();
            grip = length > MountPace * dt ? last.Grip + (step * (MountPace * dt / length)) : grip;
            var angle = 2f * MathF.Acos(Math.Clamp(MathF.Abs(Quaternion.Dot(last.Turn, turn)), 0f, 1f));
            turn = angle > TurnPace * dt ? Quaternion.Slerp(last.Turn, turn, TurnPace * dt / angle) : turn;
        }

        _carried = (grip, turn);
        return (grip, turn);
    }

    /// <summary>
    /// 撃った直後の手の目標: 反射の間（<see cref="ReflexSeconds"/>）は銃の今の姿勢（流れて行く先）を目標にして、そのあと狙いへ戻す。跳ねる・下がるのは物理の結果で、
    /// ここは押し戻す力を抜くだけ。
    /// </summary>
    private (Vector3 Grip, Quaternion Turn) Yield(in FirearmSense gun, in BodyFrame frame, (Vector3 Grip, Quaternion Turn) aimed, float dt)
    {
        var at = frame.WorldToLocal(gun.At(gun.Spec.Grip));
        var speed = _lastHeld is { } last ? (at - last) / dt : Vector3.Zero;
        _lastHeld = at;
        var turn = Quaternion.Normalize(Quaternion.Concatenate(gun.Orientation, Quaternion.Conjugate(FrameTurn(frame))));
        if (_sinceShot == 0f)
        {
            _brace = MathF.Min(BraceMost, _brace + BracePerShot);
        }
        else if (_sinceShot > ReflexSeconds)
        {
            _brace *= MathF.Exp(-dt / BraceSeconds);
        }

        if (_sinceShot > 0.4f)
        {
            _effort = (aimed.Grip - at, Quaternion.Normalize(Quaternion.Concatenate(Quaternion.Conjugate(turn), aimed.Turn))); // 銃の重さを支えている、いつもの力
        }

        var give = (1f - _brace + BracePerShot) * (_sinceShot < ReflexSeconds ? 1f : MathF.Exp(-(_sinceShot - ReflexSeconds) / (RecoverSeconds * (1.5f - (0.5f * recoilControl)))));
        give = MathF.Min(1f, give);
        _unsteady = MathF.Exp(-MathF.Max(0f, _sinceShot - ReflexSeconds) * Nimbleness(gun.Kind) / RecoverSeconds);
        if (give < 0.02f || Reloading is not (Stage.None or Stage.Regrip))
        {
            return aimed;
        }

        var spin = frame.InverseRotate(gun.AngularVelocity);
        // 反動の押す向き: 銃身の線に沿って後ろへ。支える点（銃床・握り）が線より下なので、銃口は上へ回る（形から出る向き）。
        var kick = -gun.Forward;
        var kickSpin = frame.InverseRotate(Vector3.Normalize(Vector3.Cross(gun.At(gun.Spec.Muzzle) - gun.At(gun.Spec.Butt ?? gun.Spec.Grip), kick)));
        kick = frame.InverseRotate(kick);
        spin = kickSpin * MathF.Max(0f, Vector3.Dot(spin, kickSpin));
        speed = kick * MathF.Max(0f, Vector3.Dot(speed, kick));
        var rate = spin.Length();
        turn = rate > 1e-3f ? Quaternion.Normalize(Quaternion.Concatenate(turn, Quaternion.CreateFromAxisAngle(spin / rate, MathF.Min(0.5f, rate * YieldLead)))) : turn;
        var drift = speed * YieldLead;
        drift = drift.Length() > 0.08f ? Vector3.Normalize(drift) * 0.08f : drift;
        // 力は撃つ前のまま（重さを支える分は抜けない）: 目標は、今の所から、撃つ前と同じだけ離れた所。
        var held = Quaternion.Normalize(Quaternion.Concatenate(turn, _effort.Turn));
        return (Vector3.Lerp(aimed.Grip, at + drift + _effort.Grip, give), Quaternion.Normalize(Quaternion.Slerp(aimed.Turn, held, give)));
    }

    /// <summary>体フレーム → ワールドの回転。</summary>
    private static Quaternion FrameTurn(in BodyFrame frame)
    {
        var (x, y, z) = (frame.Rotate(Vector3.UnitX), frame.Rotate(Vector3.UnitY), frame.Rotate(Vector3.UnitZ));
        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(new Matrix4x4(x.X, x.Y, x.Z, 0f, y.X, y.Y, y.Z, 0f, z.X, z.Y, z.Z, 0f, 0f, 0f, 0f, 1f)));
    }

    /// <summary>
    /// 開いて込める銃の持ち方: 開く間は銃口を上げて薬莢を後ろへ落とし、込める間は銃口を下げて薬室の口を手へ向ける。回転弾倉はその向きのまま手で押し込み、
    /// 中折れは腰の横へ引いて折れた銃身を下へ垂らし、跳ね上げて閉じる。
    /// </summary>
    private (Vector3 Grip, Quaternion Turn, Vector3 Head) OpenPose(in FirearmSense gun, in FighterSense sense, float side)
    {
        var braced = gun.Spec.Butt is not null;
        var grip = new Vector3(side * (braced ? 0.16f : 0.06f), braced ? -0.13f : 0.02f, (braced ? 0.5f : 0.6f) * sense.ArmReach);
        var (up, across) = (Reloading, braced) switch
        {
            (Stage.Drop, true) => (0.45f, 0.2f),
            (Stage.Drop, false) => (1.6f, 0.3f),
            (Stage.Close, true) => (0.5f, 0.15f),
            (_, true) => (0.3f, 0.3f),
            _ => (-0.9f, -0.3f), // 込める・閉じる: 銃口は下・右へ: 左へ開いた薬室の口が、上の左手へ向く
        };
        return (grip, Pointing(Vector3.Normalize(new Vector3(-side * across, up, 1f)), default, roll: 0f), new Vector3(0f, -0.04f, 0.05f));
    }

    /// <summary>銃床を肩のくぼみへ軽く（3 mm）押し付けたときの、握る所の目標。</summary>
    private static Vector3 ShoulderGrip(FirearmSpec spec, in FighterSense sense, float side, Quaternion? orientation = null)
    {
        var shoulder = sense.SelfBody == default ? new Vector3(side * 0.18f, 0f, 0f) : sense.Self.WorldToLocal(side < 0f ? sense.SelfBody.RightShoulder : sense.SelfBody.LeftShoulder);
        var pocket = shoulder + FirearmSpec.ShoulderPocketLocal(side < 0f ? Hand.Right : Hand.Left);
        var toGrip = spec.Grip - spec.Butt!.Value;
        return pocket + Vector3.Transform(toGrip, orientation ?? Pointing(Vector3.UnitZ, default, 0f)) - new Vector3(0f, 0f, 0.003f);
    }

    /// <summary>長い銃は、握る手の側の肩を引いて斜めに立つ（25°）。</summary>
    private static Vector3 Faced(Vector3 face, float side)
    {
        var flat = new Vector3(face.X, 0f, face.Z);
        if (side == 0f || flat.LengthSquared() < 1e-8f)
        {
            return face;
        }

        var (sin, cos) = MathF.SinCos(side * 25f * MathF.PI / 180f);
        return new Vector3((flat.X * cos) + (flat.Z * sin), 0f, (flat.Z * cos) - (flat.X * sin));
    }

    /// <summary>構えのまま向けられる向き: 真下へは肩と手首が回らないので、下は 45° まで。足元の相手は、下がって間合いを取ってから狙う。</summary>
    private static Vector3 Reachable(Vector3 toward)
    {
        var level = MathF.Sqrt((toward.X * toward.X) + (toward.Z * toward.Z));
        var lack = MathF.Max(0f, -toward.Y - level);
        return Vector3.Normalize(toward with { Z = toward.Z + lack });
    }

    /// <summary>銃口が <paramref name="direction"/>（体フレーム）を向き、握りが下を向く銃の姿勢。<paramref name="trim"/> は右・上への補正 [rad]。</summary>
    internal static Quaternion Pointing(Vector3 direction, Vector2 trim, float roll)
    {
        var right = Vector3.Normalize(Vector3.Cross(direction, Vector3.UnitY));
        var up = Vector3.Cross(right, direction);
        var forward = Vector3.Normalize(direction + (right * trim.X) + (up * trim.Y));
        right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
        up = Vector3.Cross(right, forward);
        // 銃のローカル: X = 上、Y = −前、Z = 右。
        var basis = new Matrix4x4(up.X, up.Y, up.Z, 0f, -forward.X, -forward.Y, -forward.Z, 0f, right.X, right.Y, right.Z, 0f, 0f, 0f, 0f, 1f);
        var level = Quaternion.CreateFromRotationMatrix(basis);
        return Quaternion.Normalize(roll == 0f ? level : Quaternion.Concatenate(level, Quaternion.CreateFromAxisAngle(forward, roll)));
    }

    private static float Miss(in FirearmSense gun, Vector3 point)
    {
        var muzzle = gun.At(gun.Spec.Muzzle);
        var to = point - muzzle;
        var along = Vector3.Dot(to, gun.Forward);
        return along <= 0f ? float.PositiveInfinity : (to - (gun.Forward * along)).Length();
    }

    /// <summary>
    /// 目で見た照準のずれを、向きの目標へ少しずつ足し戻す（手首のバネは目標に少し届かないので、人と同じく照準を見て直す）。
    /// 上手さ（recoilControl）が、直す速さと、跳ねている間に下へ押さえる量を決める。
    /// </summary>
    private void Trim(in FirearmSense gun, Vector3 point, float dt)
    {
        var to = Vector3.Normalize(point - gun.At(gun.Spec.Muzzle));
        var now = gun.Forward;
        var right = Vector3.Normalize(Vector3.Cross(to, Vector3.UnitY));
        var up = Vector3.Cross(right, to);
        if (_sinceShot < SettleSeconds)
        {
            return; // 跳ねている間のずれは、狙いの癖ではない
        }

        var error = new Vector2(Vector3.Dot(to - now, right), Vector3.Dot(to - now, up));
        if (error.Length() > 0.6f)
        {
            return; // まだ構えへ上げる途中
        }

        if (!gun.Supported && gun.Spec.Butt is not null)
        {
            return; // 肩当ての銃が片手で垂れている分は、手首の補正で取り返そうとしない（両手がそろった時に跳ね上がる）
        }

        // 今の回りが続いた先のずれを見て直す（遅れて直すと行き過ぎて揺れる）。
        var pace = Nimbleness(gun.Kind);
        var lead = (0.06f + (0.08f * recoilControl)) / pace;
        var spin = new Vector2(-Vector3.Dot(gun.AngularVelocity, up), Vector3.Dot(gun.AngularVelocity, right)) * lead;
        var rate = (1.5f + (3f * recoilControl)) * pace;
        _aimTrim += (error - spin) * MathF.Min(1f, rate * dt);
        const float limit = 0.35f;
        _aimTrim = Vector2.Clamp(_aimTrim, new Vector2(-limit), new Vector2(limit));
    }

    /// <summary>
    /// 銃の回しやすさ（0..1）: 握りのまわりの回りにくさ（質量 × 銃口までの長さ²）が大きいほど、同じ手首と腕ではゆっくりしか向きが変わらない（周期は √ に比例）。
    /// 速く直そうとすると行き過ぎて揺れ続けるので、照準を直す速さをこれに合わせる。散弾銃（1.5 kg·m²）までは 1。
    /// </summary>
    private static float Nimbleness(WeaponKind kind) => Nimble.GetOrAdd(kind, static k =>
    {
        const float easy = 1.6f; // [kg·m²]
        var spec = FirearmSpec.For(k);
        var length = Vector3.Distance(spec.Muzzle, spec.Grip);
        return MathF.Min(1f, MathF.Sqrt(easy / (Weapon.MassOf(k) * length * length)));
    });

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<WeaponKind, float> Nimble = new();

    /// <summary>込める手順を、仕掛けの実際の状態から進める。</summary>
    private void Advance(in FirearmSense gun, in GunIntent intent)
    {
        var spec = gun.Spec;
        var tube = spec.Feed == FeedKind.Tube;
        var chambers = spec.Feed == FeedKind.Chambers;
        var full = gun.Full;
        var next = Reloading;
        switch (Reloading)
        {
            case Stage.None:
                if (intent.Reload && !full)
                {
                    next = tube || (chambers && !gun.MagazineIn) ? Stage.Fetch : Stage.Drop;
                }
                else if (chambers && !gun.MagazineIn)
                {
                    next = Stage.Close; // 開いたままやめていた
                }
                else if (Uncharged(gun))
                {
                    next = Stage.Charge; // 引く前に手順をやめていた（殴った）
                }
                else if (!gun.Supported)
                {
                    next = Stage.Regrip;
                }

                break;
            case Stage.Drop when !gun.MagazineIn && (!chambers || (gun.Action >= 0.98f && _clock > ShakeSeconds + 0.35f)):
                next = Stage.Fetch;
                break;
            case Stage.Fetch when gun.Carried != CarriedAmmo.None:
                next = Stage.Insert;
                break;
            case Stage.Insert when gun.Carried == CarriedAmmo.None:
                next = chambers ? (full || !intent.Reload ? Stage.Close : Stage.Fetch) : tube ? (full || !intent.Reload ? Stage.Regrip : Stage.Fetch) : !gun.MagazineIn ? Stage.Fetch : gun.Chambered || !spec.HasBolt ? Stage.Regrip : Stage.Charge;
                break;
            case Stage.Charge when gun.Chambered:
            case Stage.Close when gun.MagazineIn && gun.Action <= 0.02f:
                next = Stage.Regrip;
                break;
            case Stage.Regrip when gun.Supported:
                next = Stage.None;
                break;
        }

        if (Reloading == Stage.Insert && next == Stage.Insert && gun.Rounds > _roundsIn)
        {
            (_there, _clock) = (-NextRoundSeconds, 0f); // 1 発入った: 口の外へ引いて、手の中の次の弾を指先へ送ってから入れ直す
        }

        _roundsIn = gun.Rounds;
        if (next == Reloading && Reloading != Stage.None && _clock > StageTimeout)
        {
            next = Reloading is Stage.Regrip or Stage.Close ? Reloading : gun.MagazineIn && !tube ? (gun.Chambered || !spec.HasBolt ? Stage.Regrip : Stage.Charge) : Stage.Fetch;
            _clock = 0f;
            _charging = 0;
            _offTarget = null;
        }

        if (next != Reloading)
        {
            Reloading = next;
            _there = 0f;
            _clock = 0f;
            _charging = 0;
        }
    }

    /// <summary>空いた手（添える手）の目標と、握る・放す・指を閉じる。</summary>
    private (Vector3 Target, OffAction Action, bool Handle) OffHand(FirearmSense gun, FirearmSpec spec, Vector3 grip, Quaternion orientation, BodyFrame frame, float dt)
    {
        Vector3 OnGun(Vector3 local) => grip + Vector3.Transform(local - spec.Grip, orientation);
        Vector3 Seen(Vector3 local) => frame.WorldToLocal(gun.At(local)); // 今ある銃の所（扱う手は目で見て合わせる）
        var fist = frame.WorldToLocal(gun.OffFist);
        switch (Reloading)
        {
            case Stage.None:
                _offTarget = null;
                _offBias = default;
                return (OnGun(spec.Support + new Vector3(0f, _pull * spec.Travel, 0f)), OffAction.Hold, false);
            case Stage.Drop:
                return (Toward(fist, frame.WorldToLocal(gun.Pouch), dt, CarryPace), gun.Supported ? OffAction.LetGo : OffAction.Free, false);
            case Stage.Fetch:
            {
                var pouch = frame.WorldToLocal(gun.Pouch);
                var there = Vector3.Distance(fist, pouch) < 0.8f * FirearmSpec.HandReachOfPouch;
                _there = there ? _there + dt : 0f;
                return (Toward(fist, pouch, dt, CarryPace), gun.Supported ? OffAction.LetGo : OffAction.Free, there && _there > FumbleSeconds);
            }

            case Stage.Insert:
            {
                // まず口の外（弾倉は下、散弾は下の手前）へ運び、そろったら押し込む。
                var port = Seen(spec.LoadPort);
                var below = Seen(spec.LoadPort + spec.LoadFrom);
                _there = _there != 0f || Vector3.Distance(fist, below) < 0.05f ? _there + dt : 0f;
                var lined = _there > AlignSeconds;
                return (Toward(fist, lined ? port + ((port - below) * 0.25f) : below, dt, lined ? PushPace : CarryPace), OffAction.Free, true);
            }

            case Stage.Close:
            {
                // 開いた部品へ手を当てて、押し戻す。
                var at = Seen(spec.Shut.From);
                _there = _there > 0f || Vector3.Distance(fist, at) < 0.12f || _clock > 1.2f ? _there + dt : 0f;
                return (Toward(fist, _there > 0.15f ? Seen(spec.Shut.To) : at, dt, PushPace), OffAction.Free, false);
            }

            case Stage.Charge:
            {
                // 動く部品へ手を着ける → つかんで後ろいっぱいまで引く → 指を開く（バネで戻って弾が入る）。
                var at = Seen(spec.Handle + new Vector3(0f, gun.Action * spec.Travel, 0f));
                if (_charging == 0 && Vector3.Distance(fist, at) < 0.6f * FirearmSpec.HandReachOfPart)
                {
                    (_charging, _clock) = (1, 0f);
                }
                else if (_charging == 1 && gun.Action >= 0.96f && _clock > 0.1f)
                {
                    (_charging, _clock) = (2, 0f);
                }

                return _charging switch
                {
                    0 => (Toward(fist, at, dt), OffAction.Free, false),
                    1 => (Toward(fist, Seen(spec.Handle + new Vector3(0f, 2.6f * spec.Travel, 0f)), dt), OffAction.Free, true),
                    _ => (Toward(fist, Seen(spec.Handle + new Vector3(0f, 1.8f * spec.Travel, 0f)), dt), OffAction.Free, false),
                };
            }

            default:
                return (Toward(fist, Seen(spec.Support + new Vector3(0f, spec.SelfLoading ? 0f : gun.Action * spec.Travel, 0f)), dt), OffAction.Hold, false);
        }
    }

    /// <summary>空いた手の目標を、上限の速さで <paramref name="to"/> へ動かす（目標が飛ばない）。</summary>
    private Vector3 Toward(Vector3 fist, Vector3 to, float dt, float pace = HandPace)
    {
        var from = _offTarget ?? fist;
        var d = to - from;
        var step = pace * dt;
        var next = d.Length() <= step ? to : from + (Vector3.Normalize(d) * step);
        _offTarget = next;
        // 目標を追う手は少し遅れて手前に止まるので、見て寄せる（12 cm まで）。
        _offBias += (next - fist) * MathF.Min(1f, 5f * dt);
        _offBias = _offBias.Length() > 0.12f ? Vector3.Normalize(_offBias) * 0.12f : _offBias;
        return next + _offBias;
    }
}
