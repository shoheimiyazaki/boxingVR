using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Characters;

/// <summary>
/// 名簿のキャラクター 2 人の試合の組み立て（両コーナーの体・顔・教育を解決したボット）。対戦場（<c>miniring-arena</c> の動画・名簿のリーグ・<c>fighter check</c>）と
/// ファイターキット（<c>vgv-fighter</c>、リリースに同梱する道具）が同じ 1 か所を通る（CLAUDE.md §1.5: 同じ試合を 2 つの組み立てで書かない）。
/// 組み立ては読むだけで、試合の計算は変えない。
/// </summary>
public static class CharacterBout
{
    /// <summary>
    /// キャラのボット: 教科書に教育を重ねた解決済みのスタイル（<see cref="FighterCharacter.Resolve(string)"/>。<paramref name="opponentId"/> はこの試合の相手のキャラ id、無ければ null）。
    /// <paramref name="keepGamePlan"/> が false なら、教育の戦略の層（<c>GamePlan</c>）を外す。
    /// </summary>
    public static Contender ContenderOf(FighterCharacter character, string? opponentId, bool keepGamePlan = true)
    {
        ArgumentNullException.ThrowIfNull(character);
        var resolved = character.Resolve(opponentId);
        var style = keepGamePlan ? resolved : resolved with { GamePlan = null };
        return new Contender(style.Name, seed => BotCatalog.Bot(style, seed));
    }

    /// <summary>
    /// 試合の両コーナー。<paramref name="redControl"/> が null なら赤は外の入力（意図操作の台本）で動かす。
    /// 武器を持たせた試合は、ゲームと同じ道（UseWeaponBots: 刀・ロングソードは武器の型の剣士）で組む。試合はコーナーから始める。
    /// </summary>
    public static BoxingCorners Corners(Contender red, Contender blue, int seed, HandWear redWear, HandWear blueWear,
        WeaponKind? redWeapon, WeaponKind? blueWeapon, ControlFactory blueControl, ControlFactory? redControl, bool referee = true)
    {
        ArgumentNullException.ThrowIfNull(red);
        ArgumentNullException.ThrowIfNull(blue);
        return new BoxingCorners(blue.Name, blueControl, redControl,
            CpuStyleJson: redControl is not null ? null : (blue.Create(seed) as BoxerBot)?.Style.ToJson(),
            PlayerWear: redWear, CpuWear: blueWear, PlayerName: red.Name,
            PlayerBody: red.Build, CpuBody: blue.Build, PlayerFace: red.Face, CpuFace: blue.Face,
            CpuWeapon: blueWeapon, PlayerWeapon: redWeapon, CpuTwoHanded: WeaponCatalog.TwoHanded(blueWeapon), PlayerTwoHanded: WeaponCatalog.TwoHanded(redWeapon),
            RedBotStyle: redWeapon is null && blueWeapon is null ? null : (red.Create(seed) as BoxerBot)?.Style ?? BotCatalog.Style("champion"),
            UseWeaponBots: redWeapon is not null || blueWeapon is not null, Referee: referee).StartingAtCorners(); // 試合はコーナーから（動画・テレビ中継・名簿のリーグ）
    }

    /// <summary>名簿のキャラクターは、体格・顔・表示名をそのキャラクターの値にする（ボットの性格はスタイル）。パッケージの印も席ごとに付ける。</summary>
    public static BoxingCorners WithCharacters(BoxingCorners corners, FighterCharacter? red, FighterCharacter? blue)
    {
        ArgumentNullException.ThrowIfNull(corners);
        corners = red is null && blue is null ? corners : corners with { Packages = FighterPackageRef.Seats(red, blue) };
        (red, blue) = FighterCharacter.Told(red, blue);
        corners = red is null ? corners : corners with { PlayerTwoHanded = corners.PlayerTwoHanded && !red.OneHanded, PlayerOffWeapon = red.OffWeapon, PlayerBody = red.Build, PlayerFace = red.Look.Parts, PlayerLook = red.Look, PlayerFaceSpec = red.Face, PlayerLabel = red.HudName, PlayerStyle = red.Resolve(blue?.Id), PlayerWeaponStyle = red.WeaponStyle, PlayerScript = red.MindScript, PlayerMindParams = red.MindParams };
        return blue is null ? corners : corners with { CpuTwoHanded = corners.CpuTwoHanded && !blue.OneHanded, CpuOffWeapon = blue.OffWeapon, CpuBody = blue.Build, CpuFace = blue.Look.Parts, CpuLook = blue.Look, CpuFaceSpec = blue.Face, CpuLabel = blue.HudName, CpuWeaponStyle = blue.WeaponStyle, CpuScript = blue.MindScript, CpuMindParams = blue.MindParams };
    }

    /// <summary>
    /// 2 人のボット同士の試合のコーナー（名簿のリーグ <c>rosterleague</c> と同じ組み立て。同じ種なら同じ試合）。
    /// 操作元は試合の中で作られる（武器のボットはゲームが作る）ので、数えるときは <see cref="BoxingGame.PlayerControl"/>・<see cref="BoxingGame.CpuControl"/> を読む。
    /// </summary>
    public static BoxingCorners For(FighterCharacter red, FighterCharacter blue, int seed, bool referee = true)
    {
        ArgumentNullException.ThrowIfNull(red);
        ArgumentNullException.ThrowIfNull(blue);
        // 相手はキャラそのもので引く（名簿にいないユーザーのパッケージでも、相手の得意な間合いの表を同じく入れる。組み込み同士なら id で引くのと同じ）
        var redStyle = red.Resolve(blue);
        var blueStyle = blue.Resolve(red);
        var redContender = new Contender(redStyle.Name, s => BotCatalog.Bot(redStyle, s));
        var blueContender = new Contender(blueStyle.Name, s => BotCatalog.Bot(blueStyle, s));
        var corners = Corners(redContender, blueContender, seed, red.Wear, blue.Wear, red.Weapon, blue.Weapon,
            s => blueContender.Create(s), s => redContender.Create(s), referee);
        // 記録のための印（試合は読まない）: 両方の操作元は BotCatalog.Bot(解決したスタイル)。記録から同じボットを作り直せる。
        return WithCharacters(corners, red, blue) with
        {
            PlayerStyle = redStyle,
            RedControlStyle = redStyle,
            CpuControlStyle = corners.CpuStyleJson is null ? blueStyle : null,
        };
    }
}
