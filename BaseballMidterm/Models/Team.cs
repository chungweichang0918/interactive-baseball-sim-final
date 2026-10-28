namespace BaseballMidterm.Models;

public sealed class Team
{
    public string Name { get; }
    public IReadOnlyList<Player> Lineup { get; }

    public Team(string name, IEnumerable<Player> lineup)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 20)
            throw new ArgumentException("隊名須為 1～20 個字元。");
        var players = lineup.ToArray();
        if (players.Length != 9 || players.Select(p => p.Id).Distinct().Count() != 9)
            throw new ArgumentException("每隊須有 9 位不同的先發球員。");
        Name = name.Trim();
        Lineup = Array.AsReadOnly(players);
    }
}
