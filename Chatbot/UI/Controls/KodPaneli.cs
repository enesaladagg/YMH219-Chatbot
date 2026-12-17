using Chatbot.Services;
using Chatbot.UI.Animasyonlar;

namespace Chatbot.UI.Controls;

/// <summary>
/// Sağdaki kod paneli (Claude'daki "artifact" paneli gibi): sohbet yazısı solda kalır, yanıttaki uzun kod
/// burada satır numaralarıyla, kaydırılabilir ve seçilebilir olarak gösterilir.
/// <list type="bullet">
/// <item>Üst kısım: başlık ("Ogrenci sınıfı"), altında "C# · 18 satır"; sağda Kopyala, Farklı kaydet ve Kapat.
/// Yanıtta birden çok kod varsa "‹ 1/3 ›" ile aralarında geçilir.</item>
/// <item>Gövde: <see cref="KodGorunumu"/> (satır numaraları + kod).</item>
/// <item>Sol kenar: fareyle sürüklenerek panelin genişliği değiştirilir.</item>
/// </list>
/// Panel hangi kodun gösterileceğine kendisi karar vermez; ana pencere <see cref="Goster"/>'i çağırır.
/// Kaydetme ve kapatma isteklerini olayla bildirir (kopyalamayı kendisi yapar, "Kodu kopyala" gibi).
/// Açılıp kapanırken genişliği yumuşakça değişir; içerik sağdan kayarak gelir.
/// </summary>
internal sealed class KodPaneli : Panel, ITemaUyumlu
{
    private const int AcmaSuresiMs = 220;

    private readonly Panel _icerik = new();
    private readonly Panel _ust = new() { Dock = DockStyle.Top };
    private readonly Panel _ustCizgi = new() { Dock = DockStyle.Top, Height = 1 };
    private readonly KodGorunumu _govde = new() { Dock = DockStyle.Fill };
    private readonly SurukleTutamaci _tutamac = new();
    private readonly AnimasyonluButon _kopyala = new(ButonTuru.Simge, simge: Simgeler.Kopyala);
    private readonly AnimasyonluButon _kaydet = new(ButonTuru.Simge, simge: Simgeler.Kaydet);
    private readonly AnimasyonluButon _kapat = new(ButonTuru.Simge, simge: Simgeler.Kapat);
    private readonly AnimasyonluButon _onceki = new(ButonTuru.Simge, simge: Simgeler.Onceki);
    private readonly AnimasyonluButon _sonraki = new(ButonTuru.Simge, simge: Simgeler.Sonraki);
    private readonly ToolTip _ipucu = new();
    private IReadOnlyList<KodParcasi> _bloklar = Array.Empty<KodParcasi>();
    private int _sira;
    private bool _yaziliyor;
    private bool _acik;
    private int _tamGenislik;
    private Animasyon? _genislikAnimasyonu;

    public KodPaneli()
    {
        Dock = DockStyle.Right;
        Visible = false;
        Width = 0;
        _tamGenislik = Tema.Px(this, 460);

        _ust.Height = Tema.Px(this, 64);
        _ust.Paint += (_, e) => BaslikCiz(e.Graphics);
        _ust.Resize += (_, _) => ButonlariYerlestir();

        foreach (var buton in new[] { _kopyala, _kaydet, _kapat, _onceki, _sonraki })
        {
            buton.Size = new Size(Tema.Px(this, 32), Tema.Px(this, 32));
            // Butonlar odağı mesaj kutusundan çalmasın; klavyeden Ctrl+K ve Esc ile kullanılır.
            buton.OdakAlmaz = true;
            _ust.Controls.Add(buton);
        }
        _onceki.Size = _sonraki.Size = new Size(Tema.Px(this, 26), Tema.Px(this, 26));
        _onceki.Font = _sonraki.Font = Tema.SimgeFontu(9F);
        Ipucu(_kopyala, "Kodu kopyala");
        Ipucu(_kaydet, "Farklı kaydet…");
        Ipucu(_kapat, "Kod panelini kapat (Esc)");
        Ipucu(_onceki, "Önceki kod");
        Ipucu(_sonraki, "Sonraki kod");

        _kopyala.Click += (_, _) => PanoYardimcisi.Kopyala(this, Gosterilen?.Kod ?? "");
        _kaydet.Click += (_, _) => KaydetIstendi?.Invoke(this, EventArgs.Empty);
        _kapat.Click += (_, _) => KapatIstendi?.Invoke(this, EventArgs.Empty);
        _onceki.Click += (_, _) => SiraDegistir(_sira - 1);
        _sonraki.Click += (_, _) => SiraDegistir(_sira + 1);

        _tutamac.Suruklendi += (_, genislik) => GenislikIstendi?.Invoke(this, genislik);
        _tutamac.Birakildi += (_, _) => GenislikBirakildi?.Invoke(this, EventArgs.Empty);

        // Dock sırası: Fill olan gövde önce eklenir, üst kısım ve çizgi sonra.
        _icerik.Controls.Add(_govde);
        _icerik.Controls.Add(_ustCizgi);
        _icerik.Controls.Add(_ust);
        Controls.Add(_icerik);
        Controls.Add(_tutamac);
        TemaUygula();
    }

    /// <summary>Kullanıcı Kapat'a (×) bastı.</summary>
    public event EventHandler? KapatIstendi;

    /// <summary>Kullanıcı "Farklı kaydet…"e bastı; ana pencere dosya seçme penceresini açar.</summary>
    public event EventHandler? KaydetIstendi;

    /// <summary>Kullanıcı "‹ ›" ile başka bir koda geçti (yeni sıra).</summary>
    public event EventHandler<int>? SiraDegisti;

    /// <summary>Sol kenar sürükleniyor; istenen yeni genişlik. Ana pencere sınırlayıp <see cref="TamGenislik"/>'e yazar.</summary>
    public event EventHandler<int>? GenislikIstendi;

    /// <summary>Sürükleme bitti; ana pencere genişliği ayarlara kaydeder.</summary>
    public event EventHandler? GenislikBirakildi;

    /// <summary>Panelde gösterilen kod blokları (bir yanıttaki uzun kodlar).</summary>
    public IReadOnlyList<KodParcasi> Bloklar => _bloklar;

    /// <summary>Gösterilen bloğun sırası (0'dan başlar).</summary>
    public int Sira => _sira;

    /// <summary>Şu an gösterilen kod bloğu; panel boşsa null.</summary>
    public KodParcasi? Gosterilen => _sira < _bloklar.Count ? _bloklar[_sira] : null;

    /// <summary>Panelde görünen başlık ("Ogrenci sınıfı" veya "Kod parçası 2").</summary>
    public string Baslik => Gosterilen is { } blok ? KodBilgisi.Baslik(blok.Kod, _sira + 1) : "";

    /// <summary>Başlığın altındaki bilgi satırı: "C# · 18 satır · yazılıyor…".</summary>
    public string Bilgi
    {
        get
        {
            if (Gosterilen is not { } blok) return "";
            var metin = $"{KodBilgisi.DilEtiketi(blok.Dil)} · {KodBilgisi.SatirSayisi(blok.Kod)} satır";
            return _yaziliyor && !blok.Kapali ? metin + " · yazılıyor…" : metin;
        }
    }

    /// <summary>Kodun gösterildiği gövde (testler için).</summary>
    internal KodGorunumu Govde => _govde;

    /// <summary>
    /// Verilen bloklardan <paramref name="sira"/>'daki kodu gösterir. Akış sırasında aynı blok büyüdükçe
    /// tekrar tekrar çağrılır; kod ekrandakinin devamıysa yalnızca eklenen kısım yazılır.
    /// </summary>
    /// <param name="yaziliyor">Yanıt hâlâ akıyor mu? (bilgi satırında "yazılıyor…" için)</param>
    public void Goster(IReadOnlyList<KodParcasi> bloklar, int sira, bool yaziliyor)
    {
        _bloklar = bloklar;
        _sira = Math.Clamp(sira, 0, Math.Max(0, bloklar.Count - 1));
        _yaziliyor = yaziliyor;
        _govde.Goster(Gosterilen?.Kod ?? "");
        SeciciyiGuncelle();
        _ust.Invalidate();
    }

    private void SiraDegistir(int yeni)
    {
        if (yeni < 0 || yeni >= _bloklar.Count || yeni == _sira) return;
        Goster(_bloklar, yeni, _yaziliyor);
        SiraDegisti?.Invoke(this, yeni);
    }

    /// <summary>"‹ 1/3 ›" yalnızca birden çok kod varsa görünür.</summary>
    private void SeciciyiGuncelle()
    {
        var coklu = _bloklar.Count > 1;
        _onceki.Visible = _sonraki.Visible = coklu;
        _onceki.Enabled = _sira > 0;
        _sonraki.Enabled = _sira < _bloklar.Count - 1;
        ButonlariYerlestir();
    }

    // ---------------------------------------------------------------- Açma / kapama ve genişlik

    /// <summary>Panel açık mı? (Kapanma animasyonu sürerken de false'tur.)</summary>
    public bool Acik => _acik;

    /// <summary>Açma/kapama animasyonu sürüyor mu?</summary>
    internal bool AnimasyonSuruyor => _genislikAnimasyonu is { Bitti: false };

    /// <summary>Panelin açıkken genişliği. Açıkken değiştirilirse hemen uygulanır (sürükleme, pencere boyutu).</summary>
    public int TamGenislik
    {
        get => _tamGenislik;
        set
        {
            _tamGenislik = Math.Max(Tema.Px(this, 120), value);
            if (_acik && !AnimasyonSuruyor) Width = _tamGenislik;
            PerformLayout();
        }
    }

    /// <summary>Paneli açar veya kapatır; kapanma bitince panel gizlenir (Visible = false).</summary>
    public void AcikAyarla(bool acik, bool animasyonlu)
    {
        if (acik == _acik && !AnimasyonSuruyor && Visible == acik) return;
        _acik = acik;
        _genislikAnimasyonu?.Durdur();

        var hedef = acik ? _tamGenislik : 0;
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

    /// <summary>
    /// İçerik hep tam genişlikte ve sol kenara yaslıdır: panel daralıp genişlerken içerik ezilmez,
    /// sağdan kayarak girer/çıkar. Tutamaç en solda durur.
    /// </summary>
    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        var tutamac = Tema.Px(this, 6);
        _tutamac.UstYukseklik = _ust.Height;
        _tutamac.SetBounds(0, 0, tutamac, Height);
        _icerik.SetBounds(tutamac, 0, Math.Max(0, _tamGenislik - tutamac), Height);
    }

    // ---------------------------------------------------------------- Tema ve çizim

    public void TemaUygula()
    {
        BackColor = Tema.KodZemin;
        _icerik.BackColor = Tema.KodZemin;
        _ust.BackColor = Tema.Yuzey;
        _ustCizgi.BackColor = Tema.Cizgi;
        _govde.TemaUygula();
        _ust.Invalidate();
        _tutamac.Invalidate();
    }

    private void Ipucu(Control buton, string metin)
    {
        _ipucu.SetToolTip(buton, metin);
        buton.AccessibleName = metin;
    }

    private int Px(float deger) => Tema.Px(this, deger);

    /// <summary>
    /// Üst kısım iki satırdır. 1. satır: başlık ve sağda Kopyala / Kaydet / Kapat.
    /// 2. satır: bilgi yazısı ve (birden çok kod varsa) sağda "‹ 1/3 ›".
    /// </summary>
    private void ButonlariYerlestir()
    {
        var sag = _ust.Width - Px(Tema.Bosluk.S);
        var ustY = Px(6);
        foreach (var buton in new[] { _kapat, _kaydet, _kopyala })
        {
            sag -= buton.Width;
            buton.Location = new Point(sag, ustY);
            sag -= Px(2);
        }

        var altY = _ust.Height - _sonraki.Height - Px(4);
        var x = _ust.Width - Px(Tema.Bosluk.S) - Px(3) - _sonraki.Width;
        _sonraki.Location = new Point(x, altY);
        x -= SayacGenisligi + _onceki.Width;
        _onceki.Location = new Point(x, altY);
        _ust.Invalidate();
    }

    private string SayacMetni => $"{_sira + 1}/{_bloklar.Count}";

    private int SayacGenisligi => TextRenderer.MeasureText("88/88", Tema.CokKucuk, Size.Empty, TextFormatFlags.NoPadding).Width + Px(Tema.Bosluk.XS);

    private void BaslikCiz(Graphics g)
    {
        g.Clear(Tema.Yuzey);
        var sol = Px(Tema.Bosluk.L);
        const TextFormatFlags Tek = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

        // 1. satır: kod simgesi ve başlık (butonların soluna kadar).
        var baslikSag = _kopyala.Left - Px(Tema.Bosluk.S);
        var simgeFontu = Tema.SimgeFontu(11F);
        var simgeBoyu = TextRenderer.MeasureText(g, Simgeler.Kod, simgeFontu, Size.Empty, TextFormatFlags.NoPadding);
        var satir1 = new Rectangle(0, _kapat.Top, _ust.Width, _kapat.Height);
        TextRenderer.DrawText(g, Simgeler.Kod, simgeFontu, new Rectangle(sol, satir1.Y + Px(1), simgeBoyu.Width + 1, satir1.Height), Tema.Vurgu,
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        var baslikX = sol + simgeBoyu.Width + Px(Tema.Bosluk.S);
        var baslik = Gosterilen is null ? "Kod" : Baslik;
        TextRenderer.DrawText(g, baslik, Tema.Kalin, new Rectangle(baslikX, satir1.Y, Math.Max(0, baslikSag - baslikX), satir1.Height),
            Tema.Yazi, Tek | TextFormatFlags.VerticalCenter);

        // 2. satır: bilgi yazısı başlıkla aynı hizadan başlar; "yazılıyor" kısmı vurgu renginde.
        var satir2 = new Rectangle(0, _sonraki.Top, _ust.Width, _sonraki.Height);
        var bilgiSag = (_onceki.Visible ? _onceki.Left : _ust.Width - Px(Tema.Bosluk.L)) - Px(Tema.Bosluk.S);
        TextRenderer.DrawText(g, Bilgi, Tema.CokKucuk, new Rectangle(baslikX, satir2.Y, Math.Max(0, bilgiSag - baslikX), satir2.Height),
            _yaziliyor && Gosterilen is { Kapali: false } ? Tema.Vurgu : Tema.Soluk, Tek | TextFormatFlags.VerticalCenter);

        if (_onceki.Visible)
        {
            var sayac = new Rectangle(_onceki.Right, satir2.Y, _sonraki.Left - _onceki.Right, satir2.Height);
            TextRenderer.DrawText(g, SayacMetni, Tema.CokKucuk, sayac, Tema.Soluk,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _ipucu.Dispose();
        base.Dispose(disposing);
    }

    /// <summary>
    /// Panelin sol kenarındaki ince sürükleme tutamacı. Normalde 1 piksellik ayırıcı çizgi gibi görünür;
    /// fare üzerine gelince vurgu renginde kalınlaşır. Sürüklerken her harekette istenen yeni genişliği bildirir.
    /// </summary>
    private sealed class SurukleTutamaci : Control
    {
        private readonly AnimasyonluDeger _uzerinde;
        private int _baslangicX;
        private int _baslangicGenislik;
        private bool _surukleniyor;

        public SurukleTutamaci()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            Cursor = Cursors.VSplit;
            _uzerinde = new AnimasyonluDeger(this, AnimasyonluButon.UzerindeSuresiMs);
        }

        /// <summary>Yanındaki başlık kısmının yüksekliği (o kısım başlığın renginde boyanır).</summary>
        public int UstYukseklik { get; set; }

        public event EventHandler<int>? Suruklendi;
        public event EventHandler? Birakildi;

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _uzerinde.Hedefle(1);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!_surukleniyor) _uzerinde.Hedefle(0);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || Parent is null) return;
            _surukleniyor = true;
            _baslangicX = Cursor.Position.X;
            _baslangicGenislik = Parent.Width;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            // Panel sağa yaslı olduğundan fare sola gittikçe panel genişler.
            if (_surukleniyor) Suruklendi?.Invoke(this, _baslangicGenislik + (_baslangicX - Cursor.Position.X));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!_surukleniyor) return;
            _surukleniyor = false;
            if (!ClientRectangle.Contains(e.Location)) _uzerinde.Hedefle(0);
            Birakildi?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            // Zemin yanındaki alanla aynı renktedir: üstte başlık rengi, altta satır numarası şeridinin rengi.
            using (var ust = new SolidBrush(Tema.Yuzey)) g.FillRectangle(ust, 0, 0, Width, UstYukseklik);
            using (var alt = new SolidBrush(Tema.KodBaslikZemin)) g.FillRectangle(alt, 0, UstYukseklik, Width, Height);
            using (var cizgi = new SolidBrush(Tema.Cizgi)) g.FillRectangle(cizgi, 0, UstYukseklik, Width, 1);
            // Durgunken 1 piksellik çizgi; üzerine gelince 3 piksellik vurgu çubuğu.
            var kalinlik = (float)Yumusatma.Ara(1, Tema.Px(this, 3), _uzerinde.Deger);
            using var firca = new SolidBrush(Yumusatma.RenkAra(Tema.Cizgi, Tema.Vurgu, _uzerinde.Deger));
            g.FillRectangle(firca, 0, 0, kalinlik, Height);
        }
    }
}
