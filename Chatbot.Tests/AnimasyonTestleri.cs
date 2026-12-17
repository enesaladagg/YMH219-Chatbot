using System.Drawing;
using System.Windows.Forms;
using Chatbot.UI.Animasyonlar;

namespace Chatbot.Tests;

/// <summary>Yumuşatma eğrileri, ara değer/renk hesabı (arayüzsüz) ve ortak animasyon zamanlayıcısı.</summary>
public class YumusatmaTestleri
{
    [Theory]
    [InlineData((int)YumusatmaTuru.Dogrusal)]
    [InlineData((int)YumusatmaTuru.CikisKubik)]
    [InlineData((int)YumusatmaTuru.GirisCikisKare)]
    public void Egriler_UclardaSifirVeBirVerir(int turNo)
    {
        var tur = (YumusatmaTuru)turNo; // enum "internal" olduğu için test parametresi int alınır
        Assert.Equal(0, Yumusatma.Uygula(tur, 0), 10);
        Assert.Equal(1, Yumusatma.Uygula(tur, 1), 10);
    }

    [Theory]
    [InlineData((int)YumusatmaTuru.Dogrusal)]
    [InlineData((int)YumusatmaTuru.CikisKubik)]
    [InlineData((int)YumusatmaTuru.GirisCikisKare)]
    public void Egriler_AralikDisindaSikistirilir(int turNo)
    {
        var tur = (YumusatmaTuru)turNo; // enum "internal" olduğu için test parametresi int alınır
        Assert.Equal(0, Yumusatma.Uygula(tur, -0.5), 10);
        Assert.Equal(1, Yumusatma.Uygula(tur, 1.7), 10);
    }

    [Theory]
    [InlineData((int)YumusatmaTuru.Dogrusal)]
    [InlineData((int)YumusatmaTuru.CikisKubik)]
    [InlineData((int)YumusatmaTuru.GirisCikisKare)]
    public void Egriler_HicGeriGitmez(int turNo)
    {
        var tur = (YumusatmaTuru)turNo; // enum "internal" olduğu için test parametresi int alınır
        var onceki = 0.0;
        for (var i = 1; i <= 100; i++)
        {
            var deger = Yumusatma.Uygula(tur, i / 100.0);
            Assert.True(deger >= onceki, $"t={i / 100.0}: {deger} < {onceki}");
            onceki = deger;
        }
    }

    [Fact]
    public void CikisKubik_HizliBaslarYavasBiter()
    {
        // Ease-out: yolun yarısı zamanın yarısından çok önce alınır. 1 - (1 - 0,5)^3 = 0,875
        Assert.Equal(0.875, Yumusatma.Uygula(YumusatmaTuru.CikisKubik, 0.5), 10);
    }

    [Fact]
    public void GirisCikisKare_OrtadaSimetrik()
    {
        Assert.Equal(0.5, Yumusatma.Uygula(YumusatmaTuru.GirisCikisKare, 0.5), 10);
        Assert.Equal(0.125, Yumusatma.Uygula(YumusatmaTuru.GirisCikisKare, 0.25), 10);
        Assert.Equal(1 - 0.125, Yumusatma.Uygula(YumusatmaTuru.GirisCikisKare, 0.75), 10);
    }

    [Theory]
    [InlineData(0, 200, 0)]
    [InlineData(100, 200, 0.5)]
    [InlineData(300, 200, 1)]
    [InlineData(-5, 200, 0)]
    [InlineData(10, 0, 1)]
    public void Oran_SureyeGoreSikistirilir(double gecen, double sure, double beklenen)
    {
        Assert.Equal(beklenen, Yumusatma.Oran(gecen, sure), 10);
    }

    [Theory]
    [InlineData(10, 20, 0, 10)]
    [InlineData(10, 20, 1, 20)]
    [InlineData(10, 20, 0.25, 12.5)]
    [InlineData(20, 10, 0.5, 15)]
    public void Ara_DogrusalAraDeger(double a, double b, double t, double beklenen)
    {
        Assert.Equal(beklenen, Yumusatma.Ara(a, b, t), 10);
    }

    [Fact]
    public void RenkAra_KanallariAyriAyriKaristirir()
    {
        var siyah = Color.FromArgb(255, 0, 0, 0);
        var beyaz = Color.FromArgb(255, 255, 255, 255);

        Assert.Equal(siyah.ToArgb(), Yumusatma.RenkAra(siyah, beyaz, 0).ToArgb());
        Assert.Equal(beyaz.ToArgb(), Yumusatma.RenkAra(siyah, beyaz, 1).ToArgb());
        Assert.Equal(Color.FromArgb(255, 128, 128, 128).ToArgb(), Yumusatma.RenkAra(siyah, beyaz, 0.5).ToArgb());

        var renk = Yumusatma.RenkAra(Color.FromArgb(0, 100, 0, 200), Color.FromArgb(200, 200, 50, 0), 0.5);
        Assert.Equal((100, 150, 25, 100), (renk.A, renk.R, renk.G, renk.B));
    }

    [Fact]
    public void RenkAra_AralikDisiSikistirilir()
    {
        Assert.Equal(Color.Red.ToArgb(), Yumusatma.RenkAra(Color.Blue, Color.Red, 3).ToArgb());
        Assert.Equal(Color.Blue.ToArgb(), Yumusatma.RenkAra(Color.Blue, Color.Red, -1).ToArgb());
    }

    [Fact]
    public void Saydamlastir_YalnizcaAlfayiDegistirir()
    {
        var renk = Yumusatma.Saydamlastir(Color.FromArgb(200, 10, 20, 30), 0.5);
        Assert.Equal((100, 10, 20, 30), (renk.A, renk.R, renk.G, renk.B));
    }
}

/// <summary>
/// Ortak zamanlayıcının davranışı. Saat elle ilerletilir; zamanlayıcının "tick"i yerine <c>Animator.Ilerlet</c>
/// doğrudan çağrılır. Sınıf içindeki testler sırayla çalışır (Animator'ın durumu ortaktır).
/// </summary>
public class AnimatorTestleri : IDisposable
{
    private double _saat;
    private readonly Control _kontrol = new();

    public AnimatorTestleri()
    {
        Animator.Saat = () => _saat;
        Animator.AnimasyonlarZorla = true;
        _kontrol.CreateControl(); // animasyon yalnızca tutamacı oluşmuş, görünür kontrolde oynar
    }

    public void Dispose()
    {
        _kontrol.Dispose();
        Animator.Ilerlet(); // kapatılan kontrolün animasyonları düşer
        Animator.AnimasyonlarZorla = null;
    }

    [Fact]
    public void SureliAnimasyon_SonaVarincaBiterVeZamanlayiciDurur()
    {
        var degerler = new List<double>();
        var bitti = false;
        Animator.Baslat(_kontrol, 100, degerler.Add, YumusatmaTuru.Dogrusal, () => bitti = true);

        Assert.True(Animator.Calisiyor);
        _saat += 50;
        Animator.Ilerlet();
        _saat += 60;
        Animator.Ilerlet();

        Assert.Equal(new[] { 0, 0.5, 1 }, degerler);
        Assert.True(bitti);
        Assert.Equal(0, Animator.CalisanSayisi);
        Assert.False(Animator.Calisiyor); // boşta işlemci harcanmaz
    }

    [Fact]
    public void AnimasyonlarKapaliysa_HemenSonHaleAtlar()
    {
        Animator.AnimasyonlarZorla = false;
        var son = -1.0;
        var animasyon = Animator.Baslat(_kontrol, 500, t => son = t);

        Assert.Equal(1, son);
        Assert.True(animasyon.Bitti);
        Assert.False(Animator.Calisiyor);
    }

    [Fact]
    public void TutamaciOlmayanKontrolde_AnimasyonOynatilmaz()
    {
        using var gorunmeyen = new Control();
        var son = -1.0;
        Animator.Baslat(gorunmeyen, 500, t => son = t);

        Assert.Equal(1, son);
        Assert.Equal(0, Animator.CalisanSayisi);
    }

    [Fact]
    public void DonguluAnimasyon_DurdurulanaKadarSurer()
    {
        var evre = -1.0;
        var dongu = Animator.DonguBaslat(_kontrol, 1000, e => evre = e);

        _saat += 1250;
        Animator.Ilerlet();
        Assert.Equal(0.25, evre, 10);
        Assert.True(Animator.Calisiyor);

        dongu.Durdur();
        Assert.False(Animator.Calisiyor);
    }

    [Fact]
    public void KontrolKapatilinca_AnimasyonDuser()
    {
        var kontrol = new Control();
        kontrol.CreateControl();
        Animator.Baslat(kontrol, 1000, _ => { });
        Assert.Equal(1, Animator.CalisanSayisi);

        kontrol.Dispose();
        Animator.Ilerlet();

        Assert.Equal(0, Animator.CalisanSayisi);
        Assert.False(Animator.Calisiyor);
    }

    [Fact]
    public void AnimasyonluDeger_YoldaGeriDonunceKalanYoluOrantiliSuredeAlir()
    {
        var deger = new AnimasyonluDeger(_kontrol, 200, YumusatmaTuru.Dogrusal, degisti: () => { });
        deger.Hedefle(1);
        _saat += 100;
        Animator.Ilerlet();
        Assert.Equal(0.5, deger.Deger, 10);

        // Yarı yoldan geri: 0,5'lik yol 100 ms'de alınır.
        deger.Hedefle(0);
        _saat += 100;
        Animator.Ilerlet();
        Assert.Equal(0, deger.Deger, 10);
        Assert.False(deger.Suruyor);
        Assert.False(Animator.Calisiyor);
    }
}
