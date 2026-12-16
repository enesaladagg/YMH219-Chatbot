using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.Tests;

public class SohbetOturumuTestleri : IDisposable
{
    private readonly GeciciKlasor _gecici = new();
    private readonly SahteSaglayici _saglayici = new();
    private readonly ChatServisi _servis;
    private readonly SohbetDeposu _depo;
    private readonly SohbetOturumu _oturum;

    public SohbetOturumuTestleri()
    {
        _servis = new ChatServisi(_saglayici, "sahte-model", "Talimat");
        _depo = new SohbetDeposu(_gecici.Klasor);
        _oturum = new SohbetOturumu(_servis, _depo);
    }

    public void Dispose() => _gecici.Dispose();

    [Fact]
    public async Task Kaydet_BasligiIlkMesajdanUretirVeDiskeYazar()
    {
        await _servis.GonderAsync("Kalıtım nedir?");

        Assert.True(_oturum.Kaydet());

        var ozet = Assert.Single(_depo.Listele());
        Assert.Equal("Kalıtım nedir?", ozet.Baslik);
        Assert.Equal(2, ozet.MesajSayisi);
    }

    [Fact]
    public void Kaydet_BosSohbetiDiskeYazmaz()
    {
        Assert.True(_oturum.Kaydet());
        Assert.Empty(_depo.Listele());
    }

    [Fact]
    public async Task Ac_GecmisiTalimatiVeBilgileriYukler()
    {
        _oturum.PersonaId = "ntp-ders";
        await _servis.GonderAsync("Merhaba");
        _oturum.Kaydet();
        var id = _oturum.Guncel.Id;

        _oturum.YeniBaslat();
        _servis.SistemTalimati = "Başka talimat";
        Assert.Empty(_servis.Gecmis);

        var acilan = _oturum.Ac(id);

        Assert.NotNull(acilan);
        Assert.Equal(2, _servis.Gecmis.Count);
        Assert.Equal("Talimat", _servis.SistemTalimati);
        Assert.Equal("ntp-ders", _oturum.PersonaId);
        Assert.Equal(id, _oturum.Guncel.Id);
    }

    [Fact]
    public void Ac_OlmayanSohbetteNullDonerVeGecmisiBozmaz()
    {
        Assert.Null(_oturum.Ac(Guid.NewGuid()));
        Assert.Equal(Sohbet.VarsayilanBaslik, _oturum.Guncel.Baslik);
    }

    [Fact]
    public async Task YeniBaslat_RoluKorurKimligiDegistirir()
    {
        _oturum.PersonaId = "cevirmen";
        await _servis.GonderAsync("Merhaba");
        var eskiId = _oturum.Guncel.Id;

        _oturum.YeniBaslat();

        Assert.NotEqual(eskiId, _oturum.Guncel.Id);
        Assert.Equal("cevirmen", _oturum.PersonaId);
        Assert.Empty(_servis.Gecmis);
    }

    [Fact]
    public async Task YenidenAdlandir_ElleVerilenBaslikOtomatikBaslikIleEzilmez()
    {
        await _servis.GonderAsync("İlk soru");
        _oturum.Kaydet();

        Assert.True(_oturum.YenidenAdlandir(_oturum.Guncel.Id, "  Benim başlığım "));
        await _servis.GonderAsync("İkinci soru");
        _oturum.Kaydet();

        Assert.Equal("Benim başlığım", Assert.Single(_depo.Listele()).Baslik);
    }

    [Fact]
    public async Task Sil_AcikSohbetSilininceYeniSohbetBaslar()
    {
        await _servis.GonderAsync("Merhaba");
        _oturum.Kaydet();
        var id = _oturum.Guncel.Id;

        Assert.True(_oturum.Sil(id));

        Assert.Empty(_depo.Listele());
        Assert.Empty(_servis.Gecmis);
        Assert.NotEqual(id, _oturum.Guncel.Id);
    }

    [Fact]
    public async Task Temizle_MesajlariVeKayitliDosyayiSiler()
    {
        await _servis.GonderAsync("Merhaba");
        _oturum.Kaydet();

        _oturum.Temizle();

        Assert.Empty(_servis.Gecmis);
        Assert.Empty(_depo.Listele());
        Assert.Equal(Sohbet.VarsayilanBaslik, _oturum.Guncel.Baslik);
    }

    [Fact]
    public async Task IceAktar_YeniKimlikleKaydederVeAcar()
    {
        await _servis.GonderAsync("Dışa aktarılacak");
        var yol = Path.Combine(_gecici.Yol, "disari.json");
        SohbetAktarici.DisaAktarJson(_oturum.AnlikKopya(), yol);
        _oturum.YeniBaslat();

        var sohbet = _oturum.IceAktar(yol);

        Assert.Equal("Dışa aktarılacak", sohbet.Baslik);
        Assert.Equal(2, _servis.Gecmis.Count);
        Assert.Single(_depo.Listele());
    }

    [Fact]
    public void IceAktar_BozukDosyadaSohbetDosyasiHatasiVerir()
    {
        var yol = Path.Combine(_gecici.Yol, "bozuk.json");
        File.WriteAllText(yol, "{ bu json değil");

        Assert.Throws<SohbetDosyasiHatasi>(() => _oturum.IceAktar(yol));
    }
}
