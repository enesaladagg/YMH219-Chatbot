using System.Net;
using System.Text.Json;
using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.Tests;

/// <summary>Yanıtın parça parça gelmesi (akış), durdurma ve yeniden üretme testleri.</summary>
public class AkisTestleri
{
    [Fact]
    public async Task GonderAkis_ParcalarBirikerekBildirilir_VeGecmiseTamYanitEklenir()
    {
        var saglayici = new SahteSaglayici { ParcaBoyu = 3 }.YanitEkle("Merhaba dünya");
        var servis = new ChatServisi(saglayici, "m");
        var bildirimler = new List<string>();

        var yanit = await servis.GonderAkisAsync("selam", bildirimler.Add);

        Assert.Equal("Merhaba dünya", yanit.Icerik);
        Assert.Equal("Mer", bildirimler[0]);
        Assert.Equal("Merhaba dünya", bildirimler[^1]);
        Assert.True(bildirimler.Count > 2);
        Assert.Equal(2, servis.Gecmis.Count);
        Assert.False(servis.Gecmis[1].Kesildi);
        Assert.False(servis.Mesgul);
    }

    [Fact]
    public async Task Durdurulursa_GelenKisimKesildiOlarakSaklanir()
    {
        var saglayici = new SahteSaglayici { ParcaBoyu = 2 }.YanitEkle("abcdefghij");
        var servis = new ChatServisi(saglayici, "m");
        using var iptal = new CancellationTokenSource();

        var yanit = await servis.GonderAkisAsync("soru", metin =>
        {
            if (metin.Length >= 4) iptal.Cancel();
        }, iptal.Token);

        Assert.True(yanit.Kesildi);
        Assert.Equal("abcd", yanit.Icerik);
        Assert.Equal(2, servis.Gecmis.Count);
    }

    [Fact]
    public async Task HicParcaGelmedenDurdurulursa_KullaniciMesajiGeriAlinir()
    {
        var saglayici = new SahteSaglayici { Gecikme = TimeSpan.FromSeconds(5) };
        var servis = new ChatServisi(saglayici, "m");
        using var iptal = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => servis.GonderAkisAsync("soru", null, iptal.Token));

        Assert.Empty(servis.Gecmis);
        Assert.False(servis.Mesgul);
    }

    [Fact]
    public async Task AkistaHata_KullaniciMesajiniGeriAlir()
    {
        var saglayici = new SahteSaglayici().HataEkle(new SohbetHatasi(HataTuru.BaglantiYok, "yok"));
        var servis = new ChatServisi(saglayici, "m");

        var hata = await Assert.ThrowsAsync<SohbetHatasi>(() => servis.GonderAkisAsync("soru", null));

        Assert.Equal(HataTuru.BaglantiYok, hata.Tur);
        Assert.Empty(servis.Gecmis);
    }

    [Fact]
    public async Task YenidenUret_SonYanitiDegistirir_AyniSoruyuTekrarGonderir()
    {
        var saglayici = new SahteSaglayici().YanitEkle("ilk").YanitEkle("ikinci");
        var servis = new ChatServisi(saglayici, "m");
        await servis.GonderAkisAsync("soru", null);

        var yeni = await servis.SonYanitiYenidenUretAsync(null);

        Assert.Equal("ikinci", yeni.Icerik);
        Assert.Equal(new[] { "soru", "ikinci" }, servis.Gecmis.Select(m => m.Icerik));
        // İkinci istekte eski yanıt bağlama girmemeli.
        Assert.DoesNotContain(saglayici.AlinanIstekler[1].Mesajlar, m => m.Icerik == "ilk");
    }

    [Fact]
    public async Task YenidenUret_HataOlursaEskiYanitGeriGelir()
    {
        var saglayici = new SahteSaglayici().YanitEkle("ilk").HataEkle(new SohbetHatasi(HataTuru.SunucuHatasi, "x"));
        var servis = new ChatServisi(saglayici, "m");
        await servis.GonderAkisAsync("soru", null);

        await Assert.ThrowsAsync<SohbetHatasi>(() => servis.SonYanitiYenidenUretAsync(null));

        Assert.Equal(new[] { "soru", "ilk" }, servis.Gecmis.Select(m => m.Icerik));
    }

    [Fact]
    public async Task YenidenUret_YanitYoksaFirlatir()
    {
        var servis = new ChatServisi(new SahteSaglayici(), "m");
        await Assert.ThrowsAsync<InvalidOperationException>(() => servis.SonYanitiYenidenUretAsync(null));
    }

    [Fact]
    public async Task Ollama_NdjsonAkisiniParcaParcaOkur()
    {
        var satirlar = string.Join("\n",
            """{"message":{"role":"assistant","content":"Mer"},"done":false}""",
            """{"message":{"role":"assistant","content":"haba"},"done":false}""",
            "",
            """{"message":{"role":"assistant","content":""},"done":true}""");
        var sunucu = new SahteOllamaSunucu { YanitGovdesi = satirlar };
        using var saglayici = new OllamaSaglayici(new HttpClient(sunucu));

        var parcalar = new List<string>();
        await foreach (var p in saglayici.AkisAsync(new SohbetIstegi("m", new[] { Mesaj.Kullanici("selam") })))
            parcalar.Add(p);

        Assert.Equal(new[] { "Mer", "haba" }, parcalar);
        using var govde = JsonDocument.Parse(sunucu.SonGovde!);
        Assert.True(govde.RootElement.GetProperty("stream").GetBoolean());
    }

    [Fact]
    public async Task Ollama_AkisIcindeHataSatiriSohbetHatasiOlur()
    {
        var sunucu = new SahteOllamaSunucu { YanitGovdesi = """{"error":"bellek yetersiz"}""" };
        using var saglayici = new OllamaSaglayici(new HttpClient(sunucu));

        var hata = await Assert.ThrowsAsync<SohbetHatasi>(async () =>
        {
            await foreach (var _ in saglayici.AkisAsync(new SohbetIstegi("m", new[] { Mesaj.Kullanici("a") }))) { }
        });
        Assert.Contains("bellek yetersiz", hata.Message);
    }

    [Fact]
    public async Task Ollama_Akista404ModelBulunamadiOlur()
    {
        var sunucu = SahteOllamaSunucu.Hata(HttpStatusCode.NotFound, """{"error":"model 'x' not found"}""");
        using var saglayici = new OllamaSaglayici(new HttpClient(sunucu));

        var hata = await Assert.ThrowsAsync<SohbetHatasi>(async () =>
        {
            await foreach (var _ in saglayici.AkisAsync(new SohbetIstegi("x", new[] { Mesaj.Kullanici("a") }))) { }
        });
        Assert.Equal(HataTuru.ModelBulunamadi, hata.Tur);
    }

    [Fact]
    public async Task Ollama_BaglantiYoksaAkisBaglantiYokVerir()
    {
        using var saglayici = new OllamaSaglayici(new HttpClient(SahteOllamaSunucu.BaglantiReddedildi()));
        var hata = await Assert.ThrowsAsync<SohbetHatasi>(async () =>
        {
            await foreach (var _ in saglayici.AkisAsync(new SohbetIstegi("m", new[] { Mesaj.Kullanici("a") }))) { }
        });
        Assert.Equal(HataTuru.BaglantiYok, hata.Tur);
    }
}
