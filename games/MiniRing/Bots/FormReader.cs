using System.Numerics;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Bots;

/// <summary>
/// 相手の見えている刃の動きから、相手がどの型のどの時刻にいるかを読む（剣士は型を知っている）。毎歩、相手の体から見た握りの位置と刃の向きを、
/// その武器の教科書の型の全部の時刻と比べ、「前の歩の候補から、型の時計が止まる・ふつうに進む・速く進む のどれかで続く」並びのうち、
/// ずれの和（古い歩ほど軽い）が最も小さい型と時刻を選ぶ。相手の内部の状態（出している技の名前・時計）は使わない。乱数も使わない（§1.6）。
/// </summary>
public sealed class FormReader
{
    /// <summary>型の時計を区切る幅 [型の秒]。判断の 1 歩（1/60 s）と同じ桁。</summary>
    private const float Bin = 1f / 60f;

    /// <summary>1 歩前までのずれの和を軽くする割合（およそ 6 歩 = 0.1 s 分を見る）。</summary>
    private const float Memory = 0.85f;

    /// <summary>新しい型の始めから読み直すときに足すずれ（今の候補が続いている間は乗り換えない）。</summary>
    private const float Restart = 0.15f;

    /// <summary>刃の向きのずれ（単位ベクトルの差の 2 乗）を、握りのずれ（腕の長さの 2 乗）と比べる重み。</summary>
    private const float AxisWeight = 0.35f;

    /// <summary>1 歩あたりのずれがこれより大きければ、知っているどの型でもないと読む。</summary>
    private const float Unknown = 0.12f;

    /// <summary>型の時計の進み（直近およそ 5 歩の平均、1 = ふつうの速さ）がこれより遅ければ、型を出しているのでなく構えて止まっていると読む。</summary>
    private const float Moving = 0.03f;

    private readonly List<SwordMotion> _forms;
    private readonly float[][] _strikes;
    private readonly int[] _first;
    private readonly Vector3[] _hilt;
    private readonly Vector3[] _axis;
    private readonly int[] _form;
    private float[] _cost;
    private float[] _next;
    private float[] _pace;
    private float[] _nextPace;
    private float _since;
    private float _idle;
    private readonly Vector3 _guardHilt;
    private readonly Vector3 _guardAxis;

    public FormReader(WeaponKind weapon)
    {
        Weapon = weapon;
        _forms = [.. FormSwordsman.Forms(weapon).Where(f => f.Kick is null)];
        _strikes = [.. _forms.Select(f => MotionAim.Curve(new MotionTechnique(f.Name, weapon, f, 1.408f), 0.58f) is { } curve ? curve.Strikes.Select(s => s.Time).ToArray() : [])];
        var guard = FormSwordsman.Guard(weapon);
        _guardHilt = guard.Right;
        _guardAxis = Unit(guard.Blade);
        _first = new int[_forms.Count + 1];
        var hilt = new List<Vector3>();
        var axis = new List<Vector3>();
        var form = new List<int>();
        for (var f = 0; f < _forms.Count; f++)
        {
            _first[f] = hilt.Count;
            for (var t = 0f; t <= _forms[f].Duration; t += Bin)
            {
                var frame = _forms[f].Sample(t);
                hilt.Add(frame.Right);
                axis.Add(Unit(frame.Blade));
                form.Add(f);
            }
        }

        _first[^1] = hilt.Count;
        (_hilt, _axis, _form) = ([.. hilt], [.. axis], [.. form]);
        (_cost, _next, _pace, _nextPace) = (new float[_hilt.Length], new float[_hilt.Length], new float[_hilt.Length], new float[_hilt.Length]);
        Reset();
    }

    /// <summary>読んでいる武器。</summary>
    public WeaponKind Weapon { get; }

    /// <summary>今の読み（どの型でもない・構えているだけなら null）。</summary>
    public FormCue? Cue { get; private set; }

    /// <summary>今の読みの型の名前（調べ物用）。</summary>
    public string? Name { get; private set; }

    /// <summary>1 歩あたりのずれ（調べ物用）。</summary>
    public float Error { get; private set; }

    /// <summary>読みを忘れる（武器を持ち替えた・見失った）。</summary>
    public void Reset()
    {
        Array.Fill(_cost, 1f / (1f - Memory));
        Array.Fill(_pace, 1f);
        _idle = 0f;
        _since = 0f;
        Cue = null;
        Name = null;
    }

    /// <summary>1 歩ぶん見る。<paramref name="origin"/> は相手の両肩の中心、<paramref name="forward"/> は相手の向き（水平の単位ベクトル）、<paramref name="reach"/> は相手の腕の長さ [m]。</summary>
    public void See(in WeaponLine line, Vector3 origin, Vector3 forward, float reach, float dt)
    {
        _since += dt;
        if (_since < Bin * 0.5f)
        {
            return;
        }

        var steps = Math.Max(1, (int)MathF.Round(_since / Bin));
        _since = 0f;
        var left = Vector3.Cross(Vector3.UnitY, forward);
        Vector3 Local(Vector3 v) => new(Vector3.Dot(v, left), v.Y, Vector3.Dot(v, forward));
        var hilt = Local(line.Hilt - origin) / reach;
        var axis = Unit(Local(line.Tip - line.Hilt));
        float Miss(Vector3 h, Vector3 a) => Vector3.DistanceSquared(hilt, h) + (AxisWeight * Vector3.DistanceSquared(axis, a));

        var bestCost = float.MaxValue;
        var best = 0;
        var idle = (Memory * _idle) + Miss(_guardHilt, _guardAxis);
        var enter = (Memory * MathF.Min(_idle, 1f / (1f - Memory))) + Restart;
        for (var i = 0; i < _hilt.Length; i++)
        {
            var start = _first[_form[i]];
            var (from, pace) = (_cost[i], 0f); // 時計が止まる（体が目標に追いつくのを待つ）
            if (i - steps >= start && _cost[i - steps] <= from)
            {
                (from, pace) = (_cost[i - steps], 1f);
            }

            if (i - (2 * steps) >= start && _cost[i - (2 * steps)] < from)
            {
                (from, pace) = (_cost[i - (2 * steps)], 2f);
            }

            var carried = Memory * from;
            var previous = pace == 0f ? _pace[i] : _pace[i - ((int)pace * steps)];
            if (i - start < 12 && enter < carried)
            {
                (carried, previous, pace) = (enter, 1f, 1f); // 型の始め（0.2 s まで）から読み始める
            }

            _next[i] = carried + Miss(_hilt[i], _axis[i]);
            _nextPace[i] = (0.8f * previous) + (0.2f * pace);
            if (_next[i] < bestCost)
            {
                (bestCost, best) = (_next[i], i);
            }
        }

        (_cost, _next, _pace, _nextPace) = (_next, _cost, _nextPace, _pace);
        _idle = idle;
        Error = bestCost * (1f - Memory);
        var known = Error < Unknown && bestCost < idle && _pace[best] >= Moving;
        Name = known ? _forms[_form[best]].Name : null;
        // 見えている刃は型の目標より Lag だけ遅れているので、型の時計はその分だけ先にいる。
        Cue = known ? new FormCue(_forms[_form[best]], ((best - _first[_form[best]]) * Bin) + FormForecast.Lag, Ahead(_pace[best])) : null;
    }

    /// <summary>今読んでいる型で、これから来る打ちまでの時間 [s]（今の時計の進み方で）。もう打ちが残っていなければ +∞。</summary>
    public float NextStrike() => Cue is { } cue ? Remaining(cue) / MathF.Max(Moving, cue.Rate) : float.PositiveInfinity;

    /// <summary>
    /// 今読んでいる型の次の打ちが、いちばん早ければ何秒後に来るか [s]。もう打ちが残っていなければ +∞。型の時計は、体が目標に追いつくのを待って遅れることはあっても、
    /// 出している速さ（ふつう 1）より速くは進まないので、残りの型の時間をその速さで割る。<see cref="NextStrike"/> は今の進みが続くとした時間で、
    /// 振りかぶりの初めは時計が遅いため長く出る（0.4〜0.7 s 後に来る打ちで中央 +0.21 s・10 回に 1 回は +1.4 s 以上。こちらは中央 −0.18 s、`BeatProbe`）。
    /// </summary>
    public float SoonestStrike() => Cue is { } cue ? Remaining(cue) / MathF.Max(1f, cue.Rate) : float.PositiveInfinity;

    /// <summary>次の打ちまでに残っている型の時間 [型の秒]（残っていなければ +∞）。</summary>
    private float Remaining(in FormCue cue)
    {
        foreach (var at in _strikes[_forms.IndexOf(cue.Motion)])
        {
            if (at > cue.Time)
            {
                return at - cue.Time;
            }
        }

        return float.PositiveInfinity;
    }

    /// <summary>これから先の時計の進み: 動き出した型の時計はふつうの速さ（1）へ戻っていくので、先の 0.3 秒ほどの平均は、今の進みと 1 の間。止まっていれば止まったまま。</summary>
    private static float Ahead(float pace) => MathF.Min(1.5f, pace + (0.5f * (1f - pace) * MathF.Min(1f, pace / 0.5f)));

    private static Vector3 Unit(Vector3 v) => v.LengthSquared() > 1e-10f ? Vector3.Normalize(v) : Vector3.UnitZ;
}
