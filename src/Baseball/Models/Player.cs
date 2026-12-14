namespace Baseball.Models;

public enum BattingSide { Unspecified, Right, Left, Switch }

// 球員負責驗證自己的資料；比賽中使用的名單是獨立快照。
public sealed class Player
{
    public Guid Id { get; }
    public string Name { get; }
    public int Number { get; }
    public int BattingSkill { get; }
    public BattingSide Bats { get; }
    // 所屬球隊；空字串代表未分隊（主控台版）。舊的 players.json 沒有此欄位時會取預設值。
    public string TeamName { get; }

    public Player(Guid id, string name, int number, int battingSkill, string teamName = "",
        BattingSide bats = BattingSide.Unspecified)
    {
        if (id == Guid.Empty) throw new ArgumentException("球員識別碼不可為空。");
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 20)
            throw new ArgumentException("姓名須為 1～20 個字元。");
        if (number is < 0 or > 99) throw new ArgumentException("背號須介於 0～99。");
        if (battingSkill is < 1 or > 100) throw new ArgumentException("打擊能力須介於 1～100。");
        if (!Enum.IsDefined(bats)) throw new ArgumentException("未知的打擊側。");
        Id = id;
        Name = name.Trim();
        Number = number;
        BattingSkill = battingSkill;
        Bats = bats;
        TeamName = teamName?.Trim() ?? "";
    }
}
