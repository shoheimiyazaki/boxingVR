using System.Diagnostics;

namespace Aigis.Foundation.Voxels;

/// <summary>
/// 物理の 1 歩の時間の内訳を取る計測の道具（調査用: 既定では切ってあり、切っている間は <see cref="Begin"/> が 0 を返すだけで
/// 時計を読まない。試合の計算には一切響かない: 時間を数えるだけで、結果（チェックサム）は変わらない。単スレッド前提）。
/// 入れ子の枠は、外側の枠に内側の時間も含まれる（表に「含む」と書く）。
/// 状態はスレッドごと（[ThreadStatic]）: 計測を入れたスレッドの試合だけを数え、同じ処理の中で並列に回る別の試合（テストの並列・Arena の並列）には触らない。
/// </summary>
public static class StepProfile
{
    /// <summary>計測の枠。</summary>
    public enum Slot
    {
        /// <summary>Bepu の 1 歩（<c>_world.Step</c>）。</summary>
        Bepu,
        /// <summary>入力元（ボット・操作）の判断と <c>Drive</c>（体への目標の指示）。</summary>
        Control,
        /// <summary>歩の前の姿勢を覚える。</summary>
        Remember,
        /// <summary>拳の当たり判定（<c>DetectHits</c>）。</summary>
        FistHits,
        /// <summary>武器の接触の全体（<c>ResolveWeapons</c>。以下の Sweep 各枠・Snap・Bend・MayTouch・Cut を含む）。</summary>
        Weapons,
        /// <summary>Sweep の組み立て（相対姿勢・候補セルの絞り込み）。</summary>
        SweepSetup,
        /// <summary>Sweep の走り（圧力・削り）。</summary>
        SweepRun,
        /// <summary>武器の折れの判定（<c>Snap</c>）。</summary>
        Snap,
        /// <summary>手足の骨の曲げの判定（<c>Bend</c>）。</summary>
        Bend,
        /// <summary>接触を調べる前の安い振り分け。</summary>
        MayTouch,
        /// <summary>接触の後始末（<c>Cut</c>: 傷・骨折・破片・音のイベント。Debris を含む）。</summary>
        Cut,
        /// <summary>破片の生成（<c>Shatter</c>・<c>SliceOff</c>）。</summary>
        Debris,
        /// <summary>蹴りの接触。</summary>
        Kicks,
        /// <summary>歩の後（グレイズ・回復の監視）。</summary>
        After,
        /// <summary>1 回の更新の、歩のあとの処理（破片・傷・ラウンド）。</summary>
        PostStep,
        /// <summary>SweepSetup のうち、相対姿勢（行列の逆・分解）。</summary>
        SetupRelative,
        /// <summary>SweepSetup のうち、遠いかの判定。</summary>
        SetupFar,
        /// <summary>SweepSetup のうち、候補セルの絞り込み。</summary>
        SetupCandidates,
        /// <summary>SweepRun のうち、最初に触れる標本を探す走査。</summary>
        RunScan,
        /// <summary>Snap のうち、梁の剛性。</summary>
        SnapStiffness,
        /// <summary>Snap のうち、折れ目の探索（FindBreak）。</summary>
        SnapFind,
        /// <summary>Snap のうち、体を割る（SplitAt）。</summary>
        SnapSplit,
        /// <summary>SweepRun のうち、相手の面の高さ場（FieldFront）。</summary>
        RunFront,
        /// <summary>SweepRun のうち、掃く間の Overlaps（最初の標本より後）。</summary>
        RunOverlaps,
        /// <summary>SweepRun のうち、面の下の圧力（PatchBins）。</summary>
        RunPatch,
        /// <summary>SweepRun のうち、押す力・耐える力（Give・Hold・Resistance）。</summary>
        RunHold,
        /// <summary>SweepRun のうち、面の下を潰す（CrushBeneath）。</summary>
        RunCrush,
        /// <summary>Control のうち、知覚の更新（<c>UpdatePerception</c>: 視覚の遅れ・ぶれ）。</summary>
        Perception,
        /// <summary>Control のうち、入力元の判断（<c>IFighterControl.Read</c>。以下の Bot 各枠を含む）。</summary>
        BotRead,
        /// <summary>Control のうち、体への指示（<c>Drive(Fighter, …)</c>。<c>ApplyControl</c> を含む）。</summary>
        DriveFighter,
        /// <summary><c>Fighter.ApplyControl</c> の全体。</summary>
        ApplyControl,
        /// <summary>ApplyControl のうち、スタミナ（<c>UpdateStamina</c>）。</summary>
        FighterStamina,
        /// <summary>ApplyControl のうち、立っている間の更新（<c>TickStanding</c>: 足の運び・サーボ・PD）。</summary>
        FighterStanding,
        /// <summary>ApplyControl のうち、倒れている間の更新（<c>TickDown</c>）。</summary>
        FighterDown,
        /// <summary>BotRead のうち（ボクサー）、相手の拳の知覚（<c>AttackPerception.Update</c>）。</summary>
        BotPerceive,
        /// <summary>BotRead のうち（ボクサー）、相手の読み・予測・脅威・間合いの層。</summary>
        BotRead2,
        /// <summary>BotRead のうち（ボクサー）、守り・攻めの選択。</summary>
        BotChoose,
        /// <summary>BotRead のうち（ボクサー）、技の目標の経路（<c>TechniqueExecution</c>・足の運び）。</summary>
        BotExecute,
        /// <summary>Control のうち、歩の前の拳の速さの記録・冷却・蹴りの振り分け。</summary>
        ControlTail,
        /// <summary>武器の格子が削れた歩の、つながっていない部分の切り離し（連結成分の探索と <c>SeverDisconnected</c>）。</summary>
        Disconnect,
        /// <summary>Bepu の歩の前の準備（浮いた武器・歩の前の姿勢・武器の冷却・キャンバスの速さ・運ぶ荷）。</summary>
        PreBepu,
        /// <summary>キャンバス（床）への衝突の検出（<c>DetectCanvasImpacts</c>）。</summary>
        CanvasImpacts,
        /// <summary>肘など四肢の先以外の接触（BoxingGame の <c>ResolveElbows</c>。欄の名前は人体を知らない: 憲法 §1 L0）。</summary>
        LimbContacts,
        /// <summary>体のつながりで分ける（全員の <c>Fighter.SplitDisconnected</c>。剛体の作り直しを含む）。</summary>
        FighterSplit,
        /// <summary>PostStep のうち、破片の更新（<c>Debris.Step</c>）。</summary>
        PostDebris,
        /// <summary>PostStep のうち、傷の更新（<c>Wounds.Step</c>）。</summary>
        PostWounds,
        /// <summary>PostStep のうち、振りの音の検出（<c>DetectSwings</c>）。</summary>
        PostSwings,
        /// <summary>PostStep のうち、ラウンドの更新（<c>UpdateRound</c>）。</summary>
        PostRound,
        /// <summary>PostRound のうち、ラウンドの作り直し（<c>StartRound</c>）の、前の世界の破棄と新しい世界・リング・部屋の当たり判定。</summary>
        RoundWorld,
        /// <summary>PostRound のうち、<c>StartRound</c> の選手の生成（<c>Fighter.Spawn</c>: 剛体・関節）。</summary>
        RoundSpawn,
        /// <summary>PostRound のうち、<c>StartRound</c> のボクセルの体（<c>BoxerBody</c>・質量の更新）。</summary>
        RoundBodies,
        /// <summary>RoundBodies のうち、部位ごとの格子を作る所（<c>BuildPartGrid</c>・胴の切り出し・顔の層）。</summary>
        BodyGrid,
        /// <summary>RoundBodies のうち、格子を剛体にする所（<c>VoxelBody</c>・顔の層の添え物・質量の合わせ）。</summary>
        BodyRigid,
        /// <summary>RoundBodies のうち、部位の登録（体積・臓器・脊髄・作ったときの中身 <c>Original</c>・骨の長さ）。</summary>
        BodyParts,
        /// <summary>RoundBodies のうち、関節のつなぎと急所の位置。</summary>
        BodyBridges,
        /// <summary>PostRound のうち、<c>StartRound</c> の武器・はめる物の生成と、コーナーへの配置。</summary>
        RoundArm,
        /// <summary>PostRound のうち、<c>StartRound</c> の入力元（ボット）の生成。</summary>
        RoundControl,
        /// <summary>SweepRun のうち、刃が進んだぶんのセルを壊す（<c>CutInto</c>）。</summary>
        RunCut,
        /// <summary>SweepRun のうち、重なりを押し戻す（<c>Separate</c>）。</summary>
        RunSeparate,
        /// <summary>SweepRun のうち、削れた格子の質量と剛体の形を合わせる（<c>UpdateMass</c>）。</summary>
        RunMass,
        /// <summary>Weapons のうち、武器どうしの接触（<c>Clash</c> を含む）。</summary>
        WeaponClash,
        /// <summary>Weapons のうち、関節のつなぎの接触の全体（<c>ResolveBridges</c>）。</summary>
        Bridges,
        /// <summary>Bridges のうち、刃の近くのつなぎのセルの作り直し（<c>JointBridge.RefreshNear</c>）。</summary>
        BridgeRefresh,
        /// <summary>WeaponClash のうち、触れた後始末（<c>Clash</c>: 破片・火花・折れ）。</summary>
        ClashAfter,
        /// <summary>WeaponClash のうち、腕の押す力と後ろの質量（<c>Drive</c>・<c>MassBehind</c>）。</summary>
        ClashPush,
        /// <summary>描画の詰め（試合の外）: 体の部位の 3D テクスチャ（<c>VoxelPart.Draw</c>）。</summary>
        RenderParts,
        /// <summary>描画の詰め: 切り落とされた破片。</summary>
        RenderFragments,
        /// <summary>描画の詰め: 関節のつなぎ（<c>JointBridge.View</c>）。</summary>
        RenderBridges,
        /// <summary>RunCut のうち（カーネルの道）、候補セルとその塊の作り（<c>PairKernel.Prepare</c>）と口の用意。</summary>
        KernelPrepare,
        /// <summary>RunCut のうち（カーネルの道）、標本ごとの姿勢の表（sin・cos）。</summary>
        KernelPose,
        /// <summary>RunCut のうち（カーネルの道）、掃きの全部（走査・面・高さ場・押し引き・削り: <c>RunKernel.Blow</c>）。</summary>
        KernelBlow,
        /// <summary>カーネルの後の CPU 側の後始末のうち、格子の帳簿の再生と衝撃・移動の書き込み（<c>Replay</c>・<c>WriteImpulses</c>・<c>WriteMoves</c>）。</summary>
        FinishReplay,
        /// <summary>KernelPrepare のうち、触れなかった掃き（候補なし・外れ）の分。</summary>
        KernelPrepareMiss,
        /// <summary>KernelBlow のうち、触れなかった掃き（外れ）の分。</summary>
        KernelBlowMiss,
        /// <summary>Weapons のうち、握った本人の体との組の列を解く時間（<c>ResolveFirst</c> の呼び出しの合計。WeaponClash・相手の体・掃き直しとは別）。</summary>
        ContactSelf,
        /// <summary>Weapons のうち、相手の体（最初の掃き）との組の列を解く時間。</summary>
        ContactOther,
        /// <summary>Weapons のうち、掃き直し（2 回目以降。相手の体だけ）の組の列を解く時間。</summary>
        ContactRepass,
        /// <summary>WeaponClash のうち、武器どうしの組の列を解く時間。</summary>
        ContactClash,
        /// <summary>接触の表のうち、掃く側の埋まったセルの一覧を作り直す時間（<c>FilledCellsKernel</c>。格子が変わったとき）。</summary>
        CacheFilled,
        /// <summary>接触の表のうち、距離場を作り直す・更新する時間（<c>VoxelDistance.Of</c>）。</summary>
        CacheDistance,
        /// <summary>接触の表のうち、折れの判定の梁の表を作り直す・更新する時間（<c>BeamModel.Sync</c>）。</summary>
        CacheBeam,
        /// <summary>KernelBlow のうち、最初の接触の後の標本ごとの重なりの探索（<c>OverlapKernel.Run</c>）。</summary>
        BlowOverlap,
        /// <summary>KernelBlow のうち、標本ごとの握りの面の押し・引き（<c>HoldKernel.Give</c>）。</summary>
        BlowGive,
        /// <summary>KernelBlow のうち、標本ごとの面の高さ場の圧力（<c>PatchKernel.Patch</c>）。</summary>
        BlowPatch,
        /// <summary>KernelBlow のうち、標本ごとの押す・耐える・削る判断（<c>RunKernel.Step</c>）。</summary>
        BlowStep,
        /// <summary>KernelBlow のうち、最後の後始末（衝撃・押し出し・面の下の潰し: <c>Finish</c>・<c>CrushBeneath</c>）。</summary>
        BlowFinish,
        /// <summary>FighterStanding のうち、立つ・歩く層の 1 歩（<c>RunLocomotionLayer</c>: 重心・床の力の配り・足の運び）。対の道・部品の道の体だけ。</summary>
        Locomotion,
        /// <summary>Locomotion のうち、対の道の足ごとの肢の上限の行の組み立て（<c>PairFootDrive.AddLimbLimits</c>）。</summary>
        PairLimbRows,
        /// <summary>Locomotion のうち、対の道の足ごとの床の力の配り（<c>WrenchDistribution.Solve</c>）。</summary>
        PairSolve,
        /// <summary>Locomotion のうち、着いた両足の点へ床の力を配る（<c>StanceSplit.Distribute</c>）。</summary>
        StanceSplit,
        /// <summary>FighterStanding のうち、足の裏以外が持つ体重の測り（<c>MeasureNonFootBearing</c>。<c>DownBearingShare</c> を使う体だけ）。</summary>
        DownBearing,
        /// <summary>PostWounds のうち、傷口の光（<c>WoundGlow.Step</c>）。</summary>
        BloodGlow,
        /// <summary>PostWounds のうち、出血の口・落ちた破片・部位の位置を体から読む所（<c>BodyBlood.Prepare</c>・<c>TrackDetached</c>・<c>WriteBleedOutlets</c>）。</summary>
        BloodRead,
        /// <summary>PostWounds のうち、空中の血（<c>BloodStreams</c> の出す・進める・体や床に当たる）。</summary>
        BloodAir,
        /// <summary>PostWounds のうち、体の表面の血の流れと滴り（<c>BodyBlood.Step</c>）。</summary>
        BloodBody,
        /// <summary>PostWounds のうち、床の液膜を広げる計算（<c>BloodFilm.Step</c>）。</summary>
        BloodFlow,
        /// <summary>描画の詰め: 床の血の液膜を布へ描く計算（<c>BloodFilm.Render</c>。布を読むときだけ）。</summary>
        BloodPaint,
    }

    /// <summary>この歩のこのスレッドの割り当て [byte]（計測を取る間だけ、<see cref="Reset"/> で基準を取る）。</summary>
    public static long AllocatedSinceReset => Enabled ? GC.GetAllocatedBytesForCurrentThread() - _allocBase : 0;

    [ThreadStatic]
    private static long _allocBase;

    [ThreadStatic]
    private static bool _enabled;

    [ThreadStatic]
    private static bool _trackAllocations;

    [ThreadStatic]
    private static int _resolveCalls;

    [ThreadStatic]
    private static int _touches;

    [ThreadStatic]
    private static long[]? _ticks;

    [ThreadStatic]
    private static long[]? _allocStack;

    [ThreadStatic]
    private static int _depth;

    [ThreadStatic]
    private static long[]? _allocBytes;

    [ThreadStatic]
    private static long[]? _counts;

    private static long[] Ticks => _ticks ??= new long[Enum.GetValues<Slot>().Length];

    private static long[] AllocStack => _allocStack ??= new long[64];

    private static long[] AllocBytes => _allocBytes ??= new long[Enum.GetValues<Slot>().Length];

    private static long[] Counts => _counts ??= new long[Enum.GetValues<Counter>().Length];

    /// <summary>このスレッドで計測を取るか。</summary>
    public static bool Enabled
    {
        get => _enabled;
        set => _enabled = value;
    }

    /// <summary>この歩で <c>VoxelContact.Resolve</c> が呼ばれた回数。</summary>
    public static int ResolveCalls => _resolveCalls;

    /// <summary>この歩で、実際に触れた（<c>Touched</c>）接触の数。</summary>
    public static int Touches => _touches;

    /// <summary>枠の開始。切っていれば 0。</summary>
    public static long Begin()
    {
        if (!Enabled)
        {
            return 0;
        }

        if (TrackAllocations)
        {
            AllocStack[_depth++] = GC.GetAllocatedBytesForCurrentThread();
        }

        return Stopwatch.GetTimestamp();
    }

    /// <summary>枠ごとの割り当て [byte] も数えるか（枠の入れ子ごとに GC の読みを足すので、時間の測りを少し重くする。時間の表とは別の走りで使う）。</summary>
    public static bool TrackAllocations
    {
        get => _trackAllocations;
        set => _trackAllocations = value;
    }

    /// <summary>枠ごとの割り当て [byte]（入れ子の内側も含む）。<see cref="TrackAllocations"/> のときだけ。</summary>
    public static long Allocated(Slot slot) => AllocBytes[(int)slot];

    /// <summary>測っておいた時間 [tick] を枠に足す（結果を見てから、どの枠に入れるかを選ぶとき）。切っていれば何もしない。</summary>
    public static void Add(Slot slot, long ticks)
    {
        if (Enabled)
        {
            Ticks[(int)slot] += ticks;
        }
    }

    /// <summary>枠の終わり。</summary>
    public static void End(Slot slot, long start)
    {
        if (start != 0)
        {
            Ticks[(int)slot] += Stopwatch.GetTimestamp() - start;
            if (TrackAllocations)
            {
                AllocBytes[(int)slot] += GC.GetAllocatedBytesForCurrentThread() - AllocStack[--_depth];
            }
        }
    }

    /// <summary><c>Resolve</c> の呼び出しを数える。</summary>
    public static void CountResolve(bool touched)
    {
        if (Enabled)
        {
            _resolveCalls++;
            if (touched)
            {
                _touches++;
            }
        }
    }

    /// <summary>数える量（計測を取る間だけ。調べもの用）。</summary>
    public enum Counter
    {
        /// <summary>遠くない（候補セルを作った）Sweep の数。</summary>
        NearSweeps,
        /// <summary>候補セルの数の和。</summary>
        Candidates,
        /// <summary>最初の接触を探して走査した標本の数の和。</summary>
        ScanSamples,
        /// <summary>Overlaps で、セルまで調べた塊の数の和。</summary>
        ChunksTested,
        /// <summary>関節のつなぎで、組織を作り直したセルの数の和。</summary>
        BridgeCells,
        /// <summary>接触の掃きの、埋まったセルの一覧の作り直しで歩いたセルの数の和（格子が変わったとき）。</summary>
        FilledRebuildCells,
        /// <summary>梁の曲げの形（質量・剛性の表）の作り直しで歩いたセルの数の和（格子が変わったとき）。</summary>
        BeamRebuildCells,
        /// <summary>接触の掃きの距離場（空のセルから埋まったセルまで）の作り直しで歩いたセルの数の和。</summary>
        DistanceRebuildCells,
        /// <summary>Overlaps で、距離場の下限で飛ばした塊の数の和（その標本で調べずに済んだ塊。時間で飛ばした分を含む）。</summary>
        ChunksCleared,
        /// <summary>NearSweeps のうち、握った本人の体との組の分（<see cref="Slot.ContactSelf"/> の呼び出しで増えた分）。</summary>
        NearSweepsSelf,
        /// <summary>NearSweeps のうち、相手の体（最初の掃き）との組の分。</summary>
        NearSweepsOther,
        /// <summary>NearSweeps のうち、掃き直し（2 回目以降）の分。</summary>
        NearSweepsRepass,
        /// <summary>NearSweeps のうち、武器どうしの組の分。</summary>
        NearSweepsClash,
        /// <summary>握った本人の体との組の列を解いた回数（<c>ResolveFirst</c> の呼び出し）。</summary>
        CallsSelf,
        /// <summary>相手の体（最初の掃き）との組の列を解いた回数。</summary>
        CallsOther,
        /// <summary>掃き直しの組の列を解いた回数。</summary>
        CallsRepass,
        /// <summary>武器どうしの組の列を解いた回数。</summary>
        CallsClash,
        /// <summary>掃きの標本の総数（カーネルの道。<c>RunKernel.Consts.Samples</c> の和。最初の接触の前の走査と、その後の標本ごとの当たり・圧力・削りの全部）。</summary>
        SweepSamples,
        /// <summary>SweepSamples のうち、最初の接触の後に重なりのあった標本（それぞれが重なり・押し・面の高さ場・削りを払う）。</summary>
        RunSamples,
    }

    /// <summary>量を数える。</summary>
    public static void Count(Counter counter, long n)
    {
        if (Enabled)
        {
            Counts[(int)counter] += n;
        }
    }

    /// <summary>この歩の量。</summary>
    public static long CountOf(Counter counter) => Counts[(int)counter];

    /// <summary>次の歩のために 0 に戻す。</summary>
    public static void Reset()
    {
        Array.Clear(Ticks);
        Array.Clear(AllocBytes);
        Array.Clear(Counts);
        _depth = 0;
        _allocBase = Enabled ? GC.GetAllocatedBytesForCurrentThread() : 0;
        _resolveCalls = 0;
        _touches = 0;
    }

    /// <summary>枠ごとの時間 [ms]。</summary>
    public static double Milliseconds(Slot slot) => Ticks[(int)slot] * 1000.0 / Stopwatch.Frequency;
}
