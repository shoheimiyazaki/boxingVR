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
        /// <summary>教科書と教育のボットの行動を使う（スクリプトが rules(sense) を返した）。</summary>
        Rules,

        /// <summary>スクリプトが数の配列を返した（<see cref="Output"/>）。</summary>
        Values,
    }

    private nint _handle;
    private readonly double[] _values;
    private readonly double[] _out = new double[64];
    private readonly byte[] _error = new byte[ErrorSize];

    /// <summary>sense の欄の名前（並びは <see cref="Decide"/> に渡す値と同じ）。</summary>
    public IReadOnlyList<string> Fields { get; }

    /// <summary>直前に <see cref="Outcome.Values"/> で返った数。</summary>
    public ReadOnlySpan<double> Output => _out.AsSpan(0, _outCount);

    private int _outCount;

    /// <summary>スクリプトを読んで脳を作る。読めなければ理由つきで <see cref="InvalidDataException"/>。</summary>
    public LuauBrain(string source, IReadOnlyList<string> fields, long budget = 200_000)
    {
        ArgumentNullException.ThrowIfNull(source);
        Fields = fields;
        _values = new double[fields.Count];
        var bytes = Encoding.UTF8.GetBytes(source);
        _handle = brain_new(bytes, bytes.Length, Encoding.UTF8.GetBytes(string.Join('\n', fields) + '\0'), budget, _error, ErrorSize);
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
        var r = brain_decide(_handle, _values, _out, _out.Length, _error, ErrorSize);
        if (r < 0)
        {
            throw new InvalidOperationException("脳のスクリプトが止まった: " + ErrorText());
        }

        _outCount = r >= 2 ? r - 2 : 0;
        return r == 1 ? Outcome.Rules : Outcome.Values;
    }

    private string ErrorText()
    {
        var n = Array.IndexOf(_error, (byte)0);
        return Encoding.UTF8.GetString(_error, 0, n < 0 ? _error.Length : n);
    }

    public void Dispose()
    {
        if (_handle != 0)
        {
            brain_free(_handle);
            _handle = 0;
        }
    }

    // DllImport（LibraryImport は unsafe のコンパイルを要るので、本体のプロジェクトを unsafe にしないためにこちら）。引数は blittable な配列と数だけ。
    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern nint brain_new(byte[] source, int length, byte[] fields, long budget, byte[] error, int errorSize);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int brain_decide(nint handle, double[] values, double[] output, int outSize, byte[] error, int errorSize);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern void brain_free(nint handle);
}

/// <summary>
/// 脳で包んだ操作元: 毎回 sense を数にして脳へ渡し、rules なら中の操作元（教科書と教育のボット）の行動を返す。
/// 試作の段では数の配列（生の層）はまだ行動にしない（返ったら誤りとして止める）。
/// </summary>
public sealed class BrainControl(IFighterControl inner, LuauBrain brain) : IFighterControl
{
    /// <summary>sense の欄（試作。感覚を通った値だけ）。</summary>
    public static readonly string[] SenseFields =
    [
        "distance", "closing", "armReach", "opponentArmReach", "stamina", "faintness", "injury",
        "opponentInjury", "opponentWinded", "opponentDowned", "downed", "roundProgress", "damageLead",
    ];

    private readonly double[] _values = new double[SenseFields.Length];
    private float _lastDistance = float.NaN;

    public IFighterControl Inner => inner;

    /// <summary>脳を呼んだ回数と、かかった時間の合計（Stopwatch の刻み）。</summary>
    public long Calls { get; private set; }

    public long Ticks { get; private set; }

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        var flat = sense.OpponentChest - sense.Self.Origin;
        flat.Y = 0f;
        var distance = flat.Length();
        var closing = float.IsNaN(_lastDistance) || dt <= 0f ? 0f : (_lastDistance - distance) / dt;
        _lastDistance = distance;
        _values[0] = distance;
        _values[1] = closing;
        _values[2] = sense.ArmReach;
        _values[3] = sense.OpponentArmReach;
        _values[4] = sense.SelfStamina;
        _values[5] = sense.SelfFaintness;
        _values[6] = sense.SelfInjury;
        _values[7] = sense.OpponentInjury;
        _values[8] = sense.OpponentWinded;
        _values[9] = sense.OpponentDowned ? 1 : 0;
        _values[10] = sense.SelfDowned ? 1 : 0;
        _values[11] = sense.Match.RoundProgress;
        _values[12] = sense.Match.DamageLead;
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        var outcome = brain.Decide(_values);
        Ticks += System.Diagnostics.Stopwatch.GetTimestamp() - start;
        Calls++;
        return outcome == LuauBrain.Outcome.Rules
            ? inner.Read(sense, dt)
            : throw new NotSupportedException("脳の生の層（数の配列）は試作の段ではまだ使えない。");
    }

    public void OnPunchLanded(Hand hand, float damage) => inner.OnPunchLanded(hand, damage);

    public void OnPunchTaken(in HitEvent hit) => inner.OnPunchTaken(hit);

    public void CarryOver(IFighterControl previous) => inner.CarryOver(previous is BrainControl b ? b.Inner : previous);
}
