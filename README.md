# 互動式棒球模擬：期末專題

「物件導向程式設計」期末專題。以期中的主控台比賽引擎為核心，延伸出 Windows Forms 視窗版與 Godot 3D 版，三個版本共用同一套模型與比賽規則，資料存在 SQL Server。

> **這個分支只包含 Windows Forms 視窗版**（以及它共用的核心與主控台版）。3D 版的程式、模型與引擎沒有放進來，所以下面提到 `src/Baseball.3D`、`tools/godot`、`開始3D棒球.cmd`、`run-3d.ps1` 的部分在這裡不適用。`src/Baseball.3D/Assets/Audio` 只保留視窗版會用到的音效檔。應援曲錄音不在版控裡，沒有放也能正常執行，只是沒有應援曲。

## 資料夾

| 位置 | 內容 |
| --- | --- |
| `src/Baseball` | 核心：模型（`Models`）、比賽引擎與儲存層（`Services`），以及主控台版介面 |
| `src/Baseball.WinForms` | 視窗版：中職六隊名單、開賽設定、打擊視角比賽畫面 |
| `src/Baseball.3D` | 3D 版（Godot 4.7.2 .NET）：球場、人物、投打守備操作 |
| `docs` | 設計與測試說明、驗證結果、期中主控台版說明 |
| `tools/godot` | Godot 引擎（不進版控，需自行放入，見 `src/Baseball.3D/README.md`） |

`src/Baseball.WinForms` 與 `src/Baseball.3D` 直接編譯 `src/Baseball` 的原始碼，沒有另外複製一份。

## 執行

需要 Windows、.NET 10 SDK 與本機 SQL Server。

| 版本 | 啟動方式 |
| --- | --- |
| 3D 版 | 雙擊 `開始3D棒球.cmd` |
| 視窗版 | 用 Visual Studio 開啟 `Baseball.WinForms.sln`，或 `dotnet run --project src/Baseball.WinForms` |
| 主控台版 | 雙擊 `啟動原型.cmd`，或 `dotnet run --project src/Baseball` |

### 視窗版（期末專題評分的主體）

1. 安裝 [.NET 10 SDK](https://dotnet.microsoft.com/download) 與 SQL Server（Express 或 Developer 版即可），確認本機預設執行個體已啟動、目前的 Windows 帳號可以登入。
2. 還原套件並建置：在專案根目錄執行 `dotnet build src/Baseball.WinForms`，會自動下載唯一的外部套件 `Microsoft.Data.SqlClient`。也可以用 Visual Studio 開啟 `Baseball.WinForms.sln` 直接按 F5（.NET 10 需要支援它的 Visual Studio 版本）。
3. 資料庫不必手動建立：第一次啟動會自動建立 `BaseballGame` 資料庫、資料表與六隊名單。想先看結構或手動建立，執行 `sqlcmd -S localhost -E -i database\init.sql`。
4. 連到別台伺服器：設定環境變數 `BASEBALL_SQL`，或啟動時加 `--connection "Server=...;Database=...;Integrated Security=True;TrustServerCertificate=True"`。程式與文件裡都沒有寫入任何帳號密碼。
5. 啟動：`dotnet run --project src/Baseball.WinForms`。

視窗版的畫面與操作：

| 畫面 | 功能 |
| --- | --- |
| 主畫面 | 比賽畫面、賽事訊息框、開新比賽／球員管理／比賽紀錄／賽季模式等按鈕 |
| 開賽設定 | 選兩隊、先發投手、打線順序（上移／下移）、局數、模式、難度與裁判誤判頻率 |
| 賽季模式 | 六隊 120 場例行賽與台灣大賽：戰績（全年、上下半季）、下一場、最近五場、個人排行；每場可親自上場或模擬跳過。進度和 3D 版共用 |
| 球員管理 | 球員的新增、查詢、修改、刪除；球隊篩選按鈕；CSV 匯入與匯出 |
| 比賽紀錄 | 查詢比賽、看打擊成績與逐球紀錄、刪除一場、匯出成文字檔 |

- 鍵盤：Space 投球／揮棒、WASD 瞄準與移動、1–5 選球種、F 強力揮棒、B 觸擊、R 盜壘、P 換人、Enter 看球、Esc 暫停；球員表格選取後按 Delete 刪除。
- 滑鼠：投球時游標移到哪裡就瞄準哪裡，左鍵投球／揮棒，右鍵看球或略過，滾輪切換球種；球員表格按右鍵會選取該列並跳出選單。
- 賽事訊息框按右鍵可以改字型（FontDialog）、改文字顏色（ColorDialog）、另存成 RTF 或純文字。
- 比賽紀錄視窗的「列印這場」用 PrintDialog 選印表機、PrintDocument 排版，印出比分、打擊成績表與逐球紀錄，超過一頁會自動換頁。
- 比賽中：C 挑戰判決（好壞球用 ABS，壘上用電視輔助判決，每隊每場兩次）；全壘打、雙殺、結束半局的出局與改判的攻防會播慢動作重播，Enter 略過；M 開關音效，V 開關重播；暫停畫面列出所有按鍵。
- 聲音：擊球、接球、觀眾、裁判喊聲，以及進攻方的應援曲（有放錄音檔才會播）。音檔和 3D 版共用，建置時複製到執行檔旁的 `Audio`、`Cheer` 資料夾。
- 球員 CSV 的欄位是 `球隊,背號,姓名,打擊能力,打擊側`，測試用的檔案在 `docs/測試資料`。

自動驗收（對獨立的 `BaseballGame_WinFormsCheck` 資料庫實際執行新增、查詢、修改、刪除、重新載入與 CSV 匯入匯出，不會動到正式資料）：

```powershell
dotnet run --project src/Baseball.WinForms -- --self-check 驗收結果.txt
```

驗收結束後會自動移除測試用的資料庫；如果驗收中途被中斷而留下來，可以執行 `dotnet run --project src/Baseball.WinForms -- --clean-check` 清掉。

驗收項目與規範的對照見 `docs/期末驗收對照與測試.md`。

3D 版的自動檢查（規則、骨架、握棒、整場比賽）：

```powershell
powershell -ExecutionPolicy Bypass -File .\run-3d.ps1 -SelfTest
```

## 資料儲存

三個版本都透過 `IRepository<T>` 存取資料，實作在 `src/Baseball/Services`：

- `SqlServerStore.cs`：SQL Server 版，正式使用。
- `JsonRepository.cs`：JSON 檔案版，保留給沒有 SQL Server 的環境。

預設連到本機預設執行個體（`localhost`），使用 Windows 驗證。資料庫與資料表在第一次啟動時自動建立，執行檔旁若有舊的 JSON 存檔會匯入一次。

| 資料庫 | 使用者 | 說明 |
| --- | --- | --- |
| `BaseballGame` | 視窗版、3D 版 | 中職六隊球員、比賽紀錄、設定 |
| `BaseballConsole` | 主控台版 | 不分隊的示範球員與其比賽紀錄 |
| `BaseballGame_SelfTest` | 3D 版自動檢查 | 與正式資料分開 |
| `BaseballGame_WinFormsCheck` | 視窗版自動驗收 | 與正式資料分開 |

資料表：`Players`、`Games`、`BattingLines`、`GameEvents`、`Settings`，欄位、主鍵與關聯見 `database/init.sql`。球員的新增、修改、刪除是逐筆的 `INSERT`、`UPDATE`、`DELETE`（`SqlPlayerRepository` 實作 `ICrudRepository<Player>`），所有值都以參數傳入。

要換伺服器或資料庫：

- 設定環境變數 `BASEBALL_SQL` 為完整連線字串，或
- 視窗版、主控台版啟動時加 `--connection "連線字串"`。

沒有 SQL Server 時：視窗版、主控台版加 `--data-dir 資料夾` 改用 JSON；3D 版連不上時會自動改存本機檔案並在畫面上提示。

## 球隊名單

六隊名單在 `src/Baseball.WinForms/Data/CpblLeague.cs`，依 2026 球季結束時的名單，每隊 12 名野手與 4 名先發投手，含背號與投打慣用手。能力值是遊戲用的主觀設定，不是官方數據。修改名單後要更新同檔的 `RosterVersion`，已存檔的六隊名單才會在下次啟動時換新。
