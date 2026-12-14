using Baseball.Models;

namespace Baseball.Services;

public static class DataValidation
{
    public static void Players(List<Player> items)
    {
        if (items.Any(p => p is null) || items.Select(p => p.Id).Distinct().Count() != items.Count)
            throw new InvalidDataException("球員資料有空值或重複識別碼。");
        // 背號在同一隊內不可重複；未分隊的球員（主控台版）TeamName 皆為空字串，等同整個球員庫不可重複。
        if (items.Select(p => (p.TeamName, p.Number)).Distinct().Count() != items.Count)
            throw new InvalidDataException("同一隊的背號不可重複。");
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
                || r.Batting.Count < 18 || r.Batting.Any(s => s is null)
                || r.Batting.Select(s => s.PlayerId).Distinct().Count() != r.Batting.Count)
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
            // 每隊至少九人；有代打上場時會更多。
            if (r.Batting.Count(s => s.TeamName == r.AwayTeam) < 9 || r.Batting.Count(s => s.TeamName == r.HomeTeam) < 9
                || r.Batting.Where(s => s.TeamName == r.AwayTeam).Sum(s => s.Runs) != r.AwayScore
                || r.Batting.Where(s => s.TeamName == r.HomeTeam).Sum(s => s.Runs) != r.HomeScore)
                throw new InvalidDataException("球員得分與隊伍比分不符。");
        }
    }
}
