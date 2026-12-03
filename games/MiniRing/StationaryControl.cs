namespace MiniRing;

/// <summary>
/// 足を動かさない操作元（別の操作元を包む）。中身の操作元（ボット・人）の指令から、歩く向き（<see cref="FighterCommand.MoveWorld"/>）と
/// 踏み出しの目標（<see cref="FighterCommand.Step"/>）だけを 0 にし、手・顔・頭・胴のひねり・蹴りはそのまま通す。
/// 立つ制御（対の道の積み重ね）を、フットワークなしの打ち合いで確かめるためのもの
/// （docs/plans/SUPPORT_PAIR_PLAN.md B7）。入力は目標のままで、体の物理は変えない（§1.1）。
/// </summary>
public sealed class StationaryControl : IFighterControl
{
    private readonly IFighterControl _inner;

    public StationaryControl(IFighterControl inner) => _inner = inner;

    public FighterCommand Read(in FighterSense sense, float dt) =>
        _inner.Read(in sense, dt) with { MoveWorld = default, Step = default };

    public void OnPunchLanded(Hand hand, float damage) => _inner.OnPunchLanded(hand, damage);

    public void CarryOver(IFighterControl previous) => _inner.CarryOver(previous is StationaryControl s ? s._inner : previous);

    public void OnPunchTaken(in HitEvent hit) => _inner.OnPunchTaken(in hit);
}
