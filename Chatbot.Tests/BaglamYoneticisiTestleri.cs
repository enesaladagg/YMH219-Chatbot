using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.Tests;

public class BaglamYoneticisiTestleri
{
    private static List<Mesaj> SiraliGecmis(int adet)
    {
        var liste = new List<Mesaj>();
        for (var i = 0; i < adet; i++)
            liste.Add(i % 2 == 0 ? Mesaj.Kullanici($"soru{i}") : Mesaj.Asistan($"yanit{i}"));
        return liste;
    }

    [Fact]
    public void BosGecmis_BosListeDoner()
    {
        var sonuc = BaglamYoneticisi.Kirp(new List<Mesaj>(), 10, 1000);
        Assert.Empty(sonuc);
    }

    [Fact]
    public void SinirlarinAltinda_TumMesajlarAyniSiradaDoner()
    {
        var gecmis = SiraliGecmis(4);
        var sonuc = BaglamYoneticisi.Kirp(gecmis, 10, 1000);
        Assert.Equal(gecmis, sonuc);
    }

    [Fact]
    public void MesajSayisiSiniri_EnYenileriKorur()
    {
        var gecmis = SiraliGecmis(7); // son mesaj (6) kullanıcı
        var sonuc = BaglamYoneticisi.Kirp(gecmis, 3, 1000);
        Assert.Equal(new[] { gecmis[4], gecmis[5], gecmis[6] }, sonuc);
    }

    [Fact]
    public void KarakterSiniri_EnYenileriKorur()
    {
        var gecmis = new List<Mesaj>
        {
            Mesaj.Kullanici(new string('a', 50)),
            Mesaj.Asistan(new string('b', 50)),
            Mesaj.Kullanici(new string('c', 30)),
            Mesaj.Asistan(new string('d', 30)),
            Mesaj.Kullanici(new string('e', 30))
        };
        var sonuc = BaglamYoneticisi.Kirp(gecmis, 100, 100);
        Assert.Equal(new[] { gecmis[2], gecmis[3], gecmis[4] }, sonuc);
        Assert.True(sonuc.Sum(m => m.Icerik.Length) <= 100);
    }

    [Fact]
    public void SonMesajTekBasinaSiniriAsiyorsa_YineDeKorunur()
    {
        var gecmis = new List<Mesaj>
        {
            Mesaj.Kullanici("kısa"),
            Mesaj.Asistan("yanıt"),
            Mesaj.Kullanici(new string('x', 500))
        };
        var sonuc = BaglamYoneticisi.Kirp(gecmis, 10, 100);
        Assert.Single(sonuc);
        Assert.Same(gecmis[2], sonuc[0]);
    }

    [Fact]
    public void KesilenBolumAsistanlaBasliyorsa_AsistanMesajiAtilir()
    {
        var gecmis = SiraliGecmis(5); // K A K A K
        var sonuc = BaglamYoneticisi.Kirp(gecmis, 4, 1000); // A K A K seçilir, baştaki A atılır
        Assert.Equal(3, sonuc.Count);
        Assert.Equal(MesajRolu.Kullanici, sonuc[0].Rol);
        Assert.Equal(new[] { gecmis[2], gecmis[3], gecmis[4] }, sonuc);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void GecersizMesajSiniri_HataFirlatir(int sinir)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BaglamYoneticisi.Kirp(SiraliGecmis(2), sinir, 1000));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void GecersizKarakterSiniri_Firlatir(int sinir)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BaglamYoneticisi.Kirp(SiraliGecmis(2), 10, sinir));
    }
}
