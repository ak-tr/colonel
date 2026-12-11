using System.Collections.Concurrent;
using System.IO.Compression;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct2D.Common;
using Windows.Win32.Graphics.DirectWrite;
using Windows.Win32.Graphics.Dxgi.Common;
using Windows.Win32.Graphics.Imaging;

namespace Colonel;

/// Emoji drawn into pictures on a background thread, and kept on disk.
/// WinUI draws Windows 11's colour emoji on the GPU, on the UI thread, and the first time it draws each one
/// can take 50–100 ms: eight new emoji in the popup froze it for most of a second. Drawn here instead, every
/// emoji once, off the UI thread, and the popup only shows pictures.
internal static class EmojiImages
{
    /// The emoji's font size, for the box its picture fills.
    private const double FontRatio = 20.0 / 28;
    private const string CacheFormat = "Colonel emoji pictures 1";

    private static readonly ConcurrentDictionary<string, byte[]> drawn = new();
    private static readonly BlockingCollection<(string[] Emoji, Action Done)> urgent = [];
    /// The pictures' width in pixels, for the display's scale.
    private static volatile int pixels = 28;
    /// Every emoji Colonel can suggest, drawn whenever there's nothing more urgent.
    private static volatile string[] everyEmoji = [];

    static EmojiImages()
    {
        new Thread(Run) { IsBackground = true, Name = "Colonel emoji", Priority = ThreadPriority.BelowNormal }.Start();
    }

    /// The box the pictures fill, in the popup's units (1/96 inch), and the display's scale, so they're
    /// drawn pixel for pixel. Changing either starts over, from the pictures on disk for that size.
    public static void SetSize(double box, double scale)
    {
        var value = (int)Math.Round(box * scale);
        if (value == pixels) return;
        pixels = value;
        urgent.Add(([], () => { })); // wake the drawing thread
    }

    /// Draws these soon, and then calls `done` on the drawing thread.
    public static void Draw(IEnumerable<string> emoji, Action done) => urgent.Add(([.. emoji], done));

    /// Draws these when there's nothing more urgent, so they're ready before anyone types them.
    public static void DrawAll(IEnumerable<string> emoji)
    {
        everyEmoji = [.. emoji];
        urgent.Add(([], () => { }));
    }

    public static bool IsDrawn(string emoji) => drawn.ContainsKey(emoji);

    /// An emoji's picture: premultiplied BGRA pixels in a square. Null until it's drawn.
    public static byte[]? Pixels(string emoji) => drawn.GetValueOrDefault(emoji);

    private static void Run()
    {
        var drawer = new Drawer();
        int size = 0, next = 0;
        var changed = false;
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        while (true)
        {
            if (size != pixels)
            {
                size = pixels;
                drawn.Clear();
                Load(size);
                next = 0;
                changed = false;
                started = System.Diagnostics.Stopwatch.GetTimestamp();
            }
            var all = everyEmoji;
            // Background drawing goes one emoji at a time, so what's typed never waits behind more than one.
            if (urgent.TryTake(out var job, next < all.Length ? 0 : Timeout.Infinite))
            {
                foreach (var emoji in job.Emoji) changed |= DrawOne(drawer, emoji, size);
                job.Done();
                continue;
            }
            changed |= DrawOne(drawer, all[next++], size);
            if (next == all.Length && changed)
            {
                Log.Write($"drew {all.Length} emoji in {System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalSeconds:F1} s");
                Save(size);
                changed = false;
            }
        }
    }

    private static bool DrawOne(Drawer drawer, string emoji, int size)
    {
        if (drawn.ContainsKey(emoji)) return false;
        try
        {
            var bytes = drawer.Draw(emoji, size);
            if (size != pixels) return false; // the scale changed meanwhile
            drawn[emoji] = bytes;
            return true;
        }
        catch (Exception e)
        {
            Log.Write($"couldn't draw an emoji: {e.Message}");
            return false;
        }
    }

    // MARK: The pictures on disk, so they're drawn only once per emoji font and display scale.

    private static string CachePath(int size) => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Colonel", $"emoji-{size}px.cache");

    /// Changes when Windows updates its emoji font.
    private static long FontStamp()
    {
        var font = new FileInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "seguiemj.ttf"));
        return font.Exists ? font.LastWriteTimeUtc.Ticks ^ font.Length : 0;
    }

    private static void Load(int size)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            using var reader = new BinaryReader(new ZLibStream(File.OpenRead(CachePath(size)), CompressionMode.Decompress));
            if (reader.ReadString() != CacheFormat || reader.ReadInt64() != FontStamp() || reader.ReadInt32() != size) return;
            for (var count = reader.ReadInt32(); count > 0; count--)
            {
                var emoji = reader.ReadString();
                drawn[emoji] = reader.ReadBytes(size * size * 4);
            }
            Log.Write($"loaded {drawn.Count} emoji pictures in {System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0} ms");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            drawn.Clear(); // none yet, or unreadable: they'll be drawn again
        }
    }

    private static void Save(int size)
    {
        var path = CachePath(size);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var pictures = drawn.ToArray();
            using (var writer = new BinaryWriter(new ZLibStream(File.Create(path + ".new"), CompressionLevel.Fastest)))
            {
                writer.Write(CacheFormat);
                writer.Write(FontStamp());
                writer.Write(size);
                writer.Write(pictures.Length);
                foreach (var (emoji, bytes) in pictures)
                {
                    writer.Write(emoji);
                    writer.Write(bytes);
                }
            }
            File.Move(path + ".new", path, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Write($"couldn't save the emoji pictures: {e.Message}");
        }
    }

    /// Direct2D drawing into memory, in software, with the system emoji font.
    private sealed unsafe class Drawer
    {
        private readonly ID2D1Factory d2d;
        private readonly IDWriteFactory dwrite;
        private readonly IWICImagingFactory wic;
        private IDWriteTextFormat? format;
        private IWICBitmap? bitmap;
        private ID2D1RenderTarget? target;
        private ID2D1SolidColorBrush? brush;
        private int size;

        public Drawer()
        {
            PInvoke.D2D1CreateFactory(D2D1_FACTORY_TYPE.D2D1_FACTORY_TYPE_SINGLE_THREADED, typeof(ID2D1Factory).GUID, null, out var factory).ThrowOnFailure();
            d2d = (ID2D1Factory)factory;
            PInvoke.DWriteCreateFactory(DWRITE_FACTORY_TYPE.DWRITE_FACTORY_TYPE_SHARED, out dwrite).ThrowOnFailure();
            wic = (IWICImagingFactory)Activator.CreateInstance(Type.GetTypeFromCLSID(PInvoke.CLSID_WICImagingFactory)!)!;
        }

        /// The emoji's pixels, premultiplied BGRA, in a square `size` pixels wide.
        public byte[] Draw(string emoji, int size)
        {
            if (size != this.size || format == null || bitmap == null || target == null || brush == null)
            {
                dwrite.CreateTextFormat("Segoe UI Emoji", null, DWRITE_FONT_WEIGHT.DWRITE_FONT_WEIGHT_NORMAL,
                    DWRITE_FONT_STYLE.DWRITE_FONT_STYLE_NORMAL, DWRITE_FONT_STRETCH.DWRITE_FONT_STRETCH_NORMAL,
                    (float)(FontRatio * size), "en-us", out format);
                format.SetTextAlignment(DWRITE_TEXT_ALIGNMENT.DWRITE_TEXT_ALIGNMENT_CENTER);
                format.SetParagraphAlignment(DWRITE_PARAGRAPH_ALIGNMENT.DWRITE_PARAGRAPH_ALIGNMENT_CENTER);
                format.SetWordWrapping(DWRITE_WORD_WRAPPING.DWRITE_WORD_WRAPPING_NO_WRAP);
                var pixelFormat = PInvoke.GUID_WICPixelFormat32bppPBGRA;
                wic.CreateBitmap((uint)size, (uint)size, &pixelFormat, WICBitmapCreateCacheOption.WICBitmapCacheOnLoad, out bitmap);
                var properties = new D2D1_RENDER_TARGET_PROPERTIES
                {
                    type = D2D1_RENDER_TARGET_TYPE.D2D1_RENDER_TARGET_TYPE_SOFTWARE,
                    pixelFormat = new D2D1_PIXEL_FORMAT
                    {
                        format = DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM,
                        alphaMode = D2D1_ALPHA_MODE.D2D1_ALPHA_MODE_PREMULTIPLIED,
                    },
                };
                d2d.CreateWicBitmapRenderTarget(bitmap, &properties, out target);
                target.SetTextAntialiasMode(D2D1_TEXT_ANTIALIAS_MODE.D2D1_TEXT_ANTIALIAS_MODE_GRAYSCALE);
                var black = new D2D1_COLOR_F { a = 1 };
                target.CreateSolidColorBrush(&black, null, out brush);
                this.size = size;
            }
            // Your own shortcodes can be any text, such as ¯\_(ツ)_/¯: shrunk to fit.
            var layout = Layout(emoji, size);
            target.BeginDraw();
            var clear = default(D2D1_COLOR_F);
            target.Clear(&clear);
            target.DrawTextLayout(default, layout, brush, D2D1_DRAW_TEXT_OPTIONS.D2D1_DRAW_TEXT_OPTIONS_ENABLE_COLOR_FONT);
            target.EndDraw().ThrowOnFailure();
            var bytes = new byte[size * size * 4];
            bitmap.CopyPixels(null, (uint)size * 4, (uint)bytes.Length, bytes);
            return bytes;
        }

        /// The text centred in the square, in a font small enough for it to fit.
        private IDWriteTextLayout Layout(string text, int size)
        {
            dwrite.CreateTextLayout(text, (uint)text.Length, format, size, size, out var layout);
            layout.GetMetrics(out var metrics);
            if (metrics.widthIncludingTrailingWhitespace > size)
            {
                var range = new DWRITE_TEXT_RANGE { startPosition = 0, length = (uint)text.Length };
                layout.SetFontSize((float)(FontRatio * size * size / metrics.widthIncludingTrailingWhitespace), range);
            }
            return layout;
        }
    }
}
