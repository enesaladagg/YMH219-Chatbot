using Chatbot.Services;

namespace Chatbot.Tests;

public class KodBilgisiTestleri
{
    [Theory]
    [InlineData("", 0)]
    [InlineData("a", 1)]
    [InlineData("a\nb", 2)]
    [InlineData("a\nb\n", 2)]
    [InlineData("a\r\nb\r\nc", 3)]
    [InlineData("a\n\nb", 3)]
    [InlineData("\n", 1)]
    public void SatirSayisi_SondakiSatirSonuSayilmaz(string kod, int beklenen)
    {
        Assert.Equal(beklenen, KodBilgisi.SatirSayisi(kod));
    }

    [Fact]
    public void KartOlsunMu_EsiktenUzunKodlarIcinEvet()
    {
        Assert.False(KodBilgisi.KartOlsunMu(""));
        Assert.False(KodBilgisi.KartOlsunMu("1\n2\n3\n4"));
        Assert.False(KodBilgisi.KartOlsunMu("1\n2\n3\n4\n"));
        Assert.True(KodBilgisi.KartOlsunMu("1\n2\n3\n4\n5"));
    }

    [Theory]
    [InlineData("using System;\n\npublic class Ogrenci\n{\n}", "Ogrenci sınıfı")]
    [InlineData("internal sealed record Nokta(int X, int Y);", "Nokta kaydı")]
    [InlineData("public interface ISekil\n{\n}", "ISekil arayüzü")]
    [InlineData("struct Vektor { }", "Vektor yapısı")]
    [InlineData("enum Renk { Kirmizi }", "Renk numaralandırması")]
    [InlineData("import os\n\ndef tekrarlari_kaldir(liste):\n    return list(set(liste))", "tekrarlari_kaldir()")]
    [InlineData("async def indir(url):\n    pass", "indir()")]
    [InlineData("class Kedi:\n    pass", "Kedi sınıfı")]
    [InlineData("export function topla(a, b) {\n  return a + b;\n}", "topla()")]
    [InlineData("const kare = (x) => x * x;", "kare()")]
    [InlineData("func main() {\n}", "main()")]
    [InlineData("pub fn hesapla(x: i32) -> i32 {", "hesapla()")]
    [InlineData("public static int Topla(int a, int b)\n{\n    return a + b;\n}", "Topla()")]
    [InlineData("#include <stdio.h>\nint main(void)\n{\n}", "main()")]
    [InlineData("-- Öğrenciler\nCREATE TABLE IF NOT EXISTS Ogrenciler (\n  Id INT\n);", "Ogrenciler tablosu")]
    public void Baslik_IlkTanimdanUretilir(string kod, string beklenen)
    {
        Assert.Equal(beklenen, KodBilgisi.Baslik(kod, 1));
    }

    [Theory]
    [InlineData("SELECT * FROM Ogrenciler\nWHERE Ortalama > 70;")]
    [InlineData("x = 5\nprint(x)")]
    [InlineData("// class Yorum\nvar a = foo(1);\nint b = bar(2);")]
    [InlineData("# def yorum():\nprint('merhaba')")]
    [InlineData("else if (x > 0)\n{\n}")]
    public void Baslik_TanimYoksaSiraNumarasiKullanilir(string kod)
    {
        Assert.Equal("Kod parçası 2", KodBilgisi.Baslik(kod, 2));
    }

    [Theory]
    [InlineData("csharp", ".cs", "C#")]
    [InlineData("cs", ".cs", "C#")]
    [InlineData("C#", ".cs", "C#")]
    [InlineData("python", ".py", "Python")]
    [InlineData("py", ".py", "Python")]
    [InlineData("javascript", ".js", "JavaScript")]
    [InlineData("js", ".js", "JavaScript")]
    [InlineData("typescript", ".ts", "TypeScript")]
    [InlineData("ts", ".ts", "TypeScript")]
    [InlineData("java", ".java", "Java")]
    [InlineData("cpp", ".cpp", "C++")]
    [InlineData("c++", ".cpp", "C++")]
    [InlineData("c", ".c", "C")]
    [InlineData("html", ".html", "HTML")]
    [InlineData("css", ".css", "CSS")]
    [InlineData("json", ".json", "JSON")]
    [InlineData("sql", ".sql", "SQL")]
    [InlineData("bash", ".sh", "Bash")]
    [InlineData("sh", ".sh", "Bash")]
    [InlineData("powershell", ".ps1", "PowerShell")]
    [InlineData("xml", ".xml", "XML")]
    [InlineData("yaml", ".yaml", "YAML")]
    [InlineData("markdown", ".md", "Markdown")]
    [InlineData(" Python ", ".py", "Python")]
    public void DilEtiketiVeUzanti_BilinenDiller(string dil, string uzanti, string etiket)
    {
        Assert.Equal(uzanti, KodBilgisi.DosyaUzantisi(dil));
        Assert.Equal(etiket, KodBilgisi.DilEtiketi(dil));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void DilYoksa_KodVeTxt(string? dil)
    {
        Assert.Equal("Kod", KodBilgisi.DilEtiketi(dil));
        Assert.Equal(".txt", KodBilgisi.DosyaUzantisi(dil));
    }

    [Fact]
    public void BilinmeyenDil_EtiketAynenUzantiTxt()
    {
        Assert.Equal("brainfuck", KodBilgisi.DilEtiketi("brainfuck"));
        Assert.Equal(".txt", KodBilgisi.DosyaUzantisi("brainfuck"));
    }

    [Fact]
    public void DosyaAdi_TanimAdiVeUzantidanOlusur()
    {
        Assert.Equal("Ogrenci.cs", KodBilgisi.DosyaAdi("public class Ogrenci\n{\n}", "csharp", 1));
        Assert.Equal("tekrarlari_kaldir.py", KodBilgisi.DosyaAdi("def tekrarlari_kaldir(l):\n    pass", "python", 1));
        Assert.Equal("kod-3.txt", KodBilgisi.DosyaAdi("echo merhaba", null, 3));
        Assert.Equal("kod-2.sql", KodBilgisi.DosyaAdi("SELECT 1;", "sql", 2));
    }
}
