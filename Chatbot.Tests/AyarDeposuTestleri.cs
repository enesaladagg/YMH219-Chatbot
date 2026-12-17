using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.Tests;

public class AyarDeposuTestleri : IDisposable
{
    private readonly GeciciKlasor _gecici = new();

    public void Dispose() => _gecici.Dispose();

    [Fact]
    public void DosyaYoksa_VarsayilanAyarlarDoner()
    {
        var ayarlar = new AyarDeposu(_gecici.Klasor).Yukle();

        Assert.Equal(SaglayiciTuru.Ollama, ayarlar.SaglayiciTuru);
        Assert.Equal(OllamaSaglayici.VarsayilanAdres, ayarlar.OllamaAdresi);
        Assert.Equal(0.7, ayarlar.Sicaklik);
        Assert.Equal(20, ayarlar.BaglamMesajSiniri);
        Assert.Equal(PersonaKatalogu.VarsayilanId, ayarlar.SonPersonaId);
        Assert.True(ayarlar.AkisAcik);
        Assert.False(ayarlar.KoyuTema);
        Assert.Null(ayarlar.PencereGenisligi);
    }

    [Fact]
    public void KaydetVeYukle_DegerleriKorur()
    {
        var depo = new AyarDeposu(_gecici.Klasor);
        var ayarlar = new Ayarlar
        {
            SaglayiciTuru = SaglayiciTuru.Bulut,
            BulutAdresi = "https://ornek.com/v1",
            SonModel = "qwen2.5:3b",
            Sicaklik = 1.3,
            BaglamMesajSiniri = 40,
            KoyuTema = true,
            SonPersonaId = "ntp-ders",
            OzelTalimat = "Kısa ve öz yanıt ver; ığüşöç İĞÜŞÖÇ",
            AkisAcik = false,
            PencereGenisligi = 1200,
            PencereYuksekligi = 800
        };

        Assert.True(depo.Kaydet(ayarlar));
        var okunan = new AyarDeposu(_gecici.Klasor).Yukle();

        Assert.Equal(SaglayiciTuru.Bulut, okunan.SaglayiciTuru);
        Assert.Equal("https://ornek.com/v1", okunan.BulutAdresi);
        Assert.Equal("qwen2.5:3b", okunan.SonModel);
        Assert.Equal(1.3, okunan.Sicaklik);
        Assert.Equal(40, okunan.BaglamMesajSiniri);
        Assert.True(okunan.KoyuTema);
        Assert.Equal("ntp-ders", okunan.SonPersonaId);
        Assert.Equal("Kısa ve öz yanıt ver; ığüşöç İĞÜŞÖÇ", okunan.OzelTalimat);
        Assert.False(okunan.AkisAcik);
        Assert.Equal(1200, okunan.PencereGenisligi);
        Assert.Equal(800, okunan.PencereYuksekligi);
    }

    [Fact]
    public void Dosya_OkunabilirMetinOlarakYazilir()
    {
        var depo = new AyarDeposu(_gecici.Klasor);
        depo.Kaydet(new Ayarlar { SaglayiciTuru = SaglayiciTuru.Bulut, OzelTalimat = "Şöyle ığ" });

        var metin = File.ReadAllText(depo.Yol);
        Assert.Contains("\"Bulut\"", metin);
        Assert.Contains("Şöyle ığ", metin);
    }

    [Fact]
    public void BozukDosya_VarsayilanDonerVeDosyayiBozukOlarakSaklar()
    {
        var depo = new AyarDeposu(_gecici.Klasor);
        File.WriteAllText(depo.Yol, "{ bu json değil");

        var ayarlar = depo.Yukle();

        Assert.Equal(0.7, ayarlar.Sicaklik);
        Assert.False(File.Exists(depo.Yol));
        Assert.Equal("{ bu json değil", File.ReadAllText(depo.Yol + ".bozuk"));
    }

    [Fact]
    public void Yukle_GecersizDegerleriDuzeltir()
    {
        var depo = new AyarDeposu(_gecici.Klasor);
        File.WriteAllText(depo.Yol, """
            { "sicaklik": 9, "baglamMesajSiniri": 0, "ollamaAdresi": "adres değil", "saglayiciTuru": 7, "sonPersonaId": null }
            """);

        var ayarlar = depo.Yukle();

        Assert.Equal(2.0, ayarlar.Sicaklik);
        Assert.Equal(Ayarlar.EnAzBaglamMesaji, ayarlar.BaglamMesajSiniri);
        Assert.Equal(OllamaSaglayici.VarsayilanAdres, ayarlar.OllamaAdresi);
        Assert.Equal(SaglayiciTuru.Ollama, ayarlar.SaglayiciTuru);
        Assert.Equal(PersonaKatalogu.VarsayilanId, ayarlar.SonPersonaId);
    }

    [Fact]
    public void Kaydet_GeciciDosyaBirakmaz()
    {
        var depo = new AyarDeposu(_gecici.Klasor);
        depo.Kaydet(new Ayarlar());
        depo.Kaydet(new Ayarlar { KoyuTema = true });

        Assert.Equal(new[] { AyarDeposu.DosyaAdi }, _gecici.TumDosyalar());
    }

    [Theory]
    [InlineData(-1.0, 0.0)]
    [InlineData(2.5, 2.0)]
    [InlineData(double.NaN, 0.7)]
    [InlineData(double.PositiveInfinity, 0.7)]
    [InlineData(1.2, 1.2)]
    public void Dogrula_SicakligiSinirlar(double verilen, double beklenen)
    {
        var ayarlar = new Ayarlar { Sicaklik = verilen };
        ayarlar.Dogrula();
        Assert.Equal(beklenen, ayarlar.Sicaklik);
    }

    [Theory]
    [InlineData(-5, 2)]
    [InlineData(1, 2)]
    [InlineData(10, 10)]
    [InlineData(5000, 200)]
    public void Dogrula_BaglamSiniriniSinirlar(int verilen, int beklenen)
    {
        var ayarlar = new Ayarlar { BaglamMesajSiniri = verilen };
        ayarlar.Dogrula();
        Assert.Equal(beklenen, ayarlar.BaglamMesajSiniri);
    }

    [Fact]
    public void Dogrula_GecersizAdresleriVeBosAlanlariDuzeltir()
    {
        var ayarlar = new Ayarlar
        {
            OllamaAdresi = "ftp://sunucu",
            BulutAdresi = "",
            SonModel = null!,
            SonPersonaId = "  ",
            OzelTalimat = null!,
            SaglayiciTuru = (SaglayiciTuru)42
        };

        ayarlar.Dogrula();

        Assert.Equal(OllamaSaglayici.VarsayilanAdres, ayarlar.OllamaAdresi);
        Assert.Equal(Ayarlar.VarsayilanBulutAdresi, ayarlar.BulutAdresi);
        Assert.Equal("", ayarlar.SonModel);
        Assert.Equal(PersonaKatalogu.VarsayilanId, ayarlar.SonPersonaId);
        Assert.Equal("", ayarlar.OzelTalimat);
        Assert.Equal(SaglayiciTuru.Ollama, ayarlar.SaglayiciTuru);
    }

    [Theory]
    [InlineData(1200, 800, true)]
    [InlineData(100, 800, false)]
    [InlineData(1200, null, false)]
    [InlineData(50_000, 800, false)]
    public void Dogrula_AnlamsizPencereBoyutunuUnutur(int? genislik, int? yukseklik, bool korunur)
    {
        var ayarlar = new Ayarlar { PencereGenisligi = genislik, PencereYuksekligi = yukseklik };
        ayarlar.Dogrula();

        Assert.Equal(korunur ? genislik : null, ayarlar.PencereGenisligi);
        Assert.Equal(korunur ? yukseklik : null, ayarlar.PencereYuksekligi);
    }

    [Fact]
    public void KodPaneliAyarlari_VarsayilanAcikVeKaydedilir()
    {
        Assert.True(new Ayarlar().KodPaneliKullan);
        Assert.Null(new Ayarlar().KodPaneliGenisligi);

        var depo = new AyarDeposu(_gecici.Klasor);
        Assert.True(depo.Kaydet(new Ayarlar { KodPaneliKullan = false, KodPaneliGenisligi = 520 }));
        var okunan = new AyarDeposu(_gecici.Klasor).Yukle();

        Assert.False(okunan.KodPaneliKullan);
        Assert.Equal(520, okunan.KodPaneliGenisligi);
    }

    [Fact]
    public void KodPaneliAyarlari_EskiDosyadaYoksaVarsayilanKullanilir()
    {
        File.WriteAllText(_gecici.Klasor.Yol(AyarDeposu.DosyaAdi), "{ \"KoyuTema\": true }");

        var okunan = new AyarDeposu(_gecici.Klasor).Yukle();

        Assert.True(okunan.KoyuTema);
        Assert.True(okunan.KodPaneliKullan);
        Assert.Null(okunan.KodPaneliGenisligi);
    }

    [Theory]
    [InlineData(480, true)]
    [InlineData(50, false)]
    [InlineData(-5, false)]
    [InlineData(50_000, false)]
    public void Dogrula_AnlamsizKodPaneliGenisliginiUnutur(int genislik, bool korunur)
    {
        var ayarlar = new Ayarlar { KodPaneliGenisligi = genislik };
        ayarlar.Dogrula();

        Assert.Equal(korunur ? genislik : null, ayarlar.KodPaneliGenisligi);
    }
}
