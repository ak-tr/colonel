using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;

namespace Colonel;

/// Shows EmojiImages' pictures in an Image, reusing one bitmap: copying pixels into it is much quicker
/// than making a new one on every key press.
internal sealed class Picture(Image image)
{
    private WriteableBitmap? bitmap;
    private byte[]? shown;

    public void Show(byte[]? pixels)
    {
        if (ReferenceEquals(pixels, shown)) return;
        shown = pixels;
        if (pixels == null)
        {
            image.Source = null;
            return;
        }
        var size = (int)Math.Sqrt(pixels.Length / 4);
        if (bitmap == null || bitmap.PixelWidth != size) bitmap = new WriteableBitmap(size, size);
        using (var stream = bitmap.PixelBuffer.AsStream()) stream.Write(pixels);
        bitmap.Invalidate();
        image.Source = bitmap;
    }
}
