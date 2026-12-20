using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Training;

/// <summary>
/// Studio の打ち込みの打ち手（型で振る武器: 刀・ロングソードなど）。武器の教科書の型（既定 flow-oberhau = 頭の上からの斜めの振り下ろし）を、ボットと同じ
/// 技の経路で出す（<see cref="SwordsmanBot"/>。<see cref="MotionTechnique"/> を 1 つだけ持ち、頭を狙う）。技の間合いへ歩いて詰めたら止まって
/// 構え（<see cref="SwordsmanBot.HoldFire"/>）、<see cref="Fire"/> の合図で今の場所から打つ。打ち終えたら新しい構えの打ち手に替えて、間合いを取り直す。
/// 型の経路が打つので、刃先の速さは型のまま（目標の速さで直さない）。
/// </summary>
public sealed class FormAttacker : IStrikeAttacker
{
    private readonly WeaponKind _weapon;
    private readonly MotionTechnique _technique;
    private readonly MotionFrame _guard;
    private readonly float _bladeLength;
    private readonly float _spacing;
    private readonly StrikeMeter _meter;
    private SwordsmanBot _bot;
    private int _seed = 1;
    private int _fireRequests;
    private bool _wasStriking;
    private float _settle;

    /// <summary>新しい構えの打ち手へ替えたあと、間合いを詰め直して足が止まるまで待つ時間 [s]。</summary>
    private const float SettleSeconds = 1.2f;

    /// <summary>打ち手を作る。<paramref name="armReach"/> は打ち手の体の腕の長さ [m]（技の間合いを出すのに要る）。</summary>
    public FormAttacker(WeaponKind weapon, float armReach, string form = "flow-oberhau")
    {
        if (!FormSwordsman.HasForms(weapon))
        {
            throw new ArgumentOutOfRangeException(nameof(weapon), weapon, "型で振る武器ではありません。");
        }

        _weapon = weapon;
        var pool = FormSwordsman.Techniques(weapon, armReach);
        _technique = pool.FirstOrDefault(t => t.Name == form) ?? throw new ArgumentException($"{weapon} に型 '{form}' はありません（{string.Join(", ", pool.Select(t => t.Name))}）。", nameof(form));
        _guard = FormSwordsman.Guard(weapon);
        _bladeLength = FormSwordsman.BladeLength(weapon, armReach);
        _spacing = FormSwordsman.Spacing(weapon);
        _meter = new StrikeMeter(weapon);
        _bot = MakeBot();
    }

    /// <summary>型の名前。</summary>
    public string Form => _technique.Name;

    /// <inheritdoc />
    public StrikeMeter Meter => _meter;

    /// <inheritdoc />
    public bool Idle => !_bot.Striking && _fireRequests == 0 && _settle <= 0f;

    /// <inheritdoc />
    public float TargetTipSpeed { get; set; }

    /// <inheritdoc />
    public float Standoff { get; set; }

    /// <inheritdoc />
    public bool SupportsStandoff => false;

    /// <inheritdoc />
    public void Bind(BoxingGame game, Fighter self, Fighter victim) => _meter.Bind(game, self, victim);

    /// <inheritdoc />
    public void Fire() => Interlocked.Increment(ref _fireRequests);

    /// <inheritdoc />
    public FighterCommand Read(in FighterSense sense, float dt)
    {
        _settle = MathF.Max(0f, _settle - dt);
        if (_fireRequests > 0 && !_bot.Striking && _settle <= 0f)
        {
            Interlocked.Decrement(ref _fireRequests);
            _bot.HoldFire = false;
        }

        var command = _bot.Read(sense, dt);
        if (_wasStriking && !_bot.Striking)
        {
            // 打ち終えた: 結果を締め、新しい構えの打ち手で間合いを取り直す（打ち終えた打ち手は遠間へ下がって休むので替える）。
            _meter.Finish();
            _bot = MakeBot();
            _settle = SettleSeconds;
        }

        _wasStriking = _bot.Striking;
        return command;
    }

    /// <inheritdoc />
    public void Observe()
    {
        _meter.Watch();
        if (_bot.Striking)
        {
            _meter.Sample();
        }
    }

    private SwordsmanBot MakeBot() => new([_technique], _guard, _seed++, SwordStance.Rate, rest: 1000f, exact: true, tuning: FighterTuning.Default,
        bladeLength: _bladeLength, spacing: _spacing, aim: new AimTuning())
    {
        Aim = BodyPartKind.Head,
        HoldFire = true,
    };
}
