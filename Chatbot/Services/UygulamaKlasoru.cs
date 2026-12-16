namespace Chatbot.Services;

/// <summary>
/// Ayarların ve kayıtlı sohbetlerin tutulduğu klasör: %AppData%\YMH219-Chatbot.
/// Testler kendi geçici klasörlerini vererek gerçek verilere dokunmadan çalışır.
/// </summary>
public sealed class UygulamaKlasoru
{
    public const string KlasorAdi = "YMH219-Chatbot";

    /// <summary>Gerçek uygulama klasörü (%AppData%\YMH219-Chatbot).</summary>
    public UygulamaKlasoru()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), KlasorAdi))
    {
    }

    /// <param name="kok">Kullanılacak kök klasör (testlerde geçici klasör).</param>
    public UygulamaKlasoru(string kok)
    {
        if (string.IsNullOrWhiteSpace(kok)) throw new ArgumentException("Klasör yolu boş olamaz.", nameof(kok));
        Kok = Path.GetFullPath(kok);
    }

    public string Kok { get; }

    /// <summary>Kök klasöre göre bir dosya veya alt klasör yolu (ör. "ayarlar.json"). Klasörü oluşturmaz.</summary>
    public string Yol(string goreliYol) => Path.Combine(Kok, goreliYol);
}
