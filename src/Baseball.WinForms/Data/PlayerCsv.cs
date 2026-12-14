using System.Text;
using Baseball.Models;

namespace Baseball.WinForms.Data;

// 球員名單的 CSV 匯出與匯入。欄位：球隊、背號、姓名、打擊能力、打擊側。
// 匯入時只負責把檔案讀成球員清單並指出哪一列有問題，要不要寫進資料庫由呼叫端決定。
public static class PlayerCsv
{
    public const string Header = "球隊,背號,姓名,打擊能力,打擊側";
    private static readonly string[] SideNames = ["", "右打", "左打", "左右開弓"];

    public static void Export(string path, IEnumerable<Player> players)
    {
        var text = new StringBuilder().AppendLine(Header);
        foreach (var p in players)
            text.AppendLine(string.Join(',', Escape(p.TeamName), p.Number, Escape(p.Name), p.BattingSkill, SideNames[(int)p.Bats]));
        // 帶 BOM 的 UTF-8，Excel 直接開啟不會變成亂碼。
        File.WriteAllText(path, text.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    // 讀取失敗（格式不對、數字不合法、同檔案內重複）會丟出 InvalidDataException，訊息指出第幾列。
    public static List<Player> Import(string path)
    {
        string[] lines = File.ReadAllLines(path, Encoding.UTF8);
        if (lines.Length == 0 || lines[0].Trim().TrimStart((char)0xFEFF) != Header)
            throw new InvalidDataException($"第一列必須是欄位名稱：{Header}");
        var players = new List<Player>();
        var seen = new HashSet<(string Team, int Number)>();
        for (int i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) continue;
            var cells = Split(lines[i]);
            string where = $"第 {i + 1} 列";
            if (cells.Count != 5) throw new InvalidDataException($"{where}應該有 5 個欄位，實際有 {cells.Count} 個。");
            string team = cells[0].Trim(), name = cells[2].Trim(), side = cells[4].Trim();
            if (team.Length == 0) throw new InvalidDataException($"{where}沒有填球隊。");
            if (!int.TryParse(cells[1].Trim(), out int number)) throw new InvalidDataException($"{where}的背號「{cells[1].Trim()}」不是整數。");
            if (!int.TryParse(cells[3].Trim(), out int skill)) throw new InvalidDataException($"{where}的打擊能力「{cells[3].Trim()}」不是整數。");
            int bats = Array.IndexOf(SideNames, side);
            if (bats < 0) throw new InvalidDataException($"{where}的打擊側「{side}」必須是右打、左打、左右開弓，或留空。");
            if (!seen.Add((team, number))) throw new InvalidDataException($"{where}：{team} 的背號 {number} 在檔案裡重複了。");
            try
            {
                players.Add(new Player(Guid.NewGuid(), name, number, skill, team, (BattingSide)bats));
            }
            catch (ArgumentException ex)
            {
                // 姓名空白、背號或能力超出範圍等，由 Player 的建構子檢查。
                throw new InvalidDataException($"{where}：{ex.Message}", ex);
            }
        }
        if (players.Count == 0) throw new InvalidDataException("檔案裡沒有任何球員資料。");
        return players;
    }

    private static string Escape(string value) =>
        value.Contains(',') || value.Contains('"') ? $"\"{value.Replace("\"", "\"\"")}\"" : value;

    // 支援用雙引號包住含逗號的欄位。
    private static List<string> Split(string line)
    {
        var cells = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { cell.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else cell.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { cells.Add(cell.ToString()); cell.Clear(); }
            else cell.Append(c);
        }
        cells.Add(cell.ToString());
        return cells;
    }
}
