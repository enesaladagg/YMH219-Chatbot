using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.Tests;

public class SohbetDeposuTestleri : IDisposable
{
    private readonly GeciciKlasor _gecici = new();
    private readonly SohbetDeposu _depo;

    public SohbetDeposuTestleri()
    {
        _depo = new SohbetDeposu(_gecici.Klasor);
    }

    public void Dispose() => _gecici.Dispose();

    internal static Sohbet OrnekSohbet(string baslik = "Kalıtım nedir?") => new()
    {
        Baslik = baslik,
        Model = "qwen2.5:3b",
        PersonaId = "ntp-ders",
        SistemTalimati = "Sen bir ders asistanısın.",
        Mesajlar =
        {
            new Mesaj(MesajRolu.Kullanici, "Kalıtım nedir? İğne, şeker, ölçü, çay, ğ ı", new DateTime(2026, 12, 17, 10, 0, 0)),
            new Mesaj(MesajRolu.Asistan, "Kalıtım, bir sınıfın başka bir sınıftan türemesidir.", new DateTime(2026, 12, 17, 10, 0, 5), Kesildi: true)
        },
        OlusturmaZamani = new DateTime(2026, 12, 17, 10, 0, 0),
        GuncellemeZamani = new DateTime(2026, 12, 17, 10, 0, 5)
    };

    [Fact]
    public void KaydetVeYukle_TurkceKarakterleriVeKesildiBilgisiniKorur()
    {
        var sohbet = OrnekSohbet();

        Assert.True(_depo.Kaydet(sohbet, zamaniGuncelle: false));
        var okunan = _depo.Yukle(sohbet.Id);

        Assert.NotNull(okunan);
        Assert.Equal(sohbet.Id, okunan.Id);
        Assert.Equal("Kalıtım nedir?", okunan.Baslik);
        Assert.Equal("qwen2.5:3b", okunan.Model);
        Assert.Equal("ntp-ders", okunan.PersonaId);
        Assert.Equal("Sen bir ders asistanısın.", okunan.SistemTalimati);
        Assert.Equal(sohbet.Mesajlar, okunan.Mesajlar); // record: değer eşitliği
        Assert.True(okunan.Mesajlar[1].Kesildi);
        Assert.Equal(sohbet.GuncellemeZamani, okunan.GuncellemeZamani);
    }

    [Fact]
    public void Dosya_RolleriMetinVeTurkceKarakterleriOkunurYazar()
    {
        var sohbet = OrnekSohbet();
        _depo.Kaydet(sohbet);

        var metin = File.ReadAllText(Path.Combine(_depo.Klasor, sohbet.Id + ".json"));

        Assert.Contains("\"Kullanici\"", metin);
        Assert.Contains("\"Asistan\"", metin);
        Assert.Contains("İğne, şeker, ölçü, çay, ğ ı", metin);
    }

    [Fact]
    public void Kaydet_ZamaniGuncellerVeGeciciDosyaBirakmaz()
    {
        var sohbet = OrnekSohbet();
        var once = DateTime.Now;

        _depo.Kaydet(sohbet);
        _depo.Kaydet(sohbet);

        Assert.True(sohbet.GuncellemeZamani >= once);
        Assert.Equal(new[] { sohbet.Id + ".json" }, _gecici.TumDosyalar());
    }

    [Fact]
    public void Listele_EnYeniEnBasta()
    {
        var eski = OrnekSohbet("Eski");
        eski.GuncellemeZamani = new DateTime(2026, 1, 1);
        var yeni = OrnekSohbet("Yeni");
        yeni.GuncellemeZamani = new DateTime(2026, 12, 1);
        var orta = OrnekSohbet("Orta");
        orta.GuncellemeZamani = new DateTime(2026, 6, 1);
        orta.Mesajlar.Add(Mesaj.Kullanici("Bir soru daha"));

        foreach (var s in new[] { eski, yeni, orta }) _depo.Kaydet(s, zamaniGuncelle: false);
        var liste = _depo.Listele();

        Assert.Equal(new[] { "Yeni", "Orta", "Eski" }, liste.Select(o => o.Baslik));
        Assert.Equal(3, liste[1].MesajSayisi);
        Assert.Equal(yeni.Id, liste[0].Id);
    }

    [Fact]
    public void Listele_KlasorYoksaBosDoner()
    {
        Assert.Empty(_depo.Listele());
    }

    [Fact]
    public void Listele_BozukDosyayiAtlarVeBozukOlarakAyirir()
    {
        var saglam = OrnekSohbet();
        _depo.Kaydet(saglam);
        var bozukYol = Path.Combine(_depo.Klasor, Guid.NewGuid() + ".json");
        File.WriteAllText(bozukYol, "{ \"mesajlar\": [ yarım");
        File.WriteAllText(Path.Combine(_depo.Klasor, "notlar.json"), "{}"); // adı Guid değil: yok sayılır

        var liste = _depo.Listele();

        Assert.Equal(saglam.Id, Assert.Single(liste).Id);
        Assert.False(File.Exists(bozukYol));
        Assert.True(File.Exists(bozukYol + ".bozuk"));
    }

    [Fact]
    public void Yukle_GecersizRolluDosyaNullDoner()
    {
        var id = Guid.NewGuid();
        Directory.CreateDirectory(_depo.Klasor);
        var yol = Path.Combine(_depo.Klasor, id + ".json");
        File.WriteAllText(yol, """{ "baslik": "x", "mesajlar": [ { "rol": "Sistem", "icerik": "gizli", "zaman": "2026-12-17T10:00:00" } ] }""");

        Assert.Null(_depo.Yukle(id));
        Assert.True(File.Exists(yol + ".bozuk"));
    }

    [Fact]
    public void Yukle_DosyaYoksaNullDoner()
    {
        Assert.Null(_depo.Yukle(Guid.NewGuid()));
    }

    [Fact]
    public void Sil_DosyayiSiler()
    {
        var sohbet = OrnekSohbet();
        _depo.Kaydet(sohbet);

        Assert.True(_depo.Sil(sohbet.Id));
        Assert.False(_depo.Sil(sohbet.Id));
        Assert.Null(_depo.Yukle(sohbet.Id));
        Assert.Empty(_depo.Listele());
    }

    [Theory]
    [InlineData("Merhaba", "Merhaba")]
    [InlineData("  Çok\nsatırlı\r\n   mesaj  ", "Çok satırlı mesaj")]
    [InlineData("", "Yeni sohbet")]
    [InlineData("   \n ", "Yeni sohbet")]
    [InlineData(null, "Yeni sohbet")]
    [InlineData("Nesne tabanlı programlamada kalıtım ve çok biçimlilik farkı nedir?",
        "Nesne tabanlı programlamada kalıtım ve ç…")]
    public void OtomatikBaslik_KisaTekSatirBaslikUretir(string? ilkMesaj, string beklenen)
    {
        Assert.Equal(beklenen, SohbetDeposu.OtomatikBaslik(ilkMesaj));
    }

    [Fact]
    public void OtomatikBaslik_EmojiyiOrtasindanBolmez()
    {
        var mesaj = new string('a', 39) + "😀 devamı";
        var baslik = SohbetDeposu.OtomatikBaslik(mesaj);

        Assert.Equal(new string('a', 39) + "…", baslik);
    }

    [Fact]
    public void OtomatikBaslik_TamKirkKarakterKesilmez()
    {
        var mesaj = new string('ş', 40);
        Assert.Equal(mesaj, SohbetDeposu.OtomatikBaslik(mesaj));
    }
}
