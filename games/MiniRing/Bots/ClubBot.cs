using System.Numerics;
using MiniRing.Weapons;

namespace MiniRing.Bots;

/// <summary>
/// 棍棒で戦うボット（右手に棍棒、左手はグローブで顔を守る）。打って離れる: 拳の届かない所（<see cref="StandOff"/>）で構えて待ち、
/// 打つときだけ間合い（<see cref="Range"/>: 胸と胸の水平の距離）まで踏み込んで、持っている振り（<see cref="WeaponSwing"/>）から 1 つを
/// 選んで振る。振り終えたら <see cref="Rest"/> 秒下がって、また待つ。
/// 振りの選び方だけが乱数で、種が同じなら同じ試合になる。
/// </summary>
public sealed class ClubBot : IFighterControl
{
    private readonly IReadOnlyList<WeaponSwing> _swings;
    private readonly Random _random;
    private readonly SwingFamily _stance;
    private readonly IReadOnlyList<float>? _weights;
    private readonly bool _exact;
    private WeaponSwing? _swing;
    private float _time;
    private float _swingStart;
    private float _restUntil;

    /// <param name="swings">持っている振り（1 振りごとに、この中から乱数で選ぶ）。</param>
    /// <param name="seed">振りの選び方の乱数の種。</param>
    /// <param name="range">振り始める間合い [m]。</param>
    /// <param name="rest">振り終えてから次を探すまでの間 [s]。</param>
    /// <param name="standOff">打たない間に構えて待つ距離 [m]。</param>
    /// <param name="exact">振るのを間合いが <see cref="Range"/> ± 8.5 cm に入ったときだけにする（近すぎれば下がってから振る）。
    /// false なら間合いより近ければすぐ振る。</param>
    /// <param name="weights">振りごとの選ばれやすさ（<paramref name="swings"/> と同じ数の、0 以上の数。合計は正）。null なら同じ割合（今までの選び方: 乱数の使い方も同じ）。</param>
    public ClubBot(IReadOnlyList<WeaponSwing> swings, int seed, float range = 1.014f, float rest = 0.4196f, float standOff = 1.352f, bool exact = false, IReadOnlyList<float>? weights = null)
    {
        _exact = exact;
        ArgumentNullException.ThrowIfNull(swings);
        if (swings.Count == 0)
        {
            throw new ArgumentException("振りが 1 つも無い。", nameof(swings));
        }

        if (weights is not null && (weights.Count != swings.Count || weights.Any(w => !(w >= 0f) || !float.IsFinite(w)) || weights.Sum() <= 0f))
        {
            throw new ArgumentException("選ばれやすさは振りと同じ数の、0 以上の数（合計は正）。", nameof(weights));
        }

        _weights = weights;
        _swings = swings;
        _stance = swings[0].Family;
        _random = new Random(seed);
        Range = range;
        Rest = rest;
        StandOff = MathF.Max(range, standOff);
    }

    /// <summary>打たない間に構えて待つ距離 [m]（相手の拳の届かない所）。</summary>
    public float StandOff { get; }

    /// <summary>振り始める間合い [m]（胸と胸の水平の距離）。</summary>
    public float Range { get; }

    /// <summary>振り終えてから次を探すまでの間 [s]。</summary>
    public float Rest { get; }

    /// <summary>今振っている振り（構えて詰めている間は null）。</summary>
    public WeaponSwing? Current => _swing;

    /// <summary>研究の出発点の 3 つの振り（縦・横・突き）で戦うボット。</summary>
    public static ClubBot Basic(int seed) => new([.. OneHanded.Select(WeaponSwing.Default)], seed, rest: 1.007f);

    /// <summary>
    /// 武器の教科書（とキャラの教育を重ねた <see cref="WeaponStyle"/>）で動くこんぼうのボット。振りは片手の 3 つの型（<see cref="OneHanded"/>）、
    /// 間合い・休み・待つ距離・振り始めの厳しさは <paramref name="style"/> から。教科書が今までの既定と同じ値のとき、<see cref="Basic"/> と同じ。
    /// </summary>
    public static ClubBot FromStyle(WeaponStyle style, int seed)
    {
        ArgumentNullException.ThrowIfNull(style);
        // 重みは OneHanded の並び（Chop・Side・Thrust）に合わせる。書いていない振りは 1。
        var weights = style.ClubSwingWeights is { } w ? OneHanded.Select(f => w.GetValueOrDefault(f.ToString(), 1f)).ToList() : null;
        return new ClubBot([.. OneHanded.Select(WeaponSwing.Default)], seed, range: style.ClubRange, rest: style.ClubRest, standOff: style.ClubStandOff, exact: style.ClubExact, weights: weights);
    }

    /// <summary>片手で振る型（縦・横・突き）。両手のバットの振りとは握り方が違うので、同じボットには混ぜない。</summary>
    public static IReadOnlyList<SwingFamily> OneHanded { get; } = [SwingFamily.Chop, SwingFamily.Side, SwingFamily.Thrust];

    private int PickIndex()
    {
        if (_weights is null)
        {
            return _random.Next(_swings.Count);
        }

        var x = (float)_random.NextDouble() * _weights.Sum();
        var last = 0;
        for (var i = 0; i < _weights.Count; i++)
        {
            if (_weights[i] <= 0f)
            {
                continue;
            }

            last = i;
            x -= _weights[i];
            if (x <= 0f)
            {
                return i;
            }
        }

        return last;
    }

    /// <summary>足場の会場の足運びの曲げ（拳・剣のボットと同じ <see cref="TerrainFooting"/>）。</summary>
    private readonly TerrainFooting _footing = new();

    public FighterCommand Read(in FighterSense sense, float dt) => _footing.Apply(sense, ReadCore(sense, dt), dt);

    private FighterCommand ReadCore(in FighterSense sense, float dt)
    {
        _time += dt;
        var toOpponent = sense.OpponentChest - sense.Self.Origin;
        toOpponent.Y = 0f;
        var distance = toOpponent.Length();
        var face = distance > 1e-4f ? toOpponent / distance : Vector3.UnitZ;
        // 武器が折れて短くなったら、失った長さだけ相手が遠いとみなす（短いまま使う: その分だけ間合いを詰めて振る）。
        distance += sense.SelfWeapon.Lost;
        var reach = sense.ArmReach;
        var guard = new HandCommand(new Vector3(0.15f * reach, 0.1f * reach, 0.45f * reach), false);
        if (!sense.OpponentAlive)
        {
            _swing = null;
            return new FighterCommand(Vector3.Zero, face, guard, WeaponSwing.GuardCommand(reach, _stance));
        }

        if (_swing is { } swing)
        {
            var t = _time - _swingStart;
            if (t >= swing.Duration)
            {
                _swing = null;
                _restUntil = _time + Rest;
            }
            else
            {
                var (club, twist, step) = swing.At(t, reach);
                return new FighterCommand(face * step, face, guard, club, TwistBias: twist);
            }
        }

        // 打った後は下がって待ち、待ち終えたら踏み込んで、間合いに入ったら振る。
        var resting = _time < _restUntil;
        var want = resting ? StandOff : Range;
        var move = distance > want + 0.0845f ? face : distance < want - 0.0845f ? -face : Vector3.Zero;
        if (!resting && distance <= Range + 0.0845f && (!_exact || distance >= Range - 0.0845f))
        {
            _swing = _swings[PickIndex()];
            _swingStart = _time;
        }

        return new FighterCommand(move, face, guard, WeaponSwing.GuardCommand(reach, _stance));
    }
}
