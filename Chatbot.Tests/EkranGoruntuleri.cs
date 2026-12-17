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

            // Bağlantı bilgisi kartı: hapın altında açılmış hâli. Açılır pencere gerçekten gösterilmez (odak çalmasın);
            // ana pencerenin ve kartın görüntüleri ayrı alınıp kart hapın altına yerleştirilir.
            await Cagir(form, "BaglantiBilgisiniTazeleAsync");
            Cagir(form, "BaglantiKartiniGuncelle");
            await KartlaCek(form, hedef, "baglanti-bilgisi");

            // Rol seçimi: üst çubuktaki rol menüsü açık, imleç "Kod İnceleyici"nin üzerinde. Menü de gerçekten açılmaz;
            // içeriği ayrı çizilip butonun altına yerleştirilir.
            await MenuyleCek(form, hedef, "rol-secimi", "_personaSecici", vurgulu: 2);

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

            // Ayarlar: Bağlantı bölümü ("Bağlantıyı sına" sonucuyla) ve Model ve yanıtlar bölümü (model bilgisiyle).
            using var ayarPenceresi = (AyarlarFormu)Cagir(form, "AyarlarPenceresiOlustur", (object)null!);
            ayarPenceresi.StartPosition = FormStartPosition.Manual;
            ayarPenceresi.Location = new Point(-4000, -4000);
            ayarPenceresi.ShowInTaskbar = false;
            OdakAlmadanGoster(ayarPenceresi);
            ayarPenceresi.BolumAc(AyarBolumu.Baglanti);
            await ayarPenceresi.BaglantiyiSinaAsync();
            await Cek(ayarPenceresi, hedef, "ayarlar");
            ayarPenceresi.BolumAc(AyarBolumu.ModelVeYanitlar);
            await Task.Delay(2000); // model bilgisi Ollama'dan gelsin
            await Cek(ayarPenceresi, hedef, "ayarlar-model");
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

    /// <summary>Ana pencereyi, bağlantı kartı hapın hemen altında açıkmış gibi gölgesiyle birlikte kaydeder.</summary>
    private static async Task KartlaCek(MainForm form, string hedef, string ad)
    {
        await Task.Delay(800);
        form.PerformLayout();
        form.Refresh();
        var kart = (Control)Alan(form, "_baglantiKarti")!;
        var hap = (Control)Alan(form, "_durum")!;
        Tema.AgacaUygula(kart);

        using var bmp = PencereGoruntusu(form);
        using var kartBmp = new Bitmap(kart.Width, kart.Height);
        kart.DrawToBitmap(kartBmp, new Rectangle(Point.Empty, kart.Size));

        // Kartın sol üst köşesi: hapın 6 piksel altı (pencerenin kenarlığı dahil ekran koordinatlarına göre).
        var hapEkran = hap.PointToScreen(new Point(0, hap.Height + 6));
        var x = hapEkran.X - form.Left;
        var y = hapEkran.Y - form.Top;
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            for (var i = 8; i >= 1; i--)
            {
                using var golge = new SolidBrush(Color.FromArgb(6, 0, 0, 0));
                g.FillRectangle(golge, x - i + 3, y - i + 6, kart.Width + 2 * i, kart.Height + 2 * i);
            }
            g.DrawImage(kartBmp, x, y);
            using var kalem = new Pen(Tema.Cizgi);
            g.DrawRectangle(kalem, x - 1, y - 1, kart.Width + 1, kart.Height + 1);
        }
        bmp.Save(Path.Combine(hedef, ad + ".png"), ImageFormat.Png);
    }

    /// <summary>Ana pencereyi, seçici butonun menüsü altında açıkmış gibi (yuvarlak köşeli, gölgeli) kaydeder.</summary>
    private static async Task MenuyleCek(MainForm form, string hedef, string ad, string seciciAlani, int vurgulu)
    {
        await Task.Delay(500);
        var secici = (Chatbot.UI.Controls.SeciciButonu)Alan(form, seciciAlani)!;
        var menu = secici.Menu;
        Tema.AgacaUygula(menu);
        menu.Width = Math.Max(secici.Width, Tema.Px(secici, secici.MenuGenisligi));
        menu.Ogeler = secici.Ogeler;
        menu.SeciliId = secici.SeciliId;
        menu.VurguluIndeks = vurgulu;

        using var bmp = PencereGoruntusu(form);
        using var menuBmp = new Bitmap(menu.Width, menu.Height);
        menu.DrawToBitmap(menuBmp, new Rectangle(Point.Empty, menu.Size));
        var ekran = secici.PointToScreen(secici.MenuKonumu());
        var x = ekran.X - form.Left + 1;
        var y = ekran.Y - form.Top + 1;
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            for (var i = 10; i >= 1; i--)
            {
                using var golge = new SolidBrush(Color.FromArgb(5, 0, 0, 0));
                using var golgeYolu = Tema.Yuvarlak(new RectangleF(x - i + 1, y - i + 5, menu.Width + 2 * i, menu.Height + 2 * i), 8 + i);
                g.FillPath(golge, golgeYolu);
            }
            // Windows 11'in yuvarlak köşeli açılır penceresi gibi kırpılır ve ince kenarlıkla çevrilir.
            using var yol = Tema.Yuvarlak(new RectangleF(x - 1, y - 1, menu.Width + 2, menu.Height + 2), 8);
            g.SetClip(yol);
            g.DrawImage(menuBmp, x, y);
            g.ResetClip();
            using var kalem = new Pen(Tema.Cizgi);
            g.DrawPath(kalem, yol);
        }
        bmp.Save(Path.Combine(hedef, ad + ".png"), ImageFormat.Png);
    }

    private static Bitmap PencereGoruntusu(Form form)
    {
        var bmp = new Bitmap(form.Width, form.Height);
        using var g = Graphics.FromImage(bmp);
        var hdc = g.GetHdc();
        PrintWindow(form.Handle, hdc, PwRenderFullContent);
        g.ReleaseHdc(hdc);
        return bmp;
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
