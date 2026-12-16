using Chatbot.Services;

namespace Chatbot.Tests;

public class GoreceTarihTestleri
{
    private static readonly DateTime Simdi = new(2026, 12, 17, 15, 0, 0);

    [Fact]
    public void Bicimle_BugunVeDunuSaatleYazar()
    {
        Assert.Equal("Bugün 14:32", GoreceTarih.Bicimle(new DateTime(2026, 12, 17, 14, 32, 0), Simdi));
        Assert.Equal("Dün 09:05", GoreceTarih.Bicimle(new DateTime(2026, 12, 16, 9, 5, 0), Simdi));
    }

    [Fact]
    public void Bicimle_AyniYilGunVeAyAdiylaYazar()
    {
        Assert.Equal("2 Ekim", GoreceTarih.Bicimle(new DateTime(2026, 10, 2, 8, 0, 0), Simdi));
    }

    [Fact]
    public void Bicimle_EskiYilTamTarihleYazar()
    {
        Assert.Equal("31.12.2025", GoreceTarih.Bicimle(new DateTime(2025, 12, 31, 23, 0, 0), Simdi));
    }
}
