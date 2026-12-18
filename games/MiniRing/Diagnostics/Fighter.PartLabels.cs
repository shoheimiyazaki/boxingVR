namespace MiniRing;

public sealed partial class Fighter
{
    /// <summary>表示用の部位名。左右は本人から見た側、脚対は前・後・中で区別する。</summary>
    public IReadOnlyDictionary<int, string> PartLabels()
    {
        var p = Parts;
        var names = new Dictionary<int, string>
        {
            [p.Head] = "頭", [p.Chest] = "胸", [p.Pelvis] = "腰",
            [p.RightUpperArm] = "左上腕", [p.LeftUpperArm] = "右上腕",
            [p.RightForearm] = "左前腕", [p.LeftForearm] = "右前腕",
        };
        if (p.Abdomen is int abdomen) { names[abdomen] = "腹"; }
        for (var i = 0; i < LegCount; i++)
        {
            var leg = LegAt(i);
            var pair = i / 2;
            var position = _rearLegs.Length == 0 ? "" : pair == 0 ? "前" : pair == 1 ? "後" : $"中{pair - 1}";
            var prefix = position + (leg.AigisLeft ? "右" : "左");
            names[leg.Thigh] = prefix + "腿";
            names[leg.Shin] = prefix + "脛";
            names[leg.Heel] = prefix + "足";
            names[leg.Toe] = prefix + "つま先";
            if (leg.Coxa is int coxa) { names[coxa] = prefix + "基節"; }
        }
        return names;
    }
}
