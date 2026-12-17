using System.Numerics;
using MiniRing.Bots;

namespace MiniRing.Training;

/// <summary>
/// 袋に入った 1 発（<see cref="BagMeter"/>）。<paramref name="Impulse"/> は打ち込みの間（最初の接触から <see cref="BagMeter.ImpactWindow"/>）に拳が袋へ渡した力積の大きさ [N·s]（= 袋が受け取った運動量）、
/// <paramref name="Energy"/> はその力積が止まった袋に与える運動エネルギー J²/(2M) [J]（袋の揺れの今の向きに依らない、拳の重さの物差し）。
/// <paramref name="Speed"/> は触れる直前の歩の、袋に対する拳の近づく速さ [m/s]。
/// </summary>
public readonly record struct BagPunch(float Time, Hand Hand, Technique? Technique, int Round, float Impulse, float Energy, float Speed, Vector3 Point = default, float ImpactMass = 0f);

/// <summary>
/// 袋に入った力積を 1 発ごとに数える（読むだけ: 世界を変えない。<see cref="Aigis.Physics.PhysicsWorld.ContactForcesOn"/>）。毎歩の後に <see cref="Observe"/> を呼ぶ。
/// 接触の力積（法線 ＋ 摩擦）を、近い方の拳（練習生のグローブの中心から <see cref="HandRadius"/> の内）に割り振り、その手の接触が <see cref="Gap"/> 秒途切れたら 1 発を閉じる。
/// 押し付けたままの接触で数字を膨らませないよう、力積は最初の接触から <see cref="ImpactWindow"/> 秒の分だけを足す（拳が袋を打つ衝突の時間。それより後は腕で押している）。
/// </summary>
public sealed class BagMeter
{
    /// <summary>
    /// 1 発の力積を足す、最初の接触からの時間 [s]。拳が袋を打つ衝突の時間（実物で 10〜30 ms）。
    /// 0.1 s にすると腕で押し込む分まで入り、腕だけの拳（体を乗せない）の方が大きく出た（ストレート: 腕だけ 33.1 N·s・体を乗せる 26.6 N·s）。
    /// 0.03 s なら打ち抜きの分だけで、体を乗せた拳が上（17.4 対 15.3 N·s、4.7 対 2.9 J。BagDriveProbe、計画 §3）。
    /// </summary>
    public const float DefaultImpactWindow = 0.03f;

    /// <summary>この測りの打ち込みの時間 [s]（既定 <see cref="DefaultImpactWindow"/>）。</summary>
    public float ImpactWindow { get; init; } = DefaultImpactWindow;

    /// <summary>その手の接触がこれだけ途切れたら 1 発を閉じる [s]（打ち込みの中で接触の点が一瞬離れても 1 発に数える長さ）。</summary>
    public const float Gap = 0.06f;

    /// <summary>接触の点が拳のものとみなす、グローブの中心からの距離 [m]（グローブの大きさ: 拳の半径 ＋ 詰め物）。</summary>
    public const float HandRadius = 0.2f;

    /// <summary>打った拳とみなす近づく速さ [m/s]（構えた拳が袋に触れているだけの接触を 1 発に数えない。<c>attacklab</c> の「動いている拳」と同じ 1 m/s）。</summary>
    public const float MinSpeed = 1f;

    private readonly List<BagPunch> _punches = [];
    private readonly Open?[] _open = new Open?[2];
    private readonly float[] _approach = new float[2];

    public IReadOnlyList<BagPunch> Punches => _punches;

    /// <summary>直前に閉じた 1 発（HUD のメーター）。</summary>
    public BagPunch? Last => _punches.Count > 0 ? _punches[^1] : null;

    /// <summary>
    /// 1 歩の後に呼ぶ。<paramref name="trainee"/> は袋を打つ人、<paramref name="control"/> はその入力元（技の割り振りのため。null なら技は無し）、<paramref name="time"/> は今の時刻 [s]。
    /// </summary>
    public void Observe(BoxingGame game, Fighter trainee, BagWorkControl? control, float time)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(trainee);
        if (game.Bag is not { } bag)
        {
            return;
        }

        var bagState = bag.State;
        Span<Vector3> impulse = [Vector3.Zero, Vector3.Zero];
        Span<bool> touched = [false, false];
        Span<Vector3> points = [Vector3.Zero, Vector3.Zero];
        foreach (var contact in game.World.ContactForcesOn([bag.BodyId]))
        {
            var onBag = contact.A == bag.BodyId ? contact.Impulse : -contact.Impulse;
            var hand = NearestHand(trainee, contact.Point);
            if (hand is { } h)
            {
                impulse[(int)h] += onBag;
                if (!touched[(int)h]) { points[(int)h] = contact.Point; }
                touched[(int)h] = true;
            }
        }

        for (var h = 0; h < 2; h++)
        {
            var hand = (Hand)h;
            if (touched[h])
            {
                if (_open[h] is { } open && time - open.Last <= Gap)
                {
                    _open[h] = open with
                    {
                        Last = time,
                        Impulse = time - open.Start <= ImpactWindow ? open.Impulse + impulse[h] : open.Impulse,
                    };
                }
                else
                {
                    Close(h, bag.Spec.Mass);
                    // 近づく速さは、触れる前の歩（前の Observe）の値: 触れた歩の後では、接触がもう拳を止め・袋を動かしている。
                    var speed = _approach[h];
                    var round = control?.RoundIndex ?? 0;
                    var mass = trainee.ArticulatedMass(trainee.GloveBody(hand), points[h], impulse[h], speed);
                    _open[h] = new Open(time, time, impulse[h], speed, round, control?.TechniqueOf(round, hand), points[h], mass);
                }
            }
            else if (_open[h] is { } open && time - open.Last > Gap)
            {
                Close(h, bag.Spec.Mass);
            }

            _approach[h] = ApproachSpeed(trainee, hand, bagState);
        }
    }

    /// <summary>拳が袋へ近づく速さ [m/s]: 袋のその点の速さに対する拳の速さの、拳から袋の軸へ向かう水平の向きの成分。</summary>
    public static float ApproachSpeed(Fighter trainee, Hand hand, Aigis.Physics.BodyState bag)
    {
        ArgumentNullException.ThrowIfNull(trainee);
        var glove = trainee.GloveCenter(hand);
        var relative = trainee.GloveVelocity(hand) - (bag.LinearVelocity + Vector3.Cross(bag.AngularVelocity, glove - bag.Position));
        var inward = (bag.Position - glove) with { Y = 0f };
        return inward.LengthSquared() > 1e-8f ? Vector3.Dot(relative, Vector3.Normalize(inward)) : relative.Length();
    }

    /// <summary>開いている 1 発を全部閉じる（測り終わり）。</summary>
    public void Flush(float bagMass)
    {
        Close(0, bagMass);
        Close(1, bagMass);
    }

    private void Close(int h, float bagMass)
    {
        if (_open[h] is not { } open)
        {
            return;
        }

        _open[h] = null;
        if (open.Speed < MinSpeed)
        {
            return; // 構えた拳が触れていただけ
        }

        var j = open.Impulse.Length();
        _punches.Add(new BagPunch(open.Start, (Hand)h, open.Technique, open.Round, j, j * j / (2f * bagMass), open.Speed, open.Point, open.ImpactMass));
    }

    private static Hand? NearestHand(Fighter trainee, Vector3 point)
    {
        var left = Vector3.DistanceSquared(trainee.GloveCenter(Hand.Left), point);
        var right = Vector3.DistanceSquared(trainee.GloveCenter(Hand.Right), point);
        var (hand, d2) = left <= right ? (Hand.Left, left) : (Hand.Right, right);
        return d2 <= HandRadius * HandRadius ? hand : null;
    }

    private readonly record struct Open(float Start, float Last, Vector3 Impulse, float Speed, int Round, Technique? Technique, Vector3 Point, float ImpactMass);
}
