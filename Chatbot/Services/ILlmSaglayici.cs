using Chatbot.Models;

namespace Chatbot.Services;

/// <summary>
/// Bir LLM servisine (yerel Ollama, bulut API...) konuşan sınıfların ortak sözleşmesi.
/// ChatServisi yalnızca bu arayüzü tanır; böylece sağlayıcı değiştirmek tek satırlık iştir
/// ve testlerde sahte bir sağlayıcı kullanılabilir.
/// </summary>
public interface ILlmSaglayici
{
    /// <summary>Arayüzde gösterilecek ad (ör. "Ollama (yerel)").</summary>
    string Ad { get; }

    /// <summary>Mesaj listesini gönderir ve modelin tam yanıtını döndürür.</summary>
    /// <exception cref="SohbetHatasi">Servise ulaşılamazsa veya yanıt bozuksa.</exception>
    Task<string> YanitAlAsync(SohbetIstegi istek, CancellationToken iptal = default);

    /// <summary>
    /// Yanıtı model ürettikçe parça parça döndürür (akış). Arayüz bu sayede metni yazılırken gösterebilir.
    /// </summary>
    /// <exception cref="SohbetHatasi">Servise ulaşılamazsa veya yanıt bozuksa.</exception>
    IAsyncEnumerable<string> AkisAsync(SohbetIstegi istek, CancellationToken iptal = default);

    /// <summary>Kullanılabilir modellerin adlarını döndürür.</summary>
    Task<IReadOnlyList<string>> ModelleriListeleAsync(CancellationToken iptal = default);
}
