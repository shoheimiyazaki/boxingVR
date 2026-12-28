using System.Numerics;
using Aigis.Player;
using Aigis.Render;

namespace MiniRing.Desktop;

/// <summary>
/// 試合の軌道カメラを、部屋の中から見る形にした物（描画だけ）: 目が壁・天井の外へ出るときは、注視点への線の上を部屋の内側まで寄せる
/// （<see cref="LivingRoom.PullInside"/>）。向きは変えない。広い試合場の引き・ユーザーのズームや回転のどれで出ても同じ 1 つの式で戻る。
/// </summary>
internal sealed class RoomCamera(OrbitCamera orbit) : IGameCamera
{
    /// <summary>壁・天井の照明から目までの余り [m]（表示の空間）。</summary>
    public const float Margin = 0.1f;

    /// <summary>部屋のある場か（会場の試合には部屋が無いので寄せない）。</summary>
    public bool InRoom { get; set; } = true;

    public OrbitCamera Orbit => orbit;

    /// <summary>注視点の高さ [物理の m]: 始めの視点のまま追う（下げると、追ううちに頭が上の得点板に隠れる）。</summary>
    public float FocusHeight { get; private set; }

    /// <summary>注視点の左右に見える幅 [物理の m]（体の外側の余り <see cref="Aside"/> を引いた、選手を置ける幅）。</summary>
    public float HalfWidth => (LensWiden * Vector3.Distance(Eye, orbit.Target) / DisplaySpace.Standard.Scale * HalfWidthPerDistance) - Aside;

    // 体の外側に残す幅 [m]（構えた手と武器）と、距離 1 あたりに見える横の半分（16:9）。
    private const float Aside = 0.8f;
    private static readonly float HalfWidthPerDistance = MathF.Tan(Camera.DefaultFovYRadians * 0.5f) * (16f / 9f);

    private float _openDistance = float.PositiveInfinity; // 始めの視点の距離 [物理の m]
    private float _stretch = 1f; // 2 人が始めより離れた分の引き（ユーザーのズームに掛かる。1 = 引かない）

    public Vector3 Eye
    {
        get
        {
            var eye = Wanted;
            return InRoom ? LivingRoom.PullInside(eye, orbit.Target, Margin) : eye;
        }
    }

    /// <summary>壁・天井に寄せる前の目。</summary>
    private Vector3 Wanted => orbit.Target + ((orbit.Eye - orbit.Target) * _stretch) + new Vector3(0f, _lift, 0f);

    /// <summary>壁で下がれない分だけ画角を広げる比（1 = 広げない。歪まないよう <see cref="MaxWiden"/> まで）。</summary>
    private float LensWiden => MathF.Min(MaxWiden, Vector3.Distance(Wanted, orbit.Target) / Vector3.Distance(Eye, orbit.Target));

    private const float MaxWiden = 1.6f; // 縦の画角 50° → 73° まで

    // 会場の部品が手前で 2 人を隠すとき、見えるまで目を上げる高さ（表示の空間）と、始めに写し取った部品の箱（物理の空間）。
    private float _lift;
    private List<(Vector3 Center, Vector3 Half, Quaternion Inverse)> _occluders = [];

    /// <summary>手前の部品が 2 人（胸の位置、物理の空間）を隠すなら、ゆっくり目を上げる（隠れなくなれば戻る）。</summary>
    public void Clear(Vector3 red, Vector3 blue, float dt)
    {
        if (_occluders.Count > 0) { _lift += (NeededLift(red, blue) - _lift) * (1f - MathF.Exp(-CameraFollow.DefaultRate * dt)); }
    }

    private float NeededLift(Vector3 red, Vector3 blue)
    {
        var eye = DisplaySpace.Standard.ToPhysics(orbit.Target + ((orbit.Eye - orbit.Target) * _stretch));
        var reach = Vector3.Distance(eye, (red + blue) * 0.5f);
        return CameraFollow.OcclusionLift(eye, [red, blue], _occluders, 0.25f, 1.5f * reach) * DisplaySpace.Standard.Scale;
    }

    /// <summary>
    /// 2 人（物理の空間）が始めの視点に入らないほど離れたら、入る距離までゆっくり引く（近づけば戻る）。
    /// 真ん中から見て、横のずれは画面の幅に、手前へのずれは距離そのものに効く（近い体ほど画面の外へ大きくずれる）。
    /// </summary>
    public void Widen(Vector3 red, Vector3 blue, float dt)
    {
        var toEye = Vector3.Normalize(orbit.Eye - orbit.Target);
        var half = (red - blue) * 0.5f; // 真ん中から赤へ。青は逆向き
        var aside = MathF.Abs((half.X * toEye.Z) - (half.Z * toEye.X)) / MathF.Max(1e-3f, new Vector2(toEye.X, toEye.Z).Length());
        var needed = MathF.Abs(Vector3.Dot(half, toEye)) + NeededDistance(aside * 2f);
        var goal = MathF.Max(1f, needed / _openDistance);
        _stretch += (goal - _stretch) * (1f - MathF.Exp(-CameraFollow.DefaultRate * dt));
    }

    private static float NeededDistance(float gap) => ((gap * 0.5f) + Aside) / HalfWidthPerDistance;

    public Matrix4x4 ViewProjection(float aspect) => Camera.ViewProjection(Eye, orbit.Target, Vector3.UnitY, 2f * MathF.Atan(MathF.Tan(Camera.DefaultFovYRadians * 0.5f) * LensWiden), aspect, 0.05f, 200f);

    public void ApplyDrag(Vector2 pixelDelta) => orbit.ApplyDrag(pixelDelta);

    public void ApplyScroll(float scrollDelta)
    {
        if (scrollDelta != 0f) { orbit.SetView(orbit.Target + ((orbit.Eye - orbit.Target) * MathF.Min(1f, LensWiden * Vector3.Distance(Eye, orbit.Target) / Vector3.Distance(Wanted, orbit.Target))), orbit.Target); } // 見えている距離から寄る・引く（壁の外の分だけ空回りしない）
        orbit.ApplyScroll(scrollDelta);
    }

    /// <summary>試合の始めの視点へ置く: 2 人の横から、両者が画面の幅に収まる距離（標準のリングでの距離より近づかない）。</summary>
    public void Open(BoxingGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        InRoom = game.HasRing; // 居間はリングのある場だけに建つ
        var (eye, target) = CameraFollow.MatchOpeningView(game.Player.ChestPosition, game.Cpu.ChestPosition, OpeningScale(game.Player.ChestPosition, game.Cpu.ChestPosition));
        _openDistance = Vector3.Distance(eye, target);
        _stretch = 1f;
        FocusHeight = target.Y;
        if (game.Venue?.ViewDirection is { } side)
        {
            // 会場は、動画と同じ「会場の見る側」から。手前の物は、目を上げてよける。
            var flat = (eye - target) with { Y = 0f };
            eye = target + (CameraFollow.SideStageDirection(side, game.Cpu.ChestPosition - game.Player.ChestPosition, 0.52f) * flat.Length()) + new Vector3(0f, eye.Y - target.Y, 0f);
        }

        _occluders = game.Venue is null ? [] : MiniRing.Arena.VideoMaker.OccludersOf(game);
        orbit.SetView(game.Display.Point(eye), game.Display.Point(target));
        _lift = 0f;
        if (_occluders.Count > 0) { _lift = NeededLift(game.Player.ChestPosition, game.Cpu.ChestPosition); }
    }

    /// <summary>
    /// 始めの視点の引き（<see cref="CameraFollow.MatchOpeningView"/> の比）: 場の広さではなく 2 人の間から決める
    /// （場の 1 辺に比例させていたので、10 m の床の撲刀で目が天井 2.4 m の上 2.6 m へ出て、天井の裏しか映らなかった）。
    /// </summary>
    internal static float OpeningScale(Vector3 red, Vector3 blue)
    {
        var gap = Vector2.Distance(new(red.X, red.Z), new(blue.X, blue.Z));
        var unit = CameraFollow.MatchOpeningView(Vector3.Zero, Vector3.UnitX, 1f);
        return MathF.Max(RingLayout.StandardSize / BoxingGame.RingSize, NeededDistance(gap) / Vector3.Distance(unit.Eye, unit.Target));
    }
}
