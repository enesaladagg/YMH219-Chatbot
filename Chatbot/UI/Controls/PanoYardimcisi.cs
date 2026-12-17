using System.Runtime.InteropServices;

namespace Chatbot.UI.Controls;

/// <summary>"Kopyala" butonlarının ortak davranışı: metni panoya yazar, sonucu kısa bir bildirimle (toast) söyler.</summary>
internal static class PanoYardimcisi
{
    /// <param name="kaynak">Tıklanan buton; bildirim bunun penceresinde gösterilir.</param>
    /// <param name="metin">Panoya yazılacak metin.</param>
    /// <param name="basariBildirimi">
    /// false ise başarıda bildirim gösterilmez (buton onay işaretiyle kendisi söyler); hata her zaman bildirilir.
    /// </param>
    /// <returns>Metin panoya yazıldıysa true.</returns>
    public static bool Kopyala(Control kaynak, string metin, bool basariBildirimi = true)
    {
        // Clipboard.SetText boş metni kabul etmez.
        if (string.IsNullOrEmpty(metin)) return false;
        try
        {
            Clipboard.SetText(metin);
            if (basariBildirimi) Bildirim.Goster(kaynak, "Panoya kopyalandı");
            return true;
        }
        catch (ExternalException)
        {
            // Pano başka bir programca kilitliyse kopyalama başarısız olur.
            Bildirim.Goster(kaynak, "Kopyalanamadı: pano başka bir programca kullanılıyor", BildirimTuru.Hata);
            return false;
        }
    }
}
