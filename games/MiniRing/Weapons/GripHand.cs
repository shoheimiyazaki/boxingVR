using System.Numerics;
using Aigis.Foundation.Voxels;

namespace MiniRing.Weapons;

/// <summary>
/// 手に持つ物（剣・刀・ロングソード・棍棒・バット・棒・杖）を握る手: 素手の拳（<see cref="WeaponKind.Fist"/>）と同じ骨格・同じ材質・同じ台帳
/// （<see cref="BareHandState"/>）の手を、握っている間だけ物の剛体に重ねる（<see cref="Weapon.GripHandFor"/>）。
/// <list type="bullet">
/// <item>形は柄を巻く握り（<see cref="HandSkeleton.GripPose"/>: 指の 3 関節を曲げて柄を巻き、親指は反対から巻く）。柄は掌を横切り
/// （人さし指の側から小指の側へ。前腕の延長ではない）、刃は親指・人さし指の側へ出る。柄は掌を斜めに渡る（<see cref="Weapon.HandleObliqueOf"/>:
/// 人さし指の側の端が指先の側、小指の側の端が手首の側。手の格子の人さし指・中指の付け根の段（約 10°）より深い。ロングソード 15°・刀 35°）。</item>
/// <item>親指と人さし指の付け根の V が柄の峰（刀の反りの側 = 物のローカル +Y）に乗り、指が刃の側（−Y）を包む（<see cref="SpineInHand"/>）: 手首が柄の上・後ろに来る、上から手を添える握り（2026-12-16、ユーザーの指定
/// 「両手を左右から挟むように持つのではなく、上から手を添えるような持ち方」）。左手は右手の鏡（親指が反対の側）。</item>
/// <item>握りの関節（前腕の先と物をつなぐ玉継手）は前腕の先（手首の点 <see cref="HandSkeleton.Wrist"/>）で、物の側は柄の上の握る所から手首の点への
/// ずれ（<see cref="WristFromHandle"/>）の所。手首は手の関節: 前腕と物（手の格子が乗る）の間の自在継手と、人の可動域の止め（<c>Fighter.Arm</c>）。
/// 手首の角度は手の中立の枠（<see cref="WeaponInHand"/>: 握った物の、手の中立の向きに対する向き）から測る。</item>
/// <item>質量は物の剛体には足さない（<see cref="Aigis.Physics.Voxels.VoxelBody.CarriesNoMass"/>）。手の組織の質量は前腕の剛体の点の質量（<c>BoxerBody.SetHandMass</c>）。</item>
/// </list>
/// 手の中立の枠（N）: X は指先へ（前腕の向き）、Y は手の甲、Z = X × Y。右手は小指が +Z（骨格の座標のまま）、左手は鏡で親指が +Z。前腕の
/// 剛体の枠を腕の側でそろえた向き（<c>Fighter.Arm</c> の along: 素手の拳を前腕に付けた向き）が、手首が中立のときの N。
/// 近道: docs/DEBT.md「握る拳の形と向き」。
/// </summary>
internal static class GripHand
{
    /// <summary>
    /// 柄が掌を斜めに渡る角 [rad] の既定（ロングソード）: 柄の向きは、前腕に直角（親指の向き）から指先の側へこれだけ倒れる（手首が中立のとき、
    /// 刃と前腕のなす角は 90° − この角）。握り込んだ柄は小指の付け根の膨らみ（小指球）から人さし指の基節へ斜めに渡る（Napier の power grip）。
    /// 手の格子では人さし指・中指の付け根が薬指・小指より 1 セル（10.6 mm）先で、指 3 本の幅（63 mm）で約 10°。武器ごとの角は
    /// <see cref="Weapon.HandleObliqueOf"/>。
    /// </summary>
    public const float DefaultObliqueRadians = 15f * MathF.PI / 180f;

    /// <summary>握る手の関節の姿勢（柄を巻く握り）。</summary>
    public static HandPose Pose => HandSkeleton.GripPose;

    /// <summary>手の中立の枠での親指の向きの Z の符号（右手 −1、左手 +1）。</summary>
    public static float ThumbSign(Hand hand) => hand == Hand.Left ? 1f : -1f;

    /// <summary>柄（刃へ向く向き）の、手の中立の枠での向き（手首が中立のとき）。</summary>
    public static Vector3 HandleInHand(Hand hand, float oblique) => new(MathF.Sin(oblique), 0f, ThumbSign(hand) * MathF.Cos(oblique));

    /// <summary>
    /// 柄の峰（物のローカル +Y: 刀の反りの側・片刃の峰）の、手の中立の枠での向き: 柄に直角で、手首の側（指先と反対）。親指と人さし指の付け根の V が
    /// 柄の峰の線に乗り、刃（−Y）は指先の側（拳頭の並ぶ側）を向く（剣道の握り。上から手を添えると、手首は柄の上・後ろに来る）。
    /// </summary>
    public static Vector3 SpineInHand(Hand hand, float oblique) => new(-MathF.Cos(oblique), 0f, ThumbSign(hand) * MathF.Sin(oblique));

    /// <summary>手の中立の枠のベクトルを、握った物のローカルへ（物の X = 柄の向き、Y = 峰、Z = X × Y = 右手は手の甲・左手は掌の側）。</summary>
    public static Vector3 ToWeapon(Vector3 inHand, Hand hand, float oblique)
    {
        var x = HandleInHand(hand, oblique);
        var y = SpineInHand(hand, oblique);
        return new Vector3(Vector3.Dot(inHand, x), Vector3.Dot(inHand, y), Vector3.Dot(inHand, Vector3.Cross(x, y)));
    }

    /// <summary>握った物の、手の中立の枠での向き（物のローカル → N の回転: 物の X が柄の向き、Y が峰）。</summary>
    public static Quaternion WeaponInHand(Hand hand, float oblique)
    {
        var x = HandleInHand(hand, oblique);
        var y = SpineInHand(hand, oblique);
        var z = Vector3.Cross(x, y);
        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(new Matrix4x4(x.X, x.Y, x.Z, 0f, y.X, y.Y, y.Z, 0f, z.X, z.Y, z.Z, 0f, 0f, 0f, 0f, 1f)));
    }

    /// <summary>手の骨格の点（右手の座標）を、握った物のローカルの、柄の上の握る所から見た位置へ（左手は鏡）。</summary>
    public static Vector3 Place(Vector3 skeletonPoint, Hand hand, float oblique)
    {
        var p = hand == Hand.Left ? skeletonPoint with { Z = -skeletonPoint.Z } : skeletonPoint;
        return ToWeapon(p - HandSkeleton.GripCenter, hand, oblique);
    }

    /// <summary>柄の上の握る所から、前腕の先（手首の点）までのずれ（握った物のローカル）。握りの玉継手の物の側はこの分ずれた所。</summary>
    public static Vector3 WristFromHandle(Hand hand, float oblique) => Place(HandSkeleton.Wrist, hand, oblique);

    /// <summary>半径 <paramref name="radius"/> [m] の柄が占める所（握る手の格子の座標: 格子の中心 = 握る所を通り、物の X に沿う）。</summary>
    public static Func<Vector3, bool> Held(float radius) => p => (p.Y * p.Y) + (p.Z * p.Z) <= radius * radius;

    /// <summary>握る手 <paramref name="hand"/> の手形の置き方（骨格の点 → 握る手の格子の座標）。</summary>
    public static Func<Vector3, Vector3> Placement(Hand hand, float oblique) => p => Place(p, hand, oblique);

    /// <summary>空の握り手の格子（置いたときと同じ大きさ。握っていない間の物の剛体に重ねておく。左右で同じ大きさ）。</summary>
    public static VoxelGrid EmptyGrid(float oblique)
    {
        _ = new BareHandState().Placed(Pose, out var grid, Held(0f), Placement(Hand.Right, oblique));
        return new VoxelGrid(grid.Palette, grid.HalfExtents, grid.Dimensions, (_, _) => 0);
    }

    /// <summary>手の中心（握る所）が物のローカルの (<paramref name="x"/>, 0, 0) に来るときの、手の格子の中心（物のローカル）。</summary>
    public static Vector3 CenterLocal(float x) => new(x, 0f, 0f);

    /// <summary>握る手が柄に沿って占める範囲 [m]: 握る所から柄頭の側（小指の側、Back）と刃の側（人さし指・親指の側、Front）。左右で同じ。</summary>
    public static (float Back, float Front) Extent(float oblique) => Extents.GetOrAdd(oblique, MeasureExtent);

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<float, (float Back, float Front)> Extents = new();

    /// <summary>
    /// 柄の上の握る手の中心（物のローカル X）。握る所 <paramref name="grips"/>（手ごと、昇順でなくてよい）に手を置き、手（<see cref="Extent"/>）が
    /// 鍔・刃の側で柄の範囲 <paramref name="span"/> を出る・もう一方の手と重なるときだけずらす（見た目の格子だけ。握りの玉継手は握る所のまま。柄頭の側ははみ出してよい）。どの手も握る所を包む範囲で動かす。
    /// </summary>
    public static float[] Centers((float Min, float Max) span, IReadOnlyList<float> grips, float oblique)
    {
        var g = grips.ToArray();
        var centers = new float[g.Length];
        Centers(span, g, centers, oblique);
        return centers;
    }

    /// <summary>上の手の中心の、割り当てをしない形（手は 1 つか 2 つ。答えは <paramref name="centers"/> へ）。</summary>
    public static void Centers((float Min, float Max) span, ReadOnlySpan<float> grips, Span<float> centers, float oblique)
    {
        var (back, front) = Extent(oblique);
        for (var i = 0; i < grips.Length; i++)
        {
            centers[i] = Fit(grips[i], span, back, front);
        }

        if (grips.Length == 2)
        {
            var (low, high) = grips[0] <= grips[1] ? (0, 1) : (1, 0);
            var overlap = centers[low] + front - (centers[high] - back);
            if (overlap > 0f)
            {
                // 下の手を柄頭の側へ、残りを上の手の鍔の側へ（どちらも握る所を包む範囲・柄の範囲の中で）。
                var down = MathF.Min(overlap, centers[low] - (grips[low] - front));
                centers[low] -= MathF.Max(0f, down);
                overlap = centers[low] + front - (centers[high] - back);
                var up = MathF.Min(MathF.Max(0f, overlap), MathF.Min(span.Max - front, grips[high] + back) - centers[high]);
                centers[high] += MathF.Max(0f, up);
            }
        }
    }

    private static float Fit(float grip, (float Min, float Max) span, float back, float front)
    {
        // 鍔・刃の側（span.Max）へは食い込ませない。柄頭の側は手の付け根（小指球）がはみ出してよい（剣道の左手も小指を柄頭に掛け、掌の付け根は柄の外）。
        var center = MathF.Min(grip, span.Max - front);
        return Math.Clamp(center, grip - front, grip + back); // 握る所は手の中に残す
    }

    private static (float Back, float Front) MeasureExtent(float oblique)
    {
        _ = new BareHandState().Placed(Pose, out var grid, Held(0f), Placement(Hand.Right, oblique));
        var (min, max) = (float.MaxValue, float.MinValue);
        for (var i = 0; i < grid.CellCount; i++)
        {
            if (grid.MaterialAt(i) != 0)
            {
                var (x, y, z) = grid.Coordinates(i);
                var c = grid.CellCenter(x, y, z).X;
                min = MathF.Min(min, c - (0.5f * HandSkeleton.Cell));
                max = MathF.Max(max, c + (0.5f * HandSkeleton.Cell));
            }
        }

        return (-min, max);
    }
}
