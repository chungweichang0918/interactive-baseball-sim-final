using System.Text.Json;
using System.Text.Encodings.Web;

namespace BaseballMidterm.Services;

// 存取介面讓期末能另寫 SqlServerRepository，不需修改比賽引擎。
public interface IRepository<T>
{
    List<T> Load();
    void Save(IEnumerable<T> items);
}

public sealed class JsonRepository<T> : IRepository<T>
{
    private readonly string path;
    private readonly Action<List<T>> validate;
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public JsonRepository(string path, Action<List<T>> validate)
    {
        this.path = Path.GetFullPath(path);
        this.validate = validate;
    }

    public List<T> Load()
    {
        if (!File.Exists(path)) return [];
        try
        {
            var items = JsonSerializer.Deserialize<List<T>>(File.ReadAllText(path), Options)
                ?? throw new JsonException("資料不可為 null。");
            validate(items);
            return items;
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidDataException)
        {
            throw new InvalidDataException($"資料檔無效：{path}。請先備份並修復檔案；程式不會覆寫損壞資料。", ex);
        }
    }

    public void Save(IEnumerable<T> items)
    {
        var snapshot = items.ToList();
        validate(snapshot);
        if (File.Exists(path)) Load();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(snapshot, Options));
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}
