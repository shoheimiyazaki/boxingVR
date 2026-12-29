using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Replay;

/// <summary>
/// 操作元以外の、試合開始時の条件。<c>RedBotStyleJson</c>（赤がボットのとき）・<c>PlayerStyleJson</c>（人が操る赤の意図の解釈に使う）は、
/// 名簿のキャラクターなら教育を重ねた解決済みのスタイルの全体（名簿のファイルが後で変わっても同じ試合を再生するため）。青は見出しの <c>CpuStyleJson</c>。
/// <c>PlayerStyleJson</c> は版 8 から（無い記録は null: 今までの決め方）。<c>PlayerWeaponStyleJson</c>・<c>CpuWeaponStyleJson</c> は版 9 から
/// （握る武器のボットの判断の値の解決済み JSON。無い記録は null: その武器の組み込みの教科書）。
/// <c>Others</c> はバトルロイヤルの追加の席、<c>Teams</c> は席ごとのチーム（無い記録は null: 全員が敵）、<c>BreakActions</c> は休みの動作をするか（無い記録は true: 今までの既定。2026-11-25 まで書いていなかったので、休みの動作を切った試合は休みで再生がずれた）。
/// <c>PlayerFaceSpec</c>・<c>CpuFaceSpec</c> は顔の層の形（名簿のキャラの顔。顔の層は当たりの形なので、再生も同じ顔で作る）。無い記録は null: 見た目と名前から決める顔。
/// <c>Venue</c> は会場の定義の全体（版 18 から。部品の当たりは試合の形なので、会場のファイルが後で変わっても同じ試合を再生するため丸ごと持つ）。無い記録は null: 部品の無い今までの部屋とリング。
/// <c>PlayerOffWeapon</c>・<c>CpuOffWeapon</c> は二刀流の左手の武器（版 35 から。無い記録は無し）。
/// <c>Armor</c> は両者の防具（版 30 から。無い記録は無し）。
/// <c>CustomWeapons</c> はファイルから作った武器の中身（版 26 から。武器の形は試合の形なので、パッケージが手元に無くても同じ試合を再生するため丸ごと持つ）。無い記録は null。
/// </summary>
public sealed record ReplayMatchSettings(
    WeaponKind? CpuWeapon, WeaponKind? PlayerWeapon, bool CpuTwoHanded, bool PlayerTwoHanded,
    bool VoxelGloves, HandWear PlayerWear, HandWear CpuWear, string? PlayerName,
    RingLayout? Ring, BodyBuild? PlayerBody, BodyBuild? CpuBody, FaceParts? PlayerFace, FaceParts? CpuFace,
    MatchRules? Rules, bool ExternalBlue = false, string? RedBotStyleJson = null, bool UseWeaponBots = false,
    FaceLook? PlayerLook = null, FaceLook? CpuLook = null, string? PlayerLabel = null, string? CpuLabel = null, bool Referee = true,
    string? PlayerStyleJson = null, string? PlayerWeaponStyleJson = null, string? CpuWeaponStyleJson = null, float SettleSeconds = 0f,
    FaceSpec? PlayerFaceSpec = null, FaceSpec? CpuFaceSpec = null, IReadOnlyList<ReplayEntrant>? Others = null, bool BreakActions = true, IReadOnlyList<int>? Teams = null,
    string? RedControlStyleJson = null, string? CpuControlStyleJson = null, Venues.Venue? Venue = null, IReadOnlyList<WeaponSource>? CustomWeapons = null,
    ArmorKind Armor = ArmorKind.None, WeaponKind? PlayerOffWeapon = null, WeaponKind? CpuOffWeapon = null)
{
    /// <summary>記録できるバトルロイヤルの追加の席の上限（壊れた記録で何百人も作らない）。</summary>
    public const int MaxOthers = 14;

    public static ReplayMatchSettings From(BoxingCorners corners, MatchRules? rules) => corners.PlayerWounds is not null || corners.CpuWounds is not null
        ? throw new NotSupportedException("前の試合の欠損を持ち越した試合は、まだ記録できません（docs/DEBT.md「持ち越す欠損」）。")
        : new(
        corners.CpuWeapon, corners.PlayerWeapon, corners.CpuTwoHanded, corners.PlayerTwoHanded,
        corners.VoxelGloves, corners.PlayerWear, corners.CpuWear, corners.PlayerName, corners.Ring,
        corners.PlayerBody, corners.CpuBody, corners.PlayerFace, corners.CpuFace, rules, corners.ExternalBlue, corners.RedBotStyle?.ToJson(), corners.UseWeaponBots,
        corners.PlayerLook, corners.CpuLook, corners.PlayerLabel, corners.CpuLabel, corners.Referee, corners.PlayerStyle?.ToJson(),
        corners.PlayerWeaponStyle?.ToJson(), corners.CpuWeaponStyle?.ToJson(), corners.SettleSeconds, corners.PlayerFaceSpec, corners.CpuFaceSpec,
        corners.Others is { Count: > 0 } others ? [.. others.Select(ReplayEntrant.From)] : null, corners.BreakActions, corners.Teams,
        corners.RedBotStyle is null && corners.Player is not null ? corners.RedControlStyle?.ToJson() : null,
        corners.CpuStyleJson is null ? corners.CpuControlStyle?.ToJson() : null, corners.Venue,
        CustomWeaponsOf(corners), corners.Armor, corners.PlayerOffWeapon, corners.CpuOffWeapon);

    /// <summary>この試合で握るオリジナルの武器の中身（同じ武器は 1 つ。無ければ null）。</summary>
    private static List<WeaponSource>? CustomWeaponsOf(BoxingCorners corners)
    {
        var held = new[] { corners.PlayerWeapon, corners.CpuWeapon, corners.PlayerOffWeapon, corners.CpuOffWeapon }.Concat(corners.Others?.SelectMany(o => new[] { o.Weapon, o.OffWeapon }) ?? []);
        var made = held.OfType<WeaponKind>().Distinct().Select(WeaponDesign.Find).OfType<WeaponDesign>().Select(d => d.Source).ToList();
        return made.Count > 0 ? made : null;
    }

    /// <summary>記録が持つオリジナルの武器を登録する（種類の番号は中身のハッシュなので、記録の番号と一致する）。壊れた中身は例外。</summary>
    private void RegisterWeapons()
    {
        if (CustomWeapons is { Count: > 2 * (MaxOthers + 2) })
        {
            throw new ArgumentException($"記録の武器は {2 * (MaxOthers + 2)} 個まで。");
        }

        foreach (var source in CustomWeapons ?? [])
        {
            try
            {
                _ = WeaponDesign.Load(source);
            }
            catch (InvalidDataException e)
            {
                throw new ArgumentException($"記録の武器を作れません: {e.Message}", e);
            }
        }
    }

    /// <summary>画面の名前の検証: あるなら空でなく、32 文字まで、制御文字なし（壊れた記録を画面に出さない）。</summary>
    private static void ValidateLabel(string? label, string field)
    {
        if (label is not null && (label.Length is 0 or > 32 || label.Any(char.IsControl)))
        {
            throw new ArgumentException($"{field} は 1〜32 文字の制御文字なしで指定してください。", field);
        }
    }

    public BoxingCorners Apply(BoxingCorners corners)
    {
        RegisterWeapons();
        if (!Enum.IsDefined(PlayerWear) || !Enum.IsDefined(CpuWear)
            || (CpuWeapon is { } cpu && !WeaponDesign.IsKnown(cpu))
            || (PlayerWeapon is { } player && !WeaponDesign.IsKnown(player))
            || (CpuOffWeapon is { } cpuOff && !WeaponDesign.IsKnown(cpuOff))
            || (PlayerOffWeapon is { } playerOff && !WeaponDesign.IsKnown(playerOff)))
        {
            throw new ArgumentException("Invalid equipment in replay settings.");
        }
        if (!(SettleSeconds >= 0f && SettleSeconds <= 10f))
        {
            throw new ArgumentException("SettleSeconds は 0〜10 秒で指定してください。");
        }

        _ = Ring?.Validated();
        _ = Venue?.Validated();
        Rules?.PointRules?.Validate();
        _ = Rules?.Official?.Validate();
        if (!Enum.IsDefined(Armor))
        {
            throw new ArgumentException("Invalid armor in replay settings.");
        }

        _ = PlayerBody?.Validate();
        _ = CpuBody?.Validate();
        _ = PlayerFace?.Validate();
        _ = CpuFace?.Validate();
        _ = PlayerLook?.Validate();
        _ = CpuLook?.Validate();
        _ = PlayerFaceSpec?.Validate();
        _ = CpuFaceSpec?.Validate();
        ValidateLabel(PlayerLabel, nameof(PlayerLabel));
        ValidateLabel(CpuLabel, nameof(CpuLabel));
        if (Others is { Count: > MaxOthers })
        {
            throw new ArgumentException($"バトルロイヤルの追加の席は {MaxOthers} 人まで。");
        }

        var others = Others is { Count: > 0 } list ? list.Select(e => e.ToEntrant()).ToList() : null;
        // ボット同士の試合で RedBotStyle・CpuStyleJson を持たない操作元（名簿のリーグ・ファイターキット）: 記録した同じスタイルの BotCatalog.Bot で作り直す（版 17 から）。
        if (RedControlStyleJson is { } redControl)
        {
            var style = Bots.BotStyle.FromJson(redControl);
            corners = corners with { Player = seed => Bots.BotCatalog.Bot(style, seed), RedControlStyle = style };
        }

        if (CpuControlStyleJson is { } cpuControl)
        {
            var style = Bots.BotStyle.FromJson(cpuControl);
            corners = corners with { Cpu = seed => Bots.BotCatalog.Bot(style, seed), CpuControlStyle = style };
        }

        return corners with { Others = others, BreakActions = BreakActions, Teams = Teams is { Count: > 0 } t ? [.. t] : null, CpuWeapon = CpuWeapon, PlayerWeapon = PlayerWeapon, CpuTwoHanded = CpuTwoHanded,
            PlayerTwoHanded = PlayerTwoHanded, VoxelGloves = VoxelGloves, PlayerWear = PlayerWear, CpuWear = CpuWear,
            PlayerName = PlayerName, Ring = Ring, PlayerBody = PlayerBody, CpuBody = CpuBody,
            PlayerFace = PlayerFace, CpuFace = CpuFace, ExternalBlue = ExternalBlue,
            PlayerLook = PlayerLook, CpuLook = CpuLook, PlayerLabel = PlayerLabel, CpuLabel = CpuLabel, Referee = Referee,
            UseWeaponBots = UseWeaponBots, RedBotStyle = RedBotStyleJson is { } json ? Bots.BotStyle.FromJson(json) : null,
            PlayerStyle = PlayerStyleJson is { } playerJson ? Bots.BotStyle.FromJson(playerJson) : null,
            PlayerWeaponStyle = PlayerWeaponStyleJson is { } playerWeapon ? Bots.WeaponStyle.FromJson(playerWeapon) : null,
            CpuWeaponStyle = CpuWeaponStyleJson is { } cpuWeapon ? Bots.WeaponStyle.FromJson(cpuWeapon) : null,
            SettleSeconds = SettleSeconds, PlayerFaceSpec = PlayerFaceSpec, CpuFaceSpec = CpuFaceSpec, Venue = Venue, Armor = Armor, PlayerOffWeapon = PlayerOffWeapon, CpuOffWeapon = CpuOffWeapon };
    }
}
