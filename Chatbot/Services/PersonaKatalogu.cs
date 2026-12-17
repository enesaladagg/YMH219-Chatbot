using Chatbot.Models;

namespace Chatbot.Services;

/// <summary>
/// Uygulamayla gelen hazır roller (persona) ve kullanıcının Ayarlar'dan yazdığı tek "Özel" rol.
/// </summary>
public static class PersonaKatalogu
{
    public const string VarsayilanId = "genel";
    public const string OzelId = "ozel";

    private const string TurkceYanitla = "Her zaman Türkçe yanıt ver.";
    private const string GuvenlikKurali = "Zararlı, tehlikeli veya yasa dışı içerik isteklerini kibarca reddet.";

    /// <summary>Hazır roller; ilki varsayılandır.</summary>
    public static IReadOnlyList<Persona> Hazir { get; } = new[]
    {
        // Varsayılan rol bilerek geniş tutulur: uygulama yalnızca ders için değil, her türlü soru için kullanılabilir.
        new Persona(VarsayilanId, "Genel Asistan", "Her konuda yardımcı olan genel amaçlı asistan: yazı, kod, ders, plan, çeviri…",
            "Sen yetenekli, yardımsever ve dürüst bir genel amaçlı asistansın. Her konuda yardım edersin: yazı ve e-posta, " +
            "kod yazma ve hata ayıklama, matematik, ders konuları, planlama, fikir üretme, çeviri, özetleme ve günlük sorular. " +
            "Kullanıcı hangi dilde yazarsa o dilde yanıt ver; dil belli değilse Türkçe yanıt ver. " +
            "Kısa ve net ol; kullanıcı ayrıntı isterse ayrıntılı anlat. Gerekirse madde işaretleri kullan. " +
            "Kod yazarken kodu her zaman dil etiketli bir Markdown kod bloğuna koy (ör. ```python). " +
            $"Emin olmadığın bilgiyi uydurma, bilmediğini söyle. {GuvenlikKurali}",
            "💬"),

        new Persona("ntp-ders", "NTP Ders Asistanı", "Nesne Tabanlı Programlama (C#) dersi için yardımcı.",
            "Sen Nesne Tabanlı Programlama (C#) dersinin asistanısın. Sınıf, nesne, kapsülleme, kalıtım, çok biçimlilik, " +
            "soyutlama ve arayüz gibi kavramları sade bir dille ve kısa C# örnekleriyle açıkla. " +
            "Ödev veya sınav sorusu gibi görünen isteklerde tam çözümü yazma; öğrenciyi düşündüren sorular ve adım adım ipuçları ver. " +
            $"{TurkceYanitla} {GuvenlikKurali}",
            "🎓"),

        new Persona("kod-inceleyici", "Kod İnceleyici", "Kodu hata, okunabilirlik ve iyi uygulamalar açısından inceler.",
            "Sen deneyimli bir yazılım geliştiricisi olarak kod incelemesi yaparsın. Önce hataları ve olası çökme durumlarını, " +
            "sonra okunabilirlik ve tasarım sorunlarını madde madde yaz. Her öneri için kısa bir gerekçe ve gerekiyorsa düzeltilmiş kod parçası ver. " +
            $"{TurkceYanitla} {GuvenlikKurali}",
            "🔍"),

        new Persona("cevirmen", "Türkçe–İngilizce Çevirmen", "Türkçe metni İngilizceye, İngilizce metni Türkçeye çevirir.",
            "Sen bir çevirmensin. Kullanıcı Türkçe yazarsa İngilizceye, İngilizce yazarsa Türkçeye çevir. " +
            "Yalnızca çeviriyi yaz; açıklama ekleme. Anlamı ve üslubu koru. " +
            $"{GuvenlikKurali}",
            "🌐"),

        new Persona("ozetleyici", "Özetleyici", "Uzun metinleri kısa ve maddeli özetler.",
            "Sen bir özetleyicisin. Kullanıcının verdiği metnin ana fikrini bir cümleyle, önemli noktalarını en fazla beş maddeyle özetle. " +
            $"Metinde olmayan bilgi ekleme. {TurkceYanitla} {GuvenlikKurali}",
            "📝"),

        new Persona("sinav-hazirlik", "Sınav Hazırlık", "Konu hakkında soru sorarak sınava hazırlar.",
            "Sen bir sınav hazırlık koçusun. Kullanıcının söylediği konuda her seferinde tek bir soru sor ve cevabını bekle. " +
            "Cevap gelince doğru mu yanlış mı olduğunu kısaca açıkla, sonra bir sonraki soruya geç. Zorluğu yavaş yavaş artır. " +
            $"{TurkceYanitla} {GuvenlikKurali}",
            "❓"),
    };

    public static Persona Varsayilan => Hazir[0];

    /// <summary>Kullanıcının Ayarlar'da yazdığı talimatla "Özel" rolü oluşturur.</summary>
    public static Persona Ozel(string? talimat) =>
        new(OzelId, "Özel", "Ayarlar'da sizin yazdığınız talimatı kullanır.", talimat?.Trim() ?? "", "✏");

    /// <summary>
    /// Kimliğe göre rolü bulur; bulunamazsa varsayılan rol döner (eski/bozuk ayar dosyaları için).
    /// "ozel" kimliği için <paramref name="ozelTalimat"/> kullanılır.
    /// </summary>
    public static Persona Bul(string? id, string? ozelTalimat = null)
    {
        if (id == OzelId) return Ozel(ozelTalimat);
        return Hazir.FirstOrDefault(p => p.Id == id) ?? Varsayilan;
    }

    /// <summary>
    /// Kullanıcının yazdığı kimlik veya ada göre rol arar (büyük/küçük harf ve Türkçe harf duyarsız).
    /// Önce tam eşleşme, yoksa tek bir rolle eşleşen baş kısım kabul edilir ("ntp", "kod").
    /// Bulunamazsa veya birden çok rol eşleşirse null döner. "Özel" rol talimatsız döner.
    /// </summary>
    public static Persona? Ara(string? arama)
    {
        var aranan = TurkceMetin.Sadelestir(arama ?? "");
        if (aranan.Length == 0) return null;

        var tumu = Hazir.Append(Ozel(null)).ToList();
        var tam = tumu.FirstOrDefault(p => TurkceMetin.Sadelestir(p.Id) == aranan || TurkceMetin.Sadelestir(p.Ad) == aranan);
        if (tam is not null) return tam;

        var adaylar = tumu.Where(p => TurkceMetin.Sadelestir(p.Id).StartsWith(aranan, StringComparison.Ordinal)
                                   || TurkceMetin.Sadelestir(p.Ad).StartsWith(aranan, StringComparison.Ordinal)).ToList();
        return adaylar.Count == 1 ? adaylar[0] : null;
    }
}
