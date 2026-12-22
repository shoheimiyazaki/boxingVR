using System.Numerics;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 相手の型の読み（<see cref="FormReader"/>）と、迎え撃つ受け（<see cref="WeaponDefense.InterceptParry"/>）。見えている刃の動きだけから続きを当て、
/// 来る刃の道の途中に自分の刀を置くこと（docs/WEAPON_DEFENSE.md §36）。
/// </summary>
[TestClass]
public sealed class FormReadingTests
{
    private const float Reach = 0.6f;
    private const float Blade = 0.9f;
    private const float Dt = 1f / 60f;
    private static readonly Vector3 Shoulder = new(0f, 1.4f, 1.6f);

    /// <summary>型 <paramref name="form"/> の時刻 <paramref name="t"/> の刃（相手は z = 1.6 に立ち、こちら −Z を向く）。</summary>
    private static WeaponLine LineAt(SwordMotion form, float t)
    {
        (Vector3 Hilt, Vector3 Tip) At(float time)
        {
            var frame = form.Sample(MathF.Max(0f, time));
            Vector3 World(Vector3 v) => new(-v.X, v.Y, -v.Z);
            var hilt = Shoulder + (World(frame.Right) * Reach);
            return (hilt, hilt + (World(Vector3.Normalize(frame.Blade)) * Blade));
        }

        var now = At(t - FormForecast.Lag);
        var before = At(t - FormForecast.Lag - Dt);
        return new WeaponLine(now.Hilt, now.Tip, (now.Hilt - before.Hilt) / Dt, (now.Tip - before.Tip) / Dt, Shoulder, 1.15f * Reach, Vector3.Zero);
    }

    [TestMethod]
    [DataRow(WeaponKind.Longsword, "flow-scheitelhau")]
    [DataRow(WeaponKind.Longsword, "flow-zornhau")]
    [DataRow(WeaponKind.IronSword, "flow-men")]
    [DataRow(WeaponKind.WoodenClub, "flow-kesa")]
    [DataRow(WeaponKind.Staff, "uchi-oroshi")]
    public void SeesWhereAKnownFormGoesNext(WeaponKind weapon, string name)
    {
        var form = FormSwordsman.Forms(weapon).Single(f => f.Name == name);
        var reader = new FormReader(weapon);
        var strike = MotionAim.Curve(new MotionTechnique(name, weapon, form, 1.4f), Reach).Strikes[0].Time;
        var errors = new List<float>();
        var naive = new List<float>();
        for (var t = 0f; t < strike; t += Dt)
        {
            var line = LineAt(form, t);
            reader.See(line, Shoulder, -Vector3.UnitZ, Reach, Dt);
            if (t < strike - 0.35f || t > strike - 0.2f)
            {
                continue;
            }

            const float ahead = 0.2f;
            var actual = LineAt(form, t + ahead).Tip;
            Assert.IsNotNull(reader.Cue, $"{t:0.00} s で読めている");
            errors.Add(Vector3.Distance(FormForecast.From(reader.Cue.Value, line, Shoulder, -Vector3.UnitZ, Reach).At(1f, ahead), actual));
            naive.Add(Vector3.Distance(line.Tip + (line.TipVelocity * ahead), actual));
        }

        Assert.IsTrue(errors.Count > 3);
        Assert.IsTrue(errors.Average() < 0.5f * naive.Average(), $"0.2 秒先の刃先: 型の読み {errors.Average():0.00} m、今の速さのまま {naive.Average():0.00} m");
    }

    [TestMethod]
    public void AStillGuardIsNotAStrike()
    {
        var guard = FormSwordsman.Guard(WeaponKind.Longsword);
        var still = new SwordMotion("still", Dt, [guard, guard]);
        var reader = new FormReader(WeaponKind.Longsword);
        for (var i = 0; i < 90; i++)
        {
            reader.See(LineAt(still, 1f), Shoulder, -Vector3.UnitZ, Reach, Dt);
        }

        Assert.IsTrue(reader.NextStrike() > 1f, "構えて止まっている相手に、すぐ来る打ちを読まない");
    }
}
