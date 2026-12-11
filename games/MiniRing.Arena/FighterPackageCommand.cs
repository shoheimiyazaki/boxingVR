using System.Globalization;
using MiniRing.Characters;

namespace MiniRing.Arena;

/// <summary>
/// <c>fighter</c> のコマンド（ファイターのパッケージ、docs/plans/FIGHTER_PACKAGE_DESIGN.md）。今は <c>check</c> だけ（段 P0 の最初の版）:
/// <list type="number">
/// <item>形（スキーマ）を確かめて読む: 目録・予約のフォルダ・値の範囲・教科書・教育・入力元（<see cref="CharacterRoster"/> と同じ検証）。</item>
/// <item>短い試合を 1 本、描かずに回して例外が出ないことを確かめる。</item>
/// <item>まとめを出す（id・形式・ハッシュ・教科書・入力元・体・教育・試合の結果）。</item>
/// </list>
/// ドリルでの確かめ（届き・自傷・立てるか・決定性）は後の段で足す。試合は変えない（読むだけ）。
/// </summary>
internal static class FighterPackageCommand
{
    private const string RosterDir = "games/MiniRing/Characters/roster";

    public static int Run(string[] argv)
    {
        if (argv.Length < 2 || argv[0] != "check")
        {
            throw new ArgumentException("fighter check <id | パッケージのフォルダ | <id>.json> [--vs <id>] [--seconds 10] [--seed 1] と書いてください。");
        }

        var o = Options.Parse(argv[2..], "vs", "seconds", "seed");
        return Check(argv[1], o.Get("vs"), o.Float("seconds", 10f, min: 1f), o.Int("seed", 1));
    }

    private static int Check(string target, string? vs, float seconds, int seed)
    {
        Console.WriteLine($"fighter check {target}");
        FighterCharacter character;
        try
        {
            character = Load(target);
        }
        catch (Exception e) when (e is InvalidDataException or IOException or ArgumentException or InvalidOperationException or UnauthorizedAccessException)
        {
            Console.WriteLine($"  NG 読み込み: {e.Message}");
            return 1;
        }

        Console.WriteLine("  OK 読み込み（形・値の範囲・教科書・教育・入力元）");
        PrintSummary(character);
        // 相手: --vs の id、無ければ名簿の並びで最初の別の人（キャラ名をコードに書かない: CLAUDE.md §1.8）
        var opponent = vs is null ? CharacterRoster.All.First(c => c.Id != character.Id) : CharacterRoster.Find(vs);
        if (opponent is null)
        {
            Console.WriteLine($"  NG 相手 '{vs}' は名簿にいません。");
            return 1;
        }

        try
        {
            var outcome = RosterLeague.RunBout(character, opponent, seed, seconds, referee: true);
            var winner = outcome.Winner switch { > 0 => character.Id, < 0 => opponent.Id, _ => "引き分け" };
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"  OK 試合 {character.Id} 対 {opponent.Id}（{seconds:0.#} 秒・種 {seed}・{outcome.Seconds:0.0} 秒で回した）: 勝ち {winner}、" +
                $"当てた {outcome.RedTally.HitsDealt} / {outcome.BlueTally.HitsDealt}、与えた量 {outcome.RedTally.DamageDealt:0.#} / {outcome.BlueTally.DamageDealt:0.#}、" +
                $"ダウン {outcome.RedTally.Knockdowns} / {outcome.BlueTally.Knockdowns}"));
        }
        catch (Exception e)
        {
            Console.WriteLine($"  NG 試合 {character.Id} 対 {opponent.Id}: {e.GetType().Name}: {e.Message}");
            Console.WriteLine(e.StackTrace);
            return 1;
        }

        Console.WriteLine("  合格（段 P0 の確かめ。ドリルの確かめは後の段）");
        return 0;
    }

    /// <summary>
    /// id ならディスクの名簿のパッケージ（リポジトリの根で動かしたとき。ビルドし直す前の変更も確かめる）、無ければ組み込みの名簿。
    /// パスならそのフォルダ・目録・1 つのファイル。
    /// </summary>
    private static FighterCharacter Load(string target)
    {
        if (Directory.Exists(target) || target.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            return CharacterRoster.ReadForCheck(target);
        }

        var onDisk = $"{RosterDir}/{target}";
        if (Directory.Exists(onDisk))
        {
            var fromDisk = CharacterRoster.ReadForCheck(onDisk);
            var builtIn = CharacterRoster.Find(target);
            Console.WriteLine(builtIn is null ? $"  注意: {onDisk} は組み込みの名簿にまだありません（ビルドし直すと入る）"
                : builtIn.PackageHash != fromDisk.PackageHash ? $"  注意: {onDisk} は組み込みの物と違います（ビルドし直すと入る）"
                : $"  ディスクの {onDisk} は組み込みの物と同じ");
            return fromDisk;
        }

        return CharacterRoster.Get(target);
    }

    private static void PrintSummary(FighterCharacter c)
    {
        var b = c.Build;
        var e = c.Education;
        Console.WriteLine($"  id {c.Id}（{c.Name}・{c.Country.Name}・{c.Org}）");
        Console.WriteLine($"  形式 {FighterPackage.Format}・ハッシュ {c.PackageHash ?? "なし"}");
        Console.WriteLine($"  教科書 {c.StyleName}・入力元 {FighterPackage.ControllerName(c.Controller)}（{(c.DeclaredController is null ? "体と教科書から自動" : "目録の mind.controller")}）");
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  体 身長 {b.Height:0.###}・腕 {b.Arms:0.###}・脚 {b.Legs:0.###}・筋肉 {b.Muscle:0.###}{(b.Plan == MiniRing.Body.BodyPlan.Quadruped ? "・四足" : "")}、" +
            $"武器 {(c.Weapon is { } w ? CharacterFile.WeaponName(w) : "なし")}・はめる物 {CharacterFile.WearName(c.Wear)}"));
        Console.WriteLine($"  教育 style の鍵 {e.Style.Count}・相手ごとの備え {e.Vs.Count}（{string.Join(", ", e.Vs.Keys.Order(StringComparer.Ordinal))}）・weaponBot {(e.WeaponBot is null ? "なし" : $"鍵 {e.WeaponBot.Count}")}、育ちの記録 {c.Record.Count}");
    }
}
