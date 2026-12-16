using System.Globalization;
using System.Text;

namespace Chatbot.Services;

/// <summary>
/// Mesaj kutusuna yazılan "/" ile başlayan komutları ayrıştırır. Arayüze dokunmaz; sonucu
/// KomutSonucu olarak döndürür, işi arayüz yapar.
/// Kaçış kuralı: "//" ile başlayan metin komut sayılmaz, baştaki bir "/" silinip normal mesaj olarak
/// gönderilir ("//etc/hosts nedir?" → "/etc/hosts nedir?").
/// </summary>
public static class KomutIsleyici
{
    /// <summary>Komut adları (sadeleştirilmiş hâlleriyle) ve türleri. Takma adlar aynı türe gider.</summary>
    private static readonly Dictionary<string, KomutTuru> Komutlar = new()
    {
        ["yardim"] = KomutTuru.Yardim,
        ["help"] = KomutTuru.Yardim,
        ["temizle"] = KomutTuru.Temizle,
        ["clear"] = KomutTuru.Temizle,
        ["yeni"] = KomutTuru.Yeni,
        ["kaydet"] = KomutTuru.Kaydet,
        ["disaaktar"] = KomutTuru.DisaAktar,
        ["tekrar"] = KomutTuru.Tekrar,
        ["model"] = KomutTuru.ModelDegistir,
        ["rol"] = KomutTuru.RolDegistir,
        ["sicaklik"] = KomutTuru.SicaklikDegistir,
    };

    public const string YardimMetni =
        "Komutlar:\n" +
        "/yardim (/help) - bu listeyi gösterir\n" +
        "/temizle (/clear) - sohbet geçmişini temizler\n" +
        "/yeni - yeni bir sohbet başlatır\n" +
        "/model [ad] - modeli değiştirir; ad yazılmazsa geçerli modeli gösterir\n" +
        "/rol [ad] - botun rolünü değiştirir; ad yazılmazsa rolleri listeler\n" +
        "/sicaklik [0-2] - yaratıcılığı ayarlar (ör. /sicaklik 0,7)\n" +
        "/kaydet - sohbeti kaydeder\n" +
        "/disaaktar - sohbeti dosyaya aktarır\n" +
        "/tekrar - son yanıtı yeniden üretir\n" +
        "\"/\" ile başlayan bir mesajı komut olmadan göndermek için başına bir \"/\" daha ekleyin (//...).";

    public static KomutSonucu Coz(string? girdi)
    {
        var metin = (girdi ?? "").Trim();
        if (metin.StartsWith("//", StringComparison.Ordinal))
            return new KomutSonucu(KomutTuru.KomutDegil, metin[1..]);
        if (!metin.StartsWith('/'))
            return new KomutSonucu(KomutTuru.KomutDegil, metin);

        // "/model qwen2.5:3b" → ad = "model", arguman = "qwen2.5:3b"
        var bosluk = metin.IndexOfAny(new[] { ' ', '\t', '\r', '\n' });
        var ad = bosluk < 0 ? metin[1..] : metin[1..bosluk];
        var arguman = bosluk < 0 ? "" : metin[(bosluk + 1)..].Trim();

        var sadeAd = TurkceMetin.Sadelestir(ad);
        if (sadeAd.Length == 0)
            return Hata("Komut adı yazılmadı. Komutları görmek için /yardim yazın.");
        if (!Komutlar.TryGetValue(sadeAd, out var tur))
            return BilinmeyenKomut(ad, sadeAd);

        return tur switch
        {
            KomutTuru.Yardim => new KomutSonucu(KomutTuru.Yardim, Mesaj: YardimMetni),
            KomutTuru.ModelDegistir => arguman.Length == 0
                ? new KomutSonucu(KomutTuru.ModelGoster)
                : new KomutSonucu(KomutTuru.ModelDegistir, arguman),
            KomutTuru.RolDegistir => RolCoz(arguman),
            KomutTuru.SicaklikDegistir => SicaklikCoz(arguman),
            _ => new KomutSonucu(tur) // Argüman beklemeyen komutlarda fazladan yazılanlar yok sayılır.
        };
    }

    /// <summary>Rollerin listesi ("/rol" yalnız yazılınca gösterilir).</summary>
    public static string RolListesi()
    {
        var liste = new StringBuilder("Roller (/rol <ad> ile seçin):\n");
        foreach (var p in PersonaKatalogu.Hazir.Append(PersonaKatalogu.Ozel(null)))
            liste.Append($"{p.Id} - {p.Ad}: {p.Aciklama}\n");
        return liste.ToString().TrimEnd();
    }

    private static KomutSonucu RolCoz(string arguman)
    {
        if (arguman.Length == 0)
            return new KomutSonucu(KomutTuru.RolListele, Mesaj: RolListesi());

        var persona = PersonaKatalogu.Ara(arguman);
        return persona is null
            ? Hata($"\"{arguman}\" adında bir rol bulunamadı.\n{RolListesi()}")
            : new KomutSonucu(KomutTuru.RolDegistir, persona.Id);
    }

    private static KomutSonucu SicaklikCoz(string arguman)
    {
        if (arguman.Length == 0)
            return new KomutSonucu(KomutTuru.SicaklikGoster);

        // Hem "0,7" hem "0.7" kabul edilir.
        var sayiMetni = arguman.Replace(',', '.');
        if (!double.TryParse(sayiMetni, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var deger) || !(deger >= 0 && deger <= 2)) // NaN da reddedilir
            return Hata("Sıcaklık 0 ile 2 arasında bir sayı olmalı (ör. /sicaklik 0,7).");

        return new KomutSonucu(KomutTuru.SicaklikDegistir, Sayi: deger);
    }

    private static KomutSonucu BilinmeyenKomut(string ad, string sadeAd)
    {
        var (enYakin, uzaklik) = Komutlar.Keys
            .Select(k => (Ad: k, Uzaklik: Uzaklik(sadeAd, k)))
            .MinBy(x => x.Uzaklik);

        // Yeterince benziyorsa öner: "/temzle" → "/temizle".
        if (uzaklik <= Math.Max(2, enYakin.Length / 3))
            return new KomutSonucu(KomutTuru.Hata, "/" + enYakin,
                $"Bilinmeyen komut: /{ad}. Bunu mu demek istediniz: /{enYakin}? Tüm komutlar için /yardim yazın.");
        return Hata($"Bilinmeyen komut: /{ad}. Tüm komutlar için /yardim yazın.");
    }

    private static KomutSonucu Hata(string mesaj) => new(KomutTuru.Hata, Mesaj: mesaj);

    /// <summary>
    /// Levenshtein uzaklığı: bir kelimeyi diğerine çevirmek için gereken en az harf
    /// ekleme/silme/değiştirme sayısı.
    /// </summary>
    internal static int Uzaklik(string a, string b)
    {
        var onceki = new int[b.Length + 1];
        var simdiki = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++) onceki[j] = j;

        for (var i = 1; i <= a.Length; i++)
        {
            simdiki[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var maliyet = a[i - 1] == b[j - 1] ? 0 : 1;
                simdiki[j] = Math.Min(Math.Min(simdiki[j - 1] + 1, onceki[j] + 1), onceki[j - 1] + maliyet);
            }
            (onceki, simdiki) = (simdiki, onceki);
        }
        return onceki[b.Length];
    }
}
