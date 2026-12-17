using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Chatbot.UI.Animasyonlar;

namespace Chatbot.UI.Controls;

/// <summary>
/// Alttaki mesaj yazma alanı: yuvarlak çerçeveli kutu ("composer"), kutunun içinde sağ altta Gönder/Durdur butonu
/// ve altında küçük bir durum satırı (model · rol · bağlam). Uzun metinde durum satırında karakter sayısı görünür. Enter gönderir, Shift+Enter yeni satır ekler.
/// Yanıt beklenirken buton "Durdur"a dönüşür.
/// </summary>
internal sealed class GirdiAlani : Panel, ITemaUyumlu
{
    private readonly Panel _cerceve = new() { Dock = DockStyle.Fill };
    private readonly GonderButonu _buton = new();
    private readonly Label _durum = new() { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly Label _sayac = new() { Dock = DockStyle.Right, AutoSize = true, TextAlign = ContentAlignment.MiddleRight, Visible = false };
    private readonly Panel _butonSutunu = new() { Dock = DockStyle.Right };
    private readonly AnimasyonluButon _yardim = new(ButonTuru.KucukSimge, "Kısayollar", Simgeler.Klavye) { Dock = DockStyle.Right, TabStop = false };
    private readonly ToolTip _ipucu = new() { AutoPopDelay = 20000, InitialDelay = 200 };
    private readonly AnimasyonluDeger _odak;
    private bool _bekliyor;

    public const string KisayolMetni =
        "Enter: gönder\n" +
        "Shift+Enter: yeni satır\n" +
        "Esc: yanıtı durdur / kod panelini kapat\n" +
        "Ctrl+N: yeni sohbet\n" +
        "Ctrl+L: sohbeti temizle\n" +
        "Ctrl+T: açık/koyu tema\n" +
        "Ctrl+F: sohbetlerde ara\n" +
        "Ctrl+B: sohbetler panelini aç/kapat\n" +
        "Ctrl+K: kod panelini aç/kapat\n" +
        "F5: bağlantıyı yenile\n" +
        "Ctrl+,: ayarlar\n" +
        "/yardim: komut listesi";

    public GirdiAlani()
    {
        Dock = DockStyle.Bottom;
        Height = Tema.Px(this, 124);
        Padding = new Padding(Tema.Px(this, Tema.Bosluk.XL), Tema.Px(this, Tema.Bosluk.M), Tema.Px(this, Tema.Bosluk.XL), Tema.Px(this, Tema.Bosluk.XS));
        Tema.Rol(this, TemaRolu.Yuzey);

        // Kenarlıksız TextBox'ı yuvarlak köşeli, çizgili bir çerçevenin içine koyuyoruz.
        _cerceve.Padding = new Padding(Tema.Px(this, Tema.Bosluk.M + 2), Tema.Px(this, 10), Tema.Px(this, 8), Tema.Px(this, 8));
        _cerceve.Paint += (_, e) => CerceveCiz(e.Graphics);
        _cerceve.Resize += (_, _) => _cerceve.Invalidate();
        _cerceve.Click += (_, _) => Kutu.Focus();

        Kutu.Multiline = true;
        Kutu.AcceptsReturn = true; // Shift+Enter yeni satır ekleyebilsin.
        Kutu.WordWrap = true;
        Kutu.ScrollBars = ScrollBars.Vertical;
        Kutu.BorderStyle = BorderStyle.None;
        Kutu.Dock = DockStyle.Fill;
        Kutu.Font = Tema.Govde;
        Kutu.PlaceholderText = "Mesajınızı yazın… (/yardim ile komutlar)";
        _cerceve.Controls.Add(Kutu);

        // Buton kutunun içinde, sağ alt köşededir; çok satırlı yazarken de kutunun alt kenarıyla hizalı kalır.
        _buton.Dock = DockStyle.Bottom;
        _buton.Height = Tema.Px(this, 36);
        _ipucu.SetToolTip(_buton, "Gönder (Enter) · Yanıt yazılırken: durdur (Esc)");
        _butonSutunu.Width = Tema.Px(this, 112);
        _butonSutunu.Padding = new Padding(Tema.Px(this, Tema.Bosluk.S), 0, 0, 0);
        _butonSutunu.Controls.Add(_buton);
        _cerceve.Controls.Add(_butonSutunu);

        _durum.Font = Tema.CokKucuk;
        Tema.Rol(_durum, TemaRolu.SolukYazi);
        _sayac.Font = Tema.CokKucuk;
        Tema.Rol(_sayac, TemaRolu.SolukYazi);
        // Küçük "klavye" butonu: üzerine gelince (veya tıklanınca) bütün kısayollar listelenir.
        _yardim.Width = TextRenderer.MeasureText(_yardim.Text, Tema.CokKucuk).Width + Tema.Px(this, 30);
        _yardim.AccessibleName = "Klavye kısayolları";
        _yardim.Click += (_, _) => _ipucu.Show(KisayolMetni, _yardim, 0, _yardim.Height, 8000);
        _ipucu.SetToolTip(_yardim, KisayolMetni);
        var durumSatiri = new Panel { Dock = DockStyle.Bottom, Height = Tema.Px(this, 22) };
        durumSatiri.Controls.Add(_durum);
        durumSatiri.Controls.Add(_yardim);
        durumSatiri.Controls.Add(_sayac);

        Controls.Add(_cerceve);
        Controls.Add(durumSatiri);

        _buton.Click += (_, _) => (_bekliyor ? DurdurIstendi : GonderIstendi)?.Invoke(this, EventArgs.Empty);
        Kutu.TextChanged += (_, _) =>
        {
            ButonuGuncelle();
            KaydirmaCubugunuGuncelle();
            SayaciGuncelle();
        };
        Kutu.Resize += (_, _) => KaydirmaCubugunuGuncelle();
        Kutu.HandleCreated += (_, _) => KaydirmaCubugunuGuncelle();
        Kutu.KeyDown += Kutu_KeyDown;
        // Çerçevenin kenar rengi odakla değişir; geçiş kısa bir animasyonla yapılır.
        _odak = new AnimasyonluDeger(_cerceve, AnimasyonluButon.UzerindeSuresiMs);
        Kutu.GotFocus += (_, _) => _odak.Hedefle(1);
        Kutu.LostFocus += (_, _) => _odak.Hedefle(0);

        TemaUygula();
        ButonuGuncelle();
    }

    /// <summary>Kullanıcının yazdığı metin kutusu.</summary>
    public TextBox Kutu { get; } = new();

    /// <summary>Gönder/Durdur butonu (testler için).</summary>
    public GonderButonu Buton => _buton;

    /// <summary>Enter'a veya Gönder'e basıldı (yanıt beklenmiyorken).</summary>
    public event EventHandler? GonderIstendi;

    /// <summary>Yanıt beklenirken Durdur'a basıldı.</summary>
    public event EventHandler? DurdurIstendi;

    /// <summary>Yanıt bekleniyor mu? true iken buton "Durdur" olur ve her zaman tıklanabilir.</summary>
    public bool Bekliyor
    {
        get => _bekliyor;
        set
        {
            _bekliyor = value;
            _buton.DurdurModu = value;
            ButonuGuncelle();
        }
    }

    /// <summary>Kutunun altındaki küçük durum yazısı.</summary>
    public string DurumMetni
    {
        get => _durum.Text;
        set
        {
            _durum.Text = value;
            _ipucu.SetToolTip(_durum, value);
        }
    }

    /// <summary>Gönderilemeyen metni kutuya geri koyar; kullanıcı bu arada yeni bir şey yazdıysa silinmez.</summary>
    public void MetniGeriKoy(string metin)
    {
        Kutu.Text = string.IsNullOrEmpty(Kutu.Text) ? metin : metin + Environment.NewLine + Kutu.Text;
        Kutu.SelectionStart = Kutu.TextLength;
    }

    public void TemaUygula()
    {
        _cerceve.BackColor = Tema.Yuzey;
        _butonSutunu.BackColor = Tema.GirdiZemin;
        Kutu.BackColor = Tema.GirdiZemin;
        Kutu.ForeColor = Tema.Yazi;
        _cerceve.Invalidate();
    }

    /// <summary>Bu uzunluktan sonra durum satırında karakter sayısı gösterilir.</summary>
    public const int SayacEsigi = 200;

    /// <summary>Uzun metinde "1.234 karakter" yazar; kısa metinde gizlenir (kalabalık yapmasın).</summary>
    private void SayaciGuncelle()
    {
        var uzunluk = Kutu.TextLength;
        _sayac.Visible = uzunluk >= SayacEsigi;
        if (_sayac.Visible) _sayac.Text = $"{uzunluk.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("tr-TR"))} karakter  ·  ";
    }

    /// <summary>Karakter sayacı görünüyor mu ve ne yazıyor? (testler için)</summary>
    internal string? SayacMetni => _sayac.Visible ? _sayac.Text : null;

    private void ButonuGuncelle() => _buton.Enabled = _bekliyor || !string.IsNullOrWhiteSpace(Kutu.Text);

    /// <summary>Kaydırma çubuğu yalnızca metin kutuya sığmadığında görünür (boş kutuda gri çubuk olmasın).</summary>
    private void KaydirmaCubugunuGuncelle()
    {
        if (!Kutu.IsHandleCreated) return;
        var satirYuksekligi = Math.Max(1, TextRenderer.MeasureText("Ağ", Kutu.Font).Height);
        var satirSayisi = Kutu.TextLength == 0 ? 1 : Kutu.GetLineFromCharIndex(Kutu.TextLength) + 1;
        ShowScrollBar(Kutu.Handle, SB_VERT, satirSayisi * satirYuksekligi > Kutu.ClientSize.Height);
    }

    private const int SB_VERT = 1;

    [DllImport("user32.dll")]
    private static extern bool ShowScrollBar(IntPtr hWnd, int wBar, bool bShow);

    private void Kutu_KeyDown(object? sender, KeyEventArgs e)
    {
        // Enter gönderir, Shift+Enter normal şekilde yeni satır ekler.
        if (e.KeyCode != Keys.Enter || e.Shift) return;
        e.SuppressKeyPress = true; // "ding" sesini ve fazladan satırı engeller
        if (!_bekliyor) GonderIstendi?.Invoke(this, EventArgs.Empty);
    }

    private void CerceveCiz(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var alan = new RectangleF(0.5f, 0.5f, _cerceve.Width - 1.5f, _cerceve.Height - 1.5f);
        using var yol = Tema.Yuvarlak(alan, Tema.Px(this, Tema.Yaricap.Orta + 2));
        using var firca = new SolidBrush(Tema.GirdiZemin);
        using var kalem = new Pen(Yumusatma.RenkAra(Tema.Cizgi, Tema.Vurgu, _odak.Deger));
        g.FillPath(firca, yol);
        g.DrawPath(kalem, yol);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _ipucu.Dispose();
        base.Dispose(disposing);
    }
}
