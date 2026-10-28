using BaseballMidterm.Models;

namespace BaseballMidterm.Services;

public enum PlayEvent { Ball, Strike, Foul, Single, Double, Triple, HomeRun, GroundOut, FlyOut }

// 純比賽邏輯，不依賴 Console、檔案或音效，可供期末 WinForms 重用。
public sealed class GameEngine
{
    private readonly Team[] teams;
    private readonly int[] nextBatter = new int[2];
    private readonly Player?[] bases = new Player?[3];
    private readonly Dictionary<Guid, BattingLine> batting;
    private readonly List<string> events = [];
    private readonly Guid id = Guid.NewGuid();
    private readonly DateTimeOffset startedAt = DateTimeOffset.Now;

    public int ScheduledInnings { get; }
    public int Inning { get; private set; } = 1;
    public bool IsTop { get; private set; } = true;
    public int Outs { get; private set; }
    public int Balls { get; private set; }
    public int Strikes { get; private set; }
    public int AwayScore { get; private set; }
    public int HomeScore { get; private set; }
    public bool IsFinished { get; private set; }
    public Team AwayTeam => teams[0];
    public Team HomeTeam => teams[1];
    public Player CurrentBatter => teams[IsTop ? 0 : 1].Lineup[nextBatter[IsTop ? 0 : 1]];
    public IReadOnlyList<Player?> Bases => Array.AsReadOnly(bases);
    public string Result => !IsFinished ? "進行中" : AwayScore == HomeScore ? "和局" :
        $"{(AwayScore > HomeScore ? AwayTeam.Name : HomeTeam.Name)}獲勝";

    public GameEngine(Team away, Team home, int innings = 3)
    {
        if (innings is < 1 or > 9) throw new ArgumentException("局數須介於 1～9。");
        if (away.Name == home.Name) throw new ArgumentException("兩隊名稱不可相同。");
        if (away.Lineup.Select(p => p.Id).Intersect(home.Lineup.Select(p => p.Id)).Any())
            throw new ArgumentException("同一位球員不可同時加入兩隊。");
        teams = [away, home];
        ScheduledInnings = innings;
        batting = teams.SelectMany(t => t.Lineup.Select(p => new BattingLine
        {
            PlayerId = p.Id, PlayerName = p.Name, TeamName = t.Name
        })).ToDictionary(s => s.PlayerId);
    }

    public string Apply(PlayEvent play)
    {
        if (IsFinished) throw new InvalidOperationException("比賽已結束，不能繼續輸入事件。");
        if (!Enum.IsDefined(play)) throw new ArgumentException("未知的比賽事件。");
        string prefix = $"{Inning}局{(IsTop ? "上" : "下")} {CurrentBatter.Name}：";
        var stat = batting[CurrentBatter.Id];
        string message;
        switch (play)
        {
            case PlayEvent.Ball:
                Balls++;
                message = $"壞球（{Balls} 壞球、{Strikes} 好球）";
                if (Balls == 4)
                {
                    stat.Walks++;
                    ForceWalk(stat);
                    message = "四壞球保送";
                    EndPlateAppearance();
                }
                break;
            case PlayEvent.Strike:
                Strikes++;
                message = $"好球（{Balls} 壞球、{Strikes} 好球）";
                if (Strikes == 3)
                {
                    stat.Strikeouts++;
                    stat.AtBats++;
                    Outs++;
                    message = "三振出局";
                    EndPlateAppearance();
                }
                break;
            case PlayEvent.Foul:
                if (Strikes < 2) Strikes++;
                message = $"界外球（{Balls} 壞球、{Strikes} 好球）";
                break;
            case PlayEvent.GroundOut:
            case PlayEvent.FlyOut:
                stat.AtBats++;
                Outs++;
                message = play == PlayEvent.GroundOut ? "滾地球出局，跑者留壘" : "飛球接殺，跑者留壘";
                EndPlateAppearance();
                break;
            default:
                int distance = play switch
                {
                    PlayEvent.Single => 1, PlayEvent.Double => 2, PlayEvent.Triple => 3, _ => 4
                };
                stat.AtBats++;
                stat.Hits++;
                if (distance == 4) stat.HomeRuns++;
                Hit(distance, stat);
                message = play switch
                {
                    PlayEvent.Single => "一壘安打", PlayEvent.Double => "二壘安打",
                    PlayEvent.Triple => "三壘安打", _ => "全壘打"
                };
                EndPlateAppearance();
                break;
        }
        string entry = $"{prefix}{message}｜{AwayTeam.Name} {AwayScore}：{HomeScore} {HomeTeam.Name}";
        events.Add(entry);
        return entry + (IsFinished ? $"\n比賽結束：{Result}" : "");
    }

    private void Score(Player runner, BattingLine batter)
    {
        if (IsTop) AwayScore++; else HomeScore++;
        batting[runner.Id].Runs++;
        batter.RunsBattedIn++;
    }

    private void ForceWalk(BattingLine batter)
    {
        // 只推進被迫移動的跑者；一壘沒人時，二、三壘跑者不移動。
        if (bases[0] is not null)
        {
            if (bases[1] is not null)
            {
                if (bases[2] is Player third) Score(third, batter);
                bases[2] = bases[1];
            }
            bases[1] = bases[0];
        }
        bases[0] = CurrentBatter;
    }

    private void Hit(int distance, BattingLine batter)
    {
        // 教學版：所有跑者按安打壘數前進，不模擬守備失誤與額外搶壘。
        bool walkOffPossible = !IsTop && Inning == ScheduledInnings;
        for (int i = 2; i >= 0; i--)
        {
            if (bases[i] is not Player runner) continue;
            bases[i] = null;
            if (i + distance >= 3) Score(runner, batter);
            else bases[i + distance] = runner;
            // 再見安打在致勝分回壘後停止；全壘打需計入所有得分。
            if (distance < 4 && walkOffPossible && HomeScore > AwayScore) return;
        }
        if (distance == 4) Score(CurrentBatter, batter);
        else bases[distance - 1] = CurrentBatter;
    }

    private void EndPlateAppearance()
    {
        int side = IsTop ? 0 : 1;
        nextBatter[side] = (nextBatter[side] + 1) % 9;
        Balls = Strikes = 0;
        if (!IsTop && Inning == ScheduledInnings && HomeScore > AwayScore)
        {
            IsFinished = true;
            return;
        }
        if (Outs < 3) return;
        if (Inning == ScheduledInnings && (!IsTop || HomeScore > AwayScore))
        {
            IsFinished = true;
            return;
        }
        Outs = 0;
        Array.Clear(bases);
        if (IsTop) IsTop = false;
        else { IsTop = true; Inning++; }
    }

    public GameRecord CreateRecord()
    {
        if (!IsFinished) throw new InvalidOperationException("完成比賽後才可建立正式紀錄。");
        return new GameRecord
        {
            Id = id, PlayedAt = startedAt, AwayTeam = AwayTeam.Name, HomeTeam = HomeTeam.Name,
            AwayScore = AwayScore, HomeScore = HomeScore, ScheduledInnings = ScheduledInnings,
            Result = Result, Batting = batting.Values.Select(s => s.Copy()).ToList(),
            Events = [.. events]
        };
    }
}
