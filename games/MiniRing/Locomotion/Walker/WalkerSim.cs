using System.Numerics;
using Aigis.Physics;

namespace MiniRing.Locomotion.Walker;

/// <summary>
/// 簡略の二足の体を平らな床に立たせ、歩行の制御で歩かせる場（試験・動画の道具が共有する）。240 Hz の固定の歩で、毎歩
/// 測り（<see cref="WalkerSupport.Measure"/>）→ 歩行の制御（<see cref="WalkController.Update"/>）→ 支えの層（<see cref="WalkerSupport.Run"/>）→ 物理の歩、の順に進める。
/// 外から体へ力を足すのは、試験の押し（<see cref="Push"/>）だけ。
/// </summary>
public sealed class WalkerSim : IDisposable
{
    /// <summary>物理の固定の歩 [s]（試合と同じ 240 Hz）。</summary>
    public const float Dt = 1f / 240f;

    /// <summary>床の上の面の高さ。</summary>
    public const float FloorY = 0f;

    private readonly List<WalkFrame> _frames = new();

    /// <summary>
    /// 作る。<paramref name="fighter"/> は体の寸法・質量・関節の値の出どころ。既定は足裏だけで立つ層の設定 <see cref="FighterTuning.LocomotionStand"/>
    /// （既存のバランスの作業と同じ: 脚の関節の位置の拘束 45 Hz。基準の体の 8.9 Hz では、すね 3 kg に体重の半分が掛かると関節が 4 cm たわみ、
    /// 脚の静力学のトルクが床の力にならずに膝が伸び切った）。
    /// </summary>
    public WalkerSim(WalkerTuning? tuning = null, FighterTuning? fighter = null, LocomotionTuning? contact = null)
    {
        Tuning = tuning ?? new WalkerTuning();
        var body = fighter ?? FighterTuning.LocomotionStand;
        // 摩擦は接触の面全体の係数（totalFriction）: Bepu 2.4 の凸の接触は係数を接触の点の数で割って効かせ、平らに着いた足（4 点）は係数 1 でも重さの 0.25 倍の
        // 水平の力で滑った（測り: 前へ 1 m/s の押しの踏み込みの後、前の足が体重を受けたまま 30 cm 前へ滑り 45° 回った。WalkerProbe.BoxFriction）。
        World = new PhysicsWorld(conserveAngularMomentum: body.JointDrive, totalFriction: true);
        World.AddStaticBox(new Vector3(0f, FloorY - 0.5f, 0f), new Vector3(20f, 0.5f, 20f));
        Body = WalkerBody.Build(World, body, (contact ?? new LocomotionTuning()).FootContactHz, new Vector3(0f, FloorY, 0f), Tuning.StandLegShare,
            Tuning.UpperRadius, Tuning.UpperSwingLimit, Tuning.UpperServoHz);
        Upper = new UpperBody(Body, Tuning);
        Support = new WalkerSupport(Body, Upper, Tuning, FloorY);
        Controller = new WalkController(Body, Support, Tuning);
        Support.Measure(Dt);
    }

    /// <summary>調整値。</summary>
    public WalkerTuning Tuning { get; }

    /// <summary>物理の世界。</summary>
    public PhysicsWorld World { get; }

    /// <summary>体。</summary>
    public WalkerBody Body { get; }

    /// <summary>上半身の質点の制御（支えの層が毎歩、頼みを渡して呼ぶ）。</summary>
    public UpperBody Upper { get; }

    /// <summary>支えの層。</summary>
    public WalkerSupport Support { get; }

    /// <summary>歩行の制御。</summary>
    public WalkController Controller { get; }

    /// <summary>経過時間 [s]。</summary>
    public float Time { get; private set; }

    /// <summary>毎歩の記録。</summary>
    public IReadOnlyList<WalkFrame> Frames => _frames;

    /// <summary>直前の歩で支えの層が返した指令の側の値（足ごとの力・トルク）。</summary>
    public SupportReport? LastRun { get; private set; }

    /// <summary>直前の歩で渡した支えの層への指令。</summary>
    public SupportCommand LastCommand { get; private set; }

    /// <summary>1 歩進める（前進の入力 <paramref name="forward"/>）。</summary>
    public WalkFrame Step(bool forward)
    {
        var command = Controller.Update(forward, Dt);
        var commanded = Support.Run(command, Dt);
        LastCommand = command;
        LastRun = commanded;
        World.Step(Dt);
        Time += Dt;
        Support.Measure(Dt);
        var frame = Controller.Record(Time, forward, command, commanded);
        _frames.Add(frame);
        return frame;
    }

    /// <summary><paramref name="seconds"/> 秒、場を見て決める入力 <paramref name="forward"/> で進める（<see cref="WalkerScenes"/>）。</summary>
    public void Run(float seconds, Func<WalkerSim, bool> forward, Action<WalkFrame>? observe = null)
    {
        ArgumentNullException.ThrowIfNull(forward);
        var steps = (int)MathF.Round(seconds / Dt);
        for (var i = 0; i < steps; i++)
        {
            var frame = Step(forward(this));
            observe?.Invoke(frame);
        }
    }

    /// <summary>
    /// 押し（試験用）: 体の全部の部位の速さを同じ <paramref name="deltaVelocity"/> だけ変える（体全体の重心の速さの変化 = これ。部位どうしの相対の動きは変えない）。
    /// 押しの強さを重心の速さの変化で言う: 0.3 m/s ≈ 肩を押される、1 m/s ≈ 強い蹴り（体重 75 kg に 75 N·s）。
    /// </summary>
    public void Push(Vector3 deltaVelocity)
    {
        foreach (var id in Body.AllBodies)
        {
            World.ApplyLinearImpulse(id, deltaVelocity * World.GetMass(id));
        }
    }

    public void Dispose() => World.Dispose();
}
