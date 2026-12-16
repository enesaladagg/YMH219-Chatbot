using Chatbot.Services;

namespace Chatbot.Tests;

public class KomutIsleyiciTestleri
{
    [Theory]
    [InlineData("Merhaba", "Merhaba")]
    [InlineData("  Kalıtım nedir?  ", "Kalıtım nedir?")]
    [InlineData("a/b yolu", "a/b yolu")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void SlashIleBaslamayanMetin_KomutDegil(string? girdi, string beklenen)
    {
        var sonuc = KomutIsleyici.Coz(girdi);

        Assert.Equal(KomutTuru.KomutDegil, sonuc.Tur);
        Assert.False(sonuc.KomutMu);
        Assert.Equal(beklenen, sonuc.Arguman);
    }

    [Theory]
    [InlineData("//etc/hosts nedir?", "/etc/hosts nedir?")]
    [InlineData("//yardim", "/yardim")]
    [InlineData("//", "/")]
    public void CiftSlash_BirSlashSilinipMesajOlarakGonderilir(string girdi, string beklenen)
    {
        var sonuc = KomutIsleyici.Coz(girdi);

        Assert.Equal(KomutTuru.KomutDegil, sonuc.Tur);
        Assert.Equal(beklenen, sonuc.Arguman);
    }

    [Theory]
    [InlineData("/yardim", KomutTuru.Yardim)]
    [InlineData("/help", KomutTuru.Yardim)]
    [InlineData("/YARDIM", KomutTuru.Yardim)]
    [InlineData("/yardım", KomutTuru.Yardim)]
    [InlineData("/temizle", KomutTuru.Temizle)]
    [InlineData("/clear", KomutTuru.Temizle)]
    [InlineData("/yeni", KomutTuru.Yeni)]
    [InlineData("/kaydet", KomutTuru.Kaydet)]
    [InlineData("/disaaktar", KomutTuru.DisaAktar)]
    [InlineData("/dışa-aktar", KomutTuru.DisaAktar)]
    [InlineData("/tekrar", KomutTuru.Tekrar)]
    [InlineData("  /Tekrar  ", KomutTuru.Tekrar)]
    [InlineData("/temizle fazladan yazı", KomutTuru.Temizle)]
    public void ArgumansizKomutlar(string girdi, KomutTuru beklenen)
    {
        var sonuc = KomutIsleyici.Coz(girdi);

        Assert.Equal(beklenen, sonuc.Tur);
        Assert.True(sonuc.KomutMu);
    }

    [Fact]
    public void Yardim_KomutListesiniVerir()
    {
        var sonuc = KomutIsleyici.Coz("/yardim");

        Assert.Equal(KomutIsleyici.YardimMetni, sonuc.Mesaj);
        foreach (var komut in new[] { "/temizle", "/model", "/rol", "/sicaklik", "/kaydet", "/disaaktar", "/yeni", "/tekrar", "//" })
            Assert.Contains(komut, sonuc.Mesaj);
    }

    [Fact]
    public void Model_ArgumanliDegistirir()
    {
        var sonuc = KomutIsleyici.Coz("/model   qwen2.5:3b ");

        Assert.Equal(KomutTuru.ModelDegistir, sonuc.Tur);
        Assert.Equal("qwen2.5:3b", sonuc.Arguman);
    }

    [Fact]
    public void Model_ArgumansizGosterir()
    {
        Assert.Equal(KomutTuru.ModelGoster, KomutIsleyici.Coz("/model").Tur);
        Assert.Equal(KomutTuru.ModelGoster, KomutIsleyici.Coz("/MODEL   ").Tur);
    }

    [Theory]
    [InlineData("/rol ntp", "ntp-ders")]
    [InlineData("/rol NTP Ders Asistanı", "ntp-ders")]
    [InlineData("/ROL çevirmen", "cevirmen")]
    [InlineData("/rol özel", "ozel")]
    public void Rol_BulunanRolunKimliginiDondurur(string girdi, string beklenenId)
    {
        var sonuc = KomutIsleyici.Coz(girdi);

        Assert.Equal(KomutTuru.RolDegistir, sonuc.Tur);
        Assert.Equal(beklenenId, sonuc.Arguman);
    }

    [Fact]
    public void Rol_ArgumansizRolleriListeler()
    {
        var sonuc = KomutIsleyici.Coz("/rol");

        Assert.Equal(KomutTuru.RolListele, sonuc.Tur);
        foreach (var persona in PersonaKatalogu.Hazir)
            Assert.Contains(persona.Id, sonuc.Mesaj);
        Assert.Contains(PersonaKatalogu.OzelId, sonuc.Mesaj);
    }

    [Fact]
    public void Rol_BilinmeyenRolHataVerir()
    {
        var sonuc = KomutIsleyici.Coz("/rol korsan");

        Assert.Equal(KomutTuru.Hata, sonuc.Tur);
        Assert.Contains("korsan", sonuc.Mesaj);
        Assert.Contains("ntp-ders", sonuc.Mesaj); // liste de gösterilir
    }

    [Theory]
    [InlineData("/sicaklik 0.7", 0.7)]
    [InlineData("/sicaklik 0,7", 0.7)]
    [InlineData("/sıcaklık 1,25", 1.25)]
    [InlineData("/sicaklik 0", 0.0)]
    [InlineData("/sicaklik 2", 2.0)]
    public void Sicaklik_GecerliDegerKabulEdilir(string girdi, double beklenen)
    {
        var sonuc = KomutIsleyici.Coz(girdi);

        Assert.Equal(KomutTuru.SicaklikDegistir, sonuc.Tur);
        Assert.Equal(beklenen, sonuc.Sayi);
    }

    [Theory]
    [InlineData("/sicaklik 2.1")]
    [InlineData("/sicaklik -0.5")]
    [InlineData("/sicaklik abc")]
    [InlineData("/sicaklik NaN")]
    [InlineData("/sicaklik 1,000.5")]
    public void Sicaklik_GecersizDegerHataVerir(string girdi)
    {
        var sonuc = KomutIsleyici.Coz(girdi);

        Assert.Equal(KomutTuru.Hata, sonuc.Tur);
        Assert.Null(sonuc.Sayi);
        Assert.Contains("0 ile 2", sonuc.Mesaj);
    }

    [Fact]
    public void Sicaklik_ArgumansizGosterir()
    {
        Assert.Equal(KomutTuru.SicaklikGoster, KomutIsleyici.Coz("/sicaklik").Tur);
    }

    [Theory]
    [InlineData("/temzle", "/temizle")]
    [InlineData("/yardm", "/yardim")]
    [InlineData("/modle", "/model")]
    [InlineData("/kayet", "/kaydet")]
    public void BilinmeyenKomut_EnYakinKomutuOnerir(string girdi, string oneri)
    {
        var sonuc = KomutIsleyici.Coz(girdi);

        Assert.Equal(KomutTuru.Hata, sonuc.Tur);
        Assert.Equal(oneri, sonuc.Arguman);
        Assert.Contains(oneri + "?", sonuc.Mesaj);
    }

    [Fact]
    public void BilinmeyenKomut_BenzemiyorsaOneriYapmaz()
    {
        var sonuc = KomutIsleyici.Coz("/qwxzvbnm");

        Assert.Equal(KomutTuru.Hata, sonuc.Tur);
        Assert.Equal("", sonuc.Arguman);
        Assert.Contains("/yardim", sonuc.Mesaj);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/   ")]
    [InlineData("/!!")]
    public void BosKomutAdi_HataVerir(string girdi)
    {
        Assert.Equal(KomutTuru.Hata, KomutIsleyici.Coz(girdi).Tur);
    }

    [Theory]
    [InlineData("kitten", "sitting", 3)]
    [InlineData("", "abc", 3)]
    [InlineData("temizle", "temizle", 0)]
    public void Uzaklik_LevenshteinHesaplar(string a, string b, int beklenen)
    {
        Assert.Equal(beklenen, KomutIsleyici.Uzaklik(a, b));
    }
}
