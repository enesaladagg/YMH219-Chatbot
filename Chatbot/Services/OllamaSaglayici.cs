using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Chatbot.Models;

namespace Chatbot.Services;

/// <summary>
/// Bilgisayarda çalışan Ollama sunucusuna (varsayılan http://localhost:11434) bağlanır.
/// Uç noktalar: POST /api/chat (sohbet), GET /api/tags (yüklü modeller), GET /api/version (sürüm),
/// POST /api/show (model ayrıntısı), GET /api/ps (belleğe yüklü modeller ve GPU kullanımı).
/// Ollama her yanıtın sonunda token sayısını ve süreleri bildirir; bunlar <see cref="SonIstatistik"/>'e yazılır.
/// </summary>
public sealed class OllamaSaglayici : ILlmSaglayici, IModelBilgisiSaglayici, IYanitIstatistigiVeren, IDisposable
{
    public const string VarsayilanAdres = "http://localhost:11434";

    private readonly HttpClient _http;
    private readonly bool _httpBizim;

    public string Ad => "Ollama (yerel)";

    /// <summary>Son tamamlanan yanıtın Ollama'nın bildirdiği ölçümleri (token sayısı, süreler).</summary>
    public YanitIstatistigi? SonIstatistik { get; private set; }

    public OllamaSaglayici(string adres = VarsayilanAdres, TimeSpan? zamanAsimi = null)
        : this(IstemciOlustur(), adres, zamanAsimi)
    {
        _httpBizim = true;
    }

    /// <summary>
    /// Bağlanırken önce IPv4 adreslerini deneyen HttpClient. Windows'ta "localhost" önce IPv6 (::1) adresine çözülür;
    /// Ollama ise varsayılan olarak yalnızca IPv4'te (127.0.0.1) dinler. Bu yüzden her yeni bağlantı, reddedilen IPv6
    /// denemesini beklerken ~2 saniye gecikirdi (boşta kalan bağlantı kapanınca, ör. bir dakika sonraki ilk mesajda da).
    /// </summary>
    internal static HttpClient IstemciOlustur() => new(new SocketsHttpHandler { ConnectCallback = OnceIpv4BaglanAsync });

    private static async ValueTask<Stream> OnceIpv4BaglanAsync(SocketsHttpConnectionContext baglam, CancellationToken iptal)
    {
        var adresler = await Dns.GetHostAddressesAsync(baglam.DnsEndPoint.Host, iptal);
        var sirali = adresler.OrderBy(a => a.AddressFamily == AddressFamily.InterNetwork ? 0 : 1).ToList();
        SocketException? sonHata = null;
        foreach (var ip in sirali)
        {
            var soket = new Socket(ip.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await soket.ConnectAsync(new IPEndPoint(ip, baglam.DnsEndPoint.Port), iptal);
                return new NetworkStream(soket, ownsSocket: true);
            }
            catch (SocketException hata)
            {
                soket.Dispose();
                sonHata = hata;
            }
            catch
            {
                soket.Dispose();
                throw;
            }
        }
        throw sonHata ?? new SocketException((int)SocketError.HostNotFound);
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
        SonIstatistik = null;

        try
        {
            using var yanit = await _http.PostAsJsonAsync("api/chat", govde, JsonAyarlari.Varsayilan, iptal);
            if (!yanit.IsSuccessStatusCode)
            {
                var ayrinti = await HataMetniOkuAsync(yanit, iptal);
                throw HttpHataCevirici.DurumKodundan(yanit.StatusCode, Ad, ayrinti);
            }

            var sonuc = await yanit.Content.ReadFromJsonAsync<OllamaYaniti>(JsonAyarlari.Varsayilan, iptal);
            SonIstatistik = sonuc?.Olcumler(istek.Model);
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
            if (parca?.Done == true)
            {
                // Son satır ({"done":true,...}) token sayısını ve süreleri taşır.
                SonIstatistik = parca.Olcumler(istek.Model);
                break;
            }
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

    // ---------------------------------------------------------------- Sunucu ve model bilgisi (IModelBilgisiSaglayici)

    public async Task<string?> SurumAlAsync(CancellationToken iptal = default)
    {
        var sonuc = await BilgiAlAsync(() => _http.GetFromJsonAsync<OllamaSurumu>("api/version", JsonAyarlari.Varsayilan, iptal));
        return string.IsNullOrWhiteSpace(sonuc?.Version) ? null : sonuc.Version;
    }

    public async Task<ModelAyrintisi?> ModelBilgisiAsync(string model, CancellationToken iptal = default)
    {
        if (string.IsNullOrWhiteSpace(model)) return null;
        var sonuc = await BilgiAlAsync(async () =>
        {
            using var yanit = await _http.PostAsJsonAsync("api/show", new { model }, JsonAyarlari.Varsayilan, iptal);
            if (!yanit.IsSuccessStatusCode) return null;
            return await yanit.Content.ReadFromJsonAsync<OllamaModelGosterimi>(JsonAyarlari.Varsayilan, iptal);
        });
        if (sonuc is null) return null;

        // Bağlam uzunluğu model_info içinde mimariye göre adlandırılır: "qwen2.context_length", "llama.context_length"...
        int? baglam = null;
        foreach (var (anahtar, deger) in sonuc.ModelInfo ?? new())
        {
            if (anahtar.EndsWith(".context_length", StringComparison.Ordinal)
                && deger.ValueKind == JsonValueKind.Number && deger.TryGetInt32(out var sayi))
                baglam = sayi;
        }
        var ayrinti = sonuc.Details;
        return new ModelAyrintisi(model, ayrinti?.Family, ayrinti?.ParameterSize, ayrinti?.QuantizationLevel, baglam ?? ayrinti?.ContextLength);
    }

    public async Task<IReadOnlyList<ModelAyrintisi>> ModelOzetleriAsync(CancellationToken iptal = default)
    {
        var sonuc = await BilgiAlAsync(() => _http.GetFromJsonAsync<OllamaModelListesi>("api/tags", JsonAyarlari.Varsayilan, iptal));
        return sonuc?.Models?
            .Where(m => !string.IsNullOrWhiteSpace(m.Name))
            .Select(m => new ModelAyrintisi(m.Name, m.Details?.Family, m.Details?.ParameterSize, m.Details?.QuantizationLevel,
                m.Details?.ContextLength, m.Size))
            .ToList() ?? new List<ModelAyrintisi>();
    }

    public async Task<IReadOnlyList<YukluModel>> YukluModellerAsync(CancellationToken iptal = default)
    {
        var sonuc = await BilgiAlAsync(() => _http.GetFromJsonAsync<OllamaCalisanlar>("api/ps", JsonAyarlari.Varsayilan, iptal));
        return sonuc?.Models?
            .Where(m => !string.IsNullOrWhiteSpace(m.Name))
            .Select(m => new YukluModel(m.Name!, m.Size ?? 0, m.SizeVram ?? 0))
            .ToList() ?? new List<YukluModel>();
    }

    /// <summary>
    /// Bilgi isteklerinin ortak koruması: ağ hatası, zaman aşımı, bozuk JSON veya 404 olursa null döner.
    /// Kullanıcı iptal ettiyse (pencere kapandı) iptal hatası yine de yukarı iletilir.
    /// </summary>
    private static async Task<T?> BilgiAlAsync<T>(Func<Task<T?>> istek) where T : class
    {
        try
        {
            return await istek();
        }
        catch (Exception hata) when (hata is HttpRequestException or JsonException or NotSupportedException
                                         or TaskCanceledException { CancellationToken.IsCancellationRequested: false })
        {
            return null;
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

    /// <summary>
    /// Ollama'nın yanıt sonunda bildirdiği sayaçlar. Süreler nanosaniye cinsindendir (1 tick = 100 ns).
    /// Hem akışsız yanıt hem de akışın son satırı bu alanları taşır; bu yüzden ikisinin ortak tabanıdır.
    /// </summary>
    private abstract record OllamaSayaclari
    {
        [JsonPropertyName("eval_count")] public int? EvalCount { get; init; }
        [JsonPropertyName("eval_duration")] public long? EvalDuration { get; init; }
        [JsonPropertyName("load_duration")] public long? LoadDuration { get; init; }
        [JsonPropertyName("prompt_eval_count")] public int? PromptEvalCount { get; init; }

        /// <summary>Sayaçları YanitIstatistigi'ne çevirir; hiç sayaç yoksa null. Toplam süreyi ChatServisi ölçer.</summary>
        public YanitIstatistigi? Olcumler(string model) => EvalCount is null && EvalDuration is null
            ? null
            : new YanitIstatistigi
            {
                Model = model,
                TokenSayisi = EvalCount,
                UretimSuresi = Nanosaniye(EvalDuration),
                YuklemeSuresi = Nanosaniye(LoadDuration),
                IstemTokenSayisi = PromptEvalCount
            };

        private static TimeSpan? Nanosaniye(long? ns) => ns is > 0 ? TimeSpan.FromTicks(ns.Value / 100) : null;
    }

    private sealed record OllamaYaniti(
        [property: JsonPropertyName("message")] OllamaMesaji? Message) : OllamaSayaclari;

    private sealed record OllamaModelListesi(
        [property: JsonPropertyName("models")] List<OllamaModeli>? Models);

    private sealed record OllamaModeli(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("size")] long? Size = null,
        [property: JsonPropertyName("details")] OllamaModelAyrintisi? Details = null);

    private sealed record OllamaModelAyrintisi(
        [property: JsonPropertyName("family")] string? Family,
        [property: JsonPropertyName("parameter_size")] string? ParameterSize,
        [property: JsonPropertyName("quantization_level")] string? QuantizationLevel,
        [property: JsonPropertyName("context_length")] int? ContextLength);

    private sealed record OllamaSurumu(
        [property: JsonPropertyName("version")] string? Version);

    private sealed record OllamaModelGosterimi(
        [property: JsonPropertyName("details")] OllamaModelAyrintisi? Details,
        [property: JsonPropertyName("model_info")] Dictionary<string, JsonElement>? ModelInfo);

    private sealed record OllamaCalisanlar(
        [property: JsonPropertyName("models")] List<OllamaCalisanModel>? Models);

    private sealed record OllamaCalisanModel(
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("size")] long? Size,
        [property: JsonPropertyName("size_vram")] long? SizeVram);

    private sealed record OllamaAkisParcasi(
        [property: JsonPropertyName("message")] OllamaMesaji? Message,
        [property: JsonPropertyName("done")] bool Done,
        [property: JsonPropertyName("error")] string? Error) : OllamaSayaclari;

    private sealed record OllamaHatasi(
        [property: JsonPropertyName("error")] string? Error);
}
