using Chatbot.Services;

namespace Chatbot.Tests;

public class MarkdownAyristiriciTestleri
{
    [Fact]
    public void MarkdownYoksa_TekMetinParcasi_GirdiyleAyni()
    {
        const string girdi = "Merhaba!\nKapsülleme, verinin sınıf içinde gizlenmesidir.\n\nİkinci paragraf: 2 * 3 = 6.";

        var parcalar = MarkdownAyristirici.Ayristir(girdi);

        var metin = Assert.IsType<MetinParcasi>(Assert.Single(parcalar));
        Assert.Equal(girdi, metin.Metin);
    }

    [Fact]
    public void BosGirdi_TekBosMetinParcasi()
    {
        var parcalar = MarkdownAyristirici.Ayristir("");

        Assert.Equal(new MetinParcasi(""), Assert.Single(parcalar));
    }

    [Fact]
    public void KodBloguOncesiVeSonrasiYazi_UcParca()
    {
        const string girdi = "Örnek:\n\n```csharp\nvar x = 1;\nConsole.WriteLine(x);\n```\n\nBu kadar.";

        var parcalar = MarkdownAyristirici.Ayristir(girdi);

        Assert.Equal(3, parcalar.Count);
        Assert.Equal(new MetinParcasi("Örnek:"), parcalar[0]);
        Assert.Equal(new KodParcasi("var x = 1;\nConsole.WriteLine(x);", "csharp"), parcalar[1]);
        Assert.Equal(new MetinParcasi("Bu kadar."), parcalar[2]);
    }

    [Fact]
    public void BirdenFazlaKodBlogu_SiraKorunur()
    {
        const string girdi = "A\n```cs\nint a;\n```\nB\n```python\nprint('b')\n```\n```\nyalın\n```";

        var parcalar = MarkdownAyristirici.Ayristir(girdi);

        Assert.Collection(parcalar,
            p => Assert.Equal(new MetinParcasi("A"), p),
            p => Assert.Equal(new KodParcasi("int a;", "cs"), p),
            p => Assert.Equal(new MetinParcasi("B"), p),
            p => Assert.Equal(new KodParcasi("print('b')", "python"), p),
            p => Assert.Equal(new KodParcasi("yalın", null), p));
    }

    [Theory]
    [InlineData("```csharp", "csharp")]
    [InlineData("```cs", "cs")]
    [InlineData("```c#", "c#")]
    [InlineData("``` csharp", "csharp")]
    [InlineData("```C# {başlık}", "C#")]
    [InlineData("~~~json", "json")]
    public void DilEtiketiOkunur(string acilis, string beklenen)
    {
        var parcalar = MarkdownAyristirici.Ayristir($"{acilis}\nx\n{acilis[..3]}");

        var kod = Assert.IsType<KodParcasi>(Assert.Single(parcalar));
        Assert.Equal(beklenen, kod.Dil);
        Assert.Equal("x", kod.Kod);
    }

    [Fact]
    public void KapanmamisCit_KalanHerSeyKodSayilir()
    {
        // Akış sırasında kapanış çiti henüz gelmemiş olabilir.
        var parcalar = MarkdownAyristirici.Ayristir("Kod:\n```csharp\nclass Ogrenci\n{\n    **değil kalın**");

        Assert.Equal(2, parcalar.Count);
        var kod = Assert.IsType<KodParcasi>(parcalar[1]);
        Assert.False(kod.Kapali);
        Assert.Equal("class Ogrenci\n{\n    **değil kalın**", kod.Kod);
    }

    [Fact]
    public void YalnizcaAcilisCiti_BosVeKapanmamisKod()
    {
        var parcalar = MarkdownAyristirici.Ayristir("Bakın:\n```py");

        Assert.Equal(new KodParcasi("", "py", Kapali: false), parcalar[1]);
    }

    [Fact]
    public void BosKodBlogu_KorunurVeKapali()
    {
        var parcalar = MarkdownAyristirici.Ayristir("```\n```");

        Assert.Equal(new KodParcasi("", null), Assert.Single(parcalar));
    }

    [Fact]
    public void WindowsVeUnixSatirSonlari_AyniSonuc()
    {
        const string unix = "Giriş\n```cs\nint a = 1;\nint b = 2;\n```\nSon";

        var windows = MarkdownAyristirici.Ayristir(unix.Replace("\n", "\r\n"));

        Assert.Equal(MarkdownAyristirici.Ayristir(unix), windows);
        Assert.Equal("int a = 1;\nint b = 2;", ((KodParcasi)windows[1]).Kod);
    }

    [Fact]
    public void GirintiliCit_KodSatirlarindanGirintiSilinir()
    {
        const string girdi = "1. Adım:\n   ```cs\n   if (a)\n       b();\n   ```\n2. Adım";

        var parcalar = MarkdownAyristirici.Ayristir(girdi);

        Assert.Equal(new KodParcasi("if (a)\n    b();", "cs"), parcalar[1]);
        Assert.Equal(new MetinParcasi("2. Adım"), parcalar[2]);
    }

    [Fact]
    public void KapanisCitiFarkliKarakterse_KodDevamEder()
    {
        var parcalar = MarkdownAyristirici.Ayristir("~~~\na\n```\nb\n~~~\nson");

        Assert.Equal(new KodParcasi("a\n```\nb", null), parcalar[0]);
        Assert.Equal(new MetinParcasi("son"), parcalar[1]);
    }

    [Fact]
    public void KodIcindeMarkdownIsaretleriDokunulmaz()
    {
        var parcalar = MarkdownAyristirici.Ayristir("```\n# yorum\n- liste değil\n**x**\n```");

        Assert.Equal("# yorum\n- liste değil\n**x**", ((KodParcasi)parcalar[0]).Kod);
    }

    [Fact]
    public void TurkceKarakterler_Korunur()
    {
        var parcalar = MarkdownAyristirici.Ayristir("**Çağrı** şöyle:\n```cs\nvar ölçü = \"İğne\";\n```");

        Assert.Equal(new MetinParcasi("Çağrı şöyle:"), parcalar[0]);
        Assert.Equal("var ölçü = \"İğne\";", ((KodParcasi)parcalar[1]).Kod);
    }

    [Theory]
    [InlineData("**kalın** yazı", "kalın yazı")]
    [InlineData("bir __önemli__ söz", "bir önemli söz")]
    [InlineData("*eğik* ve **kalın**", "eğik ve kalın")]
    [InlineData("# Başlık", "Başlık")]
    [InlineData("### Alt başlık ###", "Alt başlık")]
    [InlineData("* madde", "• madde")]
    [InlineData("- madde", "• madde")]
    [InlineData("  - iç madde", "  • iç madde")]
    [InlineData("`Console.WriteLine` kullanın", "Console.WriteLine kullanın")]
    [InlineData("`a**b**` kodu", "a**b** kodu")]
    [InlineData("2 * 3 * 4 = 24", "2 * 3 * 4 = 24")]
    [InlineData("dosya__adi__v2 değişkeni", "dosya__adi__v2 değişkeni")]
    [InlineData("#include değil", "#include değil")]
    [InlineData("---", "---")]
    [InlineData("**kapanmamış", "**kapanmamış")]
    public void SatirSadelestirme(string girdi, string beklenen)
    {
        Assert.Equal(beklenen, MarkdownAyristirici.SatiriSadelestir(girdi));
    }

    [Fact]
    public void MetinParcasindaSadelestirmeUygulanir()
    {
        var parcalar = MarkdownAyristirici.Ayristir("## Özet\n- **Kapsülleme:** alanlar `private`\n- Kalıtım");

        Assert.Equal(new MetinParcasi("Özet\n• Kapsülleme: alanlar private\n• Kalıtım"), Assert.Single(parcalar));
    }

    [Fact]
    public void SatirIcindekiUcTirnak_CitSayilmaz()
    {
        const string girdi = "Kod bloğu için ``` işaretini kullanın.";

        var parcalar = MarkdownAyristirici.Ayristir(girdi);

        Assert.IsType<MetinParcasi>(Assert.Single(parcalar));
    }
}
