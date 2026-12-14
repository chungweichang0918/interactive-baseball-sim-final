using System.Runtime.InteropServices;
using System.Text;

namespace Baseball.WinForms.Game;

// 音效、裁判語音與應援曲。用 Windows 內建的 MCI 播放，WAV 與 MP3 都能放，也能同時放好幾個聲音。
// 找不到音檔或裝置不能用時一律安靜略過，不影響比賽。
public sealed class GameSound : IDisposable
{
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern int mciSendString(string command, StringBuilder? buffer, int size, IntPtr callback);

    private readonly string audioFolder = Path.Combine(AppContext.BaseDirectory, "Audio");
    private readonly string cheerFolder = Path.Combine(AppContext.BaseDirectory, "Cheer");
    private readonly Dictionary<string, string?> effects = [];       // 音效名稱 → 已開啟的 MCI 代號
    private readonly Dictionary<string, float> levels = [];           // 各應援曲的音量修正（分貝）
    private int nextAlias;
    private string? crowd;
    private string? song;              // 目前播放的應援曲代號
    private string songName = "";
    private float songVolume, songTarget;
    private bool muted;

    public GameSound()
    {
        string table = Path.Combine(cheerFolder, "levels.txt");
        if (!File.Exists(table)) return;
        foreach (string line in File.ReadAllLines(table))
        {
            var part = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (part.Length == 2 && part[0][0] != '#' && float.TryParse(part[1], System.Globalization.CultureInfo.InvariantCulture, out float decibels))
                levels[part[0]] = decibels;
        }
    }

    public bool Muted
    {
        get => muted;
        set
        {
            muted = value;
            if (crowd is not null) Volume(crowd, value ? 0 : 230);
            if (song is not null) Volume(song, value ? 0 : (int)songVolume);
        }
    }

    private string? Open(string path)
    {
        if (!File.Exists(path)) return null;
        string alias = $"bb{nextAlias++}";
        return mciSendString($"open \"{path}\" type mpegvideo alias {alias}", null, 0, IntPtr.Zero) == 0 ? alias : null;
    }

    private static void Volume(string alias, int volume) =>
        mciSendString($"setaudio {alias} volume to {Math.Clamp(volume, 0, 1000)}", null, 0, IntPtr.Zero);

    // 播一次音效：bat_crack、glove_pop、swing、ball_land、cheer、groan、ump_strike……
    public void Play(string name, int volume = 800)
    {
        if (muted) return;
        if (!effects.TryGetValue(name, out string? alias)) effects[name] = alias = Open(Path.Combine(audioFolder, name + ".wav"));
        if (alias is null) return;
        Volume(alias, volume);
        mciSendString($"play {alias} from 0", null, 0, IntPtr.Zero);
    }

    // 比賽中持續的觀眾聲。
    public void Crowd(bool on)
    {
        if (on && crowd is null)
        {
            crowd = Open(Path.Combine(audioFolder, "crowd_loop.wav"));
            if (crowd is null) return;
            Volume(crowd, muted ? 0 : 230);
            mciSendString($"play {crowd} repeat", null, 0, IntPtr.Zero);
        }
        else if (!on && crowd is not null)
        {
            mciSendString($"close {crowd}", null, 0, IntPtr.Zero);
            crowd = null;
        }
    }

    // 應援曲：依序找第一首有錄音檔的來放（打者自己的歌、球隊的嗆司曲……）；都沒有就安靜。
    // quiet 用在球打進場內時，把音樂壓低才聽得到擊球與接球。每次畫面更新呼叫一次，音量會慢慢靠過去。
    public void Cheer(IEnumerable<string> preferred, bool quiet, double elapsedMs)
    {
        string wanted = preferred.FirstOrDefault(name => SongPath(name) is not null) ?? "";
        if (wanted != songName && songVolume < 40)
        {
            if (song is not null) mciSendString($"close {song}", null, 0, IntPtr.Zero);
            song = null;
            songName = wanted;
            if (wanted != "" && (song = Open(SongPath(wanted)!)) is not null)
            {
                Volume(song, 0);
                mciSendString($"play {song} repeat", null, 0, IntPtr.Zero);
            }
        }
        float gain = MathF.Pow(10, levels.GetValueOrDefault(songName) / 20f);
        songTarget = wanted == songName && song is not null ? (quiet ? 150 : 420) * gain : 0;
        float step = (float)(elapsedMs * (songTarget < songVolume ? 0.9 : 0.5));
        songVolume = songVolume < songTarget ? Math.Min(songTarget, songVolume + step) : Math.Max(songTarget, songVolume - step);
        if (song is not null) Volume(song, muted ? 0 : (int)songVolume);
    }

    private string? SongPath(string name)
    {
        foreach (string extension in new[] { ".mp3", ".wav" })
        {
            string path = Path.Combine(cheerFolder, name + extension);
            if (File.Exists(path)) return path;
        }
        return null;
    }

    public void Dispose()
    {
        foreach (string? alias in effects.Values.Append(crowd).Append(song))
            if (alias is not null) mciSendString($"close {alias}", null, 0, IntPtr.Zero);
    }
}

// 使用者在這次執行中選的遊戲選項，各視窗共用。
public static class GameOptions
{
    public static int LevelIndex { get; set; } = 1;            // 0 簡單、1 普通、2 困難
    public static int UmpireMode { get; set; } = 1;            // 裁判誤判：0 很少、1 普通、2 常見
    public static bool Replays { get; set; } = true;
    public static bool Muted { get; set; }

    public static readonly string[] UmpireModes = ["很少", "普通", "常見"];
    public static readonly double[] UmpireScales = [0.4, 1, 2.2];
    public static Difficulty Level => Difficulty.All[LevelIndex];
    public static double UmpireScale => UmpireScales[UmpireMode];
}
