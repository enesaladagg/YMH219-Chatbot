using Chatbot.Services;

namespace Chatbot.Tests;

public class OneriKataloguTestleri
{
    [Fact]
    public void Havuz_CesitliKategorilerdenEnAzOnIkiFarkliOneriIcerir()
    {
        var tumu = OneriKatalogu.Tumu;

        Assert.InRange(tumu.Count, 12, 20);
        Assert.Equal(tumu.Count, tumu.Select(o => o.Baslik).Distinct().Count());
        Assert.Equal(tumu.Count, tumu.Select(o => o.Metin).Distinct().Count());
        // Her kategoriden en az bir öneri olmalı: uygulama yalnızca derslerle sınırlı değil.
        Assert.All(Enum.GetValues<OneriKategorisi>(), k => Assert.Contains(tumu, o => o.Kategori == k));
        Assert.All(tumu, o =>
        {
            Assert.False(string.IsNullOrWhiteSpace(o.Baslik));
            Assert.False(string.IsNullOrWhiteSpace(o.Metin));
            Assert.True(o.Baslik.Length <= 30, $"Çipe sığmayacak kadar uzun başlık: {o.Baslik}");
        });
    }

    [Fact]
    public void Sec_IstenenSayidaFarkliVeFarkliKategoridenOneriVerir()
    {
        for (var tohum = 0; tohum < 50; tohum++)
        {
            var secilen = OneriKatalogu.Sec(4, new Random(tohum));

            Assert.Equal(4, secilen.Count);
            Assert.Equal(4, secilen.Distinct().Count());
            Assert.Equal(4, secilen.Select(o => o.Kategori).Distinct().Count());
            Assert.All(secilen, o => Assert.Contains(o, OneriKatalogu.Tumu));
        }
    }

    [Fact]
    public void Sec_AyniTohumAyniSonucuFarkliTohumlarFarkliSonuclariVerir()
    {
        Assert.Equal(OneriKatalogu.Sec(4, new Random(42)), OneriKatalogu.Sec(4, new Random(42)));

        var farkliSecimler = Enumerable.Range(0, 20)
            .Select(t => string.Join("|", OneriKatalogu.Sec(4, new Random(t)).Select(o => o.Baslik)))
            .Distinct()
            .Count();
        Assert.True(farkliSecimler > 10, "Seçim rastgele görünmüyor.");
    }

    [Fact]
    public void Sec_KategoriSayisindanFazlaIstenirseKalanlarlaTamamlar()
    {
        var kategoriSayisi = Enum.GetValues<OneriKategorisi>().Length;

        var secilen = OneriKatalogu.Sec(kategoriSayisi + 3, new Random(1));

        Assert.Equal(kategoriSayisi + 3, secilen.Count);
        Assert.Equal(secilen.Count, secilen.Distinct().Count());
        // İlk kısım her kategoriden birer tane olmalı.
        Assert.Equal(kategoriSayisi, secilen.Take(kategoriSayisi).Select(o => o.Kategori).Distinct().Count());
    }

    [Fact]
    public void Sec_HavuzdanFazlasiIstenirseHepsiniVerir_SifirIcinBos_NegatifHata()
    {
        Assert.Equal(OneriKatalogu.Tumu.Count, OneriKatalogu.Sec(1000, new Random(3)).Count);
        Assert.Empty(OneriKatalogu.Sec(0, new Random(3)));
        Assert.Throws<ArgumentOutOfRangeException>(() => OneriKatalogu.Sec(-1, new Random(3)));
        Assert.Throws<ArgumentNullException>(() => OneriKatalogu.Sec(2, null!));
    }
}
