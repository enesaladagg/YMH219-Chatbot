using System.Reflection;
using System.Runtime.InteropServices;
using Chatbot.Services;
using Chatbot.UI;
using Chatbot.UI.Controls;

namespace Chatbot.Tests;

/// <summary>
/// Kod paneli için gerileme testleri: ana pencere ekran dışında, odak almadan açılır; sahte bir sağlayıcı
/// yanıtı yavaşça akıtır. Hiçbir pencereye klavye/fare girdisi gönderilmez, yöntemler doğrudan çağrılır.
/// </summary>
public class KodPaneliGerilemeTestleri
{
    private static readonly string UzunKod = string.Join("\n", Enumerable.Range(1, 30).Select(i => $"satir_{i} = {i}"));
    private static readonly string Yanit = $"İşte kod:\n```python\n{UzunKod}\n```\nBitti.";

    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [Fact]
    public void YanitSurerkenKapatilipYenidenAcilanPanel_CanliKoduIzlemeyeDevamEder()
    {
        StaCalistir(async form =>
        {
            var saglayici = new SahteSaglayici { ParcaBoyu = 6, ParcaGecikmesi = TimeSpan.FromMilliseconds(15) }.YanitEkle(Yanit);
            SaglayiciyiDegistir(form, saglayici);
            var panel = (KodPaneli)Alan(form, "_kodPaneli")!;

            var gonderim = Gonder(form, "kod yaz");
            await BekleKi(() => panel.Acik && SatirSayisi(panel) >= 3);

            Cagir(form, "KodPaneliniKapat", true, false);   // kullanıcı × ile kapattı
            Assert.False(panel.Acik);
            Cagir(form, "KodPaneliniAcKapat");             // Ctrl+K ile yeniden açtı
            Assert.True(panel.Acik);
            var acildiginda = SatirSayisi(panel);

            // Yanıt bitmeden panelin büyümeye devam ettiği görülmeli (hata varken burada takılı kalıyordu).
            await BekleKi(() => SatirSayisi(panel) > acildiginda + 3);
            Assert.True((bool)Alan(form, "_bekliyor")!, "Yanıt bu noktada hâlâ sürmeliydi.");
            await gonderim;
            Assert.Equal(30, SatirSayisi(panel));
        });
    }

    [Fact]
    public void YanitSurerkenKapatilanPanel_KendiligindenYenidenAcilmaz()
    {
        StaCalistir(async form =>
        {
            var saglayici = new SahteSaglayici { ParcaBoyu = 6, ParcaGecikmesi = TimeSpan.FromMilliseconds(10) }.YanitEkle(Yanit);
            SaglayiciyiDegistir(form, saglayici);
            var panel = (KodPaneli)Alan(form, "_kodPaneli")!;

            var gonderim = Gonder(form, "kod yaz");
            await BekleKi(() => panel.Acik);
            Cagir(form, "KodPaneliniKapat", true, false);
            await gonderim;

            Assert.False(panel.Acik);
        });
    }

    [Fact]
    public void KodPaneliButonlari_TiklanincaOdakAlmaz()
    {
        using var panel = new KodPaneli();
        var butonlar = TumKontroller(panel).OfType<AnimasyonluButon>().ToList();

        Assert.NotEmpty(butonlar);
        Assert.All(butonlar, b => Assert.True(b.OdakAlmaz));
        Assert.All(butonlar, b => Assert.False(b.TabStop));
    }

    [Fact]
    public void OdakAlmaz_KapatilincaButonYenidenSecilebilir()
    {
        using var buton = new AnimasyonluButon(ButonTuru.Ikincil, "Deneme") { OdakAlmaz = true };
        Assert.True(buton.OdakAlmaz);
        buton.OdakAlmaz = false;
        Assert.False(buton.OdakAlmaz);
        Assert.True(buton.TabStop);
    }

    // ---------------------------------------------------------------- Yardımcılar

    private static IEnumerable<Control> TumKontroller(Control kok) =>
        kok.Controls.Cast<Control>().SelectMany(c => TumKontroller(c).Prepend(c));

    private static int SatirSayisi(KodPaneli panel) =>
        panel.Gosterilen is { } blok ? blok.Kod.Split('\n').Length : 0;

    private static async Task BekleKi(Func<bool> kosul, int zamanAsimiMs = 8000)
    {
        var bitis = Environment.TickCount64 + zamanAsimiMs;
        while (!kosul())
        {
            if (Environment.TickCount64 > bitis) throw new TimeoutException("Beklenen durum oluşmadı.");
            await Task.Delay(10);
        }
    }

    private static Task Gonder(MainForm form, string metin)
    {
        var girdi = Alan(form, "_girdi")!;
        ((TextBox)girdi.GetType().GetProperty("Kutu")!.GetValue(girdi)!).Text = metin;
        return (Task)Cagir(form, "GirdiyiIsleAsync")!;
    }

    private static void SaglayiciyiDegistir(MainForm form, SahteSaglayici saglayici)
    {
        var servis = (ChatServisi)Alan(form, "_servis")!;
        servis.Saglayici = saglayici;
        servis.Model = "sahte-model";
        typeof(MainForm).GetField("_saglayici", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(form, saglayici);
    }

    private static object? Alan(object nesne, string ad) =>
        nesne.GetType().GetField(ad, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(nesne);

    private static object? Cagir(object nesne, string ad, params object[] arg) =>
        nesne.GetType().GetMethod(ad, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(nesne, arg);

    /// <summary>Senaryoyu STA iş parçacığında, ileti döngüsü çalışırken yürütür.</summary>
    private static void StaCalistir(Func<MainForm, Task> senaryo)
    {
        Exception? hata = null;
        var is_ = new Thread(() =>
        {
            using var klasor = new GeciciKlasor();
            using var form = new MainForm(klasor.Klasor)
            {
                StartPosition = FormStartPosition.Manual,
                Location = new Point(-4000, -4000),
                ShowInTaskbar = false,
                OnayIste = (_, _) => true
            };
            _ = form.Handle;
            ShowWindow(form.Handle, 8); // SW_SHOWNA: göster ama odak alma
            var baslatici = new System.Windows.Forms.Timer { Interval = 50 };
            baslatici.Tick += async (_, _) =>
            {
                baslatici.Stop();
                try { await senaryo(form); }
                catch (Exception e) { hata = e; }
                finally { Application.ExitThread(); }
            };
            baslatici.Start();
            Application.Run();
        });
        is_.SetApartmentState(ApartmentState.STA);
        is_.Start();
        is_.Join();
        if (hata is TargetInvocationException { InnerException: { } ic }) hata = ic;
        if (hata is not null) throw new Xunit.Sdk.XunitException("Senaryo başarısız: " + hata);
    }
}
