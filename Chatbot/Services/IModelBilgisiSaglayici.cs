using Chatbot.Models;

namespace Chatbot.Services;

/// <summary>
/// Sunucu ve model hakkında ek bilgi verebilen sağlayıcıların sözleşmesi (şimdilik yalnızca Ollama).
/// <see cref="ILlmSaglayici"/>'dan ayrı tutulur (arayüz ayırma ilkesi): bulut sağlayıcı ve testlerdeki sahte
/// sağlayıcı bu metotları yazmak zorunda kalmaz. Kullanan kod "saglayici is IModelBilgisiSaglayici" ile sorar.
/// Metotlar hata fırlatmaz: bilgi alınamazsa null veya boş liste döner (bu bilgiler sohbet için şart değildir).
/// </summary>
public interface IModelBilgisiSaglayici
{
    /// <summary>Sunucunun sürümü (ör. "0.40.23"); alınamazsa null.</summary>
    Task<string?> SurumAlAsync(CancellationToken iptal = default);

    /// <summary>Modelin ailesi, parametre sayısı, nicemleme ve bağlam uzunluğu; alınamazsa null.</summary>
    Task<ModelAyrintisi?> ModelBilgisiAsync(string model, CancellationToken iptal = default);

    /// <summary>Yüklü modellerin kısa bilgileri (model listesinde boyut rozeti için); alınamazsa boş liste.</summary>
    Task<IReadOnlyList<ModelAyrintisi>> ModelOzetleriAsync(CancellationToken iptal = default);

    /// <summary>O an belleğe yüklenmiş modeller ve GPU/CPU dağılımı; alınamazsa boş liste.</summary>
    Task<IReadOnlyList<YukluModel>> YukluModellerAsync(CancellationToken iptal = default);
}

/// <summary>
/// Son yanıtın ölçümlerini (token sayısı, üretim süresi...) bildirebilen sağlayıcılar.
/// Sağlayıcı her istekte <see cref="SonIstatistik"/>'i sıfırlar, yanıt bitince doldurur; ChatServisi okur.
/// </summary>
public interface IYanitIstatistigiVeren
{
    /// <summary>Son tamamlanan yanıtın sağlayıcının bildirdiği ölçümleri; bildirilmediyse null.</summary>
    YanitIstatistigi? SonIstatistik { get; }
}
