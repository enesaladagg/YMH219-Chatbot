using System.Windows.Forms;
using Chatbot.Models;
using Chatbot.Services;
using Chatbot.UI;
using Chatbot.UI.Controls;

namespace Chatbot.Tests;

/// <summary>
/// Üst çubuktaki rol ve model seçicileri: menü satırlarının hazırlanması (arayüzden bağımsız) ve menünün klavye
/// davranışı. Menü gerçekten açılmaz (açılır pencere odak almasın); tuşlar menü kontrolüne doğrudan verilir.
/// </summary>
public class SecimOgeleriTestleri
{
    // ---------------------------------------------------------------- Rol satırları

    [Fact]
    public void PersonaOgeleri_HazirRollerAyiriciOzelRolVeDuzenleEylemi()
    {
        var ogeler = SecimOgeleri.PersonaOgeleri(PersonaKatalogu.Hazir, PersonaKatalogu.Ozel(null));

        Assert.Equal(PersonaKatalogu.Hazir.Count + 2, ogeler.Count);
        Assert.Equal(PersonaKatalogu.Hazir.Select(p => p.Id), ogeler.Take(PersonaKatalogu.Hazir.Count).Select(o => o.Id));
        var ozel = ogeler[^2];
        Assert.Equal(PersonaKatalogu.OzelId, ozel.Id);
        Assert.Equal("Özel rol", ozel.Baslik);
        Assert.True(ozel.AyiriciOncesi);
        Assert.Equal(SecimOgeleri.BosOzelAciklama, ozel.Aciklama);
        Assert.True(ogeler[^1].Eylem);
        Assert.Equal(SecimOgeleri.OzelDuzenleId, ogeler[^1].Id);
    }

    [Fact]
    public void PersonaOgeleri_HicbirSimgeEmojiDegil_HepsiFluentSimgesi()
    {
        var ogeler = SecimOgeleri.PersonaOgeleri(PersonaKatalogu.Hazir, PersonaKatalogu.Ozel("x"));

        // Fluent/MDL2 simgeleri Unicode'un özel kullanım alanındadır (U+E000–U+F8FF); renkli emojiler değil.
        Assert.All(ogeler, o => Assert.True(o.Simge.Length == 1 && o.Simge[0] is >= '' and <= '', o.Id));
        // Her hazır rolün kendine ait bir simgesi olsun (yedek "kişi" simgesine düşmesin).
        Assert.DoesNotContain(PersonaKatalogu.Hazir, p => SecimOgeleri.PersonaSimgesi(p.Id) == Simgeler.Kisi);
        Assert.Equal(Simgeler.Kisi, SecimOgeleri.PersonaSimgesi("bilinmeyen"));
    }

    [Fact]
    public void OzelAciklama_TalimatinIlkKelimeleriniTirnakIcindeGosterir()
    {
        var aciklama = SecimOgeleri.OzelAciklama("Sen bir matematik öğretmenisin. Cevapları adım adım ve örnekle anlat.");

        Assert.StartsWith("“Sen bir matematik öğretmenisin.", aciklama);
        Assert.EndsWith("…”", aciklama);
        Assert.Equal(SecimOgeleri.BosOzelAciklama, SecimOgeleri.OzelAciklama("   "));
    }

    [Theory]
    [InlineData("kısa metin", 20, "kısa metin")]
    [InlineData("bir  iki\n\nüç", 20, "bir iki üç")]                   // boşluklar ve satır sonları tek boşluk olur
    [InlineData("bir iki üç dört beş", 12, "bir iki üç…")]              // kelime ortasından bölünmez
    [InlineData("Merhaba, dünya güzel", 9, "Merhaba…")]                // sondaki virgül atılır
    [InlineData("çokuzunbirkelimedenoluşanmetin", 10, "çokuzunbir…")] // tek uzun kelime kesilir
    [InlineData(null, 10, "")]
    public void Kisalt_KelimeSinirindaKeserVeUcNoktaEkler(string? metin, int sinir, string beklenen)
    {
        Assert.Equal(beklenen, SecimOgeleri.Kisalt(metin, sinir));
    }

    // ---------------------------------------------------------------- Model satırları

    private static readonly Dictionary<string, ModelAyrintisi> Ayrintilar = new()
    {
        ["qwen2.5:3b"] = new ModelAyrintisi("qwen2.5:3b", "qwen2", "3.1B", "Q4_K_M", 32768, 1_929_912_432)
    };

    [Fact]
    public void ModelOgeleri_OllamaIcinRozetAciklamaYukluIpucuVeEylemler()
    {
        var yukluler = new[] { new YukluModel("qwen2.5:3b", 2_000_000_000, 2_000_000_000) };
        var ogeler = SecimOgeleri.ModelOgeleri(new[] { "qwen2.5:3b", "llama3.2:1b" }, Ayrintilar, yukluler, bulut: false);

        var qwen = ogeler[0];
        Assert.Equal("3.1B", qwen.Rozet);
        Assert.Equal("Qwen2 · Q4_K_M · 1,8 GB", qwen.Aciklama);
        Assert.Equal("yüklü · GPU", qwen.Ipucu);
        Assert.Equal(Simgeler.Model, qwen.Simge);

        var llama = ogeler[1];
        Assert.Null(llama.Rozet);
        Assert.Null(llama.Ipucu);
        Assert.Equal("Ollama · bu bilgisayarda kurulu", llama.Aciklama);

        Assert.Equal(new[] { SecimOgeleri.ModelEkleId, SecimOgeleri.YenileId }, ogeler.Where(o => o.Eylem).Select(o => o.Id));
        Assert.True(ogeler[2].AyiriciOncesi);
        Assert.Equal("F5", ogeler[3].Rozet);
    }

    [Fact]
    public void ModelOgeleri_BulutIcinSunucuYazarVeModelEkleYok()
    {
        var ogeler = SecimOgeleri.ModelOgeleri(new[] { "llama-3.1-8b-instant" }, new Dictionary<string, ModelAyrintisi>(),
            Array.Empty<YukluModel>(), bulut: true, sunucu: "api.groq.com");

        Assert.Equal("Bulut · api.groq.com", ogeler[0].Aciklama);
        Assert.Equal(Simgeler.Bulut, ogeler[0].Simge);
        Assert.DoesNotContain(ogeler, o => o.Id == SecimOgeleri.ModelEkleId);
        Assert.Contains(ogeler, o => o.Id == SecimOgeleri.BaglantiAyarlariId);
    }

    [Fact]
    public void ModelOgeleri_ListeBossaYalnizcaEylemlerVarAyiriciYok()
    {
        var ogeler = SecimOgeleri.ModelOgeleri(Array.Empty<string>(), Ayrintilar, Array.Empty<YukluModel>(), bulut: false);

        Assert.All(ogeler, o => Assert.True(o.Eylem));
        Assert.DoesNotContain(ogeler, o => o.AyiriciOncesi);
    }

    [Theory]
    [InlineData(100, 100, "yüklü · GPU")]
    [InlineData(100, 0, "yüklü · CPU")]
    [InlineData(100, 60, "yüklü · GPU %60")]
    public void YukluIpucu_GpuPayinaGore(long boyut, long vram, string beklenen)
    {
        Assert.Equal(beklenen, SecimOgeleri.YukluIpucu(new YukluModel("m", boyut, vram)));
        Assert.Null(SecimOgeleri.YukluIpucu(null));
    }

    [Fact]
    public void ModelEklemeIpucu_IndirmeKomutunuIcerir()
    {
        Assert.Contains("ollama pull qwen2.5:3b", SecimOgeleri.ModelEklemeIpucu("qwen2.5:3b"));
    }

    // ---------------------------------------------------------------- Menü ve buton (pencere açmadan)

    private static SeciciButonu RolSecicisi()
    {
        var secici = new SeciciButonu("Rol seç")
        {
            Ogeler = SecimOgeleri.PersonaOgeleri(PersonaKatalogu.Hazir, PersonaKatalogu.Ozel(null)),
            SeciliId = PersonaKatalogu.VarsayilanId
        };
        secici.Menu.Ogeler = secici.Ogeler;
        secici.Menu.SeciliId = secici.SeciliId;
        return secici;
    }

    [Fact]
    public void Menu_OkTuslariGezerUclardaDonerEnterSecer()
    {
        using var secici = RolSecicisi();
        var menu = secici.Menu;
        SecimOgesi? secilen = null;
        secici.Secildi += (_, oge) => secilen = oge;

        Assert.Equal(-1, menu.VurguluIndeks);
        Assert.True(menu.TusIsle(Keys.Down));
        Assert.Equal(0, menu.VurguluIndeks);
        menu.TusIsle(Keys.Up);
        Assert.Equal(menu.Ogeler.Count - 1, menu.VurguluIndeks); // baştan sona döner
        menu.TusIsle(Keys.Home);
        menu.TusIsle(Keys.Down);
        menu.TusIsle(Keys.Down);
        Assert.True(menu.TusIsle(Keys.Enter));

        Assert.Equal("kod-inceleyici", secilen?.Id);
        Assert.Equal("kod-inceleyici", secici.SeciliId);
        Assert.Equal("Kod İnceleyici", secici.Text);
    }

    [Fact]
    public void Menu_EylemSecilinceSecimDegismezEylemOlayiGelir()
    {
        using var secici = RolSecicisi();
        string? eylem = null;
        var secimOlayi = false;
        secici.EylemSecildi += (_, oge) => eylem = oge.Id;
        secici.Secildi += (_, _) => secimOlayi = true;

        secici.Menu.TusIsle(Keys.End);
        secici.Menu.TusIsle(Keys.Enter);

        Assert.Equal(SecimOgeleri.OzelDuzenleId, eylem);
        Assert.False(secimOlayi);
        Assert.Equal(PersonaKatalogu.VarsayilanId, secici.SeciliId);
    }

    [Fact]
    public void Menu_AyniSecenekYenidenSecilinceOlayGelmez_EscKapatmaIster()
    {
        using var secici = RolSecicisi();
        var olay = false;
        var kapat = false;
        secici.Secildi += (_, _) => olay = true;
        secici.Menu.KapatIstendi += (_, _) => kapat = true;

        secici.Menu.VurguluIndeks = 0; // zaten seçili olan "genel"
        secici.Menu.TusIsle(Keys.Enter);
        Assert.False(olay);

        Assert.True(secici.Menu.TusIsle(Keys.Escape));
        Assert.True(kapat);
    }

    [Fact]
    public void Buton_KoddanSecimOlayTetiklemez_PasifkenMenuAcilmaz()
    {
        using var secici = RolSecicisi();
        var olay = false;
        secici.Secildi += (_, _) => olay = true;

        secici.SeciliId = "ozetleyici";
        Assert.False(olay);
        Assert.Equal("Özetleyici", secici.Text);

        secici.Enabled = false;
        Assert.True(secici.TusIsle(Keys.Enter)); // tuş işlendi ama menü açılmadı
        Assert.False(secici.MenuAcik);
    }

    [Fact]
    public void Buton_SeciliOgeYoksaBosMetinGosterir_GenislikSinirlanir()
    {
        using var secici = new SeciciButonu("Model seç") { BosMetin = "Model yok" };
        Assert.Equal("Model yok", secici.Text);

        secici.Ogeler = new[] { new SecimOgesi("cok-uzun-bir-model-adi:70b-instruct-q4_K_M", "cok-uzun-bir-model-adi:70b-instruct-q4_K_M") };
        secici.SeciliId = secici.Ogeler[0].Id;
        secici.EnFazlaGenislik = 150;
        Assert.Equal(150, secici.Width);
    }

    [Fact]
    public void Menu_YuksekligiSinirliIcerikKaydirilir()
    {
        using var menu = new SecimMenusu { EnFazlaYukseklik = 200 };
        menu.Ogeler = Enumerable.Range(1, 20).Select(i => new SecimOgesi($"m{i}", $"model {i}", "açıklama")).ToList();

        Assert.True(menu.Height <= 200 * menu.DeviceDpi / 96 + 1);
        menu.TusIsle(Keys.End);
        // Son satır klavyeyle seçilince görünür alana kaydırılır: fareyle o satır bulunabilmeli.
        var son = menu.SatirAlanlari()[^1];
        Assert.Equal(19, menu.SatirBul(new Point(son.X + 5, menu.Height - 10)));
    }
}
