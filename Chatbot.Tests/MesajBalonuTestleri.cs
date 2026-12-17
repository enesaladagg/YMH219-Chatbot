using Chatbot.Models;
using Chatbot.UI.Controls;

namespace Chatbot.Tests;

/// <summary>Balonun yanıtı parçalara göre kontrollere dönüştürmesi (pencere açmadan, yalnızca kontrol nesneleri).</summary>
public class MesajBalonuTestleri
{
    [Fact]
    public void AsistanYaniti_MetinVeKodKutularinaAyrilir()
    {
        using var balon = new MesajBalonu(BalonTuru.Asistan, "Örnek:\n```csharp\nint a;\n```\nSon.", Mesaj.Asistan("x"));

        Assert.Collection(balon.Parcalar,
            p => Assert.Equal("Örnek:", Assert.IsType<SecilebilirMetin>(p).Text),
            p =>
            {
                var kod = Assert.IsType<KodKutusu>(p);
                Assert.Equal("int a;", kod.Kod);
                Assert.Equal("csharp", kod.Dil);
            },
            p => Assert.Equal("Son.", Assert.IsType<SecilebilirMetin>(p).Text));
    }

    [Fact]
    public void KullaniciBalonu_MarkdownIslenmez()
    {
        const string metin = "**kalın** ve\n```\nkod\n```";
        using var balon = new MesajBalonu(BalonTuru.Kullanici, metin, Mesaj.Kullanici(metin));

        var kutu = Assert.IsType<SecilebilirMetin>(Assert.Single(balon.Parcalar));
        Assert.Equal(metin.ReplaceLineEndings("\r\n"), kutu.Text);
        Assert.Equal(metin, balon.Metin);
    }

    [Fact]
    public void Akis_AyniTurdekiParcalarYenidenKullanilir()
    {
        using var balon = new MesajBalonu(BalonTuru.Asistan, "Kod");
        var ilkMetin = balon.Parcalar[0];

        balon.MetniGuncelle("Kod:\n```cs\nint");
        var kodKutusu = Assert.IsType<KodKutusu>(balon.Parcalar[1]);
        Assert.Same(ilkMetin, balon.Parcalar[0]);

        // Kapanmamış kod büyüdükçe aynı kutu güncellenir; yeni kontrol oluşturulmaz.
        balon.MetniGuncelle("Kod:\n```cs\nint a = 1;\nint b");
        Assert.Same(kodKutusu, balon.Parcalar[1]);
        Assert.Equal("int a = 1;\nint b", kodKutusu.Kod);

        balon.MetniGuncelle("Kod:\n```cs\nint a = 1;\n```\nBitti.");
        Assert.Equal(3, balon.Parcalar.Count);
        Assert.Same(ilkMetin, balon.Parcalar[0]);
        Assert.Same(kodKutusu, balon.Parcalar[1]);
        Assert.Equal("Bitti.", balon.Parcalar[2].Text);
    }

    [Fact]
    public void ParcaSayisiAzalinca_FazlaKontrollerKaldirilir()
    {
        using var balon = new MesajBalonu(BalonTuru.Asistan, "a\n```\nb\n```\nc");

        balon.MetniGuncelle("yalnızca yazı");

        Assert.Equal("yalnızca yazı", Assert.IsType<SecilebilirMetin>(Assert.Single(balon.Parcalar)).Text);
        Assert.Single(balon.Controls.OfType<SecilebilirMetin>());
        Assert.Empty(balon.Controls.OfType<KodKutusu>());
    }
}
