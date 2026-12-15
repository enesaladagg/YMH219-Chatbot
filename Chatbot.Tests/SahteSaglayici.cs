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

    public Task<IReadOnlyList<string>> ModelleriListeleAsync(CancellationToken iptal = default)
        => Task.FromResult(Modeller);
}
