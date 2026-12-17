using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Drawing;
using Chatbot.Models;
using Chatbot.Services;
using Chatbot.UI;
using Chatbot.UI.Dialogs;

namespace Chatbot.Tests;

/// <summary>
/// README'deki ekran görüntülerini gerçek Ollama modeliyle üretir. Normal test çalıştırmasında hiçbir şey yapmaz;
/// yalnızca EKRAN_GORUNTUSU=1 ortam değişkeniyle çalışır:
/// <code>$env:EKRAN_GORUNTUSU=1; dotnet test --filter EkranGoruntuleri</code>
/// Geçici bir veri klasörü kullanır, kullanıcının kendi sohbetlerine dokunmaz. Pencereler ekran dışında,
/// odak almadan açılır ve hiçbir pencereye klavye/fare girdisi gönderilmez.
/// </summary>
public class EkranGoruntuleri
{
    [Fact]
    public void ReadmeGoruntuleriniUret()
    {
        if (Environment.GetEnvironmentVariable("EKRAN_GORUNTUSU") != "1") return;

        var hedef = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "docs", "screenshots"));
        Directory.CreateDirectory(hedef);
        Exception? hata = null;

        var is_ = new Thread(() =>
        {
            using var klasor = new GeciciKlasor();
            try { Calistir(new UygulamaKlasoru(klasor.Yol), hedef); }
            catch (Exception e) { hata = e; }
        });
        is_.SetApartmentState(ApartmentState.STA);
        is_.Start();
        is_.Join();
        if (hata is not null) throw new Exception("Ekran görüntüsü üretilemedi", hata);
    }

    private static void Calistir(UygulamaKlasoru klasor, string hedef)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using var form = new MainForm(klasor)
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-4000, -4000),
            ClientSize = new Size(1280, 780),
            ShowInTaskbar = false,
            OnayIste = (_, _) => true
        };
        Exception? hata = null;

        async Task Senaryo()
        {
            await Cagir(form, "ModelleriYukleAsync");
            Cagir(form, "PersonaSec", "genel", true, true);

            // Boş sohbet: karşılama ve (sabit tohumla seçilen) öneri çipleri.
            var sohbet = Alan(form, "_sohbet")!;
            sohbet.GetType().GetProperty("Rastgele", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(sohbet, new Random(2));
            Cagir(sohbet, "CipleriKaristir");
            await Cek(form, hedef, "bos-ekran");

            // Kod + açıklama isteyen genel bir soru. Yanıt akarken kod paneli kendiliğinden açılır ve kod canlı büyür;
            // bu an "kod-paneli" olarak yakalanır.
            SetGirdi(form, "Python'da bir listedeki tekrar eden elemanları kaldıran bir fonksiyon yaz ve kısaca açıkla.");
            var ilkYanit = (Task)Cagir(form, "GirdiyiIsleAsync");
            await KodYazilirkenBekle(form, ilkYanit);
            await Cek(form, hedef, "kod-paneli");
            await ilkYanit;

            // Bağlamı gösteren ikinci soru: "bu fonksiyon" önceki yanıta atıf yapar.
            await Gonder(form, "Bu fonksiyonu elemanların ilk görülme sırasını koruyacak şekilde daha kısa yazabilir misin?");
            UsteKaydir(form);
            await Cek(form, hedef, "sohbet-acik-tema");

            form.TemayiDegistir(true);
            UsteKaydir(form);
            await Cek(form, hedef, "sohbet-koyu-tema");
            form.TemayiDegistir(false);

            Cagir(form, "YeniSohbet");
            Cagir(form, "PersonaSec", "genel", true, true);
            await Gonder(form, "/yardim");
            await Gonder(form, "/rol ozetleyici");
            await Gonder(form, "/temzle");
            await Cek(form, hedef, "komutlar");

            using var ayarPenceresi = new AyarlarFormu(AyarlariAl(form))
            {
                StartPosition = FormStartPosition.Manual,
                Location = new Point(-4000, -4000),
                ShowInTaskbar = false
            };
            OdakAlmadanGoster(ayarPenceresi);
            await Cek(ayarPenceresi, hedef, "ayarlar");
            ayarPenceresi.Close();

            // Bağlantı hatası: Ollama adresi kasıtlı olarak kapalı bir porta çevrilir.
            var ayarlar = AyarlariAl(form).Kopya();
            ayarlar.OllamaAdresi = "http://localhost:9";
            form.AyarlariUygula(ayarlar);
            Cagir(form, "SaglayiciyiYenile");
            Cagir(form, "YeniSohbet");
            SetGirdi(form, "Merhaba, orada mısın?");
            await Cagir(form, "GirdiyiIsleAsync");
            await Cek(form, hedef, "baglanti-hatasi");
        }

        var baslatici = new System.Windows.Forms.Timer { Interval = 100 };
        baslatici.Tick += async (_, _) =>
        {
            baslatici.Stop();
            try { await Senaryo(); }
            catch (Exception e) { hata = e; }
            finally { Application.ExitThread(); }
        };
        OdakAlmadanGoster(form);
        baslatici.Start();
        Application.Run();
        if (hata is not null) throw hata;
    }

    private static async Task Gonder(MainForm form, string metin)
    {
        SetGirdi(form, metin);
        await Cagir(form, "GirdiyiIsleAsync");
    }

    /// <summary>Kod paneli açılıp içinde birkaç satır kod görünene kadar (en fazla yanıt bitene kadar) bekler.</summary>
    private static async Task KodYazilirkenBekle(MainForm form, Task yanit)
    {
        var panel = Alan(form, "_kodPaneli")!;
        var govde = panel.GetType().GetProperty("Govde", BindingFlags.Instance | BindingFlags.NonPublic)!;
        for (var i = 0; i < 600 && !yanit.IsCompleted; i++)
        {
            var acik = (bool)panel.GetType().GetProperty("Acik")!.GetValue(panel)!;
            var satir = (int)govde.PropertyType.GetProperty("SatirSayisi")!.GetValue(govde.GetValue(panel))!;
            if (acik && satir >= 4) return;
            await Task.Delay(50);
        }
    }

    private static void UsteKaydir(MainForm form)
    {
        var panel = (Panel)Alan(form, "_sohbet")!;
        panel.AutoScrollPosition = Point.Empty;
    }

    private static void SetGirdi(MainForm form, string metin)
    {
        var girdi = Alan(form, "_girdi")!;
        var kutu = (TextBox)girdi.GetType().GetProperty("Kutu")!.GetValue(girdi)!;
        kutu.Text = metin;
    }

    private static Ayarlar AyarlariAl(MainForm form) => (Ayarlar)Alan(form, "_ayarlar")!;

    private static object? Alan(object nesne, string ad) =>
        nesne.GetType().GetField(ad, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(nesne);

    private static dynamic Cagir(object nesne, string ad, params object[] arg)
    {
        var yontem = nesne.GetType().GetMethod(ad, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            ?? throw new MissingMethodException(ad);
        return yontem.Invoke(nesne, arg) ?? Task.CompletedTask;
    }

    // ------------------------------------------------------------ Pencere yakalama

    private const int SwShowNa = 8;           // göster ama etkinleştirme (odak çalma)
    private const uint PwRenderFullContent = 2;

    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint flags);

    private static void OdakAlmadanGoster(Form form)
    {
        _ = form.Handle;
        ShowWindow(form.Handle, SwShowNa);
    }

    private static async Task Cek(Form form, string hedef, string ad)
    {
        // Akış zamanlayıcısının son parçayı yazması ve düzenin oturması için kısa bekleme.
        await Task.Delay(800);
        form.PerformLayout();
        form.Refresh();
        using var bmp = new Bitmap(form.Width, form.Height);
        using (var g = Graphics.FromImage(bmp))
        {
            var hdc = g.GetHdc();
            PrintWindow(form.Handle, hdc, PwRenderFullContent);
            g.ReleaseHdc(hdc);
        }
        bmp.Save(Path.Combine(hedef, ad + ".png"), ImageFormat.Png);
    }
}
