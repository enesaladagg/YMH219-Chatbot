using Chatbot.Services;

namespace Chatbot.Tests;

/// <summary>
/// Bilgisayarda gerçek Ollama ve qwen2.5:3b varsa uçtan uca çalışan testler.
/// Ollama kapalıysa veya model yoksa test sessizce geçer; böylece başka bilgisayarda da test paketi kırılmaz.
/// </summary>
public class CanliOllamaTestleri
{
    private const string Model = "qwen2.5:3b";

    private static async Task<OllamaSaglayici?> HazirSaglayiciAsync()
    {
        var saglayici = new OllamaSaglayici(zamanAsimi: TimeSpan.FromMinutes(3));
        try
        {
            var modeller = await saglayici.ModelleriListeleAsync();
            if (modeller.Contains(Model)) return saglayici;
        }
        catch (SohbetHatasi)
        {
        }
        saglayici.Dispose();
        return null;
    }

    [Fact]
    public async Task GercekModel_OncekiMesajinBaglaminiHatirlar()
    {
        using var saglayici = await HazirSaglayiciAsync();
        if (saglayici is null) return;

        var servis = new ChatServisi(saglayici, Model, "Kısa ve Türkçe yanıt ver.") { Sicaklik = 0 };
        await servis.GonderAsync("Benim adım Zeynep ve en sevdiğim renk turuncu. Sadece 'Tamam' de.");
        var yanit = await servis.GonderAsync("En sevdiğim renk neydi? Tek kelimeyle söyle.");

        Assert.Contains("turuncu", yanit.Icerik, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(4, servis.Gecmis.Count);
    }

    [Fact]
    public async Task GercekModel_AkisParcaParcaGelir()
    {
        using var saglayici = await HazirSaglayiciAsync();
        if (saglayici is null) return;

        var servis = new ChatServisi(saglayici, Model) { Sicaklik = 0 };
        var parcaSayisi = 0;
        var yanit = await servis.GonderAkisAsync("1'den 5'e kadar rakamlarla say.", _ => parcaSayisi++);

        Assert.True(parcaSayisi > 1, "Yanıt tek parça geldi; akış çalışmıyor.");
        Assert.Contains("5", yanit.Icerik);
    }

    [Fact]
    public async Task OlmayanModel_ModelBulunamadiHatasiVerir()
    {
        using var saglayici = await HazirSaglayiciAsync();
        if (saglayici is null) return;

        var servis = new ChatServisi(saglayici, "boyle-bir-model-yok:1b");
        var hata = await Assert.ThrowsAsync<SohbetHatasi>(() => servis.GonderAsync("Merhaba"));
        Assert.Equal(HataTuru.ModelBulunamadi, hata.Tur);
        Assert.Empty(servis.Gecmis);
    }
}
