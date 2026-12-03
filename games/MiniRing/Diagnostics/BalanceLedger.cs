using System.Globalization;
using System.Numerics;
using Aigis.Physics;

namespace MiniRing.Diagnostics;

/// <summary>外から足した力の種類。</summary>
public enum SourceKind
{
    /// <summary>体の制御（物理の歩の前）が自分の体へ足した力: 立たせる・運ぶ・回す近道と、筋の代わりの対の力。</summary>
    Shortcut,

    /// <summary>物理の歩の後（当たりの処理・押し）に足した力: 相手の拳・武器・押しの代わり。体の外から来た乱れ。</summary>
    Disturbance,

    /// <summary>減衰（空気の抵抗の代わり）。</summary>
    Damping,
}

/// <summary>体の外から運動量を変えた 1 つの出どころ（呼び出したメソッドの名前）の、この歩の合計。</summary>
/// <param name="Source">出どころ（<see cref="ImpulseLog"/> の呼び出し元 "型.メソッド"。"damping" は空気の抵抗の代わりの減衰）。</param>
/// <param name="Kind">近道・乱れ・減衰のどれか（物理の歩の前に足したか後に足したかで決まる）。</param>
/// <param name="Force">体全体に足した力 [N]（対で掛けた力は打ち消し合って 0 に近い）。</param>
/// <param name="Moment">重心まわりのモーメント [N·m]（対の力でも、作用線がずれていれば残る）。</param>
/// <param name="Gross">この出どころが部位ごとに掛けた力の大きさの合計 [N]（対の力の大きさ。体の中の筋の代わりがどれだけ働いたか）。</param>
public readonly record struct SourceWrench(string Source, SourceKind Kind, Vector3 Force, Vector3 Moment, float Gross);

/// <summary>脚の 1 本の関節が、足の側（遠い側の部位の集まり）へ伝えた力とモーメント（逆動力学）。</summary>
/// <param name="Joint">"ankle" / "knee" / "hip"。</param>
/// <param name="Center">関節の中心（ワールド）。</param>
/// <param name="Force">関節（拘束・関節のサーボ）が遠い側へ伝えた力 [N]: 遠い側の運動量の変化 − 重力 − 接触 − 記録した外の力（<paramref name="AppliedForce"/>）。</param>
/// <param name="Moment">関節の中心まわりに、関節（拘束・サーボ）が遠い側へ伝えたモーメント [N·m]（サーボの筋が出す、または関節の限界が受ける分）。</param>
/// <param name="AppliedForce">遠い側の部位へ直接足した力（<see cref="ImpulseLog"/> の記録: 関節をまたいで掛ける筋の対の片側と、脚へ足した近道）[N]。</param>
/// <param name="AppliedMoment">その関節の中心まわりのモーメント [N·m]。関節が伝えた分と合わせると、遠い側を回した全部。</param>
public readonly record struct JointLoad(string Joint, Vector3 Center, Vector3 Force, Vector3 Moment, Vector3 AppliedForce, Vector3 AppliedMoment);

/// <summary>
/// 1 歩の釣り合いの帳簿（<see cref="BalanceLedger"/>）。体全体を 1 つの物と見て、重心の運動量の変化を、重力・床・相手・外から足した力に分けて書き、
/// 重心まわりの回り（角運動量の変化）も同じく分ける。どの量も物理の量だけで、閾値で分岐しない（調べもの用。試合の計算には入らない）。
/// 向きの成分は向きの座標系（<see cref="Forward"/>・<see cref="Left"/>・上）で読む: モーメントの「前へ倒す」は左の軸まわり、「右へ倒す」は前の軸まわり。
/// </summary>
public sealed class BalanceFrame
{
    public required float Time { get; init; }
    public required float Dt { get; init; }
    public required float Mass { get; init; }
    public required Vector3 Com { get; init; }
    public required Vector3 ComVelocity { get; init; }

    /// <summary>重心の加速度 [m/s²]（体全体の運動量の差 / 質量 / 歩）。</summary>
    public required Vector3 ComAccel { get; init; }

    /// <summary>床の高さ（重心の真下の静的な面）。床が無ければ NaN。</summary>
    public required float Floor { get; init; }

    public required Vector3 Forward { get; init; }
    public required Vector3 Left { get; init; }
    public required Vector3 Gravity { get; init; }

    /// <summary>床（静的で上を向いた面）から受けた力の合計 [N]。</summary>
    public required Vector3 Ground { get; init; }

    /// <summary>床の力の作用点（圧力中心、床の上）。床に体重が乗っていなければ null。</summary>
    public required Vector3? Cop { get; init; }

    /// <summary>左右の足（かかと側・つま先）が床から受けた力 [N]（[0] = 本人の左）。</summary>
    public required Vector3[] FootForce { get; init; }

    /// <summary>左右の足の圧力中心（荷重が無ければ null）。</summary>
    public required Vector3?[] FootCop { get; init; }

    /// <summary>足以外（手・膝・尻・胴…）が床から受けた力 [N]。</summary>
    public required Vector3 OtherGround { get; init; }

    /// <summary>
    /// <see cref="OtherGround"/> の上向きの内訳 [N]: 床に触れた足以外の体の名前（世界の名前、例 <c>player.l_shin</c>）ごと。歩く・立つ体で大きければ、
    /// 足でなくその体が体重を床へ渡している（例: 脛の下の端が床に着いて、足首と足を通らずに立つ）。
    /// </summary>
    public required IReadOnlyDictionary<string, float> OtherGroundBy { get; init; }

    /// <summary>床から力を受けている点の凸包（XZ、反時計回り）。測った支えの多角形。</summary>
    public required IReadOnlyList<Vector2> Hull { get; init; }

    /// <summary>相手の体・相手の物から受けた力 [N]。</summary>
    public required Vector3 Opponent { get; init; }

    /// <summary>ロープ・柱・壁など、床でない静的な物から受けた力 [N]。</summary>
    public required Vector3 Walls { get; init; }

    /// <summary>そのほかの動く物（落ちた武器・切れた部位）から受けた力 [N]。</summary>
    public required Vector3 Objects { get; init; }

    /// <summary>外から足した力の出どころごとの合計（減衰を含む）。大きい順。</summary>
    public required IReadOnlyList<SourceWrench> Sources { get; init; }

    /// <summary>
    /// 相手の当たり・押しの代わりに外から足した力（物理の歩の後に足した力: <see cref="SourceKind.Disturbance"/>）[N] と、その重心まわりのモーメント。
    /// 体を立たせる近道ではなく、体の外から来た乱れ（相手の拳や押し）なので、<see cref="GhostForce"/> に入れず、要る床の力からは相手の力と同じく引く。
    /// </summary>
    public required Vector3 Disturbance { get; init; }
    public required Vector3 DisturbanceMoment { get; init; }

    /// <summary>減衰と乱れを除く、外から足した力の合計（体を立たせ・運び・回す近道。床を通らない力）[N]。</summary>
    public required Vector3 GhostForce { get; init; }

    /// <summary>減衰を除く、外から足した力の重心まわりのモーメント [N·m]。</summary>
    public required Vector3 GhostMoment { get; init; }

    /// <summary>減衰の力と重心まわりのモーメント。</summary>
    public required Vector3 DampingForce { get; init; }
    public required Vector3 DampingMoment { get; init; }

    /// <summary>重心まわりの角運動量の変化 [N·m]。</summary>
    public required Vector3 SpinRate { get; init; }

    /// <summary>帳簿の閉じ: 運動量の変化 − 数えた力の合計 [N]（0 に近いほど、全部の力を数えている）。</summary>
    public required Vector3 ResidualForce { get; init; }

    /// <summary>重心まわりの、角運動量の変化 − 数えたモーメントの合計 [N·m]。</summary>
    public required Vector3 ResidualMoment { get; init; }

    /// <summary>
    /// 外から足す力が無いとして、今の重心の動き（加速度と回り）を床だけで出すのに要る床の力 [N]。
    /// = 質量 × 加速度 − 重力 − 相手・壁・物の力。上向きが負なら、床を引っ張らないと出せない動き。
    /// </summary>
    public required Vector3 NeededGround { get; init; }

    /// <summary>
    /// その床の力を、重心まわりの回りも合わせて出すのに要る作用点（床の上）。足の凸包の外なら、足だけでは出せない動き
    /// （傾き・加速が足に合っていない）。要る上向きの力が無ければ null。
    /// </summary>
    public required Vector3? NeededPoint { get; init; }

    /// <summary>要る作用点の、支えの凸包からはみ出した距離 [m]（中なら負: 縁までの余裕）。凸包が無いか要る点が無ければ NaN。</summary>
    public required float NeededOutside { get; init; }

    /// <summary>要る床の力の、水平 / 上向き（足が滑らずに出すのに要る摩擦係数）。</summary>
    public required float NeededFriction { get; init; }

    /// <summary>重心から床の力と平行に引いた線が床と交わる点（CMP）。圧力中心とずれると、床の力が重心まわりに体を回す。</summary>
    public required Vector3? Cmp { get; init; }

    /// <summary>捕捉点 ξ = 重心 + 速さ / ω（ω = √(g / 重心の高さ)、床の上）。</summary>
    public required Vector3? CapturePoint { get; init; }

    /// <summary>捕捉点の、支えの凸包からはみ出した距離 [m]（中なら負）。</summary>
    public required float CaptureOutside { get; init; }

    /// <summary>左右の脚の関節（足首・膝・股）が足の側へ伝えた力とモーメント（[0] = 本人の左）。四足の体・脚を失った体は空。</summary>
    public required IReadOnlyList<JointLoad>[] Legs { get; init; }

    /// <summary>脚（股の関節）から上体へ伝わった力 [N]（上体 = 脚の 4 つの部位を除いた全部。外から足した力は含めない）。</summary>
    public required Vector3 LegsToTrunk { get; init; }

    /// <summary>上体に直接足した外からの力 [N]（減衰を除く）。</summary>
    public required Vector3 GhostOnTrunk { get; init; }

    /// <summary>上体の質量 [kg]。</summary>
    public required float TrunkMass { get; init; }

    /// <summary>絵のための点（頭・胸・骨盤・肩・手・股・膝・足首・かかと・つま先、名前つき）。</summary>
    public required IReadOnlyDictionary<string, Vector3> Points { get; init; }

    /// <summary>
    /// 体の当たり形（箱の角）の、床の面より下へ潜った一番深い量 [m]（潜っていなければ 0。床が無ければ NaN）。
    /// 足の箱が床に沈むと、床の力が体重より大きく、壁・物の力が負になって合計だけ 1 W に見える。その手がかり。
    /// </summary>
    public required float MaxPenetration { get; init; }

    /// <summary>一番深く潜った部位の名前（世界の名前。潜っていなければ null）。</summary>
    public required string? MaxPenetrationBody { get; init; }

    /// <summary>
    /// 床と壁・物が打ち消し合っている: 壁・物から受けた上向きの力が負（下へ引く）で、床は体重より多く支えている。
    /// 足が床にめり込んで壁（ロープ・柱）や物に引かれる、帳簿の合計だけが正しく見える歪み。
    /// </summary>
    public required bool FloorWallCancel { get; init; }

    /// <summary>重心の床からの高さ [m]。</summary>
    public float Height => float.IsFinite(Floor) ? Com.Y - Floor : float.NaN;

    /// <summary>体重 [N]。</summary>
    public float Weight => Mass * -Gravity.Y;

    /// <summary>ベクトルを向きの座標系（前・左・上）で読む。</summary>
    public Vector3 Local(Vector3 world) => new(Vector3.Dot(world, Forward), Vector3.Dot(world, Left), world.Y);

    /// <summary>モーメントを（前へ倒す・右へ倒す・左へ回る）で読む（左の軸・前の軸・上の軸まわり）。</summary>
    public Vector3 Tip(Vector3 moment) => new(Vector3.Dot(moment, Left), Vector3.Dot(moment, Forward), moment.Y);
}

/// <summary>
/// 釣り合いの帳簿（docs/BALANCE_LEDGER.md）: 1 人のファイターを物理の 1 歩ごとに見て、体全体の運動量と重心まわりの角運動量の変化を、
/// 重力・床（足ごと）・相手・壁・外から足した力（出どころの名前つき）・減衰に分ける（<see cref="BalanceFrame"/>）。
/// 床の力は接触の拘束が実際に出した力積（<see cref="PhysicsWorld.ContactForcesOn"/>）、外から足した力は世界の記録（<see cref="ImpulseLog"/>）で、
/// 推定ではない。残り（<see cref="BalanceFrame.ResidualForce"/>）が 0 に近いことが、数え漏れが無いことの確かめになる。
/// <para>使い方: 試合を作ったら <c>new BalanceLedger(game, g =&gt; g.Player)</c>、<c>game.Step</c> の後ごとに <see cref="Record"/>。
/// 記録を付けても試合の結果は変わらない（読むだけ）。呼び出し元の名前を取るので、歩ごとに数ミリ秒遅くなる（調べもの用）。</para>
/// </summary>
public sealed class BalanceLedger : IDisposable
{
    /// <summary>力を足す道具の中継ぎ（呼び出し元の名前を探すとき飛ばす）。</summary>
    public static readonly string[] Helpers = ["BodyImpulse", "BodyTorque", "ApplySharedImpulse", "ApplyLocomotion", "Push"];

    /// <summary>
    /// 打ち消し合いの印（<see cref="BalanceFrame.FloorWallCancel"/>）の許し幅（体重に対する割合）。2%: 帳簿の閉じの許し（0.02、BalanceLedgerTests）と同じ桁で、
    /// それより小さい差は数値の揺らぎとして印を付けない。
    /// </summary>
    public const float CancelTolerance = 0.02f;

    private readonly BoxingGame _game;
    private readonly Func<BoxingGame, Fighter> _subject;
    private readonly ImpulseLog _log = new(captureSources: true, Helpers);
    private PhysicsWorld? _world;
    private Fighter? _fighter;
    private Snapshot? _last;

    public BalanceLedger(BoxingGame game, Func<BoxingGame, Fighter> subject)
    {
        _game = game ?? throw new ArgumentNullException(nameof(game));
        _subject = subject ?? throw new ArgumentNullException(nameof(subject));
        Attach();
    }

    /// <summary>世界から記録を外す（外さないと、記録が溜まり続け、力を足すたびに呼び出し元を探す）。</summary>
    public void Dispose()
    {
        if (_world is not null && ReferenceEquals(_world.ImpulseLog, _log))
        {
            _world.ImpulseLog = null;
        }

        _log.Clear();
        _world = null;
    }

    /// <summary>
    /// <c>game.Step</c> の後に呼ぶ。前の歩との差から帳簿を作る。null の歩: 最初の歩・世界が作り直された歩・体の部位が変わった歩、
    /// それと物理の歩がちょうど 1 つ進まなかった歩（<c>BoxingGame.Step</c> は dt を 240 Hz の歩に分けるので、1/240 s より長い dt で呼ぶと
    /// 接触の力は最後の歩の分しか読めない）。歩の長さ <paramref name="dt"/> は物理の 1 歩（1/240 s）。
    /// </summary>
    public BalanceFrame? Record(float time, float dt)
    {
        ObjectDisposedException.ThrowIf(_world is null, this);
        if (!ReferenceEquals(_game.World, _world) || !ReferenceEquals(_subject(_game), _fighter))
        {
            Attach();
            return null;
        }

        var now = Take();
        var last = _last;
        _last = now;
        BalanceFrame? frame = null;
        if (last is not null && now.Step == last.Step + 1 && last.Bodies.Keys.ToHashSet().SetEquals(now.Bodies.Keys))
        {
            frame = Build(last, now, time, dt);
        }

        _log.Clear();
        return frame;
    }

    private void Attach()
    {
        if (_world is not null && ReferenceEquals(_world.ImpulseLog, _log))
        {
            _world.ImpulseLog = null;
        }

        _world = _game.World;
        _fighter = _subject(_game);
        _world.ImpulseLog = _log;
        _log.Clear();
        _last = Take();
    }

    private HashSet<int> _watched = [];

    /// <summary>
    /// この体の部位（外れた部位を除く）と、はめた・持った物（グローブ・武器）、それらに関節でつながった物（割れたグローブのかけら・握った物）。
    /// 関節でつながった物を外に置くと、関節の力が数えられない外の力になって帳簿が閉じない。相手の体・相手の物は入れない（掴み合いの関節の力は帳簿の残りに出る）。
    /// </summary>
    private HashSet<int> BodySet()
    {
        var me = _fighter!;
        var set = me.AllParts.Where(me.Owns).ToHashSet();
        foreach (var hand in new[] { Hand.Left, Hand.Right })
        {
            if (_game.GloveOf(me, hand) is { } glove && _world!.GetMass(glove.Body.BodyId) > 0f)
            {
                set.Add(glove.Body.BodyId);
            }
        }

        if (_game.WeaponOf(me) is { } weapon && _world!.GetMass(weapon.Body.BodyId) > 0f)
        {
            set.Add(weapon.Body.BodyId);
        }

        var joints = _world!.JointStates().Where(j => !j.Broken).ToList();
        var grew = true;
        while (grew)
        {
            grew = false;
            foreach (var j in joints)
            {
                var other = set.Contains(j.BodyA) && !set.Contains(j.BodyB) ? j.BodyB : set.Contains(j.BodyB) && !set.Contains(j.BodyA) ? j.BodyA : -1;
                if (other >= 0 && _world.GetMass(other) > 0f && !BelongsToAnotherFighter(other))
                {
                    set.Add(other);
                    grew = true;
                }
            }
        }

        return set;
    }

    private sealed record BodySample(float Mass, Vector3 Position, Vector3 Velocity, Vector3 Spin);

    private sealed record Snapshot(Dictionary<int, BodySample> Bodies, int Step);

    private Snapshot Take()
    {
        var world = _world!;
        var bodies = new Dictionary<int, BodySample>();
        foreach (var id in BodySet())
        {
            var s = world.GetState(id);
            bodies[id] = new BodySample(world.GetMass(id), s.Position, s.LinearVelocity, world.GetAngularMomentum(id));
        }

        // 系の外の体（相手・破片）へ足す力は数えないので、呼び出し元も探さない（スタックを辿るのは重い）。
        _watched = [.. bodies.Keys];
        _log.BodyFilter = _watched.Contains;
        return new Snapshot(bodies, world.StepCount);
    }

    private readonly record struct Push(int Body, int Other, Vector3 Point, Vector3 Force, Vector3 Twist, Kind Kind);

    private enum Kind
    {
        Ground,
        Wall,
        Opponent,
        Object,
        Self,
    }

    private BalanceFrame Build(Snapshot last, Snapshot now, float time, float dt)
    {
        var world = _world!;
        var me = _fighter!;
        var set = now.Bodies;
        var g = world.Gravity;
        var mass = set.Values.Sum(b => b.Mass);
        var com = set.Values.Aggregate(Vector3.Zero, (s, b) => s + (b.Position * b.Mass)) / mass;
        var momentum = set.Values.Aggregate(Vector3.Zero, (s, b) => s + (b.Velocity * b.Mass));
        // 削れて軽くなった部位は、離れた分が自分の運動量を持って行く: 速さの差に今の質量を掛ける（質量の差 × 速さを力と数えない）。
        var lastMomentum = set.Keys.Aggregate(Vector3.Zero, (s, id) => s + (last.Bodies[id].Velocity * set[id].Mass));
        var lastCom = set.Keys.Aggregate(Vector3.Zero, (s, id) => s + (last.Bodies[id].Position * last.Bodies[id].Mass)) / set.Keys.Sum(id => last.Bodies[id].Mass);
        var accel = (momentum - lastMomentum) / (mass * dt);
        var spinRate = (Spin(now, com) - Spin(last, lastCom)) / dt;
        var floorHit = world.Raycast(com, -Vector3.UnitY, 10f, includeStatics: true, includeKinematics: false, includeDynamics: false);
        var floor = floorHit is { } hit ? hit.Point.Y : float.NaN;
        var forward = me.Frame.Forward;
        var left = Vector3.Cross(Vector3.UnitY, forward);

        // 接触: この体の部位が受けた力（相手側が自分の体なら Self）。
        var pushes = new List<Push>();
        foreach (var c in world.ContactForcesOn(set.Keys))
        {
            var mineA = set.ContainsKey(c.A);
            var mineB = c.B >= 0 && set.ContainsKey(c.B);
            if (mineA)
            {
                pushes.Add(new Push(c.A, c.B, c.Point, c.Impulse / dt, c.Twist / dt, KindOf(c.B, mineB, c.Normal)));
            }

            if (mineB)
            {
                pushes.Add(new Push(c.B, c.A, c.Point, -c.Impulse / dt, -c.Twist / dt, KindOf(c.A, mineA, -c.Normal)));
            }
        }

        // 外から足した力: 出どころごとに体全体の力と重心まわりのモーメント。
        // 試合の 1 歩（BoxingGame.Step）は、体の制御 → 物理の歩 → 当たりの処理 の順。物理の歩の後に足した力（記録の歩の番号が今の番号）は当たりの代わり。
        var sources = new Dictionary<(string Source, SourceKind Kind), (Vector3 F, Vector3 M, float Gross)>();
        var applied = new List<(int Body, Vector3 F, Vector3 Angular, bool Ghost)>();
        foreach (var e in _log.Entries)
        {
            if (!set.TryGetValue(e.Body, out var b))
            {
                continue;
            }

            var f = e.Linear / dt;
            var m = (Vector3.Cross(b.Position - com, e.Linear) + e.Angular) / dt;
            var kind = e.Source == ImpulseLog.DampingSource ? SourceKind.Damping : e.Step >= world.StepCount ? SourceKind.Disturbance : SourceKind.Shortcut;
            sources.TryGetValue((e.Source, kind), out var acc);
            sources[(e.Source, kind)] = (acc.F + f, acc.M + m, acc.Gross + f.Length());
            applied.Add((e.Body, f, e.Angular / dt, kind == SourceKind.Shortcut));
        }

        var external = pushes.Where(p => p.Kind != Kind.Self).ToList();
        Vector3 Sum(Kind kind) => external.Where(p => p.Kind == kind).Aggregate(Vector3.Zero, (s, p) => s + p.Force);
        Vector3 MomentOf(IEnumerable<Push> ps, Vector3 about) => ps.Aggregate(Vector3.Zero, (s, p) => s + Vector3.Cross(p.Point - about, p.Force) + p.Twist);

        var gravity = mass * g;
        var ground = Sum(Kind.Ground);
        var groundPushes = external.Where(p => p.Kind == Kind.Ground).ToList();
        var nonGround = external.Where(p => p.Kind != Kind.Ground).ToList();
        (Vector3 F, Vector3 M) Total(SourceKind kind) => sources.Where(s => s.Key.Kind == kind).Aggregate((F: Vector3.Zero, M: Vector3.Zero), (s, kv) => (s.F + kv.Value.F, s.M + kv.Value.M));
        var ghost = Total(SourceKind.Shortcut);
        var disturbance = Total(SourceKind.Disturbance);
        var damping = Total(SourceKind.Damping);
        var contactsMoment = MomentOf(external, com);
        var residualForce = (mass * accel) - (gravity + external.Aggregate(Vector3.Zero, (s, p) => s + p.Force) + ghost.F + disturbance.F + damping.F);
        var residualMoment = spinRate - (contactsMoment + ghost.M + disturbance.M + damping.M);

        // 床だけで今の動きを出すなら要る力と作用点（重力は重心に掛かるので重心まわりのモーメントを持たない）。
        var needed = (mass * accel) - gravity - nonGround.Aggregate(Vector3.Zero, (s, p) => s + p.Force) - disturbance.F;
        var neededMoment = spinRate - MomentOf(nonGround, com) - disturbance.M;
        var hull = Hull(groundPushes);
        var neededPoint = PointOnFloor(com, floor, needed, neededMoment);
        var cop = PressureCentre(groundPushes, floor);
        var cmp = float.IsFinite(floor) && ground.Y > 1e-3f ? new Vector3(com.X - ((com.Y - floor) * ground.X / ground.Y), floor, com.Z - ((com.Y - floor) * ground.Z / ground.Y)) : (Vector3?)null;
        var height = com.Y - floor;
        Vector3? capture = null;
        if (float.IsFinite(floor) && height > 0.05f)
        {
            var omega = MathF.Sqrt(-g.Y / height);
            capture = new Vector3(com.X + (momentum.X / mass / omega), floor, com.Z + (momentum.Z / mass / omega));
        }

        // 沈み込み: 体の各部位の当たり形の角のうち、床の面より下へ一番深い点（床は重心の真下の静的な面なので、斜面では目安）。
        var depth = float.IsFinite(floor) ? 0f : float.NaN;
        string? depthBody = null;
        if (float.IsFinite(floor))
        {
            foreach (var id in set.Keys)
            {
                var d = floor - world.LowestPoint(id);
                if (d > depth)
                {
                    depth = d;
                    depthBody = world.TryGetName(id) ?? $"body#{id.ToString(CultureInfo.InvariantCulture)}";
                }
            }
        }

        var weight = mass * -g.Y;
        var pull = Sum(Kind.Wall).Y + Sum(Kind.Object).Y;
        var cancel = pull < -CancelTolerance * weight && ground.Y > weight * (1f + CancelTolerance);

        var feet = new HashSet<int>();
        for (var i = 0; i < 2; i++) // 下の footForce と同じ足（足以外の内訳が OtherGround と合う）
        {
            feet.Add(me.HeelId(i));
            feet.Add(me.ToeId(i));
        }

        var footForce = new Vector3[2];
        var footCop = new Vector3?[2];
        var legs = new IReadOnlyList<JointLoad>[2];
        var legBodies = new HashSet<int>();
        var hasLegs = me.RearLegCount == 0;
        for (var i = 0; i < 2; i++)
        {
            var hand = (Hand)i;
            int[] foot = [me.HeelId(i), me.ToeId(i)];
            var onFoot = groundPushes.Where(p => foot.Contains(p.Body)).ToList();
            footForce[i] = onFoot.Aggregate(Vector3.Zero, (s, p) => s + p.Force);
            footCop[i] = PressureCentre(onFoot, floor);
            int[] shin = [me.ShinBody(hand)];
            int[] thigh = [me.ThighBody(hand)];
            var legOk = hasLegs && foot.Concat(shin).Concat(thigh).All(set.ContainsKey);
            legs[i] = legOk
                ?
                [
                    Transmitted("ankle", me.AnklePosition(hand), [.. foot], last, now, pushes, applied, g, dt),
                    Transmitted("knee", me.KneePosition(hand), [.. foot, .. shin], last, now, pushes, applied, g, dt),
                    Transmitted("hip", me.HipPosition(hand), [.. foot, .. shin, .. thigh], last, now, pushes, applied, g, dt),
                ]
                : [];
            if (legOk)
            {
                legBodies.UnionWith(foot.Concat(shin).Concat(thigh));
            }
        }

        // 上体（脚を除く全部）: 脚から伝わった力 = 上体の運動量の変化 − 重力 − 接触 − 外から足した力。
        var trunk = set.Keys.Where(id => !legBodies.Contains(id)).ToHashSet();
        var trunkMass = trunk.Sum(id => set[id].Mass);
        var trunkRate = trunk.Aggregate(Vector3.Zero, (s, id) => s + ((set[id].Velocity - last.Bodies[id].Velocity) * set[id].Mass)) / dt;
        var trunkContacts = pushes.Where(p => trunk.Contains(p.Body) && !trunk.Contains(p.Other)).Aggregate(Vector3.Zero, (s, p) => s + p.Force);
        var trunkApplied = applied.Where(a => trunk.Contains(a.Body)).Aggregate(Vector3.Zero, (s, a) => s + a.F);
        var trunkGhost = applied.Where(a => trunk.Contains(a.Body) && a.Ghost).Aggregate(Vector3.Zero, (s, a) => s + a.F);
        var legsToTrunk = legBodies.Count == 0 ? Vector3.Zero : trunkRate - (trunkMass * g) - trunkContacts - trunkApplied;

        return new BalanceFrame
        {
            Time = time,
            Dt = dt,
            Mass = mass,
            Com = com,
            ComVelocity = momentum / mass,
            ComAccel = accel,
            Floor = floor,
            MaxPenetration = depth,
            MaxPenetrationBody = depthBody,
            FloorWallCancel = cancel,
            Forward = forward,
            Left = left,
            Gravity = g,
            Ground = ground,
            Cop = cop,
            FootForce = footForce,
            FootCop = footCop,
            OtherGround = ground - footForce[0] - footForce[1],
            OtherGroundBy = groundPushes.Where(p => !feet.Contains(p.Body))
                .GroupBy(p => world.TryGetName(p.Body) ?? $"body#{p.Body.ToString(CultureInfo.InvariantCulture)}")
                .ToDictionary(g => g.Key, g => g.Sum(p => p.Force.Y)),
            Hull = hull,
            Opponent = Sum(Kind.Opponent),
            Walls = Sum(Kind.Wall),
            Objects = Sum(Kind.Object),
            Sources = [.. sources.Select(kv => new SourceWrench(kv.Key.Source, kv.Key.Kind, kv.Value.F, kv.Value.M, kv.Value.Gross))
                .OrderByDescending(s => s.Force.Length() + (s.Moment.Length() / (float.IsFinite(height) ? MathF.Max(0.1f, height) : 1f)) + (0.01f * s.Gross))],
            Disturbance = disturbance.F,
            DisturbanceMoment = disturbance.M,
            GhostForce = ghost.F,
            GhostMoment = ghost.M,
            DampingForce = damping.F,
            DampingMoment = damping.M,
            SpinRate = spinRate,
            ResidualForce = residualForce,
            ResidualMoment = residualMoment,
            NeededGround = needed,
            NeededPoint = neededPoint,
            NeededOutside = neededPoint is { } np && hull.Count > 0 ? SignedDistance(hull, new Vector2(np.X, np.Z)) : float.NaN,
            NeededFriction = needed.Y > 1e-3f ? new Vector2(needed.X, needed.Z).Length() / needed.Y : float.NaN,
            Cmp = cmp,
            CapturePoint = capture,
            CaptureOutside = capture is { } xi && hull.Count > 0 ? SignedDistance(hull, new Vector2(xi.X, xi.Z)) : float.NaN,
            Legs = legs,
            LegsToTrunk = legsToTrunk,
            GhostOnTrunk = trunkGhost,
            TrunkMass = trunkMass,
            Points = PointsOf(me),
        };

        Kind KindOf(int other, bool mine, Vector3 normalTowardMe)
        {
            if (mine)
            {
                return Kind.Self;
            }

            if (other < 0)
            {
                return normalTowardMe.Y > 0.5f ? Kind.Ground : Kind.Wall;
            }

            return BelongsToAnotherFighter(other) ? Kind.Opponent : Kind.Object;
        }
    }

    private bool BelongsToAnotherFighter(int body) =>
        (!ReferenceEquals(_game.Player, _fighter) && _game.Player.Owns(body)) || (!ReferenceEquals(_game.Cpu, _fighter) && _game.Cpu.Owns(body)) || IsOpponentItem(body);

    private bool IsOpponentItem(int body)
    {
        foreach (var other in new[] { _game.Player, _game.Cpu })
        {
            if (ReferenceEquals(other, _fighter))
            {
                continue;
            }

            if (_game.WeaponOf(other)?.Body.BodyId == body || _game.GloveOf(other, Hand.Left)?.Body.BodyId == body || _game.GloveOf(other, Hand.Right)?.Body.BodyId == body)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>重心まわりの角運動量 Σ (r − c) × m v + I ω。</summary>
    private static Vector3 Spin(Snapshot s, Vector3 about) =>
        s.Bodies.Values.Aggregate(Vector3.Zero, (sum, b) => sum + Vector3.Cross(b.Position - about, b.Velocity * b.Mass) + b.Spin);

    /// <summary>
    /// 部位の集まり <paramref name="distal"/>（関節より足の側）へ、関節 <paramref name="center"/> が伝えた力とモーメント（逆動力学）:
    /// 集まりの運動量・角運動量の変化から、重力と、集まりの外との接触を引いた残り。
    /// </summary>
    private static JointLoad Transmitted(string joint, Vector3 center, int[] distal, Snapshot last, Snapshot now, List<Push> pushes,
        List<(int Body, Vector3 F, Vector3 Angular, bool Ghost)> applied, Vector3 g, float dt)
    {
        var force = Vector3.Zero;
        var moment = Vector3.Zero;
        foreach (var id in distal)
        {
            var b = now.Bodies[id];
            var a = (b.Velocity - last.Bodies[id].Velocity) / dt;
            var r = b.Position - center;
            force += (b.Mass * a) - (b.Mass * g);
            moment += Vector3.Cross(r, (b.Mass * a) - (b.Mass * g)) + ((b.Spin - last.Bodies[id].Spin) / dt);
        }

        foreach (var p in pushes)
        {
            if (distal.Contains(p.Body) && !distal.Contains(p.Other))
            {
                force -= p.Force;
                moment -= Vector3.Cross(p.Point - center, p.Force) + p.Twist;
            }
        }

        var appliedForce = Vector3.Zero;
        var appliedMoment = Vector3.Zero;
        foreach (var a in applied)
        {
            if (distal.Contains(a.Body))
            {
                appliedForce += a.F;
                appliedMoment += Vector3.Cross(now.Bodies[a.Body].Position - center, a.F) + a.Angular;
            }
        }

        return new JointLoad(joint, center, force - appliedForce, moment - appliedMoment, appliedForce, appliedMoment);
    }

    /// <summary>床の上の点 p のうち、力 F を p に掛けると重心まわりに <paramref name="moment"/>（水平の成分）が出る点。上向きの力が無ければ null。</summary>
    private static Vector3? PointOnFloor(Vector3 com, float floor, Vector3 force, Vector3 moment)
    {
        if (!float.IsFinite(floor) || force.Y <= 1e-3f)
        {
            return null;
        }

        // (p − c) × F = M、p.y = floor: d = p − c、d.y = −h。M.x = d.y F.z − d.z F.y、M.z = d.x F.y − d.y F.x。
        var dy = floor - com.Y;
        var dz = ((dy * force.Z) - moment.X) / force.Y;
        var dx = (moment.Z + (dy * force.X)) / force.Y;
        return new Vector3(com.X + dx, floor, com.Z + dz);
    }

    private static Vector3? PressureCentre(List<Push> pushes, float floor)
    {
        var load = pushes.Sum(p => MathF.Max(0f, p.Force.Y));
        if (load <= 1e-3f)
        {
            return null;
        }

        var c = pushes.Aggregate(Vector3.Zero, (s, p) => s + (p.Point * MathF.Max(0f, p.Force.Y))) / load;
        return float.IsFinite(floor) ? c with { Y = floor } : c;
    }

    private static IReadOnlyList<Vector2> Hull(List<Push> ground)
    {
        var polygon = new SupportPolygon();
        foreach (var p in ground.Where(p => p.Force.Y > 1e-3f))
        {
            polygon.Add(new Vector2(p.Point.X, p.Point.Z));
        }

        polygon.Build();
        return [.. polygon.Hull];
    }

    /// <summary>凸包の外へ出た距離（中なら負）。点・線分だけの凸包は、その点・線分からの距離（中は無い）。</summary>
    public static float SignedDistance(IReadOnlyList<Vector2> hull, Vector2 p)
    {
        var polygon = new SupportPolygon();
        foreach (var v in hull)
        {
            polygon.Add(v);
        }

        polygon.Build();
        return polygon.SignedDistance(p);
    }

    private Dictionary<string, Vector3> PointsOf(Fighter me)
    {
        var points = new Dictionary<string, Vector3>
        {
            ["head"] = me.HeadPosition,
            ["chest"] = me.ChestPosition,
            ["pelvis"] = me.PelvisPosition,
            ["shoulderL"] = me.ShoulderPosition(Hand.Left),
            ["shoulderR"] = me.ShoulderPosition(Hand.Right),
            ["handL"] = me.GloveCenter(Hand.Left),
            ["handR"] = me.GloveCenter(Hand.Right),
        };
        if (me.RearLegCount == 0)
        {
            foreach (var hand in new[] { Hand.Left, Hand.Right })
            {
                var s = hand == Hand.Left ? "L" : "R";
                points["hip" + s] = me.HipPosition(hand);
                points["knee" + s] = me.KneePosition(hand);
                points["ankle" + s] = me.AnklePosition(hand);
                points["heel" + s] = me.HeelPosition(hand);
                points["toe" + s] = _world!.GetState(me.ToeId((int)hand)).Position;
            }
        }

        return points;
    }
}
