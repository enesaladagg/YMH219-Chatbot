using System.Net;
using System.Text;

namespace Chatbot.Tests;

/// <summary>
/// OpenAiUyumluSaglayici için port açmadan çalışan sahte HTTP arka ucu. SahteOllamaSunucu'dan farkı:
/// istek başlıklarını (Authorization, Accept) da kaydeder ve yanıt içerik türü ayarlanabilir (SSE için).
/// </summary>
internal sealed class SahteHttpSunucu : HttpMessageHandler
{
    public HttpStatusCode DurumKodu { get; set; } = HttpStatusCode.OK;

    public string YanitGovdesi { get; set; } = "{}";

    public string IcerikTuru { get; set; } = "application/json";

    /// <summary>Doluysa yanıt yerine bu hata fırlatılır (ör. bağlantı reddedildi).</summary>
    public Exception? FirlatilacakHata { get; set; }

    public TimeSpan Gecikme { get; set; } = TimeSpan.Zero;

    public HttpMethod? SonYontem { get; private set; }
    public string? SonYol { get; private set; }
    public string? SonGovde { get; private set; }
    public string? SonYetki { get; private set; }
    public string? SonAccept { get; private set; }
    public int IstekSayisi { get; private set; }

    public static SahteHttpSunucu Json(string govde) => new() { YanitGovdesi = govde };

    public static SahteHttpSunucu Sse(params string[] satirlar)
        => new() { YanitGovdesi = string.Join("\n", satirlar), IcerikTuru = "text/event-stream" };

    public static SahteHttpSunucu Hata(HttpStatusCode kod, string govde = "")
        => new() { DurumKodu = kod, YanitGovdesi = govde };

    public static SahteHttpSunucu BaglantiReddedildi()
        => new() { FirlatilacakHata = new HttpRequestException("Bağlantı reddedildi (sahte).") };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage istek, CancellationToken iptal)
    {
        IstekSayisi++;
        SonYontem = istek.Method;
        SonYol = istek.RequestUri?.AbsolutePath;
        SonGovde = istek.Content is null ? null : await istek.Content.ReadAsStringAsync(iptal);
        SonYetki = istek.Headers.Authorization?.ToString();
        SonAccept = istek.Headers.Accept.ToString();

        if (Gecikme > TimeSpan.Zero)
            await Task.Delay(Gecikme, iptal);
        if (FirlatilacakHata is not null)
            throw FirlatilacakHata;

        return new HttpResponseMessage(DurumKodu)
        {
            Content = new StringContent(YanitGovdesi, Encoding.UTF8, IcerikTuru)
        };
    }
}
