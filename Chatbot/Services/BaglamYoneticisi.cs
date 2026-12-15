using Chatbot.Models;

namespace Chatbot.Services;

/// <summary>
/// Modelin bağlam penceresi sınırlıdır. Bu sınıf, geçmişin en yeni kısmını
/// mesaj sayısı ve toplam karakter sınırını aşmayacak şekilde seçer.
/// </summary>
public static class BaglamYoneticisi
{
    /// <summary>
    /// Geçmişin sondan başlayarak sığan kısmını döndürür. En son mesaj her zaman korunur;
    /// kesilen bölüm bir asistan mesajıyla başlıyorsa o da atılır ki bağlam bir soruyla başlasın.
    /// </summary>
    public static IReadOnlyList<Mesaj> Kirp(IReadOnlyList<Mesaj> gecmis, int enFazlaMesaj, int enFazlaKarakter)
    {
        if (enFazlaMesaj < 1) throw new ArgumentOutOfRangeException(nameof(enFazlaMesaj));
        if (enFazlaKarakter < 1) throw new ArgumentOutOfRangeException(nameof(enFazlaKarakter));
        if (gecmis.Count == 0) return Array.Empty<Mesaj>();

        var secilen = new List<Mesaj>();
        var toplam = 0;
        for (var i = gecmis.Count - 1; i >= 0; i--)
        {
            var mesaj = gecmis[i];
            var sigmiyor = secilen.Count >= enFazlaMesaj || toplam + mesaj.Icerik.Length > enFazlaKarakter;
            if (sigmiyor && secilen.Count > 0) break;
            secilen.Add(mesaj);
            toplam += mesaj.Icerik.Length;
        }
        secilen.Reverse();

        while (secilen.Count > 1 && secilen[0].Rol == MesajRolu.Asistan)
            secilen.RemoveAt(0);
        return secilen;
    }
}
