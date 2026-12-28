using MiniRing.Arena;

/// <summary>立つ・歩く制御の動画。</summary>
internal partial class Program
{
    private static int BreakDemoCommand(Options o)
    {
        var video = Path.GetFullPath(o.Get("out") ?? "videos/breakdemo.mp4");
        Directory.CreateDirectory(Path.GetDirectoryName(video)!);
        var only = o.Get("only");
        var scenes = BreakDemo.Scenes().Where(s => only is null || s.Title.Contains(only, StringComparison.Ordinal)).ToList();
        new SparVideo(1280, 720, o.Int("fps", 30, min: 10)).MakeBreakDemo(scenes, o.Float("seconds", 10.07f, min: 2f), video, Console.Out);
        Console.WriteLine(video);
        return 0;
    }

    private static int StandDemoCommand(Options o)
    {
        StandDemo.Stage = BalanceStage.Layout(o);
        var video = Path.GetFullPath(o.Get("out") ?? "videos/standdemo.mp4");
        Directory.CreateDirectory(Path.GetDirectoryName(video)!);
        var scenes = StandDemo.Scenes();
        new SparVideo(1280, 720, o.Int("fps", 30, min: 10)).MakeCustom("立ち方の見比べ（同じ筋書き: 立つ → 押される → 歩く）",
            step => StandDemo.Run(scenes, step), StandDemo.Camera, video, Console.Out);
        Console.WriteLine(video);
        return 0;
    }

    private static int StandPairCommand(Options o)
    {
        StandDemo.Stage = BalanceStage.Layout(o);
        var video = Path.GetFullPath(o.Get("out") ?? "videos/standpair.mp4");
        Directory.CreateDirectory(Path.GetDirectoryName(video)!);
        var scenes = StandDemo.PairScenes();
        new SparVideo(1280, 720, o.Int("fps", 30, min: 10)).MakeCustom("床の力の出し方の見比べ（関節トルク・支えの対。立つ → 押される → 体重を前足へ）",
            step => StandDemo.Run(scenes, step), StandDemo.Camera, video, Console.Out);
        Console.WriteLine(video);
        return 0;
    }

    private static int StandBoutCommand(Options o)
    {
        StandDemo.Stage = BalanceStage.Layout(o);
        var video = Path.GetFullPath(o.Get("out") ?? "videos/standbout.mp4");
        Directory.CreateDirectory(Path.GetDirectoryName(video)!);
        var scenes = StandDemo.BoutScenes();
        new SparVideo(1280, 720, o.Int("fps", 30, min: 10)).MakeCustom("ボット同士の試合で見る立ち方（標準と、脚が高さを保つ設定）",
            step => StandDemo.Run(scenes, step), StandDemo.Camera, video, Console.Out);
        Console.WriteLine(video);
        return 0;
    }

    private static int StandGaitCommand(Options o)
    {
        StandDemo.Stage = BalanceStage.Layout(o);
        var video = Path.GetFullPath(o.Get("out") ?? "videos/standgait.mp4");
        Directory.CreateDirectory(Path.GetDirectoryName(video)!);
        var scenes = StandDemo.GaitScenes();
        new SparVideo(1280, 720, o.Int("fps", 30, min: 10)).MakeCustom("足の荷重を感じて運ぶ（歩く）",
            step => StandDemo.Run(scenes, step), StandDemo.Camera, video, Console.Out);
        Console.WriteLine(video);
        return 0;
    }

    private static int StandHexaCommand(Options o)
    {
        Aigis.Physics.PhysicsWorld.DefaultVelocityIterationCount = 16; // 六足の軽い足の鎖に要る（LocomotionTuning.MultiLegChainHz）
        StandDemo.Stage = BalanceStage.Layout(o);
        var video = Path.GetFullPath(o.Get("out") ?? "videos/standhexa.mp4");
        Directory.CreateDirectory(Path.GetDirectoryName(video)!);
        var scenes = StandDemo.HexapodScenes();
        new SparVideo(1280, 720, o.Int("fps", 30, min: 10)).MakeCustom("六足が部品を積んだ立つ制御で立つ（外から足す力なし）",
            step => StandDemo.Run(scenes, step), StandDemo.Camera, video, Console.Out);
        Console.WriteLine(video);
        return 0;
    }

    private static int StandStackCommand(Options o)
    {
        StandDemo.Stage = BalanceStage.Layout(o);
        var video = Path.GetFullPath(o.Get("out") ?? "videos/standstack.mp4");
        Directory.CreateDirectory(Path.GetDirectoryName(video)!);
        var only = o.Get("only");
        var scenes = StandDemo.StackScenes().Where(s => only is null || s.Title.Contains(only, StringComparison.Ordinal)).ToList();
        new SparVideo(1280, 720, o.Int("fps", 30, min: 10)).MakeCustom("部品を積んだ立つ制御（押し・体重移動、外から足す力なし）",
            step => StandDemo.Run(scenes, step), StandDemo.Camera, video, Console.Out);
        Console.WriteLine(video);
        return 0;
    }

    private static int StandCompareCommand(Options o)
    {
        StandDemo.Stage = BalanceStage.Layout(o);
        var video = Path.GetFullPath(o.Get("out") ?? "videos/standcompare.mp4");
        Directory.CreateDirectory(Path.GetDirectoryName(video)!);
        var only = o.Get("only");
        var scenes = StandDemo.CompareScenes().Where(s => only is null || s.Title.Contains(only, StringComparison.Ordinal)).ToList();
        new SparVideo(1280, 720, o.Int("fps", 30, min: 10)).MakeCustom("足の駆動の見比べ（関節の道・対の道。同じ押しを順に、重心の Δv）",
            step => StandDemo.Run(scenes, step), StandDemo.Camera, video, Console.Out);
        Console.WriteLine(video);
        return 0;
    }

    private static int StandMilestoneCommand(Options o)
    {
        StandDemo.Stage = BalanceStage.Layout(o);
        var video = Path.GetFullPath(o.Get("out") ?? "videos/standmilestone.mp4");
        Directory.CreateDirectory(Path.GetDirectoryName(video)!);
        var only = o.Get("only");
        var scenes = StandDemo.MilestoneScenes().Where(s => only is null || s.Title.Contains(only, StringComparison.Ordinal)).ToList();
        new SparVideo(1280, 720, o.Int("fps", 30, min: 10)).MakeCustom("対の道の節目（足を動かさず打ち合う・左右へ歩く、外から足す力なし）",
            step => StandDemo.Run(scenes, step), StandDemo.Camera, video, Console.Out);
        Console.WriteLine(video);
        return 0;
    }

    private static int StandFightCommand(Options o)
    {
        StandDemo.Stage = BalanceStage.Layout(o);
        var video = Path.GetFullPath(o.Get("out") ?? "videos/standfight.mp4");
        Directory.CreateDirectory(Path.GetDirectoryName(video)!);
        var scenes = StandDemo.FightScenes();
        new SparVideo(1280, 720, o.Int("fps", 30, min: 10)).MakeCustom("対の道の打ち合い（足を動かさず、外の補助 0。効く打撃で崩れる）",
            step => StandDemo.Run(scenes, step), StandDemo.Camera, video, Console.Out);
        Console.WriteLine(video);
        return 0;
    }

    private static int StandFootCommand(Options o)
    {
        StandDemo.Stage = null; // 普通のリング（--stage は使わない）
        StandDemo.StartAtCenter = (o.Get("start") ?? "corners") switch { "center" => true, "corners" => false, _ => throw new ArgumentException("--start は corners か center にしてください。") };
        var video = Path.GetFullPath(o.Get("out") ?? "videos/standfoot.mp4");
        Directory.CreateDirectory(Path.GetDirectoryName(video)!);
        var red = Check(o.Get("red") ?? "champion");
        var blue = Check(o.Get("blue") ?? "swarmer");
        // --set Name=値,...: 層（LocomotionTuning）の値を上書きする（比べる設定の動画用。既定は SupportPairFight のまま）。
        var setList = o.List("set", []);
        var tuning = setList.Count == 0 ? null : MiniRing.FighterTuning.SupportPairFight with { Locomotion = StandBench.Override(MiniRing.FighterTuning.SupportPairFight.Locomotion!, setList) };
        var scenes = StandDemo.FootFightScenes(red, blue, o.Int("seed", 1, min: 0), o.Float("seconds", 30f, min: 1f), tuning);
        new SparVideo(1280, 720, o.Int("fps", 30, min: 10)).MakeCustom("対の道の試合（足を使う。普通のリング）",
            step => StandDemo.Run(scenes, step), StandDemo.Camera, video, Console.Out);
        Console.WriteLine(video);
        return 0;
    }

    private static int StandToneCommand(Options o)
    {
        StandDemo.Stage = BalanceStage.Layout(o);
        var video = Path.GetFullPath(o.Get("out") ?? "videos/standtone.mp4");
        Directory.CreateDirectory(Path.GetDirectoryName(video)!);
        var scenes = StandDemo.ToneScenes();
        new SparVideo(1280, 720, o.Int("fps", 30, min: 10)).MakeCustom("張りを下げる（対の道は膝が折れて沈む。関節の道は張りを無視する）",
            step => StandDemo.Run(scenes, step), StandDemo.Camera, video, Console.Out);
        Console.WriteLine(video);
        return 0;
    }

    private static int StandFootworkCommand(Options o)
    {
        StandDemo.Stage = BalanceStage.Layout(o);
        var video = Path.GetFullPath(o.Get("out") ?? "videos/standfootwork.mp4");
        Directory.CreateDirectory(Path.GetDirectoryName(video)!);
        var scenes = StandDemo.FootworkScenes();
        new SparVideo(1280, 720, o.Int("fps", 30, min: 10)).MakeCustom("ボクシングのフットワーク（前進・後退・横）",
            step => StandDemo.Run(scenes, step), StandDemo.Camera, video, Console.Out);
        Console.WriteLine(video);
        return 0;
    }
}
