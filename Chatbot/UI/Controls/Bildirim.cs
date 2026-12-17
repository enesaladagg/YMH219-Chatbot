using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Chatbot.UI.Animasyonlar;

namespace Chatbot.UI.Controls;

/// <summary>Bildirimin simgesini ve simge rengini belirler.</summary>
internal enum BildirimTuru
{
    Bilgi,
    Basari,
    Hata
}

/// <summary>
/// Bildirimin nerede gösterileceğini söyleyen pencereler için: ana pencere bunu uygular ve
/// sohbet alanının ekran koordinatlarını verir; bildirim o alanın altında ortalanır.
/// </summary>
internal interface IBildirimAlani
{
    Rectangle BildirimAlani { get; }
}

/// <summary>
/// "Kopyalandı", "Sohbet kaydedildi" gibi kısa geri bildirimler için pencerenin altında ortada beliren,
/// ~2 saniye sonra kendiliğinden sönen küçük kutu ("toast").
/// <para>
/// Altındaki mesaj balonlarının üzerinde yarı saydam ve yumuşak gölgeli görünebilmesi için ayrı, kenarlıksız
/// bir pencere olarak açılır (Windows "katmanlı pencere"si: her pikselin saydamlığı ayrı). Odağı çalmaz,
/// fare tıklamalarını altındaki pencereye geçirir ve ana pencereye ait olduğu için onunla birlikte
/// küçülür/kapanır. Her ana pencere için tek bir bildirim vardır; yenisi gelince eskisinin yazısı değişir.
/// </para>
/// </summary>
[DesignerCategory("Code")]
internal sealed class Bildirim : Form
{
    private const int GirisSuresiMs = 180;
    private const int GorunmeSuresiMs = 2000;
    private const int CikisSuresiMs = 260;

    private static readonly ConditionalWeakTable<Form, Bildirim> Bildirimler = new();

    private readonly Form _sahip;
    // Bekleme süresi için ayrı, tek seferlik zamanlayıcı: 2 saniye boyunca 60 fps'lik animasyon zamanlayıcısı boşuna çalışmasın.
    private readonly System.Windows.Forms.Timer _bekleme = new() { Interval = GorunmeSuresiMs };
    private Bitmap? _goruntu;
    private Animasyon? _animasyon;
    private double _gorunurluk;

    private Bildirim(Form sahip)
    {
        _sahip = sahip;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        Owner = sahip;

        _bekleme.Tick += (_, _) =>
        {
            _bekleme.Stop();
            Gizle();
        };
        sahip.Move += SahipDegisti;
        sahip.Resize += SahipDegisti;
        sahip.FormClosed += (_, _) => Dispose();
    }

    /// <summary>Gösterilen yazı (testler için).</summary>
    public string Metin { get; private set; } = "";

    public BildirimTuru Tur { get; private set; }

    /// <summary>0: görünmez, 1: tam görünür.</summary>
    internal double Gorunurluk => _gorunurluk;

    /// <summary>Bildirimin çizilmiş hâli (ekran görüntüsü araçları için).</summary>
    internal Bitmap? Goruntu => _goruntu;

    /// <summary>Bildirimin ekrandaki sol üst köşesi.</summary>
    internal Point EkranKonumu => HedefKonum();

    /// <summary>
    /// <paramref name="kaynak"/> kontrolünün penceresinde bir bildirim gösterir. Pencere henüz ekranda
    /// değilse hiçbir şey yapmaz. Aynı pencerede açık bir bildirim varsa onun yerine geçer.
    /// </summary>
    public static Bildirim? Goster(Control kaynak, string metin, BildirimTuru tur = BildirimTuru.Basari)
    {
        var form = kaynak as Form ?? kaynak.FindForm();
        if (form is null || form.IsDisposed || !form.IsHandleCreated || !form.Visible) return null;
        var bildirim = Bildirimler.GetValue(form, f => new Bildirim(f));
        if (bildirim.IsDisposed) return null;
        bildirim.Yenile(metin, tur);
        return bildirim;
    }

    /// <summary>Etkinleştirmeden göster: yazı yazarken odak mesaj kutusunda kalsın.</summary>
    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            const int WS_EX_LAYERED = 0x00080000;
            const int WS_EX_TRANSPARENT = 0x00000020; // tıklamalar alttaki pencereye geçer
            const int WS_EX_TOOLWINDOW = 0x00000080;  // Alt+Tab listesinde görünmez
            const int WS_EX_NOACTIVATE = 0x08000000;
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            return cp;
        }
    }

    private int Px(float deger) => Tema.Px(_sahip, deger);

    private void Yenile(string metin, BildirimTuru tur)
    {
        Metin = metin;
        Tur = tur;
        _goruntu?.Dispose();
        _goruntu = Ciz();
        Size = _goruntu.Size;

        if (!Visible)
        {
            _gorunurluk = 0;
            _ = Handle;        // katmanlı pencerenin içeriği gösterilmeden önce verilir
            EkranaAktar();
            Show();
        }
        else
        {
            EkranaAktar();
        }

        // O anki görünürlükten tam görünüre (yarıda kalan çıkış animasyonu da buradan geri döner).
        _animasyon?.Durdur();
        var baslangic = _gorunurluk;
        _animasyon = Animator.Baslat(this, (int)(GirisSuresiMs * (1 - baslangic)), t =>
        {
            _gorunurluk = Yumusatma.Ara(baslangic, 1, t);
            EkranaAktar();
        });
        _bekleme.Stop();
        _bekleme.Start();
    }

    private void Gizle()
    {
        _animasyon?.Durdur();
        var baslangic = _gorunurluk;
        _animasyon = Animator.Baslat(this, CikisSuresiMs, t =>
        {
            _gorunurluk = Yumusatma.Ara(baslangic, 0, t);
            EkranaAktar();
        }, YumusatmaTuru.GirisCikisKare, bitti: Hide);
    }

    private void SahipDegisti(object? sender, EventArgs e)
    {
        if (!Visible) return;
        // Ana pencere simge durumuna küçülünce bildirim de hemen kaybolsun.
        if (_sahip.WindowState == FormWindowState.Minimized)
        {
            _bekleme.Stop();
            _animasyon?.Durdur();
            _gorunurluk = 0;
            Hide();
            return;
        }
        EkranaAktar();
    }

    /// <summary>Sohbet alanının (yoksa pencerenin) alt kenarının ortası; girişte biraz aşağıdan yukarı kayar.</summary>
    private Point HedefKonum()
    {
        var alan = _sahip is IBildirimAlani b ? b.BildirimAlani : _sahip.RectangleToScreen(_sahip.ClientRectangle);
        var boyut = _goruntu?.Size ?? Size.Empty;
        var kayma = (int)Math.Round((1 - _gorunurluk) * Px(8));
        return new Point(alan.X + (alan.Width - boyut.Width) / 2, alan.Bottom - boyut.Height - Px(Tema.Bosluk.L) + kayma);
    }

    // ---------------------------------------------------------------- Çizim

    /// <summary>Gölgeli, hap biçimli kutu; solda türüne göre simge, sağında yazı.</summary>
    private Bitmap Ciz()
    {
        var font = Tema.Kucuk;
        var simgeFontu = Tema.SimgeFontu(10F);
        var golge = Px(10);
        var yatay = Px(Tema.Bosluk.L);
        var aralik = Px(Tema.Bosluk.S);

        SizeF yaziBoyu, simgeBoyu;
        using (var olcum = Graphics.FromHwnd(IntPtr.Zero))
        {
            yaziBoyu = olcum.MeasureString(Metin, font, PointF.Empty, StringFormat.GenericTypographic);
            simgeBoyu = olcum.MeasureString(Simge, simgeFontu, PointF.Empty, StringFormat.GenericTypographic);
        }
        var kutuYuksekligi = (int)Math.Ceiling(Math.Max(yaziBoyu.Height, simgeBoyu.Height)) + 2 * Px(10);
        var kutuGenisligi = yatay + (int)Math.Ceiling(simgeBoyu.Width) + aralik + (int)Math.Ceiling(yaziBoyu.Width) + yatay;
        var bmp = new Bitmap(kutuGenisligi + 2 * golge, kutuYuksekligi + 2 * golge, System.Drawing.Imaging.PixelFormat.Format32bppArgb);

        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        // Saydam zemine ClearType ile yazılamaz (renkli kenarlar oluşur); gri tonlu yumuşatma kullanılır.
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        var kutu = new RectangleF(golge, golge, kutuGenisligi, kutuYuksekligi);

        // Yumuşak gölge: dışa doğru büyüyen, giderek saydamlaşan yuvarlak dikdörtgenler (2 px aşağı kaydırılmış).
        for (var i = golge; i > 0; i -= Math.Max(1, golge / 8))
        {
            var katman = RectangleF.Inflate(kutu, i, i);
            katman.Offset(0, Px(2));
            using var yol = Tema.Yuvarlak(katman, katman.Height / 2);
            using var firca = new SolidBrush(Color.FromArgb((int)(10 * (1 - (double)i / golge)) + 2, 0, 0, 0));
            g.FillPath(firca, yol);
        }

        using (var yol = Tema.Yuvarlak(kutu, kutu.Height / 2))
        {
            using var zemin = new SolidBrush(Tema.BildirimZemin);
            g.FillPath(zemin, yol);
        }

        var y = kutu.Y + (kutu.Height - yaziBoyu.Height) / 2;
        var x = kutu.X + yatay;
        using (var simgeFircasi = new SolidBrush(SimgeRengi()))
            g.DrawString(Simge, simgeFontu, simgeFircasi, x, kutu.Y + (kutu.Height - simgeBoyu.Height) / 2, StringFormat.GenericTypographic);
        x += simgeBoyu.Width + aralik;
        using (var yaziFircasi = new SolidBrush(Tema.BildirimYazi))
            g.DrawString(Metin, font, yaziFircasi, x, y, StringFormat.GenericTypographic);
        return bmp;
    }

    private string Simge => Tur switch
    {
        BildirimTuru.Basari => Simgeler.Onay,
        BildirimTuru.Hata => Simgeler.Hata,
        _ => Simgeler.Bilgi
    };

    /// <summary>Bildirim zemini temanın tersi tonda olduğu için simge rengi de karşı temanın renginden seçilir.</summary>
    private Color SimgeRengi()
    {
        var koyuZemin = !Tema.Koyu;
        return Tur switch
        {
            BildirimTuru.Basari => koyuZemin ? Color.FromArgb(0x51, 0xCF, 0x66) : Color.FromArgb(0x2F, 0x9E, 0x44),
            BildirimTuru.Hata => koyuZemin ? Color.FromArgb(0xFF, 0x6B, 0x6B) : Color.FromArgb(0xE0, 0x31, 0x31),
            _ => koyuZemin ? Color.FromArgb(0x91, 0xA7, 0xFF) : Color.FromArgb(0x3B, 0x5B, 0xDB)
        };
    }

    /// <summary>Resmi, o anki görünürlüğü (saydamlık) ve konumuyla katmanlı pencereye aktarır.</summary>
    private void EkranaAktar()
    {
        if (_goruntu is null || !IsHandleCreated || IsDisposed) return;
        var ekranDc = GetDC(IntPtr.Zero);
        var bellekDc = CreateCompatibleDC(ekranDc);
        var hBitmap = _goruntu.GetHbitmap(Color.FromArgb(0));
        var eski = SelectObject(bellekDc, hBitmap);
        try
        {
            var konum = HedefKonum();
            var boyut = new NativeBoyut(_goruntu.Width, _goruntu.Height);
            var kaynak = new NativeNokta(0, 0);
            var hedef = new NativeNokta(konum.X, konum.Y);
            var karisim = new KarisimFonksiyonu
            {
                BlendOp = 0, // AC_SRC_OVER
                SourceConstantAlpha = (byte)Math.Round(255 * Math.Clamp(_gorunurluk, 0, 1)),
                AlphaFormat = 1 // AC_SRC_ALPHA: resmin kendi piksel saydamlığı da kullanılır
            };
            UpdateLayeredWindow(Handle, ekranDc, ref hedef, ref boyut, bellekDc, ref kaynak, 0, ref karisim, 2 /* ULW_ALPHA */);
        }
        finally
        {
            SelectObject(bellekDc, eski);
            DeleteObject(hBitmap);
            DeleteDC(bellekDc);
            ReleaseDC(IntPtr.Zero, ekranDc);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _sahip.Move -= SahipDegisti;
            _sahip.Resize -= SahipDegisti;
            _bekleme.Dispose();
            _goruntu?.Dispose();
            _goruntu = null;
        }
        base.Dispose(disposing);
    }

    // ---------------------------------------------------------------- Windows API

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeNokta(int x, int y)
    {
        public int X = x;
        public int Y = y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeBoyut(int genislik, int yukseklik)
    {
        public int Genislik = genislik;
        public int Yukseklik = yukseklik;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct KarisimFonksiyonu
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref NativeNokta pptDst, ref NativeBoyut psize,
        IntPtr hdcSrc, ref NativeNokta pprSrc, int crKey, ref KarisimFonksiyonu pblend, int dwFlags);

    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hDC);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr hObject);
}
