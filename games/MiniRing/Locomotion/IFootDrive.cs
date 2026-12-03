namespace MiniRing.Locomotion;

/// <summary>足の駆動の種類（<see cref="LocomotionTuning.FootDrive"/>）。部品を積んだ制御（<see cref="StandController"/>）の下の段（足ごとの力・圧力中心をどう出すか）を差し替える。</summary>
public enum FootDriveKind
{
    /// <summary>関節の道: 足の作用（F2）+ 脚（F3）が、足首・つま先・股・膝のトルクで足ごとの床の力・圧力中心を出す（<see cref="JointFootDrive"/>）。</summary>
    Joint,

    /// <summary>対の道: 足ごとの床の力を、足裏の点を通る支えの対（骨盤と足の部位の同じ作用線の体の中の力）で出す。脚の関節は体重を運ばず、内蔵サーボが形を保つ（<see cref="PairFootDrive"/>。<c>SilenceLegServos</c> は偽）。</summary>
    Pair,
}

/// <summary>足の駆動の結果（診断）。</summary>
/// <param name="Saturated">指令の圧力中心が足の押せる範囲の外で、内側へ寄せた。</param>
/// <param name="NonFiniteSkips">非有限のトルクを捨てた数（試合は止めず、その関節の駆動を飛ばす）。</param>
internal readonly record struct FootDriveResult(bool Saturated, int NonFiniteSkips);

/// <summary>
/// 足の駆動の継ぎ目（docs/plans/LOWER_BODY_COMPONENTS_PLAN.md）: F5（立脚の配り）が決めた足ごとの指令（<see cref="FootCommand"/>: 床が足へかける力・圧力中心）を、
/// 実際の体へどう出すかの差し替え口。上（F4〜F7）は足のどの関節がどれだけ働くかを知らず、この口だけを使う。
/// 実装は体へ力を掛ける（関節トルクの入口 <see cref="Fighter.ApplyJointTorque"/> など）。呼び出しは毎物理の歩に、足ごとに 1 回。
/// 遊脚（<see cref="Drive"/> の <c>swing</c> が null でない）は、床の力は 0 で、足首を目標の経路へ運ぶ。
/// </summary>
internal interface IFootDrive
{
    /// <summary>立っているときの脚の姿勢を基準に取る（落ち着いたとき・立ち直したときに呼ぶ）。</summary>
    public void CapturePosture(Fighter fighter);

    /// <summary>体重 [N]（体の質量は部位が切り落とされると変わる）。配りの正規化と足の作用の尺度を合わせる。</summary>
    public void SetWeight(float weight);

    /// <summary>足 <paramref name="foot"/> を駆動する。<paramref name="floorY"/> は床の高さ。</summary>
    public FootDriveResult Drive(Fighter fighter, int foot, in FootCommand command, SwingTarget? swing, float floorY, float dt);
}

/// <summary>足の駆動の作り方（<see cref="LocomotionTuning.FootDrive"/> で選ぶ）。</summary>
internal static class FootDrives
{
    internal static IFootDrive Create(LocomotionTuning tuning, float weight) => tuning.FootDrive switch
    {
        FootDriveKind.Joint => new JointFootDrive(tuning, weight),
        FootDriveKind.Pair => new PairFootDrive(tuning, weight),
        _ => throw new ArgumentOutOfRangeException(nameof(tuning), tuning.FootDrive, "知らない足の駆動の種類。"),
    };
}
