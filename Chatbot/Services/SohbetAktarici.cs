using System.Globalization;
using System.Text;
using System.Text.Json;
using Chatbot.Models;

namespace Chatbot.Services;

/// <summary>
/// Bir sohbeti kullanıcının seçtiği dosyaya aktarır (Markdown veya JSON) ve JSON dosyasından geri alır.
/// Depodan (SohbetDeposu) ayrıdır: depo uygulamanın kendi klasörünü, bu sınıf kullanıcının dosyalarını yönetir.
/// </summary>
public static class SohbetAktarici
{
    public const string DurdurulduNotu = "_(yanıt durduruldu)_";

    /// <summary>Sohbeti okunabilir Markdown metnine çevirir (başlık, tarih, model, rol, ardından mesajlar).</summary>
    public static string DisaAktarMarkdown(Sohbet sohbet)
    {
        ArgumentNullException.ThrowIfNull(sohbet);
        var persona = PersonaKatalogu.Bul(sohbet.PersonaId);
        var md = new StringBuilder();

        md.AppendLine($"# {sohbet.Baslik}");
        md.AppendLine();
        md.AppendLine($"- **Tarih:** {sohbet.OlusturmaZamani.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture)}");
        md.AppendLine($"- **Model:** {(string.IsNullOrWhiteSpace(sohbet.Model) ? "-" : sohbet.Model)}");
        md.AppendLine($"- **Rol:** {persona.Ad}");

        foreach (var mesaj in sohbet.Mesajlar)
        {
            md.AppendLine();
            md.AppendLine(mesaj.Rol == MesajRolu.Kullanici ? "**Siz:**" : "**Asistan:**");
            md.AppendLine();
            md.AppendLine(mesaj.Icerik.Trim());
            if (mesaj.Kesildi)
            {
                md.AppendLine();
                md.AppendLine(DurdurulduNotu);
            }
        }
        return md.ToString();
    }

    /// <summary>
    /// Kayıtlı bütün sohbetleri hedef klasöre ayrı ayrı Markdown dosyası olarak yazar:
    /// "2026-12-17_Kalıtım nedir_.md". Aynı adlı dosya varsa sonuna (2), (3)... eklenir; hiçbir dosyanın üzerine yazılmaz.
    /// </summary>
    /// <returns>Yazılan dosya sayısı.</returns>
    /// <exception cref="IOException">Klasör veya dosya yazılamazsa.</exception>
    /// <exception cref="UnauthorizedAccessException">Klasöre yazma izni yoksa.</exception>
    public static int TumunuMarkdownYaz(SohbetDeposu depo, string hedefKlasor)
    {
        ArgumentNullException.ThrowIfNull(depo);
        Directory.CreateDirectory(hedefKlasor);
        var sayi = 0;
        foreach (var ozet in depo.Listele())
        {
            var sohbet = depo.Yukle(ozet.Id);
            if (sohbet is null) continue;

            var ad = $"{sohbet.OlusturmaZamani:yyyy-MM-dd}_{GuvenliDosyaAdi(sohbet.Baslik)}";
            var yol = Path.Combine(hedefKlasor, ad + ".md");
            for (var i = 2; File.Exists(yol); i++) yol = Path.Combine(hedefKlasor, $"{ad} ({i}).md");

            File.WriteAllText(yol, DisaAktarMarkdown(sohbet), new UTF8Encoding(false));
            sayi++;
        }
        return sayi;
    }

    /// <summary>Dosya adında kullanılamayan karakterleri "_" yapar: "C# nedir?" → "C# nedir_". En fazla 60 karakter.</summary>
    public static string GuvenliDosyaAdi(string? baslik)
    {
        var gecersiz = Path.GetInvalidFileNameChars();
        var ad = new string((baslik ?? "").Select(c => gecersiz.Contains(c) ? '_' : c).ToArray()).Trim();
        return ad.Length == 0 ? "sohbet" : ad[..Math.Min(ad.Length, 60)].TrimEnd();
    }

    /// <summary>Sohbeti tek başına bir JSON dosyasına yazar.</summary>
    /// <exception cref="IOException">Dosya yazılamazsa.</exception>
    /// <exception cref="UnauthorizedAccessException">Klasöre yazma izni yoksa.</exception>
    public static void DisaAktarJson(Sohbet sohbet, string yol)
    {
        ArgumentNullException.ThrowIfNull(sohbet);
        JsonDosyasi.Yaz(yol, sohbet);
    }

    /// <summary>
    /// Kullanıcının seçtiği JSON dosyasından sohbeti okur ve denetler. Var olan bir kaydın üzerine
    /// yazmamak için içe aktarılan sohbete yeni bir kimlik verilir. Kullanıcının dosyasına dokunulmaz.
    /// </summary>
    /// <exception cref="SohbetDosyasiHatasi">Dosya yoksa, okunamıyorsa veya geçerli bir sohbet değilse.</exception>
    public static Sohbet IceAktarJson(string yol)
    {
        string metin;
        try
        {
            metin = File.ReadAllText(yol);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new SohbetDosyasiHatasi($"Dosya okunamadı: {ex.Message}", ex);
        }

        Sohbet? sohbet;
        try
        {
            sohbet = JsonSerializer.Deserialize<Sohbet>(metin, JsonDosyasi.Secenekler);
        }
        catch (JsonException ex)
        {
            throw new SohbetDosyasiHatasi("Dosya geçerli bir sohbet JSON'u değil.", ex);
        }

        if (sohbet is null) throw new SohbetDosyasiHatasi("Dosyada sohbet bulunamadı.");
        var sorun = sohbet.SorunBul();
        if (sorun is not null) throw new SohbetDosyasiHatasi($"Sohbet dosyası geçersiz: {sorun}");

        sohbet.Id = Guid.NewGuid();
        if (string.IsNullOrWhiteSpace(sohbet.Baslik))
            sohbet.Baslik = SohbetDeposu.OtomatikBaslik(sohbet.Mesajlar.FirstOrDefault(m => m.Rol == MesajRolu.Kullanici)?.Icerik);
        sohbet.Model ??= "";
        return sohbet;
    }
}
