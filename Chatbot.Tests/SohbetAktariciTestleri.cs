using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.Tests;

public class SohbetAktariciTestleri : IDisposable
{
    private readonly GeciciKlasor _gecici = new();

    public void Dispose() => _gecici.Dispose();

    [Fact]
    public void Markdown_BaslikBilgilerVeMesajlariIcerir()
    {
        var sohbet = SohbetDeposuTestleri.OrnekSohbet();

        var md = SohbetAktarici.DisaAktarMarkdown(sohbet);

        Assert.StartsWith("# Kalıtım nedir?", md);
        Assert.Contains("- **Tarih:** 17.12.2026 10:00", md);
        Assert.Contains("- **Model:** qwen2.5:3b", md);
        Assert.Contains("- **Rol:** NTP Ders Asistanı", md);
        Assert.Contains("**Siz:**", md);
        Assert.Contains("**Asistan:**", md);
        Assert.Contains("İğne, şeker, ölçü, çay, ğ ı", md);
        Assert.Contains(SohbetAktarici.DurdurulduNotu, md);
        Assert.True(md.IndexOf("**Siz:**", StringComparison.Ordinal) < md.IndexOf("**Asistan:**", StringComparison.Ordinal));
    }

    [Fact]
    public void Markdown_KesilmeyenYanittaNotYok_ModelBossaTire()
    {
        var sohbet = new Sohbet
        {
            Baslik = "Deneme",
            Mesajlar = { Mesaj.Kullanici("Selam"), Mesaj.Asistan("Merhaba") }
        };

        var md = SohbetAktarici.DisaAktarMarkdown(sohbet);

        Assert.DoesNotContain(SohbetAktarici.DurdurulduNotu, md);
        Assert.Contains("- **Model:** -", md);
        Assert.Contains("- **Rol:** Genel Asistan", md); // PersonaId yok → varsayılan
    }

    [Fact]
    public void JsonDisaVeIceAktar_IcerigiKorurAmaYeniKimlikVerir()
    {
        var sohbet = SohbetDeposuTestleri.OrnekSohbet();
        var yol = Path.Combine(_gecici.Yol, "disari", "sohbet.json");

        SohbetAktarici.DisaAktarJson(sohbet, yol);
        var alinan = SohbetAktarici.IceAktarJson(yol);

        Assert.NotEqual(sohbet.Id, alinan.Id);
        Assert.Equal(sohbet.Baslik, alinan.Baslik);
        Assert.Equal(sohbet.Mesajlar, alinan.Mesajlar);
        Assert.True(File.Exists(yol)); // kullanıcının dosyasına dokunulmaz
        Assert.DoesNotContain(_gecici.TumDosyalar(), d => d.EndsWith(".tmp"));
    }

    [Fact]
    public void IceAktar_DosyaYoksaHata()
    {
        var hata = Assert.Throws<SohbetDosyasiHatasi>(() =>
            SohbetAktarici.IceAktarJson(Path.Combine(_gecici.Yol, "yok.json")));
        Assert.Contains("okunamadı", hata.Message);
    }

    [Theory]
    [InlineData("bu json değil")]
    [InlineData("[1, 2, 3]")]
    [InlineData("""{ "mesajlar": [ { "rol": "Uzayli", "icerik": "x", "zaman": "2026-12-17T10:00:00" } ] }""")]
    public void IceAktar_BozukJsonSohbetDosyasiHatasiFirlatir(string icerik)
    {
        var yol = Path.Combine(_gecici.Yol, "bozuk.json");
        File.WriteAllText(yol, icerik);

        Assert.Throws<SohbetDosyasiHatasi>(() => SohbetAktarici.IceAktarJson(yol));
        Assert.True(File.Exists(yol)); // kullanıcının dosyası .bozuk yapılmaz
    }

    [Theory]
    [InlineData("null")]
    [InlineData("""{ "mesajlar": null }""")]
    [InlineData("""{ "mesajlar": [ { "rol": "Sistem", "icerik": "x", "zaman": "2026-12-17T10:00:00" } ] }""")]
    [InlineData("""{ "mesajlar": [ { "rol": "Kullanici", "zaman": "2026-12-17T10:00:00" } ] }""")]
    [InlineData("""{ "mesajlar": [ { "rol": 9, "icerik": "x", "zaman": "2026-12-17T10:00:00" } ] }""")]
    public void IceAktar_GecersizIcerikSohbetDosyasiHatasiFirlatir(string icerik)
    {
        var yol = Path.Combine(_gecici.Yol, "gecersiz.json");
        File.WriteAllText(yol, icerik);

        Assert.Throws<SohbetDosyasiHatasi>(() => SohbetAktarici.IceAktarJson(yol));
    }

    [Fact]
    public void IceAktar_BaslikYoksaIlkMesajdanUretir()
    {
        var yol = Path.Combine(_gecici.Yol, "basliksiz.json");
        File.WriteAllText(yol, """
            { "baslik": "", "mesajlar": [ { "rol": "Kullanici", "icerik": "Arayüz nedir?", "zaman": "2026-12-17T10:00:00" } ] }
            """);

        var sohbet = SohbetAktarici.IceAktarJson(yol);

        Assert.Equal("Arayüz nedir?", sohbet.Baslik);
        Assert.Equal("", sohbet.Model);
    }
}
