using System.Numerics;
using MiniRing.Weapons;

namespace MiniRing.Training;

/// <summary>打ち込みの結果（頭に当たった / 頭以外に当たった / 構えの刀で受けた / 外れ）。</summary>
public enum StrikeOutcome { None, HeadHit, BodyHit, Blocked, Miss }

/// <summary>
/// 打ち込みの測り（打ち手の武器が標的へ打つ 1 回ごと）: 刃先の最大の速さ・頭への当たり（その速さ）・頭以外への当たり（部位）・標的の武器への触れを、
/// 打っている間の歩ごとに <see cref="Sample"/> で集め、<see cref="Finish"/> で 1 回の結果にして回数を数える。世界を 1 歩進めるたびに <see cref="Sample"/> を呼ぶ
/// （当たりの記録はその歩の間しかない）。
/// </summary>
public sealed class StrikeMeter(WeaponKind weapon)
{
    private BoxingGame? _game;
    private Fighter? _self;
    private Fighter? _victim;
    private float _peak;
    private float _headSpeed;
    private BodyPartKind? _bodyPart;
    private bool _clash;
    private HashSet<object>? _mine;

    /// <summary>直近の打ちの、刃先の最大の速さ [m/s]。</summary>
    public float LastPeakTip { get; private set; }

    /// <summary>直近の打ちが頭に当たった速さ [m/s]（当たらなければ 0）。</summary>
    public float LastHeadSpeed { get; private set; }

    /// <summary>直近の打ちで最初に当たった頭以外の部位（無ければ null）。</summary>
    public BodyPartKind? LastBodyPart { get; private set; }

    /// <summary>直近の打ちの結果。</summary>
    public StrikeOutcome Last { get; private set; }

    /// <summary>打った回数と、頭に当たった・受けられた・外れた・頭以外に当たった回数。</summary>
    public (int Shots, int HeadHits, int Blocked, int Misses, int BodyHits) Tally { get; private set; }

    /// <summary>今の打ちの刃先の最大の速さ（<see cref="Finish"/> の前）。</summary>
    public float Peak => _peak;

    /// <summary>直近の打ちを締めた時の、出来事の印（武器が折れた・落とした・手に当たった…）。</summary>
    public StrikeEvents LastFlags { get; private set; }

    /// <summary>出来事の台帳（<see cref="Bind"/> の後。毎歩 <see cref="Watch"/> で写す）。</summary>
    public StrikeLedger? Ledger { get; private set; }

    /// <summary>最近の出来事の行（新しい方から <paramref name="count"/> 行、時刻順。取り出し <see cref="TakeEvents"/> を妨げない。画面に出す用）。</summary>
    public IReadOnlyList<string> RecentEvents(int count) => Ledger?.Recent(count) ?? [];

    /// <summary>世界・打ち手・標的を結ぶ。</summary>
    public void Bind(BoxingGame game, Fighter self, Fighter victim)
    {
        (_game, _self, _victim) = (game, self, victim);
        Ledger = new StrikeLedger(game, self, victim);
    }

    /// <summary>世界を 1 歩進めるたびに呼ぶ（打っていない間も）。接触・折れ・武器の持ち手の変わり目を台帳へ写す。</summary>
    public void Watch() => Ledger?.Watch();

    /// <summary>前に取り出してからの出来事の行と印を取り出す（取り出すと空になる）。</summary>
    public (IReadOnlyList<string> Lines, StrikeEvents Flags) TakeEvents()
    {
        if (Ledger is null)
        {
            return ([], StrikeEvents.None);
        }

        return Ledger.Take();
    }

    /// <summary>打っている間の 1 歩ぶりの測り。</summary>
    public void Sample()
    {
        if (_game is not { } game || _self is not { } self || _victim is not { } victim)
        {
            return;
        }

        if (game.WeaponOf(self) is { } mine)
        {
            var state = game.World.GetState(mine.Body.BodyId);
            var tip = Vector3.Transform(Weapon.TipOf(weapon), state.Orientation);
            _peak = MathF.Max(_peak, (state.LinearVelocity + Vector3.Cross(state.AngularVelocity, tip)).Length());
            _mine ??= [mine.Body];
            if (game.WeaponOf(victim) is { } theirs)
            {
                foreach (var cut in game.RecentCuts)
                {
                    if (cut.SnappedFor(mine.Body) is { } piece)
                    {
                        _mine.Add(piece);
                    }
                }

                _clash |= game.RecentCuts.Any(c => (_mine.Contains(c.A) && c.B == theirs.Body) || (_mine.Contains(c.B) && c.A == theirs.Body));
            }
        }

        foreach (var hit in game.WeaponHits)
        {
            if (!ReferenceEquals(hit.Attacker, self) || !ReferenceEquals(hit.Victim, victim))
            {
                continue;
            }

            if (hit.Part == BodyPartKind.Head && _headSpeed <= 0f)
            {
                _headSpeed = hit.Speed;
            }
            else if (hit.Part != BodyPartKind.Head)
            {
                _bodyPart ??= hit.Part;
            }
        }
    }

    /// <summary>1 回の打ちを締める（結果を記録し、回数を数え、次の打ちへ測りを戻す）。</summary>
    public void Finish()
    {
        LastPeakTip = _peak;
        LastHeadSpeed = _headSpeed;
        LastBodyPart = _bodyPart;
        LastFlags = Ledger?.Flags ?? StrikeEvents.None;
        Last = _headSpeed > 0f ? StrikeOutcome.HeadHit : _bodyPart is not null ? StrikeOutcome.BodyHit : _clash ? StrikeOutcome.Blocked : StrikeOutcome.Miss;
        var (shots, heads, blocks, misses, bodies) = Tally;
        Tally = (shots + 1, heads + (Last == StrikeOutcome.HeadHit ? 1 : 0), blocks + (Last == StrikeOutcome.Blocked ? 1 : 0),
            misses + (Last == StrikeOutcome.Miss ? 1 : 0), bodies + (Last == StrikeOutcome.BodyHit ? 1 : 0));
        (_peak, _headSpeed, _clash, _bodyPart) = (0f, 0f, false, null);
        _mine = null;
    }
}

/// <summary>Studio の打ち込みの打ち手（1 回ずつ合図で打つ）。</summary>
public interface IStrikeAttacker : IFighterControl
{
    /// <summary>測り（結果・回数）。</summary>
    public StrikeMeter Meter { get; }

    /// <summary>構えで待っていて、次の合図を受けられる。</summary>
    public bool Idle { get; }

    /// <summary>1 回打つ（待っているときだけ効く）。</summary>
    public void Fire();

    /// <summary>世界を 1 歩進めるたびに呼ぶ。</summary>
    public void Observe();

    /// <summary>世界・自分・標的を結ぶ。</summary>
    public void Bind(BoxingGame game, Fighter self, Fighter victim);

    /// <summary>刃先の速さの目標 [m/s]（振りの時間を直す打ち手だけ。型で振る打ち手では無視する）。</summary>
    public float TargetTipSpeed { get; set; }

    /// <summary>間合いの取り方 [m]（正で遠く）。型で振る打ち手は技の間合いで止まるので効かない。</summary>
    public float Standoff { get; set; }

    /// <summary>Standoff が効く打ち手か。</summary>
    public bool SupportsStandoff { get; }
}
