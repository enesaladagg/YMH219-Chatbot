using System.Text.Json;
using System.Text.Json.Serialization;

namespace Chatbot.Services;

/// <summary>JSON dosyası okuma ve güvenli (atomik) yazma.</summary>
internal static class JsonDosyasi
{
    /// <summary>Dosyalar için ayarlar: girintili, Türkçe karakterler olduğu gibi, enum'lar metin olarak ("Kullanici").</summary>
    public static readonly JsonSerializerOptions Secenekler = new(JsonAyarlari.Girintili)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>
    /// Dosyayı okur. Dosya yoksa null döner. İçerik bozuksa dosya "*.bozuk" adıyla kenara alınır
    /// (veri sessizce kaybolmasın, kullanıcı isterse kurtarabilsin) ve null döner.
    /// </summary>
    public static T? Oku<T>(string yol) where T : class
    {
        if (!File.Exists(yol)) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(yol), Secenekler);
        }
        catch (JsonException)
        {
            BozukOlarakAyir(yol);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Okunamayan dosyayı "dosya.json.bozuk" adıyla saklar; aynı adda eskisi varsa üzerine yazar.</summary>
    public static void BozukOlarakAyir(string yol)
    {
        try { File.Move(yol, yol + ".bozuk", overwrite: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>
    /// Önce "*.tmp" dosyasına yazar, sonra asıl dosyanın yerine taşır. Yazma yarıda kalırsa
    /// (ör. disk dolu, elektrik kesildi) asıl dosya eski hâliyle sağlam kalır.
    /// </summary>
    /// <exception cref="IOException">Dosya yazılamazsa.</exception>
    /// <exception cref="UnauthorizedAccessException">Klasöre yazma izni yoksa.</exception>
    public static void Yaz<T>(string yol, T veri)
    {
        var tamYol = Path.GetFullPath(yol);
        Directory.CreateDirectory(Path.GetDirectoryName(tamYol)!);
        var gecici = tamYol + ".tmp";
        try
        {
            File.WriteAllText(gecici, JsonSerializer.Serialize(veri, Secenekler));
            File.Move(gecici, tamYol, overwrite: true);
        }
        catch
        {
            try { File.Delete(gecici); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            throw;
        }
    }
}
