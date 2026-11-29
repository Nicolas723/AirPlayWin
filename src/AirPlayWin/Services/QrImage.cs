using System.Windows.Media.Imaging;

namespace AirPlayWin.Services;

public static class QrImage
{
    public static BitmapImage? Make(string text, int pixelsPerModule = 8)
    {
        if (string.IsNullOrEmpty(text)) return null;
        using var gen = new QRCoder.QRCodeGenerator();
        using var data = gen.CreateQrCode(text, QRCoder.QRCodeGenerator.ECCLevel.M);
        byte[] png = new QRCoder.PngByteQRCode(data).GetGraphic(pixelsPerModule);
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.StreamSource = new MemoryStream(png);
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }
}
