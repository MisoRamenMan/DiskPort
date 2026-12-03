// DiskPort のアイコン(青い 3.5インチ 2DD フロッピー)を描いて .ico と確認用 PNG を出力する。
// 使い方: dotnet run -- <出力 .ico> <確認用 .png>
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class Program
{
    static readonly int[] Sizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256];

    [STAThread]
    static void Main(string[] args)
    {
        string icoPath = args[0], previewPath = args[1];
        var pngs = Sizes.Select(s => (Size: s, Png: Render(s))).ToList();
        WriteIco(icoPath, pngs);
        WritePreview(previewPath);
        Console.WriteLine($"wrote {icoPath} ({pngs.Count} sizes) and {previewPath}");
    }

    static SolidColorBrush B(string hex) => new((Color)ColorConverter.ConvertFromString(hex));

    static LinearGradientBrush G(string a, string b, double angle = 90) =>
        new((Color)ColorConverter.ConvertFromString(a), (Color)ColorConverter.ConvertFromString(b), angle);

    /// <summary>256x256 の座標で描き、size に縮小する。小さいサイズは線を太く・細部を省く。</summary>
    static void Draw(DrawingContext dc, int size)
    {
        bool tiny = size <= 24, small = size <= 48;
        double outline = Math.Max(6, 256.0 / size * 1.1);   // 最低でも約1px

        // 本体(右上の角が斜めに欠けている)
        var body = Geometry.Parse("M24,10 H220 L246,36 V230 Q246,246 230,246 H26 Q10,246 10,230 V26 Q10,10 24,10 Z");
        dc.DrawGeometry(G("#6C9DE6", "#3E6DC0"), new Pen(B("#1D3768"), outline) { LineJoin = PenLineJoin.Round }, body);

        // シャッターのくぼみ
        dc.DrawRectangle(B("#33000000"), null, new Rect(50, 10 + outline / 2, 148, tiny ? 92 : 96));

        // 金属シャッター
        var metal = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0), EndPoint = new Point(1, 0.4),
            GradientStops =
            {
                new GradientStop((Color)ColorConverter.ConvertFromString("#DADDE1"), 0),
                new GradientStop((Color)ColorConverter.ConvertFromString("#F4F5F6"), 0.3),
                new GradientStop((Color)ColorConverter.ConvertFromString("#B9BEC5"), 0.7),
                new GradientStop((Color)ColorConverter.ConvertFromString("#D3D6DA"), 1),
            }
        };
        var shutterRect = new Rect(66, 10 + outline / 2, 120, tiny ? 84 : 88);
        dc.DrawRectangle(metal, new Pen(B("#6B727A"), Math.Max(3, outline * 0.6)), shutterRect);
        // 窓(右寄り)
        dc.DrawRectangle(B("#24447E"), null, new Rect(tiny ? 132 : 140, 26, tiny ? 38 : 30, tiny ? 56 : 58));

        // ラベル
        var label = new Rect(38, 128, 180, small ? 118 - outline / 2 : 106);
        dc.DrawRoundedRectangle(B("#F8F6F0"), new Pen(B("#1D3768"), tiny ? 0 : outline * 0.5), label, 8, 8);
        if (!small)
        {
            // ラベルの上帯と罫線
            dc.DrawRectangle(B("#3E6DC0"), null, new Rect(38, 128, 180, 14));
            var line = new Pen(B("#D3CDBE"), 4);
            dc.DrawLine(line, new Point(54, 176), new Point(202, 176));
            dc.DrawLine(line, new Point(54, 204), new Point(202, 204));
        }

        // 書き込み禁止ノッチ(左下)
        if (size >= 32)
            dc.DrawRectangle(B("#1A1A1C"), null, new Rect(18, 214, 14, 14));
    }

    static byte[] Render(int size)
    {
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(size / 256.0, size / 256.0));
            Draw(dc, size);
        }
        var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(dv);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }

    /// <summary>PNG を埋め込んだ .ico(Vista 以降の形式)を書く。</summary>
    static void WriteIco(string path, List<(int Size, byte[] Png)> images)
    {
        using var fs = File.Create(path);
        using var w = new BinaryWriter(fs);
        w.Write((short)0); w.Write((short)1); w.Write((short)images.Count);
        int offset = 6 + 16 * images.Count;
        foreach (var (s, png) in images)
        {
            w.Write((byte)(s >= 256 ? 0 : s)); w.Write((byte)(s >= 256 ? 0 : s));
            w.Write((byte)0); w.Write((byte)0);
            w.Write((short)1); w.Write((short)32);
            w.Write(png.Length); w.Write(offset);
            offset += png.Length;
        }
        foreach (var (_, png) in images) w.Write(png);
    }

    /// <summary>各サイズを実寸で並べた確認用画像(明るい背景と暗い背景)。</summary>
    static void WritePreview(string path)
    {
        int[] show = [16, 24, 32, 48, 64, 128, 256];
        int w = show.Sum() + 20 * (show.Length + 1), h = (256 + 40) * 2;
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, w, h / 2));
            dc.DrawRectangle(B("#202124"), null, new Rect(0, h / 2, w, h / 2));
            for (int row = 0; row < 2; row++)
            {
                double x = 20;
                foreach (var s in show)
                {
                    double y = row * h / 2 + 20 + (256 - s);
                    dc.PushTransform(new TranslateTransform(x, y));
                    dc.PushTransform(new ScaleTransform(s / 256.0, s / 256.0));
                    Draw(dc, s);
                    dc.Pop(); dc.Pop();
                    x += s + 20;
                }
            }
        }
        var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(dv);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(path);
        enc.Save(fs);
    }
}
