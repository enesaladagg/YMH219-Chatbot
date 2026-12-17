using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Chatbot.Models;

namespace Chatbot.Services;

/// <summary>
/// OpenAI Chat Completions sözleşmesini konuşan herhangi bir bulut/yerel servise bağlanır
/// (Groq, OpenRouter, Google Gemini'nin OpenAI uç noktası, OpenAI, LM Studio...).
/// Uç noktalar: POST {taban}/chat/completions (sohbet), GET {taban}/models (modeller).
/// API anahtarı her isteğe ayrı ayrı "Authorization: Bearer ..." başlığı olarak eklenir;
/// hiçbir hata mesajına ve günlüğe yazılmaz.
/// </summary>
public sealed class OpenAiUyumluSaglayici : ILlmSaglayici, IYanitIstatistigiVeren, IDisposable
{
    private readonly HttpClient _http;
    private readonly bool _httpBizim;
    private readonly Uri _taban;
    private readonly string? _anahtar;

    public string Ad { get; }

    /// <summary>
    /// Son yanıtın token sayıları; servis "usage" alanını gönderdiyse dolar (akışta her servis göndermez).
    /// </summary>
    public YanitIstatistigi? SonIstatistik { get; private set; }

    /// <param name="tabanAdres">Ör. "https://api.groq.com/openai/v1" (sonundaki / önemli değil).</param>
    /// <param name="apiAnahtari">Servisin verdiği gizli anahtar; null/boşsa istek gönderilmez.</param>
    /// <param name="http">Testler veya paylaşılan istemci için; verilmezse sınıf kendi istemcisini oluşturur.</param>
    /// <param name="zamanAsimi">İstek zaman aşımı; varsayılan 2 dakika.</param>
    public OpenAiUyumluSaglayici(string tabanAdres, string? apiAnahtari, HttpClient? http = null, TimeSpan? zamanAsimi = null)
    {
        if (!Uri.TryCreate(tabanAdres?.Trim().TrimEnd('/') + "/", UriKind.Absolute, out var taban)
            || (taban.Scheme != Uri.UriSchemeHttp && taban.Scheme != Uri.UriSchemeHttps))
            throw new ArgumentException("Geçerli bir http(s) adresi girilmelidir.", nameof(tabanAdres));

        _taban = taban;
        _anahtar = string.IsNullOrWhiteSpace(apiAnahtari) ? null : apiAnahtari.Trim();
        Ad = $"Bulut API ({taban.Host})";

        _httpBizim = http is null;
        _http = http ?? new HttpClient();
        // Paylaşılan bir istemcinin ayarları yalnızca açıkça istendiğinde değiştirilir.
        if (_httpBizim || zamanAsimi is not null)
            _http.Timeout = zamanAsimi ?? TimeSpan.FromMinutes(2);
    }

    public async Task<string> YanitAlAsync(SohbetIstegi istek, CancellationToken iptal = default)
    {
        SonIstatistik = null;
        try
        {
            using var mesaj = IstekOlustur(HttpMethod.Post, "chat/completions", GovdeOlustur(istek, akis: false));
            using var yanit = await _http.SendAsync(mesaj, iptal);
            await BasariyiDogrulaAsync(yanit, iptal);

            var sonuc = await yanit.Content.ReadFromJsonAsync<TamamlamaYaniti>(JsonAyarlari.Varsayilan, iptal);
            SonIstatistik = sonuc?.Usage?.Olcumler(istek.Model);
            var metin = sonuc?.Choices?.FirstOrDefault()?.Message?.Content;
            if (string.IsNullOrWhiteSpace(metin))
                throw new SohbetHatasi(HataTuru.GecersizYanit, "Model boş bir yanıt döndürdü.");
            return metin.Trim();
        }
        catch (Exception hata) when (hata is not SohbetHatasi)
        {
            throw HttpHataCevirici.Cevir(hata, Ad, iptal);
        }
    }

    /// <summary>
    /// stream=true ile istek atar. Servis Server-Sent Events (SSE) biçiminde yanıt verir:
    /// her olay "data: {...}" satırıdır, olaylar boş satırla ayrılır, akış "data: [DONE]" ile biter.
    /// Her olaydaki choices[0].delta.content parçası hemen döndürülür.
    /// </summary>
    public async IAsyncEnumerable<string> AkisAsync(SohbetIstegi istek,
        [EnumeratorCancellation] CancellationToken iptal = default)
    {
        SonIstatistik = null;
        // C# yield içeren bloklarda catch'e izin vermediği için her await ayrı bir try/catch ile sarılır.
        using var yanit = await Guvenli(() => AkisBaslatAsync(istek, iptal), iptal);
        using var akis = await Guvenli(() => yanit.Content.ReadAsStreamAsync(iptal), iptal);
        using var okuyucu = new StreamReader(akis);

        var parcaGeldi = false;
        while (true)
        {
            var satir = await Guvenli(() => okuyucu.ReadLineAsync(iptal).AsTask(), iptal);
            if (satir is null) break;

            // Boş satır olay ayırıcıdır; ':' ile başlayan satır yorumdur (ör. ": OPENROUTER PROCESSING").
            // "event:", "id:" gibi diğer alanlar bu sağlayıcı için önemsizdir.
            if (!satir.StartsWith("data:", StringComparison.Ordinal)) continue;

            var veri = satir["data:".Length..].Trim();
            if (veri.Length == 0) continue;
            if (veri == "[DONE]") break;

            var parca = Guvenli(() => JsonSerializer.Deserialize<AkisParcasi>(veri, JsonAyarlari.Varsayilan), iptal);
            var hataMetni = parca?.Error?.Message;
            if (!string.IsNullOrEmpty(hataMetni))
                throw new SohbetHatasi(HataTuru.SunucuHatasi, $"{Ad} akış sırasında hata bildirdi: {Temizle(hataMetni)}");

            // Bazı servisler son olayda token sayılarını gönderir: OpenAI "usage", Groq "x_groq.usage".
            if ((parca?.Usage ?? parca?.Groq?.Usage) is { } kullanim) SonIstatistik = kullanim.Olcumler(istek.Model);

            var metin = parca?.Choices?.FirstOrDefault()?.Delta?.Content;
            if (!string.IsNullOrEmpty(metin))
            {
                parcaGeldi = true;
                yield return metin;
            }
        }

        if (!parcaGeldi)
            throw new SohbetHatasi(HataTuru.GecersizYanit, "Model boş bir yanıt döndürdü.");
    }

    private async Task<HttpResponseMessage> AkisBaslatAsync(SohbetIstegi istek, CancellationToken iptal)
    {
        using var mesaj = IstekOlustur(HttpMethod.Post, "chat/completions", GovdeOlustur(istek, akis: true));
        mesaj.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        // ResponseHeadersRead: gövdenin tamamını beklemeden başlıklar gelince dönülür, akış okunabilir.
        var yanit = await _http.SendAsync(mesaj, HttpCompletionOption.ResponseHeadersRead, iptal);
        if (!yanit.IsSuccessStatusCode)
        {
            using (yanit)
                await BasariyiDogrulaAsync(yanit, iptal);
        }
        return yanit;
    }

    public async Task<IReadOnlyList<string>> ModelleriListeleAsync(CancellationToken iptal = default)
    {
        try
        {
            using var mesaj = IstekOlustur(HttpMethod.Get, "models", govde: null);
            using var yanit = await _http.SendAsync(mesaj, iptal);
            if (yanit.StatusCode == HttpStatusCode.NotFound)
            {
                // /models bulunamıyorsa taban adres büyük olasılıkla yanlıştır (ör. sonundaki /v1 eksik).
                throw new SohbetHatasi(HataTuru.SunucuHatasi,
                    "Model listesi alınamadı; adres OpenAI uyumlu bir API'ye ait görünmüyor (sonundaki /v1 kısmını kontrol edin).");
            }
            await BasariyiDogrulaAsync(yanit, iptal);

            var sonuc = await yanit.Content.ReadFromJsonAsync<ModelListesi>(JsonAyarlari.Varsayilan, iptal);
            return sonuc?.Data?
                .Select(m => m.Id)
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Select(id => id!)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList() ?? new List<string>();
        }
        catch (Exception hata) when (hata is not SohbetHatasi)
        {
            throw HttpHataCevirici.Cevir(hata, Ad, iptal);
        }
    }

    /// <summary>
    /// Anahtar başlığını ekleyerek isteği hazırlar. Anahtar yoksa ağa hiç çıkılmadan hata verilir.
    /// Başlık HttpClient.DefaultRequestHeaders yerine isteğe eklenir; böylece paylaşılan istemci kirlenmez.
    /// </summary>
    private HttpRequestMessage IstekOlustur(HttpMethod yontem, string yol, object? govde)
    {
        if (_anahtar is null)
            throw new SohbetHatasi(HataTuru.YetkisizAnahtar,
                "API anahtarı bulunamadı. CHATBOT_API_KEY ortam değişkenini tanımlayın veya anahtarı Ayarlar'dan kaydedin.");

        var mesaj = new HttpRequestMessage(yontem, new Uri(_taban, yol));
        mesaj.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _anahtar);
        if (govde is not null)
            mesaj.Content = JsonContent.Create(govde, options: JsonAyarlari.Varsayilan);
        return mesaj;
    }

    private static TamamlamaIstegi GovdeOlustur(SohbetIstegi istek, bool akis) => new(
        istek.Model,
        istek.Mesajlar.Select(m => new ApiMesaji(m.Rol.ApiAdi(), m.Icerik)).ToList(),
        istek.Sicaklik,
        akis);

    /// <summary>Başarısız yanıtta gövdedeki hata mesajını okuyup uygun SohbetHatasi'nı fırlatır.</summary>
    private async Task BasariyiDogrulaAsync(HttpResponseMessage yanit, CancellationToken iptal)
    {
        if (yanit.IsSuccessStatusCode) return;
        var ayrinti = await HataMetniOkuAsync(yanit, iptal);
        throw HttpHataCevirici.DurumKodundan(yanit.StatusCode, Ad, Temizle(ayrinti));
    }

    /// <summary>
    /// OpenAI hata gövdesi {"error":{"message":"..."}} biçimindedir. Bazı servisler
    /// {"error":"..."} veya [{"error":{...}}] (Gemini) döndürür; hepsi denenir, olmazsa null.
    /// </summary>
    private static async Task<string?> HataMetniOkuAsync(HttpResponseMessage yanit, CancellationToken iptal)
    {
        try
        {
            var metin = await yanit.Content.ReadAsStringAsync(iptal);
            if (string.IsNullOrWhiteSpace(metin)) return null;

            using var belge = JsonDocument.Parse(metin);
            var kok = belge.RootElement;
            if (kok.ValueKind == JsonValueKind.Array && kok.GetArrayLength() > 0)
                kok = kok[0];
            if (kok.ValueKind != JsonValueKind.Object || !kok.TryGetProperty("error", out var hata))
                return null;

            return hata.ValueKind switch
            {
                JsonValueKind.String => hata.GetString(),
                JsonValueKind.Object when hata.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String
                    => m.GetString(),
                _ => null
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Sunucu mesajı anahtarı geri yansıtırsa (ör. "Incorrect API key: ...") maskelenmiş haliyle değiştirilir.</summary>
    private string? Temizle(string? metin)
    {
        if (string.IsNullOrEmpty(metin) || _anahtar is null) return metin;
        return metin.Replace(_anahtar, ApiAnahtariOkuyucu.Maskele(_anahtar), StringComparison.Ordinal);
    }

    private async Task<T> Guvenli<T>(Func<Task<T>> islem, CancellationToken iptal)
    {
        try { return await islem(); }
        catch (Exception hata) when (hata is not SohbetHatasi) { throw HttpHataCevirici.Cevir(hata, Ad, iptal); }
    }

    private T Guvenli<T>(Func<T> islem, CancellationToken iptal)
    {
        try { return islem(); }
        catch (Exception hata) when (hata is not SohbetHatasi) { throw HttpHataCevirici.Cevir(hata, Ad, iptal); }
    }

    public void Dispose()
    {
        if (_httpBizim) _http.Dispose();
    }

    // OpenAI Chat Completions JSON sözleşmesi. Alan adları küçük harf/snake_case olduğu için JsonPropertyName kullanılır.
    private sealed record TamamlamaIstegi(
        [property: JsonPropertyName("model")] string Model,
        [property: JsonPropertyName("messages")] List<ApiMesaji> Mesajlar,
        [property: JsonPropertyName("temperature")] double Sicaklik,
        [property: JsonPropertyName("stream")] bool Akis);

    private sealed record ApiMesaji(
        [property: JsonPropertyName("role")] string? Role,
        [property: JsonPropertyName("content")] string? Content);

    private sealed record TamamlamaYaniti(
        [property: JsonPropertyName("choices")] List<Secenek>? Choices,
        [property: JsonPropertyName("usage")] Kullanim? Usage = null);

    /// <summary>Servisin bildirdiği token sayıları.</summary>
    private sealed record Kullanim(
        [property: JsonPropertyName("prompt_tokens")] int? PromptTokens,
        [property: JsonPropertyName("completion_tokens")] int? CompletionTokens)
    {
        public YanitIstatistigi? Olcumler(string model) => CompletionTokens is null
            ? null
            : new YanitIstatistigi { Model = model, TokenSayisi = CompletionTokens, IstemTokenSayisi = PromptTokens };
    }

    private sealed record GroqEki(
        [property: JsonPropertyName("usage")] Kullanim? Usage);

    private sealed record Secenek(
        [property: JsonPropertyName("message")] ApiMesaji? Message,
        [property: JsonPropertyName("delta")] ApiMesaji? Delta);

    private sealed record AkisParcasi(
        [property: JsonPropertyName("choices")] List<Secenek>? Choices,
        [property: JsonPropertyName("error")] HataNesnesi? Error,
        [property: JsonPropertyName("usage")] Kullanim? Usage = null,
        [property: JsonPropertyName("x_groq")] GroqEki? Groq = null);

    private sealed record HataNesnesi(
        [property: JsonPropertyName("message")] string? Message);

    private sealed record ModelListesi(
        [property: JsonPropertyName("data")] List<ModelBilgisi>? Data);

    private sealed record ModelBilgisi(
        [property: JsonPropertyName("id")] string? Id);
}
