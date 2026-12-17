using System.Runtime.InteropServices;
using Chatbot.Models;
using Chatbot.Services;
using Chatbot.UI;
using Chatbot.UI.Controls;
using Chatbot.UI.Dialogs;

namespace Chatbot.Tests;

/// <summary>
/// Yeni arayüz parçaları: bağlantı kartı satırları, bağlantı hapı, açma/kapama anahtarı, kaydırıcı, karakter sayacı,
/// balondaki ölçüm satırı ve yeni Ayarlar penceresi. Pencere gerektiren testler ekran dışında, odak almadan çalışır;
/// hiçbir pencereye klavye/fare girdisi gönderilmez.
/// </summary>
public class ArayuzYenilikleriTestleri
{
    // ---------------------------------------------------------------- Bağlantı kartı

    private static readonly BaglantiBilgisi OllamaBilgisi = new()
    {
        SaglayiciAdi = "Ollama (yerel)",
        Yerel = true,
        Adres = "http://localhost:11434",
        Surum = "0.40.23",
        ModelSayisi = 1,
        Gecikme = TimeSpan.FromMilliseconds(12),
        Model = "qwen2.5:3b",
        ModelAyrintisi = new ModelAyrintisi("qwen2.5:3b", "qwen2", "3.1B", "Q4_K_M", 32768),
        Yuklu = new YukluModel("qwen2.5:3b", 2_163_568_803, 2_163_568_803)
    };

    private static string Deger(IReadOnlyList<KartSatiri> satirlar, string etiket) => satirlar.Single(s => s.Etiket == etiket).Deger;

    [Fact]
    public void KartSatirlari_OllamaIcinGercekModelBilgileriniGosterir()
    {
        var son = new YanitIstatistigi { Model = "qwen2.5:3b", TokenSayisi = 142, UretimSuresi = TimeSpan.FromSeconds(3.7368), ToplamSure = TimeSpan.FromSeconds(3.74) };
        var satirlar = BaglantiKarti.Satirlar(OllamaBilgisi, bulut: false, "http://localhost:11434", "qwen2.5:3b", son);

        Assert.Equal("Ollama · bu bilgisayarda", Deger(satirlar, "Sağlayıcı"));
        Assert.Contains("localhost\" = bu bilgisayar", satirlar.Single(s => s.Etiket == "Adres").Not);
        Assert.Equal("0.40.23", Deger(satirlar, "Ollama sürümü"));
        Assert.Equal("qwen2.5:3b · Qwen2 · 3.1B parametre · Q4_K_M", Deger(satirlar, "Model"));
        Assert.StartsWith("GPU %100", Deger(satirlar, "Çalıştığı yer"));
        Assert.Equal("12 ms", Deger(satirlar, "Sunucu yanıtı"));
        Assert.Equal("142 token · 38 token/sn · 3,7 sn", Deger(satirlar, "Son yanıt")); // model adı tekrar edilmez
    }

    [Fact]
    public void KartSatirlari_BaglantiYoksaDurumVeCozumYazar()
    {
        var bilgi = new BaglantiBilgisi { Adres = "http://localhost:11434", Yerel = true, Hata = "Ollama'ya bağlanılamadı." };
        var satirlar = BaglantiKarti.Satirlar(bilgi, bulut: false, bilgi.Adres, null, null);

        var durum = satirlar.Single(s => s.Etiket == "Durum");
        Assert.Equal("Ollama'ya bağlanılamadı.", durum.Deger);
        Assert.Contains("ollama serve", durum.Not);
        Assert.DoesNotContain(satirlar, s => s.Etiket == "Ollama sürümü");
    }

    [Fact]
    public void KartSatirlari_BulutIcinSunucuyuVeDenetlemeOncesiniGosterir()
    {
        var satirlar = BaglantiKarti.Satirlar(null, bulut: true, "https://api.groq.com/openai/v1", "llama", null);
        Assert.Equal("Bulut API (OpenAI uyumlu)", Deger(satirlar, "Sağlayıcı"));
        Assert.Contains("api.groq.com", satirlar[0].Not);
        Assert.Equal("Denetleniyor…", Deger(satirlar, "Durum"));
    }

    [Fact]
    public void Kart_GosterYuksekligiIcerigeGoreAyarlar()
    {
        using var kart = new BaglantiKarti();
        kart.Goster(null, false, "http://localhost:11434", null, null);
        var kisa = kart.Height;
        kart.Goster(OllamaBilgisi, false, "http://localhost:11434", "qwen2.5:3b", null);

        Assert.True(kart.Height > kisa);
        Assert.Contains("gerçek bir dil modelinden", kart.Ozet);
        using var acilir = new AcilirKart(kart);
        Assert.Equal(kart.Width + 2, acilir.Width);
    }

    // ---------------------------------------------------------------- Küçük kontroller

    [Fact]
    public void BaglantiHapi_KisaModdaYalnizcaSaglayiciAdiniGosterir()
    {
        using var hap = new BaglantiGostergesi();
        hap.Ayarla(BaglantiDurumu.Bagli, "Ollama · bu bilgisayarda");
        var genis = hap.Width;

        hap.Kisa = true;

        Assert.Equal("Ollama", hap.GorunenMetin);
        Assert.True(hap.Width < genis);
        Assert.Contains("Ollama · bu bilgisayarda", hap.AccessibleName);
    }

    [Fact]
    public void GecisAnahtari_GorunmezkenAnindaYerineGecer_OdakAlabilir()
    {
        using var anahtar = new GecisAnahtari();
        Assert.Equal(0, anahtar.KonumDegeri);
        anahtar.Checked = true;
        Assert.Equal(1, anahtar.KonumDegeri); // pencere yokken animasyon atlanır
        Assert.True(anahtar.TabStop);
    }

    [Fact]
    public void Kaydirici_DegerAraligaSikistirilir_OlayBirKezGelir()
    {
        using var kaydirici = new Kaydirici { EnAz = 0, EnFazla = 20 };
        var olay = 0;
        kaydirici.DegerDegisti += (_, _) => olay++;

        kaydirici.Deger = 7;
        kaydirici.Deger = 7;
        kaydirici.Deger = 99;

        Assert.Equal(20, kaydirici.Deger);
        Assert.Equal(2, olay);
    }

    [Fact]
    public void GirdiAlani_UzunMetindeKarakterSayaciGorunur()
    {
        using var girdi = new GirdiAlani();
        girdi.Kutu.Text = "kısa";
        Assert.Null(girdi.SayacMetni);

        girdi.Kutu.Text = new string('a', 1234);
        Assert.StartsWith("1.234 karakter", girdi.SayacMetni);
    }

    [Fact]
    public void MesajBalonu_IstatistikYalnizcaOlcumluAsistanYanitindaVar()
    {
        var olcum = new YanitIstatistigi { Model = "qwen2.5:3b", TokenSayisi = 10, ToplamSure = TimeSpan.FromSeconds(1) };
        using var asistan = new MesajBalonu(BalonTuru.Asistan, "Selam", Mesaj.Asistan("Selam") with { Istatistik = olcum });
        using var eski = new MesajBalonu(BalonTuru.Asistan, "Selam", Mesaj.Asistan("Selam"));
        using var kullanici = new MesajBalonu(BalonTuru.Kullanici, "Merhaba", Mesaj.Kullanici("Merhaba"));

        Assert.Equal("qwen2.5:3b · 10 token · 10 token/sn · 1,0 sn", asistan.IstatistikMetni);
        Assert.Null(eski.IstatistikMetni);
        Assert.Null(kullanici.IstatistikMetni);

        asistan.SonYanit = true;
        Assert.True(asistan.IstatistikGorunuyor);
    }

    // ---------------------------------------------------------------- Ayarlar penceresi

    [Theory]
    [InlineData("http://localhost:11434", true)]
    [InlineData("https://api.groq.com/openai/v1", true)]
    [InlineData("localhost 11434", false)]
    [InlineData("ftp://sunucu", false)]
    [InlineData("", false)]
    public void AdresSorunu_YalnizcaHttpAdresleriGecerli(string adres, bool gecerli) =>
        Assert.Equal(gecerli, AyarlarFormu.AdresSorunu(adres, "ör") is null);

    [Fact]
    public void Ayarlar_GecersizAdresTamamiPasiflestirir_VarsayilanlarGeriGetirir()
    {
        using var gecici = new GeciciKlasor();
        var ayarlar = new Ayarlar { Sicaklik = 1.5, AkisAcik = false, OzelTalimat = "Kısa yaz." };
        ayarlar.Dogrula();
        using var pencere = new AyarlarFormu(ayarlar, new[] { "qwen2.5:3b" }, gecici.Klasor) { OnayIste = (_, _) => true };
        var tamam = Alan<AnimasyonluButon>(pencere, "_tamam");
        var adres = Alan<TextBox>(pencere, "_ollamaAdresi");

        adres.Text = "localhost 11434";
        Assert.False(tamam.Enabled);
        Assert.StartsWith("⚠", Alan<AyarSatiri>(pencere, "_ollamaAdresSatiri").Ipucu);

        pencere.VarsayilanlaraDon();
        Assert.True(tamam.Enabled);
        Assert.Equal(OllamaSaglayici.VarsayilanAdres, adres.Text);
        Assert.Equal(7, Alan<Kaydirici>(pencere, "_sicaklik").Deger);
        Assert.True(Alan<GecisAnahtari>(pencere, "_akis").Checked);
        Assert.Equal("Kısa yaz.", Alan<TextBox>(pencere, "_ozelTalimat").Text); // kullanıcının yazdığı korunur
    }

    [Fact]
    public void Ayarlar_TumunuSilOnaylanincaTemsilciyiCagirir()
    {
        using var gecici = new GeciciKlasor();
        var cagrildi = 0;
        using var pencere = new AyarlarFormu(new Ayarlar(), null, gecici.Klasor)
        {
            OnayIste = (_, _) => true,
            TumSohbetleriSil = () => { cagrildi++; return 3; }
        };

        pencere.TumunuSil();

        Assert.Equal(1, cagrildi);
        Assert.Equal("✓ 3 sohbet silindi.", Alan<AyarSatiri>(pencere, "_silSatiri").Aciklama);
    }

    [Fact]
    public void Ayarlar_SurumDerlemedenOkunur() => Assert.Matches(@"^\d+\.\d+\.\d+", AyarlarFormu.Surum);

    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [Fact]
    public void Ayarlar_TemaOnizlenir_IptalEdilinceGeriAlinir()
    {
        Exception? hata = null;
        var is_ = new Thread(() =>
        {
            var eski = Tema.Koyu;
            try
            {
                using var gecici = new GeciciKlasor();
                Tema.Koyu = false;
                var ayarlar = new Ayarlar { TemaModu = TemaModu.Acik };
                var onizlemeler = new List<bool>();
                using var pencere = new AyarlarFormu(ayarlar, null, gecici.Klasor)
                {
                    TemaOnizle = onizlemeler.Add,
                    StartPosition = FormStartPosition.Manual,
                    Location = new Point(-4000, -4000),
                    ShowInTaskbar = false
                };
                _ = pencere.Handle;
                ShowWindow(pencere.Handle, 8); // SW_SHOWNA: göster ama odak alma

                Alan<SecenekKarti>(pencere, "_koyuKarti").Checked = true;
                Assert.True(Tema.Koyu);
                Assert.Equal(Tema.Yuzey, pencere.BackColor);

                pencere.Close(); // Tamam'a basılmadı → iptal
                Assert.False(Tema.Koyu);
                Assert.Equal(new[] { true, false }, onizlemeler);
                Assert.Null(pencere.Sonuc);
            }
            catch (Exception e) { hata = e; }
            finally { Tema.Koyu = eski; }
        });
        is_.SetApartmentState(ApartmentState.STA);
        is_.Start();
        is_.Join();
        if (hata is not null) throw new Xunit.Sdk.XunitException("Senaryo başarısız: " + hata);
    }

    private static T Alan<T>(object nesne, string ad) =>
        (T)nesne.GetType().GetField(ad, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(nesne)!;
}
