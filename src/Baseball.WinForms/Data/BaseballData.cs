using System.Data.Common;
using Baseball.Models;
using Baseball.Services;

namespace Baseball.WinForms.Data;

// 各視窗共用的資料狀態。只認得 IRepository<T>，JSON 換成 SQL Server 時視窗不用改。
// 規則沿用主控台版：寫檔成功才更新記憶體；比賽存檔失敗時先放進待存清單。
public sealed class BaseballData
{
    private readonly IRepository<Player> playerStore;
    private readonly IRepository<GameRecord> recordStore;
    private List<Player> players = [];
    private List<GameRecord> records = [];
    private readonly List<GameRecord> pending = [];

    public event EventHandler? Changed;

    public IReadOnlyList<Player> Players => players;
    public IReadOnlyList<GameRecord> Pending => pending;
    public IEnumerable<GameRecord> AllRecords => records.Concat(pending);

    public BaseballData(IRepository<Player> playerStore, IRepository<GameRecord> recordStore)
    {
        this.playerStore = playerStore;
        this.recordStore = recordStore;
    }

    // 記錄存檔中的六隊名單是哪一版；內建名單改版後，下次載入會換成新名單。
    private Func<string, string?>? readSetting;
    private Action<string, string>? writeSetting;

    // 具名的設定值，例如賽季進度。資料庫版存在 Settings 資料表，JSON 版各存成一個文字檔。
    public string? ReadSetting(string name) => readSetting?.Invoke(name);
    public void WriteSetting(string name, string value) => writeSetting?.Invoke(name, value);

    private Func<string?>? readRosterVersion;
    private Action<string>? writeRosterVersion;
    // 資料庫還是空的時候，從這個資料夾的舊 JSON 檔匯入一次。
    private string? legacyDirectory;

    // 正式儲存方式：SQL Server。
    public static BaseballData FromSqlServer(SqlServerDatabase database, string? legacyDirectory = null) => new(
        new SqlPlayerRepository(database), new SqlGameRepository(database))
    {
        readRosterVersion = () => database.ReadSetting(RosterSetting),
        writeRosterVersion = version => database.WriteSetting(RosterSetting, version),
        readSetting = database.ReadSetting,
        writeSetting = database.WriteSetting,
        legacyDirectory = legacyDirectory
    };

    // JSON 檔案版，保留給沒有 SQL Server 的環境使用。
    public static BaseballData FromDirectory(string directory)
    {
        string stamp = Path.Combine(directory, "roster-version.txt");
        return new(
            new JsonRepository<Player>(Path.Combine(directory, "players.json"), DataValidation.Players),
            new JsonRepository<GameRecord>(Path.Combine(directory, "games.json"), DataValidation.Records))
        {
            readRosterVersion = () => File.Exists(stamp) ? File.ReadAllText(stamp).Trim() : null,
            writeRosterVersion = version => { Directory.CreateDirectory(directory); File.WriteAllText(stamp, version); },
            readSetting = name => File.Exists(Path.Combine(directory, name + ".txt")) ? File.ReadAllText(Path.Combine(directory, name + ".txt")) : null,
            writeSetting = (name, value) => { Directory.CreateDirectory(directory); File.WriteAllText(Path.Combine(directory, name + ".txt"), value); }
        };
    }

    private const string RosterSetting = "roster-version";

    // 呼叫端用來決定「提示使用者」而非讓視窗崩潰的例外；DbException 涵蓋日後的 SqlException。
    public static bool IsStorageError(Exception ex) =>
        ex is IOException or InvalidDataException or UnauthorizedAccessException or DbException;

    public void Load()
    {
        players = playerStore.Load();
        records = recordStore.Load();
        if (players.Count == 0 && records.Count == 0) ImportLegacyFiles();
        if (players.Count > 0 && (readRosterVersion == null || readRosterVersion() == CpblLeague.RosterVersion)) return;

        // 六隊換成內建名單；同隊同名的球員沿用原本的識別碼，其他球隊的自訂球員保留。
        var leagueTeams = CpblLeague.Teams.Select(t => t.Name).ToHashSet();
        var league = CpblLeague.CreatePlayers()
            .Select(p => players.FirstOrDefault(old => old.TeamName == p.TeamName && old.Name == p.Name) is { } kept
                ? new Player(kept.Id, p.Name, p.Number, p.BattingSkill, p.TeamName, p.Bats) : p);
        var updated = players.Where(p => !leagueTeams.Contains(p.TeamName)).Concat(league).ToList();
        playerStore.Save(updated);
        players = updated;
        writeRosterVersion?.Invoke(CpblLeague.RosterVersion);
    }

    private void ImportLegacyFiles()
    {
        if (legacyDirectory == null || !Directory.Exists(legacyDirectory)) return;
        var legacyPlayers = new JsonRepository<Player>(Path.Combine(legacyDirectory, "players.json"), DataValidation.Players).Load();
        var legacyRecords = new JsonRepository<GameRecord>(Path.Combine(legacyDirectory, "games.json"), DataValidation.Records).Load();
        if (legacyPlayers.Count > 0) { playerStore.Save(legacyPlayers); players = legacyPlayers; }
        if (legacyRecords.Count > 0) { recordStore.Save(legacyRecords); records = legacyRecords; }
    }

    public IReadOnlyList<Player> PlayersOf(string teamName) => players.Where(p => p.TeamName == teamName).ToList();

    public bool IsNumberTaken(string teamName, int number, Guid exceptId) =>
        players.Any(p => p.TeamName == teamName && p.Number == number && p.Id != exceptId);

    public void SavePlayer(Player player)
    {
        if (IsNumberTaken(player.TeamName, player.Number, player.Id))
            throw new ArgumentException($"{player.TeamName} 的背號 {player.Number} 已有球員使用。");
        var next = new List<Player>(players);
        int index = next.FindIndex(p => p.Id == player.Id);
        if (index >= 0) next[index] = player;
        else next.Add(player);
        // 資料庫版一次只寫一列：已有的球員 UPDATE，新的球員 INSERT。JSON 版只能整份重寫。
        if (playerStore is ICrudRepository<Player> rows)
        {
            if (index >= 0) rows.Update(player); else rows.Insert(player);
        }
        else playerStore.Save(next);
        players = next;
        OnChanged();
    }

    // 每隊至少要留九個人才排得出先發打線。
    public const int MinimumRoster = 9;
    public const int MaxPlayers = 200;

    // 刪除一位球員。既有的比賽紀錄存的是當時的姓名與數據，不受影響。
    public void DeletePlayer(Guid id)
    {
        var player = players.FirstOrDefault(p => p.Id == id) ?? throw new ArgumentException("找不到這位球員。");
        if (CpblLeague.Teams.Any(t => t.Name == player.TeamName) && PlayersOf(player.TeamName).Count <= MinimumRoster)
            throw new InvalidOperationException($"{player.TeamName} 至少要保留 {MinimumRoster} 名球員才能排出先發打線。");
        var next = players.Where(p => p.Id != id).ToList();
        if (playerStore is ICrudRepository<Player> rows) rows.Delete(id);
        else playerStore.Save(next);
        players = next;
        OnChanged();
    }

    // 匯入一批球員：同隊同背號的視為同一人並更新，其餘新增。整批先檢查，有任何問題就完全不動資料。
    public (int Added, int Updated) ImportPlayers(IReadOnlyList<Player> incoming)
    {
        var next = new List<Player>(players);
        var inserts = new List<Player>();
        var updates = new List<Player>();
        foreach (var item in incoming)
        {
            int index = next.FindIndex(p => p.TeamName == item.TeamName && p.Number == item.Number);
            if (index >= 0)
            {
                var merged = new Player(next[index].Id, item.Name, item.Number, item.BattingSkill, item.TeamName, item.Bats);
                next[index] = merged;
                updates.Add(merged);
            }
            else
            {
                next.Add(item);
                inserts.Add(item);
            }
        }
        if (next.Count > MaxPlayers) throw new InvalidDataException($"匯入後共有 {next.Count} 名球員，超過上限 {MaxPlayers} 名。");
        DataValidation.Players(next);
        if (playerStore is ICrudRepository<Player> rows)
        {
            foreach (var player in updates) rows.Update(player);
            foreach (var player in inserts) rows.Insert(player);
        }
        else playerStore.Save(next);
        players = next;
        OnChanged();
        return (inserts.Count, updates.Count);
    }

    // 刪除一場比賽紀錄；還沒寫進資料庫的暫存紀錄直接丟掉。
    public void DeleteRecord(GameRecord record)
    {
        if (pending.Remove(record))
        {
            OnChanged();
            return;
        }
        var next = records.Where(r => r.Id != record.Id).ToList();
        if (recordStore is SqlGameRepository games) games.Delete(record.Id);
        else recordStore.Save(next);
        records = next;
        OnChanged();
    }

    public bool IsPending(GameRecord record) => pending.Contains(record);

    // 紀錄先進待存清單再寫檔；寫檔失敗時例外交給呼叫端提示，紀錄仍可查詢與重試。
    public void AddRecord(GameRecord record)
    {
        pending.Add(record);
        OnChanged();
        SavePending();
    }

    public void SavePending()
    {
        if (pending.Count == 0) return;
        var next = records.Concat(pending).ToList();
        recordStore.Save(next);
        records = next;
        pending.Clear();
        OnChanged();
    }

    private void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
