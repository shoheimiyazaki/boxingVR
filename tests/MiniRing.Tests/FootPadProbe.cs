using System.Numerics;
using Aigis.Physics;
using MiniRing.Locomotion;

namespace MiniRing.Tests;

/// <summary>
/// 足裏の柔らかさ（接触のばね）の調べ: 足のかかとの箱 1 つを床へ置き、荷重 F とモーメント M（足首のトルクの代わり）を掛けて、圧力中心・傾き・沈みを測る。
/// 関節を増やさず、接触のばねの固さ（Hz）だけで「足裏の中で圧力中心が動く量と傾きの関係」がどう変わるかを見る。環境変数: PAD_LOAD（N、既定 380）。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class FootPadProbe
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    public void Pad_CopShiftVersusTilt()
    {
        var half = FighterTuning.StandardHalfExtents.Foot;
        var load = float.TryParse(Environment.GetEnvironmentVariable("PAD_LOAD"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var l) ? l : 380f;
        Console.WriteLine(FormattableString.Invariant($"足の箱 半分の大きさ x {half.X * 100:0.0} y {half.Y * 100:0.0} z {half.Z * 100:0.0} cm、荷重 {load:0} N"));
        foreach (var hz in new[] { 17.87f, 40f, 80f, 160f })
        {
            foreach (var cop in new[] { 0f, 0.25f, 0.5f, 0.75f, 0.95f, 1.1f })
            {
                using var world = new PhysicsWorld();
                world.AddStaticBox(new Vector3(0f, -0.5f, 0f), new Vector3(5f, 0.5f, 5f));
                var box = world.AddDynamicBox(new Vector3(0f, half.Y + 0.001f, 0f), half, 1.5f);
                world.SetContactFrequency(box, hz);
                // 荷重は中心の真上へ（足首の下向きの力）、モーメントは「圧力中心を cop × 半分の長さだけ前へずらす」ぶん: M = F × (cop × half.Z)（x 軸まわり、前（+z）が下がる向き）。
                var moment = load * cop * half.Z;
                for (var i = 0; i < 480; i++)
                {
                    world.ApplyLinearImpulse(box, new Vector3(0f, -load * Dt, 0f));
                    world.ApplyAngularImpulse(box, new Vector3(moment * Dt, 0f, 0f));
                    world.Step(Dt);
                }

                var s = world.GetState(box);
                var contacts = world.ContactForcesOn([box]);
                var r = FootSole.Summarize(contacts, [box], Dt, 700f, Vector3.UnitZ, Vector3.UnitX);
                var tilt = MathF.Asin(Math.Clamp(Vector3.Transform(Vector3.UnitZ, s.Orientation).Y, -1f, 1f)) * 180f / MathF.PI;
                var centerZ = s.Position.Z;
                Console.WriteLine(FormattableString.Invariant(
                    $"{hz,6:0.##} Hz  圧力中心の指令 {cop * 100:0}% (z {cop * half.Z * 100:0.0} cm)  実測の圧力中心 {(r.Cop is { } c ? (c.Y - centerZ) * 100 : float.NaN):0.0} cm  傾き {tilt:0.00}°  沈み {r.Sink * 1000:0.0} mm  接触 {r.LoadedContacts} 点  荷重 {r.Load:0} N"));
            }
        }
    }
}
