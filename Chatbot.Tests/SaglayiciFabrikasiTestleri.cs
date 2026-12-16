using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.Tests;

public class SaglayiciFabrikasiTestleri
{
    [Fact]
    public void Olustur_OllamaSecilinceOllamaSaglayiciDondurur()
    {
        var ayarlar = new Ayarlar { SaglayiciTuru = SaglayiciTuru.Ollama };

        using var saglayici = (IDisposable)SaglayiciFabrikasi.Olustur(ayarlar, apiAnahtari: "");

        Assert.IsType<OllamaSaglayici>(saglayici);
    }

    [Fact]
    public void Olustur_BulutSecilinceAdresinHostunuAdaYazar()
    {
        var ayarlar = new Ayarlar { SaglayiciTuru = SaglayiciTuru.Bulut, BulutAdresi = "https://openrouter.ai/api/v1" };

        var saglayici = SaglayiciFabrikasi.Olustur(ayarlar, apiAnahtari: "test-anahtari");

        Assert.IsType<OpenAiUyumluSaglayici>(saglayici);
        Assert.Equal("Bulut API (openrouter.ai)", saglayici.Ad);
        ((IDisposable)saglayici).Dispose();
    }

    [Fact]
    public async Task Olustur_AnahtarYoksaBulutIstegiAnlasilirHataVerir()
    {
        var ayarlar = new Ayarlar { SaglayiciTuru = SaglayiciTuru.Bulut };
        var saglayici = SaglayiciFabrikasi.Olustur(ayarlar, apiAnahtari: "");

        var hata = await Assert.ThrowsAsync<SohbetHatasi>(() => saglayici.ModelleriListeleAsync());

        Assert.Equal(HataTuru.YetkisizAnahtar, hata.Tur);
        ((IDisposable)saglayici).Dispose();
    }

    [Fact]
    public void Olustur_GecersizOllamaAdresindeArgumentExceptionFirlatir()
    {
        var ayarlar = new Ayarlar { OllamaAdresi = "localhost:11434" };

        Assert.Throws<ArgumentException>(() => SaglayiciFabrikasi.Olustur(ayarlar, apiAnahtari: ""));
    }

    [Fact]
    public void KisaAd_SaglayiciyaGoreDogruMetniVerir()
    {
        Assert.Equal("Ollama", SaglayiciFabrikasi.KisaAd(new Ayarlar()));
        Assert.Equal("Bulut API (api.groq.com)",
            SaglayiciFabrikasi.KisaAd(new Ayarlar { SaglayiciTuru = SaglayiciTuru.Bulut }));
    }

    [Fact]
    public void VarsayilanBulutAdresi_Groqtur()
    {
        Assert.Equal("https://api.groq.com/openai/v1", new Ayarlar().BulutAdresi);
    }
}
