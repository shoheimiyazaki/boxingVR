using System.Numerics;
using MiniRing.Bots;
using MiniRing.Replay;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 棒を手の中で滑らせる握り（<see cref="HandCommand.Slide"/>、2026-11-17）: 滑っている手は棒に力を伝えない・片手で握ると手首のモーメントが効き、
/// 両手で握ると手首のサーボは外れる・手の目標の距離と握りの間隔の矛盾は棒の中心に近い方の手が滑って詰める・手を入れ替えても棒は落ちない・
/// 記録に Slide が残って再現できる。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class SlideGripTests
{
    private const float Dt = 1f / 60f;

    /// <summary>
    /// 握り直しの許し（<see cref="FighterTuning.SupportGripReach"/>）は 2 cm から 3 cm にする（以下は人形の単位。人の大きさで 3 cm → 8.5 cm）。49（足の滑りの直し）の前は、止まっている間に体が 7 cm ほど流れて
    /// 拳を握る点の 2 cm 内へ運んでいたが、直した後の体は動かず、腕の届く限りの所に置いた拳は目標から 1.7 cm 手前（腕の力と重さのつり合い）で止まる
    /// （棒の軸からの距離 2.2〜2.9 cm を測った。probe）。VR の手の許し（実際の手で 15 cm ほど）よりずっと小さい 3 cm のまま。
    /// </summary>
    private static readonly FighterTuning RigTuning = FighterTuning.Default with { SupportGripReach = 0.0845f };

    private sealed class Scripted(Func<FighterSense, FighterCommand> read) : IFighterControl
    {
        public FighterCommand Read(in FighterSense sense, float dt) => read(sense);
    }

    /// <summary>棒を両手で構える CPU。edit は（歩の番号、構えの指令、この装置）→ 実際に出す指令。</summary>
    private sealed class Rig : IDisposable
    {
        public readonly BoxingGame Game;
        public int Step;

        public Rig(Func<int, FighterCommand, Rig, FighterCommand> edit)
        {
            Game = new BoxingGame(RigTuning, seed: 1, corners: new BoxingCorners("slide",
                _ => new Scripted(s => edit(Step, FormSwordsman.GuardCommand(WeaponKind.Staff, s, Vector3.UnitZ, 1.007f, 0.5f), this)),
                _ => new StandGuard(), CpuWeapon: WeaponKind.Staff, CpuTwoHanded: true));
        }

        public Fighter Cpu => Game.Cpu;

        public Weapon Staff => Game.WeaponOf(Game.Cpu)!;

        public void Run(int steps)
        {
            for (var i = 0; i < steps; i++)
            {
                Game.Step(default, Dt);
                Step++;
            }
        }

        public Vector3 Axis() => Vector3.Transform(Vector3.UnitX, Game.World.GetState(Staff.Body.BodyId).Orientation);

        public Vector3 Center() => Game.World.GetState(Staff.Body.BodyId).Position;

        private (Vector3 Center, Vector3 Axis)? _pin;

        /// <summary><see cref="On"/> の基準を、今の棒の姿に置き直す（片手で支えて垂れた棒の上へ、もう一方の手を置き直すとき。VR で見えている棒へ手を伸ばすのと同じ）。</summary>
        public void Repin() => _pin = (Center(), Axis());

        /// <summary>
        /// 最初に呼んだとき（<see cref="Repin"/> の後はその時）の棒の上の、ローカル X の点へ拳を置く目標（体フレーム）。VR で手を棒の上に置くのと同じ。
        /// 棒の今の位置ではなく最初の位置を基準にする（今の位置から決めると、棒が垂れるのに目標も付いて下がり、支えが無くなる）。
        /// </summary>
        public Vector3 On(float x)
        {
            var (center, axis) = _pin ??= (Center(), Axis());
            return Cpu.Frame.WorldToLocal(center + (axis * x));
        }

        /// <summary>握っていない手を棒の上へ持っていく目標: 見えている棒の今の姿（片手で支えた棒は垂れて揺れる）のローカル X の点。握り直した手は、握った時点の棒の上に置いたままにする（今の姿に付け続けると、握り直した手が棒を引くのに目標も動いて暴走する）。</summary>
        public Vector3 OnNow(float x)
        {
            _pinNow ??= Step >= 671 && Cpu.GripX(Hand.Right) is not null ? (Center(), Axis()) : null;
            var (center, axis) = _pinNow ?? (Center(), Axis());
            return Cpu.Frame.WorldToLocal(center + (axis * x));
        }

        private (Vector3 Center, Vector3 Axis)? _pinNow;

        public void Dispose() => Game.Dispose();
    }

    private const float RightX = 0.5f * Weapon.StaffHandSpacing;

    /// <summary>前の手の目標を握りの間隔より広げる量 [m]（<see cref="WhenTheHandTargetsAreFurtherApartThanTheGrips_TheHandNearerTheMiddleSlides_TheOuterOneStays"/>）。</summary>
    private const float Stretch = 0.11f;

    /// <summary>
    /// 左手を滑らせて棒の上へ置き直す所 [m]（右手の握りより後ろへ）: 握りの間隔が 0.31 m だったときと同じ棒の上の点（右手から 0.493 m 後ろ）。
    /// 間隔を肩幅 0.40 m へ広げた分だけ下げる量を減らす（同じ下げる量だと両手の目標の開きが腕の届く幅を越える）。
    /// </summary>
    private const float RegripBack = 0.338f - (Weapon.StaffHandSpacing - 0.3099f);

    [TestMethod]
    public void ASlidingHand_DoesNotPushTheStaff()
    {
        // 右手だけが握る（左手は滑らせ続ける）。左手の目標を大きく振り回しても、棒の動きは左手を動かさないときとほぼ同じで、
        // 左手が握ったまま同じように振り回す（握りが引かれる）ときよりずっと小さい。
        FighterCommand Edit(int step, FighterCommand guard, bool swing, bool slide)
        {
            if (step < 252)
            {
                return guard;
            }

            var left = guard.Left with { Slide = slide };
            if (swing)
            {
                var phase = (step - 252) * Dt * 3.575f;
                left = left with { TargetLocal = left.TargetLocal + new Vector3(0.5634f * MathF.Sin(phase), 0.4225f * MathF.Cos(phase), 0.2817f * MathF.Sin(2f * phase)) };
            }

            return guard with { Left = left };
        }

        using var still = new Rig((s, g, _) => Edit(s, g, swing: false, slide: true));
        using var swung = new Rig((s, g, _) => Edit(s, g, swing: true, slide: true));
        using var dragged = new Rig((s, g, _) => Edit(s, g, swing: true, slide: false));
        foreach (var rig in new[] { still, swung, dragged })
        {
            rig.Run(252);
            Assert.IsNotNull(rig.Cpu.GripX(Hand.Left), "both hands hold the staff before the left one slides");
            rig.Run(151);
        }

        Assert.IsNull(swung.Cpu.GripX(Hand.Left), "the left hand does not hold the staff while it slides");
        Assert.IsNotNull(swung.Cpu.GripX(Hand.Right));
        Assert.IsTrue(swung.Cpu.Wields(Hand.Left) && swung.Cpu.Wields(Hand.Right), "the staff is still the fighter's");
        Assert.AreEqual(Vector3.Zero, swung.Cpu.HandPush(Hand.Left), "a sliding hand's push is not counted into the staff's strike");
        Assert.IsFalse(swung.Cpu.HasWristServo(Hand.Left), "no wrist on a sliding hand");

        // 棒の位置は体（骨盤）に対して測る: 左腕を振る反作用で体全体が揺れる分は、握っていても滑らせていても同じで、棒への力の違いではない。
        Vector3 InBody(Rig r) => r.Center() - r.Cpu.PelvisPosition;
        var free = Vector3.Distance(InBody(still), InBody(swung));
        var pulled = Vector3.Distance(InBody(still), InBody(dragged));
        var freeAngle = MathF.Acos(Math.Clamp(Vector3.Dot(still.Axis(), swung.Axis()), -1f, 1f));
        var pulledAngle = MathF.Acos(Math.Clamp(Vector3.Dot(still.Axis(), dragged.Axis()), -1f, 1f));
        Console.WriteLine($"staff moved by a free swinging hand {free * 100:0.0} cm / {freeAngle:0.00} rad; by a gripping swinging hand {pulled * 100:0.0} cm / {pulledAngle:0.00} rad");
        Assert.IsLessThan(0.5f * (pulled + 2.817e-3f), free, "a swinging free hand drags the staff far less than a gripping one does");
        Assert.IsLessThan(0.6f * (pulledAngle + 1e-3f), freeAngle, "and turns it far less");
        Assert.IsLessThan(0.15f, freeAngle);
    }

    [TestMethod]
    public void TwoHandsGripping_HaveNoWristServo_OneHandGripping_HasOne()
    {
        using var rig = new Rig((step, g, _) => step < 252 ? g : g with { Left = g.Left with { Slide = step is >= 252 and < 336 } });
        rig.Run(251);
        Assert.IsNotNull(rig.Cpu.GripX(Hand.Left));
        Assert.IsNotNull(rig.Cpu.GripX(Hand.Right));
        Assert.IsFalse(rig.Cpu.HasWristServo(Hand.Left), "two hands: the staff turns by the couple of the two fists alone");
        Assert.IsFalse(rig.Cpu.HasWristServo(Hand.Right));
        rig.Run(67);
        Assert.IsNull(rig.Cpu.GripX(Hand.Left));
        Assert.IsTrue(rig.Cpu.HasWristServo(Hand.Right), "one hand gripping: its wrist holds the orientation");
        Assert.IsFalse(rig.Cpu.HasWristServo(Hand.Left));
        rig.Run(201);
        Assert.IsNotNull(rig.Cpu.GripX(Hand.Left), "the left hand takes hold again when it is back on the staff");
        Assert.IsFalse(rig.Cpu.HasWristServo(Hand.Right), "and the right wrist lets go again");
    }

    [TestMethod]
    public void OneHandGripping_TurnsTheStaffTowardTheOrientationTarget()
    {
        // 右手だけ握り、向きの目標を方位角で 0.8 rad 回す: 棒の向きが目標へ近づく（手首のモーメントが効く）。
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.8f);
        using var rig = new Rig((step, g, _) =>
        {
            if (step < 252)
            {
                return g;
            }

            var q = g.Right.Orientation ?? Quaternion.Identity;
            return g with
            {
                Left = g.Left with { Slide = true },
                Right = g.Right with { Orientation = Quaternion.Concatenate(q, turn) },
            };
        });
        rig.Run(252);
        var before = rig.Axis();
        rig.Run(201);
        var after = rig.Axis();
        var turned = MathF.Acos(Math.Clamp(Vector3.Dot(before, after), -1f, 1f));
        Assert.IsGreaterThan(0.3f, turned, "the wrist turned the staff toward the new orientation");
    }

    /// <summary>左手を滑らせて棒の後ろへ <paramref name="back"/> の所に置き直し、それから握り直す指令の列（右手は構えのまま）。</summary>
    private static Func<int, FighterCommand, Rig, FighterCommand> LeftMovedBack(float back, Func<int, FighterCommand, Rig, FighterCommand>? after = null) => (step, g, rig) =>
    {
        if (step < 252)
        {
            return g;
        }

        if (step == 386)
        {
            // 握り直す手は、片手で支えて垂れた今の棒の上へ置く（2026-11-29、体の版 110）。前は両手で構えていたときの棒の姿のまま置いていたが、
            // 肩の関節が開かなくなって（45 Hz）腕が伸びなくなると、垂れた棒の軸から 10 cm 離れた所で拳が止まり、握り直せなかった
            // （前は肩の 2 点が 3〜9 cm 開いて届いていた。拳と目標は 3 cm、目標が棒の軸から 10 cm）。
            rig.Repin();
        }

        var left = g.Left with { TargetLocal = rig.On(-RightX - back) };
        var right = g.Right with { TargetLocal = rig.On(RightX) };
        if (step < 386)
        {
            return g with { Left = left with { Slide = true }, Right = right };
        }

        return after is null ? g with { Left = left, Right = right } : after(step, g with { Left = left, Right = right }, rig);
    };

    [TestMethod]
    public void AHandSlidesToANewPlace_AndTakesHoldThere()
    {
        // 左手を置き直す所: 2026-12-04（体の版 116、クーロン摩擦）。前は 0.338 m（右手から 0.74 m 後ろ）。この距離は両手の目標の開きが腕の届く幅の端で、
        // 拳は目標の 10 cm 手前の腕の限りで止まり、棒の面から握りの許し（拳の半径 + 棒の半径 = 8.45 cm）にちょうど入る所だった。足が床に正しい摩擦で付くと
        // 体の立ち姿が 3〜5 cm ずれ（骨盤 4 cm 後ろ・5 cm 低い）、同じ距離だと拳は軸から 8.65 cm で止まり 2 mm 届かない（握り直しは棒の軸との距離だけで決まる）。
        // 握りは摩擦でなく玉継手と指令で決まるので仕組みは変わっていない。腕の届く幅の端でなく、もう一方のテストと同じ点（0.248 m）に置く
        // （0.338 / 0.31 / 0.28 / 0.248 / 0.20 m で確かめた: 0.31 m 以下は握り直す。0.248 m は右手の握りも 0.0845 m 以内に収まる）。
        const float Back = RegripBack;
        using var rig = new Rig(LeftMovedBack(Back));
        rig.Run(252);
        Assert.AreEqual(-RightX, rig.Cpu.GripX(Hand.Left)!.Value, 2.817e-3f);
        rig.Run(101);
        Assert.IsNull(rig.Cpu.GripX(Hand.Left));
        rig.Run(134);
        var left = rig.Cpu.GripX(Hand.Left);
        Assert.IsNotNull(left, "the left hand took hold again further back");
        Assert.AreEqual(-RightX - Back, left.Value, 0.0845f, "at the place the hand was put on the staff");
        Assert.AreEqual(RightX, rig.Cpu.GripX(Hand.Right)!.Value, 0.0845f);
    }

    [TestMethod]
    public void WhenTheHandTargetsAreFurtherApartThanTheGrips_TheHandNearerTheMiddleSlides_TheOuterOneStays()
    {
        // 左手の握り直す所は、握りの間隔が 0.31 m だったときと同じ棒の上の点（右手から 0.493 m 後ろ）。間隔を肩幅 0.40 m へ広げた分だけ下げる量を減らす
        // （同じ下げる量だと両手の目標の開きが腕の届く幅を越え、外の手まで滑った）。
        var back = RegripBack;
        using var rig = new Rig(LeftMovedBack(back, (step, g, r) =>
            // 前の手の目標を棒に沿って 17 cm 前へ: 目標の距離が握りの間隔より 17 cm 広い。2026-11-27（基準の体）: 28 → 17 cm。基準の体の肩（胸 40 cm 幅）では、28 cm 広げると
            // 外の手（左）まで 5 cm 滑った（-0.413 → -0.465）。両手の目標の開きが腕の届く幅を越える境は 22 cm で外の手が 2 cm、17 cm 以下では 0（17・12・6 cm で確かめた）。
            // 境の下では外の手は動かず、前の手が目標の分だけ滑る（0.235 → 0.405）。
            // 2026-12-04（体の版 116、クーロン摩擦）: 17 → 11 cm。立ち姿が 3〜5 cm ずれて、左手が握り直す所が -0.411 → -0.394 と中心に寄った（腕の届く限り）。
            // 前の手は滑って外の手の中心からの距離（0.394）に並ぶと、役割が入れ替わって元の外の手が詰める側になる。前の手の行き先 = 握りの間隔の指令 − 0.394 が
            // 外の手の 0.394 を超えない境は 14 cm（旧摩擦では 17 cm）。17 cm はその境の上で外の手が 1.4 cm 滑った（15 cm で 0.5 cm、13 cm 以下で 0）。
            // 境から 3 cm 下の 11 cm にする（前の手が 0.254 → 0.364 と目標の分だけ滑ることは変わらない）。
            step < 554 ? g : g with { Right = g.Right with { TargetLocal = r.On(RightX + Stretch) } }));
        rig.Run(553);
        var leftBefore = rig.Cpu.GripX(Hand.Left);
        var rightBefore = rig.Cpu.GripX(Hand.Right);
        Assert.IsNotNull(leftBefore, "the left hand took hold again further back");
        Assert.IsNotNull(rightBefore);
        Assert.IsLessThan(-RightX - 0.1408f, leftBefore.Value, "the left grip is now further back along the staff");

        rig.Run(151);
        var leftAfter = rig.Cpu.GripX(Hand.Left)!.Value;
        var rightAfter = rig.Cpu.GripX(Hand.Right)!.Value;
        Assert.AreEqual(leftBefore.Value, leftAfter, 2.817e-4f, "the outer hand does not move on the staff");
        Assert.AreEqual(rightBefore.Value + Stretch, rightAfter, 0.0845f, "the hand nearer the middle slid toward the front end to widen the grips");
    }

    [TestMethod]
    public void SwappingHands_TheStaffIsNotDropped_AndTheReleasedHandCanTakeHoldAgain()
    {
        // 49: 右手の握り直す点は、棒の垂れが落ち着いた 671 歩目（人形の単位で 400 歩目）の棒の上に取る（左手 1 本で持つ間、棒は左手首を軸に垂れ続ける）。
        // 右手を離して前へ滑らせる間、左手が 1 本で持つ。右手は前の別の所で握り直す。向きの指令は無し（1 本で握った手は握った瞬間の向きを保つ）。
        const float Forward = 0.4225f;
        using var rig = new Rig((step, g, r) =>
        {
            if (step < 252)
            {
                return g;
            }

            var right = g.Right with { Orientation = null, TargetLocal = step >= 504 ? r.OnNow(Forward) : r.On(RightX), Slide = step is >= 504 and < 671 };
            return g with { Left = g.Left with { Orientation = null, TargetLocal = r.On(-RightX) }, Right = right };
        });
        rig.Run(252);
        var startAxis = rig.Axis();
        rig.Run(319);
        Assert.IsNull(rig.Cpu.GripX(Hand.Right), "the right hand let go");
        Assert.AreEqual(-RightX, rig.Cpu.GripX(Hand.Left)!.Value, 2.817e-3f, "the left hand holds the staff where it was");
        Assert.IsTrue(rig.Cpu.Wields(Hand.Right) && rig.Cpu.Wields(Hand.Left), "the fighter still wields the staff");
        Assert.IsTrue(rig.Cpu.HasWristServo(Hand.Left), "the left wrist carries the staff alone");
        var leftAnchor = rig.Center() + (rig.Axis() * rig.Cpu.GripX(Hand.Left)!.Value);
        Assert.IsLessThan(RigTuning.SupportGripReach, Vector3.Distance(leftAnchor, rig.Cpu.GloveCenter(Hand.Left)),
            "the grip point stays with the supporting hand");
        // 垂れは片手から棒の重心（真ん中）までのてこ（握りの間隔の半分）に比例して増える: 2026-11-27 に握りの間隔を前の体の肩幅 0.31 m から今の肩幅 0.40 m へ広げた分だけ上限を広げる（0.6 rad は 0.31 m で決めた値）。
        Assert.IsLessThan(0.6f * Weapon.StaffHandSpacing / 0.3099f, MathF.Acos(Math.Clamp(Vector3.Dot(startAxis, rig.Axis()), -1f, 1f)), "and kept its direction roughly (one wrist at a third of the strength sags a little under the staff weight)");
        rig.Run(201);
        Assert.IsGreaterThan(RightX + 0.0845f, rig.Cpu.GripX(Hand.Right)!.Value, "the right hand takes hold again, further along than before");
        Assert.AreEqual(Forward + RightX, rig.Cpu.GripX(Hand.Right)!.Value - rig.Cpu.GripX(Hand.Left)!.Value, 0.0845f, "the grips settle to the span of the hand targets (the left hand, now the nearer to the middle, slid back to match)");
        Assert.IsFalse(rig.Cpu.HasWristServo(Hand.Left), "two hands again: no wrist");
    }

    [TestMethod]
    public void ANonSlidingWeapon_IgnoresTheSlideCommand()
    {
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("katana",
            _ => new Scripted(s =>
            {
                var guard = FormSwordsman.GuardCommand(WeaponKind.Katana, s, Vector3.UnitZ, 1.007f, 0.5f);
                return guard with { Left = guard.Left with { Slide = true }, Right = guard.Right with { Slide = true } };
            }),
            _ => new StandGuard(), CpuWeapon: WeaponKind.Katana, CpuTwoHanded: true));
        for (var i = 0; i < 403; i++)
        {
            game.Step(default, Dt);
        }

        Assert.AreEqual(Hand.Left, game.Cpu.SupportOf(Hand.Right), "a katana is gripped where it is made to be, whatever the Slide flag says");
        Assert.IsNotNull(game.Cpu.GripX(Hand.Right));
        Assert.IsTrue(game.Cpu.HasWristServo(Hand.Right) && game.Cpu.HasWristServo(Hand.Left), "both wrists work as before");
    }

    [TestMethod]
    public void TheSlideFlags_AreRecorded_AndTheMatchReplaysBitForBit()
    {
        var corners = BotCatalog.Corners("boxer") with { PlayerWeapon = WeaponKind.Staff, PlayerTwoHanded = true };
        using var game = new BoxingGame(seed: 3, corners: corners);
        using var stream = new MemoryStream();
        using (var recorder = new ReplayRecorder(stream, game, "test"))
        {
            for (var i = 0; i < ReplayRecorder.ChecksumInterval * 3; i++)
            {
                var guard = FormSwordsman.GuardCommand(WeaponKind.Staff, game.PlayerSense, Vector3.UnitZ, 1.007f, 0.5f);
                var slideLeft = i is >= 70 and < 110;
                var slideRight = i is >= 130 and < 150;
                var command = guard with { Left = guard.Left with { Slide = slideLeft }, Right = guard.Right with { Slide = slideRight } };
                recorder.Step(game, new BoxingInput(command), Dt);
            }
        }

        var data = ReplayFile.Read(new MemoryStream(stream.ToArray()));
        Assert.IsTrue(data.Steps[80].Input.Player.Left.Slide, "the Slide flag survives the file");
        Assert.IsFalse(data.Steps[80].Input.Player.Right.Slide);
        Assert.IsTrue(data.Steps[140].Input.Player.Right.Slide);
        Assert.IsFalse(data.Steps[20].Input.Player.Left.Slide);
        Assert.IsTrue(ReplayPlayer.Verify(data).Reproduced, "the recording replays to the same checksums");
    }
}
