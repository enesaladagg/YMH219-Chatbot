using System.Globalization;
using System.Text;

namespace Chatbot.Services;

/// <summary>Kullanıcının yazdığı komut ve rol adlarını karşılaştırmak için metin sadeleştirme.</summary>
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
            var sade = harf switch
            {
                'ı' => 'i',
                'ğ' => 'g',
                'ü' => 'u',
                'ş' => 's',
                'ö' => 'o',
                'ç' => 'c',
                'â' => 'a',
                'î' => 'i',
                'û' => 'u',
                _ => harf
            };
            if (char.IsLetterOrDigit(sade)) sonuc.Append(sade);
        }
        return sonuc.ToString();
    }
}
