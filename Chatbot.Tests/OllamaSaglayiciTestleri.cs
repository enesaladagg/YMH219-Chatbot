using System.Net;
using System.Text.Json;
using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.Tests;

public class OllamaSaglayiciTestleri
{
    private static SohbetIstegi OrnekIstek() => new(
        "llama3",
        new[] { Mesaj.Sistem("Kısa yanıt ver."), Mesaj.Kullanici("Merhaba"), Mesaj.Asistan("Selam!"), Mesaj.Kullanici("Nasılsın?") },
        0.3);

    private static OllamaSaglayici Olustur(SahteOllamaSunucu sunucu, TimeSpan? zamanAsimi = null)
        => new(new HttpClient(sunucu), "http://sahte-ollama:11434/", zamanAsimi);

    private static async Task<SohbetHatasi> HataBekle(SahteOllamaSunucu sunucu, TimeSpan? zamanAsimi = null, CancellationToken iptal = default)
    {
        using var saglayici = Olustur(sunucu, zamanAsimi);
        return await Assert.ThrowsAsync<SohbetHatasi>(() => saglayici.YanitAlAsync(OrnekIstek(), iptal));
    }

    [Fact]
    public async Task YanitAl_ApiChatAdresineDogruJsonGonderir()
    {
        var sunucu = SahteOllamaSunucu.SohbetYaniti("İyiyim.");
        using var saglayici = Olustur(sunucu);

        await saglayici.YanitAlAsync(OrnekIstek());

        Assert.Equal(HttpMethod.Post, sunucu.SonYontem);
        Assert.Equal("/api/chat", sunucu.SonYol);
        Assert.NotNull(sunucu.SonGovde);

        using var belge = JsonDocument.Parse(sunucu.SonGovde!);
        var kok = belge.RootElement;
        Assert.Equal("llama3", kok.GetProperty("model").GetString());
        Assert.False(kok.GetProperty("stream").GetBoolean());
        Assert.Equal(0.3, kok.GetProperty("options").GetProperty("temperature").GetDouble());

        var mesajlar = kok.GetProperty("messages").EnumerateArray().ToList();
        Assert.Equal(new[] { "system", "user", "assistant", "user" }, mesajlar.Select(m => m.GetProperty("role").GetString()));
        Assert.Equal(new[] { "Kısa yanıt ver.", "Merhaba", "Selam!", "Nasılsın?" }, mesajlar.Select(m => m.GetProperty("content").GetString()));
    }

    [Fact]
    public async Task YanitAl_MessageContentAlaniniOkurVeKirpar()
    {
        using var saglayici = Olustur(SahteOllamaSunucu.SohbetYaniti("  İyiyim, teşekkürler!\n"));
        var yanit = await saglayici.YanitAlAsync(OrnekIstek());
        Assert.Equal("İyiyim, teşekkürler!", yanit);
    }

    [Fact]
    public async Task Hata404_ModelBulunamadiVeAyrintiMesajda()
    {
        var hata = await HataBekle(SahteOllamaSunucu.Hata(HttpStatusCode.NotFound, """{"error":"model 'x' not found"}"""));
        Assert.Equal(HataTuru.ModelBulunamadi, hata.Tur);
        Assert.Contains("model 'x' not found", hata.Message);
    }

    [Fact]
    public async Task Hata404JsonOlmayanGovde_YineModelBulunamadi()
    {
        var hata = await HataBekle(SahteOllamaSunucu.Hata(HttpStatusCode.NotFound, "404 page not found"));
        Assert.Equal(HataTuru.ModelBulunamadi, hata.Tur);
    }

    [Fact]
    public async Task BaglantiHatasi_BaglantiYok()
    {
        var hata = await HataBekle(SahteOllamaSunucu.BaglantiReddedildi());
        Assert.Equal(HataTuru.BaglantiYok, hata.Tur);
        Assert.IsType<HttpRequestException>(hata.InnerException);
    }

    [Fact]
    public async Task ZamanAsimi_ZamanAsimiHatasi()
    {
        var sunucu = SahteOllamaSunucu.SohbetYaniti("geç");
        sunucu.Gecikme = TimeSpan.FromSeconds(5);
        var hata = await HataBekle(sunucu, TimeSpan.FromMilliseconds(100));
        Assert.Equal(HataTuru.ZamanAsimi, hata.Tur);
    }

    [Fact]
    public async Task KullaniciIptali_IptalHatasi()
    {
        var sunucu = SahteOllamaSunucu.SohbetYaniti("geç");
        sunucu.Gecikme = TimeSpan.FromSeconds(5);
        using var kaynak = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var hata = await HataBekle(sunucu, iptal: kaynak.Token);
        Assert.Equal(HataTuru.Iptal, hata.Tur);
    }

    [Fact]
    public async Task GecersizJson_GecersizYanit()
    {
        var hata = await HataBekle(new SahteOllamaSunucu { YanitGovdesi = "{bozuk json" });
        Assert.Equal(HataTuru.GecersizYanit, hata.Tur);
    }

    [Theory]
    [InlineData("""{"message":{"role":"assistant","content":""}}""")]
    [InlineData("""{"message":{"role":"assistant","content":"   "}}""")]
    [InlineData("""{"message":null}""")]
    [InlineData("""{}""")]
    public async Task BosIcerik_GecersizYanit(string govde)
    {
        var hata = await HataBekle(new SahteOllamaSunucu { YanitGovdesi = govde });
        Assert.Equal(HataTuru.GecersizYanit, hata.Tur);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, HataTuru.YetkisizAnahtar)]
    [InlineData(HttpStatusCode.Forbidden, HataTuru.YetkisizAnahtar)]
    [InlineData(HttpStatusCode.TooManyRequests, HataTuru.IstekSiniri)]
    [InlineData(HttpStatusCode.InternalServerError, HataTuru.SunucuHatasi)]
    [InlineData(HttpStatusCode.BadGateway, HataTuru.SunucuHatasi)]
    public async Task DurumKodlari_DogruHataTurunuVerir(HttpStatusCode kod, HataTuru beklenen)
    {
        var hata = await HataBekle(SahteOllamaSunucu.Hata(kod, """{"error":"ayrıntı"}"""));
        Assert.Equal(beklenen, hata.Tur);
        Assert.Contains("ayrıntı", hata.Message);
    }

    [Fact]
    public async Task Hata500_DurumKoduMesajda()
    {
        var hata = await HataBekle(SahteOllamaSunucu.Hata(HttpStatusCode.InternalServerError));
        Assert.Contains("500", hata.Message);
    }

    [Fact]
    public async Task ModelleriListele_ApiTagsOkurVeSiralar()
    {
        var sunucu = new SahteOllamaSunucu
        {
            YanitGovdesi = """{"models":[{"name":"mistral:latest","size":1},{"name":"gemma2:2b"},{"name":"llama3:8b"}]}"""
        };
        using var saglayici = Olustur(sunucu);

        var modeller = await saglayici.ModelleriListeleAsync();

        Assert.Equal(HttpMethod.Get, sunucu.SonYontem);
        Assert.Equal("/api/tags", sunucu.SonYol);
        Assert.Equal(new[] { "gemma2:2b", "llama3:8b", "mistral:latest" }, modeller);
    }

    [Fact]
    public async Task ModelleriListele_ModelYoksaBosListe()
    {
        using var saglayici = Olustur(new SahteOllamaSunucu { YanitGovdesi = """{"models":[]}""" });
        Assert.Empty(await saglayici.ModelleriListeleAsync());
    }

    [Fact]
    public async Task ModelleriListele_BaglantiYoksaBaglantiYok()
    {
        using var saglayici = Olustur(SahteOllamaSunucu.BaglantiReddedildi());
        var hata = await Assert.ThrowsAsync<SohbetHatasi>(() => saglayici.ModelleriListeleAsync());
        Assert.Equal(HataTuru.BaglantiYok, hata.Tur);
    }

    [Fact]
    public async Task ModelleriListele_404IseModelDegilSunucuHatasi()
    {
        using var saglayici = Olustur(SahteOllamaSunucu.Hata(HttpStatusCode.NotFound, "404 page not found"));
        var hata = await Assert.ThrowsAsync<SohbetHatasi>(() => saglayici.ModelleriListeleAsync());
        Assert.Equal(HataTuru.SunucuHatasi, hata.Tur);
        Assert.Contains("Ollama", hata.Message);
    }

    [Fact]
    public void Ad_BosDegil()
    {
        using var saglayici = Olustur(new SahteOllamaSunucu());
        Assert.False(string.IsNullOrWhiteSpace(saglayici.Ad));
    }
}
