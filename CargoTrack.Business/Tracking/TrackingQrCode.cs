using QRCoder;

namespace CargoTrack.Business.Tracking;

// Kabul fişindeki QR kod (Faz 11.3). SAF: DB yok, saat yok → birim testli.
// QR'ın İÇİNE sadece herkese açık takip LİNKİ girer. Ad, telefon, adres ASLA:
// QR'ı fişi/paketi gören herkes okuyabilir; link ise zaten maskeli sayfayı açar.
public static class TrackingQrCode
{
    public static byte[] ToPng(string url, int pixelsPerModule = 6)
    {
        // Mutlak adres şart: telefon "/takip/MYC-..." gibi göreli bir yolu nereye gideceğini bilemez.
        // Sadece http/https: "javascript:..." gibi bir şey QR'a hiç girmesin.
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            throw new ArgumentException("QR kod için mutlak bir http(s) adresi gerekir.", nameof(url));

        using var generator = new QRCodeGenerator();
        // ECC seviyesi Q: kodun ~%25'i yıpransa/kirlense de okunur (fiş cepte buruşur, etiket ıslanır).
        using var data = generator.CreateQrCode(uri.AbsoluteUri, QRCodeGenerator.ECCLevel.Q);
        // PngByteQRCode: System.Drawing'e bağımlı DEĞİL (her işletim sisteminde çalışır)
        return new PngByteQRCode(data).GetGraphic(pixelsPerModule);
    }

    // Sayfaya gömmek için: <img src="data:image/png;base64,..."> → diske dosya yazılmaz, ayrı istek yok.
    public static string ToPngDataUri(string url, int pixelsPerModule = 6)
        => "data:image/png;base64," + Convert.ToBase64String(ToPng(url, pixelsPerModule));
}
