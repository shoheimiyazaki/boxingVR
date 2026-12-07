using System.Numerics;
using Aigis.Foundation.Voxels;

namespace MiniRing.Voxels;

/// <summary>
/// 体を作る材質と、部位のボクセルの作り方（<see cref="Body.BodyPlan"/> が持つ値）。<see cref="BoxerBody.BuildPartGrid"/> と <see cref="BodyMassTable"/> は
/// 種類を尋ねず、ここを通る。標準の作り方（基準体格の格子を伸縮する）で足りない部位だけ <see cref="OwnPartGrid"/> が自前の格子を返す。
/// </summary>
internal abstract class AnatomyStyle
{
    /// <summary>この体を作る材質の表。</summary>
    public abstract VoxelPalette Palette { get; }

    /// <summary>衣装（トランクス・グローブ）を着る。</summary>
    public abstract bool WearsOutfit { get; }

    /// <summary>頭に顔の層（7 mm の細かい格子: <see cref="FaceLayer"/>）を重ねる。</summary>
    public abstract bool HasFaceLayer { get; }

    /// <summary>標準の作り方によらない部位の格子。null なら標準の手順で作る。顔の色の表 <paramref name="lookPalette"/> も、ここで使うなら作る。</summary>
    public virtual VoxelGrid? OwnPartGrid(BodyPartKind kind, Vector3 half, FaceLook? look, ref VoxelPalette? lookPalette) => null;

    /// <summary>標準の手順で作った格子の仕上げ（外見のセルだけに触れる）。</summary>
    public virtual VoxelGrid Finish(BodyPartKind kind, VoxelGrid grid, VoxelPalette? lookPalette, bool mirrorX) => grid;
}

/// <summary>人の体（基準体格の格子を伸縮し、衣装と顔の層を重ねる標準の作り方）。</summary>
internal sealed class HumanAnatomyStyle : AnatomyStyle
{
    public static HumanAnatomyStyle Instance { get; } = new();

    public override VoxelPalette Palette => BoxerAnatomy.Palette;

    public override bool WearsOutfit => true;

    public override bool HasFaceLayer => true;
}

/// <summary>エイリアンの体（外骨格の板・尖った脚・顔の層なし。材質は <see cref="AlienAnatomy.Palette"/>）。</summary>
internal sealed class AlienAnatomyStyle : AnatomyStyle
{
    public static AlienAnatomyStyle Instance { get; } = new();

    public override VoxelPalette Palette => AlienAnatomy.Palette;

    public override bool WearsOutfit => false;

    public override bool HasFaceLayer => false;

    public override VoxelGrid? OwnPartGrid(BodyPartKind kind, Vector3 half, FaceLook? look, ref VoxelPalette? lookPalette)
    {
        lookPalette ??= look?.Palette(AlienAnatomy.Palette) ?? AlienAnatomy.Palette;
        if (kind == BodyPartKind.Head)
        {
            var head = AlienAnatomy.Head(half, lookPalette);
            BoxerSpine.Place(kind, head);
            return head;
        }

        return kind is BodyPartKind.Coxa or BodyPartKind.Foot or BodyPartKind.Toe ? AlienAnatomy.LegSegment(kind, half, lookPalette) : null;
    }

    public override VoxelGrid Finish(BodyPartKind kind, VoxelGrid grid, VoxelPalette? lookPalette, bool mirrorX) =>
        AlienAnatomy.Plate(kind, grid, lookPalette!, mirrorX);
}
