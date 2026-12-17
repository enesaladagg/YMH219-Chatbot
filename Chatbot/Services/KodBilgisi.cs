using System.Text.RegularExpressions;

namespace Chatbot.Services;

/// <summary>
/// Yanıttaki bir kod bloğu hakkında arayüzün ihtiyaç duyduğu küçük bilgiler: kaç satır olduğu,
/// sohbette mi yoksa yan panelde mi gösterileceği, başlığı ("Ogrenci sınıfı", "tekrarlari_kaldir()"),
/// dilin okunaklı adı ("C#") ve kaydedilirken kullanılacak dosya uzantısı (".cs").
/// Arayüzden bağımsız, saf fonksiyonlardır; bu yüzden birim testleriyle denetlenir.
/// </summary>
public static class KodBilgisi
{
    /// <summary>Bu kadar satıra kadar olan kısa kod sohbetin içinde kalır; daha uzunu yan panelde açılır.</summary>
    public const int KartEsigi = 4;

    /// <summary>Okunaklı dil adı ve dosya uzantısı.</summary>
    private sealed record DilBilgisi(string Etiket, string Uzanti);

    private static readonly DilBilgisi Bilinmeyen = new("Kod", ".txt");

    // Kod bloğunun yanına yazılabilecek dil etiketleri (küçük harfle) ve karşılıkları.
    private static readonly Dictionary<string, DilBilgisi> Diller = DilTablosu();

    private static Dictionary<string, DilBilgisi> DilTablosu()
    {
        var tablo = new Dictionary<string, DilBilgisi>();
        void Ekle(string etiket, string uzanti, params string[] adlar)
        {
            foreach (var ad in adlar) tablo[ad] = new DilBilgisi(etiket, uzanti);
        }

        Ekle("C#", ".cs", "csharp", "cs", "c#");
        Ekle("Python", ".py", "python", "py", "python3");
        Ekle("JavaScript", ".js", "javascript", "js", "jsx", "node");
        Ekle("TypeScript", ".ts", "typescript", "ts", "tsx");
        Ekle("Java", ".java", "java");
        Ekle("C++", ".cpp", "cpp", "c++", "cc", "cxx", "hpp");
        Ekle("C", ".c", "c", "h");
        Ekle("HTML", ".html", "html", "htm");
        Ekle("CSS", ".css", "css");
        Ekle("JSON", ".json", "json");
        Ekle("SQL", ".sql", "sql");
        Ekle("Bash", ".sh", "bash", "sh", "shell", "zsh");
        Ekle("PowerShell", ".ps1", "powershell", "ps1", "pwsh");
        Ekle("XML", ".xml", "xml");
        Ekle("YAML", ".yaml", "yaml", "yml");
        Ekle("Markdown", ".md", "markdown", "md");
        Ekle("Go", ".go", "go", "golang");
        Ekle("Rust", ".rs", "rust", "rs");
        Ekle("Kotlin", ".kt", "kotlin", "kt");
        Ekle("PHP", ".php", "php");
        Ekle("Metin", ".txt", "text", "txt", "plaintext");
        return tablo;
    }

    // Başlık için aranan tanımlar. Her biri "ad" grubunu yakalar; satırlar yukarıdan aşağı denenir.
    private static readonly (Regex Desen, Func<Match, string> Bicim)[] Tanimlar =
    {
        // class / interface / struct / enum / record (C#, Java, TypeScript, Python, Kotlin...)
        (new Regex(@"^\s*(?:(?:public|private|protected|internal|static|sealed|abstract|partial|export|default|final|data|open)\s+)*(?<tur>class|interface|struct|enum|record)\s+(?<ad>[A-Za-z_]\w*)"),
            m => $"{m.Groups["ad"].Value} {TurAdi(m.Groups["tur"].Value)}"),
        // Python: def ad(
        (new Regex(@"^\s*(?:async\s+)?def\s+(?<ad>[A-Za-z_]\w*)\s*\("), m => $"{m.Groups["ad"].Value}()"),
        // JavaScript: function ad(
        (new Regex(@"^\s*(?:export\s+)?(?:default\s+)?(?:async\s+)?function\s*\*?\s*(?<ad>[A-Za-z_$][\w$]*)\s*\("), m => $"{m.Groups["ad"].Value}()"),
        // JavaScript: const ad = (...) =>
        (new Regex(@"^\s*(?:export\s+)?(?:const|let|var)\s+(?<ad>[A-Za-z_$][\w$]*)\s*=\s*(?:async\s*)?(?:\([^)]*\)|[A-Za-z_$][\w$]*)\s*=>"), m => $"{m.Groups["ad"].Value}()"),
        // Go, Rust, Kotlin: func / fn / fun ad(
        (new Regex(@"^\s*(?:pub\s+)?(?:func|fn|fun)\s+(?<ad>[A-Za-z_]\w*)\s*[(<]"), m => $"{m.Groups["ad"].Value}()"),
        // C#, Java: erişim belirleyicili metot → "public static int Topla(" (aynı satırda ";" yoksa tanımdır)
        (new Regex(@"^\s*(?:(?:public|private|protected|internal|static|virtual|override|async|final|abstract)\s+)+[\w<>\[\],.?]+\s+(?<ad>[A-Za-z_]\w*)\s*\([^;]*$"), m => $"{m.Groups["ad"].Value}()"),
        // C, C++: "int main(" gibi temel türle başlayan fonksiyon tanımı
        (new Regex(@"^\s*(?:int|void|char|double|float|bool|long|auto|string|std::\w+)\s+\*?(?<ad>[A-Za-z_]\w*)\s*\([^;]*$"), m => $"{m.Groups["ad"].Value}()"),
        // SQL: CREATE TABLE ad
        (new Regex(@"^\s*CREATE\s+TABLE\s+(?:IF\s+NOT\s+EXISTS\s+)?[`""\[]?(?<ad>[\w.]+)", RegexOptions.IgnoreCase), m => $"{m.Groups["ad"].Value} tablosu"),
    };

    /// <summary>
    /// Kodun satır sayısı. Boş kod 0 satırdır; sondaki tek satır sonu ayrı bir satır sayılmaz
    /// ("a\nb\n" → 2).
    /// </summary>
    public static int SatirSayisi(string kod)
    {
        ArgumentNullException.ThrowIfNull(kod);
        if (kod.Length == 0) return 0;
        var satirlar = kod.ReplaceLineEndings("\n").Split('\n');
        return satirlar[^1].Length == 0 ? satirlar.Length - 1 : satirlar.Length;
    }

    /// <summary>
    /// Kod sohbette küçük bir kart olarak gösterilip yan panelde mi açılsın? <see cref="KartEsigi"/>'nden
    /// uzun kodlar için evet; kısa parçalar okunması kolay olsun diye sohbetin içinde kalır.
    /// </summary>
    public static bool KartOlsunMu(string kod) => SatirSayisi(kod) > KartEsigi;

    /// <summary>
    /// Kartta ve panelde gösterilen başlık: koddaki ilk sınıf/fonksiyon tanımı ("Ogrenci sınıfı",
    /// "tekrarlari_kaldir()"); bulunamazsa "Kod parçası N".
    /// </summary>
    /// <param name="sira">Yanıttaki kaçıncı kod bloğu olduğu (1'den başlar).</param>
    public static string Baslik(string kod, int sira) =>
        TanimBul(kod) is { } tanim ? tanim.Baslik : $"Kod parçası {sira}";

    /// <summary>Dil etiketinin okunaklı adı: "csharp" → "C#", "py" → "Python". Etiket yoksa "Kod".</summary>
    public static string DilEtiketi(string? dil)
    {
        var anahtar = Normallestir(dil);
        if (anahtar.Length == 0) return Bilinmeyen.Etiket;
        return Diller.TryGetValue(anahtar, out var bilgi) ? bilgi.Etiket : dil!.Trim();
    }

    /// <summary>Kaydederken önerilen dosya uzantısı: "csharp" → ".cs", "python" → ".py"; bilinmiyorsa ".txt".</summary>
    public static string DosyaUzantisi(string? dil) =>
        Diller.TryGetValue(Normallestir(dil), out var bilgi) ? bilgi.Uzanti : Bilinmeyen.Uzanti;

    /// <summary>
    /// "Farklı kaydet" penceresinde önerilen dosya adı: tanımın adı ve dilin uzantısı ("Ogrenci.cs");
    /// tanım yoksa "kod-N.uzanti".
    /// </summary>
    public static string DosyaAdi(string kod, string? dil, int sira)
    {
        var ad = TanimBul(kod)?.Ad ?? $"kod-{sira}";
        return ad + DosyaUzantisi(dil);
    }

    private static string Normallestir(string? dil) => dil?.Trim().ToLowerInvariant() ?? "";

    private static string TurAdi(string tur) => tur switch
    {
        "class" => "sınıfı",
        "interface" => "arayüzü",
        "struct" => "yapısı",
        "enum" => "numaralandırması",
        _ => "kaydı"
    };

    /// <summary>Koddaki ilk tanımı (sınıf, fonksiyon, tablo) bulur. Yorum satırları atlanır.</summary>
    private static (string Ad, string Baslik)? TanimBul(string kod)
    {
        ArgumentNullException.ThrowIfNull(kod);
        foreach (var satir in kod.ReplaceLineEndings("\n").Split('\n'))
        {
            var kirpik = satir.TrimStart();
            if (kirpik.StartsWith("//") || kirpik.StartsWith('#') || kirpik.StartsWith("/*")
                || kirpik.StartsWith('*') || kirpik.StartsWith("--")) continue;

            foreach (var (desen, bicim) in Tanimlar)
            {
                var eslesme = desen.Match(satir);
                if (eslesme.Success) return (eslesme.Groups["ad"].Value, bicim(eslesme));
            }
        }
        return null;
    }
}
