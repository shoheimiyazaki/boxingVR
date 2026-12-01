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
    internal sealed record Scene(string Title, FighterTuning Tuning, float Seconds, bool Faint);

    private const float PushAt = 2.5f;
    private const float WalkFrom = 6f;
    private const float FaintAt = 3f;
    private const float PushSpeed = 0.6f;
    private const float WalkSpeed = 0.6f;

    private sealed class Script : IFighterControl
    {
        public float Time { get; set; }

        public bool Walk { get; set; }

        public FighterCommand Read(in FighterSense s, float dt)
        {
            var face = s.OpponentChest - s.Self.Origin;
            face.Y = 0f;
            face = face.LengthSquared() > 1e-6f ? Vector3.Normalize(face) : Vector3.UnitZ;
            var left = new HandCommand(AiControl.Guard(Hand.Left, s.ArmReach), false);
            var right = new HandCommand(AiControl.Guard(Hand.Right, s.ArmReach), false);
            return new FighterCommand(Walk && Time >= WalkFrom ? face * WalkSpeed : Vector3.Zero, face, left, right);
        }
    }

    /// <summary>標準の関節駆動（<see cref="FighterTuning.HybridPunch"/>）。</summary>
    private static FighterTuning Standard => FighterTuning.HybridPunch;

    /// <summary>補助だけを 0.3 へ下げて重力の打ち消しも切った設定（脚に高さの目標が無く、深くしゃがむ）。</summary>
    private static FighterTuning SquatOnly => FighterTuning.HybridPunch with { JointSupportAssist = 0.3f, HoverGravityShare = 0f };

    /// <summary>外のホバーの上向きの力を 0 にし、脚が立つ高さを保つ設定（計画 §10.11 の H0 C1 U.25 F1）。</summary>
    private static FighterTuning LegsHold => FighterTuning.HybridPunch with
    {
        JointSupportAssist = 1f,
        HoverGravityShare = 0f,
        HoverLegHeightTarget = 1f,
        JointAssistHover = 0f,
        JointAssistCarry = 1f,
        JointAssistUpright = 0.25f,
        JointAssistFoot = 1f,
    };

    public static IReadOnlyList<Scene> Scenes() =>
    [
        new("標準の関節駆動（補助 0.5・重力の打ち消し 100%）", Standard, 11f, false),
        new("補助だけ 0.3 に下げて打ち消しも切る（脚に高さの目標なし）", SquatOnly, 11f, false),
        new("脚が高さを保つ（ホバーの上向き 0%・脚の目標あり）", LegsHold, 11f, false),
        new("同じ設定で、3 秒に意識が落ちる", LegsHold, 7f, true),
    ];

    /// <summary>場面を順に進める。画面の 2 行目に、その時の局面と骨盤の高さ・状態。</summary>
    public static string Run(IReadOnlyList<Scene> scenes, Action<BoxingGame, float, string?, string?> step)
    {
        const float dt = 1f / 60f;
        var offset = 0f;
        foreach (var scene in scenes)
        {
            var script = new Script { Walk = !scene.Faint };
            using var game = new BoxingGame(scene.Tuning, 1, new BoxingCorners("stand", _ => script, _ => new StandGuard()));
            var pushed = false;
            var fainted = false;
            for (var t = 0f; t < scene.Seconds; t += dt)
            {
                script.Time = t;
                var cpu = game.Cpu;
                if (!scene.Faint && !pushed && t >= PushAt)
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
                var phase = scene.Faint
                    ? (fainted ? "意識が落ちた" : "立つ")
                    : t < PushAt ? "立つ" : t < WalkFrom ? (pushed ? "後ろへ押された（0.6 m/s）" : "立つ") : "前へ歩く";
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
        var p = game.Cpu.PelvisPosition;
        // 高さはリング面からの相対（骨盤の高さ基準）。リングは部屋のローテーブルの上にある（BoxingGame.RingSurfaceHeight）。
        return (new Vector3(p.X + 3.6f, BoxingGame.RingSurfaceHeight + 0.55f, p.Z), new Vector3(p.X, BoxingGame.RingSurfaceHeight + 0.55f, p.Z), Vector3.UnitY);
    }
}
