using BaseballMidterm.Models;

namespace BaseballMidterm.Services;

public static class DataValidation
{
    public static void Players(List<Player> items)
    {
        if (items.Any(p => p is null) || items.Select(p => p.Id).Distinct().Count() != items.Count)
            throw new InvalidDataException("球員資料有空值或重複識別碼。");
        if (items.Select(p => p.Number).Distinct().Count() != items.Count)
            throw new InvalidDataException("期中版球員庫的背號不可重複。");
    }

    public static void Records(List<GameRecord> items)
    {
        if (items.Any(r => r is null) || items.Select(r => r.Id).Distinct().Count() != items.Count)
            throw new InvalidDataException("比賽資料有空值或重複識別碼。");
        foreach (var r in items)
        {
            if (r.Id == Guid.Empty || r.PlayedAt == default || string.IsNullOrWhiteSpace(r.AwayTeam)
                || string.IsNullOrWhiteSpace(r.HomeTeam) || r.AwayTeam == r.HomeTeam
                || r.AwayScore < 0 || r.HomeScore < 0 || r.ScheduledInnings is < 1 or > 9
                || string.IsNullOrWhiteSpace(r.Result) || r.Batting is null || r.Events is null
                || r.Batting.Count != 18 || r.Batting.Any(s => s is null)
                || r.Batting.Select(s => s.PlayerId).Distinct().Count() != 18)
                throw new InvalidDataException("比賽紀錄欄位不完整。");
            foreach (var s in r.Batting)
            {
                if (s.PlayerId == Guid.Empty || string.IsNullOrWhiteSpace(s.PlayerName)
                    || (s.TeamName != r.AwayTeam && s.TeamName != r.HomeTeam)
                    || s.AtBats < 0 || s.Hits < 0 || s.Hits > s.AtBats || s.HomeRuns < 0
                    || s.HomeRuns > s.Hits || s.Walks < 0 || s.Strikeouts < 0
                    || s.Strikeouts > s.AtBats - s.Hits || s.Runs < 0 || s.RunsBattedIn < 0)
                    throw new InvalidDataException("球員比賽數據不合理。");
            }
            if (r.Batting.Count(s => s.TeamName == r.AwayTeam) != 9
                || r.Batting.Where(s => s.TeamName == r.AwayTeam).Sum(s => s.Runs) != r.AwayScore
                || r.Batting.Where(s => s.TeamName == r.HomeTeam).Sum(s => s.Runs) != r.HomeScore)
                throw new InvalidDataException("球員得分與隊伍比分不符。");
        }
    }
}
