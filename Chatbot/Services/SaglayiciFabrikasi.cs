using Chatbot.Models;

namespace Chatbot.Services;

/// <summary>
/// Ayarlara bakarak doğru LLM sağlayıcısını oluşturur (Fabrika deseni). Arayüz hangi sınıfın
/// oluşturulacağını bilmez; yalnızca ILlmSaglayici ile çalışır.
/// </summary>
public static class SaglayiciFabrikasi
{
    /// <summary>Ayarlardaki sağlayıcı türüne göre yeni bir sağlayıcı oluşturur.</summary>
    /// <param name="apiAnahtari">Bulut API için anahtar; null ise <see cref="ApiAnahtariOkuyucu"/> ile aranır.</param>
    /// <exception cref="ArgumentException">Adres geçerli bir http(s) adresi değilse.</exception>
    public static ILlmSaglayici Olustur(Ayarlar ayarlar, string? apiAnahtari = null)
    {
        ArgumentNullException.ThrowIfNull(ayarlar);
        if (ayarlar.SaglayiciTuru == SaglayiciTuru.Bulut)
            return new OpenAiUyumluSaglayici(ayarlar.BulutAdresi, apiAnahtari ?? ApiAnahtariOkuyucu.Oku());

        if (!Uri.TryCreate(ayarlar.OllamaAdresi, UriKind.Absolute, out var adres)
            || (adres.Scheme != Uri.UriSchemeHttp && adres.Scheme != Uri.UriSchemeHttps))
            throw new ArgumentException("Geçerli bir Ollama adresi girilmelidir.", nameof(ayarlar));
        return new OllamaSaglayici(ayarlar.OllamaAdresi);
    }

    /// <summary>Bağlantı göstergesinde kullanılacak kısa ad: "Ollama" veya "Bulut API (api.groq.com)".</summary>
    public static string KisaAd(Ayarlar ayarlar)
    {
        ArgumentNullException.ThrowIfNull(ayarlar);
        if (ayarlar.SaglayiciTuru != SaglayiciTuru.Bulut) return "Ollama";
        return Uri.TryCreate(ayarlar.BulutAdresi, UriKind.Absolute, out var uri)
            ? $"Bulut API ({uri.Host})"
            : "Bulut API";
    }
}
