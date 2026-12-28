using System.Numerics;

namespace MiniRing.Desktop;

/// <summary>
/// マウスの動き（画面の px）を、操作の座標（右・上が正、長さ 1 まで: <see cref="FighterIntent.Lean"/>）へ積む（2026-12-28、<c>--control mouse</c>）。
/// 武器を握っていれば、どちらかのボタンを押した瞬間を中心に、押している間の動きが振りかぶり・受けの向きになる。
/// 握っていなければ、ボタンか Space を押している間の動きが上半身の座標で、動かさなければ構えへ戻る（<see cref="LeanAssist.Advance"/>）。
/// </summary>
internal sealed class MouseStance
{
    /// <summary>中心から端までの動き [px]。武器は手首の一振り、上半身はそれより広く取って細かく動かせるようにする。</summary>
    internal const float BladePixels = 110f;
    internal const float LeanPixels = 170f;

    /// <summary>1 コマの動きの上限 [px]（ポインターを窓に預けた瞬間などの跳びを捨てる）。</summary>
    private const float MaxPixels = 400f;

    /// <summary>跳びを捨てた動き [px]。</summary>
    internal static Vector2 Clean(Vector2 pixels) => pixels.Length() > MaxPixels ? Vector2.Zero : pixels;

    private Vector2 _at;
    private bool _attack, _guard;
    private bool _wasArmed;

    public Vector2 Update(Vector2 pixels, bool armed, bool attack, bool guard, float dt)
    {
        var move = Clean(pixels) * new Vector2(1f, -1f); // 画面の Y は下が正
        if (armed != _wasArmed) { _at = Vector2.Zero; }
        _wasArmed = armed;
        if (armed)
        {
            if ((attack && !_attack) || (guard && !_guard)) { _at = Vector2.Zero; }
            _at = attack || guard ? Limit(_at + (move / BladePixels)) : Vector2.Zero;
        }
        else
        {
            _at = LeanAssist.Advance(_at, move / LeanPixels, dt);
        }

        (_attack, _guard) = (attack, guard);
        return _at;
    }

    private static Vector2 Limit(Vector2 v) => v.LengthSquared() > 1f ? Vector2.Normalize(v) : v;
}
