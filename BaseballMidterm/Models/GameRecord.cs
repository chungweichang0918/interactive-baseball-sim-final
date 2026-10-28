namespace BaseballMidterm.Models;

public sealed class BattingLine
{
    public Guid PlayerId { get; set; }
    public string PlayerName { get; set; } = "";
    public string TeamName { get; set; } = "";
    public int AtBats { get; set; }
    public int Hits { get; set; }
    public int HomeRuns { get; set; }
    public int Walks { get; set; }
    public int Strikeouts { get; set; }
    public int Runs { get; set; }
    public int RunsBattedIn { get; set; }
    public double Average => AtBats == 0 ? 0 : (double)Hits / AtBats;

    public BattingLine Copy() => (BattingLine)MemberwiseClone();
}

public sealed class GameRecord
{
    public Guid Id { get; set; }
    public DateTimeOffset PlayedAt { get; set; }
    public string AwayTeam { get; set; } = "";
    public string HomeTeam { get; set; } = "";
    public int AwayScore { get; set; }
    public int HomeScore { get; set; }
    public int ScheduledInnings { get; set; }
    public string Result { get; set; } = "";
    public List<BattingLine> Batting { get; set; } = [];
    public List<string> Events { get; set; } = [];
}
