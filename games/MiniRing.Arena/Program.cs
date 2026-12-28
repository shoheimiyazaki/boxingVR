using System.Globalization;
using MiniRing.Arena;

// ボット同士の対戦場。使い方（コマンドと引数）は Usage.txt にある: `miniring-arena help [コマンド]`。
// コマンドを足したら、下の switch と Usage.txt の両方に足す（ArenaUsageTests が確かめる）。
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
var argv = args.Length == 0 ? ["league"] : args;
PhysicsOverrides.FromEnvironment();

// 2026-11-29（段 B-2）: --gpu-contact はどのコマンドにも付けられる（武器の組の列を GPU で解く: GpuContact）。
using var gpuContact = GpuContact.Take(ref argv);
argv = argv.Length == 0 ? ["league"] : argv;
var command = argv[0];
try
{
    return command switch
    {
        "help" or "--help" or "-h" => Help(argv.Length > 1 ? argv[1] : null),
        "league" => League(Options.Parse(argv[1..], "bots", "bouts", "seconds", "seed", "out", "hz", "passes", "sample", "referee")),
        "handlelab" => HandleLabCommand(Options.Parse(argv[1..], "overlay", "pairs", "fist", "bouts", "seconds", "seed", "referee", "parallel", "out", "style-katana", "style-longsword", "style-club", "style-staff", "style-swordshield", "style-bat", "title")),
        "swordpractice" => SwordPracticeCommand(Options.Parse(argv[1..], "who", "forms", "gens", "lambda", "sigma", "seed", "seeds", "victims", "held-seeds", "held-victims", "parallel", "baseline", "write", "out", "video", "tunes", "victim", "slow")),
        "handlespar" => HandleSparCommand(Options.Parse(argv[1..], "trainee", "opponents", "held-out", "gens", "lambda", "bouts", "seconds", "seed", "referee", "parallel", "start", "best", "out")),
        "maaiwait" => MaiWait(argv),
        "closelab" => MiniRing.Arena.CloseLab.Run(Options.Parse(argv[1..], "chars", "bouts", "seconds", "seed", "close", "out", "series")),
        "lungelab" => MiniRing.Arena.LungeLab.Run(Options.Parse(argv[1..], "weapon", "forms", "seed", "out", "landing", "reach", "video", "slow", "sweep", "threads", "pushed")),
        "maailab" => MaaiLabCommand(Options.Parse(argv[1..], "chars", "focus", "bouts", "seconds", "seed", "referee", "parallel", "out", "json", "csv", "ranges")),
        "hall" => MiniRing.Arena.Hall.HallCommand.Run(argv[1..]),
        "luauprobe" => MiniRing.Arena.LuauProbe.Run(Options.Parse(argv[1..], "red", "blue", "seeds", "seconds", "script", "red-only")),
        "educonfirm" => EduConfirm.Run(Options.Parse(argv[1..], "a", "b", "opponents", "seeds", "seconds", "parallel", "label-a", "label-b", "question", "out", "log")),
        "selfburn" => SelfBurnLab.Run(Options.Parse(argv[1..], "chars", "opponents", "seeds", "seconds", "parallel", "out")),
        "forecastaudit" => ForecastAudit.Run(Options.Parse(argv[1..], ForecastAudit.OptionNames)),
        "rosterleague" => RosterLeagueCommand(Options.Parse(argv[1..], "chars", "bouts", "seconds", "seed", "referee", "out", "parallel", "set", "ab", "layered", "plain", "wear", "matrix", "gameplan", "overlay", "who", "techs")),
        "staminalab" => StaminaLabCommand(Options.Parse(argv[1..], "variants", "bots", "bouts", "seconds", "seed", "tv", "out")),
        "learnlab" => LearnLabCommand(Options.Parse(argv[1..], "first", "second", "seeds", "seconds", "seed", "prior", "scale", "combos", "defender", "out")),
        "rangelab" => RangeLabCommand(Options.Parse(argv[1..], "variants", "bots", "bouts", "seconds", "seed", "weapons", "out")),
        "tune" => Tune(Options.Parse(argv[1..], "base", "gens", "pop", "bouts", "seconds", "gauntlet", "seed", "log", "out", "focus")),
        "drill" => Drill(Options.Parse(argv[1..], "book", "bouts", "seconds", "seed", "out")),
        "drilltune" => DrillTune(Options.Parse(argv[1..], "defense", "book", "gens", "pop", "bouts", "seconds", "seed", "log", "out", "ranges", "counters", "combos")),
        "finishlab" => FinishLabCommand(Options.Parse(argv[1..], "attackers", "victims", "levels", "bouts", "seconds", "set", "log", "aim", "victim-set")),
        "combolab" => ComboLabCommand(Options.Parse(argv[1..], "combos", "style", "variants", "telegraph", "range", "bouts", "seconds", "seed", "log", "out")),
        "rhythmhits" => RhythmLabCommand(Options.Parse(argv[1..], "style", "variants", "opponents", "bouts", "seconds", "seed", "parallel", "out")),
        "grablab" => MiniRing.Arena.GrabLab.Command(Options.Parse(argv[1..], "scene", "seed", "ratios", "props", "video", "width", "height", "fps", "distances", "seeds", "launch", "permetre", "aimlift", "aimyaw", "tipturn", "overhead", "liftforward", "liftabove", "practice", "rounds", "confirm")),
        "onecut" => MiniRing.Arena.OneCutLab.Command(Options.Parse(argv[1..], MiniRing.Arena.OneCutLab.OptionNames)),
        "tameshigiri" => MiniRing.Arena.TameshigiriLab.Command(Options.Parse(argv[1..], MiniRing.Arena.TameshigiriLab.OptionNames)),
        "gunlab" => MiniRing.Arena.GunLab.Run(argv[1..]),
        "trainlab" => TrainLabCommand(Options.Parse(argv[1..], "char", "style", "drill", "sets", "seconds", "seed", "evals", "heldout", "out", "json", "video", "clip", "width", "height", "fps", "probe")),
        "attacklab" => AttackLabCommand(Options.Parse(argv[1..], "combos", "telegraphs", "ranges", "bouts", "seconds", "seed", "log", "legacytrunk", "tune")),
        "fistmatch" => FistMatchCommand(Options.Parse(argv[1..], "pairs", "seeds", "seconds", "referee", "parallel", "out", "compare", "labels", "log", "confirm")),
        "bleedvideo" => BleedVideo.Run(Options.Parse(argv[1..], "wound", "seconds", "speed", "width", "height", "out", "fps", "dist", "camera", "from", "dry", "style", "jet", "pulse", "splash")),
        "hipcompare" => HipCompare.Run(argv.Length > 1 ? argv[1] : "build", argv.Length > 2 ? argv[2] : "media_tmp/hipcompare", argv.Length > 3 ? argv[3] : "1.05"),
        "punchlab" => PunchLabCommand(Options.Parse(argv[1..], "study", "depths", "aim", "paths", "defenders", "ranges", "reach", "far", "seeds", "telegraph", "nocap", "log", "video", "slow", "width", "height", "fps")),
        "karatelab" => KarateLabCommand(Options.Parse(argv[1..], "only", "bouts", "seconds", "seed", "log", "cues", "video", "handsheet")),
        "groundtime" => GroundTimeCommand(Options.Parse(argv[1..], "chars", "seeds", "rounds", "shard", "out", "compare", "labels", "log", "confirm", "drill", "victims", "seconds", "org", "set", "finish", "finish-practice", "practice", "hold-victims", "hold-seeds", "gens", "lambda", "seed", "video", "parallel", "teach", "recheck")),
        "groundlab" => GroundLabCommand(Options.Parse(argv[1..], "char", "victim", "one-hand", "fight", "side", "style", "moves", "bouts", "seconds", "seed", "log", "video", "practice", "candidates", "sigma", "validate")),
        "kickbalance" => KickBalanceCommand(Options.Parse(argv[1..], "style", "kicks", "teachings", "bouts", "seconds", "seed", "confirm", "log", "video")),
        "stick" => StickCommand(Options.Parse(StickSwingLab.WithYes(argv[1..]), "style", "kicks", "teachings", "png", "design", "candidates", "seed", "log", "approach", "ground", "moves", "path", "out", "forms", "detail", "swing", "planes", "samples", "weights", "video", "polish", "iterations", "character", "limits", "bvh", "bvh-scale")),
        "clawlab" => ClawLabCommand(Options.Parse(argv[1..], "natural", "cards")),
        "galva-motion" => GalvaAnimation.Command(Options.Parse(argv[1..], "only", "out", "fps", "bones", "render")),
        "beastlab" => BeastLab.Command(Options.Parse(argv[1..], "beast", "victims", "n", "seed", "seconds", "parallel", "cand", "only", "records", "out")),
        "huntlab" => HuntLab.Command(Options.Parse(argv[1..], "hunter", "victims", "victim", "seeds", "seed", "seconds", "set", "parallel", "log", "tune", "knobs", "gens", "lambda", "sigma", "confirm", "video", "trace", "goal", "contacts", "track", "camera", "strokes")),
        "kicklab" => KickLabCommand(Options.Parse(argv[1..], "body", "kick", "distances", "seeds", "confirm-seeds", "shin", "overshoot", "side", "log", "out")),
        "kickvideo" => KickVideoCommand(Options.Parse(argv[1..], "body", "kick", "distances", "side", "slow", "width", "height", "fps", "out")),
        "kickmocap" => KickMocapCommand(Options.Parse(argv[1..], "dir", "export", "log", "video", "doll", "durations", "distances", "export-mid", "body")),
        "kickshin" => KickShinCommand(Options.Parse(argv[1..], "body", "kick", "standoff", "seconds", "diag", "log", "heights", "practice", "gens", "lambda", "parallel", "json", "seed", "video", "victim", "dir", "compare")),
        "kneelab" => KneeLabCommand(Options.Parse(argv[1..], "stage", "bodies", "body", "distances", "distance", "confirm", "azimuths", "elevations", "twists", "sides", "log", "impact-az", "impact-el", "impact-twist", "foot", "gens", "lambda", "video")),
        "practicelab" => PracticeLabCommand(Options.Parse(argv[1..], "only", "candidates", "bouts", "seconds", "seed", "validate", "sigma", "log")),
        "seoilab" => SeoiLabCommand(Options.Parse(argv[1..], "candidates", "bouts", "seconds", "seed", "validate", "log", "compare", "reference", "victims")),
        "swaylab" => SwayLabCommand(Options.Parse(argv[1..], "hz", "ki", "cycles", "push", "bouts", "seconds", "seed", "log")),
        "balancelab" => BalanceLabCommand(Options.Parse(argv[1..], "only", "seed", "log")),
        "throwlab" => ThrowLabCommand(Options.Parse(argv[1..], "only", "victims", "bouts", "seconds", "seed", "log", "trace", "video", "speed", "width", "height")),
        "counterlab" => CounterLabCommand(Options.Parse(argv[1..], "book", "style", "candidates", "defense", "bouts", "seconds", "seed", "ranges", "log", "out", "combos")),
        "basics" => Basics(Options.Parse(argv[1..], "punch", "slot", "style", "guards", "widths", "reaches", "guard", "cue", "cues", "move", "telegraph", "predict", "gens", "pop", "bouts", "seconds", "seed", "ranges", "log", "out")),
        "formlab" => FormLabCommand(Options.Parse(argv[1..], "punch", "slot", "style", "move", "set", "cue", "bouts", "seconds", "seed", "log")),
        "aimlab" => AimLabCommand(Options.Parse(argv[1..], "library", "library-out", "tuning-out", "out", "quick", "maxshift", "forms", "only")),
        "cmatune" => CmaTuneCommand(Options.Parse(argv[1..], "target", "defenses", "gens", "lambda", "sigma", "samples", "seconds", "seed", "resume", "out", "json", "confirm-n", "match-n", "match-seconds", "parallel")),
        "defconfirm" => DefConfirm.Run(Options.Parse(argv[1..], "defense", "book", "seed", "seconds", "confirm-n", "export-champion")),
        "noiselab" => NoiseLabCommand(Options.Parse(argv[1..], "only", "match-n", "drill-n", "match-seconds", "drill-seconds", "match-ref", "drill-ref", "seed", "parallel", "out")),
        "guardspar" => GuardSparCommand(Options.Parse(argv[1..], "trainee", "opponents", "gens", "lambda", "bouts", "seconds", "seed", "start", "best", "out")),
        "awaylab" => AwayLabCommand(Options.Parse(argv[1..], "trainee", "opponents", "gens", "lambda", "bouts", "seconds", "seed", "start", "best", "out")),
        "breakdemo" => BreakDemoCommand(Options.Parse(argv[1..], "out", "seconds", "only", "fps")),
        "standdemo" => StandDemoCommand(Options.Parse(argv[1..], "out", "fps", BalanceStage.OptionName)),
        "standbout" => StandBoutCommand(Options.Parse(argv[1..], "out", "fps", BalanceStage.OptionName)),
        "standgait" => StandGaitCommand(Options.Parse(argv[1..], "out", "fps", BalanceStage.OptionName)),
        "standfootwork" => StandFootworkCommand(Options.Parse(argv[1..], "out", "fps", BalanceStage.OptionName)),
        "standpair" => StandPairCommand(Options.Parse(argv[1..], "out", "fps", BalanceStage.OptionName)),
        "standmilestone" => StandMilestoneCommand(Options.Parse(argv[1..], "out", "fps", "only", BalanceStage.OptionName)),
        "standfight" => StandFightCommand(Options.Parse(argv[1..], "out", "fps", BalanceStage.OptionName)),
        "standtone" => StandToneCommand(Options.Parse(argv[1..], "out", "fps", BalanceStage.OptionName)),
        "standcompare" => StandCompareCommand(Options.Parse(argv[1..], "out", "fps", "only", BalanceStage.OptionName)),
        "standbench" => StandBench.Command(Options.Parse(argv[1..], StandBench.OptionNames)),
        "standfoot" => StandFootCommand(Options.Parse(argv[1..], "out", "fps", "red", "blue", "seed", "seconds", "set", "start")),
        "boutstat" => BoutStat.Command(Options.Parse(argv[1..], BoutStat.OptionNames)),
        "standhexa" => StandHexaCommand(Options.Parse(argv[1..], "out", "fps", BalanceStage.OptionName)),
        "standstack" => StandStackCommand(Options.Parse(argv[1..], "out", "fps", "only", BalanceStage.OptionName)),
        "guardlab" => GuardLabCommand(Options.Parse(argv[1..], "seeds", "seed", "parallel", "seconds", "out", "only", "variants", "video", "try", "defender", "forms", "techniques", "compare", "ledger")),
        "selfcuts" => SelfCutCommand(Options.Parse(argv[1..], "pairs", "seeds", "seconds", "out", "hitaway", "passes", "clearance", "margin", "tilt", "pacing", "slack", "angle")),
        "selfpath" => SelfPathCommand(Options.Parse(argv[1..], "margin", "from", "tilt", "out", "forms", "weapons")),
        "splitlab" => MiniRing.Arena.SplitLab.Command(Options.Parse(argv[1..], "at", "dir", "offset", "speed", "seconds", "seed", "video", "slow", "lead", "scan", "seeds", "saw", "depth", "after")),
        "jointlab" => JointLabCommand(Options.Parse(argv[1..], "joints", "offsets", "speeds", "bend", "parallel", "out", "video", "joint", "dir", "offset", "speed", "axis", "bridges", "slow", "dims")),
        "necklab" => NeckLabCommand(Options.Parse(argv[1..], "mode", "heights", "offsets", "arms", "speeds", "speed", "dir", "bridges", "tilt", "out", "video", "height", "side", "offset", "slow")),
        "tunnel" => TunnelCommand(Options.Parse(argv[1..], "pairs", "bouts", "seconds", "out", "passes", "hz", "sample", "chars", "seeds")),
        "bladecut" => BladeCutCommand(Options.Parse(argv[1..], "mode", "weapon", "target", "speed", "speeds", "targets", "weapons", "drive", "mass", "fromtip", "imposed", "tilt", "masses", "drives", "tilts", "slides", "behinds", "parallel", "out", "csv", "slow", "pairs", "seeds", "seconds", "everys", "repeats", "series", "behind", "thrust", "view")),
        "bladeprobe" => BladeProbeCommand(Options.Parse(argv[1..], "pairs", "bouts", "seconds", "out")),
        "versus" => VersusCommand(Options.Parse(argv[1..], "bouts", "seconds", "seed", "out", "defense", "video", "red", "blue", "hitaway", "clearance", "passes", "hz", "sample", "margin", "tilt", "pacing", "slack", "angle")),
        "excitement" => ExcitementLab.SingleCommand(Options.Parse(argv[1..], "red", "blue", "seconds", "seeds", "seed", "out", "curve", "tune", "style")),
        "weaponexcitement" => MiniRing.Arena.WeaponExcitementLab.Command(Options.Parse(argv[1..], "chars", "bouts", "seconds", "seed", "parallel", "out", "events", "only", "overlay", "dist", "deathonly", "trace-stance", "trace-every", "switch", "video", "ledger", "ledger-every", "blind", "geom", "geom-every", "oracle", "passive")),
        "excitementfit" => ExcitementLab.FitCommand(Options.Parse(argv[1..], "pairs", "seconds", "seeds", "seed", "out")),
        "excitementleague" => ExcitementLab.LeagueCommand(Options.Parse(argv[1..], "pairs", "seconds", "seeds", "seed", "out", "label", "tune", "style")),
        "excitementpanel" => DramaPanel.Capture(Options.Parse(argv[1..], "out", "pairs", "seconds", "seed", "seeds", "parallel")),
        "excitementcompare" => DramaPanel.CompareCommand(Options.Parse(argv[1..], "before", "after", "out")),
        "swordlib" => SwordLibCommand(Options.Parse(argv[1..], "out", "best", "bouts", "seconds", "seed", "fight", "video", "red", "blue")),
        "imitate" => ImitateCommand(Options.Parse(argv[1..], "out", "rate", "slow", "width", "height", "fps", "only", "measure", "wrist", "wrist-hz", "self", "lead", "weapon", "vrmotion", "wear")),
        "vrmotion-synth" => VrMotionSynthCommand(Options.Parse(argv[1..], "out")),
        "vrforms" => VrFormsCommand(Options.Parse(argv[1..], "dir", "rank", "seed", "bouts", "seconds", "out", "video", "width", "height", "fps", "slow", "only", "confirm", "char", "forms", "vs", "referee")),
        "mocap" => MocapCommand(Options.Parse(argv[1..], "bvh", "out", "from", "to", "speed", "width", "height", "fps", "strikes")),
        "sparlab" => SparLabCommand(Options.Parse(argv[1..], "gens", "lambda", "bouts", "seconds", "seed", "start", "best", "out", "final-bouts", "final-seconds", "video", "width", "height", "fps")),
        "swordlab" => SwordLabCommand(Options.Parse(argv[1..], "gens", "lambda", "seed", "bouts", "seconds", "out", "best", "fight", "video", "width", "height", "fps", "slow", "techniques")),
        "swinglab" => SwingLabCommand(Options.Parse(argv[1..], "gens", "lambda", "seed", "bouts", "seconds", "out", "best", "fight", "video", "width", "height", "fps", "slow", "families")),
        "weaponlab" => WeaponLabCommand(Options.Parse(argv[1..], "out", "table", "width", "height", "fps", "slow", "video")),
        "intentvideo" => IntentVideo(Options.Parse(argv[1..], "script", "blue", "seed", "seconds", "width", "height", "out", "camera-scale", VenueOption.OptionName)),
        "royale" => RoyaleCommand.Run(Options.Parse(argv[1..], "fighters", "count", "seed", "seconds", "rounds", "break", "out", "width", "height", "fps", "replay", "verify", "trace", "teams", "team-names", "events", "attire", "cloth")),
        "simplify" => SimplifyCommand.Run(Options.Parse(argv[1..], "variants", "scenes", "seeds", "seconds", "parallel", "out")),
        "ladder" => LadderCommand(Options.Parse(argv[1..], "mode", "weapon", "ramp", "speed", "rungs", "repeats", "series", "align", "selffactor", "otherfactor", "out")),
        "venuebout" => VenueBout.Run(Options.Parse(argv[1..], "red", "blue", "bouts", "seconds", "seed", "blind", "verbose", "frames", "out", VenueOption.OptionName)),
        "stageshot" => StageShot.Run(Options.Parse(argv[1..], StageShot.OptionNames)),
        "falllab" => FallLab.Run(Options.Parse(argv[1..], "heights", "materials", "seeds", "after", "out", "verbose")),
        "statedump" => MiniRing.Arena.MotionTools.StateDumpCommand.Run(Options.Parse(argv[1..], MiniRing.Arena.MotionTools.StateDumpCommand.OptionNames)),
        "pestvideo" => PestVideo.Run(Options.Parse(argv[1..], PestVideo.OptionNames)),
        "perf" => PerfCommand.Run(Options.Parse(argv[1..], "scene", "set", "seconds", "seeds", "render", "check", "jit", "alloc", "reference", "frames-csv", "self", "warm", "trace", "venue", "crowd", "budget", "out")),
        "wristcard" => MiniRing.Arena.MotionTools.WristCard.Run(Options.Parse(argv[1..], MiniRing.Arena.MotionTools.WristCard.OptionNames)),
        "elbowcard" => MiniRing.Arena.MotionTools.ElbowCard.Run(Options.Parse(argv[1..], MiniRing.Arena.MotionTools.ElbowCard.OptionNames)),
        "holdpose" => HoldPose.Run(Options.Parse(argv[1..], "pose", "from-guard", "weapon", "seconds", "seed", "out", "width", "height")),
        "stancelab" => StanceLab.Run(Options.Parse(argv[1..], "seeds", "seed", "seconds", "parallel", "only", "out", "video", "stance", "delay", "downswing", "through", "spring", "lunge", "volley", "target", "standoff", "vvideo", "form", "events", "fresh", "ledger"), SwordLibraryLab.Load("docs/arena/sword_library.json")),
        "motioncard" => MiniRing.Arena.MotionTools.MotionCommand.Run(Options.Parse(argv[1..], MiniRing.Arena.MotionTools.MotionCommand.OptionNames), audit: false),
        "motionaudit" => MiniRing.Arena.MotionTools.MotionCommand.Run(Options.Parse(argv[1..], MiniRing.Arena.MotionTools.MotionCommand.OptionNames), audit: true),
        "hitlog" => MiniRing.Arena.MotionTools.HitLogCommand.Run(Options.Parse(argv[1..], MiniRing.Arena.MotionTools.HitLogCommand.OptionNames)),
        "griproll" => MiniRing.Arena.MotionTools.GripRollCommand.Run(Options.Parse(argv[1..], MiniRing.Arena.MotionTools.GripRollCommand.OptionNames)),
        "footlag" => MiniRing.Arena.MotionTools.FootLagCommand.Run(Options.Parse(argv[1..], MiniRing.Arena.MotionTools.FootLagCommand.OptionNames)),
        "balance" => MiniRing.Arena.MotionTools.BalanceCommand.Run(Options.Parse(argv[1..], MiniRing.Arena.MotionTools.BalanceCommand.OptionNames)),
        "motionhuman" => MiniRing.Arena.MotionTools.MotionHuman.Run(Options.Parse(argv[1..], "dir", "out", "export", "trace")),
        "recordbout" => RecordBoutCommand(Options.Parse(argv[1..], "red", "blue", "seconds", "seed", "tv", "out", VenueOption.OptionName)),
        "bottrace" => MiniRing.Arena.MotionTools.BotTraceCommand.Run(Options.Parse(argv[1..], MiniRing.Arena.MotionTools.BotTraceCommand.OptionNames)),
        "version" => Print(MiniRing.PhysicsVersions.Label),
        "tvdraft" => TvDraftCommand(Options.Parse(argv[1..], "events", "out", "org", "division")),
        "tvmerge" => TvMergeCommand(Options.Parse(argv[1..], "draft", "extras", "out")),
        "tvlint" => TvLintCommand(Options.Parse(argv[1..], "script", "events", "manifest", "org", "division")),
        "tvdigest" => TvDigestCommand(Options.Parse(argv[1..], "events", "out", "org", "division")),
        "commentarycorpus" => MiniRing.Arena.CommentaryCorpus.Run(Options.Parse(argv[1..], "dir", "vision", "out", "teacher")),
        "weighin" => WeighInCommand(Options.Parse(argv[1..], "org")),
        "rankings" => RankingsCommand(Options.Parse(argv[1..], "org", "division", "seeds", "rounds", "break", "crown", "out", "report")),
        "title" => TitleCommand(Options.Parse(argv[1..], "org", "winner", "loser", "out")),
        "circuit" => MiniRing.Arena.Circuit.CircuitCommand.Run(argv[1..]),
        "weapons" => WeaponCatalogCommand.Run(argv[1..]),
        "rankleague" => MiniRing.Arena.Ranking.RankingCommand.Run(argv[1..]),
        "orgduel" => MiniRing.Arena.OrgDuel.Run(argv[1..]),
        "fighter" => MiniRing.Arena.FighterPackageCommand.Run(argv[1..]),
        "tvscout" => TvScoutCommand(Options.Parse(argv[1..], "red", "blue", "red-wear", "blue-wear", "red-weapon", "blue-weapon", "rounds", "seeds", "speed", "fps", "red-char", "blue-char", "referee", "break", "org", "division", "hitlog")),
        "emotelab" => EmoteLab.Run(Options.Parse(argv[1..], EmoteLab.OptionNames)),
        "feature" => FeatureCommand.Run(Options.Parse(argv[1..], FeatureCommand.OptionNames)),
        "crowdsound" => CrowdSoundCommand.Run(Options.Parse(argv[1..], CrowdSoundCommand.OptionNames)),
        "video" => Video(Options.Parse(argv[1..], "attire", "cloth", "division", "red", "blue", "seed", "seconds", "width", "height", "fps", "out", "break-sound", "hit-sound", "facecam", "until-ko", "speed", "tv", "blind-red", "blind-blue", "daze-red", "daze-blue", "red-wear", "blue-wear", "drill", "defense", "move", "guard", "cue", "range", "telegraph", "predict", "width-guard", "reach-guard", "style", "attacker-style", "counters", "red-weapon", "blue-weapon", "rounds", "event", "bout", "red-char", "blue-char", "overlay", "referee", "break", "set", "render", "live", "voices", "encoder", "bitrate", "wait", "delay", "program", "org", "belt", "camera-scale", "camera-focus", "ring", "lang", "standings", "rules", "vitals", "vitals-every", "look", "settle", "tune", BalanceStage.OptionName, VenueOption.OptionName)),
        "visionlab" => VisionLabCommand(Options.Parse(argv[1..], "only", "bouts", "seconds", "seed", "log")),
        "faces" => Faces(Options.Parse(argv[1..], "out", "names", "columns", "roster", "parts", "seeds")),
        "portraits" => Portraits(Options.Parse(argv[1..], "out", "scale")),
        "maker" => Maker(Options.Parse(argv[1..], "port", "save-dir", "open")),
        "voxexport" => VoxExport(Options.Parse(argv[1..], "out", "from")),
        "voxcheck" => VoxCheck(Options.Parse(argv[1..], "in", "install")),
        "weaponexport" => WeaponExport(Options.Parse(argv[1..], "out", "from")),
        "shaders" => ShaderCommand.Run(Options.Parse(argv[1..], "out")),
        "weaponcheck" => WeaponCheck(Options.Parse(argv[1..], "in", "install")),
        _ => Usage($"知らないコマンド: {command}"),
    };
}
catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException or FormatException or OverflowException)
{
    Console.Error.WriteLine($"error: {e.Message}");
    return 2;
}

static int Usage(string message)
{
    Console.Error.WriteLine(message);
    Console.Error.WriteLine("commands: " + string.Join(' ', UsageText.Commands()));
    Console.Error.WriteLine("usage of one command: miniring-arena help <command>");
    return 2;
}

static int Help(string? command)
{
    if (command is null)
    {
        Console.WriteLine(UsageText.All);
        return 0;
    }

    var entry = UsageText.Of(command);
    if (entry is null)
    {
        return Usage($"知らないコマンド: {command}");
    }

    Console.WriteLine(entry);
    return 0;
}
