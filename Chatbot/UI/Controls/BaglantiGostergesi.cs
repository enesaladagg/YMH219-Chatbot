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
/// Üst çubuktaki bağlantı "hapı": ince kenarlıklı yuvarlak bir kutu içinde renkli bir nokta, kısa bir yazı
/// ("Ollama · bu bilgisayarda") ve küçük bir ok. Tıklanınca (veya klavyeyle odaklanıp Enter/Boşluk'a basınca)
/// <see cref="Control.Click"/> olayı gelir; ana pencere "Bağlantı bilgisi" kartını açar.
/// <list type="bullet">
/// <item>Bağlantı denetlenirken noktanın çevresinde dışa doğru yayılıp sönen bir halka "nabız" gibi atar.</item>
/// <item>Durum belli olunca nokta yeni rengine yumuşakça geçer (yeşil: bağlı, turuncu: uyarı, kırmızı: yok).</item>
/// <item>Fare üzerine gelince zemin hafifçe koyulaşır (~150 ms).</item>
/// </list>
/// </summary>
internal sealed class BaglantiGostergesi : Control, ITemaUyumlu
{
    private const int NabizSuresiMs = 1400;
    private const int RenkGecisiMs = 250;

    private BaglantiDurumu _durum = BaglantiDurumu.Denetleniyor;
    private Color _oncekiRenk;
    private readonly AnimasyonluDeger _renkGecisi;
    private readonly AnimasyonluDeger _uzerinde;
    private Animasyon? _nabiz;
    private double _nabizEvresi;

    public BaglantiGostergesi()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PushButton;
        Font = Tema.Kucuk;
        _renkGecisi = new AnimasyonluDeger(this, RenkGecisiMs);
        _renkGecisi.Ayarla(1);
        _uzerinde = new AnimasyonluDeger(this, AnimasyonluButon.UzerindeSuresiMs);
        _oncekiRenk = DurumRengi(_durum);
        TemaUygula();
        Text = "Bağlantı denetleniyor…";
    }

    public void TemaUygula()
    {
        ForeColor = Tema.Yazi;
        BackColor = Parent?.BackColor ?? Tema.Yuzey;
        Invalidate();
    }

    protected override void OnParentBackColorChanged(EventArgs e)
    {
        base.OnParentBackColorChanged(e);
        TemaUygula();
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

    private bool _kisa;

    /// <summary>
    /// Dar pencerede yalnızca ilk bölüm gösterilir ("Ollama · bu bilgisayarda" → "Ollama"); tam metin ipucunda kalır.
    /// </summary>
    public bool Kisa
    {
        get => _kisa;
        set
        {
            if (_kisa == value) return;
            _kisa = value;
            OnTextChanged(EventArgs.Empty);
        }
    }

    /// <summary>Ekranda çizilen yazı: kısa modda " · " işaretinden önceki kısım.</summary>
    internal string GorunenMetin => _kisa && Text.IndexOf(" · ", StringComparison.Ordinal) is > 0 and var i ? Text[..i] : Text;

    /// <summary>Durumu ve yazıyı birlikte günceller.</summary>
    public void Ayarla(BaglantiDurumu durum, string metin)
    {
        Durum = durum;
        Text = metin;
        AccessibleName = $"Bağlantı: {metin}. Ayrıntılar için tıklayın.";
    }

    private int NoktaCapi => Tema.Px(this, 8);

    /// <summary>Noktanın çizildiği kare alan; nabız halkası taşmasın diye noktadan geniştir.</summary>
    private int NoktaAlani => Tema.Px(this, 16);

    private int IcBosluk => Tema.Px(this, 8);
    private int OkGenisligi => Tema.Px(this, 14);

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
        // Genişlik yazıya göre ayarlanır ki tablo düzeninde yalnızca gereken yeri kaplasın.
        var yazi = TextRenderer.MeasureText(GorunenMetin, Font, Size.Empty, TextFormatFlags.NoPadding);
        Size = new Size(IcBosluk + NoktaAlani + Tema.Px(this, 4) + yazi.Width + Tema.Px(this, 4) + OkGenisligi + IcBosluk,
            Math.Max(yazi.Height, NoktaAlani) + Tema.Px(this, 10));
        Invalidate();
    }

    // ---------------------------------------------------------------- Fare ve klavye

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _uzerinde.Hedefle(1);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _uzerinde.Hedefle(0);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Enter or Keys.Space)
        {
            e.Handled = true;
            OnClick(EventArgs.Empty);
        }
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    // ---------------------------------------------------------------- Çizim

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // Hap biçimli zemin ve ince kenarlık; üzerine gelince zemin belirginleşir.
        var hap = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var yol = Tema.Yuvarlak(hap, hap.Height / 2))
        {
            using var zemin = new SolidBrush(Yumusatma.RenkAra(Tema.GirdiZemin, Tema.SimgeUzerinde, _uzerinde.Deger));
            g.FillPath(zemin, yol);
            using var kenar = new Pen(Focused && ShowFocusCues ? Tema.Vurgu : Yumusatma.RenkAra(Tema.Cizgi, Tema.IkincilKenarUzerinde, _uzerinde.Deger),
                Focused && ShowFocusCues ? Tema.Px(this, 2) : 1);
            g.DrawPath(kenar, yol);
        }

        var merkezX = IcBosluk + NoktaAlani / 2f;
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

        var yaziX = IcBosluk + NoktaAlani + Tema.Px(this, 4);
        TextRenderer.DrawText(g, GorunenMetin, Font, new Rectangle(yaziX, 0, Width - yaziX - OkGenisligi - IcBosluk, Height),
            ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(g, Simgeler.Asagi, Tema.SimgeFontu(7F), new Rectangle(Width - IcBosluk - OkGenisligi, 1, OkGenisligi, Height),
            Tema.Soluk, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
    }
}
