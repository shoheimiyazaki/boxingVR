using System.Globalization;
using System.Numerics;

namespace MiniRing.Arena;

/// <summary>
/// 立ち方の見比べ（standdemo、docs/plans/PHYSICS_FOUNDATION_PLAN.md §10）: 同じ筋書き（立つ → 後ろへ押される → 前へ歩く）を、立たせる補助の違う設定で撮る。
/// 動かすのは入力（<see cref="FighterCommand"/>）と、押す 1 回の外乱（胸への力積）だけ。立つ・倒れる・しゃがむ・歩くはすべて物理。
/// </summary>
internal static class StandDemo
{
    /// <summary>1 つの場面: 題、体の調整値、長さ [s]、途中で意識を落とすか。</summary>
    internal sealed record Scene(string Title, FighterTuning Tuning, float Seconds, bool Faint, bool Bout = false, bool Gait = false);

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

        public FighterCommand Read(in FighterSense s, float dt)
        {
            var face = s.OpponentChest - s.Self.Origin;
            face.Y = 0f;
            face = face.LengthSquared() > 1e-6f ? Vector3.Normalize(face) : Vector3.UnitZ;
            var left = new HandCommand(AiControl.Guard(Hand.Left, s.ArmReach), false);
            var right = new HandCommand(AiControl.Guard(Hand.Right, s.ArmReach), false);
            // 後ろへ下がる（相手と組み合わずに歩きを横から見られる向き）。
            var move = Forward ? (Time is >= 1f and < 6f ? face * WalkSpeed : Vector3.Zero) : (Walk && Time >= WalkFrom ? -face * WalkSpeed : Vector3.Zero);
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
            new("歩き: 脚が体重を持つ s=1、体は外の力で運ぶ", s1, 8f, false, false, true),
            new("歩き: s=1、体は足の床反力で運ぶ（足の荷重を感じて運ぶ層）", s1 with { LoadGait = true }, 8f, false, false, true),
            new("歩き: s=0.5（重さの半分を脚へ）、体は足の床反力で運ぶ", FighterTuning.HybridPunch with { HoverLegHeightTarget = 1f, HoverGravityShare = 0.5f, JointGravityTorqueShare = 0.5f, LoadGait = true }, 8f, false, false, true),
        ];
    }

    /// <summary>ボット同士の試合（swarmer 対 champion、種 4、コーナー始まり）を、標準と脚が高さを保つ設定で。</summary>
    public static IReadOnlyList<Scene> BoutScenes() =>
    [
        new("試合: 標準の関節駆動（重さは外のホバーが約 6 割）", Standard, 15f, false, true),
        new("試合: 重さの半分を脚の関節トルクへ（s = 0.5、脚サーボ 22 Hz のまま）", Mix(0.5f), 15f, false, true),
        new("試合: 重さを全部脚の関節トルクへ（s = 1、外の打ち消し 0%）", Mix(1f), 15f, false, true),
    ];

    /// <summary>重さを支える役を、外のホバーの重力の打ち消し（1 − s）から、脚の関節トルクの先出し（s）へ移した設定（脚の高さ目標 1、補助は標準 0.5、脚サーボ 22 Hz）。</summary>
    private static FighterTuning Mix(float s) => FighterTuning.HybridPunch with { HoverLegHeightTarget = 1f, HoverGravityShare = 1f - s, JointGravityTorqueShare = s };

    /// <summary>場面を順に進める。画面の 2 行目に、その時の局面と骨盤の高さ・状態。</summary>
    public static string Run(IReadOnlyList<Scene> scenes, Action<BoxingGame, float, string?, string?> step)
    {
        const float dt = 1f / 60f;
        var offset = 0f;
        foreach (var scene in scenes)
        {
            var script = new Script { Walk = !scene.Faint, Forward = scene.Gait };
            var corners = scene.Bout
                ? new BoxingCorners("bout", s => Bots.BotCatalog.Create("swarmer", s), s => Bots.BotCatalog.Create("champion", s), VoxelGloves: true).StartingAtCorners()
                : scene.Gait ? new BoxingCorners("stand", _ => script, _ => new StandGuard()).StartingAtCorners()
                : new BoxingCorners("stand", _ => script, _ => new StandGuard());
            using var game = new BoxingGame(scene.Tuning, scene.Bout ? 4 : 1, corners);
            var pushed = false;
            var fainted = false;
            for (var t = 0f; t < scene.Seconds; t += dt)
            {
                script.Time = t;
                var cpu = game.Cpu;
                if (!scene.Bout && !scene.Faint && !scene.Gait && !pushed && t >= PushAt)
                {
                    var away = cpu.PelvisPosition - game.Player.PelvisPosition;
                    away.Y = 0f;
                    away = away.LengthSquared() > 1e-6f ? Vector3.Normalize(away) : -Vector3.UnitZ;
                    game.World.ApplyLinearImpulse(cpu.Parts.Chest, away * (PushSpeed * cpu.TotalMass));
                    pushed = true;
                }

                if (scene.Faint && !fainted && t >= FaintAt)
                {
                    cpu.Concussion = 1f;
                    fainted = true;
                }

                game.Step(default, dt);
                var phase = scene.Bout ? "試合（ボット同士、swarmer 対 champion）" : scene.Gait ? "相手の方へ歩く（0.6 m/s の指令）" : scene.Faint
                    ? (fainted ? "意識が落ちた" : "立つ")
                    : t < PushAt ? "立つ" : t < WalkFrom ? (pushed ? "後ろへ押された（0.6 m/s）" : "立つ") : "後ろへ下がる";
                var line = string.Create(CultureInfo.InvariantCulture, $"{phase}   骨盤の高さ {(cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight) * 100f:F0} cm（リング面から）  {cpu.State}");
                step(game, offset + t, scene.Title, line);
            }

            offset += scene.Seconds;
        }

        return $"{scenes.Count} scenes";
    }

    /// <summary>カメラ: 動かす体（青）の骨盤を、真横（X 軸の側）から。</summary>
    public static (Vector3 Eye, Vector3 Look, Vector3 Up) Camera(BoxingGame game)
    {
        // 動かす体（青）を中心に、相手を少し入れる（離れて始める歩きの場面でも、青の足の運びが映る）。
        var p = (game.Cpu.PelvisPosition * 0.75f) + (game.Player.PelvisPosition * 0.25f);
        // 高さはリング面からの相対（骨盤の高さ基準）。リングは部屋のローテーブルの上にある（BoxingGame.RingSurfaceHeight）。
        return (new Vector3(p.X + 3.6f, BoxingGame.RingSurfaceHeight + 0.55f, p.Z), new Vector3(p.X, BoxingGame.RingSurfaceHeight + 0.55f, p.Z), Vector3.UnitY);
    }
}
