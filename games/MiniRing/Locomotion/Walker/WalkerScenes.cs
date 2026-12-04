using System.Numerics;

namespace MiniRing.Locomotion.Walker;

/// <summary>
/// 歩行の制御の確かめの場面（計画書 §6 の段階 1〜4）。試験と記録の道具（Arena の <c>walker</c>）が同じ入力を使う。入力は「前進 / 停止」だけで、
/// その時の場（<see cref="WalkerSim"/>）を見て決めてよい（「1 歩着いたら離す」「振り出しの途中で離す」）。
/// </summary>
public static class WalkerScenes
{
    /// <summary>場面の名前の一覧。</summary>
    public static IReadOnlyList<string> Names { get; } = ["stand", "step", "walk", "startstop", "push", "run", "jump", "footwork"];

    /// <summary>押しの向きの名前（体は +Z を向き、左が +X）。</summary>
    public static IReadOnlyDictionary<string, Vector3> PushDirections { get; } = new Dictionary<string, Vector3>
    {
        ["forward"] = Vector3.UnitZ,
        ["back"] = -Vector3.UnitZ,
        ["left"] = Vector3.UnitX,
        ["right"] = -Vector3.UnitX,
    };

    /// <summary>
    /// 押しの場面: 入力なしで立ち、<paramref name="at"/> 秒に体全体の速さを <paramref name="velocityChange"/> だけ変える押し（<see cref="WalkerSim.Push"/>）を 1 度入れ、
    /// その後 <paramref name="after"/> 秒見る。前進の入力は入れない（足を出すのは捕捉点が支えの外へ出たときの止める一歩だけ）。
    /// </summary>
    public static (float Seconds, Func<WalkerSim, bool> Forward) Push(Vector3 velocityChange, float at = 1.5f, float after = 4f)
    {
        var pushed = false;
        return (at + after, sim =>
        {
            if (!pushed && sim.Time >= at)
            {
                sim.Push(velocityChange);
                pushed = true;
            }

            return false;
        });
    }

    /// <summary>
    /// 場面 <paramref name="name"/> の長さ [s] と入力。
    /// <list type="bullet">
    /// <item>stand: 入力なしで 3 秒（段階 1）。</item>
    /// <item>step: 1 秒立ってから前進を入れ、最初の着地（左足）を見たら離す。4 秒（段階 2）。</item>
    /// <item>walk: 1 秒立ってから 7 秒前進を入れ、離して 3 秒（段階 3: 10 歩以上の交互）。</item>
    /// <item>startstop: 前進と停止を 3 回: 立って止まっている間に離す・振り出しの途中で離す・両脚支持の間に離す（段階 4）。</item>
    /// <item>push: 立って 1.5 秒に後ろへ 0.6 m/s の押し（向き・強さは <see cref="Push"/>）。</item>
    /// <item>jump: 1 秒立ってからその場で跳ぶ（<see cref="WalkController.Jump"/>）、4 秒見る。</item>
    /// <item>run: 1 秒立ってから 7 秒、走る入力（<see cref="WalkController.Running"/>）で前進を入れ、離して 4 秒。</item>
    /// <item>footwork: ボクシングの足運び（<see cref="WalkController.Footwork"/>）。1 秒で構え、前後のリズム・左右のリズム・前・後ろ・左・右の送り足、構えを解いて止まる。</item>
    /// </list>
    /// </summary>
    public static (float Seconds, Func<WalkerSim, bool> Forward) Get(string name) => name switch
    {
        "stand" => (3f, _ => false),
        "step" => (4f, sim => sim.Time >= 1f && sim.Controller.Steps == 0),
        "walk" => (11f, sim => sim.Time >= 1f && sim.Time < 8f),
        "startstop" => (14f, StartStop()),
        "push" => Push(-Vector3.UnitZ * 0.6f),
        "jump" => (5f, JumpOnce()),
        "run" => (12f, sim =>
        {
            sim.Controller.Running = true;
            return sim.Time >= 1f && sim.Time < 8f;
        }),
        "footwork" => (FootworkSeconds, Footwork()),
        _ => throw new ArgumentException($"場面は {string.Join(" / ", Names)} のどれか: {name}", nameof(name)),
    };

    private const float FootworkSeconds = 31f;

    /// <summary>
    /// 足運びの台本（時刻 [s] から次の行の時刻までの入力）: 構えて 2.5 秒待つ → 前後のリズム 3 秒 → 左右のリズム 3 秒 → 前・後ろ・左・右へ送り足（0.3 秒だけ押して 1 回ずつ、4 秒おき: 一歩ごとに荷重を移し終えるまで 1.5〜2.5 秒かかる）
    /// → 構えを解く。前進の入力は入れない。
    /// </summary>
    private static Func<WalkerSim, bool> Footwork()
    {
        (float From, FootworkInput Input)[] script =
        [
            (0f, default),
            (1f, new FootworkInput(true, FootworkRhythm.None, Vector2.Zero)),
            (3.5f, new FootworkInput(true, FootworkRhythm.FrontBack, Vector2.Zero)),
            (6.5f, new FootworkInput(true, FootworkRhythm.SideToSide, Vector2.Zero)),
            (9.5f, new FootworkInput(true, FootworkRhythm.None, new Vector2(1f, 0f))),
            (9.8f, new FootworkInput(true, FootworkRhythm.None, Vector2.Zero)),
            (13.5f, new FootworkInput(true, FootworkRhythm.None, new Vector2(-1f, 0f))),
            (13.8f, new FootworkInput(true, FootworkRhythm.None, Vector2.Zero)),
            (17.5f, new FootworkInput(true, FootworkRhythm.None, new Vector2(0f, -1f))),
            (17.8f, new FootworkInput(true, FootworkRhythm.None, Vector2.Zero)),
            (21.5f, new FootworkInput(true, FootworkRhythm.None, new Vector2(0f, 1f))),
            (21.8f, new FootworkInput(true, FootworkRhythm.None, Vector2.Zero)),
            (25.5f, new FootworkInput(false, FootworkRhythm.None, Vector2.Zero)),
        ];
        return sim =>
        {
            var input = script[0].Input;
            foreach (var (from, value) in script)
            {
                if (sim.Time >= from)
                {
                    input = value;
                }
            }

            sim.Controller.Footwork = input;
            return false;
        };
    }

    /// <summary>1 秒に 1 度だけ跳ぶ（前進の入力は入れない）。</summary>
    private static Func<WalkerSim, bool> JumpOnce()
    {
        var jumped = false;
        return sim =>
        {
            if (!jumped && sim.Time >= 1f)
            {
                sim.Controller.Jump();
                jumped = true;
            }

            return false;
        };
    }

    /// <summary>
    /// 前進と停止の 3 回（段階 4）。1 回目: 1 秒から 2 歩、止まっている（Stopped）のを見てから次へ。2 回目: 振り出しの途中で離す。3 回目: 両脚支持の間に離す。
    /// どの回も、止まって（Stopped）0.5 秒たってから次の前進を入れる。
    /// </summary>
    private static Func<WalkerSim, bool> StartStop()
    {
        var round = 0;
        var startSteps = 0;
        var pressed = false;
        var stoppedSince = 0f;
        return sim =>
        {
            var c = sim.Controller;
            if (round >= 3)
            {
                return false;
            }

            if (!pressed)
            {
                if (c.State != WalkState.Stopped)
                {
                    stoppedSince = sim.Time;
                    return false;
                }

                if (sim.Time < 1f || sim.Time - stoppedSince < 0.5f)
                {
                    return false;
                }

                pressed = true;
                startSteps = c.Steps;
                return true;
            }

            var taken = c.Steps - startSteps;
            var release = round switch
            {
                0 => taken >= 2 && c.State == WalkState.DoubleSupport, // 2 歩の後の両脚支持（ふつうの止め）
                1 => taken >= 1 && c.State == WalkState.Swing, // 振り出しの途中
                _ => taken >= 2 && c.State == WalkState.DoubleSupport && c.Elapsed < 0.03f, // 着地の直後の両脚支持
            };
            if (release)
            {
                pressed = false;
                stoppedSince = sim.Time;
                round++;
                return false;
            }

            return true;
        };
    }
}
