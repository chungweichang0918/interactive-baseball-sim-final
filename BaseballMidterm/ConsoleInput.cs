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
            try
            {
                return ParseNumber(value, min, max);
            }
            catch (OverflowException ex)
            {
                Console.WriteLine($"輸入錯誤（溢位）：{ex.Message}請輸入 {min}～{max} 的整數。");
            }
            catch (FormatException ex)
            {
                Console.WriteLine($"輸入錯誤（格式）：{ex.Message}請輸入 {min}～{max} 的整數。");
            }
            catch (ArgumentOutOfRangeException)
            {
                Console.WriteLine($"輸入錯誤（範圍）：請輸入 {min}～{max} 的整數。");
            }
        }
    }

    // 轉換失敗時拋出例外：超出 int 可表示範圍 → OverflowException，非整數 → FormatException，
    // 不在 min～max → ArgumentOutOfRangeException。
    public static int ParseNumber(string text, int min, int max)
    {
        int number;
        try
        {
            number = int.Parse(text);
        }
        catch (OverflowException ex)
        {
            throw new OverflowException($"「{text}」超出整數可表示範圍（{int.MinValue}～{int.MaxValue}）。", ex);
        }
        catch (FormatException ex)
        {
            throw new FormatException($"「{text}」不是整數。", ex);
        }
        if (number < min || number > max)
            throw new ArgumentOutOfRangeException(nameof(text), number, $"請輸入 {min}～{max} 的整數。");
        return number;
    }
}
