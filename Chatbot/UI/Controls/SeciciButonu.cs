using System.Drawing.Drawing2D;
using Chatbot.UI.Animasyonlar;

namespace Chatbot.UI.Controls;

/// <summary>
/// Üst çubuktaki rol ve model seçicisi: köşeleri yuvarlak bir buton (simge · ad · isteğe bağlı rozet · ok) ve
/// tıklanınca altında açılan, temaya uygun bir menü (<see cref="SecimMenusu"/>). Standart ComboBox'ın yerini alır:
/// <list type="bullet">
/// <item>Fare üzerine gelince zemin ve kenarlık yumuşakça belirginleşir (<see cref="AnimasyonluDeger"/>).</item>
/// <item>Klavye: Tab ile odaklanır (odak halkası), Enter / Boşluk / Alt+↓ / F4 / ↓ menüyü açar; menüde ↑/↓ gezer,
/// Enter seçer, Esc kapatıp odağı butona geri verir.</item>
/// <item>Fare tekerleği kapalı butonun üzerinde seçimi DEĞİŞTİRMEZ (ComboBox'taki yaygın kaza).</item>
/// <item>Genişlik içeriğe göre ayarlanır ama <see cref="EnFazlaGenislik"/>'i geçmez; ad sığmazsa "…" ile kısalır.</item>
/// </list>
/// Yalnızca kullanıcı seçim yapınca <see cref="Secildi"/> olayı gelir; kod içinden <see cref="SeciliId"/>'ye değer
/// vermek olay tetiklemez (ComboBox'taki "programatik seçim" bayraklarına gerek kalmaz).
/// </summary>
internal sealed class SeciciButonu : Control, ITemaUyumlu
{
    private readonly AnimasyonluDeger _uzerinde;
    private readonly SecimMenusu _menu = new();
    private AcilirKart? _kart;
    private IReadOnlyList<SecimOgesi> _ogeler = Array.Empty<SecimOgesi>();
    private string? _seciliId;
    private string _bosMetin = "Seçilmedi";
    private int _enFazlaGenislik;
    private long _sonKapanis;

    /// <param name="menuBasligi">Açılan menünün üstündeki küçük başlık ("Rol seç").</param>
    public SeciciButonu(string menuBasligi)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.ButtonDropDown;
        Font = Tema.KucukKalin;
        _uzerinde = new AnimasyonluDeger(this, AnimasyonluButon.UzerindeSuresiMs);
        _enFazlaGenislik = Tema.Px(this, 220);
        _menu.Baslik = menuBasligi;
        _menu.OgeSecildi += (_, secim) => MenudenSecildi(secim.Oge, secim.Klavyeyle);
        _menu.KapatIstendi += (_, _) => MenuyuKapat(ToolStripDropDownCloseReason.Keyboard);
        Height = Tema.Px(this, 34);
        GenisligiGuncelle();
    }

    /// <summary>Kullanıcı menüden bir seçenek seçti (eylemler hariç). Seçili öğe zaten güncellenmiştir.</summary>
    public event EventHandler<SecimOgesi>? Secildi;

    /// <summary>Kullanıcı menünün altındaki bir eyleme ("Model ekle…") tıkladı.</summary>
    public event EventHandler<SecimOgesi>? EylemSecildi;

    /// <summary>Menü kapandı. Değer: klavyeyle mi kapandı? (Öyleyse odak butona döner.)</summary>
    public event EventHandler<bool>? MenuKapandi;

    /// <summary>Menüdeki satırlar (seçenekler ve eylemler).</summary>
    public IReadOnlyList<SecimOgesi> Ogeler
    {
        get => _ogeler;
        set
        {
            _ogeler = value;
            _menu.Ogeler = value;
            GuncelleVeCiz();
        }
    }

    /// <summary>Seçili seçeneğin kimliği. Değer vermek <see cref="Secildi"/> olayını tetiklemez.</summary>
    public string? SeciliId
    {
        get => _seciliId;
        set
        {
            _seciliId = value;
            _menu.SeciliId = value;
            GuncelleVeCiz();
        }
    }

    /// <summary>Seçili seçenek; seçim yoksa veya listede bulunmuyorsa null.</summary>
    public SecimOgesi? SeciliOge => _ogeler.FirstOrDefault(o => !o.Eylem && o.Id == _seciliId);

    /// <summary>Seçili öğe yokken butonda soluk renkle yazan metin ("Model yok").</summary>
    public string BosMetin
    {
        get => _bosMetin;
        set
        {
            _bosMetin = value;
            GuncelleVeCiz();
        }
    }

    /// <summary>Butonun en fazla genişliği (piksel). Dar pencerede küçültülür.</summary>
    public int EnFazlaGenislik
    {
        get => _enFazlaGenislik;
        set
        {
            if (_enFazlaGenislik == value) return;
            _enFazlaGenislik = value;
            GenisligiGuncelle();
        }
    }

    /// <summary>Açılan menünün genişliği (96 DPI'da); buton daha genişse butonun genişliği kullanılır.</summary>
    public int MenuGenisligi { get; set; } = 340;

    /// <summary>Menü şu an açık mı?</summary>
    public bool MenuAcik => _kart is { Visible: true };

    /// <summary>Menünün içeriği (testler ve ekran görüntüsü için).</summary>
    internal SecimMenusu Menu => _menu;

    public void TemaUygula()
    {
        BackColor = Parent?.BackColor ?? Tema.Yuzey;
        _menu.TemaUygula();
        Invalidate();
    }

    protected override void OnParentBackColorChanged(EventArgs e)
    {
        base.OnParentBackColorChanged(e);
        TemaUygula();
    }

    private void GuncelleVeCiz()
    {
        var oge = SeciliOge;
        Text = oge?.Baslik ?? _bosMetin;
        AccessibleName = $"{_menu.Baslik}: {Text}";
        AccessibleDescription = oge?.Aciklama;
        GenisligiGuncelle();
        Invalidate();
    }

    // ---------------------------------------------------------------- Ölçüler

    private int IcBosluk => Tema.Px(this, 10);
    private int SimgeGenisligi => Tema.Px(this, 18);
    private int Aralik => Tema.Px(this, 7);
    private int OkGenisligi => Tema.Px(this, 12);

    private int RozetGenisligi(string? rozet) => rozet is null
        ? 0
        : TextRenderer.MeasureText(rozet, Tema.CokKucuk, Size.Empty, TextFormatFlags.NoPadding).Width + Tema.Px(this, 12);

    /// <summary>İçeriğin tamamının sığacağı genişlik; <see cref="EnFazlaGenislik"/> ile sınırlanır.</summary>
    private void GenisligiGuncelle()
    {
        var oge = SeciliOge;
        var yazi = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width;
        var rozet = RozetGenisligi(oge?.Rozet);
        // +2: çizimde ölçülen yazıya eklenen pay (bkz. OnPaint); yoksa rozet 2 piksel farkla sığmaz sayılır.
        var istenen = IcBosluk + SimgeGenisligi + Aralik + yazi + 2 + (rozet > 0 ? Aralik + rozet : 0) + Aralik + OkGenisligi + IcBosluk;
        Width = Math.Clamp(istenen, Tema.Px(this, 96), Math.Max(Tema.Px(this, 96), _enFazlaGenislik));
    }

    // ---------------------------------------------------------------- Menü

    /// <summary>Menüyü butonun altında açar. Klavyeyle açılınca seçili satır vurgulanır.</summary>
    public void MenuyuAc(bool klavyeyle)
    {
        if (!Enabled || MenuAcik || _ogeler.Count == 0) return;
        if (_kart is null)
        {
            _kart = new AcilirKart(_menu);
            _kart.Closed += (_, e) => MenuKapandiginda(e.CloseReason);
        }
        Tema.AgacaUygula(_menu);
        _menu.Width = Math.Max(Width, Tema.Px(this, MenuGenisligi));
        _menu.Ogeler = _ogeler; // vurgu ve kaydırma sıfırlansın
        _menu.SeciliId = _seciliId;
        _menu.VurguluIndeks = klavyeyle ? Math.Max(0, _menu.SeciliIndeks) : -1;
        _kart.Show(this, MenuKonumu());
        _menu.Focus();
        Invalidate();
    }

    /// <summary>
    /// Menünün sol üst köşesi (buton koordinatlarında): butonun hemen altı, sola hizalı. Pencerenin sağ kenarından
    /// taşacaksa menü butonun sağ kenarına hizalanır (model seçici sağdaki butonların yanında durur).
    /// </summary>
    internal Point MenuKonumu()
    {
        var y = Height + Tema.Px(this, 6);
        var kartGenisligi = _menu.Width + 2;
        if (FindForm() is { } form)
        {
            var formSagi = form.RectangleToScreen(form.ClientRectangle).Right - Tema.Px(this, 8);
            if (PointToScreen(Point.Empty).X + kartGenisligi > formSagi) return new Point(Width - kartGenisligi, y);
        }
        return new Point(0, y);
    }

    public void MenuyuKapat(ToolStripDropDownCloseReason neden = ToolStripDropDownCloseReason.CloseCalled)
    {
        if (MenuAcik) _kart!.Close(neden);
    }

    private void MenuKapandiginda(ToolStripDropDownCloseReason neden)
    {
        // Butona tıklanınca menü önce "dışarı tıklandı" diye kapanır, ardından aynı tıklama butona ulaşır;
        // hemen yeniden açılmasın diye kapanış zamanı saklanır (bkz. OnMouseDown).
        if (neden == ToolStripDropDownCloseReason.AppClicked) _sonKapanis = Environment.TickCount64;
        var klavyeyle = neden == ToolStripDropDownCloseReason.Keyboard;
        if (klavyeyle && !IsDisposed && CanFocus) Focus();
        Invalidate();
        MenuKapandi?.Invoke(this, klavyeyle);
    }

    private void MenudenSecildi(SecimOgesi oge, bool klavyeyle)
    {
        MenuyuKapat(klavyeyle ? ToolStripDropDownCloseReason.Keyboard : ToolStripDropDownCloseReason.ItemClicked);
        if (oge.Eylem)
        {
            EylemSecildi?.Invoke(this, oge);
            return;
        }
        if (oge.Id == _seciliId) return; // aynı seçenek: değişiklik yok
        SeciliId = oge.Id;
        Secildi?.Invoke(this, oge);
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

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        // Bu tıklama az önce menüyü kapattıysa (menü açıkken butona tıklandı) yeniden açma: buton aç/kapa gibi davranır.
        if (Environment.TickCount64 - _sonKapanis < 250) return;
        MenuyuAc(klavyeyle: false);
    }

    /// <summary>Tekerlek seçimi değiştirmez; olay işlendi sayılır ki üst kontrole de geçmesin.</summary>
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (e is HandledMouseEventArgs islenen) islenen.Handled = true;
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Up or Keys.Down or Keys.Enter or Keys.Space || base.IsInputKey(keyData);

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
        (Focused && TusIsle(keyData)) || base.ProcessCmdKey(ref msg, keyData);

    /// <summary>Kapalı butonda menüyü açan tuşlar; işlendiyse true. Testler doğrudan çağırır.</summary>
    internal bool TusIsle(Keys tus)
    {
        if (tus is Keys.Enter or Keys.Space or Keys.F4 or Keys.Down or Keys.Up or (Keys.Alt | Keys.Down))
        {
            MenuyuAc(klavyeyle: true);
            return true;
        }
        return false;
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

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        // Yanıt akarken seçiciler kilitlenir; açık menü de kapanır.
        if (!Enabled) MenuyuKapat();
        _uzerinde.Ayarla(0);
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        GenisligiGuncelle();
    }

    // ---------------------------------------------------------------- Çizim

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var acik = MenuAcik;
        var uzerinde = acik ? 1 : _uzerinde.Deger;
        var alan = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var yol = Tema.Yuvarlak(alan, Tema.Px(this, Tema.Yaricap.Orta)))
        {
            var zemin = Enabled ? Yumusatma.RenkAra(Tema.GirdiZemin, Tema.SimgeUzerinde, uzerinde) : Tema.GirdiZemin;
            using (var firca = new SolidBrush(zemin)) g.FillPath(firca, yol);
            var odakta = Focused && ShowFocusCues;
            var kenarRengi = odakta || acik ? Tema.Vurgu : Yumusatma.RenkAra(Tema.Cizgi, Tema.IkincilKenarUzerinde, uzerinde);
            using var kalem = new Pen(kenarRengi, odakta ? Tema.Px(this, 2) : 1);
            g.DrawPath(kalem, yol);
        }

        var oge = SeciliOge;
        var yaziRengi = !Enabled ? Tema.PasifYazi : oge is null ? Tema.Soluk : Tema.Yazi;
        var x = IcBosluk;

        // Simge: seçili öğenin simgesi, tek renkli ve soluk; üzerine gelince tam renk.
        var simge = oge?.Simge ?? _ogeler.FirstOrDefault(o => !o.Eylem)?.Simge ?? "";
        var simgeRengi = !Enabled ? Tema.PasifYazi : Yumusatma.RenkAra(Tema.Soluk, Tema.Yazi, uzerinde);
        TextRenderer.DrawText(g, simge, Tema.SimgeFontu(10F), new Rectangle(x, 1, SimgeGenisligi, Height), simgeRengi,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        x += SimgeGenisligi + Aralik;

        // Ok sağ kenarda; rozet okun solunda; ad kalan alana sığdırılır.
        var okX = Width - IcBosluk - OkGenisligi;
        TextRenderer.DrawText(g, acik ? "" : Simgeler.Asagi, Tema.SimgeFontu(7F), new Rectangle(okX, 1, OkGenisligi, Height),
            Enabled ? Tema.Soluk : Tema.PasifYazi, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        // Ad tam sığmıyorsa önce rozet gizlenir (dar pencerede "qw… 3.1B" yerine "qwen2.5:3b"); ad yine sığmazsa "…" ile kısalır.
        var tamYazi = TextRenderer.MeasureText(g, Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width + 2;
        var rozetGenisligi = RozetGenisligi(oge?.Rozet);
        if (rozetGenisligi > 0 && x + tamYazi + Aralik + rozetGenisligi > okX - Aralik) rozetGenisligi = 0;
        var yaziSonu = okX - Aralik - (rozetGenisligi > 0 ? rozetGenisligi + Aralik : 0);
        var yaziGenisligi = Math.Min(tamYazi, yaziSonu - x);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(x, 0, Math.Max(0, yaziGenisligi), Height), yaziRengi,
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        if (rozetGenisligi > 0 && oge?.Rozet is { } rozet)
        {
            var rx = x + Math.Max(0, yaziGenisligi) + Aralik;
            var yazi = TextRenderer.MeasureText(g, rozet, Tema.CokKucuk, Size.Empty, TextFormatFlags.NoPadding);
            var h = yazi.Height + Tema.Px(this, 3);
            var rozetAlani = new RectangleF(rx, (Height - h) / 2f, rozetGenisligi, h);
            using (var yol = Tema.Yuvarlak(rozetAlani, h / 2f))
            using (var firca = new SolidBrush(Enabled ? Tema.VurguZemin : Tema.PasifZemin))
                g.FillPath(firca, yol);
            TextRenderer.DrawText(g, rozet, Tema.CokKucuk, Rectangle.Round(rozetAlani), Enabled ? Tema.Vurgu : Tema.PasifYazi,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _kart?.Dispose();
            _menu.Dispose();
        }
        base.Dispose(disposing);
    }
}
