using System.Net;
using System.Text;
using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.Tests;

/// <summary>
/// Ollama'nın sürüm / model ayrıntısı / GPU bilgisi uç noktaları, bağlantı denetleyicisi ve yanıt istatistikleri.
/// Gerçek sunucu yerine yola göre yanıt veren sahte bir HTTP arka ucu kullanılır.
/// </summary>
public class BaglantiBilgisiTestleri
{
    /// <summary>İstenen yola (ör. "/api/version") göre farklı yanıt veren sahte sunucu; bilinmeyen yol 404 döner.</summary>
    private sealed class YolluSunucu : HttpMessageHandler
    {
        public Dictionary<string, (HttpStatusCode Kod, string Govde)> Yanitlar { get; } = new();
        public Exception? FirlatilacakHata { get; set; }
        public List<string> Istenenler { get; } = new();

        public YolluSunucu Ekle(string yol, string govde, HttpStatusCode kod = HttpStatusCode.OK)
        {
            Yanitlar[yol] = (kod, govde);
            return this;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage istek, CancellationToken iptal)
        {
            var yol = istek.RequestUri!.AbsolutePath;
            Istenenler.Add(yol);
            if (FirlatilacakHata is not null) throw FirlatilacakHata;
            var (kod, govde) = Yanitlar.TryGetValue(yol, out var y) ? y : (HttpStatusCode.NotFound, """{"error":"not found"}""");
            return Task.FromResult(new HttpResponseMessage(kod) { Content = new StringContent(govde, Encoding.UTF8, "application/json") });
        }
    }

    private const string Etiketler = """
        {"models":[{"name":"qwen2.5:3b","size":1929912432,
          "details":{"family":"qwen2","parameter_size":"3.1B","quantization_level":"Q4_K_M","context_length":32768}},
          {"name":"llama3.2:1b","size":1300000000,"details":{"family":"llama","parameter_size":"1.2B"}}]}
        """;

    private const string Gosterim = """
        {"license":"...","details":{"family":"qwen2","parameter_size":"3.1B","quantization_level":"Q4_K_M"},
         "model_info":{"general.architecture":"qwen2","qwen2.context_length":32768,"qwen2.block_count":36}}
        """;

    private const string Calisanlar = """
        {"models":[{"name":"qwen2.5:3b","size":2163568803,"size_vram":2163568803}]}
        """;

    private static YolluSunucu TamSunucu() => new YolluSunucu()
        .Ekle("/api/tags", Etiketler)
        .Ekle("/api/version", """{"version":"0.40.23"}""")
        .Ekle("/api/show", Gosterim)
        .Ekle("/api/ps", Calisanlar);

    private static OllamaSaglayici Ollama(HttpMessageHandler sunucu) => new(new HttpClient(sunucu), "http://localhost:11434");

    // ---------------------------------------------------------------- Ollama bilgi uç noktaları

    [Fact]
    public async Task Surum_ApiVersionOkunur()
    {
        using var saglayici = Ollama(TamSunucu());
        Assert.Equal("0.40.23", await saglayici.SurumAlAsync());
    }

    [Fact]
    public async Task ModelBilgisi_AyrintilarVeBaglamUzunluguOkunur()
    {
        var sunucu = TamSunucu();
        using var saglayici = Ollama(sunucu);

        var bilgi = await saglayici.ModelBilgisiAsync("qwen2.5:3b");

        Assert.NotNull(bilgi);
        Assert.Equal("qwen2", bilgi!.Aile);
        Assert.Equal("3.1B", bilgi.ParametreBoyutu);
        Assert.Equal("Q4_K_M", bilgi.Nicemleme);
        Assert.Equal(32768, bilgi.BaglamUzunlugu);
        Assert.Equal("qwen2.5:3b · Qwen2 · 3.1B parametre · Q4_K_M", bilgi.Ozet());
        Assert.Contains("/api/show", sunucu.Istenenler);
    }

    [Fact]
    public async Task ModelOzetleri_EtiketlerdenBoyutVeParametreOkunur()
    {
        using var saglayici = Ollama(TamSunucu());
        var ozetler = await saglayici.ModelOzetleriAsync();

        Assert.Equal(2, ozetler.Count);
        Assert.Equal("3.1B", ozetler[0].ParametreBoyutu);
        Assert.Equal(1929912432, ozetler[0].DosyaBoyutu);
        Assert.Null(ozetler[1].Nicemleme);
    }

    [Fact]
    public async Task YukluModeller_TamamenVramdeyseGpuYuzYuz()
    {
        using var saglayici = Ollama(TamSunucu());
        var yukluler = await saglayici.YukluModellerAsync();

        var model = Assert.Single(yukluler);
        Assert.Equal(100, model.GpuYuzdesi);
        Assert.Equal("GPU %100 · 2,0 GB VRAM", model.CalistigiYer);
    }

    [Theory]
    [InlineData(1000, 0, 0, "CPU")]
    [InlineData(1000, 600, 60, "GPU %60 / CPU %40")]
    [InlineData(0, 0, 0, "CPU")]
    [InlineData(1000, 5000, 100, "GPU %100")]
    public void YukluModel_GpuYuzdesiVeCalistigiYer(long boyut, long vram, int beklenenYuzde, string baslangic)
    {
        var model = new YukluModel("m", boyut, vram);
        Assert.Equal(beklenenYuzde, model.GpuYuzdesi);
        Assert.StartsWith(baslangic, model.CalistigiYer);
    }

    [Fact]
    public async Task BilgiUcNoktalari_HataDurumundaNullVeyaBosDoner()
    {
        // Hiçbir yol tanımlı değil: hepsi 404.
        using (var saglayici = Ollama(new YolluSunucu()))
        {
            Assert.Null(await saglayici.SurumAlAsync());
            Assert.Null(await saglayici.ModelBilgisiAsync("qwen2.5:3b"));
            Assert.Empty(await saglayici.YukluModellerAsync());
            Assert.Empty(await saglayici.ModelOzetleriAsync());
        }

        // Bağlantı reddedildi ve bozuk JSON da hata fırlatmaz.
        using (var saglayici = Ollama(new YolluSunucu { FirlatilacakHata = new HttpRequestException("reddedildi") }))
        {
            Assert.Null(await saglayici.SurumAlAsync());
            Assert.Empty(await saglayici.YukluModellerAsync());
        }
        using (var saglayici = Ollama(new YolluSunucu().Ekle("/api/version", "bozuk{").Ekle("/api/show", "[1,2")))
        {
            Assert.Null(await saglayici.SurumAlAsync());
            Assert.Null(await saglayici.ModelBilgisiAsync("m"));
        }
    }

    [Fact]
    public async Task ModelBilgisi_BosModelAdiIcinIstekAtilmaz()
    {
        var sunucu = TamSunucu();
        using var saglayici = Ollama(sunucu);
        Assert.Null(await saglayici.ModelBilgisiAsync(" "));
        Assert.Empty(sunucu.Istenenler);
    }

    // ---------------------------------------------------------------- Bağlantı denetleyicisi

    [Fact]
    public async Task Denetle_OllamaIcinTumBilgilerToplanir()
    {
        using var saglayici = Ollama(TamSunucu());
        var bilgi = await BaglantiDenetleyici.DenetleAsync(saglayici, "http://localhost:11434", "qwen2.5:3b");

        Assert.True(bilgi.Basarili);
        Assert.True(bilgi.Yerel);
        Assert.Equal("0.40.23", bilgi.Surum);
        Assert.Equal(2, bilgi.ModelSayisi);
        Assert.NotNull(bilgi.Gecikme);
        Assert.Equal("Q4_K_M", bilgi.ModelAyrintisi?.Nicemleme);
        Assert.Equal(100, bilgi.Yuklu?.GpuYuzdesi);
    }

    [Fact]
    public async Task Denetle_ModelVerilmezseIlkModelKullanilir_YukluDegilseYukluNull()
    {
        using var saglayici = Ollama(TamSunucu().Ekle("/api/ps", """{"models":[]}"""));
        var bilgi = await BaglantiDenetleyici.DenetleAsync(saglayici, "http://127.0.0.1:11434", null);

        Assert.Equal("llama3.2:1b", bilgi.Model); // liste ada göre sıralı gelir
        Assert.Null(bilgi.Yuklu);
    }

    [Fact]
    public async Task Denetle_BaglantiYoksaHataDoluDoner_FirlatmAz()
    {
        using var saglayici = Ollama(new YolluSunucu { FirlatilacakHata = new HttpRequestException("reddedildi") });
        var bilgi = await BaglantiDenetleyici.DenetleAsync(saglayici, "http://localhost:11434", "qwen2.5:3b");

        Assert.False(bilgi.Basarili);
        Assert.NotNull(bilgi.Hata);
        Assert.Null(bilgi.Surum);
        Assert.Null(bilgi.Gecikme);
    }

    [Fact]
    public async Task Denetle_EkBilgiVermeyenSaglayicidaYalnizcaListeKullanilir()
    {
        var sahte = new SahteSaglayici { Modeller = new[] { "a", "b", "c" } };
        var bilgi = await BaglantiDenetleyici.DenetleAsync(sahte, "https://api.groq.com/openai/v1", "b");

        Assert.True(bilgi.Basarili);
        Assert.False(bilgi.Yerel);
        Assert.Equal(3, bilgi.ModelSayisi);
        Assert.Null(bilgi.Surum);
        Assert.Null(bilgi.ModelAyrintisi);
    }

    [Theory]
    [InlineData("http://localhost:11434", true)]
    [InlineData("http://127.0.0.1:11434", true)]
    [InlineData("http://[::1]:11434", true)]
    [InlineData("http://192.168.1.20:11434", false)]
    [InlineData("https://api.groq.com/openai/v1", false)]
    [InlineData("bozuk adres", false)]
    [InlineData(null, false)]
    public void YerelAdresMi(string? adres, bool beklenen) => Assert.Equal(beklenen, BaglantiDenetleyici.YerelAdresMi(adres));

    [Fact]
    public void Sunucu_AdrestenYalnizcaHostAlinir()
    {
        Assert.Equal("api.groq.com", BaglantiDenetleyici.Sunucu("https://api.groq.com/openai/v1"));
        Assert.Equal("adres değil", BaglantiDenetleyici.Sunucu("adres değil"));
    }

    // ---------------------------------------------------------------- Yanıt istatistikleri

    [Fact]
    public async Task OllamaAkis_SonSatirdakiSayaclarIstatistigeYazilir()
    {
        var satirlar = string.Join("\n",
            """{"message":{"content":"Mer"},"done":false}""",
            """{"message":{"content":"haba"},"done":false}""",
            """{"message":{"content":""},"done":true,"total_duration":5518991200,"load_duration":2263443500,"prompt_eval_count":30,"eval_count":10,"eval_duration":250000000}""");
        using var saglayici = new OllamaSaglayici(new HttpClient(new SahteOllamaSunucu { YanitGovdesi = satirlar }), "http://localhost:11434");

        await foreach (var _ in saglayici.AkisAsync(new SohbetIstegi("qwen2.5:3b", new[] { Mesaj.Kullanici("selam") }))) { }

        var olcum = saglayici.SonIstatistik;
        Assert.NotNull(olcum);
        Assert.Equal(10, olcum!.TokenSayisi);
        Assert.Equal(30, olcum.IstemTokenSayisi);
        Assert.Equal(TimeSpan.FromMilliseconds(250), olcum.UretimSuresi);
        Assert.Equal(2.2634435, olcum.YuklemeSuresi!.Value.TotalSeconds, 6);
        Assert.Equal(40, olcum.TokenHizi!.Value, 3);
    }

    [Fact]
    public async Task OllamaAkissiz_YanittakiSayaclarOkunur_SayacYoksaNull()
    {
        var govde = """{"message":{"role":"assistant","content":"Selam"},"done":true,"eval_count":5,"eval_duration":100000000}""";
        using (var saglayici = new OllamaSaglayici(new HttpClient(new SahteOllamaSunucu { YanitGovdesi = govde }), "http://localhost:11434"))
        {
            await saglayici.YanitAlAsync(new SohbetIstegi("m", new[] { Mesaj.Kullanici("x") }));
            Assert.Equal(5, saglayici.SonIstatistik?.TokenSayisi);
            Assert.Equal(50, saglayici.SonIstatistik!.TokenHizi!.Value, 3);
        }

        using (var saglayici = new OllamaSaglayici(new HttpClient(SahteOllamaSunucu.SohbetYaniti("Selam")), "http://localhost:11434"))
        {
            await saglayici.YanitAlAsync(new SohbetIstegi("m", new[] { Mesaj.Kullanici("x") }));
            Assert.Null(saglayici.SonIstatistik);
        }
    }

    [Fact]
    public async Task OpenAi_UsageAlaniOkunur_AkistaGroqEkiDeOkunur()
    {
        var istek = new SohbetIstegi("llama", new[] { Mesaj.Kullanici("x") });
        var json = """{"choices":[{"message":{"role":"assistant","content":"Selam"}}],"usage":{"prompt_tokens":12,"completion_tokens":7}}""";
        using (var saglayici = new OpenAiUyumluSaglayici("https://api.ornek.com/v1", "anahtar", new HttpClient(SahteHttpSunucu.Json(json))))
        {
            await saglayici.YanitAlAsync(istek);
            Assert.Equal(7, saglayici.SonIstatistik?.TokenSayisi);
            Assert.Equal(12, saglayici.SonIstatistik?.IstemTokenSayisi);
        }

        var sse = SahteHttpSunucu.Sse(
            """data: {"choices":[{"delta":{"content":"Mer"}}]}""", "",
            """data: {"choices":[{"delta":{"content":"haba"}}],"x_groq":{"usage":{"prompt_tokens":3,"completion_tokens":2}}}""", "",
            "data: [DONE]");
        using (var saglayici = new OpenAiUyumluSaglayici("https://api.groq.com/openai/v1", "anahtar", new HttpClient(sse)))
        {
            await foreach (var _ in saglayici.AkisAsync(istek)) { }
            Assert.Equal(2, saglayici.SonIstatistik?.TokenSayisi);
        }
    }

    [Fact]
    public async Task ChatServisi_YanitaIstatistikEkler_ToplamSureyiKendisiOlcer()
    {
        var saglayici = new SahteSaglayici { Gecikme = TimeSpan.FromMilliseconds(30) }.YanitEkle("Selam").YanitEkle("İkinci");
        var servis = new ChatServisi(saglayici, "sahte-model");

        var yanit = await servis.GonderAsync("merhaba");
        Assert.NotNull(yanit.Istatistik);
        Assert.Equal("sahte-model", yanit.Istatistik!.Model);
        Assert.True(yanit.Istatistik.ToplamSure >= TimeSpan.FromMilliseconds(20));
        Assert.Null(yanit.Istatistik.TokenSayisi); // sahte sağlayıcı sayaç bildirmez
        Assert.Same(yanit.Istatistik, servis.SonIstatistik);

        var akisli = await servis.GonderAkisAsync("tekrar", null);
        Assert.NotNull(akisli.Istatistik);
        Assert.Null(servis.Gecmis[0].Istatistik); // kullanıcı mesajında ölçüm olmaz
    }

    [Fact]
    public async Task ChatServisi_OllamaSayaclariniYanitaTasir()
    {
        var satirlar = string.Join("\n",
            """{"message":{"content":"Selam"},"done":false}""",
            """{"message":{"content":""},"done":true,"eval_count":42,"eval_duration":1000000000}""");
        using var saglayici = new OllamaSaglayici(new HttpClient(new SahteOllamaSunucu { YanitGovdesi = satirlar }), "http://localhost:11434");
        var servis = new ChatServisi(saglayici, "qwen2.5:3b");

        var yanit = await servis.GonderAkisAsync("merhaba", null);

        Assert.Equal(42, yanit.Istatistik?.TokenSayisi);
        Assert.Equal(42, yanit.Istatistik!.TokenHizi!.Value, 3);
        Assert.StartsWith("qwen2.5:3b · 42 token · 42 token/sn · ", yanit.Istatistik.Ozet());
    }

    [Fact]
    public void Ozet_TurkceBicimdeYazilir()
    {
        var olcum = new YanitIstatistigi
        {
            Model = "qwen2.5:3b",
            TokenSayisi = 142,
            UretimSuresi = TimeSpan.FromSeconds(3.7368),
            ToplamSure = TimeSpan.FromSeconds(3.74),
            YuklemeSuresi = TimeSpan.FromSeconds(5.3)
        };
        Assert.Equal("qwen2.5:3b · 142 token · 38 token/sn · 3,7 sn · model yüklemesi 5,3 sn", olcum.Ozet());

        var kisa = new YanitIstatistigi { Model = "m", ToplamSure = TimeSpan.FromMilliseconds(850) };
        Assert.Equal("m · 850 ms", kisa.Ozet());
        Assert.Null(kisa.TokenHizi);

        var yavas = new YanitIstatistigi { TokenSayisi = 9, ToplamSure = TimeSpan.FromSeconds(2) };
        Assert.Equal("9 token · 4,5 token/sn · 2,0 sn", yavas.Ozet());
    }

    [Theory]
    [InlineData(1929912432L, "1,8 GB")]
    [InlineData(524288000L, "500 MB")]
    [InlineData(2048L, "2 KB")]
    public void Bicim_BoyutOkunurYazilir(long bayt, string beklenen) => Assert.Equal(beklenen, Bicim.Boyut(bayt));

    [Fact]
    public void Mesaj_IstatistikYoksaJsonaYazilmaz_VarsaGeriOkunur()
    {
        using var klasor = new GeciciKlasor();
        var depo = new SohbetDeposu(klasor.Klasor);
        var sohbet = new Sohbet();
        sohbet.Mesajlar.Add(Mesaj.Kullanici("soru"));
        sohbet.Mesajlar.Add(Mesaj.Asistan("yanıt") with
        {
            Istatistik = new YanitIstatistigi { Model = "qwen2.5:3b", TokenSayisi = 12, ToplamSure = TimeSpan.FromSeconds(1.5) }
        });
        depo.Kaydet(sohbet);

        var metin = File.ReadAllText(Path.Combine(depo.Klasor, sohbet.Id + ".json"));
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(metin, "\"istatistik\""));
        Assert.DoesNotContain("tokenHizi", metin);

        var okunan = depo.Yukle(sohbet.Id)!;
        Assert.Null(okunan.Mesajlar[0].Istatistik);
        Assert.Equal(12, okunan.Mesajlar[1].Istatistik?.TokenSayisi);
        Assert.Equal(TimeSpan.FromSeconds(1.5), okunan.Mesajlar[1].Istatistik?.ToplamSure);
    }
}
