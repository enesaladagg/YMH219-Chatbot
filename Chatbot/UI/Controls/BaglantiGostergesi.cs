using System.Drawing.Drawing2D;
using Chatbot.UI.Animasyonlar;

namespace Chatbot.UI.Controls;

/// <summary>Üst çubuktaki bağlantı göstergesinin durumu; noktanın rengini belirler.</summary>
internal enum BaglantiDurumu
{
    Denetleniyor,
    Bagli,
    Uyari,
    Yok
}

/// <summary>
/// Renkli bir nokta ve yanında kısa bir yazıdan oluşan bağlantı durumu göstergesi.
/// Bağlantı denetlenirken noktanın çevresinde dışa doğru yayılıp sönen bir halka "nabız" gibi atar;
/// durum belli olunca nabız durur ve nokta yeni rengine yumuşakça geçer.
/// </summary>
internal sealed class BaglantiGostergesi : Control, ITemaUyumlu
{
    private const int NabizSuresiMs = 1400;
    private const int RenkGecisiMs = 250;

    private BaglantiDurumu _durum = BaglantiDurumu.Denetleniyor;
    private Color _oncekiRenk;
    private readonly AnimasyonluDeger _renkGecisi;
    private Animasyon? _nabiz;
    private double _nabizEvresi;

    public BaglantiGostergesi()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Font = Tema.Kucuk;
        _renkGecisi = new AnimasyonluDeger(this, RenkGecisiMs);
        _renkGecisi.Ayarla(1);
        _oncekiRenk = DurumRengi(_durum);
        TemaUygula();
        Text = "Bağlantı denetleniyor…";
    }

    public void TemaUygula()
    {
        ForeColor = Tema.Soluk;
        BackColor = Tema.Yuzey;
        Invalidate();
    }

    public BaglantiDurumu Durum
    {
        get => _durum;
        set
        {
            if (_durum == value) return;
            // Yeni renge, o an ekranda görünen renkten başlanarak geçilir.
            _oncekiRenk = NoktaRengi;
            _durum = value;
            _renkGecisi.Ayarla(0);
            _renkGecisi.Hedefle(1);
            NabziGuncelle();
            Invalidate();
        }
    }

    /// <summary>Nabız animasyonu şu an oynuyor mu? (Yalnızca "denetleniyor" durumunda.)</summary>
    internal bool NabizAtiyor => _nabiz is { Bitti: false };

    /// <summary>Durumu ve yazıyı birlikte günceller.</summary>
    public void Ayarla(BaglantiDurumu durum, string metin)
    {
        Durum = durum;
        Text = metin;
    }

    private int NoktaCapi => Tema.Px(this, 8);

    /// <summary>Noktanın çizildiği kare alan; nabız halkası taşmasın diye noktadan geniştir.</summary>
    private int NoktaAlani => Tema.Px(this, 16);

    private int Bosluk => Tema.Px(this, 4);

    private static Color DurumRengi(BaglantiDurumu durum) => durum switch
    {
        BaglantiDurumu.Bagli => Tema.Basari,
        BaglantiDurumu.Uyari => Tema.Uyari,
        BaglantiDurumu.Yok => Tema.Tehlike,
        _ => Tema.Vurgu
    };

    private Color NoktaRengi => Yumusatma.RenkAra(_oncekiRenk, DurumRengi(_durum), _renkGecisi.Deger);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NabziGuncelle();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        NabziGuncelle();
    }

    /// <summary>Nabız yalnızca "denetleniyor" durumunda ve gösterge ekrandayken atar.</summary>
    private void NabziGuncelle()
    {
        var gerekli = _durum == BaglantiDurumu.Denetleniyor && IsHandleCreated && Visible;
        if (gerekli == NabizAtiyor) return;
        _nabiz?.Durdur();
        _nabiz = null;
        _nabizEvresi = 0;
        if (gerekli)
            _nabiz = Animator.DonguBaslat(this, NabizSuresiMs, evre =>
            {
                _nabizEvresi = evre;
                Invalidate();
            });
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        // Genişlik yazıya göre ayarlanır ki tablo düzeninde yer kaplamasın.
        var yazi = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding);
        Size = new Size(NoktaAlani + Bosluk + yazi.Width + Tema.Px(this, 2), Math.Max(yazi.Height, NoktaAlani) + Tema.Px(this, 2));
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var merkezX = NoktaAlani / 2f;
        var merkezY = Height / 2f;
        var renk = NoktaRengi;

        if (NabizAtiyor)
        {
            // Halka noktanın boyundan alanın kenarına kadar büyür, büyürken saydamlaşır.
            var ilerleme = Yumusatma.Uygula(YumusatmaTuru.CikisKubik, _nabizEvresi);
            var r = (float)Yumusatma.Ara(NoktaCapi / 2f, NoktaAlani / 2f, ilerleme);
            using var halka = new SolidBrush(Yumusatma.Saydamlastir(renk, 0.45 * (1 - ilerleme)));
            g.FillEllipse(halka, merkezX - r, merkezY - r, 2 * r, 2 * r);
        }

        using (var firca = new SolidBrush(renk))
            g.FillEllipse(firca, merkezX - NoktaCapi / 2f, merkezY - NoktaCapi / 2f, NoktaCapi, NoktaCapi);

        TextRenderer.DrawText(g, Text, Font, new Rectangle(NoktaAlani + Bosluk, 0, Width - NoktaAlani - Bosluk, Height),
            ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }
}
