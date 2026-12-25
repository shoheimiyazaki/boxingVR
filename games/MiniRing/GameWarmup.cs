using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using Aigis.Foundation.Voxels;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Venues;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>
/// 初回の JIT の山を、ロードの間へ移す暖機（docs/PERFORMANCE.md §12.6）。段階 JIT は、初めて通るコードを最適化前のまま走らせるので、試合の最初の斬り合い・
/// 武器どうしの打ち合い・ボットの目（Perception）などで 1 フレーム 10〜30 ms の山が出る。ホストの起動のとき、背景のスレッドで別の <see cref="BoxingGame"/>
/// （刀の試合・素手の試合・会場ごとの試合）を数秒回しておけば、本番の試合が始まる前にそれらのコードが最適化される。
/// <para>本番の試合とは別のインスタンスなので、試合の結果（決定性）には響かない。使うのは試合を作るのと同じ静的な置き場（部屋・モデルの置き場など）だけで、
/// ボクセルの試合は Arena が並列に回す（スレッドごとの状態）作りになっている。</para>
/// </summary>
public static class GameWarmup
{
    /// <summary>刀の試合を回すフレーム数（60 Hz で 16 秒ぶん。種 1 は 1.8 秒の最初の斬り・12 秒ごろの打ち合い、種 2 は 5 秒ごろのダウンまで通る）。</summary>
    private const int KatanaFrames = 960;

    /// <summary>暖機に使う刀の試合の種（本番の試合の種とは関係ない。別のインスタンス）。</summary>
    private static readonly int[] KatanaSeeds = [1, 2];

    /// <summary>素手の試合を回すフレーム数（60 Hz で 10 秒ぶん）。</summary>
    private const int FistFrames = 600;

    /// <summary>
    /// 会場ごとの素手の試合を回すフレーム数（60 Hz で 5 秒ぶん）。会場の物どうしの当たり・動く床と壁・店の人の足は、部屋の試合では通らない道で、
    /// 暖めないと最初の数秒と最初に倒れた所で 1 フレーム 20〜45 ms になった（docs/PERFORMANCE.md §16）。
    /// </summary>
    private const int VenueFrames = 300;

    /// <summary>会場の試合の種（本番の試合の種とは関係ない）。</summary>
    private const int VenueSeed = 50;

    /// <summary>
    /// 暖機の試合を並べて回すスレッドの上限。試合はどれも別のインスタンスで互いを待たないので、並べたぶんだけ早く終わる
    /// （暖機が終わる前に本番が始まると効かない）。優先度は低いので、メニューの描画を待たせない。
    /// </summary>
    private const int MaxWorkers = 4;

    /// <summary>名簿の武器の選手の試合を回すフレーム数（60 Hz で 16 秒ぶん）と、種（本番・測定の試合の種とは関係ない）。</summary>
    internal const int ArmedFrames = 960;

    private const int ArmedSeed = 200;

    /// <summary>武器の選手の試合に混ぜる素手の選手の数（武器を拳の選手が守る・打つ道も通す）。</summary>
    private const int BareHandedSeats = 2;

    /// <summary>拳銃の試合を回すフレーム数（60 Hz で 5 秒ぶん。狙う・撃つ・込め直すまで）。</summary>
    internal const int GunFrames = 300;

    private const float Dt = 1f / 60f;

    private static int _started;

    /// <summary>暖機が終わったか（<see cref="Start"/> の後）。</summary>
    public static bool Done => _done;

    private static volatile bool _done;

    /// <summary>背景のスレッドで暖機を始める（2 回目以降は何もしない）。環境変数 <c>MINIRING_NO_WARMUP=1</c> なら始めない。</summary>
    public static void Start()
    {
        if (Environment.GetEnvironmentVariable("MINIRING_NO_WARMUP") == "1" || Interlocked.Exchange(ref _started, 1) != 0)
        {
            return;
        }

        // 呼んだ側の非同期の流れ（AsyncLocal の既定: GPU の当たりの装置・当たりの刻み・標本の倍率）を引き継がない。引き継ぐと、
        // `--gpu-contact` のとき暖機の試合が本番と同じ GPU の装置を別のスレッドから使い、本番の当たりが暖機の後ろで待たされる。
        // 暖機は既定の CPU の試合でよい（JIT とキャッシュの道を温めるだけ）。
        StartWorker(Run);
    }

    private static Thread StartWorker(ThreadStart work)
    {
        var thread = new Thread(work) { IsBackground = true, Name = "miniring-warmup", Priority = ThreadPriority.BelowNormal };
        using (ExecutionContext.SuppressFlow())
        {
            thread.Start();
        }

        return thread;
    }

    /// <summary>
    /// ゲームと物理エンジンの全部のメソッドを、実行せずに先に JIT する（<see cref="RuntimeHelpers.PrepareMethod(RuntimeMethodHandle)"/>）。
    /// 試合を回す暖機は、その試合が通ったコードしか温めない。骨が折れる・刃が折れる・体が分かれる・破片が散るなど、試合の途中で初めて通る道は
    /// 1 フレーム 10〜15 ms の山になる（docs/PERFORMANCE.md §12.15）。総称の型・メソッドは型が決まらないので対象にしない（呼ぶときに作られる）。
    /// </summary>
    /// <returns>先に JIT したメソッドの数。</returns>
    public static int PrepareMethods()
    {
        var count = 0;
        var seen = new HashSet<string>();
        var queue = new Queue<Assembly>([typeof(BoxingGame).Assembly]);
        while (queue.Count > 0)
        {
            var assembly = queue.Dequeue();
            if (!seen.Add(assembly.GetName().Name ?? string.Empty))
            {
                continue;
            }

            foreach (var reference in assembly.GetReferencedAssemblies())
            {
                if (reference.Name is { } name && name.StartsWith("Aigis", StringComparison.Ordinal))
                {
                    try
                    {
                        queue.Enqueue(Assembly.Load(reference));
                    }
                    catch (Exception exception) when (exception is IOException or BadImageFormatException)
                    {
                        // 読み込めない参照は飛ばす（先に温めないだけ）。
                    }
                }
            }

            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                types = [.. exception.Types.OfType<Type>()];
            }

            foreach (var type in types)
            {
                if (type.ContainsGenericParameters)
                {
                    continue;
                }

                const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                MethodBase[] methods;
                try
                {
                    methods = [.. type.GetConstructors(all), .. type.GetMethods(all)];
                }
                catch (Exception exception) when (exception is TypeLoadException or IOException or MemberAccessException or BadImageFormatException)
                {
                    continue; // 型の中身を読めない型は飛ばす
                }

                foreach (var method in methods)
                {
                    if (method.IsAbstract || method.ContainsGenericParameters || (method.MethodImplementationFlags & MethodImplAttributes.InternalCall) != 0)
                    {
                        continue;
                    }

                    try
                    {
                        RuntimeHelpers.PrepareMethod(method.MethodHandle);
                        count++;
                    }
                    catch (Exception exception) when (exception is ArgumentException or NotSupportedException or TypeLoadException or InvalidProgramException or IOException or BadImageFormatException or MemberAccessException or System.Security.VerificationException)
                    {
                        // JIT できない（総称の入れ子・読み込めない型など）メソッドは飛ばす。先に温めないだけで、呼ぶときに普通に JIT される。
                    }
                }
            }
        }

        return count;
    }

    /// <summary>暖機を今のスレッドで回す（テスト・計測用。<see cref="Start"/> の本体）。</summary>
    public static void Run()
    {
        try
        {
            try
            {
                PrepareMethods();
            }
            catch (Exception exception)
            {
                // 先に JIT できなくても、試合の暖機は続ける（温まりが減るだけ）。黙って捨てず、標準エラーに残す。
                Console.Error.WriteLine($"miniring warm-up: pre-JIT stopped: {exception}");
            }

            // 骨を断つ場面を先に（軽く、本番の最初の骨の断ちの 15 ms を消すので、暖機が終わる前に試合が始まっても間に合いやすいように）。
            // 刀の試合は種を替えて 2 回（斬る・打ち合う・倒れる・ラウンドの切り替えなど、種ごとに通る道が違う）、素手の試合は部屋で 1 回と、会場ごとに短く 1 回。
            var scenes = new ConcurrentQueue<Action>(
            [
                BreakBones,
                () => PlayAndDispose(ArmedRosterMatch(), ArmedFrames),
                () => PlayAndDispose(GunMatch(), GunFrames),
                .. KatanaSeeds.Select(seed => (Action)(() => PlayKatana(seed))),
                () => PlayFist(100, null, FistFrames),
                .. VenueCatalog.Ids.Select(id => (Action)(() => PlayFist(VenueSeed, VenueCatalog.Get(id), VenueFrames))),
            ]);
            var workers = Enumerable.Range(0, Math.Clamp(Environment.ProcessorCount / 4, 1, MaxWorkers)).Select(_ => StartWorker(() => PlayAll(scenes))).ToList();
            workers.ForEach(worker => worker.Join());
        }
        catch (Exception exception)
        {
            // 暖機の失敗は本番の試合に響かない（暖機が無いだけ）。黙って捨てず、標準エラーに残す。
            Console.Error.WriteLine($"miniring warm-up stopped: {exception}");
        }
        finally
        {
            _done = true;
        }
    }

    /// <summary>残っている暖機の試合を、無くなるまで 1 つずつ取って回す（<see cref="Run"/> の 1 本のスレッド）。1 つの失敗は、ほかの試合を止めない。</summary>
    private static void PlayAll(ConcurrentQueue<Action> scenes)
    {
        while (scenes.TryDequeue(out var scene))
        {
            try
            {
                scene();
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine($"miniring warm-up: a match stopped: {exception}");
            }
        }
    }

    private static void PlayKatana(int seed)
    {
        using var katana = new BoxingGame(seed: seed, corners: BoxingCorners.Default with
        {
            Player = SwordBot.Basic, Cpu = SwordBot.Basic,
            PlayerWeapon = WeaponKind.Katana, CpuWeapon = WeaponKind.Katana,
            PlayerTwoHanded = true, CpuTwoHanded = true,
        });
        Play(katana, KatanaFrames);
    }

    /// <summary>
    /// 名簿から武器ごとに 1 人と、素手の <see cref="BareHandedSeats"/> 人を選んだ、全員の試合。基本の剣士（<see cref="SwordBot.Basic"/>）は相手の振りを読まないので、名簿の選手の守り
    /// （<see cref="FormReader"/>・<see cref="WeaponDefense"/>）は刀の試合だけでは温まらず、本番で最初に受ける瞬間に 1 フレーム 10〜20 ms の JIT が出ていた
    /// （docs/PERFORMANCE.md §16 の 10）。
    /// </summary>
    internal static BoxingGame ArmedRosterMatch()
    {
        var armed = CharacterRoster.All.Where(c => c.Weapon is not null).DistinctBy(c => c.Weapon);
        var seats = armed.Concat(CharacterRoster.All.Where(c => c.Weapon is null).Take(BareHandedSeats)).ToList();
        return new BoxingGame(seed: ArmedSeed, corners: RoyaleCorners.From(seats));
    }

    /// <summary>拳銃を持つボット（青の側。赤は人の操作の側なので、暖機では動かない）と素手の選手の試合（銃を抜く客のいる会場でも、最初に狙う瞬間が初めての道にならないように）。</summary>
    internal static BoxingGame GunMatch() => new(seed: ArmedSeed, corners: BoxingCorners.Default with
    {
        CpuWeapon = WeaponKind.Pistol, CpuTwoHanded = WeaponCatalog.TwoHanded(WeaponKind.Pistol), UseWeaponBots = true, Referee = false,
    });

    /// <summary>素手の試合（<paramref name="venue"/> が null なら部屋とリング）。</summary>
    private static void PlayFist(int seed, Venue? venue, int frames)
    {
        using var fist = new BoxingGame(seed: seed, corners: BoxingCorners.Default with { Venue = venue });
        Play(fist, frames);
    }

    /// <summary>
    /// 骨が断たれる・折れてぶら下がる道（<see cref="BoxingGame.BreakBone"/> → <see cref="Fighter.Break"/>: 部位を分ける・関節の付け替え・肉のつなぎ・手の付け替え）を、
    /// 1 度通しておく。試合の途中で初めて骨が断たれると、この道の初回の費用（総称の型の JIT・物の置き場の確保）が 1 フレーム 15 ms ほどの山になる
    /// （docs/PERFORMANCE.md §12.15）。2 度目からは同じ道が 1.5 ms 未満。試合の結果には響かない（別のインスタンス）。
    /// </summary>
    private static void BreakBones()
    {
        using var game = new BoxingGame(seed: 3, corners: new BoxingCorners("warm-up", _ => new StandGuard(), _ => new StandGuard(), CpuWeapon: WeaponKind.WoodenClub, CpuTwoHanded: true));
        Play(game, 100);
        var cpu = game.Cpu;
        // 添えた腕は骨も肉もまるごと断つ（落ちる）。腿は骨だけを断つ（肉がつないでぶら下がる）。反対の腿はまるごと。それぞれの後に数フレーム回す（落ちた先・ぶら下がった先の後始末も通す）。
        Sever(game, cpu, cpu.UpperArmId(BoxingGame.SupportHand), boneOnly: false);
        Play(game, 60);
        Sever(game, cpu, cpu.Parts.LeftThigh, boneOnly: true);
        Play(game, 60);
        Sever(game, cpu, cpu.Parts.RightThigh, boneOnly: false);
        Play(game, 60);
    }

    /// <summary>部位 <paramref name="part"/> の骨の軸に沿った真ん中のスライスのセルを壊し、骨が断たれたら試合へ伝える（骨の切れ目の測り・テストと同じ道）。</summary>
    internal static void Sever(BoxingGame game, Fighter fighter, int part, bool boneOnly)
    {
        if (fighter.Voxels is not { } body || body.PartOf(part) is not { } voxelPart)
        {
            return;
        }

        var grid = voxelPart.Body.Grid;
        var axis = voxelPart.SeverAxis ?? 0;
        var slices = axis == 0 ? grid.Dimensions.X : axis == 1 ? grid.Dimensions.Y : grid.Dimensions.Z;
        var removed = new List<RemovedVoxel>();
        for (var i = 0; i < grid.CellCount; i++)
        {
            var (x, y, z) = grid.Coordinates(i);
            if ((axis == 0 ? x : axis == 1 ? y : z) == slices / 2 && grid.MaterialAt(i) != 0
                && (!boneOnly || grid.Palette[grid.MaterialAt(i)].Tissue == VoxelTissue.Bone))
            {
                grid.Break(i, removed);
            }
        }

        if (body.BreakIfSevered(part) is { } broken)
        {
            game.BreakBone(fighter, broken, 1f);
        }
    }

    private static void PlayAndDispose(BoxingGame game, int frames)
    {
        using (game)
        {
            Play(game, frames);
        }
    }

    private static void Play(BoxingGame game, int frames)
    {
        for (var i = 0; i < frames && !game.MatchOver; i++)
        {
            game.Step(default, Dt);
        }
    }
}
