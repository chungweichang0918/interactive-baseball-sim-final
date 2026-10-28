namespace BaseballMidterm;

public sealed class EndOfInputException : Exception;

public static class ConsoleInput
{
    public static string Read(string prompt)
    {
        Console.Write(prompt);
        return Console.ReadLine()?.Trim() ?? throw new EndOfInputException();
    }

    public static string Text(string prompt, string? fallback = null)
    {
        while (true)
        {
            string value = Read(prompt);
            if (value.Length == 0 && fallback is not null) return fallback;
            if (value.Length is >= 1 and <= 20) return value;
            Console.WriteLine("請輸入 1～20 個字元。");
        }
    }

    public static int Number(string prompt, int min, int max, int? fallback = null)
    {
        while (true)
        {
            string value = Read(prompt);
            if (value.Length == 0 && fallback.HasValue) return fallback.Value;
            if (int.TryParse(value, out int number) && number >= min && number <= max) return number;
            Console.WriteLine($"輸入錯誤，請輸入 {min}～{max} 的整數。");
        }
    }
}
