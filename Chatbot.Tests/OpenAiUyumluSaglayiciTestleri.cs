using System.Net;
using System.Text.Json;
using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.Tests;

public class OpenAiUyumluSaglayiciTestleri
{
    private const string Taban = "https://api.sahte-bulut.com/openai/v1";
    private const string Anahtar = "gsk_GIZLI_test_anahtari_1234567890_9f2c";

    private static SohbetIstegi OrnekIstek() => new(
        "llama-3.1-8b-instant",
        new[] { Mesaj.Sistem("Kısa yanıt ver."), Mesaj.Kullanici("Merhaba"), Mesaj.Asistan("Selam!"), Mesaj.Kullanici("Nasılsın?") },
        0.3);

    private static OpenAiUyumluSaglayici Olustur(SahteHttpSunucu sunucu, string? anahtar = Anahtar, TimeSpan? zamanAsimi = null)
        => new(Taban, anahtar, new HttpClient(sunucu), zamanAsimi);

    private static string SohbetJson(string icerik)
        => $$"""{"id":"x","object":"chat.completion","choices":[{"index":0,"message":{"role":"assistant","content":{{JsonSerializer.Serialize(icerik)}}},"finish_reason":"stop"}]}""";

    private static string Delta(string? icerik)
        => "data: " + JsonSerializer.Serialize(new { choices = new[] { new { index = 0, delta = new { content = icerik } } } });

    private static async Task<List<string>> AkisiTopla(OpenAiUyumluSaglayici saglayici)
    {
        var parcalar = new List<string>();
        await foreach (var p in saglayici.AkisAsync(OrnekIstek()))
            parcalar.Add(p);
        return parcalar;
    }

    private static async Task<SohbetHatasi> HataBekle(SahteHttpSunucu sunucu, string? anahtar = Anahtar, TimeSpan? zamanAsimi = null)
    {
        using var saglayici = Olustur(sunucu, anahtar, zamanAsimi);
        return await Assert.ThrowsAsync<SohbetHatasi>(() => saglayici.YanitAlAsync(OrnekIstek()));
    }

    private static async Task<SohbetHatasi> AkisHataBekle(SahteHttpSunucu sunucu, string? anahtar = Anahtar)
    {
        using var saglayici = Olustur(sunucu, anahtar);
        return await Assert.ThrowsAsync<SohbetHatasi>(() => AkisiTopla(saglayici));
    }

    [Fact]
    public async Task YanitAl_ChatCompletionsAdresineDogruJsonVeBearerGonderir()
    {
        var sunucu = SahteHttpSunucu.Json(SohbetJson("İyiyim."));
        using var saglayici = Olustur(sunucu);

        await saglayici.YanitAlAsync(OrnekIstek());

        Assert.Equal(HttpMethod.Post, sunucu.SonYontem);
        Assert.Equal("/openai/v1/chat/completions", sunucu.SonYol);
        Assert.Equal($"Bearer {Anahtar}", sunucu.SonYetki);

        using var belge = JsonDocument.Parse(sunucu.SonGovde!);
        var kok = belge.RootElement;
        Assert.Equal("llama-3.1-8b-instant", kok.GetProperty("model").GetString());
        Assert.False(kok.GetProperty("stream").GetBoolean());
        Assert.Equal(0.3, kok.GetProperty("temperature").GetDouble());

        var mesajlar = kok.GetProperty("messages").EnumerateArray().ToList();
        Assert.Equal(new[] { "system", "user", "assistant", "user" }, mesajlar.Select(m => m.GetProperty("role").GetString()));
        Assert.Equal(new[] { "Kısa yanıt ver.", "Merhaba", "Selam!", "Nasılsın?" }, mesajlar.Select(m => m.GetProperty("content").GetString()));
    }

    [Fact]
    public async Task Anahtar_PaylasilanIstemcininVarsayilanBasliklarinaYazilmaz()
    {
        var http = new HttpClient(SahteHttpSunucu.Json(SohbetJson("a")));
        using var saglayici = new OpenAiUyumluSaglayici(Taban, Anahtar, http);

        await saglayici.YanitAlAsync(OrnekIstek());

        Assert.Null(http.DefaultRequestHeaders.Authorization);
        Assert.Null(http.BaseAddress);
    }

    [Theory]
    [InlineData("https://api.sahte-bulut.com/openai/v1/")]
    [InlineData("  https://api.sahte-bulut.com/openai/v1  ")]
    public async Task TabanAdres_SondakiEgikCizgiVeBosluklaDaCalisir(string adres)
    {
        var sunucu = SahteHttpSunucu.Json(SohbetJson("a"));
        using var saglayici = new OpenAiUyumluSaglayici(adres, Anahtar, new HttpClient(sunucu));
        await saglayici.YanitAlAsync(OrnekIstek());
        Assert.Equal("/openai/v1/chat/completions", sunucu.SonYol);
    }

    [Theory]
    [InlineData("")]
    [InlineData("api.groq.com")]
    [InlineData("ftp://api.groq.com/v1")]
    public void GecersizTabanAdres_ArgumentException(string adres)
    {
        Assert.Throws<ArgumentException>(() => new OpenAiUyumluSaglayici(adres, Anahtar));
    }

    [Fact]
    public void Ad_SunucuAdiniIcerir()
    {
        using var saglayici = new OpenAiUyumluSaglayici("https://api.groq.com/openai/v1", Anahtar);
        Assert.Equal("Bulut API (api.groq.com)", saglayici.Ad);
    }

    [Fact]
    public async Task YanitAl_ChoicesMessageContentOkurVeKirpar()
    {
        using var saglayici = Olustur(SahteHttpSunucu.Json(SohbetJson("  İyiyim, teşekkürler!\n")));
        Assert.Equal("İyiyim, teşekkürler!", await saglayici.YanitAlAsync(OrnekIstek()));
    }

    [Theory]
    [InlineData("""{"choices":[]}""")]
    [InlineData("""{"choices":[{"message":{"role":"assistant","content":"  "}}]}""")]
    [InlineData("""{"choices":[{"message":{"role":"assistant","content":null}}]}""")]
    [InlineData("""{}""")]
    public async Task BosIcerik_GecersizYanit(string govde)
    {
        var hata = await HataBekle(SahteHttpSunucu.Json(govde));
        Assert.Equal(HataTuru.GecersizYanit, hata.Tur);
    }

    [Fact]
    public async Task GecersizJson_GecersizYanit()
    {
        var hata = await HataBekle(SahteHttpSunucu.Json("{bozuk"));
        Assert.Equal(HataTuru.GecersizYanit, hata.Tur);
    }

    [Fact]
    public async Task Akis_SseSatirlariniOkur_BosDeltaVeYorumlariAtlar_DoneIleDurur()
    {
        var sunucu = SahteHttpSunucu.Sse(
            ": OPENROUTER PROCESSING",
            "",
            Delta(null),
            "",
            Delta("Mer"),
            "",
            Delta(""),
            "event: ping",
            Delta("haba"),
            "",
            "data: [DONE]",
            "",
            Delta("SONRA GELEN OKUNMAMALI"));
        using var saglayici = Olustur(sunucu);

        var parcalar = await AkisiTopla(saglayici);

        Assert.Equal(new[] { "Mer", "haba" }, parcalar);
        Assert.Equal("/openai/v1/chat/completions", sunucu.SonYol);
        Assert.Equal($"Bearer {Anahtar}", sunucu.SonYetki);
        Assert.Contains("text/event-stream", sunucu.SonAccept);
        using var govde = JsonDocument.Parse(sunucu.SonGovde!);
        Assert.True(govde.RootElement.GetProperty("stream").GetBoolean());
    }

    [Fact]
    public async Task Akis_DoneGelmedenBiterseGelenParcalarYeterli()
    {
        using var saglayici = Olustur(SahteHttpSunucu.Sse("data:" + Delta("abc")["data: ".Length..]));
        Assert.Equal(new[] { "abc" }, await AkisiTopla(saglayici));
    }

    [Fact]
    public async Task Akis_HicParcaGelmezseGecersizYanit()
    {
        var hata = await AkisHataBekle(SahteHttpSunucu.Sse(Delta(null), "data: [DONE]"));
        Assert.Equal(HataTuru.GecersizYanit, hata.Tur);
    }

    [Fact]
    public async Task Akis_IcindeHataNesnesiSohbetHatasiOlur()
    {
        var hata = await AkisHataBekle(SahteHttpSunucu.Sse("""data: {"error":{"message":"kota doldu"}}"""));
        Assert.Equal(HataTuru.SunucuHatasi, hata.Tur);
        Assert.Contains("kota doldu", hata.Message);
    }

    [Fact]
    public async Task Akis_401YetkisizAnahtar()
    {
        var hata = await AkisHataBekle(SahteHttpSunucu.Hata(HttpStatusCode.Unauthorized, """{"error":{"message":"Invalid API Key"}}"""));
        Assert.Equal(HataTuru.YetkisizAnahtar, hata.Tur);
        Assert.Contains("Invalid API Key", hata.Message);
    }

    [Fact]
    public async Task Akis_BaglantiYoksaBaglantiYok()
    {
        var hata = await AkisHataBekle(SahteHttpSunucu.BaglantiReddedildi());
        Assert.Equal(HataTuru.BaglantiYok, hata.Tur);
    }

    [Fact]
    public async Task Hata401_YetkisizAnahtarVeSunucuMesajiMetinde()
    {
        var hata = await HataBekle(SahteHttpSunucu.Hata(HttpStatusCode.Unauthorized,
            """{"error":{"message":"Invalid API Key","type":"invalid_request_error","code":"invalid_api_key"}}"""));
        Assert.Equal(HataTuru.YetkisizAnahtar, hata.Tur);
        Assert.Contains("Invalid API Key", hata.Message);
    }

    [Fact]
    public async Task Hata429_IstekSiniri()
    {
        var hata = await HataBekle(SahteHttpSunucu.Hata(HttpStatusCode.TooManyRequests,
            """{"error":{"message":"Rate limit reached"}}"""));
        Assert.Equal(HataTuru.IstekSiniri, hata.Tur);
        Assert.Contains("Rate limit reached", hata.Message);
    }

    [Fact]
    public async Task Hata404Sohbette_ModelBulunamadi()
    {
        var hata = await HataBekle(SahteHttpSunucu.Hata(HttpStatusCode.NotFound,
            """{"error":{"message":"The model `yok` does not exist"}}"""));
        Assert.Equal(HataTuru.ModelBulunamadi, hata.Tur);
        Assert.Contains("does not exist", hata.Message);
    }

    [Theory]
    [InlineData("""[{"error":{"code":400,"message":"Gemini hatası"}}]""", "Gemini hatası")]
    [InlineData("""{"error":"düz metin hata"}""", "düz metin hata")]
    public async Task FarkliHataGovdeBicimleriOkunur(string govde, string beklenen)
    {
        var hata = await HataBekle(SahteHttpSunucu.Hata(HttpStatusCode.BadRequest, govde));
        Assert.Equal(HataTuru.SunucuHatasi, hata.Tur);
        Assert.Contains(beklenen, hata.Message);
        Assert.Contains("400", hata.Message);
    }

    [Fact]
    public async Task Hata500JsonOlmayanGovde_DurumKoduMesajda()
    {
        var hata = await HataBekle(SahteHttpSunucu.Hata(HttpStatusCode.InternalServerError, "<html>hata</html>"));
        Assert.Equal(HataTuru.SunucuHatasi, hata.Tur);
        Assert.Contains("500", hata.Message);
    }

    [Fact]
    public async Task BaglantiReddedildi_BaglantiYok()
    {
        var hata = await HataBekle(SahteHttpSunucu.BaglantiReddedildi());
        Assert.Equal(HataTuru.BaglantiYok, hata.Tur);
        Assert.IsType<HttpRequestException>(hata.InnerException);
    }

    [Fact]
    public async Task ZamanAsimi_ZamanAsimiHatasi()
    {
        var sunucu = SahteHttpSunucu.Json(SohbetJson("geç"));
        sunucu.Gecikme = TimeSpan.FromSeconds(5);
        var hata = await HataBekle(sunucu, zamanAsimi: TimeSpan.FromMilliseconds(100));
        Assert.Equal(HataTuru.ZamanAsimi, hata.Tur);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AnahtarYoksa_YetkisizAnahtarVeIstekGonderilmez(string? anahtar)
    {
        var sunucu = SahteHttpSunucu.Json(SohbetJson("a"));
        using var saglayici = Olustur(sunucu, anahtar);

        var h1 = await Assert.ThrowsAsync<SohbetHatasi>(() => saglayici.YanitAlAsync(OrnekIstek()));
        var h2 = await Assert.ThrowsAsync<SohbetHatasi>(() => AkisiTopla(saglayici));
        var h3 = await Assert.ThrowsAsync<SohbetHatasi>(() => saglayici.ModelleriListeleAsync());

        Assert.All(new[] { h1, h2, h3 }, h =>
        {
            Assert.Equal(HataTuru.YetkisizAnahtar, h.Tur);
            Assert.Contains("API anahtarı bulunamadı", h.Message);
        });
        Assert.Equal(0, sunucu.IstekSayisi);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task AnahtarHicbirHataMesajindaGorunmez_SunucuGeriYansitsaBile(HttpStatusCode kod)
    {
        // Bazı servisler hatalı anahtarı mesajda geri yazar; açık metin olarak taşınmamalı.
        var govde = JsonSerializer.Serialize(new { error = new { message = $"Incorrect API key provided: {Anahtar}" } });

        var hatalar = new List<SohbetHatasi>
        {
            await HataBekle(SahteHttpSunucu.Hata(kod, govde)),
            await AkisHataBekle(SahteHttpSunucu.Hata(kod, govde)),
            await AkisHataBekle(SahteHttpSunucu.Sse("data: " + govde)),
            await HataBekle(SahteHttpSunucu.BaglantiReddedildi())
        };
        using (var saglayici = Olustur(SahteHttpSunucu.Hata(kod, govde)))
            hatalar.Add(await Assert.ThrowsAsync<SohbetHatasi>(() => saglayici.ModelleriListeleAsync()));

        foreach (var hata in hatalar)
        {
            Assert.DoesNotContain(Anahtar, hata.ToString());
            Assert.DoesNotContain(Anahtar, hata.Ipucu);
        }
    }

    [Fact]
    public async Task ModelleriListele_ModelsAdresiniBearerIleOkurVeSiralar()
    {
        var sunucu = SahteHttpSunucu.Json(
            """{"object":"list","data":[{"id":"mixtral-8x7b","object":"model"},{"id":"gemma2-9b-it"},{"id":"llama-3.1-8b-instant"}]}""");
        using var saglayici = Olustur(sunucu);

        var modeller = await saglayici.ModelleriListeleAsync();

        Assert.Equal(HttpMethod.Get, sunucu.SonYontem);
        Assert.Equal("/openai/v1/models", sunucu.SonYol);
        Assert.Equal($"Bearer {Anahtar}", sunucu.SonYetki);
        Assert.Equal(new[] { "gemma2-9b-it", "llama-3.1-8b-instant", "mixtral-8x7b" }, modeller);
    }

    [Fact]
    public async Task ModelleriListele_VeriYoksaBosListe()
    {
        using var saglayici = Olustur(SahteHttpSunucu.Json("""{"data":[]}"""));
        Assert.Empty(await saglayici.ModelleriListeleAsync());
    }

    [Fact]
    public async Task ModelleriListele_404IseModelDegilSunucuHatasi()
    {
        using var saglayici = Olustur(SahteHttpSunucu.Hata(HttpStatusCode.NotFound, "404 page not found"));
        var hata = await Assert.ThrowsAsync<SohbetHatasi>(() => saglayici.ModelleriListeleAsync());
        Assert.Equal(HataTuru.SunucuHatasi, hata.Tur);
        Assert.DoesNotContain("Model bulunamadı", hata.Message);
        Assert.Contains("OpenAI uyumlu", hata.Message);
    }

    [Fact]
    public async Task ModelleriListele_401YetkisizAnahtar()
    {
        using var saglayici = Olustur(SahteHttpSunucu.Hata(HttpStatusCode.Unauthorized, """{"error":{"message":"Invalid API Key"}}"""));
        var hata = await Assert.ThrowsAsync<SohbetHatasi>(() => saglayici.ModelleriListeleAsync());
        Assert.Equal(HataTuru.YetkisizAnahtar, hata.Tur);
        Assert.Contains("Invalid API Key", hata.Message);
    }

    [Fact]
    public async Task ModelleriListele_BaglantiYoksaBaglantiYok()
    {
        using var saglayici = Olustur(SahteHttpSunucu.BaglantiReddedildi());
        var hata = await Assert.ThrowsAsync<SohbetHatasi>(() => saglayici.ModelleriListeleAsync());
        Assert.Equal(HataTuru.BaglantiYok, hata.Tur);
    }

    [Fact]
    public async Task ChatServisiIleBirlikteCalisir()
    {
        var sunucu = SahteHttpSunucu.Sse(Delta("Bulut"), Delta("tan selam"), "data: [DONE]");
        using var saglayici = Olustur(sunucu);
        var servis = new ChatServisi(saglayici, "m");

        var yanit = await servis.GonderAkisAsync("merhaba", null);

        Assert.Equal("Buluttan selam", yanit.Icerik);
    }
}
