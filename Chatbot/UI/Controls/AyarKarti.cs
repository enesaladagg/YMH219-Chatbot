using System.Drawing.Drawing2D;

namespace Chatbot.UI.Controls;

/// <summary>
/// Ayarları gruplayan yuvarlak köşeli kart. Üstünde isteğe bağlı küçük bir grup başlığı ("SAĞLAYICI") bulunur;
/// içine eklenen satırları (<see cref="AyarSatiri"/> veya başka kontroller) alt alta dizer ve aralarına ince çizgi çeker.
/// </summary>
internal sealed class AyarKarti : Panel, IYerlesimOgesi, ITemaUyumlu
{
    private readonly string? _baslik;

    public AyarKarti(string? baslik = null)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        _baslik = baslik?.ToUpper(new System.Globalization.CultureInfo("tr-TR"));
    }

    /// <summary>Satırı kartın sonuna ekler.</summary>
    public T Ekle<T>(T satir) where T : Control
    {
        Controls.Add(satir);
        return satir;
    }

    public void TemaUygula()
    {
        BackColor = Tema.Yuzey;
        Invalidate();
    }

    private int BaslikYuksekligi => _baslik is null ? 0
        : TextRenderer.MeasureText(_baslik, Tema.CokKucuk, Size.Empty, TextFormatFlags.NoPadding).Height + Tema.Px(this, Tema.Bosluk.S);

    // Satırlar köşe yuvarlaklarının içinde kalsın diye üstten/alttan biraz, yanlardan 1 piksel içeride durur.
    private int DikeyIc => Tema.Px(this, 5);

    private IEnumerable<Control> GorunurSatirlar => Controls.Cast<Control>().Where(c => c.Visible);

    private static int SatirYuksekligi(Control satir, int genislik) =>
        satir is IYerlesimOgesi hesaplanan ? hesaplanan.YukseklikHesapla(genislik) : satir.Height;

    public int YukseklikHesapla(int genislik) =>
        BaslikYuksekligi + 2 * DikeyIc + GorunurSatirlar.Sum(s => SatirYuksekligi(s, genislik - 2));

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        var y = BaslikYuksekligi + DikeyIc;
        foreach (var satir in GorunurSatirlar)
        {
            var yukseklik = SatirYuksekligi(satir, Width - 2);
            satir.SetBounds(1, y, Width - 2, yukseklik);
            y += yukseklik;
        }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Tema.SohbetZemin);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        if (_baslik is not null)
            TextRenderer.DrawText(g, _baslik, Tema.CokKucuk, new Point(Tema.Px(this, 4), 0), Tema.Soluk, TextFormatFlags.NoPadding);

        var alan = new RectangleF(0.5f, BaslikYuksekligi + 0.5f, Width - 1.5f, Height - BaslikYuksekligi - 1.5f);
        using (var yol = Tema.Yuvarlak(alan, Tema.Px(this, Tema.Yaricap.Orta + 2)))
        {
            using var firca = new SolidBrush(Tema.Yuzey);
            g.FillPath(firca, yol);
            using var kalem = new Pen(Tema.Cizgi);
            g.DrawPath(kalem, yol);
        }

        // Satırlar arasında, kenarlardan içeride ince ayırıcı çizgiler.
        using var cizgi = new Pen(Tema.Cizgi);
        var ic = Tema.Px(this, Tema.Bosluk.L);
        foreach (var satir in GorunurSatirlar.Skip(1))
            g.DrawLine(cizgi, ic, satir.Top - 1, Width - ic, satir.Top - 1);
    }
}

/// <summary>Satırdaki kontrolün yeri: yazının sağında (anahtar, buton) veya altında tam genişlikte (metin kutusu).</summary>
internal enum KontrolYeri
{
    Yanda,
    Altta
}

/// <summary>
/// Tek bir ayar: solda başlık ve altında açıklama, sağda (veya altta) kontrol, en altta isteğe bağlı bir ipucu satırı
/// (ör. kırmızı "Geçerli bir adres girin"). Yazılar elle çizilir; renkleri her çizimde temadan okunur.
/// Ekran okuyucu için kontrolün adı satırın başlığı yapılır.
/// </summary>
internal sealed class AyarSatiri : Panel, IYerlesimOgesi, ITemaUyumlu
{
    private const TextFormatFlags Sarma = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix;

    private string _baslik;
    private string? _aciklama;
    private string? _ipucu;
    private Color? _aciklamaRengi;
    private Color? _ipucuRengi;

    public AyarSatiri(string baslik, string? aciklama = null, Control? kontrol = null, KontrolYeri yer = KontrolYeri.Yanda)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        _baslik = baslik;
        _aciklama = aciklama;
        Kontrol = kontrol;
        Yer = yer;
        if (kontrol is not null)
        {
            if (string.IsNullOrEmpty(kontrol.AccessibleName)) kontrol.AccessibleName = baslik;
            Controls.Add(kontrol);
        }
        TemaUygula();
    }

    public Control? Kontrol { get; }

    public KontrolYeri Yer { get; }

    public string Baslik
    {
        get => _baslik;
        set { _baslik = value; Yenile(); }
    }

    public string? Aciklama
    {
        get => _aciklama;
        set { if (_aciklama == value) return; _aciklama = value; Yenile(); }
    }

    /// <summary>Açıklamanın rengi; null ise soluk gri (ör. bağlantı sınaması sonucu yeşil/kırmızı yazılır).</summary>
    public Color? AciklamaRengi
    {
        get => _aciklamaRengi;
        set { _aciklamaRengi = value; Invalidate(); }
    }

    /// <summary>Kontrolün altındaki küçük yazı (doğrulama hatası, karakter sayısı...). null ise satır yer kaplamaz.</summary>
    public string? Ipucu
    {
        get => _ipucu;
        set { if (_ipucu == value) return; _ipucu = value; Yenile(); }
    }

    public Color? IpucuRengi
    {
        get => _ipucuRengi;
        set { _ipucuRengi = value; Invalidate(); }
    }

    /// <summary>
    /// İsteğe bağlı simge (bkz. <see cref="Simgeler"/>): başlığın solunda, yumuşak renkli küçük bir kare içinde çizilir
    /// (ör. Ayarlar'daki roller; üst çubuktaki rol menüsüyle aynı görünüm).
    /// </summary>
    public string? Simge
    {
        get => _simge;
        set { _simge = value; Yenile(); }
    }

    private string? _simge;
    private int SimgeBoyu => Tema.Px(this, 32);

    /// <summary>Yazıların başladığı x: simge varsa simgenin sağı.</summary>
    private int YaziX => YatayIc + (_simge is null ? 0 : SimgeBoyu + Tema.Px(this, Tema.Bosluk.M));

    public void TemaUygula()
    {
        BackColor = Tema.Yuzey;
        Invalidate();
    }

    /// <summary>Yazı değişince yükseklik değişebilir; kart ve sayfa yeniden dizilsin.</summary>
    private void Yenile()
    {
        Parent?.PerformLayout();
        Parent?.Parent?.PerformLayout();
        PerformLayout();
        Invalidate();
    }

    private int YatayIc => Tema.Px(this, Tema.Bosluk.L);
    private int DikeyIc => Tema.Px(this, 13);
    private int Aralik => Tema.Px(this, Tema.Bosluk.L);

    private Size KontrolBoyutu => Kontrol switch
    {
        null => Size.Empty,
        { AutoSize: true } k => k.GetPreferredSize(Size.Empty),
        var k => k.Size
    };

    /// <summary>Yazıların kullanabileceği genişlik: kontrol yandaysa onun ve aradaki boşluğun payı düşülür.</summary>
    private int YaziGenisligi(int genislik) =>
        Math.Max(Tema.Px(this, 60), genislik - 2 * YatayIc - (YaziX - YatayIc) - (Yer == KontrolYeri.Yanda && Kontrol is not null ? KontrolBoyutu.Width + Aralik : 0));

    private static int Olc(string? metin, Font font, int genislik) =>
        string.IsNullOrEmpty(metin) ? 0 : TextRenderer.MeasureText(metin, font, new Size(genislik, int.MaxValue), Sarma).Height;

    private int BaslikYuksekligi(int genislik) => Olc(_baslik, Tema.Govde, YaziGenisligi(genislik));

    private int AciklamaYuksekligi(int genislik) =>
        _aciklama is null ? 0 : Tema.Px(this, 2) + Olc(_aciklama, Tema.Kucuk, YaziGenisligi(genislik));

    private int IpucuYuksekligi(int genislik) =>
        _ipucu is null ? 0 : Tema.Px(this, 6) + Olc(_ipucu, Tema.Kucuk, genislik - 2 * YatayIc);

    public int YukseklikHesapla(int genislik)
    {
        var yazi = Math.Max(_simge is null ? 0 : SimgeBoyu, BaslikYuksekligi(genislik) + AciklamaYuksekligi(genislik));
        if (Kontrol is null) return yazi + IpucuYuksekligi(genislik) + 2 * DikeyIc;
        return Yer == KontrolYeri.Yanda
            ? Math.Max(yazi, KontrolBoyutu.Height) + IpucuYuksekligi(genislik) + 2 * DikeyIc
            : yazi + Tema.Px(this, Tema.Bosluk.S) + KontrolBoyutu.Height + IpucuYuksekligi(genislik) + 2 * DikeyIc;
    }

    /// <summary>Kontrolün alt kenarı; ipucu bunun altına yazılır.</summary>
    private int _kontrolAltY;

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        if (Kontrol is null)
        {
            _kontrolAltY = DikeyIc + BaslikYuksekligi(Width) + AciklamaYuksekligi(Width);
            return;
        }
        var boyut = KontrolBoyutu;
        var yazi = BaslikYuksekligi(Width) + AciklamaYuksekligi(Width);
        if (Yer == KontrolYeri.Yanda)
        {
            var ust = DikeyIc + Math.Max(0, (Math.Max(yazi, boyut.Height) - boyut.Height) / 2);
            Kontrol.SetBounds(Width - YatayIc - boyut.Width, ust, boyut.Width, boyut.Height);
            _kontrolAltY = DikeyIc + Math.Max(yazi, boyut.Height);
        }
        else
        {
            var ust = DikeyIc + yazi + Tema.Px(this, Tema.Bosluk.S);
            Kontrol.SetBounds(YatayIc, ust, Width - 2 * YatayIc, boyut.Height);
            _kontrolAltY = Kontrol.Bottom;
        }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        var genislik = YaziGenisligi(Width);
        var baslik = BaslikYuksekligi(Width);
        if (_simge is not null)
            Tema.SimgeKaresiCiz(g, new RectangleF(YatayIc, DikeyIc + Tema.Px(this, 2), SimgeBoyu, SimgeBoyu), _simge, 11F,
                Tema.GirdiZemin, Tema.Soluk, Tema.Px(this, Tema.Yaricap.Orta), Tema.Cizgi);
        TextRenderer.DrawText(g, _baslik, Tema.Govde, new Rectangle(YaziX, DikeyIc, genislik, baslik), Enabled ? Tema.Yazi : Tema.PasifYazi, Sarma);
        if (_aciklama is not null)
        {
            var y = DikeyIc + baslik + Tema.Px(this, 2);
            TextRenderer.DrawText(g, _aciklama, Tema.Kucuk, new Rectangle(YaziX, y, genislik, Height - y), _aciklamaRengi ?? Tema.Soluk, Sarma);
        }
        if (_ipucu is not null)
        {
            var y = _kontrolAltY + Tema.Px(this, 6);
            TextRenderer.DrawText(g, _ipucu, Tema.Kucuk, new Rectangle(YatayIc, y, Width - 2 * YatayIc, Height - y), _ipucuRengi ?? Tema.Soluk, Sarma);
        }
    }
}

/// <summary>
/// Yan yana dizilen seçenek kartları (<see cref="SecenekKarti"/>). Dar alanda kartlar alt alta geçer.
/// Kartlar aynı kapta olduğu için yalnızca biri seçili olabilir.
/// </summary>
internal sealed class KartSirasi : Panel, IYerlesimOgesi, ITemaUyumlu
{
    private const int EnDarKart = 170;

    public KartSirasi(params SecenekKarti[] kartlar)
    {
        Padding = new Padding(Tema.Px(this, Tema.Bosluk.L), Tema.Px(this, Tema.Bosluk.M), Tema.Px(this, Tema.Bosluk.L), Tema.Px(this, Tema.Bosluk.M));
        Controls.AddRange(kartlar);
        TemaUygula();
    }

    public void TemaUygula() => BackColor = Tema.Yuzey;

    private int Aralik => Tema.Px(this, Tema.Bosluk.M);

    private bool AltAlta(int genislik) =>
        (genislik - Padding.Horizontal - (Controls.Count - 1) * Aralik) / Math.Max(1, Controls.Count) < Tema.Px(this, EnDarKart);

    private int KartYuksekligi => Controls.Count == 0 ? 0 : Controls.Cast<Control>().Max(c => c.Height);

    public int YukseklikHesapla(int genislik)
    {
        var satirlar = AltAlta(genislik) ? Controls.Count : 1;
        return Padding.Vertical + satirlar * KartYuksekligi + (satirlar - 1) * Aralik;
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        var altAlta = AltAlta(Width);
        var adet = Math.Max(1, Controls.Count);
        var kartGenisligi = altAlta ? Width - Padding.Horizontal : (Width - Padding.Horizontal - (adet - 1) * Aralik) / adet;
        var x = Padding.Left;
        var y = Padding.Top;
        foreach (Control kart in Controls)
        {
            kart.SetBounds(x, y, kartGenisligi, KartYuksekligi);
            if (altAlta) y += KartYuksekligi + Aralik;
            else x += kartGenisligi + Aralik;
        }
    }
}

/// <summary>Kısayol listesindeki tuş görünümü: "Ctrl+K" yazan küçük, kenarlıklı kutu.</summary>
internal sealed class TusEtiketi : Control, ITemaUyumlu
{
    public TusEtiketi(string tus)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Text = tus;
        var yazi = TextRenderer.MeasureText(tus, Tema.Kucuk, Size.Empty, TextFormatFlags.NoPadding);
        Size = new Size(yazi.Width + Tema.Px(this, 16), yazi.Height + Tema.Px(this, 8));
    }

    public void TemaUygula() => Invalidate();

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Tema.Yuzey);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var yol = Tema.Yuvarlak(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Tema.Px(this, Tema.Yaricap.Kucuk)))
        {
            using var firca = new SolidBrush(Tema.GirdiZemin);
            g.FillPath(firca, yol);
            using var kalem = new Pen(Tema.Cizgi);
            g.DrawPath(kalem, yol);
        }
        TextRenderer.DrawText(g, Text, Tema.Kucuk, ClientRectangle, Tema.Yazi,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}
