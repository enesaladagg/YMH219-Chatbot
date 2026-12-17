using System.ComponentModel;
using System.Drawing.Drawing2D;
using Chatbot.UI.Animasyonlar;

namespace Chatbot.UI.Controls;

/// <summary>Butonun görünüm çeşidi.</summary>
internal enum ButonTuru
{
    /// <summary>Vurgu renginde dolu buton; pencerenin asıl eylemi (Gönder, Tamam).</summary>
    Birincil,

    /// <summary>Yüzey renginde, ince çerçeveli buton (Yeni sohbet, İptal, İçe aktar).</summary>
    Ikincil,

    /// <summary>Yalnızca simgeden oluşan, üzerine gelince yuvarlak zemini beliren buton (üst çubuk).</summary>
    Simge,

    /// <summary>
    /// Küçük, köşeleri yuvarlak kare simge butonu (mesaj balonunun altındaki Kopyala / Yeniden üret gibi).
    /// Durgunken yalnızca soluk simge görünür; üzerine gelince yumuşak bir zemin belirir.
    /// </summary>
    KucukSimge
}

/// <summary>
/// Kendini elle çizen, animasyonlu buton. Standart <see cref="Button"/>'dan türediği için Enter/Boşluk ile
/// basma, AcceptButton/CancelButton, DialogResult ve erişilebilirlik (ekran okuyucu) aynen çalışır;
/// yalnızca görünüm değişir:
/// <list type="bullet">
/// <item>Fare üzerine gelince renk ~150 ms'de yumuşakça değişir (<see cref="AnimasyonluDeger"/>).</item>
/// <item>Basılıyken biraz koyulaşır ve kenarlardan içe çekilir ("basıldı" hissi).</item>
/// <item>Birincil butonda tıklanan noktadan yayılıp sönen bir dalga (ripple) çizilir.</item>
/// <item>Klavyeyle odaklanınca görünür bir odak halkası çizilir.</item>
/// <item>Pasifken iki temada da okunabilen gri tonlara geçer.</item>
/// </list>
/// Renkler her çizimde <see cref="Tema"/>'dan okunduğu için tema değişince ayrıca bir şey yapmak gerekmez.
/// </summary>
[DesignerCategory("Code")]
internal class AnimasyonluButon : Button, ITemaUyumlu
{
    /// <summary>Üzerine gelme geçişinin süresi.</summary>
    public const int UzerindeSuresiMs = 150;
    private const int BasmaSuresiMs = 90;
    private const int DalgaSuresiMs = 480;

    /// <summary>Tıklamada yayılan dalganın o anki merkezi ve ilerlemesi.</summary>
    private sealed class Dalga
    {
        public Point Merkez;
        public double Ilerleme;
    }

    private readonly AnimasyonluDeger _uzerinde;
    private readonly AnimasyonluDeger _basili;
    private readonly List<Dalga> _dalgalar = new();
    private ButonTuru _tur;
    private string _simge = "";

    /// <summary>
    /// true ise buton tıklanınca odağı almaz (ör. kod panelindeki butonlar mesaj kutusundaki imleci çalmasın).
    /// TabStop=false yalnızca Tab tuşunu etkiler; fareyle tıklamada odağı engelleyen Selectable stilidir.
    /// </summary>
    public bool OdakAlmaz
    {
        get => !GetStyle(ControlStyles.Selectable);
        set
        {
            SetStyle(ControlStyles.Selectable, !value);
            TabStop = !value;
        }
    }

    public AnimasyonluButon(ButonTuru tur, string metin = "", string simge = "")
    {
        // Kendi çizimimiz, çift tamponla (titreme olmasın) ve boyut değişince baştan.
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        Cursor = Cursors.Hand;
        Margin = Padding.Empty;

        _tur = tur;
        _simge = simge;
        Text = metin;
        Font = tur switch { ButonTuru.Simge => Tema.Simge, ButonTuru.KucukSimge => Tema.CokKucuk, _ => Tema.Kalin };
        Size = tur == ButonTuru.KucukSimge
            ? new Size(Tema.Px(this, Tema.KucukButonBoyu), Tema.Px(this, Tema.KucukButonBoyu))
            : tur == ButonTuru.Simge
            ? new Size(Tema.Px(this, 36), Tema.Px(this, 36))
            : new Size(Tema.Px(this, 96), Tema.Px(this, 36));

        _uzerinde = new AnimasyonluDeger(this, UzerindeSuresiMs);
        _basili = new AnimasyonluDeger(this, BasmaSuresiMs);
        if (tur == ButonTuru.KucukSimge) KoseYaricapi = Tema.Yaricap.Kucuk;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ButonTuru Tur
    {
        get => _tur;
        set
        {
            _tur = value;
            Invalidate();
        }
    }

    /// <summary>Yazının solunda (veya yazı yoksa tek başına) gösterilen simge; bkz. <see cref="Simgeler"/>.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Simge
    {
        get => _simge;
        set
        {
            _simge = value;
            Invalidate();
        }
    }

    /// <summary>true ise ikincil buton yazısı kırmızı olur (ör. "Tüm sohbetleri sil"); geri alınamayan işleri ayırt eder.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Tehlikeli { get; set; }

    private double _opaklik = 1;

    /// <summary>
    /// Butonun görünürlük oranı (0..1). 1'den küçükse buton zemin rengine doğru solar; mesaj balonundaki eylem
    /// butonları böylece yer değiştirmeden yumuşakça belirip kaybolur.
    /// </summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double Opaklik
    {
        get => _opaklik;
        set
        {
            value = Math.Clamp(value, 0, 1);
            if (_opaklik == value) return;
            _opaklik = value;
            Invalidate();
        }
    }

    /// <summary>Köşe yarıçapı (96 DPI'da). Simge butonları her zaman yuvarlaktır.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int KoseYaricapi { get; set; } = Tema.Yaricap.Orta;

    /// <summary>Üzerine gelme ilerlemesi (0..1); testler ve alt sınıflar için.</summary>
    internal double UzerindeDegeri => _uzerinde.Deger;

    /// <summary>Basılı olma ilerlemesi (0..1).</summary>
    internal double BasiliDegeri => _basili.Deger;

    public void TemaUygula() => Invalidate();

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
        _basili.Hedefle(0);
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        base.OnMouseDown(mevent);
        if (mevent.Button != MouseButtons.Left) return;
        _basili.Hedefle(1);
        if (_tur == ButonTuru.Birincil) DalgaBaslat(mevent.Location);
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        base.OnMouseUp(mevent);
        _basili.Hedefle(0);
    }

    protected override void OnKeyDown(KeyEventArgs kevent)
    {
        base.OnKeyDown(kevent);
        if (kevent.KeyCode == Keys.Space) _basili.Hedefle(1);
    }

    protected override void OnKeyUp(KeyEventArgs kevent)
    {
        base.OnKeyUp(kevent);
        if (kevent.KeyCode == Keys.Space) _basili.Hedefle(0);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        // Pasif kontrol fare olaylarını almaz; üzerinde/basılı durumları elle sıfırlanır.
        _basili.Ayarla(0);
        var fareUstunde = Enabled && IsHandleCreated && ClientRectangle.Contains(PointToClient(Cursor.Position));
        _uzerinde.Ayarla(fareUstunde ? 1 : 0);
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

    /// <summary>Tıklanan noktadan dışa doğru yayılıp sönen dalgayı başlatır.</summary>
    private void DalgaBaslat(Point merkez)
    {
        var dalga = new Dalga { Merkez = merkez };
        _dalgalar.Add(dalga);
        Animator.Baslat(this, DalgaSuresiMs, t =>
        {
            dalga.Ilerleme = t;
            Invalidate();
        }, YumusatmaTuru.CikisKubik, () => _dalgalar.Remove(dalga));
    }

    // ---------------------------------------------------------------- Renkler

    /// <summary>Butonun o anki zemin rengi: normal → üzerinde → basılı renkleri arasında karışım.</summary>
    protected virtual Color ZeminRengi()
    {
        if (!Enabled) return _tur == ButonTuru.Birincil ? Tema.PasifZemin : ArkaPlan;
        var (normal, uzerinde, basili) = _tur switch
        {
            ButonTuru.Birincil => (Tema.Vurgu, Tema.VurguKoyu, Yumusatma.RenkAra(Tema.VurguKoyu, Color.Black, 0.12)),
            ButonTuru.Ikincil => (Tema.Yuzey, Tema.IkincilUzerinde, Tema.IkincilBasili),
            _ => (ArkaPlan, Tema.SimgeUzerinde, Tema.SimgeBasili)
        };
        var renk = Yumusatma.RenkAra(normal, uzerinde, _uzerinde.Deger);
        return Yumusatma.RenkAra(renk, basili, _basili.Deger);
    }

    /// <summary>Yazı ve simge rengi.</summary>
    protected virtual Color YaziRengi()
    {
        if (!Enabled) return Tema.PasifYazi;
        return _tur switch
        {
            ButonTuru.Birincil => Tema.VurguYazi,
            ButonTuru.Ikincil => Tehlikeli ? Tema.Tehlike : Tema.Yazi,
            // Simge butonu durgunken soluk, üzerine gelince tam renk.
            _ => Yumusatma.RenkAra(Tema.Soluk, Tema.Yazi, _uzerinde.Deger)
        };
    }

    /// <summary>Çerçeve rengi; yalnızca ikincil butonlarda çizilir.</summary>
    private Color? KenarRengi()
    {
        if (_tur != ButonTuru.Ikincil) return null;
        return Enabled ? Yumusatma.RenkAra(Tema.Cizgi, Tema.IkincilKenarUzerinde, _uzerinde.Deger) : Tema.Cizgi;
    }

    /// <summary>Butonun arkasındaki rengi (yuvarlak köşelerin dışı bu renkle doldurulur).</summary>
    protected Color ArkaPlan => ArkaPlanRengi ?? Parent?.BackColor ?? Tema.Yuzey;

    /// <summary>
    /// Butonun arkasındaki renk üst kontrolün zemininden farklıysa (ör. kod kutusunun başlık şeridi) buraya yazılır;
    /// null ise üst kontrolün rengi kullanılır.
    /// </summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color? ArkaPlanRengi { get; set; }

    // ---------------------------------------------------------------- Çizim

    /// <summary>Butonun şekli: basılıyken her kenardan en fazla 1,5 piksel içe çekilir.</summary>
    protected RectangleF SekilAlani()
    {
        var iceCekme = (float)(_basili.Deger * Tema.Px(this, 1.5f));
        return RectangleF.Inflate(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), -iceCekme, -iceCekme);
    }

    protected GraphicsPath SekilYolu(RectangleF alan)
    {
        if (_tur != ButonTuru.Simge) return Tema.Yuvarlak(alan, Tema.Px(this, KoseYaricapi));
        // Simge butonu: kare ise daire, değilse hap biçimi.
        return Tema.Yuvarlak(alan, Math.Min(alan.Width, alan.Height) / 2f);
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        g.Clear(ArkaPlan);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var alan = SekilAlani();
        using (var yol = SekilYolu(alan))
        {
            using (var zemin = new SolidBrush(ZeminRengi())) g.FillPath(zemin, yol);
            DalgalariCiz(g, yol);
            if (KenarRengi() is { } kenar)
            {
                using var kalem = new Pen(kenar);
                g.DrawPath(kalem, yol);
            }
        }

        IcerikCiz(g, Rectangle.Round(alan), YaziRengi());

        // Odak halkası yalnızca klavyeyle gezinirken (Tab) görünür; fareyle tıklayınca çıkmaz.
        if (Focused && ShowFocusCues) OdakHalkasiCiz(g, alan);

        // Solma: zemin düz renk olduğu için üstüne o renkte yarı saydam bir örtü çizmek, butonu tam olarak soldurur.
        if (_opaklik < 1)
        {
            using var ortu = new SolidBrush(Yumusatma.Saydamlastir(ArkaPlan, 1 - _opaklik));
            g.FillRectangle(ortu, ClientRectangle);
        }
    }

    private void DalgalariCiz(Graphics g, GraphicsPath yol)
    {
        if (_dalgalar.Count == 0) return;
        var eskiKirpma = g.Clip;
        g.SetClip(yol); // dalga butonun yuvarlak köşelerinden taşmasın
        foreach (var dalga in _dalgalar)
        {
            // Yarıçap, tıklanan noktadan en uzak köşeye kadar büyür; bu sırada saydamlaşarak söner.
            var enUzak = Math.Sqrt(Math.Pow(Math.Max(dalga.Merkez.X, Width - dalga.Merkez.X), 2)
                                   + Math.Pow(Math.Max(dalga.Merkez.Y, Height - dalga.Merkez.Y), 2));
            var r = (float)Yumusatma.Ara(Tema.Px(this, 4), enUzak, dalga.Ilerleme);
            using var firca = new SolidBrush(Yumusatma.Saydamlastir(Color.White, 0.28 * (1 - dalga.Ilerleme)));
            g.FillEllipse(firca, dalga.Merkez.X - r, dalga.Merkez.Y - r, 2 * r, 2 * r);
        }
        g.Clip = eskiKirpma;
    }

    private void OdakHalkasiCiz(Graphics g, RectangleF alan)
    {
        // Birincil butonun vurgu renkli zemininde vurgu renkli halka görünmez; orada beyaz halka kullanılır.
        var renk = _tur == ButonTuru.Birincil ? Yumusatma.Saydamlastir(Tema.VurguYazi, 0.9) : Tema.Vurgu;
        var kalinlik = Tema.Px(this, 2);
        var ic = RectangleF.Inflate(alan, -kalinlik / 2f - 1, -kalinlik / 2f - 1);
        using var yol = SekilYolu(ic);
        using var kalem = new Pen(renk, kalinlik);
        g.DrawPath(kalem, yol);
    }

    /// <summary>Simge ve yazıyı çizer. Alt sınıflar (ör. Gönder/Durdur butonu) farklı içerik çizebilir.</summary>
    protected virtual void IcerikCiz(Graphics g, Rectangle alan, Color renk)
    {
        const TextFormatFlags Bicim = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding
                                      | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
        var simgeFontu = _tur switch
        {
            ButonTuru.Simge => Font,
            ButonTuru.KucukSimge => Tema.SimgeFontu(Tema.KucukSimgeBoyutu),
            _ => Tema.SimgeFontu(Font.SizeInPoints * 0.95f)
        };

        var simgeGenisligi = _simge.Length == 0 ? 0 : TextRenderer.MeasureText(g, _simge, simgeFontu, Size.Empty, TextFormatFlags.NoPadding).Width;
        var yaziGenisligi = Text.Length == 0 ? 0 : TextRenderer.MeasureText(g, Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width;
        var aralik = simgeGenisligi > 0 && yaziGenisligi > 0 ? Tema.Px(this, Tema.Bosluk.S) : 0;
        var toplam = simgeGenisligi + aralik + yaziGenisligi;

        // Sola yaslı butonda içerik Padding.Left'ten, diğerlerinde ortadan başlar.
        var solaYasli = TextAlign is ContentAlignment.MiddleLeft or ContentAlignment.TopLeft or ContentAlignment.BottomLeft;
        var x = solaYasli ? alan.X + Padding.Left : alan.X + (alan.Width - toplam) / 2;

        if (simgeGenisligi > 0)
        {
            // Simge yazı tipinin karakterleri satır kutusunun üst yarısına yakın durur; ortalı görünsün diye 1 px aşağı alınır.
            TextRenderer.DrawText(g, _simge, simgeFontu, new Rectangle(x, alan.Y + Tema.Px(this, 1), simgeGenisligi + 1, alan.Height),
                renk, Bicim | TextFormatFlags.HorizontalCenter);
            x += simgeGenisligi + aralik;
        }
        if (yaziGenisligi > 0)
        {
            var sag = Math.Min(alan.Right - Padding.Right, x + yaziGenisligi + 2);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(x, alan.Y, Math.Max(0, sag - x), alan.Height), renk, Bicim | TextFormatFlags.NoPrefix);
        }
    }
}
