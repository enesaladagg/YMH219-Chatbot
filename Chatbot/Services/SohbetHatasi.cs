namespace Chatbot.Services;

/// <summary>
/// Servis katmanından arayüze taşınan tek hata türü. Arayüz HttpRequestException,
/// JsonException gibi alt düzey hataları bilmek zorunda kalmaz; yalnızca Tur ve Message'a bakar.
/// </summary>
public sealed class SohbetHatasi : Exception
{
    public HataTuru Tur { get; }

    public SohbetHatasi(HataTuru tur, string mesaj, Exception? ic = null) : base(mesaj, ic)
    {
        Tur = tur;
    }

    /// <summary>Hata türüne göre kullanıcıya ne yapması gerektiğini anlatan ipucu.</summary>
    public string Ipucu => Tur switch
    {
        HataTuru.BaglantiYok => "Ollama kullanıyorsanız çalıştığından emin olun (ör. 'ollama serve'); bulut API kullanıyorsanız internet bağlantınızı ve adresi Ayarlar'dan kontrol edin.",
        HataTuru.ZamanAsimi => "Model ilk kez yükleniyor olabilir; biraz bekleyip tekrar deneyin.",
        HataTuru.ModelBulunamadi => "Modeli indirmek için terminalde 'ollama pull <model>' çalıştırın veya başka bir model seçin.",
        HataTuru.YetkisizAnahtar => "API anahtarınızı kontrol edin (CHATBOT_API_KEY ortam değişkeni veya apikey.local.json).",
        HataTuru.IstekSiniri => "Servisin istek sınırına ulaşıldı; bir süre sonra tekrar deneyin.",
        HataTuru.Iptal => "Yanıt sizin isteğinizle durduruldu.",
        _ => "Tekrar deneyin; sorun sürerse farklı bir model veya sağlayıcı seçin."
    };
}
