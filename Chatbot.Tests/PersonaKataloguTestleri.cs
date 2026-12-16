using Chatbot.Services;

namespace Chatbot.Tests;

public class PersonaKataloguTestleri
{
    [Fact]
    public void Hazir_GerekliRolleriIcerirVeIlkiVarsayilandir()
    {
        var idler = PersonaKatalogu.Hazir.Select(p => p.Id).ToList();

        Assert.Equal(PersonaKatalogu.VarsayilanId, idler[0]);
        Assert.Equal("Genel Asistan", PersonaKatalogu.Varsayilan.Ad);
        Assert.Contains("ntp-ders", idler);
        Assert.Contains("kod-inceleyici", idler);
        Assert.Contains("cevirmen", idler);
        Assert.Contains("ozetleyici", idler);
        Assert.Contains("sinav-hazirlik", idler);
        Assert.Equal(idler.Count, idler.Distinct().Count());
    }

    [Fact]
    public void Hazir_TalimatlarDoluVeZararliIcerigiReddeder()
    {
        Assert.All(PersonaKatalogu.Hazir, p =>
        {
            Assert.False(string.IsNullOrWhiteSpace(p.SistemTalimati));
            Assert.False(string.IsNullOrWhiteSpace(p.Aciklama));
            Assert.Contains("reddet", p.SistemTalimati);
        });
    }

    [Fact]
    public void Hazir_CevirmenDisindakilerTurkceYanitIster()
    {
        Assert.All(PersonaKatalogu.Hazir.Where(p => p.Id != "cevirmen"),
            p => Assert.Contains("Türkçe yanıt ver", p.SistemTalimati));
        Assert.DoesNotContain("Türkçe yanıt ver", PersonaKatalogu.Bul("cevirmen").SistemTalimati);
    }

    [Theory]
    [InlineData("ntp-ders", "ntp-ders")]
    [InlineData("kod-inceleyici", "kod-inceleyici")]
    [InlineData("yok-boyle-bir-rol", "genel")]
    [InlineData("", "genel")]
    [InlineData(null, "genel")]
    public void Bul_KimligeGoreBulurYoksaVarsayilan(string? id, string beklenen)
    {
        Assert.Equal(beklenen, PersonaKatalogu.Bul(id).Id);
    }

    [Fact]
    public void Bul_OzelRolAyarlardakiTalimatiKullanir()
    {
        var ozel = PersonaKatalogu.Bul(PersonaKatalogu.OzelId, "  Korsan gibi konuş.  ");

        Assert.Equal(PersonaKatalogu.OzelId, ozel.Id);
        Assert.Equal("Özel", ozel.Ad);
        Assert.Equal("Korsan gibi konuş.", ozel.SistemTalimati);
        Assert.Equal("", PersonaKatalogu.Ozel(null).SistemTalimati);
    }

    [Theory]
    [InlineData("ntp-ders", "ntp-ders")]
    [InlineData("NTP DERS ASİSTANI", "ntp-ders")]
    [InlineData("ntp ders asistani", "ntp-ders")]
    [InlineData("ntp", "ntp-ders")]
    [InlineData("KOD", "kod-inceleyici")]
    [InlineData("Kod İnceleyici", "kod-inceleyici")]
    [InlineData("çevirmen", "cevirmen")]
    [InlineData("ÖZETLEYİCİ", "ozetleyici")]
    [InlineData("sınav", "sinav-hazirlik")]
    [InlineData("SINAV HAZIRLIK", "sinav-hazirlik")]
    [InlineData("özel", "ozel")]
    [InlineData("genel", "genel")]
    public void Ara_BuyukKucukVeTurkceHarfDuyarsiz(string arama, string beklenenId)
    {
        Assert.Equal(beklenenId, PersonaKatalogu.Ara(arama)?.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("korsan")]
    [InlineData("o")] // hem "ozetleyici" hem "ozel": belirsiz
    public void Ara_BulunamazsaVeyaBelirsizseNull(string? arama)
    {
        Assert.Null(PersonaKatalogu.Ara(arama));
    }

    [Fact]
    public void ToString_SimgeVeAdDoner()
    {
        Assert.Equal("💬 Genel Asistan", PersonaKatalogu.Varsayilan.ToString());
    }
}
