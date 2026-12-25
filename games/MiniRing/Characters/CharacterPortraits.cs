using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics;
using MiniRing.LowPoly;
using MiniRing.Voxels;

namespace MiniRing.Characters;

/// <summary>
/// 肖像の 1 枚（四角の並び = ドット絵）。試合の体のボクセルを正面（+Z 側）から見て、いちばん手前のセルの材質を写したもの。
/// 絵を描き起こさない（見えている体 = 試合の体、CLAUDE.md §1.7）。明るさは、手前のセルの奥行きの段差（隣との差）から出した
/// 光の当たり方（左上から）だけで、顔の起伏（鼻・あご・頬骨）が見える。色は、顔の層のセルなら試合と同じセルごとの色
/// （<see cref="FaceCellColors"/>: 唇・眉・瞳・刈り上げ…）、ほかは材質の表（<see cref="Palette"/>）から引く。
/// </summary>
public sealed class PortraitImage(int width, int height, byte[] materials, float[] shade, VoxelPalette palette, float pixelMeters, Vector4[]? own = null)
{
    public int Width { get; } = width;
    public int Height { get; } = height;

    /// <summary>1 ピクセルの実寸 [m]。</summary>
    public float PixelMeters { get; } = pixelMeters;

    /// <summary>ピクセルごとの材質（0 = 何も無い）。行は上から。</summary>
    public IReadOnlyList<byte> Materials { get; } = materials;

    /// <summary>ピクセルごとの明るさの倍率。</summary>
    public IReadOnlyList<float> Shade { get; } = shade;

    public VoxelPalette Palette { get; } = palette;

    /// <summary>描いたピクセルの数。</summary>
    public int FilledCount => materials.Count(m => m != 0);

    public byte MaterialAt(int x, int y) => materials[x + (y * Width)];

    /// <summary>
    /// ピクセルの色（何も無ければ透明）。<paramref name="blueCorner"/> が true なら、赤コーナーのトランクスを青コーナーの色へ替える
    /// （試合では 2 人のトランクスの色がコーナーで決まる）。
    /// </summary>
    public Vector4 ColorAt(int x, int y, bool blueCorner = false)
    {
        var material = MaterialAt(x, y);
        if (material == 0)
        {
            return Vector4.Zero;
        }

        if (blueCorner && material == BoxerAnatomy.RedTrunks)
        {
            material = BoxerAnatomy.BlueTrunks;
        }

        var color = own is not null && own[x + (y * Width)] is { W: > 0f } painted ? painted : Palette[material].SurfaceColor;
        var s = shade[x + (y * Width)];
        return new Vector4(Math.Clamp(color.X * s, 0f, 1f), Math.Clamp(color.Y * s, 0f, 1f), Math.Clamp(color.Z * s, 0f, 1f), 1f);
    }
}

/// <summary>1 人の肖像: 顔（頭だけ・セルの大きさ）と全身（体格の寸法のまま）。</summary>
/// <param name="Face">頭の正面。1 ピクセル = ボクセル 1 つ。</param>
/// <param name="Body">全身の正面（腕は体の脇へ下ろす）。1 ピクセルの実寸は <see cref="PortraitImage.PixelMeters"/>。</param>
/// <param name="HeightMeters">全身の高さ [m]（頭の上から足の裏まで）。</param>
/// <param name="WidthMeters">全身の幅 [m]（腕を下ろした肩幅）。</param>
public sealed record CharacterPortrait(PortraitImage Face, PortraitImage Body, float HeightMeters, float WidthMeters);

/// <summary>
/// 名簿のキャラクターの肖像を、試合で使う体のボクセルから作る。部位の格子は試合の体と同じ関数（<see cref="BoxerBody.BuildPartGrid"/>）で作り、
/// 立った姿（<see cref="Fighter.Spawn"/> の T ポーズ）に置いて、腕だけ肩を軸に体の脇へ下ろす（どの部位も回すだけ。作り直さない）。
/// 正面から奥へ光線を通し、最初に当たったセルの材質をピクセルにする。
/// </summary>
public static class CharacterPortraits
{
    /// <summary>全身の写しの 1 ピクセルの実寸 [m]（物理の空間）。ボクセル 1 つ（14 mm）= 1 ピクセル（顔の目・髪・ひげが見える細かさ）。</summary>
    public const float BodyPixelMeters = 0.01408f;

    /// <summary>1 人の肖像を作る（背景スレッドから呼べる。物理のワールドは使い捨て）。</summary>
    public static CharacterPortrait Build(FighterCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var tuning = FighterTuning.Default with { Build = character.Build };
        var standard = FighterTuning.Default with { Build = BodyBuild.Standard };
        var model = BoxerModel.Build(standard.HalfExtents, tuning.ModelSubdivisions);
        using var world = new PhysicsWorld(Vector3.Zero);
        var fighter = Fighter.Spawn(world, tuning, "portrait", Vector3.Zero, 0f);
        var parts = new List<Placed>();
        VoxelPalette? palette = null;
        var head = new List<Placed>();

        foreach (var id in fighter.AllParts)
        {
            var kind = fighter.KindOf(id);
            var half = fighter.HalfExtentsOf(id);
            var grid = BoxerBody.BuildPartGrid(kind, half, tuning, model, model, Outfit.RedCorner, BoxerVoxelOverrides.Shipped, FaceLayer.LookWith(character.Look, character.Face), ref palette,
                mirrorX: fighter.OnPlusXSide(id)); // 試合の体と同じく、+X 側の腕・脚は鏡に写す
            var state = world.GetState(id);
            var (position, orientation) = (state.Position, state.Orientation);
            if (kind is BodyPartKind.UpperArm or BodyPartKind.Forearm)
            {
                // 肩（上腕の体に近い端）を軸に、腕を体の脇へ下ろす（外向き ±X → 下向き −Y）。前腕も同じ回転（まっすぐ下ろす）。
                var upper = fighter.Parts;
                var isRight = id == upper.RightUpperArm || id == upper.RightForearm;
                var side = isRight ? 1f : -1f;
                var upperId = isRight ? upper.RightUpperArm : upper.LeftUpperArm;
                var upperState = world.GetState(upperId);
                var upperHalf = fighter.HalfExtentsOf(upperId);
                var shoulder = upperState.Position - new Vector3(side * upperHalf.X, 0f, 0f);
                var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -side * MathF.PI / 2f);
                position = shoulder + Vector3.Transform(position - shoulder, turn);
                orientation = Quaternion.Concatenate(orientation, turn);
            }

            if (id == fighter.Parts.Head)
            {
                if (!character.Build.Plan.Anatomy.HasFaceLayer)
                {
                    var alien = new Placed(grid, position, orientation, half);
                    parts.Add(alien);
                    head.Add(alien);
                    continue;
                }

                // 頭は試合の体と同じく、頭蓋骨の中（14 mm）と顔の層（7 mm、キャラの顔: FaceLayer）の 2 つの格子。
                var (inner, faceLayer, colors) = FaceLayer.Build(grid, character.Face);
                head.Add(new Placed(inner, position, orientation, half));
                head.Add(new Placed(faceLayer, position, orientation, half, colors));
                parts.AddRange(head);
                continue;
            }

            parts.Add(new Placed(grid, position, orientation, half));
        }

        if (palette is null) { throw new InvalidOperationException("体の部位が 1 つも作られませんでした。"); }
        var body = Render(parts, palette, BodyPixelMeters, out var height, out var width);
        var face = Render(head, palette, tuning.VoxelSize / FaceLayer.Subdivision, out _, out _); // 顔は顔の層の細かさ（1 ピクセル = 顔の層のセル 1 つ）
        return new CharacterPortrait(face, body, height, width);
    }

    /// <summary>
    /// 頭だけの絵を、向き（<paramref name="yawsDegrees"/>: 0 = 正面、+ = 本人の左から見た斜め）ごとに作る（作成画面の顔のプレビュー）。
    /// 全身の肖像（<see cref="Build"/>）と同じ関数で頭の格子（頭蓋骨の中 + 顔の層）を作り、体は作らないので速い（スライダーを動かすたびに作り直せる）。
    /// 1 ピクセル = 顔の層のセル 1 つ。顔の層を持たない体（異形の体）は頭の格子だけ。
    /// </summary>
    public static IReadOnlyList<PortraitImage> BuildHeadViews(FighterCharacter character, IReadOnlyList<float> yawsDegrees)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(yawsDegrees);
        var tuning = FighterTuning.Default with { Build = character.Build };
        var standard = FighterTuning.Default with { Build = BodyBuild.Standard };
        var model = BoxerModel.Build(standard.HalfExtents, tuning.ModelSubdivisions);
        using var world = new PhysicsWorld(Vector3.Zero);
        var fighter = Fighter.Spawn(world, tuning, "portrait", Vector3.Zero, 0f);
        var id = fighter.Parts.Head;
        VoxelPalette? palette = null;
        var half = fighter.HalfExtentsOf(id);
        var grid = BoxerBody.BuildPartGrid(fighter.KindOf(id), half, tuning, model, model, Outfit.RedCorner, BoxerVoxelOverrides.Shipped, FaceLayer.LookWith(character.Look, character.Face), ref palette,
            mirrorX: fighter.OnPlusXSide(id));
        if (palette is null) { throw new InvalidOperationException("頭の格子が作られませんでした。"); }
        var state = world.GetState(id);
        (VoxelGrid Grid, FaceCellColors? Colors)[] layers = [(grid, null)];
        if (character.Build.Plan.Anatomy.HasFaceLayer)
        {
            var (inner, faceLayer, colors) = FaceLayer.Build(grid, character.Face);
            layers = [(inner, null), (faceLayer, colors)];
        }

        var views = new List<PortraitImage>();
        foreach (var yaw in yawsDegrees)
        {
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw * MathF.PI / 180f);
            var orientation = Quaternion.Concatenate(state.Orientation, turn);
            views.Add(Render([.. layers.Select(g => new Placed(g.Grid, state.Position, orientation, half, g.Colors))], palette, tuning.VoxelSize / FaceLayer.Subdivision / (yaw == 0f ? 1f : 2f), out _, out _, depthStep: 0.0012f)); // 斜めは細かく写す（セルと同じ大きさの画素では、向きを変えた格子の縁がちらつく）
        }

        return views;
    }

    private readonly record struct Placed(VoxelGrid Grid, Vector3 Position, Quaternion Orientation, Vector3 Half, FaceCellColors? Colors = null)
    {
        public float Radius => Half.Length();
        public Quaternion Inverse => Quaternion.Conjugate(Orientation);
    }

    /// <summary>
    /// 部位を正面（+Z から −Z へ）の光線で写す。ピクセルの中心ごとに、各部位の格子の中へ奥行き方向に刻んで進み、
    /// 最初に当たった（いちばん手前の）セルを採る。空の行・列は切り取り、左右は体の中心線に対して対称に切る。
    /// </summary>
    private static PortraitImage Render(List<Placed> parts, VoxelPalette palette, float pixel, out float heightMeters, out float widthMeters, float depthStep = 0.003521f)
    {
        var (min, max) = (new Vector3(float.MaxValue), new Vector3(float.MinValue));
        foreach (var p in parts)
        {
            min = Vector3.Min(min, p.Position - new Vector3(p.Radius));
            max = Vector3.Max(max, p.Position + new Vector3(p.Radius));
        }

        var axisX = parts.All(p => p.Position == parts[0].Position) ? parts[0].Position.X : 0f; // 頭だけ（重ねた格子）なら頭の中心
        var halfWidth = MathF.Max(MathF.Abs(max.X - axisX), MathF.Abs(min.X - axisX));
        var columns = (int)MathF.Ceiling(halfWidth / pixel) * 2;
        var rows = (int)MathF.Ceiling((max.Y - min.Y) / pixel);
        var materials = new byte[columns * rows];
        var own = new Vector4[columns * rows];
        var depth = new float[columns * rows];
        var cell = depthStep; // 奥行きの刻み: 既定は顔の層のセル（7 mm）の半分（斜めに向けた頭は薄い皮の層を飛ばさないよう細かくする）
        for (var row = 0; row < rows; row++)
        {
            var y = max.Y - ((row + 0.5f) * pixel);
            for (var column = 0; column < columns; column++)
            {
                var x = axisX + (((column + 0.5f) - (columns * 0.5f)) * pixel);
                var best = float.MinValue;
                byte bestMaterial = 0;
                var bestColor = Vector4.Zero;
                foreach (var p in parts)
                {
                    var dx = x - p.Position.X;
                    var dy = y - p.Position.Y;
                    var radius = p.Radius;
                    if ((dx * dx) + (dy * dy) > radius * radius)
                    {
                        continue;
                    }

                    var reach = MathF.Sqrt((radius * radius) - (dx * dx) - (dy * dy));
                    var dims = p.Grid.Dimensions;
                    for (var z = p.Position.Z + reach; z > p.Position.Z - reach && z > best; z -= cell)
                    {
                        var local = Vector3.Transform(new Vector3(x, y, z) - p.Position, p.Inverse);
                        var c = (local + p.Half) / (2f * p.Half);
                        if (c.X < 0f || c.Y < 0f || c.Z < 0f || c.X >= 1f || c.Y >= 1f || c.Z >= 1f)
                        {
                            continue;
                        }

                        var (gx, gy, gz) = ((int)(c.X * dims.X), (int)(c.Y * dims.Y), (int)(c.Z * dims.Z));
                        var m = p.Grid.At(gx, gy, gz);
                        if (m != 0)
                        {
                            best = z;
                            bestMaterial = m;
                            bestColor = p.Colors?.At(p.Grid.Index(gx, gy, gz), m) ?? Vector4.Zero;
                            break;
                        }
                    }
                }

                materials[column + (row * columns)] = bestMaterial;
                own[column + (row * columns)] = bestColor;
                depth[column + (row * columns)] = best;
            }
        }

        return Crop(materials, own, depth, columns, rows, palette, pixel, out heightMeters, out widthMeters);
    }

    /// <summary>肖像の陰影の面の傾きを読む幅 [画素]（片側）と、その重みの広がり [画素]。1 画素の階段が消え、鼻・頬の丸みは残る幅。</summary>
    private const int SlopeReach = 3;

    private const float SlopeSigma = 1.7f;

    private static PortraitImage Crop(byte[] materials, Vector4[] own, float[] depth, int columns, int rows, VoxelPalette palette, float pixel,
        out float heightMeters, out float widthMeters)
    {
        int top = rows, bottom = -1, left = columns, right = -1;
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                if (materials[column + (row * columns)] != 0)
                {
                    (top, bottom) = (Math.Min(top, row), Math.Max(bottom, row));
                    (left, right) = (Math.Min(left, column), Math.Max(right, column));
                }
            }
        }

        if (bottom < 0)
        {
            throw new InvalidOperationException("肖像に何も写りませんでした（体の格子が空）。");
        }

        // 左右は体の中心線に対して対称（中心の列からの遠い方に合わせる）。
        var center = columns / 2;
        var span = Math.Max(center - left, right - center + 1);
        left = center - span;
        right = center + span - 1;
        var width = right - left + 1;
        var height = bottom - top + 1;
        var cropped = new byte[width * height];
        var colors = new Vector4[width * height];
        var shade = new float[width * height];
        // 面の傾き = まわりの画素の奥行きに当てはめた平面（重み付きの最小二乗）。ボクセルの表面は 1 セルずつの階段なので、狭い幅の差分では緩い頬・あごに
        // 段ごとの点々の影が出る。奥行きが離れた画素（鼻の横・耳の縁の向こう）は別の面なので数えない。
        (float X, float Y) Slope(int column, int row)
        {
            var center = depth[column + (row * columns)];
            float w = 0f, x = 0f, y = 0f, z = 0f, xx = 0f, xy = 0f, yy = 0f, xz = 0f, yz = 0f;
            for (var dy = -SlopeReach; dy <= SlopeReach; dy++)
            {
                for (var dx = -SlopeReach; dx <= SlopeReach; dx++)
                {
                    var (c, r) = (column + dx, row + dy);
                    if (c < left || c > right || r < top || r > bottom || materials[c + (r * columns)] == 0)
                    {
                        continue;
                    }

                    var dz = (depth[c + (r * columns)] - center) / pixel;
                    if (MathF.Abs(dz) > SlopeReach)
                    {
                        continue;
                    }

                    var k = MathF.Exp(-((dx * dx) + (dy * dy)) / (2f * SlopeSigma * SlopeSigma));
                    (w, x, y, z) = (w + k, x + (k * dx), y + (k * dy), z + (k * dz));
                    (xx, xy, yy) = (xx + (k * dx * dx), xy + (k * dx * dy), yy + (k * dy * dy));
                    (xz, yz) = (xz + (k * dx * dz), yz + (k * dy * dz));
                }
            }

            (xx, xy, yy) = (xx - (x * x / w), xy - (x * y / w), yy - (y * y / w));
            (xz, yz) = (xz - (x * z / w), yz - (y * z / w));
            var determinant = (xx * yy) - (xy * xy);
            return determinant <= 1e-4f ? (0f, 0f) : (((xz * yy) - (yz * xy)) / determinant, ((yz * xx) - (xz * xy)) / determinant);
        }
        for (var row = top; row <= bottom; row++)
        {
            for (var column = left; column <= right; column++)
            {
                var i = column + (row * columns);
                var (cx, cy) = (column - left, row - top);
                cropped[cx + (cy * width)] = materials[i];
                colors[cx + (cy * width)] = own[i];
                if (materials[i] == 0)
                {
                    continue;
                }

                // 奥行きの傾き（セルの大きさ当たり）から法線を出し、左上から当てる。平らな面は 1 に近い明るさ。
                var (dzdx, dzdy) = Slope(column, row);
                var normal = Vector3.Normalize(new Vector3(-dzdx, dzdy, 1f));
                var light = Vector3.Normalize(new Vector3(-0.35f, 0.45f, 0.82f));
                shade[cx + (cy * width)] = MathF.Round(Math.Clamp(0.55f + (0.55f * Math.Max(0f, Vector3.Dot(normal, light))), 0.55f, 1.05f) * 24f) / 24f; // 24 段に丸める（同じ明るさの連なりを 1 つの四角にまとめられる）
            }
        }

        heightMeters = height * pixel;
        widthMeters = width * pixel;
        return new PortraitImage(width, height, cropped, shade, palette, pixel, colors);
    }
}
