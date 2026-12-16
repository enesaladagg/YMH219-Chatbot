using System.Text.Json;
using System.Text.Json.Serialization;

namespace Chatbot.Services;

/// <summary>Bulunan anahtar ve nereden okunduğunun kısa açıklaması (arayüzde yalnızca Kaynak gösterilir).</summary>
public sealed record ApiAnahtari(string Anahtar, string Kaynak)
{
    /// <summary>Kayıt yazdırılırsa (log, hata ayıklama) anahtar açık metin olarak görünmesin.</summary>
    public override string ToString() => $"{ApiAnahtariOkuyucu.Maskele(Anahtar)} ({Kaynak})";
}

/// <summary>
/// Bulut API anahtarını kaynak koda hiç girmeden bulur. Arama sırası:
/// 1) CHATBOT_API_KEY ortam değişkeni,
/// 2) programın yanındaki apikey.local.json,
/// 3) %AppData%\YMH219-Chatbot\apikey.local.json (Ayarlar penceresinden kaydedilen).
/// Dosya biçimi: {"apiKey":"..."}. Bu dosyalar .gitignore ile depodan dışlanmıştır.
/// </summary>
public static class ApiAnahtariOkuyucu
{
    public const string OrtamDegiskeni = "CHATBOT_API_KEY";
    public const string DosyaAdi = "apikey.local.json";
    public const string OrnekDeger = "BURAYA_ANAHTARINIZI_YAZIN";

    /// <summary>Kullanıcıya özel ayar klasörü: %AppData%\YMH219-Chatbot.</summary>
    public static string AppDataKlasoru => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "YMH219-Chatbot");

    /// <summary>Anahtarı arama sırasına göre bulur; hiçbir yerde yoksa null.</summary>
    public static ApiAnahtari? Bul()
        => Bul(Environment.GetEnvironmentVariable, AppContext.BaseDirectory, AppDataKlasoru);

    /// <summary>Yalnızca anahtar metni gerektiğinde kısa yol.</summary>
    public static string? Oku() => Bul()?.Anahtar;

    /// <summary>Testler için: ortam değişkeni okuyucusu ve klasörler dışarıdan verilir.</summary>
    internal static ApiAnahtari? Bul(Func<string, string?> ortamOku, string exeKlasoru, string appDataKlasoru)
    {
        var ortam = ortamOku(OrtamDegiskeni);
        if (GecerliMi(ortam))
            return new ApiAnahtari(ortam!.Trim(), $"ortam değişkeni ({OrtamDegiskeni})");

        var exeDosyasi = DosyadanOku(Path.Combine(exeKlasoru, DosyaAdi));
        if (exeDosyasi is not null)
            return new ApiAnahtari(exeDosyasi, $"uygulama klasörü ({DosyaAdi})");

        var appDataDosyasi = DosyadanOku(Path.Combine(appDataKlasoru, DosyaAdi));
        if (appDataDosyasi is not null)
            return new ApiAnahtari(appDataDosyasi, @"kullanıcı ayarları (%AppData%\YMH219-Chatbot)");

        return null;
    }

    /// <summary>Anahtarı %AppData%\YMH219-Chatbot\apikey.local.json dosyasına yazar; dosya yolunu döndürür.</summary>
    public static string Kaydet(string anahtar) => Kaydet(anahtar, AppDataKlasoru);

    internal static string Kaydet(string anahtar, string klasor)
    {
        if (!GecerliMi(anahtar))
            throw new ArgumentException("Kaydedilecek API anahtarı boş olamaz.", nameof(anahtar));

        Directory.CreateDirectory(klasor);
        var yol = Path.Combine(klasor, DosyaAdi);
        var json = JsonSerializer.Serialize(new AnahtarDosyasi(anahtar.Trim()), JsonAyarlari.Girintili);
        File.WriteAllText(yol, json);
        return yol;
    }

    /// <summary>%AppData% altındaki kayıtlı anahtarı siler; dosya yoksa false.</summary>
    public static bool Sil() => Sil(AppDataKlasoru);

    internal static bool Sil(string klasor)
    {
        var yol = Path.Combine(klasor, DosyaAdi);
        if (!File.Exists(yol)) return false;
        File.Delete(yol);
        return true;
    }

    /// <summary>Anahtarı ekranda güvenle göstermek için ilk ve son 4 karakter dışını gizler: "gsk_…9f2c".</summary>
    public static string Maskele(string? anahtar)
    {
        if (string.IsNullOrWhiteSpace(anahtar)) return "(yok)";
        var a = anahtar.Trim();
        // Kısa anahtarda baş ve son gösterilirse anahtarın büyük kısmı açığa çıkar.
        return a.Length <= 12 ? "…" + a[^Math.Min(2, a.Length)..] : $"{a[..4]}…{a[^4..]}";
    }

    private static bool GecerliMi(string? anahtar)
        => !string.IsNullOrWhiteSpace(anahtar) && anahtar.Trim() != OrnekDeger;

    /// <summary>Dosya yoksa, bozuksa veya örnek değeri içeriyorsa null döner; uygulama çökmez, sonraki kaynağa geçilir.</summary>
    private static string? DosyadanOku(string yol)
    {
        try
        {
            if (!File.Exists(yol)) return null;
            var dosya = JsonSerializer.Deserialize<AnahtarDosyasi>(File.ReadAllText(yol), JsonAyarlari.Varsayilan);
            return GecerliMi(dosya?.ApiKey) ? dosya!.ApiKey!.Trim() : null;
        }
        catch (Exception hata) when (hata is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private sealed record AnahtarDosyasi([property: JsonPropertyName("apiKey")] string? ApiKey);
}
