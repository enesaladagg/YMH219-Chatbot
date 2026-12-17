using System.Diagnostics;
using Chatbot.Models;

namespace Chatbot.Services;

/// <summary>
/// "Bağlantı bilgisi" kartında gösterilen her şey: sağlayıcı, adres, sunucu sürümü, model ayrıntısı,
/// modelin GPU'da mı CPU'da mı çalıştığı ve sunucunun yanıt süresi (gecikme). Bilinmeyen alanlar null'dır.
/// </summary>
public sealed record BaglantiBilgisi
{
    public string SaglayiciAdi { get; init; } = "";

    /// <summary>Sunucu bu bilgisayarda mı? (localhost, 127.0.0.1, ::1)</summary>
    public bool Yerel { get; init; }

    public string Adres { get; init; } = "";
    public string? Surum { get; init; }
    public int ModelSayisi { get; init; }

    /// <summary>Model listesinin gelme süresi; sunucunun ne kadar çabuk yanıt verdiğini gösterir.</summary>
    public TimeSpan? Gecikme { get; init; }

    public string? Model { get; init; }
    public ModelAyrintisi? ModelAyrintisi { get; init; }

    /// <summary>Seçili model şu an belleğe yüklüyse GPU/CPU dağılımı; yüklü değilse null (ilk mesajda yüklenir).</summary>
    public YukluModel? Yuklu { get; init; }

    /// <summary>Bağlantı kurulamadıysa kullanıcıya gösterilecek açıklama; başarılıysa null.</summary>
    public string? Hata { get; init; }

    public bool Basarili => Hata is null;
}

/// <summary>
/// Sağlayıcıya birkaç küçük istek atarak <see cref="BaglantiBilgisi"/> toplar. Arayüzden bağımsızdır;
/// hem bağlantı kartı ("Yeniden sına") hem de Ayarlar penceresindeki "Bağlantıyı sına" bunu kullanır.
/// </summary>
public static class BaglantiDenetleyici
{
    /// <summary>
    /// Önce model listesini ister ve süresini ölçer (asıl bağlantı denemesi budur). Başarılıysa ve sağlayıcı
    /// ek bilgi verebiliyorsa (<see cref="IModelBilgisiSaglayici"/>) sürüm, model ayrıntısı ve GPU bilgisini ekler.
    /// Hata fırlatmaz; bağlantı kurulamazsa <see cref="BaglantiBilgisi.Hata"/> dolu döner.
    /// </summary>
    public static async Task<BaglantiBilgisi> DenetleAsync(ILlmSaglayici saglayici, string adres, string? model,
        CancellationToken iptal = default)
    {
        ArgumentNullException.ThrowIfNull(saglayici);
        var bilgi = new BaglantiBilgisi
        {
            SaglayiciAdi = saglayici.Ad,
            Adres = adres,
            Yerel = YerelAdresMi(adres),
            Model = string.IsNullOrWhiteSpace(model) ? null : model
        };

        IReadOnlyList<string> modeller;
        var kronometre = Stopwatch.StartNew();
        try
        {
            modeller = await saglayici.ModelleriListeleAsync(iptal);
        }
        catch (SohbetHatasi hata) when (hata.Tur != HataTuru.Iptal)
        {
            return bilgi with { Hata = hata.Message };
        }
        bilgi = bilgi with { Gecikme = kronometre.Elapsed, ModelSayisi = modeller.Count };

        if (bilgi.Model is null && modeller.Count > 0) bilgi = bilgi with { Model = modeller[0] };
        if (saglayici is not IModelBilgisiSaglayici ek) return bilgi;

        var surum = ek.SurumAlAsync(iptal);
        var ayrinti = bilgi.Model is null ? Task.FromResult<ModelAyrintisi?>(null) : ek.ModelBilgisiAsync(bilgi.Model, iptal);
        var yukluler = ek.YukluModellerAsync(iptal);
        await Task.WhenAll(surum, ayrinti, yukluler);

        return bilgi with
        {
            Surum = surum.Result,
            ModelAyrintisi = ayrinti.Result,
            Yuklu = yukluler.Result.FirstOrDefault(m => string.Equals(m.Ad, bilgi.Model, StringComparison.OrdinalIgnoreCase))
        };
    }

    /// <summary>
    /// Adres bu bilgisayarı mı gösteriyor? "localhost", 127.x.x.x ve ::1 "bu bilgisayar" demektir;
    /// böyle bir adrese giden istek ağ kartından dışarı hiç çıkmaz.
    /// </summary>
    public static bool YerelAdresMi(string? adres)
    {
        if (!Uri.TryCreate(adres, UriKind.Absolute, out var uri)) return false;
        return uri.IsLoopback;
    }

    /// <summary>Adresin yalnızca sunucu kısmı: "https://api.groq.com/openai/v1" → "api.groq.com".</summary>
    public static string Sunucu(string? adres) =>
        Uri.TryCreate(adres, UriKind.Absolute, out var uri) ? uri.Host : adres ?? "";
}
