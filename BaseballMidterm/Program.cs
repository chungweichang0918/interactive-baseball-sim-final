using System.Text;
using BaseballMidterm;

Console.InputEncoding = Encoding.UTF8;
Console.OutputEncoding = Encoding.UTF8;
try
{
    if (args.Length != 0 && (args.Length != 2 || args[0] != "--data-dir"))
    {
        Console.WriteLine("用法：BaseballMidterm [--data-dir 資料夾]");
        return 1;
    }
    string directory = args.Length == 2 ? Path.GetFullPath(args[1]) : Path.Combine(AppContext.BaseDirectory, "data");
    Console.WriteLine($"資料位置：{directory}");
    new ConsoleApp(directory).Run();
    return 0;
}
catch (EndOfInputException)
{
    Console.WriteLine("\n輸入已結束，程式離開。進行中的比賽與尚未存檔紀錄不會保留。");
    return 0;
}
catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
{
    Console.Error.WriteLine($"無法啟動：{ex.Message}");
    return 1;
}
