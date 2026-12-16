using Chatbot.Models;

namespace Chatbot.Services;

/// <summary>Ayarları uygulama klasöründeki ayarlar.json dosyasından okur ve oraya yazar.</summary>
public sealed class AyarDeposu
{
    public const string DosyaAdi = "ayarlar.json";

    public AyarDeposu(UygulamaKlasoru klasor)
    {
        Yol = klasor.Yol(DosyaAdi);
    }

    public string Yol { get; }

    /// <summary>Kayıtlı ayarları döndürür. Dosya yoksa veya bozuksa varsayılan ayarlar gelir.</summary>
    public Ayarlar Yukle()
    {
        var ayarlar = JsonDosyasi.Oku<Ayarlar>(Yol) ?? new Ayarlar();
        ayarlar.Dogrula();
        return ayarlar;
    }

    /// <summary>Ayarları doğrulayıp kaydeder. Dosyaya yazılamazsa false döner (uygulama çalışmaya devam eder).</summary>
    public bool Kaydet(Ayarlar ayarlar)
    {
        ArgumentNullException.ThrowIfNull(ayarlar);
        ayarlar.Dogrula();
        try
        {
            JsonDosyasi.Yaz(Yol, ayarlar);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
