namespace BaseballMidterm.Models;

// 球員負責驗證自己的資料；比賽中使用的名單是獨立快照。
public sealed class Player
{
    public Guid Id { get; }
    public string Name { get; }
    public int Number { get; }
    public int BattingSkill { get; }

    public Player(Guid id, string name, int number, int battingSkill)
    {
        if (id == Guid.Empty) throw new ArgumentException("球員識別碼不可為空。");
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 20)
            throw new ArgumentException("姓名須為 1～20 個字元。");
        if (number is < 0 or > 99) throw new ArgumentException("背號須介於 0～99。");
        if (battingSkill is < 1 or > 100) throw new ArgumentException("打擊能力須介於 1～100。");
        Id = id;
        Name = name.Trim();
        Number = number;
        BattingSkill = battingSkill;
    }
}
