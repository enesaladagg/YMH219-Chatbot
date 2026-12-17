using System.Runtime.InteropServices;

namespace Chatbot.UI.Controls;

/// <summary>"Kopyala" bağlantılarının ortak davranışı: metni panoya yazar, sonucu kısa bir bildirimle (toast) söyler.</summary>
internal static class PanoYardimcisi
{
    /// <param name="kaynak">Tıklanan bağlantı; bildirim bunun penceresinde gösterilir.</param>
    /// <param name="metin">Panoya yazılacak metin.</param>
    public static void Kopyala(Control kaynak, string metin)
    {
        // Clipboard.SetText boş metni kabul etmez.
        if (string.IsNullOrEmpty(metin)) return;
        try
        {
            Clipboard.SetText(metin);
            Bildirim.Goster(kaynak, "Panoya kopyalandı");
        }
        catch (ExternalException)
        {
            // Pano başka bir programca kilitliyse kopyalama başarısız olur.
            Bildirim.Goster(kaynak, "Kopyalanamadı: pano başka bir programca kullanılıyor", BildirimTuru.Hata);
        }
    }
}
