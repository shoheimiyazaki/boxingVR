using System.Globalization;
using MiniRing.Arena.Campaign;
using MiniRing.Arena.Circuit;
using MiniRing.Characters;

namespace MiniRing.Arena.Ranking;

/// <summary>
/// <c>rankleague climb</c>: ゲームの「ランキング挑戦」を描画なしで続けて回す（鍛えたファイターがどこまで勝ち抜けるかを早く知る）。
/// 相手・席・決まりはゲームと同じ（<see cref="RankingClimb"/>・中継の決まり）。挑むのは届く席の一番上から始め、勝てない試合が続くと一つずつ下の席へ下げる（<see cref="CampaignCareer.SetbacksIn"/>）。
/// </summary>
internal static class ClimbCommand
{
    public static int Run(CircuitLeague league, Options o)
    {
        var character = Fighter(o.Get("fighter") ?? throw new ArgumentException("--fighter に id かパッケージのフォルダを渡してください。"));
        var seed = o.Int("seed", 1, min: 0);
        var org = o.Get("division") is { } division ? league.Org.In(league.Org.Divisions.FirstOrDefault(d => d.Id == division) ?? throw new ArgumentException($"{league.Org.LogoText} に部門 {division} はありません。")) : league.Org; // 部門のある団体（WVC）で挑む部門。書かなければ本籍
        var store = o.Get("store") is { } dir ? new ClimbStore(dir) : null;
        var boxer = new CampaignBoxer(character, store?.Load(character) ?? CampaignCareer.Empty);
        for (var n = 1; n <= o.Int("bouts", 10, min: 1); n++)
        {
            var (climb, reason) = RankingClimb.Of(org, boxer);
            if (climb is null) { throw new ArgumentException($"{character.Name} は {league.Org.LogoText} に出られません: {reason}"); }
            if (climb.Seat == 0) { break; }
            var seat = Math.Min(climb.Open.Worst, climb.Open.Best + boxer.Career.SetbacksIn(climb.RankingEventId));
            var row = climb.Rows.ToList().FindIndex(r => r.Seat == seat && !r.Challenger);
            var entry = climb.Enter(row).Entry ?? throw new InvalidDataException(climb.Enter(row).Reason);
            var spec = new BoutSpec($"climb-{n}", 0, 0, "climb", climb.Division.Id, (int)(CircuitRandom.Mix((ulong)seed, (ulong)boxer.Career.Bouts.Count, CircuitRandom.Hash(entry.Opponent.Id)) & 0x7FFFFFFF) | 1,
                MatchRules.Tv.Rounds, character.Id, entry.Opponent.Id, "", "", "", "");
            var r = league.Fight(spec, character, entry.Opponent, "", MatchRules.Tv.BreakSeconds);
            var result = r.Winner switch { "red" => BoutResult.Win, "blue" => BoutResult.Loss, _ => BoutResult.Draw };
            boxer = boxer.AfterBout(entry, result, r.Method == "KO", entry.Weapons[0]);
            store?.Save(character.Id, boxer.Career);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{n,3}  {CampaignLadder.SeatName(entry.OpponentSeat)} {entry.Opponent.Name}: {(result == BoutResult.Win ? "勝ち" : result == BoutResult.Loss ? "負け" : "引き分け")}（{r.Method} R{r.Round}）→ {CampaignLadder.SeatName(boxer.Career.SeatIn(league.Org.Id, climb.Division.Id))}  {boxer.Career.RecordText}"));
        }

        return 0;
    }

    /// <summary>挑戦者: 名簿・ユーザーのフォルダ・ランキングの選手の id か、パッケージのフォルダ。</summary>
    private static FighterCharacter Fighter(string name)
        => Directory.Exists(name) || File.Exists(name)
            ? CharacterRoster.LoadFile(name)
            : UserFighters.Load(UserFighters.Root).Fighters.FirstOrDefault(f => f.Id == name) ?? RankedPool.Find(name)
              ?? throw new ArgumentException($"ファイター '{name}' は名簿にもユーザーのフォルダ {UserFighters.Root} にもありません。");
}
