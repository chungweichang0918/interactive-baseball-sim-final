
namespace Baseball.WinForms.Widgets;

// 視角背景內嵌在組件中，部署時不需要另外尋找圖片目錄。
internal static class StadiumPainter
{
    public static Bitmap Load(bool pitching)
    {
        string name = pitching ? "DomePitching.png" : "DomeBatting.png";
        using var stream = typeof(StadiumPainter).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"缺少球場背景 {name}。");
        using var image = Image.FromStream(stream);
        return new Bitmap(image);
    }
}
