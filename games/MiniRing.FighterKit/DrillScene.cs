using System.Text.Json.Nodes;
using MiniRing.Characters;
using MiniRing.Training;
using MiniRing.Motion;

namespace MiniRing.FighterKit;

/// <summary>check と頭なし再生で同じドリル条件を使う。</summary>
internal static class DrillScene
{
    public static JsonObject Run(string root, string type, string fighter, int seed, float seconds)
        => Measure(Kit.Find(root, fighter).Character, type, seed, seconds);

    public static JsonObject Measure(FighterCharacter fighter, string type, int seed, float seconds)
    {
        if (!float.IsFinite(seconds) || seconds <= 0f || seconds > 60f)
        {
            throw KitException.Usage("seconds は 0 より大きく 60 以下です。", "seconds must be greater than 0 and at most 60.");
        }
        if (type == "drill-attack")
        {
            var r = new AttackLab(1, seconds, seed, _ => { }, fighter: fighter).Measure("1", 0.08f, 1.05f);
            return new JsonObject { ["thrown"] = r.Thrown, ["hits"] = r.Hits, ["headHits"] = r.HeadHits,
                ["speed"] = r.Speed, ["fistSpeed"] = r.FistSpeed, ["mass"] = r.Mass, ["energy"] = r.Energy,
                ["damage"] = r.Damage, ["seconds"] = r.Seconds, ["gap"] = r.Gap };
        }
        if (type == "drill-guard")
        {
            var trials = new[] { BodyPartKind.Head, BodyPartKind.Chest }
                .Select(part => GuardTrial.Run(GuardTrial.KatanaAttack("kesa", part, new AimTuning(Lead: 0.4f, MaxShift: 1.4f, ForwardGain: 0.5f)), fighter, FighterTuning.Default with { WristServoHz = SwordStance.Tuning.WristServoHz }, seed, seconds)).ToArray();
            return new JsonObject { ["trials"] = trials.Length, ["hits"] = trials.Sum(t => t.Hits), ["cells"] = trials.Sum(t => t.Cells),
                ["headCells"] = trials.Sum(t => t.HeadCells), ["torsoCells"] = trials.Sum(t => t.TorsoCells), ["armCells"] = trials.Sum(t => t.ArmCells),
                ["clashSteps"] = trials.Sum(t => t.ClashSteps) };
        }
        throw KitException.Usage("type は drill-attack / drill-guard です。", "type must be drill-attack or drill-guard.");
    }
}
