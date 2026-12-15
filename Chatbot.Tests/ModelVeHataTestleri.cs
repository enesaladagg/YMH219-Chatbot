using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.Tests;

public class ModelVeHataTestleri
{
    public static TheoryData<HataTuru> TumHataTurleri()
    {
        var veri = new TheoryData<HataTuru>();
        foreach (var tur in Enum.GetValues<HataTuru>())
            veri.Add(tur);
        return veri;
    }

    [Theory]
    [MemberData(nameof(TumHataTurleri))]
    public void Ipucu_HerHataTuruIcinDolu(HataTuru tur)
    {
        var hata = new SohbetHatasi(tur, "deneme");
        Assert.False(string.IsNullOrWhiteSpace(hata.Ipucu));
        Assert.Equal(tur, hata.Tur);
        Assert.Equal("deneme", hata.Message);
    }

    [Theory]
    [InlineData(MesajRolu.Sistem, "system")]
    [InlineData(MesajRolu.Kullanici, "user")]
    [InlineData(MesajRolu.Asistan, "assistant")]
    public void ApiAdi_GidisDonusTutarli(MesajRolu rol, string beklenenAd)
    {
        Assert.Equal(beklenenAd, rol.ApiAdi());
        Assert.Equal(rol, MesajRoluUzantilari.ApiAdindanCoz(rol.ApiAdi()));
    }

    [Fact]
    public void ApiAdi_TumRollerIcinTanimli()
    {
        foreach (var rol in Enum.GetValues<MesajRolu>())
            Assert.Equal(rol, MesajRoluUzantilari.ApiAdindanCoz(rol.ApiAdi()));
    }

    [Theory]
    [InlineData("tool")]
    [InlineData("User")]
    [InlineData("")]
    public void ApiAdindanCoz_BilinmeyenRolHataFirlatir(string ad)
    {
        Assert.Throws<ArgumentException>(() => MesajRoluUzantilari.ApiAdindanCoz(ad));
    }

    [Fact]
    public void ApiAdi_GecersizEnumHataFirlatir()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ((MesajRolu)99).ApiAdi());
    }
}
