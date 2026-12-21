using System.Runtime.InteropServices;
using System.Text;

namespace MiniRing.Brains;

/// <summary>
/// ファイターの脳（Luau のスクリプト）。ネイティブの luaubrain（native/luaubrain）を呼ぶ。スクリプトは <c>return function(sense) ... end</c> を返し、
/// 判断のたびに sense（名前つきの数の表）を受けて、<c>rules(sense)</c>（教科書と教育のボットに任せる）か数の配列を返す。
/// 時計・乱数・入出力は渡さず、1 回の判断に命令の予算を掛ける（試合の決定性 §1.6 と、配布されたスクリプトの砂場）。
/// </summary>
public sealed class LuauBrain : IDisposable
{
    private const string Lib = "luaubrain";
    private const int ErrorSize = 512;

    /// <summary>判断の結果の種類。</summary>
    public enum Outcome
    {
        /// <summary>教科書と教育のボットの行動を使う（スクリプトが rules() を返した）。</summary>
        Rules = 1,

        /// <summary>生の層: スクリプトが数の配列を返した（<see cref="Output"/>、<see cref="BrainControl.RawFields"/> の並び）。</summary>
        Values = 2,

        /// <summary>次の技をこれに（<see cref="Technique"/>）: strike(name)。</summary>
        Strike = 3,

        /// <summary>新しく打たず、構えて守る: hold()。</summary>
        Hold = 4,

        /// <summary>新しく打たず、足だけ脳が決める: move(forward, right)（<see cref="Output"/> の 2 つの数、相手へ向かう前と右 −1〜1）。</summary>
        Move = 5,
    }

    private nint _handle;
    private readonly double[] _values;
    private readonly double[] _out = new double[64];
    private readonly byte[] _error = new byte[ErrorSize];
    private readonly byte[] _name = new byte[128];

    /// <summary>sense の欄の名前（並びは <see cref="Decide"/> に渡す値と同じ）。</summary>
    public IReadOnlyList<string> Fields { get; }

    /// <summary>直前に <see cref="Outcome.Values"/> で返った数。</summary>
    public ReadOnlySpan<double> Output => _out.AsSpan(0, _outCount);

    private int _outCount;

    /// <summary>判断の拍子 [s]: スクリプトが <c>{ decide = ..., interval = 0.15 }</c> を返したとき。0 = 毎フレーム。</summary>
    public double Interval => _handle == 0 ? 0 : brain_interval(_handle);

    /// <summary>直前に <see cref="Outcome.Strike"/> で返った技の名前。</summary>
    public string Technique { get; private set; } = "";

    /// <summary>直前の行動に添えた見込みの守り（<c>guess(action, on)</c>）: true = 使う、false = 使わない、null = 添えていない（教育の値のまま）。</summary>
    public bool? Guess { get; private set; }

    /// <summary>
    /// スクリプトを読んで脳を作る。読めなければ理由つきで <see cref="InvalidDataException"/>。
    /// <paramref name="techniques"/> はスクリプトの全局 <c>techniques</c>（使える技の名前）、<paramref name="seed"/> は <c>rand()</c> の種。
    /// </summary>
    public LuauBrain(string source, IReadOnlyList<string> fields, IReadOnlyList<string>? techniques = null, ulong seed = 1, long budget = 200_000,
        IReadOnlyDictionary<string, double>? parameters = null, IReadOnlyDictionary<string, float>? ranges = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        Fields = fields;
        _values = new double[fields.Count];
        var bytes = Encoding.UTF8.GetBytes(source);
        var p = parameters?.OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList() ?? [];
        var r = ranges?.OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList() ?? [];
        _handle = brain_new(bytes, bytes.Length, Zero(string.Join('\n', fields)), Zero(string.Join('\n', techniques ?? [])), seed, budget,
            Zero(string.Join('\n', p.Select(kv => kv.Key))), [.. p.Select(kv => kv.Value)], p.Count,
            Zero(string.Join('\n', r.Select(kv => kv.Key))), [.. r.Select(kv => (double)kv.Value)], r.Count, _error, ErrorSize);
        if (_handle == 0)
        {
            throw new InvalidDataException("脳のスクリプトを読めない: " + ErrorText());
        }
    }

    /// <summary>1 回の判断。values は <see cref="Fields"/> の並び。</summary>
    public Outcome Decide(ReadOnlySpan<double> values)
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);
        values.CopyTo(_values);
        var r = brain_decide(_handle, _values, _out, _out.Length, out _outCount, _name, _name.Length, out var guess, _error, ErrorSize);
        if (r < 0)
        {
            throw new InvalidOperationException("脳のスクリプトが止まった: " + ErrorText());
        }

        var outcome = (Outcome)r;
        Technique = outcome == Outcome.Strike ? Text(_name) : "";
        Guess = guess < 0 ? null : guess > 0;
        return outcome;
    }

    private string ErrorText() => Text(_error);

    private static string Text(byte[] bytes)
    {
        var n = Array.IndexOf(bytes, (byte)0);
        return Encoding.UTF8.GetString(bytes, 0, n < 0 ? bytes.Length : n);
    }

    private static byte[] Zero(string text) => Encoding.UTF8.GetBytes(text + '\0');

    ~LuauBrain() => Free();

    public void Dispose()
    {
        Free();
        GC.SuppressFinalize(this);
    }

    private void Free()
    {
        if (_handle != 0)
        {
            brain_free(_handle);
            _handle = 0;
        }
    }

    // DllImport（LibraryImport は unsafe のコンパイルを要るので、本体のプロジェクトを unsafe にしないためにこちら）。引数は blittable な配列と数だけ。
    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern nint brain_new(byte[] source, int length, byte[] fields, byte[] techniques, ulong seed, long budget,
        byte[] paramNames, double[] paramValues, int paramCount, byte[] rangeNames, double[] rangeValues, int rangeCount, byte[] error, int errorSize);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int brain_decide(nint handle, double[] values, double[] output, int outSize, out int count, byte[] name, int nameSize, out int guess, byte[] error, int errorSize);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern void brain_free(nint handle);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern double brain_interval(nint handle);
}

/// <summary>
/// 脳が技の層で指図できるボット（教科書と教育の実行部）。<see cref="BrainControl"/> が、脳の strike・hold をここへ渡す。
/// </summary>
public interface ITechniqueControl
{
    /// <summary>使える技の名前（スクリプトの全局 <c>techniques</c>）。</summary>
    public IReadOnlyList<string> TechniqueNames { get; }

    /// <summary>次の技をこれにする（間合いへの歩き・踏み込み・型はボットのまま）。知らない名前なら false。</summary>
    public bool Request(string technique);

    /// <summary>このフレームは新しく打たない（打っている技・守りはそのまま）。</summary>
    public void HoldThisFrame();

    /// <summary>今、技を出している（打っている・連打の途中）。脳の move はこの間は足を上書きしない（技の足を壊さない）。</summary>
    public bool Busy { get; }

    /// <summary>技の間合い [m]（胸と胸の距離。分かる技だけ）。スクリプトの全局 <c>ranges</c>。</summary>
    public IReadOnlyDictionary<string, float> TechniqueRanges { get; }
}

/// <summary>
/// 脳が見込みの守りを決められるボット（武器の守りを持つ剣士）。見込みの読みを sense の <c>guessTime</c>・<c>escapeTime</c> として渡し、
/// 脳が <c>guess(action, on)</c> で決めた値をフレームごとに受ける（docs/WEAPON_DEFENSE.md §20.6）。
/// </summary>
public interface IGuessControl
{
    /// <summary>見込みの読み: 今から振られたらいちばん早く着く時間と、その線の届く範囲の外へ出る時間。</summary>
    public Bots.GuessReading ReadGuess(in FighterSense sense);

    /// <summary>このフレームの見込みの守りを脳の決めにする（<paramref name="use"/>: true = 使う、false = 使わない）。</summary>
    public void GuessThisFrame(bool use);
}

/// <summary>
/// 脳で包んだ操作元（docs/plans/LUAU_BRAIN_PLAN.md）: 毎回 sense を数にして脳へ渡し、返った行動を実行部へ渡す。
/// rules → 中の操作元（教科書と教育のボット）のまま、strike / hold → 実行部（<see cref="ITechniqueControl"/>）へ指図してから中の操作元、
/// 数の配列 → 生の層（<see cref="RawFields"/> の並びの <see cref="FighterCommand"/>。中の操作元は呼ばない）。
/// </summary>
public sealed class BrainControl(IFighterControl inner, LuauBrain brain) : IFighterControl
{
    /// <summary>
    /// sense の欄（感覚を通った値だけ。真の値を読まない）。距離 [m]・速さ [m/s]、ほかは 0〜1 か点。
    /// 相手の刃は先の位置と速さから: <c>bladeDistance</c> = 刃の先から自分の胸まで、<c>bladeApproach</c> = 刃の先がこちらへ向かう速さ（離れるなら負）。
    /// </summary>
    public static readonly string[] SenseFields =
    [
        "distance", "closing", "armReach", "opponentArmReach", "stamina", "faintness", "injury",
        "opponentInjury", "opponentWinded", "opponentDowned", "downed", "roundProgress", "damageLead", "time",
        "weaponReach", "weaponLost", "opponentArmed", "bladeDistance", "bladeSpeed", "bladeApproach",
        "opponentSpeed", "edge", "opponentEdge", "busy", "guessTime", "escapeTime",
    ];

    /// <summary>
    /// 生の層の数の並び。移動と顔の向きは相手へ向かう向き（前）と右の座標 [−1..1]、手の目標は体の局所 [m]（右・上・前）、握りは 0/1。
    /// </summary>
    public static readonly string[] RawFields =
    [
        "moveForward", "moveRight", "lookRight", "leftX", "leftY", "leftZ", "leftGrip", "rightX", "rightY", "rightZ", "rightGrip", "twist",
    ];

    private readonly double[] _values = new double[SenseFields.Length];
    private float _lastDistance = float.NaN;
    private float _time;
    private readonly float _interval = (float)brain.Interval;
    private float _untilNext;
    private LuauBrain.Outcome _last = LuauBrain.Outcome.Rules;
    private float? _moveForward;
    private float _moveRight;

    private static float Clamp(double x) => double.IsFinite(x) ? Math.Clamp((float)x, -1f, 1f) : 0f;
    private FighterCommand _lastRaw;

    public IFighterControl Inner => inner;

    /// <summary>技の層の実行部（無ければ strike・hold は使えない）。</summary>
    public ITechniqueControl? Techniques { get; } = Executor(inner);

    /// <summary>見込みの守りの口（剣士のボットだけ。無ければ guessTime・escapeTime は 99、guess() は効かない）。</summary>
    public IGuessControl? Guesser { get; } = Guessing(inner);

    private bool? _guess;

    private static IGuessControl? Guessing(IFighterControl control) => control switch
    {
        IGuessControl g => g,
        Bots.DisarmedFallback d => Guessing(d.Armed),
        _ => null,
    };

    /// <summary>包み（武器を失ったら拳へ替える <see cref="Bots.DisarmedFallback"/> など）の中の、技の層の実行部。</summary>
    public static ITechniqueControl? Executor(IFighterControl control) => control switch
    {
        ITechniqueControl t => t,
        Bots.DisarmedFallback d => Executor(d.Armed),
        _ => null,
    };

    /// <summary>脳を呼んだ回数と、かかった時間の合計（Stopwatch の刻み）。描画・計測だけ。</summary>
    public long Calls { get; private set; }

    public long Ticks { get; private set; }

    /// <summary>
    /// 試合の組み立て（<c>BoxingGame</c>）が使う: キャラのスクリプトで操作元を包む。rand() の種はボットの種から、技の名前は実行部から。
    /// </summary>
    public static BrainControl Wrap(IFighterControl inner, string script, int seed, IReadOnlyDictionary<string, double>? parameters = null)
    {
        var executor = Executor(inner);
        return new BrainControl(inner, new LuauBrain(script, SenseFields, executor?.TechniqueNames ?? [], unchecked((ulong)seed * 0x9E3779B97F4A7C15UL ^ 0xB4A1),
            parameters: parameters, ranges: executor?.TechniqueRanges));
    }

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        var flat = sense.OpponentChest - sense.Self.Origin;
        flat.Y = 0f;
        var distance = flat.Length();
        var closing = float.IsNaN(_lastDistance) || dt <= 0f ? 0f : (_lastDistance - distance) / dt;
        _lastDistance = distance;
        _time += dt;
        var me = sense.Self.Origin;
        var blade = sense.OpponentBlade;
        var bladeTo = me - blade.Tip;
        var bladeDistance = blade.Present ? bladeTo.Length() : 99f;
        var opponentVelocity = sense.OpponentVelocity with { Y = 0f };
        var v = _values;
        v[0] = distance;
        v[1] = closing;
        v[2] = sense.ArmReach;
        v[3] = sense.OpponentArmReach;
        v[4] = sense.SelfStamina;
        v[5] = sense.SelfFaintness;
        v[6] = sense.SelfInjury;
        v[7] = sense.OpponentInjury;
        v[8] = sense.OpponentWinded;
        v[9] = sense.OpponentDowned ? 1 : 0;
        v[10] = sense.SelfDowned ? 1 : 0;
        v[11] = sense.Match.RoundProgress;
        v[12] = sense.Match.DamageLead;
        v[13] = _time;
        v[14] = sense.SelfWeapon.Held ? sense.SelfWeapon.Reach : 0f;
        v[15] = sense.SelfWeapon.Lost;
        v[16] = blade.Present ? 1 : 0;
        v[17] = bladeDistance;
        v[18] = blade.Present ? blade.TipVelocity.Length() : 0f;
        v[19] = blade.Present && bladeDistance > 1e-4f ? System.Numerics.Vector3.Dot(blade.TipVelocity, bladeTo / bladeDistance) : 0f;
        v[20] = opponentVelocity.Length();
        v[21] = sense.Arena.EdgeDistance(me);
        v[22] = sense.Arena.EdgeDistance(sense.OpponentChest);
        v[23] = Techniques is { Busy: true } ? 1 : 0;
        // 判断の拍子: 拍子の間は前の判断を続ける（strike は計画に入ったので rules、hold・生の層は同じ物を）。時計は試合の dt の和なので決定的。
        LuauBrain.Outcome outcome;
        if (_untilNext > 0f)
        {
            _untilNext -= dt;
            outcome = _last == LuauBrain.Outcome.Strike ? LuauBrain.Outcome.Rules : _last;
            if (outcome == LuauBrain.Outcome.Values)
            {
                return _lastRaw;
            }
        }
        else
        {
            _untilNext = _interval - dt;
            // 見込みの読みは判断のときだけ（線ごとに予備動作の読みを回すので、拍子の間は求めない）。
            var guessed = Guesser?.ReadGuess(sense);
            v[24] = guessed is { Earliest: not null } g ? g.Arrival : 99f;
            v[25] = guessed is { Earliest: not null } e ? e.Escape : 99f;
            var start = System.Diagnostics.Stopwatch.GetTimestamp();
            outcome = brain.Decide(_values);
            Ticks += System.Diagnostics.Stopwatch.GetTimestamp() - start;
            Calls++;
            _last = outcome;
            _guess = brain.Guess;
            _moveForward = null;
        }

        // 見込みの守りの決めは次の判断まで続く（拍子の間も）。生の層は守りを通らないので効かない。
        if (_guess is { } guessOn)
        {
            Guesser?.GuessThisFrame(guessOn);
        }

        switch (outcome)
        {
            case LuauBrain.Outcome.Strike:
                var executor = Techniques ?? throw new InvalidOperationException("strike(name): この操作元は技の層を持たない（刀などの型で動くボットだけ）。");
                if (!executor.Request(brain.Technique))
                {
                    throw new InvalidOperationException($"strike(\"{brain.Technique}\"): 知らない技（techniques: {string.Join(", ", executor.TechniqueNames)}）。");
                }

                return inner.Read(sense, dt);
            case LuauBrain.Outcome.Hold:
                (Techniques ?? throw new InvalidOperationException("hold(): この操作元は技の層を持たない。")).HoldThisFrame();
                return inner.Read(sense, dt);
            case LuauBrain.Outcome.Move:
                var mover = Techniques ?? throw new InvalidOperationException("move(): この操作元は技の層を持たない。");
                if (_untilNext <= 0f || _moveForward is null)
                {
                    _moveForward = Clamp(brain.Output.Length > 0 ? brain.Output[0] : 0);
                    _moveRight = Clamp(brain.Output.Length > 1 ? brain.Output[1] : 0);
                }

                // 新しく打たず（守りはボットのまま）、技を出していない間だけ足を脳の向きへ。手・顔・頭・胴はボットのまま。
                var busy = mover.Busy;
                mover.HoldThisFrame();
                var command = inner.Read(sense, dt);
                if (busy || mover.Busy)
                {
                    return command;
                }

                var ahead = distance > 1e-4f ? flat / distance : sense.Self.Forward;
                var side = new System.Numerics.Vector3(ahead.Z, 0f, -ahead.X); // 上 × 前
                var move = (ahead * _moveForward.Value) + (side * _moveRight);
                return command with { MoveWorld = move.Length() > 1f ? System.Numerics.Vector3.Normalize(move) : move };
            case LuauBrain.Outcome.Values:
                return _lastRaw = Raw(brain.Output, sense, flat, distance);
            default:
                return inner.Read(sense, dt);
        }
    }

    private static FighterCommand Raw(ReadOnlySpan<double> v, in FighterSense sense, System.Numerics.Vector3 flat, float distance)
    {
        if (v.Length != RawFields.Length)
        {
            throw new InvalidOperationException($"生の層は {RawFields.Length} 個の数（{string.Join(", ", RawFields)}）。返ったのは {v.Length} 個。");
        }

        var forward = distance > 1e-4f ? flat / distance : sense.Self.Forward;
        var right = new System.Numerics.Vector3(forward.Z, 0f, -forward.X); // 上 × 前
        Span<float> f = stackalloc float[RawFields.Length];
        for (var i = 0; i < f.Length; i++)
        {
            f[i] = double.IsFinite(v[i]) ? (float)v[i] : 0f;
        }

        var move = (forward * f[0]) + (right * f[1]);
        var face = System.Numerics.Vector3.Normalize(forward + (right * Math.Clamp(f[2], -1f, 1f)));
        return new FighterCommand(move.Length() > 1f ? System.Numerics.Vector3.Normalize(move) : move, face,
            new HandCommand(new System.Numerics.Vector3(f[3], f[4], f[5]), f[6] > 0.5f),
            new HandCommand(new System.Numerics.Vector3(f[7], f[8], f[9]), f[10] > 0.5f),
            TwistBias: Math.Clamp(f[11], -1f, 1f));
    }

    public void OnPunchLanded(Hand hand, float damage) => inner.OnPunchLanded(hand, damage);

    public void OnPunchTaken(in HitEvent hit) => inner.OnPunchTaken(hit);

    public void CarryOver(IFighterControl previous) => inner.CarryOver(previous is BrainControl b ? b.Inner : previous);
}
