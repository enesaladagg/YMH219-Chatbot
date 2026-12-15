using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.Tests;

public class ChatServisiTestleri
{
    [Fact]
    public async Task Gonder_KullaniciVeAsistanMesajiniGecmiseEkler()
    {
        var saglayici = new SahteSaglayici().YanitEkle("Merhaba, nasıl yardımcı olabilirim?");
        var servis = new ChatServisi(saglayici, "llama3");

        var yanit = await servis.GonderAsync("  Selam  ");

        Assert.Equal(2, servis.Gecmis.Count);
        Assert.Equal(MesajRolu.Kullanici, servis.Gecmis[0].Rol);
        Assert.Equal("Selam", servis.Gecmis[0].Icerik);
        Assert.Equal(MesajRolu.Asistan, servis.Gecmis[1].Rol);
        Assert.Equal("Merhaba, nasıl yardımcı olabilirim?", yanit.Icerik);
        Assert.Same(yanit, servis.Gecmis[1]);
        Assert.False(servis.Mesgul);
    }

    [Fact]
    public async Task SistemTalimati_IstekteIlkMesajdirVeGecmisteTutulmaz()
    {
        var saglayici = new SahteSaglayici();
        var servis = new ChatServisi(saglayici, "llama3", "  Sen yardımsever bir asistansın.  ");

        await servis.GonderAsync("Selam");

        var istek = Assert.Single(saglayici.AlinanIstekler);
        Assert.Equal(MesajRolu.Sistem, istek.Mesajlar[0].Rol);
        Assert.Equal("Sen yardımsever bir asistansın.", istek.Mesajlar[0].Icerik);
        Assert.Equal(MesajRolu.Kullanici, istek.Mesajlar[1].Rol);
        Assert.DoesNotContain(servis.Gecmis, m => m.Rol == MesajRolu.Sistem);
    }

    [Fact]
    public async Task BosSistemTalimati_IstegeEklenmez()
    {
        var saglayici = new SahteSaglayici();
        var servis = new ChatServisi(saglayici, "llama3", "   ");

        await servis.GonderAsync("Selam");

        Assert.All(saglayici.AlinanIstekler[0].Mesajlar, m => Assert.NotEqual(MesajRolu.Sistem, m.Rol));
    }

    [Fact]
    public async Task OncekiTurlar_SonrakiIstekteGonderilir()
    {
        var saglayici = new SahteSaglayici().YanitEkle("Adın Ali.").YanitEkle("Ali, 20 yaşındasın.");
        var servis = new ChatServisi(saglayici, "llama3", "Sistem");

        await servis.GonderAsync("Benim adım Ali.");
        await servis.GonderAsync("Adım neydi?");

        var ikinci = saglayici.AlinanIstekler[1].Mesajlar;
        Assert.Equal(
            new[] { "Sistem", "Benim adım Ali.", "Adın Ali.", "Adım neydi?" },
            ikinci.Select(m => m.Icerik));
        Assert.Equal(
            new[] { MesajRolu.Sistem, MesajRolu.Kullanici, MesajRolu.Asistan, MesajRolu.Kullanici },
            ikinci.Select(m => m.Rol));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\n\t")]
    public async Task BosMesaj_ArgumentExceptionFirlatir(string metin)
    {
        var saglayici = new SahteSaglayici();
        var servis = new ChatServisi(saglayici, "llama3");

        await Assert.ThrowsAsync<ArgumentException>(() => servis.GonderAsync(metin));
        Assert.Empty(servis.Gecmis);
        Assert.Empty(saglayici.AlinanIstekler);
    }

    [Fact]
    public async Task ModelSecilmemisse_ModelBulunamadiHatasi()
    {
        var servis = new ChatServisi(new SahteSaglayici(), "");
        var hata = await Assert.ThrowsAsync<SohbetHatasi>(() => servis.GonderAsync("Selam"));
        Assert.Equal(HataTuru.ModelBulunamadi, hata.Tur);
        Assert.Empty(servis.Gecmis);
    }

    [Fact]
    public async Task BasarisizIstek_KullaniciMesajiniGeriAlirVeHatayiYenidenFirlatir()
    {
        var saglayici = new SahteSaglayici()
            .YanitEkle("İlk yanıt")
            .HataEkle(new SohbetHatasi(HataTuru.BaglantiYok, "Bağlanılamadı"));
        var servis = new ChatServisi(saglayici, "llama3");
        await servis.GonderAsync("İlk soru");

        var hata = await Assert.ThrowsAsync<SohbetHatasi>(() => servis.GonderAsync("İkinci soru"));

        Assert.Equal(HataTuru.BaglantiYok, hata.Tur);
        Assert.Equal(2, servis.Gecmis.Count);
        Assert.DoesNotContain(servis.Gecmis, m => m.Icerik == "İkinci soru");
        Assert.False(servis.Mesgul);
    }

    [Fact]
    public async Task Mesgulken_IkinciGonderimEngellenir()
    {
        var saglayici = new SahteSaglayici { Gecikme = TimeSpan.FromMilliseconds(300) };
        var servis = new ChatServisi(saglayici, "llama3");

        var ilk = servis.GonderAsync("Birinci");
        Assert.True(servis.Mesgul);

        await Assert.ThrowsAsync<InvalidOperationException>(() => servis.GonderAsync("İkinci"));
        Assert.Throws<InvalidOperationException>(() => servis.Temizle());

        await ilk;
        Assert.False(servis.Mesgul);
        Assert.Single(saglayici.AlinanIstekler);
        Assert.Equal(new[] { "Birinci", "Varsayılan yanıt" }, servis.Gecmis.Select(m => m.Icerik));
    }

    [Fact]
    public async Task Temizle_GecmisiSiler()
    {
        var servis = new ChatServisi(new SahteSaglayici(), "llama3", "Sistem");
        await servis.GonderAsync("Selam");

        servis.Temizle();

        Assert.Empty(servis.Gecmis);
        Assert.Equal(0, servis.SonKirpilanMesajSayisi);
        Assert.Equal("Sistem", servis.SistemTalimati);
        Assert.Equal("llama3", servis.Model);
    }

    [Fact]
    public async Task BaglamSiniri_SonKirpilanMesajSayisiniAyarlar()
    {
        var saglayici = new SahteSaglayici();
        var servis = new ChatServisi(saglayici, "llama3") { BaglamMesajSiniri = 2 };

        await servis.GonderAsync("1");  // gönderilen: [K]
        await servis.GonderAsync("2");  // geçmiş K A K → [A K] seçilir, baştaki A atılır → [K]
        Assert.Equal(2, servis.SonKirpilanMesajSayisi);
        Assert.Equal(new[] { "2" }, saglayici.AlinanIstekler[1].Mesajlar.Select(m => m.Icerik));

        await servis.GonderAsync("3");
        Assert.Equal(4, servis.SonKirpilanMesajSayisi);
    }

    [Fact]
    public void BaglamMesajSiniri_IkidenKucukseHataFirlatir()
    {
        var servis = new ChatServisi(new SahteSaglayici(), "llama3");
        Assert.Throws<ArgumentOutOfRangeException>(() => servis.BaglamMesajSiniri = 1);
    }

    [Fact]
    public async Task GecmisDegisti_GonderVeTemizledeTetiklenir()
    {
        var servis = new ChatServisi(new SahteSaglayici(), "llama3");
        var sayac = 0;
        servis.GecmisDegisti += (_, _) => sayac++;

        await servis.GonderAsync("Selam");
        Assert.True(sayac >= 1);

        var onceki = sayac;
        servis.Temizle();
        Assert.Equal(onceki + 1, sayac);
    }

    [Fact]
    public async Task GecmisDegisti_HatadaDaTetiklenir()
    {
        var saglayici = new SahteSaglayici().HataEkle(new SohbetHatasi(HataTuru.SunucuHatasi, "x"));
        var servis = new ChatServisi(saglayici, "llama3");
        var sayac = 0;
        servis.GecmisDegisti += (_, _) => sayac++;

        await Assert.ThrowsAsync<SohbetHatasi>(() => servis.GonderAsync("Selam"));
        Assert.True(sayac >= 2); // ekleme + geri alma
    }

    [Fact]
    public async Task SicaklikVeModel_IstegeAktarilir()
    {
        var saglayici = new SahteSaglayici();
        var servis = new ChatServisi(saglayici, "llama3") { Sicaklik = 0.2 };

        await servis.GonderAsync("Selam");
        servis.Model = "mistral";
        servis.Sicaklik = 1.1;
        await servis.GonderAsync("Tekrar");

        Assert.Equal("llama3", saglayici.AlinanIstekler[0].Model);
        Assert.Equal(0.2, saglayici.AlinanIstekler[0].Sicaklik);
        Assert.Equal("mistral", saglayici.AlinanIstekler[1].Model);
        Assert.Equal(1.1, saglayici.AlinanIstekler[1].Sicaklik);
    }

    [Fact]
    public void NullSaglayici_HataFirlatir()
    {
        Assert.Throws<ArgumentNullException>(() => new ChatServisi(null!, "llama3"));
    }
}
