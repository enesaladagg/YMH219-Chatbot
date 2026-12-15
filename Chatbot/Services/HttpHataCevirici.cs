using System.Net;
using System.Text.Json;

namespace Chatbot.Services;

/// <summary>HttpClient ve JSON hatalarını anlaşılır SohbetHatasi nesnelerine çevirir.</summary>
internal static class HttpHataCevirici
{
    public static SohbetHatasi Cevir(Exception hata, string servisAdi, CancellationToken iptal)
    {
        return hata switch
        {
            SohbetHatasi sh => sh,
            OperationCanceledException when iptal.IsCancellationRequested
                => new SohbetHatasi(HataTuru.Iptal, "Yanıt durduruldu.", hata),
            // HttpClient zaman aşımını TaskCanceledException olarak bildirir.
            OperationCanceledException
                => new SohbetHatasi(HataTuru.ZamanAsimi, $"{servisAdi} zamanında yanıt vermedi.", hata),
            HttpRequestException { StatusCode: null }
                => new SohbetHatasi(HataTuru.BaglantiYok, $"{servisAdi} servisine bağlanılamadı.", hata),
            HttpRequestException hre
                => DurumKodundan(hre.StatusCode!.Value, servisAdi, null, hata),
            JsonException
                => new SohbetHatasi(HataTuru.GecersizYanit, $"{servisAdi} anlaşılamayan bir yanıt döndürdü.", hata),
            _ => new SohbetHatasi(HataTuru.SunucuHatasi, $"Beklenmeyen hata: {hata.Message}", hata)
        };
    }

    public static SohbetHatasi DurumKodundan(HttpStatusCode kod, string servisAdi, string? ayrinti, Exception? ic = null)
    {
        var ek = string.IsNullOrWhiteSpace(ayrinti) ? "" : $" ({ayrinti})";
        return kod switch
        {
            HttpStatusCode.NotFound
                => new SohbetHatasi(HataTuru.ModelBulunamadi, $"Model bulunamadı{ek}.", ic),
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                => new SohbetHatasi(HataTuru.YetkisizAnahtar, $"{servisAdi} isteği reddetti: API anahtarı geçersiz{ek}.", ic),
            HttpStatusCode.TooManyRequests
                => new SohbetHatasi(HataTuru.IstekSiniri, $"{servisAdi} çok fazla istek aldı{ek}.", ic),
            _ => new SohbetHatasi(HataTuru.SunucuHatasi, $"{servisAdi} hata döndürdü: {(int)kod}{ek}.", ic)
        };
    }
}
