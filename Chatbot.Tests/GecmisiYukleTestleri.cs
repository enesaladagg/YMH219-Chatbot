using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot.Tests;

public class GecmisiYukleTestleri
{
    private static readonly Mesaj[] KayitliMesajlar =
    {
        Mesaj.Kullanici("Benim adım Ayşe."),
        Mesaj.Asistan("Memnun oldum Ayşe.") with { Kesildi = true }
    };

    [Fact]
    public async Task GecmisiYukle_MesajlariYerlestirirVeSonrakiIstekteGonderir()
    {
        var saglayici = new SahteSaglayici();
        var servis = new ChatServisi(saglayici, "llama3");
        await servis.GonderAsync("Eski sohbet");

        servis.GecmisiYukle(KayitliMesajlar);
        Assert.Equal(KayitliMesajlar, servis.Gecmis);

        await servis.GonderAsync("Adım neydi?");
        Assert.Equal(
            new[] { "Benim adım Ayşe.", "Memnun oldum Ayşe.", "Adım neydi?" },
            saglayici.AlinanIstekler[^1].Mesajlar.Select(m => m.Icerik));
    }

    [Fact]
    public void GecmisiYukle_GecmisDegistiTetikler()
    {
        var servis = new ChatServisi(new SahteSaglayici(), "llama3");
        var sayac = 0;
        servis.GecmisDegisti += (_, _) => sayac++;

        servis.GecmisiYukle(KayitliMesajlar);

        Assert.Equal(1, sayac);
    }

    [Fact]
    public void GecmisiYukle_BosListeGecmisiTemizler()
    {
        var servis = new ChatServisi(new SahteSaglayici(), "llama3");
        servis.GecmisiYukle(KayitliMesajlar);

        servis.GecmisiYukle(Array.Empty<Mesaj>());

        Assert.Empty(servis.Gecmis);
    }

    [Fact]
    public void GecmisiYukle_SistemMesajiniReddederVeGecmisiBozmaz()
    {
        var servis = new ChatServisi(new SahteSaglayici(), "llama3");
        servis.GecmisiYukle(KayitliMesajlar);

        Assert.Throws<ArgumentException>(() =>
            servis.GecmisiYukle(new[] { Mesaj.Kullanici("Selam"), Mesaj.Sistem("Gizli talimat") }));
        Assert.Throws<ArgumentException>(() =>
            servis.GecmisiYukle(new[] { new Mesaj((MesajRolu)9, "x", DateTime.Now) }));
        Assert.Throws<ArgumentException>(() =>
            servis.GecmisiYukle(new Mesaj[] { null! }));

        Assert.Equal(KayitliMesajlar, servis.Gecmis);
    }

    [Fact]
    public void GecmisiYukle_NullListeHataVerir()
    {
        var servis = new ChatServisi(new SahteSaglayici(), "llama3");
        Assert.Throws<ArgumentNullException>(() => servis.GecmisiYukle(null!));
    }

    [Fact]
    public async Task GecmisiYukle_MesgulkenEngellenir()
    {
        var saglayici = new SahteSaglayici { Gecikme = TimeSpan.FromMilliseconds(300) };
        var servis = new ChatServisi(saglayici, "llama3");

        var gonderim = servis.GonderAsync("Bekle");
        Assert.Throws<InvalidOperationException>(() => servis.GecmisiYukle(KayitliMesajlar));
        await gonderim;

        Assert.Equal(new[] { "Bekle", "Varsayılan yanıt" }, servis.Gecmis.Select(m => m.Icerik));
    }

    [Fact]
    public void GecmisiYukle_VerilenListeyiKopyalar()
    {
        var liste = KayitliMesajlar.ToList();
        var servis = new ChatServisi(new SahteSaglayici(), "llama3");

        servis.GecmisiYukle(liste);
        liste.Clear();

        Assert.Equal(2, servis.Gecmis.Count);
    }
}
