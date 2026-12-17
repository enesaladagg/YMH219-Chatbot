using System.Runtime.InteropServices;

namespace Chatbot.UI.Controls;

/// <summary>"Kopyala" bağlantılarının ortak davranışı: metni panoya yazar, sonucu bağlantıda kısa süre gösterir.</summary>
internal static class PanoYardimcisi
{
    /// <param name="baglanti">Tıklanan bağlantı; sonuç ("Kopyalandı ✓") bunun yazısında gösterilir.</param>
    /// <param name="metin">Panoya yazılacak metin.</param>
    /// <param name="normalYazi">1,5 saniye sonra bağlantıya geri yazılacak asıl yazı.</param>
    public static void Kopyala(LinkLabel baglanti, string metin, string normalYazi)
    {
        // Clipboard.SetText boş metni kabul etmez.
        if (string.IsNullOrEmpty(metin)) return;
        try
        {
            Clipboard.SetText(metin);
            baglanti.Text = "Kopyalandı ✓";
        }
        catch (ExternalException)
        {
            // Pano başka bir programca kilitliyse kopyalama sessizce başarısız olur.
            baglanti.Text = "Kopyalanamadı";
        }

        var zamanlayici = new System.Windows.Forms.Timer { Interval = 1500 };
        zamanlayici.Tick += (_, _) =>
        {
            zamanlayici.Dispose();
            if (!baglanti.IsDisposed) baglanti.Text = normalYazi;
        };
        zamanlayici.Start();
    }
}
