using MiniRing.Arena;
using MiniRing.Bots;

/// <summary>顔・肖像・キャラメイク・ボクセルと武器のファイル。</summary>
internal partial class Program
{
    private static int Faces(Options o)
    {
        // --parts <部位>: その部位の部品を 1 つずつ --roster の 1 人（既定 marcus）に付けて並べる。--seeds a-b: 種から作った顔。
        // --roster all か id の並び: 名簿のキャラ（体格・顔はキャラのファイルの値）。無ければ --names のボット。
        if (o.Get("parts") is { } category)
        {
            return FaceSheet.RunParts(o.Get("out") ?? "docs/images/face_parts.png", CharacterArg.Resolve(o.Get("roster") ?? "marcus"), category);
        }

        if (o.Get("seeds") is { } seeds)
        {
            var range = seeds.Split('-').Select(s => ulong.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var drafts = Enumerable.Range(0, (int)(range[^1] - range[0]) + 1).Select(i => MiniRing.Characters.CharacterGenerator.Generate(range[0] + (ulong)i, MiniRing.Characters.GenerateScope.All) with { Id = $"seed-{range[0] + (ulong)i}" });
            return FaceSheet.RunRoster(o.Get("out") ?? "docs/images/seed_faces.png", [.. drafts.Select(d => MiniRing.Characters.CharacterMaker.ToFile(d, []).Character)]);
        }

        if (o.Get("roster") is { } roster)
        {
            var characters = roster == "all" ? [.. MiniRing.Characters.CharacterRoster.All] : roster.Split(',').Select(CharacterArg.Resolve).ToList();
            return FaceSheet.RunRoster(o.Get("out") ?? "docs/images/roster_faces.png", characters);
        }

        var names = o.List("names", [.. BotCatalog.Names]).Select(Load).ToList();
        return FaceSheet.Run(o.Get("out") ?? "docs/images/gen13_faces.png", names, o.Int("columns", 3, min: 1));
    }

    // 名簿の肖像（メニューの顔・全身の絵）を PNG に（--out フォルダ、--scale 1 ピクセルの拡大、既定 4）。
    private static int Maker(Options o) => MiniRing.Arena.Maker.MakerServer.Run(o.Int("port", 5180, min: 1), o.Get("save-dir"), o.Get("open") != "no");

    private static int Portraits(Options o) => PortraitExport.Run(o.Get("out") ?? "portraits", MiniRing.Characters.CharacterRoster.All, o.Int("scale", 4, min: 1));

    private static int VoxExport(Options o)
    {
        var from = o.Get("from") ?? "current";
        return from is "current" or "generated"
            ? VoxelTool.Export(o.Get("out") ?? "boxer.vox", generated: from == "generated")
            : throw new ArgumentException($"--from は current か generated です（{from}）。");
    }

    private static int VoxCheck(Options o)
    {
        var input = o.Get("in") ?? throw new ArgumentException("--in に直した .vox を渡してください。");
        var install = o.Get("install") ?? "no";
        return install is "yes" or "no" ? VoxelTool.Check(input, install == "yes") : throw new ArgumentException($"--install は yes か no です（{install}）。");
    }

    private static int WeaponExport(Options o)
    {
        var from = o.Get("from") ?? "current";
        return from is "current" or "generated"
            ? VoxelTool.ExportWeapons(o.Get("out") ?? "weapons.vox", generated: from == "generated")
            : throw new ArgumentException($"--from は current か generated です（{from}）。");
    }

    private static int WeaponCheck(Options o)
    {
        var input = o.Get("in") ?? throw new ArgumentException("--in に直した .vox を渡してください。");
        var install = o.Get("install") ?? "no";
        return install is "yes" or "no" ? VoxelTool.CheckWeapons(input, install == "yes") : throw new ArgumentException($"--install は yes か no です（{install}）。");
    }
}
