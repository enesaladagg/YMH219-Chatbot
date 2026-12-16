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
