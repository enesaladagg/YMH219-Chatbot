using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.Tests;

/// <summary>
/// Testlerde gerçek LLM servisi yerine kullanılan sahte sağlayıcı. Aldığı istekleri kaydeder,
/// sıraya konan yanıtları döndürür veya sıraya konan hataları fırlatır.
/// </summary>
internal sealed class SahteSaglayici : ILlmSaglayici
{
    private readonly Queue<Func<SohbetIstegi, string>> _sonuclar = new();

    public string Ad => "Sahte sağlayıcı";

    /// <summary>Gelen isteklerin tamamı, geliş sırasıyla.</summary>
    public List<SohbetIstegi> AlinanIstekler { get; } = new();

    /// <summary>Her yanıttan önce beklenecek süre; meşgul durumunu denemek için.</summary>
    public TimeSpan Gecikme { get; set; } = TimeSpan.Zero;

    /// <summary>Sıra boşsa döndürülecek yanıt.</summary>
    public string VarsayilanYanit { get; set; } = "Varsayılan yanıt";

    public IReadOnlyList<string> Modeller { get; set; } = new[] { "sahte-model" };

    public SahteSaglayici YanitEkle(string yanit)
    {
        _sonuclar.Enqueue(_ => yanit);
        return this;
    }

    public SahteSaglayici HataEkle(Exception hata)
    {
        _sonuclar.Enqueue(_ => throw hata);
        return this;
    }

    public async Task<string> YanitAlAsync(SohbetIstegi istek, CancellationToken iptal = default)
    {
        AlinanIstekler.Add(istek);
        if (Gecikme > TimeSpan.Zero)
            await Task.Delay(Gecikme, iptal);
        return _sonuclar.Count > 0 ? _sonuclar.Dequeue()(istek) : VarsayilanYanit;
    }

    /// <summary>Akışta yanıt bu boyutta parçalara bölünerek gönderilir.</summary>
    public int ParcaBoyu { get; set; } = 4;

    /// <summary>Akışta her parçadan önce beklenecek süre (durdurma testleri için).</summary>
    public TimeSpan ParcaGecikmesi { get; set; } = TimeSpan.Zero;

    /// <summary>Sıradaki yanıtı parçalar hâlinde döndürür; hata sıradaysa fırlatır.</summary>
    public async IAsyncEnumerable<string> AkisAsync(SohbetIstegi istek,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken iptal = default)
    {
        var tam = await YanitAlAsync(istek, iptal);
        for (var i = 0; i < tam.Length; i += ParcaBoyu)
        {
            if (iptal.IsCancellationRequested)
                throw new SohbetHatasi(HataTuru.Iptal, "Yanıt durduruldu.");
            if (ParcaGecikmesi > TimeSpan.Zero) await Task.Delay(ParcaGecikmesi, CancellationToken.None);
            yield return tam.Substring(i, Math.Min(ParcaBoyu, tam.Length - i));
        }
    }

    public Task<IReadOnlyList<string>> ModelleriListeleAsync(CancellationToken iptal = default)
        => Task.FromResult(Modeller);
}
