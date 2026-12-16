using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Chatbot.Models;

namespace Chatbot.Services;

/// <summary>
/// Bilgisayarda çalışan Ollama sunucusuna (varsayılan http://localhost:11434) bağlanır.
/// Uç noktalar: POST /api/chat (sohbet), GET /api/tags (yüklü modeller).
/// </summary>
public sealed class OllamaSaglayici : ILlmSaglayici, IDisposable
{
    public const string VarsayilanAdres = "http://localhost:11434";

    private readonly HttpClient _http;
    private readonly bool _httpBizim;

    public string Ad => "Ollama (yerel)";

    public OllamaSaglayici(string adres = VarsayilanAdres, TimeSpan? zamanAsimi = null)
        : this(new HttpClient(), adres, zamanAsimi)
    {
        _httpBizim = true;
    }

    /// <summary>Testler için dışarıdan HttpClient alan kurucu.</summary>
    public OllamaSaglayici(HttpClient http, string adres = VarsayilanAdres, TimeSpan? zamanAsimi = null)
    {
        _http = http;
        _http.BaseAddress = new Uri(adres.TrimEnd('/') + "/");
        // Büyük modeller ilk yüklemede uzun sürebilir.
        _http.Timeout = zamanAsimi ?? TimeSpan.FromMinutes(3);
    }

    public async Task<string> YanitAlAsync(SohbetIstegi istek, CancellationToken iptal = default)
    {
        var govde = GovdeOlustur(istek, akis: false);

        try
        {
            using var yanit = await _http.PostAsJsonAsync("api/chat", govde, JsonAyarlari.Varsayilan, iptal);
            if (!yanit.IsSuccessStatusCode)
            {
                var ayrinti = await HataMetniOkuAsync(yanit, iptal);
                throw HttpHataCevirici.DurumKodundan(yanit.StatusCode, Ad, ayrinti);
            }

            var sonuc = await yanit.Content.ReadFromJsonAsync<OllamaYaniti>(JsonAyarlari.Varsayilan, iptal);
            var metin = sonuc?.Message?.Content;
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
    /// stream=true ile istek atar. Ollama her satırda bir JSON nesnesi gönderir (NDJSON):
    /// {"message":{"content":"Mer"},"done":false} ... {"done":true}. Her satırdaki parça hemen döndürülür.
    /// </summary>
    public async IAsyncEnumerable<string> AkisAsync(SohbetIstegi istek,
        [EnumeratorCancellation] CancellationToken iptal = default)
    {
        // C# yield içeren bloklarda catch'e izin vermediği için her await ayrı bir try/catch ile sarılır.
        using var yanit = await Guvenli(() => AkisBaslatAsync(istek, iptal), iptal);
        using var akis = await Guvenli(() => yanit.Content.ReadAsStreamAsync(iptal), iptal);
        using var okuyucu = new StreamReader(akis);

        var parcaGeldi = false;
        while (true)
        {
            var satir = await Guvenli(() => okuyucu.ReadLineAsync(iptal).AsTask(), iptal);
            if (satir is null) break;
            if (string.IsNullOrWhiteSpace(satir)) continue;

            var parca = Guvenli(() => JsonSerializer.Deserialize<OllamaAkisParcasi>(satir, JsonAyarlari.Varsayilan), iptal);
            if (!string.IsNullOrEmpty(parca?.Error))
                throw new SohbetHatasi(HataTuru.SunucuHatasi, $"{Ad} akış sırasında hata bildirdi: {parca.Error}");

            var metin = parca?.Message?.Content;
            if (!string.IsNullOrEmpty(metin))
            {
                parcaGeldi = true;
                yield return metin;
            }
            if (parca?.Done == true) break;
        }

        if (!parcaGeldi)
            throw new SohbetHatasi(HataTuru.GecersizYanit, "Model boş bir yanıt döndürdü.");
    }

    private async Task<HttpResponseMessage> AkisBaslatAsync(SohbetIstegi istek, CancellationToken iptal)
    {
        var mesaj = new HttpRequestMessage(HttpMethod.Post, "api/chat")
        {
            Content = JsonContent.Create(GovdeOlustur(istek, akis: true), options: JsonAyarlari.Varsayilan)
        };
        // ResponseHeadersRead: gövdenin tamamını beklemeden başlıklar gelince dönülür, akış okunabilir.
        var yanit = await _http.SendAsync(mesaj, HttpCompletionOption.ResponseHeadersRead, iptal);
        if (!yanit.IsSuccessStatusCode)
        {
            using (yanit)
            {
                var ayrinti = await HataMetniOkuAsync(yanit, iptal);
                throw HttpHataCevirici.DurumKodundan(yanit.StatusCode, Ad, ayrinti);
            }
        }
        return yanit;
    }

    private static OllamaIstegi GovdeOlustur(SohbetIstegi istek, bool akis) => new(
        istek.Model,
        istek.Mesajlar.Select(m => new OllamaMesaji(m.Rol.ApiAdi(), m.Icerik)).ToList(),
        akis,
        new OllamaSecenekleri(istek.Sicaklik));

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

    public async Task<IReadOnlyList<string>> ModelleriListeleAsync(CancellationToken iptal = default)
    {
        try
        {
            var sonuc = await _http.GetFromJsonAsync<OllamaModelListesi>("api/tags", JsonAyarlari.Varsayilan, iptal);
            return sonuc?.Models?.Select(m => m.Name).OrderBy(a => a).ToList() ?? new List<string>();
        }
        catch (HttpRequestException hata) when (hata.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            // /api/tags bulunamıyorsa adres büyük olasılıkla bir Ollama sunucusu değildir.
            throw new SohbetHatasi(HataTuru.SunucuHatasi, "Model listesi alınamadı; adres bir Ollama sunucusuna ait görünmüyor.", hata);
        }
        catch (Exception hata) when (hata is not SohbetHatasi)
        {
            throw HttpHataCevirici.Cevir(hata, Ad, iptal);
        }
    }

    /// <summary>Ollama hata gövdesi {"error":"..."} biçimindedir; varsa okunur.</summary>
    private static async Task<string?> HataMetniOkuAsync(HttpResponseMessage yanit, CancellationToken iptal)
    {
        try
        {
            var hata = await yanit.Content.ReadFromJsonAsync<OllamaHatasi>(JsonAyarlari.Varsayilan, iptal);
            return hata?.Error;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public void Dispose()
    {
        if (_httpBizim) _http.Dispose();
    }

    // Ollama'nın JSON sözleşmesi. Alan adları snake_case/küçük harf olduğu için JsonPropertyName kullanılır.
    private sealed record OllamaIstegi(
        [property: JsonPropertyName("model")] string Model,
        [property: JsonPropertyName("messages")] List<OllamaMesaji> Mesajlar,
        [property: JsonPropertyName("stream")] bool Akis,
        [property: JsonPropertyName("options")] OllamaSecenekleri Secenekler);

    private sealed record OllamaMesaji(
        [property: JsonPropertyName("role")] string Role,
        [property: JsonPropertyName("content")] string Content);

    private sealed record OllamaSecenekleri(
        [property: JsonPropertyName("temperature")] double Temperature);

    private sealed record OllamaYaniti(
        [property: JsonPropertyName("message")] OllamaMesaji? Message);

    private sealed record OllamaModelListesi(
        [property: JsonPropertyName("models")] List<OllamaModeli>? Models);

    private sealed record OllamaModeli(
        [property: JsonPropertyName("name")] string Name);

    private sealed record OllamaAkisParcasi(
        [property: JsonPropertyName("message")] OllamaMesaji? Message,
        [property: JsonPropertyName("done")] bool Done,
        [property: JsonPropertyName("error")] string? Error);

    private sealed record OllamaHatasi(
        [property: JsonPropertyName("error")] string? Error);
}
