using System.Reflection;
using Chatbot.Models;
using Chatbot.Services;
using Chatbot.UI.Controls;

namespace Chatbot.Tests;

/// <summary>
/// Kod kartları, kod paneli ve karşılama ekranındaki öneri çipleri (pencere açmadan, yalnızca kontrol nesneleri).
/// </summary>
public class KodPaneliTestleri
{
    private const string UzunKod = "def tekrarlari_kaldir(liste):\n    sonuc = []\n    for x in liste:\n        if x not in sonuc:\n            sonuc.append(x)\n    return sonuc";
    private static readonly string UzunYanit = $"Şöyle yazılabilir:\n```python\n{UzunKod}\n```\nKısa örnek:\n```python\nprint(1)\n```\nBitti.";

    private static void Tikla(Control kontrol) =>
        typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(kontrol, new object[] { EventArgs.Empty });

    // ---------------------------------------------------------------- Balondaki kartlar

    [Fact]
    public void KartlarAcik_UzunKodKartKisaKodKutuOlur()
    {
        using var balon = new MesajBalonu(BalonTuru.Asistan, UzunYanit, Mesaj.Asistan(UzunYanit), kodKartlari: true);

        Assert.Collection(balon.Parcalar,
            p => Assert.IsType<SecilebilirMetin>(p),
            p =>
            {
                var kart = Assert.IsType<KodKarti>(p);
                Assert.Equal("tekrarlari_kaldir()", kart.Baslik);
                Assert.Equal("Python · 6 satır", kart.Bilgi);
                Assert.Equal(0, kart.Sira);
                Assert.False(kart.Yaziliyor);
            },
            p => Assert.IsType<SecilebilirMetin>(p),
            p => Assert.Equal("print(1)", Assert.IsType<KodKutusu>(p).Kod),
            p => Assert.IsType<SecilebilirMetin>(p));
        Assert.Equal(UzunKod, Assert.Single(balon.KodBloklari).Kod);
        // Balondaki "Kopyala" yine yanıtın tamamını kopyalar; metin değişmez.
        Assert.Equal(UzunYanit, balon.Metin);
    }

    [Fact]
    public void KartlarKapali_EskisiGibiHerKodKutuOlur_AcilincaKartaDoner()
    {
        using var balon = new MesajBalonu(BalonTuru.Asistan, UzunYanit, Mesaj.Asistan(UzunYanit));
        Assert.Empty(balon.Kartlar);
        Assert.Equal(2, balon.Parcalar.OfType<KodKutusu>().Count());

        balon.KodKartlari = true;
        Assert.Single(balon.Kartlar);
        Assert.Single(balon.Parcalar.OfType<KodKutusu>());

        balon.KodKartlari = false;
        Assert.Empty(balon.Kartlar);
        Assert.Empty(balon.Controls.OfType<KodKarti>());
    }

    [Fact]
    public void KullaniciBalonundaKartOlmaz()
    {
        using var balon = new MesajBalonu(BalonTuru.Kullanici, UzunYanit, Mesaj.Kullanici(UzunYanit), kodKartlari: true);

        Assert.False(balon.KodKartlari);
        Assert.Empty(balon.Kartlar);
    }

    [Fact]
    public void Akis_KodEsigiAsincaKartaDonerVeYaziliyorGosterir()
    {
        // Canlı balonun Mesaj'ı yoktur; kapanmamış kod "yazılıyor" sayılır.
        using var balon = new MesajBalonu(BalonTuru.Asistan, "Kod:\n```cs\nint a;", kodKartlari: true);
        Assert.IsType<KodKutusu>(balon.Parcalar[1]);

        balon.MetniGuncelle("Kod:\n```cs\nint a;\nint b;\nint c;\nint d;\nint e;");
        var kart = Assert.IsType<KodKarti>(balon.Parcalar[1]);
        Assert.True(kart.Yaziliyor);
        Assert.Equal("C# · 5 satır", kart.Bilgi);

        // Kod büyümeye devam ederken aynı kart güncellenir.
        balon.MetniGuncelle("Kod:\n```cs\nint a;\nint b;\nint c;\nint d;\nint e;\nint f;\n```\nTamam.");
        Assert.Same(kart, balon.Parcalar[1]);
        Assert.False(kart.Yaziliyor);
        Assert.Equal("C# · 6 satır", kart.Bilgi);
    }

    [Fact]
    public void KartaTiklaninca_SirasiylaOlayGelir_SeciliKartVurgulanir()
    {
        var yanit = $"A\n```python\n{UzunKod}\n```\nB\n```js\n{UzunKod}\n```";
        using var balon = new MesajBalonu(BalonTuru.Asistan, yanit, Mesaj.Asistan(yanit), kodKartlari: true);
        var gelen = new List<int>();
        balon.KodAcIstendi += (_, sira) => gelen.Add(sira);

        Tikla(balon.Kartlar[1]);
        Tikla(balon.Kartlar[0]);
        Assert.Equal(new[] { 1, 0 }, gelen);

        balon.SeciliKodSirasi = 1;
        Assert.False(balon.Kartlar[0].Secili);
        Assert.True(balon.Kartlar[1].Secili);
        balon.SeciliKodSirasi = null;
        Assert.All(balon.Kartlar, k => Assert.False(k.Secili));
    }

    // ---------------------------------------------------------------- Kod paneli

    [Fact]
    public void Panel_KoduBaslikVeBilgiyleGosterir_CokluBloktaSiraSinirlanir()
    {
        using var panel = new KodPaneli();
        var bloklar = new[] { new KodParcasi(UzunKod, "python"), new KodParcasi("public class Ogrenci\n{\n}", "csharp") };

        panel.Goster(bloklar, 5, yaziliyor: false);
        Assert.Equal(1, panel.Sira);
        Assert.Equal("Ogrenci sınıfı", panel.Baslik);
        Assert.Equal("C# · 3 satır", panel.Bilgi);
        Assert.Equal("public class Ogrenci\r\n{\r\n}", panel.Govde.GosterilenMetin);

        panel.Goster(bloklar, 0, yaziliyor: false);
        Assert.Equal("tekrarlari_kaldir()", panel.Baslik);
        Assert.Equal(6, panel.Govde.SatirSayisi);
    }

    [Fact]
    public void Panel_AkistaKodBuyudukceYalnizcaEklenenKisimYazilir()
    {
        using var panel = new KodPaneli();
        panel.Goster(new[] { new KodParcasi("a\nb", "py", Kapali: false) }, 0, yaziliyor: true);
        Assert.EndsWith("yazılıyor…", panel.Bilgi);

        panel.Goster(new[] { new KodParcasi("a\nb\n\tc", "py", Kapali: false) }, 0, yaziliyor: true);
        Assert.Equal("a\r\nb\r\n    c", panel.Govde.GosterilenMetin);
        Assert.Equal(panel.Govde.GosterilenMetin, panel.Govde.Metin.Text);

        // Başka bir kod gelince kutu baştan doldurulur.
        panel.Goster(new[] { new KodParcasi("x", "py") }, 0, yaziliyor: false);
        Assert.Equal("x", panel.Govde.Metin.Text);
        Assert.DoesNotContain("yazılıyor", panel.Bilgi);
    }

    [Fact]
    public void Panel_AcikAyarlaAnimasyonsuzGenisligiUygular()
    {
        using var panel = new KodPaneli { TamGenislik = 500 };
        Assert.False(panel.Acik);
        Assert.False(panel.Visible);

        panel.AcikAyarla(true, animasyonlu: false);
        Assert.True(panel.Acik);
        Assert.Equal(500, panel.Width);

        panel.TamGenislik = 420;
        Assert.Equal(420, panel.Width);

        panel.AcikAyarla(false, animasyonlu: false);
        Assert.False(panel.Acik);
        Assert.Equal(0, panel.Width);
    }

    // ---------------------------------------------------------------- Sohbet paneli

    [Fact]
    public void SohbetPaneli_DortFarkliOneriCipiGosterir_TiklayincaOneriGelir()
    {
        using var sohbet = new SohbetPaneli();
        var oneriler = sohbet.Cipler.Select(c => Assert.IsType<Oneri>(c.Tag)).ToList();

        Assert.Equal(4, oneriler.Count);
        Assert.Equal(4, oneriler.Distinct().Count());
        Assert.All(sohbet.Cipler, c => Assert.False(string.IsNullOrEmpty(c.Simge)));
        Assert.Equal(oneriler.Select(o => o.Baslik), sohbet.Cipler.Select(c => c.Text));

        Oneri? secilen = null;
        sohbet.OneriSecildi += (_, o) => secilen = o;
        Tikla(sohbet.Cipler[2]);
        Assert.Same(oneriler[2], secilen);
    }

    [Fact]
    public void SohbetPaneli_BosEkranYenidenGosterilinceCiplerYenidenSecilir()
    {
        using var sohbet = new SohbetPaneli { Rastgele = new Random(1) };
        var gorulen = new HashSet<string>();
        for (var i = 0; i < 10; i++)
        {
            foreach (var cip in sohbet.Cipler) gorulen.Add(cip.Text);
            sohbet.BilgiEkle("bilgi"); // sohbet artık boş değil
            sohbet.Temizle();           // boş ekran yeniden: yeni öneriler
        }
        Assert.True(gorulen.Count > 4, "Boş ekran her gösterildiğinde öneriler değişmeli.");
    }

    [Fact]
    public void SohbetPaneli_UzunKoduKartlaTumBalonlaraUygulanir_KartTiklamasiIletilir()
    {
        using var sohbet = new SohbetPaneli();
        var gecmis = new[] { Mesaj.Kullanici("kod yaz"), Mesaj.Asistan(UzunYanit) };
        sohbet.GecmisiEsitle(gecmis, animasyonlu: false);
        var balon = sohbet.Ogeler.OfType<MesajBalonu>().Last();
        Assert.Empty(balon.Kartlar);

        sohbet.UzunKoduKartla = true;
        Assert.Single(balon.Kartlar);

        KodAcmaIstegi? istek = null;
        sohbet.KodAcIstendi += (_, i) => istek = i;
        Tikla(balon.Kartlar[0]);
        Assert.NotNull(istek);
        Assert.Same(balon, istek!.Balon);
        Assert.Equal(0, istek.Sira);
    }

    [Fact]
    public void SohbetPaneli_CanliBalonKaliciOlunca_OlayYeniBalonuVerir()
    {
        using var sohbet = new SohbetPaneli { UzunKoduKartla = true };
        var kullanici = Mesaj.Kullanici("kod yaz");
        sohbet.GecmisiEsitle(new[] { kullanici });
        sohbet.CanliGuncelle(UzunYanit);
        Assert.Single(sohbet.CanliBalon!.Kartlar);

        MesajBalonu? yeni = null;
        sohbet.CanliBalonKalicilasti += (_, b) => yeni = b;
        var cevap = Mesaj.Asistan(UzunYanit);
        sohbet.GecmisiEsitle(new[] { kullanici, cevap });

        Assert.Null(sohbet.CanliBalon);
        Assert.NotNull(yeni);
        Assert.Same(cevap, yeni!.Mesaj);
        Assert.Single(yeni.Kartlar);
    }
}
