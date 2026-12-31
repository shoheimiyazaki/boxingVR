using System.Numerics;
using MiniRing.Voxels;

namespace MiniRing.Commentary;

/// <summary>
/// 体の細かい場所の呼び名（中継の言葉）。部位の箱の中の点（各軸 −1..1、+X が本人の左・+Y が上・+Z が前）から、
/// おでこ・目・頬・こめかみ・みぞおち…ぐらいの細かさで名前を付ける。手足は部位の名前（右前腕など）。
/// </summary>
public static class BodyWords
{
    public static string Region(BodyPartKind kind, Vector3 n, string partName)
    {
        var side = n.X > 0f ? "左" : "右";
        switch (kind)
        {
            case BodyPartKind.Head:
                if (n.Y > 0.75f)
                {
                    return "頭のてっぺん";
                }

                if (n.Z < -0.35f)
                {
                    return "後頭部";
                }

                if (MathF.Abs(n.X) > 0.65f)
                {
                    return n.Y > 0.15f ? $"{side}のこめかみ" : n.Y > -0.35f ? $"{side}の耳" : $"{side}のあご";
                }

                return n.Y > 0.4f ? "おでこ"
                    : n.Y > 0.1f ? (MathF.Abs(n.X) > 0.25f ? $"{side}の目" : "眉間")
                    : n.Y > -0.3f ? (MathF.Abs(n.X) > 0.35f ? $"{side}の頬" : "鼻")
                    : n.Y > -0.6f ? (MathF.Abs(n.X) > 0.4f ? $"{side}の頬の下" : "口")
                    : "あご";
            case BodyPartKind.Chest:
                if (n.Z < -0.4f)
                {
                    return $"背中の{side}";
                }

                if (MathF.Abs(n.X) > 0.7f)
                {
                    return $"{side}のわき";
                }

                return n.Y > 0.35f ? (MathF.Abs(n.X) < 0.3f ? "鎖骨の下" : $"{side}の胸の上")
                    : n.Y > -0.25f ? (MathF.Abs(n.X) < 0.3f ? "胸の真ん中" : $"{side}の胸")
                    : MathF.Abs(n.X) < 0.35f ? "みぞおち"
                    : $"{side}の脇腹";
            case BodyPartKind.Pelvis:
                return n.Z < -0.4f ? "腰" : MathF.Abs(n.X) > 0.6f ? $"{side}の脇腹の下" : n.Y > 0f ? "へその上" : "下腹";
            default:
                return partName;
        }
    }

    public static string Material(byte m) => m switch
    {
        BoxerAnatomy.Skin or BoxerAnatomy.JointSkin => "皮膚",
        BoxerAnatomy.Muscle => "筋肉",
        BoxerAnatomy.Bone => "骨",
        BoxerAnatomy.Brain => "脳",
        BoxerAnatomy.Heart => "心臓",
        BoxerAnatomy.Lung => "肺",
        BoxerAnatomy.Liver => "肝臓",
        BoxerAnatomy.Gut => "腸",
        BoxerAnatomy.Eye or BoxerAnatomy.Pupil => "目",
        BoxerAnatomy.Hair => "髪",
        BoxerAnatomy.RedTrunks or BoxerAnatomy.BlueTrunks or BoxerAnatomy.Waistband => "トランクス",
        BoxerAnatomy.Boot => "シューズ",
        BoxerAnatomy.RedGlove or BoxerAnatomy.BlueGlove or BoxerAnatomy.RedGloveThumb or BoxerAnatomy.BlueGloveThumb or BoxerAnatomy.GloveTrim or BoxerAnatomy.Padding => "グローブ",
        BoxerAnatomy.Iron or BoxerAnatomy.GunSteel => "鉄",
        BoxerAnatomy.Wood => "木",
        _ => "装備",
    };
}
