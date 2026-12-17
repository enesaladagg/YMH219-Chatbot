using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.Tests;

public class SohbetArayiciTestleri : IDisposable
{
    private readonly GeciciKlasor _gecici = new();
    private readonly SohbetDeposu _depo;
    private readonly SohbetArayici _arayici;

    public SohbetArayiciTestleri()
    {
        _depo = new SohbetDeposu(_gecici.Klasor);
        _arayici = new SohbetArayici(_depo);
    }

    public void Dispose() => _gecici.Dispose();

    /// <summary>Verilen başlık ve mesajlarla bir sohbeti diske kaydeder (güncelleme zamanı: 1 Aralık + gün; büyük gün = daha yeni).</summary>
    private Sohbet Kaydet(string baslik, int gun, params string[] mesajlar)
    {
        var sohbet = new Sohbet
        {
            Baslik = baslik,
            GuncellemeZamani = new DateTime(2026, 12, 1).AddDays(gun)
        };
        for (var i = 0; i < mesajlar.Length; i++)
            sohbet.Mesajlar.Add(new Mesaj(i % 2 == 0 ? MesajRolu.Kullanici : MesajRolu.Asistan, mesajlar[i], DateTime.Now));
        Assert.True(_depo.Kaydet(sohbet, zamaniGuncelle: false));
        return sohbet;
    }

    [Fact]
    public void BosArama_TumSohbetleriEnYeniBastaVeAlintisizDondurur()
    {
        var eski = Kaydet("Kalıtım", 1, "Kalıtım nedir?");
        var yeni = Kaydet("Arayüzler", 3, "Interface nedir?");
        var orta = Kaydet("Kapsülleme", 2, "Kapsülleme nedir?");

        foreach (var sorgu in new[] { "", "   ", null })
        {
            var sonuc = _arayici.Ara(sorgu);
            Assert.Equal(new[] { yeni.Id, orta.Id, eski.Id }, sonuc.Select(s => s.Id));
            Assert.All(sonuc, s => Assert.Null(s.Eslesme));
        }
    }

    [Fact]
    public void BaslikEslesmesi_AlintiOlmadanBulunur()
    {
        var sohbet = Kaydet("Kalıtım nedir?", 1, "Merhaba", "Selam, nasıl yardımcı olabilirim?");
        Kaydet("Başka konu", 2, "Döngüler");

        var sonuc = Assert.Single(_arayici.Ara("kalıtım"));

        Assert.Equal(sohbet.Id, sonuc.Id);
        Assert.Equal("Kalıtım nedir?", sonuc.Baslik);
        Assert.Equal(2, sonuc.MesajSayisi);
        Assert.Null(sonuc.Eslesme);
    }

    [Fact]
    public void IcerikEslesmesi_BulunanYerinAlintisiniVerir()
    {
        var uzun = "Nesne yönelimli programlamada pek çok kavram vardır. Kapsülleme, bir sınıfın verilerini "
                 + "dışarıdan gizleyip yalnızca metotlarla erişilmesini sağlar. Bu sayede sınıf kendi durumunu korur.";
        var sohbet = Kaydet("Ders notları", 1, "Bana OOP'yi anlat", uzun);

        var sonuc = Assert.Single(_arayici.Ara("gizleyip"));

        Assert.Equal(sohbet.Id, sonuc.Id);
        Assert.NotNull(sonuc.Eslesme);
        Assert.Contains("gizleyip", sonuc.Eslesme);
        Assert.StartsWith("…dışarıdan gizleyip", sonuc.Eslesme); // Sözcük ortasından başlamaz.
        Assert.EndsWith("…", sonuc.Eslesme);
        Assert.InRange(sonuc.Eslesme.Length, 30, SohbetArayici.AlintiUzunlugu + 2);
    }

    [Fact]
    public void Alinti_SatirSonlariniTekBoslugaIndirirVeKisaMetniKesmez()
    {
        Kaydet("Kod", 1, "Şu kodu açıkla:\n\nint x =  5;\r\nConsole.WriteLine(x);");

        var sonuc = Assert.Single(_arayici.Ara("acikla"));

        Assert.Equal("Şu kodu açıkla: int x = 5; Console.WriteLine(x);", sonuc.Eslesme);
    }

    [Theory]
    [InlineData("ogrenci")]      // işaretsiz yazım
    [InlineData("ÖĞRENCİ")]      // büyük harf, Türkçe İ
    [InlineData("öğrenci")]
    [InlineData("OGRENCI")]      // büyük I → ı → i
    public void TurkceHarfVeIsaretler_Onemsenmez(string sorgu)
    {
        Kaydet("Sınıf örneği", 1, "Bir Öğrenci sınıfı yazalım.");

        var sonuc = Assert.Single(_arayici.Ara(sorgu));
        Assert.Equal("Bir Öğrenci sınıfı yazalım.", sonuc.Eslesme);
    }

    [Fact]
    public void NoktaliVeNoktasizI_AyniSayilir()
    {
        Kaydet("İSTANBUL gezisi", 1, "Plan");
        Kaydet("Izmir notları", 2, "Plan");

        Assert.Single(_arayici.Ara("istanbul"));
        Assert.Single(_arayici.Ara("ızmir"));
        Assert.Single(_arayici.Ara("IZMIR"));
    }

    [Fact]
    public void BirdenCokSozcuk_HepsiAyniSohbetteGecmeli()
    {
        var ikisi = Kaydet("Kalıtım", 1, "Kalıtım nedir?", "Bir sınıfın başka bir sınıftan türemesidir.");
        Kaydet("Kalıtım tekrar", 2, "Kalıtımı unuttum");
        Kaydet("Türetme", 3, "Türemiş sınıf ne demek?");

        var sonuc = Assert.Single(_arayici.Ara("kalitim  TUREMESIDIR"));

        Assert.Equal(ikisi.Id, sonuc.Id);
        // "kalıtım" başlıkta var; alıntı mesajda bulunan diğer sözcükten alınır.
        Assert.Contains("türemesidir", sonuc.Eslesme);
    }

    [Fact]
    public void Eslesme_YoksaBosListe()
    {
        Kaydet("Kalıtım", 1, "Kalıtım nedir?");

        Assert.Empty(_arayici.Ara("polimorfizm"));
    }

    [Fact]
    public void BozukDosya_AtlanirDigerleriBulunur()
    {
        var saglam = Kaydet("Sağlam sohbet", 1, "Kapsülleme nedir?");
        Directory.CreateDirectory(_depo.Klasor);
        File.WriteAllText(Path.Combine(_depo.Klasor, Guid.NewGuid() + ".json"), "{ bozuk json");

        var sonuc = Assert.Single(_arayici.Ara("kapsülleme"));

        Assert.Equal(saglam.Id, sonuc.Id);
        Assert.Single(_arayici.Ara(""));
    }

    [Fact]
    public void DegisenVeSilinenDosyalar_SonrakiAramadaGorulur()
    {
        var sohbet = Kaydet("Döngüler", 1, "for döngüsü");
        Assert.Single(_arayici.Ara("for"));

        sohbet.Mesajlar.Add(new Mesaj(MesajRolu.Asistan, "while da bir döngüdür.", DateTime.Now));
        sohbet.GuncellemeZamani = sohbet.GuncellemeZamani.AddMinutes(1);
        _depo.Kaydet(sohbet, zamaniGuncelle: false);
        // Dosya zamanı aynı kalsa bile (çok hızlı yazma) testin güvenilir olması için zamanı ileri alırız.
        File.SetLastWriteTimeUtc(Path.Combine(_depo.Klasor, sohbet.Id + ".json"), DateTime.UtcNow.AddSeconds(5));

        Assert.Single(_arayici.Ara("while"));

        _depo.Sil(sohbet.Id);
        Assert.Empty(_arayici.Ara(""));
    }

    [Fact]
    public void Klasor_YoksaBosListe()
    {
        Assert.Empty(_arayici.Ara(""));
        Assert.Empty(_arayici.Ara("x"));
    }

    [Theory]
    [InlineData("Öğrenci", "ogrenci")]
    [InlineData("İĞNE ışık", "igne isik")]
    [InlineData("Café, naïve!", "cafe, naive!")]
    public void AramaIcinSadelestir_UzunluguKoruyarakSadelestirir(string metin, string beklenen)
    {
        var sonuc = TurkceMetin.AramaIcinSadelestir(metin);

        Assert.Equal(beklenen, sonuc);
        Assert.Equal(metin.Length, sonuc.Length);
    }
}
