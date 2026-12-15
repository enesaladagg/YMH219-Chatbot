using System.Net;
using System.Text;

namespace Chatbot.Tests;

/// <summary>
/// OllamaSaglayici için port açmadan çalışan sahte HTTP arka ucu. HttpClient'a handler olarak verilir;
/// gelen isteği kaydeder ve ayarlanan durum kodu + JSON gövdesiyle yanıt verir.
/// </summary>
internal sealed class SahteOllamaSunucu : HttpMessageHandler
{
    public HttpStatusCode DurumKodu { get; set; } = HttpStatusCode.OK;

    public string YanitGovdesi { get; set; } = """{"message":{"role":"assistant","content":"Merhaba!"}}""";

    /// <summary>Doluysa yanıt yerine bu hata fırlatılır (ör. bağlantı reddedildi).</summary>
    public Exception? FirlatilacakHata { get; set; }

    /// <summary>Yanıttan önce beklenecek süre; zaman aşımı ve iptal için.</summary>
    public TimeSpan Gecikme { get; set; } = TimeSpan.Zero;

    public HttpMethod? SonYontem { get; private set; }
    public string? SonYol { get; private set; }
    public string? SonGovde { get; private set; }
    public int IstekSayisi { get; private set; }

    public static SahteOllamaSunucu SohbetYaniti(string icerik)
        => new() { YanitGovdesi = $$$"""{"message":{"role":"assistant","content":{{{System.Text.Json.JsonSerializer.Serialize(icerik)}}}}}""" };

    public static SahteOllamaSunucu Hata(HttpStatusCode kod, string govde = "")
        => new() { DurumKodu = kod, YanitGovdesi = govde };

    public static SahteOllamaSunucu BaglantiReddedildi()
        => new() { FirlatilacakHata = new HttpRequestException("Bağlantı reddedildi (sahte).") };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage istek, CancellationToken iptal)
    {
        IstekSayisi++;
        SonYontem = istek.Method;
        SonYol = istek.RequestUri?.AbsolutePath;
        SonGovde = istek.Content is null ? null : await istek.Content.ReadAsStringAsync(iptal);

        if (Gecikme > TimeSpan.Zero)
            await Task.Delay(Gecikme, iptal);
        if (FirlatilacakHata is not null)
            throw FirlatilacakHata;

        return new HttpResponseMessage(DurumKodu)
        {
            Content = new StringContent(YanitGovdesi, Encoding.UTF8, "application/json")
        };
    }
}
