-- 棒球互動模擬：資料庫初始化
--
-- 程式第一次啟動時會自動執行相同的內容（見 src/Baseball/Services/SqlServerStore.cs），
-- 所以平常不必手動跑這個檔案。它的用途是：
--   1. 讓人不看程式就能知道資料表長什麼樣子；
--   2. 沒有建立資料庫權限的帳號，可以先請管理者執行這個檔案。
--
-- 執行方式（Windows 驗證、本機預設執行個體）：
--   sqlcmd -S localhost -E -i database\init.sql
--
-- 可以重複執行：已經存在的資料庫與資料表不會被改動，也不會清掉資料。

IF DB_ID(N'BaseballGame') IS NULL
    CREATE DATABASE BaseballGame;
GO

USE BaseballGame;
GO

-- 球員。主鍵是 Id；同一隊的背號不可重複；Sequence 記住存入的先後，名單棒次靠它保留。
IF OBJECT_ID(N'dbo.Players') IS NULL
    CREATE TABLE dbo.Players (
        Id           UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        Sequence     INT IDENTITY(1,1) NOT NULL,
        Name         NVARCHAR(20)     NOT NULL,
        Number       INT              NOT NULL,   -- 背號 0–99
        BattingSkill INT              NOT NULL,   -- 打擊能力 1–100
        Bats         TINYINT          NOT NULL,   -- 0 依名單預設、1 右打、2 左打、3 左右開弓
        TeamName     NVARCHAR(40)     NOT NULL,
        CONSTRAINT UQ_Players_TeamNumber UNIQUE (TeamName, Number));
GO

-- 比賽。一場比賽一列。
IF OBJECT_ID(N'dbo.Games') IS NULL
    CREATE TABLE dbo.Games (
        Id               UNIQUEIDENTIFIER NOT NULL PRIMARY KEY NONCLUSTERED,
        Sequence         BIGINT IDENTITY(1,1) NOT NULL UNIQUE CLUSTERED,
        PlayedAt         DATETIMEOFFSET   NOT NULL,
        AwayTeam         NVARCHAR(40)     NOT NULL,
        HomeTeam         NVARCHAR(40)     NOT NULL,
        AwayScore        INT              NOT NULL,
        HomeScore        INT              NOT NULL,
        ScheduledInnings INT              NOT NULL,
        Result           NVARCHAR(200)    NOT NULL);
GO

-- 每場比賽每位打者的成績。外來鍵指向 Games；刪除比賽時一併刪除。
-- PlayerName、TeamName 存的是比賽當下的文字，之後球員改名或被刪除都不影響舊紀錄。
IF OBJECT_ID(N'dbo.BattingLines') IS NULL
    CREATE TABLE dbo.BattingLines (
        GameId       UNIQUEIDENTIFIER NOT NULL REFERENCES dbo.Games(Id) ON DELETE CASCADE,
        LineOrder    INT              NOT NULL,
        PlayerId     UNIQUEIDENTIFIER NOT NULL,
        PlayerName   NVARCHAR(20)     NOT NULL,
        TeamName     NVARCHAR(40)     NOT NULL,
        AtBats       INT NOT NULL,
        Hits         INT NOT NULL,
        HomeRuns     INT NOT NULL,
        Walks        INT NOT NULL,
        Strikeouts   INT NOT NULL,
        Runs         INT NOT NULL,
        RunsBattedIn INT NOT NULL,
        PRIMARY KEY (GameId, LineOrder));
GO

-- 每場比賽的逐球文字紀錄。
IF OBJECT_ID(N'dbo.GameEvents') IS NULL
    CREATE TABLE dbo.GameEvents (
        GameId      UNIQUEIDENTIFIER NOT NULL REFERENCES dbo.Games(Id) ON DELETE CASCADE,
        Sequence    INT              NOT NULL,
        Description NVARCHAR(MAX)    NOT NULL,
        PRIMARY KEY (GameId, Sequence));
GO

-- 設定值（名稱對內容），例如名單版本、投手慣用手、賽季進度。
IF OBJECT_ID(N'dbo.Settings') IS NULL
    CREATE TABLE dbo.Settings (
        Name  NVARCHAR(60)  NOT NULL PRIMARY KEY,
        Value NVARCHAR(MAX) NOT NULL);
GO
