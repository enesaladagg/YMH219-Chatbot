using System.Drawing.Drawing2D;
using Chatbot.UI.Animasyonlar;

namespace Chatbot.UI.Controls;

/// <summary>
/// Sohbetler panelinin üstündeki arama kutusu: solda büyüteç simgesi, ortada kenarlıksız metin kutusu,
/// sağda metin varken görünen "×" (temizle) işareti. Yuvarlak çerçeveyi kendisi çizer.
/// Her harfte arama yapılmasın diye kullanıcı yazmayı bıraktıktan kısa süre sonra (250 ms)
/// <see cref="AramaDegisti"/> olayını yayınlar ("debounce"). Esc veya "×" kutuyu hemen temizler.
/// </summary>
internal sealed class AramaKutusu : Panel, ITemaUyumlu
{
    public const int BeklemeSuresiMs = 250;

    private const string BuyutecSimgesi = "\uE721"; // Segoe MDL2 "Search"
    private const string TemizleSimgesi = "\uE711"; // Segoe MDL2 "Cancel" (×)
    private static readonly Font SimgeYaziTipi = new("Segoe MDL2 Assets", 8.25F);

    private readonly Label _buyutec = new() { Text = BuyutecSimgesi, TextAlign = ContentAlignment.MiddleCenter };
    private readonly Label _temizle = new() { Text = TemizleSimgesi, TextAlign = ContentAlignment.MiddleCenter, Cursor = Cursors.Hand, Visible = false };
    private readonly System.Windows.Forms.Timer _bekleme = new() { Interval = BeklemeSuresiMs };
    private readonly AnimasyonluDeger _odak;

    public AramaKutusu()
    {
        Height = Tema.Px(this, 34);
        DoubleBuffered = true;

        Kutu.BorderStyle = BorderStyle.None;
        Kutu.Font = Tema.Kucuk;
        Kutu.PlaceholderText = "Sohbetlerde ara…";
        _buyutec.Font = SimgeYaziTipi;
        _temizle.Font = SimgeYaziTipi;
        Controls.Add(Kutu);
        Controls.Add(_buyutec);
        Controls.Add(_temizle);

        Kutu.TextChanged += (_, _) =>
        {
            _temizle.Visible = Kutu.TextLength > 0;
            // Her harfte zamanlayıcı baştan başlar; yazma durunca bir kez arama yapılır.
            _bekleme.Stop();
            _bekleme.Start();
        };
        _bekleme.Tick += (_, _) =>
        {
            _bekleme.Stop();
            AramaDegisti?.Invoke(this, EventArgs.Empty);
        };
        Kutu.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Escape || Kutu.TextLength == 0) return;
            e.SuppressKeyPress = true; // "ding" sesini engeller
            Temizle();
        };
        _temizle.Click += (_, _) =>
        {
            Temizle();
            Kutu.Focus();
        };
        _temizle.MouseEnter += (_, _) => _temizle.ForeColor = Tema.Yazi;
        _temizle.MouseLeave += (_, _) => _temizle.ForeColor = Tema.Soluk;
        _buyutec.Click += (_, _) => Kutu.Focus();
        Click += (_, _) => Kutu.Focus();

        // Çerçevenin kenar rengi odakla değişir; geçiş kısa bir animasyonla yapılır.
        _odak = new AnimasyonluDeger(this, AnimasyonluButon.UzerindeSuresiMs);
        Kutu.GotFocus += (_, _) => _odak.Hedefle(1);
        Kutu.LostFocus += (_, _) => _odak.Hedefle(0);

        TemaUygula();
    }

    /// <summary>Aramanın yazıldığı metin kutusu.</summary>
    public TextBox Kutu { get; } = new();

    /// <summary>Aranan metin (baştaki/sondaki boşluklar olmadan).</summary>
    public string Metin => Kutu.Text.Trim();

    /// <summary>Kullanıcı yazmayı bıraktı (veya kutu temizlendi); liste yeniden süzülmeli.</summary>
    public event EventHandler? AramaDegisti;

    /// <summary>Kutuyu boşaltır ve beklemeden tüm sohbetlerin gösterilmesini sağlar.</summary>
    public void Temizle()
    {
        Kutu.Clear();
        _bekleme.Stop();
        AramaDegisti?.Invoke(this, EventArgs.Empty);
    }

    public void TemaUygula()
    {
        // Yuvarlak köşelerin dışı yan panelin rengini alır; içi, paneldeki butonlar gibi yüzey rengindedir.
        BackColor = Tema.YanPanel;
        Kutu.BackColor = Tema.Yuzey;
        Kutu.ForeColor = Tema.Yazi;
        _buyutec.BackColor = Tema.Yuzey;
        _buyutec.ForeColor = Tema.Soluk;
        _temizle.BackColor = Tema.Yuzey;
        _temizle.ForeColor = Tema.Soluk;
        Invalidate();
    }

    /// <summary>
    /// Tek satırlık TextBox yüksekliğini yazı tipine göre kendisi seçer; dikeyde ortalamak için
    /// simge, kutu ve "×" konumları elle hesaplanır.
    /// </summary>
    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        var simge = Tema.Px(this, 30);
        var kenar = Tema.Px(this, 2);
        _buyutec.Bounds = new Rectangle(kenar, kenar, simge, Height - 2 * kenar);
        _temizle.Bounds = new Rectangle(Width - simge - kenar, kenar, simge, Height - 2 * kenar);
        var sag = _temizle.Visible ? _temizle.Left : Width - Tema.Px(this, 10);
        Kutu.Bounds = new Rectangle(_buyutec.Right, (Height - Kutu.Height) / 2, Math.Max(0, sag - _buyutec.Right), Kutu.Height);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var alan = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var yol = Tema.Yuvarlak(alan, Tema.Px(this, Tema.Yaricap.Orta));
        using var firca = new SolidBrush(Tema.Yuzey);
        using var kalem = new Pen(Yumusatma.RenkAra(Tema.Cizgi, Tema.Vurgu, _odak.Deger));
        e.Graphics.FillPath(firca, yol);
        e.Graphics.DrawPath(kalem, yol);
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _bekleme.Dispose();
        base.Dispose(disposing);
    }
}
