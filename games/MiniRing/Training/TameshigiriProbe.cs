using System.Numerics;
using MiniRing.Weapons;

namespace MiniRing.Training;

/// <summary>
/// 腕の無い刀の振り（試し斬りの物差し。docs/TAMESHIGIRI.md）: 刀だけを、竹の並びを横切る一直線に、決めた速さ・刃筋の傾きで飛ばす。
/// ボットの体（手首・胴・間合い）を通さないので、刃の向き・速さ（エネルギー）と、竹が断たれるかの関係だけが見える（ボットの振りの結果は <c>tameshigiri</c> コマンド）。
/// 刃の接触は試合の剣と同じ（<c>BoxingGame.Clash</c>）。
/// </summary>
public static class TameshigiriProbe
{
    private const float Dt = 1f / 240f;

    /// <summary>
    /// 刀を一直線に飛ばす。刀身の長さの向きは世界の +Z（竹の並びの正面）、進む向きは +X（並びの端から端へ）。
    /// </summary>
    /// <param name="speed">刀の剛体の速さ [m/s]（刃が触れるまで保つのは初速だけ。腕の力は無い）。</param>
    /// <param name="edgeLeading">刃を進む向きへ向けるか（偽なら峰が先に当たる）。</param>
    /// <param name="tiltDegrees">刃筋の傾き [度]: 刀身の長さの軸のまわりに刃を回す。0 なら刃筋が通る（刃の面が進む向きに沿う）。</param>
    /// <param name="spec">的（<paramref name="spec"/> の本数・間隔・太さ・高さで立てる）。</param>
    /// <param name="seconds">飛ばす時間 [s]。</param>
    public static TameshigiriResult FreeSlash(float speed, bool edgeLeading, float tiltDegrees, TameshigiriSpec spec, float seconds = 0.5f)
    {
        ArgumentNullException.ThrowIfNull(spec);
        using var game = new BoxingGame(seed: 1);
        var center = game.Ring.SurfaceCenter;
        var row = BambooRow.Build(game, spec, center, Vector3.UnitZ);
        // ローカル X（長さ）→ +Z、刃（ローカル −Y）→ 進む向き +X（峰が先なら +Y → +X）、ローカル Z は残りの軸。
        var basis = edgeLeading
            ? new Matrix4x4(0f, 0f, 1f, 0f, -1f, 0f, 0f, 0f, 0f, -1f, 0f, 0f, 0f, 0f, 0f, 1f)
            : new Matrix4x4(0f, 0f, 1f, 0f, 1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 0f, 1f);
        var orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, tiltDegrees * MathF.PI / 180f) * Quaternion.CreateFromRotationMatrix(basis);
        var height = row.OriginalTop - (0.5f * spec.Height);
        var halfRow = 0.5f * (spec.Count - 1) * spec.Spacing;
        var sword = game.AddWeapon(WeaponKind.Katana, new Vector3(center.X - halfRow - 0.5f, center.Y + height, center.Z), orientation);
        game.World.SetLinearVelocity(sword.Body.BodyId, Vector3.UnitX * speed);
        game.World.SetSleepThreshold(sword.Body.BodyId, -1f);
        IReadOnlyList<StalkState> states = [];
        var steps = (int)MathF.Ceiling(seconds / Dt);
        for (var i = 0; i < steps; i++)
        {
            game.Step(default, Dt);
            states = row.Observe(i * Dt);
        }

        return new TameshigiriResult(states, true, speed, tiltDegrees);
    }

    /// <summary>刀の質量 [kg]（運動エネルギー ½mv² を出す）。</summary>
    public static float SwordMass => Weapon.MassOf(WeaponKind.Katana);
}
