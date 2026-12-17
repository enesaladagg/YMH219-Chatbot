using System.Globalization;
using System.Text;

namespace Chatbot.Services;

/// <summary>Kullanıcının yazdığı komut/rol adlarını ve arama sözcüklerini karşılaştırmak için metin sadeleştirme.</summary>
internal static class TurkceMetin
{
    private static readonly CultureInfo Turkce = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>
    /// Küçük harfe çevirir (Türkçe kurallarıyla: "I" → "ı", "İ" → "i"), Türkçe harfleri Latin karşılığına
    /// indirir ve harf/rakam dışındaki karakterleri atar. Ör. "Dışa-Aktar" → "disaaktar", "YARDIM" → "yardim".
    /// </summary>
    public static string Sadelestir(string metin)
    {
        var sonuc = new StringBuilder(metin.Length);
        foreach (var harf in metin.ToLower(Turkce))
        {
            var sade = HarfiSadelestir(harf);
            if (char.IsLetterOrDigit(sade)) sonuc.Append(sade);
        }
        return sonuc.ToString();
    }

    /// <summary>
    /// Arama için sadeleştirme: <see cref="Sadelestir"/> gibi küçük harfe çevirir ve şapka/nokta gibi
    /// işaretleri atar ("Öğrenci" → "ogrenci", "İSTANBUL" → "istanbul"), ama hiçbir karakteri silmez.
    /// Sonuç asıl metinle aynı uzunlukta olduğu için sadeleştirilmiş metinde bulunan konum, asıl metinde
    /// de aynı yeri gösterir (sonuç satırındaki alıntı bu sayede kesilir).
    /// </summary>
    public static string AramaIcinSadelestir(string metin)
    {
        var sonuc = new char[metin.Length];
        for (var i = 0; i < metin.Length; i++)
            sonuc[i] = HarfiSadelestir(char.ToLower(metin[i], Turkce));
        return new string(sonuc);
    }

    /// <summary>Tek bir küçük harfi işaretsiz Latin karşılığına indirir: 'ş' → 's', 'é' → 'e'.</summary>
    private static char HarfiSadelestir(char harf)
    {
        switch (harf)
        {
            case 'ı': return 'i';
            case 'ğ': return 'g';
            case 'ü': return 'u';
            case 'ş': return 's';
            case 'ö': return 'o';
            case 'ç': return 'c';
            case 'â': return 'a';
            case 'î': return 'i';
            case 'û': return 'u';
        }
        if (harf < 128 || !char.IsLetter(harf)) return harf;

        // Diğer işaretli harfler (é, ñ...): Unicode ayrıştırmasında ilk karakter işaretsiz harftir.
        var ayrik = harf.ToString().Normalize(NormalizationForm.FormD);
        return ayrik.Length > 0 && ayrik[0] < 128 ? ayrik[0] : harf;
    }
}
