namespace Chatbot.Models;

/// <summary>Sayıların Türkçe biçimde yazılması için küçük yardımcılar.</summary>
public static class Bicim
{
    private static readonly System.Globalization.CultureInfo Turkce = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Bayt sayısını okunur yazar: 1929912432 → "1,8 GB", 524288000 → "500 MB".</summary>
    public static string Boyut(long bayt)
    {
        const double Mb = 1024 * 1024, Gb = Mb * 1024;
        if (bayt >= Gb) return $"{(bayt / Gb).ToString("0.0", Turkce)} GB";
        if (bayt >= Mb) return $"{Math.Round(bayt / Mb)} MB";
        return $"{Math.Max(0, bayt / 1024)} KB";
    }
}
