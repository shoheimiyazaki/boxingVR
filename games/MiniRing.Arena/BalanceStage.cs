using System.Numerics;

namespace MiniRing.Arena;

/// <summary>
/// 釣り合い（立つ・歩く）の撮影用の舞台（<c>--stage balance</c>）: ロープ・ポスト・金網の無い平らな床（<see cref="RingLayout.BalanceStage"/>、面の高さは今までのリングと同じ）と、
/// 体全体（足まで）を真横から水平に撮るカメラ（<see cref="BalanceStageCamera"/>）。床の目盛り（10 cm・50 cm）は <see cref="Ring"/> が描く。
/// 立つ・歩く体の絵・動画は全部この舞台で撮る（ロープが脚を隠さない）。引数は 1 か所（<see cref="Layout"/>）で読み、コマンドごとに写さない。
/// </summary>
internal static class BalanceStage
{
    /// <summary>引数の名前（<c>--stage</c>）。絵・動画を撮るコマンドの <see cref="Options.Parse"/> の名前に足す。</summary>
    public const string OptionName = "stage";

    /// <summary>
    /// <c>--stage balance</c> なら撮影用の床の場（<see cref="RingLayout.BalanceStage"/>）、渡さなければ null（今までの場のまま）。
    /// </summary>
    public static RingLayout? Layout(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        return o.Get(OptionName) switch
        {
            null => null,
            "balance" => RingLayout.BalanceStage,
            var other => throw new ArgumentException($"--stage は balance だけです（{other}）。"),
        };
    }

    /// <summary><paramref name="corners"/> の場を撮影用の床にする（<c>--stage</c> が無ければそのまま返す）。両者のコーナーから始める指定（<see cref="RingLayout.FromCorners"/>）は付けない（中央で向き合う）。</summary>
    public static BoxingCorners Apply(BoxingCorners corners, Options o) => Layout(o) is { } layout ? corners with { Ring = layout } : corners;
}

/// <summary>
/// 釣り合いの撮影用のカメラ（描画だけ。試合の計算・記録に響かない）: 被写体（青 = CPU 側が既定。釣り合いの道具が見る選手）の全身を真横から、水平な視線で撮る。
/// 床の水平のずれにだけ追従する（高さは追わない: 地平線が水平のまま、足の上げ下げが画面の高さの動きとして読める）。
/// 視線は +X へ向く（-X 側から見る。赤が -Z・青が +Z に向き合って立つ試合で、赤が画面の左・青が右、青は左向きに立つ）。
/// </summary>
internal sealed class BalanceStageCamera(float aspect)
{
    /// <summary>縦の画角 [rad]（45°。ほかの動画のカメラと同じ）。</summary>
    private const float FieldOfView = 45f * MathF.PI / 180f;

    /// <summary>頭の中心から頭の上の余白までに写す高さ [m]: 頭の半径（≈ 0.12）と、手を上げた構えが切れない余白。</summary>
    private const float HeadRoom = 0.35f;

    /// <summary>画面の高さのうち、床より下に写す割合: 足の下に床の目盛りが写り、足先が画面の下の縁に付かない。</summary>
    private const float FloorShare = 0.12f;

    /// <summary>身長の下限 [m]（座る・屈むと頭が下がっても、画面が寄りすぎない）。</summary>
    private const float MinHeight = 1.5f;

    /// <summary>横幅の余白 [m]: 画面の左右に、体の中心から少なくともこれだけ写す（歩幅 0.7 m の前後 1 歩ずつが収まる）。</summary>
    private const float HalfWidth = 1.4f;

    /// <summary>水平のずれへの追従の速さ [1/s]（時定数 0.4 秒。ゆっくり歩く体は中央に留まり、押された体は少し遅れて追う）。</summary>
    private const float FollowRate = 2.5f;

    private Vector3 _focus;
    private float _height;
    private bool _started;

    /// <summary>
    /// 次のコマのカメラ（表示の空間の視点・射影と、物理の空間の目）。<paramref name="surfaceY"/> は床の面の高さ（物理）、<paramref name="dt"/> は前のコマからの時間 [s]。
    /// 初めての呼び出しは追わずにその場へ置く。
    /// </summary>
    public (Matrix4x4 ViewProjection, Vector3 Eye) View(Fighter subject, float surfaceY, float dt)
    {
        ArgumentNullException.ThrowIfNull(subject);
        var pelvis = subject.PelvisPosition;
        var height = (MathF.Max(MinHeight, subject.HeadPosition.Y - surfaceY) + HeadRoom) / (1f - FloorShare); // 画面に写す高さ（床の下の余白を含む）
        if (!_started)
        {
            (_focus, _height, _started) = (pelvis with { Y = surfaceY }, height, true);
        }
        else
        {
            _focus = CameraFollow.DampTarget(_focus, pelvis with { Y = surfaceY }, FollowRate, dt);
            _height += (height - _height) * CameraFollow.Blend(FollowRate, dt);
        }

        var halfTan = MathF.Tan(FieldOfView * 0.5f);
        var target = _focus + new Vector3(0f, _height * (0.5f - FloorShare), 0f); // 画面の真ん中の高さ（床の下の余白の分だけ床から上）。目も同じ高さ（水平の視線）
        var distance = MathF.Max(_height * 0.5f / halfTan, HalfWidth / (halfTan * aspect));
        var eye = target - new Vector3(distance, 0f, 0f);
        return DisplaySpace.Standard.Camera(eye, target, Vector3.UnitY, FieldOfView, aspect, 0.02f, 30f, TvDirector.CameraMargin); // 物理の空間で決めた目 → 表示の空間（部屋の内側へ寄せる）
    }
}
