using System.Text.Json.Nodes;
using MiniRing.Characters;

namespace MiniRing.Studio;

internal sealed record CheckPlayback(string Type, string Red, string? Blue, int Seed, float Seconds, DummyMode? Dummy)
{
    public static CheckPlayback Parse(JsonObject scene)
    {
        var type = (string?)scene["type"] ?? throw new ArgumentException("scene.type が必要です");
        if (type is not ("spar" or "drill-attack" or "drill-guard")) { throw new ArgumentException("この場面は窓で再生できません"); }
        var red = (string?)scene[type == "spar" ? "red" : "fighter"] ?? throw new ArgumentException("ファイターが必要です");
        var blue = (string?)scene["blue"];
        if (type == "spar" && (!FighterPackage.IsValidId(red) || blue is null || !FighterPackage.IsValidId(blue))) { throw new ArgumentException("ファイター ID が不正です"); }
        var seed = (int?)scene["seed"] ?? throw new ArgumentException("scene.seed が必要です");
        var seconds = (float?)scene["seconds"] ?? throw new ArgumentException("scene.seconds が必要です");
        if (!float.IsFinite(seconds) || seconds <= 0 || seconds > (type == "spar" ? 300 : 60)) { throw new ArgumentException("scene.seconds が範囲外です"); }
        var dummy = StudioGame.ParseDummy((string?)scene["dummy"]);
        if (type != "spar" && dummy is not null) { throw new ArgumentException("ドリルに dummy は指定できません"); }
        if (type == "spar" && blue == "dummy" && dummy is null) { dummy = DummyMode.Still; }
        return new(type, red, blue, seed, seconds, dummy);
    }
}
