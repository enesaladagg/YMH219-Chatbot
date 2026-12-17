using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.Tests;

/// <summary>Tema tercihi (Açık / Koyu / Sistem) ve "Veriler ve gizlilik" bölümündeki toplu işlemler.</summary>
public class VerilerVeTemaTestleri : IDisposable
{
    private readonly GeciciKlasor _gecici = new();

    public void Dispose() => _gecici.Dispose();

    // ---------------------------------------------------------------- Tema modu

    [Fact]
    public void EskiAyarDosyasi_KoyuTemaBayragindanTemaModuTuretilir()
    {
        File.WriteAllText(_gecici.Klasor.Yol(AyarDeposu.DosyaAdi), "{ \"KoyuTema\": true }");
        Assert.Equal(TemaModu.Koyu, new AyarDeposu(_gecici.Klasor).Yukle().TemaModu);

        File.WriteAllText(_gecici.Klasor.Yol(AyarDeposu.DosyaAdi), "{ \"KoyuTema\": false }");
        Assert.Equal(TemaModu.Acik, new AyarDeposu(_gecici.Klasor).Yukle().TemaModu);
    }

    [Fact]
    public void TemaModu_KaydedilipGeriOkunur_GecersizDegerDuzeltilir()
    {
        var depo = new AyarDeposu(_gecici.Klasor);
        depo.Kaydet(new Ayarlar { TemaModu = TemaModu.Sistem });
        Assert.Equal(TemaModu.Sistem, depo.Yukle().TemaModu);

        File.WriteAllText(depo.Yol, "{ \"TemaModu\": 42, \"KoyuTema\": true }");
        Assert.Equal(TemaModu.Koyu, depo.Yukle().TemaModu);
    }

    [Theory]
    [InlineData(TemaModu.Acik, true, false)]
    [InlineData(TemaModu.Koyu, false, true)]
    [InlineData(TemaModu.Sistem, true, true)]
    [InlineData(TemaModu.Sistem, false, false)]
    public void KoyuMu_SistemSecilinceWindowsAyarinaBakar(TemaModu mod, bool sistemKoyu, bool beklenen)
    {
        var ayarlar = new Ayarlar { TemaModu = mod };
        Assert.Equal(beklenen, ayarlar.KoyuMu(sistemKoyu));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(null, false)]
    [InlineData("0", false)]
    public void SistemTemasi_YalnizcaSifirKoyuDemektir(object? deger, bool beklenen) =>
        Assert.Equal(beklenen, SistemTemasi.DegerdenKoyuMu(deger));

    [Fact]
    public void SistemTemasi_KayitDefteriOkunurkenHataVermez()
    {
        var _ = SistemTemasi.KoyuMu(); // sonuç makineye bağlı; yalnızca hata fırlatmamalı
    }

    // ---------------------------------------------------------------- Tüm sohbetler

    private SohbetDeposu DoluDepo(params string[] basliklar)
    {
        var depo = new SohbetDeposu(_gecici.Klasor);
        foreach (var baslik in basliklar)
        {
            var sohbet = new Sohbet { Baslik = baslik, OlusturmaZamani = new DateTime(2026, 12, 17) };
            sohbet.Mesajlar.Add(Mesaj.Kullanici("soru: " + baslik));
            sohbet.Mesajlar.Add(Mesaj.Asistan("yanıt"));
            depo.Kaydet(sohbet);
        }
        return depo;
    }

    [Fact]
    public void TumunuSil_YalnizcaSohbetDosyalariniSiler()
    {
        var depo = DoluDepo("Bir", "İki", "Üç");
        var baska = Path.Combine(depo.Klasor, "not.txt");
        File.WriteAllText(baska, "dokunma");

        Assert.Equal(3, depo.TumunuSil());
        Assert.Empty(depo.Listele());
        Assert.True(File.Exists(baska));
        Assert.Equal(0, depo.TumunuSil());
    }

    [Fact]
    public void TumunuSil_KlasorYoksaSifir()
    {
        Assert.Equal(0, new SohbetDeposu(_gecici.Klasor).TumunuSil());
    }

    [Fact]
    public async Task Oturum_TumunuSil_AcikSohbetiDeSifirlar()
    {
        DoluDepo("Eski");
        var servis = new ChatServisi(new SahteSaglayici().YanitEkle("yanıt"), "m");
        var oturum = new SohbetOturumu(servis, new SohbetDeposu(_gecici.Klasor));
        await servis.GonderAsync("yeni soru");
        oturum.Kaydet();
        var eskiId = oturum.Guncel.Id;
        Assert.Equal(2, oturum.KayitliSayisi());

        Assert.Equal(2, oturum.TumunuSil());

        Assert.Equal(0, oturum.KayitliSayisi());
        Assert.Empty(servis.Gecmis);
        Assert.NotEqual(eskiId, oturum.Guncel.Id);
    }

    [Fact]
    public void TumunuMarkdownYaz_HerSohbetIcinAyriDosya_AyniAdlarCakismaz()
    {
        var depo = DoluDepo("C# nedir?", "C# nedir?", "Kalıtım");
        var hedef = Path.Combine(_gecici.Yol, "disa");

        Assert.Equal(3, SohbetAktarici.TumunuMarkdownYaz(depo, hedef));

        var dosyalar = Directory.GetFiles(hedef).Select(Path.GetFileName).OrderBy(a => a).ToList();
        Assert.Equal(new[] { "2026-12-17_C# nedir_ (2).md", "2026-12-17_C# nedir_.md", "2026-12-17_Kalıtım.md" }, dosyalar);
        Assert.Contains("# Kalıtım", File.ReadAllText(Path.Combine(hedef, "2026-12-17_Kalıtım.md")));
    }

    [Fact]
    public void TumunuMarkdownYaz_BosDepodaSifir()
    {
        Assert.Equal(0, SohbetAktarici.TumunuMarkdownYaz(new SohbetDeposu(_gecici.Klasor), Path.Combine(_gecici.Yol, "bos")));
    }

    [Theory]
    [InlineData("C# nedir?", "C# nedir_")]
    [InlineData("  ", "sohbet")]
    [InlineData(null, "sohbet")]
    [InlineData("a/b\\c", "a_b_c")]
    public void GuvenliDosyaAdi(string? baslik, string beklenen) => Assert.Equal(beklenen, SohbetAktarici.GuvenliDosyaAdi(baslik));
}
