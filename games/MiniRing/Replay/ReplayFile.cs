using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MiniRing.Replay;

/// <summary>リプレイの見出し: 試合を作り直すのに必要なもの（乱数の種・調整値・CPU のボット名）と、記録の素性。</summary>
public sealed record ReplayHeader(int Seed, string TuningJson, string Host, string AppVersion, DateTime CreatedUtc,
    string CpuName = Bots.BotCatalog.Legacy, string CpuStyleJson = "", int CpuLogic = 0, int Physics = Fighter.BodyVersion,
    ReplayMatchSettings? MatchSettings = null, int Material = Materials.MaterialTable.Version,
    IReadOnlyList<Characters.FighterPackageRef>? Packages = null)
{
    /// <summary>
    /// 記録時と同じ CPU の両コーナー。名前ではなく記録したスタイルから作るので、あとで <c>champion</c> を調整し直しても再現できる。
    /// </summary>
    public BoxingCorners Corners
    {
        get
        {
            var corners = CpuStyleJson.Length == 0 ? Bots.BotCatalog.Corners(Bots.BotCatalog.Legacy)
                : Bots.BotCatalog.Corners(Bots.BotStyle.FromJson(CpuStyleJson) with { Name = CpuName });
            // CPU の名前は記録の値（スタイルを CpuControlStyleJson で持つ記録は、上の基の名前が legacy になる）
            return (MatchSettings?.Apply(corners) ?? corners) with { Packages = Packages, CpuName = CpuName };
        }
    }

    public FighterTuning Tuning => JsonSerializer.Deserialize<FighterTuning>(TuningJson) ?? FighterTuning.Default;
}

/// <summary>1 ステップ分の記録: ホストが <see cref="BoxingGame.Step"/> に渡した入力と時間刻み。</summary>
public readonly record struct ReplayStep(BoxingInput Input, float Dt);

/// <summary>読み込んだリプレイ: 見出し・全ステップ・途中のチェックサム（ステップ番号 → 値）。</summary>
public sealed record ReplayData(ReplayHeader Header, IReadOnlyList<ReplayStep> Steps, IReadOnlyDictionary<int, ulong> Checksums)
{
    public float Duration => Steps.Sum(s => s.Dt);
}

/// <summary>
/// リプレイのファイル形式（バイナリ・リトルエンディアン）。
/// <code>
/// "MRRP" int32 version | int32 seed | string tuningJson | string host | string appVersion | int64 createdUtcTicks | string cpuName | string cpuStyleJson | int32 cpuLogic | int32 physics
/// （physics は版 3 から: 体の物理の版（Fighter.PhysicsVersion）。違う版の記録は読まない。CPU の欄は版 2 から。cpuStyleJson が空なら legacy。cpuLogic はボットの判断の仕組みの版（BoxerBot.LogicVersion）。
/// 版 1 の記録は CPU が legacy だった頃のもの）
/// 以降、レコードの並び:
///   0x01 Step:     float dt | BoxingInput（目標など float × 15 + bool × 3）
///                | v4: float 胴のひねり | 左右各(float Spring, bool LetGo, bool Orientation有無, あれば float×4)
///                | v5: 左右の手形 int32 | 左右の脚指令（有無、目標、膝目標・向きの有無と値、Spring）
///   0x02 Checksum: int32 step（そのステップを終えた直後）| uint64 BoxingGame.StateChecksum()
/// </code>
/// 版 33（枝 claude/kendo-bokuto、仮番号。確定は統合役）: 並びは版 32 と同じ。三本勝負（Rules.PointRules）でダウンを数える間は反則と時間切れを見ず、立ち直ったら開始線へ戻すように進行が変わった。
/// 前の版の三本勝負の記録だけを断る（ほかの試合の記録は前と同じに再生できる）。
/// 版 18: Step の最後に構えの足の置き方（bool 有無 + float × 4。<see cref="FighterCommand.Stance"/>。版 17 までの記録は null = 体の調整の構え）。
/// 版 20（枝 claude/wonderful-curie-c1fd51、段 S1b）: 並びは版 19 と同じで、matchSettings の Venue に Presses（周期で下りるプレス）と部品の Belt（動く床）が入りうる。動く物は試合を変えるので、前の版のビルドが黙って動かない会場で再生しないよう版を上げた。
/// 版 19（枝 claude/stage-s1-building-21058f の 18）: 並びは版 18 と同じで、matchSettings の JSON に Venue（会場の定義の全体。<see cref="Venues.Venue"/>）が入りうる。部品の当たりは試合を変えるので、前の版のビルドが黙って部品なしで再生しないよう版を上げた。
/// 版 21（枝 claude/stage-s4-restaurant-1063e4 の 20。S1b の 20 の次へ振り直した）: 並びは版 20 と同じで、会場の JSON に Crowd（店員・野次馬の NPC。<see cref="Venues.VenueExtra"/>）と新しい物（机・皿・コップ・トレイ）が入りうる。前の版のビルドが黙って NPC なしで再生しないよう版を上げた。
/// 版 30（枝 claude/ranking-500）: 並びは版 29 と同じで、matchSettings の JSON に Armor（両者の防具）と Rules.PointRules（有効打突の三本勝負。docs/KENDO.md）が入りうる。どちらも試合を変えるので、
/// 前の版のビルドが黙って防具なし・三本勝負なしで再生しないよう版を上げた。
/// 版 29（枝 claude/restaurant-crowd-interact）: 並びは版 28 と同じで、会場の JSON の NPC（Crowd）に Pace・Temper が入りうる。NPC の体と頭も変わったので、NPC のいる会場の古い記録を黙ってずらして再生しないよう版を上げた。
/// 版 31（枝 claude/restaurant-crowd-interact、枝の中では 30。30 は枝 claude/ranking-500 の防具と三本勝負が使っているので空けた）: 並びは版 29 と同じで、指令の最後に銃の指令（有無の bool と、あれば引き金・弾倉を落とす・指を閉じる・先台）が付き、会場の JSON の NPC に Seat・FacingDegrees（席に掛けた客）・Look（体格・顔・服）・Weapon（拳銃）・Party（同じ組）が入りうる。NPC の体（<see cref="Crowd.CrowdBody"/>）と頭（<see cref="Crowd.CrowdMind"/>）も変わったので、NPC のいる会場の古い記録は断る。
/// 版 28（枝 claude/stage-packages-08bbc3、段 G1）: 並びは版 27 と同じで、会場の JSON の Presses・Trains・Walls・Swings・Collapse が、置いた物の並び Gimmicks（部品の名前・解決済みの値・
/// パッケージの id とハッシュ）と筋書き Cues になった（docs/plans/STAGE_GIMMICK_DESIGN.md §5）。版 27 までの記録は読むときに新しい形へ直す（<see cref="ReadSettings"/>）。知らない部品・知らない欄は断るので、
/// これから部品の種類や値の欄が増えても、黙って違う試合になることは無い（種類を足すだけなら版を上げない）。
/// 版 27（枝 claude/demolition-hazards）: 並びは版 26 と同じで、会場の JSON に Collapse（前触れの後で崩れて落ちる物）と鉄球の Slew（クレーンの旋回）が入りうる。前の版のビルドが黙って崩れの無い会場で再生しないよう版を上げた。
/// 版 26（オリジナルの武器と技、枝 claude/custom-weapons-moves）: 並びは版 25 と同じで、matchSettings の JSON に CustomWeapons（ファイルから作った武器の中身）が、スタイルの JSON に新しい名前の技・連打が入りうる。
/// 版 25（枝 claude/press-belt）: 並びは版 24 と同じで、会場の JSON に Count（倒れた体を数えて決着させるか）が入りうる。前の版のビルドが黙って数える会場で再生しないよう版を上げた。
/// 版 24（段 S2 駅のホーム、仮番号。確定は統合役）: 並びは版 23 と同じで、会場の JSON に Trains（線路を走る電車の時刻表）が入りうる。前の版のビルドが黙って電車の無い会場で再生しないよう版を上げた。
/// 版 23（段 S1c 床抜け、仮番号。確定は統合役）: 並びは版 22 と同じで、会場の壁の JSON に Bond（足元の留め: rigid か mortar）が入りうる（無ければ rigid = 切れない溶接）。
/// 版 22（段 S1c 解体現場）: 並びは版 21 と同じで、会場の JSON に Walls（材料で崩れる壁）と Swings（クレーンに吊った鉄球）が入りうる。前の版のビルドが黙って壁も鉄球もない会場で再生しないよう版を上げた。
/// 版 17: 並びは版 16 と同じで、matchSettings の JSON に RedControlStyleJson・CpuControlStyleJson（<see cref="BoxingCorners.RedBotStyle"/>・CpuStyleJson を持たないボット同士の試合の、
/// 操作元 <see cref="Bots.BotCatalog.Bot"/> のスタイル。名簿のリーグ・ファイターキットの試合）が入りうる。前の版のビルドが黙って別のボットで再生しないよう版を上げた。
/// 版 16: 見出しの最後（material の後）に席ごとのファイターのパッケージの印（int32 数 | 数 × (int32 席 | string id | string ハッシュ)。<see cref="Characters.FighterPackageRef"/>）。
/// 記録は解決済みの値で回るので、パッケージが後で変わっても再生できる（印はどの版のパッケージで撮ったかを見分けるため）。版 15 までの記録は印なし。
/// 版 15: 見出しの最後（matchSettings の後）に int32 material（材料の版、L1: <see cref="Materials.MaterialTable.Version"/>）。physics の欄は体の版（L2〜L3: <see cref="Fighter.BodyVersion"/>）。
/// 版 14 までの記録は材料の版 1 として読む（分ける前の表と同じ値。体の版が合えば再生できる）。
/// 版 14: 脚指令の最後に足の点（int32。<see cref="LegCommand.Point"/>: 0 = 足首・1 = かかと。版 13 までの記録は足首）。
/// 版 13: Step の最後にステップの指令（float × 3。<see cref="FighterCommand.Step"/>。版 12 までの記録は 0）。
/// 版 11: Step の最後に左右の握りを滑らせる指令（bool Slide。<see cref="HandCommand.Slide"/>。版 10 までの記録は false）。
/// 版 12: 脚指令の最後に膝の制御（膝の位置・ねじり・曲げ。それぞれ 有無 bool + 値。<see cref="LegCommand.KneeLocal"/>）。
/// 版 10: Step の最後に左右の肘の締め（float Tuck、0..1。<see cref="HandCommand.Tuck"/>）。
/// 版 35: 見出しの並びは同じで、matchSettings に二刀流の左手の武器（PlayerOffWeapon・CpuOffWeapon、追加の席の OffWeapon）が、武器のスタイルに自分の構えから始まる技（MovesFromStance）と左手の経路が入りうる。
/// 版 34: 見出しの並びは同じで、matchSettings の Rules に Official（試合場の主審）が入りうる（無ければいない）。知らない古いビルドが黙って主審なしで再生しないように上げた。
/// 版 9: 見出しの並びは版 8 と同じで、matchSettings の JSON に PlayerWeaponStyleJson・CpuWeaponStyleJson（武器のボットの判断の値。教科書に教育を重ねた解決済みの <see cref="Bots.WeaponStyle"/>）が入りうる（無ければ null = その武器の組み込みの教科書）。
/// 版 8: 見出しの並びは版 7 と同じで、matchSettings の JSON に PlayerStyleJson（人が操る赤の意図の解釈に使う、教育を重ねた解決済みのスタイル）が入りうる（無ければ null = 今までの決め方）。
/// v3 の Step は追加部分を持たず、Spring・ひねりは 0 として読む。
/// 途中で終わっていても（クラッシュ・強制終了）、最後の完全なレコードまで読める。
/// </summary>
public static class ReplayFile
{
    public const int Version = 35;

    /// <summary>この版より前の三本勝負（<see cref="MatchRules.PointRules"/>）の記録は、ダウンの扱いが違うので読まない。</summary>
    private const int FirstDownAwarePointsVersion = 33;
    public const string Extension = ".mrrep";

    /// <summary>材料の版を持たない記録（版 14 まで）の材料の版: 分ける前の表 = 材料の版 1。</summary>
    private const int FirstMaterialVersion = 1;
    /// <summary>1 ステップの時間刻みとして受け付ける上限 [s]（壊れたファイルの値を物理に渡さない）。</summary>
    public const float MaxDt = 0.25f;
    private const byte StepTag = 1;
    private const byte ChecksumTag = 2;
    private static readonly byte[] Magic = "MRRP"u8.ToArray();
    private static readonly JsonSerializerOptions SettingsJsonOptions = new() { IncludeFields = true };

    public static void WriteHeader(BinaryWriter writer, ReplayHeader header)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(header);
        writer.Write(Magic);
        writer.Write(Version);
        writer.Write(header.Seed);
        writer.Write(header.TuningJson);
        writer.Write(header.Host);
        writer.Write(header.AppVersion);
        writer.Write(header.CreatedUtc.Ticks);
        writer.Write(header.CpuName);
        writer.Write(header.CpuStyleJson);
        writer.Write(header.CpuLogic);
        writer.Write(header.Physics);
        writer.Write(JsonSerializer.Serialize(header.MatchSettings, SettingsJsonOptions));
        writer.Write(header.Material);
        var packages = header.Packages ?? [];
        if (packages.Count > Characters.FighterPackageRef.MaxSeats)
        {
            throw new ArgumentException($"パッケージの印は {Characters.FighterPackageRef.MaxSeats} 席まで。", nameof(header));
        }

        writer.Write(packages.Count);
        foreach (var package in packages)
        {
            var valid = package.Validated();
            writer.Write(valid.Seat);
            writer.Write(valid.Id);
            writer.Write(valid.Hash);
        }
    }

    public static void WriteStep(BinaryWriter writer, in ReplayStep step)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.Write(StepTag);
        writer.Write(step.Dt);
        WriteCommand(writer, step.Input.Player, step.Input.ResetRequested);
        writer.Write(step.Input.Blue.HasValue);
        if (step.Input.Blue is { } blue)
        {
            WriteCommand(writer, blue, false);
        }
    }

    private static void WriteCommand(BinaryWriter writer, FighterCommand c, bool reset)
    {
        Write(writer, c.MoveWorld);
        Write(writer, c.FaceDirection);
        Write(writer, c.Left.TargetLocal);
        writer.Write(c.Left.Grip);
        Write(writer, c.Right.TargetLocal);
        writer.Write(c.Right.Grip);
        Write(writer, c.HeadOffset);
        writer.Write(reset);
        writer.Write(c.TwistBias);
        WriteHandExtras(writer, c.Left);
        WriteHandExtras(writer, c.Right);
        writer.Write((int)c.Left.Shape);
        writer.Write((int)c.Right.Shape);
        WriteLeg(writer, c.LeftLeg);
        WriteLeg(writer, c.RightLeg);
        // 読む側は 0..1 の有限値だけ受け付けるので、書く側で揃える（体も同じ範囲に丸めて使う: Arm.Pole）。
        writer.Write(float.IsFinite(c.Left.Tuck) ? Math.Clamp(c.Left.Tuck, 0f, 1f) : 0f);
        writer.Write(float.IsFinite(c.Right.Tuck) ? Math.Clamp(c.Right.Tuck, 0f, 1f) : 0f);
        writer.Write(c.Left.Slide);
        writer.Write(c.Right.Slide);
        Write(writer, c.ClampedStep); // 読む側は有限値だけ受け付けるので、体が使うのと同じ丸めた値を書く
        var stance = c.Stance is { IsValid: true } s ? s : (FootStance?)null; // 体も範囲の外の値は使わない（Footwork）
        writer.Write(stance.HasValue);
        if (stance is { } feet)
        {
            writer.Write(feet.Length);
            writer.Write(feet.Width);
            writer.Write(feet.LeftToeDegrees);
            writer.Write(feet.RightToeDegrees);
        }

        writer.Write(c.Firearm.HasValue);
        if (c.Firearm is { } gun)
        {
            writer.Write(float.IsFinite(gun.Trigger) ? gun.Trigger : 0f);
            writer.Write(gun.Release);
            writer.Write(gun.Handle);
            writer.Write(float.IsFinite(gun.Pump) ? gun.Pump : 0f);
        }
    }

    public static void WriteChecksum(BinaryWriter writer, int stepIndex, ulong checksum)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.Write(ChecksumTag);
        writer.Write(stepIndex);
        writer.Write(checksum);
    }

    /// <param name="stream">The recording.</param>
    /// <param name="comparisonPhysicsVersion">An older body version also accepted (for comparisons).</param>
    /// <param name="comparisonMaterialVersion">An older material version also accepted (for comparisons and for reading old formats, which carry none and count as the first table).</param>
    public static ReplayData Read(Stream stream, int? comparisonPhysicsVersion = null, int? comparisonMaterialVersion = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        if (!reader.ReadBytes(Magic.Length).AsSpan().SequenceEqual(Magic))
        {
            throw new InvalidDataException("Not a Mini Ring replay (bad magic).");
        }

        var version = reader.ReadInt32();
        if (version is < 1 or > Version)
        {
            throw new InvalidDataException($"Replay format version {version} is not supported (expected 1..{Version}).");
        }

        var header = new ReplayHeader(reader.ReadInt32(), reader.ReadString(), reader.ReadString(), reader.ReadString(),
            new DateTime(reader.ReadInt64(), DateTimeKind.Utc));
        var recordedPhysics = 0;
        var recordedMaterial = FirstMaterialVersion;
        if (version >= 2)
        {
            header = header with { CpuName = reader.ReadString(), CpuStyleJson = reader.ReadString(), CpuLogic = reader.ReadInt32() };
            recordedPhysics = version >= 3 ? reader.ReadInt32() : 0;
            if (version >= 6)
            {
                try
                {
                    header = header with { MatchSettings = ReadSettings(reader.ReadString(), version) };
                }
                catch (Exception e) when (e is JsonException or ArgumentException)
                {
                    throw new InvalidDataException("Replay match settings are invalid.", e);
                }
            }
            if (version < FirstDownAwarePointsVersion && header.MatchSettings?.Rules?.PointRules is not null)
            {
                throw new InvalidDataException($"Replay format v{version} was recorded with the old point-match rules around knockdowns; this build cannot reproduce it.");
            }

            if (version < 31 && header.MatchSettings?.Venue?.Crowd is { Count: > 0 })
            {
                throw new InvalidDataException($"Replay format v{version} was recorded with the old venue crowd (body and mind); this build cannot reproduce it.");
            }

            // 版 15 から材料の版（L1）を持つ。版 14 までの記録は材料の版を分ける前（体の版 ≤ 107）の表で記録したもので、その表は材料の版 1 と同じ値。
            recordedMaterial = version >= 15 ? reader.ReadInt32() : FirstMaterialVersion;
            if (version >= 16)
            {
                header = header with { Packages = ReadPackages(reader) };
            }

            if (header.CpuStyleJson.Length == 0 && header.CpuName != Bots.BotCatalog.Legacy && header.MatchSettings?.CpuControlStyleJson is null)
            {
                throw new InvalidDataException($"Replay CPU '{header.CpuName}' has no recorded style.");
            }

            // 仕組みの違うボットで再生すると、黙ってどこかでずれる。読む前にはっきり断る。
            if ((header.CpuStyleJson.Length > 0 || header.MatchSettings is { RedBotStyleJson: not null } or { RedControlStyleJson: not null } or { CpuControlStyleJson: not null })
                && header.CpuLogic != Bots.BoxerBot.LogicVersion)
            {
                throw new InvalidDataException(
                    $"Replay CPU was recorded with bot logic v{header.CpuLogic}; this build has v{Bots.BoxerBot.LogicVersion} and cannot reproduce it.");
            }

            try
            {
                _ = header.Corners; // スタイルの JSON を読む前に確かめる
            }
            catch (Exception e) when (e is System.Text.Json.JsonException or ArgumentException)
            {
                throw new InvalidDataException($"Replay CPU style is invalid: {e.Message}", e);
            }
        }

        // 版 3 から体の物理の版を持つ。それより前の記録は、足の運び・関節の位置・非線形のダメージより前の体で記録したもので、再現できない。
        if (recordedPhysics != Fighter.PhysicsVersion && recordedPhysics != comparisonPhysicsVersion)
        {
            throw new InvalidDataException(
                $"Replay was recorded with body physics v{recordedPhysics}; this build has v{Fighter.PhysicsVersion} and cannot reproduce it.");
        }

        // 材料の版（L1）が違う記録も再現できない（体の版の比べと同じ。比べもの用の古い体の版で読むときも材料は今の表で回すので同じ断り）。
        if (recordedMaterial != Materials.MaterialTable.Version && recordedMaterial != comparisonMaterialVersion)
        {
            throw new InvalidDataException(
                $"Replay was recorded with material table v{recordedMaterial}; this build has v{Materials.MaterialTable.Version} and cannot reproduce it.");
        }

        header = header with { Physics = recordedPhysics, Material = recordedMaterial };
        var steps = new List<ReplayStep>();
        var checksums = new Dictionary<int, ulong>();
        try
        {
            while (stream.Position < stream.Length)
            {
                switch (reader.ReadByte())
                {
                    case StepTag:
                        var dt = reader.ReadSingle();
                        if (!float.IsFinite(dt) || dt <= 0f || dt > MaxDt)
                        {
                            throw new InvalidDataException($"Invalid timestep {dt} in step {steps.Count}.");
                        }

                        var command = ReadCommand(reader, version, out var reset);
                        FighterCommand? blue = version >= 7 && reader.ReadBoolean()
                            ? ReadCommand(reader, version, out _) : null;
                        steps.Add(new ReplayStep(new BoxingInput(command, reset, blue), dt));
                        break;
                    case ChecksumTag:
                        var index = reader.ReadInt32();
                        checksums[index] = reader.ReadUInt64();
                        break;
                    default:
                        throw new InvalidDataException($"Unknown replay record at byte {stream.Position - 1}.");
                }
            }
        }
        catch (EndOfStreamException)
        {
            // 書き込み途中で終わった最後のレコードは捨てる（それまでは完全に再現できる）。
        }

        return new ReplayData(header, steps, checksums);
    }

    /// <summary>試合の条件の JSON を読む。版 27 までの会場は、今の形（置いた物の並びと筋書き）へ直してから読む。</summary>
    internal static ReplayMatchSettings? ReadSettings(string json, int version)
    {
        var settings = JsonNode.Parse(json) as JsonObject;
        if (version < FirstGimmickVersion && settings?[nameof(ReplayMatchSettings.Venue)] is JsonObject venue)
        {
            Gimmicks.VenueGimmicks.Upgrade(venue);
        }

        return settings?.Deserialize<ReplayMatchSettings>(SettingsJsonOptions);
    }

    /// <summary>会場の仕掛けを置いた物の並びで持つ最初の版。</summary>
    private const int FirstGimmickVersion = 28;

    /// <summary>見出しの席ごとのパッケージの印（版 16 から）。壊れた記録は例外。</summary>
    private static List<Characters.FighterPackageRef>? ReadPackages(BinaryReader reader)
    {
        var count = reader.ReadInt32();
        if (count is < 0 or > Characters.FighterPackageRef.MaxSeats)
        {
            throw new InvalidDataException($"Replay fighter package count {count} is invalid (0..{Characters.FighterPackageRef.MaxSeats}).");
        }

        var list = new List<Characters.FighterPackageRef>(count);
        for (var i = 0; i < count; i++)
        {
            list.Add(new Characters.FighterPackageRef(reader.ReadInt32(), reader.ReadString(), reader.ReadString()).Validated());
        }

        return list.Count > 0 ? list : null;
    }

    public static ReplayData Read(string path)
    {
        using var file = File.OpenRead(path);
        return Read(file);
    }

    private static FighterCommand ReadCommand(BinaryReader reader, int version, out bool reset)
    {
        var command = new FighterCommand(Read3(reader), Read3(reader),
            new HandCommand(Read3(reader), reader.ReadBoolean()),
            new HandCommand(Read3(reader), reader.ReadBoolean()),
            Read3(reader));
        reset = reader.ReadBoolean();
        if (version >= 4)
        {
            command = command with
            {
                TwistBias = ReadFinite(reader),
                Left = ReadHandExtras(reader, command.Left),
                Right = ReadHandExtras(reader, command.Right),
            };
        }

        if (version >= 5)
        {
            command = command with
            {
                Left = command.Left with { Shape = ReadShape(reader) },
                Right = command.Right with { Shape = ReadShape(reader) },
                LeftLeg = ReadLeg(reader, version),
                RightLeg = ReadLeg(reader, version),
            };
        }

        if (version >= 10)
        {
            command = command with
            {
                Left = command.Left with { Tuck = ReadTuck(reader) },
                Right = command.Right with { Tuck = ReadTuck(reader) },
            };
        }

        if (version >= 11)
        {
            command = command with
            {
                Left = command.Left with { Slide = reader.ReadBoolean() },
                Right = command.Right with { Slide = reader.ReadBoolean() },
            };
        }

        if (version >= 13)
        {
            command = command with { Step = Read3(reader) };
        }

        if (version >= 18 && reader.ReadBoolean())
        {
            var stance = new FootStance(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            command = command with { Stance = stance.IsValid ? stance : throw new InvalidDataException("Replay foot stance is out of range.") };
        }

        if (version >= 31 && reader.ReadBoolean())
        {
            command = command with { Firearm = new FirearmCommand(ReadFinite(reader), reader.ReadBoolean(), reader.ReadBoolean(), ReadFinite(reader)) };
        }

        return command;
    }

    private static void Write(BinaryWriter writer, Vector3 v)
    {
        writer.Write(v.X);
        writer.Write(v.Y);
        writer.Write(v.Z);
    }

    private static void WriteHandExtras(BinaryWriter writer, HandCommand hand)
    {
        writer.Write(hand.Spring);
        writer.Write(hand.LetGo);
        writer.Write(hand.Orientation.HasValue);
        if (hand.Orientation is { } q)
        {
            writer.Write(q.X);
            writer.Write(q.Y);
            writer.Write(q.Z);
            writer.Write(q.W);
        }
    }

    private static void WriteLeg(BinaryWriter writer, LegCommand? leg)
    {
        writer.Write(leg.HasValue);
        if (leg is not { } value)
        {
            return;
        }

        Write(writer, value.TargetLocal);
        writer.Write(value.KneeTargetLocal.HasValue);
        if (value.KneeTargetLocal is { } knee)
        {
            Write(writer, knee);
        }

        writer.Write(value.Orientation.HasValue);
        if (value.Orientation is { } q)
        {
            writer.Write(q.X);
            writer.Write(q.Y);
            writer.Write(q.Z);
            writer.Write(q.W);
        }

        writer.Write(value.Spring);
        // 版 12: 膝の制御（膝の位置・ねじり・曲げ。それぞれ null = なし / フリー）。
        writer.Write(value.KneeLocal.HasValue);
        if (value.KneeLocal is { } kneeLocal)
        {
            Write(writer, kneeLocal);
        }

        writer.Write(value.KneeTwist.HasValue);
        if (value.KneeTwist is { } twist)
        {
            writer.Write(twist);
        }

        writer.Write(value.KneeBend.HasValue);
        if (value.KneeBend is { } bend)
        {
            writer.Write(bend);
        }

        // 版 14: 足の点（足首・かかと）。
        writer.Write((int)value.Point);
    }

    private static HandShape ReadShape(BinaryReader reader)
    {
        var shape = (HandShape)reader.ReadInt32();
        return Enum.IsDefined(shape) ? shape : throw new InvalidDataException("記録の手の形が不正です。");
    }

    private static LegCommand? ReadLeg(BinaryReader reader, int version)
    {
        if (!reader.ReadBoolean())
        {
            return null;
        }

        var target = Read3(reader);
        Vector3? knee = reader.ReadBoolean() ? Read3(reader) : null;
        Quaternion? orientation = null;
        if (reader.ReadBoolean())
        {
            var q = new Quaternion(ReadFinite(reader), ReadFinite(reader), ReadFinite(reader), ReadFinite(reader));
            if (MathF.Abs(q.LengthSquared() - 1f) > 0.01f)
            {
                throw new InvalidDataException("脚の向きは単位クォータニオンで指定してください。");
            }

            orientation = q;
        }

        var spring = ReadFinite(reader);
        if (spring is < 0f or > 1f)
        {
            throw new InvalidDataException("脚のバネ伝達は 0..1 で指定してください。");
        }

        Vector3? kneeLocal = null;
        float? kneeTwist = null;
        float? kneeBend = null;
        if (version >= 12)
        {
            kneeLocal = reader.ReadBoolean() ? Read3(reader) : null;
            kneeTwist = reader.ReadBoolean() ? ReadFinite(reader) : null;
            kneeBend = reader.ReadBoolean() ? ReadFinite(reader) : null;
        }

        var point = FootPoint.Ankle;
        if (version >= 14)
        {
            point = (FootPoint)reader.ReadInt32();
            if (!Enum.IsDefined(point))
            {
                throw new InvalidDataException("脚の足の点が不正です。");
            }
        }

        return new LegCommand(target, knee, orientation, spring, kneeLocal, kneeTwist, kneeBend, point);
    }

    private static float ReadTuck(BinaryReader reader)
    {
        var tuck = ReadFinite(reader);
        return tuck is >= 0f and <= 1f ? tuck : throw new InvalidDataException("肘の締めは 0..1 で指定してください。");
    }

    private static HandCommand ReadHandExtras(BinaryReader reader, HandCommand hand)
    {
        var spring = ReadFinite(reader);
        if (spring is < 0f or > 1f)
        {
            throw new InvalidDataException("拳へのバネ伝達は 0..1 で指定してください。");
        }

        var letGo = reader.ReadBoolean();
        Quaternion? orientation = null;
        if (reader.ReadBoolean())
        {
            var q = new Quaternion(ReadFinite(reader), ReadFinite(reader), ReadFinite(reader), ReadFinite(reader));
            if (MathF.Abs(q.LengthSquared() - 1f) > 0.01f)
            {
                throw new InvalidDataException("武器の向きは単位クォータニオンで指定してください。");
            }

            orientation = q;
        }

        return hand with { Spring = spring, LetGo = letGo, Orientation = orientation };
    }

    private static float ReadFinite(BinaryReader reader)
    {
        var value = reader.ReadSingle();
        return float.IsFinite(value) ? value : throw new InvalidDataException("記録に有限でない指令が含まれています。");
    }

    private static Vector3 Read3(BinaryReader reader)
    {
        var v = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        return float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z)
            ? v
            : throw new InvalidDataException($"Non-finite input value {v} at byte {reader.BaseStream.Position - 12}.");
    }
}
