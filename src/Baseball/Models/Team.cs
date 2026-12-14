namespace Baseball.Models;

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
        this.players = players;
        Lineup = Array.AsReadOnly(players);
    }

    private readonly Player[] players;

    // 比賽中換人：新球員接手原本的棒次。
    public void Replace(int slot, Player replacement)
    {
        if (slot < 0 || slot >= players.Length) throw new ArgumentOutOfRangeException(nameof(slot));
        if (players.Any(p => p.Id == replacement.Id)) throw new ArgumentException("這名球員已經在場上。");
        players[slot] = replacement;
    }
}
