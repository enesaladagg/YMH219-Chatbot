using System.Windows.Forms;
using Chatbot.Models;
using Chatbot.UI.Controls;

namespace Chatbot.Tests;

/// <summary>
/// Mesaj balonunun altındaki eylem satırı: kısa ölçüm ve kısaltılmayan ayrıntı metni (arayüzden bağımsız), hangi
/// balonda hangi butonların olduğu ve butonların yer kaymadan belirip kaybolması. Pencere açılmaz.
/// </summary>
public class BalonEylemleriTestleri
{
    private static readonly YanitIstatistigi TamOlcum = new()
    {
        Model = "qwen2.5:3b",
        TokenSayisi = 17,
        IstemTokenSayisi = 120,
        UretimSuresi = TimeSpan.FromSeconds(0.18),
        ToplamSure = TimeSpan.FromSeconds(5.6),
        YuklemeSuresi = TimeSpan.FromSeconds(5.2)
    };

    // ---------------------------------------------------------------- Metinler

    [Fact]
    public void KisaOzet_HizVarsaHizYoksaSure()
    {
        Assert.Equal("94 token/sn", TamOlcum.KisaOzet());
        Assert.Equal("3,7 sn", new YanitIstatistigi { ToplamSure = TimeSpan.FromSeconds(3.7) }.KisaOzet());
        Assert.Equal("7,5 token/sn", new YanitIstatistigi { TokenSayisi = 15, ToplamSure = TimeSpan.FromSeconds(2) }.KisaOzet());
    }

    [Fact]
    public void Ayrinti_HerOlcumAyriSatirdaVeKisaltilmadan()
    {
        var satirlar = TamOlcum.Ayrinti().Split('\n');

        Assert.Equal(new[]
        {
            "Model: qwen2.5:3b",
            "Üretilen: 17 token (istem: 120 token)",
            "Hız: 94 token/sn",
            "Toplam süre: 5,6 sn",
            "Model yüklemesi: 5,2 sn"
        }, satirlar);
        Assert.DoesNotContain("…", TamOlcum.Ayrinti());
    }

    [Fact]
    public void Ayrinti_BilinmeyenDegerlerinSatiriYazilmaz()
    {
        var olcum = new YanitIstatistigi { ToplamSure = TimeSpan.FromMilliseconds(850) };
        Assert.Equal("Toplam süre: 850 ms", olcum.Ayrinti());
    }

    [Fact]
    public void AltYazi_SaatVeKisaOlcum()
    {
        var zaman = new DateTime(2026, 12, 18, 2, 17, 0);
        Assert.Equal("02:17 · 94 token/sn", MesajBalonu.AltYaziOlustur(zaman, TamOlcum));
        Assert.Equal("02:17", MesajBalonu.AltYaziOlustur(zaman, null));
    }

    // ---------------------------------------------------------------- Butonlar

    private static string Ipucu(Control kontrol) => Chatbot.UI.Controls.Ipucu.Metin(kontrol);

    /// <summary>Butonun Click olayını pencere açmadan tetikler (PerformClick görünmeyen butonda çalışmaz).</summary>
    private static void Tikla(Button buton) =>
        typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(buton, new object[] { EventArgs.Empty });

    [Fact]
    public void AsistanBalonu_KopyalaAyrintiVeSonYanittaYenidenUret()
    {
        using var balon = new MesajBalonu(BalonTuru.Asistan, "Selam", Mesaj.Asistan("Selam") with { Istatistik = TamOlcum });
        balon.Boyutla(600);

        Assert.Equal(2, balon.Eylemler.Count); // kopyala + ayrıntı (son yanıt değil)
        Assert.IsType<KopyalaButonu>(balon.Eylemler[0]);
        Assert.Equal(TamOlcum.Ayrinti(), Ipucu(balon.Eylemler[1]));

        balon.SonYanit = true;
        Assert.Equal(3, balon.Eylemler.Count);
        Assert.Contains("Yeniden üret", Ipucu(balon.Eylemler[2]));
        Assert.All(balon.Eylemler, b => Assert.True(b.Visible && b.Opaklik == 1));
    }

    [Fact]
    public void KullaniciBalonu_KopyalaVeDuzenle_DuzenleMetniVerir()
    {
        using var balon = new MesajBalonu(BalonTuru.Kullanici, "Merhaba", Mesaj.Kullanici("Merhaba"));
        string? duzenlenen = null;
        balon.DuzenleIstendi += (_, metin) => duzenlenen = metin;

        Assert.Equal(2, balon.Eylemler.Count);
        Tikla(balon.Eylemler[1]);
        Assert.Equal("Merhaba", duzenlenen);
    }

    [Fact]
    public void HataBalonu_TekrarDeneHepGorunurVeTekSeferlik()
    {
        using var balon = new MesajBalonu(BalonTuru.Hata, "Ollama'ya ulaşılamadı.", baslik: "Bir sorun oluştu", tekrarDenenebilir: true);
        var sayac = 0;
        balon.TekrarDeneIstendi += (_, _) => sayac++;

        var tekrar = Assert.Single(balon.Eylemler);
        Assert.True(tekrar.Visible);
        Tikla(tekrar);
        Tikla(tekrar); // ikinci tıklama yok sayılır (buton pasifleşti)
        Assert.Equal(1, sayac);
        Assert.False(tekrar.Enabled);

        using var tekrarsiz = new MesajBalonu(BalonTuru.Hata, "Hata", baslik: "Bir sorun oluştu");
        Assert.Empty(tekrarsiz.Eylemler);
    }

    [Fact]
    public void EylemSatiri_YuksekligiSabit_ButonlarBelirinceBoyDegismez()
    {
        using var balon = new MesajBalonu(BalonTuru.Asistan, "Selam", Mesaj.Asistan("Selam") with { Istatistik = TamOlcum });
        balon.Boyutla(600);
        var gizliyken = balon.Size;
        Assert.All(balon.Eylemler, b => Assert.False(b.Visible));

        balon.SonYanit = true; // eylemler görünür olur (animasyonsuz ortamda hemen)
        balon.Boyutla(601);
        balon.Boyutla(600);
        Assert.Equal(gizliyken.Height, balon.Height);
        // Butonlar ve alt yazı aynı satırda, balonun hemen altında.
        var ust = balon.Eylemler.Select(b => b.Top).Distinct();
        Assert.Single(ust);
    }

    [Fact]
    public void CanliBalonda_EylemSatiriYok()
    {
        using var canli = new MesajBalonu(BalonTuru.Asistan, "Yazıyor", mesaj: null);
        Assert.Empty(canli.Eylemler);
        Assert.Null(canli.AltYazi);
    }

    [Fact]
    public void Opaklik_SinirlarIcindeTutulur()
    {
        using var buton = new AnimasyonluButon(ButonTuru.KucukSimge, simge: "x");
        buton.Opaklik = 2;
        Assert.Equal(1, buton.Opaklik);
        buton.Opaklik = -1;
        Assert.Equal(0, buton.Opaklik);
        Assert.Equal(buton.Width, buton.Height); // kare
    }
}

/// <summary>Ayarlar penceresindeki yeni girdi kontrolleri: sayı kutusu ve yuvarlak çerçeveli metin kutusu.</summary>
public class GirdiKontrolleriTestleri
{
    [Fact]
    public void SayiKutusu_TuslarlaDegisirSinirlardaKalir()
    {
        using var kutu = new SayiKutusu { Minimum = 2, Maximum = 50 };
        var olay = 0;
        kutu.DegerDegisti += (_, _) => olay++;
        kutu.Value = 20;

        kutu.TusIsle(Keys.Up);
        Assert.Equal(21, kutu.Value);
        kutu.TusIsle(Keys.PageDown);
        Assert.Equal(16, kutu.Value);
        kutu.TusIsle(Keys.End);
        Assert.Equal(50, kutu.Value);
        kutu.TusIsle(Keys.Up); // üst sınırda kalır, olay gelmez
        Assert.Equal(50, kutu.Value);
        kutu.Value = -5;
        Assert.Equal(2, kutu.Value);
        Assert.Equal(5, olay);
        Assert.False(kutu.TusIsle(Keys.A));
    }

    [Fact]
    public void KutuCercevesi_KutuyuKenarliksizYerlestirirTekSatirdaYuksekligiAyarlar()
    {
        using var kutu = new TextBox();
        using var cerceve = new KutuCercevesi(kutu);

        Assert.Equal(BorderStyle.None, kutu.BorderStyle);
        Assert.Same(cerceve, kutu.Parent);
        Assert.Equal(kutu.PreferredHeight + cerceve.Padding.Vertical, cerceve.Height);
    }
}
