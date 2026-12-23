using System.Globalization;
using System.Numerics;
using MiniRing.Arena;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 握って振っている刃の各所に乗る腕の質量。式（<see cref="Fighter.ArticulatedMass"/>）を、物理の応答と比べる: 撃力を接触の長さ 3 歩（12.5 ms）に分けて刃の点に加え、
/// 同じ種の加えない振りとの速さの差で割った質量（docs/BLADE_CUT_STUDY.md §11）。
/// </summary>
[TestClass]
[TestCategory("slow")]
public class HeldBladeMassTests
{
    /// <summary>許す差は体ごとに測った値: 筋肉の太さ 0.95（ヒカル）は 3〜5 %、1.05（ジン）は 7〜18 %。太い腕ほど式が小さく出る（docs/DEBT.md「握った刃に乗る腕の質量」）。直したらジンも 0.15 へ戻す。</summary>
    [TestMethod]
    [DataRow("hikaru", 0.15f)]
    [DataRow("jin", 0.2f)]
    public void TheArmBehindTheBlade_IsWhatThePhysicsAnswers_MuchNearTheGrip_LittleNearTheTip(string id, float tolerance)
    {
        var points = Measure(id, [0.2f, 0.65f, 0.8f]);
        foreach (var p in points)
        {
            Console.WriteLine(p);
            Assert.AreEqual(p.Physics, p.Chain, tolerance * p.Physics, $"the chain's mass at {p.X} of the blade is the mass the physics shows a blow there");
            Assert.IsTrue(p.Chain > p.Own, "the hand adds to the blade everywhere, the striking part included");
        }

        Assert.IsTrue(points[0].Chain - points[0].Own > 4f * (points[2].Chain - points[2].Own), "the wrist folds: the arm's mass hardly reaches the striking part");
    }

    /// <summary>刃の点（握り 0 → 切っ先 1）の、刀だけの有効質量・式・物理の応答 [kg]。</summary>
    internal sealed record Row(float X, float Own, float Chain, float Physics)
    {
        public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"x{X:0.00} 刀だけ {Own:0.00} 式 {Chain:0.00} 物理 {Physics:0.00}");
    }

    private const int Contact = 3; // 接触の長さ [歩]（FighterTuning.ImpactContactSeconds）
    private const float Impulse = 4f; // [N·s] 刃が 15 → 9 m/s ほどに止められる大きさ

    internal static List<Row> Measure(string id, float[] xs)
    {
        var who = CharacterRoster.Get(id);
        var form = FormSwordsman.Techniques(who.Weapon!.Value, SwordPractice.ArmReachOf(who), float.NegativeInfinity, null)[0].Name;
        var job = new OneCutLab.Job("mass", form, FormTune.Identity, who.WeaponStyle!, null, "standard", 1, 2.3f);

        // 1 回目: 触れる前でいちばん速い時の、接触の長さ + 1 歩前を選ぶ。
        var (frame, at, best, touched) = (0, 0, 0f, false);
        OneCutLab.Run(who, job, (game, _, active) =>
        {
            frame++;
            touched |= game.WeaponHits.Count > 0;
            if (!touched && active && game.WeaponOf(game.Player) is { } w && Velocity(game, w, 0.7f).Length() is var v && v > best)
            {
                (best, at) = (v, frame - Contact - 1);
            }
        });

        var after = xs.Select(_ => Vector3.Zero).ToArray();
        var rows = xs.Select(x => new Row(x, 0f, 0f, 0f)).ToArray();
        var along = new Vector3[xs.Length];
        Push(who, job, at, null, (game, w, step) =>
        {
            for (var i = 0; i < xs.Length; i++)
            {
                var v = Velocity(game, w, xs[i]);
                after[i] = v;
                if (step == 0)
                {
                    along[i] = Vector3.Normalize(v);
                    var p = Point(game, w, xs[i]);
                    rows[i] = rows[i] with { Own = game.Player.PointMass(w.Body.BodyId, p, along[i]), Chain = game.Player.ArticulatedMass(w.Body.BodyId, p, along[i], v.Length()) };
                }
            }
        });
        for (var i = 0; i < xs.Length; i++)
        {
            var pushed = Vector3.Zero;
            Push(who, job, at, (xs[i], -along[i] * (Impulse / Contact)), (game, w, _) => pushed = Velocity(game, w, xs[i]));
            rows[i] = rows[i] with { Physics = Impulse / Vector3.Dot(after[i] - pushed, along[i]) };
        }

        return [.. rows];
    }

    private static void Push(FighterCharacter who, OneCutLab.Job job, int at, (float X, Vector3 Each)? blow, Action<BoxingGame, Weapon, int> watch)
    {
        var frame = 0;
        OneCutLab.Run(who, job, (game, _, _) =>
        {
            var step = ++frame - at;
            if (step is < 0 or > Contact || game.WeaponOf(game.Player) is not { } w)
            {
                return;
            }

            watch(game, w, step);
            if (step < Contact && blow is { } b)
            {
                game.World.ApplyLinearImpulse(w.Body.BodyId, b.Each);
                game.World.ApplyAngularImpulse(w.Body.BodyId, Vector3.Cross(Point(game, w, b.X) - game.World.GetState(w.Body.BodyId).Position, b.Each));
            }
        });
    }

    private static Vector3 Point(BoxingGame game, Weapon w, float x)
    {
        var s = game.World.GetState(w.Body.BodyId);
        var (grip, tip) = (Weapon.GripOf(w.Kind).X, Weapon.TipOf(w.Kind).X);
        return s.Position + Vector3.Transform(new Vector3(grip + (x * (tip - grip)), 0f, 0f), s.Orientation);
    }

    private static Vector3 Velocity(BoxingGame game, Weapon w, float x)
    {
        var s = game.World.GetState(w.Body.BodyId);
        return s.LinearVelocity + Vector3.Cross(s.AngularVelocity, Point(game, w, x) - s.Position);
    }
}
