using System.Drawing.Drawing2D;
using Chatbot.UI.Animasyonlar;

namespace Chatbot.UI.Controls;

/// <summary>
/// Seçici butonun (<see cref="SeciciButonu"/>) açtığı menünün içeriği: başlık, seçenek satırları, ayırıcılar ve
/// alttaki eylemler. Her seçenek satırında yumuşak renkli kare içinde tek renkli simge, kalın ad, isteğe bağlı rozet,
/// altında gri açıklama ve secili öğede sağda onay işareti bulunur.
/// <list type="bullet">
/// <item>Fare üzerindeki satırın zemini hafif vurgu tonuna yumuşakça geçer; önceki satır aynı anda söner.</item>
/// <item>Klavye: ↑/↓ satırlar arasında gezer, Home/End uçlara gider, Enter/Boşluk seçer, Esc kapatır.</item>
/// <item>İçerik sığmazsa fare tekerleği ile kaydırılır; sağda ince bir kaydırma göstergesi çizilir.</item>
/// </list>
/// Kontrol kendisi açılır pencere değildir; <see cref="AcilirKart"/> içinde gösterilir.
/// </summary>
internal sealed class SecimMenusu : Control, ITemaUyumlu
{
    private const int VurguSuresiMs = 120;
    private const TextFormatFlags TekSatir = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis
                                             | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;

    private IReadOnlyList<SecimOgesi> _ogeler = Array.Empty<SecimOgesi>();
    private string? _seciliId;
    private string _baslik = "";
    private int _vurgulu = -1;
    private int _onceki = -1;
    private int _kaydirma;
    private readonly AnimasyonluDeger _gecis;

    public SecimMenusu()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        AccessibleRole = AccessibleRole.List;
        _gecis = new AnimasyonluDeger(this, VurguSuresiMs);
        _gecis.Ayarla(1);
        Width = Tema.Px(this, 320);
        TemaUygula();
    }

    /// <summary>Bir satır fareyle veya klavyeyle seçildi. İkinci değer: klavyeyle mi seçildi?</summary>
    public event EventHandler<(SecimOgesi Oge, bool Klavyeyle)>? OgeSecildi;

    /// <summary>Esc veya Tab'a basıldı; menü kapatılmalı.</summary>
    public event EventHandler? KapatIstendi;

    /// <summary>Menünün üstündeki küçük başlık ("Rol seç"); boşsa başlık satırı olmaz.</summary>
    public string Baslik
    {
        get => _baslik;
        set
        {
            _baslik = value;
            AccessibleName = value;
            BoyutuGuncelle();
        }
    }

    public IReadOnlyList<SecimOgesi> Ogeler
    {
        get => _ogeler;
        set
        {
            _ogeler = value;
            _vurgulu = _onceki = -1;
            _kaydirma = 0;
            BoyutuGuncelle();
        }
    }

    /// <summary>Onay işaretiyle gösterilen öğenin kimliği.</summary>
    public string? SeciliId
    {
        get => _seciliId;
        set
        {
            _seciliId = value;
            Invalidate();
        }
    }

    /// <summary>Menünün en fazla yüksekliği (96 DPI'da); içerik daha uzunsa kaydırılır.</summary>
    public int EnFazlaYukseklik { get; set; } = 460;

    /// <summary>Vurgulu (fare üzerinde veya klavyeyle gelinmiş) satırın sırası; yoksa -1.</summary>
    public int VurguluIndeks
    {
        get => _vurgulu;
        set => VurguyuTasi(value, animasyonlu: false);
    }

    /// <summary>Seçili öğenin sırası; yoksa -1.</summary>
    public int SeciliIndeks => IndeksBul(_seciliId);

    public void TemaUygula()
    {
        BackColor = Tema.Yuzey;
        Invalidate();
    }

    private int IndeksBul(string? id)
    {
        if (id is null) return -1;
        for (var i = 0; i < _ogeler.Count; i++)
            if (!_ogeler[i].Eylem && _ogeler[i].Id == id) return i;
        return -1;
    }

    // ---------------------------------------------------------------- Ölçüler

    private int Ic => Tema.Px(this, 6);
    private int BaslikYuksekligi => _baslik.Length == 0 ? 0 : Tema.Px(this, 30);
    private int AyiriciYuksekligi => Tema.Px(this, 9);
    private int SimgeBoyu => Tema.Px(this, 32);
    private int SatirIc => Tema.Px(this, 10);

    private int SatirYuksekligi(SecimOgesi oge) =>
        oge.Eylem ? Tema.Px(this, 36) : Tema.Px(this, oge.Aciklama is null ? 42 : 52);

    /// <summary>İçeriğin tamamının (kaydırmasız) yüksekliği.</summary>
    private int IcerikYuksekligi =>
        Ic + BaslikYuksekligi + _ogeler.Sum(o => SatirYuksekligi(o) + (o.AyiriciOncesi ? AyiriciYuksekligi : 0)) + Ic;

    private int EnFazlaKaydirma => Math.Max(0, IcerikYuksekligi - Height);

    /// <summary>Satırların içerikteki (kaydırma uygulanmamış) dikdörtgenleri.</summary>
    internal IReadOnlyList<Rectangle> SatirAlanlari()
    {
        var alanlar = new List<Rectangle>(_ogeler.Count);
        var y = Ic + BaslikYuksekligi;
        foreach (var oge in _ogeler)
        {
            if (oge.AyiriciOncesi) y += AyiriciYuksekligi;
            var h = SatirYuksekligi(oge);
            alanlar.Add(new Rectangle(Ic, y, Width - 2 * Ic, h));
            y += h;
        }
        return alanlar;
    }

    private void BoyutuGuncelle()
    {
        Height = Math.Min(IcerikYuksekligi, Tema.Px(this, EnFazlaYukseklik));
        _kaydirma = Math.Clamp(_kaydirma, 0, EnFazlaKaydirma);
        Invalidate();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        _kaydirma = Math.Clamp(_kaydirma, 0, EnFazlaKaydirma);
    }

    /// <summary>Ekrandaki bir noktanın üstündeki satırın sırası; yoksa -1.</summary>
    internal int SatirBul(Point nokta)
    {
        var alanlar = SatirAlanlari();
        for (var i = 0; i < alanlar.Count; i++)
        {
            var alan = alanlar[i];
            alan.Offset(0, -_kaydirma);
            if (alan.Contains(nokta)) return i;
        }
        return -1;
    }

    // ---------------------------------------------------------------- Vurgu ve kaydırma

    private void VurguyuTasi(int yeni, bool animasyonlu)
    {
        if (yeni < -1 || yeni >= _ogeler.Count) yeni = -1;
        if (yeni == _vurgulu) return;
        _onceki = _vurgulu;
        _vurgulu = yeni;
        if (animasyonlu)
        {
            _gecis.Ayarla(0);
            _gecis.Hedefle(1);
        }
        else
        {
            _gecis.Ayarla(1);
        }
        if (yeni >= 0) GorunurYap(yeni);
        Invalidate();
    }

    /// <summary>Klavyeyle gelinen satır görünür alanın dışındaysa kaydırılır.</summary>
    private void GorunurYap(int indeks)
    {
        var alan = SatirAlanlari()[indeks];
        if (alan.Top - Ic < _kaydirma) _kaydirma = Math.Max(0, alan.Top - Ic - (indeks == 0 ? BaslikYuksekligi : 0));
        else if (alan.Bottom + Ic > _kaydirma + Height) _kaydirma = Math.Min(EnFazlaKaydirma, alan.Bottom + Ic - Height);
    }

    /// <summary>Vurguyu bir sonraki/önceki satıra taşır; uçlarda başa/sona döner.</summary>
    internal void VurguyuKaydir(int yon)
    {
        if (_ogeler.Count == 0) return;
        var baslangic = _vurgulu >= 0 ? _vurgulu : (yon > 0 ? -1 : _ogeler.Count);
        var yeni = ((baslangic + yon) % _ogeler.Count + _ogeler.Count) % _ogeler.Count;
        VurguyuTasi(yeni, animasyonlu: true);
    }

    // ---------------------------------------------------------------- Fare

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var satir = SatirBul(e.Location);
        Cursor = satir >= 0 ? Cursors.Hand : Cursors.Default;
        if (satir >= 0) VurguyuTasi(satir, animasyonlu: true);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        VurguyuTasi(-1, animasyonlu: true);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left) return;
        var satir = SatirBul(e.Location);
        if (satir >= 0) OgeSecildi?.Invoke(this, (_ogeler[satir], false));
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (EnFazlaKaydirma == 0) return;
        _kaydirma = Math.Clamp(_kaydirma - Math.Sign(e.Delta) * Tema.Px(this, 48), 0, EnFazlaKaydirma);
        Invalidate();
    }

    // ---------------------------------------------------------------- Klavye

    /// <summary>
    /// Menü tuşları burada yakalanır: menü bir <see cref="ToolStripDropDown"/> içinde olduğu için ok tuşları aksi hâlde
    /// açılır pencerenin kendi öğe gezintisine gider. Testler bu metodu doğrudan çağırır.
    /// </summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
        TusIsle(keyData) || base.ProcessCmdKey(ref msg, keyData);

    /// <summary>Tuşu işler; işlendiyse true.</summary>
    internal bool TusIsle(Keys tus)
    {
        switch (tus)
        {
            case Keys.Down:
                VurguyuKaydir(1);
                return true;
            case Keys.Up:
                VurguyuKaydir(-1);
                return true;
            case Keys.Home:
                VurguyuTasi(_ogeler.Count > 0 ? 0 : -1, animasyonlu: true);
                return true;
            case Keys.End:
                VurguyuTasi(_ogeler.Count - 1, animasyonlu: true);
                return true;
            case Keys.Enter or Keys.Space:
                if (_vurgulu >= 0) OgeSecildi?.Invoke(this, (_ogeler[_vurgulu], true));
                return true;
            case Keys.Escape or Keys.Tab or (Keys.Shift | Keys.Tab) or (Keys.Alt | Keys.Up) or Keys.F4:
                KapatIstendi?.Invoke(this, EventArgs.Empty);
                return true;
        }
        return false;
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Up or Keys.Down or Keys.Enter or Keys.Space or Keys.Home or Keys.End || base.IsInputKey(keyData);

    // ---------------------------------------------------------------- Çizim

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.TranslateTransform(0, -_kaydirma);

        if (_baslik.Length > 0)
        {
            var baslikAlani = new Rectangle(Ic + SatirIc, Ic, Width - 2 * (Ic + SatirIc), BaslikYuksekligi);
            TextRenderer.DrawText(g, _baslik, Tema.CokKucuk, baslikAlani, Tema.Soluk, TekSatir);
        }

        var alanlar = SatirAlanlari();
        using var cizgi = new Pen(Tema.Cizgi);
        for (var i = 0; i < _ogeler.Count; i++)
        {
            var oge = _ogeler[i];
            var alan = alanlar[i];
            if (oge.AyiriciOncesi)
            {
                var y = alan.Top - AyiriciYuksekligi / 2 - 1;
                g.DrawLine(cizgi, alan.Left + SatirIc, y, alan.Right - SatirIc, y);
            }
            if (alan.Bottom < _kaydirma || alan.Top > _kaydirma + Height) continue; // görünmeyen satır
            SatirCiz(g, oge, alan, VurguDegeri(i), secili: !oge.Eylem && oge.Id == _seciliId);
        }

        g.ResetTransform();
        if (EnFazlaKaydirma > 0) KaydirmaGostergesiCiz(g);
    }

    /// <summary>Satırın vurgu oranı: yeni vurgulanan satır belirir, önceki söner.</summary>
    private double VurguDegeri(int indeks) =>
        indeks == _vurgulu ? _gecis.Deger : indeks == _onceki ? 1 - _gecis.Deger : 0;

    private void SatirCiz(Graphics g, SecimOgesi oge, Rectangle alan, double vurgu, bool secili)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (vurgu > 0)
        {
            using var yol = Tema.Yuvarlak(alan, Tema.Px(this, Tema.Yaricap.Orta));
            using var zemin = new SolidBrush(Yumusatma.Saydamlastir(Tema.VurguZemin, vurgu));
            g.FillPath(zemin, yol);
        }

        // Simge sütunu: seçeneklerde yumuşak renkli kare, eylemlerde yalnızca simge (aynı hizada).
        var simgeX = alan.X + SatirIc;
        var simgeAlani = new RectangleF(simgeX, alan.Y + (alan.Height - SimgeBoyu) / 2f, SimgeBoyu, SimgeBoyu);
        if (oge.Eylem)
        {
            var renk = Yumusatma.RenkAra(Tema.Soluk, Tema.Yazi, vurgu);
            TextRenderer.DrawText(g, oge.Simge, Tema.SimgeFontu(10F), Rectangle.Round(simgeAlani) with { Y = (int)simgeAlani.Y + 1 }, renk,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
        else
        {
            var zemin = secili ? Tema.VurguZemin : Yumusatma.RenkAra(Tema.GirdiZemin, Tema.Yuzey, vurgu);
            var kenar = secili ? Yumusatma.Saydamlastir(Tema.Vurgu, 0.35) : Tema.Cizgi;
            var simgeRengi = secili ? Tema.Vurgu : Yumusatma.RenkAra(Tema.Soluk, Tema.Yazi, vurgu);
            Tema.SimgeKaresiCiz(g, simgeAlani, oge.Simge, 11F, zemin, simgeRengi, Tema.Px(this, 8), kenar);
        }

        // Sağda onay işareti (secili seçenek) veya eylemin kısayolu.
        var sagBosluk = Tema.Px(this, 28);
        var yaziX = simgeX + SimgeBoyu + Tema.Px(this, 12);
        var yaziGenisligi = alan.Right - SatirIc - sagBosluk - yaziX;
        if (secili)
        {
            var onay = new Rectangle(alan.Right - SatirIc - sagBosluk, alan.Y, sagBosluk, alan.Height);
            TextRenderer.DrawText(g, Simgeler.Onay, Tema.SimgeFontu(10F), onay with { Y = onay.Y + 1 }, Tema.Vurgu,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        if (oge.Eylem)
        {
            if (oge.Rozet is { } kisayol)
            {
                var olcu = TextRenderer.MeasureText(g, kisayol, Tema.CokKucuk, Size.Empty, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, kisayol, Tema.CokKucuk,
                    new Rectangle(alan.Right - SatirIc - olcu.Width, alan.Y, olcu.Width, alan.Height), Tema.Soluk, TekSatir);
            }
            TextRenderer.DrawText(g, oge.Baslik, Tema.Kucuk, new Rectangle(yaziX, alan.Y, yaziGenisligi, alan.Height), Tema.Yazi, TekSatir);
            return;
        }

        // Ad (+ rozet) ve altında açıklama (+ yeşil ipucu).
        var adYuksekligi = TextRenderer.MeasureText(g, "Ag", Tema.KucukKalin, Size.Empty, TextFormatFlags.NoPadding).Height;
        var aciklamaYuksekligi = oge.Aciklama is null ? 0 : TextRenderer.MeasureText(g, "Ag", Tema.CokKucuk, Size.Empty, TextFormatFlags.NoPadding).Height;
        var aralik = oge.Aciklama is null ? 0 : Tema.Px(this, 2);
        var ustY = alan.Y + (alan.Height - adYuksekligi - aralik - aciklamaYuksekligi) / 2;

        var rozetGenisligi = oge.Rozet is null ? 0 : RozetGenisligi(g, oge.Rozet);
        var adGenisligi = Math.Min(TextRenderer.MeasureText(g, oge.Baslik, Tema.KucukKalin, Size.Empty, TextFormatFlags.NoPadding).Width + 2,
            yaziGenisligi - (rozetGenisligi > 0 ? rozetGenisligi + Tema.Px(this, 8) : 0));
        TextRenderer.DrawText(g, oge.Baslik, Tema.KucukKalin, new Rectangle(yaziX, ustY, Math.Max(0, adGenisligi), adYuksekligi), Tema.Yazi, TekSatir);
        if (oge.Rozet is { } rozet)
            RozetCiz(g, rozet, new Rectangle(yaziX + adGenisligi + Tema.Px(this, 8), ustY, rozetGenisligi, adYuksekligi));

        if (oge.Aciklama is { } aciklama)
        {
            var y = ustY + adYuksekligi + aralik;
            var ipucuGenisligi = 0;
            if (oge.Ipucu is { } ipucu)
            {
                // İpucu (ör. "yüklü · GPU") sağda, başında küçük yeşil bir noktayla yazılır; açıklama kalan yere sığdırılır.
                var olcu = TextRenderer.MeasureText(g, ipucu, Tema.CokKucuk, Size.Empty, TextFormatFlags.NoPadding);
                var nokta = Tema.Px(this, 6);
                ipucuGenisligi = nokta + Tema.Px(this, 5) + olcu.Width + Tema.Px(this, 10);
                var ipucuX = yaziX + yaziGenisligi - olcu.Width;
                using (var firca = new SolidBrush(Tema.Basari))
                    g.FillEllipse(firca, ipucuX - nokta - Tema.Px(this, 5), y + (aciklamaYuksekligi - nokta) / 2f, nokta, nokta);
                TextRenderer.DrawText(g, ipucu, Tema.CokKucuk, new Rectangle(ipucuX, y, olcu.Width + 1, aciklamaYuksekligi), Tema.Basari, TekSatir);
            }
            TextRenderer.DrawText(g, aciklama, Tema.CokKucuk, new Rectangle(yaziX, y, Math.Max(0, yaziGenisligi - ipucuGenisligi), aciklamaYuksekligi),
                Tema.Soluk, TekSatir);
        }
    }

    private int RozetGenisligi(Graphics g, string rozet) =>
        TextRenderer.MeasureText(g, rozet, Tema.CokKucuk, Size.Empty, TextFormatFlags.NoPadding).Width + Tema.Px(this, 12);

    /// <summary>Adın yanındaki küçük hap biçimli rozet ("3.1B").</summary>
    private void RozetCiz(Graphics g, string rozet, Rectangle satir)
    {
        var yazi = TextRenderer.MeasureText(g, rozet, Tema.CokKucuk, Size.Empty, TextFormatFlags.NoPadding);
        var yukseklik = yazi.Height + Tema.Px(this, 3);
        var alan = new RectangleF(satir.X, satir.Y + (satir.Height - yukseklik) / 2f, satir.Width, yukseklik);
        using (var yol = Tema.Yuvarlak(alan, yukseklik / 2f))
        using (var firca = new SolidBrush(Tema.VurguZemin))
            g.FillPath(firca, yol);
        TextRenderer.DrawText(g, rozet, Tema.CokKucuk, Rectangle.Round(alan), Tema.Vurgu,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    private void KaydirmaGostergesiCiz(Graphics g)
    {
        var toplam = (float)IcerikYuksekligi;
        var boy = Math.Max(Tema.Px(this, 24), Height * Height / toplam);
        var y = (Height - boy) * (_kaydirma / (float)EnFazlaKaydirma);
        var genislik = Tema.Px(this, 3);
        using var yol = Tema.Yuvarlak(new RectangleF(Width - genislik - Tema.Px(this, 2), y + 2, genislik, boy - 4), genislik / 2f);
        using var firca = new SolidBrush(Tema.AnahtarKapali);
        g.FillPath(firca, yol);
    }
}
