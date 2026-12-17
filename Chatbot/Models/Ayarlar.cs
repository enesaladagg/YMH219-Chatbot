using Chatbot.Services;

namespace Chatbot.Models;

/// <summary>
/// Uygulama ayarları; ayarlar.json dosyasına yazılır. Dosya elle bozulmuş olabileceği için
/// okunduktan sonra Dogrula() ile geçersiz değerler güvenli aralığa çekilir.
/// API anahtarı bilerek burada tutulmaz.
/// </summary>
public sealed class Ayarlar
{
    /// <summary>Varsayılan bulut servisi: Groq (ücretsiz katmanı var, OpenAI uyumlu).</summary>
    public const string VarsayilanBulutAdresi = "https://api.groq.com/openai/v1";
    public const double VarsayilanSicaklik = 0.7;
    public const double EnDusukSicaklik = 0.0;
    public const double EnYuksekSicaklik = 2.0;
    public const int VarsayilanBaglamMesajSiniri = 20;
    public const int EnAzBaglamMesaji = 2;
    public const int EnFazlaBaglamMesaji = 200;
    public const int EnKucukPencereGenisligi = 400;
    public const int EnKucukPencereYuksekligi = 300;
    public const int EnBuyukPencereBoyutu = 10_000;

    public SaglayiciTuru SaglayiciTuru { get; set; } = SaglayiciTuru.Ollama;
    public string OllamaAdresi { get; set; } = OllamaSaglayici.VarsayilanAdres;
    public string BulutAdresi { get; set; } = VarsayilanBulutAdresi;

    /// <summary>En son seçilen model; boşsa arayüz tercih edilen modeli seçer.</summary>
    public string SonModel { get; set; } = "";

    public double Sicaklik { get; set; } = VarsayilanSicaklik;
    public int BaglamMesajSiniri { get; set; } = VarsayilanBaglamMesajSiniri;
    /// <summary>
    /// Eski sürümlerden kalan koyu tema bayrağı. Yeni tercih <see cref="TemaModu"/>'dur; bu alan geriye uyumluluk için
    /// okunur (TemaModu yoksa) ve uygulanan temaya göre güncel tutulur.
    /// </summary>
    public bool KoyuTema { get; set; }

    /// <summary>Açık / Koyu / Sistem. Eski ayar dosyalarında yoktur (null); Dogrula() onu KoyuTema'dan türetir.</summary>
    public TemaModu? TemaModu { get; set; }
    public string SonPersonaId { get; set; } = PersonaKatalogu.VarsayilanId;

    /// <summary>"Özel" rolün sistem talimatı; kullanıcı Ayarlar'dan yazar.</summary>
    public string OzelTalimat { get; set; } = "";

    /// <summary>Yanıt parça parça (yazılırken) gösterilsin mi?</summary>
    public bool AkisAcik { get; set; } = true;

    /// <summary>Son pencere boyutu; null ise varsayılan boyut kullanılır.</summary>
    public int? PencereGenisligi { get; set; }
    public int? PencereYuksekligi { get; set; }

    /// <summary>
    /// Uzun kod blokları sohbette küçük bir kart olarak gösterilip sağdaki kod panelinde mi açılsın?
    /// false ise eskisi gibi tüm kod sohbetin içinde gösterilir.
    /// </summary>
    public bool KodPaneliKullan { get; set; } = true;

    /// <summary>Kod panelinin kullanıcının sürükleyerek ayarladığı genişliği (piksel); null ise pencereye göre seçilir.</summary>
    public int? KodPaneliGenisligi { get; set; }

    /// <summary>Ayarlar penceresi değişiklikleri bir kopya üzerinde yapar; İptal edilirse asıl ayarlar bozulmaz.</summary>
    public Ayarlar Kopya() => (Ayarlar)MemberwiseClone();

    /// <summary>Geçersiz veya eksik değerleri varsayılana ya da izin verilen aralığa çeker.</summary>
    public void Dogrula()
    {
        if (!Enum.IsDefined(SaglayiciTuru)) SaglayiciTuru = SaglayiciTuru.Ollama;
        if (TemaModu is not { } mod || !Enum.IsDefined(mod)) TemaModu = KoyuTema ? Models.TemaModu.Koyu : Models.TemaModu.Acik;
        OllamaAdresi = GecerliAdres(OllamaAdresi, OllamaSaglayici.VarsayilanAdres);
        BulutAdresi = GecerliAdres(BulutAdresi, VarsayilanBulutAdresi);
        SonModel = SonModel?.Trim() ?? "";

        Sicaklik = double.IsFinite(Sicaklik)
            ? Math.Clamp(Sicaklik, EnDusukSicaklik, EnYuksekSicaklik)
            : VarsayilanSicaklik;
        BaglamMesajSiniri = Math.Clamp(BaglamMesajSiniri, EnAzBaglamMesaji, EnFazlaBaglamMesaji);

        if (string.IsNullOrWhiteSpace(SonPersonaId)) SonPersonaId = PersonaKatalogu.VarsayilanId;
        OzelTalimat ??= "";

        // Boyutlardan biri bile anlamsızsa ikisini de unut; pencere varsayılan boyutta açılır.
        if (!BoyutGecerli(PencereGenisligi, EnKucukPencereGenisligi) || !BoyutGecerli(PencereYuksekligi, EnKucukPencereYuksekligi))
        {
            PencereGenisligi = null;
            PencereYuksekligi = null;
        }
        if (KodPaneliGenisligi is { } kod && !BoyutGecerli(kod, EnKucukKodPaneliGenisligi)) KodPaneliGenisligi = null;
    }

    public const int EnKucukKodPaneliGenisligi = 200;

    /// <summary>Seçilen tema koyu mu? "Sistem" seçiliyse Windows'un ayarına (<paramref name="sistemKoyu"/>) bakılır.</summary>
    public bool KoyuMu(bool sistemKoyu) => TemaModu switch
    {
        Models.TemaModu.Koyu => true,
        Models.TemaModu.Sistem => sistemKoyu,
        Models.TemaModu.Acik => false,
        _ => KoyuTema
    };

    private static string GecerliAdres(string? adres, string varsayilan)
    {
        adres = adres?.Trim();
        return Uri.TryCreate(adres, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? adres!
            : varsayilan;
    }

    private static bool BoyutGecerli(int? deger, int enKucuk) =>
        deger is { } d && d >= enKucuk && d <= EnBuyukPencereBoyutu;
}
