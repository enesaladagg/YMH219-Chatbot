using System.Text.Encodings.Web;
using System.Text.Json;

namespace Chatbot.Services;

/// <summary>Projede kullanılan ortak System.Text.Json ayarları.</summary>
internal static class JsonAyarlari
{
    public static readonly JsonSerializerOptions Varsayilan = new(JsonSerializerDefaults.Web)
    {
        // Türkçe karakterler dosyada ı yerine okunabilir şekilde yazılsın.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static readonly JsonSerializerOptions Girintili = new(Varsayilan) { WriteIndented = true };
}
