using System.Globalization;

namespace Chatbot.Services;

/// <summary>Sohbet listesindeki tarihleri insanların okuduğu gibi yazar: "Bugün 14:32", "Dün 09:10", "12 Aralık".</summary>
public static class GoreceTarih
{
    private static readonly CultureInfo Turkce = CultureInfo.GetCultureInfo("tr-TR");

    public static string Bicimle(DateTime zaman) => Bicimle(zaman, DateTime.Now);

    /// <param name="simdi">Testlerde sabit bir "şimdi" verilebilsin diye ayrı parametre.</param>
    public static string Bicimle(DateTime zaman, DateTime simdi)
    {
        var saat = zaman.ToString("HH:mm", Turkce);
        if (zaman.Date == simdi.Date) return $"Bugün {saat}";
        if (zaman.Date == simdi.Date.AddDays(-1)) return $"Dün {saat}";
        if (zaman.Year == simdi.Year) return zaman.ToString("d MMMM", Turkce);
        return zaman.ToString("dd.MM.yyyy", Turkce);
    }
}
