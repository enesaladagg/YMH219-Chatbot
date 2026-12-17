using System.Text.Json.Serialization;

namespace Chatbot.Models;

/// <summary>Konuşma geçmişindeki tek bir mesaj. Değişmez (immutable) bir kayıttır.</summary>
/// <param name="Kesildi">Yanıt kullanıcı tarafından yarıda durdurulduysa true.</param>
public sealed record Mesaj(MesajRolu Rol, string Icerik, DateTime Zaman, bool Kesildi = false)
{
    /// <summary>
    /// Asistan yanıtının ölçümleri (model, token, süre). Kullanıcı mesajlarında ve eski kayıtlarda null'dır;
    /// null ise dosyaya hiç yazılmaz, böylece eski sohbet dosyaları aynen okunur.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public YanitIstatistigi? Istatistik { get; init; }

    public static Mesaj Sistem(string icerik) => new(MesajRolu.Sistem, icerik, DateTime.Now);
    public static Mesaj Kullanici(string icerik) => new(MesajRolu.Kullanici, icerik, DateTime.Now);
    public static Mesaj Asistan(string icerik) => new(MesajRolu.Asistan, icerik, DateTime.Now);
}
