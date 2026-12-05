using System.Globalization;
using System.Numerics;

namespace MiniRing.Arena;

/// <summary>
/// 立ち方の見比べ（standdemo、docs/plans/PHYSICS_FOUNDATION_PLAN.md §10）: 同じ筋書き（立つ → 後ろへ押される → 前へ歩く）を、立たせる補助の違う設定で撮る。
/// 動かすのは入力（<see cref="FighterCommand"/>）と、押す 1 回の外乱（胸への力積）だけ。立つ・倒れる・しゃがむ・歩くはすべて物理。
/// </summary>
internal static class StandDemo
{
    /// <summary>
    /// 1 つの場面: 題、体の調整値、長さ [s]、途中で意識を落とすか。Push は押す速さ [m/s]（null = <see cref="PushSpeed"/>）、
    /// ShiftFrom の時刻から重心と足裏の層へ体重の置き場 Shift を渡す（null = 渡さない）。Stack は部品を積んだ制御の筋書き。
    /// </summary>
    internal sealed record Scene(string Title, FighterTuning Tuning, float Seconds, bool Faint, bool Bout = false, bool Gait = false, bool Sequence = false, StackScript? Stack = null, float? Push = null, float? ShiftFrom = null, float Shift = 0f, bool Stay = false, float? Gap = null, IReadOnlyList<(float At, float Ratio)>? Blows = null, string? Phase = null, (float Start, float Seconds, float From, float To)? ConcussionRamp = null, IReadOnlyList<(float At, float Seconds, float Left, float Forward)>? Walks = null, float WalkSpeed = 0.35f, (string Red, string Blue)? Pair = null, int? Seed = null, bool Overview = false);
    // Walks（区間 [s] と、体の向き基準の左 +1 / 右 −1・前 +1 / 後ろ −1）と WalkSpeed [m/s] は Stack の場面でだけ働く（部品を積んだ層の重心の速さの目標。Stack が無い場面に付けても何も起きない）。


    /// <summary>
    /// 部品を積んだ立つ制御（<see cref="MiniRing.Locomotion.StandController"/>）の場面の筋書き: 胸への押し（体の向きを基準に、前 <paramref name="Forward"/>・左 <paramref name="Left"/> [m/s]。0 なら押さない）を
    /// <see cref="StackPushAt"/> 秒に 1 回、<paramref name="Shift"/> が真なら体重の置き場を <see cref="StackShiftAt"/> 秒から片足（0.1）へ。
    /// </summary>
    internal sealed record StackScript(float Forward, float Left, bool Shift = false, string? Label = null, bool Uniform = false, float ShiftTarget = 0.1f);

    private const float StackPushAt = 3f;
    private const float StackShiftAt = 3f;

    private const float PushAt = 2.5f;
    private const float WalkFrom = 6f;
    private const float FaintAt = 3f;
    private const float PushSpeed = 0.6f;
    private const float WalkSpeed = 0.6f;

    private sealed class Script : IFighterControl
    {
        public float Time { get; set; }

        public bool Walk { get; set; }

        /// <summary>true なら 1 秒から 6 秒まで、相手の方へ <see cref="WalkSpeed"/> で歩く（足の運びを横から見る）。</summary>
        public bool Forward { get; set; }

        /// <summary>true なら 後退（1〜3.2 秒）→ 前進（3.5〜5.7）→ 左へ回る（6〜8）→ 右へ回る（8.3〜10.3）を、相手を向いたまま（ボクシングのフットワークを横から見る）。1 m の間合いから始める。</summary>
        public bool Sequence { get; set; }

        public FighterCommand Read(in FighterSense s, float dt)
        {
            var face = s.OpponentChest - s.Self.Origin;
            face.Y = 0f;
            face = face.LengthSquared() > 1e-6f ? Vector3.Normalize(face) : Vector3.UnitZ;
            var left = new HandCommand(AiControl.Guard(Hand.Left, s.ArmReach), false);
            var right = new HandCommand(AiControl.Guard(Hand.Right, s.ArmReach), false);
            // 後ろへ下がる（相手と組み合わずに歩きを横から見られる向き）。
            var move = Forward ? (Time is >= 1f and < 6f ? face * WalkSpeed : Vector3.Zero) : (Walk && Time >= WalkFrom ? -face * WalkSpeed : Vector3.Zero);
            if (Sequence)
            {
                var across = Vector3.Cross(Vector3.UnitY, face);
                move = Time switch
                {
                    >= 1f and < 3.2f => -face * WalkSpeed,
                    >= 3.5f and < 5.7f => face * WalkSpeed,
                    >= 6f and < 8f => across * WalkSpeed,
                    >= 8.3f and < 10.3f => -across * WalkSpeed,
                    _ => Vector3.Zero,
                };
            }

            return new FighterCommand(move, face, left, right);
        }
    }

    /// <summary>標準の関節駆動（<see cref="FighterTuning.HybridPunch"/>）。</summary>
    private static FighterTuning Standard => FighterTuning.HybridPunch;

    /// <summary>外のホバーの上向きの力を 0 にし、脚が立つ高さを保つ設定（計画 §10.11 の H0 C1 U.25 F1）。脚サーボの帯域 <paramref name="legHz"/>。</summary>
    private static FighterTuning LegsHold(float legHz) => FighterTuning.HybridPunch with
    {
        JointSupportAssist = 1f,
        HoverGravityShare = 0f,
        HoverLegHeightTarget = 1f,
        JointAssistHover = 0f,
        JointAssistCarry = 1f,
        JointAssistUpright = 0.25f,
        JointAssistFoot = 1f,
        LegServoHz = legHz,
    };

    public static IReadOnlyList<Scene> Scenes() =>
    [
        new("標準の関節駆動（補助 0.5・重力の打ち消し 100%、外から支える上向き 約 80%）", Standard, 11f, false),
        new("脚が高さを保つ・脚サーボ 22 Hz（外から支える上向き 0%、水平・傾きの補助は残る。ボクセルの体では脚が柔らかすぎる）", LegsHold(22f), 11f, false),
        new("脚が高さを保つ・脚サーボ 44 Hz（外から支える上向き 0%、水平・傾きの補助は残る）", LegsHold(44f), 11f, false),
        new("同じ 44 Hz の設定で、3 秒に意識が落ちる", LegsHold(44f), 7f, true),
    ];

    /// <summary>足の荷重を感じて運ぶ層（<see cref="FighterTuning.LoadGait"/>）: 相手の方へ歩く場面を、標準・外から運ぶ s=1・足の床反力で運ぶ s=1 と s=0.5 で。</summary>
    public static IReadOnlyList<Scene> GaitScenes()
    {
        var s1 = FighterTuning.HybridPunch with { HoverLegHeightTarget = 1f, HoverGravityShare = 0f, JointGravityTorqueShare = 1f };
        return
        [
            new("歩き: 標準の関節駆動（体は外の力で運ぶ）", Standard, 8f, false, false, true),
            new("歩き: s=1、足の床反力で運ぶ（足は低いすり足）", s1 with { LoadGait = true }, 8f, false, false, true),
            new("歩き: s=1、足の床反力で運ぶ ＋ 足をしっかり上げる（LoadGaitStep）", FighterTuning.LoadGaitStep, 8f, false, false, true),
        ];
    }

    /// <summary>ボクシングのフットワーク: 後退 → 前進 → 左へ回る → 右へ回る（相手を向いたまま、1 m の間合いから）を、標準・足をしっかり上げる歩き（LoadGaitStep）・ボクシングのフットワークで。</summary>
    public static IReadOnlyList<Scene> FootworkScenes() =>
    [
        new("フットワーク: 標準の関節駆動（体は外の力で運ぶ）", Standard, 11f, false, false, true, true),
        new("フットワーク: 足をしっかり上げる歩き（LoadGaitStep、s=1）", FighterTuning.LoadGaitStep, 11f, false, false, true, true),
        new("フットワーク: ボクシングのフットワーク（BoxingFootwork、s=0.5、速く短い踏み出し）", FighterTuning.BoxingFootwork, 11f, false, false, true, true),
    ];

    /// <summary>ボット同士の試合（swarmer 対 champion、種 4、コーナー始まり）を、標準と脚が高さを保つ設定で。</summary>
    public static IReadOnlyList<Scene> BoutScenes() =>
    [
        new("試合: 標準の関節駆動（重さは外のホバーが約 6 割）", Standard, 15f, false, true),
        new("試合: 重さの半分を脚の関節トルクへ（s = 0.5、脚サーボ 22 Hz のまま）", Mix(0.5f), 15f, false, true),
        new("試合: 重さを全部脚の関節トルクへ（s = 1、外の打ち消し 0%）", Mix(1f), 15f, false, true),
    ];

    /// <summary>重さを支える役を、外のホバーの重力の打ち消し（1 − s）から、脚の関節トルクの先出し（s）へ移した設定（脚の高さ目標 1、補助は標準 0.5、脚サーボ 22 Hz）。</summary>
    /// <summary>
    /// 床の力の出し方の見比べ（docs/plans/SUPPORT_PAIR_PLAN.md）: 外の補助 0 のまま、脚の関節トルクで立つ体（重心と足裏の層 P3a）と、支えの対（仮想の剛い脚）で立つ体。
    /// 同じ筋書き: 立つ → 2.5 秒に後ろへ押される（体の重心の速さが 0.15 m/s 変わる力積。0.24 m/s 以上は踏み出さないと倒れる）→ 5 秒から体重を前足へ 85% 寄せる。歩かない（どちらも踏み出しはまだ無い）。
    /// </summary>
    public static IReadOnlyList<Scene> PairScenes() =>
    [
        new("床の力を脚の関節トルクで（重心と足裏の層 P3a、外の補助 0）", FighterTuning.LocomotionStand, 10f, false, Push: 0.15f, ShiftFrom: 5f, Shift: 0.15f),
        new("床の力を支えの対で（骨盤と足裏の点の対の力、外の補助 0）", FighterTuning.SupportPairStand, 10f, false, Push: 0.15f, ShiftFrom: 5f, Shift: 0.15f),
        new("支えの対で、体重を前足へ 100% 寄せる（足の向きを保つ PD あり）", FighterTuning.SupportPairStand, 10f, false, Push: 0.15f, ShiftFrom: 5f, Shift: 0f),
    ];

    /// <summary>
    /// 張りを下げる見比べ（<c>standtone</c>、docs/plans/SUPPORT_PAIR_PLAN.md B7 の続き）: 構えて立つ体の意識（脳しんとう 0.7 → 1.0、張り 0.5 → 0）を 3 秒で下げる。
    /// 対の道は、脚の関節の上限が張りに比例して下がり、床の力と脚の重さを支えられなくなった分だけ膝が折れて沈む。関節の道は張りを無視して立ち続ける（DEBT）。
    /// </summary>
    public static IReadOnlyList<Scene> ToneScenes()
    {
        var pair = FighterTuning.SupportPairFight with { Locomotion = FighterTuning.SupportPairFight.Locomotion! with { StepTriggerDeficit = 0f } };
        var joint = FighterTuning.LocomotionStand with { Locomotion = new MiniRing.Locomotion.LocomotionTuning { Components = true, FootCopMarginRatio = 0.1f } };
        const string Label = "張りを下げる";
        return
        [
            new("対の道: 張りを 0.5 → 0 へ 3 秒で下げる（膝が折れて沈む）", pair, 9f, false, Stack: new StackScript(0f, 0f), Phase: Label, ConcussionRamp: (3f, 3f, 0.7f, 1f)),
            new("関節の道: 同じ（張りを無視して立ち続ける）", joint, 9f, false, Stack: new StackScript(0f, 0f), Phase: Label, ConcussionRamp: (3f, 3f, 0.7f, 1f)),
        ];
    }

    /// <summary>
    /// 対の道（部品を積んだ層 + 踏み出し）の打ち合い（<c>standfight</c>、docs/plans/SUPPORT_PAIR_PLAN.md B7）: swarmer 対 champion を足を動かさずに 1.1 m の間合いから（外から足す力 0）。
    /// 青のあごへ、頭のねじられる速さが意識を全部飛ばす速さの 0.6 倍（脳しんとう 0.36）、0.7 倍、0.8 倍の撃力を 6 秒おきに差し込む（脳しんとうは足し合わさり、ゆっくり抜ける。意識だけを落とし、頭への運動量は入れない: 24〜80 N·s は本物の拳の 2〜5 倍で、体をそのまま押し倒してしまうため）。
    /// 崩れ方は連続の物理（意識 → 張り → 脚の関節の上限 → 支えられる床の力）で、場合分けは無い。
    /// </summary>
    public static IReadOnlyList<Scene> FightScenes() =>
    [
        new("対の道の打ち合い: 足を動かさず打ち合う（外の補助 0）。あごへ効く打撃で崩れる", FighterTuning.SupportPairFight, 24f, false, Bout: true, Stay: true, Gap: 1.1f, Blows: [(6f, 0.6f), (12f, 0.7f), (18f, 0.8f)], Phase: "打ち合い"),
    ];

    /// <summary>足を使う試合の動画（<c>standfoot</c>）の場面: 対の道の体で、ボット同士（<paramref name="red"/> 対 <paramref name="blue"/>）が普通のリングで 1 試合（移動の指令は重心の速さの目標へ写る）。</summary>
    public static IReadOnlyList<Scene> FootFightScenes(string red, string blue, int seed, float seconds, FighterTuning? tuning = null)
    {
        var body = tuning ?? FighterTuning.SupportPairFight;
        var margin = body.Locomotion?.AssistSoleMargin ?? 0f;
        var aid = margin > 0f ? $"外の補助: 仮想の足裏の広げ {margin * 100f:0} cm" : "外の補助 0";
        return
        [
            new($"対の道の試合: {red} 対 {blue}（種 {seed}。足を使う。{aid}。普通のリング）", body, seconds, false, Bout: true, Pair: (red, blue), Seed: seed, Overview: true, Phase: "試合（足を使う）"),
        ];
    }

    /// <summary>
    /// 節目の動画（<c>standmilestone</c>）: 対の道（部品を積んだ層 + 踏み出し、<see cref="FighterTuning.SupportPairFight"/>）で、(a) 足を動かさずに 20 秒打ち合う（倒れない）、(b) 左へ 3 秒・右へ 3 秒歩く。
    /// 歩きは打ち合いと同じ設定で、速さの指令 0.25 m/s（歩く指令のあるときだけ参照が足裏の中心へ連続に寄る SettledOffsetWalkSpeed。standbench の左右の歩きが通る限界の近く。計画 §5.6）。
    /// </summary>
    public static IReadOnlyList<Scene> MilestoneScenes()
    {
        var walk = FighterTuning.SupportPairFight; // 打ち合いと同じ設定（歩く指令のあるときだけ、参照の寄せ方が足裏の中心へ連続に寄る: SettledOffsetWalkSpeed）
        return
        [
            new("対の道の打ち合い: 足を動かさず 20 秒（外の補助 0、体重の置き場 0.5）", FighterTuning.SupportPairFight, 20f, false, Bout: true, Stay: true, Gap: 1.1f, Phase: "打ち合い"),
            new("対の道で前後左右へ歩く: 前 → 後ろ → 左 → 右へ各 3 秒、そのたび止まって立つ（外の補助 0）", walk, 25f, false, Stack: new StackScript(0f, 0f, Label: "歩く"), Walks: [(3f, 3f, 0f, 1f), (8f, 3f, 0f, -1f), (13f, 3f, 1f, 0f), (18f, 3f, -1f, 0f)], WalkSpeed: 0.25f, Gap: 1.3f), // 間合い 1.3 m: 3.0 m では帰りの右の歩きを止めた後に倒れる（Probe_WalkGap。間合いに単調には依らず、限界の近くで揺らぐ）
        ];
    }

    private static FighterTuning Mix(float s) => FighterTuning.HybridPunch with { HoverLegHeightTarget = 1f, HoverGravityShare = 1f - s, JointGravityTorqueShare = s };

    /// <summary>場面を順に進める。画面の 2 行目に、その時の局面と骨盤の高さ・状態。</summary>
    public static string Run(IReadOnlyList<Scene> scenes, Action<BoxingGame, float, string?, string?> step)
    {
        var offset = 0f;
        foreach (var scene in scenes)
        {
            _followSide = scene.Sequence;
            _followBehind = scene.ShiftFrom is not null;
            _walkView = scene.Walks is not null;
            _overview = scene.Overview;
            var script = new Script { Walk = !scene.Faint && scene.Stack is null && scene.ShiftFrom is null, Forward = scene.Gait && !scene.Sequence, Sequence = scene.Sequence };
            var corners = scene.Stack is not null
                ? new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()) // 試験（ComponentStandTests）と同じ構えて立つだけの入力
                : scene.Bout
                ? new BoxingCorners("bout", s => Fight(scene.Pair?.Blue ?? "swarmer", s, scene.Stay), s => Fight(scene.Pair?.Red ?? "champion", s, scene.Stay), VoxelGloves: true) is var boutCorners && StartAtCenter ? boutCorners : boutCorners.StartingAtCorners()
                : scene.Sequence ? new BoxingCorners("stand", _ => script, _ => new StandGuard())
                : scene.Gait ? new BoxingCorners("stand", _ => script, _ => new StandGuard()).StartingAtCorners()
                : new BoxingCorners("stand", _ => script, _ => new StandGuard());
            corners = Stage is { } stage ? corners with { Ring = stage } : corners; // 釣り合いの舞台: コーナーからでなく中央から（舞台の始めの間 3 m）
            corners = scene.Gap is { } gap ? corners with { Ring = (corners.Ring ?? RingLayout.Boxing) with { StartGap = gap, FromCorners = false } } : corners; // 足を動かさない打ち合い: 拳の届く間合いから
            using var game = new BoxingGame(scene.Tuning, scene.Seed ?? (scene.Bout ? 4 : 1), corners);
            var pushed = false;
            var fainted = false;
            var blown = 0;
            var walkLeft = 0f;
            var walkForward = 0f;
            _walkOrigin = game.Cpu.PelvisPosition;
            // 部品を積んだ制御の場面: 押す向きは、始めの骨盤の前向き・左向き。
            var forward = Vector3.Transform(Vector3.UnitZ, game.Cpu.World.GetState(game.Cpu.Parts.Pelvis).Orientation);
            forward.Y = 0f;
            forward = forward.LengthSquared() > 1e-6f ? Vector3.Normalize(forward) : Vector3.UnitZ;
            var leftDirection = Vector3.Cross(Vector3.UnitY, forward);
            // 部品を積んだ制御は物理の固定の歩（240 Hz）で呼ぶ（試験と同じ。1/60 で渡すと層が 1/60 の歩で駆動する）。
            var dt = scene.Stack is null ? 1f / 60f : 1f / 240f;
            for (var t = 0f; t < scene.Seconds; t += dt)
            {
                script.Time = t;
                var cpu = game.Cpu;
                if (!scene.Bout && !scene.Faint && !scene.Gait && scene.Stack is null && !pushed && t >= PushAt)
                {
                    var away = cpu.PelvisPosition - game.Player.PelvisPosition;
                    away.Y = 0f;
                    away = away.LengthSquared() > 1e-6f ? Vector3.Normalize(away) : -Vector3.UnitZ;
                    game.World.ApplyLinearImpulse(cpu.Parts.Chest, away * ((scene.Push ?? PushSpeed) * cpu.TotalMass));
                    pushed = true;
                }

                var shifting = scene.ShiftFrom is { } from && t >= from;
                if (shifting)
                {
                    cpu.LocomotionGoal = new MiniRing.Locomotion.LocomotionGoal(scene.Shift);
                }

                if (scene.Stack is { } stack)
                {
                    if (!pushed && t >= StackPushAt && (stack.Forward != 0f || stack.Left != 0f))
                    {
                        var velocity = (forward * stack.Forward) + (leftDirection * stack.Left);
                        if (stack.Uniform)
                        {
                            // 全身の各体へ同じ速さの変化（重心の速さの変化がちょうどその値になる。standbench の押しと同じ）。
                            foreach (var id in cpu.AllParts)
                            {
                                if (cpu.Owns(id))
                                {
                                    game.World.ApplyLinearImpulse(id, velocity * game.World.GetMass(id));
                                }
                            }
                        }
                        else
                        {
                            game.World.ApplyLinearImpulse(cpu.Parts.Chest, velocity * game.World.GetMass(cpu.Parts.Chest)); // 胸の速さの変化 [m/s]（試験の押しと同じ。全身の質量を掛けると約 5 倍強い）
                        }

                        pushed = true;
                    }

                    if (scene.Walks is { } walks)
                    {
                        // 重心の速さの目標（体の向き基準、左 +1 / 右 -1、前 +1 / 後ろ -1）を、指令の区間のあいだだけ出す。
                        var active = walks.Where(w => t >= w.At && t < w.At + w.Seconds).Select(w => ((float Left, float Forward)?)(w.Left, w.Forward)).FirstOrDefault();
                        walkLeft = active?.Left ?? 0f;
                        walkForward = active?.Forward ?? 0f;
                        var heading = (leftDirection * walkLeft) + (forward * walkForward);
                        cpu.LocomotionGoal = new MiniRing.Locomotion.LocomotionGoal(null, null, active is null ? null : new Vector2(heading.X, heading.Z) * scene.WalkSpeed);
                    }

                    if (stack.Shift)
                    {
                        cpu.LocomotionGoal = new MiniRing.Locomotion.LocomotionGoal(t < StackShiftAt ? null : 0.5f - ((0.5f - stack.ShiftTarget) * Math.Clamp((t - StackShiftAt) / 0.5f, 0f, 1f)));
                    }
                }

                if (scene.Blows is { } blows && blown < blows.Count && t >= blows[blown].At)
                {
                    HeadStrike(game, blows[blown].Ratio, scene.Tuning.ConcussionSpin, momentum: false);
                    blown++;
                }

                if (scene.ConcussionRamp is { } ramp && t >= ramp.Start)
                {
                    cpu.Concussion = ramp.From + ((ramp.To - ramp.From) * Math.Clamp((t - ramp.Start) / ramp.Seconds, 0f, 1f)); // 張り（意識）を直線で下げる
                }

                if (scene.Faint && !fainted && t >= FaintAt)
                {
                    cpu.Concussion = 1f;
                    fainted = true;
                }

                game.Step(default, dt);
                cpu = game.Cpu; // ラウンドが変わるとワールドごと作り直す（選手も新しい）
                var phase = scene.Stack is { } sk ? StackPhase(sk, cpu, t) : scene.Sequence ? (t < 1f ? "構え" : t < 3.2f ? "後退（0.6 m/s の指令）" : t < 3.5f ? "構え" : t < 5.7f ? "前進" : t < 6f ? "構え" : t < 8f ? "左へ回る" : t < 8.3f ? "構え" : t < 10.3f ? "右へ回る" : "構え") : scene.Bout ? "試合（ボット同士、swarmer 対 champion）" : scene.Gait ? "相手の方へ歩く（0.6 m/s の指令）" : scene.Faint
                    ? (fainted ? "意識が落ちた" : "立つ")
                    : shifting ? string.Create(CultureInfo.InvariantCulture, $"体重を前足へ {(1f - scene.Shift) * 100f:F0}% 寄せる")
                    : t < PushAt ? "立つ" : t < WalkFrom || scene.ShiftFrom is not null ? (pushed ? string.Create(CultureInfo.InvariantCulture, $"後ろへ押された（{scene.Push ?? PushSpeed:F1} m/s）") : "立つ") : "後ろへ下がる";
                if (scene.Phase is { } label)
                {
                    phase = string.Create(CultureInfo.InvariantCulture, $"{label}  意識 {cpu.Consciousness:F2}  張り {cpu.Tone:F2}  足以外が持つ体重 {cpu.NonFootBearing * 100f:F0}%");
                }

                if (scene.Walks is not null)
                {
                    var steps = cpu.LocomotionLayer?.Components?.Steps ?? 0;
                    var walking = walkLeft != 0f || walkForward != 0f;
                    var name = walkForward > 0f ? "前へ歩く" : walkForward < 0f ? "後ろへ歩く" : walkLeft > 0f ? "左へ歩く" : walkLeft < 0f ? "右へ歩く" : "立つ";
                    phase = string.Create(CultureInfo.InvariantCulture, $"{name}（重心の速さの指令 {(walking ? scene.WalkSpeed : 0f):F2} m/s）  踏み出し {steps} 歩");
                }

                var line = string.Create(CultureInfo.InvariantCulture, $"{phase}   骨盤の高さ {(cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight) * 100f:F0} cm（リング面から）  {cpu.State}");
                step(game, offset + t, scene.Title, line);
            }

            offset += scene.Seconds;
        }

        return $"{scenes.Count} scenes";
    }

    /// <summary>試合のボット。<paramref name="stay"/> なら足を動かさない（歩く指令・踏み出しの目標を 0 にする: <see cref="StationaryControl"/>）。</summary>
    private static IFighterControl Fight(string name, int seed, bool stay) => stay ? new StationaryControl(Bots.BotCatalog.Create(name, seed)) : Bots.BotCatalog.Create(name, seed);

    /// <summary>
    /// 青（CPU）のあごの横を、赤の方から殴る撃力: 頭が首の上でねじられる速さ ω が <c>ConcussionSpin</c> の <paramref name="ratio"/> 倍になる大きさの力積（同じ撃力が脳しんとう (ω/ConcussionSpin)² と頭の動きの両方に入る。
    /// 実際の打撃と同じ <see cref="Fighter.TwistHead"/>）。<paramref name="momentum"/> が偽なら頭へ運動量を入れず意識だけを落とす。戻り値は頭への力積の大きさ [N·s]。自然な打撃は 60 秒の打ち合いで意識を落とさなかったので（SUPPORT_PAIR_PLAN B7）、効く打撃が入った後の体の崩れ方を見るために差し込む。
    /// </summary>
    internal static float HeadStrike(BoxingGame game, float ratio, float concussionSpin, bool momentum = true)
    {
        var victim = game.Cpu;
        var head = game.World.GetState(victim.Parts.Head);
        var toward = head.Position - game.Player.World.GetState(game.Player.Parts.Head).Position;
        toward.Y = 0f;
        toward = toward.LengthSquared() > 1e-6f ? Vector3.Normalize(toward) : Vector3.UnitZ;
        var side = Vector3.Cross(Vector3.UnitY, toward);
        var point = head.Position + (0.08f * side);
        var unit = HeadBlow.At(head.Position, point, toward, 0f);
        var spin = victim.HeadSpinOf(unit).Length();
        var scale = ratio * concussionSpin / MathF.Max(spin, 1e-6f); // 回る速さは撃力に比例する
        var blow = HeadBlow.At(head.Position, point, toward * scale, 0f);
        if (momentum)
        {
            game.World.ApplyLinearImpulse(victim.Parts.Head, blow.Impulse);
            game.World.ApplyAngularImpulse(victim.Parts.Head, blow.Twist);
        }

        victim.TwistHead(blow);
        return blow.Impulse.Length();
    }

    /// <summary>部品を積んだ制御の場面の画面の 2 行目: 押し・体重移動と、踏み出しの相。</summary>
    private static string StackPhase(StackScript script, Fighter cpu, float t)
    {
        var what = script.Label ?? (script.Shift ? "体重を片足へ" : "押し");
        var components = cpu.LocomotionLayer?.Components;
        var phase = components?.StepPhase ?? MiniRing.Locomotion.StepPhase.Stand;
        var step = phase == MiniRing.Locomotion.StepPhase.Stand ? "" : $"  踏み出し: {phase}（{components!.Steps} 歩）";
        return string.Create(CultureInfo.InvariantCulture, $"{(t < StackPushAt ? "立つ" : what)}{step}");
    }

    /// <summary>
    /// 部品を積んだ立つ制御の見比べ（<c>standstack</c>）: 立つ → 押される・体重を片足へ。全部、外から足す力なし（足裏の力と関節のトルクだけ）。押しは胸の速さの変化 [m/s]
    /// （重心の速さの変化は約 1/5）。足首の戦略で立ち直る 0.8、踏み出しで立ち直る 1.2（後ろへ）、踏み出しても倒れる 1.6（限界）、旧い一枚岩の層との比べ。
    /// </summary>
    /// <summary>standbench の動画の場面（同じ全身 Δv の押しの限界と、その 1.3 倍）を作る。</summary>
    internal static Scene PushScene(string title, FighterTuning tuning, float forward, float left, float seconds = 7f) =>
        new(title, tuning, seconds, false, Stack: new StackScript(forward, left, Label: string.Create(CultureInfo.InvariantCulture, $"重心の速さ Δv {MathF.Sqrt((forward * forward) + (left * left)):0.00} m/s の押し"), Uniform: true));

    /// <summary>standbench の動画の、片足へ寄せる場面。</summary>
    internal static Scene ShiftScene(string title, FighterTuning tuning, float seconds = 10f) =>
        new(title, tuning, seconds, false, Stack: new StackScript(0f, 0f, Shift: true, ShiftTarget: 0f));

    public static IReadOnlyList<Scene> StackScenes()
    {
        var stack = new MiniRing.Locomotion.LocomotionTuning { Components = true, FootCopMarginRatio = 0.1f };
        var step = stack with { StepTriggerDeficit = 0.025f };
        static FighterTuning With(MiniRing.Locomotion.LocomotionTuning tuning) => FighterTuning.LocomotionStand with { Locomotion = tuning };
        return
        [
            new("部品を積んだ制御: 後ろへ 0.8 m/s の押し（足首の戦略で立ち直る）", With(stack), 7f, false, Stack: new StackScript(-0.8f, 0f, Label: "後ろへ 0.8 m/s の押し")),
            new("部品を積んだ制御: 前へ 0.8 m/s の押し（足首の戦略で立ち直る）", With(stack), 7f, false, Stack: new StackScript(0.8f, 0f, Label: "前へ 0.8 m/s の押し")),
            new("部品を積んだ制御: 横へ 0.8 m/s の押し（足首の戦略で立ち直る）", With(stack), 7f, false, Stack: new StackScript(0f, 0.8f, Label: "横へ 0.8 m/s の押し")),
            new("部品を積んだ制御: 後ろへ 1.2 m/s の押し（踏み出しで立ち直る）", With(step), 8f, false, Stack: new StackScript(-1.2f, 0f, Label: "後ろへ 1.2 m/s の押し")),
            new("部品を積んだ制御: 後ろへ 1.6 m/s の押し（限界: 踏み出しても倒れる）", With(step), 8f, false, Stack: new StackScript(-1.6f, 0f, Label: "後ろへ 1.6 m/s の押し")),
            new("部品を積んだ制御: 体重を片足へ（置き場 0.1）", With(stack), 9f, false, Stack: new StackScript(0f, 0f, Shift: true)),
            new("旧い一枚岩の層: 後ろへ 0.8 m/s の押し（比べ）", FighterTuning.LocomotionStand, 7f, false, Stack: new StackScript(-0.8f, 0f, Label: "後ろへ 0.8 m/s の押し")),
        ];
    }

    /// <summary>
    /// 足の駆動の見比べ（<c>standcompare</c>、docs/plans/SUPPORT_PAIR_PLAN.md B2）: 部品を積んだ制御（足首の戦略、踏み出し無し）で、足の駆動だけを関節の道と対の道に変えて、同じ押しを順に。
    /// 押しは standbench と同じ（全身の各体へ同じ Δv = 重心の速さの変化 [m/s]）。限界は standbench の表（関節: 前 0.31・後 0.37・左 0.45、対: 前 0.45・後 0.52・左 0.38）の間に取り、片方だけが立つ押しを順に見る。
    /// </summary>
    public static IReadOnlyList<Scene> CompareScenes()
    {
        var joint = new MiniRing.Locomotion.LocomotionTuning { Components = true, FootDrive = MiniRing.Locomotion.FootDriveKind.Joint, SilenceLegServos = true, LegSelfWeight = 0f, FootFlatStiffness = 0.1f, FootCopMarginRatio = 0.1f, CaptureRate = 4f, SettledOffsetShare = 0.5f };
        var pair = joint with { FootDrive = MiniRing.Locomotion.FootDriveKind.Pair, SilenceLegServos = false, LegSelfWeight = 1f, FootCopMarginRatio = 0f, CaptureRate = 8f, SettledOffsetShare = 0f };
        var jointTuning = FighterTuning.LocomotionStand with { Locomotion = joint };
        var pairTuning = FighterTuning.SupportPairStand with { Locomotion = pair };
        var scenes = new List<Scene>();
        foreach (var (kind, tuning) in new[] { ("関節の道", jointTuning), ("対の道", pairTuning) })
        {
            foreach (var (name, forward, left) in new[] { ("前", 0.40f, 0f), ("後ろ", -0.45f, 0f), ("横（左）", 0f, 0.42f) })
            {
                var label = string.Create(CultureInfo.InvariantCulture, $"{kind}: {name}へ 重心 Δv {Math.Abs(forward + left):F2} m/s");
                scenes.Add(new Scene(label, tuning, 6f, false, Stack: new StackScript(forward, left, Label: label, Uniform: true)));
            }

            scenes.Add(new Scene($"{kind}: 体重を片足へ 100%", tuning, 8f, false, Stack: new StackScript(0f, 0f, Shift: true, Label: $"{kind}: 体重を片足へ 100%")));
        }

        return scenes;
    }

    /// <summary>
    /// 六足を部品を積んだ立つ制御で立たせる場面（<c>standhexa</c>、docs/plans/GAIT_SPIKE.md §13）: 立つ → 前へ押される。外から足す力なし。
    /// 反復 16 が要る（呼ぶ側が <c>PhysicsWorld.DefaultVelocityIterationCount</c> を設定する）。
    /// </summary>
    public static IReadOnlyList<Scene> HexapodScenes()
    {
        var hexapod = FighterTuning.LocomotionStand with
        {
            Build = Characters.CharacterRoster.Get("galva").Build with { ExtraLegPairs = 1 },
            Locomotion = new MiniRing.Locomotion.LocomotionTuning { Components = true, FootCopMarginRatio = 0.1f }.ForMultiLeg(),
        };
        return
        [
            new("六足: 立つ（外から足す力なし）", hexapod, 6f, false, Stack: new StackScript(0f, 0f)),
            new("六足: 前へ 0.3 m/s の押し（胸の速さ）", hexapod, 7f, false, Stack: new StackScript(0.3f, 0f, Label: "前へ 胸に 0.3 m/s の押し")),
        ];
    }

    /// <summary>フットワークの場面を撮っている間は真、カメラが青の動きに付いて横から（相手との線に直角に）寄る。</summary>
    private static bool _followSide;

    /// <summary>true の間、カメラは二人の中間を、リングの中心に近い側から（ロープの上から見下ろして）撮る（足を使う試合の動画）。</summary>
    private static bool _overview;

    /// <summary>体重移動の場面を撮っている間は真、カメラが青の真後ろ（相手と反対側）の高い所から、左右の足と荷重の移りを見る（横からはロープが足を隠して、どちらの足が出ているか分からない）。</summary>
    private static bool _followBehind;
    private static bool _walkView;
    private static Vector3 _walkOrigin;

    /// <summary>
    /// 釣り合いの舞台（<c>--stage balance</c>、<see cref="BalanceStage"/>）で撮るときの場（null = 今まで通りのリング）。コマンドが 1 度だけ設定する。
    /// 設定すると、どの場面もこの場で（試合の場面もコーナーからでなく中央から）始め、カメラは青を真横（-X 側）から全身と足元が入るように追う。
    /// </summary>
    public static RingLayout? Stage { get; set; }

    /// <summary>試合の場面を、コーナーからでなく標準の始め（<c>boutstat</c> と同じ。中央から）で始める（<c>standfoot --start center</c>。boutstat の記録の試合をそのまま撮る）。</summary>
    public static bool StartAtCenter { get; set; }

    /// <summary>釣り合いの舞台のカメラ: 青の骨盤の真横（-X 側）から 3.6 m、目の高さ 0.95 m の水平の視線（縦の画角 45° で、床から約 2.4 m の高さまでが入る: 手を上げた構えの全身と足元の目盛り）。</summary>
    private static (Vector3 Eye, Vector3 Look, Vector3 Up) StageCamera(BoxingGame game)
    {
        var self = game.Cpu.PelvisPosition;
        var floor = BoxingGame.RingSurfaceHeight;
        return (new Vector3(self.X - 3.6f, floor + 0.95f, self.Z), new Vector3(self.X, floor + 0.95f, self.Z), Vector3.UnitY);
    }

    /// <summary>カメラ: 動かす体（青）の骨盤を、真横（X 軸の側）から（釣り合いの舞台では <see cref="StageCamera"/>）。</summary>
    public static (Vector3 Eye, Vector3 Look, Vector3 Up) Camera(BoxingGame game)
    {
        if (Stage is not null && _walkView)
        {
            // 前後左右へ歩く場面: 真横からだと前後が、真後ろからだと前後（視線の向き）が見えないので、斜め後ろ（相手と反対側・体の右側）から 3.4 m で撮る。
            // 位置は動かさない（骨盤を追うと、動いた量が見えない）。始めの位置の斜め後ろから、動く範囲の真ん中を見る。
            var floor = BoxingGame.RingSurfaceHeight;
            var origin = _walkOrigin;
            return (new Vector3(origin.X + 2.4f, floor + 1.3f, origin.Z + 2.4f), new Vector3(origin.X, floor + 0.85f, origin.Z), Vector3.UnitY);
        }

        if (Stage is not null && !_followBehind)
        {
            return StageCamera(game);
        }

        if (_followBehind)
        {
            // 青と相手を結ぶ線の、青の後ろ 2.4 m・高さ 1.9 m から青の足元へ（足が左右に並んで見える）。
            var self = game.Cpu.PelvisPosition;
            var axis = game.Player.PelvisPosition - self;
            axis.Y = 0f;
            axis = axis.LengthSquared() > 1e-6f ? Vector3.Normalize(axis) : Vector3.UnitZ;
            var eye = self - (axis * 2.4f);
            return (new Vector3(eye.X, BoxingGame.RingSurfaceHeight + 1.9f, eye.Z), new Vector3(self.X, BoxingGame.RingSurfaceHeight + 0.3f, self.Z), Vector3.UnitY);
        }

        if (_overview)
        {
            // 二人の中間を、二人を結ぶ線に直角に、リングの中心に近い側から 2.6 m・高さ 1.55 m（ロープの上から）。足を使う試合（二人とも動く）が画面に収まる。
            var mid = (game.Cpu.PelvisPosition + game.Player.PelvisPosition) * 0.5f;
            var axisLength = game.Player.PelvisPosition - game.Cpu.PelvisPosition;
            axisLength.Y = 0f;
            var axis = axisLength.LengthSquared() > 1e-6f ? Vector3.Normalize(axisLength) : Vector3.UnitZ;
            var side = new Vector3(-axis.Z, 0f, axis.X);
            if (new Vector2(mid.X + side.X, mid.Z + side.Z).LengthSquared() > new Vector2(mid.X - side.X, mid.Z - side.Z).LengthSquared())
            {
                side = -side;
            }

            var apart = new Vector2(axisLength.X, axisLength.Z).Length();
            var eye = mid + (side * (2.2f + (0.75f * apart))); // 二人が離れるほど引く（始めの間合いは 3 m 前後）
            return (new Vector3(eye.X, BoxingGame.RingSurfaceHeight + 1.45f + (0.15f * apart), eye.Z), new Vector3(mid.X, BoxingGame.RingSurfaceHeight + 0.65f, mid.Z), Vector3.UnitY);
        }

        if (_followSide)
        {
            // 青と相手を結ぶ線に直角に、リングの中心に近い側から 2.2 m、高さ 1.7 m（ロープの上から見下ろす。低い位置から撮るとロープが体を隠す）。青だけを中心に、足の運びを見る。
            var self = game.Cpu.PelvisPosition;
            var axis = game.Player.PelvisPosition - self;
            axis.Y = 0f;
            axis = axis.LengthSquared() > 1e-6f ? Vector3.Normalize(axis) : Vector3.UnitZ;
            var side = new Vector3(-axis.Z, 0f, axis.X);
            if (new Vector2(self.X + side.X, self.Z + side.Z).LengthSquared() > new Vector2(self.X - side.X, self.Z - side.Z).LengthSquared())
            {
                side = -side;
            }

            var eye = self + (side * 2.2f);
            return (new Vector3(eye.X, BoxingGame.RingSurfaceHeight + 1.7f, eye.Z), new Vector3(self.X, BoxingGame.RingSurfaceHeight + 0.5f, self.Z), Vector3.UnitY);
        }

        // 動かす体（青）を中心に、相手を少し入れる（離れて始める歩きの場面でも、青の足の運びが映る）。
        var p = (game.Cpu.PelvisPosition * 0.75f) + (game.Player.PelvisPosition * 0.25f);
        // 高さはリング面からの相対（骨盤の高さ基準）。リングは部屋のローテーブルの上にある（BoxingGame.RingSurfaceHeight）。
        return (new Vector3(p.X + 2.8f, BoxingGame.RingSurfaceHeight + 0.45f, p.Z), new Vector3(p.X, BoxingGame.RingSurfaceHeight + 0.42f, p.Z), Vector3.UnitY);
    }
}
