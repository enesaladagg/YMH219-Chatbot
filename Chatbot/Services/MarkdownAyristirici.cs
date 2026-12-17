using System.Text;
using System.Text.RegularExpressions;

namespace Chatbot.Services;

/// <summary>Bir yanıtın ekranda ayrı gösterilen bölümlerinden biri.</summary>
public abstract record MarkdownParcasi;

/// <summary>Normal yazı. Markdown işaretleri (kalın, başlık, madde) temizlenmiş hâlidir.</summary>
public sealed record MetinParcasi(string Metin) : MarkdownParcasi;

/// <summary>
/// ``` (veya ~~~) çitleri arasındaki kod bloğu. <paramref name="Dil"/> çitin yanındaki etikettir
/// (ör. "csharp"); yazılmamışsa null. <paramref name="Kapali"/> false ise kapanış çiti henüz
/// gelmemiştir (yanıt hâlâ akıyordur ya da model kapatmayı unutmuştur).
/// </summary>
public sealed record KodParcasi(string Kod, string? Dil, bool Kapali = true) : MarkdownParcasi;

/// <summary>
/// Model yanıtını sıralı metin ve kod parçalarına ayırır. Tam bir Markdown motoru değildir:
/// yalnızca kod blokları ayrılır, metinde de birkaç yaygın işaret sadeleştirilir.
/// Arayüzden bağımsız, saf bir fonksiyondur; bu yüzden birim testleriyle denetlenir.
/// </summary>
public static class MarkdownAyristirici
{
    // Açılış çiti: baştaki boşluklar, en az 3 ` veya ~, ardından isteğe bağlı dil etiketi.
    private static readonly Regex AcilisCiti = new(@"^(?<girinti>[ \t]*)(?<cit>`{3,}|~{3,})[ \t]*(?<dil>[^\s`]*)[^`]*$");

    private static readonly Regex BaslikSatiri = new(@"^[ \t]{0,3}#{1,6}[ \t]+(?<metin>.*?)[ \t]*#*[ \t]*$");
    private static readonly Regex MaddeSatiri = new(@"^(?<girinti>[ \t]*)[*+-][ \t]+");
    private static readonly Regex SatirIciKod = new(@"`([^`\n]+)`");
    private static readonly Regex KalinYildiz = new(@"\*\*(?=\S)(.+?)(?<=\S)\*\*");
    private static readonly Regex KalinAltCizgi = new(@"(?<!\w)__(?=\S)(.+?)(?<=\S)__(?!\w)");
    private static readonly Regex EgikYildiz = new(@"(?<![*\w])\*(?=[^\s*])([^*\n]+?)(?<=[^\s*])\*(?![*\w])");

    /// <summary>
    /// Metni parçalara ayırır. Sonuç hiçbir zaman boş değildir: içerik yoksa tek bir boş metin parçası döner.
    /// Satır sonları \n'ye çevrilir.
    /// </summary>
    public static IReadOnlyList<MarkdownParcasi> Ayristir(string metin)
    {
        ArgumentNullException.ThrowIfNull(metin);
        var satirlar = metin.ReplaceLineEndings("\n").Split('\n');
        var parcalar = new List<MarkdownParcasi>();
        var yazi = new List<string>();

        var i = 0;
        while (i < satirlar.Length)
        {
            var eslesme = AcilisCiti.Match(satirlar[i]);
            if (!eslesme.Success)
            {
                yazi.Add(satirlar[i]);
                i++;
                continue;
            }

            // Kod bloğu başlıyor: önceki yazıyı parça olarak kaydet.
            MetinEkle(parcalar, yazi);
            var girinti = eslesme.Groups["girinti"].Value.Length;
            var cit = eslesme.Groups["cit"].Value;
            var dil = eslesme.Groups["dil"].Value;

            var kod = new List<string>();
            var kapali = false;
            i++;
            while (i < satirlar.Length)
            {
                if (KapanisMi(satirlar[i], cit))
                {
                    kapali = true;
                    i++;
                    break;
                }
                kod.Add(GirintiKaldir(satirlar[i], girinti));
                i++;
            }
            parcalar.Add(new KodParcasi(string.Join("\n", kod), dil.Length == 0 ? null : dil, kapali));
        }
        MetinEkle(parcalar, yazi);

        if (parcalar.Count == 0) parcalar.Add(new MetinParcasi(""));
        return parcalar;
    }

    /// <summary>Kapanış çiti: aynı karakterden en az açılıştaki kadar, ardından yalnızca boşluk.</summary>
    private static bool KapanisMi(string satir, string acilis)
    {
        var kirpik = satir.Trim();
        return kirpik.Length >= acilis.Length && kirpik.All(c => c == acilis[0]);
    }

    /// <summary>Çit girintiliyse (ör. madde içinde) kod satırlarından da en fazla o kadar boşluk silinir.</summary>
    private static string GirintiKaldir(string satir, int girinti)
    {
        var silinecek = 0;
        while (silinecek < girinti && silinecek < satir.Length && (satir[silinecek] == ' ' || satir[silinecek] == '\t'))
            silinecek++;
        return satir[silinecek..];
    }

    /// <summary>Biriken yazı satırlarını sadeleştirip parça olarak ekler; baştaki/sondaki boş satırlar atılır.</summary>
    private static void MetinEkle(List<MarkdownParcasi> parcalar, List<string> satirlar)
    {
        var birlesik = string.Join("\n", satirlar.Select(SatiriSadelestir)).Trim('\n');
        satirlar.Clear();
        if (!string.IsNullOrWhiteSpace(birlesik)) parcalar.Add(new MetinParcasi(birlesik));
    }

    /// <summary>
    /// Tek bir yazı satırındaki Markdown işaretlerini kaldırır: başlık (#), madde (* veya -) ve
    /// kalın/eğik yıldızlar. `satır içi kod` ters tırnaksız gösterilir ve içi olduğu gibi kalır.
    /// </summary>
    public static string SatiriSadelestir(string satir)
    {
        var baslik = BaslikSatiri.Match(satir);
        if (baslik.Success) satir = baslik.Groups["metin"].Value;
        satir = MaddeSatiri.Replace(satir, "${girinti}• ", 1);

        // Satır içi kodun içindeki yıldızlara dokunulmasın diye satır kod/yazı diye bölünür.
        // Regex.Split yakalama grubu kullanıldığında tek sıralar kodun kendisidir.
        var bolumler = SatirIciKod.Split(satir);
        var sonuc = new StringBuilder();
        for (var k = 0; k < bolumler.Length; k++)
        {
            if (k % 2 == 1)
            {
                sonuc.Append(bolumler[k]);
                continue;
            }
            var parca = KalinYildiz.Replace(bolumler[k], "$1");
            parca = KalinAltCizgi.Replace(parca, "$1");
            parca = EgikYildiz.Replace(parca, "$1");
            sonuc.Append(parca);
        }
        return sonuc.ToString();
    }
}
