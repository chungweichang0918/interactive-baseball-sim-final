using Baseball.Models;
using Microsoft.Data.SqlClient;

namespace Baseball.Services;

// SQL Server 連線與資料表。第一次連線時自動建立資料庫與資料表，之後直接沿用。
public sealed class SqlServerDatabase
{
    // 預設連到本機預設執行個體，使用 Windows 驗證。可用環境變數 BASEBALL_SQL 或啟動參數改寫。
    public const string DefaultConnection =
        "Server=localhost;Database=BaseballGame;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=5";

    private const string Schema = """
        IF OBJECT_ID(N'dbo.Players') IS NULL
            CREATE TABLE dbo.Players (
                Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
                Sequence INT IDENTITY(1,1) NOT NULL,
                Name NVARCHAR(20) NOT NULL,
                Number INT NOT NULL,
                BattingSkill INT NOT NULL,
                Bats TINYINT NOT NULL,
                TeamName NVARCHAR(40) NOT NULL,
                CONSTRAINT UQ_Players_TeamNumber UNIQUE (TeamName, Number));
        -- 舊版資料表沒有順序欄位，讀出來會照背號排，打線棒次因此跑掉；補上後依存入順序讀取。
        IF COL_LENGTH(N'dbo.Players', N'Sequence') IS NULL
            ALTER TABLE dbo.Players ADD Sequence INT IDENTITY(1,1) NOT NULL;
        IF OBJECT_ID(N'dbo.Games') IS NULL
            CREATE TABLE dbo.Games (
                Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY NONCLUSTERED,
                Sequence BIGINT IDENTITY(1,1) NOT NULL UNIQUE CLUSTERED,
                PlayedAt DATETIMEOFFSET NOT NULL,
                AwayTeam NVARCHAR(40) NOT NULL,
                HomeTeam NVARCHAR(40) NOT NULL,
                AwayScore INT NOT NULL,
                HomeScore INT NOT NULL,
                ScheduledInnings INT NOT NULL,
                Result NVARCHAR(200) NOT NULL);
        IF OBJECT_ID(N'dbo.BattingLines') IS NULL
            CREATE TABLE dbo.BattingLines (
                GameId UNIQUEIDENTIFIER NOT NULL REFERENCES dbo.Games(Id) ON DELETE CASCADE,
                LineOrder INT NOT NULL,
                PlayerId UNIQUEIDENTIFIER NOT NULL,
                PlayerName NVARCHAR(20) NOT NULL,
                TeamName NVARCHAR(40) NOT NULL,
                AtBats INT NOT NULL, Hits INT NOT NULL, HomeRuns INT NOT NULL, Walks INT NOT NULL,
                Strikeouts INT NOT NULL, Runs INT NOT NULL, RunsBattedIn INT NOT NULL,
                PRIMARY KEY (GameId, LineOrder));
        IF OBJECT_ID(N'dbo.GameEvents') IS NULL
            CREATE TABLE dbo.GameEvents (
                GameId UNIQUEIDENTIFIER NOT NULL REFERENCES dbo.Games(Id) ON DELETE CASCADE,
                Sequence INT NOT NULL,
                Description NVARCHAR(MAX) NOT NULL,
                PRIMARY KEY (GameId, Sequence));
        IF OBJECT_ID(N'dbo.Settings') IS NULL
            CREATE TABLE dbo.Settings (
                Name NVARCHAR(60) NOT NULL PRIMARY KEY,
                Value NVARCHAR(MAX) NOT NULL);
        """;

    private readonly string connectionString;
    private bool ready;

    public SqlServerDatabase(string? connectionString = null) =>
        this.connectionString = connectionString
            ?? Environment.GetEnvironmentVariable("BASEBALL_SQL")
            ?? DefaultConnection;

    public string DatabaseName => new SqlConnectionStringBuilder(connectionString).InitialCatalog;

    // 同一台伺服器上的另一個資料庫，例如自動測試用的獨立資料庫。
    public SqlServerDatabase WithDatabase(string name) =>
        new(new SqlConnectionStringBuilder(connectionString) { InitialCatalog = name }.ConnectionString);

    // 刪除整個資料庫。只允許刪自動測試用的資料庫，避免誤刪正式資料。
    public void Drop()
    {
        var server = new SqlConnectionStringBuilder(connectionString);
        string database = server.InitialCatalog;
        if (!database.EndsWith("Check", StringComparison.Ordinal) && !database.EndsWith("_SelfTest", StringComparison.Ordinal))
            throw new InvalidOperationException($"只能刪除測試用的資料庫，不能刪除 {database}。");
        SqlConnection.ClearAllPools();
        server.InitialCatalog = "master";
        using var master = new SqlConnection(server.ConnectionString);
        master.Open();
        using var drop = master.CreateCommand();
        drop.CommandText = """
            IF DB_ID(@name) IS NOT NULL
            BEGIN
                DECLARE @sql NVARCHAR(600) = N'ALTER DATABASE ' + QUOTENAME(@name) + N' SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE ' + QUOTENAME(@name);
                EXEC (@sql);
            END
            """;
        drop.Parameters.AddWithValue("@name", database);
        drop.ExecuteNonQuery();
        ready = false;
    }

    public SqlConnection Open()
    {
        if (!ready) EnsureCreated();
        var connection = new SqlConnection(connectionString);
        connection.Open();
        return connection;
    }

    private void EnsureCreated()
    {
        var server = new SqlConnectionStringBuilder(connectionString);
        string database = server.InitialCatalog;
        if (string.IsNullOrWhiteSpace(database)) throw new InvalidDataException("連線字串必須指定 Database。");
        server.InitialCatalog = "master";
        using (var master = new SqlConnection(server.ConnectionString))
        {
            master.Open();
            using var create = master.CreateCommand();
            create.CommandText = """
                IF DB_ID(@name) IS NULL
                BEGIN
                    DECLARE @sql NVARCHAR(300) = N'CREATE DATABASE ' + QUOTENAME(@name);
                    EXEC (@sql);
                END
                """;
            create.Parameters.AddWithValue("@name", database);
            create.ExecuteNonQuery();
        }
        using var connection = new SqlConnection(connectionString);
        connection.Open();
        using var schema = connection.CreateCommand();
        schema.CommandText = Schema;
        schema.ExecuteNonQuery();
        ready = true;
    }

    public string? ReadSetting(string name)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Value FROM dbo.Settings WHERE Name = @name";
        command.Parameters.AddWithValue("@name", name);
        return command.ExecuteScalar() as string;
    }

    public void WriteSetting(string name, string value)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE dbo.Settings SET Value = @value WHERE Name = @name;
            IF @@ROWCOUNT = 0 INSERT INTO dbo.Settings (Name, Value) VALUES (@name, @value);
            """;
        command.Parameters.AddWithValue("@name", name);
        command.Parameters.AddWithValue("@value", value);
        command.ExecuteNonQuery();
    }
}

// 球員資料表。存檔在同一筆交易內整批換新，背號互換時不會撞到唯一條件；
// 讀取時依存入順序，所以名單裡的棒次會保留下來。
public sealed class SqlPlayerRepository(SqlServerDatabase database) : ICrudRepository<Player>
{
    // 新增一位球員（CRUD 的 C）。所有值都用參數傳入，不把使用者輸入拼進 SQL。
    public void Insert(Player player) => Run("""
        INSERT INTO dbo.Players (Id, Name, Number, BattingSkill, Bats, TeamName)
        VALUES (@id, @name, @number, @skill, @bats, @team)
        """, player, mustAffectRow: false);

    // 修改一位球員（CRUD 的 U）。找不到這一列代表資料已被別處刪除。
    public void Update(Player player) => Run("""
        UPDATE dbo.Players
        SET Name = @name, Number = @number, BattingSkill = @skill, Bats = @bats, TeamName = @team
        WHERE Id = @id
        """, player, mustAffectRow: true);

    // 刪除一位球員（CRUD 的 D）。
    public bool Delete(Guid id)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM dbo.Players WHERE Id = @id";
        command.Parameters.AddWithValue("@id", id);
        return command.ExecuteNonQuery() > 0;
    }

    private void Run(string sql, Player player, bool mustAffectRow)
    {
        DataValidation.Players([player]);
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("@id", player.Id);
        command.Parameters.AddWithValue("@name", player.Name);
        command.Parameters.AddWithValue("@number", player.Number);
        command.Parameters.AddWithValue("@skill", player.BattingSkill);
        command.Parameters.AddWithValue("@bats", (byte)player.Bats);
        command.Parameters.AddWithValue("@team", player.TeamName);
        try
        {
            int rows = command.ExecuteNonQuery();
            if (mustAffectRow && rows == 0) throw new InvalidDataException("資料庫裡找不到這位球員，可能已經被刪除。");
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            // 主鍵或「同隊背號不可重複」的唯一條件被違反。
            throw new InvalidDataException($"{player.TeamName} 的背號 {player.Number} 已有球員使用。", ex);
        }
    }

    public List<Player> Load()
    {
        var items = new List<Player>();
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Name, Number, BattingSkill, TeamName, Bats FROM dbo.Players ORDER BY Sequence";
        try
        {
            using var reader = command.ExecuteReader();
            while (reader.Read())
                items.Add(new Player(reader.GetGuid(0), reader.GetString(1), reader.GetInt32(2), reader.GetInt32(3),
                    reader.GetString(4), (BattingSide)reader.GetByte(5)));
            DataValidation.Players(items);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidDataException)
        {
            throw new InvalidDataException($"資料庫 {database.DatabaseName} 的球員資料無效：{ex.Message}", ex);
        }
        return items;
    }

    public void Save(IEnumerable<Player> items)
    {
        var snapshot = items.ToList();
        DataValidation.Players(snapshot);
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction();
        using (var clear = connection.CreateCommand())
        {
            clear.Transaction = transaction;
            clear.CommandText = "DELETE FROM dbo.Players";
            clear.ExecuteNonQuery();
        }
        foreach (var player in snapshot)
        {
            using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO dbo.Players (Id, Name, Number, BattingSkill, Bats, TeamName)
                VALUES (@id, @name, @number, @skill, @bats, @team)
                """;
            insert.Parameters.AddWithValue("@id", player.Id);
            insert.Parameters.AddWithValue("@name", player.Name);
            insert.Parameters.AddWithValue("@number", player.Number);
            insert.Parameters.AddWithValue("@skill", player.BattingSkill);
            insert.Parameters.AddWithValue("@bats", (byte)player.Bats);
            insert.Parameters.AddWithValue("@team", player.TeamName);
            insert.ExecuteNonQuery();
        }
        transaction.Commit();
    }
}

// 比賽紀錄：一場比賽一列，打擊成績與逐球事件各自一張子表。已存的比賽不會被改寫。
public sealed class SqlGameRepository(SqlServerDatabase database) : IRepository<GameRecord>
{
    // 刪除一場比賽。打擊成績與逐球事件兩張子表設了 ON DELETE CASCADE，會跟著刪掉。
    public bool Delete(Guid id)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM dbo.Games WHERE Id = @id";
        command.Parameters.AddWithValue("@id", id);
        return command.ExecuteNonQuery() > 0;
    }

    public List<GameRecord> Load()
    {
        var items = new List<GameRecord>();
        var byId = new Dictionary<Guid, GameRecord>();
        using var connection = database.Open();
        using (var games = connection.CreateCommand())
        {
            games.CommandText = """
                SELECT Id, PlayedAt, AwayTeam, HomeTeam, AwayScore, HomeScore, ScheduledInnings, Result
                FROM dbo.Games ORDER BY Sequence
                """;
            using var reader = games.ExecuteReader();
            while (reader.Read())
            {
                var record = new GameRecord
                {
                    Id = reader.GetGuid(0), PlayedAt = reader.GetDateTimeOffset(1),
                    AwayTeam = reader.GetString(2), HomeTeam = reader.GetString(3),
                    AwayScore = reader.GetInt32(4), HomeScore = reader.GetInt32(5),
                    ScheduledInnings = reader.GetInt32(6), Result = reader.GetString(7)
                };
                items.Add(record);
                byId[record.Id] = record;
            }
        }
        using (var lines = connection.CreateCommand())
        {
            lines.CommandText = """
                SELECT GameId, PlayerId, PlayerName, TeamName, AtBats, Hits, HomeRuns, Walks, Strikeouts, Runs, RunsBattedIn
                FROM dbo.BattingLines ORDER BY GameId, LineOrder
                """;
            using var reader = lines.ExecuteReader();
            while (reader.Read())
                byId[reader.GetGuid(0)].Batting.Add(new BattingLine
                {
                    PlayerId = reader.GetGuid(1), PlayerName = reader.GetString(2), TeamName = reader.GetString(3),
                    AtBats = reader.GetInt32(4), Hits = reader.GetInt32(5), HomeRuns = reader.GetInt32(6),
                    Walks = reader.GetInt32(7), Strikeouts = reader.GetInt32(8), Runs = reader.GetInt32(9),
                    RunsBattedIn = reader.GetInt32(10)
                });
        }
        using (var events = connection.CreateCommand())
        {
            events.CommandText = "SELECT GameId, Description FROM dbo.GameEvents ORDER BY GameId, Sequence";
            using var reader = events.ExecuteReader();
            while (reader.Read()) byId[reader.GetGuid(0)].Events.Add(reader.GetString(1));
        }
        try
        {
            DataValidation.Records(items);
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidDataException($"資料庫 {database.DatabaseName} 的比賽紀錄無效：{ex.Message}", ex);
        }
        return items;
    }

    public void Save(IEnumerable<GameRecord> items)
    {
        var snapshot = items.ToList();
        DataValidation.Records(snapshot);
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction();
        var stored = new HashSet<Guid>();
        using (var existing = connection.CreateCommand())
        {
            existing.Transaction = transaction;
            existing.CommandText = "SELECT Id FROM dbo.Games";
            using var reader = existing.ExecuteReader();
            while (reader.Read()) stored.Add(reader.GetGuid(0));
        }
        foreach (var removed in stored.Except(snapshot.Select(r => r.Id)).ToList())
            Execute(connection, transaction, "DELETE FROM dbo.Games WHERE Id = @id", ("@id", removed));
        foreach (var record in snapshot.Where(r => !stored.Contains(r.Id)))
        {
            Execute(connection, transaction, """
                INSERT INTO dbo.Games (Id, PlayedAt, AwayTeam, HomeTeam, AwayScore, HomeScore, ScheduledInnings, Result)
                VALUES (@id, @playedAt, @away, @home, @awayScore, @homeScore, @innings, @result)
                """,
                ("@id", record.Id), ("@playedAt", record.PlayedAt), ("@away", record.AwayTeam), ("@home", record.HomeTeam),
                ("@awayScore", record.AwayScore), ("@homeScore", record.HomeScore),
                ("@innings", record.ScheduledInnings), ("@result", record.Result));
            for (int i = 0; i < record.Batting.Count; i++)
            {
                var line = record.Batting[i];
                Execute(connection, transaction, """
                    INSERT INTO dbo.BattingLines (GameId, LineOrder, PlayerId, PlayerName, TeamName,
                        AtBats, Hits, HomeRuns, Walks, Strikeouts, Runs, RunsBattedIn)
                    VALUES (@game, @order, @player, @name, @team, @atBats, @hits, @homeRuns, @walks, @strikeouts, @runs, @rbi)
                    """,
                    ("@game", record.Id), ("@order", i), ("@player", line.PlayerId), ("@name", line.PlayerName),
                    ("@team", line.TeamName), ("@atBats", line.AtBats), ("@hits", line.Hits), ("@homeRuns", line.HomeRuns),
                    ("@walks", line.Walks), ("@strikeouts", line.Strikeouts), ("@runs", line.Runs), ("@rbi", line.RunsBattedIn));
            }
            for (int i = 0; i < record.Events.Count; i++)
                Execute(connection, transaction,
                    "INSERT INTO dbo.GameEvents (GameId, Sequence, Description) VALUES (@game, @sequence, @text)",
                    ("@game", record.Id), ("@sequence", i), ("@text", record.Events[i]));
        }
        transaction.Commit();
    }

    private static void Execute(SqlConnection connection, SqlTransaction transaction, string sql,
        params (string Name, object Value)[] parameters)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        command.ExecuteNonQuery();
    }
}
