namespace Baseball.Services;

// 一位投手在一場比賽的成績。Outs 是他抓到的出局數（三個出局算一局）。
public sealed record PitcherGame(string Name, bool Home, int Outs, int Runs, int Strikeouts, int Walks,
    bool Win = false, bool Loss = false, bool Save = false);

// 邊比賽邊記錄每位投手的成績。用法：引擎套用每個事件之前呼叫 Before，之後呼叫 After；換投時呼叫 Change。
// 勝敗的判定是簡化版：球隊最後一次取得領先時在場上的己方投手是勝投，被超前的對方投手是敗投；
// 勝隊最後一任投手不是勝投、而且最後只贏三分以內，記一次救援成功。沒有先發要投滿五局的規定。
public sealed class PitchingLog
{
    private sealed class Line(string name, bool home)
    {
        public readonly string Name = name;
        public readonly bool Home = home;
        public int Outs, Runs, Strikeouts, Walks;
    }

    private readonly List<Line> lines = [];
    private readonly Line[] current = new Line[2];     // [0] 客隊、[1] 主隊目前在投的人
    private Line? winning, losing;
    private int leader;                                // 1 客隊領先、-1 主隊領先、0 平手
    private (int Inning, bool Top, int Outs, int Balls, int Strikes, int Runs) before;

    public PitchingLog(string awayStarter, string homeStarter)
    {
        lines.Add(current[0] = new Line(awayStarter, false));
        lines.Add(current[1] = new Line(homeStarter, true));
    }

    public void Change(bool home, string name) => lines.Add(current[home ? 1 : 0] = new Line(name, home));

    public void Before(GameEngine engine) =>
        before = (engine.Inning, engine.IsTop, engine.Outs, engine.Balls, engine.Strikes, engine.AwayScore + engine.HomeScore);

    // play：這次是哪一種投打結果；場內攻守與盜壘傳 null（不會是三振或保送）。
    public void After(GameEngine engine, PlayEvent? play)
    {
        var pitcher = current[before.Top ? 1 : 0];      // 上半局由主隊守備
        bool halfOver = engine.Inning != before.Inning || engine.IsTop != before.Top;
        pitcher.Outs += halfOver ? 3 - before.Outs : engine.Outs - before.Outs;
        pitcher.Runs += engine.AwayScore + engine.HomeScore - before.Runs;
        if (play == PlayEvent.Strike && before.Strikes == 2) pitcher.Strikeouts++;
        if (play == PlayEvent.Ball && before.Balls == 3) pitcher.Walks++;

        int now = Math.Sign(engine.AwayScore - engine.HomeScore);
        if (now == leader) return;
        leader = now;
        // 領先易主：新領先球隊目前的投手暫時是勝投，被超前的投手暫時是敗投。追平則兩者都取消。
        winning = now == 0 ? null : current[now > 0 ? 0 : 1];
        losing = now == 0 ? null : pitcher;
    }

    public IReadOnlyList<PitcherGame> Finish(GameEngine engine)
    {
        int margin = engine.AwayScore - engine.HomeScore;
        var closer = margin == 0 ? null : current[margin > 0 ? 0 : 1];
        return [.. lines.Select(line => new PitcherGame(line.Name, line.Home, line.Outs, line.Runs, line.Strikeouts, line.Walks,
            Win: margin != 0 && line == winning,
            Loss: margin != 0 && line == losing,
            Save: line == closer && line != winning && Math.Abs(margin) <= 3))];
    }
}
