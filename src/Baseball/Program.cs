using System.Text;
using System.Data.Common;
using Baseball;
using Baseball.Services;

Console.InputEncoding = Encoding.UTF8;
Console.OutputEncoding = Encoding.UTF8;
try
{
    // 預設存到 SQL Server 的 BaseballConsole 資料庫（主控台版的示範球員不分隊，與視窗版、3D 版的六隊名單分開存放）。
    // --connection 指定連線字串；--data-dir 改用 JSON 檔案。
    string legacy = Path.Combine(AppContext.BaseDirectory, "data");
    ConsoleApp app;
    switch (args)
    {
        case []:
            var database = new SqlServerDatabase().WithDatabase("BaseballConsole");
            Console.WriteLine($"資料位置：SQL Server 資料庫 {database.DatabaseName}");
            app = new ConsoleApp(database, legacy);
            break;
        case ["--connection", var connection]:
            var custom = new SqlServerDatabase(connection);
            Console.WriteLine($"資料位置：SQL Server 資料庫 {custom.DatabaseName}");
            app = new ConsoleApp(custom, legacy);
            break;
        case ["--data-dir", var path]:
            Console.WriteLine($"資料位置：{Path.GetFullPath(path)}");
            app = new ConsoleApp(Path.GetFullPath(path));
            break;
        default:
            Console.WriteLine("用法：Baseball [--connection 連線字串 | --data-dir 資料夾]");
            return 1;
    }
    app.Run();
    return 0;
}
catch (EndOfInputException)
{
    Console.WriteLine("\n輸入已結束，程式離開。進行中的比賽與尚未存檔紀錄不會保留。");
    return 0;
}
catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or DbException)
{
    Console.Error.WriteLine($"無法啟動：{ex.Message}");
    if (ex is DbException) Console.Error.WriteLine("請確認 SQL Server 已啟動，或加上 --data-dir 資料夾 改用 JSON 檔案。");
    return 1;
}
