using System.Drawing.Drawing2D;
using Chatbot.Services;

namespace Chatbot.UI.Controls;

/// <summary>
/// Asistan balonunun içindeki tek bir kod bloğu: yuvarlak köşeli, balondan farklı tonda bir kutu.
/// Üstte dil etiketi ve "Kodu kopyala" bağlantısı, altta eş aralıklı yazıyla seçilebilir kod durur.
/// Kod satırları sarılmaz; kutudan uzun satır varsa yalnızca kodun altında yatay kaydırma çubuğu çıkar.
/// </summary>
internal sealed class KodKutusu : Control, ITemaUyumlu
{
    private const string KopyalaYazisi = "Kodu kopyala";

    private readonly SecilebilirMetin _kod;
    private readonly LinkLabel _kopyala;
    private string _hamKod = "";
    private string _dil = "";
    private int _enUzunSatirGenisligi;
    private int _satirSayisi = 1;

    public KodKutusu(KodParcasi parca)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

        _kod = new SecilebilirMetin { Font = Tema.Kod };
        // Kod satırları sarılmasın; girintiler ve satır yapısı aynen görünsün.
        _kod.WordWrap = false;
        Controls.Add(_kod);

        _kopyala = new LinkLabel
        {
            Text = KopyalaYazisi,
            Font = Tema.CokKucuk,
            AutoSize = true,
            Padding = Padding.Empty,
            Margin = Padding.Empty,
            LinkBehavior = LinkBehavior.HoverUnderline,
            TabStop = false
        };
        _kopyala.LinkClicked += (_, _) => PanoYardimcisi.Kopyala(_kopyala, _hamKod, KopyalaYazisi);
        // Yazı "Kopyalandı ✓" olunca genişlik değişir; bağlantı sağa yaslı kalsın.
        _kopyala.SizeChanged += (_, _) => BaglantiyiYerlestir();
        Controls.Add(_kopyala);

        Guncelle(parca);
        TemaUygula();
    }

    /// <summary>Panoya kopyalanan, değiştirilmemiş kod (testler için de kullanılır).</summary>
    public string Kod => _hamKod;

    /// <summary>Başlıkta gösterilen dil etiketi.</summary>
    public string Dil => _dil;

    /// <summary>
    /// Akış sırasında kod büyüdükçe çağrılır. Yalnızca değişen metin kutuya yazılır;
    /// boyut, balonun bir sonraki <see cref="Boyutla"/> çağrısında yeniden hesaplanır.
    /// </summary>
    public void Guncelle(KodParcasi parca)
    {
        var dil = parca.Dil ?? "kod";
        if (dil != _dil)
        {
            _dil = dil;
            Invalidate();
        }
        if (parca.Kod == _hamKod && _kod.TextLength > 0) return;

        _hamKod = parca.Kod;
        // Sekmeler TextBox'ta çok geniş görünür; ekranda 4 boşluk olarak gösterilir (kopyalanan kod değişmez).
        var gosterilen = parca.Kod.Replace("\t", "    ");
        _kod.Text = gosterilen.ReplaceLineEndings("\r\n");

        // Yazı tipi eş aralıklı olduğundan en uzun satırı (karakter sayısına göre) ölçmek yeterlidir.
        var satirlar = gosterilen.Split('\n');
        _satirSayisi = satirlar.Length;
        var enUzun = satirlar.MaxBy(s => s.Length) ?? "";
        _enUzunSatirGenisligi = TextRenderer.MeasureText(enUzun, Tema.Kod, Size.Empty, TextFormatFlags.NoPadding).Width;
    }

    private int IcBosluk => Tema.Px(this, 10);
    private int BaslikYuksekligi => Tema.Px(this, 26);

    /// <summary>Kutunun kod sarılmadan sığacağı genişlik (balonun doğal genişliğini bulmak için).</summary>
    public int DogalGenislik
    {
        get
        {
            // Başlık (dil + bağlantı) sığsın ve kısa kodda kutu çok dar kalmasın diye en az 200 px.
            var baslik = Math.Max(Tema.Px(this, 200),
                TextRenderer.MeasureText(_dil, Tema.CokKucuk).Width + _kopyala.PreferredWidth + Tema.Px(this, 24));
            return Math.Max(baslik, _enUzunSatirGenisligi + 2 * IcBosluk + Tema.Px(this, 4));
        }
    }

    /// <summary>Kutuyu verilen genişliğe yerleştirir; yükseklik satır sayısından hesaplanır.</summary>
    public void Boyutla(int genislik)
    {
        var kodGenisligi = Math.Max(Tema.Px(this, 20), genislik - 2 * IcBosluk);

        // Sığmayan satır varsa yatay kaydırma çubuğu açılır. ScrollBars değişince Windows kutuyu
        // yeniden oluşturduğu için yalnızca gerçekten değiştiğinde atanır.
        var kaydirmaGerekli = _enUzunSatirGenisligi > kodGenisligi;
        var istenen = kaydirmaGerekli ? ScrollBars.Horizontal : ScrollBars.None;
        if (_kod.ScrollBars != istenen) _kod.ScrollBars = istenen;

        // Satırlar sarılmadığı için satır sayısı Guncelle'de sayılan satır sonlarından gelir.
        var satirYuksekligi = TextRenderer.MeasureText("Ağ", Tema.Kod, Size.Empty, TextFormatFlags.NoPadding).Height;
        var kodYuksekligi = _satirSayisi * satirYuksekligi + Tema.Px(this, 2)
                            + (kaydirmaGerekli ? SystemInformation.HorizontalScrollBarHeight : 0);

        _kod.SetBounds(IcBosluk, BaslikYuksekligi + Tema.Px(this, 8), kodGenisligi, kodYuksekligi);
        Size = new Size(genislik, _kod.Bottom + Tema.Px(this, 8));
        BaglantiyiYerlestir();
    }

    private void BaglantiyiYerlestir()
    {
        _kopyala.Location = new Point(Width - IcBosluk - _kopyala.Width,
            (BaslikYuksekligi - _kopyala.Height) / 2);
    }

    public void TemaUygula()
    {
        BackColor = Tema.AsistanBalon;
        _kod.BackColor = Tema.KodZemin;
        _kod.ForeColor = Tema.Yazi;
        _kopyala.BackColor = Tema.KodBaslikZemin;
        _kopyala.LinkColor = Tema.Soluk;
        _kopyala.ActiveLinkColor = Tema.Vurgu;
        _kopyala.VisitedLinkColor = Tema.Soluk;
        Tema.KaydirmaCubuguTemasi(_kod);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        // Köşelerin dışı balonun rengiyle doldurulur; kutu balonun içinde "gömülü" görünür.
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var alan = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        var yaricap = Tema.Px(this, 8);
        using (var yol = Tema.Yuvarlak(alan, yaricap))
        using (var zemin = new SolidBrush(Tema.KodZemin))
        {
            g.FillPath(zemin, yol);

            // Başlık şeridi: kutunun üst kısmı, yalnızca üst köşeleri yuvarlak.
            var eskiKirpma = g.Clip;
            g.SetClip(yol);
            using (var baslikFirca = new SolidBrush(Tema.KodBaslikZemin))
                g.FillRectangle(baslikFirca, 0, 0, Width, BaslikYuksekligi);
            using (var cizgi = new Pen(Tema.KodKenar))
                g.DrawLine(cizgi, 0, BaslikYuksekligi, Width, BaslikYuksekligi);
            g.Clip = eskiKirpma;

            using var kenar = new Pen(Tema.KodKenar);
            g.DrawPath(kenar, yol);
        }

        var etiketYuksekligi = TextRenderer.MeasureText(_dil, Tema.CokKucuk, Size.Empty, TextFormatFlags.NoPadding).Height;
        TextRenderer.DrawText(g, _dil, Tema.CokKucuk,
            new Point(IcBosluk, (BaslikYuksekligi - etiketYuksekligi) / 2), Tema.Soluk, TextFormatFlags.NoPadding);
    }
}
