using System.Drawing.Drawing2D;
using Chatbot.UI.Animasyonlar;

namespace Chatbot.UI.Controls;

/// <summary>
/// Model yanıt üretirken sol tarafta görünen "Yazıyor…" göstergesi. Üç nokta, sırayla hafifçe yükselip
/// koyulaşan bir dalga gibi hareket eder. Hareket ortak <see cref="Animator"/>'daki döngülü bir animasyondur;
/// gösterge gizlenince durdurulur.
/// </summary>
internal sealed class YaziyorBalonu : Control, ISohbetOgesi, ITemaUyumlu
{
    private const string Metin = "Yazıyor";
    private const int NoktaSayisi = 3;
    private const int DalgaSuresiMs = 1200;

    private readonly GirisAnimasyonu _giris;
    private Animasyon? _dalga;
    private double _evre;

    public OgeHizasi Hiza => OgeHizasi.Sol;

    public void TemaUygula() => BackColor = Tema.SohbetZemin;

    public void GirisOynat() => _giris.Baslat();

    public YaziyorBalonu()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Tema.SohbetZemin;
        _giris = new GirisAnimasyonu(this);
    }

    /// <summary>Nokta dalgası şu an oynuyor mu? (Gösterge gizliyken false olmalı.)</summary>
    internal bool DalgaOynuyor => _dalga is { Bitti: false };

    private int NoktaCapi => Tema.Px(this, 6);
    private int NoktaAraligi => Tema.Px(this, 5);

    public void Boyutla(int enFazlaGenislik)
    {
        // Boyut metne bağlı ve sabittir; en büyük genişlik burada önemsizdir.
        var yazi = TextRenderer.MeasureText(Metin, Tema.Govde, Size.Empty, TextFormatFlags.NoPadding);
        var noktalar = NoktaSayisi * NoktaCapi + (NoktaSayisi - 1) * NoktaAraligi;
        // Solda asistan balonlarındaki gibi logolu simge için yer ayrılır; yanıt gelince balon aynı hizada belirir.
        Size = new Size(UygulamaLogosu.AvatarPayi(this) + Tema.Px(this, 14) * 2 + yazi.Width + Tema.Px(this, Tema.Bosluk.S) + noktalar,
                        Tema.Px(this, 10) * 2 + yazi.Height);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        // Görünmüyorken animasyon boşuna çalışmasın.
        _dalga?.Durdur();
        _dalga = null;
        _evre = 0;
        if (Visible && IsHandleCreated)
            _dalga = Animator.DonguBaslat(this, DalgaSuresiMs, evre =>
            {
                _evre = evre;
                Invalidate();
            });
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (Visible) OnVisibleChanged(EventArgs.Empty);
    }

    /// <summary>
    /// i. noktanın 0..1 arasındaki "yükselme" miktarı. Noktalar dalganın üçte biri kadar arayla izler;
    /// her nokta turun yalnızca bir bölümünde yükselir, kalan sürede dinlenir.
    /// </summary>
    private double NoktaYuksekligi(int i)
    {
        var evre = (_evre - i * 0.16 + 1) % 1;
        // Turun ilk yarısında yarım sinüs (0 → 1 → 0), ikinci yarısında dinlenme.
        return evre < 0.5 ? Math.Sin(evre * 2 * Math.PI) : 0;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (_giris.Ciz(g)) return;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var pay = UygulamaLogosu.AvatarPayi(this);
        UygulamaLogosu.AvatarCiz(g, this);
        using (var yol = Tema.Yuvarlak(new RectangleF(pay + 0.5f, 0.5f, Width - pay - 1.5f, Height - 1.5f), Tema.Px(this, Tema.Yaricap.Buyuk)))
        using (var firca = new SolidBrush(Tema.AsistanBalon))
        using (var kalem = new Pen(Tema.AsistanKenar))
        {
            g.FillPath(firca, yol);
            g.DrawPath(kalem, yol);
        }

        var x = pay + Tema.Px(this, 14);
        var yazi = TextRenderer.MeasureText(Metin, Tema.Govde, Size.Empty, TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, Metin, Tema.Govde, new Point(x, (Height - yazi.Height) / 2), Tema.Soluk, TextFormatFlags.NoPadding);

        x += yazi.Width + Tema.Px(this, Tema.Bosluk.S);
        var y = (Height - NoktaCapi) / 2f + Tema.Px(this, 2);
        for (var i = 0; i < NoktaSayisi; i++)
        {
            var yukselme = NoktaYuksekligi(i);
            using var nokta = new SolidBrush(Yumusatma.RenkAra(Tema.VurguSoluk, Tema.Vurgu, yukselme));
            g.FillEllipse(nokta, x, y - (float)(yukselme * Tema.Px(this, 3)), NoktaCapi, NoktaCapi);
            x += NoktaCapi + NoktaAraligi;
        }
    }
}
