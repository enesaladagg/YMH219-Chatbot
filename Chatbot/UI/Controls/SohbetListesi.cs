using System.Drawing.Drawing2D;
using Chatbot.Services;
using Chatbot.UI.Animasyonlar;

namespace Chatbot.UI.Controls;

/// <summary>
/// Soldaki "Sohbetler" paneli: yeni sohbet butonu, arama kutusu, kayıtlı sohbetlerin listesi
/// (başlık + göreli tarih ya da aramada bulunan alıntı) ve içe aktarma butonu. Sağ tık menüsünden
/// yeniden adlandırma, dışa aktarma ve silme istenir.
/// Panel hiçbir işi kendisi yapmaz; yalnızca olay (event) yayınlar, işi (arama dahil) ana pencere yapar.
/// <para>
/// Animasyonlar: panel <see cref="Acik"/> değişince genişliği yumuşakça değişir (içerik sola kayarak
/// gizlenir); listede fare üzerine gelinen satırın zemini yavaşça belirir; açık sohbetin solunda
/// vurgu renkli bir çubuk büyüyerek görünür.
/// </para>
/// </summary>
internal sealed class SohbetListesi : Panel, ITemaUyumlu
{
    private const string BosMetni = "Henüz kayıtlı sohbet yok.";
    private const string SonucYokMetni = "Sonuç bulunamadı";
    private const int AcmaSuresiMs = 220;

    // Panelin asıl içeriği sabit genişlikte bir iç paneldedir. Dış panel daralırken iç panel sağ kenara
    // yaslı kalır; böylece içerik ezilmez, sola doğru kayarak gizlenir.
    private readonly Panel _icerik = new();
    private readonly AnimasyonluButon _yeni = new(ButonTuru.Ikincil, "Yeni sohbet", Simgeler.Ekle);
    private readonly AramaKutusu _arama = new() { Dock = DockStyle.Fill };
    private readonly AnimasyonluButon _iceAktar = new(ButonTuru.Ikincil, "İçe aktar…", Simgeler.IceAktar);
    private readonly ListeKutusu _liste = new();
    private readonly Label _bos = new() { Text = BosMetni, AutoSize = false, TextAlign = ContentAlignment.TopCenter };
    private readonly ContextMenuStrip _menu = new();
    private readonly Panel _cizgi = new() { Dock = DockStyle.Right, Width = 1 };
    private readonly AnimasyonluDeger _uzerindeGecis;
    private readonly AnimasyonluDeger _oncekiGecis;
    private readonly AnimasyonluDeger _seciliGecis;
    private Animasyon? _genislikAnimasyonu;
    private bool _acik = true;
    private int _uzerindeIndeks = -1;
    private int _oncekiIndeks = -1;
    private Guid? _menuHedefi;
    private Guid? _seciliId;
    private string _sonArama = "";

    public SohbetListesi()
    {
        Dock = DockStyle.Left;
        Width = TamGenislik;
        Tema.Rol(this, TemaRolu.YanPanel);

        _icerik.Padding = new Padding(Tema.Px(this, Tema.Bosluk.M), Tema.Px(this, Tema.Bosluk.M), Tema.Px(this, Tema.Bosluk.M), Tema.Px(this, Tema.Bosluk.M));

        _yeni.Dock = DockStyle.Top;
        _yeni.Height = Tema.Px(this, 38);
        _yeni.TextAlign = ContentAlignment.MiddleLeft;
        _yeni.Padding = new Padding(Tema.Px(this, Tema.Bosluk.M), 0, Tema.Px(this, Tema.Bosluk.S), 0);
        _yeni.Click += (_, _) => YeniIstendi?.Invoke(this, EventArgs.Empty);

        _iceAktar.Dock = DockStyle.Bottom;
        _iceAktar.Height = Tema.Px(this, 34);
        _iceAktar.Font = Tema.Kucuk;
        _iceAktar.Click += (_, _) => IceAktarIstendi?.Invoke(this, EventArgs.Empty);

        // Arama kutusu "Yeni sohbet"in altında, üstten biraz boşlukla durur.
        var aramaAlani = new Panel { Dock = DockStyle.Top, Height = _arama.Height + Tema.Px(this, Tema.Bosluk.S), Padding = new Padding(0, Tema.Px(this, Tema.Bosluk.S), 0, 0) };
        aramaAlani.Controls.Add(_arama);
        _arama.AramaDegisti += (_, _) => AramaDegisti?.Invoke(this, EventArgs.Empty);
        _arama.Kutu.KeyDown += Arama_KeyDown;

        var baslik = new Label
        {
            Text = "SOHBETLER",
            Font = Tema.CokKucuk,
            Dock = DockStyle.Top,
            Height = Tema.Px(this, 32),
            TextAlign = ContentAlignment.BottomLeft,
            Padding = new Padding(Tema.Px(this, Tema.Bosluk.XS), 0, 0, Tema.Px(this, Tema.Bosluk.XS))
        };
        Tema.Rol(baslik, TemaRolu.SolukYazi);

        _liste.Dock = DockStyle.Fill;
        _liste.BorderStyle = BorderStyle.None;
        _liste.DrawMode = DrawMode.OwnerDrawFixed;
        _liste.ItemHeight = Tema.Px(this, 48);
        _liste.IntegralHeight = false;
        _liste.Font = Tema.Govde;
        _liste.DrawItem += OgeCiz;
        _liste.MouseMove += (_, e) => UzerindeAyarla(_liste.IndexFromPoint(e.Location));
        _liste.MouseLeave += (_, _) => UzerindeAyarla(-1);
        _liste.MouseUp += Liste_MouseUp;
        _liste.KeyDown += Liste_KeyDown;

        // Üzerine gelme ve seçim çubuğu geçişleri yalnızca ilgili satırı yeniden çizdirir.
        _uzerindeGecis = new AnimasyonluDeger(_liste, AnimasyonluButon.UzerindeSuresiMs, degisti: () => SatiriYenile(_uzerindeIndeks));
        _oncekiGecis = new AnimasyonluDeger(_liste, AnimasyonluButon.UzerindeSuresiMs, degisti: () => SatiriYenile(_oncekiIndeks));
        _seciliGecis = new AnimasyonluDeger(_liste, 200, degisti: () => SatiriYenile(SeciliIndeks));

        _bos.Dock = DockStyle.Fill;
        _bos.Font = Tema.Kucuk;
        _bos.Padding = new Padding(0, Tema.Px(this, Tema.Bosluk.L), 0, 0);
        Tema.Rol(_bos, TemaRolu.SolukYazi);

        MenuKur();

        // Dock sırası: Fill olanlar önce eklenir, kenardakiler sonra.
        var listeAlani = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, Tema.Px(this, 2), 0, Tema.Px(this, Tema.Bosluk.S)) };
        listeAlani.Controls.Add(_liste);
        listeAlani.Controls.Add(_bos);
        _icerik.Controls.Add(listeAlani);
        _icerik.Controls.Add(baslik);
        _icerik.Controls.Add(aramaAlani);
        _icerik.Controls.Add(_yeni);
        _icerik.Controls.Add(_iceAktar);
        Controls.Add(_icerik);
        Controls.Add(Tema.Rol(_cizgi, TemaRolu.Cizgi));

        TemaUygula();
        BosDurumuGuncelle();
    }

    public event EventHandler? YeniIstendi;
    public event EventHandler? IceAktarIstendi;
    public event EventHandler<Guid>? AcIstendi;
    public event EventHandler<Guid>? YenidenAdlandirIstendi;
    public event EventHandler<Guid>? MarkdownIstendi;
    public event EventHandler<Guid>? JsonIstendi;
    public event EventHandler<Guid>? SilIstendi;

    /// <summary>Arama metni değişti (kısa bir beklemeden sonra); ana pencere listeyi yeniden doldurmalı.</summary>
    public event EventHandler? AramaDegisti;

    /// <summary>Panelin açıkken genişliği.</summary>
    public int TamGenislik => Tema.Px(this, 260);

    /// <summary>
    /// Panel açık mı? Değiştirilince genişlik ~220 ms'de yumuşakça değişir; kapanma bitince panel gizlenir
    /// (Visible = false), böylece klavyeyle (Tab) gizli kontrollere geçilemez.
    /// </summary>
    public bool Acik
    {
        get => _acik;
        set => AcikAyarla(value, animasyonlu: true);
    }

    /// <summary>Genişlik animasyonu sürüyor mu? (Testler için.)</summary>
    internal bool AnimasyonSuruyor => _genislikAnimasyonu is { Bitti: false };

    public void AcikAyarla(bool acik, bool animasyonlu)
    {
        if (acik == _acik && !AnimasyonSuruyor && Visible == acik) return;
        _acik = acik;
        _genislikAnimasyonu?.Durdur();

        var hedef = acik ? TamGenislik : 0;
        if (acik && !Visible)
        {
            Width = 0;
            Visible = true;
        }
        if (!animasyonlu)
        {
            Width = hedef;
            Visible = acik;
            return;
        }

        var baslangic = Width;
        _genislikAnimasyonu = Animator.Baslat(this, AcmaSuresiMs,
            t => Width = (int)Math.Round(Yumusatma.Ara(baslangic, hedef, t)),
            YumusatmaTuru.GirisCikisKare,
            bitti: () =>
            {
                if (!_acik) Visible = false;
            });
    }

    /// <summary>İç panel sağ kenara yaslı ve hep tam genişliktedir (bkz. <see cref="_icerik"/>).</summary>
    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        var sag = Width - _cizgi.Width;
        _icerik.SetBounds(sag - (TamGenislik - _cizgi.Width), 0, TamGenislik - _cizgi.Width, Height);
    }

    /// <summary>Arama kutusundaki metin. Boşsa tüm sohbetler listelenir.</summary>
    /// <summary>Arama kutusu odakta ve içinde metin varsa Esc aramayı temizlemek için kullanılır.</summary>
    public bool AramaEscIsleyecek => _arama.Kutu.Focused && _arama.Kutu.TextLength > 0;

    public string AramaMetni
    {
        get => _arama.Metin;
        set => _arama.Kutu.Text = value;
    }

    /// <summary>Ctrl+F: arama kutusuna odaklanır ve yazılanı seçer (hemen üzerine yazılabilsin).</summary>
    public void AramayaOdaklan()
    {
        _arama.Kutu.Focus();
        _arama.Kutu.SelectAll();
    }

    /// <summary>Listede vurgulanan (ekranda açık olan) sohbet.</summary>
    public Guid? SeciliId
    {
        get => _seciliId;
        set
        {
            var degisti = value != _seciliId;
            _seciliId = value;
            // Yeni seçilen sohbetin vurgu çubuğu büyüyerek belirir.
            if (degisti && value is not null)
            {
                _seciliGecis.Ayarla(0);
                _seciliGecis.Hedefle(1);
            }
            _liste.Invalidate();
        }
    }

    /// <summary>Listede görünen sohbetler (arama varsa yalnızca bulunanlar).</summary>
    public IReadOnlyList<AramaSonucu> Sohbetler => _liste.Items.Cast<AramaSonucu>().ToList();

    /// <summary>
    /// Listeyi verilen sohbetlerle yeniden doldurur. Arama aynıysa (ör. otomatik kayıttan sonra)
    /// kaydırma konumu korunur; arama değiştiyse liste başa döner.
    /// </summary>
    public void Doldur(IReadOnlyList<AramaSonucu> sohbetler)
    {
        var ust = AramaMetni == _sonArama ? _liste.TopIndex : 0;
        _sonArama = AramaMetni;
        _liste.BeginUpdate();
        _liste.Items.Clear();
        foreach (var sonuc in sohbetler) _liste.Items.Add(sonuc);
        _liste.EndUpdate();
        if (_liste.Items.Count > 0) _liste.TopIndex = Math.Min(ust, _liste.Items.Count - 1);
        _uzerindeIndeks = _oncekiIndeks = -1;
        BosDurumuGuncelle();
    }

    public void TemaUygula()
    {
        _icerik.BackColor = Tema.YanPanel;
        _liste.BackColor = Tema.YanPanel;
        _liste.ForeColor = Tema.Yazi;
        _bos.BackColor = Tema.YanPanel;
        _menu.BackColor = Tema.Yuzey;
        _menu.ForeColor = Tema.Yazi;
        _liste.Invalidate();
    }

    /// <summary>Liste boşsa gri bir açıklama gösterilir: hiç sohbet yok mu, yoksa arama mı sonuç vermedi?</summary>
    private void BosDurumuGuncelle()
    {
        _bos.Text = _sonArama.Length > 0 ? SonucYokMetni : BosMetni;
        _bos.Visible = _liste.Items.Count == 0;
        _liste.Visible = !_bos.Visible;
    }

    private void MenuKur()
    {
        _menu.Font = Tema.Kucuk;
        _menu.ShowImageMargin = false;
        _menu.Items.Add("Yeniden adlandır…", null, (_, _) => MenuOlayi(YenidenAdlandirIstendi));
        _menu.Items.Add("Markdown olarak dışa aktar…", null, (_, _) => MenuOlayi(MarkdownIstendi));
        _menu.Items.Add("JSON olarak dışa aktar…", null, (_, _) => MenuOlayi(JsonIstendi));
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Sil", null, (_, _) => MenuOlayi(SilIstendi));
    }

    private void MenuOlayi(EventHandler<Guid>? olay)
    {
        if (_menuHedefi is { } id) olay?.Invoke(this, id);
    }

    /// <summary>Sol tık sohbeti açar; sağ tık, imlecin altındaki sohbet için menüyü gösterir.</summary>
    private void Liste_MouseUp(object? sender, MouseEventArgs e)
    {
        var indeks = _liste.IndexFromPoint(e.Location);
        if (indeks < 0 || indeks >= _liste.Items.Count) return;
        var ozet = (AramaSonucu)_liste.Items[indeks];

        if (e.Button == MouseButtons.Left)
        {
            AcIstendi?.Invoke(this, ozet.Id);
        }
        else if (e.Button == MouseButtons.Right)
        {
            _menuHedefi = ozet.Id;
            _menu.Show(_liste, e.Location);
        }
    }

    /// <summary>Klavyeyle de kullanılabilsin: Enter açar, Delete siler, F2 yeniden adlandırır.</summary>
    private void Liste_KeyDown(object? sender, KeyEventArgs e)
    {
        if (_liste.SelectedItem is not AramaSonucu ozet) return;
        var olay = e.KeyCode switch
        {
            Keys.Enter => AcIstendi,
            Keys.Delete => SilIstendi,
            Keys.F2 => YenidenAdlandirIstendi,
            _ => null
        };
        if (olay is null) return;
        e.Handled = true;
        olay.Invoke(this, ozet.Id);
    }

    /// <summary>Arama kutusunda Enter ilk sonucu açar, aşağı ok listeye geçer (klavyeyle seçim için).</summary>
    private void Arama_KeyDown(object? sender, KeyEventArgs e)
    {
        if (_liste.Items.Count == 0) return;
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true; // "ding" sesini engeller
            AcIstendi?.Invoke(this, ((AramaSonucu)_liste.Items[0]).Id);
        }
        else if (e.KeyCode == Keys.Down)
        {
            e.Handled = true;
            _liste.Focus();
            _liste.SelectedIndex = 0;
        }
    }

    /// <summary>
    /// Fare başka satıra geçti: eski satırın vurgusu o anki değerinden sönerek, yeni satırınki 0'dan
    /// belirerek canlandırılır.
    /// </summary>
    private void UzerindeAyarla(int indeks)
    {
        if (_uzerindeIndeks == indeks) return;
        var eskiDeger = _uzerindeGecis.Deger;
        SatiriYenile(_oncekiIndeks); // sönmekte olan daha eski satır varsa son hâliyle çizilsin
        _oncekiIndeks = _uzerindeIndeks;
        _oncekiGecis.Ayarla(eskiDeger);
        _oncekiGecis.Hedefle(0);

        _uzerindeIndeks = indeks;
        _uzerindeGecis.Ayarla(0);
        if (indeks >= 0) _uzerindeGecis.Hedefle(1);
    }

    private int SeciliIndeks
    {
        get
        {
            for (var i = 0; i < _liste.Items.Count; i++)
                if (((AramaSonucu)_liste.Items[i]).Id == _seciliId) return i;
            return -1;
        }
    }

    private void SatiriYenile(int indeks)
    {
        if (indeks < 0 || indeks >= _liste.Items.Count || !_liste.IsHandleCreated) return;
        _liste.Invalidate(_liste.GetItemRectangle(indeks));
    }

    /// <summary>Satırın o anki üzerinde olma ilerlemesi (0..1): yeni satır belirir, eski satır söner.</summary>
    private double UzerindeDegeri(int indeks) =>
        indeks == _uzerindeIndeks ? _uzerindeGecis.Deger
        : indeks == _oncekiIndeks ? _oncekiGecis.Deger
        : 0;

    /// <summary>
    /// Her satır: üstte başlık (sığmazsa "…"), altta küçük gri göreli tarih. Arama mesajlarda bir şey
    /// bulduysa alt satırda tarih yerine bulunan yerin alıntısı gösterilir (satır yüksekliği değişmez).
    /// </summary>
    private void OgeCiz(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _liste.Items.Count) return;
        var ozet = (AramaSonucu)_liste.Items[e.Index];
        var g = e.Graphics;
        var secili = ozet.Id == _seciliId;

        var zemin = secili ? Tema.SeciliOge : Yumusatma.RenkAra(Tema.YanPanel, Tema.UzerindeOge, UzerindeDegeri(e.Index));
        using (var firca = new SolidBrush(Tema.YanPanel)) g.FillRectangle(firca, e.Bounds);
        var kutu = Rectangle.Inflate(e.Bounds, 0, -Tema.Px(this, 2));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var yol = Tema.Yuvarlak(kutu, Tema.Px(this, Tema.Yaricap.Orta)))
        using (var firca = new SolidBrush(zemin))
        {
            g.FillPath(firca, yol);
        }

        // Açık sohbetin solunda dikey vurgu çubuğu; seçim değişince ortadan büyüyerek belirir.
        if (secili)
        {
            var tamBoy = kutu.Height * 0.5f;
            var boy = Math.Max(1f, tamBoy * (float)_seciliGecis.Deger);
            var cubuk = new RectangleF(kutu.X + Tema.Px(this, 3), kutu.Y + (kutu.Height - boy) / 2f, Tema.Px(this, 3), boy);
            using var yol = Tema.Yuvarlak(cubuk, cubuk.Width / 2f);
            using var firca = new SolidBrush(Tema.Vurgu);
            g.FillPath(firca, yol);
        }

        var ic = Tema.Px(this, Tema.Bosluk.M);
        var baslikAlani = new Rectangle(kutu.X + ic, kutu.Y + Tema.Px(this, Tema.Bosluk.XS), kutu.Width - ic - Tema.Px(this, Tema.Bosluk.S), kutu.Height / 2);
        var tarihAlani = new Rectangle(baslikAlani.X, kutu.Y + kutu.Height / 2 + Tema.Px(this, 1), baslikAlani.Width, kutu.Height / 2 - Tema.Px(this, 3));
        TextRenderer.DrawText(g, ozet.Baslik, secili ? Tema.Kalin : Tema.Kucuk, baslikAlani, Tema.Yazi,
            TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        var altSatir = ozet.Eslesme ?? $"{GoreceTarih.Bicimle(ozet.GuncellemeZamani)} · {ozet.MesajSayisi} mesaj";
        TextRenderer.DrawText(g, altSatir, ozet.Eslesme is null ? Tema.CokKucuk : Tema.KucukEgik,
            tarihAlani, Tema.Soluk, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _menu.Dispose();
        base.Dispose(disposing);
    }

    /// <summary>
    /// Titremeyen liste kutusu. Windows her yeniden çizimden önce zemini siler (WM_ERASEBKGND) ve
    /// satırlar ardından çizilir; animasyonda saniyede onlarca kez olunca bu bir an boş görünür.
    /// Satırlar zaten tüm alanlarını kendileri boyadığı için yalnızca son satırın altındaki boşluk silinir.
    /// </summary>
    private sealed class ListeKutusu : ListBox
    {
        private const int WM_ERASEBKGND = 0x0014;

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_ERASEBKGND)
            {
                using var g = Graphics.FromHdc(m.WParam);
                var altKisim = Items.Count == 0 ? 0 : Math.Max(0, (Items.Count - TopIndex) * ItemHeight);
                using var firca = new SolidBrush(BackColor);
                g.FillRectangle(firca, 0, altKisim, ClientSize.Width, Math.Max(0, ClientSize.Height - altKisim));
                m.Result = 1;
                return;
            }
            base.WndProc(ref m);
        }
    }
}
