using System.Text.Json;
using Baseball.Models;
using Baseball.Services;
using Baseball.WinForms.Data;

namespace Baseball.WinForms.Game;

// 賽季裡的一場比賽。Series 大於 0 代表台灣大賽的第幾戰。
public sealed class SeasonGame
{
    public int Day { get; set; }
    public int Away { get; set; }
    public int Home { get; set; }
    public int AwayScore { get; set; } = -1;
    public int HomeScore { get; set; } = -1;
    public int Series { get; set; }
    public bool Played => AwayScore >= 0;
    public bool Involves(int team) => Away == team || Home == team;
}

public sealed class SeasonPitching
{
    public string Name { get; set; } = "";
    public int Team { get; set; }
    public int Games { get; set; }
    public int Outs { get; set; }
    public int Runs { get; set; }
    public int Strikeouts { get; set; }
    public int Walks { get; set; }
    public int Wins { get; set; }
    public int Losses { get; set; }
    public int Saves { get; set; }
    // 防禦率：每九局（27 個出局）失幾分。這裡把所有失分都算投手的責任，沒有區分非自責分。
    public double EarnedRunAverage => Outs == 0 ? 99.99 : Runs * 27.0 / Outs;
    public string Innings => $"{Outs / 3}.{Outs % 3}";
}

public sealed class SeasonBatting
{
    public string Name { get; set; } = "";
    public int Team { get; set; }
    public int Games { get; set; }
    public int AtBats { get; set; }
    public int Hits { get; set; }
    public int HomeRuns { get; set; }
    public int RunsBattedIn { get; set; }
    public double Average => AtBats == 0 ? 0 : (double)Hits / AtBats;
}

// 存檔的內容。
public sealed class SeasonState
{
    public int Year { get; set; } = 2026;
    public int PlayerTeam { get; set; }
    public int PlayInnings { get; set; } = 9;       // 親自上場時打幾局；模擬的比賽一律九局
    public int Seed { get; set; }
    public List<SeasonGame> Games { get; set; } = [];
    public Dictionary<string, SeasonBatting> Batting { get; set; } = [];
    public Dictionary<string, SeasonPitching> Pitching { get; set; } = [];
    public int[] Rotation { get; set; } = new int[6];
    public int Champion { get; set; } = -1;
    public int[] Finalists { get; set; } = [];      // 台灣大賽的兩隊，前者有主場優勢
}

public sealed record Standing(int Team, int Wins, int Losses, int Ties, double GamesBehind, string Streak)
{
    public int Games => Wins + Losses + Ties;
    public double Percentage => Wins + Losses == 0 ? 0 : (double)Wins / (Wins + Losses);
}

// 中職賽季：六隊、每隊 120 場（對每個對手 24 場，主客各半），前 60 場是上半季、後 60 場是下半季。
// 例行賽結束後由上、下半季冠軍打七戰四勝的台灣大賽；同一隊包辦兩個半季時，對手是全年勝率最高的另一隊。
// 九局打完平手會打延長賽，最多到第 12 局，還是平手才記和局。這裡沒有做季後挑戰賽。
public sealed class Season
{
    public const int Teams = 6, RegularDays = 120, HalfDays = 60;
    private readonly IReadOnlyList<Player>[] rosters;
    private readonly Random random;

    public SeasonState State { get; }
    public int PlayerTeam => State.PlayerTeam;

    public Season(SeasonState state, IReadOnlyList<Player>[] rosters)
    {
        State = state;
        this.rosters = rosters;
        random = new Random(state.Seed + state.Games.Count(g => g.Played) * 7919);
    }

    public static Season Create(int playerTeam, int playInnings, int seed, IReadOnlyList<Player>[] rosters)
    {
        var state = new SeasonState { PlayerTeam = playerTeam, PlayInnings = playInnings, Seed = seed };
        // 循環賽：固定一隊，其餘輪轉，五天打完一輪；24 輪共 120 天，每輪主客互換。
        int[] order = [0, 1, 2, 3, 4, 5];
        for (int cycle = 0; cycle < 24; cycle++)
            for (int round = 0; round < 5; round++)
            {
                int day = cycle * 5 + round + 1;
                for (int pair = 0; pair < 3; pair++)
                {
                    int a = order[pair], b = order[5 - pair];
                    bool swap = (cycle + round + pair) % 2 == 0;
                    state.Games.Add(new SeasonGame { Day = day, Away = swap ? a : b, Home = swap ? b : a });
                }
                order = [order[0], order[5], order[1], order[2], order[3], order[4]];
            }
        // 同一對戰組合主客場數要相同：把多出來的主場對調。
        for (int a = 0; a < Teams; a++)
            for (int b = a + 1; b < Teams; b++)
            {
                var meetings = state.Games.Where(g => g.Involves(a) && g.Involves(b)).ToList();
                int surplus = (meetings.Count(g => g.Home == a) - meetings.Count / 2);
                foreach (var game in meetings.Where(g => g.Home == (surplus > 0 ? a : b)).Take(Math.Abs(surplus)))
                    (game.Away, game.Home) = (game.Home, game.Away);
            }
        return new Season(state, rosters);
    }

    public string Serialize() => JsonSerializer.Serialize(State);
    public static Season? Load(string? json, IReadOnlyList<Player>[] rosters)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var state = JsonSerializer.Deserialize<SeasonState>(json);
            return state is { Games.Count: > 0 } ? new Season(state, rosters) : null;
        }
        catch (JsonException) { return null; }
    }

    public bool RegularSeasonOver => State.Games.Where(g => g.Series == 0).All(g => g.Played);
    public bool Finished => State.Champion >= 0;
    public int GamesPlayedBy(int team) => State.Games.Count(g => g.Played && g.Series == 0 && g.Involves(team));

    // 玩家球隊的下一場；沒有的話（例行賽打完又沒進台灣大賽）回傳 null。
    public SeasonGame? NextForPlayer => State.Games.Where(g => !g.Played && g.Involves(PlayerTeam)).MinBy(g => g.Day);
    public SeasonGame? NextAny => State.Games.Where(g => !g.Played).MinBy(g => g.Day);

    // half：0 全年、1 上半季、2 下半季。
    public IReadOnlyList<Standing> Standings(int half = 0)
    {
        var rows = new List<Standing>();
        for (int team = 0; team < Teams; team++)
        {
            var played = State.Games.Where(g => g.Played && g.Series == 0 && g.Involves(team)
                && (half == 0 || half == 1 == g.Day <= HalfDays)).OrderBy(g => g.Day).ToList();
            int wins = played.Count(g => Won(g, team)), ties = played.Count(g => g.AwayScore == g.HomeScore);
            string streak = "";
            for (int i = played.Count - 1, run = 0; i >= 0; i--)
            {
                string mark = played[i].AwayScore == played[i].HomeScore ? "和" : Won(played[i], team) ? "勝" : "敗";
                if (streak != "" && mark != streak[^1..]) break;
                streak = $"{++run}{mark}";
            }
            rows.Add(new Standing(team, wins, played.Count - wins - ties, ties, 0, streak));
        }
        rows = [.. rows.OrderByDescending(r => r.Percentage).ThenByDescending(r => r.Wins).ThenBy(r => r.Team)];
        var top = rows[0];
        return [.. rows.Select(r => r with { GamesBehind = ((top.Wins - r.Wins) + (r.Losses - top.Losses)) / 2.0 })];
    }

    private static bool Won(SeasonGame game, int team) =>
        game.AwayScore != game.HomeScore && (game.AwayScore > game.HomeScore) == (game.Away == team);

    public IEnumerable<SeasonBatting> AverageLeaders(int count = 5)
    {
        // 規定打席的簡化版：打數至少是球隊已賽場數的 2.5 倍。
        return State.Batting.Values.Where(b => b.AtBats >= Math.Max(10, GamesPlayedBy(b.Team) * 2.5))
            .OrderByDescending(b => b.Average).Take(count);
    }
    public IEnumerable<SeasonBatting> HomeRunLeaders(int count = 5) =>
        State.Batting.Values.Where(b => b.HomeRuns > 0).OrderByDescending(b => b.HomeRuns).ThenByDescending(b => b.RunsBattedIn).Take(count);

    // 投手排行。防禦率要投滿規定局數（球隊每賽一場要有一局）才列入。
    public IEnumerable<SeasonPitching> EraLeaders(int count = 5) =>
        State.Pitching.Values.Where(p => p.Outs >= Math.Max(15, GamesPlayedBy(p.Team) * 3))
            .OrderBy(p => p.EarnedRunAverage).Take(count);
    public IEnumerable<SeasonPitching> WinLeaders(int count = 5) =>
        State.Pitching.Values.Where(p => p.Wins > 0).OrderByDescending(p => p.Wins).ThenBy(p => p.EarnedRunAverage).Take(count);
    public IEnumerable<SeasonPitching> StrikeoutLeaders(int count = 5) =>
        State.Pitching.Values.Where(p => p.Strikeouts > 0).OrderByDescending(p => p.Strikeouts).Take(count);
    public IEnumerable<SeasonPitching> SaveLeaders(int count = 5) =>
        State.Pitching.Values.Where(p => p.Saves > 0).OrderByDescending(p => p.Saves).Take(count);

    // 這一場輪到誰先發：各隊四名先發照順序輪值。
    public PitcherInfo StarterFor(int team)
    {
        var starters = CpblLeague.Teams[team].Pitchers.Where(p => p.IsStarter).ToList();
        return starters[State.Rotation[team] % starters.Count];
    }

    // 把一場比賽的結果記進賽季。
    public void Record(SeasonGame game, GameRecord record, IReadOnlyList<PitcherGame>? pitching = null)
    {
        if (game.Played) return;
        (game.AwayScore, game.HomeScore) = (record.AwayScore, record.HomeScore);
        State.Rotation[game.Away]++;
        State.Rotation[game.Home]++;
        if (game.Series == 0)
            foreach (var line in record.Batting)
            {
                int team = line.TeamName == CpblLeague.Teams[game.Away].Name ? game.Away : game.Home;
                if (!State.Batting.TryGetValue(line.PlayerName, out var total))
                    State.Batting[line.PlayerName] = total = new SeasonBatting { Name = line.PlayerName, Team = team };
                total.Games++;
                total.AtBats += line.AtBats;
                total.Hits += line.Hits;
                total.HomeRuns += line.HomeRuns;
                total.RunsBattedIn += line.RunsBattedIn;
            }
        if (game.Series == 0)
            foreach (var line in pitching ?? [])
            {
                if (!State.Pitching.TryGetValue(line.Name, out var total))
                    State.Pitching[line.Name] = total = new SeasonPitching { Name = line.Name, Team = line.Home ? game.Home : game.Away };
                total.Games++;
                total.Outs += line.Outs;
                total.Runs += line.Runs;
                total.Strikeouts += line.Strikeouts;
                total.Walks += line.Walks;
                if (line.Win) total.Wins++;
                if (line.Loss) total.Losses++;
                if (line.Save) total.Saves++;
            }
        AfterGame();
    }

    public void Simulate(SeasonGame game)
    {
        if (game.Played) return;
        var (engine, pitching) = GameSimulator.Play(CpblLeague.Teams[game.Away], CpblLeague.Teams[game.Home],
            rosters[game.Away], rosters[game.Home], StarterFor(game.Away), StarterFor(game.Home), random);
        Record(game, engine.CreateRecord(), pitching);
    }

    // 把玩家這一場之前、其他球隊該打的比賽都模擬掉。
    public void SimulateOthersBefore(SeasonGame mine)
    {
        foreach (var game in State.Games.Where(g => !g.Played && g != mine && g.Day <= mine.Day).OrderBy(g => g.Day).ToList())
            Simulate(game);
    }

    // 模擬玩家球隊接下來的 count 場（含同期其他球隊的比賽）。回傳實際模擬了幾場玩家的比賽。
    public int SimulatePlayerGames(int count)
    {
        int done = 0;
        while (done < count && !Finished)
        {
            var mine = NextForPlayer;
            if (mine is null)
            {
                // 玩家沒有比賽了（沒進台灣大賽）：把剩下的全部打完。
                if (NextAny is not { } other) break;
                Simulate(other);
                continue;
            }
            SimulateOthersBefore(mine);
            Simulate(mine);
            done++;
        }
        return done;
    }

    public void SimulateRegularSeason()
    {
        while (!RegularSeasonOver && State.Games.Where(g => !g.Played && g.Series == 0).MinBy(g => g.Day) is { } game) Simulate(game);
    }

    public void SimulateToEnd()
    {
        while (!Finished && NextAny is { } game) Simulate(game);
    }

    // 例行賽打完就排台灣大賽；系列賽還沒分出勝負就再排下一戰。
    private void AfterGame()
    {
        if (!RegularSeasonOver || Finished) return;
        if (State.Finalists.Length == 0)
        {
            int first = Standings(1)[0].Team, second = Standings(2)[0].Team;
            if (first == second) second = Standings(0).First(s => s.Team != first).Team;
            // 全年勝率較高的一隊有主場優勢。
            var year = Standings(0).Select(s => s.Team).ToList();
            State.Finalists = year.IndexOf(first) <= year.IndexOf(second) ? [first, second] : [second, first];
        }
        var series = State.Games.Where(g => g.Series > 0).ToList();
        if (series.Any(g => !g.Played)) return;
        int top = State.Finalists[0], other = State.Finalists[1];
        int topWins = series.Count(g => Won(g, top)), otherWins = series.Count(g => Won(g, other));
        if (topWins >= 4 || otherWins >= 4 || series.Count >= 9)
        {
            State.Champion = topWins >= otherWins ? top : other;
            return;
        }
        int number = series.Count + 1;
        bool topHome = number is 1 or 2 or 6 or 7 or 8 or 9;      // 二三二，主場優勢的一隊先打兩場主場
        State.Games.Add(new SeasonGame
        {
            Day = RegularDays + number, Series = number, Home = topHome ? top : other, Away = topHome ? other : top
        });
    }

    public (int TopWins, int OtherWins) SeriesScore()
    {
        if (State.Finalists.Length < 2) return (0, 0);
        var series = State.Games.Where(g => g.Series > 0 && g.Played).ToList();
        return (series.Count(g => Won(g, State.Finalists[0])), series.Count(g => Won(g, State.Finalists[1])));
    }
}

// 不演出畫面、直接算出一場九局比賽：一球一球照投打能力、球種與體力決定結果，規則交給 GameEngine。
public static class GameSimulator
{
    public const int ExtraInnings = 3;      // 九局平手最多再打三局，到第 12 局

    public static (GameEngine Engine, IReadOnlyList<PitcherGame> Pitching) Play(TeamInfo away, TeamInfo home, IReadOnlyList<Player> awayRoster, IReadOnlyList<Player> homeRoster,
        PitcherInfo awayStarter, PitcherInfo homeStarter, Random random, int innings = 9)
    {
        var engine = new GameEngine(new Team(away.Name, awayRoster.Take(9)), new Team(home.Name, homeRoster.Take(9)), innings, ExtraInnings);
        var log = new PitchingLog(awayStarter.Name, homeStarter.Name);
        var simulator = new PitchSimulator(random);
        TeamInfo[] teams = [away, home];
        PitcherInfo[] pitcher = [awayStarter, homeStarter];
        int[] pitches = new int[2], allowed = new int[2];
        HashSet<int>[] used = [[awayStarter.Number], [homeStarter.Number]];

        for (int guard = 0; !engine.IsFinished && guard < 6000; guard++)
        {
            int side = engine.IsTop ? 1 : 0;       // 守備方：上半局是主隊
            var arm = pitcher[side];
            double fatigue = Math.Clamp((pitches[side] - arm.Stamina * 1.1) / 35.0, 0, 1);
            if (engine.Balls == 0 && engine.Strikes == 0)
            {
                // 打席開始前的調度：累了或被打爆就換中繼；最後一局小幅領先時派終結者。
                int lead = side == 1 ? engine.HomeScore - engine.AwayScore : engine.AwayScore - engine.HomeScore;
                var pen = teams[side].Pitchers.Where(p => !p.IsStarter && !used[side].Contains(p.Number)).ToList();
                bool save = engine.Inning >= innings && lead is >= 1 and <= 3 && arm.Role != "終結" && pen.Any(p => p.Role == "終結");
                if (pen.Count > 0 && (save || fatigue > 0.4 || allowed[side] >= 5 && pitches[side] >= 20))
                {
                    arm = pitcher[side] = save ? pen.First(p => p.Role == "終結")
                        : pen.Where(p => p.Role != "終結").DefaultIfEmpty(pen[0]).First();
                    used[side].Add(arm.Number);
                    log.Change(side == 1, arm.Name);
                    pitches[side] = allowed[side] = 0;
                    fatigue = 0;
                }
            }
            int skill = (int)Math.Round(arm.Skill - fatigue * 25), control = (int)Math.Round(arm.Control * (1 - fatigue * 0.3));
            var batter = engine.CurrentBatter;
            var pitch = simulator.NextPitch(skill, control, PitchArsenals.Of(arm).Pitches, (int)Math.Round(fatigue * 5));
            double? swing = simulator.OpponentSwing(pitch, batter.BattingSkill, engine.Strikes, 0.1, 0.8);
            var play = simulator.Resolve(pitch, swing, batter.BattingSkill, skill, engine.CanDoublePlay, engine.CanSacrificeFly,
                hitBonus: 0.03, batterPower: CpblLeague.RatingOf(batter).Power);
            int before = engine.AwayScore + engine.HomeScore;
            log.Before(engine);
            bool ran = Advance(engine, play, random) is { } moved && engine.ApplyResolution(moved) is not null;
            if (!ran) engine.Apply(play);
            log.After(engine, ran ? null : play);
            pitches[side]++;
            allowed[side] += engine.AwayScore + engine.HomeScore - before;
        }
        return (engine, log.Finish(engine));
    }

    // 引擎的基本規則裡，安打時跑者只推進和打者一樣多的壘數、出局時跑者都不動，得分會偏少。
    // 模擬時改用比較貼近實況的跑壘：一壘安打二壘跑者多半回來得分、滾地球出局跑者推進。
    private static PlayResolution? Advance(GameEngine engine, PlayEvent play, Random random)
    {
        if (play is not (PlayEvent.Single or PlayEvent.Double or PlayEvent.GroundOut)) return null;
        bool first = engine.Bases[0] is not null, second = engine.Bases[1] is not null, third = engine.Bases[2] is not null;
        if (!first && !second && !third) return null;
        bool chance(double p) => random.NextDouble() < p;
        var fates = new List<RunnerFate>();
        switch (play)
        {
            case PlayEvent.Single:
                if (third) fates.Add(new(3, 4));
                int fromSecond = second ? chance(0.62) ? 4 : 3 : 4;
                if (second) fates.Add(new(2, fromSecond));
                if (first) fates.Add(new(1, fromSecond == 4 && chance(0.3) ? 3 : 2));
                fates.Add(new(0, 1));
                return new PlayResolution("一壘安打", fates, true, 1);
            case PlayEvent.Double:
                if (third) fates.Add(new(3, 4));
                if (second) fates.Add(new(2, 4));
                if (first) fates.Add(new(1, chance(0.45) ? 4 : 3));
                fates.Add(new(0, 2));
                return new PlayResolution("二壘安打", fates, true, 2);
            default:
                // 兩出局時這個出局就結束半局；否則打者出局，跑者趁傳一壘時推進。
                if (engine.Outs >= 2) return null;
                bool thirdScores = third && chance(0.4);
                bool secondMoves = second && (!third || thirdScores) && (first || chance(0.55));
                bool firstMoves = first && (!second || secondMoves);
                if (third) fates.Add(new(3, thirdScores ? 4 : 3));
                if (second) fates.Add(new(2, secondMoves ? 3 : 2));
                if (first) fates.Add(new(1, firstMoves ? 2 : 1));
                fates.Add(new(0, 0, true));
                return new PlayResolution(thirdScores ? "滾地球出局，三壘跑者回本壘" : "滾地球出局，跑者推進", fates);
        }
    }
}
